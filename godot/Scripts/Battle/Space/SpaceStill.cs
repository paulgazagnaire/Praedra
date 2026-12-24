using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Stills of the new space battle for review: `-- --space-still FILE.png [view=fight|close|field] [turn=DEGREES] [step=1..7] [time=SECONDS] [off=gas,dots,specks,shadows,glow,edges,firelight,ships] [paint=1: only the hulls, in flat colours, for measuring] [sharp=0.75]`.
/// Several views or turns with commas (fight and field share a scene, close has one of its own) make several stills, FILE-view-turn.png. sweep=N: N pictures a thirtieth of a second apart while the camera
/// turns slowly from there (check L13). measure=N: nothing is saved; it prints how long a picture takes over N of them, on average and the fastest one (the machine's other work disturbs that least).
/// fight and close with the four ships (step 4 to 6) show the very moment of the two target pictures, from their camera.
/// </summary>
public partial class SpaceStill : Control
{
    public string Path; SpaceScene _s; int _frame, _shot, _measure; ulong _from, _last, _fastest; bool _frozen, _sweeping; readonly List<(string view, float turn, string file)> _shots = new();
    static string Opt(string k, string d) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(k + "="))?[(k.Length + 1)..] ?? d;
    static float F(string k, float d) => float.Parse(Opt(k, d.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
    const float SlowTurn = 6f / 30; // degrees a picture

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); var views = Opt("view", "fight").Split(','); var turns = Opt("turn", "0").Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray(); int step = (int)F("step", 6), sweep = (int)F("sweep", 0); var off = Opt("off", "").Split(','); _measure = (int)F("measure", 0); _sweeping = sweep > 0;
        string stem = Path.EndsWith(".png") ? Path[..^4] : Path; bool many = views.Length * turns.Length > 1;
        foreach (string v in views) foreach (float t in turns) if (sweep > 0) for (int i = 0; i < sweep; i++) _shots.Add((v, t + i * SlowTurn, $"{stem}-{i:000}.png")); else _shots.Add((v, t, many ? $"{stem}-{v}-{t:0}.png" : stem + ".png"));
        AddChild(_s = new SpaceScene()); var clock = Time.GetTicksMsec(); _s.Build(views[0] == "close"); GD.Print("built in " + (Time.GetTicksMsec() - clock) + " ms");
        _frozen = step < 7; _s.Now = F("time", 30.9f); GD.Print(_s.Measured());
        _s.Set(new SpaceParts(step, !off.Contains("gas"), !off.Contains("dots"), !off.Contains("specks"), !off.Contains("shadows"), !off.Contains("glow"), !off.Contains("edges"), !off.Contains("firelight"), F("sharp", 1)));
        if (off.Contains("ships")) _s.Bare = true;
        if (Opt("paint", "") != "") _s.Paint();
    }

    void Show(int shot, float dt) { var (view, turn, _) = _shots[shot]; _s.Across = view == "close" ? 4200 : view == "field" ? 0 : 10000; _s.Turn = turn; _s.Advance(dt, _frozen); }
    void Save(int shot) { var im = GetViewport().GetTexture().GetImage(); im.SavePng(_shots[shot].file); if (!_sweeping) GD.Print("Saved " + _shots[shot].file + " " + im.GetWidth() + "x" + im.GetHeight() + ", " + Counts() + ", names: " + _s.NamesOver()); }

    public override void _Process(double delta)
    {
        if (_sweeping) // one picture after the other: the last one is finished when the next one starts
        {
            if (_frame > 5) { Save(_shot); _shot++; } if (_shot == _shots.Count) { GetTree().Quit(); SetProcess(false); return; }
            Show(_shot, _frame > 5 ? 1 / 30f : 0); _frame++; return;
        }
        Show(_shot, 0);
        if (_measure > 0)
        {
            int warm = Math.Min(8, _measure); ulong now = Time.GetTicksUsec(); if (_frame == warm) { _from = now; _fastest = ulong.MaxValue; } else if (_frame > warm) _fastest = Math.Min(_fastest, now - _last);
            _last = now; if (_frame++ < warm + _measure) return; GD.Print($"{_shots[_shot].view} {_shots[_shot].turn:0}: {(now - _from) / 1000.0 / _measure:0.0} ms a picture, fastest {_fastest / 1000.0:0.0}, {Counts()}");
        }
        else { if (++_frame < (_shot == 0 ? 6 : 3)) return; Save(_shot); }
        _frame = 0; if (++_shot < _shots.Count) return; GetTree().Quit(); SetProcess(false);
    }

    string Counts() => RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) + " triangles, " + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame) + " draws, " + _s.Fx.Count + " pieces of fire";
}
