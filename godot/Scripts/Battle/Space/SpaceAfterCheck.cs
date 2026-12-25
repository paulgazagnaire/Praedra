using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// For our own check (`-- --space-after PICTURE.png`): a battle from which somebody runs, seen from its last seconds, the card after it, a real click on Pursue, the chase with its clock, and the card that tells both. The battles are looked for first by the rules alone
/// and then shown from shortly before their end, the player's side led by the rules' own script. place=ID: the place of the first battle, over=SYSTEM: as it is turned there; side=1: the player leads the Collective; flee=1: his own side runs from a battle and the enemy comes after it; none=1: a battle after which nobody of the player's that could hurt those who ran can jump, so that nobody may be pursued; far=1: a chase of more than 130 s; quick=1: one that is over at once (hand=Bond collective=Rake+Rake+Wasp side=1), then only the card turns over; fight=ID: a named fight that ends by its task, both sides led by the computer (side=0 or 1 is the player's, wins=0 or 1 the one that wins, else the player; cloud=1: not by its task, but the last big ship breaks in a cloud; grade=Easy: the enemy's), and its card. Leaves with 1 when something is not as it should be.
/// </summary>
public partial class SpaceAfterCheck : Node
{
    public Action<SpaceChoice, ulong, ulong> Show; public Control Main; public string Path; IEnumerator<bool> _steps; int _good, _bad, _shot; double _until; const float Dt = 0.1f;
    public override void _Process(double delta)
    {
        _steps ??= Steps().GetEnumerator(); _until -= delta; if (_until > 0) return; if (_steps.MoveNext()) return; GD.Print($"{(_bad == 0 ? "ok  " : "no  ")} after the battle: {_good} of {_good + _bad}"); SetProcess(false); GetTree().Quit(_bad == 0 && _good > 0 ? 0 : 1);
    }
    void Check(string what, bool good) { if (good) _good++; else _bad++; GD.Print($"{(good ? "ok  " : "no  ")} {what}"); }
    SpaceCommand Battle { get { var all = new List<Node> { Main }; for (int i = 0; i < all.Count; i++) all.AddRange(all[i].GetChildren()); return all.OfType<SpaceCommand>().LastOrDefault(b => !b.IsQueuedForDeletion()); } }
    void Press(string name) { if (Battle.Card.At(name) is not { } p) { Check($"\"{name}\" is on the card", false); return; } var at = Main.GetViewport().GetScreenTransform() * p; Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at }); foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at }); }
    bool _plain; /* nothing of the field is drawn but for the pictures that are kept: a machine without a graphics chip needs a second and more for each */
    IEnumerable<bool> Shot(string what) { if (_plain) { Main.GetViewport().Disable3D = false; _until = 0; yield return true; yield return true; yield return true; } _until = 0.3; yield return true; GetViewport().GetTexture().GetImage().SavePng(Path.Replace(".png", "") + $"-{++_shot}.png"); GD.Print($"     picture {_shot}: {what}"); if (_plain) Main.GetViewport().Disable3D = true; yield return true; }
    IEnumerable<bool> Until(Func<bool> there, double most) { double from = Time.GetTicksMsec(); while (!there() && Time.GetTicksMsec() - from < most * 1000) yield return true; }
    static string Arg(string name, string none) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(name + "="))?[(name.Length + 1)..] ?? none;

    static Rules.SpaceBattle Fought(Rules.SpaceBattle b, Rules.ISpaceCommander first, Rules.ISpaceCommander second)
    {
        while (b.Result == null) { b.Step(); foreach (int side in new[] { 0, 1 }) foreach (var o in (side == 0 ? first : second).Think(b.View(side))) b.Submit(o); } return b;
    }

    IEnumerable<bool> Steps()
    {
        _until = 0.5; yield return true; string root = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"), design = System.IO.Path.Combine(root, "design"); var data = Rules.SpaceData.Load(root); bool none = Arg("none", "0") == "1", flee = Arg("flee", "0") == "1"; int side = int.Parse(Arg("side", flee ? "1" : "0"));
        Rules.ISpaceCommander Me(bool chase) => !flee ? new Rules.SimpleEnemy(side) : chase ? new Rules.HuntedEnemy(side, new Rules.SimpleEnemy(side)) : new Rules.RaidEnemy(side);
        Rules.SpaceFleet hand = Rules.SpaceFleet.Parse(Arg("hand", flee ? "Mandate+Mandate+Writ+Writ" : "Mandate+Writ+Writ")), other = Rules.SpaceFleet.Parse(Arg("collective", flee ? "Rake+Grudge+Wasp+Wasp" : "Rake+Wasp+Wasp+Wasp+Wasp")); var choice = new SpaceChoice { Place = Arg("place", "shallows"), Over = Arg("over", ""), Side = side, Fleets = [hand, other], Comes = SpaceChoice.Role.Defend };
        if (Arg("fight", "") is { Length: > 0 } fight) { foreach (bool b in ByItsTask(new SpaceChoice { Fight = fight, Side = side, Comes = SpaceChoice.Role.Defend, Grade = Enum.Parse<Rules.AdmiralGrade>(Arg("grade", "Normal")) }, design, data)) yield return b; yield break; }
        Rules.SpaceBattle Play(ulong seed) { var scene = choice.Scene(design, data, seed); var me = Me(false); var foe = choice.Enemy(scene, seed); return Fought(Rules.SpaceBattle.Create(scene, data, seed, false, true), side == 0 ? me : foe, side == 0 ? foe : me); }
        bool far = Arg("far", "0") == "1"; bool Far(Rules.SpaceBattle ended) { ulong n = ended.Seed % 999_999 + 1; var c = Rules.SpaceChase.Start(ended, side, Rules.SpaceChase.Refuge(Rules.SpaceGround.All(design), ended, n), n); var b = c.Battle(false, true); var me = Me(true); var foe = new Rules.HuntedEnemy(1 - side, choice.Enemy(c.Scene, c.Dice)); return Fought(b, side == 0 ? me : foe, side == 0 ? foe : me).Tick * Dt > 130; }
        var look = Task.Run(() => { for (ulong from = 1; from < 60; from += 3) { var all = Enumerable.Range(0, 3).AsParallel().AsOrdered().Select(i => Play(from + (ulong)i)).ToArray(); var one = all.FirstOrDefault(b => flee ? Rules.SpaceChase.Comes(b, 1 - side, choice.Grade) : none ? Rules.SpaceChase.WhyNot(b, side) != null : Rules.SpaceChase.Can(b, side) && (!far || Far(b))); if (one != null) return one; } return null; }); while (!look.IsCompleted) yield return true;
        if (look.Result is not { } first) { Check("somebody runs in one of sixty battles", false); yield break; } GD.Print($"     battle {first.Seed}: {first.Result.Reason} after {first.Tick / 10} s, {Rules.SpaceChase.Hunted(first, first.Result.Winner).Count()} ran");
        float ends = first.Tick * Dt; SpaceCommand.Before = c => { c.ByHand = Dt; c.Led = true; c.Leader = Me(false); c.Opens = false; c.StopsAtContact = false; c.Fought = ends - 2; }; Show(choice, first.Seed, first.Seed);
        foreach (bool b in Until(() => Battle?.Raised == true, 240)) yield return b; Key(Godot.Key.Space); foreach (bool b in Until(() => Battle.Ended, 200)) yield return b; Check("the card comes", Battle.Ended); if (!Battle.Ended) yield break; _until = 1.2; yield return true;
        var card = Battle.Card; GD.Print($"     {card.Says}"); Check("it is the battle that was foretold", Battle.View.Result?.Tick == first.Tick); if (none) { Check("no Pursue, and the card says why", !card.Buttons.Contains("Pursue") && (card.Says.Contains("nothing you have left can hurt") || card.Says.Contains("cannot jump any more"))); foreach (bool b in Shot("the card without a chase")) yield return b; yield break; } Check("the button to the chase stands first", card.Buttons[0] == (flee ? "Fight on" : "Pursue")); foreach (bool b in Shot("the card")) yield return b; Check("the buttons lie inside the picture", new[] { "pursue", "again", "another", "new", "leave" }.All(n => card.At(n) is { } p && Main.GetViewportRect().HasPoint(p)));
        if (Arg("quick", "0") == "1")
        {
            _until = 3; yield return true; var same = Battle; Press("pursue"); _until = 1.5; yield return true; GD.Print($"     {Battle.Card.Says}"); Check("nothing is loaded for a chase that is over at once", Battle == same && Battle.Chase == null); Check("the card has turned over", Battle.Card != card && Battle.Card.Title == (flee ? "They hunted you down" : "You hunted it down"));
            Check("nobody can be pursued twice", !Battle.Card.Buttons.Contains("Pursue") && !Battle.Card.Buttons.Contains("Fight on")); foreach (bool b in Shot("the card after a chase that was over at once")) yield return b; SpaceCommand.Before = null; Press("new"); foreach (bool b in Until(() => Battle == null, 5)) yield return b; Check("New battle leads to the page", Battle == null); yield break;
        }
        // the chase
        SpaceCommand.Before = c => { c.ByHand = Dt; c.Led = true; c.Leader = Me(true); c.StopsAtContact = false; }; var before = Battle; Press("pursue"); foreach (bool b in Until(() => Battle != before && Battle != null && Battle.GetChildren().OfType<SpaceLoading>().Any(l => l.Drawn), 60)) yield return b; foreach (bool b in Shot("the page while the chase is made ready")) yield return b; foreach (bool b in Until(() => Battle != before && Battle?.Raised == true, 240)) yield return b; Check("the click leads into the chase", Battle?.Chase != null && Battle.Raised); if (Battle?.Chase is not { } chase) yield break;
        Check($"it is fought somewhere else: {chase.Scene.Name}", chase.Scene.Name != first.Scene.Name); foreach (bool b in Until(() => !Battle.Opening, 40)) yield return b; Check("the camera has come to both fleets", !Battle.Opening && Battle.Log.Ships.All(s => Main.GetViewportRect().Grow(-40).HasPoint(Battle.ShipAt(s.Id)))); foreach (bool b in Shot("the chase before its start")) yield return b; Key(Godot.Key.Space); foreach (bool b in Until(() => Battle.Clock > 3, 60)) yield return b; Check($"the clock says how long they are hot: {Battle.HotSays}", Battle.HotSays.StartsWith($"{(flee ? "Your" : "Their")} drives are still hot: 1:")); foreach (bool b in Shot("the chase")) yield return b; Check($"the first shell is under way after {(Battle.Log.Shots.Count == 0 ? -1 : Battle.Log.Shots.Min(s => s.Fired)):0.0} s", Battle.Log.Shots.Count > 0); foreach (bool b in Until(() => Battle.Clock > 12, 60)) yield return b; foreach (bool b in Shot("the chase after 12 s")) yield return b;
        // its end: again with the same dice, from shortly before
        var hunt = Task.Run(() => { var b = chase.Battle(false, true); var me = Me(true); var foe = flee ? choice.Enemy(chase.Scene, chase.Dice) : new Rules.HuntedEnemy(1 - side, choice.Enemy(chase.Scene, chase.Dice)); return Fought(b, side == 0 ? me : foe, side == 0 ? foe : me); }); while (!hunt.IsCompleted) yield return true; var second = hunt.Result; float over = second.Tick * Dt; GD.Print($"     the chase: {second.Result.Reason} after {second.Tick / 10} s, {chase.End(second).Words()}");
        string comes = null; int told = 0, missing = 0; float cold = chase.First.Data.Params.HotDriveTicks * Dt; string early = null; while (Battle.View.Result == null && Battle.Clock < over + 1)
        {
            Battle.Hurry(over - 2); yield return true; if (Battle.View.Result != null) break;
            if (comes == null && Battle.Log.Ships.Where(s => s.Hand == (side == 0)).Select(s => Battle.Does(s.Id)).FirstOrDefault(t => t.StartsWith("In reach of")) is { } words) { comes = $"{words}, at {Battle.Clock:0} s"; foreach (bool b in Shot(comes)) yield return b; }
            foreach (var s in Battle.Log.Ships.Where(s => s.Hand == flee)) { if (Battle.IconAt(s.Id).X < 0) missing++; float left = Battle.LeaveSeconds(s.Id); if (float.IsNaN(left)) continue; told++; if (Battle.Clock + left < cold) early ??= $"{Battle.LeaveWords(s.Id)} at {Battle.Clock:0} s"; }
        }
        Check($"nobody leaves before the drives are cold: {early ?? $"said {told} times"}", early == null); Check("everybody who is hunted stands in the row at the top", missing == 0); foreach (bool b in Until(() => Battle.Ended, 200)) yield return b; Check("the card comes after the chase", Battle.Ended); if (!Battle.Ended) yield break; _until = 1.2; yield return true; GD.Print($"     {Battle.Card.Says}"); Check("nobody can be pursued twice", !Battle.Card.Buttons.Contains("Pursue") && !Battle.Card.Buttons.Contains("Fight on")); Check("it tells both battles", second.Result.Winner != chase.Hunter || Battle.Card.Says.Contains("Two battles, ")); foreach (bool b in Shot("the card after the chase")) yield return b;
        SpaceCommand.Before = null; Press("new"); foreach (bool b in Until(() => Battle == null, 5)) yield return b; Check("New battle leads to the page", Battle == null);
    }
    /// <summary>A named fight that its task decides: a place is held, the prey has burned and the raiders are home, or the escorted one is away. The battle from shortly before its end, and what the card makes of it.</summary>
    IEnumerable<bool> ByItsTask(SpaceChoice choice, string design, Rules.SpaceData data)
    {
        int wins = int.Parse(Arg("wins", $"{choice.Side}")); bool cloud = Arg("cloud", "0") == "1"; // the last big ship breaks in a cloud, whatever ends the battle
        bool Fits(Rules.SpaceBattle b) => cloud ? b.Ships.Where(s => s.Tally.GoneAt > b.Tick - 150 && s.Fate == Rules.ShipFate.Destroyed).MaxBy(s => s.Class.LengthMm) is { InGas: true, Class.LengthMm: > 400_000 } : b.Result.Reason == Rules.SpaceEndReason.Task && b.Result.Winner == wins;
        Rules.ISpaceCommander Leads(int side, Rules.SpaceScene scene, ulong seed) => side == choice.Side ? Rules.SpaceFight.Enemy(scene, side, Rules.AdmiralGrade.Normal, seed) : choice.Enemy(scene, seed);
        Rules.SpaceBattle Play(ulong seed) { var scene = choice.Scene(design, data, seed); return Fought(Rules.SpaceBattle.Create(scene, data, seed, false, true), Leads(0, scene, seed), Leads(1, scene, seed)); }
        var look = Task.Run(() => { for (ulong from = 1; from < 40; from += 3) { var all = Enumerable.Range(0, 3).AsParallel().AsOrdered().Select(i => Play(from + (ulong)i)).ToArray(); foreach (var b in all) GD.Print($"     battle {b.Seed}: {b.Result.Reason} for side {b.Result.Winner} after {b.Tick / 10} s"); if (all.FirstOrDefault(Fits) is { } one) return one; } return null; }); while (!look.IsCompleted) yield return true;
        if (look.Result is not { } first) { Check(cloud ? "the last big ship breaks in a cloud in one of forty battles" : "its task decides one of forty battles", false); yield break; }
        float ends = first.Tick * Dt; SpaceCommand.Before = c => { c.ByHand = Dt; c.Led = true; c.Leader = Leads(choice.Side, first.Scene, first.Seed); c.Opens = false; c.StopsAtContact = false; c.Fought = ends - 6; }; Show(choice, first.Seed, first.Seed);
        foreach (bool b in Until(() => Battle?.Raised == true, 240)) yield return b; _plain = true; foreach (bool b in Shot("shortly before its end")) yield return b; Key(Godot.Key.Space); if (cloud) foreach (float at in new[] { 1.5f, 4, 7, 9.5f }) { float t = ends + at; foreach (bool b in Until(() => Battle.Clock >= t || Battle.Ended, 200)) yield return b; foreach (bool b in Shot($"{at} s after its end, {Battle.LastShip}")) yield return b; }
        foreach (bool b in Until(() => Battle.Ended, 200)) yield return b; Check("the card comes", Battle.Ended); if (!Battle.Ended) yield break; _until = 1.2; yield return true;
        GD.Print($"     {Battle.Card.Says}"); Check("it is the battle that was foretold", Battle.View.Result?.Tick == first.Tick && Battle.View.Result.Reason == first.Result.Reason); if (!cloud && first.Ships.Any(s => s.Side != choice.Side && s.Fate == Rules.ShipFate.OnField)) Check("the card does not say that nobody is left while somebody is", !Battle.Card.Says.Contains("No enemy ship is left")); if (!cloud) Check("nobody is pursued after a task", !Battle.Card.Buttons.Contains("Pursue")); foreach (bool b in Shot("the card")) yield return b;
    }

    static void Key(Key key) { foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down }); }
}
