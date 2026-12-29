using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>One battery of a ship of one's own: its next turn, and at whom. rule: m7-space-battle §17.2</summary>
public readonly record struct GunView(GunArc Arc, GunKind Gun, int ShellsLeft, int Target, int NextTurn);

/// <summary>
/// One ship as a side may know it. An enemy has no order, no plan and no guns here; what is broken on it can be seen. Thousandths of a point.
/// rule: m7-space-battle §17.2
/// </summary>
public sealed record ShipView(int Id, SpaceClass Class, Motion Motion, Thrust Thrust, long Hull, long Shield, int SeenBy, int State, ImmutableArray<int> Systems)
{
    public int Side => Class.Side;
    public SpaceOrder? Order { get; init; }
    public Plan? Plan { get; init; }
    /// <summary>Which waypoint of its order it passes next, counted from 0. rule: m7-space-battle §7.7, §17.2</summary>
    public int Leg { get; init; }
    /// <summary>The waypoints of its order that the plan does not reach yet: the ship lays out its way there later. rule: m7-space-battle §7.7, §17.2</summary>
    public ImmutableArray<(long X, long Y)> WayAhead { get; init; } = ImmutableArray<(long X, long Y)>.Empty;
    /// <summary>It hardly moves because of this ship, which is near and in its way; -1 = a rock or the edge. rule: m7-space-battle §7.9</summary>
    public int? WaitsFor { get; init; }
    /// <summary>It turns on the spot, or nearly, as its way asks for. rule: m7-space-battle §7.9</summary>
    public bool Turning { get; init; }
    /// <summary>Own ships only: where its nose turns when nothing burns that needs it. rule: m7-space-battle §5.3, §10.4</summary>
    public FreeNose Nose { get; init; }

    /// <summary>
    /// How an own ship flies on, tick after tick, the first one the tick after this view: along its plan, or braking without one, and with its nose where the battle itself will turn it, worked
    /// out by the same lines. Exact for the next tick as long as nothing new happens in it. For the picture, which runs a moment ahead of the battle (order 170). It never ends. rule: m7-space-battle §5.3
    /// </summary>
    public IEnumerable<(Motion M, Thrust T)> FliesOn(int tick)
    {
        var m = Motion;
        for (int k = Plan == null ? 0 : tick - Plan.Start; ; k++)
        {
            Thrust t;
            if (Plan != null && k < Plan.Frames.Length)
            {
                var step = Plan.Frames[k].M;
                t = Plan.Frames[k].T;
                Nose.Turn(Class, Plan, k, m, ref step);
                m = step;
            }
            else
            {
                t = SimpleEnemy.Drifts(this) || HeldBy != null ? Thrust.None : Flight.Brake(Class, m);
                Flight.Move(ref m, t, Class.TopSpeed);
                Nose.Turn(Class, ref m);
            }
            yield return (m, t);
        }
    }

