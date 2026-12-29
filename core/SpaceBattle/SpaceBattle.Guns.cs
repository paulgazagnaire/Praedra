using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>Where a battery is in its turns. rule: m7-space-battle §11.3</summary>
internal sealed class GunState
{
    public int Start, Turn;                      // turn k comes at Start + k x reload / turns
    public int Target = -1, TargetSince;         // the target of its last turn, and since when
    public int Next;                             // the turret that is next in its list
    public int LastFired = -1;
    public int[] Turns = Array.Empty<int>();     // the turns that are left with the damage it has
    public int TurnsFor = -1;                    // worked out for so many weapon hits
    public readonly List<(int Mount, int Target)> Booked = new(); // the turrets that swing for the next turns
    public int LookAt;                           // friends stood before every target it has: it does not look again before this tick. rule: m7-space-battle §11.9
}

internal struct TurretState
{
    public int Target, Since;   // on whom it is, and since when
    public int For, Bookings;   // the battery it swings for, and for how many turns
    public int FiredAt;
    public int Aim;             // where on the hull of its target it aims, thousandths of the length ahead of the middle, as long as it stays on that target. rule: m7-space-battle §12.15
    public int WaitsSince;      // it is ready, and a friend stands in its line, since this tick; -1 = no. rule: m7-space-battle §11.9
    public bool Laid;           // the two draws for its next turn are made: how far it misjudges the target's speed, hundredths, and how far beside its aim it points, units of angle. It keeps them until it has fired. rule: m7-space-battle §12.15
    public int Judged;
    public long Beside;
    public bool Held;           // the last time it was looked at a friend stood between it and the ship's target, and it fired at nobody else. Only for the view. rule: m7-space-battle §11.9
    public static readonly TurretState Idle = new() { Target = -1, For = -1, FiredAt = -1, WaitsSince = -1 };
}

/// <summary>One turn of shells on its way. By: where the shooter itself was when it fired.</summary>
internal sealed record Salvo(int N, int Shooter, GunKind Gun, int Target, long FromX, long FromY, int Land, long Damage, ImmutableArray<SpaceShot> Shots, Motion By);

/// <summary>An enemy and what lies between: can this ship fire at it from there, with which side, and do its guns hurt it now; and the same back. rule: m7-space-battle §17.5</summary>
public readonly record struct FireLine(int Enemy, GunArc? With, bool Hurts, GunArc? BackWith, bool HurtsBack)
{
    /// <summary>The enemy is out of sight: this is about its pale mark, where it was last seen, and about a ship of its class that is still whole.</summary>
    public bool LastSeen { get; init; }
    /// <summary>Where the shots of this ship end on a rock, millimetres on the field; only when the answer is Covered.</summary>
    public (long X, long Y)? OutStop { get; init; }
    /// <summary>The same for the shots of the enemy.</summary>
    public (long X, long Y)? BackStop { get; init; }
    /// <summary>The guns that reach that far are all CIWS, and armour without a shield stops them. rule: m7-space-battle §12.10</summary>
    public bool Glances { get; init; }
    public bool GlancesBack { get; init; }
    public FireAnswer Out => Of(With, Hurts, Glances, OutStop);
    public FireAnswer Back => Of(BackWith, HurtsBack, GlancesBack, BackStop);
    private static FireAnswer Of(GunArc? with, bool hurts, bool glances, (long X, long Y)? stop) =>
        with != null ? hurts ? FireAnswer.Hurts : glances ? FireAnswer.Armour : FireAnswer.BouncesOff : stop != null ? FireAnswer.Covered : FireAnswer.OutOfReach;
}

/// <summary>
/// What the shells of a ship do to another from there: they do not get there (too far, or no gun on that side), they reach it and do nothing to its shield, they
/// hurt it, or they are near enough and a rock stops them. Armour: they reach the hull, and it is too thick for them. rule: m7-space-battle §17.5
/// </summary>
public enum FireAnswer { OutOfReach, BouncesOff, Hurts, Covered, Armour }

/// <summary>This part: guns, shells and damage. rule: m7-space-battle §11, §12</summary>
public sealed partial class SpaceBattle
{
    private const int HitSpread = 100; // a hit lands so many thousandths of the length beside a clear point. rule: m7-space-battle §12.3
    private const int SecondTicks = 10;
    private const int FliesAt = 30 * SpaceMath.Degree; // a squadron whose nose points this near to a ship flies at it. rule: m7-space-battle §14.9

    private readonly List<Salvo> _inAir = new(), _atOnce = new();
    private int _salvos, _silence, _longestSilence;
    private bool _fired, _inReach; // in this tick

    // ---- who can be shot at. rule: m7-space-battle §11.1, §12.1, §12.2

    /// <summary>Hull line to hull line: the same both ways. rule: m7-space-battle §12.2</summary>
    internal static long Gap(SpaceClass ca, in Motion a, SpaceClass cb, in Motion b)
    {
        var (ax, ay) = Sight.OnHull(ca, a, 500); var (bx, by) = Sight.OnHull(ca, a, -500);
        var (cx, cy) = Sight.OnHull(cb, b, 500); var (dx, dy) = Sight.OnHull(cb, b, -500);
        // two hull lines never cross: the ships keep 1,000 m apart
        return Math.Min(Math.Min(Routes.Near(ax, ay, bx, by, cx, cy), Routes.Near(ax, ay, bx, by, dx, dy)), Math.Min(Routes.Near(cx, cy, dx, dy, ax, ay), Routes.Near(cx, cy, dx, dy, bx, by)));
    }

    /// <summary>The side a target is on; exactly on the line between two sides, the one that does more to it. rule: m7-space-battle §11.1</summary>
    private GunArc ArcTo(in Fighting by, in Motion m, in Fighting target, in Motion t)
    {
        int off = SpaceMath.Delta(m.H, SpaceMath.Direction(t.Xmm - m.Xmm, t.Ymm - m.Ymm)), size = Math.Abs(off);
        const int half = SpaceMath.QuarterTurn / 2;
        var flank = off < 0 ? GunArc.Port : GunArc.Starboard;
        if (size != half && size != SpaceMath.HalfTurn - half) return size < half ? GunArc.Bow : size > SpaceMath.HalfTurn - half ? GunArc.Stern : flank;
        var end = size == half ? GunArc.Bow : GunArc.Stern;
        return SpaceDamage.PerSecond(Data, by, end, target) >= SpaceDamage.PerSecond(Data, by, flank, target) ? end : flank;
    }

