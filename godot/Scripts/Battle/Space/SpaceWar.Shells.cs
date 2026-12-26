using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// Shells that have left the barrel belong to nobody (order 162, 80-real-shells): each has one straight line from the mouth of its own barrel, laid out once when it leaves and never touched again, whoever moves meanwhile. What the rules say later only
// tells where on that line it comes to its end. Nothing on the screen bends.
public sealed partial class SpaceWar
{
    /// <summary>The line of one shell: at From in the moment Leaves, Speed metres a second. Ends: when it is gone if no hull stops it; Rock: because a rock does. Over: the units that lay over or under the gun, which it does not strike.</summary>
    internal readonly record struct Line(Vector3 From, Vector3 Speed, float Leaves, float Ends, bool Rock, int[] Over, int Of) { public Vector3 At(float t) => From + Speed * (t - Leaves); }

    const float FadesFor = 0.6f, Ahead = 0.36f, Looks = 0.02f, Runs = 0.6f; // a shell that has met nobody fades in so many seconds; so far the picture may run ahead of the battle (SpaceCommand.Slack); the steps in which it is looked whether a hull stands there; so long a shell flies on over a hull at most, from the box that the rules have to the plates that are drawn (twice that, where there are none)
    /// <summary>For the check, metres: how far a shell was drawn beyond the place where it struck, how far the spot on the hull that burns lies from the end of its line, and how far its line passes the place where the rules let it strike.</summary>
    public readonly List<(float Beyond, float Beside, float Aside, bool Gap, string Says, int Shot)> Straights = new(); internal float Seen { get; set; } = float.NegativeInfinity;

    static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();
    /// <summary>For the check: where every heavy shell is drawn at this moment, and its line.</summary>
    public IEnumerable<(int Shot, Vector3 From, Vector3 Speed, Vector3 Head)> Heads(float t) { foreach (var turn in Now(t)) if (turn.Line is { } l && turn.Shot.Gun == SpaceLog.Gun.Heavy && turn.Rounds[0] is var r && t <= r.Ends) yield return (turn.Shot.N, l.From, l.Speed, r.From + (r.To - r.From) / (r.Lands - r.Leaves) * (t - r.Leaves)); }

    /// <summary>The line of a shell. It leaves the barrel that is drawn and is where the rules have it when it reaches the place the gunner aimed at, at the height of the hull he aimed at.</summary>
    Line Lay(SpaceLog.Shot s, SpaceGuns.Gun gun, out Vector3 muzzle, out Vector3 way)
    {
        var (start, speed, since, gone) = s.Way.Value; bool seen = s.From >= 0, pulse = s.Gun == SpaceLog.Gun.Pulse; way = speed.Normalized(); var from = start; muzzle = default; int[] over = [];
        if (seen)
        {
            var at = _f[s.From].Pose(s.Fired); muzzle = gun.Muzzle(gun.Turn(at.Basis.Transposed() * way)); from = at * muzzle + way.Cross(Vector3.Up) * (pulse ? 0 : gun.Apart * (s.Barrel.Of - (s.Barrel.All - 1) * 0.5f)); var here = at.Origin; float half = (_ships[s.From].Length + _ships[s.From].Width) / 2;
            over = Enumerable.Range(0, _f.Length).Where(i => i == s.From || i != s.At && _f[i].There(s.Fired) && _f[i].Place(s.Fired).DistanceTo(here) < half + (_ships[i].Length + _ships[i].Width) / 2 && (Inside(i, s.Fired, start, 0) || Across(s.From, i, s.Fired))).ToArray();
        }
        // it goes for the height of whomever it will strike if they all fly on as they do now: with nobody but the ship it was meant for in mind, one shell in four flew hundreds of metres over or under the hull that burned
        var (first, when) = pulse ? (-1, 0) : First(new Line(start, speed, since, gone, false, over, s.From));
        float there = pulse ? s.Fired : first >= 0 ? Math.Max(when, since + 0.05f) : Math.Clamp(s.To.DistanceTo(start) / Math.Max(1, speed.Length()), 0.1f, Math.Max(0.1f, gone - since)) + since; var to = pulse ? start + way * start.DistanceTo(s.To) : start + speed * (there - since); to.Y = High(first >= 0 ? first : s.At, there, to, way);
        // the rules know all rocks beforehand: whether one ends the way of this shell stands fast when it leaves
        var last = start + speed * (gone - since); bool rock = !pulse && _rocks.Any(r => new Vector2(last.X, last.Z).DistanceTo(r.At) < r.R + 0.3f * speed.Length() * _tick);
        // the barrel that is drawn is not quite where the rules have it, and the line makes up for that until it is there. If nobody will be struck there it takes a third of the shell's whole way for it at least: else the line would lead ever farther
        // away behind a near target, up past the camera
        float meets = first >= 0 ? there : Math.Max(there, since + (gone - since) / 3); if (!pulse && meets > there) to += speed * (meets - there);
        return new Line(from, pulse ? (to - from) / 0.01f : (to - from) / (meets - since), s.Fired, Math.Max(gone, s.Fired), rock, over, s.From);
    }

