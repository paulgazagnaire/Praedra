using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Dust in the air between the ships and the gas, in which the sun draws shafts and every rock a dark lane. For a place's <see cref="SpaceMap.More"/>: root.AddChild(new SpaceShafts(seen, ...)).</summary>
public sealed partial class SpaceShafts : MeshInstance3D
{
    public SpaceShafts() { }
    /// <summary>lit: the dust in the sun, as light; thick: 0 to 1; high: metres over the ships' height where it begins; lanes: how much it gathers in lanes, 0 to 1; wide: about how many metres from one lane to the next.</summary>
    public SpaceShafts(SpaceSeen seen, Vector3 lit, float thick, float high = 130, float lanes = 0.5f, float wide = 1800)
    {
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("space_shafts_view") }; seen.Dress(m); m.SetShaderParameter("lit_ink", lit); m.SetShaderParameter("thick", thick); m.SetShaderParameter("top", high / SpaceLook.Unit);
        m.SetShaderParameter("lanes", lanes); m.SetShaderParameter("fine", SpaceLook.Unit / wide / 6); m.SetShaderParameter("reach", seen.Radius * 1.5f / SpaceLook.Unit);
        var dots = new SpaceDots(seen, m); AddChild(dots); var lay = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("space_shafts"), RenderPriority = -60 }); lay.SetShaderParameter("seen", dots.GetTexture());
        Mesh = new PlaneMesh { Size = new Vector2(160000, 160000), SubdivideDepth = 16, SubdivideWidth = 16 }; Position = new Vector3(0, -170, 0); MaterialOverride = lay; CastShadow = ShadowCastingSetting.Off; IgnoreOcclusionCulling = true;
    }
}