    /// <summary>Where its shells leave: the turret as it is drawn. rule: m7-space-battle §6.1 (order 217)</summary>
    private static (long X, long Y) Mount(SpaceTurret t, in Motion m)
    {
        long s = SpaceMath.Sin(m.H), c = SpaceMath.Cos(m.H);
        return (m.Xmm + SpaceMath.Scale(t.OutAlongMm, s) + SpaceMath.Scale(t.OutAcrossMm, c), m.Ymm + SpaceMath.Scale(t.OutAlongMm, c) - SpaceMath.Scale(t.OutAcrossMm, s));
    }

    /// <summary>The points of the target's hull line that no rock hides from this place, one bit each. Gas and ships never block a shot. rule: m7-space-battle §12.1</summary>
    private int ClearPoints(SpaceClass from, long x, long y, SpaceClass c, in Motion t)
    {
        int clear = 0;
        for (int i = 0; i < Sight.HullPoints.Length; i++)
        {
            var p = Sight.OnTarget(c, t, Sight.HullPoints[i]);
            if (Scene.Open(x, y, from.OverStoneMm, p.X, p.Y, c.OverStoneMm)) clear |= 1 << i;
        }
        return clear;
    }

    /// <summary>One battery against one ship, both where they are said to be: the right side, near enough, and a turret with a clear line.</summary>
    private bool Reaches(SpaceBattery b, SpaceClass c, in Motion m, GunArc arc, long gap, SpaceClass tc, in Motion t, int mount)
    {
        if (b.Arc != arc || gap > b.ReachMm) return false;
        var (x, y) = Mount(c.Turrets[mount], m);
        return ClearPoints(c, x, y, tc, t) != 0;
    }

    /// <summary>One of its shells now; a squadron fires with everything it has to the end (§14.1), a ship's is weaker with the hull it has lost, down to a shell that only bounces off a shield; stronger with an Admiral. rule: m7-space-battle §12.3, §12.6, §28.2</summary>
    private long Shot(SpaceShip s, SpaceBattery b) => Led(s.Side, s.Squadron != null ? b.ShotMilli : b.ShotMilli * SpaceDamage.Fire(Data.Params, SpaceDamage.HullRatio(s.Hull, s.Class)) / 1000);

    /// <summary>Within 45 degrees of straight astern of this ship. rule: m7-space-battle §12.10</summary>
    public static bool Behind(in Motion ship, in Motion from) =>
        Math.Abs(SpaceMath.Delta(ship.H, SpaceMath.Direction(from.Xmm - ship.Xmm, from.Ymm - ship.Ymm))) >= SpaceMath.HalfTurn - SpaceMath.QuarterTurn / 2;

    /// <summary>An armoured ship without a shield whose engines still run: CIWS from behind breaks them. rule: m7-space-battle §12.10</summary>
    private static bool Bare(SpaceShip t) => t.Class.Armoured && t.Shield == 0 && Math.Max(t.Struck, t.EngineHits) < SpaceDamage.Broken;

    /// <summary>
    /// What these shells are good for there: 3 they hurt it, 2 they are CIWS at its engines, 1 they are CIWS and only keep its shield from coming back, 0 they
    /// do nothing, and it does not fire. rule: m7-space-battle §11.7, §12.10
    /// </summary>
    private int Good(SpaceShip s, SpaceBattery b, SpaceShip t)
    {
        bool bites = b.Gun is GunKind.Ciws or GunKind.Cannon && Bare(t) && Behind(t.M, s.M);
        return SpaceDamage.Worth(Data.Weapon(b.Gun), Shot(s, b), t.Class, ShieldAgainst(s, t) > 0, bites) > 0 ? bites ? 2 : 3 : b.Gun == GunKind.Ciws ? 1 : 0;
    }

    private bool CanShoot(SpaceShip s, SpaceBattery b, int mount, SpaceShip t) => Seen(s.Side, t) && t.Side != s.Side && Good(s, b, t) > 0
        && Reaches(b, s.Class, s.M, ArcTo(s.Fighting, s.M, t.Fighting, t.M), Gap(s.Class, s.M, t.Class, t.M), t.Class, t.M, mount);

    /// <summary>
    /// For every enemy this ship's side sees now, and every one that has a mark where it was last seen: could the ship fire at it from this place with this heading, and could that enemy fire at it there if it stays
    /// where it is. The same sides, reach and clear line as in the fight; it changes nothing. rule: m7-space-battle §17.5
    /// </summary>
    public IReadOnlyList<FireLine> FireLines(int ship, long x, long y, int heading)
    {
        var s = _ships[ship];
        var there = new Motion { X = x * 1000, Y = y * 1000, H = SpaceMath.Wrap(heading) };
        var lines = new List<FireLine>();
        foreach (var e in _ships)
        {
            bool seen = Seen(s.Side, e);
            if (e.Side == s.Side || !seen && !(_marks[s.Side].Length > 0 && _marks[s.Side][e.Id].Shown)) continue;
            var t = seen ? e : Whole(e.Id, e.Class, _marks[s.Side][e.Id].M); // nothing is told of what has happened to it since
            var (with, hurts, glances, stop) = FireLine(s, there, t, t.M);
            var (back, hurtsBack, glancesBack, backStop) = FireLine(t, t.M, s, there);
            lines.Add(new FireLine(e.Id, with, hurts, back, hurtsBack) { LastSeen = !seen, OutStop = stop, BackStop = backStop, Glances = glances, GlancesBack = glancesBack });
        }
        return lines;
    }

