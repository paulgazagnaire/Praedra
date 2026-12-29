using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using Praedra.Core.Data;

namespace Praedra.Core.SpaceBattle;

/// <summary>How well the computer admiral thinks. It never sees or hits better. rule: m7-space-battle §30.7</summary>
public enum AdmiralGrade { Easy, Normal, Hard }

/// <summary>
/// The numbers of the computer admiral, one record for each grade. <c>data/design/space-admirals.csv</c> (key, easy, normal, hard, tag, source) has a row for each. rule: m7-space-battle §30.7
/// </summary>
public sealed record AdmiralDials
{
    public const string File = "space-admirals.csv";

    /// <summary>A ship is thought about this often at the most, in ticks.</summary>
    public int ThinkTicks { get; init; } = 10;
    /// <summary>So many seconds it plays ahead.</summary>
    public int AheadS { get; init; } = 90;
    /// <summary>The work of one tick: seconds of single ships played on the sand table. Counted, never timed.</summary>
    public int WorkPerTick { get; init; } = 3000;
    /// <summary>For one ship it weighs so many of the nearest enemies as targets,</summary>
    public int Targets { get; init; } = 8;
    /// <summary>and places in so many directions.</summary>
    public int Ways { get; init; } = 8;
    /// <summary>An order stands so long before a better one may take its place, in ticks: the Hand is slow to change its mind, the Collective quick.</summary>
    public int HandKeepTicks { get; init; } = 100;
    public int CollectiveKeepTicks { get; init; } = 100;
    /// <summary>Another order must be better by this much, in hundredths of a point of cost, or the old one stands.</summary>
    public int Margin { get; init; } = 60;
    /// <summary>It also keeps away, and works its way to a stern. rule: m7-space-battle §23</summary>
    public bool Manners { get; init; } = true;
    /// <summary>It knows more than one plan.</summary>
    public bool Plans { get; init; } = true;
    /// <summary>It uses what single classes can do: fields, hold beams, squadrons on orders of their own.</summary>
    public bool Specials { get; init; } = true;
    /// <summary>A ship this badly hurt, percent of its hull, leaves when its side can spare it. 0 = never.</summary>
    public int HandLeavePercent { get; init; } = 20;
    public int CollectiveLeavePercent { get; init; } = 30;
    /// <summary>The whole fleet goes home when what is left of it is worth less than this share of the enemies it knows of, or up to <see cref="HomeSpread"/> less, as is drawn for the battle. 0 = never. rule: m7-space-battle §30.14</summary>
    public int HandHomePercent { get; init; } = 45;
    public int CollectiveHomePercent { get; init; } = 55;
    public int HomeSpread { get; init; } = 15;
    /// <summary>So many small ships stay beside a big one and shoot torpedoes down for it. 0 = none, as on Easy. rule: m7-space-battle §30.15</summary>
    public int Escorts { get; init; } = 2;
    /// <summary>They go over to the big ship whose shield is down, where the next torpedoes strike; else they stay with the dearest one as long as it lives. rule: m7-space-battle §30.15</summary>
    public bool EscortsGo { get; init; } = true;
    /// <summary>What the ships a battle is about count together, in percent of all that this side fights with. 0 = it knows nothing of the task. rule: m7-space-battle §30.9</summary>
    public int TaskPercent { get; init; } = 100;
    /// <summary>The beginner: so many seconds after one ship the next one sets out. 0 = they come together. rule: m7-space-battle §30.12</summary>
    public int OneByOneS { get; init; }
    /// <summary>When the Collective attacks, all its big ships arrive in one moment, the toughest first. rule: m7-space-battle §30.3 (All at once)</summary>
    public bool AllAtOnce { get; init; } = true;
    /// <summary>With one plan it comes, or waits, straight ahead or to one side, as is drawn. rule: m7-space-battle §30.3 (From one side)</summary>
    public bool FromOneSide { get; init; } = true;
    /// <summary>So many seconds after that one all others are there: whoever lies still and has everybody fire at the first one in sight then fires at the one that can take it.</summary>
    public int BehindS { get; init; } = 20;
    /// <summary>It knows the charge: straight in, everybody at once, no line. rule: m7-space-battle §30.13</summary>
    public bool Charge { get; init; }
    /// <summary>In a battle about a place it wins the fight first and then stands there. rule: m7-space-battle §30.13</summary>
    public bool PlaceLater { get; init; }
    /// <summary>A ship that must not get away has not been seen: so many seconds after the first contact one goes looking along the rim. rule: m7-space-battle §30.9 (order 228)</summary>
    public int LooksS { get; init; } = 15;
    /// <summary>And a small ship sets out from the start, as long as another one stays with the fleet.</summary>
    public bool LooksAtOnce { get; init; }
    /// <summary>For trials.</summary>
    public bool Onward { get; init; } = true;
    /// <summary>For trials: 0 = it chooses its plan, else the number of the plan it takes, counted from 1.</summary>
    public int OnlyPlan { get; init; }
    /// <summary>For trials, one power each, to count what it is worth: the field, the field against those that still wait in the Deep, the hold beam in a fight and on whoever leaves, lying quiet, going after engines it only hears, squadrons on orders; and the manners of attack only for a big ship that fights alone. rule: m7-space-battle §30.11</summary>
    public bool Field { get; init; } = true;
    public bool Shuts { get; init; } = true;
    public bool Beam { get; init; } = true;
    public bool Grip { get; init; } = true;
    public bool Quiet { get; init; } = true;
    public bool Listens { get; init; } = true;
    public bool Wings { get; init; } = true;
    public bool MannersAlone { get; init; } = true;
    /// <summary>For trials: off = each big ship takes its own target. rule: m7-space-battle §30.4 (All at one)</summary>
    public bool OneTarget { get; init; } = true;

