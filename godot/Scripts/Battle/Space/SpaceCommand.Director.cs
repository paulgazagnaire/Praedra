using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The camera of a battle that nobody leads (order 95). When the watcher has touched nothing for five seconds it goes where the battle is: the first shells, a shield that goes down, bombers on their run, a big ship that breaks, the last death.
// It glides, stays six to twelve seconds with one thing, looks from low down over one ship at the other one, with the planet behind if there is one, and never through a rock. Meanwhile there is nothing on the picture but the names.
// Any movement of the watcher's hand takes the camera, and five seconds later it goes on by itself.
public partial class SpaceCommand
{
    /// <summary>What is worth a look: a ship, whoever it has to do with (a ship or a squadron, -1 nobody), and how much it is worth beside the others.</summary>
    public readonly record struct Scene1(string What, int Ship, int With, float Worth);
    bool _films; float _handAt = -99, _sceneAt = -99, _circles1 = 1; Scene1 _now1 = new("", -1, -1, 0); Vector3 _aim1; (float Share, float Slant) _pose; readonly Dictionary<int, float> _filmed = new(); // when a ship was last the one that is looked at
    /// <summary>For the checks: it leads the camera now, what it shows, and since when (seconds of the watcher's clock).</summary>
    public bool Films => _films; public Scene1 Filming => _now1; public SpaceScreen Screen1 => _screen; public float FilmedFor => _real - _sceneAt; public float HandRested => _real - _handAt; public bool PanelsUp => _fleet.On || _ship.On || _orderBar.On || _balance.On || _tag.On;

    /// <summary>In every picture: whether it leads, and what it does then. dt: seconds of the watcher, however fast the battle runs.</summary>
    void Direct(float dt)
    {
        if (Watching && !_begun && !Opening && !Over && _page == null && _host.Paused) TogglePause(); if (Filmed != null && _host.Paused) return; // nobody has ships to place: it begins by itself. Stopped by a hand the film stands as it is
        bool may = Watching && !Over && !Opening && _page == null && !_host.Paused && _card == null && _real - _handAt >= _screen.WatcherRestsMs / 1000f; if (Over && _films) { _films = false; Shown(); return; } /* the last ship is shown by the end of the battle itself */ if (!may) { if (_films) Hands(); return; }
        if (_films && _now1.What != "breaks" && Broke(_now1.Ship)) { _now1 = _now1 with { What = "breaks" }; _sceneAt = _real; } // the one it shows breaks: it stays for that
        _gone1 = _films && !ToSee(_now1.Ship) ? _gone1 + dt : 0; float age = _real - _sceneAt; bool begins = !_films, none = _gone1 > LooksOn, big = _films && age >= LeavesAll && _now1.What != "breaks" && _log.Deaths.Any(d => d.At <= _clock && d.At > _clock - 2 && Great(d.Ship)); if (Comes() is { } comes) { if (Goes(comes) && (begins || none || age >= LeavesAll && (_now1.What != "breaks" || _now1.Ship == comes.Ship) || age >= _screen.ShotLeastMs / 1000f)) To(comes); } else if (begins || big || none || age >= _screen.ShotLeastMs / 1000f)
        {
            var all = Scenes().Where(s => !Told(s)).Select(s => s with { Worth = s.Worth * (s.What != "breaks" && s.Ship != _now1.Ship && _filmed.TryGetValue(s.Ship, out float ago) && _real - ago < 25 ? 0.6f : 1) }).OrderByDescending(s => s.Worth).ThenBy(s => s.Ship).ToArray(); if (all.Length == 0) return;
            float still = all.Where(s => s.Ship == _now1.Ship).Select(s => s.Worth).DefaultIfEmpty(0).Max(); var other = all.FirstOrDefault(s => s.Ship != _now1.Ship, all[0]);
            if (begins || big) To(all[0]); else if (other.Ship != _now1.Ship && (none || other.Worth > still * 1.4f || age >= _screen.ShotMostMs / 1000f)) To(other); else if (age >= _screen.ShotMostMs / 1000f) To(all[0]);
        }
        if (!_films) return; _filmed[_now1.Ship] = _real; _aim1 = _aim1.Lerp(Aim1(), 1 - MathF.Exp(-dt * 1.6f)); if (!_eye.Rides) _eye.Spin(_circles1 * dt); // it goes slowly round what it shows
    }
    float _gone1; const float LooksOn = 1.5f; // since when there is nothing left of what it shows; seconds it still looks at the place
    /// <summary>There is something to see of this ship: it stands in the picture as a ship, or it burns, breaks and drifts apart. One that has jumped is gone.</summary>
    public bool ToSee(int ship) => _log.Deaths.FirstOrDefault(d => d.Ship == ship && d.At <= _clock) is { At: > 0 } d ? _clock < d.At + SpaceWar.Burns(_log.Ships[ship].Length) + 4 : _s.Ships[ship].Node.Visible && _s.Ships[ship].Shown > 0.5f;
    const float LeavesAll = 2.5f; // seconds after which it leaves everything for a great ship that breaks somewhere else
    bool Great(int ship) => ship < _log.Ships.Length && _log.Ships[ship].Length > 600; bool Broke(int ship) => _log.Deaths.Any(d => d.Ship == ship && d.At <= _clock);
    /// <summary>The watcher's hand takes the camera: the picture stands where it is and comes up again to where he always looks from.</summary>
    void Hands() { _films = _ours = false; _now1 = new("", -1, -1, 0); _eye.Free(); Shown(); }
    static void Shown() { if (Input.MouseMode == Input.MouseModeEnum.Hidden) Input.MouseMode = Input.MouseModeEnum.Visible; }

