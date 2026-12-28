using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// One turn of a heavy gun whose shells are on their way. A shell has a place, a direction and a speed; the rest is only for the account of the battle: whose it was and whom it was meant for. Passes: whoever lay over or
/// under the shooter when it fired, and the shooter itself. Rocks: which one ends the way of each shell in its last tick, -1 = none. Flying: one bit for each shell that nothing has stopped yet. rule: m7-space-battle §12.15
/// </summary>
internal sealed record Volley(int N, int Shooter, int Target, GunKind Gun, int From, long Damage, ImmutableArray<ShellWay> Ways, ImmutableArray<(int Rock, long X, long Y)> Rocks, int[] Passes)
{
    public int Flying { get; set; } = (1 << Ways.Length) - 1;
}

/// <summary>This part: heavy and pulse shells of ships that have left the barrel belong to nobody. rule: m7-space-battle §12.15, §11.9</summary>
public sealed partial class SpaceBattle
{
    internal const int AimsWithin = 300; // a turret picks a spot within so many thousandths of the length of the middle: on the middle six tenths of the hull. rule: m7-space-battle §12.15
    private const int LooksAgainTicks = 5; // friends stand before all its targets: so often it looks again. rule: m7-space-battle §11.9
    // the ship says that a friend stands in the way when so many of 100 of its turrets wait for him, for so long (the Admiral, 2026-12-26 17:28). rule: m7-space-battle §11.9
    private const int FriendSaidPercent = 50, FriendSaidTicks = 20;
    private const int HeldCountsTicks = 300; // no turret has had to wait for so long, a reload and more: it is not looked at any more

    private Boxes? _hulls;
    private Boxes Hulled => _hulls ??= new Boxes(_units.Length); // as they lie in this tick
    private readonly List<Volley> _flying = new(); // in the order of their numbers
    private readonly List<(int Unit, ShellStrike Strike)> _struck = new(); // of the turn that is being flown

    /// <summary>Its shells fly straight on: heavy and pulse guns of ships. CIWS steers its stream, a torpedo steers itself, and a squadron fires from close by with its whole craft on the target.</summary>
    private bool FliesFree(SpaceShip s, SpaceBattery b) => Data.Params.RealShells && s.Squadron == null && b.Gun is GunKind.Heavy or GunKind.Pulse;

    // ---- a friend in the way. rule: m7-space-battle §11.9

    /// <summary>Where a turret aims at this ship: the spot it has picked on it, or its middle as long as it has not turned to it; and when a rock hides that, the nearest place of the hull that none hides.</summary>
    private int Spot(SpaceShip s, int mount, SpaceShip t, long x, long y)
    {
        int spot = s.Turrets[mount].Target == t.Id ? s.Turrets[mount].Aim : 0, best = spot, off = int.MaxValue;
        var (px, py) = Sight.OnTarget(t.Class, t.M, spot);
        if (Scene.Open(x, y, s.Class.OverStoneMm, px, py, t.Class.OverStoneMm)) return spot;
        int clear = ClearPoints(s.Class, x, y, t.Class, t.M);
        for (int i = 0; i < Sight.HullPoints.Length; i++)
            if ((clear >> i & 1) != 0 && Math.Abs(Sight.HullPoints[i] - spot) < off) { best = Sight.HullPoints[i]; off = Math.Abs(best - spot); }
        return best;
    }

