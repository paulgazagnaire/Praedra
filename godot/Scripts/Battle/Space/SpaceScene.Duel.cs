using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Ships that fly as a battle log says: engines, trails, jets, wakes. All of it is worked out from the moment alone (SpaceFlight), so a picture does not depend on the pictures before it.
/// The log decides when an engine burns and how hard; how that looks is decided here (checks M2, M7, L15, L20 of 24-the-bar.md and 26-the-look.md).
/// </summary>
public partial class SpaceScene
{
    const float Tenth = 0.1f; // seconds between two puffs of a trail or a jet

    /// <summary>Where a ship stood, and how it was turned, at a moment; without its lean.</summary>
    static Transform3D Stood(SpaceFlight f, float t) => new(new Basis(Vector3.Up, -Mathf.DegToRad(f.Nose(t))), f.Place(t));

    const float Idles = 0.24f; // how brightly an engine that works glows while the ship glides
    readonly Vector4[] _mouths = new Vector4[8]; // where the engines of the ship in hand are (units), and how brightly each still burns
    void Fly(SpaceShip s, float t)
    {
        const float U = SpaceLook.Unit; var k = s.Kind; var fl = s.Flight; float power = fl.Main(t) * s.Power * s.Shown, on = power > 0 ? fl.Burning(t) : -1, part = SpaceFlight.Flame(on) * (0.5f + 0.5f * power), flare = on < 0.4f ? 1 : Math.Clamp((SpaceFlight.Flame(on) - 0.125f) / 0.475f, 0, 1), spark = Mathf.SmoothStep(0.08f, 0.18f, on); // first a blue glow, then a white spark at every engine, then the flame (check L15)
        var (_, half, b) = Burn.TryGetValue(k.Name, out var own) ? own : (0, Math.Clamp(k.Size.X * 0.055f, 9, 46) / U, 1.4f); var f = s.Forward;
        float left = 0; int many = Math.Min(8, k.Engines.Length); for (int i = 0; i < many; i++) { _mouths[i] = new Vector4(k.Engines[i].X / U, k.Engines[i].Y / U, k.Engines[i].Z / U, Nozzle(s, i, t)); left += _mouths[i].W / many; }
        s.Lit.SetShaderParameter("mouths", _mouths); s.Lit.SetShaderParameter("mouth_n", left < 1 ? many : 0); float light = on < 0 ? 0 : power * (0.8f + 0.7f * flare) * left; s.Hull.SetShaderParameter("engines_on", light); float idles = s.Power > 0 ? Idles * s.Shown : 0; s.Lit.SetShaderParameter("engines_on", on < 0 ? idles : 0.35f + 0.65f * power);
        if (on < 0 && idles > 0 && !Painted) for (int i = 0; i < k.Engines.Length; i++) { float lit = i < many ? _mouths[i].W : 1; if (lit > 0) Fx.Glow(s.World(k.Engines[i]) - f * 0.1f * U, half * 1.7f * U, SpaceLook.Engine * b * lit * idles, 0.9f, 27); } // a ship that glides: whoever looks can still count the engines that work, and a dead one is black
        if (on >= 0)
        {
            float len = part * k.Length / Seen, wide = half * U * (1 + 0.6f * flare);
            for (int i = 0; i < k.Engines.Length; i++)
            {
                float lit = i < many ? _mouths[i].W : 1; if (lit <= 0) continue; var p = s.World(k.Engines[i]);
                Fx.Flame(p + f * 0.12f * U, p - f * (len * (0.4f + 0.6f * lit) + Math.Max(0, k.Length * 0.5f - k.Engines[i].Z)), wide, SpaceLook.Engine * b * lit * (0.7f + 0.5f * flare), 0.13f * i + 0.31f + s.Phase); if (!Painted) Fx.Glow(p - f * 0.15f * U, half * (3 + 2 * flare) * U, SpaceLook.Engine * b * lit * (0.36f + 0.3f * flare) * (0.4f + 0.6f * power), 0.9f * spark, 27);
            }
            float w = k.Wake;
            if (Parts.FireLight) Field.Light(s.World(new Vector3(0, 0, k.Length * 0.5f)) - f * len * 0.3f, new Vector3(0.12f, 0.46f, 1.0f) * (k.Length > 600 ? 6.0f : k.Length > 350 ? 3.2f : 4.0f) * light, Math.Max(4.5f, w * 2.1f) * U * (1 + 0.5f * flare));
        }
        if (Painted) return;
        Trail(s, t, half * U, b); Jets(s, t); Wake(s, t);
    }

    /// <summary>How much of a flame's drawn length the eye sees (measured on a black ground, check M7).</summary>
    const float Seen = 0.93f;