    /// <summary>Whom a shell will strike if everybody flies on as they do now, and when: the first hull on its way; -1: nobody.</summary>
    (int Unit, float When) First(Line rules)
    {
        int first = -1; float when = rules.Ends, fast = Math.Max(1, rules.Speed.Length()); var way = rules.Speed / fast; for (int i = 0; i < _f.Length; i++)
        {
            float t = rules.Leaves, wide = (_ships[i].Length + _ships[i].Width) / 2, takes = wide / fast; for (int n = 0; n < 3; n++) t = rules.Leaves + Math.Max(0, (_f[i].Place(t) - rules.From).Dot(way) / fast);
            if (t - takes > when || !Stops(rules, i, t) || Flat(_f[i].Place(t) - rules.At(t)) > wide) continue;
            // where it is nearest to the ship: the ship as it lies there, and the way past it as somebody aboard sees it
            var pose = _f[i].Pose(t); var back = pose.Basis.Orthonormalized().Transposed(); var at = back * (rules.At(t) - pose.Origin); var goes = back * (rules.Speed - (_f[i].Place(t + 0.1f) - pose.Origin) / 0.1f); float into = float.NegativeInfinity, outOf = float.PositiveInfinity;
            foreach (var (p, v, half) in new[] { (at.X, goes.X, _ships[i].Width / 2), (at.Z, goes.Z, _ships[i].Length / 2) }) { float slow = Math.Abs(v) < 0.01f ? 0.01f : v, a = (-half - p) / slow, b = (half - p) / slow; into = Math.Max(into, Math.Min(a, b)); outOf = Math.Min(outOf, Math.Max(a, b)); }
            if (into < outOf && t + outOf > rules.Leaves && Math.Max(rules.Leaves, t + into) is var strikes && strikes < when) { first = i; when = strikes; }
        }
        return (first, when);
    }

    /// <summary>How high the hull of a unit is at a place, for a shell that comes this way.</summary>
    float High(int unit, float t, Vector3 to, Vector3 way)
    {
        if (unit < 0) return 0; var foe = _f[unit].Pose(t); if (Craft(unit)) return foe.Origin.Y; var k = _k[unit]; var back = foe.Basis.Inverse(); var into = back * (to - foe.Origin); var d = back * way; return (foe * (k.Meets(into - d * 60, d) ?? k.Strike(Math.Clamp(into.Z, -k.Length * 0.45f, k.Length * 0.45f), -d, true))).Y;
    }

    /// <summary>Whether a place of the field lies on a unit, in the box the rules give it.</summary>
    bool Inside(int i, float t, Vector3 p, float air) { var at = _f[i].Pose(t); var q = at.Basis.Orthonormalized().Transposed() * (p - at.Origin); return Math.Abs(q.X) < _ships[i].Width / 2 + air && Math.Abs(q.Z) < _ships[i].Length / 2 + air; }
    /// <summary>Whether two ships lie over one another: whether one has a place of its middle line, or a corner, on the other.</summary>
    bool Across(int a, int b, float t)
    {
        bool On(int of, int under) { var at = _f[of].Pose(t); float l = _ships[of].Length / 2, w = _ships[of].Width / 2; for (int n = -4; n <= 4; n++) for (int m = -1; m <= 1; m++) if (Inside(under, t, at * new Vector3(m * w, 0, n * l / 4), 0)) return true; return false; } return On(a, b) || On(b, a);
    }