    private (GunArc? With, bool Hurts, bool Glances, (long X, long Y)? Stop) FireLine(SpaceShip s, in Motion m, SpaceShip t, in Motion at)
    {
        var arc = ArcTo(s.Fighting, m, t.Fighting, at);
        long gap = Gap(s.Class, m, t.Class, at);
        bool any = false, hurts = false, behind = Behind(at, m), armour = t.Class.Armoured && t.Shield == 0;
        (long X, long Y)? stop = null;
        foreach (var b in s.Class.Batteries)
        {
            if (SpaceDamage.ShellsLeft(b.Shells, s.Hits(SpaceSystem.Weapons)) == 0) continue;
            if (stop == null && b.Arc == arc && gap <= b.ReachMm)
            {
                var (x, y) = Mount(s.Class.Turrets[b.Mounts[0]], m);
                stop = RockBetween(x, y, s.Class.OverStoneMm, at.Xmm, at.Ymm, t.Class.OverStoneMm) is { } r ? (r.X, r.Y) : null;
            }
            foreach (int mount in b.Mounts)
                if (Reaches(b, s.Class, m, arc, gap, t.Class, at, mount)) { any = true; hurts |= SpaceDamage.Worth(Data.Weapon(b.Gun), Shot(s, b), t.Class, t.Shield > 0, behind && Bare(t)) > 0; armour &= b.Gun == GunKind.Ciws; break; }
        }
        return (any ? arc : null, hurts, any && armour, any ? null : stop);
    }

    // ---- turns. rule: m7-space-battle §11.3 to §11.8

    /// <summary>The turns a battery still has: the last ones of the list fall silent first. rule: m7-space-battle §11.6</summary>
    internal static int[] TurnsLeft(SpaceBattery b, int weaponHits)
    {
        int left = SpaceDamage.ShellsLeft(b.Shells, weaponHits);
        var turns = new List<int>();
        foreach (int n in b.Turns) { if (left <= 0) break; turns.Add(Math.Min(n, left)); left -= n; }
        return turns.ToArray();
    }

    private void FireAll()
    {
        _fired = _inReach = false;
        if (Data.Params.RealShells) { GlideHulks(); Hulled.Fill(_units, Tick); }
        foreach (var s in _ships)
        {
            if (s.Gone) continue;
            for (int i = 0; i < s.Guns.Length; i++) Serve(s, i);
            if (Data.Params.RealShells) SeeWhoWaits(s);
        }
        foreach (var f in _fighters) if (f.Out) FireFighter(f);
        _silence = _fired || !_inReach ? 0 : _silence + 1;
        _longestSilence = Math.Max(_longestSilence, _silence);
    }

    private int Due(GunState g, SpaceBattery b, int ahead)
    {
        int k = g.Turn + ahead, n = g.Turns.Length;
        return Data.Params.VolleyFire ? g.Start + k / n * b.ReloadTicks : g.Start + k * b.ReloadTicks / n; // rule: m7-space-battle §11.3, §11.8
    }

    /// <summary>One battery in one tick: its next turrets swing to their targets, and fire when their turn has come.</summary>
    private void Serve(SpaceShip s, int i)
    {
        var b = s.Class.Batteries[i];
        var g = s.Guns[i];
        int hits = s.Hits(SpaceSystem.Weapons), aim = b.Gun == GunKind.Ciws ? Data.Params.AimTicksCiws : Data.Params.AimTicks;
        if (g.TurnsFor != hits)
        {
            Release(s, g, 0);
            bool before = g.TurnsFor >= 0 && g.Turns.Length > 0;
            g.Turns = TurnsLeft(b, hits); g.TurnsFor = hits;
            // the turns that are left spread out evenly again, from the last one on
            if (before && g.Turns.Length > 0 && g.LastFired >= 0) { g.Start = g.LastFired; g.Turn = Data.Params.VolleyFire ? g.Turns.Length : 1; }
        }
        if (g.Turns.Length == 0) return;
        for (int k = 0; k < g.Booked.Count; k++)
            if (!CanShoot(s, b, g.Booked[k].Mount, _units[g.Booked[k].Target])) { Release(s, g, k); break; }
        while (Due(g, b, g.Booked.Count) - aim <= Tick && Tick >= g.LookAt)
        {
            if (!Book(s, i, b, g)) { if (s.HeldAt == Tick && FliesFree(s, b)) g.LookAt = Tick + LooksAgainTicks; break; }
            var first = s.Turrets[g.Booked[0].Mount];
            // it was silent: no turn is saved up. The next one comes as soon as the turret is on its target. rule: m7-space-battle §11.4
            if (g.Booked.Count == 1) Shift(g, b, Math.Max(Tick, first.Since + aim));
        }
        while (g.Booked.Count > 0 && Due(g, b, 0) <= Tick)
        {
            var (mount, target) = g.Booked[0];
            if (s.Turrets[mount].Since + aim > Tick) break;
            if (HoldsFire(s, b, g)) break;
            Shift(g, b, Tick);
            Fire(s, b, mount, _units[target], g.Turns[g.Turn % g.Turns.Length]);
            s.Turrets[mount].FiredAt = Tick;
            g.LastFired = Tick;
            g.Turn++;
            Release(s, g, 0, 1);
        }
        _inReach |= g.Booked.Count > 0;
    }

    /// <summary>The next turn comes no sooner than this; all later ones move with it.</summary>
    private void Shift(GunState g, SpaceBattery b, int notBefore) => g.Start += Math.Max(0, notBefore - Due(g, b, 0));

    private static void Release(SpaceShip s, GunState g, int from, int count = int.MaxValue)
    {
        for (int k = from; k < g.Booked.Count && k - from < count; k++) { ref var t = ref s.Turrets[g.Booked[k].Mount]; if (--t.Bookings == 0) t.For = -1; }
        g.Booked.RemoveRange(from, Math.Min(count, g.Booked.Count - from));
    }

    /// <summary>
    /// The next turret in the list that is free and has a target swings to it. One that swings for another side is passed over. rule: m7-space-battle §11.5
    /// </summary>
    private bool Book(SpaceShip s, int i, SpaceBattery b, GunState g)
    {
        for (int k = 0; k < b.Mounts.Length; k++)
        {
            int slot = (g.Next + k) % b.Mounts.Length, mount = b.Mounts[slot];
            ref var t = ref s.Turrets[mount];
            if (t.For >= 0 && t.For != i) continue;
            int target = Pick(s, b, g, mount);
            if (target < 0 || t.For == i && t.Target != target) continue;
            // a turret that has long been silent has swung home
            if (t.Target != target || Tick - Math.Max(t.FiredAt, t.Since) > b.ReloadTicks + Data.Params.AimTicks)
            {
                if (t.Target != target && FliesFree(s, b)) t.Aim = _rng.NextInt(-AimsWithin, AimsWithin); // rule: m7-space-battle §12.15
                t.Target = target; t.Since = Tick;
                Tell(new TurretAims(Tick, s.Id, s.Class.Turrets[mount].Id, target), Seers(s));
            }
            t.For = i; t.Bookings++;
            g.Next = slot + 1;
            if (g.Target != target) { g.Target = target; g.TargetSince = Tick; }
            g.Booked.Add((mount, target));
            return true;
        }
        return false;
    }

