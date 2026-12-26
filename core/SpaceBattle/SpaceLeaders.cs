using System.Collections.Immutable;
using Praedra.Core.Characters;
using Praedra.Core.Clock;
using Praedra.Core.Data;

namespace Praedra.Core.SpaceBattle;

/// <summary>What has to happen to an Admiral before a word is heard from them; Before: nothing yet, the battle is only being made ready; Hunts: the same, before a chase, by whoever goes after the other; Spared: the other side left, and nobody lost a ship. rule: m7-space-battle §28.5</summary>
public enum AdmiralMoment { Shield, Hull, Over, Retreat, Won, Before, Hunts, Spared }

/// <summary>Somebody who can be the Admiral of a fleet, with the name the player reads, and what they say. rule: m7-space-battle §28.5</summary>
/// <param name="Leadership">The skill of their record in the campaign, before anybody has learned anything.</param>
public sealed record SpaceLeader(string Name, int Side, int Leadership)
{
    /// <summary>One line for each <see cref="AdmiralMoment"/>.</summary>
    public ImmutableArray<string> Lines { get; init; } = ImmutableArray<string>.Empty;
    /// <summary>What they say now; ship: the class they go over to.</summary>
    public string Says(AdmiralMoment moment, string ship = "") => Lines[(int)moment].Replace("{ship}", ship, StringComparison.Ordinal);
}

/// <summary>
/// Those who can be Admirals in the space battle, in the order of <c>data/design/space-admiral-lines.csv</c>: whoever has all eight lines there and may be an Admiral in the campaign.
/// <c>data/design/space-fight-admirals.csv</c> says who leads the two fleets of each fight. rule: m7-space-battle §28.5
/// </summary>
public sealed class SpaceLeaders
{
    public const string LinesFile = "space-admiral-lines.csv", PairsFile = "space-fight-admirals.csv";
    /// <summary>A line is no longer than this, the name of a ship counted as nine letters. rule: m7-space-battle §28.5</summary>
    public const int MostLetters = 60;
    private const int ShipLetters = 9;

    public ImmutableArray<SpaceLeader> All { get; }
    private readonly Dictionary<string, SpaceLeader> _byName; // looked up only, never walked through
    private readonly Dictionary<string, (string Hand, string Collective)> _pairs; // the same

    private SpaceLeaders(ImmutableArray<SpaceLeader> all, Dictionary<string, (string, string)> pairs) { All = all; _byName = all.ToDictionary(l => l.Name, StringComparer.Ordinal); _pairs = pairs; }

    /// <summary>Null: nobody of this name can be an Admiral.</summary>
    public SpaceLeader? this[string name] => _byName.GetValueOrDefault(name);
    /// <summary>Who leads the Hand and the Collective in this fight; an empty name = nobody anybody has heard of.</summary>
    public (string Hand, string Collective) Pair(string fight) => _pairs.TryGetValue(fight, out var pair) ? pair : ("", "");

    /// <summary>The fleet with this Admiral aboard. Without a name it has none. While <see cref="SpaceParams.FightAdmirals"/> is off nobody's guns hit any harder for it. rule: m7-space-battle §28.5</summary>
    public SpaceFleet Lead(SpaceFleet fleet, string name, SpaceParams p) => p.FightAdmirals ? fleet with { Leadership = this[name]?.Leadership ?? -1 } : fleet;

    /// <summary>What the winner's Admiral speaks about on the card of this battle. Null: nobody lost a ship, and the enemy did not run either; then there is nothing to say. rule: m7-space-battle §28.5</summary>
    public static AdmiralMoment? AtTheEnd(SpaceBattle ended)
    {
        if (ended.Result is not { Winner: >= 0 } r) return null;
        if (ended.Ships.Any(s => s.Fate == ShipFate.Destroyed)) return AdmiralMoment.Won;
        return r.Reason is SpaceEndReason.Left or SpaceEndReason.Helpless ? AdmiralMoment.Spared : null;
    }

    /// <summary>The lines of everybody who may hold the Admiral's post in the campaign; the Commanders of old may too. rule: m7-space-battle §28.5, m5-characters-and-talent §Posts (Commander merged into Admiral)</summary>
    /// <param name="dataDir">The folder that holds <c>classic</c> and <c>design</c>.</param>
    public static SpaceLeaders Load(string dataDir)
    {
        string design = Path.Combine(dataDir, "design");
        var people = CharacterData.Load(Path.Combine(dataDir, "classic"), design).All.Where(c => c.CanAdmiral || c.CanCommander).ToDictionary(c => c.ShownName, StringComparer.Ordinal);
        var t = CsvTable.Load(Path.Combine(design, LinesFile));
        t.Require("leader", "moment", "line");
        var names = new List<string>(); var lines = new Dictionary<string, string?[]>(StringComparer.Ordinal);
        for (int r = 0; r < t.RowCount; r++)
        {
            string at = t.Where(r), name = t.Get(r, "leader").Trim(), line = t.Get(r, "line").Trim();
            if (!people.ContainsKey(name)) throw new DataLoadException($"{at}: '{name}' cannot be an Admiral.");
            if (!Enum.TryParse<AdmiralMoment>(t.Get(r, "moment").Trim(), true, out var moment) || !Enum.IsDefined(moment)) throw new DataLoadException($"{at}: no moment '{t.Get(r, "moment")}'.");
            if (line.Length == 0 || line.Replace("{ship}", new string('x', ShipLetters), StringComparison.Ordinal).Length > MostLetters) throw new DataLoadException($"{at}: a line has 1 to {MostLetters} letters.");
            if (moment != AdmiralMoment.Over && line.Contains("{ship}", StringComparison.Ordinal)) throw new DataLoadException($"{at}: only who goes over to another ship names it.");
            if (!lines.TryGetValue(name, out var own)) { lines[name] = own = new string?[Enum.GetValues<AdmiralMoment>().Length]; names.Add(name); }
            if (own[(int)moment] != null) throw new DataLoadException($"{at}: '{name}' has two lines for '{moment}'.");
            own[(int)moment] = line;
        }
        var all = names.Select(n => Array.IndexOf(lines[n], null) is >= 0 and var none ? throw new DataLoadException($"{LinesFile}: '{n}' has no line for '{(AdmiralMoment)none}'.")
            : new SpaceLeader(n, people[n].Side == Side.Hand ? 0 : 1, people[n].SkillBase[(int)Skill.Leadership]) { Lines = lines[n].Select(l => l!).ToImmutableArray() }).ToImmutableArray();

        var pairs = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
        var f = CsvTable.Load(Path.Combine(design, PairsFile));
        f.Require("fight", "hand", "collective", "source");
        for (int r = 0; r < f.RowCount; r++)
        {
            string Of(string column, int side) => f.Get(r, column).Trim() is var name && (name.Length == 0 || all.Any(l => l.Name == name && l.Side == side)) ? name : throw new DataLoadException($"{f.Where(r)}: '{name}' is no Admiral of this side.");
            if (!pairs.TryAdd(f.Get(r, "fight").Trim(), (Of("hand", 0), Of("collective", 1)))) throw new DataLoadException($"{f.Where(r)}: '{f.Get(r, "fight")}' has two pairs.");
        }
        return new SpaceLeaders(all, pairs);
    }
}
