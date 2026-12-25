using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

/// <summary>Who meets at a system, as the campaign has it the moment before the battle. Arrays go by side: 0 the Hand, 1 the Collective. rule: m7-campaign-battles §What goes in</summary>
/// <param name="Units">Ships and squadrons of both sides; the battle writes into them what became of them.</param>
public sealed record CampaignForce(string System, ulong Seed, IReadOnlyList<BattleUnit> Units)
{
    /// <summary>The side that was there first: it stands at the near end of the place. -1: both came today. rule: m7-campaign-battles §Who stands where</summary>
    public int Defender { get; init; } = -1;
    /// <summary>The side whose ships are hunted here, -1 = none: their drives are hot, and the others come out right behind them. rule: m7-campaign-battles §The chase</summary>
    public int Hunted { get; init; } = -1;
    /// <summary>The side that holds the system, -1 = none: a squadron that has lost its ship lands there.</summary>
    public int Owner { get; init; } = -1;
    /// <summary>The defender has a shipyard here.</summary>
    public bool Shipyard { get; init; }
    /// <summary>There is no system this side could flee to: none of its ships jumps.</summary>
    public ImmutableArray<bool> Trapped { get; init; } = ImmutableArray.Create(false, false);
    /// <summary>Every fleet of this side is set to leave at once.</summary>
    public ImmutableArray<bool> Leaves { get; init; } = ImmutableArray.Create(false, false);
    /// <summary>Of the best Admiral of this side, -1 = it has none. rule: m7-space-battle §28.1</summary>
    public ImmutableArray<int> Leadership { get; init; } = ImmutableArray.Create(-1, -1);

    /// <summary>Both sides have a ship here. Squadrons on the ground can do nothing to a ship with a shield, so without a ship of theirs they stay there. rule: m7-campaign-battles §What is a battle</summary>
    public bool IsBattle => Units.Any(u => u.IsCapital && u.Side == Side.Hand) && Units.Any(u => u.IsCapital && u.Side == Side.Collective);
}

/// <summary>What became of one ship or squadron. rule: m7-campaign-battles §What comes out</summary>
/// <param name="Hull">Points left, as the campaign counts them; 0 = it is lost.</param>
/// <param name="Hits">The six counters of the campaign; empty for a squadron.</param>
/// <param name="Left">It jumped to where its side fled.</param>
/// <param name="Carrier">A squadron: the ship it is aboard now, 0 = the planet.</param>
/// <param name="Second">When it was lost or left.</param>
public sealed record UnitAfter(int Unit, int Hull, ValueList<int> Hits, bool Left, int Carrier, UnitLossReason? Loss, int Second);

/// <summary>The outcome of one battle: all that the day needs of it, whoever fought it. rule: m7-campaign-battles §What comes out</summary>
public sealed record CampaignOutcome(int Seconds, ValueList<UnitAfter> Units)
{
    /// <summary>Writes it into the units and gives the steps that the day goes through, the same as those of the other two rulesets.</summary>
    public ClassicBattleResult Write(CampaignForce force)
    {
        var after = Units.Items.ToDictionary(u => u.Unit); // lookup only
        var steps = new List<BattleStep>();
        foreach (var u in force.Units)
        {
            var a = after[u.ObjectId];
            if (a.Loss is { } why) { u.Hull = 0; u.Alive = false; u.Loss = why; u.LostAt = a.Second; steps.Add(new UnitDestroyedStep(u, a.Second, why)); continue; }
            if (u.IsCapital) { u.Hull = a.Hull; for (int i = 0; i < u.Hits.Length; i++) u.Hits[i] = a.Hits.Items[i]; }
            else if (a.Carrier != u.Carrier) { u.Carrier = u.NewCarrier = a.Carrier; u.Lands = a.Carrier == 0; }
            if (a.Left) { u.Alive = false; u.Left = true; }
        }
        steps = steps.Cast<UnitDestroyedStep>().OrderBy(s => s.Second).ThenBy(s => s.Unit.Index).Cast<BattleStep>().ToList();
        bool Stays(Side s) => force.Units.Any(u => u.IsCapital && u.Side == s && u.Alive);
        bool Went(Side s) => force.Units.Any(u => u.IsCapital && u.Side == s && u.Left);
        foreach (var s in new[] { Side.Collective, Side.Hand })
            if (Went(s)) steps.Add(Stays(s) ? new ElusiveLeftStep(s, Seconds) : new SideRetreatedStep(s, Seconds));
        BattleOutcome Outcome(Side s, Side other) => Stays(s) == Stays(other) ? BattleOutcome.Indecisive : Stays(s) ? BattleOutcome.Victorious : Went(s) ? BattleOutcome.Retreated : BattleOutcome.Annihilated;
        int Count(Side s, bool lost) => force.Units.Count(u => u.Side == s && u.Destroyed == lost);
        return new ClassicBattleResult
        {
            Seconds = Seconds, Steps = steps,
            CollectiveOutcome = Outcome(Side.Collective, Side.Hand), HandOutcome = Outcome(Side.Hand, Side.Collective),
            CollectiveLosses = Count(Side.Collective, true), HandLosses = Count(Side.Hand, true),
            CollectiveSurvivors = Count(Side.Collective, false), HandSurvivors = Count(Side.Hand, false),
            CollectiveRetreated = Went(Side.Collective), HandRetreated = Went(Side.Hand),
        };
    }
}
