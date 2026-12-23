using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.Data;
using Praedra.Core.TacticalBattle;

namespace Praedra.Core.SpaceBattle;

/// <summary>What one class can do in flight, in the battle's own units (micrometres and ticks). rule: m7-space-battle §3</summary>
public sealed class SpaceClass
{
    public required string Name { get; init; }
    /// <summary>0 the Hand, 1 the Collective.</summary>
    public required int Side { get; init; }
    /// <summary>Micrometres a tick.</summary>
    public required long TopSpeed { get; init; }
    /// <summary>Speed gained a tick at full push: top speed / burn ticks. The jets brake with the same. rule: m7-space-battle §3, §4.2</summary>
    public required long Push { get; init; }
    public required int BurnTicks { get; init; }
    public required int QuarterTicks { get; init; }
    /// <summary>Fastest swing and how much it may change, in millionths of a degree a tick. rule: m7-space-battle §5.1</summary>
    public required int SwingRate { get; init; }
    public required int SwingGain { get; init; }
    public required int LengthMm { get; init; }
    public required int WidthMm { get; init; }
    public required int SightMm { get; init; }
    /// <summary>The ship's middle stays this far from every rock. rule: m7-space-battle §6.2</summary>
    public required int RockRoomMm { get; init; }
    public required long HullMilli { get; init; }
    public required long ShieldMilli { get; init; }
}

/// <summary>The classes that have flight data, by name. rule: m7-space-battle §3, §Numbers</summary>
public sealed class SpaceData
{
    public const string ShipsFile = "space-ships.csv";

    private static readonly Lazy<SpaceData> _default = new(() => Load(Path.Combine(Setup.GameData.FindRepoRoot(), "data")));
    /// <summary>The repository's data with the numbers of the data file, loaded once.</summary>
    public static SpaceData Default => _default.Value;

    private readonly SortedDictionary<string, SpaceClass> _byName;

    public SpaceParams Params { get; }

    private SpaceData(SortedDictionary<string, SpaceClass> byName, SpaceParams p) { _byName = byName; Params = p; }

    public SpaceClass this[string name] => _byName.TryGetValue(name, out var c) ? c : throw new ArgumentException($"{ShipsFile}: no class '{name}'.");
    public IEnumerable<string> Names => _byName.Keys;

    public static SpaceData Load(string dataDir) => Load(dataDir, SpaceParams.Load(Path.Combine(dataDir, "design")));

    public static SpaceData Load(string dataDir, SpaceParams p)
    {
        string design = Path.Combine(dataDir, "design");
        var stats = CsvTable.Load(Path.Combine(design, NewBattleData.StatsFile));
        var caps = CsvTable.Load(Path.Combine(dataDir, "classic", "capital-ships.csv"));
        var ships = CsvTable.Load(Path.Combine(design, ShipsFile));
        stats.Require("name", "side", "hull", "shield_pool", "sublight");
        caps.Require("name", "detection");
        ships.Require("name", "burn_ticks", "quarter_turn_ticks", "length_m", "width_m", "source");
        var statRow = Rows(stats);
        var capRow = Rows(caps);
        var byName = new SortedDictionary<string, SpaceClass>(StringComparer.Ordinal);
        for (int r = 0; r < ships.RowCount; r++)
        {
            string name = ships.Get(r, "name").Trim();
            if (!statRow.TryGetValue(name, out int s) || !capRow.TryGetValue(name, out int c)) throw new DataLoadException($"{ships.Where(r)}: '{name}' is not a ship class.");
            int burn = ships.GetInt(r, "burn_ticks"), quarter = ships.GetInt(r, "quarter_turn_ticks"), length = ships.GetInt(r, "length_m");
            if (burn < 1 || quarter < 10 || length < 1) throw new DataLoadException($"{ships.Where(r)}: numbers must be above 0.");
            // rule: m7-space-battle §3: metres a second = micrometres a tick / 100,000
            long top = (p.SpeedBaseMps + (long)p.SpeedPerPointMps * stats.GetInt(s, "sublight")) * 100_000;
            int ramp = Math.Max(1, quarter * p.SwingRampPercent / 100);
            int rate = SpaceMath.QuarterTurn / (quarter - ramp);
            byName.Add(name, new SpaceClass
            {
                Name = name, Side = stats.Get(s, "side").Trim() == "Collective" ? 1 : 0,
                TopSpeed = top, Push = top / burn, BurnTicks = burn, QuarterTicks = quarter, SwingRate = rate, SwingGain = rate / ramp,
                LengthMm = length * 1000, WidthMm = ships.GetInt(r, "width_m") * 1000, SightMm = (p.SightBaseM + p.SightPerPointM * caps.GetInt(c, "detection")) * 1000,
                RockRoomMm = length * 500 + p.RockMarginM * 1000,
                HullMilli = Milli.Parse(stats.Get(s, "hull"), stats.Where(s)), ShieldMilli = Milli.Parse(stats.Get(s, "shield_pool"), stats.Where(s)),
            });
        }
        return new SpaceData(byName, p);
    }

