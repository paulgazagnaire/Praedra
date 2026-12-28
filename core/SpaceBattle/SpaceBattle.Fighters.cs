using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>Where a squadron is. Aboard and Rearming: in its carrier; the others: on the field. rule: m7-space-battle §14.3</summary>
public enum FighterState { Aboard, Rearming, Launching, Flying, Docking }

/// <summary>An attack on a ship is made of runs: to the place where the first one begins, in, past it and out, and in again. rule: m7-space-battle §14.7</summary>
internal enum Run { To, In, Out }

/// <summary>What only a squadron remembers. rule: m7-space-battle §14</summary>
internal sealed class SquadronState
{
    public int Carrier;         // the ship it belongs to, -1 = none
    public FighterState State;
    public int Torpedoes;
    public int ReadyAt = -1;    // rearming: the tick in which it has its torpedoes again
    public int SeenOff;         // the sides that saw its ship when it last started from there: they know whose it is. rule: §17.7
    public bool Leaves;         // it comes out as soon as it is ready and the bay is free
    public int Side = 1;        // to which side it can turn away. rule: §14.2
    public int Round;           // on which side it passes what stands in its way, 0 = nothing does
    public int Leg;             // of the places of a Move: the next one
    public SpaceOrder? Then;   // the order it got while it flew in: it comes out again for that one
    public int Way = NoWay;     // on its way home: from which side it comes in, an angle from the heading of the ship on which it lands. rule: §14.3
    public const int NoWay = int.MinValue;
    public int Tries;           // on its way home: so many ticks near its ship, or near the place where it turns in, without being in. rule: §14.3
    public int Berth = -1;      // without a carrier of its own: the ship on which it is going to land, that place is kept for it. rule: §14.18
    public bool Lined;          // on its way home: it has been ahead of the bow and flies in now
    public Run Run;             // where it is in its attack on a ship. rule: §14.7
    public int From;            // attack: the direction from the target in which it begins its first run
    public int DroppedAt = -1_000; // its last pair of torpedoes
    public int Prey = -1;       // the enemy squadron it fights without an order. rule: §14.6
    public int Turned, ApartUntil; // so many ticks it has turned as tightly as it can; it flies straight on until then. rule: §14.8
    public int LostSince = -1;  // its target is out of sight since then
    public bool Holds;          // it waits beside a friend until the shield of its target is down. rule: §14.7
    public bool Now;            // it was told a second time: it goes in, shield or not. rule: §14.7
    public bool Own;            // nobody told it: it strikes, or covers those that do, by its own will. rule: §14.17
    public bool Told;           // a bomber that was sent out by itself: it circles, torpedoes or not. rule: §14.17
    public bool Stays;          // it was called home or told to stay: it does not start by itself. rule: §14.17
    public bool Free;           // its carrier was told to launch: it strikes wherever a shield falls, whatever its ship does. rule: §14.17
    public int End;             // attack: past which end of the target's hull line it flies, +1 = the bow
    public bool Home => State is FighterState.Aboard or FighterState.Rearming;
}

/// <summary>This part: squadrons. Orders, launch and landing, and where each one flies. rule: m7-space-battle §14</summary>
public sealed partial class SpaceBattle
{
    private const long ClearOfBowMm = 1_000_000;    // it is out of its carrier when it is so far from the bow. rule: m7-space-battle §14.3
    private const long InboundMm = 1_500_000;       // it turns in so far ahead of the bow. rule: m7-space-battle §14.3
    private const long LinedUpMm = 300_000;         // or this much nearer; and so near it passes a place on its way
    private const long DockingMm = 600_000;         // the last stretch. rule: m7-space-battle §14.3
    private const long GateMm = 1_000_000;          // in the lee of its ship it turns in so far from the place where it lands. rule: m7-space-battle §14.3
    private const int Flames = 45 * SpaceMath.Degree; // so far from straight astern it keeps out of the flames of the engines
    private const int WayStep = 45 * SpaceMath.Degree; // it chooses another side only when that one lies so far from the one it has
    private const long LeeReachMm = 3_000_000;      // an enemy whose CIWS ends farther than this from the hull does not count
    private const long HuntersMm = 3_000_000;       // an enemy squadron so near to it or to its ship can fire at it on its way in
    private const int WayTry = 15 * SpaceMath.Degree; // it looks for a free side so many degrees apart
    private const int TriesTicks = 300, NextWay = 75 * SpaceMath.Degree; // near its ship for so long and not in: another side
    private const long FromFarMm = 8_000_000;       // who has begun the way round the hull counts from farther out: an enemy ship between it and that side holds it off there
    private const long NearGateMm = 5_000_000;      // so near to its ship, or to the place where it turns in, that time counts
    private const long BesideLineMm = 250_000;      // from so far beside the line it goes round once more
    private const long LeadMm = 400_000;            // it flies to a point so far before it on the line, and on a ring at least
    private const long BigHullMm = 1_000_000, BigRingMm = 1_600_000; // the ring round a hull longer than this. rule: m7-space-battle §14.6
    private const long NextRingMm = 600_000;        // those who find no room fly so much further out. rule: m7-space-battle §14.6
    private const int RingSeats = 4, BigRingSeats = 12; // room for defenders. Brief. rule: m7-space-battle §14.6
    private const int CruisePercent = 75;           // of the slowest one's top speed: how they circle
    private const long RunFromMm = 2_200_000, RunOutMm = 1_500_000; // a run begins so far from the target, and it is over when the squadron is so far off again. rule: m7-space-battle §14.7
    private const long PassMm = 150_000;            // it aims to pass the hull line this far off. rule: m7-space-battle §14.7
    private const int RunSpread = 40 * SpaceMath.Degree, RunFan = 50 * SpaceMath.Degree, RunSlack = 15 * SpaceMath.Degree, RunsAtOnce = 12; // rule: m7-space-battle §14.7
    private const long LongHullMm = 500_000;       // round a friend longer than this it leaves the room in which that one turns. rule: m7-space-battle §14.2
    private const long DangerSpareMm = 150_000;     // and so much more it keeps away from the reach of enemy CIWS, and from where a long friend turns. rule: m7-space-battle §14.2
    private const int GoesHomePercent = 40;         // of its hull: below this one without an order goes home. rule: m7-space-battle §14.6
    private const long PlaceStepMm = 100_000, PlaceFarMm = 4_000_000; // where a ring round a place would touch a rock, the nearest place where it does not

    private readonly FighterHelm _helm;
    private readonly bool[] _alerted = new bool[2]; // by side: it has seen an enemy, and its squadrons have been sent out. rule: m7-space-battle §14.3

    private SpaceShip? Fighter(int unit) => unit >= _ships.Length && unit < _units.Length ? _units[unit] : null;
    private IEnumerable<SpaceShip> Of(SpaceShip carrier) => _fighters.Where(f => !f.Gone && f.Squadron!.Carrier == carrier.Id);

    private static SpaceShip[] Muster(SpaceScene scene, SpaceData data)
    {
        // those that a fleet has aboard, and those that a scene names one by one. rule: m7-space-battle §14.1, §20.3
        var there = scene.AllSquadrons.ToArray();
        var all = new SpaceShip[there.Length];
        for (int i = 0; i < all.Length; i++)
        {
            var q = there[i];
            var c = data[q.Class];
            if (c.Fighter is not { } kind) throw new ArgumentException($"{q.Class} is not a squadron.");
            bool aboard = q.Carrier >= 0;
            if (aboard)
            {
                var ship = q.Carrier < scene.Ships.Length ? data[scene.Ships[q.Carrier].Class] : throw new ArgumentException($"There is no ship {q.Carrier}, the carrier of a {q.Class}.");
                if (ship.Side != c.Side || there.Count(x => x.Carrier == q.Carrier) > ship.Hangar) throw new ArgumentException($"A {ship.Name} has no room for the {q.Class}.");
            }
            var m = new Motion { X = q.X * 1000, Y = q.Y * 1000, H = q.Heading };
            long v = c.TopSpeed * data.Params.FighterLeastPercent / 100;
            if (!aboard) { m.VX = SpaceMath.Scale(v, SpaceMath.Sin(m.H)); m.VY = SpaceMath.Scale(v, SpaceMath.Cos(m.H)); }
            all[i] = Whole(scene.Ships.Length + i, c, m);
            all[i].Squadron = new SquadronState { Carrier = q.Carrier, State = aboard ? FighterState.Aboard : FighterState.Flying, Torpedoes = kind.Torpedoes };
            all[i].InDeep = all[i].Gone = aboard && (scene.Ships[q.Carrier].Waits || scene.MostSquadrons > 0 && all.Take(i).Count(f => !f.Gone && f.Side == c.Side) >= scene.MostSquadrons);
        }
        return all;
    }

