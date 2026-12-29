using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>This part: what a squadron shoots at, its torpedoes, and how it fights another one. rule: m7-space-battle §14.5 to §14.8</summary>
public sealed partial class SpaceBattle
{
    private const long LetGoMm = 3_500_000;         // a defender lets an enemy squadron go that is so far from its friend. rule: m7-space-battle §14.6
    private const long NextPreyMm = 4_000_000;      // its target is gone: it goes for the next of that kind so near. rule: m7-space-battle §14.5
    private const int FiresStillTicks = 100;        // a carrier fights with the ship that it fired at so long ago at most. rule: m7-space-battle §14.5
    private const int OnePrey = 2;                  // so many defenders go for the same squadron. rule: m7-space-battle §14.6
    private const long TailMm = 800_000;            // an enemy so near behind it, and so near to straight behind: it breaks. rule: m7-space-battle §14.8
    private const int TailDegrees = 45 * SpaceMath.Degree;
    private const long ChaseMm = 400_000;           // behind its enemy it keeps this far off, at that one's speed
    private const int EvenTicks = 80, ApartTicks = 20; // two that have turned after each other for so long fly straight on for so long. rule: m7-space-battle §14.8

    // ---- fire. rule: m7-space-battle §14.7, §14.8

    private void FireFighter(SpaceShip f)
    {
        if (f.Squadron!.State != FighterState.Flying) return;
        DropTorpedoes(f);
        var aimed = f.Order is { Kind: SpaceOrderKind.Attack } o ? _units[o.Target] : f.Squadron.Prey >= 0 ? _units[f.Squadron.Prey] : null;
        for (int i = 0; i < f.Guns.Length; i++)
        {
            var b = f.Class.Batteries[i];
            var g = f.Guns[i];
            if (g.LastFired >= 0 && Tick - g.LastFired < b.ReloadTicks) continue;
            var t = aimed != null && InSights(f, b, aimed, b.ReachMm) ? aimed : f.Behaviour == SpaceBehaviour.Passive ? null
                : _units.Where(x => x.Side != f.Side && InSights(f, b, x, b.ReachMm)).OrderBy(x => x.Squadron == null).ThenBy(x => Apart(f.M, x.M)).FirstOrDefault();
            if (t == null) continue;
            Fire(f, b, 0, t, SpaceGuns.Burst);
            g.LastFired = Tick;
        }
    }

    /// <summary>Its side sees it, these shells hurt it now, it is near enough, and a point of its hull line that no rock hides lies nearly straight ahead.</summary>
    private bool InSights(SpaceShip f, SpaceBattery b, SpaceShip t, long reach)
    {
        if (!t.Out || !Seen(f.Side, t) || Good(f, b, t) == 0 || Gap(f.Class, f.M, t.Class, t.M) > reach) return false;
        var (x, y) = Mount(f.Class.Turrets[0], f.M);
        int clear = ClearPoints(f.Class, x, y, t.Class, t.M);
        for (int i = 0; i < Sight.HullPoints.Length; i++)
            if ((clear >> i & 1) != 0 && Sight.OnTarget(t.Class, t.M, Sight.HullPoints[i]) is var p && Math.Abs(SpaceMath.Delta(f.M.H, SpaceMath.Direction(p.X - x, p.Y - y))) <= Data.Params.FighterGunDegrees * SpaceMath.Degree) return true;
        return false;
    }

    /// <summary>
    /// On its run at a ship whose shield is down: all of them in pairs, the first so far off that the last leaves where it is still seen on its way for long enough.
    /// A shield that is as good as down does not stop them, the first pair takes what is left of it, and they aim from further out. rule: m7-space-battle §14.7, §14.17
    /// </summary>
    private void DropTorpedoes(SpaceShip f)
    {
        var w = f.Squadron!;
        if (w.Torpedoes == 0 || w.Run != Run.In || f.Order is not { Kind: SpaceOrderKind.Attack } o || _units[o.Target] is not { Squadron: null } t || ShieldAgainst(f, t) * 100 > (DecksWait ? t.Class.ShieldMilli * (long)Data.Params.WingGoInPercent : 0) || Tick - w.DroppedAt < Data.Params.TorpedoPairTicks) return;
        long last = Data.Params.TorpedoLastM * 1000L, first = last + f.Class.TopSpeed / 1000 * (Data.Params.TorpedoPairTicks * ((w.Torpedoes + 1) / SpaceGuns.TorpedoPair - 1) + 1 + (DecksWait ? Data.Params.TorpedoAimTicks : 0)); // a tick's flight more: it is never exactly there
        if (Gap(f.Class, f.M, t.Class, t.M) < last || !InSights(f, f.Class.Fighter!.Tube!, t, first)) return;
        int pair = Math.Min(SpaceGuns.TorpedoPair, w.Torpedoes);
        w.Torpedoes -= pair; w.DroppedAt = Tick;
        Fire(f, f.Class.Fighter.Tube!, 0, t, pair);
        Turn(f, w.State);
    }

    // ---- whom it goes for. rule: m7-space-battle §14.5, §14.6

