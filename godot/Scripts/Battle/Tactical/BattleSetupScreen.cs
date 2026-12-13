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
    public event Action DrawingTest;

    BattleTestSetup _s;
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

    void Build()
    {
        foreach (Node c in _root.GetChildren()) c.QueueFree();
        // the title and the buttons stay at the top, always in view
        var head = Ui.HBox(12);
        head.AddChild(Ui.Label("Battle test mode", null, Look.Text, 32, wrap: false));
        var blurb = Ui.Label("The played space battle on its own: pick both fleets, fight, fight again. The normal game keeps its instant battles.", null, Look.Muted, 14);
        blurb.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        head.AddChild(blurb);
        // a side of squadrons only is allowed, but somebody must bring a ship (m7-battle-tactical §13.1)
        bool ok = _s.ShipTotal(Side.Hand) + _s.SquadronTotal(Side.Hand) > 0 && _s.ShipTotal(Side.Collective) + _s.SquadronTotal(Side.Collective) > 0
            && _s.ShipTotal(Side.Hand) + _s.ShipTotal(Side.Collective) > 0;
        var go = Ui.Button("Fight", () => Fight?.Invoke(_s.Copy()), ok ? "Start this battle." : "Each side needs a ship or a squadron, and one side a ship.", "Primary", !ok);
        go.CustomMinimumSize = new Vector2(160, 44);
        head.AddChild(go);
        head.AddChild(Ui.Button("Battle drawing test", () => DrawingTest?.Invoke(), "How big a battle this computer draws smoothly: 20, 40 and 80 ships, about two minutes."));
        head.AddChild(Ui.Button("Main menu", () => Back?.Invoke()));
        _root.AddChild(head);

        var cols = Ui.HBox(18);
        cols.SizeFlagsVertical = SizeFlags.ExpandFill;
        cols.AddChild(FleetColumn(Side.Hand));
        cols.AddChild(MiddleColumn());
        cols.AddChild(FleetColumn(Side.Collective));
        _root.AddChild(cols);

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
        panel.CustomMinimumSize = new Vector2(470, 0);
        var v = Ui.VBox(8);
        panel.AddChild(v);

        v.AddChild(Ui.Label("Ready-made battles", null, Look.Text, 16, wrap: false));
        var pre = new HFlowContainer();
        pre.AddThemeConstantOverride("h_separation", 6); pre.AddThemeConstantOverride("v_separation", 6);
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
        v.AddChild(Ui.Space(4));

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