    /// <summary>The friend that will stand between this turret and its aim when the shell gets there; -1 = nobody.</summary>
    private int FriendBefore(SpaceShip s, SpaceBattery b, int mount, SpaceShip t)
    {
        if (!Data.Params.FriendsStopShells) return -1; // its shells fly through him, and there is nothing to wait for. rule: m7-space-battle §12.17
        var (x, y) = Mount(s.Class.Turrets[mount], s.M);
        var (px, py) = Sight.OnTarget(t.Class, t.M, Spot(s, mount, t, x, y));
        var (ticks, toX, toY) = Lead(x, y, px, py, t.M, SpeedOf(b.Gun));
        if (s.OverAt != Tick) (s.OverIt, s.OverAt) = (Boxes.Over(s, _units, tick: Tick), Tick);
        int friend = Before(toX, toY);
        ref var turret = ref s.Turrets[mount];
        if (friend >= 0 || !turret.Laid || turret.Target != t.Id) return friend;
        // it is laid for its next turn: where the barrel really points is what counts, or a gunner who misjudges the speed fires past the friend he looked for and into the one beside him
        int nose = SpaceMath.Wrap(Nose(b.Gun, t, x, y, px, py, toX, toY, turret.Judged, turret.Beside));
        long far = SpaceMath.Length(toX - x, toY - y);
        return Before(x + SpaceMath.Scale(far, SpaceMath.Sin(nose)), y + SpaceMath.Scale(far, SpaceMath.Cos(nose)));

        int Before(long atX, long atY) => Hulled.FriendInTheWay(s.Side, x, y, atX, atY, ticks, s.OverIt, Data.Params.FriendRoomM * 1000L);
    }

    /// <summary>Two draws for each turn of a turret, before it looks whether a friend stands in the way: how far the gunner misjudges the target's speed, and how far beside its aim the turret points. rule: m7-space-battle §12.15, §Random draws</summary>
    private void Lay(ref TurretState t, GunKind gun)
    {
        if (t.Laid) return;
        var p = Data.Params; int off = gun == GunKind.Pulse ? p.PulseAimErrorMilliDegrees : p.AimErrorMilliDegrees;
        t.Judged = _rng.NextInt(-p.LeadErrorPercent, p.LeadErrorPercent);
        t.Beside = _rng.NextInt(-off, off) * (SpaceMath.Degree / 1000L);
        t.Laid = true;
    }

    /// <summary>Where the barrels point: at the spot, as far ahead of it as the gunner thinks. A pulse shell needs no lead, but its turret swings after the target, and is so far behind it or ahead of it when it fires. rule: m7-space-battle §12.15</summary>
    private long Nose(GunKind gun, SpaceShip t, long x, long y, long px, long py, long toX, long toY, int judged, long beside)
    {
        var (slipX, slipY) = gun == GunKind.Pulse ? (t.M.VX * Data.Params.PulseSwingTicks / 1000, t.M.VY * Data.Params.PulseSwingTicks / 1000) : (toX - px, toY - py);
        var (seen, of) = ShellOdds.Drawn(Data.Params, t.Class);
        return SpaceMath.Direction(toX - x + slipX * judged / 100 * seen / of, toY - y + slipY * judged / 100 * seen / of) + beside * seen / of;
    }

    /// <summary>It can shoot at it, and no friend stands in the way.</summary>
    private bool CanFire(SpaceShip s, SpaceBattery b, int mount, SpaceShip t)
    {
        if (!CanShoot(s, b, mount, t)) return false;
        if (!FliesFree(s, b)) return true;
        if (WallBefore(s, b, mount, t)) return false;
        if (FriendBefore(s, b, mount, t) < 0) return true;
        s.HeldAt = Tick;
        return false;
    }

    /// <summary>A rock ends the way of the shell before it is where this turret aims: at the spot, as far ahead of it as the target will have flown by then. Along the barrel: the same for a turret that is laid, whose gunner aims a little wrong. rule: m7-space-battle §11.10 (order 168)</summary>
    private bool WallBefore(SpaceShip s, SpaceBattery b, int mount, SpaceShip t, bool alongTheBarrel = false)
    {
        if (!Data.Params.HoldsBeforeRocks) return false;
        var (x, y) = Mount(s.Class.Turrets[mount], s.M);
        var (px, py) = Sight.OnTarget(t.Class, t.M, Spot(s, mount, t, x, y));
        var (_, toX, toY) = Lead(x, y, px, py, t.M, SpeedOf(b.Gun));
        if (alongTheBarrel)
        {
            ref var turret = ref s.Turrets[mount];
            int nose = SpaceMath.Wrap(Nose(b.Gun, t, x, y, px, py, toX, toY, turret.Judged, turret.Beside));
            long far = SpaceMath.Length(toX - x, toY - y);
            (toX, toY) = (x + SpaceMath.Scale(far, SpaceMath.Sin(nose)), y + SpaceMath.Scale(far, SpaceMath.Cos(nose)));
        }
        return FirstRock(x, y, toX, toY, s.Class.OverStoneMm, toX, toY, t.Class.OverStoneMm) != null;
    }