    void To(Scene1 what)
    {
        if (!_films) { _films = true; _ours = false; if (ByHand == 0) Input.MouseMode = Input.MouseModeEnum.Hidden; } bool same = what.Ship == _now1.Ship && what.With == _now1.With; var was = _now1; _now1 = what; _sceneAt = _real; if (same) return; _scenes1++;
        if (Pose(what) is not { } pose) return; Tells(was, pose.Turn, what.Ship); bool cuts = Cuts(pose.Look, pose.Across, pose.Turn, pose.Slant); float turns = Mathf.Wrap(pose.Turn - _eye.Turn, -180, 180), far = (pose.Look - _eye.Look).Length() / Math.Max(_eye.Across, pose.Across); _pose = (pose.Share, pose.Slant); _aim1 = Aim1(); _circles1 = turns > 0 ? 1.2f : -1.2f;
        _eye.Go(across: pose.Across, turn: turns, follow: () => _films ? _aim1 : null, takes: Math.Clamp(1.8f + far + Math.Abs(turns) / 60, 2, 4.5f), near: true, arc: Math.Clamp(far - 0.8f, 0, 0.5f), slant: pose.Slant); if (cuts) _eye.Step(60);
    }
    /// <summary>The place the camera looks at now: between the two, nearer to the one that counts.</summary>
    Vector3 Aim1() { var a = Unit1(_now1.Ship); if (_now1.With < 0 || !Lives(_now1.With)) return a; return a + (Unit1(_now1.With) - a).LimitLength(_eye.Wanted * 0.45f) * _pose.Share; } // whoever flies off does not take the picture along
    Vector3 Unit1(int unit) => (unit < _log.Ships.Length ? _s.Ships[unit].Flight.Pose(_clock).Origin /* a wreck flies on */ : Craft1(unit) is { } m ? Place(m) : _aim1) with { Y = 0 };
    Rules.Motion? Craft1(int unit) => _view.Fighters.FirstOrDefault(f => f.Id == unit)?.Motion;
    bool Lives(int unit) => _view.Ship(unit) != null || Craft1(unit) != null;

    // ---------------------------------------------------------------- what there is to see

