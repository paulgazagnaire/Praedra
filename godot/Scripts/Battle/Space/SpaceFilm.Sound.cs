using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of what one hears (order 131): `-- --space-trial sound setup=what-the-hand-left led=1 from=60 for=60 fps=60 [only=mix] [draw=1] [table=FILE.csv] [shots=DIR]`, by the script on both sides. Every shot of a heavy gun whose flash the picture shows is heard in that same picture, once;
// nobody's shot is heard; the pause, "off" and the key are silent. With `--fixed-fps 60 --write-movie DIR/x.png` before the `--` Godot writes the whole mix into DIR/x.wav, and tools/space-sounds/measure.py lays the table over it.
public partial class SpaceFilm
{
    IEnumerable<int> Sounded()
    {
        if (Opt("draw", "0") == "1") Draws(true); var s = _c.Sounds; var heard = s.Heard = new(); var flashes = new Dictionary<int, float>(); var rows = new List<string> { "seconds,event,ship,at,how,loud,pitch,pan" }; int told = 0; _c.Scene.Drawn = new(); double most = 0, all = 0; int pictures = 0;
        void Keep() { for (; told < heard.Count; told++) { var h = heard[told]; rows.Add(string.Create(CultureInfo.InvariantCulture, $"{(Engine.GetProcessFrames() - 1) * Dt:0.0000},{h.Event},{h.Who},{h.At:0.0},{h.How},{h.Loud:0.0},{h.Pitch:0.000},{h.Pan:0.00}")); } }
        IEnumerable<int> Pass(float seconds) { foreach (int i in Wait(seconds)) { yield return i; Keep(); foreach (var d in _c.Scene.Drawn.Where(d => d.What == "flash")) flashes.TryAdd(d.Shot, _c.Clock); _c.Scene.Drawn.Clear(); pictures++; all += s.Took; most = Math.Max(most, s.Took); } }
        foreach (int i in Pass(1)) yield return i; Check("every file of the table is there", s.Missing.Count == 0, string.Join(" ", s.Missing)); Check("before the start it is silent", heard.Count == 0 && s.Sounding == 0, $"{heard.Count} heard"); float began = _c.Clock; if (_c.Paused) Hit(Key.Space); foreach (int i in Pass(F("for", 60))) yield return i; float ended = _c.Clock;
        var shots = _c.Log.Shots.Concat(_c.Log.WingShots).Where(q => q.Gun == SpaceLog.Gun.Heavy && q.From >= 0 && q.Fired > began && q.Fired <= ended - 0.05f).ToArray(); var fires = heard.Where(h => h.Event == "heavy fires" && h.At > began).ToArray(); int seconds = shots.Length == 0 ? 0 : shots.GroupBy(q => (int)q.Fired).Max(g => g.Count());
        GD.Print($"     {shots.Length} heavy turns in {ended - began:0} s, at most {seconds} in a second: {fires.Count(h => h.How == "plays")} sounds, {fires.Count(h => h.How == "lifts")} more in the same blow, {fires.Count(h => h.How == "dropped")} dropped; {_c.Log.Shots.Concat(_c.Log.WingShots).Count(q => q.Gun == SpaceLog.Gun.Heavy && q.From < 0 && q.Fired > began)} by nobody one sees. In a picture {all / Math.Max(1, pictures):0.000} ms, at most {most:0.00} ms");
        GD.Print("     heavy turns in every ten seconds from the first on: " + string.Join(" ", _c.Log.Shots.Concat(_c.Log.WingShots).Where(q => q.Gun == SpaceLog.Gun.Heavy && q.From >= 0).GroupBy(q => (int)q.Fired / 10).OrderBy(g => g.Key).Select(g => $"{g.Key * 10}:{g.Count()}")));
        Check("there is something to hear", shots.Length > 5, $"{shots.Length} shots"); foreach (var g in shots.GroupBy(q => (q.From, Tick: Mathf.RoundToInt(q.Fired * 10)))) { var mine = fires.Where(h => h.Who == g.Key.From && Mathf.RoundToInt(h.At * 10) == g.Key.Tick).ToArray(); Check("every heavy shot is heard once", mine.Length == g.Count() && mine.All(h => h.How != "dropped"), $"ship {g.Key.From} at {g.Key.Tick / 10f}: {g.Count()} turns, {string.Join(" ", mine.Select(h => h.How))}"); foreach (var q in g) if (flashes.TryGetValue(q.N, out float lit) && mine.Length > 0) Check("in the picture of its flash", Math.Abs(mine[0].Now - lit) <= Dt * 1.01f, $"shot {q.N}: flash {lit:0.000}, sound {mine[0].Now:0.000}"); }
        Check("nothing from before the first picture is heard", heard.All(h => h.At > began - Dt), $"{heard.Count(h => h.At <= began - Dt)} of {heard.Count}"); Check("nobody's shot is not heard", fires.All(h => h.Who >= 0), ""); var played = fires.Where(h => h.How == "plays").ToArray(); if (played.Length > 0) Check("none is too soft to be heard, wherever it is", played.Min(h => h.Loud) > -SpaceSounds.Least - 0.01f, $"{played.Min(h => h.Loud):0.0} dB"); for (int i = 1; i < played.Length; i++) Check("never twice the same", Math.Abs(played[i].Pitch / played[i - 1].Pitch - 1) > 0.02f || played[i].Who != played[i - 1].Who, $"{played[i].Pitch} after {played[i - 1].Pitch}");
        if (Opt("only", "") == "mix") { Write(); yield break; }
        // the pause
        while (s.Sounding == 0 && _now < 900) foreach (int i in Pass(Dt)) yield return i; int before = heard.Count; Hit(Key.Space); foreach (int i in Pass(0.3f)) yield return i; Check("in the pause it is silent after 0.3 s", _c.Paused && s.Sounding == 0, $"{s.Sounding} voices"); before = heard.Count; foreach (int i in Pass(1.5f)) yield return i; Check("and nothing new begins", heard.Count == before && s.Sounding == 0, $"{heard.Count - before} new"); Hit(Key.Space);
        // the key; the hand rests in an empty corner
        foreach (int i in Go(() => Size * new Vector2(0.75f, 0.3f), 0.3f)) yield return i;
        foreach (int i in Pass(5)) yield return i; Check("it goes on after the pause", heard.Count > before, "nothing"); Hit(Key.M); foreach (int i in Pass(0.3f)) yield return i; if (Opt("shots", "") is { Length: > 0 } to) { Draws(true); for (int i = 0; i < 3; i++) yield return 0; GetViewport().GetTexture().GetImage().SavePng($"{to}/key.png"); Draws(false); } Check("M turns it off", SpaceSounds.Choice == 0 && s.Sounding == 0, $"{SpaceSounds.Choice}, {s.Sounding} voices"); before = heard.Count; foreach (int i in Pass(6)) yield return i; Check("off is off", heard.Count == before && s.Sounding == 0, $"{heard.Count - before} heard"); Hit(Key.M); foreach (int i in Pass(6)) yield return i; Check("M turns it on again", SpaceSounds.Choice == 2 && heard.Count > before, $"{SpaceSounds.Choice}");
        Write(); void Write() { if (Opt("table", "") is { Length: > 0 } table) System.IO.File.WriteAllLines(table, rows); }
        // the page
        if (Opt("shots", "") is { Length: > 0 } dir) { Hit(Key.Escape); Hit(Key.Escape); foreach (int i in Wait(0.3f)) yield return i; if (!_c.Reading) _c.ToggleControls(); Draws(true); for (int i = 0; i < 4; i++) yield return 0; GetViewport().GetTexture().GetImage().SavePng($"{dir}/page.png"); }
    }
}
