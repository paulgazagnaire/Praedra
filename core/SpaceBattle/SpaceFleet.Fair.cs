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
    private const int MoreEscorts = 2;            // now and then more of them
    private const int EnoughPercent = 15;         // and now and then no more big ones
    private const int MostOfOneClass = 3;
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
            foreach (string q in s.Squadrons) sum += data[q].Worth;
        }
        return (int)sum;
    }

    /// <summary>
    /// The squadrons that a ship of this class has aboard when nobody says otherwise: hunters and bombers in equal parts; a Tender sails with the oldest ones only, a Nest with everything the
    /// Collective has. rule: m7-space-battle §31.4
    /// </summary>
    public static ImmutableArray<string> Wing(SpaceClass c)
    {
        string[] mix = Mixes.TryGetValue(c.Name, out var own) ? own : c.Side == 0 ? new[] { "Sickle", "Thresher" } : new[] { "Fang", "Ox" };
        return Enumerable.Range(0, c.Hangar).Select(i => mix[i % mix.Length]).OrderBy(q => Array.IndexOf(mix, q)).ToImmutableArray();
    }

    private static readonly SortedDictionary<string, string[]> Mixes = new(StringComparer.Ordinal)
    {
        ["Tender"] = new[] { "Gleaner" }, ["Mandate II"] = new[] { "Winnower", "Thresher" }, ["Nest"] = new[] { "Swift", "Breaker" }, ["Barricade"] = new[] { "Fang", "Breaker" },
    };

    private static int Full(SpaceClass c, SpaceData data) => c.Worth + Wing(c).Sum(q => data[q].Worth);

    /// <summary>
    /// A fleet of that side that is a fair match for this one: worth the same to within 5%, made up as an admiral would do it, its hangars full, and another one for another number. rule: m7-space-battle §31.4
    /// </summary>
    public static SpaceFleet Against(SpaceFleet fleet, int side, ulong number, SpaceData data)
    {
        int worth = fleet.Worth(data);
        var rng = new GameRng(number);
        var line = data.Classes.Where(c => c.Side == side && !c.Small && Fights(c)).ToArray();
        var small = data.Classes.Where(c => c.Side == side && c.Small && Fights(c)).ToArray();
        var least = small.MinBy(c => Full(c, data))!;
        List<SpaceClass>? best = null; long off = int.MaxValue;
        for (int draw = 0; draw < Draws && off * 100 > (long)worth * WithinPercent; draw++)
        {
            var ships = new List<SpaceClass>();
            int left = worth;
            while (ships.Count(c => !c.Small) < MostShips - 2)
            {
                var fits = line.Where(c => Full(c, data) <= left + worth * WithinPercent / 100 && ships.Count(x => x == c) < MostOfOneClass && !(c.HasField && ships.Exists(x => x.HasField))
                    && !(c.Size == SizeClass.Huge && Full(c, data) * HugePercent > worth * 100)).ToArray();
                if (fits.Length == 0 || ships.Count > 0 && rng.NextInt(0, 99) < EnoughPercent) break;
                var pick = fits[rng.NextInt(0, fits.Length - 1)];
                ships.Add(pick); left -= Full(pick, data);
            }
            // an escort for each big ship, two for the biggest; at least one pair of eyes
            int escorts = Math.Min(MostShips - ships.Count, Math.Max(1, ships.Sum(c => c.LengthMm >= SecondEscortFromM * 1000 ? 2 : c.LengthMm >= EscortFromM * 1000 ? 1 : 0)) + rng.NextInt(0, MoreEscorts));
            for (int i = 0; i < escorts && (left >= Full(least, data) || i == 0 && worth >= 2 * Full(least, data)); i++)
            {
                var pick = small[rng.NextInt(0, small.Length - 1)];
                ships.Add(pick); left -= Full(pick, data);
            }
            if (ships.Count == 0) { ships.Add(least); left -= Full(least, data); }
            if (Math.Abs(left) < off) (best, off) = (ships, Math.Abs(left));
        }
        return new SpaceFleet(best!.OrderBy(c => c.Small).ThenByDescending(c => Full(c, data)).ThenBy(c => c.Name, StringComparer.Ordinal).Select(c => new FleetShip(c.Name) { Squadrons = Wing(c) }).ToImmutableArray());
    }

    /// <summary>Not a squadron, and not a ship that only carries troops or squadrons.</summary>
    private static bool Fights(SpaceClass c) => c.Fighter == null && !c.Batteries.IsEmpty && !(c.Small && c.Hangar + c.Troops > 0);
}
