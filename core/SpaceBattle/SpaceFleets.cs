using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

/// <summary>One ship of a fleet, before it has a place: whole, unless it says otherwise. rule: m7-space-battle §20.3, §20.4</summary>
public sealed record FleetShip(string Class)
{
    /// <summary>The classes of the squadrons aboard; those it has lost are not here.</summary>
    public ImmutableArray<string> Squadrons { get; init; } = ImmutableArray<string>.Empty;
    /// <summary>What is left of its hull, in thousandths of a point; -1 = all of it.</summary>
    public long HullMilli { get; init; } = -1;
    /// <summary>Hits by <see cref="SpaceSystem"/>, four of them and it is dead; empty = none.</summary>
    public ImmutableArray<int> Hits { get; init; } = ImmutableArray<int>.Empty;
}

/// <summary>The ships of one side. rule: m7-space-battle §20.3</summary>
public sealed partial record SpaceFleet(ImmutableArray<FleetShip> Ships)
{
    public const int MostShips = 8;
    /// <summary>The leadership of its Admiral; 0 = one who adds nothing, -1 = it has none. rule: m7-space-battle §28.1</summary>
    public int Leadership { get; init; }
    /// <summary>A side without a ship, whose squadrons come from the planet: only then may a fleet be empty. rule: m7-campaign-battles §What is a battle</summary>
    internal bool SquadronsOnly { get; init; }
    public static SpaceFleet Of(params string[] classes) => new(classes.Select(c => new FleetShip(c)).ToImmutableArray());

    /// <summary>What a fleet is after a battle, to fight on somewhere else: the ships that are still there, by id, as hurt as they are. rule: m7-space-battle §20.4</summary>
    public static SpaceFleet Of(IEnumerable<ShipView> ships) => new(ships.Select(s => new FleetShip(s.Class.Name) { HullMilli = s.Hull, Hits = s.Systems }).ToImmutableArray());
}

/// <summary>What a ship does in the line-up of its fleet. rule: m7-space-battle §20.3</summary>
internal enum FleetPart { Line, Escort, Scout, Rear }

public sealed partial record SpaceScene
{
    // the line-up. rule: m7-space-battle §20.3
    private const long BesideM = 1_300;                    // big ships side by side
    private const long RoomToTurnM = 100;                  // and never nearer than that both can turn on the spot, or than so much more than the room ships keep in flight
    private const long RowWidthM = 5_600, HugeRowWidthM = 8_400; // a wider line gets a second row, in front, where the smaller ones stand; with an Edict in the middle it is wider
    private const long LaneM = 3_000;                      // nobody of a fleet stands where its biggest ship turns, or in its way straight ahead for so far. Admiral (2026-12-25)
    private const int LaneShips = 3;                       // of two ships the small one flies ahead of the big one: it is off before it is in the way. DEFAULT
    private const long HugeRoomM = 400;                    // so much more room on both sides of an Edict: it needs a kilometre and a half to come about. DEFAULT
    private const long EscortBesideM = 900, EscortStepM = 600, EscortAheadM = 400;
    private const long ScoutAheadM = 2_000, ScoutLeastM = 1_000, ScoutStepM = 1_500, ScoutSightM = 5_000;
    private const int ForwardM = 250, ForwardMostM = 1_500; // where there is no room behind the line the fleet starts further ahead, in such steps, at most so far. DEFAULT. rule: m7-space-battle §20.3
    private const long RearLeastM = 500, RearSearchM = 4_000, RearWellM = 400, RearNearM = 2_000; // so far behind the middle of the line it stays, as long as there is a place within so far. rule: m7-space-battle §20.3
    private const long RearM = 1_000, RearStepM = 1_000, BehindGunM = 1_100; // straight behind a gun a ship needs its room to turn: the clear space of two ships and RoomToTurnM
    private const int PackShips = 3; private const long PackAheadM = 1_500; // so many fast scouts fly so far ahead. DEFAULT. rule: m7-space-battle §20.3
    private const int CarrierSquadrons = 2;                // a ship of medium size or less with so many squadrons is a carrier
    private const long OffRockM = 100;                     // so much more room beside a rock than it needs to fly
    private const long SearchStepM = 200, SearchToM = 8_000;
    private const int SearchDegrees = 15;
    private const int BesideDegrees = 45;                  // the escorts of one friend stand so far apart round it

