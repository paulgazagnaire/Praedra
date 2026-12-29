using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.Battle;
using Praedra.Core.Data;
using Praedra.Core.TacticalBattle;

namespace Praedra.Core.SpaceBattle;

/// <summary>What one class can do in flight, in the battle's own units (micrometres and ticks). rule: m7-space-battle §3</summary>
public sealed record SpaceClass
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
    /// <summary>The box of the hull as it is drawn: what lies near a ship stays clear of this, turned as it lies, and what strikes it strikes this. How far guns reach is still counted from its true hull line, <see cref="LengthMm"/>. rule: m7-space-battle §6.1 (orders 216, 217)</summary>
    public int BoxLengthMm { get; init; }
    public int BoxWidthMm { get; init; }
    /// <summary>The room to a rock where the computer lays out a start: that of the true hull, so that no start has moved. rule: m7-space-battle §20.3</summary>
    public int StartRoomMm { get; init; }
    public required int SightMm { get; init; }
    /// <summary>The ship's middle stays this far from every rock. rule: m7-space-battle §6.2</summary>
    public required int RockRoomMm { get; init; }
    /// <summary>Under way it passes over every stone that is shorter than this. 0 for a small ship and for a squadron. rule: m7-space-battle §6.2</summary>
    public int OverStoneMm { get; init; }
    /// <summary>It fights with its flank, not with its bow. rule: m7-space-battle §10.1</summary>
    public required bool SideOn { get; init; }
    /// <summary>The longest range at which the guns of its strong side that reach that far still do most of its damage. rule: m7-space-battle §10.2</summary>
    public required int GoodRangeMm { get; init; }
    /// <summary>The reach of its longest gun.</summary>
    public required int LongReachMm { get; init; }
    /// <summary>So far its close-in guns reach; 0 = a ship without any, and every squadron.</summary>
    public int CiwsReachMm { get; init; }
    public required long HullMilli { get; init; }
    /// <summary>Its hull is one of this battle's own (column `hull` of <c>space-ships.csv</c>), not the one of the ship data. rule: m7-space-battle §3</summary>
    public bool OwnHull { get; init; }
    public required long ShieldMilli { get; init; }
    /// <summary>What the shield gains in a second, and the damage that bounces off it. Today. rule: m7-space-battle §12.6, §12.7</summary>
    public required long RegenMilli { get; init; }
    public required long DeflectionMilli { get; init; }
    public required SizeClass Size { get; init; }
    /// <summary>CIWS does nothing to its hull; its engines are bare from behind. rule: m7-space-battle §12.10</summary>
    public required bool Armoured { get; init; }
    /// <summary>So many of 100 heavy and pulse shells glance off its bare hull, but for those from behind: the Edict's plates. rule: m7-space-battle §12.11</summary>
    public int GlancePercent { get; init; }
    public required int Cost { get; init; }
    /// <summary>What it is worth in a battle, in points of cost, as it was measured: <c>data/design/space-worth.csv</c>. rule: m7-space-battle §31.3</summary>
    public required int Worth { get; init; }
    public required ImmutableArray<SpaceTurret> Turrets { get; init; }
    /// <summary>In the order they fire. rule: m7-space-battle §11.2, §Tick order</summary>
    public required ImmutableArray<SpaceBattery> Batteries { get; init; }
    /// <summary>The number of the ship data that decides who turns inside whom. Today. rule: m7-space-battle §14.8</summary>
    public required int Maneuver { get; init; }
    /// <summary>What only a squadron has; null for a ship. rule: m7-space-battle §14.1</summary>
    public FighterKind? Fighter { get; init; }
    /// <summary>So many squadrons and regiments it has room for. Today. rule: m7-space-battle §14.3, §20.3</summary>
    public int Hangar { get; init; }
    public int Troops { get; init; }
    /// <summary>It can keep the other side in the battle. rule: m7-space-battle §21</summary>
    public bool HasField { get; init; }
    /// <summary>Its hold beam is strong enough to hold a ship. rule: m7-space-battle §22</summary>
    public bool HasBeam { get; init; }
    /// <summary>Middle to middle: how near it goes to its target, and from where it backs away, when the manner of its attack asks for something else than a share of good range; 0 = it does not. rule: m7-space-battle §22.6, §23</summary>
    internal int PressToMm { get; init; }
    internal int BackOffMm { get; init; }
    /// <summary>The same two, a hundred times as big, as the helm compares them. rule: m7-space-battle §10.3</summary>
    internal long PressTo100(SpaceParams p) => PressToMm > 0 ? PressToMm * 100L : (long)GoodRangeMm * p.PressToPercent;
    internal long BackOff100(SpaceParams p) => BackOffMm > 0 ? BackOffMm * 100L : (long)GoodRangeMm * p.BackOffPercent;
    /// <summary>A small ship: none of its guns hurts a shield. rule: m7-space-battle §10.7</summary>
    public bool Small => Batteries.All(b => b.Gun == GunKind.Ciws);
}

