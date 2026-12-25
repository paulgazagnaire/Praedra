using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Data;

namespace Praedra.Core.SpaceBattle;

/// <summary>What a fleet is worth in a battle, and a fair enemy for any fleet. rule: m7-space-battle §31.3, §31.4</summary>
public sealed partial record SpaceFleet
{
    // rule: m7-space-battle §31.4
    private const int WithinPercent = 5;          // so near in worth is fair
    private const int Draws = 4000;               // so many fleets it draws at the most; the best one counts when none is near enough
    private const int EscortFromM = 550;          // a ship of this length wants an escort
    private const int SecondEscortFromM = 800;    // and one of this length two
    private const int MostOfOneClass = 3;
    private const long TroopHullMilli = 300_000;  // less hull than this for each regiment aboard: a troop ship
    private const int HugePercent = 140;          // a huge ship comes only into a fleet that is worth so much more than it

    /// <summary>
    /// What the fleet is worth in a battle: the worth of its ships as it was measured, as much of it as is left of their hulls, and its squadrons. Not the same as what it cost: fleets of the same cost
    /// are far from even. rule: m7-space-battle §31.3
    /// </summary>
    public int Worth(SpaceData data)
    {
        long sum = 0;
        foreach (var s in Ships)
        {
            var c = data[s.Class];
            sum += s.HullMilli < 0 ? c.Worth : c.Worth * s.HullMilli / Math.Max(1, c.HullMilli);
        }
        return (int)sum;
    }

    /// <summary>
    /// A fleet of that side that is a fair match for this one: worth the same to within 5%, made up as an admiral would do it, and another one for another number. rule: m7-space-battle §31.4
    /// </summary>
    public static SpaceFleet Against(SpaceFleet fleet, int side, ulong number, SpaceData data)
    {
        int worth = fleet.Worth(data);
        var rng = new GameRng(number);
        var line = data.Classes.Where(c => c.Side == side && !c.Small && Fights(c)).ToArray();
        var small = data.Classes.Where(c => c.Side == side && c.Small && Fights(c)).ToArray();
        var least = small.MinBy(c => c.Worth)!;
        List<SpaceClass>? best = null; long off = int.MaxValue;
        for (int draw = 0; draw < Draws && off * 100 > (long)worth * WithinPercent; draw++)
        {
            var ships = new List<SpaceClass>();
            int left = worth;
            while (ships.Count(c => !c.Small) < MostShips - 2)
            {
                var fits = line.Where(c => c.Worth <= left + worth * WithinPercent / 100 && ships.Count(x => x == c) < MostOfOneClass && !(c.HasField && ships.Exists(x => x.HasField))
                    && !(c.Size == SizeClass.Huge && c.Worth * HugePercent > worth * 100)).ToArray();
                if (fits.Length == 0 || ships.Count > 0 && rng.NextInt(0, 99) < 25) break;
                var pick = fits[rng.NextInt(0, fits.Length - 1)];
                ships.Add(pick); left -= pick.Worth;
            }
            // an escort for each big ship, two for the biggest; at least one pair of eyes
            int escorts = Math.Min(MostShips - ships.Count, Math.Max(1, ships.Sum(c => c.LengthMm >= SecondEscortFromM * 1000 ? 2 : c.LengthMm >= EscortFromM * 1000 ? 1 : 0)));
            for (int i = 0; i < escorts && (left >= least.Worth || i == 0 && worth >= 2 * least.Worth); i++)
            {
                var pick = small[rng.NextInt(0, small.Length - 1)];
                ships.Add(pick); left -= pick.Worth;
            }
            if (ships.Count == 0) { ships.Add(least); left -= least.Worth; }
            if (Math.Abs(left) < off) (best, off) = (ships, Math.Abs(left));
        }
        return new SpaceFleet(best!.OrderBy(c => c.Small).ThenByDescending(c => c.Worth).ThenBy(c => c.Name, StringComparer.Ordinal).Select(c => new FleetShip(c.Name)).ToImmutableArray());
    }

    /// <summary>Not a ship that only carries troops or squadrons.</summary>
    private static bool Fights(SpaceClass c) => c.Worth > 0 && !c.Batteries.IsEmpty && c.Troops * TroopHullMilli < c.HullMilli && !(c.Small && c.Hangar > 0);
}
