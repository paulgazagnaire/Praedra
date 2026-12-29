using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The battle screen (70-the-battle-screen): what is written round the field, and how it is laid out. No boxes: a shade that dissolves into dots (SpacePane, SpaceShade), pictures before words, one line where one is enough.
// Left the player's ships (.Fleet), top middle who is winning and top left the news (.Balance, .News), bottom middle the orders (.Bar), bottom right the chosen ship (.Ship), top right the enemy (.Foe), and one word with one number at the pointer (.Tag).
public partial class SpaceCommand
{
    const int Letters = 24; /// <summary>Letters over the field are 16 points high as everywhere; what was measured for letters of 24 shrinks with them.</summary>
    static float Tall => 2 / 3f;
    static readonly Color Red = new("e98181"), Amber = new("e0b34f"), Bright = new("e6eaf6"), Pulse1 = new("a9cfe5"), Line1 = new("2a3a66");
    SpacePane _fleet, _balance, _wire, _orderBar, _ship, _foe, _tag; SpaceShade _shade; SpacePane[] _panes = []; bool _onTop; /* the pointer is on the clock or the question mark: nothing on the field is meant */ float _step; int[] _numbered = []; // the player's ships in the order of their number keys: a lost one keeps its number


    void Panels()
    {
        ShowsAsKept(); _numbered = Own().Select(s => s.Id).ToArray(); _panes = [_fleet = Pane(true), _balance = Pane(false), _wire = Pane(false), _orderBar = Pane(true), _ship = Pane(true), _foe = Pane(false)]; _ship.Lets = _fleet.Lets = p => Beneath(p) >= 0;
        AddChild(_shade = new SpaceShade(_panes)); MoveChild(_shade, _words.GetIndex()); foreach (var p in _panes) AddChild(p); AddChild(_tag = Pane(false)); AddChild(_ringPane = Pane(false)); Resized += Fit; Fit(); Lists();
        SpacePane Pane(bool holds) => new() { Holds = holds, Pressed = Press, Drawn = Drag, Else = Through };
    }
    void Fit() { var w = GetWindow().Size; _s.Readable(73f * Tall * w.Y / w.X, Legible, BarRoom, Open); _s.Rings(FullShield); }
    Vector2 Wide => GetViewportRect().Size;

    /// <summary>In every picture: what stands on each of them now.</summary>
    void Lists()
    {
        float points = GetWindow().Size.X / Math.Max(1, Wide.X), dt = _step; bool there = !Over && _page == null && !Opening && !_films && Filmed == null; _side = null; if (there && _overPanel && _ship.At(Pointer) is { Name: "side" } side) _side = (Rules.GunArc)side.Of;
        _rowOver = there && _overPanel && _fleet.At(Pointer) is { Name: "ship" } row ? row.Of : -1; _flockOver = there && _overPanel && _fleet.At(Pointer) is { Name: "flock" } line ? (Flock)line.Of : null; _onTop = there && (_balance.At(Pointer) is { Name: "clock" or "help" or "follow" or "letgo" or "still" } || _wire.At(Pointer) is { Name: "fire" or "guards" });
        CountBombs(); /* the row and the line of news from the same count: "13 bombers, 9 s" stood over "10 bombers, 11 s" (the critic of build 32, where a picture took two seconds) */ _fleet.Tell(there, dt, points, WriteFleet); _balance.Tell(_page == null && !Opening && !_films && Filmed == null && !AllRead && _card is not { Visible: true }, dt, points, WriteBalance); _ship.Tell(there && _chosen.Any(i => _view.Ship(i) != null), dt, points, WriteShip); _orderBar.Tell(there && (Watching || AsksRest || _loose.Count > 0 || _chosen.Any(i => _view.Ship(i) != null)), dt, points, WriteBar);
        LayNews(); _wire.Tell(Filmed == null && _news.Count > 0 && _page == null && !Opening && !AllRead && (!_films || _clock < NewsStays), dt, points, WriteNews); var foe = there ? FoeShown() : -1; if (foe >= 0) _foeShown = foe; _foe.Tell(foe >= 0, dt, points, WriteFoe); var tag = there ? AtPointer() : null; _tagSays = tag is var (verb, rest, _) ? $"{verb} {rest}".Trim() : ""; _tag.Tell(tag != null && Speaks(tag.Value), _tag.On ? dt : 1, points, p => WriteTag(p, tag.Value)); _ringPane.Tell(MenuUp, 1, points, WriteMenu); ShowFace(dt, points); Stars(); /* last: it keeps clear of what is written in this picture, not in the last one */ ShineThrough(); _shade.Lay(points);
    }

