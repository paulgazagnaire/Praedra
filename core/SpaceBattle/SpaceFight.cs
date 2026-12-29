using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using Praedra.Core.Data;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// A battle the game offers a player: a place, two fleets, a name and one line about it. <c>data/design/space-fights.csv</c> holds them in the order in which they are offered, the easy ones first.
/// rule: m7-space-battle §31
/// </summary>
public sealed partial record SpaceFight(string Id, string Name, string Line, string Ground, int Side, int Attacker, ImmutableArray<SpaceFleet> Fleets, ulong Number)
{
    public const string File = "space-fights.csv";
    private const string Then = " then ", Lamps = "/lamps";
    private static readonly ImmutableArray<ImmutableArray<FleetShip>> Nobody = ImmutableArray.Create(ImmutableArray<FleetShip>.Empty, ImmutableArray<FleetShip>.Empty);
    /// <summary>What it is about, as the file says it: `escort: Bond+Bond II after 210 s`; empty = who holds the field. rule: m7-space-battle §31.7</summary>
    public string Task { get; init; } = "";
    /// <summary>Those of the Hand and of the Collective that wait in the Deep and come for the ones that are lost: in the file behind the word `then`. rule: m7-space-battle §31.1, §32</summary>
    public ImmutableArray<ImmutableArray<FleetShip>> Later { get; init; } = Nobody;
    /// <summary>Plans that the enemy does not draw in this fight, because nobody could stand up to them there. rule: m7-space-battle §31.1 (board order 154)</summary>
    public ImmutableArray<AdmiralPlan> Undrawn { get; init; } = ImmutableArray<AdmiralPlan>.Empty;

    /// <summary>`Charge/2` or `Charge/3` in the column undrawn: so rarely does Hard draw the charge here, about every second or third time and not five times of six; 0 = as everywhere. rule: m7-space-battle §31.1, §30.13</summary>
    public int ChargeOneIn { get; init; }

    /// <summary>`hand/lamps` in the column attacker: the Hand comes, and whoever waits there has his lamps on, so it knows from the first second where he lies. rule: m7-space-battle §13.6, §31.1</summary>
    public bool LampsOn { get; init; }

    /// <summary>One ship of the enemy's that comes only when he is Hard; nobody in most fights. The page before the battle shows it, so nobody is cheated. rule: m7-space-battle §31.1 (board, 2026-12-27 17:08)</summary>
    public ImmutableArray<FleetShip> HardAlso { get; init; } = ImmutableArray<FleetShip>.Empty;

    /// <summary>From which grade on it comes: Hard, or `Normal:Writ` in the cell, then on Normal too and only a beginner fights without it. rule: m7-space-battle §31.1 (order 241)</summary>
    public AdmiralGrade AlsoFrom { get; init; } = AdmiralGrade.Hard;
    private const string FromNormal = "Normal:";

    /// <summary>Seconds between two of a beginner's ships in this fight, instead of <see cref="AdmiralDials.OneByOneS"/>; 0 = as there. rule: m7-space-battle §30.12 (board order 177)</summary>
    public int EasyGapS { get; init; }

    /// <summary>
    /// The fight as this grade brings it: whoever shows, starts or counts a fight against a known grade asks this one. From <see cref="AlsoFrom"/> on <see cref="HardAlso"/> comes with the first ones, behind its like; when eight are there already, it waits in the
    /// Deep and comes last of all. rule: m7-space-battle §31.1, §32
    /// </summary>
    public SpaceFight On(AdmiralGrade grade)
    {
        if (grade < AlsoFrom || HardAlso.IsEmpty) return this;
        int foe = 1 - Side; var first = Fleets[foe].Ships; var ship = HardAlso[0];
        if (first.Length >= SpaceFleet.MostShips) return this with { Later = Later.SetItem(foe, Later[foe].Add(ship)), HardAlso = ImmutableArray<FleetShip>.Empty };
        int like = Enumerable.Range(0, first.Length).LastOrDefault(i => first[i].Class == ship.Class, first.Length - 1);
        return this with { Fleets = Fleets.SetItem(foe, new SpaceFleet(first.Insert(like + 1, ship))), HardAlso = ImmutableArray<FleetShip>.Empty };
    }

