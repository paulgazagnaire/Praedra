using System;
using Godot;

namespace PraedraViewer.Battle.Space;

// How it looks when a shell passes a ship of its own side (order 169, Paul: "Make it go through as you intended, i'll think about something to make it look ok"). Two offers, for stills only (past=over, past=under); the game draws it as before until he has chosen.
public partial class SpaceScene
{
    public enum Passing { Through, Over, Under }
    /// <summary>Through: the straight line as it is, in at one side of the hull and out at the other. Over: always before the hull, as if it flew over the deck. Under: always behind it, as if it flew below the keel.</summary>
    public static Passing Past = Passing.Through;
    const float Air = 14; // metres between the shell and the highest mast, or the keel

    /// <summary>How far up (or, negative, down) a shell has to be drawn so that it clears the ships of its own side that lie on its line at this moment, and where on the line it is over the first of them.</summary>
    (float Up, float From, float Until, float Deck) Clears(SpaceLog.Shot shot, Vector3 from, Vector3 d, float far, float t)
    {
        if (Past == Passing.Through || shot.From < 0) return default; var gun = Ships[shot.From]; var all = (Up: 0f, From: far, Until: 0f, Deck: 0f); var flat = new Vector2(d.X, d.Z).Normalized();
        foreach (var s in Ships)
        {
            if (s.Index < 0 || s == gun || s.Index == shot.At || s.You != gun.You || !s.Node.Visible || !s.Flight.There(t)) continue; var pose = s.Flight.Pose(t); var to = pose.Origin - from; float near = to.X * flat.X + to.Z * flat.Y, wide = (s.Kind.Size.X + s.Kind.Length) / 2 * s.Flight.Scale;
            if (near < -wide || near > far + wide || Math.Abs(to.X * flat.Y - to.Z * flat.X) > wide) continue;
            // the line against the ship's own box, on the field
            var back = pose.Basis.Orthonormalized().Transposed(); var p = back * -to; var v = back * d; float a = 0, b = far; foreach (var (at, goes, half) in new[] { (p.X, v.X, s.Kind.Size.X / 2 * s.Flight.Scale), (p.Z, v.Z, s.Kind.Length / 2 * s.Flight.Scale) }) { float slow = Math.Abs(goes) < 1e-4f ? 1e-4f : goes, x = (-half - at) / slow, y = (half - at) / slow; a = Math.Max(a, Math.Min(x, y)); b = Math.Min(b, Math.Max(x, y)); }
            if (a >= b) continue; float high = pose.Origin.Y - (from.Y + d.Y * (a + b) / 2), half2 = s.Kind.Size.Y / 2 * s.Flight.Scale + Air;
            float up = Past == Passing.Over ? Math.Max(0, high + half2) : Math.Min(0, high - half2); if (Math.Abs(up) > Math.Abs(all.Up)) all.Up = up; all.From = Math.Min(all.From, a); all.Until = Math.Max(all.Until, b); all.Deck = Math.Max(all.Deck, pose.Origin.Y + half2);
        }
        return all;
    }

    /// <summary>How far up a place on such a line has to be: beside its own gun, and at whom it strikes, it is where it is.</summary>
    static float Raised(float up, float along, float far) => up == 0 ? 0 : up * Soft(0, 120, along) * Soft(0, 120, far - along);

    /// <summary>The same place in the picture, but so many metres higher or lower: moved along the line of sight. So whatever is drawn stays on the same straight line for the eye, and only what hides it changes.</summary>
    Vector3 Lift(Vector3 p, float up) { if (up == 0) return p; var c = Cam.GlobalPosition - p; return p + c * Math.Clamp(up / Math.Max(c.Y, 1), -0.35f, 0.35f); }
}
