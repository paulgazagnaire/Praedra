using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>One tick of a plan: where the ship is after it, and what pushed in it.</summary>
public readonly record struct Frame(Motion M, Thrust T);

/// <summary>How far down the list of ways the planner had to go. rule: m7-space-battle §7.4</summary>
public enum PlanKind { Normal = 0, GiveWay = 1, TightLightUp = 2, Slower = 3, StopFirst = 4, LastWay = 5 }

/// <summary>A flight worked out ahead and stored tick by tick; the battle plays it. rule: m7-space-battle §7.1</summary>
public sealed class Plan
{
    /// <summary>Frame k is the ship after tick <see cref="Start"/> + k + 1.</summary>
    public required Frame[] Frames { get; init; }
    public required int Start { get; init; }
    /// <summary>The last frame in which the main engines burn, -1 for none: after it the nose is free. rule: m7-space-battle §5.3</summary>
    public required int LastBurn { get; init; }
    /// <summary>Which engines are lit after each frame, for a new plan that starts there.</summary>
    internal Burners[] Burners { get; init; } = Array.Empty<Burners>();
    public required bool Astern { get; init; }
    public required PlanKind Kind { get; init; }
    /// <summary>The place asked for, or the nearest free one. Millimetres.</summary>
    public required long GoalX { get; init; }
    public required long GoalY { get; init; }
    /// <summary>It leaves moving ships to the safe stop. rule: m7-space-battle §7.5</summary>
    public bool Bold { get; init; }
    /// <summary>It was laid out under way because another ship was there: when that one has gone on there may be a much sooner way. rule: m7-space-battle §7.5</summary>
    public bool Anew { get; init; }
    /// <summary>Only the braking of a ship that has no way yet: it comes to rest, but it has not arrived. rule: m7-space-battle §7.9</summary>
    internal bool OnlyStops { get; init; }
    /// <summary>The frame in which a flight round a target turns back to the other side, -1 for never. rule: m7-space-battle §10.3</summary>
    internal int TurnBack { get; init; } = -1;
    /// <summary>Of an order with waypoints: which of them the first of <see cref="Passes"/> belongs to. rule: m7-space-battle §7.7</summary>
    internal int FirstPoint { get; init; }
    /// <summary>The ticks in which its waypoints are passed; the last is the one in which it comes to rest.</summary>
    internal int[] Passes { get; init; } = Array.Empty<int>();
    /// <summary>How it was put together, so that it can be flown again from a place close by. rule: m7-space-battle §17.3</summary>
    internal ImmutableArray<Piece> Pieces { get; init; } = ImmutableArray<Piece>.Empty;
    /// <summary>The tick in which this waypoint of the order is passed; long ago when the plan began behind it.</summary>
    internal int PassedAt(int point) => point < FirstPoint ? int.MinValue : Passes[point - FirstPoint];
    public int Arrive => Start + Frames.Length;

    /// <summary>What is left of this plan after tick <paramref name="now"/>, and from where the other one begins that one. rule: m7-space-battle §7.7</summary>
    internal Plan And(Plan on, int now, bool rests)
    {
        int skip = now - Start, keep = on.Start - now;
        var frames = new Frame[keep + on.Frames.Length];
        var burners = new Burners[frames.Length];
        Array.Copy(Frames, skip, frames, 0, keep); on.Frames.CopyTo(frames, keep);
        Array.Copy(Burners, skip, burners, 0, keep); on.Burners.CopyTo(burners, keep);
        int before = Math.Max(0, on.FirstPoint - FirstPoint);
        var pieces = (keep == 0 ? ImmutableArray<Piece>.Empty : Pieces.RemoveAll(p => p.To >= on.Pieces[0].To && (p.Later || !on.Pieces[0].Later))).Add(on.Pieces[0] with { Rests = rests });
        return new Plan
        {
            Frames = frames, Burners = burners, Start = now, LastBurn = on.LastBurn >= 0 ? keep + on.LastBurn : Array.FindLastIndex(frames, Math.Max(0, keep - 1), f => f.T.Main != 0),
            Astern = keep > 0 ? Astern : on.Astern, Kind = on.Kind, GoalX = on.GoalX, GoalY = on.GoalY, Bold = pieces.Any(p => p.Bold) || keep > 0 && Pieces.IsEmpty && Bold, Anew = Anew,
            FirstPoint = before > 0 ? FirstPoint : on.FirstPoint, Passes = Passes[..before].Select(t => Math.Min(t, on.Passes[0])).Concat(on.Passes).ToArray(), // two waypoints in one place: it is never past the first of them later than past the second
            Pieces = pieces,
        };
    }

