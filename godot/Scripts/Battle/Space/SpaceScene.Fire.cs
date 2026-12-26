using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>What fire looks like in this battle: a shell that lands, a gun that fires, a shell on its way. All of it is worked out from how long ago it happened, never from the picture before.
/// The numbers are those of 24-the-bar.md (G, H, K, P) and 26-the-look.md (L16 to L20).</summary>
public partial class SpaceScene
{
    /// <summary>The colour of fire's own light on hulls and gas.</summary>
    static readonly Vector3 FireLight = new(1.0f, 0.70f, 0.33f);
    /// <summary>The same light on stone and steel: there it must end up as the pale yellow it is on the gas, because orange is the enemy's colour. FieldReach: how far a light on the gas goes, in its own reach.</summary>
    static readonly Vector3 FireLit = new(1.0f, 0.91f, 0.53f); const float FieldReach = 1.789f;
    /// <summary>The great blast of the biggest ships is white, hardly cream: over dark gas the colour of fire turns brown as it fades, and brown reads as the enemy's orange. Admiral, order 91.</summary>
    static readonly Vector3 FlashLight = new(1.0f, 0.97f, 0.90f);
    internal static readonly Vector3 Soot = new(0.022f, 0.021f, 0.021f), Ash = new(0.051f, 0.049f, 0.050f); // neither green nor brown: over the violet of The Storm a grey with a touch of yellow in it is olive

    internal static float H(int a, int b = 0) { uint h = unchecked((uint)(a * 374761393 + b * 668265263)); h = unchecked((h ^ (h >> 13)) * 1274126177u); h ^= h >> 16; return (h & 0xffffff) / 16777216f; }
    internal static Vector3 HV(int a, int b) => new(H(a, b) - 0.5f, H(a, b + 101) - 0.5f, H(a, b + 202) - 0.5f);
    /// <summary>0 before a, 1 after b, soft in between. A moment that has not come yet is infinite in a battle that is still being fought (a replay knows it already): then 0.
    /// SmoothStep would give back that infinity, and a trail of smoke came out black and without an end.</summary>
    static float Soft(float a, float b, float x) => Mathf.IsEqualApprox(a, b) ? x < a ? 0 : 1 : Mathf.SmoothStep(a, b, x);
    /// <summary>A curve through points (moment, value).</summary>
    internal static float Curve(float x, ReadOnlySpan<float> at, ReadOnlySpan<float> v)
    {
        if (x <= at[0]) return v[0]; for (int i = 1; i < at.Length; i++) if (x < at[i]) { float f = (x - at[i - 1]) / (at[i] - at[i - 1]); return Mathf.Lerp(v[i - 1], v[i], f); }
        return v[^1];
    }

    /// <summary>How wide the burst of a heavy shell gets on a ship of this length: a quarter of it (check H1), on small ships a little more.</summary>
    /// <summary>How much bigger the burst of a big gun's shell is.</summary>
    public static float BurstOf(float size) => Math.Clamp(MathF.Sqrt(size), 0.85f, 1.35f);
    public static float BurstWide(float length) => Math.Clamp(length * 0.40f, 88, 320);

