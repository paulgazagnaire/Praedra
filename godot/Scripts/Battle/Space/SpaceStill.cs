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
/// log=FILE: the battle of a log of the rules engine (`sim space run --log`) at time=SECONDS. film=N: N pictures from there, pace=SECONDS (a thirtieth) apart, one after the other as raw RGB into FILE (give it a pipe to a
/// film maker); into FILE.csv: no pictures, but where every ship stands in them (picture, ship, metres east, metres north, degrees of its nose, degrees of its lean). times=SECONDS,SECONDS,...: the same with one picture for each of these moments. across=METRES look=X,Z (metres, east and south) follow=SHIP[,SHARE,SHIP] (the camera goes with a ship, or with the place that share of the way to a second one) paint=2: with the engines' flames. paint=3: only the thick cloud, white.
/// slant=89.9: straight from above. hit=SECONDS: how old the hit on the Rake is in the target pictures' moment; with film=N it grows older; look=hit: straight at it.
/// outlines=FILE.csv: no picture, but where every rock cuts the height of the ships, and in FILE.json how it is drawn.
/// fight and close with the four ships (step 4 to 6) show the very moment of the two target pictures, from their camera.
/// </summary>
public partial class SpaceStill : Control
{
    public string Path; SpaceScene _s; int _frame, _shot, _measure; ulong _from, _last, _fastest; bool _frozen, _sweeping; readonly List<(string view, float turn, string file)> _shots = new(); int _film; System.IO.Stream _out; (SpaceShip, float, SpaceShip)? _follow; float _across, _pace, _start, _hit; float[] _times; bool _atHit;
    static string Opt(string k, string d) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(k + "="))?[(k.Length + 1)..] ?? d;
    static float F(string k, float d) => float.Parse(Opt(k, d.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
    const float SlowTurn = 6f / 30; // degrees a picture

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); var views = Opt("view", "fight").Split(','); var turns = Opt("turn", "0").Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray(); int step = (int)F("step", 6), sweep = (int)F("sweep", 0); var off = Opt("off", "").Split(','); _measure = (int)F("measure", 0); _sweeping = sweep > 0;
        string stem = Path.EndsWith(".png") ? Path[..^4] : Path; bool many = views.Length * turns.Length > 1;
        foreach (string v in views) foreach (float t in turns) if (sweep > 0) for (int i = 0; i < sweep; i++) _shots.Add((v, t + i * SlowTurn, $"{stem}-{i:000}.png")); else _shots.Add((v, t, many ? $"{stem}-{v}-{t:0}.png" : stem + ".png"));
        AddChild(_s = new SpaceScene()); var clock = Time.GetTicksMsec(); if (Opt("log", "") is { Length: > 0 } log) _s.Build(SpaceLog.Read(log)); else _s.Build(views[0] == "close"); GD.Print("built in " + (Time.GetTicksMsec() - clock) + " ms");
        if (Opt("outlines", "") is { Length: > 0 } outlines) { System.IO.File.WriteAllText(outlines, _s.Outlines()); System.IO.File.WriteAllText(System.IO.Path.ChangeExtension(outlines, "json"), _s.Looks()); GetTree().Quit(); SetProcess(false); return; }
        _frozen = step < 7; _s.Now = F("time", 30.9f); GD.Print(_s.Measured());
        _s.Set(new SpaceParts(step, !off.Contains("gas"), !off.Contains("dots"), !off.Contains("specks"), !off.Contains("shadows"), !off.Contains("glow"), !off.Contains("edges"), !off.Contains("firelight"), F("sharp", 1)));
        if (off.Contains("ships")) _s.MakeBare();
        if (Opt("paint", "") is { Length: > 0 } paint) if (paint == "3") _s.PaintCloud(); else _s.Paint(paint == "2");
        _across = F("across", 0); _s.CutFrom = F("of", 0); _s.Slant = F("slant", SpaceLook.Slant); _pace = F("pace", 1 / 30f); _s.HitAge = _hit = F("hit", 0.3f); _start = _s.Now; _atHit = Opt("look", "") == "hit"; if (Opt("look", "") is { Length: > 0 } look && !_atHit) { var l = look.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray(); _s.Look = new Vector3(l[0], 0, l[1]); }
        if (Opt("follow", "") is { Length: > 0 } follow) { var p = follow.Split(','); SpaceShip Ship(string n) => _s.Ships.First(q => q.Kind.Name == n); _follow = (Ship(p[0]), p.Length > 2 ? float.Parse(p[1], CultureInfo.InvariantCulture) : 0, p.Length > 2 ? Ship(p[2]) : null); }
        if (Opt("times", "") is { Length: > 0 } times) _times = times.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        if ((_film = _times?.Length ?? (int)F("film", 0)) > 0) _out = new System.IO.FileStream(Path, System.IO.FileMode.OpenOrCreate, System.IO.FileAccess.Write);
    }

    void Show(int shot, float dt)
    {
        var (view, turn, _) = _shots[shot]; _s.Across = _across > 0 ? _across : view == "close" ? 4200 : view == "field" ? 0 : 10000; _s.Turn = turn;
        if (_follow is var (a, share, b)) { Vector3 At(SpaceShip s) => s.Flight?.Place(_s.Now + dt) ?? s.Home; _s.Look = b == null ? At(a) : At(a).Lerp(At(b), share); }
        _s.Advance(dt, _frozen);
    }
    void Stand(int picture)
    {
        foreach (var s in _s.Ships)
        {
            var b = s.Node.GlobalBasis.Orthonormalized(); var bow = -b.Z; float lean = Mathf.RadToDeg(Mathf.Atan2(-b.X.Y, b.Y.Y));
            _out.Write(System.Text.Encoding.ASCII.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{picture},{s.Kind.Name},{s.Node.GlobalPosition.X:0.000},{-s.Node.GlobalPosition.Z:0.000},{Mathf.RadToDeg(Mathf.Atan2(bow.X, -bow.Z)):0.0000},{lean:0.0000}\n")));
        }
    }
    void Save(int shot) { var im = GetViewport().GetTexture().GetImage(); im.SavePng(_shots[shot].file); if (!_sweeping) GD.Print("Saved " + _shots[shot].file + " " + im.GetWidth() + "x" + im.GetHeight() + ", " + Counts() + ", names: " + _s.NamesOver()); }

    public override void _Process(double delta)
    {
        if (_film > 0)
        {
            if (_frame > 5) { if (Path.EndsWith(".csv")) Stand(_frame - 6); else { var im = GetViewport().GetTexture().GetImage(); im.Convert(Image.Format.Rgb8); _out.Write(im.GetData()); } if (_frame - 5 >= _film) { _out.Dispose(); GetTree().Quit(); SetProcess(false); return; } }
            int n = Math.Max(0, _frame - 5); float dt = n > 0 ? _pace : 0; _s.Now = (float)(_start + (double)_pace * n) - dt; if (_times != null) { dt = 0; _s.Now = _times[Math.Min(n, _times.Length - 1)]; } // counted, not added up: after minutes a sum would be off
            _s.HitAge = _hit + (float)((double)_pace * n); if (_atHit) _s.Look = _s.HitAt; Show(0, dt); _frame++; return;
        }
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
