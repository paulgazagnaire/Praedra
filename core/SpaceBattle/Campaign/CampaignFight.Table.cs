using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>Which battles that nobody plays are worked out on the sand table instead of being fought: none, those that one side only runs from, all of them (games of the computer against itself). rule: m7-space-battle §34.5</summary>
public enum SpaceTableUse { Never, Hopeless, Always }

// the battles that nobody plays, in a few thousandths of a second. rule: m7-space-battle §34, 78 rule 2
public sealed partial class CampaignFight
{
    /// <summary>
    /// The same battle at once, on the sand table: the same ships at the same places with the same damage, and what comes out is of the same kind. rule: m7-space-battle §34.5
    /// </summary>
    public CampaignOutcome AtOnce()
    {
        var gone = Scene.HotSide >= 0 ? Enumerable.Range(0, _ships.Length).Where(i => (int)_ships[i].Side == Scene.HotSide) : Leaving(0).Union(Leaving(1));
        var leaves = gone.ToImmutableSortedSet(); var t = TableBattle.Fight(Scene, Data, Dice, leaves);
        return Outcome(t.Seconds, t.Winner < 0, i => new Ended(t.Ships[i].Class, t.Ships[i].Fate, t.Ships[i].Hull, t.Ships[i].Hits, t.Ships[i].GoneAt, leaves.Contains(i)), i => t.SquadronsGone[i], Enumerable.Empty<string>()); // the table has no field, so nothing lies there afterwards. rule: m7-campaign-battles §The field remembers
    }

    /// <summary>Squadrons against a ship without cover are always fought: the table does not know that rule, and there is little to compute.</summary>
    internal bool IsForTable(SpaceTableUse use) => !SquadronsOnly && (use == SpaceTableUse.Always || use == SpaceTableUse.Hopeless && Scene.HotSide < 0 && Enumerable.Range(0, 2).Any(side => Leaving(side).Count == _ships.Count(u => (int)u.Side == side)));

    /// <summary>In how many of a hundred battles this side holds the field, by the ships that are in this one. rule: m7-space-battle §34.4</summary>
    public int Chance(int side) => TableBattle.Chance(Scene, Data, side, Dice);
}
