using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>Why a ship may not be put down there. rule: m7-space-battle §26.2</summary>
public enum NoPlace { None, NotYours, OffTheField, InTheRock, TooNear, InItsDock }

/// <summary>
/// The defender's part of the field: everything behind a straight front, seen in the direction in which its ships look. The middle of the front in millimetres, the direction from there to the
/// attackers, and half its length from edge to edge. rule: m7-space-battle §26.1
/// </summary>
public readonly record struct OwnThird(long X, long Y, int Heading, long HalfMm)
{
    /// <summary>How far a place lies behind the front, millimetres; below 0 it is in front of it.</summary>
    public long Behind(long x, long y) => -SpaceMath.Scale(x - X, SpaceMath.Sin(Heading)) - SpaceMath.Scale(y - Y, SpaceMath.Cos(Heading));
}

/// <summary>What the defender sees before the clock starts: a ship came out of the Deep there, and how big it is. rule: m7-space-battle §26.1</summary>
public readonly record struct Arrival(long X, long Y, int Heading, ContactSize Size);

// The defender puts its ships down before the clock starts: which places are allowed, and the scene with the ships there. rule: m7-space-battle §26
public sealed partial record SpaceScene
{
    // the numbers of this file. rule: m7-space-battle §26
    private const int OwnPart = 3;                         // the field across in so many parts: one of them is the defender's
    private const long PlaceStepMm = 50_000, PlaceSearchMm = 700_000; // a place beside the one under the pointer is looked for in rings so far apart, as far as this (Admiral, order 88)
    private const long HullStepMm = 25_000;                // and in finer ones where hull goes beside hull (order 216)
    private const int PlaceTurnDegrees = 10;
    private const long WithFriendMm = 2_500_000;           // a small ship that is put down further off than this from every big friend is on its own

    /// <summary>The side that puts its ships down before the clock starts: the one that was here already. -1 = nobody, also in a chase or when one side can only run: they were surprised. rule: m7-space-battle §26.1, m7-pursuit §C3, m7-campaign-battles §Alone among enemies</summary>
    public int Places => Ground == null || Attacker < 0 || HotSide >= 0 || Runs >= 0 ? -1 : 1 - Attacker;

    /// <summary>The part of the field that belongs to the defender. rule: m7-space-battle §26.1</summary>
    public OwnThird? Third
    {
        get
        {
            if (Places < 0) return null;
            var (own, foe) = Places == FirstSide ? (Ground!.Sides[0], Ground.Sides[1]) : (Ground!.Sides[1], Ground.Sides[0]);
            int to = SpaceMath.Direction(foe.X - own.X, foe.Y - own.Y);
            long back = RadiusMm - 2 * RadiusMm / OwnPart; // so far from the middle of the field
            return new OwnThird(-SpaceMath.Scale(back, SpaceMath.Sin(to)), -SpaceMath.Scale(back, SpaceMath.Cos(to)), to, SpaceMath.Root(RadiusMm * RadiusMm - back * back));
        }
    }

    /// <summary>Where the attackers came in: all that the defender knows of them before the clock starts. rule: m7-space-battle §26.1</summary>
    public ImmutableArray<Arrival> Arrivals(SpaceData data) => Places < 0 ? ImmutableArray<Arrival>.Empty
        : Ships.Where(s => data[s.Class].Side == Attacker).Select(s => new Arrival(s.X, s.Y, s.Heading, SpaceBattle.SizeOf(data[s.Class]))).ToImmutableArray();

    /// <summary>May this ship of the defender stand there, with all the others where they are in this scene? It may always stay where it is, and a cloud is allowed: that is what an ambush is. rule: m7-space-battle §26.2</summary>
    public NoPlace Why(int ship, long x, long y, SpaceData data, int? heading = null)
    {
        if (ship < 0 || ship >= Ships.Length || Third is not { } own || data[Ships[ship].Class].Side != Places) return NoPlace.NotYours;
        if (x == Ships[ship].X && y == Ships[ship].Y && (data.Params.BerthGapM < 0 || (heading ?? Ships[ship].Heading) == Ships[ship].Heading || Task?.Docks(ship) == true)) return NoPlace.None;
        if (Task?.Docks(ship) == true) return NoPlace.InItsDock; // rule: m7-space-battle §31.8
        if (own.Behind(x, y) < 0) return NoPlace.NotYours;
        if (data.Params.BerthGapM >= 0) return WhyByHull(data[Ships[ship].Class], x, y, heading ?? Ships[ship].Heading, Beside(ship, data, heading), data.Params);
        return Why(data[Ships[ship].Class], x, y, Friends(ship, data), (data.Params.ClearSpaceM + RoomToTurnM) * 1000);
    }