/// <summary>The classes that have flight data, by name. rule: m7-space-battle §3, §Numbers</summary>
public sealed class SpaceData
{
    public const string ShipsFile = "space-ships.csv", WorthFile = "space-worth.csv";
    public const string FightersFile = "space-fighters.csv";

    private static readonly Lazy<SpaceData> _default = new(() => Load(Path.Combine(Setup.GameData.FindRepoRoot(), "data")));
    /// <summary>The repository's data with the numbers of the data file, loaded once.</summary>
    public static SpaceData Default => _default.Value;

    private readonly SortedDictionary<string, SpaceClass> _byName;

    public SpaceParams Params { get; }

    private readonly ImmutableArray<SpaceWeapon> _weapons;

    private SpaceData(SortedDictionary<string, SpaceClass> byName, ImmutableArray<SpaceWeapon> weapons, SpaceParams p) { _byName = byName; _weapons = weapons; Params = p; }

    /// <summary>The computer admiral's numbers, by grade. rule: m7-space-battle §30.7</summary>
    public ImmutableArray<AdmiralDials> Admirals { get; private init; } = ImmutableArray<AdmiralDials>.Empty;
    /// <summary>The numbers of a whole battle on the sand table. rule: m7-space-battle §34.3</summary>
    public TableDials Table { get; private init; } = new();

    /// <summary>One number for the rules of a battle between ships of these classes: all the values of <see cref="Params"/>, and the hulls that this battle has of its own. rule: m7-space-battle §16.12</summary>
    internal ulong Mark(IEnumerable<string> classes)
    {
        var own = classes.Distinct().Select(n => this[n]).Where(c => c.OwnHull).OrderBy(c => c.Name, StringComparer.Ordinal).ToList();
        if (own.Count == 0) return Params.Mark; // as before there were any
        var m = new StateMark(); m.Add(unchecked((long)Params.Mark));
        foreach (var c in own) { foreach (char q in c.Name) m.Add(q); m.Add(c.HullMilli); }
        return m.Value;
    }

    public SpaceWeapon Weapon(GunKind gun) => _weapons[(int)gun];

    /// <summary>All of them, by name.</summary>
    public IEnumerable<SpaceClass> Classes => _byName.Values;
    public SpaceClass this[string name] => _byName.TryGetValue(name, out var c) ? c : throw new ArgumentException($"{ShipsFile}: no class '{name}'.");
    public bool Has(string name) => _byName.ContainsKey(name);
    /// <summary>The same numbers with one class changed, for a trial or a test.</summary>
    internal SpaceData With(string name, Func<SpaceClass, SpaceClass> change)
        => new(new SortedDictionary<string, SpaceClass>(_byName, StringComparer.Ordinal) { [name] = change(this[name]) }, _weapons, Params) { Admirals = Admirals, Table = Table };
    public IEnumerable<string> Names => _byName.Keys;

    public static SpaceData Load(string dataDir) => Load(dataDir, SpaceParams.Load(Path.Combine(dataDir, "design")));