    /// <summary>The place it is fought in, for a battle that was put together from a place and two fleets; null for a scene of <see cref="File"/>. rule: m7-space-battle §20.3</summary>
    public SpaceGround? Ground { get; init; }
    /// <summary>0 the Hand, 1 the Collective came to fight here, -1 nobody did. rule: m7-space-battle §20.3</summary>
    public int Attacker { get; init; } = -1;
    /// <summary>Which side stands at the place's start 0, and has the first ids.</summary>
    public int FirstSide { get; init; }
    /// <summary>This side came out of the Deep a moment ago and the other one was there. Where both fleets arrive, and in a chase, nobody has an edge. rule: m7-space-battle §12.12</summary>
    public bool FromTheDeep(int side) => side == Attacker && HotSide < 0;
    /// <summary>The ships of this side begin with cold shields. rule: m7-space-battle §12.12</summary>
    public bool ComesCold(int side, SpaceParams p) => p.ColdShieldPercent < 100 && FromTheDeep(side);
    public bool IsWide => Ground?.IsWide == true;
    /// <summary>The side that was hunted down here: its jump drives are still hot, no ship of it can jump before <see cref="HotUntil"/>. -1 = nobody. rule: m7-pursuit §C4</summary>
    public int HotSide { get; init; } = -1;
    /// <summary>So many squadrons of a side are in the battle at once, the others wait aboard their ships; 0 = all of them are in it. rule: m7-space-battle §32.6</summary>
    public int MostSquadrons { get; init; }
    /// <summary>The side that had nothing to hurt an enemy with from the first second: it does not get away by lying there, it must fly to the edge. -1 = nobody. rule: m7-campaign-battles §Alone among enemies</summary>
    public int Runs { get; init; } = -1;
    /// <summary>A battle of the campaign: every jump drive has to charge first, whoever leads the ships, and the drive of a ship that leaves can be seen from everywhere. Not in a chase, and not where one side can only run from the first second. rule: m7-campaign-battles §Who runs</summary>
    public bool Charges { get; init; }
    /// <summary>The side that a person leads; -1 = nobody, or nobody has said so. It decides what the ships go for by themselves after a kill when the battle has a task (§9, order 158), and whether those that get one order together keep to one side of a rock (§7.11). rule: m7-space-battle</summary>
    public int Person { get; init; } = -1;
    /// <summary>The first tick in which the jump drives of this side can count down; 0 = from the start. Both sides know it. rule: m7-pursuit §C4, m7-campaign-battles §Who runs</summary>
    public int HotUntil(int side, SpaceParams p) => side == HotSide ? p.HotDriveTicks : Charges ? p.ChargeTicks : 0;
    /// <summary>The same for one ship: those of a <see cref="Task"/> wait for their drives as well. rule: m7-space-battle §31.7</summary>
    public int HotUntil(ShipView s, SpaceParams p) => HotUntil(s.Id, s.Side, p);
    internal int HotUntil(int ship, int side, SpaceParams p) => Math.Max(HotUntil(side, p), Task?.Ships.Contains(ship) == true ? Task.Ready : 0);
    /// <summary>What the battle is about; null = who holds the field. rule: m7-space-battle §31.7</summary>
    public SpaceTask? Task { get; init; }

    /// <summary>The fleet of this side as it goes into the battle, those that wait in the Deep last. rule: m7-space-battle §20.5, §32.1</summary>
    public SpaceFleet Fleet(int side, SpaceData data) => new(Of(side, false, data).AddRange(Of(side, true, data))) { Leadership = Admirals[side] };

    private ImmutableArray<FleetShip> Of(int side, bool waits, SpaceData data) => Ships.Where(s => s.Waits == waits && data[s.Class].Side == side)
        .Select(s => new FleetShip(s.Class) { Squadrons = s.Squadrons, HullMilli = s.HullMilli, Hits = s.Hits }).ToImmutableArray();

    /// <summary>
    /// A battle from a place and two fleets. The first fleet stands at start 0 of the place, the other at start 1; either may be the Hand. Number 0 is the plain line-up, any other number moves every
    /// ship up to 300 m and 10 degrees; the same number gives the same places. rule: m7-space-battle §20.3
    /// </summary>
    public static SpaceScene Of(SpaceGround ground, SpaceFleet first, SpaceFleet second, int attacker, ulong number, SpaceData data) => Of(ground, first, second, attacker, number, data, null);