    /// <summary>The friends of this ship, and the room their hulls leave for its own with its bow in that direction.</summary>
    private List<(int Id, long X, long Y, Hulls Room)> Beside(int ship, SpaceData data, int? heading) =>
        Ships.Select((s, i) => (s, i)).Where(o => o.i != ship && data[o.s.Class].Side == Places).Select(o => (o.i, o.s.X, o.s.Y, new Hulls(data[o.s.Class], o.s.Heading, data[Ships[ship].Class], heading ?? Ships[ship].Heading))).ToList();

    /// <summary>Hull beside hull, and alongside a rock: a ship may stand wherever its own box has a little air on every side. Paul, 2026-12-27. rule: m7-space-battle §26.2 (order 216)</summary>
    private NoPlace WhyByHull(SpaceClass c, long x, long y, int heading, List<(int Id, long X, long Y, Hulls Room)> friends, SpaceParams p)
    {
        if (SpaceMath.Length(x, y) > RadiusMm - c.RockRoomMm - OffRockM * 1000) return NoPlace.OffTheField;
        foreach (var o in friends) if (o.Room.Air(x - o.X, y - o.Y) < Math.Max(0, p.HullGapM) * 1000L) return NoPlace.TooNear;
        // where it may turn it still does not stand over what is seen of a rock below it
        bool turns = !RockCircles.Any(r => SpaceMath.Length(x - r.X, y - r.Y) < r.R + c.RockRoomMm);
        return turns ? RockAir(c, x, y, heading, SeenAt(c, x, y, p.BerthGapM * 1000L)) < p.BerthGapM * 1000L ? NoPlace.InTheRock : NoPlace.None : BerthAt(c, x, y, heading, p.BerthGapM * 1000L) == null ? NoPlace.InTheRock : NoPlace.None;
    }

    /// <summary>Why it may not stand there, and when a friend is too near, which one: the one that is most in the way; else -1. For the word at the pointer. rule: m7-space-battle §26.2</summary>
    public (NoPlace Why, int Friend) WhyNot(int ship, long x, long y, SpaceData data, int? heading = null)
    {
        var why = Why(ship, x, y, data, heading);
        if (why != NoPlace.TooNear) return (why, -1);
        if (data.Params.BerthGapM >= 0) return (why, Beside(ship, data, heading).MinBy(o => o.Room.Air(x - o.X, y - o.Y)).Id);
        var c = data[Ships[ship].Class];
        return (why, Enumerable.Range(0, Ships.Length).Where(i => i != ship && data[Ships[i].Class].Side == Places)
            .MinBy(i => SpaceMath.Length(x - Ships[i].X, y - Ships[i].Y) - Math.Max(Beside(c, data[Ships[i].Class]), (data.Params.ClearSpaceM + RoomToTurnM) * 1000)));
    }

    private List<(SpaceClass C, long X, long Y)> Friends(int ship, SpaceData data) =>
        Ships.Select((s, i) => (s, i)).Where(o => o.i != ship && data[o.s.Class].Side == Places).Select(o => (data[o.s.Class], o.s.X, o.s.Y)).ToList();

