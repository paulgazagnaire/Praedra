using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The camera during the fight (68-camera-and-last-points, part A). From the stop at the first contact on the game keeps it as near to the fight as all of it allows, until the player's hand takes it; and the kill that decides the battle is seen, whoever has the camera.
public partial class SpaceCommand
{
    // ---------------------------------------------------------------- whose camera it is

    bool _ours; // the game has the camera
    float _touchedAt = -99, _movedAt = -99, _gaveAt = -99; // when a hand was last on the camera, the pointer last moved, the last order was given
    float _slides, _slidesAt = -99, _backUntil = -99; const float OneGesture = 0.5f; // how far the fingers have slid or pinched in this gesture, and when last; until when the picture of before is on its way back; seconds without fingers after which a new gesture begins
    /// <summary>For the checks: the game keeps the fight in the picture, and the wreck it shows (-1: none).</summary>
    public bool Keeps => _ours; public int Wreck => _wreck; /* for the checks: what the pointer lies on */ public string PointerOn => $"pane {Array.FindIndex(_panes, p => p.On && p.Box.HasPoint(Pointer))}, mark {_edgeOver}, grip {Hold(Pointer).Grip}, marks {string.Join(" ", _edge.Select(e => $"{e.Ship}:{e.Box}"))}, ship {_under}, wreck {_wreck}, menu {MenuUp}, over {Over}, a line of news gone from there {string.Join(" ", _wentAway.Where(g => g.Box.HasPoint(Pointer)).Select(g => $"{_real - g.At:0.00}"))} s ago";

    /// <summary>Fingers, wheel or keys want to move the picture; share: by how much of its width. Whether they may. A tap with two fingers often slides a little: while the game has the camera that is no hand on it, and the picture stays. A hand on the picture of a wreck brings back the one from before.</summary>
    bool Touches(float share = 1)
    {
        if (_real < _backUntil) return false; if (_real - _slidesAt > OneGesture) _slides = 0; _slidesAt = _real; _slides += share; if (_slides * 100 < _screen.TouchPercent) return !_ours && _wreck < 0;
        _touchedAt = _real; if (_wreck >= 0) { Restores(false); return false; } _ours = false; return true;
    }
    /// <summary>The player sends the camera somewhere: from the picture of a wreck too it goes straight there, as wide as it was before.</summary>
    void Sends() { _touchedAt = _real; _ours = _withShip = false; if (_wreck < 0) return; _wreck = -1; _eye.Go(across: _before.Across); }

    // ---------------------------------------------------------------- as near to the fight as all of it allows

    (Vector3 Look, float Across)? _goal; float _soughtAt = -99, _width; int[] _fighters = []; bool _fits, _asTheyAre;
    const float StaysWide = 15; /* seconds of the battle after a stop for an enemy in sight: the next one often comes ten seconds later. In The Canyon it came 18 % nearer, pushed the Dodger that had just been named under the clock, and went 36 % out again, all in nine seconds (the critic of 29 December) */ const float Step = 1.06f, Nearer = 0.75f, Worth = 1.2f, StaysNear = 1.15f; // one width after the other; share of the last width at which the search begins; so much nearer it must come before a picture that still holds all is given up; an enemy counts as near until it is so much farther away

    /// <summary>In every picture of the running battle. A search tries one width a picture, so it costs nothing that could be seen; on a computer that draws slowly it tries as many as a quick one would have in the same time, else the view follows late just where the fight is heaviest. The camera rests while a button is held and while the pointer moves: nothing slides away under a hand that is about to give an order.</summary>
    void KeepClose(float dt)
    {
        if (Chased) { GoAlong(dt); return; } if (!_ours || _wreck >= 0 || Over || Opening || _host.Paused || dt <= 0) return; for (int n = ByHand > 0 ? 1 : Math.Clamp((int)(GetProcessDeltaTime() * Smooth), 1, MostTries); n > 0; n--) { Seek(); if (_width <= 0) break; } if (_left || _right) { _eye.Halt(); return; } _eye.Drift(UnderHisHand ? null : _goal, TwoThirds * 1000 / _screen.CameraDriftMs, _screen.CameraFastestPercent / 100f, dt);
    }
    /// <summary>His hand is on something: a button is down, the pointer moved a moment ago, or it rests on a ship, on the end of a way that he may want to take hold of, or on the place a way would lead to (order 233: "never while he holds a ship or a way under the pointer"). A pointer that has lain there for some seconds is a hand that has let go: else a mouse left on a ship would stop the view for the whole battle.</summary>
    public bool UnderHisHand => _left || _right || _real - _movedAt is var still && (still < _screen.CameraRestsMs / 1000f || still < _screen.CameraHoldsMs / 1000f && (_under >= 0 || !_overPanel && (_want.Length > 0 || _chosen.Count > 0 && Kept(_mouse))));
    const float Smooth = 60; const int MostTries = 15; // pictures a second of a quick computer; the most tries in one picture
    const float TwoThirds = 2.29f; // a move that is soft at both ends has come two thirds of the way when time times quickness is this