    /// <summary>The enemy squadron it fights now, or null: the ordered one; or, when it defends a friend, one that has come near to that friend.</summary>
    private SpaceShip? Prey(SpaceShip f, SpaceShip? friend)
    {
        var w = f.Squadron!;
        bool Known(SpaceShip x) => x.Out && Seen(f.Side, x);
        if (f.Behaviour == SpaceBehaviour.Passive || friend == null) { w.Prey = -1; return null; }
        bool hunts = f.Behaviour == SpaceBehaviour.Aggressive && f.Order == null;
        if (w.Prey >= 0 && _units[w.Prey] is var now && Known(now) && (hunts || Apart(now.M, friend.M) <= LetGoMm || Helps(f) && Beside(f.Side, now, LetGoMm))) return now;
        // a bomber that guards a ship keeps out of dogfights: it only turns on one that is after it. rule: m7-space-battle §14.6
        bool shy = !hunts && f.Class.Fighter!.Bomber;
        w.Prey = _fighters.Where(x => x.Side != f.Side && Known(x) && (!shy || After(x, f)) && (hunts || Apart(x.M, friend.M) <= Data.Params.DefendReachM * 1000L)
                && _fighters.Count(q => q != f && !q.Gone && q.Side == f.Side && q.Squadron!.Prey == x.Id) < OnePrey)
            .OrderByDescending(x => x.Class.Fighter!.Bomber).ThenBy(x => Apart(f.M, x.M)).FirstOrDefault()?.Id ?? -1;
        // nobody comes for the one it guards: it helps the ship beside it that bombers are at. rule: m7-space-battle §14.6
        if (w.Prey < 0 && Helps(f)) w.Prey = _fighters.Where(x => x.Side != f.Side && Known(x) && x.Class.Fighter!.Bomber && Apart(f.M, x.M) <= Data.Params.HelpReachM * 1000L && Beside(f.Side, x, Data.Params.DefendReachM * 1000L)
                && _fighters.Count(q => q != f && !q.Gone && q.Side == f.Side && q.Squadron!.Prey == x.Id) < OnePrey).OrderBy(x => Apart(f.M, x.M)).ThenBy(x => x.Id).FirstOrDefault()?.Id ?? -1;
        return w.Prey < 0 ? null : _units[w.Prey];
    }

    /// <summary>A dogfighter that nobody has told anything: it guards its carrier, and helps whoever is beside it.</summary>
    private bool Helps(SpaceShip f) => Data.Params.HelpReachM > 0 && f.Order == null && !f.Class.Fighter!.Bomber;
    /// <summary>A squadron is so near to one of the ships of a side.</summary>
    private bool Beside(int side, SpaceShip x, long far) => _ships.Any(s => !s.Gone && s.Out && s.Side == side && Apart(s.M, x.M) <= far);

    private static bool After(SpaceShip x, SpaceShip f) => x.Squadron!.Prey == f.Id || x.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == f.Id;

    /// <summary>
    /// Two squadrons after each other: to where the other one will be, and slow when it has to turn far, so that it comes out behind it. With an enemy at its own tail it
    /// breaks to the side on which that one is. rule: m7-space-battle §14.8
    /// </summary>
    private Motion Duel(SpaceShip f, SpaceShip t, List<HullLine> hulls)
    {
        var w = f.Squadron!;
        long top = f.Class.TopSpeed;
        if (Tick < w.ApartUntil) return Ahead(f, f.M.H, top, hulls);
        if (w.Turned >= EvenTicks) { w.Turned = 0; w.ApartUntil = Tick + ApartTicks; return Ahead(f, f.M.H, top, hulls); }
        int stern = SpaceMath.Wrap((long)f.M.H + SpaceMath.HalfTurn);
        SpaceShip? tail = null;
        foreach (var e in _fighters)
            if (e.Side != f.Side && e.Out && Seen(f.Side, e) && Apart(f.M, e.M) is var near && near <= TailMm && (tail == null || near < Apart(f.M, tail.M))
                && Math.Abs(SpaceMath.Delta(stern, SpaceMath.Direction(e.M.Xmm - f.M.Xmm, e.M.Ymm - f.M.Ymm))) <= TailDegrees) tail = e;
        if (tail != null)
        {
            int side = SpaceMath.Delta(f.M.H, SpaceMath.Direction(tail.M.Xmm - f.M.Xmm, tail.M.Ymm - f.M.Ymm)) >= 0 ? 1 : -1;
            return Counted(Ahead(f, SpaceMath.Wrap(f.M.H + side * (long)SpaceMath.QuarterTurn), 0, hulls));
        }
        long d = Apart(f.M, t.M), ticks = d <= f.Class.LongReachMm ? d / (Data.Params.CiwsSpeedMps * 100L) : Math.Min(3 * SecondTicks, d * 1000 / top);
        long x = t.M.Xmm + t.M.VX / 1000 * ticks, y = t.M.Ymm + t.M.VY / 1000 * ticks;
        int off = Math.Abs(SpaceMath.Delta(f.M.H, SpaceMath.Direction(x - f.M.Xmm, y - f.M.Ymm)));
        long speed = off > SpaceMath.QuarterTurn / 2 ? 0 : d > 2 * ChaseMm ? top : t.M.Speed + (d - ChaseMm) * 1000 / (2 * SecondTicks);
        return Counted(Fly(f, x, y, speed, hulls, -1));

        Motion Counted(in Motion m)
        {
            // how long it has turned as tightly as it can without a break
            w.Turned = Math.Abs(m.W) >= f.Class.SwingRate ? w.Turned + 1 : 0;
            return m;
        }
    }