    // ---- orders. rule: m7-space-battle §14.5

    /// <summary>Takes or refuses an order to a squadron, or one about the squadrons of a carrier; false for any other order.</summary>
    private bool FighterOrder(SpaceOrder o)
    {
        var f = Fighter(o.Ship);
        if (f == null && o.Kind is not (SpaceOrderKind.Launch or SpaceOrderKind.Recall)) return false;
        if (o.Kind == SpaceOrderKind.Retreat) o = SpaceOrder.Recall(o.Ship); // it leaves the battle aboard its carrier
        else o = OnField(o);
        if (FighterRefusal(o) is string why) { Tell(new OrderRefused(Tick, o, why), o.Ship < 0 || o.Ship >= _units.Length ? AllSides : Own(_units[o.Ship])); return true; }
        Tell(new OrderTaken(Tick, o, false), Own(_units[o.Ship]));
        bool stays = o.Kind is SpaceOrderKind.Recall or SpaceOrderKind.Stop;
        if (f != null) { TakeFighter(f, o); if (o.Kind != SpaceOrderKind.Behaviour) f.Squadron!.Stays = stays; return true; }
        var all = Of(_ships[o.Ship]).ToList();
        foreach (var x in all) { x.Squadron!.Stays = stays; x.Squadron.Free = o.Kind == SpaceOrderKind.Launch; }
        // those that are ready; when none is, all of them as soon as they are. rule: m7-space-battle §14.3
        bool ready = all.Any(x => x.Squadron!.State == FighterState.Aboard);
        foreach (var x in all.Where(x => o.Kind != SpaceOrderKind.Launch || !DecksWait || !x.Class.Fighter!.Bomber)) // the bombers are ready, and start by themselves. rule: m7-space-battle §14.17
            if (o.Kind == SpaceOrderKind.Recall ? x.Out || x.Squadron!.Leaves : !x.Out && (!ready || x.Squadron!.State == FighterState.Aboard)) TakeFighter(x, o with { Ship = x.Id });
        return true;
    }

    private string? FighterRefusal(SpaceOrder o)
    {
        if (o.Ship < 0 || o.Ship >= _units.Length || _units[o.Ship].Gone) return "gone";
        var f = Fighter(o.Ship);
        if (f == null)
        {
            var all = Of(_ships[o.Ship]).ToList();
            return all.Count == 0 ? "none" : o.Kind == SpaceOrderKind.Launch ? all.All(x => x.Out) ? "out" : all.All(x => x.Out || Ready(x)) ? "ready" : null : all.All(x => !x.Out && !x.Squadron!.Leaves && !Ready(x)) ? "aboard" : null;
        }
        switch (o.Kind)
        {
            case SpaceOrderKind.Launch: return f.Out ? "out" : null;
            case SpaceOrderKind.Recall: return !f.Out ? f.Squadron!.Leaves || Ready(f) ? null : "aboard" : Haven(f) == null ? "nocarrier" : null;
            case SpaceOrderKind.Move or SpaceOrderKind.Back: return o.Points.IsDefaultOrEmpty ? o.Contact > 0 ? "nocontact" : "nowhere" : null;
            case SpaceOrderKind.Field: return "nofield";
            case SpaceOrderKind.Attack or SpaceOrderKind.Escort: break;
            default: return null;
        }
        if (o.Target < 0 || o.Target >= _units.Length) return "gone";
        var t = _units[o.Target];
        if (o.Kind == SpaceOrderKind.Escort) return t.Gone ? "gone" : t.Side != f.Side ? "enemy" : t.Id == f.Id ? "self" : t.Squadron != null ? "squadron" : null;
        return t.Side == f.Side ? "friend" : !Seen(f.Side, t) && !(o.Hunts && Marked(f.Side, t.Id)) ? "unseen" : null;
    }

    private void TakeFighter(SpaceShip f, SpaceOrder o)
    {
        var w = f.Squadron!;
        if (o.Kind == SpaceOrderKind.Behaviour) { f.Behaviour = o.Behaviour; return; }
        if (o.Kind == SpaceOrderKind.Recall && !f.Out) { w.Leaves = false; f.Order = null; return; }
        if (o.Kind == SpaceOrderKind.Stop && !f.Out) { w.Leaves = false; f.Order = null; return; } // it stays where it is: aboard
        bool again = o.Kind == SpaceOrderKind.Attack && (w.Then ?? f.Order) is { Kind: SpaceOrderKind.Attack } same && same.Target == o.Target; // a bomber that flies home to wait for this very target aboard has it in Then: the second order means it too. rule: m7-space-battle §14.17
        w.Then = null; w.Own = false; w.Told = o.Kind == SpaceOrderKind.Launch;
        // one that is just flying into its carrier does that first: it can not turn off any more without touching the hull. rule: m7-space-battle §14.5
        if (w.State == FighterState.Docking && o.Kind != SpaceOrderKind.Recall && Haven(f) != null) { w.Then = o; return; }
        if (!f.Out) w.Leaves = true; // one that rearms comes out when it is ready. rule: m7-space-battle §14.5
        // the same strike once more: do not wait for its shield, go in now. rule: m7-space-battle §14.7
        w.Now = again;
        w.Leg = 0; w.Lined = false; w.Way = SquadronState.NoWay; w.Tries = 0;
        f.Order = o.Kind switch
        {
            SpaceOrderKind.Launch => null,
            SpaceOrderKind.Stop => o with { Points = ImmutableArray.Create(RoomToCircle(f.M.Xmm, f.M.Ymm)) },
            SpaceOrderKind.Move or SpaceOrderKind.Back => o with { Points = o.Points.Select(p => RoomToCircle(p.X, p.Y)).ToImmutableArray() },
            _ => o,
        };
        w.Run = Run.To; w.Holds = false; w.From = w.Prey = w.LostSince = -1;
    }

    /// <summary>The nearest place round which a squadron can fly its ring without a rock or the edge in the way. rule: m7-space-battle §14.5</summary>
    private (long X, long Y) RoomToCircle(long x, long y)
    {
        long ring = Data.Params.FighterRingM * 1000L, room = Data.Params.FighterRoomM * 1000L, most = Scene.RadiusMm - ring - room, out2 = SpaceMath.Length(x, y);
        if (out2 > most) { x = x * most / out2; y = y * most / out2; }
        bool Free(long px, long py) => SpaceMath.Length(px, py) <= most + 1
            && Scene.RockCircles.All(r => SpaceMath.Length(r.X - px, r.Y - py) is var d && (d + r.R + room <= ring || d - r.R - room >= ring) );
        if (Free(x, y)) return (x, y);
        for (long far = PlaceStepMm; far <= PlaceFarMm; far += PlaceStepMm)
            for (int a = 0; a < SpaceMath.Turn; a += 15 * SpaceMath.Degree)
                if ((X: x + SpaceMath.Scale(far, SpaceMath.Sin(a)), Y: y + SpaceMath.Scale(far, SpaceMath.Cos(a))) is var p && Free(p.X, p.Y)) return p;
        return (x, y);
    }

    /// <summary>Where it can dock: its own carrier, else the ship it has chosen, else the nearest one of its side with a free place that nobody else is flying to. rule: m7-space-battle §14.3, §14.18</summary>
    private SpaceShip? Haven(SpaceShip f)
    {
        if (f.Squadron!.Carrier is >= 0 and var c && !_ships[c].Gone) return _ships[c];
        if (f.Squadron.Berth is >= 0 and var to && !_ships[to].Gone) return _ships[to];
        return _ships.Where(s => !s.Gone && s.Side == f.Side && Of(s).Count() + _fighters.Count(x => !x.Gone && x != f && x.Squadron!.Berth == s.Id) < s.Class.Hangar).MinBy(s => Apart(f.M, s.M));
    }