    /// <summary>A heavy shell on a hull (checks H1, L16, L17). A flash of a tenth of a second; a burst, white at its heart and torn at its edge, that is full after half a second; cream and yellow fire in the folds
    /// for two seconds; then dark smoke, which stays behind when the ship flies on. at: where that spot of the hull is now. was: where it was so many seconds after the hit. back: towards the gun. share: how much of the light is its own, when several shells land at once.</summary>
    public void HullHit(Func<float, Vector3> was, Vector3 back, float wide, float age, int seed, float share = 1, string on = null)
    {
        if (age < 0 || age > 6) return; float r = wide * 0.5f; var at = was(age); var side = back.Cross(Vector3.Up).Normalized(); var up = Vector3.Up;
        // the smoke first: it lies behind the fire. Each cloud leaves the hull at its own moment and then stands still in space, more or less
        for (int i = 0; i < 7; i++)
        {
            float born = 0.06f + i * 0.30f, old = age - born; if (old <= 0) break; float lasts = 3.9f - 0.25f * i; if (old > lasts) continue; float x = old / lasts;
            var p = was(born).Lerp(was(Math.Min(age, born + 0.5f)), 0.6f) + (back * 0.30f + up * 0.55f + side * (H(seed, i + 300) - 0.5f) * 1.5f) * r * (0.55f + 1.6f * (1 - MathF.Exp(-old * 0.8f)));
            Bursts.Ball(p, r * (0.62f + 0.75f * MathF.Sqrt(x)) * (1 - 0.05f * i), Soot.Lerp(Ash, x), 0.95f * (1 - x) * Soft(0, 0.3f, old), 0.34f * Math.Max(0, 1 - old * 1.6f), H(seed, i + 310), 0.10f + 0.62f * x * x, old * 0.10f);
        }
        float grow = Curve(age, [0, 0.06f, 0.2f, 0.5f, 2.4f], [0.34f, 0.60f, 0.86f, 1.0f, 1.14f]), heat = Curve(age, [0, 0.08f, 0.25f, 0.6f, 1.2f, 1.8f, 2.4f], [1.9f, 1.65f, 1.25f, 0.92f, 0.56f, 0.30f, 0.0f]), gone = Curve(age, [0, 0.3f, 1.2f, 2.4f, 3.2f], [0.0f, 0.10f, 0.30f, 0.66f, 1.0f]), thick = 1 - Soft(2.0f, 3.2f, age);
        if (thick > 0)
        {
            // lobes round the heart, no two of one size, so that no two bursts have the same outline: the big ones burn in their folds, the small ones thrown out furthest are nearly all soot. The heart is the smallest and the hottest
            for (int i = 0; i < 10; i++)
            {
                bool far = i >= 4; float a = i * 2.4f + H(seed, 320) * 6, q = far ? 0.80f + 0.45f * H(seed, i + 321) : 0.52f, big = far ? 0.30f + 0.22f * H(seed, i + 330) : 0.52f + 0.22f * H(seed, i + 330);
                var o = (side * MathF.Cos(a) + up * MathF.Sin(a) * 0.75f + back * (far ? 0.7f * H(seed, i + 360) - 0.1f : 0.25f)) * r * q * grow;
                Bursts.Ball(at + o, r * big * grow, Ash * 0.8f, thick * (far ? 0.85f : 0.95f), heat * (far ? 0.26f + 0.42f * H(seed, i + 370) : 0.92f), H(seed, i + 340), gone + (far ? 0.12f : 0.06f), age * 0.12f + i);
            }
            Bursts.Ball(at + back * r * 0.30f + up * r * 0.12f * grow, r * 0.72f * grow, Ash * 0.8f, thick, heat * 1.62f, H(seed, 350), gone * 0.7f, age * 0.10f);
            float white = Curve(age, [0, 0.1f, 0.5f, 1.1f], [1, 0.9f, 0.42f, 0]); if (white > 0) Fx.Glow(at + back * r * 0.45f + up * r * 0.1f, r * 1.3f * grow, new Vector3(0.75f, 0.62f, 0.40f) * white, 0.5f, r * 0.5f);
        }
        float light = age < 0.05f ? 1 : MathF.Pow(Math.Max(0, 1 - age / 1.25f), 1.7f), flick = age > 0.4f ? 0.05f * (0.7f + 0.3f * MathF.Sin(age * 31 + seed)) * Soft(2.4f, 1.6f, age) : 0; light = Math.Max(light, flick) * share;
        if (age < 0.10f) { float k = 1 - age / 0.10f; Fx.Glow(at + back * r * 0.3f, wide * 0.85f, new Vector3(3.2f, 2.7f, 1.9f) * (k * share), 1.6f, wide * 0.4f); /* the shells of a salvo share it, or eight of them are a white disc wider than the ship */ }
        if (light > 0.002f)
        {
            Fx.Glow(at + back * r * 0.3f, wide * (1.0f + 0.35f * light), new Vector3(0.74f, 0.62f, 0.44f) * light, 0.25f, wide * 0.5f); // it hugs the burst: a glow as wide as the ship is a pale disc that hides it. It shrinks as it fades and is nearly white: a warm one turns to a brown smear over a dark planet
            if (Parts.FireLight) Field.Light(at, FireLight * 15 * light * (0.4f + 0.6f * light), Math.Max(wide * 2.6f, 300)); Lamp(at + back * r * 0.7f + up * r * 0.6f, FireLit, 42 * light, Math.Max(wide * 3.2f, 300) * FieldReach);
        }
        Field.Hole(at, wide * 1.9f * Curve(age, [0, 0.4f], [0.3f, 1]), Curve(age, [0, 0.1f, 1.5f, 4], [0, 0.9f, 0.6f, 0]), Curve(age, [0, 0.1f, 1.2f, 3], [0, 0.9f, 0.4f, 0]));
        Sparks(at, back, wide, age, seed, 46, 1); Plates(was, back, wide, age, seed, share); if (on == "Hauler") Ore(was, back, wide, age, seed, share);
    }

