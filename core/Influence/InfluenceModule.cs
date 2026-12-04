using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;
using Praedra.Core.Map;
using Praedra.Core.Support;

namespace Praedra.Core.Influence;

/// <summary>One cluster: systems of one side whose own circles touch. Members by system index. rule: m6-influence-zones §Z2.</summary>
public sealed record InfluenceCluster(Side Side, IReadOnlyList<int> Members, int Bonus);

/// <summary>
/// The influence picture of one moment, a pure function of holders and support (no saved state). Per system index: the radius it projects
/// (0 = none), the side whose zone covers it (null = no zone or contested), whether both sides reach it with the same pressure, and each side's
/// pressure (radius minus distance of the strongest source, -1 = out of reach). rule: m6-influence-zones §Z1 to §Z4.
/// </summary>
public sealed class InfluenceMap
{
    public required int[] Radius { get; init; }
    public required Side?[] Zone { get; init; }
    public required bool[] Contested { get; init; }
    public required int[] HandPressure { get; init; }
    public required int[] CollectivePressure { get; init; }
    public required IReadOnlyList<InfluenceCluster> Clusters { get; init; }
    public int PressureOf(int system, Side side) => side == Side.Hand ? HandPressure[system] : CollectivePressure[system];
}

/// <summary>
/// Influence zones (DRAFT for Paul, switch InfluenceZones, off by default until he picks the numbers). Each held system whose holder's support
/// is above the floor projects a circle; circles of one side that touch form a cluster, and a bigger cluster reaches further. A neutral world
/// inside one side's zone (not contested) moves ConversionStep support toward that side every ConversionDays, through the one support entry
/// point, so the Derived control rule makes it join at 60. Runs in slot 6.2 after the support timers. No random draws. No saved state: the map
/// is worked out from holders and support whenever it is asked for. rule: m6-influence-zones.
/// </summary>
public sealed class InfluenceModule
{
    private readonly Game _game;
    private readonly Galaxy _galaxy;
    private readonly FleetModule _fleets;
    private readonly EconomyModule _eco;
    private readonly SupportModule _support;
    private int[]? _dist; // n x n, map units, isqrt of the squared distance; built on first use

    public InfluenceParams Params { get; }
    /// <summary>The switch, fixed when attached. rule: m6-influence-zones §Switch.</summary>
    public bool On { get; }

    private InfluenceModule(Game game, Galaxy galaxy, FleetModule fleets, EconomyModule eco, SupportModule support, InfluenceParams p, bool on)
    {
        _game = game; _galaxy = galaxy; _fleets = fleets; _eco = eco; _support = support; Params = p; On = on;
    }

