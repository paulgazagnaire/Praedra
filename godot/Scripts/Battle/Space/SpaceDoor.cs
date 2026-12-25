using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The page before the battle (70-the-battle-screen, D1). In the middle the battle as it will be: the chosen place as a chart, the enemy over it, the player's ships under it, and one big button. Left the other places (.Places), right the fights
/// of space-fights.csv and the player's own battle (.Fights, .Fleets). Whoever is new here presses the button; everything else is there for whoever wants to click around.
/// It is written on the same places without a box as the battle (<see cref="SpacePane"/>); behind all of it lies the chosen place itself (<see cref="SpaceChart"/>), dark where words stand.
/// </summary>
public partial class SpaceDoor : Control
{
    /// <summary>The button is pressed: this battle. Its number is already drawn.</summary>
    public event Action<SpaceChosen> Fight; public event Action Back;

    const float WideMost = 1680, LeastWide = 1440, LeastHigh = 800; static readonly Color Bright = new("e6eaf6"), Amber = new("e0b34f"), Line1 = new("2a3a66");
    Control _all; SpacePane _where, _battle, _list, _go, _small, _ship, _tag; SpacePane[] _panes = []; Overlay _marks; TextureRect[] _maps = []; ColorRect _back, _shine; ShaderMaterial _backInk, _shineInk;
    SpaceChoices _c; string _root, _design; Rules.SpaceData _data; SpaceScreen _screen; string[] _classes = []; DoorFight[] _fights = []; ImmutableArray<Rules.SpaceGround> _grounds = []; float _real; string _over = ""; int _overOf; SpacePane _overOn; bool _sure; // where the pointer is, and whether it is the pointer that said so last

    /// <summary>What is drawn over the chart: the marks of the ships.</summary>
    sealed partial class Overlay : Control { public Action<Overlay> Paint; public override void _Draw() => Paint?.Invoke(this); }

    /// <summary>Who stands on a side, the biggest first: "Rake and 3 Wasps".</summary>
    public static string Who(IEnumerable<string> classes)
    {
        var all = classes.GroupBy(c => c).Select(g => Many(g.Count(), g.Key)).ToArray(); return all.Length < 2 ? string.Concat(all) : string.Join(", ", all[..^1]) + " and " + all[^1];
    }