    void Seek()
    {
        if (_width <= 0)
        {
            if (_clock - _soughtAt < _screen.CameraLooksMs / 1000f) return; _soughtAt = _clock; _fighters = Fighters(); if (_fighters.Length == 0) return; _fits = _asTheyAre = false; (_least, _spares) = (null, 0); bool alone = _fighters.All(i => Yours(i)); _found = null; _width = _coming >= 0 ? _reaches : Math.Clamp(alone || _clock - _sightStop < StaysWide ? _eye.Across : (_goal?.Across ?? 0) * Nearer, _screen.CameraNearest, _reaches); // nobody near, or it has just stopped for somebody in sight: no nearer than it is
        }
        _fighters = _fighters.Where(i => _view.Ship(i) != null).ToArray(); if (_fighters.Length == 0) { _width = 0; return; } var now1 = Held(_fighters); (Vector3 At, float Reach)[] all = _asTheyAre ? now1 : [.. now1, .. now1.Select((c, k) => (c.At + _s.Ships[_fighters[k]].Flight.Speed(_clock) * Leading, c.Reach))]; /* where they are and where they are going */ var blocks = Blocks(); float room = (_spares > 2 ? 10 : LeastRoom) * Tall; _shoots = Circles([.. _view.Ships.Where(s => Fires(s.Id) && !_fighters.Contains(s.Id)).Select(s => s.Id)]);
        if (!Foes1) // nobody of theirs is in sight: the picture goes with his ships as it is, and keeps the room before them. It stood still until they had come to its upper edge, and the enemy came from beyond it (The Roll Call by hand, 29 December)
        {
            float wide = Math.Min(_eye.Across, _reaches); var mid = now1.Aggregate(Vector3.Zero, (sum, c) => sum + c.At) / now1.Length; if (_goesWith is not { } with || !with.Ships.SequenceEqual(_fighters)) _goesWith = with = (_fighters, _eye.Aims - mid); var goes = _eye.Within(mid + with.From, wide);
            if (Spare(all, blocks, From(wide, _eye.Turn), goes, wide, room) >= room) { _goal = (goes, wide); (_width, _found, NoneFree) = (0, null, false); return; } _goesWith = null;
        }
        else _goesWith = null;
        if (!_fits) { _fits = _fighters.All(Mine) || Best(all, blocks, _reaches, room) != null; if (!_fits && Best(now1, blocks, _reaches, room) != null) _fits = _asTheyAre = true; /* they only just go into one picture: then as they are now, before one of them is left out (Night Shift: a Warrant five kilometres away stayed outside) */ if (!_fits) Fewer(); return; }
        if (Best(all, blocks, _width, room, _shoots) is { } look)
        {
            if (_found is not { } f) _found = (look, _width, _width); else if (Price(look, _width, f.First) < Price(f.Look, f.Across, f.First)) _found = (look, _width, f.First);
            if ((Hides() || Aside(_found.Value.Look, _found.Value.Across) > Middling) && Most() is var most && _width < most) { _width = Math.Min(most, _width * Step); return; } // all of them are in it, but in a corner, or somebody else fires from under a panel: is a somewhat wider picture better?
            Closes();
        }
        else if (_width >= (_found == null ? _reaches : Most()) || _found != null && !Hides() && _width * Step > Most()) Closes(); else _width = Math.Min(_found == null ? _reaches : Most(), _width * Step);
        bool Hides() => Covers(_found.Value.Look, _found.Value.Across) > 0; float Most() => Hides() ? _screen.CameraWidestBig : Math.Min(_reaches, _found.Value.First * Widened); // as wide as it takes when somebody who fires is under a panel: what that costs is weighed against it
        void Closes()
        {
            if (_found is { } now) { int under = Covers(now.Look, now.Across); if (_least is not { } had || under < had.Under) _least = (now.Look, now.Across, under); if (under > 0 && Smaller()) { _found = null; _width = Math.Clamp(now.First, _screen.CameraNearest, _reaches); return; } }
            _width = 0; _found = null; if (_least is not { } f) return; _least = null; NoneFree = f.Under > 0;
            if (_goal is not { } g || g.Across > f.Across * (_shoots.Length > 0 ? Widened : Worth) || _coming >= 0 && g.Across < f.Across * 0.98f || Spare(all, blocks, From(g.Across, _eye.Turn), g.Look, g.Across, room) < room || Aside(g.Look, g.Across) - Aside(f.Look, f.Across) > Cornered || Covers(g.Look, g.Across) > Covers(f.Look, f.Across)) _goal = (f.Look, f.Across);
        }
        float Aside(Vector3 look, float across) => From(across, _eye.Turn).See(look, all.Aggregate(Vector3.Zero, (sum, s) => sum + s.At) / all.Length).DistanceTo(GetViewportRect().Size / 2) / GetViewportRect().Size.X; // how far the middle of the fight is off the middle of the picture, as a share of its width
        int Covers(Vector3 look, float across) => _shoots.Length == 0 ? 0 : Covered(_shoots, blocks, From(across, _eye.Turn), look, across);
        float Price(Vector3 look, float across, float first) => Aside(look, across) + 0.5f * MathF.Log(across / first) + 0.25f * Covers(look, across); // one that is free is worth a picture wider by more than a third
    }
    /// <summary>Somebody fires from under a panel in every picture that holds them all. Small enemies whom nobody attacks need not be in it, first the last one, then all of them: they may stand outside, there is a mark for them at the edge. The last thing it tries is to go nearer to the rim with the others.</summary>
    bool Smaller()
    {
        while (_spares++ < 2)
        {
            var small = _fighters.Where(i => !Mine(i) && _view.Ship(i)?.Class.Small == true && !_attacked.Contains(i)).ToArray(); if (small.Length == 0) continue; if (_spares == 1) small = [small[^1]]; _fighters = [.. _fighters.Except(small)]; return true;
        }
        return _spares == 3;
    }
    (Vector3 Look, float Across, int Under)? _least; int _spares; // of the pictures of this search: the one with the fewest under a panel; how much was given up for it: 1 and 2 small enemies, 3 room at the rim
    (Vector3 Look, float Across, float First)? _found; const float Middling = 0.13f, Widened = 1.35f; // the best picture of this search so far, and the first width that held them all; nearer to the middle than this is good enough; so much wider than needed a picture may be when that brings the fight nearer to the middle
    /// <summary>For the check: the last search found no picture in which nobody who fires lies under a panel.</summary>
    public bool NoneFree { get; private set; }
    /// <summary>For the check, when something is wrong with the view: whom it holds together, where it is going, how many of those who fire would lie under a panel there and do now, and what this search has given up.</summary>
    public string Seeks { get { var at = Circles([.. _view.Ships.Where(s => Fires(s.Id)).Select(s => s.Id)]); var blocks = Blocks(); int Under1(Vector3 look, float across) => Covered(at, blocks, From(across, _eye.Turn), look, across); return $"for {string.Join(", ", _fighters.Where(i => _view.Ship(i) != null).Select(i => _log.Ships[i].Class))}: {(_goal is { } g ? $"to {g.Look.X:0},{g.Look.Z:0} {g.Across:0} m across, {Under1(g.Look, g.Across)} of {at.Length} under a panel there" : "nowhere")}, now {_eye.Look.X:0},{_eye.Look.Z:0} {_eye.Across:0} with {Under1(_eye.Look, _eye.Across)}; tries {_width:0} of {_reaches:0}, gave up {_spares}"; } }
    (Vector3 At, float Reach)[] _shoots = []; // whoever fires, his or theirs, and does not go into the picture with the others: it may stand outside of it (there is its mark at the edge), but not under a panel (order 152, b)
    /// <summary>How many of those would lie under something that is written.</summary>
    const float Rim = 24; // points at 810 high: so far outside the picture it still counts as in it, or the next second brings it back under the panel
    int Covered((Vector3 At, float Reach)[] those, Rect2[] blocks, Lens lens, Vector3 look, float across) { int n = 0; foreach (var (at, reach) in those) { var p = lens.See(look, at); if (new Rect2(Vector2.Zero, lens.Size).Grow(Rim * Tall).HasPoint(p)) foreach (var b in blocks) if (b.Grow(reach * lens.Size.X / across).HasPoint(p)) { n++; break; } } return n; }
    const float SoonBoth = 15; // seconds
    (int[] Ships, Vector3 From)? _goesWith; bool Foes1 => _view.Ships.Any(s => s.Side != Side); // whom the picture goes with while nobody of theirs is in sight, and how far from their middle it looks
    const float Leading = 2; // seconds: the camera needs about so long to get there
    const float Cornered = 0.14f; // a picture that still holds everybody is given up when another one has the fight so much of its width nearer to the middle: it stood in a corner, and half of the picture was empty
    /// <summary>For the check: whom the camera wants to have in the picture, and whose fight it is, -1: nobody's.</summary>
    public int[] Fight => _fighters; public int FightOf => _fighters.Length > 0 && _view.Ship(_first) != null ? _first : -1; int _first = -1; /* and whom a ship was told to attack, -1: nobody */ public int Attacks(int ship) => OrderOf(ship) is { Kind: Rules.SpaceOrderKind.Attack } o && _view.Ship(o.Target) != null ? o.Target : -1;
    float _reaches = 12000; // the widest picture it goes to now
    int[] _fitted = [], _attacked = [], _idle = []; const float Roomy = 0.95f; // whoever had to be in the picture last time, and which of them are under attack; one that comes in must fit into so much of the widest picture, so that it does not come and go
    /// <summary>All ships of the player, every enemy that is near one of them or has it in reach (or the other way round), a big one from farther away, and the ones they are attacking, however far away. Nobody of those: the enemies that are in the picture already. No enemy at all: nobody, as long as all of the player's own are in the free part of the picture and not in a corner of it.
    /// When one picture cannot hold them all, the fight is where the biggest of the chosen ships is, or else the biggest of all (when no picture holds that one and its nearest enemy, the one a big enemy is nearest to): it comes first, then the enemy it attacks and the one that holds it, then the big ships in the fight, his and theirs alike, then the small ones, the nearest first; then the other enemies, then whoever fights with nobody, and last a small enemy who is only in the picture (order of 12-25: an enemy in reach counts as much as an own ship).</summary>
    int[] Fighters()
    {
        var own = Own().Select(s => s.Id).ToArray(); if (own.Length == 0) return []; float stays(int foe) => _fighters.Contains(foe) ? StaysNear : 1; bool With(int mine, int foe) => Apart(mine, foe) < Math.Max(_screen.CameraReach, Math.Max(Reach(mine), Reach(foe))) * stays(foe);
        bool Big(int ship) => _view.Ship(ship)?.Class.Small == false; bool Counts(int foe) => Big(foe) && (InPicture(foe) || own.Any(i => Big(i) && Apart(i, foe) < _screen.CameraReachBig * stays(foe))); /* a big one that is in the picture stays in it as long as it fits: the view does not leave it */
        var foes = _view.Ships.Where(s => s.Side != Side && (own.Any(i => With(i, s.Id)) || Counts(s.Id))).Select(s => s.Id).ToArray(); var attacked = own.Select(OrderOf).Where(o => o?.Kind == Rules.SpaceOrderKind.Attack && _view.Ship(o.Target) != null).Select(o => o.Target).Distinct().ToArray(); if (_burns >= 0 && _view.Ship(_burns) != null && !attacked.Contains(_burns)) attacked = [.. attacked, _burns]; _attacked = attacked; if (attacked.Length == 0 && !foes.Any(f => own.Any(i => With(i, f)))) foes = [.. foes.Union(_view.Ships.Where(s => s.Side != Side && InPicture(s.Id)).Select(s => s.Id))]; // nobody is near: whoever is in the picture stays in it while they close in (order 140)
        if (foes.Length == 0 && attacked.Length == 0 && own.All(Whole) && !Astray() && (Foes1 || !own.Any(i => _view.Ship(i).Motion.Speed > 0))) return []; var picked = own.Where(_chosen.Contains).ToArray(); if (picked.Length > 1 && own.All(i => _chosen.Contains(i) || _log.Arrivals.Any(a => a.Ship == i))) picked = []; /* he had all of them chosen, and since then more have come out of the Deep: that is still everybody, and the fight is where the biggest is. His Mandate came, and the view stayed with the Decree II for six seconds (River of Stone) */ int first = (picked.Length > 0 ? picked : own).OrderByDescending(i => foes.Any(f => With(i, f))).ThenByDescending(i => _log.Ships[i].Length).ThenBy(i => i).First();
        _coming = -1; var those = foes.Concat(attacked).Distinct().ToArray(); int Nearest1(int i) => those.OrderBy(f => Apart(i, f)).ThenBy(f => f).First(); int longest = (picked.Length > 0 ? picked : own).OrderByDescending(i => _log.Ships[i].Length).ThenBy(i => i).First();
        if (those.Length > 0 && Comes(longest, Nearest1(longest))) first = longest; // the biggest one leads as long as one picture holds it and its nearest enemy, now or soon, and not the small one out in front that has an enemy in reach first: with it the Edict lay under the edge from 1:02 to 1:10 (the critic of 27 December)
        else if (those.Length > 0 && !Comes(first, Nearest1(first))) { int comes = those.OrderBy(f => !Big(f)).ThenBy(f => own.Min(i => Apart(i, f))).ThenBy(f => f).First(); first = own.MinBy(i => Apart(i, comes)); } // no picture holds them (an Edict reaches almost nine kilometres): then it is about the enemy who is nearest to any ship of the player, a big one first, and about that ship
        int stays1 = those.Where(Big).OrderBy(f => Apart(first, f)).ThenBy(f => f).FirstOrDefault(-1); if (stays1 >= 0 && _coming < 0 && !Comes(first, stays1)) stays1 = -1; // its nearest enemy may be a small one: the nearest big one who comes stays in the picture as well, before the others of his own. The view had gone back to a Bond and a Bond II in the rear, and a Shiv 5.6 km away was out of it for four seconds (The Convoy, start 4)
        _nearing = _coming >= 0 ? (first, _coming) : (-1, -1);
        if (_burns >= 0 && attacked.Contains(_burns) && !Fits([first, _burns], _screen.CameraWidestBig)) { first = own.MinBy(i => Apart(i, _burns)); if (!Fits([first, _burns], _screen.CameraWidestBig)) { _first = first; _reaches = _screen.CameraWidest; _fitted = [_burns]; _idle = []; return [_burns]; } } // the last one burns out so far away that no picture holds it with any of his: then it alone
        int target = OrderOf(first) is { Kind: Rules.SpaceOrderKind.Attack } o1 ? o1.Target : -1;
        _first = first; var all = own.Concat(foes).Concat(attacked).Distinct().OrderBy(Rank).ThenBy(i => Apart(i, first)).ThenBy(i => i).ToArray(); bool nobody = foes.Length == 0 && attacked.Length == 0; _reaches = nobody ? Math.Max(_screen.CameraWidest, _eye.Across) : _screen.CameraWidest; if (!Holds(all)) { _reaches = _screen.CameraWidestOwn; if (!Holds(all) && all.Any(i => !Mine(i) && Big(i))) _reaches = _screen.CameraWidestBig; if (!Holds(all)) { var some = new List<int>(); foreach (int i in all) if (some.Count == 0 || Holds([.. some, i])) some.Add(i); all = [.. some]; } if (Fits(all, _screen.CameraWidest)) _reaches = _screen.CameraWidest; } if (nobody) _reaches = Math.Max(_reaches, _eye.Across); /* no enemy: it goes with his ships and keeps its width. The picture at the start is wider than the widest one of a fight, so it came to half of its width by itself within half a minute, and the place the enemy comes from left it (River of Stone; order 233: "never closer or further by itself") */ else if (_reaches > _screen.CameraWidestOwn && Fits(all, _screen.CameraWidestOwn)) _reaches = _screen.CameraWidestOwn; // wider only when that brings one more into the picture
        if (_coming >= 0) _reaches = _screen.CameraWidestBig; _fitted = all; _idle = [.. all.Where(i => Rank(i) >= 5)]; return all; // one who is still too far off: as wide as it may be, for the others who are nearer (The Convoy: a Shiv 5.6 km away lay outside a picture of 13 km)
        int Rank(int i) => i == first || i == _burns ? 0 : i == target || i == _coming || i == stays1 || i == _view.Ship(first)?.HeldBy ? 1 : (Mine(i) ? InFight(i) : attacked.Contains(i) || With(first, i) || Fires(i)) ? _view.Ship(i)?.Class.Small == true ? 3 : 2 : Mine(i) ? 5 : Big(i) || own.Any(o => With(o, i)) ? 4 : 6;
        float Reach(int ship) => (_view.Ship(ship)?.Class.LongReachMm ?? 0) / 1000f;
        bool InFight(int mine) => Fires(mine) || Tormentors(mine).Length > 0 || foes.Any(f => Apart(mine, f) < Math.Max(_screen.CameraReach, Reach(mine)) * stays(f)); // his own ship: it shoots, is shot at, or could. One that only lies in the long reach of a big enemy waits, and makes room for that enemy (Night Shift: a Barge kept a Warrant out)
        bool Meets(int ship, int foe) { float soon = SoonBoth * (_nearing == (ship, foe) ? StaysNear : 1); return Best([.. Circles([ship, foe]).Zip(new[] { ship, foe }, (c, i) => (c.At + _s.Ships[i].Flight.Speed(_clock) * soon, c.Reach))], Blocks(), _screen.CameraWidestBig, LeastRoom * Tall) != null; }
        bool Comes(int ship, int foe) // one picture holds both, or will within fifteen seconds: until then the picture stays with the player's ship and reaches as far towards the enemy as it can. It had closed in on his own ships alone, and eight enemies were marks at the edge when the first shield went down (What the Hand Left, 0:57 to 1:11, one order for all)
        {
            _coming = -1; float widest = _screen.CameraWidestBig * (_fitted.Contains(ship) && _fitted.Contains(foe) ? 1 : Roomy); /* as `Holds` asks, else the one it reaches for is left out again */ if (Fits([ship, foe], widest)) return true; if (!Meets(ship, foe) && !Stay(ship, foe)) return false;
            (_coming, _towards) = (foe, ship); for (_pull = 1 - PullStep; _pull > PullLeast; _pull -= PullStep) if (Fits([ship, foe], widest)) return true; _coming = -1; return true;
        }
        bool Stay(int ship, int foe) => _first == ship && _fighters.Contains(foe) && HullFree(ship) && HullFree(foe); // the picture there is holds them both, though only just: it is not left because the enemy has stopped coming. An Ark lay still 6.6 km away, and the Decree II was out of the picture for 19 seconds (Nowhere to Hide, one order for all)
        bool Astray() { var size = GetViewportRect().Size; return From(_eye.Across, _eye.Turn).See(_eye.Look, Circles(own).Aggregate(Vector3.Zero, (sum, s) => sum + s.At) / own.Length).DistanceTo(size / 2) > 0.2f * size.X; } // alone, and all of them in a corner
        bool Holds(int[] all) => Fits(all, _reaches * (all.All(_fitted.Contains) ? 1 : Roomy)); bool Fits(int[] all, float across) => Best(Held(all), Blocks(), across, LeastRoom * Tall) != null;
    }
    const float PullStep = 0.05f, PullLeast = 0.58f; int _coming = -1, _towards = -1; float _pull = 1; (int, int) _nearing = (-1, -1); // an enemy whom no picture holds yet together with the player's biggest ship, that ship, and how much of the way between them one picture does hold; the two of them at the last look
    /// <summary>Where the camera takes them to be: as long as an enemy is too far off for one picture with the player's biggest ship, the enemies count as so much nearer to it. The picture is as wide as it may be then, his ship at one rim, and they come in over the other.</summary>
    (Vector3 At, float Reach)[] Held(int[] ships) { var all = Circles(ships); if (_coming < 0 || _view.Ship(_coming) == null || _view.Ship(_towards) == null) return all; var to = Circles([_towards])[0].At; return [.. all.Zip(ships, (c, i) => Yours(i) ? c : (to + (c.At - to) * _pull, c.Reach))]; }
    float Apart(int a, int b) => _s.Ships[a].Flight.Place(_clock).DistanceTo(_s.Ships[b].Flight.Place(_clock));
    /// <summary>They do not all go into one picture: first whoever fights with nobody is left out, the last in the row first, then the farthest enemy; without any enemy it is about all of the player's own again.</summary>
    void Fewer()
    {
        int spare = _fighters.LastOrDefault(_idle.Contains, -1), out1 = spare >= 0 ? spare : Farthest(); _fighters = [.. _fighters.Where(i => i != out1)]; if (_fighters.All(Mine)) _fighters = [.. _fitted.Where(i => Mine(i) && _view.Ship(i) != null)];
    }
    /// <summary>Which enemy is left out when not all of them can be in one picture: the farthest one, and one that is being attacked last.</summary>
    int Farthest() { var own = _fighters.Where(Mine).ToArray(); return _fighters.Where(i => !Mine(i)).OrderBy(i => i == _burns).ThenBy(i => _attacked.Contains(i)).ThenByDescending(i => own.Select(o => Apart(o, i)).DefaultIfEmpty(0).Min()).First(); }