    /// <summary>The turret whose turn has come waits for a friend who stands in its line; one that has waited for long enough gives up its target, and the battery looks for others.</summary>
    private bool HoldsFire(SpaceShip s, SpaceBattery b, GunState g)
    {
        if (!FliesFree(s, b)) return false;
        var (mount, target) = g.Booked[0];
        ref var t = ref s.Turrets[mount];
        // rule: m7-space-battle §11.10 (order 168): it does not fire at a wall, and looks for somebody else at once. One whose barrel points at the rock beside its aim aims again
        if (WallBefore(s, b, mount, _units[target])) { t.WaitsSince = -1; t.Laid = false; Release(s, g, 0); return true; }
        Lay(ref t, b.Gun);
        if (WallBefore(s, b, mount, _units[target], alongTheBarrel: true)) { t.Laid = false; return true; }
        if (FriendBefore(s, b, mount, _units[target]) < 0) { t.WaitsSince = -1; return false; }
        s.HeldAt = Tick; s.Tally.Held++;
        if (t.WaitsSince < 0) t.WaitsSince = Tick;
        else if (Tick - t.WaitsSince >= Data.Params.FriendWaitTicks) { t.WaitsSince = -1; t.Laid = false; Release(s, g, 0); }
        return true;
    }

    /// <summary>Whether a friend really silences it: at least half of the turrets that could fire at its target have him before them and fire at nobody else meanwhile. rule: m7-space-battle §11.9</summary>
    private void SeeWhoWaits(SpaceShip s)
    {
        if ((Tick + s.Id) % LooksAgainTicks != 0) return;
        int target = Tick - s.HeldAt <= HeldCountsTicks ? Wanted(s) : -1, could = 0, held = 0, friend = -1;
        foreach (var b in s.Class.Batteries)
        {
            if (!FliesFree(s, b)) continue;
            foreach (int mount in b.Mounts)
            {
                ref var t = ref s.Turrets[mount];
                t.Held = false;
                if (target < 0 || !CanShoot(s, b, mount, _ships[target])) continue;
                could++;
                if (t.Target != target && t.FiredAt >= 0 && Tick - t.FiredAt <= b.ReloadTicks + Data.Params.AimTicks || FriendBefore(s, b, mount, _ships[target]) is not (>= 0 and var before)) continue;
                held++; t.Held = true;
                if (friend < 0) friend = before;
            }
        }
        if (held * 100 < could * FriendSaidPercent || held == 0) { s.SilentSince = -1; return; }
        if (s.SilentSince < 0) s.SilentSince = Tick;
        s.FriendAhead = friend;
    }

    /// <summary>Whom its big guns are for: the ship that it is ordered to attack, else the one that they had last, else the nearest enemy in sight.</summary>
    private int Wanted(SpaceShip s)
    {
        if (s.Order is { Kind: SpaceOrderKind.Attack } o) return o.Target;
        for (int i = 0; i < s.Guns.Length; i++) if (FliesFree(s, s.Class.Batteries[i]) && s.Guns[i].Target is >= 0 and var had && had < _ships.Length && !_ships[had].Gone && Seen(s.Side, _ships[had])) return had;
        return _ships.Where(e => !e.Gone && e.Side != s.Side && Seen(s.Side, e)).MinBy(e => (Apart(s.M, e.M), e.Id))?.Id ?? -1;
    }

    /// <summary>The friend who has silenced it for two seconds, -1 = nobody, and the turrets that he stands before. rule: m7-space-battle §11.9</summary>
    private int SilencedBy(SpaceShip s) => s.SilentSince >= 0 && Tick - s.SilentSince >= FriendSaidTicks ? s.FriendAhead : -1;
    private ImmutableArray<string> WaitingTurrets(SpaceShip s) =>
        SilencedBy(s) < 0 ? ImmutableArray<string>.Empty : s.Turrets.Select((t, i) => (t, i)).Where(x => x.t.Held).Select(x => s.Class.Turrets[x.i].Id).ToImmutableArray();