    public Motion Rest => Lies ?? Frames[^1].M;
    /// <summary>The flight ends outside a berth beside a rock: there the ship will lie in the end, straight beside it. rule: m7-space-battle §6.2 (order 216)</summary>
    public Motion? Lies { get; internal set; }
    /// <summary>The tick in which it lies where it is to lie: when its flight ends, and with the last stretch into its berth if it has one.</summary>
    public int There => Arrive + Eases;
    internal int Eases;

    /// <summary>The whole plan as one number, worked out once: a plan never changes. rule: m7-space-battle §17.1</summary>
    internal long Mark => _mark ??= WorkOutMark();
    private long? _mark;

    private long WorkOutMark()
    {
        var h = new StateMark();
        h.Add(Start); h.Add(LastBurn); h.Add(TurnBack); h.Add(GoalX); h.Add(GoalY); h.Add((int)Kind); h.Add((Astern ? 1 : 0) + (Bold ? 2 : 0));
        foreach (var f in Frames) { h.Add(f.M); h.Add(f.T.Main); h.Add(f.T.JetX); h.Add(f.T.JetY); }
        foreach (var b in Burners) h.Add(b);
        return (long)h.Value;
    }
}

/// <summary>
/// One flight of a plan as the search found it: its route and how it is flown. Stops: it begins where the ship lies at the waypoint before; else where the
/// ship passes the one before that, in full flight. rule: m7-space-battle §7.7, §17.3
/// </summary>
internal sealed record Piece(Route Route, Style Style, int Wait, PlanKind Kind, Circle? Round, bool Bold)
{
    public int From { get; init; }
    public int To { get; init; }
    public bool Rests { get; init; }
    /// <summary>A sooner way for the last stretch of a list, from where the ship is under way on the one that was found first. rule: m7-space-battle §17.3</summary>
    public bool Later { get; init; }
}

/// <summary>Another ship as the planner sees it: its stored plan when it is known, else a guess. rule: m7-space-battle §7.5</summary>
internal sealed class Mover
{
    // rule: m7-space-battle §Numbers (in the code)
    private const int GoesOnTicks = 100; // where a flight goes on after the end of its plan: straight on for so long, at most

    private readonly Motion _now;
    private readonly Plan? _plan;
    private readonly int _tick;
    private readonly Motion[] _guess = Array.Empty<Motion>();
    private int _ahead; // the flight that is worked out starts so many ticks from now

    public int Id { get; }
    public SpaceClass Class { get; }
    /// <summary>It lies still, or its resting place is known.</summary>
    public bool Settled { get; }
    /// <summary>It lies still and will not move by itself.</summary>
    public bool Standing { get; }
    /// <summary>One of our own: it tells where it goes.</summary>
    public bool Friend { get; private init; }
    /// <summary>A shorter friend that lies still, waiting, with a place of its own to go to: a longer one does not look for another place because of it. rule: m7-space-battle §7.5</summary>
    public bool Leaves { get; init; }
    /// <summary>Its engines are shot out: it flies straight on and cannot brake for anybody.</summary>
    public bool Drifts { get; private init; }
    /// <summary>A small friend after the same enemy: whoever plans a flight keeps this share of the clear space to it, as far as there is that much now; 0 = nobody of that kind. rule: m7-space-battle §6.1</summary>
    public int Hunts { get; private set; }

    private Mover(int id, SpaceClass c, in Motion now, Plan? plan, int tick, bool settled, Motion[]? guess)
    {
        Id = id; Class = c; _now = now; _plan = plan; _tick = tick; Settled = settled; Standing = now.Speed == 0 && plan == null;
        if (guess != null) _guess = guess;
    }

    /// <summary>A friend: its plan is known, and without one it lies still or brakes. A plan that does not end at rest will go on.</summary>
    public static Mover Known(int id, SpaceClass c, in Motion now, Plan? plan, int tick, bool leaves = false) => new(id, c, now, plan, tick, plan == null || plan.Rest.Speed == 0, plan == null ? Braking(c, now) : null) { Friend = true, Leaves = leaves };