    // ---------------------------------------------------------------- never the empty place between

    /// <summary>Nobody stands in the middle of the picture: no ship of his, no enemy in sight, no wreck that has just broken.</summary>
    public bool Empty { get { var size = GetViewportRect().Size; var mid = new Rect2(size * new Vector2(0.2f, 0.14f), size * new Vector2(0.6f, 0.66f)); return !_view.Ships.Any(s => mid.HasPoint(OnScreen(Lifted(s.Id)))) && !_log.Deaths.Any(d => _clock - d.At is >= 0 and < 8 && mid.HasPoint(OnScreen(Lifted(d.Ship)))); } }
    float _empty; // seconds of the battle for which that has been so
    /// <summary>In every picture of the running battle (the Admiral, 26 December, 15:21). A picture that the player has placed is his, but the fight moves on, and then he looks at empty space: over one whole battle for 170 of 270 s. When nobody stands in its middle any more and a ship of his is out of it, and his hand has been off it for a few seconds, the game has the camera again: that goes to the ship he chose last and to whom it fights. The whole field, with all of his in it, stays as he left it.</summary>
    void LeavesEmpty(float dt)
    {
        if (_ours || dt <= 0 || _wreck >= 0 || _burns >= 0 || _decides.Ship >= 0 || Over || Opening || Watching || Chased || MenuUp || _left || _right || _eye.Follows || _eye.Rides || _host.Paused || _real - _touchedAt < _screen.LastRestsMs / 1000f || _real - Math.Max(_gaveAt, _movedAt) < _screen.HandRestsMs / 1000f || !Empty || Own().All(s => InPicture(s.Id))) { _empty = 0; return; }
        if ((_empty += dt) * 1000 < _screen.EmptyMs) return; _empty = 0; _ours = true; _goal = null; _width = 0; _soughtAt = -99;
    }

