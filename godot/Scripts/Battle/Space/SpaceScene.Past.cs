using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

// How it looks when a shell of a heavy gun passes a ship of its own side. Shells fly through friends, no harm, nothing shows (order 169, rule: m7-space-battle §12.17). Paul, 2026-12-27 07:31, on "Show your cannon shells over the deck when they pass your own ship?": "Yes, over the deck" (order 191).
// Before that it was chance: over the deck, or gone in the hull and out again. Only heavy guns; the small guns and the pulse guns are drawn as they always were.
public partial class SpaceScene
{
    const float Air = 14, Slope = 120; // metres between the shell and the highest mast; and how long before and behind the friend it takes to get there
    /// <summary>For the check: how high every heavy shell is drawn over its line in this picture, how much smaller for it, whether a friend lies there, whether it is drawn over that one, and whether it is right at its gun or at its end, or the gun lies over or under the friend.</summary>
    public List<(int Shot, float Up, float Near, bool On, bool Over, bool Ends, bool AsItIs)> Lifted;

    /// <summary>The ships of its own side a line passes right now: from where to where they hide it from the camera, and how far up it is drawn there.</summary>
    readonly List<(float From, float Until, float Up)> _passed = new(); float _passes, _leaves; // _leaves: where the line leaves the ship that fired; nothing is lifted before that
    readonly List<int> _asItIs = new(); // the friends that lie over or under the gun itself

    /// <summary>Looks for them. After that <see cref="Raised"/> knows how high the line is drawn at any place. A friend counts where it lies at this moment, for the shell is only drawn near it when it is there.</summary>
    void Passes(SpaceLog.Shot shot, Vector3 from, Vector3 d, float far, float t)
    {
        _passed.Clear(); _asItIs.Clear(); _passes = far; _leaves = 0; if (shot.From < 0 || _log.IsCraft(shot.From)) return; var gun = Ships[shot.From]; var flat = new Vector2(d.X, d.Z).Normalized(); float own = -1;
        foreach (var s in Ships)
        {
            if (s.Index < 0 || s == gun || s.Index == shot.At || s.You != gun.You || !s.Node.Visible || !s.Flight.There(t)) continue; var pose = s.Flight.Pose(t); var to = pose.Origin - from; float near = to.X * flat.X + to.Z * flat.Y, wide = (s.Kind.Size.X + s.Kind.Length) / 2 * s.Flight.Scale;
            if (near < -wide || near > far + wide || Math.Abs(to.X * flat.Y - to.Z * flat.X) > wide) continue; var (a, b) = Cuts(s, pose, from, d); a = Math.Max(a, 0); b = Math.Min(b, far); if (a >= b) continue;
            // a gun that lay over or under the friend when it fired: its shell comes out from there as it is, all the way. Asked once for good: a friend that comes out from under the gun meanwhile must not push the shell up through its deck
            if (own < 0) own = Math.Max(0, Cuts(gun, gun.Flight.Pose(shot.Fired), from, d).Until); var (then, gone) = Cuts(s, s.Flight.Pose(shot.Fired), from, d); if (then < gone && gone > 0 && then <= own) { _asItIs.Add(s.Index); continue; } _leaves = own;
            // how far its deck and its keel are from the line, lean and all
            var x = pose.Basis; float half = (Math.Abs(x.X.Y) * s.Kind.Size.X + Math.Abs(x.Y.Y) * s.Kind.Size.Y + Math.Abs(x.Z.Y) * s.Kind.Length) / 2, high = pose.Origin.Y - (from.Y + d.Y * (a + b) / 2), up = high + half + Air; if (up <= 0) continue;
            // seen aslant the ship hides more of the line than what lies under it: the same line as the eye sees it, once at the height of the deck and once at that of the keel
            foreach (float h in (Span<float>)[high + half, high - half]) { var f = Lift(from, h); var e = Lift(from + d * far, h) - f; float k = e.Length() / far; if (k < 1e-3f) continue; var (c, g) = Cuts(s, pose, f, e / (k * far)); if (c >= g) continue; a = Math.Min(a, c / k); b = Math.Max(b, g / k); }
            _passed.Add((Math.Max(a, own), Math.Min(b, far), up));
        }
    }

