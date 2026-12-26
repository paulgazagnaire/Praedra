using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What special ships do, seen on the ship itself (74-every-ship §C): the field of a Subpoena or a Snare that lets nobody leave, and the Hold beam of an Edict or a Barricade. When they switch comes from the
/// log (Fields, Beams); how it looks is made here.
/// </summary>
public partial class SpaceScene
{
    /// <summary>A field needs so long to build up and to fall, a beam so long to take hold (77-ground-and-specials §B, §C).</summary>
    const float FieldBuilds = 5, BeamGrips = 3;
    /// <summary>Dull red for the Hand's coils, copper white for the Collective's.</summary>
    static Vector3 Coils(SpaceShips.Kind k) => k.Hand ? new(1.75f, 0.13f, 0.09f) : new(1.65f, 1.18f, 0.80f);

    static float Ramp(float since, float takes) => Math.Clamp(since / takes, 0, 1);
    /// <summary>The way under a ramp that rises for so many seconds and stays up: how far something has turned that speeds up like that.</summary>
    static float Turned(float since, float takes) => since <= 0 ? 0 : since < takes ? since * since / (2 * takes) : since - takes / 2;

    /// <summary>How strong a ship's field is, 0 to 1.</summary>
    float FieldOf(int ship, float t) { float p = 0; if (_log != null) foreach (var (at, s, on) in _log.Fields) if (s == ship && t > at) p += (on ? 1 : -1) * Ramp(t - at, FieldBuilds); return Math.Clamp(p, 0, 1); }

    /// <summary>How far the ring of a Subpoena has turned: slowly while it waits, seven times as fast with the field on.</summary>
    float RingTurn(SpaceShip s, float t) { float a = t * 0.3f; if (_log != null && s.Index >= 0) foreach (var (at, ship, on) in _log.Fields) if (ship == s.Index) a += (on ? 1.8f : -1.8f) * Turned(t - at, FieldBuilds); return a; }

    /// <summary>A living ship's special gear, over its hull.</summary>
    void Gear(SpaceShip s, float t)
    {
        var k = s.Kind; if (k.Wells.Length > 0)
        {
            float p = FieldOf(s.Index, t), hum = 0.86f + 0.14f * MathF.Sin(t * 7.3f + s.Index); s.Hull.Put("coil_glow", Coils(k) * (0.6f * p * p * hum)); // more than this and the Hand's red burns out to orange, the enemy's colour
            if (p > 0) Snaring(s, t, p, hum);
        }
        foreach (var b in _log.Beams) if (b.Ship == s.Index && t >= b.At && b.State != SpaceLog.Grip.Lost)
        {
            float ends = _log.Beams.Where(o => o.Ship == b.Ship && o.At > b.At).Select(o => o.At).DefaultIfEmpty(1e9f).Min(); if (t >= ends + 0.4f || b.Target < 0) continue; var foe = Ships[b.Target]; if (!foe.Node.Visible) continue;
            float strong = (b.State == SpaceLog.Grip.Holds ? 1 : 0.30f * Ramp(t - b.At, 0.6f) + 0.15f * Ramp(t - b.At, BeamGrips)) * (1 - Ramp(t - ends, 0.4f)); Holding(s, foe, t, strong, b.State == SpaceLog.Grip.Holds ? Ramp(t - b.At, 0.5f) : 0);
        }
    }