    private static Dictionary<string, int> Rows(CsvTable t) // lookup only
    {
        var d = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int r = 0; r < t.RowCount; r++) d[t.Get(r, "name").Trim()] = r;
        return d;
    }
}

/// <summary>A circle on the field, millimetres.</summary>
public readonly record struct Circle(long X, long Y, long R);

/// <summary>A rock or a gas cloud: all its circles together. rule: m7-space-battle §2.2</summary>
public sealed record SpaceShape(int Id, string Size, ImmutableArray<Circle> Circles);

/// <summary>Where a ship starts: millimetres, heading in millionths of a degree.</summary>
public sealed record SpaceStart(string Class, long X, long Y, int Heading);

/// <summary>A field and who stands where. rule: m7-space-battle §2</summary>
public sealed record SpaceScene(string Name, long RadiusMm, ImmutableArray<SpaceShape> Rocks, ImmutableArray<SpaceShape> Gas, ImmutableArray<SpaceStart> Ships)
{
    public const string File = "space-scenes.csv";

    /// <summary>All rock circles in order of rock and row.</summary>
    public ImmutableArray<Circle> RockCircles { get; } = Rocks.SelectMany(r => r.Circles).ToImmutableArray();

    public static SpaceScene Load(string designDir, string scene)
    {
        var t = CsvTable.Load(Path.Combine(designDir, File));
        t.Require("scene", "kind", "id", "name", "x_m", "y_m", "radius_m", "heading_deg", "source");
        long radius = 0;
        var rocks = new SortedDictionary<int, (string Size, List<Circle> C)>();
        var gas = new SortedDictionary<int, (string Size, List<Circle> C)>();
        var ships = new SortedDictionary<int, SpaceStart>();
        for (int r = 0; r < t.RowCount; r++)
        {
            if (t.Get(r, "scene").Trim() != scene) continue;
            string kind = t.Get(r, "kind").Trim(), name = t.Get(r, "name").Trim();
            int id = t.GetInt(r, "id");
            long x = t.GetInt(r, "x_m") * 1000L, y = t.GetInt(r, "y_m") * 1000L;
            switch (kind)
            {
                case "field": radius = t.GetInt(r, "radius_m") * 1000L; break;
                case "rock": Add(rocks); break;
                case "gas": Add(gas); break;
                case "ship": if (!ships.TryAdd(id, new SpaceStart(name, x, y, SpaceMath.Wrap(t.GetInt(r, "heading_deg") * (long)SpaceMath.Degree)))) throw new DataLoadException($"{t.Where(r)}: ship {id} twice."); break;
                default: throw new DataLoadException($"{t.Where(r)}: unknown kind '{kind}'.");
            }
            void Add(SortedDictionary<int, (string Size, List<Circle> C)> d)
            {
                if (!d.TryGetValue(id, out var s)) d[id] = s = (name, new List<Circle>());
                s.C.Add(new Circle(x, y, t.GetInt(r, "radius_m") * 1000L));
            }
        }
        if (radius <= 0) throw new DataLoadException($"{File}: scene '{scene}' has no field.");
        static ImmutableArray<SpaceShape> Shapes(SortedDictionary<int, (string Size, List<Circle> C)> d) => d.Select(k => new SpaceShape(k.Key, k.Value.Size, k.Value.C.ToImmutableArray())).ToImmutableArray();
        return new SpaceScene(scene, radius, Shapes(rocks), Shapes(gas), ships.Values.ToImmutableArray());
    }
}