    /// <summary>Who flies home without a carrier of its own chooses its ship once and keeps to it: when it took the nearest one anew in every tick, it turned off from its last stretch whenever another one came nearer. rule: m7-space-battle §14.18</summary>
    private void Berths()
    {
        foreach (var f in _fighters)
        {
            var w = f.Squadron!;
            if (!f.Out || f.Order?.Kind != SpaceOrderKind.Recall || w.Carrier >= 0 && !_ships[w.Carrier].Gone) { w.Berth = -1; continue; }
            int to = Haven(f)?.Id ?? -1;
            if (to != w.Berth) { w.Berth = to; w.Lined = false; }
        }
    }

    /// <summary>The friend round which it flies now, null = none: it has something else to do.</summary>
    private SpaceShip? Guards(SpaceShip f) => f.Order is null or { Kind: SpaceOrderKind.Escort } ? Ward(f) : f.Squadron!.Holds ? WaitsBy(f, _units[f.Order.Target]) : null;

    /// <summary>The friend it defends without another order: its carrier, else the biggest ship of its side. rule: m7-space-battle §14.5, §14.10</summary>
    private SpaceShip? Ward(SpaceShip f)
    {
        if (f.Order is { Kind: SpaceOrderKind.Escort } o && !_ships[o.Target].Gone) return _ships[o.Target];
        if (f.Squadron!.Carrier is >= 0 and var c && !_ships[c].Gone) return _ships[c];
        return _ships.Where(s => !s.Gone && s.Side == f.Side).MaxBy(s => s.Class.LengthMm);
    }

    // ---- one tick. rule: m7-space-battle §Tick order

    /// <summary>After the ships have moved: those aboard mend, those that are due come out, the others fly, and those that are home dock.</summary>
    private void FlyFighters()
    {
        if (_fighters.Length == 0) return;
        for (int side = 0; side < 2; side++)
        {
            if (_alerted[side] || FirstSight[side] < 0) continue;
            _alerted[side] = true;
            foreach (var f in _fighters)
                if (f.Side == side && !f.Gone && f.Squadron!.Home && _ships[f.Squadron.Carrier].Behaviour != SpaceBehaviour.Passive && !(DecksWait && f.Class.Fighter!.Bomber)) f.Squadron.Leaves = true; // bombers wait on their deck. rule: m7-space-battle §14.17
        }
        foreach (var f in _fighters) if (!f.Gone && f.Squadron!.Home) Mend(f);
        // nobody has told it what to do, and it is badly hurt: home, while there is one. rule: m7-space-battle §14.6
        foreach (var f in _fighters)
            // a bomber turns off in the tick in which its last pair is away: not over its target and the ships behind that. rule: m7-space-battle §14.7
            if (Tick % ThinkTicks == 0 || f.Out && f.Squadron!.Run == Run.In && f.Squadron.Torpedoes == 0 && f.Class.Fighter!.Bomber)
                if (f.Out && f.Squadron!.State == FighterState.Flying && GivesUp(f) is { } home)
                {
                    var again = f.Order is { Kind: SpaceOrderKind.Attack } && f.Hull * 100 >= f.Class.HullMilli * (long)Data.Params.WingHomePercent ? f.Order : null;
                    if (f.Squadron!.Own) again = null; // it looks for a new target from its deck. rule: m7-space-battle §14.17
                    Tell(new OrderTaken(Tick, home, false) { OwnWill = true }, Own(f));
                    TakeFighter(f, home);
                    f.Squadron!.Then = again; // out again with new torpedoes, at the same target. rule: m7-space-battle §14.7
                }
        Berths();
        var hulls = _ships.Where(s => !s.Gone).Select(s => HullLine.Of(s.Id, s.Class, s.M, s.WasVX, s.WasVY)).ToList();
        for (int side = 0; side < 2; side++)
        {
            _danger[side].Clear();
            // and the place in which a long friend turns: its bow sweeps through it faster than a squadron can get away
            foreach (var s in _ships) if (!s.Gone && s.Side == side && s.Class.LengthMm > LongHullMm) _danger[side].Add(new Circle(s.M.Xmm, s.M.Ymm, s.Class.LengthMm / 2 + DangerSpareMm));
            _longFriends[side] = _danger[side].Count;
            foreach (var s in _ships) if (!s.Gone && s.Side != side && s.Class.CiwsReachMm > 0 && Seen(side, s)) _danger[side].Add(new Circle(s.M.Xmm, s.M.Ymm, s.Class.CiwsReachMm + s.Class.LengthMm / 2 + DangerSpareMm));
        }
        _safe.Clear();
        // all from the same picture
        var next = new Motion[_fighters.Length];
        for (int i = 0; i < next.Length; i++) if (_fighters[i].Out) next[i] = Steer(_fighters[i], hulls);
        for (int i = 0; i < next.Length; i++)
        {
            var f = _fighters[i];
            if (!f.Out) continue;
            f.M = next[i];
            Arrive(f, hulls);
        }
        WatchTheShields();
        foreach (var s in _ships) if (!s.Gone) Launch(s, hulls);
    }

    /// <summary>
    /// Badly hurt: home, whatever it was told to do, but not while it is on its way somewhere or home already. Without a carrier it falls back to the ship it guards.
    /// rule: m7-space-battle §14.6
    /// </summary>
    private SpaceOrder? GivesUp(SpaceShip f)
    {
        if (ForNothing(f)) return SpaceOrder.Recall(f.Id); // it waits aboard. rule: m7-space-battle §14.17
        if (FliesOnHurt(f)) return null;
        if (f.Order is { Kind: SpaceOrderKind.Attack } a && f.Class.Fighter!.Bomber && f.Squadron!.Torpedoes == 0 && a.Target < _ships.Length && Data.Params is { DockRearms: true, WingGoInPercent: < 100 } && Haven(f) != null)
            return SpaceOrder.Recall(f.Id); // for new torpedoes
        // in a dogfight that it was sent into it fights on: who turns its back there is dead
        bool fights = f.Order is { Kind: SpaceOrderKind.Escort } || f.Order is { Kind: SpaceOrderKind.Attack } at && at.Target < _ships.Length;
        if (!fights && f.Order != null || f.Hull * 100 >= f.Class.HullMilli * (long)(fights ? Data.Params.WingHomePercent : GoesHomePercent)) return null;
        if (Haven(f) != null) return SpaceOrder.Recall(f.Id);
        return f.Order is { Kind: SpaceOrderKind.Attack } && Ward(f) is { } friend ? SpaceOrder.Escort(f.Id, friend.Id) : null;
    }

    private void Mend(SpaceShip f)
    {
        var w = f.Squadron!;
        f.M = _ships[w.Carrier].M;
        if (Tick % SecondTicks == 0) f.Hull = Math.Min(f.Class.HullMilli, f.Hull + Data.Params.DockRepairPerSecond * 1000L);
        if (w.State != FighterState.Rearming || Tick < w.ReadyAt) return;
        w.Torpedoes = f.Class.Fighter!.Torpedoes; w.ReadyAt = -1;
        Turn(f, FighterState.Aboard);
    }

    private void Turn(SpaceShip f, FighterState to)
    {
        var w = f.Squadron!;
        w.State = to;
        Tell(new WingChanged(Tick, f.Id, to, w.ReadyAt, w.Torpedoes), Own(f));
    }

    /// <summary>The next one comes out: dogfighters first, from the bow end of the hull line, along the ship's heading, at its least speed. rule: m7-space-battle §14.3</summary>
    private void Launch(SpaceShip s, List<HullLine> hulls)
    {
        if (Tick < s.BayFreeAt) return;
        var f = Of(s).Where(x => x.Squadron is { State: FighterState.Aboard, Leaves: true } && !WaitsAboard(x)).OrderBy(x => x.Class.Fighter!.Bomber).ThenBy(x => x.Id).FirstOrDefault();
        if (f == null) return;
        var m = _helm.OverTheBow(f.Class, s.Class, s.M);
        if (!_helm.Safe(f.Class, m, hulls, s.Id, ref f.Squadron!.Side)) return; // the way out is shut: it waits. rule: m7-space-battle §14.2
        f.M = m; f.Squadron.Leaves = false; f.Squadron.Round = 0; f.Squadron.SeenOff = s.SeenBy;
        s.BayFreeAt = Tick + Data.Params.LaunchGapTicks;
        Turn(f, FighterState.Launching);
    }