    /// <summary>A field that is on: every coil burns, sparks run from one to the next, its light lies on the gas. When it is up, one faint ripple runs out over the whole field, and small ones follow close to the ship.</summary>
    void Snaring(SpaceShip s, float t, float p, float hum)
    {
        var k = s.Kind; var c = Coils(k); int n = k.Wells.Length; var turn = k.Ring != null ? new Basis(Vector3.Back, RingTurn(s, t)) : Basis.Identity; Vector3 At(int i) => s.World(k.Ring != null ? k.RingAt + turn * (k.Wells[i] - k.RingAt) : k.Wells[i]);
        var mid = Vector3.Zero; for (int i = 0; i < n; i++) mid += At(i) / n;
        for (int i = 0; i < n; i++)
        {
            var a = At(i); Fx.Glow(a, 52, c * (0.95f * p * hum), 0.9f, 14); Fx.Glow(a, 15, (c + Vector3.One * 0.5f) * (2.2f * p * hum), 1.6f, 4);
            // thin threads from coil to coil, a new way ten times a second
            int beat = (int)(t * 10) + i * 13; if (p < 0.35f || H(s.Index * 31 + beat, i) > 0.30f + 0.35f * p) continue; var b = At((i + 1) % n); var last = a;
            for (int q = 1; q <= 5; q++) { var to = a.Lerp(b, q / 5f); var o = to - mid; to = mid + o.Normalized() * float.Lerp((a - mid).Length(), (b - mid).Length(), q / 5f) + (q < 5 ? HV(beat, q) * 14 : default); Fx.Streak(last, to, 1.0f, 1.0f, (c + Vector3.One * 0.4f) * (1.1f * p)); last = to; }
        }
        if (Parts.FireLight) { Field.Light(mid, c * (2.2f * p * hum), 620); Lamp(mid + Vector3.Up * 40, c, 5 * p * hum, 420); }
        foreach (var (at, ship, on) in _log.Fields) if (ship == s.Index && on && t > at)
        {
            float since = t - at - FieldBuilds * 0.86f; if (since is > 0 and < 4.5f) { float x = since / 4.5f, r = 200 + 16000 * MathF.Pow(x, 0.85f); Ripple(mid, r, 0.30f * p * (1 - x) * Soft(0, 0.06f, x), c, 0.34f * p * (1 - x)); }
        }
        for (int i = 0; i < 2; i++) { float x = Frac(t / 5.2f + i * 0.5f); Ripple(mid, 120 + 2300 * x, 0.10f * p * (1 - x) * Soft(0, 0.1f, x), c, 0.13f * p * p * (1 - x)); }
    }

    /// <summary>A ring that runs over the gas: the gas lifts under it, and one thin line rides on it.</summary>
    void Ripple(Vector3 mid, float r, float rim, Vector3 c, float line)
    {
        if (rim > 0.004f) Field.Hole(mid, r / 1.08f, 0, rim); if (line < 0.01f) return; int n = Math.Clamp((int)(r / 60), 40, 160); float w = 2.2f + r * 0.0012f; var last = mid + new Vector3(r, 0, 0);
        for (int i = 1; i <= n; i++) { float a = i * Mathf.Tau / n; var to = mid + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * r; Fx.Piece(last, to, w, w, (c * 0.45f + new Vector3(0.25f, 0.27f, 0.28f)) * line); last = to; }
    }

    /// <summary>Where a Hold beam comes out: at the head of the dock between an Edict's prongs, at the head of a Barricade's slot (their builders' own projectors), else at the bow.</summary>
    static Vector3 Projector(SpaceShips.Kind k) => k.Name switch { "Edict" => new(0, 0, -340), "Barricade" => new(0, 0, -350), _ => new(0, 0, -k.Length * 0.48f) };

