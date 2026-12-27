using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// What the camera of a film ("Watch it again") does better than the one of a battle that is only just being fought (SpaceCommand.Director.cs): it knows what comes. It is with a ship before that ship breaks, not three seconds after,
// it does not go back to a wreck it has already shown, and it does not look at the same ship from the same side twice. Measured on three whole films (69-the-big-night/reports/ships.md, 2026-12-26). A battle without a film: nothing of this.
public partial class SpaceCommand
{
    const int Foresees = 50; // ticks before a ship breaks or the first gun fires in which it goes there: the longest way of the camera takes 4.5 s
    const float SameSide = 45, HardlyMoves = 30; // degrees: nearer than this it is the same view of a ship again; a next scene that is turned less than this looks like the last one
    const float MarchTurns = 5, MarchTakes = 80; // as fast as this at the most while nobody fires, and slower the nearer the next shell is: with so many ticks to go once as fast as in the battle
    const int LastTicks = 100; // whoever breaks in the last ten seconds is the end of the film: no way to somebody who only flies on, and back again
    const float BlastSoon = 5, BlastShows = 3; // a great ship burns for up to twenty seconds before it bursts (SpaceWar.Burns): it is there again so long before that, and stays so long after it
    readonly Dictionary<int, float> _side1 = new(); readonly HashSet<int> _told1 = new(); // from where it last looked at a ship; the wrecks it has shown

    /// <summary>A ship whose end nobody may miss: a great one, or one of the longer ones of a small battle.</summary>
    bool Counts(int ship) => ship >= 0 && ship < _log.Ships.Length && (Great(ship) || _log.Ships[ship].Length * 2 >= _log.Ships.Max(s => s.Length));

    /// <summary>What it has to be there for in the next seconds, or null: the end of a ship that counts, and the moment in which it bursts; the first shells.</summary>
    Scene1? Comes()
    {
        if (Filmed == null) return null; int now = _view.Tick; if (_films && _now1.What == "breaks" && _host.Rerun.All && _host.Rerun.Ticks - now < LastTicks) return _now1; foreach (var d in _log.Deaths.OrderByDescending(d => _log.Ships[d.Ship].Length)) if (Counts(d.Ship) && d.At + SpaceWar.Burns(_log.Ships[d.Ship].Length) is var bursts && _clock > Math.Max(d.At, bursts - BlastSoon) && _clock < bursts + BlastShows) return new("breaks", d.Ship, -1, 1000);
        SpaceRerun.Moment? next = null; foreach (var m in _host.Rerun.Between(now, now + Foresees)) if (m.What == "first shells" || m.What == "breaks" && Counts(m.Ship) && Lives(m.Ship)) { next = m; break; }
        return next is not { } n ? null : n.What == "breaks" ? new("dying", n.Ship, -1, 1000) : new(n.What, n.Ship, n.With, 1000); // a ship that dies has the picture for itself
    }
    /// <summary>It has to go there: it looks at something else, or at this ship from so far off that its end would be a spark.</summary>
    bool Goes(Scene1 to) => _now1.Ship != to.Ship || to.With < 0 && _now1.With >= 0 && _eye.Wanted > Math.Max(900, _log.Ships[to.Ship].Length * 2.4f) * 1.6f;
    /// <summary>A wreck it has stayed with is told: whatever still burns there, it goes on.</summary>
    bool Told(Scene1 s) => Filmed != null && s.What == "breaks" && s.Ship != _now1.Ship && _told1.Contains(s.Ship);
    void Tells(Scene1 was, float turn, int ship) { if (Filmed == null) return; if (was.What == "breaks") _told1.Add(was.Ship); _side1[ship] = turn; _looked1 = ship; }
    int _looked1 = -1; // the ship it has looked at last

