using Praedra.Core.Clock;
using Praedra.Core.Defenses;
using Praedra.Core.Fleets;
using Praedra.Core.Map;

namespace Praedra.Core.Economy;

/// <summary>
/// One great-route link: two consecutive stops of one of the five great routes. <see cref="Order"/> is its place in <see cref="TollModule.Links"/>
/// (routes by name, ordinal; inside a route the stops as walked from its first end). <see cref="A"/> is the stop met first on that walk.
/// rule: m6-lane-tolls §T-1 Links.
/// </summary>
public sealed record TollLink(int Order, string Route, string A, string B)
{
    /// <summary>The link's identity in saves and events: route name plus its two stops (m6-lane-tolls §T-1: route name plus the two stop ids).</summary>
    public string Key => $"{Route}:{A}-{B}";
    public bool Touches(string stop) => A == stop || B == stop;
    public string Other(string stop) => A == stop ? B : A;
}

/// <summary>A raid timer as the AI and the screens read it: the stop, the victim side, the days counted, and the victim's links it cuts so far
/// (keys, link order; empty before the first cut). How many more and when: <see cref="TollModule.CutCount"/>, <see cref="TollModule.DaysToMoreCut"/>.
/// rule: m6-lane-tolls §T-5.</summary>
public sealed record RaidTimerView(string Stop, Side Victim, int Days, bool Cutting, IReadOnlyList<string> CutLinks);

/// <summary>
/// Lane tolls: every great-route link a side holds at both ends adds upkeep room (15 each, +10% / +20% on stretches joined to the capital, capped
/// at 500); an armed enemy fleet that stays at a held stop cuts the links one stop around it, nearest first, 2 more on each ramp day (4, 7, 10, 12;
/// RaidCutRamp; off: all of them after 10 days); a drop in tolls never sets off autoscrap
/// (the high-water mark H). Runs in slot 6.65 (after the yards at 6.6, before autoscrap at 6.7). Holds data and settings only; the state lives in
/// <see cref="EconomyState.Tolls"/>. No random draws. rule: m6-lane-tolls.
/// </summary>
public sealed class TollModule
{
    /// <summary>The lane kind of the great routes in the lanes file. rule: m1-galaxy-data §What the loader reads (kind route = great route); m6-lane-tolls §T-1.</summary>
    public const string GreatRouteKind = "route";

    private readonly Game _game;
    private readonly Galaxy _galaxy;
    private readonly FleetModule _fleets;
    private readonly EconomyModule _eco;
    private readonly DefenseModule _defenses;

    // lookups only, never iterated (CLAUDE.md hard rule 3)
    private readonly Dictionary<string, int[]> _linksAt = new(StringComparer.Ordinal);       // stop -> link orders, ascending
    private readonly Dictionary<string, int> _byKey = new(StringComparer.Ordinal);          // link key -> order
    private readonly string[] _stops;                                                        // every stop of a great route, ordinal

    public TollParams Params { get; }
    /// <summary>The switch, fixed when attached. rule: m6-lane-tolls §Switch (DEFAULT on in New, off in Classic).</summary>
    public bool LaneTolls { get; }
    /// <summary>A link is held when its side holds both stops (DEFAULT on); off = either stop. rule: m6-lane-tolls §T-2.</summary>
    public bool TollNeedsBothStops { get; set; } = true;
    /// <summary>An armed fleet of the victim at the stop resets its timer and stops the cut (DEFAULT on). rule: m6-lane-tolls §T-5 Guard.</summary>
    public bool GuardStopsCut { get; set; } = true;
    /// <summary>The cut grows a few links at a time, nearest first (DEFAULT on, Decided Paul 2026-12-04); off = nothing until RaidCutDelay, then the
    /// whole reach at once (the 2026-12-03 rule). rule: m6-lane-tolls §T-5 Ramp, Ramp off.</summary>
    public bool RaidCutRamp { get; set; } = true;
    /// <summary>A raider at a stop with a completed defence facility of the victim cuts nothing and starts no timer (DEFAULT on). rule: m6-lane-tolls §T-5 Defended stop.</summary>
    public bool DefendedStopsImmune { get; set; } = true;
    /// <summary>The enemy's toll income is never shown (DEFAULT on): <see cref="TollRoomSeenBy"/> answers null for it. rule: m6-lane-tolls §T-7.</summary>
    public bool EnemyTollsHidden { get; set; } = true;