    /// <param name="contact">The two middles lie so far apart, both bows the same way, the first fleet behind the second: a chase, see <see cref="InContact"/>. Null: the starts of the place.</param>
    private static SpaceScene Of(SpaceGround ground, SpaceFleet first, SpaceFleet second, int attacker, ulong number, SpaceData data, long? contact)
    {
        SpaceFleet[] fleets = { first, second };
        foreach (var f in fleets)
        {
            if (f.Ships.Length > SpaceFleet.MostShips || f.Ships.IsEmpty && !f.SquadronsOnly || fleets.All(e => e.Ships.IsEmpty)) throw new ArgumentException($"A fleet has 1 to {SpaceFleet.MostShips} ships, not {f.Ships.Length}.");
            if (f.Ships.Any(s => data[s.Class].Side != data[f.Ships[0].Class].Side)) throw new ArgumentException("A fleet has ships of one side only.");
        }
        // a fleet without a ship is a place for squadrons only. rule: m7-campaign-battles §Who stands where
        int firstSide = first.Ships.IsEmpty ? 1 - data[second.Ships[0].Class].Side : data[first.Ships[0].Class].Side;
        if (!second.Ships.IsEmpty && firstSide == data[second.Ships[0].Class].Side) throw new ArgumentException("The two fleets are of the same side.");
        if (attacker is < -1 or > 1) throw new ArgumentException($"The attacker is 0 (the Hand), 1 (the Collective) or -1 (nobody), not {attacker}.");
        var g = Cleared(contact != null ? ground.For(fleets, data) : ground.Between(first, second, attacker, data), fleets, data); // rule: m7-space-battle §20.2, §20.3, §32
        var scene = In(g, attacker, firstSide, data) with { Number = number, Contact = contact, Admirals = default(Admirals).With(firstSide, first.Leadership).With(1 - firstSide, second.Leadership) };
        var rng = new GameRng(number);
        var sides = contact is { } apart ? scene.InContact(apart, HasRear(first), HasRear(second), rng) : g.Sides;
        if (contact != null) scene = scene with { Ground = g with { Sides = sides } }; // whoever draws the place shows them where they are
        // a place that is too narrow for that distance: the scouts stand so much less far ahead, down to a kilometre, or they run into the guns after 20 seconds
        long scouts = contact != null ? 0 : Math.Max(ScoutLeastM * 1000, ScoutAheadM * 1000 - Math.Max(0, Meet(first, second, attacker, data) - SpaceMath.Length(sides[1].X - sides[0].X, sides[1].Y - sides[0].Y)));
        var ships = new List<SpaceStart>();
        for (int k = 0; k < fleets.Length; k++)
        {
            var fleet = fleets[k].Ships;
            var wanted = LineUp(fleet.Select(s => data[s.Class]).ToArray(), scouts, contact != null && k == 1);
            var side = sides[k];
            int from = ships.Count;
            foreach (var (s, w) in fleet.Zip(wanted))
            {
                var (x, y) = Off(side.X, side.Y, side.Heading, w.Right, w.Ahead);
                int h = side.Heading;
                if (number != 0)
                {
                    x += rng.NextInt(-StartShiftM, StartShiftM) * 1000L; y += rng.NextInt(-StartShiftM, StartShiftM) * 1000L;
                    h = SpaceMath.Wrap(h + rng.NextInt(-StartTurnDegrees, StartTurnDegrees) * (long)SpaceMath.Degree);
                }
                ships.Add(new SpaceStart(s.Class, x, y, h) { Escorts = w.Friend < 0 ? -1 : from + w.Friend, Bearing = w.Bearing, HullMilli = s.HullMilli, Hits = s.Hits, Squadrons = s.Squadrons });
            }
        }
        // rocks behind the line leave no room there: the whole fleet comes out so much further ahead that there is; not in a chase, where that would be into the others. rule: m7-space-battle §20.3, m7-pursuit §C3
        var stand = Stand(0, 0); var ahead = new int[2];
        for (int k = 0; k < fleets.Length && contact == null; k++)
            for (int well = 1; well >= 0 && !Covered(stand, k, well == 1); well--)
                for (int more = ForwardM; more <= ForwardMostM; more += ForwardM)
                    if (Stand(k == 0 ? more : ahead[0], k == 1 ? more : 0) is var tried && Covered(tried, k, well == 1)) { (stand, ahead[k]) = (tried, more); break; }
        ships = stand;
        return scene with { Ships = ships.ToImmutableArray() };

        bool HasRear(SpaceFleet f) => f.Ships.Any(s => Part(data[s.Class]) == FleetPart.Rear);
        int Of(int i) => i < first.Ships.Length ? 0 : 1;
        // the longest ones first: they have the fewest places where they fit
        List<SpaceStart> Stand(int moreFirst, int moreSecond)
        {
            var at = ships.Select((s, i) => { var (x, y) = Off(s.X, s.Y, sides[Of(i)].Heading, 0, (Of(i) == 0 ? moreFirst : moreSecond) * 1000L); return s with { X = x, Y = y }; }).ToList();
            var placed = new List<int>();
            // the biggest of each fleet before all others: they keep out of its way. Not in a chase: there everybody flies already, one way
            int[] big = { contact == null ? Biggest(first.Ships.Select(s => data[s.Class]).ToArray()) : -1, contact == null ? Biggest(second.Ships.Select(s => data[s.Class]).ToArray()) : -1 };
            if (big[1] >= 0) big[1] += first.Ships.Length;
            foreach (int i in Enumerable.Range(0, at.Count).OrderByDescending(i => big.Contains(i)).ThenByDescending(i => data[at[i].Class].LengthMm).ThenBy(i => i))
            {
                Lane? lane = big[Of(i)] is >= 0 and var b && b != i ? new Lane(data[at[b].Class], at[b].X, at[b].Y, at[b].Heading) : null;
                var side = sides[Of(i)]; var (mx, my) = Off(side.X, side.Y, side.Heading, 0, (Of(i) == 0 ? moreFirst : moreSecond) * 1000L);
                var (x, y) = scene.Nearest(data[at[i].Class], at[i], side with { X = mx, Y = my }, placed.Select(j => (data[at[j].Class], at[j].X, at[j].Y)).ToList(), (data.Params.ClearSpaceM + RoomToTurnM) * 1000, contact != null && Of(i) == 1, lane, sides[1 - Of(i)],
                    (x, y) => (contact == null || KeepsOff(i, x, y)) && scene.AllLeave(placed.Select(j => at[j]).Append(at[i] with { X = x, Y = y }).ToList(), data));
                at[i] = at[i] with { X = x, Y = y };
                placed.Add(i);
            }
            return at;

            // in a chase nobody is moved out of a cloud or off a rock right in front of the others, nor of the place where one of them is still to stand: no nearer than so much, or than the two would have stood. rule: m7-pursuit §C3
            bool KeepsOff(int i, long x, long y) => Enumerable.Range(0, at.Count).Where(j => Of(j) != Of(i)).All(j =>
                SpaceMath.Length(x - at[j].X, y - at[j].Y) >= Math.Min(ContactLeastM * 1000, SpaceMath.Length(ships[i].X - ships[j].X, ships[i].Y - ships[j].Y)));
        }
        // no troop ship and no carrier of this fleet stands in front of its nearest big gun; well covered: well behind it, and near
        bool Covered(List<SpaceStart> at, int k, bool well)
        {
            var side = sides[k];
            long Ahead(SpaceStart s) => SpaceMath.Scale(s.X - side.X, SpaceMath.Sin(side.Heading)) + SpaceMath.Scale(s.Y - side.Y, SpaceMath.Cos(side.Heading));
            var own = at.Where((_, i) => Of(i) == k).ToList();
            var line = own.Where(s => Part(data[s.Class]) == FleetPart.Line).ToList();
            return line.Count == 0 || own.Where(s => Part(data[s.Class]) == FleetPart.Rear).All(s =>
            {
                var gun = line.MinBy(l => SpaceMath.Length(l.X - s.X, l.Y - s.Y))!; long behind = Ahead(gun) - Ahead(s);
                return well ? behind >= RearWellM * 1000 && SpaceMath.Length(gun.X - s.X, gun.Y - s.Y) <= RearNearM * 1000 : behind > 0;
            });
        }
    }

