using System.Linq;
using Praedra.Core.Battle;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// What a battle of the campaign means for one side before it begins: for the card on the map, and for the question whether a player is asked at all. It looks and changes nothing.
/// rule: 78-the-campaign-fights 5, 6
/// </summary>
public sealed record CampaignStakes
{
    private const int LeastShips = 2, WeakerPercent = 40; // Admiral, 78 rule 5: two ships or more on both sides, and the weaker one at least 2 of 5 of the stronger one

    /// <summary>The worth of the ships that can fight, as hurt as they are (space-worth.csv): this side's and the other one's, those that wait included.</summary>
    public long Ours { get; init; }
    public long Theirs { get; init; }
    public int OurShips { get; init; }
    public int TheirShips { get; init; }
    /// <summary>One of the sides has fled here from the other one.</summary>
    public bool Chase { get; init; }
    /// <summary>This side has the harvester here, and its guard decides over it.</summary>
    public bool Harvester { get; init; }
    /// <summary>Troop ships of this side that can still run.</summary>
    public int CanRun { get; init; }
    /// <summary>Nobody but troop ships on this side: there is nothing to win.</summary>
    public bool OnlyTroops { get; init; }

    /// <summary>A fair fight: it can go either way.</summary>
    public bool Even => OurShips >= LeastShips && TheirShips >= LeastShips && System.Math.Min(Ours, Theirs) * 100 >= System.Math.Max(Ours, Theirs) * WeakerPercent;
    /// <summary>Is this one of the battles a player wants to be asked about? leader: one of his is there; home: his capital or his headquarters. rule: 78-the-campaign-fights 5</summary>
    public bool Matters(bool leader, bool home) => Chase || Even || leader || home || Harvester || Ours < Theirs && CanRun > 0;

    public static CampaignStakes Of(CampaignForce force, SpaceData data, int side)
    {
        BattleUnit[] Ships(int s) => force.Units.Where(u => (int)u.Side == s && u.IsCapital && data.Has(u.Class.Name)).ToArray();
        var ours = Ships(side); var theirs = Ships(1 - side);
        return new CampaignStakes
        {
            Ours = ours.Sum(u => CampaignFight.Worth(u, data)), Theirs = theirs.Sum(u => CampaignFight.Worth(u, data)), OurShips = ours.Length, TheirShips = theirs.Length,
            Chase = force.Hunted >= 0, Harvester = force.Units.Any(u => (int)u.Side == side && u.IsCapital && !data.Has(u.Class.Name)),
            OnlyTroops = ours.All(u => CampaignFight.IsTransport(data[u.Class.Name])),
            CanRun = force.Trapped[side] ? 0 : ours.Count(u => CampaignFight.IsTransport(data[u.Class.Name]) && u.Hits[(int)SpaceSystem.Jump] < SpaceDamage.Broken),
        };
    }
}
