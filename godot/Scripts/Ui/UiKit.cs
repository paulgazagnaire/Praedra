using System;
using System.Collections.Generic;
using Godot;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// The look of every screen in one place: the colour tokens, the two typefaces, the Theme every control reads, and small factories
/// (buttons, labels, cards, stat rows, bars) so the screens build the same parts the same way. Screens only; no rule lives here.
/// Colours: blue is always you and orange the enemy, whichever side you play (Paul's layout canvas, 2026-10-26); blue/orange stays
/// readable for colour-blind players where green/orange does not, and every state that matters also has a shape or a word.
/// </summary>
public static class Ui
{
    // ---------------------------------------------------------------- colour tokens
    // Paul's mockup (2026-10-28): a near-black, neutral (not blue) ground with small dark pieces floating on the map; colour is kept for
    // meaning only: blue you, orange the enemy, amber "needs you", red danger. Grey text is a little brighter than the mockup's, for long play.
    public static readonly Color MapBg = new("111214");
    public static readonly Color Chrome = new("0b0b0d");
    public static readonly Color Panel = new("141518");
    public static readonly Color Panel2 = new("1b1c20");
    public static readonly Color Hover = new("25272c");
    public static readonly Color CardBg = new("121316");      // a card on a window (the sector window's systems)
    public static readonly Color CardHoverBg = new("17181c");
    public static readonly Color PlanetSky = new("040405");     // the black behind a planet picture
    static readonly Color _line = new("232529"), _lineHi = new("383b42");
    static readonly Color _text = new("ecebe8"), _text2 = new("b0b2b7"), _text3 = new("84878e");
    // inside a window (see Window() below) the same names give the window's greys, so every helper draws the window look there
    public static Color Line => InWindow ? WinLine : _line;
    public static Color LineHi => InWindow ? WinLine : _lineHi;
    /// <summary>Names and values (off-white; in a window #BABABA).</summary>
    public static Color Text => InWindow ? WinActive : _text;
    /// <summary>Text you read (light grey; in a window #BABABA).</summary>
    public static Color Text2 => InWindow ? WinText : _text2;
    /// <summary>Quiet text (mid grey; in a window #BABABA too: it stays readable).</summary>
    public static Color Text3 => InWindow ? WinText : _text3;
    /// <summary>What you don't know yet: an unexplored name, an empty place (in a window #54638A: the frames of 2026-11-28 never set words
    /// in #3A4562, and these are read, Ponytail on #446). What can't be used is greyed with <see cref="WinDim"/> as a disabled control.</summary>
    public static Color Dimmed => InWindow ? Look.Soft : _text3;
    public static readonly Color You = new("5aa9f0");
    public static readonly Color YouDeep = new("1b3149");
    public static readonly Color Enemy = new("f08047");
    public static readonly Color EnemyDeep = new("432617");
    public static readonly Color Neutral = new("9a9ca2");
    public static readonly Color Danger = new("ff6b6b");
    public static readonly Color DangerDeep = new("361719");
    public static readonly Color Warn = new("eab04a");
    public static readonly Color WarnDeep = new("33280f");
    public static readonly Color Good = new("5ccb8a");
    public static readonly Color GoodDeep = new("16301f");
    public static readonly Color Gold = new("f0d27a");
    public static readonly Color Mission = new("b58cff");
    public static readonly Color LeaderRoute = new("7fd3f7");

    /// <summary>The colour of a holder as the player sees it: blue = you, orange = the enemy, grey = nobody.</summary>
    public static Color OwnerColor(Side? owner, Side player) => owner == null ? Neutral : owner == player ? You : Enemy;

    /// <summary>A message's colour, the same in the note under the top bar, the message card and the log: red bad, amber a warning or a
    /// battle, green good, <paramref name="plain"/> otherwise. Never blue: blue only means yours (impeccable critique 2026-11-14).</summary>
    public static Color KindColor(MsgKind k, Color plain) => k switch { MsgKind.Bad => Danger, MsgKind.Warn or MsgKind.Battle => Warn, MsgKind.Good => Good, _ => plain };

    // ---------------------------------------------------------------- the window look
    // Paul's Paper frame "styles" (2026-11-11) and his answers of 2026-11-14 ("All A", "Apply the KISS principle. Make the ui as simple and
    // as clean/clear as possible"): inside a window, one text face (Space Grotesk then; Pixel Operator since Paul's frames of 2026-11-28),
    // a few greys (blue-greys since then) and the meaning colours above. No fills, no rounded corners, no divider lines. The greys are those of his Infrastructure design (Paper, 2026-11-18; see Look), which Paul gave
    // to every window (2026-11-19, answer 10): one grey for the words you read, as the design has, and the bluish #909EBD only for the
    // window buttons.
    public static readonly Color WinActive = Look.Text;     // #B8C2E0 names, values, the chosen tab, links, the window's name
    public static readonly Color WinText = Look.Text;       // #B8C2E0 every other line you read, small labels
    public static readonly Color WinHover = Look.Soft;      // #54638A the outline under the mouse (a button: #182139, hover, then #B8C2E0 pressed)
    public static readonly Color WinButtonInk = Look.Soft;   // #54638A the window buttons ⋮⋮ – × (the frames of 2026-11-28)
    public static readonly Color WinDim = Look.Dim;         // #3A4562 greyed out: a control or card that can't be used (not researched)
    public static readonly Color WinLine = Look.Edge;       // #182139 the outline of tiles, bar tracks, empty slots
    /// <summary>The edge of a window and of the pieces on the map: lighter than the lines inside, so a window stands off the map
    /// (Paul 2026-11-14 chose a lighter edge; #606060 is 2.9:1 on the window's #141416).</summary>
    public static readonly Color WinEdge = new("606060");

    static int _inWindow;
    /// <summary>True while a window's content is being built: the colours and faces above then give the window look.</summary>
    public static bool InWindow => _inWindow > 0;
    /// <summary><c>using (Ui.Window()) { ... }</c>: what is built inside gets the window look (colours, faces). Screens build on one thread.</summary>
    public static WindowScope Window() { _inWindow++; return new WindowScope(); }
    public readonly struct WindowScope : IDisposable { public void Dispose() => _inWindow--; }

    // ---------------------------------------------------------------- type
    static FontFile _regular, _medium, _semibold, _mono, _monoMedium, _grotesk, _groteskMedium, _pixel;
    static Font InterRegular => _regular ??= LoadFont("res://fonts/Inter-Regular.otf");
    static Font InterMedium => _medium ??= LoadFont("res://fonts/Inter-Medium.otf");
    static Font InterSemiBold => _semibold ??= LoadFont("res://fonts/Inter-SemiBold.otf");
    /// <summary>Space Grotesk (Florian Karsten, SIL OFL): the text of the windows (Paul's "styles" frame). Two weights only.</summary>
    public static Font Grotesk => _grotesk ??= LoadFont("res://fonts/SpaceGrotesk-Regular.ttf");
    public static Font GroteskMedium => _groteskMedium ??= LoadFont("res://fonts/SpaceGrotesk-Medium.ttf");
    public static Font Regular => InWindow ? WinFace : InterRegular;
    public static Font Medium => InWindow ? WinFace : InterMedium;
    public static Font SemiBold => InWindow ? WinFace : InterSemiBold;
    /// <summary>Titles: Inter SemiBold (the mockup's names are a plain sans).</summary>
    public static Font Display => SemiBold;

    /// <summary>BitPotion (Joeb Rogers, CC BY 4.0), the pixel face of the names. The file is shared with the sector tiles, so it gets no
    /// fallback of its own: a fallback's taller line would make every line that uses the face taller.</summary>
    static FontFile PixelFace => _pixel ??= LoadFont("res://fonts/BitPotion.ttf");