    /// <summary>
    /// Who gets shot at: the ordered target, the target of the last turn for a while, then the best score. A passive ship fires at its ordered target only.
    /// CIWS that only strikes a shield or armour goes to another ship that it can hurt. rule: m7-space-battle §11.7, §9
    /// </summary>
    private int Pick(SpaceShip s, SpaceBattery b, GunState g, int mount)
    {
        if (b.Gun == GunKind.Ciws && s.Behaviour != SpaceBehaviour.Passive && Raider(s, b, g, mount) is >= 0 and var raider) return raider;
        int ordered = s.Order is { Kind: SpaceOrderKind.Attack } o && CanFire(s, b, mount, _ships[o.Target]) ? o.Target : -1;
        if (s.Behaviour == SpaceBehaviour.Passive || ordered >= 0 && Good(s, b, _ships[ordered]) > 1) return ordered;
        int kept = g.Target >= 0 && Tick - g.TargetSince < Data.Params.KeepTargetTicks && CanFire(s, b, mount, _units[g.Target]) ? g.Target : -1;
        if (kept >= 0 && Good(s, b, _units[kept]) > 1 && kept < _ships.Length) return kept;
        var best = (Good: 0, Score: 0L, Bare: false, Near: long.MinValue, Id: -1);
        foreach (var e in _ships)
        {
            if (!CanFire(s, b, mount, e)) continue;
            long gap = Gap(s.Class, s.M, e.Class, e.M);
            long threat = SpaceDamage.Threat(Data, e.Fighting, _ships.Where(x => !x.Gone && x.Side == s.Side).Select(x => x.Fighting));
            int good = Good(s, b, e);
            var it = (good, SpaceDamage.Score(Data, threat, SpaceDamage.PerSecond(Data, s.Fighting, b.Arc, e.Fighting, gap, good == 2, ShotLine.Of(s.M, e.M, gap)), e.Fighting), good == 1 && e.Shield == 0, good == 1 ? -gap : 0, e.Id);
            if (best.Id < 0 || (it.good, it.Item2, it.Item3, it.Item4).CompareTo((best.Good, best.Score, best.Bare, best.Near)) > 0) best = it;
        }
        // heavy guns take a squadron only when no ship is in reach. rule: m7-space-battle §14.9
        if (best.Id < 0 && ordered < 0 && b.Gun == GunKind.Heavy) return _fighters.Where(f => CanFire(s, b, mount, f)).MinBy(f => Apart(s.M, f.M))?.Id ?? -1;
        // a target that this gun really hurts comes first, whoever it is; with none of them in reach it helps on the ship's own target, then stays on the one it had, and only
        // then takes the best of those it can do no more than keep the shield down of. rule: m7-space-battle §12.10
        return best.Good > 1 ? best.Id : ordered >= 0 ? ordered : kept >= 0 ? kept : best.Id;
    }

    /// <summary>
    /// The squadron that CIWS takes before any ship: the one it is on, then one that flies at this ship, one that flies at a friend within its reach, and the nearest; -1 = none
    /// is in reach. Which one flies at whom is what everybody can see: where its nose points. rule: m7-space-battle §11.7, §14.9
    /// </summary>
    private int Raider(SpaceShip s, SpaceBattery b, GunState g, int mount)
    {
        if (_fighters.Length == 0) return -1;
        if (g.Target >= _ships.Length && Tick - g.TargetSince < Data.Params.KeepTargetTicks && CanShoot(s, b, mount, _units[g.Target])) return g.Target;
        bool At(SpaceShip f, SpaceShip x) => Math.Abs(SpaceMath.Delta(f.M.H, SpaceMath.Direction(x.M.Xmm - f.M.Xmm, x.M.Ymm - f.M.Ymm))) <= FliesAt;
        var friends = _ships.Where(x => x != s && !x.Gone && x.Side == s.Side && Gap(s.Class, s.M, x.Class, x.M) <= b.ReachMm).ToList();
        return _fighters.Where(f => f.Out && CanShoot(s, b, mount, f)).OrderBy(f => At(f, s) ? 0 : friends.Any(x => At(f, x)) ? 1 : 2).ThenBy(f => Apart(s.M, f.M)).FirstOrDefault()?.Id ?? -1;
    }

    // ---- shells. rule: m7-space-battle §12.3, §12.4

    /// <summary>Metres a second; 0 = it lands in the tick in which it leaves. rule: m7-space-battle §12.4, §14.7, §14.9</summary>
    private long SpeedOf(GunKind gun) => gun switch
    {
        GunKind.Heavy => Data.Params.ShellSpeedMps, GunKind.Ciws or GunKind.Cannon => Data.Params.CiwsSpeedMps, GunKind.Torpedo => Data.Params.TorpedoSpeedMps, _ => 0,
    };

    /// <summary>How long a shell flies to this place on a ship that keeps its speed and its heading, and where the place is then. rule: m7-space-battle §12.4</summary>
    private static (int Ticks, long X, long Y) Lead(long x, long y, long atX, long atY, in Motion m, long speed)
    {
        int ticks = 0;
        long toX = atX, toY = atY;
        if (speed > 0)
            for (int round = 0; round < 3; round++) // the way to where it is, then twice to where it will be
            {
                ticks = (int)Math.Max(1, (SpaceMath.Length(toX - x, toY - y) + speed * 100 - 1) / (speed * 100));
                if (round < 2) { toX = atX + m.VX * ticks / 1000; toY = atY + m.VY * ticks / 1000; }
            }
        return (ticks, toX, toY);
    }

