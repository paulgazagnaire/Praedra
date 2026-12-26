using System;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The battles the player has kept, on the page before the battle, in the list on the left under "Your own battle": a click shows one, a second one on its name lets him write another, a cross takes it away, and for five seconds it can come back. rule: 69-the-big-night board, order 138</summary>
public partial class SpaceBefore
{
    const float KeptLeast = 24, KeptIn = 14; const ulong BackFor = 5000, PenAfter = 350; // points; milliseconds: the second click of a double one comes sooner than the pen
    SpaceKeptList _kept; int _keptFrom, _keptFits, _wasOn; Rect2 _keptBox; float _slid; LineEdit _pen; SpaceKept _penOf, _penFor; ulong _penAt;
    /// <summary>For the checks: what is kept, and the words of the line of one of them.</summary>
    public SpaceKeptList Keeps => _kept; public LineEdit Pen => _pen; public string Says(SpaceKept k) { var (battle, lacks) = k.Open(_data, _grounds.Keys, _leaders); return lacks != "" ? lacks : Facts(battle); }

    /// <summary>The list as the file has it; and what was shown the last time, if it is still there.</summary>
    void Kept1() { _kept = SpaceKeptList.Read(); if (_now.Kept == 0) return; if (_kept.Of(_now.Kept) is { } k) _now = k.Open(_data, _grounds.Keys, _leaders).Battle; else _now = _now with { Kept = 0 }; }
    bool CanKeep => _now is { Kept: 0, Fight: SpaceChoice.Own, Ready: true };
    void KeepIt() { if (!CanKeep) return; var k = _kept.Keep(_now, null, _data, _leaders); _keptFrom = Math.Max(0, _kept.All.ToList().IndexOf(k)); Look1(k); }
    void Look1(SpaceKept k) => Show(k.Open(_data, _grounds.Keys, _leaders).Battle);
    void TakeAway(SpaceKept k) { _wasOn = _now.Kept == k.Id ? k.Id : _wasOn == k.Id ? 0 : _wasOn; _kept.Take(k); if (_now.Kept == k.Id) Show(_own); QueueRedraw(); }
    void BringBack(SpaceKept k) { _kept.Back(k); if (_wasOn == k.Id) Look1(k); QueueRedraw(); }

    /// <summary>"5 ships against 4. You attack. Hard."</summary>
    static string Facts(SpaceChoice c) => $"{(c.Mine.Ships.Length == 1 ? "One ship" : $"{c.Mine.Ships.Length} ships")} against {(c.Theirs.Ships.Length == 1 ? "one" : c.Theirs.Ships.Length)}. {(c.Watch ? "You watch." : c.Comes switch { SpaceChoice.Role.Attack => "You attack.", SpaceChoice.Role.Defend => "You defend.", _ => "Both arrive." })} {c.Grade}.";

    /// <summary>Their lines, from y on down to the switches; what does not fit is reached with the wheel or two fingers. all: every line of the list has its words under it.</summary>
    void KeptRows(float y, float high, bool all)
    {
        _keptBox = default; var list = _kept.All; if (list.Count == 0) return; const float Two = 40; float x = Edge + KeptIn, bottom = _plan != null ? PlanTop - 6 : Size.Y - 176; int fits = Math.Max(0, (int)((bottom - y - (all || _now.Kept == 0 ? 0 : Two - high)) / high)); if (_plan == null) { _keptFits = fits; _keptFrom = Math.Clamp(_keptFrom, 0, Math.Max(0, list.Count - fits)); _keptBox = new Rect2(0, y, LinesWide + Edge + 12, bottom - y); }
        float top = y; foreach (var k in list.Skip(_keptFrom).Take(fits).ToArray())
        {
            if (k.Gone > 0)
            {
                string back = $"back {k.Id}"; const string Word = "Bring it back"; float at = x + Wide("Taken away. ") + 4; var ink = Over(back) ? White : Ui.You; Put("Taken away.", x, y + 2, Look.Muted); Put(Word, at, y + 2, ink); DrawRect(new Rect2(at, y + 21, Wide(Word), 1), new Color(ink, 0.6f)); Take(back, new Rect2(at - 6, y, Wide(Word) + 12, high), () => BringBack(k)); y += high; continue;
            }
            string row = $"kept {k.Id}", name = $"name {k.Id}", away = $"away {k.Id}"; bool on = _now.Kept == k.Id, two = all || on, over = Over(row) || Over(name) || Over(away); float tall = all ? high : two ? Two : high, room = LinesWide - KeptIn - 26; Take(row, new Rect2(0, y, LinesWide + Edge, tall), () => Look1(k), () => { Look1(k); Start(); });
            if (on) DrawRect(new Rect2(0, y, 3, two ? 38 : 22), Ui.You); if (_pen != null && _penOf == k) { _pen.Position = Whole(new Vector2(x, y + 2)); _pen.Size = new Vector2(room, Face.GetHeight(16)); DrawRect(new Rect2(x, y + 21, room, 1), Ui.You); } else Put(Short(k.Name, room), x, y + 2, on || over ? White : Look.Text);
            if (on && _pen == null) { if (Over(name)) DrawRect(new Rect2(x, y + 21, room, 1), Look.Muted); Take(name, new Rect2(x - 4, y, room + 8, 22) /* the whole line: a short name is a small target */, () => { _penFor = k; _penAt = Time.GetTicksMsec() + PenAfter; }, () => { _penFor = null; Start(); }); }
            if (two || over) { var (battle, lacks) = k.Open(_data, _grounds.Keys, _leaders); string words = _pen != null && _penOf == k ? "Enter keeps the name, Esc the old one" : on && Over(name) ? "Click to write another name" : lacks != "" ? lacks : Facts(battle); var ink = lacks != "" && words == lacks ? Ui.Warn : over ? Look.Text : Look.Muted; if (two) Put(Short(words, room), x, y + 20, ink); else { float beside = LinesWide + Edge + 8; Cloud(new Rect2(beside, y + 2, Wide(words) + 4, 20)); Put(words, beside, y + 2, lacks != "" ? ink : White); } }
            if (over || on) Cross(LinesWide - 8, y + 7, Over(away) ? Ui.Warn : Look.Muted); Take(away, new Rect2(LinesWide - 20, y, 34, Math.Min(tall, 26)), () => TakeAway(k)); y += tall;
        }
        if (list.Count > fits && fits > 0 && _plan == null) { float all1 = y - top - 6, part = Math.Max(12, all1 * fits / list.Count); DrawRect(new Rect2(LinesWide + 18, top + 2, 2, all1), Look.Line); DrawRect(new Rect2(LinesWide + 18, top + 2 + (all1 - part) * _keptFrom / (list.Count - fits), 2, part), Look.Muted); }
    }