    /// <summary>The great-route links, routes by name (ordinal), inside a route in stop order. rule: m6-lane-tolls §T-1, §Where it runs (6.65.b order).</summary>
    public IReadOnlyList<TollLink> Links { get; }

    private TollModule(Game game, Galaxy galaxy, FleetModule fleets, EconomyModule eco, DefenseModule defenses, TollParams p, bool laneTolls)
    {
        _game = game; _galaxy = galaxy; _fleets = fleets; _eco = eco; _defenses = defenses; Params = p; LaneTolls = laneTolls;
        Links = BuildLinks(galaxy);
        var at = new SortedDictionary<string, List<int>>(StringComparer.Ordinal);
        foreach (var l in Links)
        {
            _byKey[l.Key] = l.Order;
            foreach (var s in new[] { l.A, l.B })
            {
                if (!at.TryGetValue(s, out var list)) at[s] = list = new List<int>();
                list.Add(l.Order);
            }
        }
        foreach (var kv in at) _linksAt[kv.Key] = kv.Value.ToArray();
        _stops = at.Keys.ToArray();
    }

    /// <summary>
    /// Create the module and, with <paramref name="laneTolls"/> on, register slot 6.65. Attach after the defence module (it reads the defence
    /// facilities). Off: nothing is registered and the economy's room has no tolls, so the game is the game without tolls. rule: m6-lane-tolls §Switch.
    /// </summary>
    public static TollModule Attach(Game game, Galaxy galaxy, FleetModule fleets, EconomyModule eco, DefenseModule defenses, TollParams? p = null, bool laneTolls = true)
    {
        var m = new TollModule(game, galaxy, fleets, eco, defenses, p ?? new TollParams(), laneTolls);
        eco.LaneTolls = laneTolls;
        if (laneTolls) game.RegisterHook("6.65", m.DayEnd);
        return m;
    }

    private GameState S => _game.State;

    // ================================================================== the links (pure, from the galaxy)

    /// <summary>
    /// The great-route links in route order (name, ordinal) and, inside a route, stop order: each connected piece of the route is walked from its
    /// first end (the ordinal-smallest stop with one link on the route; the smallest stop if it has no end), depth first, neighbours by name.
    /// rule: m6-lane-tolls §T-1 (route stop order), hard rule 3.
    /// </summary>
    private static List<TollLink> BuildLinks(Galaxy galaxy)
    {
        var byRoute = new SortedDictionary<string, List<Lane>>(StringComparer.Ordinal);
        foreach (var lane in galaxy.Lanes) // the galaxy's own order; regrouped and sorted below
        {
            if (lane.Kind != GreatRouteKind || string.IsNullOrEmpty(lane.Routes)) continue;
            if (!byRoute.TryGetValue(lane.Routes, out var l)) byRoute[lane.Routes] = l = new List<Lane>();
            l.Add(lane);
        }
        var links = new List<TollLink>();
        foreach (var (route, lanes) in byRoute)
        {
            var adj = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
            foreach (var lane in lanes)
            {
                Add(lane.NameA, lane.NameB); Add(lane.NameB, lane.NameA);
            }
            void Add(string a, string b)
            {
                if (!adj.TryGetValue(a, out var set)) adj[a] = set = new SortedSet<string>(StringComparer.Ordinal);
                set.Add(b);
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);       // membership only
            var done = new HashSet<string>(StringComparer.Ordinal);       // membership only (pair keys)
            while (true)
            {
                string? start = adj.Where(kv => !seen.Contains(kv.Key) && kv.Value.Count == 1).Select(kv => kv.Key).FirstOrDefault()
                                ?? adj.Keys.FirstOrDefault(k => !seen.Contains(k));
                if (start == null) break;
                Walk(start);
            }
            void Walk(string at)
            {
                seen.Add(at);
                foreach (var next in adj[at])
                {
                    string pair = string.CompareOrdinal(at, next) < 0 ? at + "\n" + next : next + "\n" + at;
                    if (!done.Add(pair)) continue;
                    links.Add(new TollLink(links.Count, route, at, next));
                    if (!seen.Contains(next)) Walk(next);
                }
            }
        }
        return links;
    }

    /// <summary>The links at a stop (every great route through it), link order.</summary>
    public IReadOnlyList<TollLink> LinksAt(string stop) =>
        _linksAt.TryGetValue(stop, out var ids) ? ids.Select(i => Links[i]).ToList() : Array.Empty<TollLink>();

