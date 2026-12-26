using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

// How it looks when a shell passes a ship of its own side (order 169, Paul: "Make it go through as you intended, i'll think about something to make it look ok"). An offer, for stills only (past=over, past=under); the game draws it as before until he has chosen.
public partial class SpaceScene
{
    public enum Passing { Through, Over, Under }
    /// <summary>Through: the straight line as it is; it goes over the deck or vanishes in the hull as the heights happen to fall. Over: the shells of heavy guns always pass over the deck, those of small guns always below the keel, or a ship would look shot at by its own side. Under: everything passes below the keel.</summary>
    public static Passing Past = Passing.Through;
    const float Air = 14, Slope = 120; // metres between the shell and the highest mast, or the keel; and how long before and behind the friend it takes to get there

    /// <summary>The ships of its own side a line passes right now: from where to where they hide it from the camera, or it them, and how far up (or, negative, down) it is drawn there.</summary>
    readonly List<(float From, float Until, float Up)> _passed = new(); float _passes, _leaves; // _leaves: where the line leaves the ship that fired; nothing is lifted before that

    /// <summary>Looks for them. After that <see cref="Raised"/> knows how high the line is drawn at any place. A friend counts where it lies at this moment, for the shell is only drawn near it when it is there.</summary>
    void Passes(SpaceLog.Shot shot, Vector3 from, Vector3 d, float far, float t, bool small)
    {
        _passed.Clear(); _passes = far; _leaves = 0; if (Past == Passing.Through || shot.From < 0) return; var gun = Ships[shot.From]; bool over = Past == Passing.Over && !small; var flat = new Vector2(d.X, d.Z).Normalized(); float own = -1;
        foreach (var s in Ships)
        {
            if (s.Index < 0 || s == gun || s.Index == shot.At || s.You != gun.You || !s.Node.Visible || !s.Flight.There(t)) continue; var pose = s.Flight.Pose(t); var to = pose.Origin - from; float near = to.X * flat.X + to.Z * flat.Y, wide = (s.Kind.Size.X + s.Kind.Length) / 2 * s.Flight.Scale;
            if (near < -wide || near > far + wide || Math.Abs(to.X * flat.Y - to.Z * flat.X) > wide) continue; var (a, b) = Cuts(s, pose, from, d); a = Math.Max(a, 0); b = Math.Min(b, far); if (a >= b) continue;
            // a gun that lies over or under the friend: its shell comes out from there as it is
            if (own < 0) own = Math.Max(0, Cuts(gun, gun.Flight.Pose(shot.Fired), from, d).Until); if (a <= own) continue; _leaves = own;
            // how far its deck and its keel are from the line, lean and all
            var x = pose.Basis; float half = (Math.Abs(x.X.Y) * s.Kind.Size.X + Math.Abs(x.Y.Y) * s.Kind.Size.Y + Math.Abs(x.Z.Y) * s.Kind.Length) / 2, high = pose.Origin.Y - (from.Y + d.Y * (a + b) / 2), up = over ? high + half + Air : high - half - Air; if (over ? up <= 0 : up >= 0) continue;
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
        float most = 0; foreach (var (from, until, up) in _passed) { float k = up * Soft(Math.Max(from - Slope, _leaves), from, along) * (1 - Soft(until, until + Slope, along)) * (1 - Soft(_passes - Slope / 2, _passes, along)); if (Math.Abs(k) > Math.Abs(most)) most = k; }
        return most;
    }

    /// <summary>The same place in the picture, but so many metres higher or lower: moved along the line of sight. So whatever is drawn stays on the same straight line for the eye, and only what hides it changes.</summary>
    Vector3 Lift(Vector3 p, float up) { if (up == 0) return p; var c = Cam.GlobalPosition - p; return p + c * Math.Clamp(up / Math.Max(c.Y, 1), -0.35f, 0.35f); }

    /// <summary>The trail of a heavy shell from one place on its line to another; where it passes a friend, in pieces, each as high as it has to be there.</summary>
    void Trail(Vector3 from, Vector3 d, float starts, float ends, float w0, float w1, Vector3 c, float a, float seed, float waver)
    {
        if (Past != Passing.Through) waver = 0; // straight, whole or in pieces: else a trail that hangs would move aside when a friend touches its line
        if (_passed.Count == 0) { Fx.Trail(from + d * starts, from + d * ends, w0, w1, c, a, seed, waver); return; }
        _knots.Clear(); _knots.Add(starts); _knots.Add(ends); foreach (var p in _passed) for (int i = 0; i <= 3; i++) { Knot(p.From - Slope * i / 3); Knot(p.Until + Slope * i / 3); } Knot(_leaves); Knot(_passes - Slope / 2); _knots.Sort(); float all = Math.Max(1e-3f, ends - starts);
        for (int i = 1; i < _knots.Count; i++) { float x = _knots[i - 1], y = _knots[i], u = (x - starts) / all, v = (y - starts) / all; if (y - x > 0.5f) Fx.TrailPiece(Lift(from + d * x, Raised(x)), Lift(from + d * y, Raised(y)), Mathf.Lerp(w0, w1, u), Mathf.Lerp(w0, w1, v), c, a, seed, u, v); }
        void Knot(float x) { if (x > starts && x < ends) _knots.Add(x); }
    }
    readonly List<float> _knots = new();
}