    // ---- the flight. rule: m7-space-battle §12.15

    private void FireFree(SpaceShip s, SpaceBattery b, int mount, SpaceShip t, int shells)
    {
        var p = Data.Params;
        var (x, y) = Mount(s.Class.Turrets[mount], s.M);
        var (px, py) = Sight.OnTarget(t.Class, t.M, Spot(s, mount, t, x, y));
        long speed = SpeedOf(b.Gun), far = b.ReachMm * (long)p.ShellFliesPercent / 100;
        var (ticks, toX, toY) = Lead(x, y, px, py, t.M, speed);
        // rule: m7-space-battle §Random draws: the turret was laid before it looked for friends, and here comes one draw for each shell
        ref var turret = ref s.Turrets[mount];
        Lay(ref turret, b.Gun);
        long nose = Nose(b.Gun, t, x, y, px, py, toX, toY, turret.Judged, turret.Beside);
        turret.Laid = false;
        long sin = SpaceMath.Sin(SpaceMath.Wrap(nose)), cos = SpaceMath.Cos(SpaceMath.Wrap(nose));
        int last = speed == 0 ? 0 : (int)(far / (speed * 100)); // it flies so many ticks
        var ways = ImmutableArray.CreateBuilder<ShellWay>(shells);
        var rocks = ImmutableArray.CreateBuilder<(int, long, long)>(shells);
        for (int k = 0; k < shells; k++)
        {
            int head = SpaceMath.Wrap(nose + Off(p.BarrelErrorMilliDegrees));
            long beside = (2 * k - (shells - 1)) * p.BarrelGapM * 500L, fromX = x + SpaceMath.Scale(beside, cos), fromY = y - SpaceMath.Scale(beside, sin);
            long step = (speed == 0 ? far : speed * 100) * 1000, vx = SpaceMath.Scale(step, SpaceMath.Sin(head)), vy = SpaceMath.Scale(step, SpaceMath.Cos(head));
            int n = Math.Max(1, last);
            var rock = FirstRock(fromX, fromY, fromX + vx * n / 1000, fromY + vy * n / 1000, s.Class.OverStoneMm, toX, toY, t.Class.OverStoneMm);
            if (rock is { } r && speed > 0) n = (int)Math.Clamp((SpaceMath.Length(r.X - fromX, r.Y - fromY) + speed * 100 - 1) / (speed * 100), 1, n);
            ways.Add(new ShellWay(fromX, fromY, vx, vy, speed == 0 ? Tick : Tick + n));
            rocks.Add(rock ?? (-1, 0, 0));
        }
        s.Tally.Fired += shells;
        var v = new Volley(++_salvos, s.Id, t.Id, b.Gun, Tick, Shot(s, b), ways.MoveToImmutable(), rocks.MoveToImmutable(), Boxes.Over(s, _units, t.Id, Tick)); // the damage is fixed now, from the shooter's hull. rule: m7-space-battle §12.3
        _flying.Add(v);
        TellFired(s, t, new TurnFired(Tick, v.N, s.Id, b.Gun, b.Arc, s.Class.Turrets[mount].Id, t.Id, Tick, x, y, Tick + ticks, toX, toY, ImmutableArray.CreateRange(new SpaceShot[shells])) { Ways = v.Ways });

        long Off(int milliDegrees) => _rng.NextInt(-milliDegrees, milliDegrees) * (SpaceMath.Degree / 1000L);
    }