    /// <summary>What a heavy hit tears off the hull: ragged plates that tumble away with the ship's own speed, flash in the sun as they turn and glow at the edge at first. A salvo throws hardly more than one shell (share).</summary>
    void Plates(Func<float, Vector3> was, Vector3 back, float wide, float age, int seed, float share)
    {
        var from = was(0); var drift = (was(0.2f) - from) / 0.2f * 0.75f; int many = Math.Max(1, (int)MathF.Round(Math.Clamp(wide / 22, 4, 13) * Math.Min(1, share))); float seen = Math.Clamp(Across / 6000, 1, 1.5f);
        for (int i = 0; i < many; i++)
        {
            float life = 3.2f + 2.6f * H(seed, i + 910); if (age > life) continue; var d = (back * 0.8f + new Vector3(H(seed, i + 920) - 0.5f, H(seed, i + 930) * 0.75f, H(seed, i + 940) - 0.5f) * 2).Normalized();
            float v = wide * (0.16f + 0.62f * H(seed, i + 950) * H(seed, i + 960)), half = Math.Clamp(wide * (0.035f + 0.075f * H(seed, i + 970) * H(seed, i + 980)), 4, 24) * seen; var axis = HV(seed, i + 990).Normalized(); float turn = H(seed, i + 1000) * 6 + age * (1.2f + 4.5f * H(seed, i + 1010));
            var x = new Vector3(axis.Y, -axis.X, 0).Normalized().Rotated(axis, turn); var y = axis.Cross(x).Rotated(x, 0.9f); var steel = H(seed, i + 1020) < 0.4f ? new Vector3(0.090f, 0.088f, 0.080f) : new Vector3(0.21f, 0.21f, 0.20f);
            Fx.Plate(from + drift * age + back * wide * 0.10f + d * (v * (age + 0.45f * (1 - MathF.Exp(-age * 5)))), x * half, y * half * (0.45f + 0.4f * H(seed, i + 1030)), steel, Math.Min(1, (life - age) * 1.6f), H(seed, i + 1040), Math.Max(0, 1 - age / 1.3f));
        }
    }

    static readonly Vector3 Dust = new(0.30f, 0.255f, 0.19f);
    /// <summary>The Hauler carries rock: whatever hits it throws pale dust away from the hull, never so much that the ship is lost in it, and lumps of stone.</summary>
    void Ore(Func<float, Vector3> was, Vector3 back, float wide, float age, int seed, float share)
    {
        var from = was(0); var drift = (was(0.2f) - from) / 0.2f * 0.8f; float thick = MathF.Sqrt(Math.Min(1, share)), seen = Math.Clamp(Across / 6000, 1, 1.5f);
        for (int i = 0; i < 6; i++)
        {
            float old = age - i * 0.05f, lasts = 3.4f - 0.25f * i; if (old <= 0 || old > lasts) continue; float x = old / lasts; var d = back * 0.6f + new Vector3(H(seed, i + 1110) - 0.5f, H(seed, i + 1120) * 0.6f, H(seed, i + 1130) - 0.5f) * 2;
            Fx.Puff(from + drift * age + d * (wide * (0.25f + 1.25f * (1 - MathF.Exp(-old * 1.1f)))), wide * (0.16f + 0.34f * MathF.Sqrt(x)), Dust, 0.42f * thick * (1 - x) * Soft(0, 0.25f, old), H(seed, i + 1140), 0, H(seed, i + 1150) * 6 + old * 0.12f);
        }
        int many = Math.Max(2, (int)MathF.Round(12 * Math.Min(1, share))); for (int i = 0; i < many; i++)
        {
            float life = 3.5f + 2.4f * H(seed, i + 1210); if (age > life) continue; var d = (back * 0.7f + new Vector3(H(seed, i + 1220) - 0.5f, H(seed, i + 1230) * 0.7f, H(seed, i + 1240) - 0.5f) * 2).Normalized(); float v = wide * (0.10f + 0.40f * H(seed, i + 1250)), half = (4 + 9 * H(seed, i + 1260) * H(seed, i + 1270)) * seen;
            var axis = HV(seed, i + 1290).Normalized(); var side = new Vector3(axis.Y, -axis.X, 0).Normalized().Rotated(axis, H(seed, i + 1300) * 6 + age * (0.8f + 2.2f * H(seed, i + 1310))); Fx.Plate(from + drift * age + d * (v * (age + 0.45f * (1 - MathF.Exp(-age * 5)))), side * half, axis.Cross(side) * half * 0.8f, Dust, Math.Min(1, (life - age) * 1.6f), H(seed, i + 1320), 0);
        }
    }

    /// <summary>Sparks that fan back towards the gun: thin hot scratches, fast at first, gone within a second.</summary>
    void Sparks(Vector3 at, Vector3 back, float wide, float age, int seed, int many, float strong)
    {
        if (age > 1.1f) return;
        many = many * 3 / 2; for (int i = 0; i < many; i++)
        {
            float life = 0.35f + 0.75f * H(seed, i + 400); if (age > life) continue; var d = (back * 0.95f + new Vector3((H(seed, i + 500) - 0.5f) * 1.7f, (H(seed, i + 600) - 0.25f) * 1.5f, (H(seed, i + 700) - 0.5f) * 1.7f)).Normalized();
            float v = wide * (1.6f + 5.4f * H(seed, i + 800) * H(seed, i + 900)), far = wide * 0.12f + v * (1 - MathF.Exp(-(age + 0.02f) * 2.6f)) / 2.6f, len = Math.Clamp(v * (0.35f + 0.65f * MathF.Exp(-age * 2.6f)) * 0.095f, 10, 90), k = 1 - age / life;
            var p = at + d * far - Vector3.Up * age * age * 6; Fx.Streak(p, p + d * len, 0.55f, 1.0f, new Vector3(6.4f, 5.0f, 2.8f) * strong, Math.Min(1, 1.6f * k));
        }
    }
}