    /// <summary>These ships of a side wait in the Deep, the first one comes first. Their numbers come after those of all that start. rule: m7-space-battle §32.1</summary>
    public SpaceScene WithReserve(int side, IEnumerable<FleetShip> ships, SpaceData data)
    {
        int heading = Ships.First(s => data[s.Class].Side == side).Heading;
        return this with { Ships = Ships.AddRange(ships.Select(s => new SpaceStart(s.Class, 0, 0, heading) { HullMilli = s.HullMilli, Hits = s.Hits, Squadrons = s.Squadrons, Waits = true })) };
    }

    /// <summary>
    /// How far apart the middles of two fleets start, millimetres: so near that the first gun reaches a ship its side sees, as both stand in their line-up, and what the slowest big ship of those who
    /// come flies in <see cref="SpaceParams.StartFlyTicks"/> on top; never less than <see cref="SpaceParams.StartLeastM"/>, with an Edict <see cref="SpaceParams.StartLeastHugeM"/>. rule: m7-space-battle §20.3
    /// </summary>
    internal static long Apart(SpaceFleet first, SpaceFleet second, int attacker, SpaceData data)
    {
        // an Edict takes a kilometre and a half to come about: nearer than this it stands right before the stones and loses up to two minutes on its way round them (T271)
        bool huge = first.Ships.Concat(second.Ships).Any(s => data[s.Class].Size == SizeClass.Huge);
        return Math.Max(Meet(first, second, attacker, data), Math.Max(data.Params.StartLeastM, huge ? data.Params.StartLeastHugeM : 0) * 1000L);
    }

