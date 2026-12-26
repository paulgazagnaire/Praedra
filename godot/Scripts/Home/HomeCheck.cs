using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Home;

/// <summary>For our own check of the home screen (`-- --home-check DIR`): a real pointer and real keys go through its pages, with a picture of each. Saves of its own, thrown away afterwards.</summary>
public partial class HomeCheck : Node
{
    public string Dir; readonly List<string> _bad = new(); IEnumerator<bool> _steps; int _wait, _shot; string _asked = "";
    StartMenu Menu => GetParent().GetChildren().OfType<StartMenu>().LastOrDefault();

    public override void _Ready() { System.IO.Directory.CreateDirectory(Dir); _steps = Steps().GetEnumerator(); }
    public override void _Process(double delta) { if (--_wait > 0) return; if (_steps.MoveNext()) return; GD.Print(_bad.Count == 0 ? "HOME CHECK PASSED" : "HOME CHECK FAILED: " + string.Join("; ", _bad)); GetTree().Quit(_bad.Count == 0 ? 0 : 1); SetProcess(false); }

    void Check(string what, bool good) { GD.Print((good ? "  ok   " : "  FAIL ") + what); if (!good) _bad.Add(what); }
    static T Find<T>(Node root, Func<T, bool> which) where T : Node { foreach (var c in root.GetChildren()) { if (c is T t && which(t)) return t; if (Find(c, which) is { } r) return r; } return null; }
    BaseButton Word(string name) => Find<BaseButton>(Menu, b => b.IsVisibleInTree() && b.HasMeta(UiTest.FullName) && b.GetMeta(UiTest.FullName).AsString() == name);
    void Point(Vector2 at) { at = GetViewport().GetScreenTransform() * at; Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at }); }
    void Press(Vector2 at, bool twice = false) { Point(at); at = GetViewport().GetScreenTransform() * at; foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = down, DoubleClick = twice && down }); }
    static void Hit(Key key) { foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down }); }
    static Vector2 Spot(Control c) => c.GetGlobalTransformWithCanvas() * new Vector2(Math.Min(40, c.Size.X / 2), Math.Min(16, c.Size.Y / 2));
    void Take(string name) { GetViewport().GetTexture().GetImage().SavePng($"{Dir}/{++_shot}-{name}.png"); GD.Print($"       picture {_shot}: {name}"); }
    float White() { var i = GetViewport().GetTexture().GetImage(); int n = 0, all = 0; for (int y = 0; y < i.GetHeight() / 3; y += 4) for (int x = 0; x < i.GetWidth(); x += 4) { all++; if (i.GetPixel(x, y).Luminance > 0.9f) n++; } return n / (float)all; } // of the window's upper third
    IEnumerable<bool> Risen() { double from = Time.GetTicksMsec(); while (Find<DotPicture>(Menu, p => p.Visible)?.Up != true && Time.GetTicksMsec() - from < 60000) yield return true; Check("the picture is there", Find<DotPicture>(Menu, p => p.Visible)?.Up == true); _wait = 4; yield return true; }
    bool Lit(string name) => Word(name)?.HasFocus() == true;

    IEnumerable<bool> Steps()
    {
        string kept = GameBoot.SaveSlot, auto = GameBoot.AutoSaveSlot; GameBoot.SaveSlot = "user://home-check/save1.json"; GameBoot.AutoSaveSlot = "user://home-check/autosave.json"; string home = ProjectSettings.GlobalizePath("user://home-check"); if (System.IO.Directory.Exists(home)) System.IO.Directory.Delete(home, true); System.IO.Directory.CreateDirectory(home);
        try
        {
            var main = GetParent<Main>(); main.BackToMenu(); _wait = 4; yield return true; Check("the name stands there before the picture", Find<DotPicture>(Menu, p => p.Visible)?.Up == false && White() > 0.02f); Take("the first moment");
            var says = Find<Label>(Menu, l => l.Text.StartsWith("Loading ")); int far = -1, back = 0; bool said = false; double from = Time.GetTicksMsec(); // until the picture comes up, a line says how far it is, and never goes back
            while (IsInstanceValid(says) && Find<DotPicture>(Menu, p => p.Visible)?.Clock == 0 && Time.GetTicksMsec() - from < 60000) { int now = int.Parse(says.Text[8..^1]); said |= says.IsVisibleInTree(); if (now < far) back++; far = now; yield return true; }
            Check($"a line said how far it was, up to {far}%", said && back == 0 && far > 60 && !says.IsVisibleInTree()); foreach (bool b in Risen()) yield return b;
            Check("the first time: no Continue, no Load game, the arrow on New game", Word("Continue") == null && Word("Load game") == null && Lit("New game")); Take("first time");
            GameBoot.WriteSave(GameBoot.AutoSaveSlot, "{}", Praedra.Core.Clock.Side.Hand, day: 214, worlds: 100); GameBoot.WriteSave(GameBoot.SlotPath(1), "{}", Praedra.Core.Clock.Side.Hand, day: 180); GameBoot.WriteSave(GameBoot.SlotPath(3), "{}", Praedra.Core.Clock.Side.Collective, day: 77);
            main.BackToMenu(); yield return true; foreach (bool b in Risen()) yield return b; Check("with saves: the arrow on Continue, and Load game", Lit("Continue") && Word("Load game") != null); Take("home");
            Hit(Key.Down); _wait = 2; yield return true; Check("the down key leads to New game", Lit("New game")); Point(Spot(Word("Battle test mode"))); _wait = 3; yield return true; Check("the pointer leads to Space battle", Lit("Battle test mode")); Take("the pointer on Space battle");
            Press(Spot(Word("Load game"))); _wait = 3; yield return true; Check("the saves, by slot", Word("Load slot 1") != null && Word("Load slot 2") == null && Word("Load slot 3") != null && Lit("Load slot 1")); _wait = 6; yield return true; Take("load game");
            Menu.LoadRequested += p => _asked = p; Hit(Key.Escape); _wait = 3; yield return true; Check("Escape leads back", Word("Quit") != null);
            Press(Spot(Word("New game"))); _wait = 3; yield return true; Check("the two sides", Word("The Hand") is { ButtonPressed: true } && Word("The Collective") is { ButtonPressed: false }); foreach (bool b in Risen()) yield return b; Take("choose your side");
            var size = GetViewport().GetVisibleRect().Size; Point(size * new Vector2(0.75f, 0.3f)); _wait = 40; yield return true; Take("the pointer on Tavi Varsk"); Press(size * new Vector2(0.75f, 0.3f)); _wait = 60; yield return true; Check("a click on a face takes that side", Word("The Collective") is { ButtonPressed: true } && Word("The Hand") is { ButtonPressed: false }); Take("the Collective");
            Hit(Key.Left); _wait = 2; yield return true; Check("the left key takes the Hand again", Word("The Hand") is { ButtonPressed: true }); Hit(Key.Right); Press(Spot(Word("Hard"))); _wait = 3; yield return true; Press(Spot(Word("Classic"))); _wait = 3; yield return true; Take("hard, classic battles");
            string game = ""; int games = 0; main.AskedForGame = (side, preset, rules) => { games++; game = $"{side} {preset} {rules}"; }; Hit(Key.Enter); _wait = 3; yield return true; Check("Enter starts that game: " + game, games == 1 && game == "Collective Hard Classic");
            Press(Spot(Word("Start"))); _wait = 3; yield return true; Check("so does the button", games == 2); Press(size * new Vector2(0.2f, 0.3f), true); _wait = 3; yield return true; Check("two clicks on a face start with that side: " + game, games == 3 && game == "Hand Hard Classic"); main.AskedForGame = null;
            Press(Spot(Word("Back"))); _wait = 3; yield return true; Check("Back leads home", Word("Quit") != null); foreach (bool b in Risen()) yield return b; Take("home again");
            // a slot saved a minute after the autosave
            string note = ProjectSettings.GlobalizePath(GameBoot.SlotPath(1)) + ".meta"; var part = System.IO.File.ReadAllText(note).Trim().Split('|'); part[3] = $"{long.Parse(part[3]) + 60}"; System.IO.File.WriteAllText(note, string.Join('|', part));
            main.BackToMenu(); _wait = 4; yield return true; string goes = (Word("Continue") as MenuWord)?.Small; Check("Continue goes on with the save written last: " + goes, GameBoot.LastSave() == GameBoot.SlotPath(1) && goes == "The Hand, day 180");
        }
        finally { GameBoot.SaveSlot = kept; GameBoot.AutoSaveSlot = auto; if (System.IO.Directory.Exists(home)) System.IO.Directory.Delete(home, true); }
    }
}