    float _goneFor; const float LooksAfter = 3; // seconds of the battle
    /// <summary>
    /// He went to a ship to stay with it (the number of one that is chosen already is enough for that), and it is gone, lost or out of the battle: nobody leads the view any more. After a look at the place the game has it again.
    /// It stayed where that ship had been for the rest of the battle: in River of Stone, played as a stranger, the Decree II was lost at 2:28, and until 4:36 the whole fight sailed out over the lower edge (order 233).
    /// </summary>
    bool _withShip; /* the last thing his hand did with the view was to go to a ship: also when a stop has shown something else since (the lost flagship's own question ends the following) */ void FollowsNobody(float dt)
    {
        if (!_withShip || _ours || Watching || Over || _with.Any(i => _view.Ship(i) != null)) { _goneFor = 0; return; } if (dt <= 0 || _wreck >= 0 || _burns >= 0 || _decides.Ship >= 0 || _left || _right || (_goneFor += dt) < LooksAfter) return;
        _goneFor = 0; _withShip = false; _eye.Free(); _ours = true; _goal = null; _width = 0; _soughtAt = -99;
    }

    // ---------------------------------------------------------------- the last one burns: the view leans to it before it breaks

    int _burns = -1; float _burnsAt = -99, _leansAt = -99, _leansReal = -99; (Vector3 Look, float Across, bool Follows, bool Ours)? _leftAt; // the enemy the view leans to; the moment of the battle it was last seen losing hull and the view last went after it, and that on the clock on the wall; the player's own picture before that
    /// <summary>For the check: the enemy that is dying in the picture because it is the last one, -1: none.</summary>
    public int LeansTo => _burns;
    const float StillBurns = 10; // seconds: a pause between two hits is not the end of it

