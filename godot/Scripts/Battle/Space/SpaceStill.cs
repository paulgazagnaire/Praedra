using System.Globalization;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// One still of the new space battle for review: `-- --space-still FILE.png [view=fight|close|field] [step=1..7] [turn=DEGREES] [time=SECONDS] [off=gas,dots,specks,shadows,glow,edges,firelight] [sharp=0.75]`.
/// fight and close with the four ships (step 4 to 6) show the very moment of the two target pictures, from their camera.
/// </summary>
public partial class SpaceStill : Control
{
    public string Path; SpaceScene _s; int _frame; bool _frozen;
    static string Opt(string k, string d) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(k + "="))?[(k.Length + 1)..] ?? d;
    static float F(string k, float d) => float.Parse(Opt(k, d.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); string view = Opt("view", "fight"); int step = (int)F("step", 6); var off = Opt("off", "").Split(',');
        AddChild(_s = new SpaceScene()); var clock = Time.GetTicksMsec(); _s.Build(view == "close"); GD.Print("built in " + (Time.GetTicksMsec() - clock) + " ms");
        _s.Across = view == "close" ? 4200 : view == "field" ? 0 : 10000; _s.Turn = F("turn", 0); _frozen = step < 7; _s.Now = F("time", 30.9f);
        GD.Print(_s.Measured());
        _s.Set(new SpaceParts(step, !off.Contains("gas"), !off.Contains("dots"), !off.Contains("specks"), !off.Contains("shadows"), !off.Contains("glow"), !off.Contains("edges"), !off.Contains("firelight"), F("sharp", 1)));
    }

    public override void _Process(double delta)
    {
        _s.Advance(0, _frozen); if (++_frame < 6) return;
        var im = GetViewport().GetTexture().GetImage(); im.SavePng(Path); GD.Print("Saved " + Path + " " + im.GetWidth() + "x" + im.GetHeight() + ", " + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) + " triangles, "
            + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame) + " draws, " + _s.Fx.Count + " pieces of fire"); GetTree().Quit(); SetProcess(false);
    }
}
