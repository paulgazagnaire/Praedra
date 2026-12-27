using System;
using Godot;

namespace PraedraViewer.Battle.Space;

// What the field always shows, chosen on the "?" page (70-the-battle-screen, C5). Alt held down shows all of it, whatever is chosen here. The computer keeps it for the next battle.
public partial class SpaceCommand
{
    const string ShowsFile = SpaceShipSize.File;
    bool _sights = true, _circles = true, _ways = true;

    /// <summary>For measuring: nothing but the ships.</summary>
    public void Bare() => _sights = _circles = _ways = _faces = false;

    void ShowsAsKept()
    {
        if (ByHand > 0) return; SpaceShipSize.AsKept(); var c = new ConfigFile(); if (c.Load(ShowsFile) != Error.Ok) return; bool Has(string what) => c.GetValue("shows", what, true).AsBool(); SpaceSounds.AsKept(c); SpaceScene.Smoothly = Has("smooth"); (_sights, _circles, _ways, _faces, _stopsSight, _stopsDying, _stopsBombs) = (Has("sight"), Has("reach"), Has("ways"), Has("faces"), Has("stop at first sight"), Has("stop for a dying ship"), Has("stop for bombers"));
    }

    void KeepShows()
    {
        if (ByHand > 0) return; var c = new ConfigFile(); c.Load(ShowsFile); c.SetValue("shows", "sight", _sights); c.SetValue("shows", "reach", _circles); c.SetValue("shows", "ways", _ways); c.SetValue("shows", "faces", _faces); c.SetValue("shows", "smooth", SpaceScene.Smoothly); c.SetValue("shows", "stop at first sight", _stopsSight); c.SetValue("shows", "stop for a dying ship", _stopsDying); c.SetValue("shows", "stop for bombers", _stopsBombs); SpaceSounds.Keep(c); c.Save(ShowsFile);
    }

    /// <summary>The switches in one line.</summary>
    Control Switches()
    {
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 28); row.AddChild(Look.Words("On the field", Letters, Look.Muted));
        ImageTexture Box(bool on) { var t = ImageTexture.CreateFromImage(Ui.TickIcon(on, false).GetImage()); t.SetSizeOverride(new Vector2I(Letters, Letters)); return t; } ImageTexture ticked = Box(true), empty = Box(false); // as high as the letters and drawn smaller with them, so that its thin edges fall on whole points
        void Switch(string text, bool on, Action<bool> does)
        {
            var b = new CheckBox { Text = text, ButtonPressed = on, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand }; b.AddThemeFontOverride("font", Ui.WinFace); b.AddThemeFontSizeOverride("font_size", Letters); b.AddThemeConstantOverride("h_separation", 8);
            b.CustomMinimumSize = new Vector2(Letters + 8 + MathF.Ceiling(Ui.WinFace.GetStringSize(text, HorizontalAlignment.Left, -1, Letters).X) + 4, 0); // a little room: where the page is drawn smaller, a word can be a hair wider than Godot measured it, and then its last letter is gone ("80" was "8")
            foreach (string kind in new[] { "", "radio_" }) { b.AddThemeIconOverride(kind + "checked", ticked); b.AddThemeIconOverride(kind + "unchecked", empty); } foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" }) b.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
            foreach (string state in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color" }) b.AddThemeColorOverride(state, state == "font_color" ? Look.Muted : Look.Text); b.Toggled += now => { does(now); KeepShows(); }; row.AddChild(b);
        }
        Switch("What a move will see", _sights, on => _sights = on); Switch("Reach of the guns", _circles, on => _circles = on); Switch("The ways of your ships", _ways, on => _ways = on); Switch("Faces in battle", _faces, on => _faces = on);
        // how big the ships are drawn: to try it out, also in the middle of a battle (order 125)
        var sizes = new HBoxContainer(); sizes.AddThemeConstantOverride("separation", 28); sizes.AddChild(Look.Words(SpaceShipSize.Label, Letters, Look.Muted)); var one = new ButtonGroup(); var first = row;
        row = sizes; foreach (int p in SpaceShipSize.Choices) { Switch(p.ToString(), p == SpaceShipSize.Percent, on => { if (on) SpaceShipSize.Set(p, ByHand == 0); }); ((CheckBox)row.GetChild(-1)).ButtonGroup = one; }
        var loud = new HBoxContainer(); loud.AddThemeConstantOverride("separation", 28); loud.AddChild(Look.Words("Sound", Letters, Look.Muted)); var any = new ButtonGroup(); row = loud; for (int i = 0; i < SpaceSounds.Choices.Length; i++) { int to = i; Switch(SpaceSounds.Choices[i], i == SpaceSounds.Choice, on => { if (!on) return; SpaceSounds.Choice = to; _sounds?.Try(_eye.Look, _where); }); ((CheckBox)row.GetChild(-1)).ButtonGroup = any; }
        var stops = new HBoxContainer(); stops.AddThemeConstantOverride("separation", 28); stops.AddChild(Look.Words("It stops when", Letters, Look.Muted)); row = stops; Switch(DutyIs == Praedra.Core.SpaceBattle.SpaceTaskKind.Hold && OnGuard ? $"An enemy comes in sight or takes {Place1}" : "An enemy comes in sight", _stopsSight, on => _stopsSight = on); if (_screen.BombsStops > 0) Switch("Bombers wait for one of yours", _stopsBombs, on => _stopsBombs = on); Switch("A big ship of yours is dying", _stopsDying, on => _stopsDying = on);
        // a slow battle draws its clouds, its sky and its smoke more simply, never its ships (order 151, SpaceScene.Pace)
        var light = new HBoxContainer(); light.AddThemeConstantOverride("separation", 28); light.AddChild(Look.Words("If a battle gets slow", Letters, Look.Muted)); row = light; Switch("Keep it smooth", SpaceScene.Smoothly, on => SpaceScene.Smoothly = on); if (Meter.Words is { Length: > 0 } speed) light.AddChild(Look.Words(speed, Letters, Look.Muted));
        var both = new VBoxContainer(); both.AddThemeConstantOverride("separation", 10); both.AddChild(first); both.AddChild(stops); both.AddChild(sizes); both.AddChild(loud); both.AddChild(light);
        var room = new MarginContainer(); foreach (string side in new[] { "left", "right" }) room.AddThemeConstantOverride("margin_" + side, 24); room.AddThemeConstantOverride("margin_bottom", 18); room.AddChild(both); return room;
    }
}