    static FontFile _operator, _operatorBold;
    /// <summary>Pixel Operator (Jayvee Enaguas, CC0): the face of the top bar and Sibyl's panel since Paul's frames "ui-update-nov-24" and
    /// "ui-update-nov-26" (2026-11-26). 16 px is its own grid (1600 units to the em, 100 to a font pixel), so 16, 24, 32 and 40 stay crisp.</summary>
    public static Font Operator => _operator ??= LoadFont("res://fonts/PixelOperator.ttf");
    /// <summary>Pixel Operator Bold: the advisor's name in the top bar ("Sibyl").</summary>
    public static Font OperatorBold => _operatorBold ??= LoadFont("res://fonts/PixelOperator-Bold.ttf");

    static Font _winFace;
    /// <summary>The windows' words since Paul's frames of 2026-11-28 (Fleet, Ground, Infrastructure; the face of Sibyl's panel before them):
    /// Pixel Operator 16 with 2 px above and below each line, the frames' 16/20. No second face behind it: a fallback face makes every line
    /// as tall as its own, so the few signs it lacks (⋮, ▾, −, →) come from the system's fonts.</summary>
    public static Font WinFace => _winFace ??= Operator == null ? ThemeDB.FallbackFont : new FontVariation { BaseFont = Operator, SpacingTop = 2, SpacingBottom = 2 };

    /// <summary>Pixel Operator's sizes in a window: 16 is its own grid, so the old body sizes (10 to 19) become 16, the section sizes 24, the
    /// names 32; a size of 40 or more (the victory's 96) stays.</summary>
    public static int WinSize(int size) => size <= 0 ? 0 : size < 20 ? 16 : size < 28 ? 24 : size < 40 ? 32 : size;

    /// <summary>A window's name (the frames of 2026-11-28): Pixel Operator 32 in capitals, 24 when the name is too long for that.</summary>
    public const int TitleBig = 32, TitleSmall = 24;
    static Font _title;
    /// <summary>The name's face: Pixel Operator with 4 px above and below, the frames' 40 px line at 32 px.</summary>
    public static Font TitleFont => _title ??= Operator == null ? ThemeDB.FallbackFont : new FontVariation { BaseFont = Operator, SpacingTop = 4, SpacingBottom = 4 };
    /// <summary>The name size that fits: <paramref name="room"/> px wide at 32 px, else 24 px.</summary>
    public static int TitleSize(string upper, float room) =>
        TitleFont.GetStringSize(upper, HorizontalAlignment.Left, -1, TitleBig).X <= room ? TitleBig : TitleSmall;

    /// <summary>A window's name size: 48 (three screen pixels to a font pixel, so it stays crisp), 32 when the name is too long for that.</summary>
    public const int NameBig = 48, NameSmall = 32;
    static readonly Dictionary<(int, bool), Font> _names = new();
    /// <summary>The window name face at 48 or 32 px: BitPotion with the empty band above its capitals and its descent trimmed, so the line
    /// is about as tall as the capitals (the frame's 24 px line under a 44 px name). A name with a letter BitPotion lacks (É, Ñ) gets
    /// Space Grotesk for that letter, and that font's taller line with it.</summary>
    public static Font NameFont(int size, string name = null)
    {
        bool fb = false;
        if (name != null && PixelFace != null)
            foreach (char c in name) if (!char.IsWhiteSpace(c) && !PixelFace.HasChar(c)) { fb = true; break; }
        if (_names.TryGetValue((size, fb), out var f)) return f;
        if (PixelFace == null) return ThemeDB.FallbackFont;
        // BitPotion: 1024 units to the em, ascent 682, descent 128, capitals 448 high: a third of the line above the capitals is empty
        var v = new FontVariation { BaseFont = PixelFace, SpacingTop = -size / 6, SpacingBottom = -size / 8 };
        if (fb && GroteskMedium != null) v.Fallbacks = new Godot.Collections.Array<Font> { GroteskMedium };
        return _names[(size, fb)] = v;
    }

    /// <summary>The name that fits: <paramref name="room"/> px wide at 48 px, else 32 px.</summary>
    public static int NameSize(string upper, float room) =>
        NameFont(NameBig, upper).GetStringSize(upper, HorizontalAlignment.Left, -1, NameBig).X <= room ? NameBig : NameSmall;

    /// <summary>A section's title in a window (the frames of 2026-11-28: FLEET ACTIONS, BUILDINGS, BUILD): the words' face and size in
    /// capitals, as light as the words.</summary>
    public static Font SectionFont => WinFace;
    public const int SectionSize = 16;

    static Font _glyphs;
    /// <summary>The window buttons' face (⋮⋮ – × ‹ ›): JetBrains Mono 24 px, its line trimmed to the frame's 24 px box.</summary>
    public static Font GlyphFont => _glyphs ??= new FontVariation { BaseFont = Mono ?? ThemeDB.FallbackFont, SpacingTop = -4, SpacingBottom = -4 };
    static Font _grip;
    /// <summary>The ⋮⋮ grip: the glyph face with its two columns of dots drawn about 10 px apart, so the pair fits the 24 px button.</summary>
    public static Font GripFont => _grip ??= new FontVariation { BaseFont = Mono ?? ThemeDB.FallbackFont, SpacingTop = -4, SpacingBottom = -4, SpacingGlyph = -5 };
    /// <summary>JetBrains Mono (OFL): captions, buttons, numbers and the map's HUD, as in Paul's mockup.</summary>
    public static Font Mono => _mono ??= LoadFont("res://fonts/JetBrainsMono-Regular.ttf");
    public static Font MonoMedium => _monoMedium ??= LoadFont("res://fonts/JetBrainsMono-Medium.ttf");

    static FontFile LoadFont(string path)
    {
        var f = GD.Load<FontFile>(path);
        if (f == null) { GD.PrintErr("Missing font " + path); return null; }
        return f;
    }

    /// <summary>Tabular figures, so columns of numbers line up and a ticking number does not wobble.</summary>
    static Font Tabular(Font f)
    {
        if (f == null) return ThemeDB.FallbackFont;
        var v = new FontVariation { BaseFont = f };
        v.OpentypeFeatures = new Godot.Collections.Dictionary { { TextServerManager.GetPrimaryInterface().NameToTag("tnum"), 1 } };
        return v;
    }

    static Font _num, _numBold, _caps, _tableFont;
    /// <summary>Inter with tabular figures: tables keep a proportional face (the mono one is too wide for eight columns).</summary>
    public static Font TableFont => _tableFont ??= Tabular(InterMedium);
    /// <summary>Numbers: JetBrains Mono; in a window the words' face (Pixel Operator's figures are all one width).</summary>
    public static Font Num => InWindow ? WinFace : _num ??= Mono ?? Tabular(InterMedium);
    public static Font NumBold => InWindow ? WinFace : _numBold ??= MonoMedium ?? Tabular(InterSemiBold);
    /// <summary>Small capitals for captions and section heads: the mono face with a little letter spacing; in a window plain Space Grotesk
    /// capitals with no extra spacing, like the frame's tabs (Pixel Operator since 2026-11-28).</summary>
    public static Font Caps => InWindow ? WinFace : _caps ??= new FontVariation { BaseFont = Mono ?? ThemeDB.FallbackFont, SpacingGlyph = 1 };

    // ---------------------------------------------------------------- sizes (at 100 % UI size; the Settings slider scales the whole window)
    public const int Body = 15;
    public const int Small = 13;
    public const int Tiny = 12;

    // ---------------------------------------------------------------- spacing: one scale, so every gap means something
    // Gap = between the lines of one thing; Block = between two things you can tell apart (two rows, two cards);
    // Group = before a new section; Pad = inside a card or a tile.
    public const int Gap = 4;
    public const int Block = 8;
    public const int Group = 20;
    public const int Pad = 14;

    // ---------------------------------------------------------------- the theme
    static Theme _theme;

    /// <summary>Corners at least this round are circles (a leader's portrait) and stay round; every other box is square (Paul 2026-11-14:
    /// "Make the ui as simple and as clean/clear as possible", after his "styles" frame's square window).</summary>
    const int RoundFrom = 16;