    /// <summary>A seen enemy: it flies straight on for a while, then stands; one that brakes will stop.</summary>
    public static Mover Seen(int id, SpaceClass c, in Motion now, bool brakes, int straightTicks)
    {
        if (now.Speed == 0) return new Mover(id, c, now, null, 0, true, null);
        if (brakes) return new Mover(id, c, now, null, 0, false, Braking(c, now));
        var g = new Motion[straightTicks];
        var m = now;
        for (int k = 0; k < g.Length; k++) { m.X += m.VX; m.Y += m.VY; g[k] = m; }
        if (g.Length > 0) { g[^1].VX = 0; g[^1].VY = 0; }
        return new Mover(id, c, now, null, 0, false, g);
    }

    /// <summary>A ship without engines, of either side.</summary>
    public static Mover Drifting(int id, SpaceClass c, in Motion now) => new(id, c, now, null, 0, now.Speed == 0, null) { Drifts = now.Speed > 0 };

    private static Motion[]? Braking(SpaceClass c, Motion m)
    {
        if (m.Speed == 0) return null;
        var g = new List<Motion>();
        while (m.VX != 0 || m.VY != 0) { Flight.Move(ref m, Flight.Brake(c, m), c.TopSpeed); g.Add(m); }
        return g.ToArray();
    }

    /// <summary>The same ship as if it braked now, as the safe stop would make it do: a friend, whatever its plan is, and an enemy that was taken to fly on. rule: m7-space-battle §7.5</summary>
    public Mover Braked()
    {
        if (_plan == null && (Friend || Drifts || _now.Speed == 0)) return this;
        if (_braked == null) { _braked = Friend ? Known(Id, Class, _now, null, _tick) : new(Id, Class, _now, null, _tick, false, Braking(Class, _now)); _braked._ahead = _ahead; }
        return _braked;
    }
    private Mover? _braked;

    /// <summary>The same friend for a ship of its own formation: until it is there, the others may fly over the place where it will come to lie. rule: m7-space-battle §25.4</summary>
    public Mover Underway() => new(Id, Class, _now, _plan, _tick, Settled && _now.Speed == 0, _guess.Length > 0 ? _guess : null) { Friend = Friend, Leaves = Leaves, Drifts = Drifts, _ahead = _ahead };

    /// <summary>The same friend for a small ship after the same enemy. rule: m7-space-battle §6.1</summary>
    public Mover Hunting(int percent) { var m = (Mover)MemberwiseClone(); m.Hunts = percent; m._braked = null; return m; }

    /// <summary>A big friend, for another big ship: for so many ticks their hulls lie over one another already; and the other one makes way for it. rule: m7-space-battle §6.1 (order 184)</summary>
    public int Over { get; private set; }
    public bool First { get; private set; }
    public Mover Beside(int over, bool first) { var m = (Mover)MemberwiseClone(); m.Over = over; m.First = first; m._braked = null; return m; }

    /// <summary>The same ship for a flight that starts so many ticks from now.</summary>
    public Mover Later(int ticks) { if (ticks == 0) return this; var m = (Mover)MemberwiseClone(); m._ahead += ticks; m._braked = null; return m; }

    /// <summary>Everything <see cref="At"/> depends on. rule: m7-space-battle §17.1</summary>
    public void AddTo(ref StateMark h)
    {
        h.Add(Id); h.Add(_now); h.Add(Drifts ? 1 : 0); h.Add(_tick); h.Add(_plan?.Mark ?? 0); h.Add(_guess.Length);
        if (_guess.Length > 0) { h.Add(_guess[0]); h.Add(_guess[^1]); }
    }

    /// <summary>The ship k ticks from now.</summary>
    public Motion At(int k)
    {
        k += _ahead;
        if (k <= 0) return _now;
        if (_plan != null)
        {
            int i = _tick + k - _plan.Start - 1, last = _plan.Frames.Length - 1;
            if (i <= last) return i < 0 ? _now : _plan.Frames[i].M;
            var m = _plan.Frames[last].M;
            int on = Math.Min(i - last, GoesOnTicks);
            m.X += on * m.VX; m.Y += on * m.VY;
            return m;
        }
        if (Drifts)
        {
            var m = _now;
            m.X += Math.Min(k, Planner.LongestFlight) * m.VX; m.Y += Math.Min(k, Planner.LongestFlight) * m.VY;
            return m;
        }
        return _guess.Length == 0 ? _now : _guess[Math.Min(k, _guess.Length) - 1];
    }