    public static SpaceData Load(string dataDir, SpaceParams p)
    {
        string design = Path.Combine(dataDir, "design");
        var stats = CsvTable.Load(Path.Combine(design, NewBattleData.StatsFile));
        var caps = CsvTable.Load(Path.Combine(dataDir, "classic", "capital-ships.csv"));
        var ships = CsvTable.Load(Path.Combine(design, ShipsFile));
        stats.Require("name", "side", "cost", "hull", "shield_pool", "shield_regen_per_s", "shield_deflection", "size_class", "sublight", "maneuver", "fighter_squadrons", "troop_capacity", "gravity_well", "Hold beam");
        caps.Require("name", "detection");
        ships.Require("name", "burn_ticks", "quarter_turn_ticks", "length_m", "width_m", "armoured", "glance_percent", "hull", "source");
        var guns = CsvTable.Load(Path.Combine(design, NewBattleData.WeaponsFile));
        guns.Require("name", "arc", "weapon", "guns", "shot_damage", "reload_s", "dps_battery", "range_dat");
        var turrets = CsvTable.Load(Path.Combine(design, SpaceGuns.TurretsFile));
        turrets.Require("name", "kind", "id", "along_m", "across_m", "on", "gun", "arc", "turns", "mounts", "source");
        var worth = CsvTable.Load(Path.Combine(design, WorthFile));
        worth.Require("name", "worth", "tag", "source");
        var worthRow = Rows(worth);
        int Worth(string name) => worthRow.TryGetValue(name, out int w) && worth.GetInt(w, "worth") is int points and > 0 ? points : throw new DataLoadException($"{WorthFile}: no worth for '{name}'.");
        var statRow = Rows(stats);
        var capRow = Rows(caps);
        var byName = new SortedDictionary<string, SpaceClass>(StringComparer.Ordinal);
        for (int r = 0; r < ships.RowCount; r++)
        {
            string name = ships.Get(r, "name").Trim();
            if (!statRow.TryGetValue(name, out int s) || !capRow.TryGetValue(name, out int c)) throw new DataLoadException($"{ships.Where(r)}: '{name}' is not a ship class.");
            int burn = ships.GetInt(r, "burn_ticks"), quarter = ships.GetInt(r, "quarter_turn_ticks"), length = ships.GetInt(r, "length_m");
            if (burn < 1 || quarter < 10 || length < 1) throw new DataLoadException($"{ships.Where(r)}: numbers must be above 0.");
            // rule: m7-space-battle §3: metres a second = micrometres a tick / 100,000, and the share of it that Paul gave them
            long top = (p.SpeedBaseMps + (long)p.SpeedPerPointMps * stats.GetInt(s, "sublight")) * 1_000 * p.ShipSpeedPercent;
            quarter = quarter * 100 / p.ShipTurnPercent;
            int ramp = Math.Max(1, quarter * p.SwingRampPercent / 100);
            int rate = SpaceMath.QuarterTurn / (quarter - ramp);
            var (sideOn, good, longest) = Strength(guns, name, p);
            var (mounts, batteries) = SpaceGuns.Of(name, turrets, guns, p);
            bool own = ships.Get(r, "hull").Trim() != ""; // rule: m7-space-battle §3: a hull of its own in this battle
            byName.Add(name, new SpaceClass
            {
                SideOn = sideOn, GoodRangeMm = good, LongReachMm = longest, CiwsReachMm = batteries.Where(b => b.Gun == GunKind.Ciws).Select(b => b.ReachMm).DefaultIfEmpty(0).Max(),
                Name = name, Side = stats.Get(s, "side").Trim() == "Collective" ? 1 : 0,
                TopSpeed = top, Push = top / burn, BurnTicks = burn, QuarterTicks = quarter, SwingRate = rate, SwingGain = rate / ramp,
                LengthMm = length * 1000, WidthMm = ships.GetInt(r, "width_m") * 1000, SightMm = (p.SightBaseM + p.SightPerPointM * caps.GetInt(c, "detection")) * 1000,
                BoxLengthMm = length * 10 * p.BoxPercent, BoxWidthMm = ships.GetInt(r, "width_m") * 10 * p.BoxPercent, StartRoomMm = length * 500 + p.RockMarginM * 1000,
                RockRoomMm = length * 5 * p.BoxPercent + p.RockMarginM * 1000, OverStoneMm = batteries.All(b => b.Gun == GunKind.Ciws) ? 0 : length * 10 * p.OverStonePercent,
                HullMilli = own ? Milli.Parse(ships.Get(r, "hull"), ships.Where(r)) : Milli.Parse(stats.Get(s, "hull"), stats.Where(s)), OwnHull = own, ShieldMilli = Milli.Parse(stats.Get(s, "shield_pool"), stats.Where(s)),
                RegenMilli = Milli.Parse(stats.Get(s, "shield_regen_per_s"), stats.Where(s)), DeflectionMilli = Milli.Parse(stats.Get(s, "shield_deflection"), stats.Where(s)),
                Armoured = ships.Get(r, "armoured").Trim() switch { "on" => true, "off" => false, _ => throw new DataLoadException($"{ships.Where(r)}: 'armoured' must be on or off.") },
                GlancePercent = ships.GetInt(r, "glance_percent") is >= 0 and < 100 and var glance ? glance : throw new DataLoadException($"{ships.Where(r)}: 'glance_percent' must be 0 to 99."),
                Size = Enum.Parse<SizeClass>(stats.Get(s, "size_class").Trim(), true), Cost = stats.GetInt(s, "cost"), Worth = Worth(name), Turrets = mounts, Batteries = batteries,
                Maneuver = stats.GetInt(s, "maneuver"), Hangar = stats.GetInt(s, "fighter_squadrons"), Troops = stats.GetInt(s, "troop_capacity"), HasField = stats.GetInt(s, "gravity_well") > 0, HasBeam = stats.GetInt(s, "Hold beam") >= p.BeamMinPower,
            });
        }
        Fighters(CsvTable.Load(Path.Combine(design, FightersFile)), stats, statRow, guns, p, byName, Worth);
        return new SpaceData(byName, SpaceGuns.Weapons(CsvTable.Load(Path.Combine(design, NewBattleData.TablesFile)), p), p) { Admirals = AdmiralDials.Load(design), Table = TableDials.Load(design) };
    }