    /// <summary>What the new place means: clear of the bow, on the last stretch home, or in.</summary>
    private void Arrive(SpaceShip f, List<HullLine> hulls)
    {
        var w = f.Squadron!;
        if (w.State == FighterState.Launching)
        {
            // clear of the bow, and there is a way round the ship too
            var s = _ships[w.Carrier];
            if (s.Gone || FromBow(f, s) >= ClearOfBowMm && _helm.Safe(f.Class, f.M, hulls, -1, ref w.Side)) Turn(f, FighterState.Flying);
            return;
        }
        if (f.Order is { Kind: SpaceOrderKind.Move or SpaceOrderKind.Back } o)
            while (w.Leg < o.Points.Length - 1 && SpaceMath.Length(o.Points[w.Leg].X - f.M.Xmm, o.Points[w.Leg].Y - f.M.Ymm) <= LinedUpMm) w.Leg++;
        if (w.LostSince >= 0 && Tick - w.LostSince >= Data.Params.LostTargetTicks && f.Order is { Kind: SpaceOrderKind.Attack } gone) { w.LostSince = -1; OrderOver(f, "lost", _units[gone.Target]); }
        if (f.Order?.Kind != SpaceOrderKind.Recall || Haven(f) is not { } home) { if (w.State == FighterState.Docking) { Turn(f, FighterState.Flying); if (w.Then is { } next) { w.Then = null; TakeFighter(f, next); } } return; }
        var (ahead, beside) = w.Way == SquadronState.NoWay ? FromBowLine(f.M, home.Class, home.M) : FromLee(f.M, home.Class, home.M, w.Way);
        if (!w.Lined)
        {
            w.Lined = w.Way == SquadronState.NoWay ? ahead >= InboundMm - LinedUpMm && Math.Abs(beside) <= 2 * FighterHelm.Radius(f.Class, _helm.Least(f.Class)) + LinedUpMm
                : ahead >= DockingMm && ahead <= GateMm + LinedUpMm && Math.Abs(beside) <= (Astern(w.Way, beside) ? ahead / 5 : ahead * 2 / 3) && TurnsTo(f, home);
            return;
        }
        if (w.State == FighterState.Flying && ahead <= DockingMm)
        {
            if (w.Way == SquadronState.NoWay ? Math.Abs(beside) > BesideLineMm : Math.Abs(beside) > DockingMm || !TurnsTo(f, home)) w.Lined = false; else Turn(f, FighterState.Docking);
            return;
        }
        if (w.State == FighterState.Docking && w.Way != SquadronState.NoWay && FliesPast(f, home))
        {
            // past the hull in a circle that never meets it: out, and round once more. Else it would circle there for ever, and whoever is docking takes no order
            w.Lined = false; Turn(f, FighterState.Flying);
            if (w.Then is { } waits) { w.Then = null; TakeFighter(f, waits); }
            return;
        }
        if (w.State != FighterState.Docking || (w.Way == SquadronState.NoWay ? ahead > _helm.Least(f.Class) / 1000 : Gap(f.Class, f.M, home.Class, home.M) is var gap && gap > OnDeckMm && (ahead > _helm.Least(f.Class) / 1000 || gap > PastMm))) return;
        // in. rule: m7-space-battle §14.3
        w.Carrier = home.Id; w.Berth = -1; w.Way = SquadronState.NoWay; w.Tries = 0; w.Lined = false; w.Prey = -1; f.Order = null; f.M = home.M;
        var then = w.Then;
        bool rearms = Data.Params.DockRearms && w.Torpedoes < f.Class.Fighter!.Torpedoes;
        w.ReadyAt = rearms ? Tick + Data.Params.RearmTicks : -1;
        Turn(f, rearms ? FighterState.Rearming : FighterState.Aboard);
        w.Then = null; if (then != null) TakeFighter(f, then); // the first order, not a second one
    }

    private static long FromBow(SpaceShip f, SpaceShip s) { var (x, y) = Sight.OnHull(s.Class, s.M, 500); return SpaceMath.Length(f.M.Xmm - x, f.M.Ymm - y); }

    /// <summary>How far it is ahead of the bow of this ship, and how far to starboard of the line that leads out of it.</summary>
    private static (long Ahead, long Beside) FromBowLine(in Motion m, SpaceClass c, in Motion ship)
    {
        var (x, y) = Sight.OnHull(c, ship, 500);
        long dx = m.Xmm - x, dy = m.Ymm - y, sin = SpaceMath.Sin(ship.H), cos = SpaceMath.Cos(ship.H);
        return (SpaceMath.Scale(dx, sin) + SpaceMath.Scale(dy, cos), SpaceMath.Scale(dx, cos) - SpaceMath.Scale(dy, sin));
    }

    // ---- where it flies. rule: m7-space-battle §14.3 to §14.7

    private Motion Steer(SpaceShip f, List<HullLine> hulls)
    {
        var w = f.Squadron!;
        long least = _helm.Least(f.Class);
        if (w.State == FighterState.Launching && !_ships[w.Carrier].Gone)
            return Fly(f, f.M.Xmm + SpaceMath.Scale(ClearOfBowMm, SpaceMath.Sin(f.M.H)), f.M.Ymm + SpaceMath.Scale(ClearOfBowMm, SpaceMath.Cos(f.M.H)), least, hulls, w.Carrier);
        if (f.Order is { Kind: SpaceOrderKind.Recall } && Haven(f) is { } home) return FlyHome(f, home, hulls);
        if (f.Order is { Kind: SpaceOrderKind.Move or SpaceOrderKind.Back or SpaceOrderKind.Stop } o)
        {
            var (x, y) = o.Points[Math.Min(w.Leg, o.Points.Length - 1)];
            if (w.Leg < o.Points.Length - 1) return Fly(f, x, y, f.Class.TopSpeed, hulls, -1, careful: true);
            return Circle(f, x, y, Data.Params.FighterRingM * 1000L, Fellows(f, q => q.Order is { } p && p.Kind == o.Kind && p.Points[^1] == o.Points[^1]), hulls);
        }
        if (f.Order is { Kind: SpaceOrderKind.Attack } a)
        {
            var t = _units[a.Target];
            if (Seen(f.Side, t) && t.Out) { if (a.Hunts) f.Order = Sighted(a); w.LostSince = -1; return t.Squadron != null ? Duel(f, t, hulls) : HoldsOff(f, t) ? Guard(f, WaitsBy(f, t), hulls) : Covers(f, t) is { } foe ? Duel(f, foe, hulls) : Strafe(f, t, hulls); }
            // out of sight: round the place where it was last seen, for a while. rule: m7-space-battle §14.5
            var last = _marks[f.Side][t.Id].M;
            if (w.LostSince < 0 && !(a.Hunts && StillToLook(f, t.Id))) w.LostSince = Tick;
            w.Holds = false;
            return Circle(f, last.Xmm, last.Ymm, Data.Params.FighterRingM * 1000L, new List<SpaceShip> { f }, hulls);
        }
        return Guard(f, Ward(f), hulls);
    }

    /// <summary>Dogfighters sent at a ship keep enemy squadrons off the bombers that were sent with them, or off themselves, before they shoot at the ship. rule: m7-space-battle §14.7</summary>
    private SpaceShip? Covers(SpaceShip f, SpaceShip t)
    {
        if (f.Class.Fighter!.Bomber || Data.Params.WingGoInPercent >= 100) return null;
        var with = _fighters.Where(q => q.Out && q.Side == f.Side && q.Class.Fighter!.Bomber && q.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == t.Id).MinBy(q => Apart(q.M, f.M)) ?? f;
        var foe = Prey(f, with);
        if (foe != null) { f.Squadron!.Run = Run.To; f.Squadron.From = -1; }
        return foe;
    }