    /// <summary>The field, the rocks and everybody at their places. Another number: the same fight from another start. rule: m7-space-battle §2.3, §20.3</summary>
    /// <param name="admirals">Who leads the Hand and the Collective, when it is somebody else than usual. rule: m7-space-battle §28.5</param>
    public SpaceScene Scene(string designDir, SpaceData data, ulong? number = null, (string Hand, string Collective)? admirals = null)
    {
        // a fight without fleets is a scene of space-scenes.csv, with its own ships at their own places
        if (Fleets.IsEmpty) return SpaceScene.Load(designDir, Ground).Start(number ?? Number, data);
        var fleets = Fleets;
        if (data.Params.FightAdmirals) // rule: m7-space-battle §28.5
        {
            var leaders = SpaceLeaders.Load(Path.GetDirectoryName(Path.GetFullPath(designDir).TrimEnd(Path.DirectorySeparatorChar))!);
            var (hand, collective) = admirals ?? leaders.Pair(Id);
            fleets = ImmutableArray.Create(leaders.Lead(fleets[0], hand, data.Params), leaders.Lead(fleets[1], collective, data.Params));
        }
        var scene = SpaceScene.Of(SpaceGround.Load(designDir, Ground), fleets[Side], fleets[1 - Side], Attacker, number ?? Number, data); // the player's fleet at start 0
        foreach (int side in new[] { Side, 1 - Side }) if (!Later[side].IsEmpty) scene = scene.WithReserve(side, Later[side], data);
        return scene with { Task = SpaceTask.Of(Task, scene, data, Id), Undrawn = Undrawn, ChargeOneIn = ChargeOneIn, EasyGapS = EasyGapS, LampsOn = LampsOn, FleetsGiven = true };
    }

    /// <summary>
    /// Who leads the enemy: the computer admiral wherever two fleets meet on a place; the first scenes, which were tried out against the simple one, keep it, and the raid its own. The computer admiral
    /// goes home when it is beaten. rule: m7-space-battle §31.1, §30.14
    /// </summary>
    public static ISpaceCommander Enemy(SpaceScene scene, int side, AdmiralGrade grade, ulong number) => GoesHome(scene, side, number, Head(scene, side, grade, number));

    /// <summary>
    /// The same head, and it goes home when it is beaten; but where the battle is about something, a ship or a place, it stays: it can still win that, or has to guard it. In a chase the hunted and the hunter have rules of their
    /// own (m7-pursuit). rule: m7-space-battle §30.14 (board order 213)
    /// </summary>
    public static ISpaceCommander GoesHome(SpaceScene scene, int side, ulong number, ISpaceCommander head) =>
        head is ComputerAdmiral own && scene.Task == null && scene.HotSide < 0 ? new Withdrawal(side, number, own) : head;

    /// <summary>Who leads and never goes home by itself: for the campaign, which has its own rule for that. rule: m7-campaign-battles §Who runs</summary>
    /// <param name="stays">It guards a harvester, see <see cref="ComputerAdmiral.Stays"/>.</param>
    internal static ISpaceCommander Head(SpaceScene scene, int side, AdmiralGrade grade, ulong number, bool stays = false) =>
        scene.Ground != null ? new ComputerAdmiral(side, grade, number) { Stays = stays } : side == 1 ? RaidEnemy.Leads(scene) : new SimpleEnemy(side);