    /// <summary>It is after an armoured ship whose shield is up, can do nothing to it with its guns, and waits out of its reach until the shield has fallen. rule: m7-space-battle §19.6</summary>
    public bool Waits { get; init; }
    /// <summary>It leaves its order or its place for a while to clear the way of this friend. rule: m7-space-battle §7.10, §10.8</summary>
    public int? MakesWayFor { get; init; }
    /// <summary>It is in its place in a formation and flies as this ship does, its leader; null while it is still on its way there, for the leader itself, and for an enemy. rule: m7-space-battle §25.4</summary>
    public int? InStep { get; init; }
    /// <summary>It attacks from behind and is still on its way round its target. rule: m7-space-battle §23.3</summary>
    public bool GoesRound { get; init; }
    /// <summary>It escorts its friend at the stern, where a small enemy would shoot at the engines. rule: m7-space-battle §8 (Escort)</summary>
    public bool GuardsStern { get; init; }
    /// <summary>It is to get behind a ship that is faster than it is: it tries. rule: m7-space-battle §10.10</summary>
    public bool TooSlow { get; init; }
    /// <summary>The tick in which its shield, which is down, begins to come back when nothing hits it before; -1 while it is up, and when it never will. rule: m7-space-battle §12.7</summary>
    public int ShieldBackAt { get; init; } = -1;
    /// <summary>It is open to squadrons, its shield does not count for them: none of its guns hurts a shield and too few CIWS guns reach it, as far as this side sees who covers it. rule: m7-space-battle §14.16</summary>
    public bool Uncovered { get; init; }
    /// <summary>The tick in which its shield is warm; 0: it is; -1: it is cold until the ship fights. Of an enemy in sight too. rule: m7-space-battle §12.12</summary>
    public int WarmAt { get; init; }
    /// <summary>It has the order to leave the field; an enemy in sight shows it too. rule: m7-space-battle §19.4</summary>
    public bool Leaving { get; init; }
    /// <summary>The tick in which it will be gone: of an own ship as soon as its way to the edge is laid out, of an enemy when its count runs; -1 = not known. rule: m7-space-battle §19.4</summary>
    public int LeavesAt { get; init; } = -1;
    /// <summary>The tick in which the front takes an own ship out of the battle when it flies on as it does now; -1 = never, as things stand. rule: m7-space-battle §27.3</summary>
    public int FrontAt { get; init; } = -1;
    /// <summary>Why an own ship can never leave this battle: "dock", "engines" or "jump"; null when it can. rule: m7-space-battle §19.3, §31.8</summary>
    public string? CannotLeave { get; init; }
    internal const string Dock = "dock";
    /// <summary>An own ship that lies in its dock, and a raid has come for it: nobody sends it away. rule: m7-space-battle §31.8</summary>
    internal bool Docked => CannotLeave == Dock;
    public SpaceBehaviour? Behaviour { get; init; }
    /// <summary>Own ships only: Passive, and told so under fire: no hit ends that. rule: m7-space-battle §24.7</summary>
    public bool StaysQuiet { get; init; }
    /// <summary>Own ships only: this friend has stood for two seconds before at least half of the turrets that could fire at its target, and they fire at nobody else; -1 = nobody. rule: m7-space-battle §11.9</summary>
    public int FriendInTheWay { get; init; } = -1;
    /// <summary>Those turrets; none as long as <see cref="FriendInTheWay"/> is nobody. rule: m7-space-battle §11.9</summary>
    public ImmutableArray<string> Waiting { get; init; } = ImmutableArray<string>.Empty;
    /// <summary>The Admiral of its side is aboard; of an enemy too, as soon as it is seen. rule: m7-space-battle §28.4</summary>
    public bool Flagship { get; init; }
    /// <summary>Its field generator; null when its class has none, and for an enemy whose field is off. rule: m7-space-battle §21.2</summary>
    public FieldView? Field { get; init; }
    /// <summary>It is at the edge and wants to leave, and this holds its count; so many ticks are left of that, -1 when it is not there. rule: m7-space-battle §21.1</summary>
    public JumpHold JumpHeld { get; init; }
    public int JumpLeft { get; init; } = -1;
    /// <summary>Its hold beam: of an own ship that has one, of an enemy while the beam is on. rule: m7-space-battle §22</summary>
    public BeamView? Beam { get; init; }
    /// <summary>The ship whose beam holds it; null = none does. Such a ship cannot fly; it turns and fires. rule: m7-space-battle §22.3</summary>
    public int? HeldBy { get; init; }
    /// <summary>From how far off the enemy sees an own ship now; null for an enemy. rule: m7-space-battle §24.5</summary>
    public Showing? Showing { get; init; }
    public ImmutableArray<GunView> Guns { get; init; } = ImmutableArray<GunView>.Empty;
    /// <summary>One of its guns still fires; false for every enemy, whose guns nobody sees. rule: m7-space-battle §8</summary>
    public bool Armed => Guns.Any(g => g.ShellsLeft > 0);
    public Fighting Fighting => new(Class, Hull, Shield, Systems[(int)SpaceSystem.Weapons]);
    /// <summary>The fight is about getting this ship home: a click for several leaves it out. rule: m7-space-battle §19.6 (order 230)</summary>
    public bool ComesHome { get; init; }
}