    /// <summary>The same without the least distances: what the guns, the eyes and the engines of the two ask for.</summary>
    private static long Meet(SpaceFleet first, SpaceFleet second, int attacker, SpaceData data)
    {
        if (first.Ships.IsEmpty || second.Ships.IsEmpty) return 0; // squadrons without a ship: there are no guns to meet, and they are fast enough from anywhere. rule: m7-campaign-battles §What is a battle
        var fleets = new[] { first, second }.Select(f => { var c = f.Ships.Select(s => data[s.Class]).ToArray(); return c.Zip(LineUp(c, ScoutAheadM * 1000, false), (k, w) => (C: k, w.Ahead)).ToArray(); }).ToArray();
        // so far ahead of the middle of its own fleet a side hits something: as far as its guns reach and as far as somebody of it sees
        long Hits((SpaceClass C, long Ahead)[] f) => Math.Min(f.Max(s => s.C.LongReachMm + s.Ahead), f.Max(s => s.C.SightMm + s.Ahead));
        long meet = Math.Max(Hits(fleets[0]) + fleets[1].Max(s => s.Ahead), Hits(fleets[1]) + fleets[0].Max(s => s.Ahead));
        // three fast scouts and more hunt ahead of their fleet: the shells find them first
        if (fleets.Any(f => f.Count(s => Part(s.C) == FleetPart.Scout && s.C.TopSpeed > f.Where(o => Part(o.C) == FleetPart.Line).Select(o => o.C.TopSpeed).DefaultIfEmpty(0).Max()) >= PackShips)) meet += PackAheadM * 1000;
        // as fast as its engines still let it: a fleet that comes hurt from another battle starts nearer. One that cannot move at all is not waited for
        var come = first.Ships.Concat(second.Ships).Select(s => (C: data[s.Class], Top: Flight.TopSpeed(data[s.Class], s.Hits.IsDefaultOrEmpty ? 0 : s.Hits[(int)SpaceSystem.Engines]))).Where(s => attacker < 0 || s.C.Side == attacker).ToList();
        if (come.Any(s => s.Top > 0)) come.RemoveAll(s => s.Top <= 0);
        if (come.Any(s => Part(s.C) == FleetPart.Line)) come.RemoveAll(s => Part(s.C) != FleetPart.Line);
        return meet + come.Min(s => (long)s.Top) * data.Params.StartFlyTicks / 1000; // a top speed is in thousandths of a millimetre a tick
    }

    /// <summary>The place, with nobody in it yet.</summary>
    internal static SpaceScene In(SpaceGround g, int attacker, int firstSide, SpaceData data) =>
        new(g.Id, g.RadiusMm, WithWrecks(g, data), g.Gas, ImmutableArray<SpaceStart>.Empty) { Ground = g, Attacker = attacker, FirstSide = firstSide };

    internal static (long X, long Y) Off(long x, long y, int heading, long right, long ahead)
    {
        long sin = SpaceMath.Sin(heading), cos = SpaceMath.Cos(heading);
        return (x + SpaceMath.Scale(right, cos) + SpaceMath.Scale(ahead, sin), y - SpaceMath.Scale(right, sin) + SpaceMath.Scale(ahead, cos));
    }

    /// <summary>The nearest place to the wanted one where this ship may stand. rule: m7-space-battle §20.3</summary>
    private (long X, long Y) Nearest(SpaceClass c, SpaceStart at, SideStart side, List<(SpaceClass C, long X, long Y)> others, long clear, bool hunted, Lane? lane, SideStart enemy, Func<long, long, bool> doors)
    {
        // a way has to lead from there to the enemy's start or to the middle: among the rocks there are holes that this ship does not get out of. Whatever a carrier has aboard has to get out over its bow
        // (order 132). And out of the lane of the biggest ship. When no place has all three, the way counts most and the lane least
        var rooms = InTheWay(c).Select(q => q with { R = q.R + c.StartRoomMm + Planner.RockSpareMm }).ToList();
        bool Way(long x, long y) => !Routes.ShutOff(x, y, enemy.X, enemy.Y, rooms, RadiusMm - 1000) || !Routes.ShutOff(x, y, 0, 0, rooms, RadiusMm - 1000);
        foreach (var good in new Func<long, long, bool>?[] { (x, y) => doors(x, y) && Way(x, y), Way, null })
            foreach (var free in new[] { lane, null })
                if (Nearest(c, at, side, others, clear, hunted, free, good, out var place)) return place;
        throw new ArgumentException($"{Name} has no room for a {c.Name}.");
    }

    /// <summary>With the ships so, every squadron that is aboard one of them can come out over its bow: no rock and no other ship shuts the door. rule: m7-space-battle §20.3, §14.2</summary>
    internal bool AllLeave(IReadOnlyList<SpaceStart> ships, SpaceData data)
    {
        if (ships.All(s => s.Squadrons.IsDefaultOrEmpty)) return true;
        static Motion At(SpaceStart s) => new() { X = s.X * 1000, Y = s.Y * 1000, H = s.Heading };
        var helm = new FighterHelm(this, data.Params);
        var hulls = ships.Select((s, i) => HullLine.Of(i, data[s.Class], At(s), 0, 0)).ToList();
        return ships.Select((s, i) => (s, i)).Where(q => !q.s.Squadrons.IsDefaultOrEmpty)
            .All(q => q.s.Squadrons.Distinct().All(f => { int side = 1; return helm.Safe(data[f], helm.OverTheBow(data[f], data[q.s.Class], At(q.s)), hulls, q.i, ref side); }));
    }

