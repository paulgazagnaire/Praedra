using System.Collections.Immutable;
using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

// A chase begins in contact: the hunters come out of the Deep right behind the hunted, both bows the same way. rule: m7-pursuit §C3
public sealed partial record SpaceScene
{
    /// <summary>A chase: so far apart the two middles start, the hunters behind the hunted, millimetres; null in any other battle.</summary>
    internal long? Contact { get; init; }
    // where that may be. rule: m7-pursuit §C3
    private const int ContactShiftM = 1_000;                                   // the hunted are so far from the middle of the field at most, or else on one of these rings round it
    private static readonly int[] ContactRingsM = { 2_000, 3_500, 5_000 };
    private const int ContactPlaces = 8, ContactWays = 24;                     // so many places on a ring, and so many directions, are tried
    private const long ContactLaneM = 700;                                     // so much room beside the line between the two: nothing stands in the way of the first shells
    private const long ContactEdgeM = 1_500;                                   // the hunters' middle is so far inside the edge

    /// <summary>
    /// The battle of a chase: the hunters are the first fleet, the hunted the second. The number draws where on the field they meet and which way they fly.
    /// </summary>
    /// <param name="apart">Between the middles of the two fleets, millimetres.</param>
    internal static SpaceScene InChase(SpaceGround ground, SpaceFleet hunters, SpaceFleet hunted, int hunter, long apart, ulong number, SpaceData data) => Of(ground, hunters, hunted, hunter, number, data, apart);

    /// <summary>
    /// Where the two middles are: the first place and direction in the order of the dice with a clear line between them; where there is none, the one with the most room. The line goes on behind the
    /// hunters and ahead of the hunted when they have a troop ship or a carrier there. No ship of either side has its place in a cloud: whoever has is moved out of it, and that may be right in front of
    /// the others. A cloud between the two is no matter, it stops nobody. rule: m7-pursuit §C3
    /// </summary>
    /// <param name="hunters">Where each of them stands, seen from the middle of its fleet, and the room it wants there.</param>
    /// <param name="hunted">The same of the others.</param>
    private ImmutableArray<SideStart> InContact(long apart, bool rearBehind, bool rearAhead, (long Right, long Ahead, long Room)[] hunters, (long Right, long Ahead, long Room)[] hunted, GameRng rng)
    {
        (long X, long Y) near = (rng.NextInt(-ContactShiftM, ContactShiftM) * 1000L, rng.NextInt(-ContactShiftM, ContactShiftM) * 1000L);
        int first = rng.NextInt(0, ContactWays - 1), round = rng.NextInt(0, ContactPlaces - 1);
        var places = ContactRingsM.SelectMany(r => Enumerable.Range(0, ContactPlaces).Select(k => Off(0, 0, Part(round + k, ContactPlaces), 0, r * 1000L))).Prepend(near);
        (long X, long Y, int Heading) best = default;
        long most = long.MinValue;
        foreach (var (x, y) in places)
            for (int k = 0; k < ContactWays; k++)
            {
                int h = Part(first + k, ContactWays);
                var (bx, by) = Off(x, y, h, 0, -apart);
                if (SpaceMath.Length(bx, by) > RadiusMm - ContactEdgeM * 1000) continue;
                var (sx, sy) = rearBehind ? Off(bx, by, h, 0, -RearM * 1000) : (bx, by);
                var (ex, ey) = rearAhead ? Off(x, y, h, 0, RearM * 1000) : (x, y);
                long room = RockCircles.Select(q => Routes.Near(sx, sy, ex, ey, q.X, q.Y) - q.R).DefaultIfEmpty(long.MaxValue).Min();
                room = Math.Min(room - ContactLaneM * 1000, 0); // so much is missing
                if (room > most) room -= Math.Max(Deep(hunters, bx, by, h), Deep(hunted, x, y, h));
                if (room <= most) continue;
                (best, most) = ((x, y, h), room);
                if (room == 0) return Both();
            }
        return Both();

        // so deep the worst one of a fleet would stand in the gas
        long Deep((long Right, long Ahead, long Room)[] fleet, long mx, long my, int h) => fleet.Length == 0 ? 0 : fleet.Max(s =>
        {
            var (sx, sy) = Off(mx, my, h, s.Right, s.Ahead);
            return Gas.SelectMany(g => g.Circles).Select(q => q.R + s.Room - SpaceMath.Length(sx - q.X, sy - q.Y)).Prepend(0).Max();
        });
        ImmutableArray<SideStart> Both()
        {
            var (bx, by) = Off(best.X, best.Y, best.Heading, 0, -apart);
            return ImmutableArray.Create(new SideStart(bx, by, best.Heading), new SideStart(best.X, best.Y, best.Heading));
        }
        static int Part(int k, int of) => SpaceMath.Wrap((long)SpaceMath.Turn * (k % of) / of);
    }
}