    /// <summary>Round a friend, and at the enemy squadrons that come near it. rule: m7-space-battle §14.6</summary>
    private Motion Guard(SpaceShip f, SpaceShip? friend, List<HullLine> hulls)
    {
        if (Prey(f, friend) is { } enemy) return Duel(f, enemy, hulls);
        if (friend != null)
        {
            // CIWS that reaches the ring: they keep to the side of their friend that lies away from it. rule: m7-space-battle §14.6
            if (SafeSide(f, friend) is var (sx, sy)) return Circle(f, sx, sy, Data.Params.FighterRingM * 1000L, Fellows(f, q => q.Squadron!.Prey < 0 && Guards(q) == friend), hulls);
            // room on the ring for so many; the others further out. rule: m7-space-battle §14.6
            var all = _fighters.Where(q => q == f || q.Out && q.Squadron!.Prey < 0 && q.Side == f.Side && Guards(q) == friend).ToList();
            bool big = friend.Class.LengthMm > BigHullMm;
            int seats = big ? BigRingSeats : RingSeats, nth = all.IndexOf(f);
            return Circle(f, friend.M.Xmm, friend.M.Ymm, (big ? BigRingMm : Data.Params.DefendRingM * 1000L) + nth / seats * NextRingMm, all.Skip(nth / seats * seats).Take(seats).ToList(), hulls);
        }
        return Circle(f, f.M.Xmm, f.M.Ymm, Data.Params.FighterRingM * 1000L, new List<SpaceShip> { f }, hulls);
    }

    /// <summary>
    /// Where squadrons that guard a friend, or wait beside it, circle while CIWS comes near the ring round it: the place that is out of the reach of all of it, near to them and near to their
    /// friend; null when there is no such enemy. They do not fly through the fire of those that hunt their friend. rule: m7-space-battle §14.6
    /// </summary>
    private (long X, long Y)? SafeSide(SpaceShip f, SpaceShip friend) => _safe.TryGetValue(friend.Id, out var known) ? known : _safe[friend.Id] = FindSafeSide(f, friend); // the same for all of them in one tick
    private readonly Dictionary<int, (long X, long Y)?> _safe = new();

    private (long X, long Y)? FindSafeSide(SpaceShip f, SpaceShip friend)
    {
        long ring = friend.Class.LengthMm > BigHullMm ? BigRingMm : Data.Params.DefendRingM * 1000L, circle = Data.Params.FighterRingM * 1000L;
        var near = _ships.Where(e => e.Side != f.Side && !e.Gone && e.Class.CiwsReachMm > 0 && Seen(f.Side, e) && Apart(e.M, friend.M) <= ring + e.Class.CiwsReachMm + friend.Class.LengthMm / 2 + EarlyMm).ToList();
        if (near.Count == 0) return null;
        var first = _fighters.FirstOrDefault(q => q.Out && q.Side == f.Side && q.Squadron!.Prey < 0 && Guards(q) == friend) ?? f; // all of them go to the same place
        // where it is now, and where it will be when they have flown once round
        bool Reaches(SpaceShip e, int soon, long x, long y) => SpaceMath.Length(e.M.Xmm + e.M.VX * soon / 1000 - x, e.M.Ymm + e.M.VY * soon / 1000 - y) < e.Class.CiwsReachMm + e.Class.LengthMm / 2 + circle + OutSpareMm;
        (long X, long Y)? best = null;
        long least = long.MaxValue;
        for (int at = 0; at < SpaceMath.Turn; at += OutDegrees * SpaceMath.Degree)
        {
            var (sin, cos) = (SpaceMath.Sin(at), SpaceMath.Cos(at));
            for (long far = DefendOutMm(circle); far <= MostOutMm; far += OutStepMm)
            {
                long x = friend.M.Xmm + SpaceMath.Scale(far, sin), y = friend.M.Ymm + SpaceMath.Scale(far, cos);
                if (SpaceMath.Length(x, y) > Scene.RadiusMm - circle) break; // the field ends there
                if (near.Any(e => Reaches(e, 0, x, y) || Reaches(e, OnceRoundTicks, x, y))) continue;
                long costs = SpaceMath.Length(first.M.Xmm - x, first.M.Ymm - y) + far / 4;
                if (costs < least) { least = costs; best = (x, y); }
            }
        }
        if (best != null) return best;
        // no place is out of reach: the side that lies furthest from the nearest of them
        var worst = near.MinBy(e => Apart(e.M, friend.M))!;
        int away = SpaceMath.Direction(friend.M.Xmm - worst.M.Xmm, friend.M.Ymm - worst.M.Ymm);
        return (friend.M.Xmm + SpaceMath.Scale(DefendOutMm(circle), SpaceMath.Sin(away)), friend.M.Ymm + SpaceMath.Scale(DefendOutMm(circle), SpaceMath.Cos(away)));
    }
    private long DefendOutMm(long circle) => Data.Params.DefendRingM * 1000L + circle;
    private const int OutDegrees = 15, OnceRoundTicks = 100;
    // they leave in time: a Wasp flies so far while a squadron gets to another side. rule: m7-space-battle §14.6
    private const long OutStepMm = 200_000, MostOutMm = 5_000_000, OutSpareMm = 500_000, EarlyMm = 2_000_000;

    private List<SpaceShip> Fellows(SpaceShip f, Func<SpaceShip, bool> with) => _fighters.Where(q => q.Out && q.Side == f.Side && with(q)).ToList();

    private static readonly List<Circle> NoDanger = new();
    private readonly List<Circle>[] _danger = { new(), new() }; // by side: where its long ships turn, so many, then the reach of the enemy's CIWS, as far as it is seen; of the tick that is running
    private readonly int[] _longFriends = new int[2];

    /// <summary>One tick towards this place. Careful: round the reach of enemy CIWS when there is a way; not on a run at a ship and not in a dogfight. rule: m7-space-battle §14.2</summary>
    private Motion Fly(SpaceShip f, long x, long y, long speed, List<HullLine> hulls, int notId, int atId = -1, bool careful = false) =>
        _helm.Fly(f.Class, f.M, x, y, speed, hulls, notId, atId, careful ? _danger[f.Side] : NoDanger, careful ? _longFriends[f.Side] : 0, ref f.Squadron!.Side, ref f.Squadron.Round);

    /// <summary>
    /// Round a place, clockwise, at a speed all of them can fly; those that share the ring spread out evenly behind the first: who is too near to the one before it
    /// flies slower. rule: m7-space-battle §14.5, §14.6
    /// </summary>
    private Motion Circle(SpaceShip f, long x, long y, long ring, List<SpaceShip> with, List<HullLine> hulls)
    {
        long dx = f.M.Xmm - x, dy = f.M.Ymm - y, far = SpaceMath.Length(dx, dy);
        int at = far == 0 ? f.M.H : SpaceMath.Direction(dx, dy);
        if (with.Count == 0) with = new List<SpaceShip> { f }; // it has just been let go by a target and is in nobody's ring yet
        long cruise = with.Min(q => q.Class.TopSpeed) * CruisePercent / 100, speed = f.Class.TopSpeed;
        // the point of the ring it flies to: a little further round, or, from outside, where the straight way touches it
        long lead = Math.Max(LeadMm, f.M.Speed / 1000 * SecondTicks);
        int ahead = (int)Math.Min(SpaceMath.QuarterTurn, lead * 57_295_780 / ring);
        if (far > ring) ahead = Math.Max(ahead, SpaceMath.Direction(SpaceMath.Root(far * far - ring * ring), ring));
        if (Math.Abs(far - ring) < ring / 2)
        {
            int nth = with.IndexOf(f);
            speed = cruise;
            if (nth > 0)
            {
                var first = with[0];
                int place = SpaceMath.Wrap(SpaceMath.Direction(first.M.Xmm - x, first.M.Ymm - y) - (long)SpaceMath.Turn * nth / with.Count);
                speed += cruise * SpaceMath.Delta(at, place) / SpaceMath.QuarterTurn;
            }
        }
        int to = SpaceMath.Wrap((long)at + ahead);
        return Fly(f, x + SpaceMath.Scale(ring, SpaceMath.Sin(to)), y + SpaceMath.Scale(ring, SpaceMath.Cos(to)), speed, hulls, -1, careful: true);
    }

    /// <summary>
    /// No squadron takes a shield down: until that of its target is as good as down it waits beside a friend, as if it guarded that one; and it goes back
    /// there when the shield is back. A run that has begun is flown to its end. rule: m7-space-battle §14.7
    /// </summary>
    private bool HoldsOff(SpaceShip f, SpaceShip t)
    {
        var w = f.Squadron!;
        if (w.Run == Run.In || w.Now) return w.Holds = false;
        long full = t.Class.ShieldMilli;
        bool holds = full > 0 && ShieldAgainst(f, t, f.Side) * 100 > full * (w.Holds || w.Run == Run.To ? Data.Params.WingGoInPercent : Data.Params.WingTurnBackPercent);
        if (holds) { w.Run = Run.To; w.From = -1; }
        else if (w.Holds || f.Class.Fighter!.Bomber) w.Prey = -1;
        return w.Holds = holds;
    }