    private void Fire(SpaceShip s, SpaceBattery b, int mount, SpaceShip t, int shells)
    {
        if (FliesFree(s, b)) { FireFree(s, b, mount, t, shells); return; }
        var p = Data.Params;
        var (x, y) = Mount(s.Class.Turrets[mount], s.M);
        int clear = ClearPoints(s.Class, x, y, t.Class, t.M), points = System.Numerics.BitOperations.PopCount((uint)clear);
        uint hits = points == 0 ? 0 : Data.Weapon(b.Gun).Threshold(t.Class.Size); // no place on its hull in the clear: every shell goes wide
        var shots = ImmutableArray.CreateBuilder<SpaceShot>(shells);
        for (int k = 0; k < shells; k++)
        {
            // rule: m7-space-battle §Random draws: hit or miss, then the place
            if (_rng.NextUInt() < hits)
            {
                int draw = _rng.NextInt(0, points * (2 * HitSpread + 1) - 1), nth = draw / (2 * HitSpread + 1), at = 0;
                for (int i = 0; i < Sight.HullPoints.Length; i++) if ((clear >> i & 1) != 0 && nth-- == 0) at = Sight.HullPoints[i];
                int along = at + draw % (2 * HitSpread + 1) - HitSpread;
                var spot = Sight.OnTarget(t.Class, t.M, along);
                bool glances = SpaceDamage.CanGlance(Data.Weapon(b.Gun), t.Class) && _rng.NextInt(0, 99) < t.Class.GlancePercent; // drawn now: it does not matter in which order they land. rule: m7-space-battle §12.11
                shots.Add(new SpaceShot(true, Scene.Open(x, y, s.Class.OverStoneMm, spot.X, spot.Y, t.Class.OverStoneMm) ? along : at, 0, glances));
                s.Tally.Hit++;
            }
            else
            {
                int wide = p.MissMaxM - p.MissMinM + 1, draw = _rng.NextInt(0, 2 * wide - 1);
                shots.Add(new SpaceShot(false, 0, draw < wide ? p.MissMinM + draw : -(p.MissMinM + draw - wide)));
            }
        }
        s.Tally.Fired += shells;
        // the damage is fixed now, from the shooter's hull. rule: m7-space-battle §12.3
        var (ticks, toX, toY) = Lead(x, y, t.M.Xmm, t.M.Ymm, t.M, SpeedOf(b.Gun));
        var salvo = new Salvo(++_salvos, s.Id, b.Gun, t.Id, x, y, Tick + ticks, Shot(s, b), shots.ToImmutable(), s.M);
        (ticks > 0 ? _inAir : _atOnce).Add(salvo);
        TellFired(s, t, new TurnFired(Tick, salvo.N, s.Id, b.Gun, b.Arc, s.Class.Turrets[mount].Id, t.Id, Tick, x, y, salvo.Land, toX, toY, salvo.Shots));
    }

    private void TellFired(SpaceShip s, SpaceShip t, TurnFired e)
    {
        _fired = true;
        if (FirstShot[s.Side] < 0) FirstShot[s.Side] = Tick;
        if (!Data.Weapon(e.Gun).Light && t.Squadron == null) StartToWarm(s);
        s.FiredUntil = Tick + Data.Params.RevealTicks; // rule: m7-space-battle §13.5
        NoteShot(s, t, e.Gun);
        int seers = Seers(s), other = Bit(1 - s.Side);
        Tell(e, seers);
        // the other side does not see who fires: it sees the shells from where they come into its sight. rule: m7-space-battle §16.7
        if ((seers & other) == 0) Tell(Unseen(e, 1 - s.Side), other);
    }

    private TurnFired Unseen(TurnFired e, int side)
    {
        if (!e.Ways.IsEmpty) return UnseenWays(e, side);
        const int parts = 40;
        int n = e.Land > e.Tick ? e.Land - e.Tick : parts;
        for (int k = 1; k < n; k++)
        {
            long x = e.FromX + (e.ToX - e.FromX) * k / n, y = e.FromY + (e.ToY - e.FromY) * k / n;
            foreach (var s in _units)
                if (s.Out && s.Side == side && Sight.Sees(Sight.From(s.Class, s.M.Xmm, s.M.Ymm), x, y)) return e with { Ship = -1, Mount = "", FromTick = e.Land > e.Tick ? e.Tick + k : e.Tick, FromX = x, FromY = y };
        }
        return e with { Ship = -1, Mount = "", FromTick = e.Land, FromX = e.ToX, FromY = e.ToY };
    }

    // ---- landing and damage. rule: m7-space-battle §12.5 to §12.9, §Tick order 6 and 7

    private void LandAll()
    {
        foreach (var v in _inAir) if (v.Land == Tick) Land(v); // in order of their numbers
        _inAir.RemoveAll(v => v.Land == Tick);
        foreach (var v in _atOnce) Land(v);
        _atOnce.Clear();
        FlyShells();
    }

    /// <summary>What the shells of one turn have done to one hull in this tick, thousandths of a point. Open: its shield does not count for them. rule: m7-space-battle §14.16</summary>
    private struct Toll { public bool Open; public int Hits, Bounced, Glanced; public long Shield, Hull, Engines; }

    private void Land(Salvo v)
    {
        SpaceShip t = _units[v.Target], by = _units[v.Shooter];
        int who = Bit(by.Side) | Bit(t.Side) | TruthOnly;
        int struck = v.Shots.Count(q => q.Hit);
        if (!t.Out) { by.Tally.OnWreck += struck; Tell(new TurnLanded(Tick, v.N, v.Target, ShellEnd.Gone, 0, 0, 0, 0, -1, 0, 0), who); return; }
        var toll = new Toll { Open = by.Squadron != null && Uncovered(t, null) };
        int rock = -1;
        long atX = 0, atY = 0;
        foreach (var q in v.Shots)
        {
            if (!q.Hit) continue;
            var spot = Sight.OnTarget(t.Class, t.M, q.Along);
            if (RockBetween(v.FromX, v.FromY, by.Class.OverStoneMm, spot.X, spot.Y, t.Class.OverStoneMm) is { } r) { rock = r.Rock; atX = r.X; atY = r.Y; by.Tally.TakenByRock++; continue; }
            Meets(by, t, v.Gun, v.Damage, q.Along, q.Glances, Behind(t.M, v.By), ref toll);
        }
        Reckon(by, t, toll, true);
        var end = toll.Hits == 0 ? rock >= 0 ? ShellEnd.Rock : ShellEnd.Missed : EndOf(toll, t);
        Tell(new TurnLanded(Tick, v.N, v.Target, end, toll.Hits, toll.Shield, toll.Hull, toll.Bounced, rock, atX, atY, toll.Glanced), who);
    }

