using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The page before the new battle: which fight, which place, which ships on both sides, who leads whom and how good the enemy is, all at once and without scrolling. Here is what it knows and what a click changes; SpaceBefore.Paint.cs draws it.
/// The charts are worked out beside the picture. rule: 78-before-and-after-the-battle B
/// </summary>
public partial class SpaceBefore : Control
{
    public event Action<SpaceChoice> Fight; public event Action Back, Old;

    Rules.SpaceData _data; SpacePage _page; string _design; readonly Dictionary<string, Rules.SpaceGround> _grounds = new(StringComparer.Ordinal); (string Id, string Title)[] _places; ImmutableArray<Rules.SpaceFight> _fights;
    /// <summary>What is shown, and the player's own battle, which waits while he looks at another fight.</summary>
    SpaceChoice _now, _own; bool _surprise; string[] _last; ulong _fair = 1; readonly Random _dice = new();
    public SpaceChoice Now => _now; public IReadOnlyList<string> Places => _places.Select(p => p.Id).ToArray(); public string[] Last => _last; public Rules.SpaceData Data => _data;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Stop; FocusMode = FocusModeEnum.All; TextureFilter = TextureFilterEnum.Nearest;
        string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"); _design = System.IO.Path.Combine(data, "design"); _data = Rules.SpaceData.Load(data); _page = SpacePage.Load(_design); _fights = Rules.SpaceFight.All(_design); _leaders = Rules.SpaceLeaders.Load(data);
        foreach (var g in Rules.SpaceGround.All(_design)) if (SpaceMap.All.Any(m => m.Id == g.Id)) _grounds[g.Id] = g;
        _places = Order.Where(_grounds.ContainsKey).Concat(_grounds.Keys.Except(Order).Order(StringComparer.Ordinal)).Select(id => (id, SpaceMap.Of(id).Title)).ToArray();
        (_now, _own, _last) = SpaceChoice.Read(_data, _grounds.Keys.ToHashSet(), _fights.Select(f => f.Id).ToHashSet()); if (_now == null) { _now = _own; _now = Of(_fights[0]); } /* the first time: the small fight one learns with */ else if (_now.Fight != SpaceChoice.Own) _now = Of(_fights.First(f => f.Id == _now.Fight)) with { Grade = _now.Grade, Over = _now.Over, Admirals = _now.Known(_leaders) }; _own = _own with { Kept = 0, Admirals = _own.Known(_leaders) }; bool kept = _now.Kept != 0; Kept1(); if (!kept && _now.Fight == SpaceChoice.Own) _own = _now = _now with { Admirals = _now.Known(_leaders) }; /* one and the same again: else a look at another fight and back would lose it */ _turned = CameFrom(_own);
        Systems(); AddChild(_planets); Backdrop(); AddChild(_ball); Resized += () => { Charts(); QueueRedraw(); }; Charts(); GrabFocus();
    }
    /// <summary>The order in which the places are offered: from the simplest to the strangest (73-twelve-maps).</summary>
    static readonly string[] Order = ["shallows", "rings", "dustring", "ice", "icering", "belt", "moon", "plume", "veil", "storm", "night", "graveyard", "yard", "harvested", "charter"];

    // ---------------------------------------------------------------- what a click changes

    /// <summary>Everything the player changes himself makes the battle his own.</summary>
    void Change(SpaceChoice to) { if (_now.Kept != 0 && to == _now) return; _alone |= !Later(0).IsEmpty || !Later(1).IsEmpty; _now = _own = to with { Fight = SpaceChoice.Own, Kept = 0, Start = null, Admirals = to.Pair(_leaders) }; Keep(); }
    /// <summary>He has changed a fight in which some come later: in a battle of his own nobody does, and the page says so until he shows another one.</summary>
    internal bool Alone => _alone && _now is { Fight: SpaceChoice.Own, Kept: 0 }; bool _alone; public const string AloneSays = "In your own battle nobody comes later.";
    void Show(SpaceChoice to) { _now = to; _surprise = _alone = false; _list = -1; Keep(); }
    void Keep() { SpaceChoice.Write(_now, _own, _last); Charts(); QueueRedraw(); }

    /// <summary>A fight of the file, as it stands there. One without fleets of its own is a scene of the rules' tests: its ships are asked, and its rocks are those of the first place.</summary>
    SpaceChoice Of(Rules.SpaceFight f)
    {
        var fleets = f.On(_now.Grade).Fleets; string place = f.Ground; if (fleets.IsEmpty) { var scene = Rules.SpaceScene.Load(_design, f.Ground); fleets = [scene.Fleet(0, _data), scene.Fleet(1, _data)]; place = SpaceMap.First; }
        return new SpaceChoice { Fight = f.Id, Place = _grounds.ContainsKey(place) ? place : SpaceMap.First, Side = f.Side, Watch = _now.Watch, Comes = f.Attacker < 0 ? SpaceChoice.Role.Both : f.Attacker == f.Side ? SpaceChoice.Role.Attack : SpaceChoice.Role.Defend, Given = (place, f.Side), Grade = _now.Grade, Fleets = fleets };
    }

    /// <summary>The classes on this page that are too long to get about in this place.</summary>
    public string[] Stuck => _now.Fleets.SelectMany(f => f.Ships).Select(s => s.Class).Distinct().Where(c => _page.Narrow(_now.Place, c)).ToArray();

    /// <summary>One of the first scenes: its enemy follows the plan it was made for, whatever the player asks for.</summary>
    bool Raid => _now.Fight != SpaceChoice.Own && _fights.Any(f => f.Id == _now.Fight && f.Fleets.IsEmpty);

    void Place(int step) { int i = Array.FindIndex(_places, p => p.Id == _now.Place); Go(_places[(i + step + _places.Length) % _places.Length].Id); }
    void Go(string place) { if (place != _now.Place) Change(_now with { Place = place, Over = Any(place), Given = _now.Given is var (_, side) ? ("", side) : null }); }

    /// <summary>The systems one can fight at in each place (data/design/system-battle-place.csv), by name.</summary>
    readonly Dictionary<string, string[]> _systems = new(StringComparer.Ordinal); readonly PlanetLiveSet _planets = new(); ImmutableSortedDictionary<string, Rules.SystemPlace> _views;
    /// <summary>How the place is turned at the system that is shown, for the side the player comes from.</summary>
    public int Lies => _now.Lies(_views);
    void Systems()
    {
        var known = PlanetLook.Names(); var of = _views = Rules.SystemPlaces.Load(_design);
        foreach (var (id, _) in _places) { _systems[id] = SpaceMap.Of(id).KeepsWorld ? [] : known.Where(s => of.TryGetValue(s, out var at) && at.Place == id).ToArray(); _worlds[id] = Many(_systems[id], known); }
    }
    /// <summary>The kinds of world a place stands for ("lava worlds"), by place: the place goes by the kind of the planet (82-a-map-for-every-planet), and nothing on the page said so.</summary>
    readonly Dictionary<string, string> _worlds = new(StringComparer.Ordinal); const int Counts = 20, Shares = 15; // a kind is named when so many of 100 of the place's systems are of it and so many of 100 of that kind's worlds have the place; what is here for its own story (a graveyard, a harvested world) says nothing
    static readonly Dictionary<string, (string One, string Many)> Kinds = new(StringComparer.Ordinal) { ["gas"] = ("a gas giant", "gas giants"), ["terran"] = ("a green world", "green worlds"), ["desert"] = ("a desert world", "desert worlds"), ["rock"] = ("a rocky world", "rocky worlds"), ["ice"] = ("an ice world", "ice worlds"), ["ocean"] = ("an ocean world", "ocean worlds"), ["swamp"] = ("a swamp world", "swamp worlds"), ["locked"] = ("a half-dark world", "half-dark worlds"), ["lava"] = ("a lava world", "lava worlds"), ["city"] = ("a city world", "city worlds"), ["ring"] = ("a built world", "built worlds"), ["shell"] = ("a built world", "built worlds") };
    /// <summary>"a lava world", "a gas giant with a ring".</summary>
    static string One(string system) => PlanetLook.Of(system) is { } p && Kinds.TryGetValue(p.Kind, out var k) ? k.One + (p.R.On ? " with a ring" : "") : "";
    static string Many(string[] systems, IReadOnlyList<string> known)
    {
        static PlanetLook[] Worlds(IEnumerable<string> of) => of.Select(PlanetLook.Of).Where(p => p != null && Kinds.ContainsKey(p.Kind)).ToArray(); var all = Worlds(systems); var everywhere = Worlds(known).ToLookup(p => Kinds[p.Kind].Many);
        var most = all.GroupBy(p => Kinds[p.Kind].Many).Where(g => g.Count() * 100 >= Counts * all.Length && g.Count() * 100 >= Shares * everywhere[g.Key].Count()).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).ToArray();
        const string Of = " worlds"; for (int i = 0; i + 1 < most.Length; i++) if (most[i].EndsWith(Of) && most[^1].EndsWith(Of)) most[i] = most[i][..^Of.Length]; // "green and ocean worlds"
        return most.Length == 0 ? "" : (most.Length == 1 ? most[0] : string.Join(", ", most[..^1]) + " and " + most[^1]) + (all.All(p => p.R.On) ? " with a ring" : "");
    }
    public string[] Homes => _systems[_now.Place];
    /// <summary>Any of the systems that have this place.</summary>
    string Any(string place) => _systems[place] is { Length: > 0 } all ? all[_dice.Next(all.Length)] : "";
    /// <summary>The next system of this place by name; before the first one stands the place's own world. A fight of the list stays that fight, for it, and for what he makes of it at its place, this is only the picture; the player's own battle finds the place as it is turned at that system.</summary>
    void Next(int step) { var all = Homes; int n = all.Length + 1, i = Array.IndexOf(all, _now.Over) + 1; Home((i + step + n) % n is > 0 and var k ? all[k - 1] : ""); }
    void Home(string system) { if (_now.Kept != 0) { Change(_now with { Over = system }); return; } _now = _now with { Over = system }; if (_now.Fight == SpaceChoice.Own) _own = _now; Keep(); }
    (SpaceChoice Was, SpaceChoice Now) _turned; /// <summary>He took the other side of a fight that has more to it than the ships that start: a task, some who come later, one who comes on Hard only, an enemy with his lamps on. All that is the first side's, so this is a battle without it, and the page says so. A click back brings the fight itself back, whichever it was.</summary>
    internal bool Plain => Turned && !_now.Watch && _fights.First(f => f.Id == _turned.Was.Fight) is var f && (f.Task != "" || f.LampsOn || f.Later.Any(l => !l.IsEmpty) || _now.Grade == Rules.AdmiralGrade.Hard && !f.HardAlso.IsEmpty); bool Turned => _turned.Now is { } to && to with { Watch = _now.Watch, Grade = _now.Grade, Over = _now.Over, Said = _now.Said, Admirals = _now.Admirals /* a fight stays that fight with another Admiral */ } == _now; public const string PlainSays = "From this side it is a plain battle.";
    /// <summary>A fight of the file with the ships of its grade: whoever comes on Hard only stands there as soon as Hard is chosen, and is gone again with it. A battle of his own keeps the ships that stand there. rule: m7-space-battle §31.1</summary>
    /// <param name="like">With the ships of this grade instead: who takes the other side of a fight does not get the ship that was to make it harder for him.</param>
    SpaceChoice Graded(SpaceChoice c, Rules.AdmiralGrade? like = null) => Listed(c with { Grade = like ?? c.Grade }) is { Fleets.IsEmpty: false } f ? c with { Fleets = f.Fleets } : c;
    /// <summary>The fight of the file that this is, as its grade brings it; null for a battle of his own.</summary>
    Rules.SpaceFight Listed(SpaceChoice c) => _fights.FirstOrDefault(f => f.Id == c.Fight)?.On(c.Grade);
    /// <summary>Those of this side that are not there at the start: they wait in the Deep and come for the ones that are lost. rule: m7-space-battle §32</summary>
    internal ImmutableArray<Rules.FleetShip> Later(int side) => Listed(_now)?.Later[side] ?? [];
    /// <summary>The page is opened anew, after a battle or another day, on the other side of a fight: which fight that was, by its place, its fleets and who attacks, so that a click back still brings it back with its task. A row he has set himself makes it his own battle, here as on the same page.</summary>
    (SpaceChoice Was, SpaceChoice Now) CameFrom(SpaceChoice own)
    {
        if (own is not { Fight: SpaceChoice.Own, Kept: 0, Given: { } given } || own.Side == given.Side) return default;
        foreach (var f in _fights.Where(f => f.Side == given.Side))
        {
            var was = Of(f) with { Over = own.Over }; var other = Graded(was, Rules.AdmiralGrade.Normal).From(own.Side); if (was.Given != given || other.Place != own.Place || other.Comes != own.Comes || Enumerable.Range(0, 2).Any(s => other.Fleets[s].Line != own.Fleets[s].Line)) continue;
            return (was, own);
        }
        return default;
    }
    void Lead(int side) { if (_now.Kept != 0) { Change(side > 1 ? _now with { Watch = true } : _now.From(side)); return; } if (side > 1) { _now = _now with { Watch = true }; Keep(); } else if (side != _now.Side) { var was = _now; if (_turned.Was is { } first && Turned && side == first.Side) { Show(Graded(first with { Watch = false, Grade = _now.Grade, Over = _now.Over, Admirals = _now.Admirals == _leaders.Pair(first.Fight) ? null : _now.Admirals })); return; } Change(Graded(_now, Rules.AdmiralGrade.Normal).From(side)); _turned = was.Fight != SpaceChoice.Own ? (was, _now) : default; } else if (_now.Watch) { _now = _now with { Watch = false }; Keep(); } }
    void Comes(SpaceChoice.Role role) { if (role != _now.Comes) Change(_now with { Comes = role, Said = true }); }
    void Grade(Rules.AdmiralGrade grade) { if (_now.Kept != 0) { Change(_now with { Grade = grade }); return; } _now = Graded(_now with { Grade = grade }); _own = _own with { Grade = grade }; Keep(); }

    void Fleet(int side, IEnumerable<Rules.FleetShip> ships) => Change(_now with { Fleets = _now.Fleets.SetItem(side, new Rules.SpaceFleet(ships.ToImmutableArray())) });
    void Add(int side, string name) { var ships = _now.Fleets[side].Ships; if (ships.Length >= Rules.SpaceFleet.MostShips) { _full = (side, Time.GetTicksMsec()); QueueRedraw(); return; } Fleet(side, ships.Append(SpaceChoice.Ship(name, _data)).OrderBy(s => _data[s.Class].Small).ThenByDescending(s => _data[s.Class].Worth).ThenBy(s => s.Class, StringComparer.Ordinal)); }
    void Drop(int side, int which) => Fleet(side, _now.Fleets[side].Ships.RemoveAt(which));
    /// <summary>The next kind of squadron in this place of the hangar.</summary>
    void Turn(int side, int which, int squadron)
    {
        var ship = _now.Fleets[side].Ships[which]; var kinds = SpaceChoice.Craft[side]; string next = kinds[(Array.IndexOf(kinds, ship.Squadrons[squadron]) + 1) % kinds.Length]; Fleet(side, _now.Fleets[side].Ships.SetItem(which, ship with { Squadrons = ship.Squadrons.SetItem(squadron, next) }));
    }
    void Fair() { if (_now.Mine.Ships.Length == 0) return; _fair = (ulong)_dice.NextInt64(1, 1L << 40); var fleet = SpaceChoice.Fair(_now.Mine, 1 - _now.Side, _fair, _data, Math.Min(3, _now.Mine.Ships.Length)); Fleet(1 - _now.Side, fleet.Ships); }

    /// <summary>A place none of the last six battles was fought at, three to eight ships, a fair enemy. It is only shown.</summary>
    void Surprise()
    {
        var free = _places.Select(p => p.Id).Where(p => p != _now.Place && !_last.Contains(p)).ToArray(); if (free.Length == 0) free = _places.Select(p => p.Id).Where(p => p != _now.Place).DefaultIfEmpty(_now.Place).ToArray();
        var mine = SpaceChoice.Drawn(_now.Side, _dice, _data); var theirs = SpaceChoice.Fair(mine, 1 - _now.Side, (ulong)_dice.NextInt64(1, 1L << 40), _data, 3); var fleets = _now.Side == 0 ? ImmutableArray.Create(mine, theirs) : [theirs, mine]; string where = free[_dice.Next(free.Length)]; Change(_now with { Place = where, Over = Any(where), Comes = (SpaceChoice.Role)_dice.Next(2), Given = null, Said = false, Fleets = fleets, Admirals = ByChance() }); _surprise = true; _alone = false; QueueRedraw();
    }

    void Start()
    {
        if (!_now.Ready) return; if (Goes == _early) SpaceCommand.AlsoFor(_now); _last = _last.Where(p => p != _now.Place).Prepend(_now.Place).Take(SpaceChoice.Remembered).ToArray(); SpaceChoice.Write(_now, _own, _last); if (_charts.TryGetValue((_now.Place, true, Vast, Lies), out var chart)) SpaceLoading.Painted = (_page.Of(_now.Place).Over(_now.Over), Lies, ChartSize, InItsColours(chart)); Fight?.Invoke(_now);
    }

    // ---------------------------------------------------------------- the charts

    readonly Dictionary<(string Id, bool Big, bool Wide, int Turn), ImageTexture> _charts = new(); int _chartsFor; readonly System.Collections.Concurrent.ConcurrentQueue<(int For, string Id, bool Big, bool Wide, int Turn, Sheet Sheet)> _drawn = new(); bool _drawing;
    /// <summary>Pixels of the screen for a point of the page.</summary>
    float Per => Math.Max(0.5f, GetViewport().GetScreenTransform().Scale.X);
    int Dots => Math.Max(1, Mathf.RoundToInt(2 * Per));
    /// <summary>One point of a chart is so many whole pixels of the screen, so that all its dots are alike; and so many points of a chart make a point of the page.</summary>
    int Unit => Math.Max(1, Mathf.RoundToInt(Per)); float Fine => Per / Unit;
    /// <summary>The place as the battle will find it; the first scenes have ships at places of their own.</summary>
    Rules.SpaceGround Here { get { var ground = _grounds[_now.Place].Turned(Lies, false); return Raid ? ground : _now.On(ground, _data); } }
    /// <summary>An Edict is in one of the fleets: the battle has the wide field, and so has the big chart. rule: m7-space-battle §20.2</summary>
    bool Vast => _grounds.ContainsKey(_now.Place) && Here.IsWide;
    /// <summary>Whatever chart is missing for this size of the window: the big one of the place first, then the small ones, then the other big ones.</summary>
    void Charts()
    {
        int want = Mathf.RoundToInt(ChartSize * Per); if (want != _chartsFor) { _chartsFor = want; _charts.Clear(); _dyed.Clear(); } if (_drawing || _grounds.Count == 0) return;
        bool vast = Vast; var todo = new[] { (Id: _now.Place, Big: true, Wide: vast, Turn: Lies) }.Concat(_places.Select(p => (p.Id, Big: false, Wide: false, Turn: 0))).Concat(Near().Select(p => (Id: p, Big: true, Wide: vast, Turn: 0))).Where(q => !_charts.ContainsKey(q)).Distinct().ToArray(); if (todo.Length == 0) { foreach (string cls in _now.Fleets.SelectMany(f => f.Ships.Select(s => s.Class)).Concat(_data.Classes.Where(c => c.Size != Praedra.Core.Battle.SizeClass.Fighter).Select(c => c.Name))) Sketch(cls); return; }
        _drawing = true; float fine = Fine, radius = ChartSize / 2 * fine; int side = Mathf.CeilToInt(ChartSize * Spread * fine), small = Mathf.CeilToInt(Tiny * fine), dot = Math.Max(1, Mathf.RoundToInt(2 * fine)); var corner = ChartMid - Vector2.One * (ChartSize * Spread / 2);
        SpaceChart.Quiet[] quiet = Still().Select(q => new SpaceChart.Quiet(new Rect2((q.At.Position - corner) * fine, q.At.Size * fine), q.Fade * fine)).ToArray();
        Task.Run(() =>
        {
            foreach (var (id, large, open, turn) in todo) _drawn.Enqueue((want, id, large, open, turn, large ? SpaceChart.Paint(_page.Of(id), (open ? _grounds[id].Wide : _grounds[id]).Turned(turn, false), new Vector2I(side, side), Vector2.One * (side / 2f), radius, dot, Spread - 1, quiet: quiet)
                : SpaceChart.Arrows(SpaceChart.Paint(_page.Of(id), _grounds[id], new Vector2I(small, small), Vector2.One * (small / 2f), small / 2f - 1, 1, 0), _grounds[id], small / 2f - 1)));
        }).ContinueWith(t => { if (t.IsFaulted) GD.PushError(t.Exception.ToString()); _drawing = false; });
    }
    /// <summary>The picture of the big chart is so much wider than the field: there the ground dissolves.</summary>
    public const float Spread = 1.5f;
    /// <summary>Where words stand near the big chart: there it stays dark.</summary>
    IEnumerable<(Rect2 At, float Fade)> Still() => [(new Rect2(Mid - 230, -40, 460, 142), 34), (new Rect2(-40, 0, 40 + 372, Size.Y), 70), (new Rect2(Size.X - Edge - RightWide - 8, 0, 500, Size.Y), 70), (new Rect2(Mid - 3 * TinyStep, TinyTop - 26, 6 * TinyStep, 400), 26)];
    /// <summary>For the checks: every small chart hangs, and the big one of this place.</summary>
    public bool Drawn => _charts.ContainsKey((_now.Place, true, Vast, Lies)) && _places.All(p => _charts.ContainsKey((p.Id, false, false, 0)));
    /// <summary>The places the arrows lead to next.</summary>
    IEnumerable<string> Near() { int i = Array.FindIndex(_places, p => p.Id == _now.Place); return new[] { 1, _places.Length - 1 }.Select(k => _places[(i + k) % _places.Length].Id); }

    /// <summary>What says which stones have to stand there, and nothing else; Own: the fight that brings a scene of its own (Five Wasps), whose stones stand elsewhere than those of the place it goes by.</summary>
    (string Place, string Over, int Lies, bool Vast, string Own) Goes => (_now.Place, _now.Over, Lies, Vast, Raid ? _now.Fight : "");
    (string Place, string Over, int Lies, bool Vast, string Own) _early, _goes; SpaceChoice _rests; float _rested; const float Settled = 0.6f;
    /// <summary>He has gone to no other place for a moment and the chart hangs: the place of this battle begins to build itself while he still reads, so that he hardly waits for it once he has pressed "Fight".</summary>
    void Early(float dt)
    {
        if (_rests != _now) { _rests = _now; if (Goes != _goes) { _goes = Goes; _rested = 0; } } if (_early == _goes || (_rested += dt) < Settled || !_now.Ready || !_charts.ContainsKey((_goes.Place, true, _goes.Vast, _goes.Lies))) return;
        _early = _goes; SpaceCommand.Ahead(this, _now, _data);
    }

    float _asked; public override void _Process(double delta)
    {
        while (_drawn.TryDequeue(out var one)) if (one.For == _chartsFor) { _charts[(one.Id, one.Big, one.Wide, one.Turn)] = one.Sheet.Texture(); QueueRedraw(); }
        Early((float)delta); Fades(); if ((_asked += (float)delta) > 0.1f) { _asked = 0; Charts(); } if (_full.At > 0 && Time.GetTicksMsec() - _full.At > 1600) { _full = default; QueueRedraw(); }
    }

    // ---------------------------------------------------------------- mouse and keys

    /// <summary>Something that can be clicked. Name: for the checks and for what lies under the pointer.</summary>
    sealed record Spot(string Name, Rect2 Box, Action Press, Action Twice = null);
    readonly List<Spot> _spots = new(); string _over = ""; Vector2 _hand; Control _help;
    /// <summary>Where the thing with this name stands, for the checks: "place moon", "lead 1", "add 0 Writ", "start".</summary>
    public Rect2? Where(string name) => _spots.LastOrDefault(s => s.Name == name)?.Box; public IEnumerable<string> Names => _spots.Select(s => s.Name);
    Spot At(Vector2 p) => _spots.LastOrDefault(s => s.Box.HasPoint(p));
    bool Over(string name) => _over == name;

    public override void _GuiInput(InputEvent e)
    {
        if (Scrolls(e)) { AcceptEvent(); return; }
        if (e is InputEventMouseMotion m) { _hand = m.Position; string over = At(m.Position)?.Name ?? ""; if (over != _over) { _over = over; MouseDefaultCursorShape = At(m.Position)?.Press == null ? CursorShape.Arrow : CursorShape.PointingHand; QueueRedraw(); } }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } b && At(b.Position) is { } s) { AcceptEvent(); if (b.DoubleClick && s.Twice != null) s.Twice(); else s.Press?.Invoke(); }
    }
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } k) return; bool used = true;
        if (_help != null) { if (k.Keycode is Key.Escape or Key.Enter && !k.Echo) Help(); else return; }
        else switch (k.Keycode)
        {
            case Key.Left: Place(-1); break;
            case Key.Right: Place(1); break;
            case Key.Enter or Key.KpEnter when !k.Echo: Start(); break;
            case Key.Escape when !k.Echo: if (_list >= 0) { _list = -1; QueueRedraw(); } else Back?.Invoke(); break;
            default: used = false; break;
        }
        if (used) GetViewport()?.SetInputAsHandled();
    }
    void Help() { if (_help != null) { _help.QueueFree(); _help = null; GrabFocus(); return; } AddChild(_help = SpaceHelp.Middle(SpaceHelp.Controls(SpaceHelp.Square("Close", Help)), () => Math.Max(0.5f, Size.Y / 810))); }
}