    /// <summary>In every picture of the running battle (the Admiral, 26 December, 14:14). When the last enemy that can still hurt anybody is dying, or the ship the fight is about, it is in the picture until it breaks: the game's own camera counts it among those who fight, first of all; the player's picture is moved, no farther than it takes,
    /// but never while a hand is on it or was a few seconds ago. For no other kill.</summary>
    void GoesToLast()
    {
        if (_host.Paused || !_begun) return; int was = _burns; _burns = Watching || Chased || Over || Opening || _wreck >= 0 || _decides.Ship >= 0 ? -1 : BurnsOut(); if (_burns != was) { _width = 0; _found = null; _soughtAt = -99; } // the search begins anew at once
        if (_leftAt != null && _touchedAt > _leansReal) _leftAt = null; if (_burns < 0) { if (_leftAt is { } old && _wreck < 0 && _decides.Ship < 0 && _clock - _leansAt > 5) { _leftAt = null; if (old.Follows && !_ours && Middle() != null) _eye.Go(across: old.Across, follow: Followed); } return; } // it lives on or got away: the view goes back to the ship it was following
        if (_ours || _left || _right || MenuUp || _eye.Rides || _real - _touchedAt < _screen.LastRestsMs / 1000f || _real - _gaveAt < _screen.HandRestsMs / 1000f || _real - _movedAt < _screen.CameraRestsMs / 1000f || _clock - _leansAt < 1 || Free(_burns)) return;
        if (Nearest(Circles([_burns])[0]) is not { } to) return; _leftAt ??= (_eye.Look, _eye.Wanted, _eye.Follows, false); _leansAt = _clock; _leansReal = _real; _eye.Go(look: to.Look, across: to.Across, takes: Glides);
    }
    /// <summary>Which enemy that is, -1: none. Only what the player's side sees or remembers counts.</summary>
    int BurnsOut()
    {
        static bool Harms(Rules.SpaceClass c) => !c.Batteries.IsDefaultOrEmpty; Rules.ShipView one = null; int armed = 0; foreach (var s in _view.Ships) if (s.Side != Side && Harms(s.Class)) { armed++; one = s; } if (armed != 1 || _view.Marks.Any(m => m.Class.Side != Side && Harms(m.Class) && !_view.KnownGone.Contains(m.Id))) one = null;
        if (Duty != null && !OnGuard) { var left = Duty.Ships.Where(i => !Lost(i)).ToArray(); if (left.Length == 1 && _view.Ship(left[0]) is { } aim) { Keeps1(aim); if (Dies(aim)) one = aim; } } if (one == null) return -1; Keeps1(one); if (Dies(one)) { _burnsAt = _clock; return one.Id; } return one.Id == _burns && _clock - _burnsAt < StillBurns ? _burns : -1;
        bool Dies(Rules.ShipView s) => StillFor(s.Id) is < float.PositiveInfinity and var secs && (s.Hull * 100 < s.Class.HullMilli * _screen.DyingPercent || s.Hull * 100 < s.Class.HullMilli * _screen.DyingBelowPercent && secs <= _screen.DyingSeconds);
    }
    /// <summary>The picture nearest to this one, no wider than it must be, that has this circle in its free part.</summary>
    (Vector3 Look, float Across)? Nearest((Vector3 At, float Reach) one)
    {
        var blocks = Blocks(); var size = GetViewportRect().Size; for (float across = _eye.Across; ; across *= 1.1f)
        {
            var lens = From(across, _eye.Turn); (float Way, Vector3 Look)? best = null; for (int x = 1; x < 24; x++) for (int y = 1; y < 16; y++) { var look = _eye.Within(one.At - lens.On(size * new Vector2(x / 24f, y / 16f)), across); float way = look.DistanceTo(_eye.Look); if (best is { } b && b.Way <= way || Spare([one], blocks, lens, look, across, LeastRoom * Tall) < LeastRoom * Tall) continue; best = (way, look); }
            if (best is { } got) return (got.Look, across); if (across > _screen.CameraWidestBig) return null;
        }
    }

