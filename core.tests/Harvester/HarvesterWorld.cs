using Praedra.Core.Characters;
using Praedra.Core.Clock;
using Praedra.Core.Harvester;
using Praedra.Core.Economy;
using Praedra.Core.Map;
using Praedra.Core.Setup;
using Praedra.Core.Tests.Economy;

namespace Praedra.Core.Tests.Harvester;

/// <summary>
/// A full <see cref="GameHost"/> on a small map for the harvester tests (m5-harvester §Tests). Sector SA has six systems on a line, A1 to A6
/// (lanes A1-A2 ... A5-A6); sector SB has B1, B2, B3 (lanes A1-B1, B1-B2, B2-B3). All populated, 9 energy and 3 raw. No owners unless set; every
/// support value is the data default until set. People per system: <see cref="People"/>. Incidents off, autoscrap out of reach, debug orders on. A stub generator unless a seed is given.
/// </summary>
internal sealed class HarvesterWorld
{
    public const string A1 = "A1", A2 = "A2", A3 = "A3", A4 = "A4", A5 = "A5", A6 = "A6", B1 = "B1", B2 = "B2", B3 = "B3";
    public const string HarvesterClass = "harvester", Mandate = "Mandate", Corvette = "Dodger";
    // character record ids (data/classic/characters.csv): four Collective minors and two majors
    public const int Nobody = 578, Ravilla = 641, Keel = 840, DayAfter = 841, Tura = 842, Furrow = 843;
    public const string Sa = "SA", Sb = "SB";

    private static readonly Lazy<GameData> _data = new(() =>
    {
        var planets = "name,sector,group,map_x,map_y\n" +
                      "A1,SA,heartland,0,0\nA2,SA,heartland,40,0\nA3,SA,heartland,80,0\nA4,SA,heartland,120,0\nA5,SA,heartland,160,0\nA6,SA,heartland,200,0\n" +
                      "B1,SB,heartland,0,40\nB2,SB,heartland,40,40\nB3,SB,heartland,80,40\n";
        var lanes = "from,to,kind,routes\nA1,A2,generated,\nA2,A3,generated,\nA3,A4,generated,\nA4,A5,generated,\nA5,A6,generated,\n" +
                    "A1,B1,generated,\nB1,B2,generated,\nB2,B3,generated,\n";
        var g = GalaxyLoader.Load(planets, lanes, TestData.Tiers);
        var slots = "name,sector,group,energy,raw,populated\n" + string.Join("\n", g.Systems.Select(s => $"{s.Name},{s.Sector},{s.Group},9,3,1"));
        return GameData.Default with { Galaxy = g, Slots = SlotValues.Parse(slots, g), Population = SystemPopulation.Parse(People) };
    });

    /// <summary>
    /// People per system for the harvest yield (m5-harvester §2 effect 8): one system per yield band; A6 has no row. A3 holds 2 billion, so a strike
    /// there pays the full yield.
    /// </summary>
    public const string People = "system,people,source\nA1,999999,test\nA2,1000000,test\nA3,2000000000,test\nA4,99999999,test\nA5,100000000,test\n" +
                                 "B1,9000000000,test\nB2,450000000000,test\nB3,12000000,test\n";

    public static GameData Data => _data.Value;

    public StubRng? Stub { get; }
    public GameHost Host { get; private set; }
    public Game Game => Host.Game;
    public Praedra.Core.Harvester.HarvesterModule Ds => Host.Harvester;
    private readonly GameSettings _settings;

    public HarvesterWorld(HarvesterParams? ds = null, CharacterParams? ch = null, ulong? seed = null, GameSettings? settings = null, Praedra.Core.Control.ControlRule? rule = null)
    {
        // B5b 2026-10-18: RefuseOverdrawOrders off for the same reason autoscrap is out of reach: the small map has no mines (capacity 0).
        _settings = (settings ?? new GameSettings { IncidentsEnabled = false, DebugOrdersEnabled = true, Economy = new EconomyParams { ScrapPeriod = 1_000_000 }, RefuseOverdrawOrders = false })
            with { Harvester = ds, Characters = ch, InfluenceZones = false }; // the sector rules (m6-influence-zones §Areas has its own tests)
        if (rule is { } r) _settings = _settings with { ControlRule = r }; // B5a tests set Derived explicitly (DEFAULT AssaultOnly, 2026-10-18)
        if (seed is ulong s) Host = GameHost.New(s, _settings, Data);
        else { Stub = new StubRng(); Host = GameHost.New(Stub, _settings, Data); }
    }

    /// <summary>Owner and Collective support of a system.</summary>
    public void Hold(string system, Side? side, int collectiveSupport = 50)
    {
        Host.Fleets.SetOwner(system, side);
        Host.Economy.SetCollectiveSupport(system, collectiveSupport);
    }

    public int Fleet(Side side, string system, params string[] classes) =>
        Host.Fleets.AddFleet(side, $"F{Game.State.Fleets.Count + 1}", classes, system);

    public int Harvester(Side side, string system, params string[] extra) =>
        Fleet(side, system, new[] { HarvesterClass }.Concat(extra).ToArray());

    /// <summary>A roster character at base values (no game draw), placed at a system.</summary>
    public CharacterRecord Person(int id, string system)
    {
        var c = Host.Characters.Create(Host.Characters.Data.Get(id), new StubRng());
        Host.Characters.Place(id, system);
        return c;
    }

    public CharacterRecord C(int id) => Host.Characters.Get(id)!;

    public string? Reason(long seq) => Game.Events.OfType<OrderRejected>().FirstOrDefault(e => e.Sequence == seq)?.Reason;

    /// <summary>Submit a Destroy System order, Step once, return its rejection reason (null = accepted).</summary>
    public string? Destroy(Side side, int fleet)
    {
        long seq = Ds.SubmitDestroySystem(side, fleet);
        Game.Step();
        return Reason(seq);
    }

    public void Run(int steps) { for (int i = 0; i < steps; i++) Game.Step(); }
    public List<T> Events<T>() where T : GameEvent => Game.Events.OfType<T>().ToList();
    public int Collective(string system) => Host.Economy.SupportOf(system, Side.Collective);
    public bool Exists(int objectId) => Host.Economy.Find(objectId) != null;
    public bool FleetExists(int fleetId) => Game.State.Fleets.ContainsKey(fleetId);
    public int ShipOf(int fleetId) => Game.State.Fleets[fleetId].Ships[0];

    /// <summary>Save, load and attach again (same settings and data).</summary>
    public void Reload() => Host = GameHost.Load(Host.Save(), _settings, Data);
}
