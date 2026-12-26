using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// The checks of order 151, how light a battle runs: --space-trial speed [shots=DIR]
public partial class SpaceFilm
{
    IEnumerable<int> Speeds()
    {
        // made-up pictures: what it says is what went in
        var m = new SpaceMeter(); double now = 5; long drawn = 1000; void Goes(double seconds, double rate, double chip, double own, bool counts = true, bool seen = true) { for (int n = (int)Math.Round(seconds * rate); n > 0; n--) { now += 1 / rate; if (seen) drawn++; m.Picture(now, drawn, chip, own, counts); } }
        Goes(0.9, 10, 90, 90); Check("the second in which it begins is not counted", m.All.Count == 0 && m.Words == "", m.Words); Goes(2.2, 120, 3, 1); Check("too little to say", m.Words == "", $"{m.All.Count} s: {m.Words}"); Goes(8, 120, 3, 1); Goes(2, 71, 9, 4); Goes(6, 120, 3, 1);
        Check("the middle and the slowest second", m.Words == "This battle: 120 pictures a second, slowest second 71.", m.Words); int before = m.All.Count;
        Goes(30, 5, 90, 90, counts: false); Goes(0.9, 5, 90, 90); Check("not counted while the window is away or the page is open", m.All.Count == before, $"{m.All.Count - before} more"); Goes(4, 120, 3, 1); Check("and it goes on afterwards", m.All.Count >= before + 3 && m.Words.EndsWith("slowest second 71."), $"{m.All.Count - before} more, {m.Words}");
        var hidden = new SpaceMeter(); (m, var kept) = (hidden, m); Goes(1.2, 120, 3, 1); Goes(4, 900, 0, 0, seen: false); Check("pictures that nobody sees are none", m.All.Skip(1).All(s => s.Pictures < 1), string.Join(" ", m.All.Select(s => $"{s.Pictures:0}"))); m = kept;
        // the file: a line for each battle, the newest two hundred
        string path = System.IO.Path.Combine(OS.GetUserDataDir(), "check-speed.csv"); System.IO.File.Delete(path); string line = m.Line("2026-12-26 12-00-00", "1.0+abc", "The Belt, again", "The Belt", 10, new(3024, 1898), 1, 120, (1, 3, 5), "Apple M1 Pro"); for (int n = 1; n <= 205; n++) SpaceMeter.Keep(line.Replace("The Belt  again", $"fight {n}"), path);
        var rows = System.IO.File.ReadAllLines(path); int columns = rows[0].Split(',').Length; Check("the file keeps the newest two hundred", rows.Length == 201 && rows[1].Contains("fight 6,") && rows[^1].Contains("fight 205,"), $"{rows.Length} lines, first {rows[1]}"); Check("every line has as many columns as the first", rows.All(r => r.Split(',').Length == columns), rows[^1]);
        GD.Print("     " + rows[0]); GD.Print("     " + rows[^1]); Check("the numbers of the chip and of our own part", rows[^1].Contains(",120,71,3.0,9.0,1.0,4.0,3024x1898,1.00,120,1,3,5,Apple M1 Pro"), rows[^1]); System.IO.File.Delete(path);
        // what it costs: the noting itself, and asking the engine for its three times
        ulong began = Time.GetTicksUsec(); for (int n = 0; n < 200000; n++) m.Picture(now + n / 120.0, drawn + n, 3, 1, true); double each = (Time.GetTicksUsec() - began) / 200000.0; var view = GetViewport().GetViewportRid(); RenderingServer.ViewportSetMeasureRenderTime(view, true); began = Time.GetTicksUsec(); double all = 0;
        for (int n = 0; n < 20000; n++) all += RenderingServer.ViewportGetMeasuredRenderTimeGpu(view) + RenderingServer.ViewportGetMeasuredRenderTimeCpu(view) + RenderingServer.GetFrameSetupTimeCpu() + Engine.GetFramesDrawn() + Time.GetTicksUsec() + (GetWindow().HasFocus() ? 1 : 0); double asks = (Time.GetTicksUsec() - began) / 20000.0; RenderingServer.ViewportSetMeasureRenderTime(view, false);
        GD.Print($"     noting costs {each:0.000} thousandths of a millisecond a picture, asking the engine {asks:0.00} ({all:0})"); Check("it costs less than a hundredth of a millisecond a picture", each + asks < 10, $"{each + asks:0.00} thousandths of a millisecond");
        // the page
        _c.Meter = new(); foreach (int i in Wait(0.5f)) yield return i; _c.ToggleControls(); for (int i = 0; i < 3; i++) yield return 0; Check("nothing to say yet: no line on the page", !Lines().Any(l => l.Text.StartsWith("This battle")), "there is one"); _c.ToggleControls(); _c.Meter = kept; foreach (int i in Wait(0.3f)) yield return i;
        foreach (int i in Go(() => _c.Question, 0.2f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; for (int i = 0; i < 3; i++) yield return 0; Check("a click on the ? opens the page", _c.Reading, "it is not open"); var said = Lines().Where(l => l.Text.StartsWith("This battle")).ToArray(); Check("the page says it in one line", said.Length == 1 && said[0].GetLineCount() == 1, $"{said.Length}");
        var box = _c.PageBox; Check("the whole page is in the picture", box.Position.X >= 0 && box.Position.Y >= 0 && box.End.X <= Size.X && box.End.Y <= Size.Y, $"{box} in {Size}"); foreach (var l in said) Check("the line is inside the page", box.Encloses(l.GetGlobalRect()), $"{l.GetGlobalRect()} in {box}");
        if (Opt("shots", "") is { Length: > 0 } dir) { Draws(true); for (int i = 0; i < 4; i++) yield return 0; GetViewport().GetTexture().GetImage().SavePng($"{dir}/page.png"); }
        IEnumerable<Label> Lines() => _c.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree());
    }
}