    /// <summary>The wheel and two fingers over the kept ones move their list.</summary>
    bool Scrolls(InputEvent e)
    {
        int step = 0; if (e is InputEventMouseButton { Pressed: true } b && _keptBox.HasPoint(b.Position)) step = b.ButtonIndex switch { MouseButton.WheelUp => -1, MouseButton.WheelDown => 1, _ => 0 }; else if (e is InputEventPanGesture p && _keptBox.HasPoint(p.Position)) { _slid += p.Delta.Y * 0.5f; step = (int)_slid; _slid -= step; if (step == 0) return true; }
        if (step == 0 || _kept.All.Count <= _keptFits) return false; int from = Math.Clamp(_keptFrom + step, 0, _kept.All.Count - _keptFits); if (from != _keptFrom) { Written(true); _keptFrom = from; QueueRedraw(); } return true;
    }

    /// <summary>Five seconds later it is gone for good, but only when the pointer has left the list: its lines would move under the next click. And the pen comes when no second click did.</summary>
    void Fades()
    {
        ulong now = Time.GetTicksMsec(); foreach (var k in _kept.All.Where(k => k.Gone > 0 && now - k.Gone > BackFor && !InLines(_hand)).ToArray()) { _kept.Forget(k); QueueRedraw(); }
        if (_penFor == null || now < _penAt) return; var of = _penFor; _penFor = null; if (_now.Kept != of.Id || of.Gone > 0) return; _penOf = of; _pen = new LineEdit { Text = of.Name, MaxLength = SpaceKeptList.Longest, ContextMenuEnabled = false, CaretBlink = true, TextureFilter = TextureFilterEnum.Nearest };
        foreach (string box in new[] { "normal", "focus", "read_only" }) _pen.AddThemeStyleboxOverride(box, new StyleBoxEmpty()); _pen.AddThemeFontOverride("font", Face); _pen.AddThemeFontSizeOverride("font_size", 16); _pen.AddThemeColorOverride("font_color", White); _pen.AddThemeColorOverride("caret_color", White); _pen.AddThemeColorOverride("selection_color", new Color("2a4a7a"));
        _pen.TextSubmitted += _ => Written(true); _pen.FocusExited += () => Written(true); _pen.GuiInput += e => { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { _pen?.AcceptEvent(); Written(false); } }; AddChild(_pen); _pen.GrabFocus(); _pen.SelectAll(); QueueRedraw();
    }
    bool InLines(Vector2 p) => p.X >= 0 && p.X < LinesWide + Edge && p.Y > 60 && p.Y < Size.Y - 176;
    /// <summary>The new name stands; without a letter it is the one the game gives.</summary>
    void Written(bool keep)
    {
        if (_pen == null) return; var pen = _pen; var of = _penOf; _pen = null; _penOf = null; string text = pen.Text; pen.QueueFree(); if (keep) _kept.Call(of, SpaceKeptList.Clean(text) == "" ? SpaceKept.Called(of.Open(_data, _grounds.Keys, _leaders).Battle, _data) : text); if (IsInsideTree()) { Callable.From(() => { if (IsInsideTree() && _help == null) GrabFocus(); }).CallDeferred(); QueueRedraw(); }
    }
}
