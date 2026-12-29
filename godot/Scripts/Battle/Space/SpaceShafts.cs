using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Dust in the air between the ships and the gas, in which the sun draws shafts and every rock a dark lane. For a place's <see cref="SpaceMap.More"/>: root.AddChild(new SpaceShafts(seen, ...)).</summary>
public sealed partial class SpaceShafts : MeshInstance3D
{
    public SpaceShafts() { }
    /// <summary>lit: the dust in the sun, as light; thick: 0 to 1; high: metres over the ships' height where it begins; lanes: how much it gathers in lanes, 0 to 1; wide: about how many metres from one lane to the next; stretch: how fine they are along the sun's way beside across it, small is long rays; few: 1 leaves only a sheaf of them here and there, with dark between; bank: the dust lies on one side only, metres from the middle across the sun's way (to the right of somebody who has the sun in his back is below 0): all of it before the first, none behind the second; low: how much of it is left for a camera that looks low from the side.</summary>
    public SpaceShafts(SpaceSeen seen, Vector3 lit, float thick, float high = 130, float lanes = 0.5f, float wide = 1800, float stretch = 0.13f, float few = 0, (float All, float None)? bank = null, float low = 1, float feet = 0)
    {
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("space_shafts") }; seen.Dress(m); m.Put("lit_ink", lit); m.Put("thick", thick); m.Put("top", high / SpaceLook.Unit);
        m.Put("lanes", lanes); m.Put("lengthwise", stretch); m.Put("few", few); m.Put("low", low); m.Put("fine", SpaceLook.Unit / wide / 6); m.Put("reach", seen.Radius * 1.5f / SpaceLook.Unit); if (bank is var (all, none)) m.Put("bank", new Vector2(all, none) * (seen.Wide ? SpaceMap.WidePlaces : 1) / SpaceLook.Unit);
        Mesh = new PlaneMesh { Size = new Vector2(160000, 160000), SubdivideDepth = 16, SubdivideWidth = 16 }; Position = new Vector3(0, -170, 0); MaterialOverride = SpaceDots.Lay(this, seen, m, -60, feet); CastShadow = ShadowCastingSetting.Off; IgnoreOcclusionCulling = true;
    }
}