    public static ImmutableArray<SpaceFight> All(string designDir)
    {
        var t = CsvTable.Load(Path.Combine(designDir, File));
        t.Require("id", "name", "line", "ground", "side", "attacker", "hand", "collective", "number", "task", "undrawn", "hard_also", "easy_gap_s", "counted_easy", "counted", "counted_hard", "counted_on", "counted_for", "source");
        var all = new List<SpaceFight>();
        for (int r = 0; r < t.RowCount; r++)
        {
            string at = t.Where(r), id = t.Get(r, "id").Trim(), hand = t.Get(r, "hand").Trim(), collective = t.Get(r, "collective").Trim();
            if (id.Length == 0 || all.Exists(f => f.Id == id)) throw new DataLoadException($"{at}: a fight needs an id of its own, not '{id}'.");
            if (hand.Length == 0 != (collective.Length == 0)) throw new DataLoadException($"{at}: '{id}' has only one fleet.");
            if (!ulong.TryParse(t.Get(r, "number"), NumberStyles.None, CultureInfo.InvariantCulture, out ulong number)) throw new DataLoadException($"{at}: '{id}' has no number.");
            string attacker = t.Get(r, "attacker").Trim(); bool lamps = attacker.EndsWith(Lamps, StringComparison.Ordinal); if (lamps) attacker = attacker[..^Lamps.Length];
            string gap = t.Get(r, "easy_gap_s").Trim(); if (!int.TryParse(gap.Length == 0 ? "0" : gap, NumberStyles.None, CultureInfo.InvariantCulture, out int easyGap) || gap.Length > 0 && easyGap is < SpaceScene.LeastGapS or > SpaceScene.MostGapS) throw new DataLoadException($"{at}: '{gap}' is no time between two ships of a beginner ({SpaceScene.LeastGapS} to {SpaceScene.MostGapS} s).");
            // rule: m7-space-battle §31.11
            // rule: m7-space-battle §31.1, §32: `Mandate+Writ*7 then Writ*2`: the last two come for the first that are lost
            var fleets = new[] { hand, collective }.Where(f => f.Length > 0).Select(f => f.Split(Then).Select(SpaceFleet.Parse).ToArray()).ToArray();
            if (fleets.Any(f => f.Length > 2 || f.Length == 2 && f[0].Ships.Length < SpaceFleet.MostShips)) throw new DataLoadException($"{at}: '{id}' has ships that wait although there is room for them.");
            string also = t.Get(r, "hard_also").Trim(); bool normal = also.StartsWith(FromNormal, StringComparison.Ordinal); if (normal) also = also[FromNormal.Length..]; var hardAlso = also.Length == 0 ? ImmutableArray<FleetShip>.Empty : SpaceFleet.Parse(also).Ships;
            if (hardAlso.Length > 1 || also.Contains(':') || normal && hardAlso.IsEmpty || hardAlso.Length > 0 && fleets.Length == 0) throw new DataLoadException($"{at}: '{also}' is not one ship for Hard, or '{id}' has no fleets that it could join.");
            var counted = new[] { "counted_easy", "counted", "counted_hard" }.Select(c => int.TryParse(t.Get(r, c), NumberStyles.None, CultureInfo.InvariantCulture, out int won) && won <= 100 ? won : throw new DataLoadException($"{at}: nobody has counted how hard '{id}' is ({c}), 0 to 100.")).ToImmutableArray();
            all.Add(new SpaceFight(id, t.Get(r, "name").Trim(), t.Get(r, "line").Trim(), t.Get(r, "ground").Trim(), SideOf(t.Get(r, "side").Trim(), at), attacker.Length == 0 && !lamps ? -1 : SideOf(attacker, at),
                fleets.Select(f => f[0]).ToImmutableArray(), number) { Later = fleets.Length == 0 ? Nobody : fleets.Select(f => f.Length < 2 ? ImmutableArray<FleetShip>.Empty : f[1].Ships).ToImmutableArray(), Task = t.Get(r, "task").Trim(), Undrawn = PlansOf(t.Get(r, "undrawn"), at), ChargeOneIn = OneIn(t.Get(r, "undrawn")), HardAlso = hardAlso, AlsoFrom = normal ? AdmiralGrade.Normal : AdmiralGrade.Hard, EasyGapS = easyGap, LampsOn = lamps, Counted = counted, CountedOn = t.Get(r, "counted_on").Trim(), CountedFor = t.Get(r, "counted_for").Trim(), Design = designDir });
        }
        return all.ToImmutableArray();
    }

    public static SpaceFight Load(string designDir, string id) => All(designDir).FirstOrDefault(f => f.Id == id) ?? throw new DataLoadException($"{File}: no fight '{id}'.");

