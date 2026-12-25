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
    internal static readonly Vector3 Soot = new(0.022f, 0.021f, 0.018f), Ash = new(0.050f, 0.051f, 0.047f);

    internal static float H(int a, int b = 0) { uint h = unchecked((uint)(a * 374761393 + b * 668265263)); h = unchecked((h ^ (h >> 13)) * 1274126177u); h ^= h >> 16; return (h & 0xffffff) / 16777216f; }
    internal static Vector3 HV(int a, int b) => new(H(a, b) - 0.5f, H(a, b + 101) - 0.5f, H(a, b + 202) - 0.5f);
    /// <summary>0 before a, 1 after b, soft in between.</summary>
    static float Soft(float a, float b, float x) => Mathf.SmoothStep(a, b, x);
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
    public void HullHit(Func<float, Vector3> was, Vector3 back, float wide, float age, int seed, float share = 1)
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
        if (age < 0.10f) { float k = 1 - age / 0.10f; Fx.Glow(at + back * r * 0.3f, wide * 1.5f, new Vector3(3.2f, 2.7f, 1.9f) * k, 1.6f, wide * 0.4f); }
        if (light > 0.002f)
        {
            Fx.Glow(at + back * r * 0.3f, wide * 2.4f, new Vector3(1.0f, 0.72f, 0.36f) * light, 0.25f, wide * 0.8f);
            if (Parts.FireLight) Field.Light(at, FireLight * 21 * light, Math.Max(wide * 3.2f, 300)); Lamp(at + back * r * 0.7f + up * r * 0.6f, FireLit, 42 * light, Math.Max(wide * 3.2f, 300) * FieldReach);
        }
        Field.Hole(at, wide * 1.9f * Curve(age, [0, 0.4f], [0.3f, 1]), Curve(age, [0, 0.1f, 1.5f, 4], [0, 0.9f, 0.6f, 0]), Curve(age, [0, 0.1f, 1.2f, 3], [0, 0.9f, 0.4f, 0]));
        Sparks(at, back, wide, age, seed, 46, 1);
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