    /// <summary>One shell of a heavy or a pulse gun.</summary>
    Turn Straight(SpaceLog.Shot s, Turn old, float now)
    {
        bool pulse = s.Gun == SpaceLog.Gun.Pulse; var gun = Gun(s); float size = s.From >= 0 ? gun.Size : 1; var muzzle = old?.Muzzle ?? default; var way = old?.Way ?? default; var line = old?.Line ?? Lay(s, gun, out muzzle, out way); int seed = s.N * 17 + 3; Round round;
        if (old != null && s.Met != null && old.Rounds[0].Strikes) round = old.Rounds[0]; // it has struck: that stands
        else if (s.Met == null)
        {
            if (pulse) round = new Round(line.From, line.At(s.Fired + 0.01f), default, s.Fired, s.Fired, s.Fired, false, seed);
            else
            {
                // the picture runs a little ahead of the battle: a hull that stands in its way there stops it until the battle has said what it does
                float stops = line.Ends; bool held = line.Rock; for (float t = now; s.End == SpaceLog.End.Flying && now >= 0 && t < Math.Min(line.Ends, now + Ahead); t += Looks) if (t > s.Fired && Stands(line, t)) { stops = t; held = true; break; }
                stops = Math.Max(stops, s.Fired + 0.05f); round = new Round(line.From, line.At(stops), default, s.Fired, stops, held || line.Ends <= s.Fired ? stops : stops + FadesFor, false, seed, Fades: !held);
            }
        }
        else
        {
            float lands = Math.Max(s.Lands, s.Fired + (pulse ? 0 : 0.01f)); var at = pulse ? s.Met.Value : line.At(lands); bool strikes = true, deep = false; Vector3 local = default, off = default; int stone = -1;
            if (s.End == SpaceLog.End.Rock) { if (!pulse) (at, lands, stone) = OnStone(line, lands, seed, size); }
            else if (Craft(s.At)) strikes = Known(s.At, lands);
            else
            {
                // the rules stop it at the box of the hull: it flies on along its line to the hull that is drawn
                var k = _k[s.At]; var foe = _f[s.At].Pose(lands); var back = foe.Basis.Inverse(); var into = back * (at - foe.Origin); var d = back * way; bool gap = false;
                if (k.Meets(into - d * 60, d) is { } plate && (plate - into).Dot(d) < Math.Max(k.Size.X * 1.5f, 200))
                {
                    local = plate; float runs = Runs * line.Speed.Length(); if ((plate - into).Dot(d) > runs) { var deck = into + d * runs; deck = k.Above(deck.X, deck.Z); if (deck.Y != 0) local = deck; } // a long way over the deck of a giant: it comes down on it
                }
                else { gap = true; var (x, z) = (0.5f * k.Size.X, 0.5f * k.Length); float through = Math.Min(d.X == 0 ? 1e6f : (MathF.Sign(d.X) * x - into.X) / d.X, d.Z == 0 ? 1e6f : (MathF.Sign(d.Z) * z - into.Z) / d.Z); /* it flies through a gap of the model: the plate nearest to the middle of its way through the box */ local = k.Strike((into + d * Math.Max(0, through) / 2).Z, -d); }
                var spot = foe * local; float fast = line.Speed.Length(); if (pulse) at = spot; else { lands = Math.Clamp(lands + (spot - at).Dot(line.Speed) / (fast * fast), s.Fired + 0.02f, lands + 2 * Runs); at = line.At(lands); } strikes = Known(s.At, s.Lands);
                deep = !strikes && !pulse && _gas.Any(g => g.At.DistanceTo(new Vector2(at.X, at.Z)) < g.R); if (!pulse) Straights.Add(((Math.Min(Seen, old?.Rounds[0].Ends ?? Seen) - lands) * fast, (_f[s.At].Pose(lands) * local).DistanceTo(at), Math.Abs((s.Met.Value - line.From).Dot(way.Cross(Vector3.Up)) - (at - line.From).Dot(way.Cross(Vector3.Up))), gap, $"{_k[s.At].Name}, {(_f[s.At].Pose(lands) * local - at).Y:0} m higher, {Flat(_f[s.At].Pose(lands) * local - at):0} m on the field, hull at {_f[s.At].Pose(lands).Origin.Y:0}, meant for {s.At}, at {lands:0.0} s", s.N));
            }
            round = new Round(line.From, at, local, s.Fired, lands, lands, strikes, seed, deep, off, stone); if (strikes && s.Glances(0)) round = round with { Off = Thrown(_f[s.At].Pose(lands).Basis, round) };
        }
        float until = Math.Max(round.Lands + (pulse ? 3 : round.Strikes ? 6.5f : 4), s.End == SpaceLog.End.Rock ? round.Ends + RockLasts : 0); _longest = Math.Max(_longest, until - s.Fired); return new Turn(s, muzzle, way, [round], until) { Size = size, Line = line };
    }

    /// <summary>Whether this unit stops this shell when it comes in its way: not one that lay over or under the gun, no squadron of its own side (they fly over and under it), but also a hulk that burns in one piece. rule: m7-space-battle §12.15</summary>
    bool Stops(Line line, int i, float t) => !line.Over.Contains(i) && !(Craft(i) && line.Of >= 0 && _ships[i].Hand == _ships[line.Of].Hand) && (Dies[i] is { } die && t >= die.At ? t < die.Bursts : _f[i].There(t) && t < _f[i].Dead);

    /// <summary>Whether a hull stands where this shell is at that moment.</summary>
    bool Stands(Line line, float t)
    {
        var p = line.At(t); for (int i = 0; i < _f.Length; i++) { float reach = (_ships[i].Length + _ships[i].Width) / 2; if (!Stops(line, i, t)) continue; var q = _f[i].Place(t); if (Math.Abs(q.X - p.X) < reach && Math.Abs(q.Z - p.Z) < reach && Inside(i, t, p, 0)) return true; } return false;
    }

    /// <summary>A shell that a rock takes ends on the stone that is drawn, where its line meets it, and leaves its mark there.</summary>
    (Vector3 At, float Lands, int Stone) OnStone(Line line, float lands, int seed, float size)
    {
        const float Before = 150, Behind = 600; float fast = line.Speed.Length(); var way = line.Speed / fast; var from = line.At(lands) - way * Math.Min(Before, fast * (lands - line.Leaves)); if (_stones?.Meets(from, way, Before + Behind) is not var (far, stone, face)) return (line.At(lands), lands, -1);
        var at = from + way * far; lands = line.Leaves + (at - line.From).Length() / fast; SpaceScars.Add(Scars, lands, stone, at, face, way, ScarWide * _stones.Wider(stone) * MathF.Sqrt(size) * (0.75f + 0.5f * H(seed, 7))); return (at, lands, stone);
    }
}