    /// <summary>
    /// A Hold beam: it pulls, it does not burn. A pale cone from the projector to the hull it holds, brightness that runs home along it, threads wound round it, dust and gas dragged along.
    /// strong: 0 to 1; held: 0 while it only reaches out, 1 when it has the ship.
    /// </summary>
    void Holding(SpaceShip s, SpaceShip foe, float t, float strong, float held)
    {
        if (strong <= 0.01f) return; var from = s.World(Projector(s.Kind)); var way = (from - foe.Node.Position).Normalized(); var local = foe.Node.Basis.Inverse() * way; var h = foe.Kind.Size * 0.5f; // the side of the hull that looks at the projector
        float reach = 1 / MathF.Sqrt(local.X * local.X / (h.X * h.X) + local.Y * local.Y / (h.Y * h.Y) + local.Z * local.Z / (h.Z * h.Z)); var to = foe.Node.Position + way * reach * 0.8f; var d = to - from; float len = d.Length(); if (len < 60) return; d /= len;
        var side = d.Cross(Vector3.Up).Normalized(); var up = side.Cross(d); float mouth = s.Kind.Name == "Edict" ? 46 : 22, end = Math.Clamp(foe.Kind.Length * 0.17f, 26, 120); var own = s.You ? SpaceLook.You : SpaceLook.Foe; var c = new Vector3(0.52f, 0.62f, 0.66f) * 0.78f + own * 0.16f; int seed = s.Index * 17 + 3;
        const int Many = 22; float point = Metre, least = 1.1f * point; float Wide(float x) => Math.Max(float.Lerp(mouth, end, x) * (0.72f + 0.28f * MathF.Abs(2 * x - 1)), 5 * point); Vector3 Place(float x) => from + d * (len * x); // from far away as wide as a line that one cannot overlook
        for (int i = 0; i < Many; i++) // the body: soft, with bands of light that run home
        {
            float a = i / (float)Many, b = (i + 1) / (float)Many, m = (a + b) / 2, band = 0.55f + 0.45f * MathF.Sin(m * len * 0.0105f + t * 9.5f), hum = 0.92f + 0.08f * MathF.Sin(t * 41 + i); float k = strong * hum;
            Fx.Piece(Place(a), Place(b), Wide(a), Wide(b), c * (0.34f * k * (0.6f + 0.4f * band)), 0.9f); Fx.Piece(Place(a), Place(b), Wide(a) * 0.42f, Wide(b) * 0.42f, c * (0.62f * k * band), 0.9f); float core = Math.Max(3.2f, least); Fx.Piece(Place(a), Place(b), core, core, c * (1.9f * k * (0.35f + 0.65f * band)));
        }
        int hoops = Math.Clamp((int)(len / 170), 3, 14); for (int q = 0; q < hoops; q++) // hoops that slide home: whatever is in them is being pulled
        {
            float x = 1 - Frac((q + t * 150 / 170) / hoops), r = Wide(x) * 1.35f, thin = Math.Max(1.8f, 0.8f * point); var bright = c * (1.5f * strong * Soft(0, 0.08f, x) * Soft(0, 0.05f, 1 - x)); Vector3 At(int i) { float w = i * Mathf.Tau / 16; return Place(x) + (side * MathF.Cos(w) + up * MathF.Sin(w)) * r; } for (int i = 0; i < 16; i++) Fx.Piece(At(i), At(i + 1), thin, thin, bright);
        }
        for (int q = 0; q < 3; q++) { Vector3 P(float x) { float w = q * Mathf.Tau / 3 + x * len * 0.0052f + t * 2.6f, r = Wide(x) * (0.80f + 0.08f * MathF.Sin(t * 23 + x * 40 + q)); return Place(x) + (side * MathF.Cos(w) + up * MathF.Sin(w)) * r; } var last = P(0); for (int i = 1; i <= 40; i++) { var p = P(i / 40f); Fx.Piece(last, p, 1.3f, 1.3f, c * (0.8f * strong)); last = p; } }
        for (int i = 0; i < 44; i++) // dust, dragged along, quicker the nearer it comes
        {
            float x = Frac(t * (0.10f + 0.08f * H(seed, i)) + H(seed, i + 60)), at = 1 - x * x; float w = H(seed, i + 120) * Mathf.Tau + t * 0.7f, r = Wide(at) * (0.5f + 1.5f * H(seed, i + 180)); var p = Place(at) + (side * MathF.Cos(w) + up * MathF.Sin(w)) * r; float long_ = 5 + 34 * x; Fx.Streak(p + d * long_, p, 0.8f, 2.2f, new Vector3(0.9f, 0.96f, 0.92f) * (strong * Math.Min(1, 4 * x) * (0.4f + 0.6f * H(seed, i + 240))));
        }
        for (int i = 0; i < 5; i++) { float x = Frac(t * 0.16f + i / 5f); var p = Place(1 - x); if (held > 0) Field.Hole(p, 150 + 90 * x, 0.14f * held * MathF.Sin(x * MathF.PI), 0.26f * held * MathF.Sin(x * MathF.PI)); } // the gas below it is dragged home as well
        if (Parts.FireLight) { for (float x = 200; x < len; x += 420) Field.Light(from + d * x, c * (0.75f * strong), 330); Lamp(to + (from - to).Normalized() * 60 + Vector3.Up * 60, c, 5 * strong * held, 460); }
        Fx.Glow(from, Math.Max(mouth * 1.7f, 9 * point), c * (2.4f * strong), 0.8f, 16); Fx.Glow(to, end * 1.1f, c * (0.8f * strong * held), 0.4f, 30);
        if (s.Kind.Name == "Edict") for (int i = 0; i < 9; i++) foreach (int sd in new[] { -1, 1 }) { float run = 0.35f + 0.65f * MathF.Pow(0.5f + 0.5f * MathF.Sin(t * 8 - i * 0.75f), 2); Fx.Glow(s.World(new Vector3(sd * 118, 0, -1300 + i * 108)), 34, new Vector3(1.5f, 0.24f, 0.12f) * (strong * run), 0.7f, 10); } // the magnet down both walls of its dock, burning deeper and deeper in
        if (held <= 0) return;
        // the ship it has leans into it and shudders: it wants to get away
        float lean = Mathf.DegToRad(6) * held * (1 + 0.06f * MathF.Sin(t * 31)); var axis = Vector3.Up.Cross(way with { Y = 0 }).Normalized(); foe.Node.Transform = new Transform3D(new Basis(axis, lean) * foe.Node.Basis, foe.Node.Position + new Vector3(MathF.Sin(t * 37), 0, MathF.Cos(t * 33)) * (0.9f * held));
    }
}