/// <summary>
/// A squadron as a side may know it. Of an enemy's: class, motion, hull, shield and who sees it. Of one's own, aboard or outside: everything. They are not among the
/// ships of the view. Thousandths of a point. rule: m7-space-battle §14.13
/// </summary>
public sealed record FighterView(int Id, SpaceClass Class, long Hull, long Shield, int SeenBy)
{
    /// <summary>It is on its last stretch home, less than 600 m from the hull and straight at it: whoever sees it sees that, an enemy's too. For the picture alone: no computer admiral may read it. rule: m7-space-battle §14.13</summary>
    public bool Docks { get; init; }
    public int Side => Class.Side;
    /// <summary>Null while it is aboard.</summary>
    public Motion? Motion { get; init; }
    /// <summary>The ship it belongs to; -1 for one that has none, and for an enemy's.</summary>
    public int Carrier { get; init; } = -1;
    /// <summary>Those with the same number fly together and do the same: it is the lowest number among them. An order to some of a wing splits it. rule: m7-space-battle §14.4</summary>
    public int Group { get; init; }
    /// <summary>Null for an enemy's, as are the next ones.</summary>
    public FighterState? State { get; init; }
    public int Torpedoes { get; init; }
    /// <summary>The tick in which it has its torpedoes again; -1 = it is not waiting for any.</summary>
    public int ReadyAt { get; init; } = -1;
    /// <summary>It is aboard and has been told to come out: it does as soon as it is ready and the bay is free.</summary>
    public bool Leaves { get; init; }
    /// <summary>Null: it defends its carrier. rule: m7-space-battle §14.5</summary>
    public SpaceOrder? Order { get; init; }
    public SpaceBehaviour? Behaviour { get; init; }
    /// <summary>It was sent at a ship whose shield holds, and waits beside a friend until that is down. The same order once more sends it in at once. rule: m7-space-battle §14.7</summary>
    public bool Waits { get; init; }
    /// <summary>It was told a second time and goes in without waiting. rule: m7-space-battle §14.7</summary>
    public bool GoesIn { get; init; }
    /// <summary>A bomber that is aboard with its torpedoes and starts by itself when the shield of an enemy is nearly down. rule: m7-space-battle §14.13, §14.17</summary>
    public bool Ready { get; init; }
    /// <summary>The same, and also for one that flies home for new torpedoes or takes them aboard: nobody has called it home. rule: m7-space-battle §14.13, §14.17</summary>
    public bool OnCall { get; init; }
    /// <summary>The enemy squadron it is after without an order for it; -1 = none, and for an enemy's.</summary>
    public int Prey { get; init; } = -1;
    /// <summary>The friend round which it flies now: its carrier, the biggest ship of its side when it has none, the one it was told to guard, or the one beside which it waits; also when it was called home and no ship has room for it; -1 = none, and for an enemy's. rule: m7-space-battle §14.13</summary>
    public int Guards { get; init; } = -1;
    /// <summary>Of the places of its order the next one.</summary>
    public int Leg { get; init; }
    /// <summary>It is out and flies to this ship to land there, called or by itself, -1 = to none: a bomber that was sent at an enemy whose shield holds waits on a deck, when there is one with room. What it was told (Order) it does from there. rule: m7-space-battle §14.13, §14.17</summary>
    public int LandsOn { get; init; } = -1;
}

/// <summary>
/// What an attack of the squadrons of one class on this target would do now. Shoots: their guns hurt it. ShieldUp: its shield holds, and the torpedoes stay aboard
/// until it is down. Now: it is down, and the torpedoes go. Empty: bombers without torpedoes, they strafe. Glances: their guns do nothing there.
/// LivesTicks: so long one of them lives within the reach of the target's own CIWS, -1 = it has none. rule: m7-space-battle §14.13
/// </summary>
public readonly record struct StrikeView(string Class, int Count, bool Shoots, bool ShieldUp, bool Now, bool Empty, bool Glances, int LivesTicks);

/// <summary>Where an enemy was when it went out of sight. rule: m7-space-battle §13.6</summary>
public sealed record MarkView(int Id, SpaceClass Class, Motion Motion, int Tick);

