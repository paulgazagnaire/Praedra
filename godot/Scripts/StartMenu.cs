using System;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using PraedraViewer.Home;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// The home screen (Paul 2026-12-25: "Built me a kickass Home Screen, the current one with only buttons depress me", "Don't forget our style, dithered art"): the game's name, a moving picture in dots, and a few plain words.
/// New game leads to the two sides, face to face; Load game to the saves. Pointer or arrow keys, Enter and Escape.
/// </summary>
public partial class StartMenu : Control
{
    public event Action<Side, Preset, BattleRuleset> NewGameRequested;
    public event Action<string> LoadRequested;   // a save path
    public event Action QuitRequested;
    public event Action BattleTestRequested; // the battle test mode (tactical space battle; the drawing test is inside it)

    const int Left = 64, Foot = 28; // the words' left edge, and how far the last one stands from the window's foot

    FirstLight _light; TwoSides _sides; Control _page; Side _side = Side.Hand; Preset _preset = Preset.Medium; BattleRuleset _rules = BattleRuleset.New; // DEFAULT New (m4-battle-new; Paul 2026-10-18)
    MenuSide[] _names;

    /// <summary>No window, no picture (the playtest without a screen): only the words.</summary>
    static bool Drawn => DisplayServer.GetName() != "headless";