    /// <summary>`Flank+StandOff`; empty = it draws whatever fits. Press is what is left when nothing else is, so nobody can do without it.</summary>
    private static ImmutableArray<AdmiralPlan> PlansOf(string text, string at) => Words(text).Where(p => !RareCharges.Contains(p))
        .Select(p => Enum.TryParse<AdmiralPlan>(p, out var plan) && Enum.IsDefined(plan) && !char.IsDigit(p[0]) ? plan : throw new DataLoadException($"{at}: '{p}' is no plan of the enemy.")).Distinct().Order().ToImmutableArray();

    private static readonly string[] RareCharges = { "Charge/2", "Charge/3" }; // see ChargeOneIn
    private static int OneIn(string text) => Words(text).Where(p => RareCharges.Contains(p)).Select(p => p[^1] - '0').FirstOrDefault();
    private static string[] Words(string cell) => cell.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static int SideOf(string s, string at) => s switch { "hand" => 0, "collective" => 1, _ => throw new DataLoadException($"{at}: a side is 'hand' or 'collective', not '{s}'.") };
}

public sealed partial record SpaceScene
{
    /// <summary>Plans that the computer admiral does not draw in this battle. rule: m7-space-battle §31.1</summary>
    public ImmutableArray<AdmiralPlan> Undrawn { get; init; } = ImmutableArray<AdmiralPlan>.Empty;
    /// <summary>See <see cref="SpaceFight.ChargeOneIn"/>. rule: m7-space-battle §31.1</summary>
    public int ChargeOneIn { get; init; }
    /// <summary>See <see cref="SpaceFight.EasyGapS"/>. rule: m7-space-battle §30.12</summary>
    public int EasyGapS { get; init; }
    /// <summary>See <see cref="SpaceFight.LampsOn"/>. rule: m7-space-battle §13.6, §31.1</summary>
    public bool LampsOn { get; init; }
    internal const int LeastGapS = 10, MostGapS = 60; // less than what is drawn on top of it would send two at once; more is longer than the last one may wait
}

public sealed partial record SpaceFleet
{
    /// <summary>
    /// A fleet in one line: <c>Mandate(Sickle*2 Thresher)+Writ*2</c> is a Mandate with three squadrons aboard and two Writs. rule: m7-space-battle §31
    /// </summary>
    public static SpaceFleet Parse(string text)
    {
        var ships = new List<FleetShip>();
        foreach (string part in text.Split('+'))
        {
            var m = Part().Match(part.Trim());
            if (!m.Success) throw new DataLoadException($"'{part}' is no ship of a fleet: 'Writ*2' or 'Mandate(Sickle*2 Thresher)'.");
            var squadrons = m.Groups["wings"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(w => Many(w.Split('*'))).ToImmutableArray();
            foreach (string c in Many(new[] { m.Groups["class"].Value, m.Groups["n"].Value })) ships.Add(new FleetShip(c) { Squadrons = squadrons });
        }
        return new SpaceFleet(ships.ToImmutableArray());

        static IEnumerable<string> Many(string[] q) => Enumerable.Repeat(q[0], q.Length < 2 || q[1].Length == 0 ? 1 : int.Parse(q[1], NumberStyles.None, CultureInfo.InvariantCulture));
    }

    /// <summary>The same line again.</summary>
    public string Line => string.Join("+", Runs(Ships.Select(s => s.Class + (s.Squadrons.IsEmpty ? "" : $"({string.Join(" ", Runs(s.Squadrons))})"))));

    private static IEnumerable<string> Runs(IEnumerable<string> all)
    {
        string? had = null; int n = 0;
        foreach (string s in all.Append(null!)) { if (s == had) { n++; continue; } if (had != null) yield return n > 1 ? $"{had}*{n}" : had; (had, n) = (s, 1); }
    }

    [GeneratedRegex(@"^(?<class>[^(*]+?)(\((?<wings>[^)]*)\))?(\*(?<n>[1-9]))?$")]
    private static partial Regex Part();
}