    // built on first use, so a game with the switch off never pays for it (Ponytail #507)
    private int[] Dist()
    {
        if (_dist != null) return _dist;
        var g = _galaxy; int n = g.Systems.Count;
        var d = new int[n * n];
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                long dx = g.Systems[i].MapX - g.Systems[j].MapX, dy = g.Systems[i].MapY - g.Systems[j].MapY;
                d[i * n + j] = d[j * n + i] = ISqrt(dx * dx + dy * dy);
            }
        return _dist = d;
    }

    /// <summary>Integer square root, rounded down (hard rule 5: integer arithmetic).</summary>
    public static int ISqrt(long v)
    {
        if (v <= 0) return 0;
        long r = (long)Math.Sqrt(v); // a first guess only; corrected below so the answer never rests on floating point
        while (r * r > v) r--;
        while ((r + 1) * (r + 1) <= v) r++;
        return (int)r;
    }

    /// <summary>Create the module; with <paramref name="on"/> register slot 6.2 (after the support module's timers). rule: §Switch.</summary>
    public static InfluenceModule Attach(Game game, Galaxy galaxy, FleetModule fleets, EconomyModule eco, SupportModule support, InfluenceParams? p = null, bool on = false)
    {
        var m = new InfluenceModule(game, galaxy, fleets, eco, support, p ?? new InfluenceParams(), on);
        if (on && m.Params.ConversionStep > 0) game.RegisterHook("6.2", m.Convert);
        return m;
    }

    public int Distance(int a, int b) => Dist()[a * _galaxy.Systems.Count + b];

    /// <summary>The map now, with the module's numbers.</summary>
    public InfluenceMap Map() => Compute(Params);

    /// <summary>The map now with other numbers (the sim's what-if runs). rule: §Z1 to §Z4.</summary>
    public InfluenceMap Compute(InfluenceParams p) => Compute(p, i =>
    {
        string name = _galaxy.Systems[i].Name;
        return _eco.IsDestroyed(name) || !_eco.SlotsOf(name).Populated ? null : _fleets.OwnerOf(name);
    }, (i, h) => _eco.SupportOf(_galaxy.Systems[i].Name, h));

    /// <summary>
    /// The map from a given picture: <paramref name="holderOf"/> gives the holder of a system index (null = neutral, unknown, destroyed or
    /// unpopulated: projects nothing) and <paramref name="supportOf"/> the support of that holder there. The screens pass what the player knows
    /// (fog: never the other side's live state); the rule passes the truth. rule: m6-influence-zones §Z1 to §Z4, §Z8 Fog.
    /// </summary>
    public InfluenceMap Compute(InfluenceParams p, Func<int, Side?> holderOf, Func<int, Side, int> supportOf)
    {
        int n = _galaxy.Systems.Count;
        var holder = new Side?[n];
        var baseR = new int[n];
        for (int i = 0; i < n; i++)
        {
            if (holderOf(i) is not Side h) continue;
            holder[i] = h;
            baseR[i] = BaseRadius(p, supportOf(i, h)); // rule: §Z1
        }
        // §Z2 clusters: union-find over projecting systems of one side whose base circles touch (index order, so no hash order anywhere)
        var parent = new int[n];
        for (int i = 0; i < n; i++) parent[i] = i;
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        for (int i = 0; i < n; i++)
        {
            if (baseR[i] == 0) continue;
            for (int j = i + 1; j < n; j++)
                if (baseR[j] > 0 && holder[j] == holder[i] && Distance(i, j) <= baseR[i] + baseR[j])
                {
                    int a = Find(i), b = Find(j);
                    if (a != b) parent[Math.Max(a, b)] = Math.Min(a, b);
                }
        }
        var members = new SortedDictionary<int, List<int>>();
        for (int i = 0; i < n; i++)
            if (baseR[i] > 0) { int r = Find(i); if (!members.TryGetValue(r, out var l)) members[r] = l = new List<int>(); l.Add(i); }
        var clusters = new List<InfluenceCluster>();
        var radius = new int[n];
        foreach (var (root, list) in members)
        {
            int bonus = Bonus(p, list.Count); // rule: §Z3
            clusters.Add(new InfluenceCluster(holder[root]!.Value, list, bonus));
            foreach (var i in list) radius[i] = Math.Min(p.MaxRadius, baseR[i] + bonus);
        }
        // §Z4 zones: each side's pressure at every system = the best (radius - distance) of its sources; the higher pressure wins, ties are contested
        var hp = new int[n]; var cp = new int[n]; var zone = new Side?[n]; var contested = new bool[n];
        for (int x = 0; x < n; x++)
        {
            int bh = -1, bc = -1;
            for (int s = 0; s < n; s++)
            {
                if (radius[s] == 0) continue;
                int pr = radius[s] - Distance(s, x);
                if (pr < 0) continue;
                if (holder[s] == Side.Hand) { if (pr > bh) bh = pr; } else if (pr > bc) bc = pr;
            }
            hp[x] = bh; cp[x] = bc;
            if (bh < 0 && bc < 0) continue;
            if (bh == bc) contested[x] = true;
            else zone[x] = bh > bc ? Side.Hand : Side.Collective;
        }
        return new InfluenceMap { Radius = radius, Zone = zone, Contested = contested, HandPressure = hp, CollectivePressure = cp, Clusters = clusters };
    }

    /// <summary>rule: m6-influence-zones §Z1: 0 at or below the floor, else FullRadius scaled by how far support is above the floor, at least MinRadius.</summary>
    public static int BaseRadius(InfluenceParams p, int holderSupport)
    {
        if (holderSupport <= p.SupportFloor) return 0;
        int r = p.FullRadius * (holderSupport - p.SupportFloor) / (100 - p.SupportFloor);
        return Math.Max(p.MinRadius, r);
    }

    /// <summary>rule: m6-influence-zones §Z3: the reach a cluster of <paramref name="size"/> systems adds to each member.</summary>
    public static int Bonus(InfluenceParams p, int size) => p.Growth switch
    {
        InfluenceGrowth.PerDoubling => p.GrowthStep * Log2(size),
        InfluenceGrowth.PerSystem => p.GrowthStep * (size - 1),
        _ => 0,
    };

    private static int Log2(int v) { int k = 0; while (v > 1) { v >>= 1; k++; } return k; }

    // ================================================================== §Z5 conversion (slot 6.2)

    /// <summary>
    /// rule: m6-influence-zones §Z5: on every ConversionDays-th day, each populated, not destroyed neutral world inside one side's zone (not
    /// contested) gets ConversionStep support for that side; with PushEnemyWorlds also each enemy-held world there with no regiments of its holder.
    /// The map is worked out once, before any change, so the order of the worlds cannot matter; changes go in system index order.
    /// </summary>
    private void Convert(StepContext ctx)
    {
        int day = ctx.Day + 1;
        if (day % Params.ConversionDays != 0) return;
        var map = Map();
        int tick = day / Params.ConversionDays;
        bool Ticks(Side side)
        {
            if (side == Side.Hand ? !Params.HandConverts : !Params.CollectiveConverts) return false;
            if (Params.OverstretchWorlds <= 0) return true;
            int held = 0; // rule: §Z7 overstretch, counted in index order before any change
            foreach (var st in _galaxy.Systems) if (_fleets.OwnerOf(st.Name) == side) held++;
            return tick % (1 + held / Params.OverstretchWorlds) == 0;
        }
        bool handTicks = Ticks(Side.Hand), collectiveTicks = Ticks(Side.Collective);
        for (int i = 0; i < _galaxy.Systems.Count; i++)
        {
            if (map.Zone[i] is not Side z || !(z == Side.Hand ? handTicks : collectiveTicks)) continue;
            string name = _galaxy.Systems[i].Name;
            if (_eco.IsDestroyed(name) || !_eco.SlotsOf(name).Populated) continue;
            var h = _fleets.OwnerOf(name);
            if (h == z) continue;
            if (h != null && (!Params.PushEnemyWorlds || _support.RegimentCount(name) > 0)) continue;
            _support.ChangeSupport(ctx, name, z, Params.ConversionStep, SupportCause.Influence);
        }
    }
}