    /// <summary>The biggest ship of a fleet and the way it has to have free: where it turns, and <see cref="LaneM"/> straight ahead of its bow. rule: m7-space-battle §20.3</summary>
    private sealed record Lane(SpaceClass C, long X, long Y, int Heading)
    {
        public bool Clear(SpaceClass c, long x, long y, long clear)
        {
            var (ex, ey) = Off(X, Y, Heading, 0, LaneM * 1000);
            return Routes.Near(X, Y, ex, ey, x, y) >= Math.Max(Beside(C, c), clear);
        }
    }

    private bool Nearest(SpaceClass c, SpaceStart at, SideStart side, List<(SpaceClass C, long X, long Y)> others, long clear, bool hunted, Lane? lane, Func<long, long, bool>? good, out (long X, long Y) place)
    {
        bool Free(long x, long y) => lane?.Clear(c, x, y, clear) != false && this.Free(c, x, y, others, clear) && good?.Invoke(x, y) != false;
        place = (at.X, at.Y);
        if (Free(at.X, at.Y)) return true;
        // who belongs behind the big guns stays behind them, even further off, if there is such a place; who is hunted has the enemy behind him, and there it is the other side. rule: m7-space-battle §20.3, m7-pursuit §C3
        long sin = SpaceMath.Sin(side.Heading), cos = SpaceMath.Cos(side.Heading);
        bool Behind(long x, long y, long by) => (SpaceMath.Scale(x - side.X, sin) + SpaceMath.Scale(y - side.Y, cos)) * (hunted ? -1 : 1) <= -by * 1000;
        // with no rock between it and the middle of its fleet, if there is such a place: nobody starts alone behind a mountain
        for (int behind = Part(c) == FleetPart.Rear ? 2 : 0; behind >= 0; behind--) // well behind it, at least not in front of it, anywhere
        for (int alone = 0; alone < 2; alone++)
        for (long r = SearchStepM; r <= (behind > 0 ? RearSearchM : SearchToM); r += SearchStepM)
            for (int k = 0; k < 360 / SearchDegrees; k++)
            {
                // beside it before in front of or behind it: to the right, to the left, then further round to both sides
                int off = (k / 2 + 1) / 2 * (k / 2 % 2 == 0 ? SearchDegrees : -SearchDegrees), turn = k % 2 == 0 ? 90 + off : 270 - off;
                var (x, y) = Off(at.X, at.Y, SpaceMath.Wrap(at.Heading + turn * (long)SpaceMath.Degree), 0, r * 1000);
                if (behind > 0 && !Behind(x, y, behind == 2 ? RearLeastM : 0)) continue;
                if (!Free(x, y) || alone == 0 && !RockCircles.All(q => Routes.Near(side.X, side.Y, x, y, q.X, q.Y) >= q.R)) continue;
                place = (x, y);
                return true;
            }
        return false;
    }

    /// <summary>A ship may stand here at the start: on the field, clear of every rock, in no gas, and with room to turn beside everybody else. rule: m7-space-battle §20.3</summary>
    private bool Free(SpaceClass c, long x, long y, List<(SpaceClass C, long X, long Y)> others, long clear) =>
        Why(c, x, y, others, clear) == NoPlace.None && !Gas.Any(g => g.Circles.Any(q => SpaceMath.Length(x - q.X, y - q.Y) < q.R + c.LengthMm / 2));

    /// <summary>The same without the gas: the defender may put a ship into a cloud. rule: m7-space-battle §26.2</summary>
    private NoPlace Why(SpaceClass c, long x, long y, List<(SpaceClass C, long X, long Y)> others, long clear)
    {
        long room = c.StartRoomMm + OffRockM * 1000;
        if (SpaceMath.Length(x, y) > RadiusMm - room) return NoPlace.OffTheField;
        foreach (var r in RockCircles) if (SpaceMath.Length(x - r.X, y - r.Y) < r.R + room) return NoPlace.InTheRock;
        foreach (var o in others) if (SpaceMath.Length(x - o.X, y - o.Y) < Math.Max(Beside(c, o.C), clear)) return NoPlace.TooNear;
        return NoPlace.None;
    }

    private const long BasedAsideM = 300, BasedBehindM = 1_000; // squadrons without a ship start in rows behind their fleet. DEFAULT
    private const int BasedInRow = 8;