    /// <summary>One shell on a hull, that struck it so many thousandths of its length ahead of the middle. rule: m7-space-battle §12.6, §12.10, §12.11</summary>
    private void Meets(SpaceShip by, SpaceShip t, GunKind gun, long damage, int along, bool glances, bool fromBehind, ref Toll toll)
    {
        var w = Data.Weapon(gun);
        toll.Hits++;
        var (sh, hu, off) = t.Squadron != null ? SpaceDamage.StrikeFighter(w, damage, SpaceDamage.Percent(Data.Params, gun, true), by.Class.Maneuver, t.Class, t.Shield)
            : SpaceDamage.Strike(w, damage, SpaceDamage.Percent(Data.Params, gun), t.Class, toll.Open ? 0 : t.Shield);
        if (off) { toll.Bounced++; by.Tally.Bounced++; return; }
        if (sh > 0)
        {
            t.Shield -= sh; toll.Shield += sh;
            if (t.Shield == 0 && t.ShieldUp) { t.ShieldUp = false; if (by.Side != t.Side) { by.Tally.ShieldsBroken++; _shieldBy[t.Id] = by.Id; } Tell(new ShieldChanged(Tick, t.Id, false), Seers(t)); }
        }
        if (w.Light && t.Class.Armoured)
        {
            // nothing for the hull; from behind its engines feel it. rule: m7-space-battle §12.10
            if (!Bare(t) || !fromBehind) return;
            toll.Engines += hu; t.EngineBite += hu;
            for (long one = Data.Params.EngineBitePoints * 1000L; t.EngineBite >= one; t.EngineBite -= one) Break(t, SpaceSystem.Engines, by);
            return;
        }
        if (glances && hu > 0 && !fromBehind) { toll.Glanced++; return; } // rule: m7-space-battle §12.11
        toll.Hull += hu; t.LastWound = along;
        if (t.LastBy < 0 && t.Hull - t.HullLost > 0 && t.Hull - t.HullLost - hu <= 0) t.LastBy = by.Id; // the shell that finished it
        t.HullLost += hu;
    }

    /// <summary>What these shells did to it goes into the books. Meant: they were aimed at it; a stray that finds a hidden ship hurts it and does not wake it. rule: m7-space-battle §12.5, §24.7</summary>
    private void Reckon(SpaceShip by, SpaceShip t, in Toll toll, bool meant)
    {
        if (toll.Hits > 0) t.LastHit = Tick;
        if (toll.Hits > 0 && meant && Data.Params.QuietEnds && t.Squadron == null && t.Behaviour == SpaceBehaviour.Passive && !t.StaysQuiet && t.Hull > t.HullLost) Take(t, SpaceOrder.Behave(t.Id, SpaceBehaviour.Defensive), true); // it is found, and fires back. rule: m7-space-battle §24.7
        if (toll.Shield + toll.Hull > 0) { t.HurtBy = by.Id; StartToWarm(t); }
        t.ShieldLost += toll.Shield;
        t.Tally.ShieldTaken += toll.Shield; t.Tally.HullTaken += toll.Hull;
        if (toll.Hull > 0) NoteBlow(by, t, toll.Hull);
        by.Tally.ShieldDone += toll.Shield; by.Tally.HullDone += toll.Hull;
        if (by.Side != t.Side) NoteHarm(by, t.Side, toll.Shield + toll.Hull); // rule: m7-space-battle §17.7
    }

    /// <summary>How the shells that struck it ended; a hit too weak to count is still a hit.</summary>
    private static ShellEnd EndOf(in Toll toll, SpaceShip t) =>
        toll.Hull > 0 ? ShellEnd.Hull : toll.Engines > 0 ? ShellEnd.Engines : toll.Shield > 0 ? ShellEnd.Shield : toll.Bounced > 0 ? ShellEnd.Bounced : t.Class.Armoured ? ShellEnd.Armour : ShellEnd.Hull;

    /// <summary>The rock that stands on this line, and where the line meets it.</summary>
    private (int Rock, long X, long Y)? RockBetween(long ax, long ay, int overA, long bx, long by, int overB)
    {
        if (Scene.Open(ax, ay, overA, bx, by, overB)) return null;
        return FirstRock(ax, ay, bx, by, overA, bx, by, overB);
    }

    /// <summary>The first rock on this line. The stones that the shooter, at the beginning of the line, or its target, at (tx, ty), is above do not count. rule: m7-space-battle §12.1</summary>
    private (int Rock, long X, long Y)? FirstRock(long ax, long ay, long bx, long by, int overA, long tx, long ty, int overT)
    {
        long dx = bx - ax, dy = by - ay, d = Math.Max(1, SpaceMath.Length(dx, dy)), near = long.MaxValue;
        int rock = -1;
        foreach (var r in Scene.Rocks)
            foreach (var c in r.Circles)
            {
                long ex = c.X - ax, ey = c.Y - ay, ahead = (dx * ex + dy * ey) / d, beside = Math.Abs(dx * ey - dy * ex) / d;
                if (ahead <= 0 || beside >= c.R || SpaceScene.Above(ax, ay, overA, c, r.LengthMm) || SpaceScene.Above(tx, ty, overT, c, r.LengthMm)) continue;
                long at = Math.Max(0, ahead - SpaceMath.Root(c.R * c.R - beside * beside));
                if (at < d && at < near) { near = at; rock = r.Id; }
            }
        return rock < 0 ? null : (rock, ax + dx * near / d, ay + dy * near / d);
    }