    /// <summary>So near two ships have to be to come into one picture. In a film nobody has to keep the overview: two that fire at each other from far off would be two sparks with nothing between them.</summary>
    float InOne(int ship) => Filmed == null ? 6000 : Math.Max(3000, _log.Ships[ship].Length * 2.5f);
    /// <summary>The way to the next place would lead behind a rock, or over one that fills the picture: a film cuts then, instead of showing two seconds of stone.</summary>
    bool Cuts(Vector3 look, float across, float turn, float slant)
    {
        if (Filmed == null) return false; float way = Mathf.Wrap(turn - _eye.Turn, -180, 180); foreach (float t in new[] { 0.2f, 0.35f, 0.5f, 0.65f, 0.8f })
        {
            float wide = Mathf.Lerp(_eye.Across, across, t); var lens = From(wide, _eye.Turn + way * t, Mathf.Lerp(_eye.Slant, slant, t)); var at = _eye.Look.Lerp(look, t); var cam = at + lens.Back * lens.Away;
            foreach (var r in _view.Scene.RockCircles) { var rock = SpaceLog.Place(r.X, r.Y) with { Y = 0 }; float round = r.R / 1000f; var d = at - cam; float near = Math.Clamp((rock - cam).Dot(d) / d.LengthSquared(), 0, 1); if (cam.DistanceTo(rock) < round * 1.2f + 100 || near < 0.9f && (cam + d * near).DistanceTo(rock) < round * 0.8f || at.DistanceTo(rock) < round && round > wide * 0.15f) return true; }
        }
        return false;
    }
    /// <summary>What speaks against looking from there, beside what every camera of a battle weighs: half a turn round, the same view again, and a great ship that the edge of the picture cuts in two.</summary>
    float Again1(Scene1 what, float turn, Lens lens, Vector3 look, float across, Vector2 size)
    {
        if (Filmed == null) return 0; float cost = _films ? Math.Max(0, Math.Abs(Mathf.Wrap(turn - _eye.Turn, -180, 180)) - 90) / 180 : 0; bool nearer = what.With < 0 && _looked1 == what.Ship; /* it only goes nearer to the ship it shows already */ if (nearer) { } else if (_side1.TryGetValue(what.Ship, out float side) && Math.Abs(Mathf.Wrap(turn - side, -180, 180)) < SameSide) cost += 0.6f; else if (_films && Math.Abs(Mathf.Wrap(turn - _eye.Turn, -180, 180)) < HardlyMoves && look.DistanceTo(_eye.Look) < across * 0.5f) cost += 0.5f;
        foreach (var s in _view.Ships)
        {
            if (s.Id == what.Ship || s.Id == what.With || !Great(s.Id)) continue; float r = _s.Ships[s.Id].Long * 0.5f / across * size.X; var p = lens.See(look, Unit1(s.Id)); bool some = p.X > -r && p.X < size.X + r && p.Y > -r && p.Y < size.Y + r, all = p.X > r && p.X < size.X - r && p.Y > r * 0.6f && p.Y < size.Y - r * 0.6f;
            if (some && !all) cost += Math.Min(1, r / (size.X * 0.15f)) * 0.6f;
        }
        var cam = look + lens.Back * lens.Away; foreach (var (at, reach) in Bursts1()) if (cam.DistanceTo(at) < reach) cost += 4;
        // nor another hull or a great wreck between it and the ship it shows, nor right before the lens
        var d = Unit1(what.Ship) - cam; for (int i = 0; i < _log.Ships.Length; i++) if (i != what.Ship && i != what.With && Great(i) && (Broke(i) || _s.Ships[i].Flight.There(_clock))) { var p = Unit1(i); /* a wreck is not "there" any more, but it flies on and stands in the way */ float l = Long1(i), near = Math.Clamp((p - cam).Dot(d) / d.LengthSquared(), 0, 1); if (cam.DistanceTo(p) < l * 0.8f) cost += 1.5f; else if (near < 0.95f && (cam + d * near).DistanceTo(p) < l * 0.35f) cost += 1.5f; }
        return cost;
    }
    float Long1(int ship) => _log.Ships[ship].Length;
    /// <summary>Where a great ship bursts while the camera would stand there, and how far its fire and its plates fly: from inside of it one sees neither the ship nor the fire. It knows them all beforehand; a live battle does not.</summary>
    IEnumerable<(Vector3 At, float Reach)> Bursts1()
    {
        const float Stands = 10, Hangs = 3; // seconds: so long it stays at one place, about, and so long after the burst there is still so much fire that it must not go there (the way there takes some time too)
        (Vector3, float) At(int ship, float bursts) => (_s.Ships[ship].Flight.Pose(bursts).Origin with { Y = 0 }, Long1(ship) * 1.1f + 250); // where it bursts, not where it was hit: it glides on until then
        foreach (var d in _log.Deaths) if (Great(d.Ship) && d.At + SpaceWar.Burns(Long1(d.Ship)) is var bursts && _clock > bursts - Stands && _clock < bursts + Hangs) yield return At(d.Ship, bursts);
        foreach (var m in _host.Rerun.Between(_view.Tick, _view.Tick + (int)(Stands / SpaceLog.Tenth))) if (m.What == "breaks" && Great(m.Ship) && _log.Deaths.All(d => d.Ship != m.Ship) && m.Tick * SpaceLog.Tenth + SpaceWar.Burns(Long1(m.Ship)) < _clock + Stands) yield return At(m.Ship, _clock);
    }

    /// <summary>How fast a film runs: as it was while somebody fires or a ship breaks, faster in the pauses, and much faster on a long march. It never changes at once.</summary>
    float FilmPace(float dt)
    {
        int now = _view.Tick; var r = _host.Rerun; int quiet = r.Quiet(now); bool fights = quiet <= ShellSoon || r.Fires(now - ShellAgo, now) || _log.Deaths.Any(d => _clock < d.At + SpaceWar.Burns(_log.Ships[d.Ship].Length) + BlastShows); float to = fights ? 1 : Math.Clamp(quiet / MarchTakes, FilmTurns, MarchTurns);
        return Mathf.MoveToward(_host.Speed, to, dt * (to < _host.Speed ? 3 : 1));
    }
}