    /// <summary>The link with this key, or null.</summary>
    public TollLink? LinkOf(string key) => _byKey.TryGetValue(key, out var i) ? Links[i] : null;

    /// <summary>
    /// Every great-route link a raider sitting at <paramref name="stop"/> would cut, whoever holds it: along each great route through the stop, the
    /// links within <see cref="TollParams.RaidCutReach"/> of it (2: the link at the stop and the next one beyond the neighbour), so 4 on an ordinary
    /// stop, fewer at a route end, up to 8 where two routes cross (no cap, DEFAULT). Pure; link order. rule: m6-lane-tolls §T-5 Cut.
    /// </summary>
    public IReadOnlyList<TollLink> CutReach(string stop) => Rings(stop).Keys.Select(i => Links[i]).ToList();

    /// <summary>
    /// The same links in the order a ramping raid cuts them, nearest first: ring 1 (the links at the stop) before ring 2 (the next link beyond each
    /// neighbour), and so on; inside a ring by route name (ordinal), then stop order (that is link order). Pure. rule: m6-lane-tolls §T-5 Ramp.
    /// </summary>
    public IReadOnlyList<TollLink> CutOrder(string stop) =>
        Rings(stop).OrderBy(kv => kv.Value).ThenBy(kv => kv.Key).Select(kv => Links[kv.Key]).ToList();

    /// <summary>The ring of each link within reach (1 = at the stop), by link order; a link met from both ends keeps its nearer ring.</summary>
    private SortedDictionary<int, int> Rings(string stop)
    {
        var cut = new SortedDictionary<int, int>(); // link order -> ring
        if (!_linksAt.ContainsKey(stop)) return cut;
        foreach (var route in LinksAt(stop).Select(l => l.Route).Distinct().OrderBy(r => r, StringComparer.Ordinal))
        {
            // breadth first along this route only: the links met from the stops less than RaidCutReach steps from the raided stop
            var dist = new Dictionary<string, int>(StringComparer.Ordinal) { [stop] = 0 }; // lookup only
            var frontier = new List<string> { stop };
            for (int d = 0; d < Params.RaidCutReach && frontier.Count > 0; d++)
            {
                var next = new List<string>();
                foreach (var s in frontier)
                    foreach (int i in _linksAt[s])
                    {
                        var l = Links[i];
                        if (l.Route != route) continue;
                        cut.TryAdd(i, d + 1);                                                // breadth first: the first ring met is the nearest
                        string o = l.Other(s);
                        if (dist.TryAdd(o, d + 1)) next.Add(o);
                    }
                frontier = next;
            }
        }
        return cut;
    }

    // ================================================================== held, defended, armed (the truth)

    /// <summary>Does <paramref name="side"/> hold the stop (the owner test the economy uses)? rule: m6-lane-tolls §T-2; m2-control-and-capture.</summary>
    public bool Holds(Side side, string stop) => _fleets.OwnerOf(stop) == side;

    /// <summary>Is the link held by <paramref name="side"/>: both stops (TollNeedsBothStops, DEFAULT), or either stop. rule: m6-lane-tolls §T-2.</summary>
    public bool IsHeld(TollLink l, Side side) =>
        TollNeedsBothStops ? Holds(side, l.A) && Holds(side, l.B) : Holds(side, l.A) || Holds(side, l.B);

    /// <summary>The links <paramref name="side"/> holds now, link order (cut or not). rule: m6-lane-tolls §T-2.</summary>
    public IReadOnlyList<TollLink> HeldLinks(Side side) => Links.Where(l => IsHeld(l, side)).ToList();

    /// <summary>The links of <paramref name="side"/> cut by raids (as of the last slot 6.65), link order. rule: m6-lane-tolls §T-5.</summary>
    public IReadOnlyList<TollLink> CutLinks(Side side)
    {
        var cut = CutKeys(side);
        return Links.Where(l => cut.Contains(l.Key)).ToList();
    }

    /// <summary>The links that pay <paramref name="side"/> now: held and not cut, link order. Empty with LaneTolls off. rule: m6-lane-tolls §T-2.</summary>
    public IReadOnlyList<TollLink> PayingLinks(Side side)
    {
        if (!LaneTolls) return Array.Empty<TollLink>();
        var cut = CutKeys(side);
        return Links.Where(l => IsHeld(l, side) && !cut.Contains(l.Key)).ToList();
    }