    /// <summary>Hull off, rolls for the systems, then deaths: nobody dies before every shell of the tick has landed. rule: m7-space-battle §12.8, §12.9</summary>
    private void CountDamage()
    {
        var b = Rolls;
        foreach (var s in _units)
        {
            if (s.Gone || s.ShieldLost == 0 && s.HullLost == 0) continue;
            s.Hull -= s.HullLost;
            if (!s.Torn && s.HullLost > 0 && 3 * s.Hull < 2 * s.Class.HullMilli) (s.Torn, s.Wound) = (true, s.LastWound); // rule: m7-space-battle §33.5
            if (s.Squadron != null) { s.ShieldLost = s.HullLost = 0; continue; } // nothing breaks in a squadron. rule: m7-space-battle §14.1
            if (s.ShieldLost > 0)
            {
                // today's roll for the shield generator: the damage in percent of the full shield, 1 at least
                long roll = _rng.NextInt(0, b.ShieldSides - 1);
                if (roll < 1 || roll * s.Class.ShieldMilli < 100 * s.ShieldLost) Break(s, SpaceSystem.ShieldGen, _units[s.HurtBy]);
            }
            s.HullSinceRoll += s.HullLost; if (s.HullLost > 0) s.LostHullAt = Tick;
            long step = Math.Max(1, s.Class.HullMilli * Data.Params.SystemRollHullPercent / 100);
            for (; s.Hull > 0 && s.HullSinceRoll >= step; s.HullSinceRoll -= step)
            {
                if (Breaks(_rng.NextInt(0, b.HullSides - 1) + Data.Params.SystemRollHullPercent) is { } what) Break(s, what, _units[s.HurtBy]);
            }
            s.ShieldLost = s.HullLost = 0;
        }
        foreach (var s in _units) if (!s.Gone && s.Hull <= 0) Die(s);
    }

    /// <summary>Today's roll, from the older battle's own numbers.</summary>
    private static readonly (int ShieldSides, int HullSides, int Above, int ShieldGen, int Weapons, int HoldBeam, int Engines) Rolls = TodaysRolls();

    internal static int HullSides => Rolls.HullSides;
    /// <summary>What breaks with this score; null = nothing.</summary>
    internal static SpaceSystem? Breaks(long score) => score <= Rolls.Above ? null : score <= Rolls.ShieldGen ? SpaceSystem.ShieldGen : score <= Rolls.Weapons ? SpaceSystem.Weapons : score <= Rolls.HoldBeam ? SpaceSystem.HoldBeam : score <= Rolls.Engines ? SpaceSystem.Engines : SpaceSystem.Jump;

    private static (int, int, int, int, int, int, int) TodaysRolls()
    {
        var b = new Battle.BattleParams(); var n = new Battle.NewBattleParams();
        return (n.ShieldRollSides, n.HullRollSides, b.SubsystemScoreAbove, b.ShieldGeneratorUpTo, b.WeaponsUpTo, b.HoldBeamUpTo, b.SubLightUpTo);
    }

    private void Break(SpaceShip s, SpaceSystem what, SpaceShip by)
    {
        // engine damage counts from the next tick on: the tick that runs has been flown
        int now = what == SpaceSystem.Engines ? Math.Max(s.Struck, s.EngineHits) : s.Hits(what);
        if (now >= SpaceDamage.Broken) return;
        now++;
        if (what == SpaceSystem.Engines) s.Struck = now; else s.Systems[(int)what] = now;
        if (what == SpaceSystem.Engines) { by.Tally.EngineHits++; NoteEngineHit(by, s); }
        for (int side = 0; side < 2; side++) if (Seen(side, s)) Tell(new SystemHit(Tick, s.Id, what, now, Seen(side, by) ? by.Id : -1), Bit(side));
        Tell(new SystemHit(Tick, s.Id, what, now, by.Id), TruthOnly);
    }

    private void Die(SpaceShip s)
    {
        s.Tally.GoneAt = Tick;
        if (s.LastBy >= 0 && _units[s.LastBy].Side != s.Side) _units[s.LastBy].Tally.Kills++;
        // both sides hear of it when they see it, or when their own shell did it; an unseen killer stays unknown
        var by = s.LastBy < 0 ? null : _units[s.LastBy];
        int broke = s.Squadron == null ? OldWreck.Breaks(s.Class, s.Wound) : 0;
        s.Rest = Resting(s.M);
        if (Data.Params.RealShells && s.Squadron == null) (s.Hulk, s.HulkTill) = (s.M, Tick + BurnTicks(s.Class.LengthMm)); // rule: m7-space-battle §12.15
        for (int side = 0; side < 2; side++)
            if (Seen(side, s) || by?.Side == side) { s.GoneFor |= Bit(side); Tell(new ShipDestroyed(Tick, s.Id, by != null && Seen(side, by) ? by.Id : -1) { BreakM = broke }, Bit(side)); _marks[side][s.Id] = default; }
        Tell(new ShipDestroyed(Tick, s.Id, s.LastBy) { BreakM = broke }, TruthOnly);
        foreach (var x in _ships)
        {
            if (x == s || x.Gone || x.Order is not { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort } o || o.Target != s.Id) continue;
            if (x.Side == s.Side || Seen(x.Side, s) || by?.Side == x.Side) EndOrder(x, "gone"); // else it goes on looking for it
        }
        foreach (var f in _fighters)
            if (f != s && !f.Gone && Means(f, s) && (f.Side == s.Side || Seen(f.Side, s) || by?.Side == f.Side)) OrderOver(f, "gone", s);
        DropOrder(s);
        s.Gone = true; s.SeenBy = 0; s.Thrust = Thrust.None; s.M.VX = s.M.VY = 0; s.M.W = 0;
        if (s.Squadron == null) { LoseHangar(s); MakesRoom(s); }
    }

    private int ShieldPause => Data.Params.VolleyFire ? Data.Params.ShieldPauseVolleyTicks : Data.Params.ShieldPauseTicks;

    /// <summary>The tick in which a shield that is down begins to come back when nothing hits the ship before; -1 while it is up, and when it never will. rule: m7-space-battle §12.7, §17.2</summary>
    private int ShieldBackAt(SpaceShip s) => s.Gone || s.Shield > 0 || SpaceDamage.ShieldCap(s.Class, s.Hull) == 0 || SpaceDamage.Regain(s.Class, s.Hull, s.Hits(SpaceSystem.ShieldGen)) == 0 ? -1
        : Cold(s) ? s.WarmAt < 0 ? -1 : (Tick / SecondTicks + 1) * SecondTicks : (Math.Max(Tick, s.LastHit + ShieldPause) + SecondTicks - 1) / SecondTicks * SecondTicks;