    public Motion Rest => _plan is { Lies: { } lies } ? lies : At(int.MaxValue / 2);
}

/// <summary>A way that was shown before, and from where. rule: m7-space-battle §7.10</summary>
internal sealed record Hint(Route Route, long X, long Y, ulong Corners = 0);

/// <summary>What the planner is asked for. Places in millimetres.</summary>
/// <summary>
/// The ways round many rocks that a ship has found in the last few seconds. It asks for nearly the same ones again and again: from a little further on, to a place beside
/// a target that has moved a little. They are held against everything that stands there now before they are used. rule: m7-space-battle §7.4 (The work is shared out)
/// </summary>
internal sealed class WaysLately
{
    private const int Ticks = 50;             // so old they may be,
    private const long FromMm = 1_500_000;    // so far the ship may have flown since,
    private const long GoalMm = 500_000;      // and so far the goal may have moved
    private const int NoneTicks = 10;         // that there was none is true for so long
    private const long NoneMm = 100_000;      // and so near to where it was asked
    private const int Most = 24;              // so many answers are kept

    private readonly List<(int Kind, int Tick, long X, long Y, (long X, long Y)[] Points, List<Route> Routes)> _found = new();

    public WaysLately Copy() { var c = new WaysLately(); c._found.AddRange(_found); return c; }

    public void Keep(int kind, int tick, long x, long y, List<(long X, long Y)> points, List<Route> routes)
    {
        _found.RemoveAll(f => tick - f.Tick > Ticks);
        if (_found.Count == Most) _found.RemoveAt(0);
        _found.Add((kind, tick, x, y, points.ToArray(), routes));
    }

    /// <summary>The same ways from here to these points, those that are still free; null when they have to be looked for.</summary>
    public List<Route>? Again(int kind, int tick, long x, long y, List<(long X, long Y)> points, IReadOnlyList<Circle> rooms)
    {
        int at = -1;
        long least = GoalMm + 1;
        for (int i = _found.Count - 1; i >= 0; i--)
        {
            var f = _found[i];
            if (f.Kind != kind || f.Points.Length != points.Count || tick - f.Tick > Ticks || SpaceMath.Length(x - f.X, y - f.Y) > FromMm) continue;
            long off = 0;
            for (int k = 0; k < points.Count; k++) off = Math.Max(off, SpaceMath.Length(points[k].X - f.Points[k].X, points[k].Y - f.Points[k].Y));
            if (off < least) { least = off; at = i; }
        }
        if (at < 0) return null;
        var was = _found[at];
        if (was.Routes.Count == 0) return least <= NoneMm && tick - was.Tick <= NoneTicks && SpaceMath.Length(x - was.X, y - was.Y) <= NoneMm ? was.Routes : null;
        var still = was.Routes.Select(r => Routes.FromHere(x, y, r.To(points), rooms)).OfType<Route>().ToList();
        return still.Count > 0 ? still : null;
    }
}

