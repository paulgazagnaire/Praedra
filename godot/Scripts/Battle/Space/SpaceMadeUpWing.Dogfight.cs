using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// Fighters against fighters, made up like the wing itself: to see whether a player can tell his from the others when they turn around each other (62-work-order-one-fighter, the first of its checks).
public sealed partial class SpaceMadeUpWing
{
    readonly Dictionary<Flier, (Flier At, float Until)> _prey = new(); Vector3 _middle;
    const float Ring = 1100; // metres around the middle of the fight that nobody leaves for long

    /// <summary>Two flights that meet beside a ship: yours come from its side, theirs from the other.</summary>
    SpaceMadeUpWing(SpaceScene s, Vector3 middle, Vector3 yoursFrom, float from, string[] yours, string[] theirs)
    {
        _s = s; _from = from; _middle = middle; _rocks = s.Rocks().ToArray(); var side = new Vector3(-yoursFrom.Z, 0, yoursFrom.X);
        foreach (var (cls, you, i) in yours.Select((c, i) => (c, true, i)).Concat(theirs.Select((c, i) => (c, false, i))))
        {
            var way = you ? -yoursFrom : yoursFrom; var f = new Flier { Place = _all.Count, High = 70 + 22 * (_all.Count * 5 % 6), Speed = Of(cls).Top, Nose = Nose(way) }; f.At = middle - way * (1500 + 140 * i) + side * ((i - 1) * 330) + Vector3.Up * f.High;
            f.Q = new SpaceSquadron(cls, you, 800 + _all.Count) { Since = from, Way = f.Way, Health = t => f.Has(t).Health, Shield = t => f.Has(t).Shield, Fired = t => f.Bursts.Where(b => t >= b.At && t < b.At + 1.4f) }; f.Left.Add((from, 1, 1)); f.Was.Add(f.At); _all.Add(f); s.Wing.All.Add(f.Q);
        }
        Squadrons = _all.Select(f => f.Q).ToArray(); foreach (var f in _all) _prey[f] = (Nearest(f), from + 3); s.Wing.Extra = Fly;
    }
    /// <summary>beside: metres from the ship's middle to the middle of the fight, where the most room is.</summary>
    public static SpaceMadeUpWing Dogfight(SpaceScene s, int ship, float beside, float from, string[] yours, string[] theirs)
    {
        var at = s.Ships[ship].Flight.Place(from) with { Y = 0 }; var way = Enumerable.Range(0, 24).Select(i => Toward(i * Mathf.Tau / 24)).MinBy(d => s.Rocks().Sum(r => Math.Max(0, Ring + r.R - (at + d * beside - r.At with { Y = 0 }).Length())) + s.Ships.Where(o => o.Index != ship).Sum(o => Math.Max(0, 3000 - (at + d * beside - o.Flight.Place(from)).Length()))); return new(s, at + way * beside, -way, from, yours, theirs);
    }
    public Vector3 Middle => _middle;

    Flier Nearest(Flier f, Flier but = null) => _all.Where(o => o.Q.You != f.Q.You && o != but && o.Q.Dead > _now).OrderBy(o => o.At.DistanceTo(f.At) + 700 * _prey.Count(p => p.Key.Q.You == f.Q.You && p.Value.At == o && p.Key != f)).FirstOrDefault() ?? but;

    /// <summary>It goes for one of the others, aims ahead of it, fires when it is in front, and takes another after a while or when the two only circle each other.</summary>
    void Hunt(Flier f, float t)
    {
        if (t >= f.Q.Dead || t < f.Q.Since + Dt / 2) return; var (top, quarter, _, _) = Of(f.Q.Kind.Name); var (prey, until) = _prey[f]; if (prey == null || prey.Q.Dead <= t || t > until) { prey = Nearest(f, prey); _prey[f] = (prey, t + 2.2f + 1.6f * SpaceScene.H(f.Place, (int)(t * 10))); }
        Vector3 goal = _middle; if (prey != null && prey.Q.Dead > t)
        {
            float far = f.At.DistanceTo(prey.At); goal = prey.At + Toward(prey.Nose) * (prey.Speed * Math.Min(0.6f, far / SpaceWing.DotSpeed)); float aims = Math.Abs(Mathf.AngleDifference(f.Nose, Nose(goal - f.At)));
            if (aims < 0.14f && far is > 120 and < GunsReach && t >= f.Next) { f.Next = t + Reload; bool hits = aims < 0.09f; f.Bursts.Add(new(t, Dots, hits ? far : far + 350, hits)); if (hits) { var (_, health, shield) = prey.Left[^1]; const float Bite = 0.2f; if (shield > 0) shield = Math.Max(0, shield - 2 * Bite); else health -= Bite; prey.Left.Add((t + far / SpaceWing.DotSpeed, Math.Max(0, health), shield)); if (health <= 0) prey.Q.Dead = t + far / SpaceWing.DotSpeed; } }
            if (far < 260 && Math.Abs(Mathf.AngleDifference(f.Nose, Nose(prey.At - f.At))) < 1.2f && Math.Cos(prey.Nose - f.Nose) < 0) goal = f.At + (Toward(f.Nose) + new Vector3(MathF.Cos(f.Nose), 0, MathF.Sin(f.Nose)) * (f.Place % 2 == 0 ? 1.5f : -1.5f)) * 600; // head on: past each other
        }
        if ((f.At - _middle with { Y = f.At.Y }).Length() > Ring) goal = _middle; Steer(f, t, goal, top, quarter);
    }

    /// <summary>What it costs to come too near to another of a dogfight.</summary>
    float Crowds(Flier f, Vector3 p, float after)
    {
        if (_prey.Count == 0) return 0; float cost = 0; foreach (var o in _all) if (o != f && o.Q.Dead > _now) { var q = o.At + Toward(o.Nose + o.Rate * after / 2) * (o.Speed * after); float d = new Vector2(p.X - q.X, p.Z - q.Z).Length(); if (d < 150) cost += (150 - d) / 100; } return cost;
    }
}
