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

    const float FadesFor = 0.6f, Ahead = 0.36f, Looks = 0.02f; // a shell that has met nobody fades in so many seconds; so far the picture may run ahead of the battle (SpaceCommand.Slack); the steps in which it is looked whether a hull stands there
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
        float there = pulse ? s.Fired : Math.Clamp(s.To.DistanceTo(start) / Math.Max(1, speed.Length()), 0.1f, Math.Max(0.1f, gone - since)) + since; var to = pulse ? start + way * start.DistanceTo(s.To) : start + speed * (there - since); to.Y = High(s, there, to, way);
        // the rules know all rocks beforehand: whether one ends the way of this shell stands fast when it leaves
        var last = start + speed * (gone - since); bool rock = !pulse && _rocks.Any(r => new Vector2(last.X, last.Z).DistanceTo(r.At) < r.R + 0.3f * speed.Length() * _tick);
        return new Line(from, pulse ? (to - from) / 0.01f : (to - from) / (there - since), s.Fired, Math.Max(gone, s.Fired), rock, over, s.From);
    }

    /// <summary>How high the hull is at the place that is aimed at.</summary>
    float High(SpaceLog.Shot s, float t, Vector3 to, Vector3 way)
    {
        if (s.At < 0) return 0; var foe = _f[s.At].Pose(t); if (Craft(s.At)) return foe.Origin.Y; var k = _k[s.At]; float z = Math.Clamp((foe.Basis.Inverse() * (to - foe.Origin)).Z, -k.Length * 0.45f, k.Length * 0.45f); return (foe * k.Strike(z, foe.Basis.Inverse() * -way, true)).Y;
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
                if (k.Meets(into - d * 60, d) is { } plate && (plate - into).Dot(d) < Math.Max(k.Size.X * 1.5f, 200)) local = plate;
                else { gap = true; var (x, z) = (0.5f * k.Size.X, 0.5f * k.Length); float through = Math.Min(d.X == 0 ? 1e6f : (MathF.Sign(d.X) * x - into.X) / d.X, d.Z == 0 ? 1e6f : (MathF.Sign(d.Z) * z - into.Z) / d.Z); /* it flies through a gap of the model: the plate nearest to the middle of its way through the box */ local = k.Strike((into + d * Math.Max(0, through) / 2).Z, -d); }
                var spot = foe * local; float fast = line.Speed.Length(); if (pulse) at = spot; else { lands = Math.Clamp(lands + (spot - at).Dot(line.Speed) / (fast * fast), s.Fired + 0.02f, lands + 0.6f); at = line.At(lands); } strikes = Known(s.At, s.Lands);
                deep = !strikes && !pulse && _gas.Any(g => g.At.DistanceTo(new Vector2(at.X, at.Z)) < g.R); if (!pulse) Straights.Add(((Math.Min(Seen, old?.Rounds[0].Ends ?? Seen) - lands) * fast, (_f[s.At].Pose(lands) * local).DistanceTo(at), Math.Abs((s.Met.Value - line.From).Dot(way.Cross(Vector3.Up)) - (at - line.From).Dot(way.Cross(Vector3.Up))), gap, $"{_k[s.At].Name}, {(_f[s.At].Pose(lands) * local - at).Y:0} m higher, {Flat(_f[s.At].Pose(lands) * local - at):0} m on the field, hull at {_f[s.At].Pose(lands).Origin.Y:0}, meant for {s.At}, at {lands:0.0} s", s.N));
            }
            round = new Round(line.From, at, local, s.Fired, lands, lands, strikes, seed, deep, off, stone); if (strikes && s.Glances(0)) round = round with { Off = Thrown(_f[s.At].Pose(lands).Basis, round) };
        }
        float until = Math.Max(round.Lands + (pulse ? 3 : round.Strikes ? 6.5f : 4), s.End == SpaceLog.End.Rock ? round.Ends + RockLasts : 0); _longest = Math.Max(_longest, until - s.Fired); return new Turn(s, muzzle, way, [round], until) { Size = size, Line = line };
    }

    /// <summary>Whether a hull stands where this shell is at that moment.</summary>
    bool Stands(Line line, float t)
    {
        var p = line.At(t); for (int i = 0; i < _f.Length; i++) { float reach = (_ships[i].Length + _ships[i].Width) / 2; if (line.Over.Contains(i) || Craft(i) && line.Of >= 0 && _ships[i].Hand == _ships[line.Of].Hand /* own squadrons fly over and under it */ || !(Dies[i] is { } die && t >= die.At ? t < die.Bursts : _f[i].There(t) && t < _f[i].Dead) /* a hulk that burns in one piece stops shells too. rule: m7-space-battle §12.15 */) continue; var q = _f[i].Place(t); if (Math.Abs(q.X - p.X) < reach && Math.Abs(q.Z - p.Z) < reach && Inside(i, t, p, 0)) return true; } return false;
    }

    /// <summary>A shell that a rock takes ends on the stone that is drawn, where its line meets it, and leaves its mark there.</summary>
    (Vector3 At, float Lands, int Stone) OnStone(Line line, float lands, int seed, float size)
    {
        const float Before = 150, Behind = 600; float fast = line.Speed.Length(); var way = line.Speed / fast; var from = line.At(lands) - way * Math.Min(Before, fast * (lands - line.Leaves)); if (_stones?.Meets(from, way, Before + Behind) is not var (far, stone, face)) return (line.At(lands), lands, -1);
        var at = from + way * far; lands = line.Leaves + (at - line.From).Length() / fast; SpaceScars.Add(Scars, lands, stone, at, face, way, ScarWide * _stones.Wider(stone) * MathF.Sqrt(size) * (0.75f + 0.5f * H(seed, 7))); return (at, lands, stone);
    }
}