    /// <summary>It came out of the Deep and its shield is not warm yet. rule: m7-space-battle §12.12</summary>
    private static bool Cold(SpaceShip s) => s.WarmAt != 0;

    /// <summary>A ship gets warm by fighting: with its first turn of a main gun at a ship, or the first shell that does it harm. Not by firing at squadrons: scouts would warm up a fleet that waits. rule: m7-space-battle §12.12</summary>
    private void StartToWarm(SpaceShip s) { if (s.WarmAt < 0) s.WarmAt = Tick + Data.Params.ColdShieldTicks; }

    /// <summary>A shield that warms up under fire comes and goes with every shell. It counts as up, and its fall is told, from this share of the full one on. rule: m7-space-battle §12.12</summary>
    private const int ColdUpPercent = 25;

    /// <summary>So much a cold shield has gained by itself up to this tick.</summary>
    private long Warmth(SpaceShip s, int tick)
    {
        int all = Data.Params.ColdShieldTicks;
        return s.WarmAt < 0 ? 0 : s.Class.ShieldMilli * (100 - Data.Params.ColdShieldPercent) / 100 * Math.Clamp(tick - s.WarmAt + all, 0, all) / all;
    }

    /// <summary>Every second a shield that nothing has hit for a while gains. rule: m7-space-battle §12.7, §Tick order 8</summary>
    private void RaiseShields()
    {
        if (Tick % SecondTicks != 0) return;
        int pause = ShieldPause;
        foreach (var s in _units)
        {
            if (s.Gone) continue;
            bool cold = Cold(s), broken = _shieldBy.ContainsKey(s.Id);
            long cap = SpaceDamage.ShieldCap(s.Class, s.Hull), was = s.Shield;
            if (was < cap && (cold || Tick - s.LastHit >= pause))
            {
                long gain = SpaceDamage.Regain(s.Class, s.Hull, s.Hits(SpaceSystem.ShieldGen));
                if (cold && gain > 0) gain = Warmth(s, Tick) - Warmth(s, Tick - SecondTicks);
                s.Shield = Math.Min(cap, was + gain);
            }
            if (s.WarmAt > 0 && Tick >= s.WarmAt) { s.WarmAt = 0; cold = false; }
            bool up = !s.ShieldUp && s.Shield > (cold ? s.Class.ShieldMilli * ColdUpPercent / 100 : 0);
            if (broken && s.Shield > was) NoteMended(s, s.Shield - was, up);
            if (!up) continue;
            s.ShieldUp = true;
            if (broken || !cold) Tell(new ShieldChanged(Tick, s.Id, true), Seers(s));
        }
    }

    /// <summary>The part of the state number that sight and guns add. rule: m7-space-battle §17.1</summary>
    private void AddFight(ref StateMark h, SpaceShip s)
    {
        h.Add(s.Hull); h.Add(s.Shield); h.Add(s.SeenBy); h.Add(s.InDeep ? 3 : s.Left ? 2 : s.Gone ? 1 : 0); h.Add(s.JumpAt); h.Add(s.ShownUntil); h.Add(s.FiredUntil); h.Add(s.LastHit); if (Data.Params.ShotToEndTicks > 0) h.Add(s.LostHullAt); h.Add(s.HullSinceRoll); h.Add(s.Struck); if (Cold(s)) h.Add(s.WarmAt);
        h.Add((int)s.Behaviour); h.Add(s.EngineBite); h.Add((s.OwnWill ? 1 : 0) + (s.Told ? 2 : 0) + (s.Attack.Lost ? 4 : 0) + (s.FightsOn ? 8 : 0) + (s.Returned ? 16 : 0) + (s.Waiting ? 32 : 0) + (s.StaysQuiet ? 64 : 0)); h.Add(s.Guarded ?? -1); h.Add(s.GhostAt); h.Add(s.BiggerAt); h.Add(s.Meant); if (s.Hunted >= 0) { h.Add(s.Hunted); h.Add(s.HuntedTill); } if (s.SentAt >= 0 && s.Side == Scene.Person) { h.Add(s.SentAt); h.Add(s.SentTo); } if (s.OutOf >= 0) { h.Add(s.OutOf); h.Add(s.OutSince); h.Add(s.OutBy); } if (s.LetGoOf >= 0) { h.Add(s.LetGoOf); h.Add(s.LetGoTill); } if (s.Covered >= 0) { h.Add(s.Covered); h.Add(s.CoveredTill); } h.Add(s.Attack.LastX); h.Add(s.Attack.LastY); h.Add(s.Attack.GiveUpAt);
        s.Attack.Threat?.AddTo(ref h); 
        foreach (int n in s.Systems) h.Add(n);
        foreach (var g in s.Guns)
        {
            h.Add(g.Start); h.Add(g.Turn); h.Add(g.Target); h.Add(g.TargetSince); h.Add(g.Next); h.Add(g.LastFired); h.Add(g.Booked.Count);
            foreach (var (mount, target) in g.Booked) { h.Add(mount); h.Add(target); }
        }
        foreach (var t in s.Turrets) { h.Add(t.Target); h.Add(t.Since); h.Add(t.For); h.Add(t.FiredAt); }
        for (int side = 0; side < 2; side++) { var m = _marks[side][s.Id]; h.Add(m.M); h.Add(m.Tick); h.Add((m.Shown ? 1 : 0) + (m.Known ? 2 : 0)); }
        if (s.Id > 0) return; // once for the whole battle
        h.Add(_couldHurt[0]); h.Add(_couldHurt[1]); h.Add(_couldMeet); h.Add(_salvos); h.Add(_inAir.Count);
        foreach (var v in _inAir)
        {
            h.Add(v.N); h.Add(v.Shooter); h.Add(v.Target); h.Add(v.FromX); h.Add(v.FromY); h.Add(v.Land); h.Add(v.Damage);
            foreach (var q in v.Shots) { h.Add(q.Hit ? 1 : 0); h.Add(q.Along); if (q.Glances) h.Add(1); }
        }
        if (Data.Params.RealShells) AddShells(ref h);
    }
}