    /// <summary>
    /// The same battle with squadrons that belong to no ship, those of the planet: in rows behind the middle of their fleet, on the wing; in a chase beside it, for behind it are the others (<paramref name="near"/>). A
    /// place in a rock is left out. rule: m7-campaign-battles §Who stands where
    /// </summary>
    public SpaceScene WithBased(int side, IReadOnlyList<string> squadrons, SpaceData data, bool near)
    {
        if (squadrons.Count == 0) return this;
        var own = Ships.Where(s => data[s.Class].Side == side).ToList();
        var start = Ground!.Sides[side == FirstSide ? 0 : 1]; // without a ship of theirs they come from where it would stand
        long mx = own.Count == 0 ? start.X : own.Sum(s => s.X) / own.Count, my = own.Count == 0 ? start.Y : own.Sum(s => s.Y) / own.Count;
        int heading = own.Count == 0 ? start.Heading : own[0].Heading;
        var all = Squadrons.ToBuilder();
        int k = 0;
        foreach (string q in squadrons)
            for (int tries = 0; ; tries++, k++)
            {
                long right = (2 * (k % BasedInRow) - BasedInRow + 1) * BasedAsideM * 500, behind = (BasedBehindM + k / BasedInRow * BasedAsideM) * 1000;
                var (x, y) = near ? Off(mx, my, heading, behind, right) : Off(mx, my, heading, right, own.Count == 0 ? behind : -behind); // without ships in front of the place: behind it is the edge
                if (tries < BasedInRow * BasedInRow && Why(data[q], x, y, new(), 0) != NoPlace.None) continue;
                all.Add(new SquadronStart(q, -1, x, y, heading)); k++;
                break;
            }
        return this with { Squadrons = all.ToImmutable() };
    }

    private static long Beside(SpaceClass a, SpaceClass b) => (a.LengthMm + b.LengthMm) / 2 + RoomToTurnM * 1000;

    internal static FleetPart Part(SpaceClass c) => c.Size is SizeClass.Small or SizeClass.Medium && c.Hangar >= CarrierSquadrons || c.Size == SizeClass.Small && c.Troops > 0 ? FleetPart.Rear
        : c.Size != SizeClass.Small ? FleetPart.Line : c.SightMm >= ScoutSightM * 1000 ? FleetPart.Scout : FleetPart.Escort;

    /// <summary>The ship that has its lane, the one in the middle of the line with the most hull, of several the first; -1: there is no line, or nobody to be in the way. rule: m7-space-battle §20.3</summary>
    private static int Biggest(SpaceClass[] fleet) => fleet.Length < LaneShips ? -1 : Enumerable.Range(0, fleet.Length).Where(i => Part(fleet[i]) == FleetPart.Line).OrderByDescending(i => fleet[i].HullMilli).ThenBy(i => i).DefaultIfEmpty(-1).First();