internal sealed record PlanRequest(SpaceClass Class, int EngineHits, Motion From, Burners Burners, int Tick, IReadOnlyList<(long X, long Y)> Points)
{
    public int? Facing { get; init; }
    /// <summary>Which of the order's waypoints the last of these is. rule: m7-space-battle §7.7</summary>
    public int PlansTo { get; init; }
    /// <summary>Null: whichever arrives sooner. rule: m7-space-battle §7.4, §8 (Back)</summary>
    public bool? Astern { get; init; }
    public IReadOnlyList<Mover> Movers { get; init; } = Array.Empty<Mover>();
    /// <summary>For a big ship: its big friends. It passes over them, and does not fly inside them. rule: m7-space-battle §6.1 (order 184)</summary>
    public IReadOnlyList<Mover> Friends { get; init; } = Array.Empty<Mover>();
    /// <summary>It may turn on the spot when there is no room to turn under way, and lie still to let another ship pass. rule: m7-space-battle §10.6</summary>
    public bool MaySpin { get; init; } = true;
    /// <summary>It has fired in the last half minute: it does not leave the fight for a way that a move would take. rule: m7-space-battle §10.12</summary>
    public bool Fights { get; init; }
    /// <summary>A shell or a round has struck it in the last few seconds. rule: m7-space-battle §10.7</summary>
    public bool UnderFire { get; init; }
    /// <summary>And it hardly moves, nor will it for a while: the way it is on is no reason to stay. rule: m7-space-battle §10.7</summary>
    public bool Stands { get; init; }
    /// <summary>No way to its target may keep it turning for longer in all, in ticks; 0: any may. rule: m7-space-battle §10.12</summary>
    public int TurnsAtMost { get; init; }
    /// <summary>It fights or escorts: it turns on the spot only when there is no other way at all; else also when that is much sooner. rule: m7-space-battle §10.6</summary>
    public bool KeepsWay { get; init; }
    /// <summary>It has changed the side on which it has its target a short while ago: it stays with that one. rule: m7-space-battle §10.11</summary>
    public bool KeepsSide { get; init; }
    /// <summary>It attacks: a bow-on ship that is far enough from its target flies no way that leads away from it. rule: m7-space-battle §10.3</summary>
    public bool Attacks { get; init; }
    /// <summary>A bow-on ship may go after its target at speed when that one runs away: nobody else big fights it here. rule: m7-space-battle §10.3</summary>
    public bool Follows { get; init; }
    /// <summary>The least share of its top speed it keeps under way; null: that of every ship. rule: m7-space-battle §10.6</summary>
    public int? WayPercent { get; init; }
    /// <summary>Escort: the enemy that decides on which side of the friend the place is, as far as its side knows. rule: m7-space-battle §8 (Escort)</summary>
    public Mover? Threat { get; init; }
    /// <summary>A small ship that attacks an armoured one: its place behind it. rule: m7-space-battle §10.10</summary>
    public Post Stern { get; init; }
    /// <summary>The ship it attacks is seen to slow down: it is taken to brake to rest from here. rule: m7-space-battle §7.5</summary>
    public bool TargetBrakes { get; init; }
    /// <summary>The ship this flight goes to.</summary>
    public Mover To(int target) => Movers.First(m => m.Id == target) is var t && TargetBrakes ? t.Braked() : t;
    /// <summary>It flies to that place whatever the two ships are. rule: m7-space-battle §23.3</summary>
    public bool ToPost { get; init; }
    /// <summary>The plain way wins, not the soonest: straight, else the short way round, bow first. rule: m7-space-battle §7.10</summary>
    public bool Plain { get; init; }
    /// <summary>The way that was shown last, for another place: the rocks are passed on the same sides. rule: m7-space-battle §7.10</summary>
    public Hint? Hint { get; init; }
    /// <summary>The way of the first of several ships that got this order together: the others pass the rocks on its side. rule: m7-space-battle §7.11</summary>
    public OneSide? Side { get; init; }
    /// <summary>For so long it has found no way under way, in ticks. rule: m7-space-battle §7.11, §10.6</summary>
    public int NoWayFor { get; init; }
    /// <summary>The ways round the rocks this ship has found lately; null when there are few rocks. rule: m7-space-battle §7.4 (The work is shared out)</summary>
    public WaysLately? Lately { get; init; }
    /// <summary>Only the last way, for the test of its own (T60).</summary>
    public bool OnlyLastWay { get; init; }
    /// <summary>The order has a turn: while it lets another ship pass it turns its nose to where it will fly. rule: m7-space-battle §25.3</summary>
    public bool TurnsMeanwhile { get; init; }
    /// <summary>Attack: the flight it is on, which it does not give up for little; null: none, or it has to leave it. rule: m7-space-battle §10.12</summary>
    public Begun? Begun { get; init; }
}