/// <summary>What one side knows after a tick; side null = everything, for the film and the log. It is a copy: a battle that goes on does not change it. rule: m7-space-battle §17.2</summary>
public sealed record SpaceView(int Tick, int? Side, SpaceData Data, SpaceScene Scene, ImmutableArray<ShipView> Ships, ImmutableArray<MarkView> Marks, SpaceResult? Result)
{
    /// <summary>So many more squadrons this ship of one's own can take aboard: those without a ship land there. rule: m7-space-battle §14.3, §14.18</summary>
    public int FreePlaces(ShipView s) => Math.Max(0, s.Class.Hangar - Fighters.Count(f => f.Side == s.Side && (f.Carrier == s.Id || f.LandsOn == s.Id)));
    /// <summary>The side that has nothing left that could hurt an enemy, while the other side has: it is about to have lost. Null = none. rule: m7-space-battle §15.3</summary>
    public int? Helpless { get; init; }
    /// <summary>In so many ticks that side has lost, when nothing changes; -1 = nobody is helpless, or its time does not run: it is kept by a field, or it is one that is hunted, runs or guards; or nobody can say it, see <see cref="HelplessShot"/>. Both sides know it. rule: m7-space-battle §15.3</summary>
    public int HelplessIn { get; init; } = -1;
    /// <summary>One of its ships is being shot to pieces, and that will last longer than its time: it has lost when the hits stop. rule: m7-space-battle §15.3 (QA-238)</summary>
    public bool HelplessShot { get; init; }
    /// <summary>A ship in its dock, all that is left of its side, that gives up when an armed enemy has had it in reach for long enough. Both sides know it. Null = none. rule: m7-space-battle §31.8</summary>
    public DockAlone? DockAlone { get; init; }
    /// <summary>The side of which next to nothing is left: both know it. A ship of it that leaves is seen from everywhere, with the tick in which it will be gone. Null = none. rule: m7-space-battle §19.10</summary>
    public int? Broken { get; init; }
    /// <summary>One's own squadrons, aboard or outside, and those of the enemy that are seen, by number. rule: m7-space-battle §14.13</summary>
    public ImmutableArray<FighterView> Fighters { get; init; } = ImmutableArray<FighterView>.Empty;
    /// <summary>An enemy field keeps this side in the battle; null = none does. rule: m7-space-battle §21.3</summary>
    public Trap? Trapped { get; init; }
    /// <summary>The tick in which a field lets this side go, and the tick in which this side's own field lets the enemy go, when nobody hits one of them until then; -1 = no such thing is near. Told 30 s before. rule: m7-space-battle §21.8</summary>
    public int FreeAt { get; init; } = -1;
    public int LetsGoAt { get; init; } = -1;
    /// <summary>All of the others that are still here run, and this side may let them go. rule: m7-space-battle §19.11</summary>
    public bool MayLetGo { get; init; }
    /// <summary>So many of the ships that the battle is about are still on the field; -1 without a task. Both sides know it. rule: m7-space-battle §31.7</summary>
    public int TaskLeft { get; init; } = -1;
    /// <summary>How fast the fastest of them is in millimetres a second, 0 without a ship: which classes the battle is about stands on its page, both sides know it. rule: m7-space-battle §30.9, §31.7</summary>
    public long TaskPace => Scene.Task is { Ships.IsEmpty: false } task ? task.Ships.Max(i => Data[Scene.Ships[i].Class].TopSpeed) : 0;
    /// <summary>The ship that has stood longest at the place that the battle is about, and since how many ticks; (-1, 0) = nobody stands there. Both sides know it. rule: m7-space-battle §31.9</summary>
    public (int Ship, int Ticks) TaskHeld { get; init; } = (-1, 0);
    /// <summary>How many big ships stand there, that one too: each has its own clock, so when it is gone the others go on with theirs (<see cref="SpaceTask.OneCount"/>: only that one has a clock, the next begins anew). rule: m7-space-battle §31.9</summary>
    public int TaskThere { get; init; }
    /// <summary>A ship of the guard stops the count.</summary>
    public bool TaskStops { get; init; }
    /// <summary>The engines this side sees burning beyond its sight, by number. rule: m7-space-battle §24</summary>
    public ImmutableArray<Contact> Contacts { get; init; } = ImmutableArray<Contact>.Empty;
    /// <summary>The attackers' edge while it moves in; null while it is where it was. rule: m7-space-battle §27.5</summary>
    public Front? Front { get; init; }
    /// <summary>So much harder all guns of this side hit while its Admiral is aboard, per cent; nothing is known of the enemy's. rule: m7-space-battle §28.4</summary>
    public int AdmiralPercent { get; init; }
    /// <summary>Its own ships that wait in the Deep, the next one first, and the tick in which that one comes out; -1 = there is no room for it. rule: m7-space-battle §32.5</summary>
    public ImmutableArray<int> Reserve { get; init; } = ImmutableArray<int>.Empty;
    public int NextAt { get; init; } = -1;
    /// <summary>A field that this side knows of, its own or one that holds it, keeps everybody in the Deep: nobody comes in, and the seconds up to <see cref="NextAt"/> stand still. rule: m7-space-battle §21.6</summary>
    public bool Shut { get; init; }
    /// <summary>The enemy ships that this side knows to be gone, destroyed or away. rule: m7-space-battle §17.2</summary>
    public ImmutableArray<int> KnownGone { get; init; } = ImmutableArray<int>.Empty;
    /// <summary>The enemy in sight that does this side the most harm now; -1 = none, or nobody asks for a side. rule: m7-space-battle §17.7</summary>
    public int Worst { get; init; } = -1;
    /// <summary>What that one has done to this side in the last twenty seconds, thousandths of a point; 0 = they have done next to nothing yet, and it is marked for its guns. rule: m7-space-battle §17.7</summary>
    public long WorstHarm { get; init; }
    public ShipView? Ship(int id) => Ships.FirstOrDefault(s => s.Id == id);
}

