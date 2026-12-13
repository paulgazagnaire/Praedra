using System;
using System.Collections.Generic;
using System.Linq;
using Praedra.Core.TacticalBattle;
using Godot;

namespace PraedraViewer.Battle;

// Answers to the player's hands (Admiral's list after the orders film, #604): what the screen says back when an order is given, refused or
// missed. A note beside the cursor (where the eyes are) as well as in the messages; one sighting line per enemy unit a battle.
public partial class TacticalScreen
{
    /// <summary>Enemy units already announced: a unit that slips out of sight and back is not "sighted" again (film: the Barricade 6 times a minute).</summary>
    readonly HashSet<int> _sightedOnce = new();

    /// <summary>True the first time this enemy unit is seen in this battle.</summary>
    bool FirstSighting(int id) => _sightedOnce.Add(id);

    Label _cursorNote;
    double _cursorNoteUntil;
    Vector2 _mouseAt = new(-1000, -1000);

    /// <summary>A short line beside the mouse for a few seconds: a refused or missed order is answered where the player looks.</summary>
    void CursorNote(string text, Color c, double seconds = 4)
    {
        if (_cursorNote == null)
        {
            _cursorNote = Ui.Label("", null, c, 14, wrap: false);
            _cursorNote.MouseFilter = MouseFilterEnum.Ignore;
            _cursorNote.AddThemeColorOverride("font_outline_color", Colors.Black);
            _cursorNote.AddThemeConstantOverride("outline_size", 6);
            AddChild(_cursorNote);
        }
        _cursorNote.Text = text;
        _cursorNote.AddThemeColorOverride("font_color", c);
        _cursorNote.Size = Vector2.Zero;
        _cursorNoteUntil = Time.GetTicksMsec() / 1000.0 + seconds;
        _cursorNote.Visible = true;
        CursorNoteProcess();
    }

    void CursorNoteProcess()
    {
        if (_cursorNote == null || !_cursorNote.Visible) return;
        double left = _cursorNoteUntil - Time.GetTicksMsec() / 1000.0;
        if (left <= 0) { _cursorNote.Visible = false; return; }
        _cursorNote.Modulate = new Color(1, 1, 1, (float)Math.Min(1, left / 0.6));
        var view = GetViewportRect().Size;
        var at = _mouseAt + new Vector2(20, -30);
        at.X = Math.Min(at.X, view.X - _cursorNote.Size.X - 8);
        at.Y = Math.Max(at.Y, 8);
        _cursorNote.Position = at;
    }

    /// <summary>A ring that breathes round a picked unit's marker, so the pick is seen at a glance among many markers.</summary>
    static void PickPulse(CanvasItem ci, Vector2 p, float r)
    {
        float t = (float)(Time.GetTicksMsec() / 1000.0);
        float k = 0.5f + 0.5f * Mathf.Sin(t * 5f);
        ci.DrawArc(p, r + 3 * k, 0, Mathf.Tau, 32, new Color(0, 0, 0, 0.6f), 4);
        ci.DrawArc(p, r + 3 * k, 0, Mathf.Tau, 32, new Color(1, 1, 1, 0.45f + 0.45f * k), 2);
    }

    /// <summary>R held (by its place on the keyboard): the picked ship's firing sides are drawn.</summary>
    static bool ReachKeyHeld => Input.IsPhysicalKeyPressed(Key.R) || Input.IsKeyPressed(Key.R);

    // ---------------------------------------------------------------- moves: who goes where, and the facing given

    /// <summary>The facing each ship was told to arrive with, on the hex it goes to: kept on screen until it gets there (Admiral, after #604).</summary>
    readonly Dictionary<int, (Tile Goal, int Facing)> _arrive = new();

    void RememberArrival(IReadOnlyList<int> units, Tile dest, int facing, bool append)
    {
        if (facing < 0) { if (!append) foreach (var id in units) _arrive.Remove(id); return; }
        foreach (var (id, goal) in _b.PreviewMove(_eyes, units.ToList(), dest)) _arrive[id] = (goal, facing);
    }

    void DrawArrivalFacings()
    {
        foreach (var id in _arrive.Keys.ToList())
        {
            var (goal, f) = _arrive[id];
            var u = Own(id);
            if (u == null || u.Order != Praedra.Core.TacticalBattle.OrderKind.Move || (u.Anchor == goal && u.Facing == f)) { _arrive.Remove(id); continue; }
            var c = TacticalLook.World(goal);
            float a = _sel.Contains(id) ? 0.95f : 0.35f;
            TacticalLook.Chevron(_over, c, f, new Color(TacticalLook.YouLight, a), 0.34f, 8f);
        }
    }

    /// <summary>While a move is dragged: each picked ship's name beside its ghost.</summary>
    void PaintGhostNames(CanvasItem ci, Font font)
    {
        if (_drag is not { Attack: < 0, Defend: < 0 } || _ghosts.Count < 2) return;
        foreach (var (id, dest) in _ghosts)
        {
            var w = TacticalLook.World(dest);
            if (_cam.IsPositionBehind(w)) continue;
            Text(ci, font, _cam.UnprojectPosition(w) + new Vector2(14, -10), NameOf(id), TacticalLook.YouLight);
        }
    }

    // ---------------------------------------------------------------- who attacks, and the pause

    /// <summary>
    /// A picked ship attacking from off screen: its name where its attack line enters the screen, so the line says who is attacking (orders
    /// film: orange lines ran off screen to attackers nobody could see). Lines are drawn only for picked ships (DrawDynamic).
    /// </summary>
    void PaintOffscreenAttackers(CanvasItem ci, Font font)
    {
        var view = new Rect2(Vector2.Zero, GetViewportRect().Size).Grow(-24);
        foreach (var u in PickedOwn())
        {
            if (u.Order != OrderKind.Attack || u.OrderTarget < 0 || TargetPoint(u.OrderTarget) is not Vector3 tw || !_draw.TryGetValue(u.Id, out var d)) continue;
            if (_cam.IsPositionBehind(tw)) continue;
            var tp = _cam.UnprojectPosition(tw);
            bool behind = _cam.IsPositionBehind(d.Shown);
            var sp = behind ? tp + (tp - view.GetCenter()) * 4 : _cam.UnprojectPosition(d.Shown);
            if (view.HasPoint(sp) || !view.HasPoint(tp)) continue;
            // walk from the target toward the attacker to the screen's edge
            var at = tp;
            var step = (sp - tp) / 64f;
            for (int i = 0; i < 64 && view.HasPoint(at + step); i++) at += step;
            ci.DrawCircle(at, 4, TacticalLook.Enemy);
            Text(ci, font, at + new Vector2(at.X > view.GetCenter().X ? -10 - font.GetStringSize(NameOf(u.Id), HorizontalAlignment.Left, -1, 16).X : 10, -6), NameOf(u.Id), TacticalLook.YouLight);
        }
    }

    /// <summary>Paused: one word, big, over the top of the field.</summary>
    void PaintPaused(CanvasItem ci, Font font)
    {
        if (!_paused || _ended || _b.Phase != Phase.Running) return;
        const string w = "PAUSED";
        var size = font.GetStringSize(w, HorizontalAlignment.Left, -1, 40);
        var at = new Vector2(GetViewportRect().Size.X / 2 - size.X / 2, 250);
        ci.DrawStringOutline(font, at, w, HorizontalAlignment.Left, -1, 40, 8, new Color(0, 0, 0, 0.85f));
        ci.DrawString(font, at, w, HorizontalAlignment.Left, -1, 40, new Color(1, 1, 1, 0.92f));
    }
}