    /// <summary>
    /// The place itself, or the nearest one where this ship may stand, no further than 700 m from the pointer and never on the other side of a ship or a rock: who is dropped behind the Mandate stays
    /// behind it. Null when there is none: the ship goes back to where it stood. rule: m7-space-battle §26.2
    /// </summary>
    public (long X, long Y)? NearestPlace(int ship, long x, long y, SpaceData data, int? heading = null)
    {
        if (Why(ship, x, y, data, heading) == NoPlace.None) return (x, y);
        if (Third is not { } own || ship < 0 || ship >= Ships.Length || data[Ships[ship].Class].Side != Places || Task?.Docks(ship) == true) return null;
        var (c, friends, clear) = (data[Ships[ship].Class], Friends(ship, data), (data.Params.ClearSpaceM + RoomToTurnM) * 1000);
        var (atX, atY) = (x, y);
        // a pointer in front of the front or off the field: from the nearest place that is not
        long over = -own.Behind(x, y);
        if (over > 0) { x -= SpaceMath.Scale(over, SpaceMath.Sin(own.Heading)); y -= SpaceMath.Scale(over, SpaceMath.Cos(own.Heading)); }
        long far = SpaceMath.Length(x, y), most = RadiusMm - c.RockRoomMm - OffRockM * 1000 - 1000;
        if (far > most) { x = x * most / far; y = y * most / far; }
        bool hulls = data.Params.BerthGapM >= 0;
        var beside = hulls ? Beside(ship, data, heading) : null;
        bool Fits(long px, long py) => (beside != null ? WhyByHull(c, px, py, heading ?? Ships[ship].Heading, beside, data.Params) : Why(c, px, py, friends, clear)) == NoPlace.None;
        // what lies between the pointer and a place, with the two on opposite sides of it: the hull of a friend, a rock
        bool Beyond(long ox, long oy, long wide, long px, long py) => Routes.Near(atX, atY, px, py, ox, oy) < wide && (atX - ox) / 1000 * ((px - ox) / 1000) + (atY - oy) / 1000 * ((py - oy) / 1000) < 0;
        for (long r = 0; r <= PlaceSearchMm; r += hulls ? HullStepMm : PlaceStepMm)
            for (int a = 0; a < SpaceMath.Turn; a += PlaceTurnDegrees * SpaceMath.Degree)
            {
                long px = x + SpaceMath.Scale(r, SpaceMath.Sin(a)), py = y + SpaceMath.Scale(r, SpaceMath.Cos(a));
                if (SpaceMath.Length(px - atX, py - atY) <= PlaceSearchMm && own.Behind(px, py) >= 0 && Fits(px, py)
                    && !friends.Any(f => Beyond(f.X, f.Y, hulls ? f.C.BoxWidthMm / 2 : f.C.LengthMm / 2, px, py)) && !RockCircles.Any(q => Beyond(q.X, q.Y, q.R, px, py))) return (px, py);
                if (r == 0) break;
            }
        return null;
    }

    /// <summary>
    /// The scene with this ship of the defender put down there, its bow in that direction. A small ship goes with the nearest big friend within 2.5 km, on the side of it on which it was put; with
    /// none so near it has been sent off on its own and stays where it is, and so does one laid alongside: as an escort it would leave that place in the first second (order 216). Whoever goes with a big ship that is moved still does. rule: m7-space-battle §26.3
    /// </summary>
    public SpaceScene Put(int ship, long x, long y, int heading, SpaceData data)
    {
        if (Why(ship, x, y, data, heading) is not NoPlace.None and var why) throw new ArgumentException($"{Name}: ship {ship} may not stand at {x / 1000}, {y / 1000}: {why}.");
        if (Task?.Docks(ship) == true) return this; // nor is it turned there
        var put = Ships[ship] with { X = x, Y = y, Heading = SpaceMath.Wrap(heading) };
        if (Part(data[put.Class]) is FleetPart.Escort or FleetPart.Scout)
        {
            int friend = -1;
            long near = WithFriendMm + 1;
            for (int i = 0; i < Ships.Length; i++)
                if (i != ship && data[Ships[i].Class].Side == Places && Part(data[Ships[i].Class]) == FleetPart.Line && SpaceMath.Length(Ships[i].X - x, Ships[i].Y - y) is var d && d < near) (friend, near) = (i, d);
            if (data.Params.BerthGapM >= 0 && near < data.Params.ClearSpaceM * 1000L) friend = -1;
            put = put with { Escorts = friend, Bearing = friend < 0 ? 0 : SpaceMath.Wrap((long)SpaceMath.Direction(x - Ships[friend].X, y - Ships[friend].Y) - Ships[friend].Heading) };
        }
        return this with { Ships = Ships.SetItem(ship, put) };
    }
}