/// <summary>
/// One search for a flight. It may go on over several ticks: each trial starts from where the ship is in its own tick, and the ship flies the best way
/// found so far until a clearly better one turns up. rule: m7-space-battle §7.4 (The work is shared out)
/// </summary>
internal sealed class Search
{
    /// <summary>From where the next trial starts; new in every tick.</summary>
    public required PlanRequest Q { get; set; }
    public required List<Circle> Rooms { get; set; }
    /// <summary>An attack: the clouds in which neither the ship nor its target is count among the rooms. rule: m7-space-battle §10.9</summary>
    public bool RoundGas { get; set; }
    /// <summary>The clouds that an attack keeps out of, also those that it flies through because the way round is too long: nobody lies in one to fire. rule: m7-space-battle §10.9</summary>
    public List<Circle>? Clouds { get; set; }
    /// <summary>The trials still to fly; each step flies one at most.</summary>
    public IEnumerator<bool> Work { get; set; } = null!;
    public PlanReason Why { get; init; }
    public int Since { get; init; }
    /// <summary>It looks for the way on from this plan, to waypoint <see cref="To"/>. rule: m7-space-battle §7.7</summary>
    public Plan? On { get; set; }
    public int To { get; init; }
    /// <summary>The tick after which nothing it finds is of use.</summary>
    public long NotAfter { get; set; } = long.MaxValue;
    /// <summary>From where the plan comes to rest; else past the waypoint before in full flight.</summary>
    public bool Rests { get; init; }
    /// <summary>A sooner way for the last stretch of a list, from the plan's own place on that stretch. rule: m7-space-battle §17.3</summary>
    public bool Later { get; init; }
    /// <summary>The old plan stays unless a way is found that keeps clear of everybody. rule: m7-space-battle §7.6 (dodge)</summary>
    public bool OnlyClear { get; init; }
    /// <summary>The best slow flight comes to a rock within ten seconds under way. rule: m7-space-battle §10.6</summary>
    public bool Hemmed { get; set; }
    /// <summary>What the guns of a side-on ship would do in the next minute if it stayed and turned; 0 = it cannot fire from here. rule: m7-space-battle §10.11</summary>
    public long Stays { get; set; }
    /// <summary>It clears the way of a friend, and never counts on the safe stop for that. rule: m7-space-battle §10.8</summary>
    public bool Yields { get; init; }
    /// <summary>A way that is flown again: it needs no more room than the battle asks for. rule: m7-space-battle §17.3</summary>
    public bool NoSpare { get; init; }
    /// <summary>A small ship reckons with enemies that brake before they come into its space. rule: m7-space-battle §7.5 (order 174)</summary>
    public bool TheyBrake { get; set; }
    /// <summary>It takes no flight on which it would stand. rule: m7-space-battle §10.7 (order 174)</summary>
    public bool NoStand { get; set; }
    /// <summary>A trial flight of it ended because it lay over a big friend for too long; and now it looks for a flight without minding that. rule: m7-space-battle §6.1 (order 184)</summary>
    public (Mover Friend, Motion At)? Inside { get; set; }
    public bool Through { get; set; }
    /// <summary>It has a flight, and looks for another one only because that one leads through a big friend.</summary>
    public bool ForFriend { get; init; }
    /// <summary>It has a flight already, and that one stays when nothing is found.</summary>
    public bool HasFlight => OnlyClear || ForFriend;
    /// <summary>It has a good flight for a while yet: it flies that while it looks, and takes no makeshift one in the first second. rule: m7-space-battle §7.10 (order 216)</summary>
    public bool FliesOn { get; set; }
    /// <summary>The big friends it does not fly inside.</summary>
    public IReadOnlyList<Mover> Friends => Through ? Array.Empty<Mover>() : Q.Friends;
    /// <summary>The ship that lies still and shuts off the way: it goes up to that one. -1: nobody. rule: m7-space-battle §7.5</summary>
    public int ShutBy { get; set; } = -1;
    /// <summary>Attack: the target as the ship sees it now, and what the ship remembers of the attack.</summary>
    public Mover? Target { get; set; }
    public AttackState Attack;

