using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// How long one waits for a battle (order 222): `-- --space-trial waits [fights=map:belt,map:storm] [times=2] [reads=8] [dark=1]`: one battle after the other in one game, from the click to the first picture that moves; the first of them also waits for what every battle shares. reads=8 (map:... only): the player opens the page before the battle, clicks on the place, reads for so many seconds while it builds itself, and presses "To battle": all with real clicks, and the wait begins with that press. then=grade: he sets another computer first and presses at once; then=place: he has read the page of the next place and goes to this one at the last moment; then=fight [fight=two-lamps]: he has read the page of Five Wasps, goes to this fight and reads that page too. quits=5: the game is closed so many seconds after the trial began, wherever it stands then. dark=1: the loading picture is not drawn while the other thread works, for a machine that draws with its processor and would measure that.
public partial class SpaceFilm
{
    SpaceChoice _waitsRead; IEnumerator<bool> _waitsPage; ulong _waitsFrom; int _waitsFor = -1, _waitsMore; double _waitsSince; readonly SortedDictionary<int, (string Of, int Pictures, double Ms, double Most)> _waits = new();
    static readonly string[] WaitsOf = ["shaders", "worked out beside", "put into the scene", "made ready for the chip", "drawn once", "first picture"];
    static int WaitsIn(string stage, bool raised) => raised ? 5 : stage.StartsWith("shader", StringComparison.Ordinal) || stage == "" ? 0 : stage.StartsWith("the other thread", StringComparison.Ordinal) ? 1 : stage is "made ready beside" or "the empty picture" or "nothing drawn" ? 3 : stage.StartsWith("first:", StringComparison.Ordinal) || stage.StartsWith("again:", StringComparison.Ordinal) ? 4 : 2;
    string _waitsSetup; void WaitsBegin() { if (_waitsRead == null) _waitsFrom = Time.GetTicksUsec(); AddChild(_c = new SpaceCommand { Opens = true, ShowsPlaces = true, Setup = _waitsSetup, Choice = _waitsRead, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0); }
    /// <summary>The page before the battle, as a player uses it: nothing is called that a click does not call.</summary>
    IEnumerator<bool> WaitsRead(string place, float reads, string then)
    {
        var page = new SpaceBefore(); _waitsRead = null; page.Fight += choice => _waitsRead = choice; AddChild(page); int pictures = 0; double most = 0; ulong last = Time.GetTicksUsec();
        void Seen() { ulong now = Time.GetTicksUsec(); pictures++; most = Math.Max(most, (now - last) / 1000.0); last = now; }
        void Click(string name) { var at = page.GetViewport().GetScreenTransform() * (page.GetGlobalTransform() * page.Where(name)!.Value.GetCenter()); Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at }); foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at }); }
        while (!page.Drawn || page.Where("start") == null) { Seen(); yield return true; }
        if (then == "fight") { foreach (string f in new[] { "five-wasps", Opt("fight", "two-lamps") }) { Click("fight " + f); while (page.Now.Fight != f) yield return true; for (ulong until = Time.GetTicksUsec() + (ulong)(reads * 1e6f); Time.GetTicksUsec() < until;) yield return true; GD.Print($"waits at the page of {f}: {reads:0.#} s of reading"); } _waitsFrom = Time.GetTicksUsec(); Click("start"); while (_waitsRead == null) yield return true; RemoveChild(page); page.QueueFree(); yield break; }
        string first = then == "place" ? page.Places[(page.Places.ToList().IndexOf(place) + 1) % page.Places.Count] : place; Click("place " + first); while (page.Now.Place != first) { Seen(); yield return true; } string drawn = $"the page stands after {pictures} pictures, longest {most:0} ms"; pictures = 0; most = 0;
        for (ulong until = Time.GetTicksUsec() + (ulong)(reads * 1e6f); Time.GetTicksUsec() < until;) { Seen(); yield return true; }
        if (then == "place") { Click("place " + place); while (page.Now.Place != place) { Seen(); yield return true; } } else if (then == "grade") { var was = page.Now.Grade; Click($"enemy {((int)was + 1) % 3}"); while (page.Now.Grade == was) { Seen(); yield return true; } }
        GD.Print($"waits at the page of {first}: {drawn}; then {reads:0.#} s of reading in {pictures} pictures, longest {most:0} ms{(then == "" ? "" : ", another " + then)}"); _waitsFrom = Time.GetTicksUsec(); Click("start"); while (_waitsRead == null) yield return true; RemoveChild(page); page.QueueFree();
    }
    /// <summary>One line a battle: seconds in all, then for each part its seconds, its pictures and its longest one. A screen draws at most 60 pictures a second, so a part of many pictures costs time on the fastest computer too.</summary>
    void WaitsTold()
    {
        if (_over) return; if (F("quits", 0) is > 0 and var quits && (_waitsSince += GetProcessDeltaTime()) > quits) { _over = true; GD.Print($"waits: the game is closed at: {(_waitsPage != null ? "the page" : _c.Stage)}"); GetTree().Quit(); return; } if (_waitsPage != null) { if (_waitsPage.MoveNext()) return; _waitsPage = null; WaitsBegin(); return; } string[] fights = Opt("fights", "map:shallows").Split(','); int times = (int)F("times", 1);
        if (_waitsFor < 0 || _c.Raised && ++_waitsMore > 3)
        {
            if (_waitsFor >= 0)
            {
                GD.Print($"waits {(_waitsFor == 0 ? "first " : "")}{fights[_waitsFor / times]}{(_waitsFor % times > 0 ? " again" : "")}: {_waits.Values.Sum(w => w.Ms) / 1000:0.0} s, {_waits.Values.Sum(w => w.Pictures)} pictures" + string.Concat(_waits.Values.Select(w => $"; {w.Of} {w.Ms / 1000:0.00} s in {w.Pictures}, longest {w.Most:0} ms{(w.Most > 3000 ? ": NOTHING MOVES MEANWHILE" : "")}")));
                if (_waitsFor + 1 >= fights.Length * times) { _over = true; GetTree().Quit(); return; }
            }
            _waitsFor++; _waits.Clear(); _waitsMore = 0; RemoveChild(_c); _c.QueueFree(); _c = null; _waitsSetup = fights[_waitsFor / times]; float reads = F("reads", 0); if (reads <= 0) { WaitsBegin(); return; }
            _waitsPage = WaitsRead(_waitsSetup.Split(':')[1], reads, Opt("then", "")); return;
        }
        if (_waitsMore > 1) return; ulong now = Time.GetTicksUsec(); double ms = (now - _waitsFrom) / 1000.0; _waitsFrom = now; int part = WaitsIn(_c.Stage, _c.Raised); var w = _waits.GetValueOrDefault(part); _waits[part] = (WaitsOf[part], w.Pictures + 1, w.Ms + ms, Math.Max(w.Most, ms));
        if (Opt("dark", "0") == "1" && !(RenderingServer.RenderLoopEnabled = WaitsIn(_c.Stage, _c.Raised) != 1)) System.Threading.Thread.Sleep(15);
        if (Opt("all", "0") == "1") GD.Print($"     {ms:0.0} ms: {_c.Stage}");
    }
}
