using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Stills of the new space battle for review: `-- --space-still FILE.png [view=fight|close|field] [turn=DEGREES] [step=1..7] [time=SECONDS] [off=gas,dots,specks,shadows,glow,edges,firelight,veils,ships,bursts,lamps] [paint=1: only the hulls, in flat colours, for measuring] [sharp=0.75]`.
/// Several views or turns with commas (fight and field share a scene, close has one of its own) make several stills, FILE-view-turn.png. sweep=N: N pictures a thirtieth of a second apart while the camera
/// turns slowly from there (check L13); move=slide,X,Z: it slides so many metres east and south instead, move=zoom,FROM,TO: it goes from so many metres across to so many (mark P11). pace=N: as the battle draws once it had to go N steps down to stay smooth (1 clouds, 2 sky, haze and dust, 3 smoke; SpacePace). measure=N: nothing is saved; it prints how long a picture takes over N of them, on average and the fastest one (the machine's other work disturbs that least).
/// log=FILE: the battle of a log of the rules engine (`sim space run --log`) at time=SECONDS. film=N: N pictures from there, pace=SECONDS (a thirtieth) apart, one after the other as raw RGB into FILE (give it a pipe to a
/// film maker); into FILE.csv: no pictures, but where every ship stands in them (picture, ship, metres east, metres north, degrees of its nose, degrees of its lean). times=SECONDS,SECONDS,...: the same with one picture for each of these moments. across=METRES look=X,Z (metres, east and south) follow=SHIP[,SHARE,SHIP] (the camera goes with a ship, or with the place that share of the way to a second one) paint=2: with the engines' flames. paint=3: only the thick cloud, white.
/// slant=89.9: straight from above. hit=SECONDS: how old the hit on the Rake is in the target pictures' moment; with film=N it grows older; look=hit: straight at it.
/// slide=FROM,TO: with follow=SHIP,SHARE,SHIP the camera starts at the first ship and slides to its place between the two from this second of the film to that one. nearer=FROM,TO,METRES: it moves in to so many metres across. south=FROM,TO,METRES: it moves its aim so far south; more such threes: and later so far.
/// lead=whole: the camera finds its own way through the film (SpaceDirector): the whole field first, then to where most happens. lower=600: it looks so many metres farther south at first and drifts back.
/// sheet=all: every class by itself (see Sheet).
/// events=FILE.csv: beside a film, what each of its pictures shows of the log's events, for the count; twice=guns: every moment twice, the second time without the guns. shot=N: no other shot than this one.
/// stops=Nest,1500,0.9;#4,1200,250;...: one picture for each, raw RGB one after the other as with film: at that ship (by its class or its number), so many metres across, at that second of the log.
/// live=1: the log is read only up to the moment of the picture, so that it knows no more than a battle that is being fought (one moment a run). Use it for everything that depends on when a ship is hurt, broken, dying, gone or out of sight.
/// lame=Mandate,400,1;Mandate,402,2: engine hits that are not in the log, to look at what they do.
/// field=Subpoena,20,60: a field that lets nobody leave, on from second 20 to 60; beam=Edict,Rake,30: a Hold beam that reaches out at 30 and holds from 33; both not in the log, to look at them.
/// lamps=all: lights on the Writ and the Wasp too, which have none in the game yet.
/// map=ID [wide=1]: one of the places (SpaceMap) with the four ships of the target picture; off=ships without them; wrecks=Ark:0:100:200:100,...: with old wrecks, as the rules write them (order 108). outlines=ID: no picture, but its ground file for the rules is written from what is drawn (to=FILE: there).
/// over=Charter: the place over a system of the map, with that system's planet. over=Charter@night;Ardlinn;...: one after the other, each at its place (or at map), FILE-Charter.png.
/// lies=180: the place turned to the right by so much, as its system has it (0, 90, 180, 270), and the camera on the player's side; over=Agnaar@night@90;...: each its own, FILE-Agnaar-90.png. turn= is counted from there.
/// turns=ID: no picture, but whether every stone of the rules is where the player sees it, however the place is turned (SpaceTurnCheck).
/// outlines=FILE.csv: no picture, but where every rock cuts the height of the ships, and in FILE.json how it is drawn.
/// fight and close with the four ships (step 4 to 6) show the very moment of the two target pictures, from their camera.
/// </summary>
public partial class SpaceStill : Control
{
    public string Path; SpaceScene _s; int _frame, _shot, _measure; ulong _from, _last, _fastest; bool _frozen, _sweeping; readonly List<(string view, float turn, string file)> _shots = new(); int _film; System.IO.Stream _out; (SpaceShip, float, SpaceShip)? _follow; bool _twice; SpaceDirector _lead; Vector3 _slideFrom; float _leadFrom; float[] _slide, _nearer, _south; float _across, _pace, _start, _hit; float[] _times; (SpaceShip Ship, float Across)[] _stops; bool _atHit;
    static string Opt(string k, string d) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(k + "="))?[(k.Length + 1)..] ?? d;
    static float F(string k, float d) => float.Parse(Opt(k, d.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
    const float SlowTurn = 6f / 30; // degrees a picture

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); var views = Opt("view", "fight").Split(','); var turns = Opt("turn", "0").Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray(); int step = (int)F("step", 6), sweep = (int)F("sweep", 0); var off = Opt("off", "").Split(','); _measure = (int)F("measure", 0); _sweeping = sweep > 0;
        string stem = Path.EndsWith(".png") ? Path[..^4] : Path; bool many = views.Length * turns.Length > 1;
        foreach (string v in views) foreach (float t in turns) if (sweep > 0) for (int i = 0; i < sweep; i++) _shots.Add((v, t + i * SlowTurn, $"{stem}-{i:000}.png")); else _shots.Add((v, t, many ? $"{stem}-{v}-{t:0}.png" : stem + ".png"));
        if (Opt("outlines", "") is { Length: > 0 } id && !id.EndsWith(".csv")) { GD.Print(SpaceGroundFile.Write(SpaceMap.Of(id), Opt("to", null))); GetTree().Quit(); SetProcess(false); return; }
        if (KnowsTooMuch()) { GD.PrintErr("live=1 draws one moment a run: one stop, one of times=, or time=SECONDS. No film, no sweep."); GetTree().Quit(2); SetProcess(false); return; }
        if (Opt("rims", "") is { Length: > 0 } rims) // order 216: rims=ID,ID or rims=all, deep=M, to=FILE
        {
            string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"), design = System.IO.Path.Combine(data, "design"); var rules = Praedra.Core.SpaceBattle.SpaceData.Load(data); var screen = SpaceScreen.Load(design); var rows = new List<string> { "place,rock,x_m,y_m,radius_m" };
            foreach (string place in rims == "all" ? Praedra.Core.SpaceBattle.SpaceGround.All(design).Select(g => g.Id).ToArray() : rims.Split(',')) { var (more, said) = SpaceGroundFile.Rims(place, design, rules, screen, (int)F("deep", 100), F("count", 0) > 0); rows.AddRange(more); GD.Print("     " + said); }
            if (Opt("to", "") is { Length: > 0 } file) System.IO.File.WriteAllText(file, string.Join("\n", rows) + "\n"); GetTree().Quit(); SetProcess(false); return;
        }
        if (Opt("turns", "") is { Length: > 0 } turned) { GetTree().Quit(SpaceTurnCheck.All(turned) ? 0 : 1); SetProcess(false); return; }
        if (Opt("over", "") is { Length: > 0 } over && over.Contains(';')) { _overs = over.Split(';', StringSplitOptions.RemoveEmptyEntries); _views = (views, turns, stem); Next(); return; }
        SpaceShipSize.ForFilm((int)F("size", SpaceShipSize.Locked)); SpaceLamps.On = !off.Contains("lamps"); SpaceVeils.On = !off.Contains("veils"); SpaceLamps.All = Opt("lamps", "") == "all"; AddChild(_s = new SpaceScene()); var clock = Time.GetTicksMsec(); if (Opt("log", "") is { Length: > 0 } log) { var read = SpaceLog.Read(log, Knows()); foreach (var f in Opt("field", "").Split(';', StringSplitOptions.RemoveEmptyEntries)) { var h = f.Split(','); int who = Array.FindIndex(read.Ships, q => q.Class == h[0]); for (int k = 1; k < h.Length; k++) read.Fields.Add((float.Parse(h[k], CultureInfo.InvariantCulture), who, k % 2 == 1)); } foreach (var b in Opt("beam", "").Split(';', StringSplitOptions.RemoveEmptyEntries)) { var h = b.Split(','); int Who(string c) => Array.FindIndex(read.Ships, q => q.Class == c); float at = float.Parse(h[2], CultureInfo.InvariantCulture); read.Beams.Add((at, Who(h[0]), Who(h[1]), SpaceLog.Grip.Reaches)); read.Beams.Add((at + 3, Who(h[0]), Who(h[1]), SpaceLog.Grip.Holds)); } foreach (var hit in Opt("lame", "").Split(';', StringSplitOptions.RemoveEmptyEntries)) { var h = hit.Split(','); read.Engines.Add((float.Parse(h[1], CultureInfo.InvariantCulture), Array.FindIndex(read.Ships, q => q.Class == h[0]), int.Parse(h[2]))); } _s.Build(read); _lies = SpaceLog.Lies; } else if (Opt("sheet", "") is { Length: > 0 } sheet) Sheet(stem, sheet == "all" ? [.. SpaceShips.All] : sheet.Split(',')); else if (Opt("map", "") is { Length: > 0 } map) _s.Build(map, Opt("wide", "0") == "1", Opt("over", null), _lies = (int)F("lies", 0), Opt("wrecks", null)); else _s.Build(views[0] == "close"); GD.Print("built in " + (Time.GetTicksMsec() - clock) + " ms");
        if (Opt("outlines", "") is { Length: > 0 } outlines) { System.IO.File.WriteAllText(outlines, _s.Outlines()); System.IO.File.WriteAllText(System.IO.Path.ChangeExtension(outlines, "json"), _s.Looks()); GetTree().Quit(); SetProcess(false); return; }
        _frozen = step < 7; _s.Now = F("time", 30.9f); if (Opt("map", "") == "") GD.Print(_s.Measured());
        _s.Set(new SpaceParts(step, !off.Contains("gas"), !off.Contains("dots"), !off.Contains("specks"), !off.Contains("shadows"), !off.Contains("glow"), !off.Contains("edges"), !off.Contains("firelight"), F("sharp", 1)));
        if ((int)F("pace", 0) is > 0 and var simpler) _s.Simpler(simpler); if (off.Contains("ships")) _s.MakeBare(); if (off.Contains("bursts")) _s.Bursts.Visible = false;
        if (Opt("paint", "") is { Length: > 0 } paint) if (paint == "3") _s.PaintCloud(); else _s.Paint(paint == "2");
        if (Opt("sheet", "") != "" && F("swing", 0) is > 0 and var swing) _s.Swing(swing);
        _across = F("across", 0); _s.CutFrom = F("of", 0); _s.Slant = F("slant", SpaceLook.Slant); _pace = F("pace", 1 / 30f); _s.HitAge = _hit = F("hit", 0.3f); _start = _s.Now; _atHit = Opt("look", "") == "hit"; if (Opt("look", "") is { Length: > 0 } look && !_atHit) { var l = look.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray(); _s.Look = new Vector3(l[0], 0, l[1]); }
        if (Opt("follow", "") is { Length: > 0 } follow) { var p = follow.Split(','); SpaceShip Ship(string n) => _s.Ships.First(q => q.Kind.Name == n); _follow = (Ship(p[0]), p.Length > 2 ? float.Parse(p[1], CultureInfo.InvariantCulture) : 0, p.Length > 2 ? Ship(p[2]) : null); }
        if (Opt("times", "") is { Length: > 0 } times) _times = times.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        if (Opt("stops", "") is { Length: > 0 } stops) { var each = stops.Split(';').Select(v => v.Split(',')).ToArray(); _stops = each.Select(v => (_s.Ships.First(q => q.Kind.Name == v[0] || "#" + q.Index == v[0]), float.Parse(v[1], CultureInfo.InvariantCulture))).ToArray(); _times = each.Select(v => float.Parse(v[2], CultureInfo.InvariantCulture)).ToArray(); }
        if (Opt("events", "") is { Length: > 0 } events) { _events = new System.IO.StreamWriter(events); _s.Drawn = new(); } _twice = Opt("twice", "") == "guns"; _s.OnlyShot = (int)F("shot", 0);
        _leadFrom = F("leadfrom", _start); float[] Three(string n) => Opt(n, "") is { Length: > 0 } v ? v.Split(',').Select(q => float.Parse(q, CultureInfo.InvariantCulture)).ToArray() : null; _slide = Three("slide"); _nearer = Three("nearer"); _south = Three("south");
        if (Opt("lead", "") == "whole") { _s.Turn = turns[0] + _lies; _lead = new SpaceDirector(_s.Log, _s.Ships.Select(q => q.Flight).ToArray(), _leadFrom, F("leadlong", F("film", 0) * _pace), _s.WholeView()) { Lower = F("lower", 0) }; GD.Print("camera: " + _lead); }
        _film = _times == null ? (int)F("film", 0) : _times.Length * (_twice ? 2 : 1); if (_film > 0) _out = new System.IO.FileStream(Path, System.IO.FileMode.OpenOrCreate, System.IO.FileAccess.Write);
    }

    /// <summary>live=1: up to where the log may be read, the moment of the picture. A battle that is being fought does not know yet who will be hurt, broken or gone; a whole log does, and hides mistakes with that.</summary>
    static float Knows() => Opt("live", "0") != "1" ? float.PositiveInfinity : Opt("stops", "") is { Length: > 0 } stops ? float.Parse(stops.Split(',')[2], CultureInfo.InvariantCulture) : Opt("times", "") is { Length: > 0 } times ? float.Parse(times, CultureInfo.InvariantCulture) : F("time", 30.9f);
    /// <summary>With live=1 one moment a run: a later one would tell the first what is going to happen.</summary>
    static bool KnowsTooMuch() => Opt("live", "0") == "1" && (Opt("stops", "").Contains(';') || Opt("times", "").Contains(',') || F("film", 0) > 0 || F("sweep", 0) > 0);

    int _lies; string[] _overs; int _overAt; (string[] Views, float[] Turns, string Stem) _views;
    /// <summary>The next one of over=...;...</summary>
    bool Next()
    {
        if (_overs == null || _overAt == _overs.Length) return false; var (views, turns, stem) = _views; var p = _overs[_overAt++].Split('@'); if (_s != null) { RemoveChild(_s); _s.QueueFree(); }
        AddChild(_s = new SpaceScene()); _lies = p.Length > 2 ? int.Parse(p[2]) : (int)F("lies", 0); _s.Build(p.Length > 1 ? p[1] : Opt("map", null), Opt("wide", "0") == "1", p[0], _lies); _s.Set(new SpaceParts((int)F("step", 7))); _s.Now = F("time", 30.9f); _s.Slant = F("slant", SpaceLook.Slant); _across = F("across", 0); if (Opt("off", "").Contains("ships")) _s.MakeBare();
        _shots.Clear(); _shot = 0; bool many = views.Length * turns.Length > 1; foreach (string v in views) foreach (float t in turns) _shots.Add((v, t, $"{stem}-{p[0].Replace(' ', '-')}" + (p.Length > 2 ? "-" + p[2] : "") + (many ? $"-{v}-{t:0}.png" : ".png"))); return true;
    }

    /// <summary>sheet=all or sheet=Edict,Ark,...: one picture of each class by itself in the battle's light, FILE-Edict.png, filling part=0.75 of the picture's width; a small ship and a fighter as big as a big one. swing=60: with every turret turned so far.</summary>
    void Sheet(string stem, string[] classes)
    {
        _s.Build(classes); _shots.Clear(); foreach (string c in classes) _shots.Add((c, 0, $"{stem}-{c.Replace(' ', '-')}.png"));
    }

    void Show(int shot, float dt)
    {
        if (Opt("sheet", "") != "") { var one = _s.Ships.First(q => q.Kind.Name == _shots[shot].view); _s.Look = one.Home; _s.Only(one); _s.Across = Math.Max(one.Kind.Length, one.Kind.Size.X * 2.2f) / F("part", 0.8f); _s.Advance(dt, true); return; }
        var (view, turn, _) = _shots[shot]; _s.Across = _across > 0 ? _across : view == "close" ? 4200 : view == "field" ? 0 : 10000; _s.Turn = turn + _lies;
        if (_lead != null) (_s.Look, _s.Across) = _lead.At(_s.Now + dt - _leadFrom);
        if (_follow is var (a, share, b)) { Vector3 At(SpaceShip s) => s.Flight?.Place(_s.Now + dt) ?? s.Home; _s.Look = b == null ? At(a) : At(a).Lerp(At(b), share * Part(_slide)); }
        if (_south != null) { float far = 0; for (int i = 0; i + 2 < _south.Length; i += 3) far = Mathf.Lerp(far, _south[i + 2], Part([_south[i], _south[i + 1]])); _s.Look.Z += far; }
        if (_nearer != null) _s.Across = MathF.Exp(Mathf.Lerp(MathF.Log(_s.Across), MathF.Log(_nearer[2]), Part(_nearer)));
        float Part(float[] when) => when == null ? 1 : SpaceDirector.Soft((_s.Now + dt - _leadFrom - when[0]) / (when[1] - when[0]));
        if (_sweeping && Opt("move", "") is { Length: > 0 } way) // marks P11: the same slow camera, but it slides or comes nearer instead of turning
        {
            var by = way.Split(','); float part = shot / (float)(_shots.Count - 1); _s.Turn = _shots[0].turn;
            if (by[0] == "slide") { if (shot == 0) _slideFrom = _s.Look; _s.Look = _slideFrom + new Vector3(float.Parse(by[1], CultureInfo.InvariantCulture), 0, float.Parse(by[2], CultureInfo.InvariantCulture)) * part; }
            else _s.Across = MathF.Exp(Mathf.Lerp(MathF.Log(float.Parse(by[1], CultureInfo.InvariantCulture)), MathF.Log(float.Parse(by[2], CultureInfo.InvariantCulture)), part));
        }
        _s.Advance(dt, _frozen);
    }
    /// <summary>events=FILE: what every picture shows of the battle's events (picture, second, flash or impact or pass, number of the shot, which of its shells, pixels from the left and from the top).</summary>
    System.IO.StreamWriter _events;
    void Told(int picture)
    {
        var each = (Vector2)GetWindow().Size / GetViewport().GetVisibleRect().Size; // the window may be drawn larger or smaller than the interface counts
        foreach (var (what, shot, shell, at) in _s.Drawn) { var p = _s.Cam.UnprojectPosition(at) * each; _events.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{picture},{_s.Now:0.000},{what},{shot},{shell},{p.X:0.0},{p.Y:0.0}")); }
        foreach (var s in _s.Ships) // how much of every hull in sight lies inside the picture: a film must not cut a ship off for long
        {
            if (!s.Node.Visible) continue; var all = GetViewport().GetVisibleRect(); int inside = 0; for (int i = 0; i < 4; i++) if (all.HasPoint(_s.Cam.UnprojectPosition(s.World(new Vector3((i & 1) - 0.5f, 0, (i >> 1) - 0.5f) * s.Kind.Size)))) inside++;
            _events.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{picture},{_s.Now:0.000},hull,{s.Index},{inside},0,0"));
        }
        _s.Drawn.Clear();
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
            if (_frame > 5) { if (Path.EndsWith(".csv")) Stand(_frame - 6); else { var im = GetViewport().GetTexture().GetImage(); im.Convert(Image.Format.Rgb8); _out.Write(im.GetData()); } if (_frame - 5 >= _film) { _out.Dispose(); _events?.Dispose(); GetTree().Quit(); SetProcess(false); return; } }
            int n = Math.Max(0, _frame - 5); float dt = n > 0 ? _pace : 0; _s.Now = (float)(_start + (double)_pace * n) - dt; if (_twice) { dt = 0; _s.Mute = n % 2 == 1; if (_times == null) _s.Now = (float)(_start + (double)_pace * (n / 2)); } if (_times != null) { dt = 0; int m = Math.Min(_twice ? n / 2 : n, _times.Length - 1); _s.Now = _times[m]; if (_stops != null) { _follow = (_stops[m].Ship, 0, null); _across = _stops[m].Across; } } // counted, not added up: after minutes a sum would be off
            _s.HitAge = _hit + (float)((double)_pace * n); if (_atHit) _s.Look = _s.HitAt; _s.Drawn?.Clear(); Show(0, dt); if (_events != null && (n > 0 || _frame == 5)) Told(_twice ? n / 2 : n); _frame++; return;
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
        _frame = 0; if (++_shot < _shots.Count || Next()) return; GetTree().Quit(); SetProcess(false);
    }

    string Counts() => RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) + " triangles, " + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame) + " draws, " + _s.Fx.Count + " pieces of fire";
}
