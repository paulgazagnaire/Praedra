using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer;

/// <summary>
/// A hover card in the look of Paul's Paper frame "Character-tooltip-info" (page UIs---V2--human, 2026-12-18; export
/// design-ref/character-tooltip-2026-12-18 on branch claude/paper-character-tooltip-2026-12-18): a name at 24 px, then sections split by
/// 1 px lines, each a small arrow and a title over label ..... value rows. 258 wide in the frame: 1 px edge, 8 px padding, 240 of content.
/// Screens only.
/// </summary>
public static partial class TipCard
{
    /// <summary>The section arrow's colour in the frame (#A1ADCE, the icons' "words" light tone).</summary>
    public static readonly Color Mark = new("a1adce");
    public const int Width = 240;        // the frame's content
    const int Pad = 8, Gap = 8, Px = 16, NameSize = 24;

    /// <summary>The frame's box: #10141E, a 1 px #182139 edge, 2 px corners, 8 px inside the edge.</summary>
    public static StyleBoxFlat Box()
    {
        var b = Look.Box(Look.Bg, Look.Line, 1, 1, 1, 1, Pad + 1);
        b.SetCornerRadiusAll(2);
        return b;
    }

    /// <summary>The card's column: the name at 24 px, then the sections added with <see cref="Section"/>. When the card goes into the game's
    /// tooltip, the tooltip takes the frame's box in place of the windows' usual one.</summary>
    public static VBoxContainer Column(string name)
    {
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(Width, 0) };
        v.AddThemeConstantOverride("separation", Gap);
        v.SetMeta(UiTest.FullName, "Hover card " + name);
        v.TreeEntered += () => { if (v.GetParent() is Window tip) tip.AddThemeStyleboxOverride("panel", Box()); };
        var n = Look.Words(name, NameSize, Look.Text);
        n.CustomMinimumSize = new Vector2(Width, 30);   // the frame's 30 px line
        n.VerticalAlignment = VerticalAlignment.Center;
        v.AddChild(n);
        return v;
    }

    /// <summary>The card on its box, for a screenshot (the game's tooltip draws the box itself).</summary>
    public static PanelContainer Framed(Control card)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", Box());
        p.AddChild(card);
        return p;
    }

    /// <summary>A line, an arrow and <paramref name="title"/>, then the rows (label, value) with no gap; a label of null shows the value alone,
    /// under the row before it. Nothing when there are no rows.</summary>
    public static void Section(VBoxContainer card, string title, params (string Label, string Value)[] rows)
    {
        if (rows.Length == 0) return;
        card.AddChild(new ColorRect { Color = Look.Line, CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore });
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 0);
        var head = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", Gap);
        head.AddChild(new SectionMark { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        head.AddChild(Look.Words(title, Px, Look.Text));
        col.AddChild(head);
        foreach (var (label, value) in rows) col.AddChild(Row(label, value));
        card.AddChild(col);
    }

    /// <summary>A line, then plain notes in the quiet grey, wrapped to the card's width, with no title (what a drag or a right-click does,
    /// and the like: not in Paul's frame, kept from the hover's old words so the card still says how to use it). Nothing with no notes.</summary>
    public static void Notes(VBoxContainer card, IReadOnlyList<string> notes)
    {
        if (notes.Count == 0) return;
        card.AddChild(new ColorRect { Color = Look.Line, CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore });
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 0);
        foreach (var n in notes)
        {
            var l = Look.Words(n, Px, Look.Soft);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.AddThemeConstantOverride("line_spacing", 0);   // a wrapped note keeps the rows' 20 px line
            l.CustomMinimumSize = new Vector2(Width, 0);
            col.AddChild(l);
        }
        card.AddChild(col);
    }

    /// <summary>The label in the quiet grey, dots to 8 px short of the value, the value in the words' colour on the right.</summary>
    static Control Row(string label, string value)
    {
        var h = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 0);
        if (label != null)
        {
            h.AddChild(Look.Words(label, Px, Look.Soft));
            h.AddChild(new DotLeader { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        }
        else h.AddChild(new Control { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var v = Look.Words(value, Px, Look.Text);
        v.HorizontalAlignment = HorizontalAlignment.Right;
        h.AddChild(v);
        return h;
    }

    /// <summary>The frame's section arrow: five 2 px bars, 2, 4, 6, 4 and 2 wide, from the left.</summary>
    public partial class SectionMark : Control
    {
        static readonly int[] Bars = { 2, 4, 6, 4, 2 };
        public SectionMark() { MouseFilter = MouseFilterEnum.Ignore; CustomMinimumSize = new Vector2(6, 10); }
        public override void _Draw() { for (int i = 0; i < Bars.Length; i++) DrawRect(new Rect2(0, i * 2, Bars[i], 2), Mark); }
    }

    /// <summary>
    /// The dots between a label and its value. The frame types them as "." after two spaces, counted by hand per row; here they fill the room
    /// the row leaves, in whole dots, and stop 8 px (the frame's gap) before the value.
    /// </summary>
    public partial class DotLeader : Control
    {
        public DotLeader() { MouseFilter = MouseFilterEnum.Ignore; }
        public override Vector2 _GetMinimumSize() => new(0, Ui.WinFace.GetHeight(Px));

        public override void _Draw()
        {
            var font = Ui.WinFace;
            float lead = font.GetStringSize("  ", HorizontalAlignment.Left, -1, Px).X;
            float dot = font.GetStringSize(".", HorizontalAlignment.Left, -1, Px).X;
            if (dot <= 0) return;
            int n = (int)Math.Floor((Size.X - lead - Gap) / dot);
            if (n <= 0) return;
            float y = (Size.Y - font.GetHeight(Px)) / 2 + font.GetAscent(Px);
            DrawString(font, new Vector2(lead, y), new string('.', n), HorizontalAlignment.Left, -1, Px, Look.Soft);
        }
    }
}

/// <summary>A card whose hover is built by <see cref="Make"/> (null: the plain tooltip words). Screens only.</summary>
public partial class HoverCard : PanelContainer
{
    public Func<Control> Make;
    public override Control _MakeCustomTooltip(string forText) => Make?.Invoke();
}
