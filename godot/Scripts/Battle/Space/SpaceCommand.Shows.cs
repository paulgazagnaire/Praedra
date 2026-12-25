using System;
using Godot;

namespace PraedraViewer.Battle.Space;

// What the field always shows, chosen on the "?" page (70-the-battle-screen, C5). Alt held down shows all of it, whatever is chosen here. The computer keeps it for the next battle.
public partial class SpaceCommand
{
    const string ShowsFile = "user://space-shows.cfg";
    bool _sights = true, _circles = true, _ways = true;

    /// <summary>For measuring: nothing but the ships.</summary>
    public void Bare() => _sights = _circles = _ways = _faces = false;

    void ShowsAsKept()
    {
        if (ByHand > 0) return; var c = new ConfigFile(); if (c.Load(ShowsFile) != Error.Ok) return; bool Has(string what) => c.GetValue("shows", what, true).AsBool(); (_sights, _circles, _ways, _faces) = (Has("sight"), Has("reach"), Has("ways"), Has("faces"));
    }

    void KeepShows()
    {
        if (ByHand > 0) return; var c = new ConfigFile(); c.SetValue("shows", "sight", _sights); c.SetValue("shows", "reach", _circles); c.SetValue("shows", "ways", _ways); c.SetValue("shows", "faces", _faces); c.Save(ShowsFile);
    }

    /// <summary>The switches in one line.</summary>
    Control Switches()
    {
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 28); row.AddChild(Look.Words("On the field", Letters, Look.Muted));
        void Switch(string text, bool on, Action<bool> does)
        {
            var b = new CheckBox { Text = text, ButtonPressed = on, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand }; b.AddThemeFontOverride("font", Ui.WinFace); b.AddThemeFontSizeOverride("font_size", Letters); b.AddThemeConstantOverride("h_separation", 8);
            b.AddThemeIconOverride("checked", Ui.TickIcon(true, false)); b.AddThemeIconOverride("unchecked", Ui.TickIcon(false, false)); foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" }) b.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
            foreach (string state in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color" }) b.AddThemeColorOverride(state, state == "font_color" ? Look.Muted : Look.Text); b.Toggled += now => { does(now); KeepShows(); }; row.AddChild(b);
        }
        Switch("What a move will see", _sights, on => _sights = on); Switch("Reach of the guns", _circles, on => _circles = on); Switch("The ways of your ships", _ways, on => _ways = on); Switch("Faces in battle", _faces, on => _faces = on);
        var room = new MarginContainer(); foreach (string side in new[] { "left", "right" }) room.AddThemeConstantOverride("margin_" + side, 24); room.AddThemeConstantOverride("margin_bottom", 18); room.AddChild(row); return room;
    }
}
