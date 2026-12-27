using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

// How it looks when a shell of a heavy gun passes a ship of its own side. Shells fly through friends, no harm, nothing shows (order 169, rule: m7-space-battle §12.17). Paul, 2026-12-27 07:31, on "Show your cannon shells over the deck when they pass your own ship?": "Yes, over the deck" (order 191).
// Before that it was chance: over the deck, or gone in the hull and out again. Only heavy guns; the small guns and the pulse guns are drawn as they always were.
public partial class SpaceScene
{
    const float Air = 14, Slope = 120; // metres between the shell and the highest mast; and how long before and behind the friend it takes to get there
    /// <summary>What the eye sees of a heavy shell that flies: it; or a hull of its own side stands before it: the ship that fired, a friend, a friend that lay on top of the gun, whom it is meant for or a friend right beside that one; or it comes from under the belly of its own ship.</summary>
    public enum Sight { Free, OwnShip, Friend, OnTop, AtItsEnd, Belly }
    /// <summary>For the check: every heavy shell of this picture, how far it has flown, how high it is drawn over its line, and what the eye sees of it, asked of the plates of the models.</summary>
    public List<(int Shot, bool You, float Along, float Up, Sight Seen)> Lifted;

    /// <summary>The ships of its own side a line passes right now: from where to where they hide it from the camera, and how far up it is drawn there.</summary>
    readonly List<(float From, float Until, float Up, float Rises)> _passed = new(); float _passes, _leaves; // _leaves: where the line leaves the ship that fired; nothing is lifted before that
    readonly List<int> _asItIs = new(); // the friends that lie over or under the gun itself
    readonly List<(SpaceShip Ship, Transform3D Pose)> _hulls = new(); // every hull that stands in this picture, and how: asked once for all the shells
    void Poses(float t) { _hulls.Clear(); foreach (var s in Ships) if (s.Index >= 0 && Stands(s, t)) _hulls.Add((s, s.Flight.Pose(t))); }

    /// <summary>Looks for them. After that <see cref="Raised"/> knows how high the line is drawn at any place. A friend counts where it lies at this moment, for the shell is only drawn near it when it is there.</summary>
    void Passes(SpaceLog.Shot shot, Vector3 from, Vector3 d, float far)
    {
        _passed.Clear(); _asItIs.Clear(); _passes = far; _leaves = 0; if (shot.From < 0 || _log.IsCraft(shot.From)) return; var gun = Ships[shot.From]; var flat = new Vector2(d.X, d.Z).Normalized(); float own = -1;
        foreach (var (s, pose) in _hulls)
        {
            if (s == gun || s.Index == shot.At || s.You != gun.You) continue; if (Covers(s, pose, from, d, far) is not var (a, b, up)) continue;
            // a gun that lay over or under the friend when it fired: its shell comes out from there as it is, all the way. Asked once for good: a friend that comes out from under the gun meanwhile must not push the shell up through its deck
            if (own < 0) own = Math.Max(0, Cuts(gun, gun.Flight.Pose(shot.Fired), from, d).Until); var (then, gone) = Cuts(s, s.Flight.Pose(shot.Fired), from, d); if (then < gone && gone > 0 && then <= own) { _asItIs.Add(s.Index); continue; } _leaves = own;
            a = Math.Max(a, own); if (a >= b) continue; _passed.Add((Math.Max(a, own + Clears), b, up, Math.Max(a - Slope, own))); // a friend that begins right where the shell leaves its own ship: it rises over the first metres there too, not at once
        }
        // and the ship that fired: the shell of a gun on its deck ran into the towers before it and came out again at the bow
        foreach (var (s, pose) in _hulls) if (s == gun && Covers(gun, pose, from, d, far) is var (_, ends, over) && ends > Clears && (gun.Flight.Pose(shot.Fired).AffineInverse() * from).Y > 0) _passed.Add((Clears, ends, over, 0));
    }
    const float Clears = 60; // metres from the barrel until its shell is over the towers of its own ship

    /// <summary>Whether a hull is still there to hide something: a ship that dies stands and burns for seconds, and then its halves lie there until they have sunk.</summary>
    bool Stands(SpaceShip s, float t) => s.Node.Visible || _war.Dies[s.Index] is { } die && t >= die.At && t < die.Bursts + 30;