    private HashSet<string> CutKeys(Side side) // membership only
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (S.Economy.Tolls is { } t)
            foreach (var r in t.Of(side).Raids.Values) if (r.Cut != null) foreach (var k in r.Cut) set.Add(k);
        return set;
    }

    /// <summary>
    /// The defended-stop test on the truth: <paramref name="side"/> holds <paramref name="stop"/> and has at least one completed defence facility there
    /// (any class of the defence data: Lien-150, Covenant I and II, Escrow I and II; a destroyed or sabotaged one is gone from the registry, one
    /// under construction does not count). rule: m6-lane-tolls §T-5 Defended stop; m3-planetary-defenses §Queries.
    /// </summary>
    public bool IsDefended(string stop, Side side) => Holds(side, stop) && _defenses.DefensesOf(stop).Any();

    /// <summary>The same test judged from a caller's picture of the stop: its completed facilities by class with counts (a side's fog picture, as
    /// <see cref="DefenseModule.AssaultForbiddenBy"/>). rule: m6-lane-tolls §T-5 Defended stop.</summary>
    public bool IsDefendedBy(IReadOnlyDictionary<string, int> completedFacilities)
    {
        foreach (var (cls, count) in completedFacilities) // any match answers; the order cannot change the answer
            if (count > 0 && _defenses.Data.IsDefense(cls)) return true;
        return false;
    }

    /// <summary>The same test from a caller's predicate over the defence class names (true = the caller counts a working one of that class at the stop).</summary>
    public bool IsDefendedBy(Func<string, bool> hasWorking) => _defenses.Data.Classes.Any(c => hasWorking(c.Name));

    /// <summary>An armed fleet of <paramref name="side"/> sitting at the system (placed, not on a trip; armed = a ship or flying squadron with attack above
    /// 0), the test fleets use to catch a lone leader (#440). rule: m6-lane-tolls §T-5 Raider; m3-fleets; m1-forced-stop-and-blockade §What "armed" means.</summary>
    public bool ArmedFleetAt(Side side, string stop) =>
        _fleets.FleetsAt(stop).Any(f => f.Side == side && f.Transit == null && CombatStrength.IsArmed(_fleets.Classes(f)));

    // ================================================================== timers (read API)

    /// <summary>The day counter of the (stop, victim side) timer; 0 when none runs. rule: m6-lane-tolls §T-5 Timer.</summary>
    public int RaidDays(string stop, Side victim) =>
        S.Economy.Tolls is { } t && t.Of(victim).Raids.TryGetValue(stop, out var r) ? r.Days : 0;

    /// <summary>Every running timer on <paramref name="victim"/>'s stops, by stop name (ordinal). rule: m6-lane-tolls §T-5.</summary>
    public IReadOnlyList<RaidTimerView> RaidTimers(Side victim)
    {
        if (S.Economy.Tolls is not { } t) return Array.Empty<RaidTimerView>();
        return t.Of(victim).Raids.Select(kv => new RaidTimerView(kv.Key, victim, kv.Value.Days, kv.Value.Cut != null,
            kv.Value.Cut == null ? Array.Empty<string>() : kv.Value.Cut.ToArray())).ToList();
    }

    /// <summary>The links of <paramref name="victim"/> a raider at <paramref name="stop"/> would cut once fully effective (<see cref="CutReach"/> less
    /// the links it does not hold), link order.</summary>
    public IReadOnlyList<TollLink> WouldCut(string stop, Side victim) => CutReach(stop).Where(l => IsHeld(l, victim)).ToList();

    /// <summary>
    /// How many of <paramref name="reach"/> links (the victim's links in reach) a raid with counter <paramref name="days"/> cuts. Ramp on:
    /// min(reach, RampLinksPerStep x the number of RampStepDays at most <paramref name="days"/>): with 4;7;10;12 and 2, that is 0 on days 1 to 3,
    /// 2 on 4 to 6, 4 on 7 to 9, 6 on 10 and 11, 8 from 12. Ramp off: the whole reach once days &gt;= RaidCutDelay, else 0. Integer arithmetic.
    /// rule: m6-lane-tolls §T-5 Ramp, Ramp off.
    /// </summary>
    public int CutCount(int days, int reach)
    {
        if (!RaidCutRamp) return days >= Params.RaidCutDelay ? reach : 0;
        int steps = Params.RampStepDays.Items.Count(d => d <= days);
        return (int)Math.Min(reach, (long)Params.RampLinksPerStep * steps);
    }

    /// <summary>
    /// Days from counter <paramref name="days"/> until the raid cuts more of <paramref name="reach"/> links (the alert's K), or null once no more
    /// will be cut (the whole reach is cut, or no ramp day is left). Ramp on: to the next listed RampStepDays day; ramp off: RaidCutDelay - days.
    /// rule: m6-lane-tolls §T-7 Alerts.
    /// </summary>
    public int? DaysToMoreCut(int days, int reach)
    {
        if (reach <= 0 || CutCount(days, reach) >= reach) return null;
        if (!RaidCutRamp) return Params.RaidCutDelay - days;
        foreach (int d in Params.RampStepDays.Items) if (d > days) return d - days; // the list is ascending (checked on load)
        return null;
    }

    /// <summary>The side's toll room (0 with LaneTolls off). rule: m6-lane-tolls §T-3.</summary>
    public int TollRoom(Side side) => _eco.TollRoom(side);

    /// <summary>The toll room of <paramref name="side"/> as <paramref name="viewer"/> may see it: null for the enemy's while EnemyTollsHidden is on. rule: m6-lane-tolls §T-7.</summary>
    public int? TollRoomSeenBy(Side viewer, Side side) => viewer != side && EnemyTollsHidden ? null : TollRoom(side);

    // ================================================================== the arithmetic (pure)

    /// <summary>
    /// tollRoom = min(TollCap, floor((plain x TollPerLink x 100 + joined x TollPerLink x (100 + bonus)) / 100)): hundredths, one round-down, then the cap.
    /// rule: m6-lane-tolls §T-3.
    /// </summary>
    public static int RoomFor(int plainLinks, int joinedLinks, int bonusPercent, TollParams p)
    {
        long sum = (long)plainLinks * p.TollPerLink * TollParams.Hundredths + (long)joinedLinks * p.TollPerLink * (TollParams.Hundredths + bonusPercent);
        return (int)Math.Min(p.TollCap, sum / TollParams.Hundredths);
    }

    /// <summary>
    /// The toll high-water mark H after today's toll room: when the load fits under base room plus today's tolls, H = today's tolls; otherwise
    /// H = max(H, today's tolls). Autoscrap tests load &gt; base room + H, so losing tolls never scraps. rule: m6-lane-tolls §T-6.
    /// </summary>
    public static int NextMark(int load, int baseRoom, int tollRoom, int mark) =>
        load <= baseRoom + tollRoom ? tollRoom : Math.Max(mark, tollRoom);

    /// <summary>The capital that earns the bonus: Charter while the Hand holds it; the world the Hearth rests on (none while it moves). rule: m6-lane-tolls §T-4.</summary>
    public string? CapitalOf(Side side)
    {
        if (side == Side.Hand)
            return Holds(Side.Hand, Control.ControlModule.CapitalSystem) ? Control.ControlModule.CapitalSystem : null;
        var hq = S.Scenario.Hq;
        return hq.Status == Fog.HqStatus.AtRest ? hq.System : null;
    }

    private int BonusPercent(Side side) => side == Side.Hand ? Params.CapitalBonusHandPercent : Params.CapitalBonusCollectivePercent;

    /// <summary>The capital bonus of <paramref name="side"/> in percent (+10 the Hand, +20 the Collective), for the screens. rule: m6-lane-tolls §T-3.</summary>
    public int BonusPercentOf(Side side) => BonusPercent(side);

    /// <summary>
    /// The paying links of <paramref name="side"/> on stretches joined to its capital (they earn the bonus), link order; empty with no capital.
    /// The same test <see cref="RoomOf"/> counts. rule: m6-lane-tolls §T-4.
    /// </summary>
    public IReadOnlyList<TollLink> JoinedLinks(Side side)
    {
        var paying = PayingLinks(side);
        var joined = JoinedOrders(side, paying);
        return paying.Where(l => joined.Contains(l.Order)).ToList();
    }

    /// <summary>
    /// Today's toll room of <paramref name="side"/> from the given paying links: the stretches (connected pieces of the paying network, junctions
    /// included), the ones joined to the capital (a stop of theirs is the capital or within CapitalJoinHops lanes of it, any lane), the bonus on
    /// their links, the round-down and the cap. rule: m6-lane-tolls §T-3, §T-4.
    /// </summary>
    public int RoomOf(Side side, IReadOnlyList<TollLink> paying)
    {
        if (paying.Count == 0) return 0;
        int joined = JoinedOrders(side, paying).Count;
        return RoomFor(paying.Count - joined, joined, BonusPercent(side), Params);
    }

    /// <summary>The orders of the <paramref name="paying"/> links on stretches that touch a stop near the capital (membership only). rule: m6-lane-tolls §T-4.</summary>
    private HashSet<int> JoinedOrders(Side side, IReadOnlyList<TollLink> paying)
    {
        var reached = new HashSet<int>(); // link orders, membership only
        if (paying.Count == 0) return reached;
        var near = JoinStops(side); // lookup only
        if (near.Count == 0) return reached;
        // the stretches that touch a stop near the capital: breadth first over the paying links from those stops
        var at = new Dictionary<string, List<TollLink>>(StringComparer.Ordinal); // lookup only
        foreach (var l in paying)
            foreach (var s in new[] { l.A, l.B })
            {
                if (!at.TryGetValue(s, out var list)) at[s] = list = new List<TollLink>();
                list.Add(l);
            }
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>(near.Where(at.ContainsKey).OrderBy(s => s, StringComparer.Ordinal));
        foreach (var s in queue) seen.Add(s);
        while (queue.Count > 0)
        {
            var s = queue.Dequeue();
            foreach (var l in at[s])
            {
                reached.Add(l.Order);
                string o = l.Other(s);
                if (seen.Add(o)) queue.Enqueue(o);
            }
        }
        return reached;
    }

    /// <summary>Is <paramref name="stop"/> the capital of <paramref name="side"/> or within CapitalJoinHops lanes of it (a stretch through it is joined)?
    /// For the screens. rule: m6-lane-tolls §T-4.</summary>
    public bool NearCapital(Side side, string stop) => JoinStops(side).Contains(stop);

    /// <summary>The capital and the systems within CapitalJoinHops lanes of it (any lane of the lanes file); empty with no capital. rule: m6-lane-tolls §T-4.</summary>
    private HashSet<string> JoinStops(Side side)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (CapitalOf(side) is not { } cap || !_galaxy.TryFindSystem(cap, out int ci)) return set;
        set.Add(cap);
        var frontier = new List<int> { ci };
        for (int d = 0; d < Params.CapitalJoinHops; d++)
        {
            var next = new List<int>();
            foreach (int i in frontier)
                foreach (var nb in _galaxy.NeighboursOf(i))
                    if (set.Add(_galaxy.Systems[nb.System].Name)) next.Add(nb.System);
            frontier = next;
        }
        return set;
    }

    // ================================================================== slot 6.65

    private static readonly Side[] SideOrder = { Side.Collective, Side.Hand }; // rule: m6-lane-tolls §Where it runs (6.65.a: Collective then Hand)
    private static Side Other(Side s) => s == Side.Hand ? Side.Collective : Side.Hand;

    // rule: m6-lane-tolls §Where it runs (slot 6.65, after the yards at 6.6 and before autoscrap at 6.7: this Step's control changes and fleet moves
    // are done; 6.7 reads the new H). No draws.
    private void DayEnd(StepContext ctx)
    {
        int t = ctx.Day + 1;
        var tolls = S.Economy.Tolls ??= new TollState();

        // armed fleets per stop and side, from the fleets in id order (lookup only)
        var armed = new Dictionary<string, int>(StringComparer.Ordinal); // bit 1 Hand, bit 2 Collective
        foreach (var f in S.Fleets.Values)
        {
            if (f.At == null || f.Transit != null || !_linksAt.ContainsKey(f.At)) continue;
            if (!CombatStrength.IsArmed(_fleets.Classes(f))) continue;
            armed[f.At] = (armed.TryGetValue(f.At, out var m) ? m : 0) | Bit(f.Side);
        }
        static int Bit(Side s) => s == Side.Hand ? 1 : 2;
        bool ArmedAt(string stop, Side s) => armed.TryGetValue(stop, out var m) && (m & Bit(s)) != 0;

        var held = new Dictionary<Side, bool[]>
        {
            [Side.Hand] = Links.Select(l => IsHeld(l, Side.Hand)).ToArray(),
            [Side.Collective] = Links.Select(l => IsHeld(l, Side.Collective)).ToArray(),
        };

        // 6.65.a timers and cuts per (stop, victim side): stops by name (ordinal), sides Collective then Hand. rule: m6-lane-tolls §T-5
        foreach (var stop in _stops)
            foreach (var side in SideOrder)
            {
                var ts = tolls.Of(side);
                ts.Raids.TryGetValue(stop, out var timer);
                bool candidate = _linksAt[stop].Any(i => held[side][i]);                    // a stop of a link the victim holds
                bool raider = ArmedAt(stop, Other(side));                                   // an armed enemy fleet sitting there
                bool guard = GuardStopsCut && ArmedAt(stop, side);                          // the victim's own armed fleet there
                bool counts = candidate && raider && !guard && !(DefendedStopsImmune && IsDefended(stop, side)); // a defended stop starts no timer
                if (!counts)
                {
                    if (timer == null) continue;
                    ts.Raids.Remove(stop);                                                  // a day with no raider resets the count (no memory)
                    if (timer.Cut != null)                                                  // the cut ends in this slot
                    {
                        var links = new ValueList<string>(timer.Cut.ToList());
                        ctx.Emit((i, _) => new TollsRestored(i, t, side, stop, links));
                    }
                    continue;
                }
                timer ??= new RaidTimer();
                timer.Days++;
                ts.Raids[stop] = timer;
                var raiderSide = Other(side);
                if (RaidCutRamp)
                {
                    // the ramp: the nearest CutCount(days) of the victim's links in reach are cut; refreshed daily while the raider stays.
                    // rule: m6-lane-tolls §T-5 Ramp
                    var order = CutOrder(stop).Where(l => held[side][l.Order]).ToList();
                    int n = CutCount(timer.Days, order.Count);
                    if (n == 0) continue;
                    var now = order.Take(n).ToList();
                    var before = new HashSet<string>(timer.Cut ?? new List<string>(), StringComparer.Ordinal); // membership only
                    timer.Cut = now.OrderBy(l => l.Order).Select(l => l.Key).ToList();                       // saved in link order
                    var added = now.Where(l => !before.Contains(l.Key)).Select(l => l.Key).ToList();          // nearest first
                    if (added.Count == 0) continue;
                    // each time the cut grows: the newly cut links only. rule: m6-lane-tolls §T-7 Alerts and events
                    var grown = new ValueList<string>(added);
                    ctx.Emit((i, _) => new TollsCut(i, t, side, stop, grown));
                    ctx.Emit((i, _) => new TollsCutByYou(i, t, raiderSide, stop, side, grown)); // DEFAULT: the raider's side is told (no skim)
                    continue;
                }
                // ramp off (the 2026-12-03 rule): nothing until RaidCutDelay, then the whole reach. rule: m6-lane-tolls §T-5 Ramp off
                if (timer.Days < Params.RaidCutDelay) continue;
                // raided: the victim's links within reach are cut (only links it holds); refreshed daily while the raider stays
                var cut = CutReach(stop).Where(l => held[side][l.Order]).Select(l => l.Key).ToList();
                bool starts = timer.Cut == null;
                timer.Cut = cut;
                if (starts)
                {
                    var links = new ValueList<string>(cut.ToList());
                    ctx.Emit((i, _) => new TollsCut(i, t, side, stop, links));
                    ctx.Emit((i, _) => new TollsCutByYou(i, t, raiderSide, stop, side, links)); // DEFAULT: the raider's side is told (no skim)
                }
            }

        // 6.65.b, c: paying links, stretches and the capital join, tollRoom, H. rule: m6-lane-tolls §T-2 to §T-4, §T-6
        foreach (var side in SideOrder)
        {
            var ts = tolls.Of(side);
            var cutKeys = new HashSet<string>(StringComparer.Ordinal); // membership only
            foreach (var r in ts.Raids.Values) if (r.Cut != null) foreach (var k in r.Cut) cutKeys.Add(k);
            var paying = Links.Where(l => held[side][l.Order] && !cutKeys.Contains(l.Key)).ToList(); // no skim: a cut gives the raider nothing
            ts.Room = RoomOf(side, paying);
            ts.Mark = NextMark(_eco.Load(side), _eco.BaseCapacity(side), ts.Room, ts.Mark);
        }
    }
}
