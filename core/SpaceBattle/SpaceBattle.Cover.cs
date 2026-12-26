namespace Praedra.Core.SpaceBattle;

/// <summary>
/// This part: who is covered against squadrons. A small ship that too few CIWS guns reach, its own and those of the friends in whose ring it stands, has no shield against them: they fly in under it, because
/// nobody shoots at them. rule: m7-space-battle §14.16
/// </summary>
public sealed partial class SpaceBattle
{
    /// <summary>The CIWS guns that still fire and reach this ship, as far as this side sees them; null = all there are. The ring is the one on the screen: no rock counts.</summary>
    private int Cover(SpaceShip t, int? side)
    {
        int guns = 0;
        foreach (var s in _ships)
        {
            if (s.Gone || s.Side != t.Side || s.Class.CiwsReachMm == 0 || side is int k && !Seen(k, s) || s != t && Gap(s.Class, s.M, t.Class, t.M) > s.Class.CiwsReachMm) continue;
            foreach (var b in s.Class.Batteries) if (b.Gun == GunKind.Ciws) guns += SpaceDamage.ShellsLeft(b.Shells, s.Hits(SpaceSystem.Weapons));
        }
        return guns;
    }

    /// <summary>A small ship that is open to squadrons whenever it is alone: its own CIWS is too little.</summary>
    private bool Lacks(SpaceShip t)
    {
        if (!t.Class.Small || Data.Params.CoverGuns == 0) return false;
        int guns = 0;
        foreach (var b in t.Class.Batteries) guns += SpaceDamage.ShellsLeft(b.Shells, t.Hits(SpaceSystem.Weapons));
        return guns < Data.Params.CoverGuns;
    }

    /// <summary>It is open to squadrons: none of its guns hurts a shield, and too few CIWS guns reach it. What this side knows; null = the truth.</summary>
    private bool Uncovered(SpaceShip t, int? side) => t.Squadron == null && t.Class.Small && Data.Params.CoverGuns > 0 && Cover(t, side) < Data.Params.CoverGuns;

    /// <summary>The shield that these shells meet: none when squadrons fire at a ship that nobody covers.</summary>
    private long ShieldAgainst(SpaceShip by, SpaceShip t, int? side = null) => by.Squadron != null && t.Shield > 0 && Uncovered(t, side) ? 0 : t.Shield;
}
