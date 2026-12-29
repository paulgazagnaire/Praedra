using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The ship he has to bring home (order 223, the Admiral's additions of 28 December, 23:37): --space-trial ward [part=fire|clock|sought] [setup=white-lie, clock: the-convoy] [seed=1] [real=1].
// fire: first one with nothing but CIWS shoots at it, and a line of news says that its shield holds; then all of them, and the battle stops, once, and says who. clock: "can jump in" counts to the moment in which the ship is gone, and he is told when waiting begins to cost time; a whole battle against the usual enemy, his ships led by the plain leader, because enemies who do nothing are swept off the field before anybody has jumped.
public partial class SpaceFilm
{
    /// <summary>They all go for one ship, wherever it is: at first only those who have nothing but CIWS.</summary>
    sealed class After(int side, int ship, System.Func<(long X, long Y)> lies, System.Func<bool> all) : Rules.ISpaceCommander
    {
        public IReadOnlyList<Rules.SpaceOrder> Think(Rules.SpaceView v) => v.Tick % 50 != 1 ? [] : v.Ships.Where(s => s.Side == side && s.CannotLeave == null && (all() || Light(s))).Select(s => v.Ship(ship) != null ? s.Order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == ship ? null : Rules.SpaceOrder.Attack(s.Id, ship) : Rules.SpaceOrder.Move(s.Id, lies())).Where(o => o != null).ToArray();
        static bool Light(Rules.ShipView s) => s.Guns.All(g => g.Gun == Rules.GunKind.Ciws);
    }

    IEnumerable<int> Wards()
    {
        string part = Opt("part", "fire"), setup = Opt("setup", part == "clock" ? "the-convoy" : "white-lie"); bool all = false, fire = part == "fire"; int ship = -1; Rules.ISpaceCommander foe = fire ? new After(1, 0, () => (0, 0), () => false) : null; int[] wards = [];
        IEnumerable<int> Opens(Rules.ISpaceCommander against) { RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = fire, ByHand = Real ? 0 : Dt, Led = !fire, Against = against, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; }
        foreach (int i in Opens(foe)) yield return i; wards = [.. View.Scene.Task.Ships]; ship = wards[0]; string name = _c.Log.Ships[ship].Class; if (fire) foreach (int i in Opens(new After(1, ship, () => View.Ship(ship) is { } s ? (s.Motion.Xmm, s.Motion.Ymm) : (0, 0), () => all))) yield return i;
        if (part == "sought") { foreach (int i in Sought(name)) yield return i; yield break; }
        if (fire) foreach (int i in Shot(ship, name, () => all = true)) yield return i; else foreach (int i in Clock(wards, name)) yield return i;
    }

    /// <summary>Order 228: the hunter goes looking. It is said once that a small one flies along the edge for it, and once that it is found, each while it is so.</summary>
    IEnumerable<int> Sought(string name)
    {
        if (_c.Paused) Hit(Key.Space); yield return 0; var said = new List<string>(); int kept = 0;
        while (View.Result == null && _c.Clock < F("for", 300))
        {
            if (_c.Paused) Hit(Key.Space); yield return 0;
            foreach (string n in _c.News.Where(n => n.Contains("it looks for") || n.Contains("is found")).Where(n => !said.Contains(n)).ToArray()) { said.Add(n); GD.Print($"     {_c.Clock:0} s: {n}"); foreach (int i in Keep($"sought-{++kept}")) yield return i; }
        }
        Check("he is told that they look for it, or that it is found", said.Count > 0 && said.All(n => n.Contains(name)), $"{said.Count}"); Check("each once in the battle", said.Count(n => n.Contains("it looks for")) <= 1 && said.Count(n => n.Contains("is found")) <= 1, string.Join(" | ", said));
    }

    IEnumerable<int> Shot(int ship, string name, System.Action all)
    {
        foreach (int i in Mine().Where(i => View.Ship(i).Class.LongReachMm > 0).ToArray()) _c.Host.Give(Rules.SpaceOrder.Behave(i, Rules.SpaceBehaviour.Passive)); if (_c.Paused) Hit(Key.Space); yield return 0; int stops = 0, lines = 0; bool was = false; float first = -1; string line = "", row = "";
        while (View.Result == null && _c.Clock < F("for", 420) && !_c.WardStopped)
        {
            if (_c.Paused) Hit(Key.Space); yield return 0; if (_c.WardTold && !was) { was = true; first = _c.Clock; line = _c.News.LastOrDefault(n => n.Contains(name) && n.Contains("CIWS")) ?? ""; yield return 0; row = _c.LineOf(ship); foreach (int i in Keep("ward-white")) yield return i; all(); }
        }
        if (was) { GD.Print($"     {first:0} s: {line} | {row}"); Check("CIWS on its shield: a line of news says who it is and that the shield holds", line.EndsWith("only CIWS, its shield holds.") && line.Contains($"at your {name}"), line); Check("and so does its row in the list", row.Contains("Under fire: ") && row.Contains("no harm"), row); lines++; } Check("there was such a moment", was, "");
        Check("whoever hurts it stops the battle", _c.WardStopped && _c.Paused, $"{_c.Clock:0} s, {View.Result}"); if (!_c.WardStopped) yield break; stops++; string says = _c.WaitsSays; Draws(true); foreach (int i in Wait(1.8f)) yield return i; int[] on = [.. Foes().Where(f => says.Contains(_c.Log.Ships[f].Class))]; GD.Print($"     {_c.Clock:0} s: {says} | {_c.TaskSays} | {_c.LineOf(ship)}");
        Check("it says who does it and to whom", says.Contains($"your {name}.") && on.Length > 0 && on.Any(f => _c.OnIt1(ship).Contains(f)), says); Check("both are in the picture", _c.InPicture(ship) && on.Any(_c.InPicture), $"{_c.InPicture(ship)}, {string.Join(" ", on.Select(_c.InPicture))}"); foreach (int i in Keep("ward-stop")) yield return i; float at = _c.Clock; Hit(Key.Space); yield return 0; Check("Space goes on", !_c.Paused, ""); Draws(false);
        while (View.Result == null && View.Ship(ship) != null && _c.Clock < at + 90) { if (_c.Paused) { if (_c.WaitsSays.Contains($"at your {name}")) stops++; Hit(Key.Space); } yield return 0; } Check("only once in the battle", stops == 1, $"{stops}");
    }

    /// <summary>The plain leader has his warships, or nobody has. By the clock on the wall it thinks beside the battle, as the enemy does: `Led` alone leads only a stepped battle, and two real ones were lost because nobody led.</summary>
    void Leads(bool on) { _c.Led = on; if (Real) _c.Host.Mine = on ? new Rules.SimpleEnemy(_c.Side) : null; }

    IEnumerable<int> Clock(int[] wards, string name)
    {
        Leads(true);
        float Read() => System.Text.RegularExpressions.Regex.Match(_c.TaskSays, @"(?:in|jumps?) (\d+):(\d\d)") is { Success: true } m ? int.Parse(m.Groups[1].Value) * 60 + int.Parse(m.Groups[2].Value) : -1; float ready = View.Scene.Task.Ready * SpaceLog.Tenth; string start = _c.TaskSays; float whole = Read();
        Check("at the start it counts to the jump itself", Mathf.Abs(whole - ready - 15) <= 1 && !start.Contains("press R"), $"{start}, the drive is ready after {ready:0} s"); if (_c.Paused) Hit(Key.Space); yield return 0; float before = whole, jumps = 0; while (!_c.TaskSays.Contains("press R") && View.Result == null && _c.Clock < ready + 60) { if (_c.Paused) Hit(Key.Space); yield return 0; float now = Read(); if (now > before + 1 && !_c.TaskSays.Contains("press R")) jumps++; before = now; /* what the key brings is no clock */ }
        if (View.Result != null || !wards.Any(w => View.Ship(w) != null)) { Check("somebody is left to bring home", false, $"{_c.Clock:0} s, {View.Result}"); yield break; } Leads(false);
        float at = _c.Clock, says = Read(); GD.Print($"     {start} | {at:0.0} s: {_c.TaskSays}"); Check("it runs down like a clock", jumps == 0, $"{jumps} times up"); Check("the key is named as soon as waiting costs time, not only when the drive is ready", _c.TaskSays.Contains("press R") && at < ready, $"{at:0} s, ready after {ready:0} s"); Check("no clock that does not run", !_c.TaskSays.Contains(" in "), _c.TaskSays); foreach (int i in Keep("clock-now")) yield return i;
        if (F("waits", 0) is > 0 and var late) { Leads(true); if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(late)) yield return i; Leads(false); at = _c.Clock; says = Read(); GD.Print($"     {at:0.0} s: {_c.TaskSays}"); Check("while he waits the line stays", _c.TaskSays.Contains("press R"), _c.TaskSays); }
        if (!_c.Paused) Hit(Key.Space); yield return 0; wards = [.. wards.Where(w => View.Ship(w) is { CannotLeave: null })]; foreach (int w in wards) { foreach (int i in Choose(w)) yield return i; Hit(Key.R); yield return 0; } at = _c.Clock; Leads(true); Hit(Key.Space); foreach (int i in Wait(2)) yield return i; GD.Print($"     {_c.Clock:0.0} s: {_c.TaskSays} | {_c.LineOf(wards[0])}"); float now2 = Read(); Check("then it counts down to the jump, and names no key", _c.TaskSays.Contains(" in ") && !_c.TaskSays.Contains("press R") && Mathf.Abs(now2 - (says - (_c.Clock - at))) <= 3, $"{_c.TaskSays}, foretold {says} s, {_c.Clock - at:0.0} s ago"); foreach (int i in Keep("clock-goes")) yield return i;
        while (wards.Any(w => View.Ship(w) != null) && View.Result == null && _c.Clock < at + 300) { if (_c.Paused) Hit(Key.Space); yield return 0; } float took = _c.Clock - at; var fell = wards.Where(w => _c.Log.Deaths.Any(d => d.Ship == w)).ToArray(); GD.Print($"     foretold {says} s, gone after {took:0.0} s, {View.Result}, {fell.Length} lost on the way"); Check("they jump, nobody is shot on the way", fell.Length == 0, $"{fell.Length} of {wards.Length}"); Check("and it is gone when the clock said so, to three seconds", says > 0 && Mathf.Abs(took - says) <= 3, $"foretold {says} s, gone after {took:0.0} s");
    }
}
