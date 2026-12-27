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
    private const long ContactNarrowM = 250;                                   // or so much, where none of the lines tried has that (5 km at The Ice Ring): else all meet at one spot. DEFAULT, Pursuit lead 2026-12-27
    private const long ContactLeastM = 2_000;                                  // no ship that has to make room for a rock or a cloud comes nearer than this to one of the others
    private const long ContactEdgeM = 1_500;                                   // the hunters' middle is so far inside the edge

    /// <summary>
    /// The battle of a chase: the hunters are the first fleet, the hunted the second. The number draws where on the field they meet and which way they fly.
    /// </summary>
    /// <param name="apart">Between the middles of the two fleets, millimetres.</param>
    internal static SpaceScene InChase(SpaceGround ground, SpaceFleet hunters, SpaceFleet hunted, int hunter, long apart, ulong number, SpaceData data) => Of(ground, hunters, hunted, hunter, number, data, apart);

    /// <summary>
    /// Where the two middles are: the first place and direction in the order of the dice with a clear line between them; where there is none, the first with <see cref="ContactNarrowM"/>, and only then the
    /// one with the most, which is the same spot every time. The line goes on behind the hunters and ahead of the hunted when they have a troop ship or a carrier there.
    /// </summary>
    private ImmutableArray<SideStart> InContact(long apart, bool rearBehind, bool rearAhead, GameRng rng)
    {
        (long X, long Y) near = (rng.NextInt(-ContactShiftM, ContactShiftM) * 1000L, rng.NextInt(-ContactShiftM, ContactShiftM) * 1000L);
        int first = rng.NextInt(0, ContactWays - 1), round = rng.NextInt(0, ContactPlaces - 1);
        var places = ContactRingsM.SelectMany(r => Enumerable.Range(0, ContactPlaces).Select(k => Off(0, 0, Part(round + k, ContactPlaces), 0, r * 1000L))).Prepend(near);
        (long X, long Y, int Heading) best = default;
        (long X, long Y, int Heading)? narrow = null;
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
                if (narrow == null && room >= ContactNarrowM * 1000) narrow = (x, y, h);
                if (room <= most) continue;
                (best, most) = ((x, y, h), room);
                if (room >= ContactLaneM * 1000) return Both();
            }
        best = narrow ?? best;
        return Both();

        ImmutableArray<SideStart> Both()
        {
            var (bx, by) = Off(best.X, best.Y, best.Heading, 0, -apart);
            return ImmutableArray.Create(new SideStart(bx, by, best.Heading), new SideStart(best.X, best.Y, best.Heading));
        }
        static int Part(int k, int of) => SpaceMath.Wrap((long)SpaceMath.Turn * (k % of) / of);
    }
}