public sealed partial class SpaceBattle
{
    /// <summary>What this side knows now. rule: m7-space-battle §17.2</summary>
    public SpaceView View(int? side)
    {
        var ships = _ships.Where(s => side is int k ? Seen(k, s) : !s.Gone).Select(s =>
        {
            var v = new ShipView(s.Id, s.Class, s.M, s.Thrust, s.Hull, s.Shield, s.SeenBy, s.State, s.Systems.ToImmutableArray()) 
                { WarmAt = s.WarmAt, Flagship = _flag[s.Side] == s.Id, ComesHome = ComesHome(s), Uncovered = Uncovered(s, side), Leaving = s.Leaving, LeavesAt = s.JumpHeld != JumpHold.None ? -1 : Exposed(s) && Retreats(s) && CannotLeave(s) == null ? LeavesAt(s) : s.JumpAt, JumpHeld = s.JumpHeld, JumpLeft = s.JumpAt >= 0 ? s.JumpAt - Tick : s.JumpHeld != JumpHold.None ? Data.Params.JumpTicks : -1, Field = FieldOf(s, side == null || s.Side == side), Beam = BeamOf(s, side == null || s.Side == side), HeldBy = s.Caught ? s.CaughtBy : null };
            return side == null || s.Side == side
                ? v with { Order = s.Said, Plan = s.Plan, Leg = s.Leg, InStep = InStep(s), FrontAt = FrontAt(s), WayAhead = Ahead(s), WaitsFor = HeldUp(s), Turning = TurnsOnTheSpot(s), Nose = NoseOf(s), Waits = s.Waiting, GoesRound = s.Order?.Manner == AttackManner.FromBehind && !s.Waiting && s.Attack.Post.Kind == PostKind.Waiting, GuardsStern = s.Order?.Kind == SpaceOrderKind.Escort && s.Attack.Post.Kind == PostKind.Guard, MakesWayFor = s.YieldsTo >= 0 ? s.YieldsTo : null, TooSlow = TooSlow(s, s.Order), ShieldBackAt = ShieldBackAt(s), LeavesAt = LeavesAt(s), CannotLeave = CannotLeave(s), Behaviour = s.Behaviour, StaysQuiet = s.StaysQuiet, Showing = ShowingOf(s, IsQuiet(s), Burns(s)), Guns = s.Guns.Select((g, i) => GunOf(s, i, g)).ToImmutableArray(), FriendInTheWay = SilencedBy(s), Waiting = WaitingTurrets(s) } : v;
        });
        var marks = side is int own ? _marks[own].Select((m, i) => (m, i)).Where(x => x.m.Shown).Select(x => new MarkView(x.i, _ships[x.i].Class, x.m.M, x.m.Tick)) : Array.Empty<MarkView>();
        return new SpaceView(Tick, side, Data, Scene, ships.ToImmutableArray(), marks.ToImmutableArray(), Result)
        {
            Reserve = side is int mine ? Reserve(mine).Select(s => s.Id).ToImmutableArray() : ImmutableArray<int>.Empty, NextAt = side is int me && _due[me].Count > 0 && !GaveUp(me) ? _due[me][0] : -1, Shut = Shut,
            KnownGone = side is int told ? _ships.Where(s => s.Side != told && (s.GoneFor & Bit(told)) != 0).Select(s => s.Id).ToImmutableArray() : ImmutableArray<int>.Empty,
            MayLetGo = side is int lets && MayLetGo(lets), Worst = side is int hurt ? WorstFor(hurt).Id : -1, WorstHarm = side is int hit ? WorstFor(hit).Harm : 0,
            Helpless = Helpless, HelplessIn = HelplessEnds().In, HelplessShot = HelplessEnds().WithTheHits, Broken = Broken, DockAlone = NextToGiveUp(), TaskLeft = Scene.Task is { Kind: not SpaceTaskKind.Hold } about ? about.Count(_ships).There : -1, TaskHeld = LongestThere, TaskThere = _ships.Count(s => s.Holds > 0 || Scene.Task is { OneCount: true } && AtPlace(s)), TaskStops = GuardStops, AdmiralPercent = side is int led ? AdmiralPercent(led) : 0, Front = Front, FreeAt = side is int runs ? LetsGoAt(runs) : -1, LetsGoAt = side is int hunts ? LetsGoAt(1 - hunts) : -1, Trapped = side is int kept ? TrapOf(kept) : null, Contacts = side is int far ? ContactsOf(far) : ImmutableArray<Contact>.Empty,
            Fighters = _fighters.Where(f => side is int k ? Seen(k, f) : !f.Gone).Select(f => FighterOf(f, side == null || f.Side == side)).ToImmutableArray(),
        };
    }

