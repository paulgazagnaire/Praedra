using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// A film of the edge that moves in when nobody meets anybody (`hides=attack` or `hides=defend`). rule: m7-space-battle §27
public partial class SpaceFilm
{
    static readonly SpaceChoice Hides = Opt("hides", "") is "attack" or "defend" ? new() { Comes = Opt("hides", "") == "attack" ? SpaceChoice.Role.Attack : SpaceChoice.Role.Defend, Fleets = [Rules.SpaceFleet.Of("Mandate", "Writ", "Writ"), Rules.SpaceFleet.Of("Rake", "Wasp", "Wasp")] } : null;
}
