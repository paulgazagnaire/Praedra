using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

/// <summary>
/// The battle test mode's setup (main menu > Battle test mode; 02-brief-battle-screen-lead step 2): both fleets ship by ship, who you command,
/// whose system it is, the field size, its debris and field number, the battle seed, fog, speed, ready-made and saved setups. The normal game
/// is untouched: this mode only runs the tactical engine on its own. The battle drawing test lives here too.
/// </summary>
public partial class BattleSetupScreen : Control
{
    public event Action Back;
    public event Action<BattleTestSetup> Fight;
    public event Action DrawingTest, LightTest, NewBattle;

    BattleTestSetup _s;

    /// <summary>For the first-five film's seed runs (FIRST_FIVE_SEED): the same battle on another field and other dice.</summary>
    internal void FfSeed(int n) { _s.Seed = n; _s.FieldNumber = n; }
    VBoxContainer _root;
    LineEdit _saveName;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var bg = new ColorRect { Color = Look.Band };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        _s = BattleTestSetup.Last;
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        scroll.OffsetLeft = 24; scroll.OffsetRight = -24; scroll.OffsetTop = 16; scroll.OffsetBottom = -16;
        AddChild(scroll);
        _root = Ui.VBox(10);
        scroll.AddChild(_root);
        Build();
    }

    void Rebuild() => Callable.From(Build).CallDeferred();

    /// <summary>"More settings" open or closed; closed when the test mode opens (Admiral, after the first-five film: one click to play).</summary>
    static bool _more;

    /// <summary>The four measured battles a newcomer picks from; the rest of the ready-made battles live under More settings.</summary>
    static readonly (string Name, string Line)[] Cards =
    {
        // plain words from what the rules lead measured (#609 dd4fea8 recount, wins as the end report names them): no percentages, and
        // no claim that was not measured (Admiral). "New player" = orders attack-nearest and watches; "good admiral" = the computer admiral.
        (BattleTestSetup.FirstName, "A small fight on open ground. Give no orders and you win about 3 in 5; send every ship at the nearest enemy and about 2 in 3."),
        (BattleTestSetup.FairName, "Big matched fleets, nobody owns the field. A good admiral wins about half; sending every ship at the nearest enemy nearly always loses."),
        (BattleTestSetup.HomeGroundName, "Their system: they know the debris and place second. A good admiral wins about 1 in 3."),
        (BattleTestSetup.HardName, "Their system, and a weaker Hand fleet. A good admiral wins about 1 in 5."),
    };

    void Build()
    {
        foreach (Node c in _root.GetChildren()) c.QueueFree();
        // the title, Play and the way back stay at the top, always in view
        var head = Ui.HBox(12);
        head.AddChild(Ui.Label("Battle test mode", null, Look.Text, 32, wrap: false));
        var blurb = Ui.Label("The new battle opens a page of its own. All settings below are for the old battle.", null, Look.Muted, 14);
        blurb.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        blurb.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(blurb);
        // a side of squadrons only is allowed, but somebody must bring a ship (m7-battle-tactical §13.1)
        bool ok = _s.ShipTotal(Side.Hand) + _s.SquadronTotal(Side.Hand) > 0 && _s.ShipTotal(Side.Collective) + _s.SquadronTotal(Side.Collective) > 0
            && _s.ShipTotal(Side.Hand) + _s.ShipTotal(Side.Collective) > 0;
        // the new battle first and big: that is what this page is for now (57-played-by-hand, point 14)
        var door = Ui.Button("The new battle", () => NewBattle?.Invoke(), "Free flight, rocks to hide behind."); door.CustomMinimumSize = new Vector2(320, 64); door.AddThemeFontSizeOverride("font_size", 32); Lit(door, Ui.You); head.AddChild(door);
        var go = Ui.Button("The old battle", () => Fight?.Invoke(_s.Copy()), ok ? "Start this battle." : "Each side needs a ship or a squadron, and one side a ship.", "", !ok);
        go.CustomMinimumSize = new Vector2(220, 52);
        go.AddThemeFontSizeOverride("font_size", 22);
        head.AddChild(go);
        head.AddChild(Ui.Button("Main menu", () => Back?.Invoke()));
        _root.AddChild(head);

        // the battle: three cards, the picked one lit
        _root.AddChild(Ui.Label("Pick an old battle", null, Look.Text, 16, wrap: false));
        var cards = Ui.HBox(12);
        foreach (var (name, line) in Cards) cards.AddChild(Card(name, line));
        _root.AddChild(cards);

        // who you are, said out loud: no silent side swap (Admiral, after the first-five film)
        var roles = Ui.HBox(36);
        var left = Ui.VBox(6); var right = Ui.VBox(6);
        roles.AddChild(left); roles.AddChild(right);
        Choice(left, "You play", new[] { ("The Hand", "Hand"), ("The Collective", "Collective") }, _s.You, x => { bool def = Defending; _s.You = x; if (x is "Hand" or "Collective") _s.Fog = true; SetRole(def); Rebuild(); },
            "Which fleet you command. The other is the computer admiral.");
        Choice(right, "You", new[] { ("Attack", "attack"), ("Defend", "defend") }, Defending ? "defend" : "attack", x => { SetRole(x == "defend"); Rebuild(); },
            "Defend: the battle is in your system; you know its debris and place your ships after seeing the attacker arrive, and the attacker must come to you. Attack: you must engage before your edge of the field closes.");
        _root.AddChild(roles);
        _root.AddChild(Ui.Label(Summary(), null, Look.Soft, 14));

        // everything else, folded
        var more = Ui.Button(_more ? "Hide more settings" : "More settings: fleets, field, fog, speed and other battles", () => { _more = !_more; Rebuild(); });
        more.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        var under = Ui.HBox(12); under.AddChild(more); _root.AddChild(under);
        // one click away from here: how fast this computer draws the new look (Scripts/Battle/Space/LightTest.cs)
        under.AddChild(Ui.Button("Speed test of the new look", () => LightTest?.Invoke(), "Draws a draft of the new space battle in full screen, step by step, and shows how fast this computer is. About five minutes; Esc stops it."));
        if (!_more) return;

        _root.AddChild(MiddleColumn());
        var cols = Ui.HBox(18);
        cols.SizeFlagsVertical = SizeFlags.ExpandFill;
        cols.AddChild(FleetColumn(Side.Hand));
        cols.AddChild(FleetColumn(Side.Collective));
        _root.AddChild(cols);
    }

    /// <summary>You defend when the battle is in your own system (the owner defends, m7-battle-tactical §9).</summary>
    bool Defending => _s.YouSide is Side y && _s.OwnerSide == y;

    /// <summary>Defend: your system. Attack: theirs, or nobody's when the battle was on open ground.</summary>
    void SetRole(bool defend)
    {
        if (_s.YouSide is not Side y) return;
        var other = y == Side.Hand ? "Collective" : "Hand";
        if (defend) _s.Owner = y.ToString();
        else if (_s.OwnerSide == y || (_s.Owner != "Neutral" && _s.Owner != other)) _s.Owner = other;
    }

    string Summary()
    {
        if (_s.YouSide is not Side y) return "You watch two computer admirals fight.";
        var them = y == Side.Hand ? Side.Collective : Side.Hand;
        string Fleet(Side s) { int sq = _s.SquadronTotal(s); return $"{(s == Side.Hand ? "the Hand" : "the Collective")} ({_s.ShipTotal(s)} ships{(sq > 0 ? $", {sq} squadrons" : "")})"; }
        string where = _s.OwnerSide == null ? "on open ground" : _s.OwnerSide == y ? "in your system" : "in their system";
        string foe = _s.Enemy switch { "Scripted" => "the scripted opponent", "Still" => "a fleet that stands still", _ => "the computer admiral" };
        return $"You command {Fleet(y)} against {Fleet(them)}, {foe}, {where}.";
    }

    Control Card(string name, string line)
    {
        bool picked = _s.Name == name;
        var b = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(300, 100), SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = line }; // four cards: three lines of words fit (first-five film on #610)
        b.Pressed += () => { var keep = _s.You; _s = BattleTestSetup.Preset(name).Copy(); if (keep is "Hand" or "Collective" && keep != _s.You) { bool def = Defending; _s.You = keep; SetRole(def); } Rebuild(); };
        var v = Ui.VBox(4);
        v.MouseFilter = MouseFilterEnum.Ignore;
        v.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        v.OffsetLeft = 14; v.OffsetRight = -14; v.OffsetTop = 10; v.OffsetBottom = -8;
        var n = Ui.Label(name, null, picked ? Look.Text : Look.Text, 17, wrap: false);
        var l = Ui.Label(line, null, Look.Soft, 13);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        foreach (var x in new[] { n, l }) { x.MouseFilter = MouseFilterEnum.Ignore; v.AddChild(x); }
        b.AddChild(v);
        if (picked) Lit(b, Ui.You);
        return b;
    }

    /// <summary>A lit button: the side colour's outline and a tint (the picked card, Play).</summary>
    internal static void Lit(Button b, Color c)
    {
        foreach (var st in new[] { "normal", "hover", "pressed", "focus" })
            b.AddThemeStyleboxOverride(st, Ui.Box(new Color(c, st == "hover" ? 0.30f : 0.20f), 6, c, 2, 12, 8));
    }

    Control FleetColumn(Side side)
    {
        var panel = Ui.Hud(12, 10);
        panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var v = Ui.VBox(4);
        panel.AddChild(v);
        bool you = _s.YouSide == side;
        string who = you ? "you command it" : _s.Enemy == "Scripted" ? "the scripted admiral" : _s.YouSide == null || _s.Enemy != "Still" ? "the computer admiral" : "stands still";
        v.AddChild(Ui.Label((side == Side.Hand ? "The Hand" : "The Collective") + $"  ({who})", null, you ? Ui.You : Ui.Enemy, 20, wrap: false));
        int sq = _s.SquadronTotal(side);
        v.AddChild(Ui.Label($"{_s.ShipTotal(side)} ships" + (sq > 0 ? $", {sq} squadron{(sq == 1 ? "" : "s")}" : ""), null, Look.Muted, 13, wrap: false));

        var lead = Ui.HBox(6);
        lead.AddChild(Ui.Label("Admiral leadership", null, Look.Text, 14, wrap: false));
        var g = new ButtonGroup();
        int cur = side == Side.Hand ? _s.HandLeadership : _s.CollectiveLeadership;
        foreach (int l in new[] { -1, 20, 40, 60, 80, 100 })
        {
            int ll = l;
            lead.AddChild(Ui.Chip(l < 0 ? "none" : l.ToString(), () => { if (side == Side.Hand) _s.HandLeadership = ll; else _s.CollectiveLeadership = ll; }, l < 0 ? "No Admiral with this fleet." : "The Admiral's leadership: a bonus to the fleet's fighters (today's rule).", cur == l, g));
        }
        v.AddChild(lead);
        var retreat = new CheckBox { Text = "Arrives retreating (an Elusive fleet)", ButtonPressed = side == Side.Hand ? _s.HandRetreating : _s.CollectiveRetreating, FocusMode = FocusModeEnum.None };
        retreat.Toggled += on => { if (side == Side.Hand) _s.HandRetreating = on; else _s.CollectiveRetreating = on; };
        v.AddChild(retreat);
        v.AddChild(Ui.Space(4));

        var classes = TacticalBoot.Data.Classes.Where(c => c.Side == (int)side).OrderByDescending(c => c.IsSquadron ? -1 : c.Cost).ThenBy(c => c.Name).ToList();
        foreach (var c in classes)
        {
            var row = Ui.HBox(6);
            if (c.IsSquadron && c == classes.First(x => x.IsSquadron))
                v.AddChild(Ui.Label("Squadrons (12 craft each)", null, Look.Muted, 13, wrap: false));
            var name = Ui.Label(c.Name, null, Look.Text, 15, wrap: false);
            name.CustomMinimumSize = new Vector2(130, 0);
            row.AddChild(name);
            string size = c.Size switch { SizeClass.Fighter => "squadron", SizeClass.Small => "small", SizeClass.Medium => "medium", SizeClass.Large => "large", _ => "huge" };
            string carries = !c.IsSquadron && c.FighterSquadrons > 0 ? $", carries {c.FighterSquadrons}" : "";
            var info = Ui.Label($"{size}{(c.FootprintTiles > 1 ? $", {c.FootprintTiles} tiles" : "")}{carries}{(ShipModels.Find(c.Name)?.StandIn ?? true ? ", stand-in" : "")}", null, Look.Soft, 12, wrap: false);
            info.CustomMinimumSize = new Vector2(120, 0);
            row.AddChild(info);
            int n = _s.Count(side, c.Name);
            string cls = c.Name;
            row.AddChild(Ui.Button("−", () => { _s.SetCount(side, cls, _s.Count(side, cls) - 1); Rebuild(); }, null, null, n == 0));
            var count = Ui.Label(n.ToString(), null, n > 0 ? Look.Text : Look.Dim, 15, wrap: false);
            count.CustomMinimumSize = new Vector2(26, 0);
            count.HorizontalAlignment = HorizontalAlignment.Center;
            row.AddChild(count);
            row.AddChild(Ui.Button("+", () => { _s.SetCount(side, cls, _s.Count(side, cls) + 1); Rebuild(); }));
            v.AddChild(row);
        }
        // where the squadrons start: which carrier takes which, and what does not fit (BattleTestSetup.Loadout, the same split the battle gets)
        if (_s.SquadronTotal(side) > 0)
        {
            var (berths, launched) = _s.Loadout(side);
            var lines = berths.Where(b => b.Squadrons.Count > 0).Select(b =>
                $"{b.Carrier}{(_s.Count(side, b.Carrier) > 1 ? $" {b.Number}" : "")} ({b.Squadrons.Count}/{b.Room}): " +
                string.Join(", ", b.Squadrons.GroupBy(x => x).Select(g => g.Count() > 1 ? $"{g.Count()} {g.Key}" : g.Key))).ToList();
            if (launched.Count > 0)
                lines.Add((_s.SquadronsStart == "Aboard" ? "No room, start launched: " : "Start launched: ") +
                    string.Join(", ", launched.GroupBy(x => x).Select(g => g.Count() > 1 ? $"{g.Count()} {g.Key}" : g.Key)));
            v.AddChild(Ui.Label("Aboard:\n" + string.Join("\n", lines), null, launched.Count > 0 && _s.SquadronsStart == "Aboard" ? Ui.Warn : Look.Soft, 12));
        }
        var clear = Ui.Button("Clear this fleet", () => { _s.Of(side).Clear(); Rebuild(); });
        v.AddChild(clear);
        return panel;
    }

    Control MiddleColumn()
    {
        var panel = Ui.Hud(12, 10);
        var two = Ui.HBox(30);
        panel.AddChild(two);
        var v = Ui.VBox(8);
        two.AddChild(v);
        var v2 = Ui.VBox(8);
        two.AddChild(v2);

        v.AddChild(Ui.Label("All ready-made battles", null, Look.Text, 16, wrap: false));
        var pre = new HFlowContainer();
        pre.AddThemeConstantOverride("h_separation", 6); pre.AddThemeConstantOverride("v_separation", 6);
        pre.CustomMinimumSize = new Vector2(520, 0);
        foreach (var p in BattleTestSetup.Presets)
        {
            var pp = p;
            pre.AddChild(Ui.Button(p.Name, () => { _s = pp.Copy(); Rebuild(); }));
        }
        v.AddChild(pre);

        var saved = BattleTestSetup.SavedNames();
        var save = Ui.HBox(6);
        _saveName = new LineEdit { PlaceholderText = "name this setup", Text = _s.Name, CustomMinimumSize = new Vector2(200, 0) };
        save.AddChild(_saveName);
        save.AddChild(Ui.Button("Save", () => { _s.Name = _saveName.Text.Trim(); if (_s.Name.Length > 0) { _s.Save(); Rebuild(); } }, "Saved setups stay on this computer."));
        if (saved.Count > 0)
        {
            var pick = new OptionButton { FocusMode = FocusModeEnum.None };
            pick.AddItem("Load a saved setup");
            foreach (var n in saved) pick.AddItem(n);
            pick.ItemSelected += i => { if (i > 0 && BattleTestSetup.Load(saved[(int)i - 1]) is BattleTestSetup l) { _s = l; Rebuild(); } };
            save.AddChild(pick);
        }
        v.AddChild(save);
        v.AddChild(Ui.Button("Battle drawing test", () => DrawingTest?.Invoke(), "How big a battle this computer draws smoothly: 20, 40 and 80 ships, about two minutes."));
        v = v2;

        Choice(v, "You command", new[] { ("The Hand", "Hand"), ("The Collective", "Collective"), ("Nobody: watch", "Watch") }, _s.You, x => { _s.You = x; if (x == "Watch") _s.Fog = false; Rebuild(); },
            "Watch = two computer admirals fight; fog is off so you see both.");
        Choice(v, "The other side", new[] { ("Computer admiral", "Computer"), ("Scripted (simple)", "Scripted"), ("Stands still", "Still") }, _s.Enemy, x => { _s.Enemy = x; Rebuild(); },
            "Computer admiral: the real opponent (the Hand fights like a machine, the Collective hits first then leaves). Scripted: the simple first opponent. Stands still: it gives no orders (to test yours).");
        Choice(v, "Whose system", new[] { ("The Hand's", "Hand"), ("The Collective's", "Collective"), ("Nobody's", "Neutral") }, _s.Owner, x => { _s.Owner = x; Rebuild(); },
            "The owner defends: it knows the debris and places its ships after seeing the attacker arrive. Nobody's: both arrive in formation.");
        Choice(v, "Attacker arrives at", new[] { ("12 o'clock", "N"), ("6 o'clock", "S") }, _s.AttackerNorth ? "N" : "S", x => { _s.AttackerNorth = x == "N"; });

        int auto = AutoDiameter();
        var sizes = new List<(string, string)> { ($"Auto ({auto})", "0") };
        foreach (int d in new[] { 20, 24, 30, 36, 42, 48 }) sizes.Add((d.ToString(), d.ToString()));
        Choice(v, "Field across (tiles)", sizes.ToArray(), _s.Diameter.ToString(), x => { _s.Diameter = int.Parse(x); }, "Auto follows the fleets: bigger fleets, bigger field (rule sheet m7 §2.6).");
        Choice(v, "Squadrons start", new[] { ("Aboard their carriers", "Aboard"), ("Launched", "Launched") }, _s.SquadronsStart, x => { _s.SquadronsStart = x; Rebuild(); },
            "Aboard: each carrier takes squadrons up to its room, in fleet order; the rest start launched. Launched: every squadron starts in its side's zone.");
        Choice(v, "Debris", new[] { ("none", "0"), ("4%", "4"), ("8%", "8"), ("14%", "14") }, _s.Debris.ToString(), x => { _s.Debris = int.Parse(x); });

        var nums = Ui.HBox(8);
        nums.AddChild(Ui.Label("Field number", null, Look.Text, 14, wrap: false));
        var field = new SpinBox { MinValue = 1, MaxValue = 99999, Value = _s.FieldNumber, CustomMinimumSize = new Vector2(110, 0) };
        field.ValueChanged += x => _s.FieldNumber = (int)x;
        field.TooltipText = "The same number gives the same debris: a system's own field.";
        nums.AddChild(field);
        nums.AddChild(Ui.Label("Battle seed", null, Look.Text, 14, wrap: false));
        var seed = new SpinBox { MinValue = 1, MaxValue = 99999, Value = _s.Seed, CustomMinimumSize = new Vector2(110, 0) };
        seed.ValueChanged += x => _s.Seed = (int)x;
        seed.TooltipText = "The same seed and the same orders give the same battle.";
        nums.AddChild(seed);
        v.AddChild(nums);

        Choice(v, "Fog", new[] { ("On", "on"), ("Off: see both sides", "off") }, _s.Fog ? "on" : "off", x => { _s.Fog = x == "on"; });
        Choice(v, "Speed", new[] { ("½×", "0.5"), ("1×", "1"), ("2×", "2"), ("4×", "4") }, _s.Speed.ToString(System.Globalization.CultureInfo.InvariantCulture),
            x => { _s.Speed = float.Parse(x, System.Globalization.CultureInfo.InvariantCulture); }, "Test mode only: the finished game has pause and one speed.");
        Choice(v, "Damage", new[] { ("Default", "0"), ("100%", "100"), ("70%", "70"), ("50%", "50") }, _s.DamagePercent.ToString(System.Globalization.CultureInfo.InvariantCulture),
            x => { _s.DamagePercent = int.Parse(x, System.Globalization.CultureInfo.InvariantCulture); }, "How hard every gun hits in the played battle. Lower means longer battles. Default is the game's setting (50% today).");
        Choice(v, "Backdrop", new[] { ("Stars and planet", "planet"), ("Stars", "stars"), ("Off", "off") }, _s.Backdrop,
            x => { _s.Backdrop = x; }, "What lies behind the battle: stars and the system's planet far below, stars only, or plain black (fastest).");
        Choice(v, "Camera slant", new[] { ("45°", "45"), ("55°", "55"), ("60°", "60") }, _s.Pitch.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
            x => { _s.Pitch = float.Parse(x, System.Globalization.CultureInfo.InvariantCulture); }, "How steeply the camera looks down. 45° shows more depth, 60° reads positions best; 55° is the default.");
        return panel;
    }

    static void Choice(VBoxContainer v, string label, (string text, string value)[] items, string current, Action<string> set, string tip = null)
    {
        var row = Ui.HBox(6);
        var l = Ui.Label(label, null, Look.Text, 14, wrap: false);
        l.CustomMinimumSize = new Vector2(150, 0);
        if (tip != null) { l.TooltipText = tip; l.MouseFilter = MouseFilterEnum.Pass; }
        row.AddChild(l);
        var g = new ButtonGroup();
        foreach (var (text, value) in items)
        {
            var val = value;
            row.AddChild(Ui.Chip(text, () => set(val), tip, value == current, g));
        }
        v.AddChild(row);
    }

    /// <summary>The field the engine would pick for these fleets (m7-battle-tactical §2.6), shown on the Auto chip.</summary>
    int AutoDiameter()
    {
        int f = 0;
        foreach (var s in new[] { Side.Hand, Side.Collective })
            foreach (var x in _s.Of(s))
                if (TacticalBoot.Data.TryClass(x.Class, out var c) && !c.IsSquadron) f += c.FootprintTiles * x.Count;
        return Field.DiameterFor(f, TacticalBoot.Params);
    }
}