    public static StyleBoxFlat Box(Color bg, int radius = 6, Color? border = null, int borderWidth = 1, int padX = 10, int padY = 6)
    {
        bool round = radius >= RoundFrom;
        var s = new StyleBoxFlat { BgColor = bg, AntiAliasing = round };
        s.SetCornerRadiusAll(round ? radius : 0);
        if (border is Color b) { s.BorderColor = b; s.SetBorderWidthAll(borderWidth); }
        s.ContentMarginLeft = padX; s.ContentMarginRight = padX; s.ContentMarginTop = padY; s.ContentMarginBottom = padY;
        return s;
    }

    static StyleBoxFlat Underline(Color c, int width)
    {
        var s = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0), BorderColor = c };
        s.BorderWidthBottom = width;
        s.ContentMarginLeft = 10; s.ContentMarginRight = 10; s.ContentMarginTop = 6; s.ContentMarginBottom = 6;
        return s;
    }

    static void ButtonStyle(Theme t, string type, Color bg, Color border, Color hoverBg, Color hoverBorder, Color pressedBg, Color pressedBorder, Color font, Color fontHover, int radius = 6, int padX = 12, int padY = 6)
    {
        t.SetStylebox("normal", type, Box(bg, radius, border, 1, padX, padY));
        t.SetStylebox("hover", type, Box(hoverBg, radius, hoverBorder, 1, padX, padY));
        t.SetStylebox("pressed", type, Box(pressedBg, radius, pressedBorder, 1, padX, padY));
        t.SetStylebox("hover_pressed", type, Box(pressedBg, radius, hoverBorder, 1, padX, padY));
        t.SetStylebox("disabled", type, Box(new Color(bg, bg.A * 0.55f), radius, new Color(border, border.A * 0.5f), 1, padX, padY));
        t.SetStylebox("focus", type, new StyleBoxEmpty());
        t.SetColor("font_color", type, font);
        t.SetColor("font_hover_color", type, fontHover);
        t.SetColor("font_pressed_color", type, fontHover);
        t.SetColor("font_hover_pressed_color", type, fontHover);
        t.SetColor("font_focus_color", type, font);
        t.SetColor("font_disabled_color", type, new Color(Text3, 0.75f));
    }

    public static Theme Theme
    {
        get
        {
            if (_theme != null) return _theme;
            int was = _inWindow;
            _inWindow = 0; // the screens' theme always has the plain look, wherever it is first asked for
            try { return _theme = BuildTheme(); } finally { _inWindow = was; }
        }
    }

    static Theme BuildTheme()
    {
        {
            var t = new Theme { DefaultFont = Regular, DefaultFontSize = Body };

            // labels
            t.SetColor("font_color", "Label", Text);
            t.SetColor("font_outline_color", "Label", new Color(0, 0, 0, 0.9f));
            t.SetTypeVariation("Title", "Label");
            t.SetFont("font", "Title", Display); t.SetFontSize("font_size", "Title", 22);
            t.SetTypeVariation("Subtitle", "Label");
            t.SetFont("font", "Subtitle", Display); t.SetFontSize("font_size", "Subtitle", 18);
            t.SetTypeVariation("Section", "Label");
            t.SetFont("font", "Section", Caps); t.SetFontSize("font_size", "Section", 12); t.SetColor("font_color", "Section", Text3);
            t.SetTypeVariation("Dim", "Label");
            t.SetColor("font_color", "Dim", Text2);
            t.SetTypeVariation("Hint", "Label");
            t.SetColor("font_color", "Hint", Text3); t.SetFontSize("font_size", "Hint", Small);
            t.SetTypeVariation("Strong", "Label");
            t.SetFont("font", "Strong", SemiBold);
            t.SetTypeVariation("Number", "Label");
            t.SetFont("font", "Number", NumBold); t.SetFontSize("font_size", "Number", 16);
            t.SetTypeVariation("StatLabel", "Label");
            t.SetFont("font", "StatLabel", Caps); t.SetFontSize("font_size", "StatLabel", 11); t.SetColor("font_color", "StatLabel", Text3);

            // buttons
            t.SetFont("font", "Button", MonoMedium ?? Medium);
            t.SetFontSize("font_size", "Button", 14);
            ButtonStyle(t, "Button", Panel2, Panel2, Hover, LineHi, new Color("2e3036"), new Color("4a4d55"), Text, Colors.White);
            t.SetConstant("h_separation", "Button", 6);
            t.SetTypeVariation("Primary", "Button");
            // the main action of a piece: a lighter grey block (blue stays the colour of your side, not of buttons)
            ButtonStyle(t, "Primary", new Color("33363c"), new Color("464950"), new Color("3d4047"), new Color("5a5e66"), new Color("2a2c31"), new Color("5a5e66"), Colors.White, Colors.White);
            t.SetTypeVariation("DangerButton", "Button");
            ButtonStyle(t, "DangerButton", DangerDeep, new Color(Danger, 0.8f), new Color("4a2025"), Danger, new Color("2d1316"), Danger, new Color("ffd2d2"), Colors.White);
            t.SetTypeVariation("WarnButton", "Button");
            ButtonStyle(t, "WarnButton", WarnDeep, new Color(Warn, 0.7f), new Color("4a3d1b"), Warn, new Color("2d2611"), Warn, new Color("ffeeb8"), Colors.White);
            // a clickable row (a fleet, a system, a leader in a list): a tile with its own edge, so it reads as something to click;
            // hover lifts it (brighter fill and edge), pressed turns it blue
            t.SetTypeVariation("Row", "Button");
            ButtonStyle(t, "Row", Panel, Line, Hover, new Color("4a4d55"), YouDeep, You, Text, Colors.White, 6, 12, 8);
            t.SetFont("font", "Row", Regular); t.SetFontSize("font_size", "Row", Body);
            // a row inside a menu or a table (menu items, search hits, the build table): no edge until hovered, the list draws the frame
            t.SetTypeVariation("Flat", "Button");
            ButtonStyle(t, "Flat", new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), Hover, new Color(0, 0, 0, 0), new Color("2e3036"), new Color(0, 0, 0, 0), Text2, Colors.White, 5, 10, 6);
            t.SetFontSize("font_size", "Flat", 13);
            // a tab: underline when chosen
            t.SetTypeVariation("Tab", "Button");
            t.SetStylebox("normal", "Tab", Underline(new Color(0, 0, 0, 0), 3));
            t.SetStylebox("hover", "Tab", Underline(LineHi, 3));
            t.SetStylebox("pressed", "Tab", Underline(You, 3));
            t.SetStylebox("hover_pressed", "Tab", Underline(You, 3));
            t.SetStylebox("disabled", "Tab", Underline(new Color(0, 0, 0, 0), 3));
            t.SetStylebox("focus", "Tab", new StyleBoxEmpty());
            t.SetColor("font_color", "Tab", Text3); t.SetColor("font_hover_color", "Tab", Text); t.SetColor("font_pressed_color", "Tab", Text);
            t.SetColor("font_hover_pressed_color", "Tab", Text); t.SetColor("font_focus_color", "Tab", Text3);
            t.SetFont("font", "Tab", MonoMedium ?? SemiBold); t.SetFontSize("font_size", "Tab", 13);
            // a chip: small toggle (speeds, filters, layers)
            t.SetTypeVariation("Chip", "Button");
            ButtonStyle(t, "Chip", new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), Hover, new Color(0, 0, 0, 0), new Color("2e3036"), new Color(0, 0, 0, 0), Text3, Text, 5, 8, 4);
            t.SetFontSize("font_size", "Chip", 13);
            // a window's tab: a chip with less side padding, so four tabs fit one row of a column (QA-90)
            t.SetTypeVariation("TabChip", "Button");
            ButtonStyle(t, "TabChip", new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), Hover, new Color(0, 0, 0, 0), new Color("2e3036"), new Color(0, 0, 0, 0), Text3, Text, 5, 5, 4);
            t.SetFontSize("font_size", "TabChip", 13);
            // a link-looking button
            t.SetTypeVariation("Link", "Button");
            ButtonStyle(t, "Link", new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), Text3, Text, 4, 2, 1);
            t.SetFontSize("font_size", "Link", Small);

            // the floating pieces on the map: a square dark button (the menu), and the clock's play and pause, lit when they are the state
            t.SetTypeVariation("Hud", "Button");
            // (the window's surface and edge, Paul 2026-11-14: the pieces on the map look like the windows)
            ButtonStyle(t, "Hud", Chrome, WinEdge, Panel2, WinText, Hover, WinText, Text2, Colors.White, 0, 10, 6);
            // a row of the layers list: quiet until hovered, a lit block when chosen
            t.SetTypeVariation("Layer", "Button");
            ButtonStyle(t, "Layer", new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), Panel2, new Color(0, 0, 0, 0), new Color("2a2c31"), new Color(0, 0, 0, 0), Text3, Text, 6, 10, 5);
            t.SetColor("font_pressed_color", "Layer", Colors.White); t.SetColor("font_hover_pressed_color", "Layer", Colors.White);
            t.SetFontSize("font_size", "Layer", 13);
            t.SetTypeVariation("Clock", "Button");
            ButtonStyle(t, "Clock", new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), Panel2, new Color(0, 0, 0, 0), Hover, new Color(0, 0, 0, 0), Text3, Text, 7, 6, 4);
            t.SetFontSize("font_size", "Clock", 16);
            t.SetTypeVariation("ClockOn", "Button");
            ButtonStyle(t, "ClockOn", new Color("2e3036"), new Color(0, 0, 0, 0), new Color("383b42"), new Color(0, 0, 0, 0), Hover, new Color(0, 0, 0, 0), Colors.White, Colors.White, 7, 6, 4);
            t.SetFontSize("font_size", "ClockOn", 16);

            // check boxes and switches: drawn here (Godot's default icons are faint on a dark panel)
            t.SetIcon("checked", "CheckButton", SwitchIcon(true, false)); t.SetIcon("unchecked", "CheckButton", SwitchIcon(false, false));
            t.SetIcon("checked_disabled", "CheckButton", SwitchIcon(true, true)); t.SetIcon("unchecked_disabled", "CheckButton", SwitchIcon(false, true));
            t.SetIcon("checked", "CheckBox", TickIcon(true, false)); t.SetIcon("unchecked", "CheckBox", TickIcon(false, false));
            t.SetIcon("checked_disabled", "CheckBox", TickIcon(true, true)); t.SetIcon("unchecked_disabled", "CheckBox", TickIcon(false, true));
            t.SetConstant("h_separation", "CheckBox", 8); t.SetConstant("h_separation", "CheckButton", 10);
            foreach (var cb in new[] { "CheckBox", "CheckButton" })
            {
                t.SetStylebox("normal", cb, Box(new Color(0, 0, 0, 0), 5, null, 0, 6, 4));
                t.SetStylebox("hover", cb, Box(Hover, 5, null, 0, 6, 4));
                t.SetStylebox("pressed", cb, Box(new Color(0, 0, 0, 0), 5, null, 0, 6, 4));
                t.SetStylebox("hover_pressed", cb, Box(Hover, 5, null, 0, 6, 4));
                t.SetStylebox("focus", cb, new StyleBoxEmpty());
                t.SetColor("font_color", cb, Text); t.SetColor("font_hover_color", cb, Colors.White); t.SetColor("font_pressed_color", cb, Text);
                t.SetColor("font_hover_pressed_color", cb, Colors.White); t.SetColor("font_focus_color", cb, Text);
            }

            // panels, separators, scroll bars, inputs, tooltips
            t.SetStylebox("panel", "PanelContainer", Box(Chrome, 0, null, 0, 0, 0));
            t.SetStylebox("panel", "Panel", Box(Chrome, 0, null, 0, 0, 0));
            var sep = new StyleBoxLine { Color = Line, Thickness = 1 };
            t.SetStylebox("separator", "HSeparator", sep);
            t.SetConstant("separation", "HSeparator", 9);
            t.SetStylebox("separator", "VSeparator", new StyleBoxLine { Color = Line, Thickness = 1, Vertical = true });
            t.SetConstant("separation", "VSeparator", 12);
            foreach (var sb in new[] { "VScrollBar", "HScrollBar" })
            {
                t.SetStylebox("scroll", sb, Box(new Color(0, 0, 0, 0), 4, null, 0, 0, 0));
                t.SetStylebox("grabber", sb, Box(LineHi, 4, null, 0, 3, 3));
                t.SetStylebox("grabber_highlight", sb, Box(new Color("566580"), 4, null, 0, 3, 3));
                t.SetStylebox("grabber_pressed", sb, Box(You, 4, null, 0, 3, 3));
            }
            t.SetStylebox("normal", "LineEdit", Box(new Color(0, 0, 0, 0), 6, null, 0, 10, 6));
            t.SetStylebox("focus", "LineEdit", Box(new Color(0, 0, 0, 0), 6, null, 0, 10, 6));
            t.SetFont("font", "LineEdit", Mono ?? Regular); t.SetFontSize("font_size", "LineEdit", 13);
            t.SetColor("font_color", "LineEdit", Text);
            t.SetColor("font_placeholder_color", "LineEdit", Text3);
            t.SetColor("caret_color", "LineEdit", You);
            t.SetStylebox("panel", "TooltipPanel", Box(new Color("0d0e10"), 6, LineHi, 1, 10, 8));
            t.SetColor("font_color", "TooltipLabel", Text);
            t.SetFont("font", "TooltipLabel", Regular);
            t.SetFontSize("font_size", "TooltipLabel", 14);
            t.SetStylebox("panel", "ItemList", new StyleBoxEmpty());
            t.SetStylebox("focus", "ItemList", new StyleBoxEmpty());
            t.SetStylebox("hovered", "ItemList", Box(Hover, 4, null, 0, 4, 2));
            t.SetStylebox("selected", "ItemList", Box(YouDeep, 4, null, 0, 4, 2));
            t.SetStylebox("selected_focus", "ItemList", Box(YouDeep, 4, null, 0, 4, 2));
            t.SetStylebox("cursor", "ItemList", new StyleBoxEmpty());
            t.SetStylebox("cursor_unfocused", "ItemList", new StyleBoxEmpty());
            t.SetColor("guide_color", "ItemList", new Color(0, 0, 0, 0));
            t.SetColor("font_color", "ItemList", Text);
            t.SetFontSize("font_size", "ItemList", 14);
            t.SetConstant("v_separation", "ItemList", 5);

            // Tree (sector windows)
            t.SetStylebox("panel", "Tree", new StyleBoxEmpty());
            t.SetStylebox("focus", "Tree", new StyleBoxEmpty());
            t.SetStylebox("selected", "Tree", Box(YouDeep, 4, null, 0, 0, 0));
            t.SetStylebox("selected_focus", "Tree", Box(YouDeep, 4, null, 0, 0, 0));
            t.SetStylebox("hovered", "Tree", Box(Hover, 4, null, 0, 0, 0));
            t.SetStylebox("hovered_dimmed", "Tree", Box(Hover, 4, null, 0, 0, 0));
            t.SetStylebox("cursor", "Tree", new StyleBoxEmpty());
            t.SetStylebox("cursor_unfocused", "Tree", new StyleBoxEmpty());
            t.SetStylebox("title_button_normal", "Tree", Box(Panel, 0, null, 0, 6, 6));
            t.SetStylebox("title_button_hover", "Tree", Box(Panel, 0, null, 0, 6, 6));
            t.SetStylebox("title_button_pressed", "Tree", Box(Panel, 0, null, 0, 6, 6));
            t.SetColor("title_button_color", "Tree", Text3);
            t.SetFont("title_button_font", "Tree", Caps);
            t.SetFontSize("title_button_font_size", "Tree", 11);
            t.SetColor("font_color", "Tree", Text);
            t.SetColor("font_selected_color", "Tree", Colors.White);
            t.SetColor("guide_color", "Tree", new Color(Line, 0.6f));
            t.SetColor("relationship_line_color", "Tree", new Color(0, 0, 0, 0));
            t.SetConstant("draw_guides", "Tree", 1);
            t.SetConstant("draw_relationship_lines", "Tree", 0);
            t.SetConstant("v_separation", "Tree", 8);
            t.SetConstant("item_margin", "Tree", 0);
            t.SetConstant("inner_item_margin_left", "Tree", 8);
            t.SetConstant("inner_item_margin_right", "Tree", 6);
            t.SetFont("font", "Tree", TableFont);
            t.SetFontSize("font_size", "Tree", 14);

            // drop-down lists (OptionButton popups): the same dark panel, a roomy row, a hover fill
            t.SetStylebox("panel", "PopupMenu", Box(new Color("0d0e10"), 8, LineHi, 1, 6, 6));
            t.SetStylebox("hover", "PopupMenu", Box(Hover, 5, null, 0, 10, 6));
            t.SetConstant("v_separation", "PopupMenu", 10);
            t.SetConstant("item_start_padding", "PopupMenu", 10);
            t.SetConstant("item_end_padding", "PopupMenu", 14);
            t.SetColor("font_color", "PopupMenu", Text2);
            t.SetColor("font_hover_color", "PopupMenu", Colors.White);
            t.SetFont("font", "PopupMenu", Mono ?? Medium);
            t.SetFontSize("font_size", "PopupMenu", 14);

            // progress bars
            t.SetStylebox("background", "ProgressBar", Box(Panel2, 3, null, 0, 0, 0));
            t.SetStylebox("fill", "ProgressBar", Box(You, 3, null, 0, 0, 0));
            t.SetColor("font_color", "ProgressBar", new Color(0, 0, 0, 0));

            // spin box text
            t.SetFont("font", "SpinBox", Num);
            return t;
        }
    }

    // ---------------------------------------------------------------- the windows' theme

    static Theme _winTheme;

    /// <summary>
    /// The theme a window sets on itself (the management windows, the sector window): it wins over the screens' theme for everything in the
    /// window. Paul's "styles" frame, in the face and blue-greys of his frames of 2026-11-28: Pixel Operator, #B8C2E0 for what you read, #3A4562 greyed
    /// out, thin #182139 lines, #54638A window buttons, no fills. Godot takes an item from the nearest theme that has it for the type or any type it is based on, so every button and
    /// label type the screens' theme styles is styled here too, or it would keep the plain look.
    /// </summary>
    public static Theme WindowTheme
    {
        get
        {
            if (_winTheme != null) return _winTheme;
            int was = _inWindow;
            _inWindow = 1;
            try { return _winTheme = BuildWindowTheme(); } finally { _inWindow = was; }
        }
    }

    static Theme BuildWindowTheme()
    {
        var clear = new Color(0, 0, 0, 0);
        var t = new Theme { DefaultFont = WinFace, DefaultFontSize = 16 };

        // text: #B8C2E0 unless a line says otherwise; the label types of the screens' theme, in the window's face and blue-greys, lines
        // 20 px apart as the frames' 16/20 (the 20 px are in the face, WinFace)
        t.SetColor("font_color", "Label", WinActive);
        t.SetFont("font", "Label", WinFace);
        t.SetFontSize("font_size", "Label", 16);
        t.SetConstant("line_spacing", "Label", 0);
        t.SetColor("font_outline_color", "Label", new Color(0, 0, 0, 0.9f));
        foreach (var (type, font, size, color) in new (string, Font, int, Color)[]
        {
            // Pixel Operator's sizes (WinSize): 24 for a title, 16 for the rest
            ("Title", Operator, 24, WinActive), ("Subtitle", WinFace, 16, WinActive), ("Section", WinFace, 16, WinText),
            ("Dim", WinFace, 0, WinText), ("Hint", WinFace, 16, WinText), ("Strong", WinFace, 0, WinActive),
            ("Number", WinFace, 16, WinActive), ("StatLabel", WinFace, 16, WinText),
        })
        {
            t.SetTypeVariation(type, "Label");
            t.SetFont("font", type, font);
            if (size > 0) t.SetFontSize("font_size", type, size);
            t.SetColor("font_color", type, color);
        }

        // buttons: a thin #182139 outline, square (the frames of 2026-11-28), 16 px in from the sides and 10 from the top, no fill; a
        // brighter edge under the mouse (the words keep their colour); greyed out when they can't be used
        void Outlined(string type, Color edge, Color ink, int size, int padX = 16, int padY = 10, int radius = 0)
        {
            StyleBoxFlat Round(StyleBoxFlat b) { b.SetCornerRadiusAll(radius); b.AntiAliasing = radius > 0; return b; }
            t.SetStylebox("normal", type, Round(Box(clear, 0, edge, 1, padX, padY)));
            t.SetStylebox("hover", type, Round(Box(clear, 0, WinHover, 1, padX, padY)));
            t.SetStylebox("pressed", type, Round(Box(clear, 0, WinActive, 1, padX, padY)));
            t.SetStylebox("hover_pressed", type, Round(Box(clear, 0, WinActive, 1, padX, padY)));
            t.SetStylebox("disabled", type, Round(Box(clear, 0, WinLine, 1, padX, padY)));
            t.SetStylebox("focus", type, new StyleBoxEmpty());
            Inks(type, ink, size, WinFace);
        }
        void Inks(string type, Color ink, int size, Font font)
        {
            t.SetFont("font", type, font);
            t.SetFontSize("font_size", type, size);
            t.SetColor("font_color", type, ink);
            t.SetColor("font_hover_color", type, ink);
            t.SetColor("font_pressed_color", type, ink);
            t.SetColor("font_hover_pressed_color", type, ink);
            t.SetColor("font_focus_color", type, ink);
            t.SetColor("font_disabled_color", type, WinDim);
        }
        StyleBox Bare(int padX, int padY) { var s = new StyleBoxEmpty(); s.ContentMarginLeft = s.ContentMarginRight = padX; s.ContentMarginTop = s.ContentMarginBottom = padY; return s; }
        void Plain(string type, Color ink, int size, Font font, int padX = 0, int padY = 0)
        {
            foreach (var st in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) t.SetStylebox(st, type, Bare(padX, padY));
            Inks(type, ink, size, font);
        }

        Outlined("Button", WinLine, WinActive, 16);
        t.SetConstant("h_separation", "Button", 6);
        // the build stepper's − and +: one 24 x 24 square each, the glyph centred
        t.SetTypeVariation("Step", "Button"); Outlined("Step", WinLine, WinActive, 16, 0, 0);
        foreach (var v in new[] { "Chip", "Row", "Primary" }) { t.SetTypeVariation(v, "Button"); Outlined(v, v == "Primary" ? WinText : WinLine, WinActive, 16, v == "Row" ? 12 : 16, v == "Chip" ? 6 : 10); }
        t.SetTypeVariation("DangerButton", "Button"); Outlined("DangerButton", new Color(Danger, 0.8f), Danger, 16);
        t.SetTypeVariation("WarnButton", "Button"); Outlined("WarnButton", new Color(Warn, 0.7f), Warn, 16);
        // a row in a list: no line until the mouse is on it
        t.SetTypeVariation("Flat", "Button");
        Outlined("Flat", clear, WinActive, 16, 10, 6);
        // a link: just the words (the windows' own links are LinkButtons, underlined)
        t.SetTypeVariation("Link", "Button");
        Plain("Link", WinActive, 16, WinFace, 2, 1);
        t.SetFont("font", "LinkButton", WinFace); t.SetFontSize("font_size", "LinkButton", 16);
        t.SetColor("font_color", "LinkButton", WinActive); t.SetColor("font_hover_color", "LinkButton", WinActive);
        t.SetColor("font_pressed_color", "LinkButton", WinActive); t.SetColor("font_hover_pressed_color", "LinkButton", WinActive);
        t.SetColor("font_focus_color", "LinkButton", WinActive);
        t.SetConstant("underline_spacing", "LinkButton", 1);
        // the window buttons (⋮⋮ – × ‹ ›): glyphs only, 24 x 24, #54638A
        t.SetTypeVariation("Clock", "Button");
        Plain("Clock", WinButtonInk, 24, Operator ?? GlyphFont);   // – × + in Pixel Operator, as the frames
        t.SetStylebox("hover", "Clock", Box(clear, 0, WinHover, 1, 0, 0));   // under the mouse: a thin #676767 square round the glyph, as on every button
        t.SetStylebox("hover_pressed", "Clock", Box(clear, 0, WinHover, 1, 0, 0));
        // a tab (the frame's tab row): words only, a 3 px #B8C2E0 line under the chosen one, a #54638A one under the mouse
        t.SetTypeVariation("TabChip", "Button");
        StyleBoxFlat Under(Color c) { var s = new StyleBoxFlat { BgColor = clear, BorderColor = c, BorderWidthBottom = 3 }; s.ContentMarginLeft = s.ContentMarginRight = 0; s.ContentMarginTop = 0; s.ContentMarginBottom = 8; return s; }
        t.SetStylebox("normal", "TabChip", Under(clear));
        t.SetStylebox("hover", "TabChip", Under(WinHover));
        t.SetStylebox("pressed", "TabChip", Under(WinActive));
        t.SetStylebox("hover_pressed", "TabChip", Under(WinActive));
        t.SetStylebox("disabled", "TabChip", Under(clear));
        t.SetStylebox("focus", "TabChip", new StyleBoxEmpty());
        Inks("TabChip", WinText, 16, WinFace);
        t.SetColor("font_hover_color", "TabChip", WinActive);
        t.SetColor("font_pressed_color", "TabChip", WinActive);
        t.SetColor("font_hover_pressed_color", "TabChip", WinActive);

        // bars: square, on a #182139 track
        t.SetStylebox("background", "ProgressBar", Box(WinLine, 0, null, 0, 0, 0));
        t.SetStylebox("fill", "ProgressBar", Box(You, 0, null, 0, 0, 0));
        t.SetColor("font_color", "ProgressBar", clear);
        // no divider lines
        t.SetStylebox("separator", "HSeparator", new StyleBoxEmpty());
        t.SetStylebox("separator", "VSeparator", new StyleBoxEmpty());
        foreach (var sb in new[] { "VScrollBar", "HScrollBar" })
        {
            // a 4 px #182139 grabber on the window's right edge, shown only when the page is longer than the window
            var track = new StyleBoxEmpty { ContentMarginLeft = 2, ContentMarginRight = 2, ContentMarginTop = 2, ContentMarginBottom = 2 };
            t.SetStylebox("scroll", sb, track);
            t.SetStylebox("grabber", sb, Box(WinLine, 0, null, 0, 3, 3));
            t.SetStylebox("grabber_highlight", sb, Box(WinHover, 0, null, 0, 3, 3));
            t.SetStylebox("grabber_pressed", sb, Box(WinActive, 0, null, 0, 3, 3));
        }
        foreach (var cb in new[] { "CheckBox", "CheckButton" })
        {
            // their own boxes, or they take the window's Button box: every row of a settings list framed (impeccable pass, 2026-11-14)
            t.SetStylebox("normal", cb, Box(clear, 0, null, 0, 6, 4)); t.SetStylebox("pressed", cb, Box(clear, 0, null, 0, 6, 4));
            t.SetStylebox("hover", cb, Box(clear, 0, WinHover, 1, 6, 4)); t.SetStylebox("hover_pressed", cb, Box(clear, 0, WinHover, 1, 6, 4));
            t.SetStylebox("disabled", cb, Box(clear, 0, null, 0, 6, 4)); t.SetStylebox("focus", cb, new StyleBoxEmpty());
            t.SetFont("font", cb, WinFace); t.SetFontSize("font_size", cb, 16);
            t.SetColor("font_color", cb, WinActive); t.SetColor("font_hover_color", cb, WinActive); t.SetColor("font_pressed_color", cb, WinActive);
            t.SetColor("font_hover_pressed_color", cb, WinActive); t.SetColor("font_focus_color", cb, WinActive);
        }
        // tooltips of what is in a window: the window's own look, so a tooltip is never half one look and half the other
        t.SetStylebox("panel", "TooltipPanel", WindowBox(10, 8));
        t.SetFont("font", "TooltipLabel", WinFace);
        t.SetFontSize("font_size", "TooltipLabel", 16);
        t.SetColor("font_color", "TooltipLabel", WinActive);
        // the short lists a window's buttons and cards open (Merge ▾, Bombardment ▾, a post, a right-click): the window's own look too,
        // since they are now the main way to give those orders (UI review 1, 2026-11-22). The face and grey of the window, its edge, no
        // fill; under the mouse the brighter outline a window button gets; a greyed line (the reason nothing can be picked) in the note grey
        t.SetStylebox("panel", "PopupMenu", WindowBox(6, 6));
        t.SetStylebox("hover", "PopupMenu", Box(clear, 0, WinHover, 1, 10, 6));
        t.SetConstant("v_separation", "PopupMenu", 10);
        t.SetConstant("item_start_padding", "PopupMenu", 10);
        t.SetConstant("item_end_padding", "PopupMenu", 14);
        t.SetFont("font", "PopupMenu", WinFace);
        t.SetFontSize("font_size", "PopupMenu", 16);
        t.SetColor("font_color", "PopupMenu", WinActive);
        t.SetColor("font_hover_color", "PopupMenu", WinActive);
        t.SetColor("font_disabled_color", "PopupMenu", Look.Soft);
        return t;
    }

    /// <summary>The look of a window, a dialog and a tooltip: the head's #10141E (the frames of 2026-11-28), a thin lighter edge, square,
    /// no shadow.</summary>
    public static StyleBoxFlat WindowBox(int padX = 1, int padY = 1) => Box(Look.Bg, 0, WinEdge, 1, padX, padY);

    /// <summary>The frame of a slot nobody fills yet: a dashed #182139 line (Paul's "styles" answers, 2026-11-14; the frames' colour).</summary>
    public static StyleBox Dashed(int padX = 8, int padY = 6)
    {
        var s = new DashedBox();
        s.ContentMarginLeft = s.ContentMarginRight = padX; s.ContentMarginTop = s.ContentMarginBottom = padY;
        return s;
    }

    // ---------------------------------------------------------------- drawn icons (switch, tick box): pixels with soft edges, no art files

    static ImageTexture Paint(int w, int h, Func<float, float, Color> shade)
    {
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) img.SetPixel(x, y, shade(x + 0.5f, y + 0.5f));
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>0..1 coverage of a pixel by a shape whose signed distance is d (negative inside).</summary>
    static float Cover(float d) => Math.Clamp(0.5f - d, 0f, 1f);

    /// <summary>"top" painted over "under" with coverage a (straight alpha).</summary>
    static Color Over(Color under, Color top, float a)
    {
        float at = a * top.A, ao = at + under.A * (1 - at);
        if (ao <= 0) return new Color(0, 0, 0, 0);
        return new Color((top.R * at + under.R * under.A * (1 - at)) / ao, (top.G * at + under.G * under.A * (1 - at)) / ao, (top.B * at + under.B * under.A * (1 - at)) / ao, ao);
    }

    static ImageTexture SwitchIcon(bool on, bool disabled)
    {
        const int w = 34, h = 18;
        var track = on ? You : LineHi; var knob = on ? Colors.White : Text2;
        if (disabled) { track = new Color(track, 0.4f); knob = new Color(knob, 0.5f); }
        return Paint(w, h, (x, y) =>
        {
            // a pill: distance to the segment between the two end centres, minus the radius
            float cx = Math.Clamp(x, h / 2f, w - h / 2f), dt = MathF.Sqrt((x - cx) * (x - cx) + (y - h / 2f) * (y - h / 2f)) - h / 2f;
            float kx = on ? w - h / 2f : h / 2f, dk = MathF.Sqrt((x - kx) * (x - kx) + (y - h / 2f) * (y - h / 2f)) - (h / 2f - 3f);
            var c = Over(new Color(0, 0, 0, 0), track, Cover(dt));
            return Over(c, knob, Cover(dk));
        });
    }

    /// <summary>
    /// The tick box (review 21, W2 and C5: square corners, no fill, selection is an outline): a square 1 px line, #54638A at rest, #7893C5
    /// under the mouse (<see cref="HoverTick"/>), and a #B8C2E0 line with a #B8C2E0 pixel tick when ticked (the frames' blue-greys: their
    /// #182139 line would be lost on the page). Drawn with hard edges at
    /// four texels a pixel and shown at 16 px, so its pixels stay square at any UI size.
    /// </summary>
    internal static ImageTexture TickIcon(bool on, bool disabled, bool hover = false)
    {
        const int n = 16, k = 4;
        var ink = on ? Look.Text : hover ? Look.Muted : Look.Soft;
        if (disabled) ink = new Color(ink, 0.4f);
        var none = new Color(0, 0, 0, 0);
        var img = Image.CreateEmpty(n * k, n * k, false, Image.Format.Rgba8);
        for (int y = 0; y < n * k; y++) for (int x = 0; x < n * k; x++)
        {
            int px = x / k, py = y / k;
            bool edge = (px is 1 or 14 && py is >= 1 and <= 14) || (py is 1 or 14 && px is >= 1 and <= 14);
            img.SetPixel(x, y, edge || (on && OnTick(px, py)) ? ink : none);
        }
        var tex = ImageTexture.CreateFromImage(img);
        tex.SetSizeOverride(new Vector2I(n, n));
        return tex;
    }

    /// <summary>The tick, two pixels thick: a short arm down from (4, 8) to (6, 10), a long arm up to (11, 5).</summary>
    static bool OnTick(int x, int y)
    {
        int top = x switch { 4 => 8, 5 => 9, 6 => 10, 7 => 9, 8 => 8, 9 => 7, 10 => 6, 11 => 5, _ => -9 };
        return y == top || y == top + 1;
    }

    static ImageTexture _tickHover;

    /// <summary>A tick box's line turns #7893C5 under the mouse while it is unticked. Godot's CheckBox has no icon for the hover, so this
    /// swaps the unticked one on the box itself.</summary>
    public static CheckBox HoverTick(CheckBox cb)
    {
        cb.MouseEntered += () => { if (!cb.Disabled) cb.AddThemeIconOverride("unchecked", _tickHover ??= TickIcon(false, false, true)); };
        cb.MouseExited += () => cb.RemoveThemeIconOverride("unchecked");
        return cb;
    }

    // ---------------------------------------------------------------- factories

    public static Label Label(string text, string variation = null, Color? color = null, int size = 0, bool wrap = true)
    {
        var l = new Label { Text = text ?? "", MouseFilter = Control.MouseFilterEnum.Ignore };
        if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; }
        if (variation != null) l.ThemeTypeVariation = variation;
        if (color is Color c) l.AddThemeColorOverride("font_color", c);
        if (size > 0) l.AddThemeFontSizeOverride("font_size", InWindow ? WinSize(size) : size);
        return l;
    }

    public static Button Button(string text, Action onPressed, string tip = null, string variation = null, bool disabled = false)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, Disabled = disabled, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        if (tip != null) b.TooltipText = Wrap(tip);
        if (variation != null) b.ThemeTypeVariation = variation;
        if (onPressed != null)
        {
            // a panel that is built again and then matched against the one on screen keeps its old buttons; the click then runs the newest
            // build's action, kept on the button (the battle's unit panel: TacticalScreen.UnitPanelRefresh)
            if (PressByMeta) { b.SetMeta("press", Callable.From(onPressed)); b.Pressed += () => ((Callable)b.GetMeta("press")).Call(); }
            else b.Pressed += onPressed;
        }
        return b;
    }

    /// <summary>While true, Button keeps its action on the button ("press" meta) so a panel matched against a newer build can take it over.</summary>
    public static bool PressByMeta;

    /// <summary>A link: underlined words that do something (the windows' links, Paul 2026-11-14), in the theme's link colour.</summary>
    public static LinkButton Link(string text, Action onPressed, string tip = null)
    {
        var b = new LinkButton { Text = text, Underline = LinkButton.UnderlineMode.Always, FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        if (tip != null) b.TooltipText = Wrap(tip);
        if (onPressed != null) b.Pressed += onPressed;
        return b;
    }

    /// <summary>A button that fills the width and wraps its text: the common action button in the drawer.</summary>
    public static Button Action(string text, Action onPressed, string tip = null, bool disabled = false, string variation = null)
    {
        var b = Button(text, onPressed, tip, variation, disabled);
        b.Alignment = HorizontalAlignment.Left;
        b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        b.CustomMinimumSize = new Vector2(0, 36);
        return b;
    }

    public static Button Chip(string text, Action onPressed, string tip = null, bool pressed = false, ButtonGroup group = null)
    {
        var b = Button(text, onPressed, tip, "Chip");
        b.ToggleMode = true; b.ButtonPressed = pressed;
        if (group != null) b.ButtonGroup = group;
        return b;
    }

    /// <summary>The ground of the pieces that float on the map: almost black, a hair of an edge, round corners.</summary>
    public static readonly Color HudBg = new("0a0a0b");

    /// <summary>A piece floating on the map: the window's surface and edge, square, no shadow (Paul 2026-11-14: the pieces on the map look
    /// like the windows; their text is unchanged).</summary>
    public static PanelContainer Hud(int padX = 12, int padY = 8)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        p.AddThemeStyleboxOverride("panel", WindowBox(padX, padY));
        return p;
    }

    /// <summary>A framed group. In a window: no fill, a thin #2D2E32 line (a line in a meaning colour stays).</summary>
    public static PanelContainer Card(Color? bg = null, Color? border = null, int pad = 12, int radius = 8)
    {
        var p = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        if (InWindow)
        {
            var edge = border is Color b && b != Line && b != LineHi && b != _line && b != _lineHi ? b : WinLine;
            p.AddThemeStyleboxOverride("panel", Box(new Color(0, 0, 0, 0), 0, edge, 1, pad, pad - 2));
        }
        else p.AddThemeStyleboxOverride("panel", Box(bg ?? Panel, radius, border, 1, pad, pad - 2));
        return p;
    }

    public static VBoxContainer VBox(int gap = 6) { var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; v.AddThemeConstantOverride("separation", gap); return v; }
    public static HBoxContainer HBox(int gap = 8) { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", gap); return h; }
    public static Control Space(int h) => new Control { CustomMinimumSize = new Vector2(0, h), MouseFilter = Control.MouseFilterEnum.Ignore };
    public static Control Grow() => new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };

    /// <summary>A key and value on one line: the key dim on the left, the value on the right.</summary>
    public static HBoxContainer Row(string key, string value, Color? valueColor = null, string tip = null, string keyVariation = "Dim", int valueSize = 0)
    {
        var h = HBox(8);
        h.MouseFilter = tip != null ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        if (tip != null) h.TooltipText = Wrap(tip);
        var k = Label(key, keyVariation, wrap: false);
        k.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        k.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        k.ClipText = true;
        h.AddChild(k);
        var v = Label(value, null, valueColor, valueSize, wrap: false);
        v.AddThemeFontOverride("font", NumBold);
        v.HorizontalAlignment = HorizontalAlignment.Right;
        h.AddChild(v);
        return h;
    }

    /// <summary>A thin bar for a share (0..1).</summary>
    public static Control Bar(float share, Color fill, float height = 6, Color? back = null)
    {
        var bar = new ProgressBar { MinValue = 0, MaxValue = 1000, Value = Math.Clamp(share, 0, 1) * 1000, ShowPercentage = false, CustomMinimumSize = new Vector2(0, height), MouseFilter = Control.MouseFilterEnum.Ignore };
        bar.AddThemeStyleboxOverride("fill", Box(fill, 3, null, 0, 0, 0));
        if (back is Color b) bar.AddThemeStyleboxOverride("background", Box(b, 3, null, 0, 0, 0));
        return bar;
    }

    /// <summary>A small coloured pill with a word in it ("LIVE", "YOUR HQ").</summary>
    public static PanelContainer Tag(string text, Color color, bool filled = false)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        // in a window: the word in its colour inside a thin line of the same colour, no fill (Paul 2026-11-14)
        if (InWindow) filled = false;
        var bg = InWindow ? new Color(0, 0, 0, 0) : filled ? color : new Color(color, 0.14f);
        p.AddThemeStyleboxOverride("panel", Box(bg, 4, InWindow ? color : new Color(color, 0.75f), 1, 6, 1));
        var l = Label(text, null, filled ? MapBg : color, Tiny, wrap: false);
        l.AddThemeFontOverride("font", SemiBold);   // in a window: the words' face
        p.AddChild(l);
        return p;
    }

    /// <summary>A section head in small capitals, with an optional line under it.</summary>
    public static Label Section(string text) { var l = Label(text, "Section", wrap: false); l.Uppercase = true; return l; }

    /// <summary>Godot tooltips do not wrap: break long tips into lines of about <paramref name="width"/> characters.</summary>
    public static string Wrap(string text, int width = 64)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= width) return text;
        var sb = new System.Text.StringBuilder();
        foreach (var para in text.Split('\n'))
        {
            int col = 0;
            foreach (var word in para.Split(' '))
            {
                if (col > 0 && col + word.Length + 1 > width) { sb.Append('\n'); col = 0; }
                else if (col > 0) { sb.Append(' '); col++; }
                sb.Append(word); col += word.Length;
            }
            sb.Append('\n');
        }
        return sb.ToString().TrimEnd('\n');
    }

    public static void Clear(Node n)
    {
        foreach (var c in n.GetChildren()) { n.RemoveChild(c); c.QueueFree(); }
    }

    public static string Plural(int n, string one, string many) => n == 1 ? one : many;
    public static string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

    static readonly string[] Numbers = { "none", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };
    /// <summary>"two" for 2, "Two" at the start of a sentence; digits from 13 on.</summary>
    public static string NumberWord(int n, bool capital = false) =>
        n < 0 || n >= Numbers.Length ? n.ToString() : capital ? char.ToUpperInvariant(Numbers[n][0]) + Numbers[n][1..] : Numbers[n];

    /// <summary>"in 1 day" / "in 6 days" / "today".</summary>
    public static string InDays(int days) => days <= 0 ? "today" : days == 1 ? "in 1 day" : $"in {days} days";
    public static string DaysAgo(int days) => days <= 0 ? "today" : days == 1 ? "yesterday" : $"{days} days ago";
}