    /// <summary>
    /// The squadrons: speed, turning and sight as in Ship specs, the rest from the ship data. They turn at once and fly no slower than a share of their top
    /// speed, so the push is what takes them from there to the top. rule: m7-space-battle §14.1, §14.2
    /// </summary>
    private static void Fighters(CsvTable t, CsvTable stats, Dictionary<string, int> statRow, CsvTable guns, SpaceParams p, SortedDictionary<string, SpaceClass> byName, Func<string, int> worth)
    {
        t.Require("name", "top_speed_mps", "quarter_turn_ticks", "sight_m", "length_m", "source");
        for (int r = 0; r < t.RowCount; r++)
        {
            string name = t.Get(r, "name").Trim();
            if (!statRow.TryGetValue(name, out int s) || stats.Get(s, "size_class").Trim() != "fighter") throw new DataLoadException($"{t.Where(r)}: '{name}' is not a squadron.");
            int quarter = t.GetInt(r, "quarter_turn_ticks"), length = t.GetInt(r, "length_m") * 1000;
            long top = t.GetInt(r, "top_speed_mps") * 100_000L;
            if (quarter < 1 || length < 1 || top < 1) throw new DataLoadException($"{t.Where(r)}: numbers must be above 0.");
            var (batteries, torpedoes, tube) = SpaceGuns.OfFighter(name, guns, p);
            int reach = batteries.Select(b => b.ReachMm).DefaultIfEmpty(0).Max(), rate = SpaceMath.QuarterTurn / quarter;
            byName.Add(name, new SpaceClass
            {
                Name = name, Side = stats.Get(s, "side").Trim() == "Collective" ? 1 : 0, Size = SizeClass.Fighter, Cost = stats.GetInt(s, "cost"), Worth = worth(name), Armoured = false,
                TopSpeed = top, Push = top * (100 - p.FighterLeastPercent) / 100 / p.FighterBurnTicks, BurnTicks = p.FighterBurnTicks, QuarterTicks = quarter, SwingRate = rate, SwingGain = rate,
                LengthMm = length, WidthMm = length, BoxLengthMm = length, BoxWidthMm = length, StartRoomMm = p.FighterRoomM * 1000, SightMm = t.GetInt(r, "sight_m") * 1000, RockRoomMm = p.FighterRoomM * 1000, SideOn = false, GoodRangeMm = reach, LongReachMm = reach,
                HullMilli = Milli.Parse(stats.Get(s, "hull"), stats.Where(s)), ShieldMilli = Milli.Parse(stats.Get(s, "shield_pool"), stats.Where(s)),
                RegenMilli = Milli.Parse(stats.Get(s, "shield_regen_per_s"), stats.Where(s)), DeflectionMilli = Milli.Parse(stats.Get(s, "shield_deflection"), stats.Where(s)),
                Turrets = ImmutableArray.Create(new SpaceTurret("nose", length / 2, 0, "hull")), Batteries = batteries,
                Maneuver = stats.GetInt(s, "maneuver"), Fighter = new FighterKind(torpedoes, tube),
            });
        }
    }