    /// <summary>The big friend that is nearest to the target, else its ward: there they have its guns beside them, and it is not far to go.</summary>
    private SpaceShip? WaitsBy(SpaceShip f, SpaceShip t) => _ships.Where(s => !s.Gone && s.Side == f.Side && !s.Class.Small).MinBy(s => Apart(s.M, t.M)) ?? Ward(f);

    /// <summary>All of its side that have the same target and no direction yet: 40 degrees apart round the direction from which they come. rule: m7-space-battle §14.7</summary>
    private void SpreadOut(SpaceShip f, SpaceShip t)
    {
        var all = _fighters.Where(q => q.Side == f.Side && q.Out && q.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == t.Id && q.Squadron!.From < 0).ToList();
        int from = SpaceMath.Direction(all.Sum(q => q.M.Xmm) / all.Count - t.M.Xmm, all.Sum(q => q.M.Ymm) / all.Count - t.M.Ymm);
        // who comes from furthest to port flies furthest to port
        var ranked = all.OrderBy(q => SpaceMath.Delta(from, SpaceMath.Direction(q.M.Xmm - t.M.Xmm, q.M.Ymm - t.M.Ymm))).ThenBy(q => q.Id).ToList();
        int apart = Math.Min(RunSpread, RunFan / Math.Max(1, ranked.Count - 1));
        for (int i = 0; i < ranked.Count; i++) ranked[i].Squadron!.From = SpaceMath.Wrap(from + (2L * i - ranked.Count + 1) * apart / 2);
    }

    /// <summary>
    /// Runs: at full speed straight at one end of the hull line, off it in time to pass 150 m beside it, on until it is far enough away, round, and in again. The first
    /// runs of a group come from directions 40 degrees apart. rule: m7-space-battle §14.7
    /// </summary>
    private Motion Strafe(SpaceShip f, SpaceShip t, List<HullLine> hulls)
    {
        var w = f.Squadron!;
        var c = f.Class;
        var (ax, ay) = Sight.OnHull(t.Class, t.M, 500); var (bx, by) = Sight.OnHull(t.Class, t.M, -500);
        long gap = Routes.Near(ax, ay, bx, by, f.M.Xmm, f.M.Ymm);
        if (w.Run == Run.To && DecksWait && c.Fighter!.Bomber) w.Run = Run.Out; // from the deck straight in, on no way round: every second out there costs bombers. rule: m7-space-battle §14.17
        if (w.Run == Run.To)
        {
            if (w.From < 0) SpreadOut(f, t);
            int at = SpaceMath.Direction(f.M.Xmm - t.M.Xmm, f.M.Ymm - t.M.Ymm);
            if (Apart(f.M, t.M) > RunFromMm + LinedUpMm || Math.Abs(SpaceMath.Delta(at, w.From)) > RunSlack)
                return Fly(f, t.M.Xmm + SpaceMath.Scale(RunFromMm, SpaceMath.Sin(w.From)), t.M.Ymm + SpaceMath.Scale(RunFromMm, SpaceMath.Cos(w.From)), c.TopSpeed, hulls, -1, careful: true);
            w.Run = Run.Out;
        }
        if (w.Run == Run.Out)
        {
            // no more than a wing of an Edict at once. rule: m7-space-battle §14.7
            if (gap < RunOutMm || _fighters.Count(q => q.Out && q.Squadron!.Run == Run.In && q.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == t.Id && q != f) >= RunsAtOnce)
            {
                long sin = SpaceMath.Sin(f.M.H), cos = SpaceMath.Cos(f.M.H);
                return gap < RunOutMm ? Fly(f, f.M.Xmm + SpaceMath.Scale(RunOutMm, sin), f.M.Ymm + SpaceMath.Scale(RunOutMm, cos), c.TopSpeed, hulls, -1)
                    : Circle(f, t.M.Xmm, t.M.Ymm, RunFromMm, new List<SpaceShip> { f }, hulls);
            }
            w.Run = Run.In;
            // past the end that is nearer to its nose
            int bow = Math.Abs(SpaceMath.Delta(f.M.H, SpaceMath.Direction(ax - f.M.Xmm, ay - f.M.Ymm))), stern = Math.Abs(SpaceMath.Delta(f.M.H, SpaceMath.Direction(bx - f.M.Xmm, by - f.M.Ymm)));
            w.End = bow <= stern ? 1 : -1;
        }
        // to where that end will be, and in time beside it: as late as its turning allows
        long far = SpaceMath.Length((w.End > 0 ? ax : bx) - f.M.Xmm, (w.End > 0 ? ay : by) - f.M.Ymm), ticks = far * 1000 / Math.Max(1, f.M.Speed);
        long ex = (w.End > 0 ? ax : bx) + t.M.VX / 1000 * ticks, ey = (w.End > 0 ? ay : by) + t.M.VY / 1000 * ticks;
        int to = SpaceMath.Direction(ex - f.M.Xmm, ey - f.M.Ymm), off = Math.Abs(SpaceMath.Delta(f.M.H, to));
        long r = FighterHelm.Radius(c, f.M.Speed), breakAt = SpaceMath.Root(2 * r * PassMm) + 2 * f.M.Speed / 1000;
        bool facing = off < SpaceMath.QuarterTurn / 2;
        if (gap <= breakAt || !facing && gap < RunOutMm / 2) { w.Run = Run.Out; }
        if (w.Run == Run.In) return Fly(f, ex, ey, facing ? c.TopSpeed : 0, hulls, -1, t.Id);
        // beside the end, on the side that lies away from the hull
        long hx = w.End > 0 ? ax - bx : bx - ax, hy = w.End > 0 ? ay - by : by - ay, len = Math.Max(1, SpaceMath.Length(hx, hy));
        return Fly(f, ex + hx * 2 * PassMm / len, ey + hy * 2 * PassMm / len, c.TopSpeed, hulls, -1);
    }

    /// <summary>
    /// Out beside the line that leads out of the bow, round, and along that line into the bow: it always flies to where the ship will be by then. rule: m7-space-battle §14.3 (Recall)
    /// </summary>
    private Motion FlyHome(SpaceShip f, SpaceShip home, List<HullLine> hulls)
    {
        var w = f.Squadron!;
        // with nobody near over the bow; whoever has begun one way in ends it that way. Who is 30 s near its ship and not in circles there for ever, there is no full circle free before that bow: it takes the other way too
        if (w.Way == SquadronState.NoWay && w.State == FighterState.Flying && SpaceMath.Length(f.M.Xmm - home.M.Xmm, f.M.Ymm - home.M.Ymm) < NearGateMm) w.Tries++;
        if (Data.Params.HomeInTheLee && (w.Way != SquadronState.NoWay || !w.Lined && UnderFire(f, home) || w.Tries >= TriesTicks))
        {
            if (w.Way == SquadronState.NoWay) { w.Tries = 0; w.Lined = false; }
            return FlyToTheLee(f, home, hulls);
        }
        long least = _helm.Least(f.Class), turns = FighterHelm.Radius(f.Class, least), lead = Math.Max(LeadMm, turns * 3 / 2);
        var (ahead, beside) = FromBowLine(f.M, home.Class, home.M);
        long far = w.Lined ? lead : SpaceMath.Length(ahead - InboundMm, Math.Abs(beside) - 2 * turns), ticks = far * 1000 / Math.Max(least, f.M.Speed);
        var then = home.M;
        then.X += then.VX * ticks; then.Y += then.VY * ticks; then.H = SpaceMath.Wrap(then.H + then.W * ticks);
        var (bx, by) = Sight.OnHull(home.Class, then, 500);
        long sin = SpaceMath.Sin(then.H), cos = SpaceMath.Cos(then.H), on = w.Lined ? Math.Max(0, ahead - lead) : InboundMm, off = w.Lined ? 0 : beside < 0 ? -2 * turns : 2 * turns;
        return Fly(f, bx + SpaceMath.Scale(on, sin) + SpaceMath.Scale(off, cos), by + SpaceMath.Scale(on, cos) - SpaceMath.Scale(off, sin), w.Lined || far < 2 * LinedUpMm ? least : f.Class.TopSpeed, hulls, w.Lined ? home.Id : -1, careful: !w.Lined);
    }

