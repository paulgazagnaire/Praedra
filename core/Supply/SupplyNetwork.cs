using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;
using Praedra.Core.Influence;
using Praedra.Core.Map;
using Praedra.Core.Travel;

namespace Praedra.Core.Supply;

/// <summary>
/// The supply network: the systems a side's regiments and squadrons can reach on their own. Lanes held at both ends and not cut by a raid,
/// plus the inside of the side's influence zone, grouped by the cluster that reaches it. Worked out from the truth whenever asked; no saved
/// state. The answer is reused while its inputs (holders, support, cuts) are unchanged, so it only saves time: same answers. No random draws.
/// rule: m6-supply-network.
/// </summary>
public sealed class SupplyNetwork
{
    private readonly Galaxy _galaxy;
    private readonly FleetModule _fleets;
    private readonly EconomyModule _eco;
    private readonly TollModule _tolls;
    private readonly InfluenceModule _influence;
    private readonly Cache[] _cache = new Cache[2];

    /// <summary>The switch, fixed when attached. rule: m6-supply-network §Switch.</summary>
    public bool On { get; }
    /// <summary>Each zone patch (the zone a cluster reaches) is a network of its own; off (DEFAULT) = the whole zone of a side is one network.
    /// rule: m6-supply-network §N-1 Zone (Paul 2026-12-18 card: "Whole zone").</summary>
    public bool ZonePatches { get; set; }

    private sealed class Cache
    {
        public required Side?[] Holder; public required int[] Support; public required string[] Cut; public required int[] Component;
    }

    public SupplyNetwork(Galaxy galaxy, FleetModule fleets, EconomyModule eco, TollModule tolls, InfluenceModule influence, bool on)
    {
        _galaxy = galaxy; _fleets = fleets; _eco = eco; _tolls = tolls; _influence = influence; On = on;
    }

    /// <summary>The network component of every system for <paramref name="side"/> (by system index; equal numbers = connected). rule: §N-1.</summary>
    public IReadOnlyList<int> Components(Side side)
    {
        int n = _galaxy.Systems.Count;
        var holder = new Side?[n];
        var support = new int[n];
        for (int i = 0; i < n; i++)
        {
            string name = _galaxy.Systems[i].Name;
            holder[i] = _fleets.OwnerOf(name);
            // the influence map's own inputs (m6-influence-zones §Z1): a destroyed or unpopulated system projects nothing
            if (_influence.On && holder[i] is Side h && !_eco.IsDestroyed(name) && _eco.SlotsOf(name).Populated) support[i] = _eco.SupportOf(name, h) + 1;
        }
        var cut = _tolls.LaneTolls ? _tolls.CutLinks(side).Select(l => l.Key).ToArray() : Array.Empty<string>(); // link order
        int slot = side == Side.Hand ? 0 : 1;
        if (_cache[slot] is { } c && c.Holder.AsSpan().SequenceEqual(holder) && c.Support.AsSpan().SequenceEqual(support) && c.Cut.AsSpan().SequenceEqual(cut))
            return c.Component;
        var comp = Compute(side, holder, support, cut);
        _cache[slot] = new Cache { Holder = holder, Support = support, Cut = cut, Component = comp };
        return comp;
    }

    private int[] Compute(Side side, Side?[] holder, int[] support, string[] cutKeys)
    {
        int n = _galaxy.Systems.Count;
        var parent = new int[n];
        for (int i = 0; i < n; i++) parent[i] = i;
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[Math.Max(a, b)] = Math.Min(a, b); }

        // held lanes (any kind), unless a raid cut the pair for this side. rule: §N-1 Held lane; m6-lane-tolls §T-2, §T-5
        var cutPairs = new HashSet<(int, int)>(); // lookup only
        foreach (var key in cutKeys)
        {
            var l = _tolls.Links.First(x => x.Key == key);
            if (_galaxy.TryFindSystem(l.A, out var a) && _galaxy.TryFindSystem(l.B, out var b)) cutPairs.Add((Math.Min(a, b), Math.Max(a, b)));
        }
        foreach (var lane in _galaxy.Lanes) // file order
            if (holder[lane.A] == side && holder[lane.B] == side && !cutPairs.Contains((Math.Min(lane.A, lane.B), Math.Max(lane.A, lane.B))))
                Union(lane.A, lane.B);

        // the zone, grouped by the cluster that reaches it. rule: §N-1 Zone; m6-influence-zones §Z2, §Z4
        if (_influence.On)
        {
            var map = _influence.Compute(_influence.Params, i => support[i] > 0 ? holder[i] : null, (i, _) => support[i] - 1);
            if (!ZonePatches)
            {
                int first = -1;
                for (int x = 0; x < n; x++) // index order
                    if (map.Zone[x] == side) { if (first < 0) first = x; else Union(first, x); }
            }
            else foreach (var cl in map.Clusters) // cluster order (smallest member first)
            {
                if (cl.Side != side) continue;
                int root = cl.Members[0];
                foreach (var m in cl.Members) Union(root, m);
                for (int x = 0; x < n; x++)
                {
                    if (map.Zone[x] != side) continue;
                    foreach (var m in cl.Members)
                        if (map.Radius[m] - _influence.Distance(m, x) >= 0) { Union(root, x); break; }
                }
            }
        }
        var comp = new int[n];
        for (int i = 0; i < n; i++) comp[i] = Find(i);
        return comp;
    }

    /// <summary>Are the two systems connected for <paramref name="side"/>? Always true with the switch off. rule: §N-2.</summary>
    public bool Connected(Side side, string from, string to)
    {
        if (!On || from == to) return true;
        if (!_galaxy.TryFindSystem(from, out var a) || !_galaxy.TryFindSystem(to, out var b)) return false;
        var c = Components(side);
        return c[a] == c[b];
    }

    /// <summary>
    /// The way a shipless move takes: the fastest path with no stop outside the start's component. With the switch off, the plain fastest
    /// path. Rejected <see cref="PathStatus.Unreachable"/> when the two are not connected (the orders check <see cref="Connected"/> first).
    /// rule: §N-3.
    /// </summary>
    public PathResult FindPath(Side side, string from, string to, int speed)
    {
        if (!On) return _fleets.FindPath(from, to, speed);
        if (!_galaxy.TryFindSystem(from, out var a) || !_galaxy.TryFindSystem(to, out var b)) return PathResult.Rejected(PathStatus.UnknownSystem);
        var c = Components(side);
        if (a != b && c[a] != c[b]) return PathResult.Rejected(PathStatus.Unreachable);
        var avoid = new List<int>();
        for (int i = 0; i < c.Count; i++) if (c[i] != c[a]) avoid.Add(i);
        return _fleets.FindPathAvoiding(a, b, speed, avoid);
    }
}