    /// <summary>
    /// Bow or side: where the heavy and pulse guns do more damage a second; a ship with neither uses its CIWS. Good range: the longest at which the guns
    /// of that side that reach so far do <see cref="SpaceParams.RangeSharePercent"/> of its damage. rule: m7-space-battle §10.1, §10.2
    /// </summary>
    private static (bool SideOn, int GoodMm, int LongMm) Strength(CsvTable guns, string name, SpaceParams p)
    {
        var bow = new List<(int Reach, long Damage, bool Light)>();
        var side = new List<(int Reach, long Damage, bool Light)>();
        for (int r = 0; r < guns.RowCount; r++)
        {
            if (guns.Get(r, "name").Trim() != name) continue;
            string arc = guns.Get(r, "arc").Trim();
            if (SpaceGuns.Gun(guns.Get(r, "weapon").Trim()) is not GunKind gun) continue;
            bool light = gun == GunKind.Ciws;
            int reach = SpaceGuns.ReachMm(gun, guns.GetInt(r, "range_dat"), p);
            var g = (reach, (long)Milli.Parse(guns.Get(r, "dps_battery"), guns.Where(r)), light);
            if (arc == "fore") bow.Add(g); else if (arc == "port") side.Add(g);
        }
        if (bow.Concat(side).Any(g => !g.Item3)) { bow.RemoveAll(g => g.Light); side.RemoveAll(g => g.Light); }
        long Sum(List<(int Reach, long Damage, bool Light)> l) => l.Sum(g => g.Damage);
        bool sideOn = Sum(side) > Sum(bow);
        var strong = sideOn ? side : bow;
        int good = 0;
        foreach (int reach in strong.Select(g => g.Reach).Distinct().OrderDescending())
            if (good == 0 && strong.Where(g => g.Reach >= reach).Sum(g => g.Damage) * 100 >= Sum(strong) * p.RangeSharePercent) good = reach;
        return (sideOn, good, bow.Concat(side).Select(g => g.Reach).DefaultIfEmpty(0).Max());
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
public sealed record SpaceShape(int Id, string Size, ImmutableArray<Circle> Circles)
{
    /// <summary>The same rock as a player sees it from above, from 100 m below the ships to 100 m above them, in circles laid closer to it: <see cref="Circles"/> are its cut at the height of the ships, and below that a rock may be some hundred metres wider.
    /// Only for whoever wants to lie right beside it. Empty: nobody has measured it. rule: m7-space-battle §6.1 (order 216)</summary>
    public ImmutableArray<Circle> Rim { get; init; } = ImmutableArray<Circle>.Empty;

    /// <summary>How the screen draws this rock, as it stands in the data; no rule reads it. rule: m7-space-battle §16.3</summary>
    public string? Look { get; init; }

    /// <summary>From end to end, the way it is longest. rule: m7-space-battle §6.2</summary>
    public long LengthMm => Circles.Max(a => Circles.Max(b => SpaceMath.Length(a.X - b.X, a.Y - b.Y) + a.R + b.R));

    /// <summary>The point it grows and moves round in a wide field: where it is drawn, else the middle of the box round its circles. Millimetres. rule: m7-space-battle §20.2</summary>
    public (long X, long Y) Middle => Look != null && System.Text.Json.Nodes.JsonNode.Parse(Look)?["at"] is System.Text.Json.Nodes.JsonArray { Count: >= 2 } at
        ? (SpaceGround.Whole(at[0]) * 1000, SpaceGround.Whole(at[1]) * 1000)
        : ((Circles.Min(c => c.X - c.R) + Circles.Max(c => c.X + c.R)) / 2, (Circles.Min(c => c.Y - c.R) + Circles.Max(c => c.Y + c.R)) / 2);

    /// <summary>Where its <see cref="Middle"/> stands in a wide field, when the place says so; null: 22/15 further out like everything else. Millimetres. rule: m7-space-battle §20.2</summary>
    public (long X, long Y)? InWide { get; init; }
}

/// <summary>Where a ship starts: millimetres, heading in millionths of a degree; at full speed along its nose when asked for (tests and film).</summary>
public sealed record SpaceStart(string Class, long X, long Y, int Heading, bool FullSpeed = false)
{
    /// <summary>The friend it escorts from the start, -1 for none. rule: m7-space-battle §8 (Escort), §2.3</summary>
    public int Escorts { get; init; } = -1;
    /// <summary>Its place there, see <see cref="SpaceOrder.Bearing"/>.</summary>
    public int Bearing { get; init; }
    /// <summary>It starts hurt: so much hull is left, in thousandths of a point, -1 for all of it; and so many hits each <see cref="SpaceSystem"/> has, empty for none. rule: m7-space-battle §20.4</summary>
    public long HullMilli { get; init; } = -1;
    public ImmutableArray<int> Hits { get; init; } = ImmutableArray<int>.Empty;
    /// <summary>The classes of the squadrons aboard. rule: m7-space-battle §20.3</summary>
    public ImmutableArray<string> Squadrons { get; init; } = ImmutableArray<string>.Empty;
    /// <summary>It is not there at the start: it comes when there is room for it, the first of them first, and its place means nothing. rule: m7-space-battle §32.1</summary>
    public bool Waits { get; init; }
}

/// <summary>
/// A squadron at the start: aboard its carrier (the ship's number), or, with carrier -1, outside at this place: it came out of the Deep by itself. rule: m7-space-battle §14.1, §14.10
/// </summary>
public sealed record SquadronStart(string Class, int Carrier, long X = 0, long Y = 0, int Heading = 0);

/// <summary>A field and who stands where. rule: m7-space-battle §2</summary>
public sealed partial record SpaceScene(string Name, long RadiusMm, ImmutableArray<SpaceShape> Rocks, ImmutableArray<SpaceShape> Gas, ImmutableArray<SpaceStart> Ships)
{
    public const string File = "space-scenes.csv";
    private const int StartShiftM = 300, StartTurnDegrees = 10; // rule: m7-space-battle §2.3 (Admiral, 65-first-fight-without-fighters B2, B3)
    private const int StartDraws = 1000;          // so often it draws for one number; a scene with no room for its ships is an error, not an endless search. rule: m7-space-battle §2.3

    /// <summary>
    /// The same fight from start n: 0 is the one in the data, any other number has every ship up to 300 m to each side and 10 degrees off its place in <see cref="About"/>, always the same for the same number.
    /// Where two ships would stand too near to each other or a ship in a rock, it draws again. rule: m7-space-battle §2.3
    /// </summary>
    public SpaceScene Start(ulong n, SpaceData data)
    {
        if (Ground != null)
        {
            // a chase stays a chase, and the same ships in the same order have the same task. rule: m7-pursuit §C3, m7-space-battle §31
            var again = Of(Ground, Starts(FirstSide), Starts(1 - FirstSide), Attacker, n, data, Contact) with { HotSide = HotSide, Task = Task, Undrawn = Undrawn, ChargeOneIn = ChargeOneIn, EasyGapS = EasyGapS, LampsOn = LampsOn };
            SpaceFleet Starts(int side) => Fleet(side, data) with { Ships = Of(side, false, data) };
            foreach (int side in new[] { FirstSide, 1 - FirstSide }) if (Of(side, true, data) is { IsEmpty: false } later) again = again.WithReserve(side, later, data); // rule: m7-space-battle §32.1
            return again;
        }
        if (n == 0) return this;
        var rng = new GameRng(n);
        for (int draw = 0; draw < StartDraws; draw++)
        {
            var moved = this with
            {
                Number = n,
                Ships = (About.IsDefaultOrEmpty ? Ships : About).Select(s => s with
                {
                    X = s.X + rng.NextInt(-StartShiftM, StartShiftM) * 1000L, Y = s.Y + rng.NextInt(-StartShiftM, StartShiftM) * 1000L,
                    Heading = SpaceMath.Wrap(s.Heading + rng.NextInt(-StartTurnDegrees, StartTurnDegrees) * (long)SpaceMath.Degree),
                }).ToImmutableArray(),
            };
            if (SpaceBattle.NoStart(moved, data) == null) return moved; // else draw again
        }
        throw new InvalidOperationException($"Scene {Name}: no other start with number {n} in {StartDraws} draws.");
    }

    /// <summary>The scene without the ships of a class, whatever the start; whoever escorted one of them escorts nobody, and their squadrons are not there either.</summary>
    public SpaceScene Without(string cls)
    {
        var stay = Enumerable.Range(0, Ships.Length).Where(i => Ships[i].Class != cls).ToList();
        ImmutableArray<SpaceStart> Of(ImmutableArray<SpaceStart> all) => all.IsDefaultOrEmpty ? all : stay.Select(i => all[i] with { Escorts = stay.IndexOf(all[i].Escorts) }).ToImmutableArray();
        return this with
        {
            Ships = Of(Ships), About = Of(About),
            Task = Task is { } task && (task.Ships.IsEmpty || task.Ships.Any(stay.Contains)) ? task with { Ships = task.Ships.Where(stay.Contains).Select(i => stay.IndexOf(i)).ToImmutableArray() } : null,
            Squadrons = Squadrons.Where(q => q.Carrier < 0 || stay.Contains(q.Carrier)).Select(q => q with { Carrier = q.Carrier < 0 ? -1 : stay.IndexOf(q.Carrier) }).ToImmutableArray(),
        };
    }

    /// <summary>Every squadron in the order of its number in the battle, the first one right behind the last ship: those a scene names one by one and those a fleet has aboard, by carrier. rule: m7-space-battle §14.1, §20.3</summary>
    public IEnumerable<SquadronStart> AllSquadrons => Squadrons.Concat(Ships.SelectMany((s, i) => s.Squadrons.Select(q => new SquadronStart(q, i)))).OrderBy(q => q.Carrier < 0 ? int.MaxValue : q.Carrier);

    /// <summary>Which start of the scene this is, see <see cref="Start"/>.</summary>
    public ulong Number { get; init; }

    /// <summary>
    /// The places that the other starts are drawn round, when these are not the ones it is fought from first: that one start is picked, and must not take the others along. Empty = the ships' own
    /// places. rule: m7-space-battle §2.3
    /// </summary>
    public ImmutableArray<SpaceStart> About { get; init; }

    /// <summary>So many ticks the script leaves the small ships of the enemy without an order at the start, so that a player sees the big one first. Only a scene of its own has it. rule: m7-space-battle §2.3, §18.7</summary>
    public int SmallWaitTicks { get; init; }

    private readonly ImmutableArray<SquadronStart> _squadrons = ImmutableArray<SquadronStart>.Empty;

    /// <summary>In the order of their numbers: by carrier, those without one last. rule: m7-space-battle §14.1</summary>
    public ImmutableArray<SquadronStart> Squadrons
    {
        get => _squadrons;
        init => _squadrons = value.OrderBy(q => q.Carrier < 0 ? int.MaxValue : q.Carrier).ToImmutableArray(); // a stable sort
    }

    private readonly ImmutableArray<SpaceShape> _rocks = Rocks;

    public ImmutableArray<SpaceShape> Rocks { get => _rocks; init { _rocks = value; RockCircles = Circles(value); RockLengths = Lengths(value); _inTheWay = new(); RockSeen = Seen(value); } }

    /// <summary>All rock circles in order of rock and row.</summary>
    public ImmutableArray<Circle> RockCircles { get; private init; } = Circles(Rocks);

    /// <summary>The same rocks as a player sees them from above, their rims with them. rule: m7-space-battle §6.1 (order 216)</summary>
    public ImmutableArray<Circle> RockSeen { get; private init; } = Seen(Rocks);
    private static ImmutableArray<Circle> Seen(ImmutableArray<SpaceShape> rocks) => rocks.SelectMany(r => r.Circles.Concat(r.Rim)).ToImmutableArray();

    /// <summary>By circle: how long the rock is that it belongs to.</summary>
    internal ImmutableArray<long> RockLengths { get; private init; } = Lengths(Rocks);

    private static ImmutableArray<long> Lengths(ImmutableArray<SpaceShape> rocks) => rocks.SelectMany(r => Enumerable.Repeat(r.LengthMm, r.Circles.Length)).ToImmutableArray();

    private static ImmutableArray<Circle> Circles(ImmutableArray<SpaceShape> rocks) => rocks.SelectMany(r => r.Circles).ToImmutableArray();

    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, ImmutableArray<Circle>> _inTheWay = new(); // worked out once for each length: asked at every step of every flight

    /// <summary>
    /// The rocks a ship of this class flies round: all of them, but for the stones that are so much shorter than itself that it passes over them. Where it comes to rest, and for shells and eyes, all
    /// of <see cref="RockCircles"/> count. rule: m7-space-battle §6.2
    /// </summary>
    public ImmutableArray<Circle> InTheWay(SpaceClass c) => c.OverStoneMm == 0 ? RockCircles : _inTheWay.GetOrAdd(c.OverStoneMm, over => Circles(Rocks.Where(r => r.LengthMm >= over).ToImmutableArray()));

    /// <summary>This point of a ship that passes over stones up to a length lies over the stone. rule: m7-space-battle §6.2</summary>
    internal static bool Above(long x, long y, int over, in Circle c, long length) => length < over && SpaceMath.Length(x - c.X, y - c.Y) < c.R;

    /// <summary>
    /// A shell or a look gets through from a point of one ship to a point of another: no rock stands between them. A stone that one of the two is above right now does not count; <paramref name="overA"/> and
    /// <paramref name="overB"/> are the <see cref="SpaceClass.OverStoneMm"/> of the two. rule: m7-space-battle §6.2, §12.1, §13.5
    /// </summary>
    public bool Open(long ax, long ay, int overA, long bx, long by, int overB)
    {
        long dx = bx - ax, dy = by - ay, len = -1, left = Math.Min(ax, bx), right = Math.Max(ax, bx), low = Math.Min(ay, by), high = Math.Max(ay, by);
        var all = RockCircles.AsSpan();
        for (int i = 0; i < all.Length; i++) // asked thousands of times a second: most lie nowhere near the line
        {
            ref readonly var c = ref all[i];
            if (c.X + c.R <= left || c.X - c.R >= right || c.Y + c.R <= low || c.Y - c.R >= high) continue;
            if (len < 0) len = SpaceMath.Length(dx, dy);
            if (Routes.Near(ax, ay, dx, dy, len, c.X, c.Y) < c.R && !Above(ax, ay, overA, c, RockLengths[i]) && !Above(bx, by, overB, c, RockLengths[i])) return false;
        }
        return true;
    }

    internal bool Open(in Motion a, SpaceClass ca, in Motion b, SpaceClass cb) => Open(a.Xmm, a.Ymm, ca.OverStoneMm, b.Xmm, b.Ymm, cb.OverStoneMm);

    public static SpaceScene Load(string designDir, string scene)
    {
        var t = CsvTable.Load(Path.Combine(designDir, File));
        t.Require("scene", "kind", "id", "name", "x_m", "y_m", "radius_m", "heading_deg", "source");
        return Load(t, scene);
    }

    private static SpaceScene Load(CsvTable t, string scene)
    {
        long radius = 0;
        var rocks = new SortedDictionary<int, (string Size, List<Circle> C)>();
        var gas = new SortedDictionary<int, (string Size, List<Circle> C)>();
        var looks = new SortedDictionary<int, string>();
        SortedDictionary<int, SpaceStart> ships = new(), about = new();
        var escorts = new List<(int Ship, int Friend)>();
        var squadrons = new List<SquadronStart>();
        SpaceScene? like = null;
        int wait = 0;
        for (int r = 0; r < t.RowCount; r++)
        {
            if (t.Get(r, "scene").Trim() != scene) continue;
            string kind = t.Get(r, "kind").Trim(), name = t.Get(r, "name").Trim();
            int id = t.GetInt(r, "id");
            if (kind == "like") { like = Load(t, name); continue; } // the field, the rocks and the gas of that scene
            if (kind == "escort") { escorts.Add((id, t.GetInt(r, "name"))); continue; }
            if (kind == "look") { looks[id] = name; continue; }
            if (kind == "wait") { wait = t.GetInt(r, "name"); continue; } // ticks: the script's small ships get no order before
            if (kind == "squadron" && id >= 0) { squadrons.Add(new SquadronStart(name, id)); continue; }
            long x = t.GetInt(r, "x_m") * 1000L, y = t.GetInt(r, "y_m") * 1000L;
            switch (kind)
            {
                case "field": radius = t.GetInt(r, "radius_m") * 1000L; break;
                case "rock": Add(rocks); break;
                case "gas": Add(gas); break;
                case "ship" or "about": if (!(kind == "ship" ? ships : about).TryAdd(id, new SpaceStart(name, x, y, SpaceMath.Wrap(t.GetInt(r, "heading_deg") * (long)SpaceMath.Degree)))) throw new DataLoadException($"{t.Where(r)}: {kind} {id} twice."); break;
                case "squadron": squadrons.Add(new SquadronStart(name, -1, x, y, SpaceMath.Wrap(t.GetInt(r, "heading_deg") * (long)SpaceMath.Degree))); break; // it came by itself
                default: throw new DataLoadException($"{t.Where(r)}: unknown kind '{kind}'.");
            }
            void Add(SortedDictionary<int, (string Size, List<Circle> C)> d)
            {
                if (!d.TryGetValue(id, out var s)) d[id] = s = (name, new List<Circle>());
                s.C.Add(new Circle(x, y, t.GetInt(r, "radius_m") * 1000L));
            }
        }
        if (like != null && radius == 0) radius = like.RadiusMm; // its own `field` row, else that of the other scene
        foreach (int id in looks.Keys) if (!rocks.ContainsKey(id)) throw new DataLoadException($"{File}: scene '{scene}' has a look for rock {id}, but no such rock.");
        if (radius <= 0) throw new DataLoadException($"{File}: scene '{scene}' has no field.");
        foreach (var (ship, friend) in escorts)
        {
            if (!ships.ContainsKey(ship) || !ships.ContainsKey(friend)) throw new DataLoadException($"{File}: scene '{scene}' has no ship {ship} or {friend}.");
            ships[ship] = ships[ship] with { Escorts = friend };
        }
        if (about.Count > 0 && !about.Select(a => (a.Key, a.Value.Class)).SequenceEqual(ships.Select(s => (s.Key, s.Value.Class)))) throw new DataLoadException($"{File}: scene '{scene}' has other ships in `about` than in `ship`.");
        foreach (int id in about.Keys.ToList()) about[id] = about[id] with { Escorts = ships[id].Escorts };
        foreach (var q in squadrons) if (q.Carrier >= 0 && !ships.ContainsKey(q.Carrier)) throw new DataLoadException($"{File}: scene '{scene}' has no ship {q.Carrier}, the carrier of a {q.Class}.");
        static ImmutableArray<SpaceShape> Shapes(SortedDictionary<int, (string Size, List<Circle> C)> d) => d.Select(k => new SpaceShape(k.Key, k.Value.Size, k.Value.C.ToImmutableArray())).ToImmutableArray();
        return new SpaceScene(scene, radius, like?.Rocks ?? Shapes(rocks).Select(r => r with { Look = looks.GetValueOrDefault(r.Id) }).ToImmutableArray(), like?.Gas ?? Shapes(gas), ships.Values.ToImmutableArray()) { SmallWaitTicks = wait, About = about.Values.ToImmutableArray(), Squadrons = squadrons.ToImmutableArray() };
    }
}