    /// <summary>Every shell flies on by one tick, and strikes the first thing that lies on this piece of its way. A pulse shell does all of its way in the tick in which it is fired. rule: m7-space-battle §12.15, §Tick order 6</summary>
    private void FlyShells()
    {
        if (_flying.Count == 0) return;
        foreach (var v in _flying)
        {
            bool atOnce = v.Gun == GunKind.Pulse;
            if (v.From == Tick && !atOnce) continue;
            _struck.Clear();
            for (int k = 0; k < v.Ways.Length; k++)
            {
                if ((v.Flying >> k & 1) == 0) continue;
                var w = v.Ways[k];
                int n = atOnce ? 1 : Tick - v.From;
                bool ends = Tick >= w.Last;
                var rock = v.Rocks[k];
                long ax = w.X + w.VX * (n - 1) / 1000, ay = w.Y + w.VY * (n - 1) / 1000, bx = w.X + w.VX * n / 1000, by = w.Y + w.VY * n / 1000;
                bool stopped = ends && rock.Rock >= 0;
                long toX = stopped ? rock.X : bx, toY = stopped ? rock.Y : by;
                // a rock cuts this piece short: the ships have not flown the whole tick when the shell gets there, but a hull does not lie so near to a rock that it matters
                if (Hulled.First(ax, ay, toX, toY, v.Passes, atOnce, _units[v.Shooter].Side, !Data.Params.FriendsStopShells) is { Unit: >= 0 } hit)
                    _struck.Add((hit.Unit, new ShellStrike(k, ax + (toX - ax) * hit.Part / Boxes.Whole, ay + (toY - ay) * hit.Part / Boxes.Whole, (int)((long)hit.Part * PartOf(ax, ay, toX, toY, bx, by) / Boxes.Whole), hit.Along, hit.Across)));
                else if (stopped) _struck.Add((~rock.Rock, new ShellStrike(k, toX, toY, PartOf(ax, ay, toX, toY, bx, by), 0, 0)));
                else if (!ends) continue;
                v.Flying &= ~(1 << k);
            }
            for (int i = 0; i < _struck.Count; i++)
            {
                int unit = _struck[i].Unit;
                if (_struck.FindIndex(q => q.Unit == unit) < i) continue; // told together with the first one
                Strike(v, unit, _struck.Where(q => q.Unit == unit).Select(q => q.Strike).ToImmutableArray());
            }
        }
        _flying.RemoveAll(v => v.Flying == 0);

        static int PartOf(long ax, long ay, long x, long y, long bx, long by) => (int)Math.Min(1000, SpaceMath.Length(x - ax, y - ay) * 1000 / Math.Max(1, SpaceMath.Length(bx - ax, by - ay)));
    }

    /// <summary>Shells of one turn on one hull, or on one rock (~unit). rule: m7-space-battle §12.15</summary>
    private void Strike(Volley v, int unit, ImmutableArray<ShellStrike> strikes)
    {
        var by = _units[v.Shooter];
        if (unit < 0)
        {
            by.Tally.TakenByRock += strikes.Length;
            Tell(new TurnLanded(Tick, v.N, v.Target, ShellEnd.Rock, 0, 0, 0, 0, ~unit, strikes[0].X, strikes[0].Y) { Strikes = strikes }, Bit(by.Side) | Bit(_units[v.Target].Side) | TruthOnly);
            return;
        }
        var t = _units[unit];
        if (t.Gone)
        {
            // a hulk that burns in one piece: it stops them, and nobody is hurt any more. Told to the side whose hulk it is, and to the shooter's when it knows that this one is gone; a stray of theirs on a hulk of theirs is no business of ours. rule: m7-space-battle §16.2
            by.Tally.OnWreck += strikes.Length;
            Tell(new TurnLanded(Tick, v.N, unit, ShellEnd.Gone, 0, 0, 0, 0, -1, 0, 0) { Strikes = strikes }, t.GoneFor & Bit(by.Side) | Bit(t.Side) | TruthOnly);
            return;
        }
        if (t.Side == by.Side)
        {
            // only with `FriendsStopShells` on: it ends at the friend, and does nothing to it. rule: m7-space-battle §12.17
            by.Tally.OwnHits += strikes.Length;
            Tell(new TurnLanded(Tick, v.N, unit, ShellEnd.Own, 0, 0, 0, 0, -1, 0, 0) { Strikes = strikes }, Bit(t.Side) | Seers(t) | TruthOnly);
            return;
        }
        var w = Data.Weapon(v.Gun);
        var toll = new Toll();
        foreach (var q in strikes)
        {
            var way = v.Ways[q.Shell];
            bool fromBehind = Math.Abs(SpaceMath.Delta(t.M.H, SpaceMath.Direction(way.VX, way.VY))) <= SpaceMath.QuarterTurn / 2; // it flies the way the ship points, within 45 degrees. rule: m7-space-battle §12.10
            bool glances = SpaceDamage.CanGlance(w, t.Class) && _rng.NextInt(0, 99) < t.Class.GlancePercent; // rule: m7-space-battle §12.11, §Random draws
            Meets(by, t, v.Gun, v.Damage, q.Along, glances, fromBehind, ref toll);
        }
        bool meant = unit == v.Target;
        by.Tally.Hit += toll.Hits; if (!meant) by.Tally.Strays += toll.Hits;
        Reckon(by, t, toll, meant);
        // whoever fired does not learn from a stray that a ship is hidden there. rule: m7-space-battle §24.7
        int who = Bit(t.Side) | Seers(t) | TruthOnly | (meant ? Bit(by.Side) : 0);
        Tell(new TurnLanded(Tick, v.N, unit, EndOf(toll, t), toll.Hits, toll.Shield, toll.Hull, toll.Bounced, -1, 0, 0, toll.Glanced) { Strikes = strikes }, who);
    }