    IEnumerable<Scene1> Scenes()
    {
        float Size(int ship) => Math.Clamp(_log.Ships[ship].Length / 900, 0.25f, 1.6f); var fire = _log.Shots.Where(s => s.Gun != SpaceLog.Gun.Ciws && s.Fired <= _clock && s.Fired > _clock - 5 && s.From >= 0 && s.At >= 0 && s.From < _log.Ships.Length && s.At < _log.Ships.Length).ToArray(); // the last shots, small guns not counted
        int By(int ship) => fire.Where(s => s.At == ship && _view.Ship(s.From) != null).GroupBy(s => s.From).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).FirstOrDefault(-1);
        foreach (var d in _log.Deaths) if (d.At <= _clock && d.Ship < _log.Ships.Length && d.At > _clock - SpaceWar.Burns(_log.Ships[d.Ship].Length) - 2) yield return new("breaks", d.Ship, -1, (Great(d.Ship) ? 200 : 100) * Size(d.Ship));
        if (_log.Shots.Count > 0 && _log.Shots[0] is { From: >= 0, At: >= 0 } first && first.Fired > _clock - 6 && first.From < _log.Ships.Length && first.At < _log.Ships.Length) yield return new("first shells", first.From, first.At, 90);
        foreach (var s in _view.Ships)
        {
            int by = By(s.Id); float size = Size(s.Id), hull = s.Hull / (float)s.Class.HullMilli, shield = s.Class.ShieldMilli > 0 ? s.Shield / (float)s.Class.ShieldMilli : 0;
            if (by >= 0 && hull < 0.35f) yield return new("dying", s.Id, by, (90 - hull * 120) * size); if (_log.Shields.Any(l => l.Ship == s.Id && !l.Up && l.At <= _clock && l.At > _clock - 4)) yield return new("shield down", s.Id, by, 55 * size); else if (by >= 0 && shield is > 0 and < 0.2f) yield return new("shield goes", s.Id, by, 45 * size);
            if (_log.Jumps.TryGetValue(s.Id, out float jumps) && jumps > _clock - 1 && jumps < _clock + 7) yield return new("jumps", s.Id, -1, 50 * size);
            var run = _view.Fighters.Where(f => f.Side != s.Side && f.Motion != null && f.Order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == s.Id && !f.Waits).Select(f => (f.Id, Off: Place(f.Motion.Value).DistanceTo(Place(s.Motion)))).Where(f => f.Off < 2500).ToArray(); if (run.Length > 0) yield return new("a run", s.Id, run.MinBy(f => f.Off).Id, (30 + 8 * Math.Min(4, run.Length)) * size);
            if (by >= 0) yield return new("under fire", s.Id, by, (12 + Math.Min(20, fire.Count(f => f.At == s.Id) * 2)) * size);
            yield return new("on its way", s.Id, _view.Ships.Where(o => o.Side == s.Side && o.Id != s.Id && Place(o.Motion).DistanceTo(Place(s.Motion)) < 2500).Select(o => o.Id).FirstOrDefault(-1), 6 * size);
        }
    }

    // ---------------------------------------------------------------- where the camera stands for it

    static readonly float[] Slants = [28, 34, 40], FromAbove = [45], OverTheCut = [44, 50]; // below 28 degrees the gas ends in a straight line at the horizon
    int _scenes1; float[] Heights => _log.Map == "harvested" ? OverTheCut : _log.Map == "night" && _scenes1 % 3 == 2 ? FromAbove : Slants; // over Night Side every third scene is seen from higher up: its ground tells a story too, and from below 40 degrees one sees only the sky. The Harvested World is a ball so near that its edge lies 50 degrees down: from any lower the camera sees slabs in the dark, and not what they were cut out of
    /// <summary>So near no camera stands to a ship that it does not show: beside one that breaks, or may break soon, it stood in the middle of the blast, with the wreck across half of the picture (the critic of build 30, "Watch it again").</summary>
    public float Room1(int ship) => _s.Ships[ship].Long * (Broke(ship) || _view.Ship(ship) is { } s && s.Hull < s.Class.HullMilli * 0.4f ? 2.2f : 1.1f) + 150; const float FromBlast = 3.2f; // times its length: so wide is the picture of one that breaks
    /// <summary>Of all sides and three heights the best: nothing in the way, both in the picture, over the one that counts at the other one, near, the planet in the picture, and no long way round from where the camera is.</summary>
    (Vector3 Look, float Across, float Turn, float Slant, float Share)? Pose(Scene1 what)
    {
        var a = Unit1(what.Ship); var others = _s.Ships.Where(o => o.Index != what.Ship && o.Index != what.With && ToSee(o.Index)).Select(o => (At: Unit1(o.Index), Hull: o.Long, Room: Room1(o.Index))).ToArray(); bool two = what.With >= 0 && Lives(what.With) && Unit1(what.With).DistanceTo(a) < InOne(what.Ship); var b = two ? Unit1(what.With) : a; float la = _s.Ships[what.Ship].Long, lb = !two ? 0 : what.With < _log.Ships.Length ? _s.Ships[what.With].Long : 150, share = two ? 0.45f : 0; var look = a.Lerp(b, share); var way = b - a;
        var rocks = _view.Scene.RockCircles.Select(r => (At: SpaceLog.Place(r.X, r.Y) with { Y = 0 }, R: r.R / 1000f)).ToArray(); var size = GetViewportRect().Size; (float Cost, (Vector3, float, float, float, float) Pose)? best = null;
        foreach (float slant in Heights) for (int i = 0; i < 24; i++)
        {
            float turn = i * 15, across = Math.Max(la * (what.What is "breaks" or "dying" ? FromBlast : 2.4f), 900); Lens lens; while (true) { lens = From(across, turn, slant); if (across >= 7000 || In(a, la) && (!two || In(b, lb))) break; across *= 1.12f; } var cam = look + lens.Back * lens.Away;
            bool In(Vector3 p, float l) { float r = l * 0.6f / across * size.X; var s = lens.See(look, p); return s.X > r + size.X * 0.07f && s.X < size.X * 0.93f - r && s.Y > r * 0.6f + size.Y * 0.1f && s.Y < size.Y * 0.9f - r * 0.6f; }
            float cost = across / 2500 + Math.Abs(Mathf.Wrap(turn - _eye.Turn, -180, 180)) / 180 + (slant - 28) / 40; foreach (var (at, r) in rocks) { if (cam.DistanceTo(at) < r * 1.2f + 100) cost += 20; if (Hides(cam, a, at, r)) cost += 5; if (two && Hides(cam, b, at, r)) cost += 2; } foreach (var o in others) { float off = cam.DistanceTo(o.At); if (off < o.Room) cost += 4 + 4 * (1 - off / o.Room); if (Hides(cam, a, o.At, o.Hull * 0.3f)) cost += 1.5f; } cost += Again1(what, turn, lens, look, across, size);
            if (two) { var to = new Vector2(way.X, way.Z).Normalized(); float along = to.Dot(new Vector2(-lens.Back.X, -lens.Back.Z).Normalized()); cost += along > 0.94f ? 0.8f : along > 0.4f ? 0 : 0.7f - along * 0.3f; } // over the shoulder: one before the other, but not one hidden by the other
            foreach (var globe in _s.Planets) { var g = (globe.At - cam).Normalized(); float round = MathF.Asin(Math.Clamp(globe.Radius / globe.At.DistanceTo(cam), 0, 1)), off = MathF.Acos(Math.Clamp(-lens.Back.Dot(g), -1, 1)); if (off < round + 0.3f) cost -= 0.6f; }
            if (best is not { } was || cost < was.Cost) best = (cost, (look, across, turn, slant, share));
        }
        return best?.Pose;
        static bool Hides(Vector3 cam, Vector3 p, Vector3 rock, float r) { var d = p - cam; float t = Math.Clamp((rock - cam).Dot(d) / d.LengthSquared(), 0, 1); return t < 0.97f && (cam + d * t).DistanceTo(rock) < r * 0.9f && p.DistanceTo(rock) > r; }
    }
}