/// <summary>A dashed square outline (Godot's flat box has no dashes): the frame of an empty slot.</summary>
public partial class DashedBox : StyleBox
{
    public Color Ink = Ui.WinLine;
    const float Dash = 4, Gap = 3;

    public override void _Draw(Rid canvas, Rect2 rect)
    {
        var a = rect.Position + new Vector2(0.5f, 0.5f);
        var b = rect.End - new Vector2(0.5f, 0.5f);
        void Side(Vector2 from, Vector2 to)
        {
            float len = from.DistanceTo(to);
            if (len <= 0) return;
            var u = (to - from) / len;
            for (float s = 0; s < len; s += Dash + Gap) RenderingServer.CanvasItemAddLine(canvas, from + u * s, from + u * Math.Min(len, s + Dash), Ink, 1);
        }
        Side(a, new Vector2(b.X, a.Y)); Side(new Vector2(b.X, a.Y), b); Side(b, new Vector2(a.X, b.Y)); Side(new Vector2(a.X, b.Y), a);
    }
}

/// <summary>A tiny drawn icon (no art files): dots, rings, fleet triangles, warning marks. Used in the legend, tabs and rows.</summary>
public partial class Glyph : Control
{
    public enum Kind { Dot, Ring, DoubleRing, Triangle, TriangleDown, Square, Diamond, Cross, Warn, DashedRing, Bar, Hexagon, DiamondRing }
    public Kind Shape;
    public Color Color = Ui.Text;
    public Color? Fill;
    public float IconSize = 12;

