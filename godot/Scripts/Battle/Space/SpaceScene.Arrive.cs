using System;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// Into the Deep and out of it. Out of the Deep (check L21): a ring of light opens in 0.15 seconds and throws a beam over the gas; the ship comes through pale, and its own colour is back 0.6 seconds later. A second and a half in all, and pale for both sides.
// Into the Deep (67-the-raid, D2) the same in reverse: the ring opens ahead of the bow just before the count of the jump drive is over, the ship turns pale, gathers speed and is through, and the ring flashes and closes behind it.
public partial class SpaceScene
{
    const float Opens = 0.15f, Through = 0.55f, Pales = 0.6f, RingLasts = 1.5f; // seconds
    static readonly Vector3 DeepLight = new(0.62f, 0.86f, 1.10f);

    /// <summary>A ship that is shown where it came out, not where the battle has it. The ring stands behind the place it comes to, and nothing of the ship is seen that is not through yet.</summary>
    void Arrives(SpaceShip s)
    {
        const float U = SpaceLook.Unit; var k = s.Kind; var stand = s.Stands.Value; float age = s.Comes, len = k.Length, r = Math.Max(k.Size.X, k.Size.Y) * 0.66f + 25; var ahead = -stand.Basis.Z.Normalized(); var ring = stand.Origin - ahead * len * 0.56f;
        float slides = 1 - MathF.Pow(1 - Math.Clamp((age - Opens) / (Through * 1.5f), 0, 1), 3), behind = len * 1.12f * (1 - slides), pale = 1 - Soft(Opens + 0.25f, Opens + 0.25f + Pales, age); s.Node.Transform = stand with { Origin = stand.Origin - ahead * behind };
        s.Node.Visible = age > Opens && s.Goes > 0; s.Shown = s.Flames = Soft(0.55f, 1.0f, age) * s.Goes; s.Power = 1; float cut = age > 2 ? 1e6f : (len * 0.56f - behind) / U;
        foreach (var m in new[] { s.Hull, s.Lit }) { m.Put("there", s.Goes); m.Put("through", cut); m.Put("past", -1e6f); m.Put("pale", pale); } s.Hull.Put("scar_n", 0); s.Hull.Put("burnt", 0f); Array.Fill(_lampsOn, 1); s.Lit.Put("lamps", _lampsOn); s.Hull.Put("lamps", _lampsOn);
        if (age < 0 || age > RingLasts) return; Fade(1);
        // the ring: it springs open a little too far, stands, and closes to a thread
        float open = age < Opens ? 1.08f * MathF.Sqrt(age / Opens) : 1.08f - 0.08f * Soft(Opens, 0.3f, age) - 0.10f * Soft(0.8f, RingLasts, age), left = age < Opens ? 1 : 1 - Soft(0.7f, RingLasts, age), flash = Soft(0, 0.08f, age) * (1 - Soft(0.12f, 0.55f, age)); r *= open; var x = stand.Basis.X.Normalized() * r; var y = stand.Basis.Y.Normalized() * r;
        Hoop(ring, x, y, r, left, flash);
        // light that comes through with it, and flies on
        for (int i = 0; i < 26; i++) { float flies = 0.35f + 0.5f * H(s.Index * 40 + i, 3), t = age - 0.08f - 0.25f * H(s.Index * 40 + i, 4); if (t < 0 || t > flies) continue; var (sin, cos) = MathF.SinCos(MathF.Tau * H(s.Index * 40 + i, 5)); float off = MathF.Sqrt(H(s.Index * 40 + i, 6)) * 0.95f, fast = len * (1.6f + 1.8f * H(s.Index * 40 + i, 7)); var p = ring + (x * cos + y * sin) * off + ahead * (fast * t); Fx.Streak(p - ahead * Math.Min(fast * t, len * 0.22f), p, 0.8f, 2.4f, DeepLight * (3.5f * (1 - t / flies))); }
        // the beam over the gas: it runs out ahead of the ship and dies from behind
        if (!Parts.FireLight) return; for (int i = 0; i < 9; i++) { float far = i / 8f, on = Soft(0.05f + 0.22f * far, 0.14f + 0.28f * far, age) * (1 - Soft(0.45f + 0.35f * far, 1.1f + 0.4f * far, age)); if (on > 0.01f) Field.Light(ring + ahead * (len * (0.3f + 4.2f * far)), DeepLight * (on * (7 - 5 * far)), r * (1.6f + 1.9f * far)); }
        Field.Light(ring, DeepLight * (9 * left * open), r * 3.4f); Field.Hole(ring + ahead * len * 0.5f * slides, r * 2.2f, 0.5f * Soft(0.1f, 0.5f, age) * left, 0.8f * left);
    }

