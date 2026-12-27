using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// A film of the edge that moves in when nobody meets anybody (`hides=attack` or `hides=defend`). rule: m7-space-battle §27
public partial class SpaceFilm
{
    /// <summary>side=1 in a fight of the list: as on the page before the battle, where a fight led from the other side is one of the player's own, with his fleet at the near end.</summary>
    static SpaceChoice OtherSide()
    {
        string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"), design = System.IO.Path.Combine(data, "design");
        if (F("side", 0) != 1 || Rules.SpaceFight.All(design).FirstOrDefault(f => f.Id == Opt("setup", "first")) is not { Fleets.IsEmpty: false, Side: 0 } fight) return null;
        return new SpaceChoice { Place = fight.Ground, Side = 1, Given = (fight.Ground, 0), Comes = fight.Attacker < 0 ? SpaceChoice.Role.Both : fight.Attacker == 0 ? SpaceChoice.Role.Attack : SpaceChoice.Role.Defend, Fleets = fight.Fleets, Admirals = Rules.SpaceLeaders.Load(data).Pair(fight.Id) };
    }
    static readonly SpaceChoice Hides = Opt("hides", "") is "attack" or "defend" ? new() { Comes = Opt("hides", "") == "attack" ? SpaceChoice.Role.Attack : SpaceChoice.Role.Defend, Fleets = [Rules.SpaceFleet.Of("Mandate", "Writ", "Writ"), Rules.SpaceFleet.Of("Rake", "Wasp", "Wasp")] } : null;
}