    /// <summary>
    /// Where each ship of a fleet stands, to the right of the middle and ahead of it in millimetres, and whom it escorts. Big ships side by side, the biggest in the middle; a line too wide gets
    /// a second row in front; escorts at its ends, two of them beside an Edict; scouts 2 km ahead, carriers and troop ships 1 km behind. The way ahead of the biggest stays free. rule: m7-space-battle §20.3
    /// </summary>
    /// <param name="scouts">So far ahead of the line stand the scouts. 0 in a chase: with the escorts, everybody is seen already. rule: m7-pursuit §C3</param>
    private static (long Right, long Ahead, int Friend, int Bearing)[] LineUp(SpaceClass[] fleet, long scouts, bool hunted)
    {
        bool close = scouts == 0;
        var at = new (long Right, long Ahead, int Friend, int Bearing)[fleet.Length];
        List<int> Those(FleetPart what) => Enumerable.Range(0, fleet.Length).Where(i => (close && Part(fleet[i]) == FleetPart.Scout ? FleetPart.Escort : Part(fleet[i])) == what).OrderByDescending(i => fleet[i].HullMilli).ThenBy(i => i).ToList();
        var line = Those(FleetPart.Line);
        var escorts = Those(FleetPart.Escort);
        bool lane = Biggest(fleet) >= 0, huge = line.Count > 0 && fleet[line[0]].Size == SizeClass.Huge;
        // beside an Edict stand its escorts, then the smaller ones of the line, and the second biggest furthest out: the longer a ship, the longer it is in the way
        var guards = huge ? escorts.Take(2).ToList() : new List<int>();
        escorts.RemoveAll(guards.Contains);
        long Step(int a, int b) => Math.Max(BesideM * 1000, Beside(fleet[a], fleet[b]) + (huge && (a == line[0] || b == line[0]) ? HugeRoomM * 1000 : 0));
        // out of the way of the biggest one: to the right of its lane, to the left, then further out
        void Out(List<int> who, long step, long ahead)
        {
            for (int k = 0; k < who.Count; k++) at[who[k]] = ((k % 2 == 0 ? 1 : -1) * (Step(line[0], who[k]) + k / 2 * step * 1000), ahead * 1000, -1, 0);
        }
        // the row: the biggest in the middle, the next ones to its sides in turn
        var rows = new List<List<int>> { new() };
        long width = 0;
        foreach (int i in line.Take(1).Concat(guards).Concat(huge ? line.Skip(1).Reverse() : line.Skip(1)))
        {
            long more = rows[^1].Count == 0 ? 0 : Step(i, rows[^1][^1]);
            if (width + more > (rows.Count == 1 && huge ? HugeRowWidthM : RowWidthM) * 1000) { rows.Add(new()); more = 0; width = 0; }
            rows[^1].Add(i); width += more;
        }
        long end = 0;
        for (int r = 0; r < rows.Count; r++)
        {
            if (r > 0) { Out(rows[r], BesideM, r * BesideM); continue; }
            var row = new List<int>();
            foreach (int i in rows[r]) if (row.Count % 2 == 0) row.Add(i); else row.Insert(0, i);
            long right = 0;
            for (int k = 0; k < row.Count; k++)
            {
                if (k > 0) right += Step(row[k - 1], row[k]);
                at[row[k]] = (right, 0, -1, 0);
            }
            foreach (int i in row) at[i].Right -= right / 2;
            end = right / 2;
        }
        bool any = line.Count > 0;
        void Spread(List<int> who, long step, long ahead) { for (int k = 0; k < who.Count; k++) at[who[k]] = ((2 * k - who.Count + 1) * step * 500, any ? ahead * 1000 : 0, -1, 0); }
        if (lane) Out(Those(FleetPart.Scout), ScoutStepM, scouts / 1000); else Spread(Those(FleetPart.Scout), ScoutStepM, scouts / 1000);
        // one troop ship or carrier behind each big gun where there are two and more of them, else side by side behind the middle; in a chase those of the hunted stand in front. rule: m7-space-battle §20.3, m7-pursuit §C3
        var (rear, guns) = (Those(FleetPart.Rear), line.Where(i => fleet[i].Size > SizeClass.Medium).ToList());
        long front = (rows.Count - 1) * BesideM;
        if (guns.Count < 2) Spread(rear, RearStepM, hunted ? front + RearM : -RearM);
        else for (int k = 0; k < rear.Count; k++)
            {
                int gun = guns[k % guns.Count], others = (rear.Count - k % guns.Count - 1) / guns.Count; // so many more stand behind the same one
                at[rear[k]] = (at[gun].Right + (2 * (k / guns.Count) - others) * RearStepM * 500, (hunted ? front + BehindGunM : -BehindGunM) * 1000, -1, 0);
            }
        if (any) for (int k = 0; k < escorts.Count; k++) at[escorts[k]] = ((k % 2 == 0 ? 1 : -1) * (end + (EscortBesideM + k / 2 * EscortStepM) * 1000), EscortAheadM * 1000, -1, 0);
        else Spread(escorts, EscortStepM, 0);
        // the small ships stay with a big one until somebody tells them otherwise: with the nearest, a second one with the next where there is one. rule: m7-space-battle §8 (Escort)
        var has = new int[fleet.Length];
        foreach (int i in any ? guards.Concat(Those(FleetPart.Scout)).Concat(escorts) : Array.Empty<int>())
        {
            int friend = guards.Contains(i) ? line[0] : line.OrderBy(j => has[j]).ThenBy(j => Math.Abs(at[j].Right - at[i].Right)).ThenBy(j => j).First();
            int n = has[friend]++;
            at[i].Friend = friend; at[i].Bearing = SpaceMath.Wrap((n + 1) / 2 * (n % 2 == 0 ? -1L : 1L) * BesideDegrees * SpaceMath.Degree);
        }
        return at;
    }
}

public sealed partial class SpaceBattle
{
    /// <summary>A ship that comes from another battle: its hull and its systems as they were; its shield is as full as the hull allows. rule: m7-space-battle §20.4</summary>
    private static void Hurt(SpaceShip s, SpaceStart at)
    {
        if (at.HullMilli >= 0) s.Hull = Math.Clamp(at.HullMilli, 1, s.Class.HullMilli);
        for (int k = 0; k < Math.Min(at.Hits.Length, s.Systems.Length); k++) s.Systems[k] = Math.Clamp(at.Hits[k], 0, SpaceDamage.Broken);
        if (at.HullMilli >= 0 || at.Hits.Length > 0) s.Shield = SpaceDamage.Regain(s.Class, s.Hull, s.Hits(SpaceSystem.ShieldGen)) == 0 ? 0 : SpaceDamage.ShieldCap(s.Class, s.Hull);
    }
}