    // ---------------------------------------------------------------- the kill that decides the battle

    int _wreck = -1; (int Ship, float Since) _decides = (-1, 0); (Vector3 Look, float Across, bool Follows, bool Ours) _before; // the ship that is shown while it breaks up, the one that is to be shown, the picture before that

    /// <summary>The enemy has nothing left that can hurt the player: the biggest of its ships that has just fallen was the one that counted.</summary>
    void Decided() { if (Watching || GoesAlong) return; /* nobody's kill: the camera of a watched battle finds the wreck by itself (order 95), and that of a chase stays with it for a moment and then goes after the next one */ var dead = _log.Deaths.Where(d => !Yours(d.Ship) && _view.Tick * SpaceLog.Tenth - d.At < _screen.KillJustNowMs / 1000f).OrderByDescending(d => _log.Ships[d.Ship].Length).ToArray(); if (dead.Length > 0) _decides = (dead[0].Ship, _clock); }

    /// <summary>In every picture: the camera goes there as soon as the player's hand has rested for a moment. If it does not rest, the player has something better to look at.</summary>
    void ShowKill()
    {
        if (_wreck >= 0 && !Over && _clock - _wreckSince > WreckStays) Restores(true); if (_decides.Ship < 0) return; if (Over || _clock - _decides.Since > _screen.KillWaitsMs / 1000f) { _decides = (-1, 0); return; } if (_left || _right || _real - Math.Max(_touchedAt, _gaveAt) < _screen.HandRestsMs / 1000f) return;
        _before = _leftAt ?? (_eye.Look, _eye.Wanted, _eye.Follows, _ours); _leftAt = null; _wreck = _decides.Ship; _wreckSince = _clock; _decides = (-1, 0); ToWreck(_wreck);
    }
    /// <summary>So long the camera stays with it while the battle goes on, in seconds: until the end, which comes by itself soon after (then the card finds the wreck in the picture). While a field of the player keeps the last enemies there it does not come: then until it has burst, and back to the fight (QA-221).</summary>
    float WreckStays => KeptBy != null ? 7 : _view.Data.Params.HelplessTicks * SpaceLog.Tenth + (_view.HelplessShot ? 0 : 10); /* another one is being shot to pieces: that is what the battle goes on for (QA-238) */ float _wreckSince; // the time in which a field or a beam held them does not count for the end
    /// <summary>The picture of before comes back, and the camera belongs to whoever had it, or to the hand that asked for it.</summary>
    void Restores(bool same)
    {
        if (_wreck < 0) return; _wreck = -1; _ours = same && _before.Ours; _backUntil = _real + SpaceEye.Takes; if (_before.Follows && Middle() != null) _eye.Go(across: _before.Across, follow: Followed); else _eye.Go(look: _before.Look, across: _before.Across);
    }

    /// <summary>The camera glides to a ship that breaks up and stays with it. While it bursts it has the whole picture; just before the card comes the picture moves on until the wreck stands in the middle of what the card leaves free.</summary>
    void ToWreck(int ship, float takes = Glides)
    {
        float l = _s.Ships[ship].Long, across = Math.Max(SpaceEye.Closest, Math.Clamp(_eye.Across, l / MostWide, l / LeastWide)); // the eye goes no nearer than that, and the place under the card is reckoned from the same width
        _eye.Go(across: across, takes: takes, near: true, follow: () => _s.Ships[ship].Flight.Pose(_clock).Origin with { Y = 0 } - From(across, _eye.Turn).On(GetViewportRect().Size * new Vector2(0.5f, 0) + Vector2.Down * Mathf.Lerp(GetViewportRect().Size.Y * Bursts, _card == null ? 0 : CardFrom / 2, Mathf.SmoothStep(0, 1, (_clock - _cardAt) / Rises + 1)))); // the card is made when the battle ends
    }
}