    public override void _Ready()
    {
        Theme = Ui.Theme; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); TextureFilter = TextureFilterEnum.Nearest;
        var dark = new ColorRect { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore }; dark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddChild(dark); if (Drawn) AddChild(_light = new FirstLight()); Home();
    }

    /// <summary>Whatever lay over the picture goes, and an empty page comes.</summary>
    Control Page()
    {
        if (_page != null) { RemoveChild(_page); _page.QueueFree(); } _names = null; _page = new Control { MouseFilter = MouseFilterEnum.Ignore }; _page.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddChild(_page); return _page;
    }

    /// <summary>A column of words that stands on the window's foot; the first one has the arrow.</summary>
    static void Words(Control page, params MenuWord[] words)
    {
        var box = Ui.VBox(12); page.AddChild(box); foreach (var w in words) box.AddChild(w); box.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft); box.GrowVertical = GrowDirection.Begin; box.OffsetLeft = Left; box.OffsetTop = box.OffsetBottom = -Foot; words[0].GrabFocus();
    }

    // ---------------------------------------------------------------- the home page

    static string Line(string info) => "The " + info; // a save's line begins with its side: "Hand, day 120, Medium"
    /// <summary>What Continue goes on with: "The Hand, day 214, 100 worlds" (a save from before the worlds were written down says no number).</summary>
    static string Last(string info) => Line(string.Join(',', info.Split("  ·  ")[0].Split(',').Take(2))) + (GameBoot.SlotWorlds(GameBoot.AutoSaveSlot) switch { null => "", 1 => ", 1 world", var n => $", {n} worlds" });
    void Home()
    {
        var page = Page(); if (_sides != null) { _sides.QueueFree(); _sides = null; } if (_light != null) { _light.Visible = true; _light.Shade(false); }
        var words = new System.Collections.Generic.List<MenuWord>(); if (GameBoot.SlotInfo(GameBoot.AutoSaveSlot) is string auto) words.Add(new MenuWord("Continue", () => LoadRequested?.Invoke(GameBoot.AutoSaveSlot), Last(auto)));
        words.Add(new MenuWord("New game", NewGame)); bool any = false; for (int n = 1; n <= GameBoot.Slots; n++) any |= GameBoot.SaveExists(GameBoot.SlotPath(n)); if (any) words.Add(new MenuWord("Load game", Saves));
        words.Add(new MenuWord("Space battle", () => BattleTestRequested?.Invoke(), name: "Battle test mode")); /* what its checks call it */ words.Add(new MenuWord("Quit", () => QuitRequested?.Invoke())); Words(page, words.ToArray());
        // BitPotion is free for whoever names its maker (CC BY)
        var credit = Look.Words("BitPotion font by Joeb Rogers", 16, Look.Soft); page.AddChild(credit); credit.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); credit.GrowHorizontal = GrowDirection.Begin; credit.GrowVertical = GrowDirection.Begin; credit.OffsetLeft = credit.OffsetRight = -24; credit.OffsetTop = credit.OffsetBottom = -14;
    }

    void Saves()
    {
        var page = Page(); _light?.Shade(true); var words = new System.Collections.Generic.List<MenuWord>();
        for (int n = 1; n <= GameBoot.Slots; n++) { string path = GameBoot.SlotPath(n); if (GameBoot.SlotInfo(path) is string info) { var part = info.Split("  ·  "); words.Add(new MenuWord(Line(part[0]), () => LoadRequested?.Invoke(path), $"Slot {n}, saved {part[^1]}", $"Load slot {n}")); } }
        words.Add(new MenuWord("Back", Home)); Words(page, words.ToArray());
    }

    // ---------------------------------------------------------------- the page where you choose your side

    static readonly string[] Blurb =
    [
        "Strong fleets, and a galaxy to keep in line. Find the Hearth, the Collective's hidden headquarters, and take it.",
        "Few ships, many friends. Win the people over and take down the Hand.",
    ];

    void NewGame()
    {
        var page = Page(); if (_light != null) _light.Visible = false; if (Drawn) { AddChild(_sides = new TwoSides { Collective = _side == Side.Collective }); MoveChild(_sides, _page.GetIndex()); }
        page.MouseFilter = MouseFilterEnum.Stop; page.GuiInput += Faces; page.MouseExited += () => Over(-1);
        _names = [new MenuSide("The Hand", Blurb[0], () => Choose(Side.Hand)), new MenuSide("The Collective", Blurb[1], () => Choose(Side.Collective))];
        for (int i = 0; i < 2; i++) { var n = _names[i]; int side = i; page.AddChild(n); n.SetAnchorsAndOffsetsPreset(i == 0 ? LayoutPreset.BottomLeft : LayoutPreset.BottomRight); n.OffsetLeft = i == 0 ? Left : -Left - MenuSide.Room.X; n.OffsetRight = n.OffsetLeft + MenuSide.Room.X; n.OffsetTop = -TwoSides.Words; n.OffsetBottom = n.OffsetTop + MenuSide.Room.Y; n.MouseEntered += () => Over(side); n.MouseExited += () => Over(-1); }
        var row = Ui.HBox(0); page.AddChild(row); void Gap(int wide) => row.AddChild(new Control { CustomMinimumSize = new Vector2(wide, 0), MouseFilter = MouseFilterEnum.Ignore }); void Say(string words) { var l = Look.Words(words, 16, Look.Muted); l.SizeFlagsVertical = SizeFlags.ShrinkCenter; row.AddChild(l); Gap(16); }
        void Row<T>(T now, Action<T> take, params (string Words, T Value, string Tip)[] all) { var g = new ButtonGroup(); foreach (var (words, value, tip) in all) row.AddChild(new MenuPush(words, () => take(value), new Vector2(84, 40), g, Equals(value, now)) { TooltipText = tip == null ? "" : Ui.Wrap(tip) }); }
        Say("The enemy"); Row(_preset, p => _preset = p, ("Easy", Preset.Easy, null), ("Medium", Preset.Medium, null), ("Hard", Preset.Hard, null)); Gap(40);
        Say("Space battles"); Row(_rules, r => _rules = r, ("New", BattleRuleset.New, "Fought gun by gun: the weapons your ships carry decide who wins."), ("Classic", BattleRuleset.Classic, "The base game's rules."));
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom); row.GrowHorizontal = GrowDirection.Both; row.GrowVertical = GrowDirection.Begin; row.OffsetTop = row.OffsetBottom = -Foot - 8;
        var start = new MenuPush("Start", Start, new Vector2(240, 56), size: 32, key: "Enter"); page.AddChild(start); start.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); start.OffsetLeft = -Left - 240; start.OffsetRight = -Left; start.OffsetTop = -Foot - 56; start.OffsetBottom = -Foot;
        var back = new MenuWord("Back", Home); page.AddChild(back); back.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft); back.GrowVertical = GrowDirection.Begin; back.OffsetLeft = Left; back.OffsetRight = Left + 100; back.OffsetTop = back.OffsetBottom = -Foot - 12; Choose(_side);
    }

    void Start() => NewGameRequested?.Invoke(_side, _preset, _rules);
    void Choose(Side side) { _side = side; if (_sides != null) _sides.Collective = side == Side.Collective; for (int i = 0; i < 2; i++) _names[i].SetPressedNoSignal(i == (side == Side.Collective ? 1 : 0)); foreach (var n in _names) n.QueueRedraw(); }
    void Over(int side) { if (_sides != null) _sides.Over = side; }
    /// <summary>The whole half of the window is its side's: a click takes it, two start the game.</summary>
    void Faces(InputEvent e)
    {
        if (_sides == null || e is not InputEventMouse m) return; int side = _sides.At(m.Position); Over(side); if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click) return;
        Choose(side == 1 ? Side.Collective : Side.Hand); if (click.DoubleClick) Start();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } key) return; bool sides = _names != null;
        switch (key.Keycode)
        {
            case Key.Escape: Home(); break;
            case Key.Left when sides: Choose(Side.Hand); break;
            case Key.Right when sides: Choose(Side.Collective); break;
            case Key.Enter or Key.KpEnter when sides: Start(); break;
            default: return;
        }
        GetViewport()?.SetInputAsHandled();
    }
}