    /// <summary>Who holds this ship up: only as long as it hardly moves and still wants to go somewhere. One that let another ship pass and is under way again, or is there, is not held up. rule: m7-space-battle §7.9</summary>
    private int? HeldUp(SpaceShip s) => s.WaitsFor is int who && s.M.Speed * HeldParts < s.Class.TopSpeed && (s.Plan != null || s.Search != null || s.RetryAt >= 0 || s.ShutBy >= 0) && !TurnsOnTheSpot(s)
        && (who < 0 || s.ShutBy == who || Apart(s.M, _ships[who].M) < Clear(s, _ships[who]) + HeldNearMm) ? who : null;
    private const int HeldParts = 4;             // slower than this part of its top speed
    private const long HeldNearMm = 1_000_000;   // and the other one is still so near: "Held up by the Warrant" stood there while that one was 6 km away and flying off (QA-201). rule: m7-space-battle §7.9

    /// <summary>It turns on the spot, or nearly, as its way asks for: that is no waiting. rule: m7-space-battle §7.9</summary>
    private static bool TurnsOnTheSpot(SpaceShip s) => HasWay(s) && s.M.Speed * CrawlPart < s.Class.TopSpeed && Math.Abs((long)s.M.W) * s.Class.QuarterTicks * TurnsParts > SpaceMath.QuarterTurn;
    private const int TurnsParts = 4;            // faster than this part of the pace at which it can turn

    internal static ImmutableArray<(long X, long Y)> Ahead(SpaceShip s) => s.Order is { Goes: true } o && s.Plan != null && s.PlannedTo < o.Points.Length - 1
        ? o.Points[(s.PlannedTo + 1)..] : ImmutableArray<(long X, long Y)>.Empty;

    private GunView GunOf(SpaceShip s, int i, GunState g)
    {
        var b = s.Class.Batteries[i];
        return new GunView(b.Arc, b.Gun, SpaceDamage.ShellsLeft(b.Shells, s.Hits(SpaceSystem.Weapons)), g.Booked.Count > 0 ? g.Booked[0].Target : -1, g.Turns.Length == 0 ? -1 : Math.Max(Tick, Due(g, b, 0)));
    }

    /// <summary>What a ship sees now. rule: m7-space-battle §13.2, §17.4</summary>
    public IReadOnlyList<(long X, long Y)> Outline(int ship) => OutlineAt(ship, _ships[ship].M.Xmm, _ships[ship].M.Ymm);

    /// <summary>What a ship would see from this place, in millimetres.</summary>
    public IReadOnlyList<(long X, long Y)> OutlineAt(int ship, long x, long y) => Sight.Outline(Sight.From(_ships[ship].Class, x, y));
}