    /// <summary>Where on a line it comes into the box of a ship, on the field, and where it leaves it.</summary>
    static (float From, float Until) Cuts(SpaceShip s, Transform3D pose, Vector3 from, Vector3 d)
    {
        var back = pose.Basis.Orthonormalized().Transposed(); var p = back * (from - pose.Origin); var v = back * d; var (a, b) = Side(p.X, v.X, s.Kind.Size.X / 2 * s.Flight.Scale); var (c, e) = Side(p.Z, v.Z, s.Kind.Length / 2 * s.Flight.Scale); return (Math.Max(a, c), Math.Min(b, e));
        static (float, float) Side(float at, float goes, float half) { float slow = Math.Abs(goes) < 1e-4f ? 1e-4f : goes, x = (-half - at) / slow, y = (half - at) / slow; return (Math.Min(x, y), Math.Max(x, y)); }
    }

    /// <summary>How far up a place on such a line is drawn: only from just before a friend to just behind it. At its own gun, and at whom it strikes, it is where it is.</summary>
    float Raised(float along)
    {
        float most = 0; foreach (var (from, until, up) in _passed) { float k = up * Soft(Math.Max(from - Slope, _leaves), from, along) * (1 - Soft(until, until + Slope, along)) * (1 - Soft(_passes - Slope / 2, _passes, along)); most = Math.Max(most, k); }
        return most;
    }

    /// <summary>The same place in the picture, but so many metres higher: moved along the line of sight. So whatever is drawn stays on the same straight line for the eye, and only what hides it changes.</summary>
    Vector3 Lift(Vector3 p, float up) => up == 0 ? p : p + (Cam.GlobalPosition - p) * (1 - Nearer(p, up));
    /// <summary>What is drawn nearer has to be drawn smaller by as much, or a shell would swell over the friend.</summary>
    float Nearer(Vector3 p, float up) => up == 0 ? 1 : 1 - Math.Clamp(up / Math.Max(Cam.GlobalPosition.Y - p.Y, 1), -0.35f, 0.35f);

    /// <summary>For the check: whether a shell that is on the field where a friend lies is drawn over that friend. Not: the gun lies there too, or the way ends there.</summary>
    void Judge(SpaceLog.Shot shot, Vector3 p, float up, float along, float t)
    {
        if (Lifted == null || shot.From < 0 || _log.IsCraft(shot.From)) return; float near = Nearer(p, up); bool over = true, on = false, asItIs = false, ends = along < _leaves + Slope || along > _passes - Slope; foreach (var s in Ships)
        {
            if (s.Index < 0 || s.Index == shot.From || s.Index == shot.At || s.You != Ships[shot.From].You || !s.Flight.There(t)) continue; var pose = s.Flight.Pose(t); var q = pose.Basis.Orthonormalized().Transposed() * (p - pose.Origin); if (Math.Abs(q.X) > s.Kind.Size.X / 2 * s.Flight.Scale || Math.Abs(q.Z) > s.Kind.Length / 2 * s.Flight.Scale) continue;
            if (_asItIs.Contains(s.Index)) { on = asItIs = true; over = false; continue; } on = true; over &= Lift(p, up).Y > pose.Origin.Y + s.Kind.Size.Y / 2 * s.Flight.Scale;
        }
        Lifted.Add((shot.N, up, near, on, over, ends, asItIs));
    }

    /// <summary>The trail of a heavy shell from one place on its line to another; where it passes a friend, in pieces, each as high as it has to be there. It is straight, whole or in pieces: one that swayed would move aside as soon as a friend touched its line.</summary>
    void Trail(Vector3 from, Vector3 d, float starts, float ends, float w0, float w1, Vector3 c, float a, float seed)
    {
        if (_passed.Count == 0) { Fx.Trail(from + d * starts, from + d * ends, w0, w1, c, a, seed, 0); return; }
        _knots.Clear(); _knots.Add(starts); _knots.Add(ends); foreach (var p in _passed) for (int i = 0; i <= 3; i++) { Knot(p.From - Slope * i / 3); Knot(p.Until + Slope * i / 3); } Knot(_leaves); Knot(_passes - Slope / 2); _knots.Sort(); float all = Math.Max(1e-3f, ends - starts);
        for (int i = 1; i < _knots.Count; i++) { float x = _knots[i - 1], y = _knots[i], u = (x - starts) / all, v = (y - starts) / all; if (y - x <= 0.5f) continue; Vector3 p = from + d * x, q = from + d * y; float at = Raised(x), to = Raised(y); Fx.TrailPiece(Lift(p, at), Lift(q, to), Mathf.Lerp(w0, w1, u) * Nearer(p, at), Mathf.Lerp(w0, w1, v) * Nearer(q, to), c, a, seed, u, v); }
        void Knot(float x) { if (x > starts && x < ends) _knots.Add(x); }
    }
    readonly List<float> _knots = new();
}