    /// <summary>A button of the mouse on one of them.</summary>
    void Press(SpacePane on, SpacePane.Spot? what, InputEventMouseButton b)
    {
        if (!b.Pressed || what is not { } spot || TooLate) return; if (on == _fleet) { if (spot.Name == "flock") OnFlock((Flock)spot.Of, b); else OnRow(spot.Of, b); } else if (on == _orderBar && b.ButtonIndex == MouseButton.Left) { if (spot.Name == "pace") SetPace(spot.Of); else Do(spot.Name); } else if (on == _ship && b.ButtonIndex == MouseButton.Left) { if (spot.Name == "side") TurnSide((Rules.GunArc)spot.Of); else if (spot.Name == "ship") Choose([spot.Of]); }
    }
    void Drag(SpacePane on, SpacePane.Spot? what) { if (on == _fleet && what is { Name: "ship" } s && _rowFrom >= 0 && s.Of != _rowFrom && !_chosen.Contains(s.Of)) Choose([s.Of], true); else if (on == _fleet && what is { Name: "flock" } line && _rowFrom >= 0 && _rowFrom != int.MaxValue) Choose(Of((Flock)line.Of).Select(f => f.Id), true); }
    /// <summary>Wheel and fingers over the words move the camera as they do beside them.</summary>
    void Through(InputEvent e) => _GuiInput(e);

    // ---------------------------------------------------------------- what the checks and the camera ask

