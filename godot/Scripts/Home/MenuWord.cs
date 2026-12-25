using System;
using Godot;

namespace PraedraViewer.Home;

/// <summary>A line of the home screen's menu: plain words on the picture, no box. The one under the pointer, or reached with the arrow keys, is white and wears the small blue arrow.</summary>
public partial class MenuWord : BaseButton
{
    static readonly Color White = new("ffffff"); readonly string _words, _small; const int Tall = 32;
    public string Small => _small;

    /// <param name="small">A line of small words under it.</param>
    /// <param name="name">Its name for the checks, where that is not its words.</param>
    public MenuWord(string words, Action press, string small = null, string name = null)
    {
        _words = words; _small = small; Pressed += press; FocusMode = FocusModeEnum.All; MouseDefaultCursorShape = CursorShape.PointingHand; SetMeta(UiTest.FullName, name ?? words);
        MouseEntered += () => GrabFocus(); FocusEntered += QueueRedraw; FocusExited += QueueRedraw;
    }

    static float Wide(Font f, string t, int size) => f.GetStringSize(t, HorizontalAlignment.Left, -1, size).X;
    public override Vector2 _GetMinimumSize() => new(Math.Max(260, Math.Max(Wide(Ui.Operator, _words, Tall), _small == null ? 0 : Wide(Ui.WinFace, _small, 16))), _small == null ? Tall : Tall + 24);

    public override void _Draw()
    {
        bool lit = HasFocus(); Put(this, Ui.Operator, new Vector2(0, Ui.Operator.GetAscent(Tall)), _words, Tall, lit ? White : Look.Text); if (lit) Arrow(this, new Vector2(-26, 8));
        if (_small != null) Put(this, Ui.WinFace, new Vector2(1, Tall + 2 + Ui.WinFace.GetAscent(16)), _small, 16, Look.Muted);
    }

    /// <summary>Words straight on the picture, with a black rim one point of the letters wide: they stay readable over the lights of a city.</summary>
    public static void Put(CanvasItem on, Font face, Vector2 at, string words, int size, Color colour, float wide = -1)
    {
        int point = Math.Max(1, size / 16); void Draw(Vector2 to, Color c) => on.DrawMultilineString(face, to, words, HorizontalAlignment.Left, wide, size, -1, c);
        for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) if (x != 0 || y != 0) Draw(at + new Vector2(x, y) * point, Colors.Black); Draw(at, colour);
    }

    /// <summary>The small arrow before whatever is chosen: 12 points wide, 24 high.</summary>
    public static void Arrow(CanvasItem on, Vector2 at) { for (int k = 0; k < 6; k++) on.DrawRect(new Rect2(at.X + k * 2, at.Y + k * 2, 2, 24 - k * 4), Ui.You); }
}

/// <summary>One choice of a row of them, or the one big button of a page: the only things with a line round them, as on the page before a battle.</summary>
public partial class MenuPush : BaseButton
{
    static readonly Color White = new("ffffff"), Edge = new("2a3a66"), On = new(0.106f, 0.192f, 0.286f, 0.92f), OnOver = new("1b3149"), Off = new(0.035f, 0.043f, 0.067f, 0.72f), OffOver = new(0.035f, 0.043f, 0.067f, 0.95f);
    readonly string _words, _key; readonly int _size;

    /// <param name="key">The key that does the same, small in the corner of a big button.</param>
    public MenuPush(string words, Action press, Vector2 room, ButtonGroup row = null, bool chosen = false, int size = 16, string key = null)
    {
        _words = words; _size = size; _key = key; CustomMinimumSize = room; MouseDefaultCursorShape = CursorShape.PointingHand; SetMeta(UiTest.FullName, words); FocusMode = FocusModeEnum.None; if (row != null) { ToggleMode = true; ButtonGroup = row; ButtonPressed = chosen; }
        Pressed += press; Toggled += _ => QueueRedraw(); MouseEntered += QueueRedraw; MouseExited += QueueRedraw;
    }

    public override void _Draw()
    {
        bool on = !ToggleMode || ButtonPressed, over = IsHovered(); var box = new Rect2(Vector2.Zero, Size); DrawRect(box, on ? over ? OnOver : On : over ? OffOver : Off); var line = on ? Ui.You : over ? Look.Muted : Edge;
        DrawRect(new Rect2(0, 0, Size.X, 1), line); DrawRect(new Rect2(0, Size.Y - 1, Size.X, 1), line); DrawRect(new Rect2(0, 0, 1, Size.Y), line); DrawRect(new Rect2(Size.X - 1, 0, 1, Size.Y), line);
        var face = _size == 16 ? Ui.WinFace : Ui.Operator; float wide = face.GetStringSize(_words, HorizontalAlignment.Left, -1, _size).X; DrawString(face, new Vector2(MathF.Round((Size.X - wide) / 2), MathF.Round((Size.Y - face.GetHeight(_size)) / 2 + face.GetAscent(_size))), _words, HorizontalAlignment.Left, -1, _size, on || over ? White : Look.Text);
        if (_key != null) { float w = Ui.WinFace.GetStringSize(_key, HorizontalAlignment.Left, -1, 16).X; DrawString(Ui.WinFace, new Vector2(Size.X - w - 10, Size.Y - 6), _key, HorizontalAlignment.Left, -1, 16, Look.Muted); }
    }
}

/// <summary>A side on the page where you choose yours: its name, large, and what it is about.</summary>
public partial class MenuSide : BaseButton
{
    public static readonly Vector2 Room = new(440, 130); readonly string _words, _about;
    public MenuSide(string words, string about, Action press)
    {
        _words = words; _about = about; ToggleMode = true; FocusMode = FocusModeEnum.None; MouseDefaultCursorShape = CursorShape.PointingHand; SetMeta(UiTest.FullName, words); Pressed += press; MouseEntered += QueueRedraw; MouseExited += QueueRedraw;
    }
    public override Vector2 _GetMinimumSize() => Room;
    public override void _Draw()
    {
        bool yours = ButtonPressed, over = IsHovered(); MenuWord.Put(this, Ui.Operator, new Vector2(0, Ui.Operator.GetAscent(48)), _words, 48, yours || over ? Colors.White : Look.Text); if (yours) MenuWord.Arrow(this, new Vector2(-26, 14));
        DrawMultilineString(Ui.WinFace, new Vector2(1, 58 + Ui.WinFace.GetAscent(16)), _about, HorizontalAlignment.Left, Room.X, 16, -1, yours || over ? Look.Text : Look.Muted);
    }
}
