using System.Collections.Immutable;
using System.Globalization;

namespace Praedra.Core.SpaceBattle;

/// <summary>How hard a battle is for whoever leads the player's side. rule: m7-space-battle §31.11</summary>
public enum HowHard { VeryEasy, Easy, Even, Hard, VeryHard }

public sealed partial record SpaceFight
{
    /// <summary>Over this many wins of 100 a fight is easy; under <see cref="EvenFrom"/> it is hard, between them even. rule: m7-space-battle §31.11 (order 159)</summary>
    public const int EasyOver = 70, EvenFrom = 50;
    /// <summary>Over this many it is very easy, and under <see cref="HardFrom"/> very hard. DEFAULT. rule: m7-space-battle §31.11 (order 177)</summary>
    public const int VeryEasyOver = 85, HardFrom = 30;

    /// <summary>
    /// What was counted: how many battles of 100 the simple leader (18) wins on the player's side against each grade, and on which day. The worth of two fleets says nothing about a fight for a place.
    /// `sim space admirals --fights &lt;id&gt; --leads simple:easy --battles 96`, and the same with normal and hard, counts it and prints the columns. rule: m7-space-battle §31.11
    /// </summary>
    public ImmutableArray<int> Counted { get; init; } = ImmutableArray<int>.Empty; // by grade
    public string CountedOn { get; init; } = "";
    /// <summary>The <see cref="Print"/> of the fight that was counted: another one means that the fight has changed since, and the number is an old one.</summary>
    public string CountedFor { get; init; } = "";

    /// <summary>The folder of the list it was read from: the Admirals of the fights stand in a file beside it.</summary>
    internal string Design { get; init; } = "";

    /// <summary>What the Admirals of the two fleets bring along: their guns hit harder for it (§28.5), so another pair makes it another fight. Empty when nobody is named, or when the list lies there without that file.</summary>
    private string Led
    {
        get
        {
            if (Fleets.IsEmpty || Design.Length == 0 || !System.IO.File.Exists(Path.Combine(Design, SpaceLeaders.PairsFile))) return "";
            var leaders = SpaceLeaders.Load(Path.GetDirectoryName(Path.GetFullPath(Design).TrimEnd(Path.DirectorySeparatorChar))!); var (hand, collective) = leaders.Pair(Id);
            return hand.Length + collective.Length == 0 ? "" : $"|led {leaders[hand]?.Leadership ?? -1} {leaders[collective]?.Leadership ?? -1}";
        }
    }

    /// <summary>Eight letters that change when it is fought at another place, when a fleet, who comes later, the player's side, who attacks and whether the other one has his lamps on, the task, the plans of the enemy, who comes on Hard or what an Admiral can do changes. Not when somebody moves the rocks, the gas or the starts of the same place: whoever does that has its fights counted again by hand. rule: m7-space-battle §31.11</summary>
    public string Print
    {
        get
        {
            uint h = 2166136261; // FNV-1a, 32 bits
            foreach (char c in $"{Ground}|{Side}|{Attacker}{(LampsOn ? Lamps : "")}|{string.Join("/", Fleets.Select((f, i) => f.Line + (Later[i].IsEmpty ? "" : Then + new SpaceFleet(Later[i]).Line)))}|{Task}{(Undrawn.IsEmpty ? "" : $"|{string.Join("+", Undrawn)}")}{(ChargeOneIn == 0 ? "" : $"|charge 1 in {ChargeOneIn}")}{(EasyGapS == 0 ? "" : $"|gap {EasyGapS}")}{(HardAlso.IsEmpty ? "" : $"|{(AlsoFrom == AdmiralGrade.Hard ? "hard" : "normal")} also {new SpaceFleet(HardAlso).Line}")}{Led}") h = unchecked((h ^ c) * 16777619);
            return h.ToString("x8", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>One word for the player, from what was counted against this grade. A scene (five-wasps) has one enemy and one number, whatever grade is chosen. rule: m7-space-battle §31.11, §31.1</summary>
    public HowHard Against(AdmiralGrade grade) =>
        Counted[(int)grade] switch { > VeryEasyOver => HowHard.VeryEasy, > EasyOver => HowHard.Easy, >= EvenFrom => HowHard.Even, >= HardFrom => HowHard.Hard, _ => HowHard.VeryHard };
}