    public Found? Best { get; set; }
    /// <summary>The best was found in this tick and still starts where the ship is.</summary>
    public bool Fresh { get; set; }
    /// <summary>What is looked for now has to be so much sooner than the best so far, in percent of its time.</summary>
    public int MustSave { get; set; }
    /// <summary>One that waits goes round its target: no trial counts that comes nearer to it than this. 0 = it may. rule: m7-space-battle §10.12, §19.6</summary>
    public long StaysOutMm { get; set; }
    /// <summary>There was another way, but not one that is worth turning about for. rule: m7-space-battle §10.12</summary>
    public bool Kept { get; set; }
    /// <summary>An attack with no place in reach: it looks for its way as a move does. rule: m7-space-battle §10.12</summary>
    public bool AsMove { get; set; }
    /// <summary>It flies out of a cloud: for that a bow-on ship may turn its bow away from its target. Held here and not in the request, which is a new one in every tick. rule: m7-space-battle §10.9 (order 234)</summary>
    public bool TurnsAway { get; set; }
    public int Trials { get; set; }
    /// <summary>The ticks in which it was worked on.</summary>
    public int Turns { get; set; }

    // of the search that is running
    /// <summary>The routes found so far, by their ends, the ring and the rooms: the later trials ask for the same ones again.</summary>
    public Dictionary<(long, long, long, long, int, ulong), List<Route>> Legs { get; } = new();
    /// <summary>And those with the first of the ships that got the order together. rule: m7-space-battle §7.11</summary>
    public Dictionary<(long, long, long, long, long), List<Route>> WithFirst { get; } = new();
    /// <summary>With the first of them it found no good way: it looks for its own. rule: m7-space-battle §7.11</summary>
    public bool OwnSide { get; set; }
    /// <summary>Its own way counts only when it takes no longer than this. rule: m7-space-battle §7.11</summary>
    public long CostsAtMost { get; set; } = long.MaxValue;
    /// <summary>There is a way with the first of them.</summary>
    public bool SideFound { get; set; }
    // The search's own and not the planner's: a search goes on over several ticks, and what another one leaves behind, one for a preview even, must not change what this one has to
    // work out again and so how far it gets in a tick. rule: m7-space-battle §17.3 (a look changes nothing)
    /// <summary>The way to a stop from where the ship is now, for the trials that stop first, and for which tick and wait it was worked out.</summary>
    public (Frame[] F, Burners[] B) Halt { get; set; }
    public (int Tick, int Wait, int? Nose)? HaltOf { get; set; }
    /// <summary>The same for those that turn first. rule: m7-space-battle §7.10</summary>
    public (Frame[] F, Burners[] B) Turn { get; set; }
    public (int Tick, Style Style)? TurnOf { get; set; }
    public long Poor { get; set; } = long.MaxValue;     // a flight that takes longer than this is a poor one
    public (long X, long Y)? InTheWay { get; set; }     // where a trial met another ship
    public bool Bold { get; set; }                      // the moving ships are left to the safe stop
    /// <summary>Stern first whatever the request says, for backing away from a target.</summary>
    public bool Astern { get; set; }
    /// <summary>The trials keep some way in a turn. rule: m7-space-battle §10.6</summary>
    public bool Rolls { get; set; }
    /// <summary>The trials fly their turns as curves. rule: m7-space-battle §10.6 (order 183)</summary>
    public bool Curves { get; set; }

    /// <summary>For a plain way: the longest flight that still is one, in thousandths of a millimetre; and the nose has to come to rest along the last stretch. rule: m7-space-battle §7.10</summary>
    public long MostWay { get; set; } = long.MaxValue;
    public bool NoseAlong { get; set; }
    /// <summary>Which end goes first in the trials that are flown now, when the request leaves it open; null: whichever arrives sooner. rule: m7-space-battle §7.10</summary>
    public bool? End { get; set; }

    /// <summary>Never stern first, unless the order says so.</summary>
    public bool BowFirst { get; set; }
    /// <summary>It has a flight and looks for one that is some seconds sooner: not at the cost of a big friend's. rule: m7-space-battle §7.5</summary>
    public bool Sooner { get; set; }
    /// <summary>There is a plain way already, only not a quick one: a longer one is none for the player. rule: m7-space-battle §7.10</summary>
    public bool NoLonger { get; set; }
    public bool? Told => Q.Astern ?? (BowFirst ? false : null);
    public bool? SternFirst => Astern ? true : Told ?? End;
}

/// <summary>A flight that arrived, and what it is judged by.</summary>
internal sealed record Found(Plan Plan, int Cost, int Burns, long Slowest, long Way)
{
    /// <summary>Attack: the side the target is on, and the score of a way round it.</summary>
    public int Side { get; init; }
    public long Score { get; init; }
}