    private Motion Ahead(SpaceShip f, int heading, long speed, List<HullLine> hulls) =>
        Fly(f, f.M.Xmm + SpaceMath.Scale(ClearOfBowMm, SpaceMath.Sin(heading)), f.M.Ymm + SpaceMath.Scale(ClearOfBowMm, SpaceMath.Cos(heading)), speed, hulls, -1);

    /// <summary>What it has to do with this unit is over when that one is gone: its order, or what it means to do when it has been home.</summary>
    private static bool Means(SpaceShip f, SpaceShip t) => (f.Squadron!.Then ?? f.Order) is { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort } o && o.Target == t.Id;

    /// <summary>
    /// Its order is over: "gone" or "lost". After an attack it goes for the next one near it, else it defends its carrier. One that is on its way home for new torpedoes, or takes them aboard, does the same when it comes out again; a bomber with a deck stays there, ready, when there is no next one. rule: m7-space-battle §14.5, §14.17
    /// </summary>
    private void OrderOver(SpaceShip f, string why, SpaceShip t)
    {
        var w = f.Squadron!;
        bool later = w.Then != null, comes = f.Out || w.Leaves; // it goes home first; it is out or comes out
        var o = w.Then ?? f.Order!;
        bool stays = DecksWait && f.Class.Fighter!.Bomber && (later || !f.Out); // it was told to strike: from its deck it does, wherever a shield falls
        if (stays) { w.Then = null; w.Free = true; if (!f.Out) w.Leaves = false; }
        else if (later) w.Then = SpaceOrder.Launch(f.Id);
        if (!later) { f.Order = null; w.Run = Run.To; }
        Tell(new OrderEnded(Tick, o, why), Own(f));
        if (o.Kind != SpaceOrderKind.Attack || !comes || f.Behaviour == SpaceBehaviour.Passive) return;
        if (NextAfter(f, t) is not { } next) return;
        var on = SpaceOrder.Attack(f.Id, next.Id);
        Tell(new OrderTaken(Tick, on, false) { OwnWill = true }, Own(f));
        if (later) { w.Then = on; return; }
        bool own = w.Own;
        TakeFighter(f, on);
        w.Own = own; // who struck by its own will still does. rule: m7-space-battle §14.17
    }

    /// <summary>
    /// The next one for it when this target is gone, no further off than <see cref="NextPreyMm"/>. Dogfighters take the nearest of the same kind. Bombers stay in the fight of their carrier: the ship that it fights
    /// with, else the nearest big one; a small one, whose CIWS shoots them down, only when its side sees no big one at all. rule: m7-space-battle §14.5 (the Admiral, 2026-12-26 13:48)
    /// </summary>
    private SpaceShip? NextAfter(SpaceShip f, SpaceShip t)
    {
        var near = _units.Where(x => x != t && x.Out && x.Side != f.Side && x.Hull > 0 && Seen(f.Side, x) && x.Squadron == null == (t.Squadron == null) && Apart(f.M, x.M) <= NextPreyMm).OrderBy(x => Apart(f.M, x.M)).ToList();
        if (t.Squadron != null || !f.Class.Fighter!.Bomber) return near.FirstOrDefault();
        int with = f.Squadron!.Carrier is >= 0 and var home ? FightsWith(_ships[home], t) : -1; // some come from a planet
        return near.Find(x => !x.Class.Small && x.Id == with) ?? near.Find(x => !x.Class.Small)
            ?? (_ships.Any(x => x != t && x.Out && x.Side != f.Side && x.Hull > 0 && !x.Class.Small && Seen(f.Side, x)) ? null : near.FirstOrDefault());
    }

    /// <summary>The enemy that this ship fights with: the one it was told to attack, else the one that most of its big guns fired at in the last seconds; -1 = none, or it is gone itself. rule: m7-space-battle §14.5</summary>
    private int FightsWith(SpaceShip s, SpaceShip not)
    {
        if (s.Gone) return -1;
        if (s.Order is { Kind: SpaceOrderKind.Attack } o && o.Target != not.Id) return o.Target;
        return s.Guns.Select((g, i) => (g.Target, Shells: s.Class.Batteries[i].Shells, Fires: !Data.Weapon(s.Class.Batteries[i].Gun).Light && g.Target >= 0 && g.Target != not.Id && g.LastFired >= 0 && Tick - g.LastFired <= FiresStillTicks))
            .Where(g => g.Fires).GroupBy(g => g.Target).OrderByDescending(g => g.Sum(x => x.Shells)).ThenBy(g => g.Key).Select(g => g.Key).FirstOrDefault(-1);
    }
}
