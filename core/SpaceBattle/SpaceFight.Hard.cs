using System.Globalization;

namespace Praedra.Core.SpaceBattle;

/// <summary>How hard a battle is for whoever leads the player's side. The two ends are only reached with an enemy of another grade than Normal. rule: m7-space-battle §31.11</summary>
public enum HowHard { VeryEasy, Easy, Even, Hard, VeryHard }

public sealed partial record SpaceFight
{
    /// <summary>Over this many wins of 100 a fight is easy; under <see cref="EvenFrom"/> it is hard, between them even. rule: m7-space-battle §31.11 (order 159)</summary>
    public const int EasyOver = 70, EvenFrom = 50;

    /// <summary>
    /// What was counted: how many battles of 100 the simple leader (18) wins on the player's side against Normal, and on which day. The worth of two fleets says nothing about a fight for a place.
    /// `sim space admirals --fights &lt;id&gt; --leads simple:normal --battles 96` counts it and prints the three columns. rule: m7-space-battle §31.11
    /// </summary>
    public int Counted { get; init; }
    public string CountedOn { get; init; } = "";
    /// <summary>The <see cref="Print"/> of the fight that was counted: another one means that the fight has changed since, and the number is an old one.</summary>
    public string CountedFor { get; init; } = "";

    /// <summary>Eight letters that change when the place, a fleet, the player's side, who attacks, the task or the plans of the enemy do. rule: m7-space-battle §31.11</summary>
    public string Print
    {
        get
        {
            uint h = 2166136261; // FNV-1a, 32 bits
            foreach (char c in $"{Ground}|{Side}|{Attacker}|{string.Join("/", Fleets.Select(f => f.Line))}|{Task}{(Undrawn.IsEmpty ? "" : $"|{string.Join("+", Undrawn)}")}") h = unchecked((h ^ c) * 16777619);
            return h.ToString("x8", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>One word for the player, one step further when the enemy is Easy or Hard. A scene (five-wasps) has one enemy, whatever grade is chosen. rule: m7-space-battle §31.11, §31.1</summary>
    public HowHard Against(AdmiralGrade grade) =>
        (Counted > EasyOver ? HowHard.Easy : Counted >= EvenFrom ? HowHard.Even : HowHard.Hard) + (Fleets.IsEmpty ? 0 : (int)grade - (int)AdmiralGrade.Normal);
}