    /// <summary>What the engines leave behind: a thin line of glowing gas from each, which hangs where it was blown out, widens and fades. When they stop, nothing new is added and the ship flies away from it
    /// (check M7, last sentence).</summary>
    void Trail(SpaceShip s, float t, float half, float bright)
    {
        float sight = InSight(s, t); bright *= sight;
        const float Lasts = 7; var fl = s.Flight; var engines = s.Kind.Engines; float wide = half * 1.5f, apart = Math.Clamp(wide * 0.8f / Math.Max(1, fl.Ship.TopSpeed), 0.1f, 0.6f); // seconds between two spots of it: they run into one another
        foreach (var (from, to, full) in fl.Burns)
        {
            if (from > t || full < t - Lasts) continue;
            for (int n = (int)MathF.Ceiling(Math.Max(from, t - Lasts) / apart); n * apart <= Math.Min(full, t); n++)
            {
                float then = n * apart, old = t - then, left = 1 - old / Lasts, power = fl.Main(then + 0.01f) * InSight(s, then); var was = Stood(fl, then); var back = was.Basis.Z * (s.Kind.Length * 0.12f * (1 - MathF.Exp(-old * 1.4f)));
                float r = wide * (1 + old * 0.40f); var c = SpaceLook.Engine.Lerp(new Vector3(0.75f, 0.85f, 1), 0.35f) * bright * (0.30f * power * left * left / (1 + old * 0.40f) * Math.Min(1, old / 0.3f));
                for (int e = 0; e < engines.Length; e++) if (Nozzle(s, e, then) is > 0 and var lit) Fx.Glow(was * engines[e] + back, r, c * lit, 0, 0);
            }
        }
    }

    /// <summary>The jets that turn, brake and hold a ship: thin grey puffs that leave on the side away from the push.</summary>
    void Jets(SpaceShip s, float t)
    {
        const float Lasts = 0.95f; var fl = s.Flight; var k = s.Kind; float sight = InSight(s, t), size = 7 + k.Length * 0.020f, far = 45 + k.Length * 0.16f;
        for (int n = (int)MathF.Ceiling(Math.Max(0, t - Lasts) / Tenth); n * Tenth <= t; n++)
        {
            float then = n * Tenth, old = (t - then) / Lasts; var (power, push) = fl.Jet(then); power *= sight; if (power < 0.04f) continue;
            float a = Mathf.DegToRad(push + 180); var way = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)); var was = Stood(fl, then); var local = was.Basis.Transposed() * way;
            // the two of the four corners that look that way: both on one side when it is pushed sideways, both at the bow when it brakes
            Span<float> score = stackalloc float[4]; for (int i = 0; i < 4; i++) score[i] = (i % 2 == 0 ? 1 : -1) * local.X + (i < 2 ? 1 : -1) * local.Z;
            for (int two = 0; two < 2; two++)
            {
                int best = 0; for (int i = 1; i < 4; i++) if (score[i] > score[best]) best = i; score[best] = -9; bool ahead = Math.Abs(local.Z) > Math.Abs(local.X);
                var from = new Vector3((best % 2 == 0 ? 1 : -1) * k.Size.X * (ahead ? 0.30f : 0.46f), 0, (best < 2 ? 1 : -1) * k.Length * (ahead ? 0.46f : 0.36f));
                var p = was * from + way * (far * (1 - MathF.Exp(-old * 2.6f))) + fl.Speed(then) * (0.6f * (t - then));
                Fx.Puff(p, size * (0.32f + 1.55f * old), new(0.24f, 0.255f, 0.26f), 0.46f * (0.35f + 0.65f * power) * (1 - old) * (1 - old), Frac(n * 0.37f + two * 0.5f + s.Phase), 0, n * 0.7f, 18);
                if (t - then < Tenth) { var mouth = s.Node.Transform * from; Fx.Streak(mouth, mouth + way * far * 0.34f, size * 0.16f, size * 0.42f, new Vector3(0.34f, 0.38f, 0.41f) * (0.35f + 0.65f * power), 0.5f); } // the jet itself, narrow where it leaves the hull
            }
        }
    }
    /// <summary>How much of a ship the Hand sees (0 to 1). What a ship leaves behind goes out with it when it gets lost in the gas, and nothing is added while nobody sees it.</summary>
    float InSight(SpaceShip s, float t) => _war?.Shown(s.Index, Math.Min(t, s.Flight.Dead - 0.01f)) ?? 1;
    static float Frac(float x) => x - MathF.Floor(x);

    /// <summary>The wake follows the way the ship came, not the way it looks: it is strong where the ship was fast and closes with time. Slow: a moving ship's wake closes more slowly than the one
    /// in the target pictures, because its length is what shows how fast the ship goes.</summary>
    void Wake(SpaceShip s, float t)
    {
        const float U = SpaceLook.Unit; const int N = 40; const float Slow = 0.6f; var k = s.Kind; var fl = s.Flight; float sight = InSight(s, t), w = k.Wake * U, top = Math.Max(20, fl.Ship.TopSpeed), most = 22 * w / top / Slow;
        Span<(Vector3 at, Vector3 way, float x, float strong)> band = stackalloc (Vector3, Vector3, float, float)[N]; var way = s.Forward;
        for (int i = 0; i < N; i++)
        {
            float old = most * i / (N - 1), then = Math.Max(0, t - old); var v = fl.Speed(then); float fast = v.Length() / top; if (fast > 0.02f) way = v / v.Length();
            band[i] = (fl.Place(then) - way * (k.Length * 0.3f), way, old * top / w * Slow, Mathf.SmoothStep(0.03f, 0.55f, fast) * (then > 0 ? sight * InSight(s, then) : 0));
        }
        Field.Band(band, w * 9);
    }
}