    /// <summary>"3 Wasps", but "2 Bond II".</summary>
    static string Many(int n, string cls) => n == 1 ? cls : cls.EndsWith(" II", StringComparison.Ordinal) ? $"{n} {cls}" : $"{n} {cls}s";

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); _root = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"); _design = System.IO.Path.Combine(_root, "design");
        _data = Rules.SpaceData.Load(_root); _screen = SpaceScreen.Load(_design); _fights = DoorStandIns.Fights(_design, _data); _grounds = Rules.SpaceGround.All(_design); _classes = _data.Names.Where(n => ShipModels.Find(n) != null).ToArray(); // what can fly in this battle and has a model
        _c = SpaceChoices.Load(); Mend();
        AddChild(_back = new ColorRect { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore, Material = _backInk = new ShaderMaterial { Shader = SpaceLook.Shader("space_page") } }); _back.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_all = new Control { MouseFilter = MouseFilterEnum.Ignore }); _all.AddChild(_shine = new ColorRect { MouseFilter = MouseFilterEnum.Ignore, Material = _shineInk = new ShaderMaterial { Shader = SpaceLook.Shader("space_go") } });
        _maps = DoorStandIns.Places.Select(_ => new TextureRect { MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.Nearest, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale }).ToArray(); foreach (var m in _maps) _all.AddChild(m);
        _all.AddChild(_marks = new Overlay { MouseFilter = MouseFilterEnum.Ignore, Paint = DrawMarks }); _marks.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _panes = [_where = Pane(), _battle = Pane(), _list = Pane(), _ship = Pane(false), _go = Pane(), _small = Pane()]; foreach (var p in _panes) _all.AddChild(p); _all.AddChild(_tag = Pane(false));
        Resized += Fit; Fit(); Changed(false); if (GetViewportRect().HasPoint(GetViewport().GetMousePosition())) (_mouse, _sure) = (GetViewport().GetMousePosition(), true); SpacePane Pane(bool holds = true) => new() { Holds = holds, Pressed = Press };
    }

    // ---------------------------------------------------------------- how it is laid out

    float _k = 1; /// <summary>The page in points: 1,440 by 800 at least; on a smaller window all of it gets smaller.</summary>
    Vector2 Wide => _all.Size; float Edge => Math.Max(24, (Wide.X - WideMost) / 2); float Mid => MathF.Round(Wide.X / 2);
    const float ListWide = 372, CellWide = 114, OverField = 146, UnderField = 172; float ListX => Wide.X - Edge - ListWide;
    float Radius => MathF.Floor(Math.Min((Wide.Y - OverField - UnderField) / 2, (ListX - Edge - 3 * CellWide) / 2 - 22)); Vector2 Field => new(Mid, MathF.Round((OverField + Wide.Y - UnderField) / 2));
    float Points => GetWindow().Size.X / Math.Max(1, GetViewportRect().Size.X) * _k; // pixels of the screen in one of its points
    void Fit() { var size = GetViewportRect().Size; _k = Math.Min(1, Math.Min(size.X / LeastWide, size.Y / LeastHigh)); _all.Scale = Vector2.One * _k; _all.Size = (size / _k).Round(); _stale = _real + (_shown == null ? 0 : 0.25f); }

    public override void _Process(double delta)
    {
        float dt = Math.Min(0.1f, (float)delta); _real += dt; _was = _mouse / _k; var at = _was; _overOn = null; _over = ""; _overOf = 0; if (_page == null && _sure && GetViewportRect().HasPoint(_mouse)) foreach (var p in _panes) if (p.Holds && p.On && p.Box.HasPoint(at) && p.At(at) is { } s) { _overOn = p; _over = s.Name; _overOf = s.Of; }
        foreach (var p in _panes) p.MouseDefaultCursorShape = _overOn == p ? CursorShape.PointingHand : CursorShape.Arrow;
        Draws(dt); bool on = _page == null; _where.Tell(on, dt, Points, WriteWhere); _battle.Tell(on, dt, Points, WriteBattle); _list.Tell(on, dt, Points, WriteList); _ship.Tell(on && CardOf() != null, dt, Points, WriteShip); _go.Tell(on, dt, Points, WriteGo); _small.Tell(on, dt, Points, WriteSmall);
        var tag = on ? AtPointer() : null; _tag.Tell(tag != null, 1, Points, p => WriteTag(p, tag.Value)); _marks.Visible = on; foreach (var (m, i) in _maps.Select((m, i) => (m, i))) m.Visible = on && m.Texture != null; _shine.Visible = on; _marks.QueueRedraw();
    }
    Vector2 _was = new(-1, -1), _mouse = new(-1, -1); // on the page, and on the window
    public override void _Input(InputEvent e) { if (e is InputEventMouse m && (m.Position != _mouse || e is InputEventMouseButton)) (_mouse, _sure) = (m.Position, true); }

    // ---------------------------------------------------------------- what is chosen

    /// <summary>What is saved may be from another day: classes, places and fights that are not there any more go.</summary>
    void Mend()
    {
        if (!_fights.Any(f => f.Id == _c.Fight)) (_c.Fight, _c.Elsewhere) = (_fights.Length > 0 ? _fights[0].Id : "", ""); if (_grounds.All(g => g.Id != _c.Elsewhere)) _c.Elsewhere = "";
        if (_c.Own is { } own) { ImmutableArray<Rules.FleetShip> Good(ImmutableArray<Rules.FleetShip> f, int side) => f.Where(s => _classes.Contains(s.Class) && _data[s.Class].Side == side).Take(Rules.SpaceFleet.MostShips).ToImmutableArray(); _c.Own = own with { You = Good(own.You, own.Side), Foe = Good(own.Foe, 1 - own.Side), Place = _grounds.Any(g => g.Id == own.Place) ? own.Place : First }; }
        if (_fights.Length == 0) _c.Mine = true; if (_c.Mine && _c.Own == null) _c.Own = Mine();
    }
    string First => _grounds.FirstOrDefault(g => g.Id == "shallows")?.Id ?? _grounds.FirstOrDefault()?.Id ?? "shallows";

    DoorFight Picked => _fights.FirstOrDefault(f => f.Id == _c.Fight);
    /// <summary>The battle as it stands on the page now.</summary>
    public SpaceChosen Now
    {
        get
        {
            var s = _c.Mine && _c.Own != null ? _c.Own : Picked is not { } f ? Mine() : new SpaceChosen { Fight = f.Id, Setup = _c.Elsewhere is "" || _c.Elsewhere == f.Ground ? f.Setup : null, Place = _c.Elsewhere is "" ? f.Ground : _c.Elsewhere, You = f.Fleets[f.Side].Ships, Foe = f.Fleets[1 - f.Side].Ships, Side = f.Side, Attacker = f.Attacker };
            return s with { Grade = _c.Grade, Number = _c.Number ?? 0, FogOff = _c.FogOff, Pace = _c.Pace, LeadsYou = _c.LeadsYou, LeadsFoe = _c.LeadsFoe };
        }
    }
    /// <summary>The first battle of the player's own: the fight he looks at, to change.</summary>
    SpaceChosen Mine() => Picked is { } f ? new() { Place = _c.Elsewhere is "" ? f.Ground : _c.Elsewhere, You = f.Fleets[f.Side].Ships, Foe = f.Fleets[1 - f.Side].Ships, Side = f.Side, Attacker = f.Attacker < 0 ? f.Side : f.Attacker } : new() { Place = First, You = [new(_classes.First(c => _data[c].Side == 0))], Foe = [new(_classes.First(c => _data[c].Side == 1))], Attacker = 0 };

    /// <summary>Something has been chosen: it is kept, and everything that shows it is drawn anew.</summary>
    void Changed(bool save = true)
    {
        _show = Now; _stale = 0; if (save) _c.Save(); int asked = ++_asked; var now = _show; _why = now.You.IsEmpty ? "You have no ship yet. Click a class on the right." : now.Foe.IsEmpty ? "There is no enemy yet. Click a class on the right." : ""; if (_why != "") { _stand = null; _helpless = null; return; }
        _placing = Task.Run(() => { try { var s = now.Scene(_design, _data, now.Number); return (asked, s, SpaceChosen.Helpless(s, _data), (string)null); } catch (ArgumentException e) { return (asked, null, null, e.Message); } }); // where each ship will stand; the rules say so
    }
    SpaceChosen _show; int _asked; Task<(int Asked, Rules.SpaceScene Scene, int? Helpless, string Why)> _placing; int? _helpless; Rules.SpaceScene _stand; string _why = "";

    /// <summary>To battle: with a number of its own every time, unless a tester wants a certain one. rule: m7-space-battle §2.3</summary>
    void Start()
    {
        if (_why != "") return; var s = Now; if (_c.Number == null) for (int tries = 0; tries < 20; tries++) { s = s with { Number = GD.Randi() % 999_999 + 1 }; try { s.Scene(_design, _data, s.Number); break; } catch (ArgumentException) { } } // a crowded place has no room for some of them
        Fight?.Invoke(s);
    }

    // ---------------------------------------------------------------- the hands

    void Press(SpacePane on, SpacePane.Spot? what, InputEventMouseButton b)
    {
        if (!b.Pressed || b.ButtonIndex != MouseButton.Left || what is not { } s) return; if (_typing != null && s.Name != "number") Typed(false); Do(s.Name, s.Of);
    }
    /// <summary>Everything that can be pressed, by its name.</summary>
    void Do(string name, int of)
    {
        switch (name)
        {
            case "go": Start(); break; case "back": Back?.Invoke(); break; case "help": Controls(); break;
            case "place": Go(DoorStandIns.Places[of].Id); break; case "fight": Pick(of); break; case "fights": Front(false); break; case "own": Front(true); break; case "change": _c.Own = Mine(); Front(true); break;
            case "grade": _c.Grade = (AdmiralGrade)of; Changed(); break;
            case "you" or "foe": Take(name == "you", of); break; case "wing": Mix(of); break; case "add": Add(_classes[of]); break; case "fair": Fair(); break; case "side": Lead(of); break; case "attack": _c.Own = _c.Own with { Attacker = of == 1 ? _c.Own.Side : 1 - _c.Own.Side }; Changed(); break;
            case "number": if (_typing != null) Typed(true); else _typing = ""; break; case "fog": _c.FogOff = !_c.FogOff; Changed(); break; case "pace": _c.Pace = _c.Pace switch { 1 => 2, 2 => 4, 4 => 0.5f, _ => 1 }; Changed(); break;
            case "leads": { int Next(int n) => (n + 10) % 110; if (of == 0) _c.LeadsYou = Next(_c.LeadsYou); else _c.LeadsFoe = Next(_c.LeadsFoe); Changed(); break; }
        }
    }
    void Front(bool mine) { if (mine) _c.Own ??= Mine(); _c.Mine = mine && _c.Own != null || _fights.Length == 0; Changed(); }
    void Pick(int fight) { (_c.Fight, _c.Elsewhere, _c.Mine) = (_fights[fight].Id, "", false); Changed(); }
    /// <summary>Another place: a fight moves there with its fleets, the player's own battle as well.</summary>
    void Go(string place) { if (_grounds.All(g => g.Id != place)) return; if (_c.Mine) _c.Own = _c.Own with { Place = place }; else _c.Elsewhere = place == Picked?.Ground ? "" : place; Changed(); }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } key) return; var k = key.PhysicalKeycode; bool mine = true; if (_page != null) { if (k is Key.Escape or Key.Enter or Key.KpEnter && !key.Echo) Close(); else mine = false; }
        else if (_typing != null && k is not (Key.Tab or Key.Up or Key.Down or Key.Left or Key.Right)) { char c = (char)key.Unicode; if (c is >= '0' and <= '9') { if (_typing.Length < 9) _typing += c; } else if (k == Key.Backspace) _typing = _typing.Length > 0 ? _typing[..^1] : ""; else if (k is Key.Enter or Key.KpEnter) Typed(true); else if (k == Key.Escape) Typed(false); }
        else if (k is Key.Enter or Key.KpEnter) { if (!key.Echo) Start(); } else if (k == Key.Escape) { if (!key.Echo) Back?.Invoke(); } else if (k == Key.Tab) { if (!key.Echo) Front(!_c.Mine); } else if (key.Unicode == '?' || k == Key.F1) Controls();
        else if (k is Key.Up or Key.Down) { if (!_c.Mine && _fights.Length > 0) Pick(Mathf.PosMod(Array.IndexOf(_fights, Picked) + (k == Key.Down ? 1 : -1), _fights.Length)); }
        else if (k is Key.Left or Key.Right) { var all = Shown.Where(i => Ground(i) != null).ToArray(); if (all.Length > 0) Go(DoorStandIns.Places[all[Mathf.PosMod(Array.FindIndex(all, i => DoorStandIns.Places[i].Id == _show.Place) + (k == Key.Right ? 1 : -1), all.Length)]].Id); } else mine = false;
        if (mine) { if (k != Key.F1) _sure = false; if (IsInsideTree()) GetViewport().SetInputAsHandled(); }
    }

    Control _page;
    void Controls() { if (_page == null) AddChild(_page = SpaceHelp.Middle(SpaceHelp.Controls(SpaceHelp.Square("Close", Close)), () => Math.Max(0.5f, GetViewportRect().Size.Y / 810))); }
    void Close() { _page?.QueueFree(); _page = null; }

    // ---------------------------------------------------------------- the middle: the battle as it will be

    const float Slot = 74, RowWide = 8 * Slot, Icon2 = 64; // a ship at twice its size
    void WriteBattle(SpacePane p)
    {
        var look = DoorStandIns.Look(_show.Place); p.Box = new Rect2(Mid - RowWide / 2, 0, RowWide, Wide.Y - 104); p.Words(Mid, 16, look.Name, Bright, 32, middle: true); p.Words(Mid, 52, look.Line, Look.Muted, middle: true);
        Row(p, false, 86); Row(p, true, Wide.Y - UnderField + 5); float top = OverField + 4, low = Wide.Y - UnderField - 38; bool mine = _c.Mine;
        SideLine(p, false, top); SideLine(p, true, low);
    }
    static string Named(int side) => side == 0 ? "The Hand" : "The Collective";
    /// <summary>In the corners beside the field: who that is, what it costs, and what brings it here.</summary>
    void SideLine(SpacePane p, bool you, float y)
    {
        var fleet = you ? _show.You : _show.Foe; int side = you ? _show.Side : 1 - _show.Side; float x = Mid - RowWide / 2, x1 = Mid + RowWide / 2; p.Words(x, y, Named(side), you ? Ui.You : Ui.Enemy); p.Words(x, y + 18, $"cost {DoorStandIns.Worth(fleet, _data)}", Look.Muted);
        p.Words(x1, y, you ? "You" : "Enemy", you ? Ui.You : Ui.Enemy, right: true); if (_show.Attacker >= 0) p.Words(x1, y + 18, _show.Attacker == side ? you ? "attack" : "attacks" : you ? "defend" : "defends", Look.Muted, right: true); if (_helpless == side) p.Words(x, you ? y - 20 : y + 36, you ? "You cannot hurt them" : "They cannot hurt you", Amber);
    }
    /// <summary>One side's ships in a row, their names under them, alike ones together under one name.</summary>
    void Row(SpacePane p, bool you, float y)
    {
        var fleet = you ? _show.You : _show.Foe; string ramp = you ? "you" : "enemy", spot = you ? "you" : "foe"; int n = fleet.Length; float x = Mid - n * Slot / 2; bool own = _c.Mine; if (n == 0) { p.Words(Mid, y + 10, you ? "No ship yet" : "No enemy yet", Amber, middle: true); return; }
        for (int i = 0; i < n; i++) { bool over = _over == spot && _overOf == i; p.Picture(x + i * Slot + (Slot - Icon2) / 2, y + (over ? -2 : 0), SpaceIcons.Class(fleet[i].Class, ramp), 2, 1, !you); p.Spots.Add(new(new Rect2(x + i * Slot, y - 4, Slot, 54), spot, i)); Wing(fleet[i].Squadrons, x + (i + 0.5f) * Slot, i + (you ? 0 : 100)); }
        for (int i = 0; i < n;) { int to = i; while (to + 1 < n && fleet[to + 1].Class == fleet[i].Class && Same(fleet[to + 1].Squadrons, fleet[i].Squadrons)) to++; int many = to - i + 1; bool over = _over == spot && _overOf >= i && _overOf <= to; p.Words(x + (i + to + 1) * Slot / 2, y + 33, Many(many, fleet[i].Class), over ? Bright : Look.Text, middle: true); i = to + 1; }
        void Wing(ImmutableArray<string> all, float mid, int of) // its squadrons, a small mark each: a full one carries torpedoes
        {
            if (DoorStandIns.Squadrons(you ? _show.Side : 1 - _show.Side, _data).Count == 0 || _data[fleet[of % 100].Class].Hangar == 0) return; bool over = _over == "wing" && _overOf == of; int many = all.IsDefaultOrEmpty ? 0 : all.Length; float wide = Math.Max(1, many) * 7 - 2, at = MathF.Round(mid - wide / 2); var ink = over ? Bright : you ? Ui.You : Ui.Enemy;
            if (many == 0) p.Fill(MathF.Round(mid) - 6, y + 56, 12, 1, over ? Bright : Look.Soft); for (int i = 0; i < many; i++) if (DoorStandIns.Bomber(all[i])) p.Fill(at + i * 7, y + 54, 5, 5, ink); else p.Fill(at + i * 7 + 1, y + 55, 3, 3, over ? Bright : Look.Text); p.Spots.Add(new(new Rect2(mid - Slot / 2, y + 49, Slot, 14), "wing", of));
        }
        static bool Same(ImmutableArray<string> a, ImmutableArray<string> b) => a.IsDefaultOrEmpty ? b.IsDefaultOrEmpty : !b.IsDefaultOrEmpty && a.SequenceEqual(b);
    }

    void WriteGo(SpacePane p)
    {
        const float W = 300, H = 56; var box = new Rect2(Mid - W / 2, Wide.Y - 104, W, H); bool can = _why == "", over = _over == "go"; p.Box = box; var halo = new Vector2(150, 3); _shine.Position = box.Position - halo; _shine.Size = box.Size + 2 * halo; _shineInk.SetShaderParameter("box", box.Size); _shineInk.SetShaderParameter("halo", halo); _shineInk.SetShaderParameter("points", Points); _shineInk.SetShaderParameter("much", can ? over ? 1.5f : 1f : 0f);
        p.Frame(box, can ? over ? Pulse1 : Ui.You : Line1); p.Words(Mid, box.Position.Y + 11, "To battle", can ? Colors.White : Look.Dim, 32, middle: true); if (can) { p.Words(box.End.X - 8, box.End.Y - 24, "Enter", Pulse1, right: true); p.Spots.Add(new(box, "go", 0)); } else p.Words(Mid, box.Position.Y - 22, _why, Amber, middle: true);
    }
    static readonly Color Pulse1 = new("a9cfe5");

    /// <summary>The lowest line: the way back, the controls, and what only testers need.</summary>
    void WriteSmall(SpacePane p)
    {
        float y = Wide.Y - 28; p.Box = new Rect2(0, y - 6, Wide.X, 34); float x = Edge; x += Key1("Esc", "Back", "back", x) + 22; Key1("?", "Controls", "help", x);
        var said = new List<(string Text, string Name, int Of, bool On)> { (_typing != null ? $"Battle number {_typing}{(_real % 1 < 0.5f ? "_" : " ")}" : _c.Number is { } n ? $"Battle number {n}" : "Battle number: a new one", "number", 0, _typing != null || _c.Number != null), (_c.FogOff ? "Fog off" : "Fog on", "fog", 0, _c.FogOff), ($"Speed {(_c.Pace == 0.5f ? "1/2" : _c.Pace.ToString("0"))}", "pace", 0, _c.Pace != 1) };
        if (DoorStandIns.LeadershipCounts) { said.Add(($"Your Admiral {_c.LeadsYou}", "leads", 0, _c.LeadsYou != 0)); said.Add(($"Theirs {_c.LeadsFoe}", "leads", 1, _c.LeadsFoe != 0)); }
        const float Gap = 24; string first = "For testers"; float wide = SpacePane.Wide(first) + said.Sum(s => Gap + SpacePane.Wide(s.Text)); x = Mid - MathF.Round(wide / 2); x += p.Words(x, y, first, Look.Soft); foreach (var (text, name, of, on) in said) { x += Gap; float w = p.Words(x, y, text, _over == name && _overOf == of ? Bright : on ? Amber : Look.Soft); p.Spots.Add(new(new Rect2(x - 8, y - 4, w + 16, 28), name, of)); x += w; }
        float Key1(string key, string word, string name, float at) { bool over = _over == name; float k = p.Words(at, y, key, Look.Soft), w = p.Words(at + k + 8, y, word, over ? Bright : Look.Muted); p.Spots.Add(new(new Rect2(at - 8, y - 4, k + w + 24, 28), name, 0)); return k + 8 + w; }
    }
    string _typing; void Typed(bool take) { if (take) { _c.Number = ulong.TryParse(_typing, out ulong n) ? n : null; Changed(); } _typing = null; }

    // ---------------------------------------------------------------- at the pointer

    /// <summary>What lies under the pointer, or what a click there does; null: it says so itself.</summary>
    (string Verb, string Word, bool Bad)? AtPointer()
    {
        bool full = false; switch (_over)
        {
            case "place": { var look = DoorStandIns.Places[_overOf]; return Ground(_overOf) == null ? (look.Name, "nobody has found it yet", false) : look.Id == _show.Place ? null : ("Fight here", "", false); }
            case "you" or "foe": return _c.Mine ? ("Take it out", "", false) : null;
            case "wing": return (MixWords(_overOf), _c.Mine ? "click for others" : "", false);
            case "add": { var c = _data[_classes[_overOf]]; full = (c.Side == _show.Side ? _show.You : _show.Foe).Length >= Rules.SpaceFleet.MostShips; return full ? ("Eight ships at most", "", true) : ("Add", $"cost {c.Cost}", false); }
            case "number": return _typing == null ? ("Type a number", "the same one gives the same battle", false) : _typing == "" ? ("Type it", "or Enter for a new one every time", false) : ("Enter", "takes it", false);
            case "fog": return (_c.FogOff ? "Hide them again" : "See everything", "", false); case "pace": return ("Slower or faster", "", false); case "leads": return ("How well this Admiral leads", "", false);
        }
        return null;
    }
    void WriteTag(SpacePane p, (string Verb, string Word, bool Bad) t)
    {
        const float Pad = 8, High = 25; float wide = SpacePane.Wide(t.Verb) + (t.Word == "" ? 0 : 8 + SpacePane.Wide(t.Word)) + 2 * Pad; var mouse = _was; var at = (mouse + new Vector2(18, 20)).Round(); if (at.X + wide > Wide.X - 4) at.X = mouse.X - 10 - wide; if (_over is "you" or "foe" or "wing" || at.Y + High > Wide.Y - 4) at.Y = mouse.Y - 12 - High; at = at.Round();
        p.Fill(at.X, at.Y, wide, High, new Color(Look.Band, 1)); float x = at.X + Pad; x += p.Words(x, at.Y + 2, t.Verb, t.Bad && t.Word == "" ? Ui.Enemy : Bright); if (t.Word != "") p.Words(x + 8, at.Y + 2, t.Word, t.Bad ? Ui.Enemy : Look.Muted); p.Box = new Rect2(at, new Vector2(wide, High));
    }

    // ---------------------------------------------------------------- for the checks

    /// <summary>Where something that can be pressed is on the screen; null: it is not there.</summary>
    public Vector2? At(string name, int of = 0) { foreach (var p in _panes) if (p.On) foreach (var s in p.Spots) if (s.Name == name && s.Of == of) return _all.GetGlobalTransform() * s.Box.GetCenter(); return null; }
    public int HowMany(string name) => _panes.Where(p => p.On).Sum(p => p.Spots.Count(s => s.Name == name)); public bool Reading => _page != null; public string Why => _why; public string[] Classes => _classes; public DoorFight[] Fights => _fights;
    /// <summary>Everything that was asked for is drawn.</summary>
    public bool Drawn => _painting == null && _placing == null && _stale > 1e8f && _turn >= 1;
}
