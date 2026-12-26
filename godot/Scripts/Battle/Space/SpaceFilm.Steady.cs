using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of order 161 (Paul: "make sure that when they are accelerating, it's a continuous burn"): --space-trial steady [rate=60] [for=60] [setup=...] [fast=1]
public partial class SpaceFilm
{
    /// <summary>
    /// A battle on its own thread and by the game's own clock, as many pictures a second as rate says: there the picture runs a moment ahead of the last tick, which no film that steps the clock by hand ever shows.
    /// No flame, jet or trail of a ship changes by more than a fifth of its full strength from one picture to the next (at 60 pictures a second; at 30 it may be twice that), no squadron's flame goes out while it flies,
    /// and what was drawn a moment ahead of the battle is what the battle then had.
    /// </summary>
    IEnumerable<int> Steady()
    {
        int rate = (int)F("rate", 60); Engine.MaxFps = rate; /* run it with --headless: only so are there as many pictures a second on a computer that draws without a graphics card */ if (_c.Paused) { Hit(Key.Space); foreach (int i in Wait(0.3f)) yield return i; } var leader = new Rules.SimpleEnemy(_c.Side); int led = 0, pictures = 0, judged = 0, ahead = 0, lit = 0; float until = _now + F("for", 60), worst = 0; string where = "";
        var ships = _c.Scene.Ships.Where(s => s.Index >= 0).ToArray(); var before = new Dictionary<int, (float At, float Flame, float Jet, (int Piece, float Strong) Trail)>(); var kept = new List<(int Ship, float At, float Flame)>(); var flew = new Dictionary<SpaceSquadron, (float On, float Off)>(); // by flight, not by number: a squadron that flies out a second time is a new one in the picture, and the old one stays off
        while (_now < until && View.Result == null)
        {
            if (View.Tick > led) { led = View.Tick; foreach (var o in leader.Think(View)) _c.Host.Give(o); }
            yield return 0; if (_c.Paused) { Hit(Key.Space); before.Clear(); continue; } pictures++; float now = _c.Clock; if (now > View.Tick * SpaceLog.Tenth + 0.005f) ahead++;
            foreach (var s in ships)
            {
                bool there = s.Node.Visible && s.Shown > 0.99f && s.Burns.At == now; if (!there) { before.Remove(s.Index); continue; } var b = s.Burns; if (b.Flame > 0.1f) lit++; kept.Add((s.Index, now, b.Flame / Math.Max(0.01f, s.Power)));
                if (before.TryGetValue(s.Index, out var a) && now - a.At is > 0 and <= 0.036f) { judged++; float allowed = 0.2f * Math.Max(1, (now - a.At) * 60); foreach (var (what, x, y) in new[] { ("flame", a.Flame, b.Flame), ("jet", a.Jet, b.Jet), ("trail", a.Trail.Strong, a.Trail.Piece == b.Trail.Piece ? b.Trail.Strong : a.Trail.Strong) }) { float off = Math.Abs(x - y); if (off > worst) (worst, where) = (off, $"the {what} of the {_c.Log.Ships[s.Index].Class} at {now:0.00} s, {x:0.00} and then {y:0.00}"); Check($"the {what} is steady", off <= allowed, $"{_c.Log.Ships[s.Index].Class} at {now:0.00} s: {x:0.00}, then {y:0.00}"); } }
                before[s.Index] = b;
            }
            foreach (var q in _c.Scene.Wing.All) { bool on = q.Flies(now); var (was, off) = flew.GetValueOrDefault(q, (-9, -9)); if (on && off > was && now - off < 0.25f && now - was < 0.25f) Check("a squadron's flame does not go out", false, $"{q.Kind.Name} at {now:0.00} s"); else if (on) Check("a squadron's flame does not go out", true, ""); flew[q] = on ? (now, off) : (was, now);
                if (on) { var nose = q.Nose(now); Check("no fighter stands on its nose or its tail", nose.Y * nose.Y <= 0.501f, $"{q.Kind.Name} at {now:0.00} s: {nose}"); } } // QA-239
        }
        float end = _c.Clock - 1; foreach (var (ship, at, flame) in kept) if (at < end) { float then = ships.First(s => s.Index == ship).Flight.Fire(at).Flame; Check("what was drawn ahead of the battle is what it then had", Math.Abs(then - flame) < 0.02f, $"{_c.Log.Ships[ship].Class} at {at:0.00} s: {flame:0.00} drawn, {then:0.00} in the battle"); }
        GD.Print($"{pictures} pictures at {rate} a second, {ahead} of them ahead of the last tick; {judged} pairs judged, a flame in {lit}; the largest step was {worst:0.000}: {where}"); Check("the picture did run ahead, as in the game", ahead > pictures / 3, $"{ahead} of {pictures}"); Check("engines burned", lit > 200, $"{lit}"); Check("there were pictures enough to judge", judged > 1000, $"{judged}");
    }
}