    /// <summary>
    /// An enemy its side sees can fire at it on its way in, or at the ship on which it lands: a ship whose guns reach that one or whose CIWS ends within 3 km of it, or a squadron within 3 km of either. rule: m7-space-battle §14.3 (Recall)
    /// </summary>
    private bool UnderFire(SpaceShip f, SpaceShip home)
    {
        foreach (var e in _ships)
            if (e.Side != f.Side && !e.Gone && Seen(f.Side, e) && Gap(e.Class, e.M, home.Class, home.M) <= Math.Max(e.Class.LongReachMm, e.Class.CiwsReachMm > 0 ? e.Class.CiwsReachMm + LeeReachMm : 0)) return true;
        foreach (var e in _fighters)
            if (e.Side != f.Side && e.Out && Seen(f.Side, e) && Math.Min(Gap(e.Class, e.M, home.Class, home.M), SpaceMath.Length(e.M.Xmm - f.M.Xmm, e.M.Ymm - f.M.Ymm)) <= HuntersMm) return true;
        return false;
    }

    /// <summary>
    /// To a place 1 km from its ship on the side that lies away from the enemy, and from there straight in: what fires at it has the hull before it, and it does not fly through the flames of the engines.
    /// rule: m7-space-battle §14.3 (Recall)
    /// </summary>
    private Motion FlyToTheLee(SpaceShip f, SpaceShip home, List<HullLine> hulls)
    {
        var w = f.Squadron!;
        if (!w.Lined && (w.Way == SquadronState.NoWay || (Tick + f.Id) % ThinkTicks == 0))
        {
            // too long before its ship: something it does not see keeps it from that side. From where it is, then from the next side, and the next
            int wish = w.Tries < TriesTicks ? WayIn(f, home) : SpaceMath.Wrap(SideOf(f, home) + (w.Tries / TriesTicks - 1) * (long)NextWay), way = FreeWay(f, home, wish, hulls);
            if (w.Way == SquadronState.NoWay || Math.Abs(SpaceMath.Delta(w.Way, way)) >= WayStep || way != w.Way && !OpenWay(f, home, w.Way, hulls)) w.Way = way;
        }
        long least = _helm.Least(f.Class);
        var (ahead, _) = FromLee(f.M, home.Class, home.M, w.Way);
        // where the ship will be by then
        var (gx, gy) = LeeOf(home.Class, home.M, w.Way, GateMm);
        long far = w.Lined ? ahead : SpaceMath.Length(f.M.Xmm - gx, f.M.Ymm - gy), ticks = far * 1000 / Math.Max(least, f.M.Speed);
        if (far < FromFarMm && ++w.Tries % TriesTicks == 0 && w.State == FighterState.Flying) w.Lined = false; // who has turned in and does not get on circles too
        var then = home.M;
        then.X += then.VX * ticks; then.Y += then.VY * ticks; then.H = SpaceMath.Wrap(then.H + then.W * ticks);
        var (x, y) = LeeOf(home.Class, then, w.Way, w.Lined ? Math.Max(0, ahead) / 2 : GateMm);
        return Fly(f, x, y, w.Lined || far < 2 * LinedUpMm ? least : f.Class.TopSpeed, hulls, w.Lined ? home.Id : -1, careful: !w.Lined);
    }

    /// <summary>
    /// From which side it comes in, as an angle from the heading of this ship: away from the ship whose CIWS reaches farthest towards it, never right through the flames astern; from where it is itself when none is near.
    /// Enemy squadrons do not count: they are faster than the way round, and whoever has them behind it is best off on the shortest way. rule: m7-space-battle §14.3 (Recall)
    /// </summary>
    private int WayIn(SpaceShip f, SpaceShip home)
    {
        SpaceShip? foe = null; long near = LeeReachMm;
        foreach (var e in _ships)
        {
            if (e.Side == f.Side || e.Gone || e.Class.CiwsReachMm == 0 || !Seen(f.Side, e)) continue;
            long gap = Gap(e.Class, e.M, home.Class, home.M) - e.Class.CiwsReachMm;
            if (gap < near) { near = gap; foe = e; }
        }
        int own = SideOf(f, home);
        int way = foe == null ? own : SpaceMath.Delta(home.M.H, SpaceMath.Direction(home.M.Xmm - foe.M.Xmm, home.M.Ymm - foe.M.Ymm));
        return Math.Abs(way) <= SpaceMath.HalfTurn - Flames ? way : (Math.Abs(way) > SpaceMath.HalfTurn - Flames / 3 ? own : way) < 0 ? Flames - SpaceMath.HalfTurn : SpaceMath.HalfTurn - Flames;
    }

    /// <summary>On which side of this ship it is now, as an angle from the heading of the ship.</summary>
    private static int SideOf(SpaceShip f, SpaceShip home) => SpaceMath.Delta(home.M.H, SpaceMath.Direction(f.M.Xmm - home.M.Xmm, f.M.Ymm - home.M.Ymm));

    /// <summary>The side nearest to this one from which it can come in: a rock, the edge or another ship may lie right there, and who can not reach its place circles before it for ever. The side it wants when none is free. rule: m7-space-battle §14.3 (Recall)</summary>
    private int FreeWay(SpaceShip f, SpaceShip home, int want, List<HullLine> hulls)
    {
        for (int off = 0; off <= SpaceMath.HalfTurn; off += WayTry)
            for (int s = 1; s >= -1; s -= 2)
                if (SpaceMath.Delta(0, SpaceMath.Wrap((long)want + s * (long)off)) is var way && Math.Abs(way) <= SpaceMath.HalfTurn - Flames && OpenWay(f, home, way, hulls)) return way;
        return want;
    }

    /// <summary>All the way in from this side it has a full circle free to port or to starboard, as the helm asks for it (2).</summary>
    private bool OpenWay(SpaceShip f, SpaceShip home, int way, List<HullLine> hulls)
    {
        long ring = FighterHelm.Radius(f.Class, _helm.Least(f.Class)), room = Data.Params.FighterRoomM * 1000L;
        int across = SpaceMath.Wrap((long)home.M.H + way + SpaceMath.QuarterTurn);
        for (long out2 = GateMm; out2 >= 0; out2 -= GateMm / 4)
        {
            var (x, y) = LeeOf(home.Class, home.M, way, out2);
            bool open = false;
            for (int s = -1; s <= 1 && !open; s += 2)
            {
                long cx = x + s * SpaceMath.Scale(ring, SpaceMath.Sin(across)), cy = y + s * SpaceMath.Scale(ring, SpaceMath.Cos(across));
                open = SpaceMath.Length(cx, cy) < Scene.RadiusMm - ring - room && Scene.RockCircles.All(r => SpaceMath.Length(r.X - cx, r.Y - cy) > r.R + ring + room)
                    && hulls.All(h => h.Id == home.Id || Routes.Near(h.AX, h.AY, h.BX, h.BY, cx, cy) > ring + room);
            }
            if (!open) return false;
        }
        return true;
    }

    /// <summary>It is on that side of its way in on which the flames of the engines are.</summary>
    private static bool Astern(int way, long beside) => SpaceMath.Wrap(way) < SpaceMath.HalfTurn ? beside > 0 : beside < 0;