    /// <summary>What stands at the pointer, else what stands over the buttons, else what the battle waits for.</summary>
    public string Helps => _barSays != "" ? _barSays : _tagSays != "" ? _tagSays : _waitsFor; string _tagSays = "", _barSays = "", _waitsFor = "";
    public Rect2 HelpBox => _tag.Box; public Rect2 ListBox => _fleet.Box; public Rect2 PanelBox => _ship.Box; public int HelpLines => 1; public float ShieldRoom => FleetWide - 76 - SpacePane.Wide(ShieldSays); public string ShieldSays => _chosen.Count > 0 && _view.Ship(_chosen[0]) is { } s ? ShieldWords(s) : ""; public float Shaded => _shade.Covers();
    /// <summary>The middle of a button of the bar, or of what else can be pressed under that name.</summary>
    public Vector2 ButtonAt(string name) => (_orderBar?.Named(name) ?? _ship?.Named(name) ?? _balance?.Named(name) ?? _wire?.Named(name))?.Box.GetCenter() ?? new Vector2(-1, -1);
    /// <summary>The number key of a ship of the player.</summary>
    public Key KeyOf(int ship) => Key.Key1 + Array.IndexOf(_numbered, ship);
    public Vector2 RowAt(int ship) => _fleet.Named("ship", ship)?.Box.GetCenter() ?? new Vector2(-1, -1); public Vector2 SideAt(Rules.GunArc arc) => _ship.Spots.First(s => s.Name == "side" && s.Of == (int)arc).Box.GetCenter(); public Vector2 IconAt(int ship) => _balance.Named("ship", ship)?.Box.GetCenter() ?? new Vector2(-1, -1);
    /// <summary>What the player has clicked on lies on the field or on one of the places that take clicks.</summary>
    public bool Covered(Vector2 p) => _panes.Any(q => q.Holds && q.On && q.Box.Grow(4).HasPoint(p)) || _balance.Box.HasPoint(p) || _wire.On && _wire.Box.HasPoint(p) || _foe.Box.HasPoint(p);
    /// <summary>The ship whose hull or name lies under the ship's panel there: it is meant, not the panel (order 85c). The buttons and the lines of the list keep their clicks: a big ship behind the list would take all of them.</summary>
    int Beneath(Vector2 p) => (_ship.On && _ship.Box.HasPoint(p) || _fleet.On && _fleet.Box.HasPoint(p) && _fleet.At(p) == null) && !Over && _page == null && !Opening && Under(p) is >= 0 and int s && !_chosen.Contains(s) ? s : -1;
    /// <summary>The panels are a little thin over the ships that lie behind them, and wide open while the pointer is on one of those. An Edict's ring is as big as the whole panel: only so much round its middle is open, or no word there could be read (played on 26 December).</summary>
    const float MostOpen = 72; /// <summary>For the check: half the width of each place that is open.</summary>
    public IEnumerable<float> Holes => _shade.Opened;
    void ShineThrough()
    {
        int on = Beneath(Pointer); if (on >= 0) _beneath = on; foreach (var q in new[] { _ship, _fleet }) q.Stands = Mathf.MoveToward(q.Stands, on >= 0 && q.Box.HasPoint(Pointer) ? 0.3f : 1, _step / 0.2f); float wide = (1 - Math.Min(_ship.Stands, _fleet.Stands)) / 0.7f;
        var behind = new List<(Vector2, Vector2, float)>(); var over = new[] { _ship, _fleet, _foe }.Where(q => q.On && q.Box.HasArea()).ToArray(); float flat = Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant)), pixel = Pixel();
        if (!Over && over.Length > 0) foreach (var s in _s.Ships) { if (!Here(s) || _chosen.Contains(s.Index)) continue; var at = Screen(Lifted(s.Index)); float r = Math.Min(MostOpen, SpaceScene.SideRing(s) / pixel); var half = new Vector2(r, r * flat); if (over.Any(q => q.Box.Intersects(new Rect2(at - half, half * 2)))) behind.Add((at, half + Vector2.One * 22, s.Index == _beneath ? wide : 0)); }
        _shade.Open(behind);
    }
    int _beneath = -1; // the ship under a panel that the pointer was on last
    bool OnPane(Vector2 p) => _panes.Any(q => q.Holds && q.On && q.Box.HasPoint(p));

    /// <summary>The circle a ship stands in, in the picture: its middle and how far it reaches.</summary>
    (Vector2 Mid, float R) Ring(SpaceShip s) => (Screen(s.Node.Position), s.Long * RingWide / Pixel() * Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant)));
    bool _ordered; // the player has given an order in this battle
    /// <summary>What the player has done himself, over all battles since the game was started. A line that tells him how goes for good once he has done it three times (57-played-by-hand, point 8); what a line says about the battle stays.</summary>
    static readonly Dictionary<string, int> _done = new(StringComparer.Ordinal); const int Knows = 3;
    static void Did(string what) => _done[what] = _done.GetValueOrDefault(what) + 1;
    static string How(string what, string line) => _done.GetValueOrDefault(what) < Knows ? line : "";
    /// <summary>Whoever is chosen will not go in, or does not, while the shield of this one is up. The rules engine says so. rule: m7-space-battle §19.6</summary>
    int[] StayOut(int foe) => _chosen.Where(c => _shown?.Ways.Any(w => w.Waits && w.Order.Target == foe && w.Order.Ship == c) == true || _view.Ship(c) is { Waits: true } && OrderOf(c)?.Target == foe).ToArray();
    string Named() => _chosen.Count == 1 ? _log.Ships[_chosen[0]].Class : "ships";

    /// <summary>The shield in the panel: how much there is, who holds it down, or in how many seconds it comes back if nothing hits the ship until then. That is what a rock is good for (review 56).</summary>
    string ShieldWords(Rules.ShipView s)
    {
        if (s.Shield > 0 || s.Class.ShieldMilli == 0) return $"Shield {s.Shield / 1000}/{s.Class.ShieldMilli / 1000}" + (s.Uncovered && (_metCraft || s.Side != Side) ? ", uncovered" : ""); if (s.ShieldBackAt < 0) return "Shield gone"; var hits = _hits.GetValueOrDefault(s.Id)?.Where(h => _view.Tick - h.Tick < Pause).ToArray() ?? [];
        if (hits.Length > 0 && hits.All(h => h.Gun == Rules.GunKind.Ciws) && hits.Select(h => h.By).Where(b => b >= 0).Distinct().ToArray() is { Length: > 0 } by) return "Shield kept down by " + (by.Select(b => _log.Units[b].Class).Distinct().Count() == 1 ? $"{(by.Length == 1 ? "the" : by.Length)} {_log.Units[by[0]].Class}{(by.Length == 1 ? "" : "s")}" : $"{by.Length} ships");
        return hits.Any(h => _view.Tick - h.Tick <= 10) ? "Shield down" : $"Shield back in {Math.Max(1, (s.ShieldBackAt - _view.Tick + 9) / 10)} s"; // while hits keep coming nobody can say when
    }
    int Pause => _view.Data.Params is { VolleyFire: true } p ? p.ShieldPauseVolleyTicks : _view.Data.Params.ShieldPauseTicks; // ticks without a hit until a shield starts again
    /// <summary>What has hit each ship of late: when, whose shells they were (-1: nobody saw it) and from which gun. A shield that is down stays down for as long as CIWS dots keep meeting the ship, although they do nothing else to a big one (65-first-fight-without-fighters, C4).</summary>
    readonly Dictionary<int, List<(int Tick, int By, Rules.GunKind Gun)>> _hits = new();
    /// <summary>For every battery the share of its shells that is left and how near the next shot is. A side's guns fire one after the other, so its bar fills and empties with every turn.</summary>
    (Rules.GunArc, Rules.GunKind, float, float, bool)[] Reloads(Rules.ShipView s) => s.Guns.Select((g, i) =>
    {
        var b = s.Class.Batteries[i]; float turn = b.ReloadTicks / (float)Math.Max(1, b.Turns.Length), wait = g.NextTurn < 0 ? 0 : (g.NextTurn - _view.Tick) / turn; return (g.Arc, g.Gun, b.Shells == 0 ? 0 : g.ShellsLeft / (float)b.Shells, MathF.Round(Math.Clamp(1 - wait, 0, 1) * 22) / 22, g.Target >= 0);
    }).ToArray();

    readonly Dictionary<int, float> _waits = new(); const float WaitsLong = 5; // seconds a ship has to stand before the list says so: they step round one another all the time
    /// <summary>What a ship is doing, in one line.</summary>
    string Doing(Rules.ShipView s)
    {
        if (HelpsIn(s) is { } help) return help; if (s.Id == _view.TaskHeld.Ship && !Retreats(s.Id) /* he has sent it off himself: "Leaves the wreck in 10 s" hid "hardly lives that long" (The Roll Call, 1:40) */ && LeavesPlace(s.Id) is var off && off <= Leaves0) return $"Leaves {Place2} in {Mathf.CeilToInt(off)} s"; if ((s.State & 4) != 0) return "Engines shot out"; if (s.HeldBy is int holder) return $"Held by the {_log.Ships[holder].Class}: break its shield"; if (!Retreats(s.Id) && WardRow(s) is { } fired) return fired; var o = OrderOf(s.Id); var plan = PlanOf(s.Id); if (plan == null && !_newest.ContainsKey(s.Id) && !Swings(s) && ShutIn(s.Id)) return $"Its {(Wing(s.Id).Count() == 1 ? "squadron" : "squadrons")} cannot get out. Turn it"; /* one that turns or goes somewhere already has its answer */ if ((s.WaitsFor ?? s.MakesWayFor) is int by && !_newest.ContainsKey(s.Id)) { if (_waits.TryAdd(s.Id, _clock) || _clock - _waits[s.Id] < WaitsLong) { } else return s.WaitsFor == null ? "Making way for the " + _log.Ships[by].Class : by < 0 ? "Held up by a rock" : o is { Turn: > 0, Leader: >= 0 } mine && _view.Ship(by)?.Order?.Leader == mine.Leader ? $"Lets the {_log.Ships[by].Class} go first" : "Held up by the " + _log.Ships[by].Class; } else _waits.Remove(s.Id); if (o?.Kind == Rules.SpaceOrderKind.Retreat) return (Goes(s.Id) is not { } going || float.IsNaN(going.Seconds) ? "Leaving" /* its way is laid out anew */ : going.Counts ? going.Words : $"Leaving, {Mathf.CeilToInt(going.Seconds)} s") + (HardlyHome(s.Id) ? ": hardly lives that long" : ""); string left = plan == null || plan.There - _view.Tick < 10 ? "" /* in its last second it is as good as there */ : $", {Arrives(plan)}"; if (s.WayAhead.Length > 0) left = "";
        if (s.FriendInTheWay is >= 0 and var friend) return $"Friend in the way: the {_log.Units[friend].Class}"; // rule: m7-space-battle §11.9: at least half of its turrets have waited for him for two seconds
        if (o is { Kind: Rules.SpaceOrderKind.Move, Contact: > 0 }) return o.HuntsOn && Hunts(s.Id) is >= 0 and int after ? HuntWords(s, after) : "Going to look what it is" + left;
        if (plan == null && Swings(s)) return $"Turning, {SwingTicks(s, o.Facing.Value) / 10} s"; // told with T to look somewhere: that needs no way, and it is no "Holding its place"
        return o?.Kind switch
        {
            Rules.SpaceOrderKind.Attack when _view.Helpless == Side => "Cannot hurt the " + _log.Ships[o.Target].Class,
            Rules.SpaceOrderKind.Move or Rules.SpaceOrderKind.Back when plan == null && !_newest.ContainsKey(s.Id) && !_awaits.Contains(s.Id) && !o.Points.IsEmpty && Rules.SpaceMath.Length(o.Points[^1].X - s.Motion.Xmm, o.Points[^1].Y - s.Motion.Ymm) < (s.Motion.Speed == 0 ? 600_000 : 200_000) => Stays(s), // it is there and minds the enemy; the order only ends with the next one
            Rules.SpaceOrderKind.Move or Rules.SpaceOrderKind.Back when Short1(s, plan) => "Stopped short of its place", // QA-224: it would say "Moving" for as long as it lies there
            Rules.SpaceOrderKind.Move when Swing1(o, plan) is { } swing => $"Turning, {swing / 10} s", Rules.SpaceOrderKind.Move when plan != null && Place(plan.Rest).DistanceTo(Place(s.Motion)) < 30 => "Turning" + left, Rules.SpaceOrderKind.Move => "Moving" + left, Rules.SpaceOrderKind.Back => "Backing up" + left, Rules.SpaceOrderKind.Attack when Hunts(s.Id) is >= 0 and int lost => HuntWords(s, lost), Rules.SpaceOrderKind.Attack when s.Waits && !_newest.ContainsKey(s.Id) => "Waiting: its shield is up", Rules.SpaceOrderKind.Attack when o.Manner == Rules.AttackManner.Hold => Beams(s, o.Target), Rules.SpaceOrderKind.Attack when _view.Ship(o.Target) is { } runs && InReach(s, runs) is { } sooner and not 0 => float.IsNaN(sooner) ? "Cannot catch the " + runs.Class.Name : $"In reach of the {runs.Class.Name} in {Mathf.CeilToInt(sooner)} s", Rules.SpaceOrderKind.Attack when s.GoesRound && !_newest.ContainsKey(s.Id) => "Going round behind the " + _log.Ships[o.Target].Class, Rules.SpaceOrderKind.Attack when !_newest.ContainsKey(s.Id) && _view.Ship(o.Target) is { } hides && NoShot(s, hides, plan) is { } clears => float.IsNaN(clears) ? $"No clear shot at the {hides.Class.Name}" : $"Clear shot at the {hides.Class.Name} in {Mathf.CeilToInt(clears)} s" /* "No clear shot for 73 s" read as if it had waited that long */, Rules.SpaceOrderKind.Attack => "Attacking the " + _log.Ships[o.Target].Class + (_view.Ship(o.Target) is { } foe && foe.Hull < foe.Class.HullMilli ? $", {Math.Max(1, foe.Hull * 100 / foe.Class.HullMilli)}% left" : ""), Rules.SpaceOrderKind.Escort => StopsPairs(s, o.Target) ? $"Escorts the {_log.Ships[o.Target].Class} against torpedoes" /* one name for all three while their bombers are about: nobody guessed that who "guards its engines" shoots them down too (the critic of 27 December) */ : o.Until >= 0 ? $"With the {_log.Ships[o.Target].Class}: enemy shield is up" /* "Covering the Grudge" stood beside "Nobody covers your Mule": two meanings of one word on one screen (order 223) */ : s.GuardsStern ? $"Guards the {_log.Ships[o.Target].Class}'s engines" /* "escorting" promised a bodyguard, and what it does is keep small ships off the stern (the Admiral, 27 December) */ : "Escorting the " + _log.Ships[o.Target].Class,
            _ => s.Motion.Speed == 0 ? Stays(s) : "Stopping",
        };
    }
    /// <summary>It turns on the spot to where it was told to look.</summary>
    bool Swings(Rules.ShipView s) => s.Motion.W != 0 && OrderOf(s.Id) is { Facing: not null };
    /// <summary>The tenths it needs from the way it looks now to look there, at the pace the button's words name: "21 s for a quarter".</summary>
    static int SwingTicks(Rules.ShipView s, int facing) => (int)(Math.Abs(Rules.SpaceMath.Delta(s.Motion.H, facing)) * (long)s.Class.QuarterTicks / Rules.SpaceMath.QuarterTurn);
    /// <summary>The same for an order that only turns it on the spot, null for any other: its way ends where it began, and would be told as "0 s" while a big ship swings for a minute.</summary>
    int? Swing1(Rules.SpaceOrder o, Rules.Plan plan) => plan != null && o.Facing is { } facing && _view.Ship(o.Ship) is { } s && s.Motion.Speed == 0 && Place(plan.Rest).DistanceTo(Place(s.Motion)) < 30 ? SwingTicks(s, facing) : null;
    readonly Dictionary<int, float> _short = new();
    /// <summary>It has a place to go to, lies still, and has had no way there for five seconds: something is in its way.</summary>
    bool Short1(Rules.ShipView s, Rules.Plan plan)
    {
        if (plan != null || s.Motion.Speed > 0 || s.Turning || _newest.ContainsKey(s.Id) || _awaits.Contains(s.Id)) { _short.Remove(s.Id); return false; } return !_short.TryAdd(s.Id, _clock) && _clock - _short[s.Id] >= WaitsLong;
    }
    /// <summary>A ship that stands: one told to be quiet does not shoot back, and says so (QA-198).</summary>
    string Stays(Rules.ShipView s) => BehaviourOf(s) == Rules.SpaceBehaviour.Passive ? "Quiet, holds its fire" : "Holding its place";
    /// <summary>Somebody has shot at a quiet ship within the last seconds, and it lets that happen, because it was told to be quiet once more under fire (any other one shoots back by itself): not the one it attacks itself.</summary>
    bool Suffers(Rules.ShipView s) => s.StaysQuiet && BehaviourOf(s) == Rules.SpaceBehaviour.Passive && OrderOf(s.Id) is var o && _hits.GetValueOrDefault(s.Id)?.Any(h => _view.Tick - h.Tick < 50 && !(o is { Kind: Rules.SpaceOrderKind.Attack } && o.Target == h.By)) == true;

    // ---------------------------------------------------------------- words over the field

    void Write(Overlay on)
    {
        if (!_ready) return; if (!Over && _page == null) { DrawBombs(on); DrawCrafts(on); DrawFar(on); DrawHurt(on); DrawFighterWords(on); }
        foreach (var (at, text, ink, middle) in _texts) { Words(at, text, ink, middle); if (Duty?.Place != null && (text == _aboutPlace || text == _aboutShip) || _lost.Any(l => l.Text == text && l.Ships.Any(IsAbout))) { var box = Covers(at, text, middle); Stamp(on, About, new Vector2(box.Position.X - 15, at.Y - 8).Round(), ink); } } foreach (var at in _turning) on.DrawArc(at, 8, _real * 7, _real * 7 + 4.4f, 20, Colors.White, 1, true); _turning.Clear();
        if (_left && _drawn && _grip == Grip.Box && !Over) { var r = new Rect2(_pressed, _mouse - _pressed).Abs(); on.DrawRect(r, new Color(Ui.You, 0.10f)); on.DrawRect(r, new Color(Ui.You, 0.9f), false, 1); }
        DrawStars(on); LastName(on);
        DrawEdge(on);
        void Words(Vector2 at, string text, Color ink, bool middle)
        {
            var f = Ui.WinFace; int size = Mathf.RoundToInt(Letters * Tall); float wide = SpacePane.Wide(text, size); if (middle) at.X -= wide / 2; at = at.Round(); on.DrawRect(new Rect2(at.X - 5, at.Y - 14, wide + 10, 19), new Color(Look.Bg, 0.74f * ink.A)); /* every word on the picture lies on a dark plate */ on.DrawStringOutline(f, at, text, HorizontalAlignment.Left, -1, size, Mathf.RoundToInt(8 * Tall), new Color(0, 0.01f, 0.02f, 0.9f * ink.A)); on.DrawString(f, at, text, HorizontalAlignment.Left, -1, size, ink);
        }
    }
}
