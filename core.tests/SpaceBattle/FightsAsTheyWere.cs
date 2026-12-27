using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>
/// Two named fights as they stood until the noon of 2026-12-27. Some tests were counted with these fleets: they go on asking the same question of the same battle, and a new enemy in the row (m7-space-battle §31.1) does not change
/// what they ask. A test about the fight that the player gets today reads the row.
/// </summary>
internal static class FightsAsTheyWere
{
    public static SpaceFight AsItWas(this SpaceFight f) => f.Id switch
    {
        "the-canyon" => f with { Attacker = 0, Fleets = Two("Mandate(Sickle*3 Thresher*3)+Decree(Sickle Thresher)+Decree II(Sickle Thresher)+Warrant+Writ*2", "Ark(Fang Ox*2)*2+Rake+Mender(Fang)+Wasp*3") },
        "among-the-dead" => f with { Fleets = Two("Mandate(Sickle*3 Thresher*3)+Decree II(Sickle Thresher)+Statute(Sickle)+Warrant*2+Writ*2", "Jubilee(Swift*2 Fang*2 Ox*2)+Rake+Shiv+Grudge(Fang)+Dodger*2") },
        _ => f
    };

    private static ImmutableArray<SpaceFleet> Two(string hand, string collective) => ImmutableArray.Create(SpaceFleet.Parse(hand), SpaceFleet.Parse(collective));
}
