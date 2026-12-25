using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Dust in the air between the ships and the gas, in which the sun draws shafts and every rock a dark lane. For a place's <see cref="SpaceMap.More"/>: root.AddChild(new SpaceShafts(seen, ...)).</summary>
public sealed partial class SpaceShafts : MeshInstance3D
{
    public SpaceShafts() { }
    /// <summary>lit: the dust in the sun, as light; thick: 0 to 1; high: metres over the ships' height where it begins; lanes: how much it gathers in lanes, 0 to 1; wide: about how many metres from one lane to the next; stretch: how fine they are along the sun's way beside across it, small is long rays; few: 1 leaves only a sheaf of them here and there, with dark between.</summary>
    public SpaceShafts(SpaceSeen seen, Vector3 lit, float thick, float high = 130, float lanes = 0.5f, float wide = 1800, float stretch = 0.13f, float few = 0)
    {
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("space_shafts") }; seen.Dress(m); m.SetShaderParameter("lit_ink", lit); m.SetShaderParameter("thick", thick); m.SetShaderParameter("top", high / SpaceLook.Unit);
        m.SetShaderParameter("lanes", lanes); m.SetShaderParameter("lengthwise", stretch); m.SetShaderParameter("few", few); m.SetShaderParameter("fine", SpaceLook.Unit / wide / 6); m.SetShaderParameter("reach", seen.Radius * 1.5f / SpaceLook.Unit);
        Mesh = new PlaneMesh { Size = new Vector2(160000, 160000), SubdivideDepth = 16, SubdivideWidth = 16 }; Position = new Vector3(0, -170, 0); MaterialOverride = SpaceDots.Lay(this, seen, m, -60); CastShadow = ShadowCastingSetting.Off; IgnoreOcclusionCulling = true;
    }
}