    /// <summary>The place so far out on this side of a ship, from where squadrons land on it: on the hull line, the nearer to an end the more they come from there.</summary>
    private static (long X, long Y) LeeOf(SpaceClass c, in Motion ship, int way, long out2)
    {
        int h = SpaceMath.Wrap((long)ship.H + way);
        var (x, y) = Sight.OnHull(c, ship, (int)SpaceMath.Scale(LandsAt, SpaceMath.Cos(SpaceMath.Wrap(way))));
        return (x + SpaceMath.Scale(out2, SpaceMath.Sin(h)), y + SpaceMath.Scale(out2, SpaceMath.Cos(h)));
    }
    /// <summary>It can still turn to the place where it lands: that one lies in neither of the two circles it would fly. Else it flew past, out and round once more. rule: m7-space-battle §14.3 (Recall)</summary>
    private bool TurnsTo(SpaceShip f, SpaceShip home)
    {
        var (x, y) = LeeOf(home.Class, home.M, f.Squadron!.Way, 0);
        long dx = x - f.M.Xmm, dy = y - f.M.Ymm, sin = SpaceMath.Sin(f.M.H), cos = SpaceMath.Cos(f.M.H), ring = FighterHelm.Radius(f.Class, (f.M.Speed + _helm.Least(f.Class)) / 2);
        long ahead = SpaceMath.Scale(dx, sin) + SpaceMath.Scale(dy, cos), beside = Math.Abs(SpaceMath.Scale(dx, cos) - SpaceMath.Scale(dy, sin));
        return SpaceMath.Length(ahead, beside - ring) >= ring;
    }
    /// <summary>On its last stretch: beside the hull, clear of it, away from it, and it can not turn to its place any more. rule: m7-space-battle §14.3 (Recall)</summary>
    private bool FliesPast(SpaceShip f, SpaceShip home)
    {
        long gap = Gap(f.Class, f.M, home.Class, home.M);
        if (gap <= PastMm || f.Squadron!.Tries < TriesTicks && TurnsTo(f, home)) return false;
        var on = f.M; on.X += on.VX; on.Y += on.VY;
        return Gap(f.Class, on, home.Class, home.M) > gap;
    }
    private const long PastMm = 150_000;            // nearer than this it can not turn off any more without touching the hull
    private const long OnDeckMm = 60_000;           // on its last stretch it is in when it is so near to the hull line, wherever that is
    private const int LandsAt = 400; // thousandths of the length ahead of the middle, for one that comes from right ahead

    /// <summary>How far it is out on this side, and how far beside the line that leads in.</summary>
    private static (long Ahead, long Beside) FromLee(in Motion m, SpaceClass c, in Motion ship, int way)
    {
        var (x, y) = LeeOf(c, ship, way, 0);
        int h = SpaceMath.Wrap((long)ship.H + way);
        long dx = m.Xmm - x, dy = m.Ymm - y, sin = SpaceMath.Sin(h), cos = SpaceMath.Cos(h);
        return (SpaceMath.Scale(dx, sin) + SpaceMath.Scale(dy, cos), SpaceMath.Scale(dx, cos) - SpaceMath.Scale(dy, sin));
    }

    /// <summary>The carrier is gone: those aboard are lost with it. rule: m7-space-battle §14.3</summary>
    private void LoseHangar(SpaceShip s)
    {
        WithItsHangar(s);
        foreach (var f in _fighters)
            if (!f.Gone && f.Squadron!.Carrier == s.Id && f.Squadron.Home) { f.LastBy = s.LastBy; Die(f); }
    }

    // ---- what the screen may ask. rule: m7-space-battle §14.13

    private FighterView FighterOf(SpaceShip f, bool own)
    {
        var v = new FighterView(f.Id, f.Class, f.Hull, f.Shield, f.SeenBy) { Motion = f.Out ? f.M : null, Group = f.Id, Docks = f.Out && f.Squadron!.State == FighterState.Docking };
        var w = f.Squadron!;
        return !own ? v : v with
        {
            Carrier = w.Carrier, State = w.State, Torpedoes = w.Torpedoes, ReadyAt = w.ReadyAt, Leaves = w.Leaves, Order = w.Then is { Kind: not SpaceOrderKind.Launch } then ? then : f.Order, Behaviour = f.Behaviour, Waits = w.Holds, GoesIn = w.Now, Ready = Ready(f), OnCall = OnCall(f),
            Prey = w.Prey >= 0 && Seen(f.Side, _units[w.Prey]) ? w.Prey : -1, Guards = f.Out && w.State == FighterState.Flying ? (f.Order is { Kind: SpaceOrderKind.Recall } && Haven(f) == null ? Ward(f) : Guards(f))?.Id ?? -1 : -1, /* called home, and nobody has room for it: it goes on as if nobody had told it anything */ Leg = w.Leg, LandsOn = f.Out && f.Order is { Kind: SpaceOrderKind.Recall } ? Haven(f)?.Id ?? -1 : -1,
            Group = _fighters.First(q => !q.Gone && q.Side == f.Side && q.Squadron!.Carrier == w.Carrier && SameOrder(q, f)).Id,
        };
    }

    /// <summary>They do the same: nothing but defend their carrier, or the same order to the same place or unit. rule: m7-space-battle §14.4</summary>
    private bool SameOrder(SpaceShip a, SpaceShip b)
    {
        SpaceOrder? One(SpaceShip f) => f.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == f.Squadron!.Carrier ? null : f.Order;
        if (One(a) is not { } x || One(b) is not { } y) return One(a) == One(b);
        return x.Kind == y.Kind && x.Target == y.Target && x.Points.AsSpan().SequenceEqual(y.Points.AsSpan());
    }

    /// <summary>
    /// What an attack of these units on this one would do now, for each class of squadron among them, as far as their side can see it. Ships among the units are passed
    /// over: <see cref="FireLines"/> answers for them. rule: m7-space-battle §14.13
    /// </summary>
    public IReadOnlyList<StrikeView> Strike(IEnumerable<int> units, int target)
    {
        var all = units.Distinct().Select(Fighter).Where(f => f is { Gone: false }).Select(f => f!).GroupBy(f => f.Class.Name).OrderBy(g => g.Key, StringComparer.Ordinal);
        var list = new List<StrikeView>();
        if (target < 0 || target >= _units.Length || _units[target].Gone) return list;
        var t = _units[target];
        long shield = all.Any() ? ShieldAgainst(all.First().First(), t, all.First().First().Side) : 0;
        foreach (var g in all)
        {
            var c = g.First().Class;
            bool shoots = c.Batteries.Any(b => SpaceDamage.Worth(Data.Weapon(b.Gun), b.ShotMilli, t.Class, shield > 0) > 0), torpedoes = t.Squadron == null && g.Any(f => f.Squadron!.Torpedoes > 0), up = shield > 0;
            list.Add(new StrikeView(c.Name, g.Count(), shoots, t.Squadron == null && up, torpedoes && !up, t.Squadron == null && c.Fighter!.Bomber && !torpedoes, !shoots, Lives(c, t.Class)));
        }
        return list;
    }

    /// <summary>Its hull and shield against what the CIWS of the stronger side of that ship does to it, hits and manoeuvre counted. rule: m7-space-battle §14.13</summary>
    private int Lives(SpaceClass f, SpaceClass ship)
    {
        long most = 0;
        foreach (var arc in Enum.GetValues<GunArc>())
        {
            long sum = 0;
            foreach (var b in ship.Batteries)
                if (b.Arc == arc && b.Gun == GunKind.Ciws)
                    sum += b.Shells * SpaceDamage.AtFighter(Data.Weapon(b.Gun), b.ShotMilli, ship.Maneuver, f) * Data.Weapon(b.Gun).HitMilli[(int)f.Size] / 1000 * SecondTicks / b.ReloadTicks;
            most = Math.Max(most, sum);
        }
        return most == 0 ? -1 : (int)((f.HullMilli + f.ShieldMilli) * SecondTicks / Math.Max(1, SpaceDamage.Dialled(Data, most, GunKind.Ciws, true)));
    }

    /// <summary>The part of the state number that squadrons add. rule: m7-space-battle §17.1</summary>
    private void AddFighters(ref StateMark h)
    {
        foreach (var f in _fighters)
        {
            var w = f.Squadron!;
            h.Add(f.M); h.Add(f.Order); h.Add(w.Then); h.Add(w.Carrier); h.Add((int)w.State); h.Add(w.Torpedoes); h.Add(w.ReadyAt); h.Add((w.Leaves ? 1 : 0) + (w.Lined ? 2 : 0) + (w.Own ? 4 : 0) + (w.Told ? 8 : 0) + (w.Stays ? 16 : 0) + (w.Free ? 32 : 0)); h.Add(w.Side); h.Add(w.Round); if (w.Holds || w.Now) h.Add(w.Now ? 2 : 1); h.Add(w.Leg); h.Add((int)w.Run); h.Add(w.From); h.Add(w.End); h.Add(w.DroppedAt); h.Add(w.Prey); h.Add(w.Turned); h.Add(w.ApartUntil); h.Add(w.LostSince); if (w.Berth >= 0) h.Add(w.Berth); if (w.Way != SquadronState.NoWay || w.Tries > 0) { h.Add(w.Way); h.Add(w.Tries); }
            AddFight(ref h, f);
        }
        if (_fighters.Length > 0) foreach (var s in _ships) h.Add(s.BayFreeAt);
    }
}