    /// <summary>What a side sees of a turn whose shooter it does not see: the shells from the tick on in which one of its ships sees the first of them; when none ever does, ways that are over. rule: m7-space-battle §16.7</summary>
    private TurnFired UnseenWays(TurnFired e, int side)
    {
        const int parts = 40; // of the way of a pulse shell
        bool atOnce = e.Gun == GunKind.Pulse;
        var first = e.Ways[0];
        int most = atOnce ? parts : e.Ways.Max(w => w.Last) - e.Tick, n = 1;
        for (; n < most; n++)
        {
            long x = first.X + first.VX * n / (atOnce ? parts : 1) / 1000, y = first.Y + first.VY * n / (atOnce ? parts : 1) / 1000;
            if (_units.Any(s => s.Out && s.Side == side && Sight.Sees(Sight.From(s.Class, s.M.Xmm, s.M.Ymm), x, y))) break;
        }
        int gone = n, of = atOnce ? parts : 1;
        // of a pulse shell only the rest of its way
        var ways = e.Ways.Select(w => atOnce ? new ShellWay(w.X + w.VX * gone / of / 1000, w.Y + w.VY * gone / of / 1000, w.VX * (of - gone) / of, w.VY * (of - gone) / of, w.Last)
            : w with { X = w.X + w.VX * gone / 1000, Y = w.Y + w.VY * gone / 1000 }).ToImmutableArray();
        return e with { Ship = -1, Mount = "", FromTick = atOnce ? e.Tick : e.Tick + gone, FromX = ways[0].X, FromY = ways[0].Y, Ways = ways };
    }

    private void AddShells(ref StateMark h)
    {
        h.Add(_flying.Count);
        foreach (var v in _flying)
        {
            h.Add(v.N); h.Add(v.Shooter); h.Add(v.Target); h.Add(v.From); h.Add(v.Damage); h.Add(v.Flying);
            foreach (var w in v.Ways) { h.Add(w.X); h.Add(w.Y); h.Add(w.VX); h.Add(w.VY); h.Add(w.Last); }
            foreach (int i in v.Passes) h.Add(i);
        }
        foreach (var s in _ships)
        {
            foreach (var t in s.Turrets) { h.Add(t.Aim); h.Add(t.WaitsSince); h.Add(t.Laid ? 1 : 0); h.Add(t.Judged); h.Add(t.Beside); }
            foreach (var g in s.Guns) h.Add(g.LookAt);
            if (s.Burns(Tick)) { h.Add(s.HulkTill); h.Add(s.Hulk.X); h.Add(s.Hulk.Y); h.Add(s.Hulk.VX); h.Add(s.Hulk.VY); h.Add(s.Hulk.H); h.Add(s.Hulk.W); }
        }
    }
}