    const float LightStays = 2.2f, LightGoes = 0.6f; // seconds: an enemy that comes out of sight is seen in its own light for so long, and fades
    /// <summary>A ship that comes out of the Deep in the middle of the battle. The enemy sees the light of it across the whole field, and the ship in it, as at the start. rule: m7-space-battle §32.2</summary>
    bool ComesOut(SpaceShip s, float t)
    {
        int n = _log.Arrivals.FindIndex(a => a.Ship == s.Index); if (n < 0) return false; var (at, _, place, nose) = _log.Arrivals[n]; float age = t - at; bool there = s.Flight.There(t); if (age < 0 || age >= (there ? RingLasts : LightStays + LightGoes)) return false;
        s.Stands = there ? s.Flight.Pose(t) : new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(nose)), place); s.Comes = age; s.Goes = there ? 1 : 1 - Soft(LightStays, LightStays + LightGoes, age); s.InSight = there; Arrives(s); s.Stands = null; return true;
    }

    /// <summary>The ring itself: a thin bright line with a soft one round it, and the light in it when it flashes. left: how much of its light there is.</summary>
    void Hoop(Vector3 ring, Vector3 x, Vector3 y, float r, float left, float flash)
    {
        const int Sides = 40; Vector3 At(int i) { var (sin, cos) = MathF.SinCos(i * MathF.Tau / Sides); return ring + x * cos + y * sin; } for (int i = 0; i < Sides; i++) { var a = At(i); var b = At(i + 1); Fx.Streak(a, b, 3.5f, 3.5f, DeepLight * (5.5f * left), 1); Fx.Streak(a, b, 15, 15, DeepLight * (0.9f * left + 1.6f * flash), 0.55f * left); }
        Fx.Glow(ring, r * 1.5f, DeepLight * (1.7f * flash), 0.6f, 40); if (flash > 0.02f) Fx.Glow(ring, r * 0.7f, DeepLight * (4.5f * flash), 1, 40);
    }

    const float Lead = 0.40f, Slides = 0.55f, Shuts = 0.65f; // seconds: the ring opens so long before the ship is gone; the ship slides through it; the ring closes
    /// <summary>A ship that is about to jump, or has just done so. True: the battle has it no more, and the ring draws what is left of it. A drive that counts out of sight shows nothing.</summary>
    bool Departs(SpaceShip s, float t)
    {
        if (!_log.Jumps.TryGetValue(s.Index, out float at) || t < at - Lead) return false; bool gone = _log.Lefts.Any(l => l.Ship == s.Index && l.At <= t + 1e-3f) || _log.Over && t >= at; /* the battle that ended before the drive was done says no more of it */ if (!gone && (t >= at + 0.5f || !s.Node.Visible)) return false; if (!gone) at = Math.Max(at, t); // the drive is done but the battle has not said so yet
        const float U = SpaceLook.Unit; float age = t - at; var k = s.Kind; float len = k.Length, r = Math.Max(k.Size.X, k.Size.Y) * 0.66f + 25; var stand = s.Flight.Pose(Math.Min(t, at)); var ahead = -stand.Basis.Z.Normalized(); var ring = stand.Origin + ahead * len * 0.56f;
        float through = Math.Clamp(age / Slides, 0, 1), slid = len * 1.14f * through * through * through, pale = Soft(-Lead, Slides * 0.6f, age); foreach (var m in new[] { s.Hull, s.Lit }) { m.Put("past", gone ? (slid - len * 0.56f) / U : -1e6f); m.Put("pale", pale); }
        if (gone) { s.Node.Visible = through < 1; s.Node.Transform = stand with { Origin = stand.Origin + ahead * slid }; s.Shown = s.Flames = 0; s.InSight = false; s.Power = 0; foreach (var m in new[] { s.Hull, s.Lit }) { m.Put("there", 1f); m.Put("through", 1e6f); } }
        if (age > Slides + Shuts) return gone; Fade(1);
        // it springs open, stands while the ship goes through, flashes when the stern is in, and closes to a thread
        float closes = Soft(Slides, Slides + Shuts, age), open = (age < -Lead + Opens ? 1.08f * MathF.Sqrt((age + Lead) / Opens) : 1.08f - 0.08f * Soft(-Lead + Opens, 0, age)) * (1 - 0.9f * closes * closes), left = 1 - Soft(Slides + 0.25f, Slides + Shuts, age), flash = 0.45f * Soft(-Lead, -Lead + 0.1f, age) * (1 - Soft(-0.1f, 0.2f, age)) + Soft(Slides - 0.12f, Slides, age) * (1 - Soft(Slides + 0.05f, Slides + 0.4f, age)); r *= open; var x = stand.Basis.X.Normalized() * r; var y = stand.Basis.Y.Normalized() * r; Hoop(ring, x, y, r, left, flash);
        // light that is drawn in after it, from round the ship into the ring
        for (int i = 0; i < 26; i++) { float flies = 0.35f + 0.4f * H(s.Index * 40 + i, 3), t1 = age + Lead - 0.75f * H(s.Index * 40 + i, 4); if (t1 < 0 || t1 > flies) continue; var (sin, cos) = MathF.SinCos(MathF.Tau * H(s.Index * 40 + i, 5)); float off = 0.6f + 0.5f * H(s.Index * 40 + i, 6), x1 = t1 / flies, far = len * (0.9f + 0.6f * H(s.Index * 40 + i, 7)) * (1 - x1 * x1); var p = ring + (x * cos + y * sin) * (off * (1.5f - 0.6f * x1)) - ahead * far; Fx.Streak(p - ahead * (len * 0.20f * x1), p, 0.8f, 2.4f, DeepLight * (3.5f * x1)); }
        if (!Parts.FireLight) return gone; Field.Light(ring, DeepLight * ((7 + 8 * flash) * left * Math.Min(1, open)), Math.Max(60, r) * 3.4f); for (int i = 0; i < 6; i++) { float far = i / 5f, on = Soft(Slides - 0.1f + 0.15f * far, Slides + 0.05f + 0.15f * far, age) * (1 - Soft(Slides + 0.1f + 0.25f * far, Slides + 0.35f + 0.3f * far, age)); if (on > 0.01f) Field.Light(ring + ahead * (len * (0.3f + 3.2f * far)), DeepLight * (on * (6 - 4.5f * far)), (Math.Max(k.Size.X, k.Size.Y) * 0.66f + 25) * (1.6f + 1.4f * far)); }
        return gone;
    }
}