    private static readonly string[] Trials = { nameof(OnlyPlan), nameof(Onward), nameof(Field), nameof(Shuts), nameof(Beam), nameof(Grip), nameof(Quiet), nameof(Listens), nameof(Wings), nameof(MannersAlone), nameof(OneTarget) };

    private static IReadOnlyList<PropertyInfo> Props() => typeof(AdmiralDials).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(x => x.CanWrite && !Trials.Contains(x.Name)).OrderBy(x => x.Name, StringComparer.Ordinal).ToList();

    /// <summary>The three grades, by number; every value must be there exactly once, with its tag.</summary>
    public static ImmutableArray<AdmiralDials> Load(string designDir)
    {
        var t = CsvTable.Load(Path.Combine(designDir, File));
        var grades = Enum.GetValues<AdmiralGrade>();
        t.Require("key", "easy", "normal", "hard", "tag", "source");
        var all = grades.Select(_ => new AdmiralDials()).ToArray();
        var props = Props();
        var seen = new SortedSet<string>(StringComparer.Ordinal);
        for (int r = 0; r < t.RowCount; r++)
        {
            string key = t.Get(r, "key").Trim();
            var prop = props.FirstOrDefault(x => x.Name == key) ?? throw new DataLoadException($"{t.Where(r)}: unknown key '{key}'.");
            if (!seen.Add(key)) throw new DataLoadException($"{t.Where(r)}: key '{key}' twice.");
            if (t.Get(r, "tag").Trim().Length == 0) throw new DataLoadException($"{t.Where(r)}: '{key}' has no tag.");
            foreach (var grade in grades)
            {
                string v = t.Get(r, grade.ToString().ToLowerInvariant()).Trim();
                object value = prop.PropertyType == typeof(bool)
                    ? v switch { "on" => true, "off" => false, _ => throw new DataLoadException($"{t.Where(r)}: '{key}' must be on or off.") }
                    : int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) && i >= 0 ? i
                    : throw new DataLoadException($"{t.Where(r)}: '{key}' must be a whole number, 0 or more.");
                prop.SetValue(all[(int)grade], value);
            }
        }
        foreach (var prop in props) if (!seen.Contains(prop.Name)) throw new DataLoadException($"{File}: no row for '{prop.Name}'.");
        return all.ToImmutableArray();
    }
}