    /// <summary>From where to where a ship hides a line from the camera, and how far up the line has to be drawn there. Seen aslant a ship hides more than what lies under it, and also a line that passes beside it on its far side: the same line as the eye sees it, once at the height of the deck and once at that of the keel.</summary>
    (float From, float Until, float Up)? Covers(SpaceShip s, Transform3D pose, Vector3 from, Vector3 d, float far)
    {
        var flat = new Vector2(d.X, d.Z).Normalized(); var to = pose.Origin - from; float near = to.X * flat.X + to.Z * flat.Y; var x = pose.Basis; // how far its deck and its keel are from the line, lean and all
        float half = (Math.Abs(x.X.Y) * s.Kind.Size.X + Math.Abs(x.Y.Y) * s.Kind.Size.Y + Math.Abs(x.Z.Y) * s.Kind.Length) / 2, high = pose.Origin.Y - (from.Y + d.Y * Math.Clamp(near, 0, far)), up = high + half + Air; if (up <= 0) return null;
        float wide = (s.Kind.Size.X + s.Kind.Length) / 2 * s.Flight.Scale + (Math.Abs(high) + half) * 2; if (near < -wide || near > far + wide || Math.Abs(to.X * flat.Y - to.Z * flat.X) > wide) return null;
        var (a, b) = Cuts(s, pose, from, d); if (a >= b) (a, b) = (float.PositiveInfinity, float.NegativeInfinity);
        foreach (float h in (Span<float>)[high + half, high - half]) { var f = Lift(from, h); var e = Lift(from + d * far, h) - f; float k = e.Length() / far; if (k < 1e-3f) continue; var (c, g) = Cuts(s, pose, f, e / (k * far)); if (c >= g) continue; a = Math.Min(a, c / k); b = Math.Max(b, g / k); }
        a = Math.Max(a, 0); b = Math.Min(b, far); return a < b ? (a, b, up) : null;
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
        float most = 0; foreach (var (from, until, up, rises) in _passed) { float k = up * Soft(rises, from, along) * (1 - Soft(until, until + Slope, along)) * (1 - Soft(_passes - Slope / 2, _passes, along)); most = Math.Max(most, k); }
        return most;
    }

    /// <summary>The same place in the picture, but so many metres higher: moved along the line of sight. So whatever is drawn stays on the same straight line for the eye, and only what hides it changes.</summary>
    Vector3 Lift(Vector3 p, float up) => up == 0 ? p : p + (Cam.GlobalPosition - p) * (1 - Nearer(p, up));
    /// <summary>What is drawn nearer has to be drawn smaller by as much, or a shell would swell over the friend.</summary>
    float Nearer(Vector3 p, float up) => up == 0 ? 1 : 1 - Math.Clamp(up / Math.Max(Cam.GlobalPosition.Y - p.Y, 1), -0.35f, 0.35f);

    void Judge(SpaceLog.Shot shot, Vector3 from, Vector3 p, float up, float along, float t)
    {
        if (Lifted == null || shot.From < 0 || _log.IsCraft(shot.From)) return; var gun = Ships[shot.From]; var at = Lift(p, up); var seen = Sight.Free; foreach (var s in Ships)
        {
            if (s.Index < 0 || s.You != gun.You || !Stands(s, t) || _war.Dies[s.Index] is { } die && t >= die.Bursts) continue; var back = s.Flight.Pose(t).AffineInverse(); if (!s.Kind.Behind(back * at, (back.Basis * (Cam.GlobalPosition - at)).Normalized())) continue;
            var by = s == gun ? (gun.Flight.Pose(shot.Fired).AffineInverse() * from).Y > 0 ? Sight.OwnShip : Sight.Belly : _asItIs.Contains(s.Index) ? Sight.OnTop : along > _passes - Slope ? Sight.AtItsEnd : Sight.Friend; if (seen is Sight.Free or > Sight.Friend) seen = by;
        }
        Lifted.Add((shot.N, gun.You, along, up, seen));
    }

    /// <summary>The trail of a heavy shell from one place on its line to another; where it passes a friend, in pieces, each as high as it has to be there. It is straight, whole or in pieces: one that swayed would move aside as soon as a friend touched its line.</summary>
    void Trail(Vector3 from, Vector3 d, float starts, float ends, float w0, float w1, Vector3 c, float a, float seed)
    {
        if (_passed.Count == 0) { Fx.Trail(from + d * starts, from + d * ends, w0, w1, c, a, seed, 0); return; }
        _knots.Clear(); _knots.Add(starts); _knots.Add(ends); foreach (var p in _passed) for (int i = 0; i <= 3; i++) { Knot(Mathf.Lerp(p.From, p.Rises, i / 3f)); Knot(p.Until + Slope * i / 3); } Knot(_leaves); Knot(_passes - Slope / 2); _knots.Sort(); float all = Math.Max(1e-3f, ends - starts);
        for (int i = 1; i < _knots.Count; i++) { float x = _knots[i - 1], y = _knots[i], u = (x - starts) / all, v = (y - starts) / all; if (y - x <= 0.5f) continue; Vector3 p = from + d * x, q = from + d * y; float at = Raised(x), to = Raised(y); Fx.TrailPiece(Lift(p, at), Lift(q, to), Mathf.Lerp(w0, w1, u) * Nearer(p, at), Mathf.Lerp(w0, w1, v) * Nearer(q, to), c, a, seed, u, v); }
        void Knot(float x) { if (x > starts && x < ends) _knots.Add(x); }
    }
    readonly List<float> _knots = new();
}