    public Glyph() { MouseFilter = MouseFilterEnum.Ignore; }
    public Glyph(Kind k, Color c, float size = 12, Color? fill = null) : this()
    {
        Shape = k; Color = c; IconSize = size; Fill = fill;
        CustomMinimumSize = new Vector2(size + 4, size + 4);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public override void _Draw()
    {
        var c = IconSize / 2f + 2f;
        var p = new Vector2(c, CustomMinimumSize.Y / 2f);
        float r = IconSize / 2f;
        switch (Shape)
        {
            case Kind.Dot: DrawCircle(p, r, Color); break;
            case Kind.Ring: DrawArc(p, r - 1, 0, Mathf.Tau, 24, Color, 1.6f, true); break;
            case Kind.DashedRing:
                for (int i = 0; i < 8; i++) DrawArc(p, r - 1, i * Mathf.Tau / 8, i * Mathf.Tau / 8 + Mathf.Tau / 16, 4, Color, 1.8f, true);
                break;
            case Kind.DoubleRing:
                DrawCircle(p, r * 0.45f, Fill ?? Color);
                DrawArc(p, r - 1, 0, Mathf.Tau, 24, Color, 1.6f, true);
                break;
            case Kind.Triangle:
            case Kind.TriangleDown:
            {
                float s = Shape == Kind.Triangle ? -1 : 1;
                var pts = new[] { p + new Vector2(0, s * r), p + new Vector2(-r * 0.9f, -s * r * 0.7f), p + new Vector2(r * 0.9f, -s * r * 0.7f) };
                DrawColoredPolygon(pts, Fill ?? Color);
                DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[0] }, Color, 1.2f, true);
                break;
            }
            case Kind.Square: DrawRect(new Rect2(p - new Vector2(r * 0.8f, r * 0.8f), new Vector2(r * 1.6f, r * 1.6f)), Color); break;
            case Kind.Diamond: DrawColoredPolygon(new[] { p + new Vector2(0, -r), p + new Vector2(r, 0), p + new Vector2(0, r), p + new Vector2(-r, 0) }, Color); break;
            case Kind.Cross:
                DrawCircle(p, r * 0.8f, new Color("29292e"));
                DrawLine(p + new Vector2(-r, -r), p + new Vector2(r, r), Color, 2, true);
                DrawLine(p + new Vector2(-r, r), p + new Vector2(r, -r), Color, 2, true);
                break;
            case Kind.Warn:
            {
                var pts = new[] { p + new Vector2(0, -r), p + new Vector2(r, r * 0.85f), p + new Vector2(-r, r * 0.85f) };
                DrawColoredPolygon(pts, Color);
                DrawLine(p + new Vector2(0, -r * 0.35f), p + new Vector2(0, r * 0.3f), Ui.MapBg, 1.8f);
                DrawCircle(p + new Vector2(0, r * 0.58f), 1.1f, Ui.MapBg);
                break;
            }
            case Kind.Hexagon:
            {
                var hex = new Vector2[6];
                for (int i = 0; i < 6; i++) hex[i] = p + Vector2.FromAngle(Mathf.Pi / 6f + i * Mathf.Pi / 3f) * r;
                DrawColoredPolygon(hex, Color);
                break;
            }
            case Kind.DiamondRing:
                DrawColoredPolygon(new[] { p + new Vector2(0, -r * 0.6f), p + new Vector2(r * 0.6f, 0), p + new Vector2(0, r * 0.6f), p + new Vector2(-r * 0.6f, 0) }, Color);
                DrawArc(p, r - 0.5f, 0, Mathf.Tau, 20, Color, 1.3f, true);
                break;
            case Kind.Bar: DrawRect(new Rect2(new Vector2(1, p.Y - 2), new Vector2(IconSize + 2, 4)), Color); break;
        }
    }
}
