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

    const float FadesFor = 0.6f, Ahead = 0.36f, Runs = 0.6f; // a shell that has met nobody fades in so many seconds; so far the picture may run ahead of the battle (SpaceCommand.Slack); so long a shell flies on over a hull at most, from the box that the rules have to the plates that are drawn (twice that, where there are none)
    /// <summary>For the check, metres: how far a shell was drawn beyond the place where it struck, how far the spot on the hull that burns lies from the end of its line, and how far its line passes the place where the rules let it strike.</summary>
    public readonly List<(float Beyond, float Beside, float Aside, bool Gap, string Says, int Shot)> Straights = new(); internal float Seen { get; set; } = float.NegativeInfinity;

    static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();
    /// <summary>For the check: where every heavy shell is drawn at this moment, and its line.</summary>
    public IEnumerable<(int Shot, Vector3 From, Vector3 Speed, Vector3 Head)> Heads(float t) { foreach (var turn in Now(t)) if (turn.Line is { } l && turn.Shot.Gun == SpaceLog.Gun.Heavy && turn.Rounds[0] is var r && t <= r.Ends) yield return (turn.Shot.N, l.From, l.Speed, r.From + (r.To - r.From) / (r.Lands - r.Leaves) * (t - r.Leaves)); }

    /// <summary>The line of a shell. It leaves the barrel that is drawn, and it is where the rules have it, and as high as the hull there, when it reaches whomever it will strike, or the place the gunner aimed at.</summary>
    Line Lay(SpaceLog.Shot s, SpaceGuns.Gun gun, out Vector3 muzzle, out Vector3 way)
    {
        var (start, speed, since, gone) = s.Way.Value; bool seen = s.From >= 0, pulse = s.Gun == SpaceLog.Gun.Pulse; way = speed.Normalized(); var from = start; muzzle = default; int[] over = [];
        if (seen)
        {
            var at = _f[s.From].Pose(s.Fired); muzzle = gun.Muzzle(gun.Turn(at.Basis.Transposed() * way)); from = at * muzzle + way.Cross(Vector3.Up) * (pulse ? 0 : gun.Apart * (s.Barrel.Of - (s.Barrel.All - 1) * 0.5f)); var here = at.Origin; float half = (Long(s.From) + Wide(s.From)) / 2;
            over = Enumerable.Range(0, _f.Length).Where(i => i == s.From || i != s.At && _f[i].There(s.Fired) && _f[i].Place(s.Fired).DistanceTo(here) < half + (Long(i) + Wide(i)) / 2 && (Inside(i, s.Fired, start, 0) || Across(s.From, i, s.Fired))).ToArray();
        }
        // it goes for the height of whomever it will strike if they all fly on as they do now: with nobody but the ship it was meant for in mind, one shell in four flew hundreds of metres over or under the hull that burned
        var (first, when) = pulse ? (-1, 0) : First(new Line(start, speed, since, gone, false, over, s.From), since, gone); if (when < since + 0.3f) first = -1; // a hull right before the muzzle: nothing to make up for on so short a way
        float there = pulse ? s.Fired : first >= 0 ? when : Math.Clamp(s.To.DistanceTo(start) / Math.Max(1, speed.Length()), 0.1f, Math.Max(0.1f, gone - since)) + since; var to = pulse ? start + way * start.DistanceTo(s.To) : start + speed * (there - since); to.Y = High(first >= 0 ? first : s.At, there, to, way, speed.Length());
        // the rules know all rocks beforehand: whether one ends the way of this shell stands fast when it leaves
        var last = start + speed * (gone - since); bool rock = !pulse && _rocks.Any(r => new Vector2(last.X, last.Z).DistanceTo(r.At) < r.R + 0.3f * speed.Length() * _tick);
        // the barrel that is drawn is not quite where the rules have it, and the line makes up for that until it is there. If nobody will be struck there it takes a third of the shell's whole way for it at least: else the line would lead ever farther
        // away behind a near target, up past the camera
        float meets = first >= 0 ? there : Math.Max(there, since + (gone - since) / 3); if (!pulse) to += speed * (meets - there);
        var line = new Line(from, pulse ? (to - from) / 0.01f : (to - from) / (meets - since), s.Fired, Math.Max(gone, s.Fired), rock, over, s.From); return rock ? Onto(line, there) : line;
    }

    /// <summary>Whom a shell will strike between two moments if everybody flies on as they do now, and when: the first hull on its way; -1: nobody.</summary>
    (int Unit, float When) First(Line line, float from, float until)
    {
        if (until <= from) return (-1, until); // the battle is ahead of the picture, and this shell has not left its barrel there yet
        int first = -1; float when = until, fast = Math.Max(1, line.Speed.Length()); var way = line.Speed / fast; for (int i = 0; i < _f.Length; i++)
        {
            float t = from, wide = (Long(i) + Wide(i)) / 2, takes = wide / fast; for (int n = 0; n < 3; n++) t = Math.Clamp(line.Leaves + (_f[i].Flat(t) - line.From).Dot(way) / fast, from, until);
            if (t - takes > when || !Stops(line, i, t) || Flat(_f[i].Flat(t) - line.At(t)) > wide) continue;
            // where it is nearest to the ship: the ship as it lies there, and the way past it as somebody aboard sees it
            var here = _f[i].Flat(t); var back = new Basis(Vector3.Up, Mathf.DegToRad(_f[i].Nose(t))); var at = back * (line.At(t) - here); var goes = back * (line.Speed - (_f[i].Flat(t + 0.1f) - here) / 0.1f); float into = float.NegativeInfinity, outOf = float.PositiveInfinity;
            foreach (var (p, v, half) in new[] { (at.X, goes.X, Wide(i) / 2), (at.Z, goes.Z, Long(i) / 2) }) { float slow = Math.Abs(v) < 0.01f ? 0.01f : v, a = (-half - p) / slow, b = (half - p) / slow; into = Math.Max(into, Math.Min(a, b)); outOf = Math.Min(outOf, Math.Max(a, b)); }
            if (into < outOf && t + outOf > from && Math.Max(from, t + into) is var strikes && strikes < when) { first = i; when = strikes; }
        }
        return (first, when);
    }

    /// <summary>How high the hull of a unit is at a place, for a shell that comes this way.</summary>
    float High(int unit, float t, Vector3 to, Vector3 way, float fast)
    {
        if (unit < 0) return 0; var foe = _f[unit].Soon(t); if (Craft(unit)) return foe.Origin.Y; var k = _k[unit]; var back = foe.Basis.Inverse(); var into = back * (to - foe.Origin); var d = back * way; return (foe * On(unit, into, d, Runs * fast).Local).Y;
    }

    /// <summary>The box in which the rules strike a unit: as long and as wide as it is drawn. rule: m7-space-battle §6.1 (order 217)</summary>
    float Long(int i) => _ships[i].Length * _f[i].Scale;
    float Wide(int i) => _ships[i].Width * _f[i].Scale;

    /// <summary>Whether a place of the field lies on a unit, in the box the rules give it.</summary>
    bool Inside(int i, float t, Vector3 p, float air) { var at = _f[i].Pose(t); var q = at.Basis.Orthonormalized().Transposed() * (p - at.Origin); return Math.Abs(q.X) < Wide(i) / 2 + air && Math.Abs(q.Z) < Long(i) / 2 + air; }
    /// <summary>Whether two ships lie over one another: whether one has a place of its middle line, or a corner, on the other.</summary>
    bool Across(int a, int b, float t)
    {
        bool On(int of, int under) { var at = _f[of].Pose(t); float l = _ships[of].Length / 2, w = _ships[of].Width / 2; for (int n = -4; n <= 4; n++) for (int m = -1; m <= 1; m++) if (Inside(under, t, at * new Vector3(m * w, 0, n * l / 4), 0)) return true; return false; } return On(a, b) || On(b, a);
    }

    /// <summary>One shell of a heavy or a pulse gun.</summary>
    Turn Straight(SpaceLog.Shot s, Turn old, float now)
    {
        bool pulse = s.Gun == SpaceLog.Gun.Pulse; var gun = Gun(s); float size = s.From >= 0 ? gun.Size : 1; var muzzle = old?.Muzzle ?? default; var way = old?.Way ?? default; var line = old?.Line ?? Lay(s, gun, out muzzle, out way); int seed = s.N * 17 + 3; Round round;
        if (old != null && s.Met != null && (old.Rounds[0].Strikes || old.Rounds[0].Own)) round = old.Rounds[0]; // it has struck: that stands
        else if (s.Met == null)
        {
            if (pulse) round = new Round(line.From, line.At(s.Fired + 0.01f), default, s.Fired, s.Fired, s.Fired, false, seed);
            else
            {
                // the picture runs a little ahead of the battle: a hull that stands in its way there stops it until the battle has said what it does
                float stops = line.Ends, from = Math.Max(now, s.Fired + 0.01f), looks = Math.Min(line.Ends, now + Ahead); bool held = line.Rock;
                if (s.End == SpaceLog.End.Flying && now >= 0 && First(line, from, looks) is (>= 0 and var hull, var meets))
                {
                    // at the plate where it will burn, not at the edge of the box: a plate may stand up to 60 m before that, and far behind it a shell would wait in the empty air. What is drawn already stands
                    stops = Craft(hull) ? meets : Plate(line, hull, meets, way).Lands; held = true; if (old != null) stops = Math.Max(stops, Math.Min(Seen, old.Rounds[0].Ends));
                }
                stops = Math.Max(stops, s.Fired + 0.05f); round = new Round(line.From, line.At(stops), default, s.Fired, stops, held || line.Ends <= s.Fired ? stops : stops + FadesFor, false, seed, Fades: !held);
            }
        }
        else
        {
            float lands = Math.Max(s.Lands, s.Fired + (pulse ? 0 : 0.01f)); var at = pulse ? s.Met.Value : line.At(lands); bool strikes = true, deep = false, own = s.End == SpaceLog.End.Own; Vector3 local = default, off = default; Blow blow = null;
            if (s.End == SpaceLog.End.Rock) { if (!pulse) (at, lands, blow) = OnStone(line, lands, seed, size); }
            else if (Craft(s.At)) strikes = Known(s.At, lands);
            else
            {
                bool gap; float fast = line.Speed.Length(); (local, var spot, lands, gap) = Plate(line, s.At, lands, way, pulse ? at : null); at = pulse ? spot : line.At(lands); strikes = !own && Known(s.At, s.Lands);
                deep = !strikes && !own && !pulse && _gas.Any(g => g.At.DistanceTo(new Vector2(at.X, at.Z)) < g.R); if (!pulse) Straights.Add(((Math.Min(Seen, old?.Rounds[0].Ends ?? Seen) - lands) * fast, (_f[s.At].Pose(lands) * local).DistanceTo(at), Math.Abs((s.Met.Value - line.From).Dot(way.Cross(Vector3.Up)) - (at - line.From).Dot(way.Cross(Vector3.Up))), gap, $"{_k[s.At].Name}, {(_f[s.At].Pose(lands) * local - at).Y:0} m higher, {Flat(_f[s.At].Pose(lands) * local - at):0} m on the field, hull at {_f[s.At].Pose(lands).Origin.Y:0}, meant for {s.At}, at {lands:0.0} s", s.N));
            }
            round = new Round(line.From, at, local, s.Fired, lands, lands, strikes, seed, deep, off, blow, Own: own); /* Paul, 2026-12-26 20:44: no hit is shown on a friend. rule: m7-space-battle §12.17 */ if (strikes && s.Glances(0)) round = round with { Off = Thrown(_f[s.At].Pose(lands).Basis, round) };
        }
        float until = Math.Max(round.Lands + (pulse ? 3 : round.Strikes ? 6.5f : 4), s.End == SpaceLog.End.Rock ? round.Ends + RockLasts : 0); _longest = Math.Max(_longest, until - s.Fired); return new Turn(s, muzzle, way, [round], until) { Size = size, Line = line };
    }

    /// <summary>The plate for a line that comes into the box of a hull at this place, in the ship's own axes: what a shell is laid on when it leaves its barrel and what it strikes when it is there are the same. d: its way in those axes, as long as one metre of the field (longer than one: the ship is drawn smaller than its model). runs: so many metres of the field it flies on over a deck at most.</summary>
    (Vector3 Local, bool Gap) On(int unit, Vector3 into, Vector3 d, float runs)
    {
        var k = _k[unit]; float one = d.LengthSquared(); // (plate - into).Dot(d) / one: metres of the field
        if (k.Meets(into - d * 60, d) is { } plate && (plate - into).Dot(d) / one is var far && far * d.Length() < Math.Max(k.Size.X * 1.5f, 200))
        {
            if (far > runs) { var deck = into + d * runs; deck = k.Above(deck.X, deck.Z); if (deck.Y != 0) return (deck, false); } // a long way over the deck of a giant: it comes down on it
            return (plate, false);
        }
        var (x, z) = (0.5f * k.Size.X, 0.5f * k.Length); float through = Math.Min(d.X == 0 ? 1e6f : (MathF.Sign(d.X) * x - into.X) / d.X, d.Z == 0 ? 1e6f : (MathF.Sign(d.Z) * z - into.Z) / d.Z); /* the plate nearest to the middle of its way through the box */ return (k.Strike((into + d * Math.Max(0, through) / 2).Z, -d), true);
    }

    /// <summary>The rules stop a shell at the box of a hull, at this moment: it flies on along its line to the hull that is drawn. The plate, in the ship's own axes and in the field, when it is there, and whether it flew through a gap of the model.</summary>
    (Vector3 Local, Vector3 Spot, float Lands, bool Gap) Plate(Line line, int unit, float lands, Vector3 way, Vector3? pulse = null)
    {
        var k = _k[unit]; var at = pulse ?? line.At(lands); var foe = _f[unit].Pose(lands); var back = foe.Basis.Inverse(); var into = back * (at - foe.Origin); var d = back * way; bool gap; Vector3 local; float fast = line.Speed.Length();
        (local, gap) = On(unit, into, d, Runs * fast);
        var spot = foe * local; return (local, spot, pulse != null ? lands : Math.Clamp(lands + (spot - at).Dot(line.Speed) / (fast * fast), line.Leaves + 0.02f, lands + 2 * Runs), gap);
    }

    /// <summary>Whether this unit stops this shell when it comes in its way: not one that lay over or under the gun, no squadron of its own side (they fly over and under it), and no ship of its own side either as long as that is whole (order 169: it flies through), but also a hulk that burns in one piece. Whoever fired unseen is no friend of the Hand. rule: m7-space-battle §12.15, §12.17</summary>
    bool Stops(Line line, int i, float t) => !line.Over.Contains(i) && !(_ships[i].Hand == (line.Of >= 0 && _ships[line.Of].Hand) && (Craft(i) || !_friendsStop && !(Dies[i] is { } dead && t >= dead.At))) && (Dies[i] is { } die && t >= die.At ? t < die.Bursts : _f[i].There(t) && t < _f[i].Dead);
}
