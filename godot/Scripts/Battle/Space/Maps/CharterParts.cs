using System;
using Godot;
using Paint = PraedraViewer.Battle.Space.SpaceKit.Paint;

namespace PraedraViewer.Battle.Space;

/// <summary>What the Hand has built over its capital: the Tabularium, the lift stations, the guard platforms. Ivory hull, slate, one red band, pale gold light in the windows. Metres; screens only.</summary>
static class CharterParts
{
    public static readonly Paint Ivory = new(0.34f, 0.325f, 0.295f, 0.06f), Pale = new(0.44f, 0.43f, 0.40f, 0.04f), Slate = new(0.105f, 0.125f, 0.150f, 0.08f), Dark = new(0.045f, 0.052f, 0.062f, 0.05f), Red = new(0.33f, 0.030f, 0.022f, 0.08f), Rock = new(0.120f, 0.112f, 0.100f, 0), Brass = new(0.30f, 0.21f, 0.09f, 0.10f);
    static readonly Color Gold = new(1f, 0.84f, 0.56f), White = new(0.92f, 0.96f, 1f), Signal = new(1f, 0.10f, 0.05f); static readonly Vector3 Y = Vector3.Up;
    static Paint Lit(Color c, float strong) => new(c, 0, 0, strong, 0);

    /// <summary>The first moon: hollowed out, plated over in rows, a lit window behind every gap. At its top the great well one looks down into: gallery under gallery of sealed books. radius: 800 m.</summary>
    public static void Tabularium(SpaceKit k, float radius = 800)
    {
        Vector3 On(float down, float round, float r) { float a = Mathf.DegToRad(down), b = Mathf.DegToRad(round); return new Vector3(MathF.Sin(a) * MathF.Sin(b), MathF.Cos(a), MathF.Sin(a) * MathF.Cos(b)) * r; }
        const float Mouth = 21; // degrees from its pole to the rim of the well
        // the old rock: it still shows where a plate is missing
        for (int i = 0; i < 26; i++) for (int j = 0; j < 60; j++)
        {
            float d0 = Mouth + (180 - Mouth) * i / 26f, d1 = Mouth + (180 - Mouth) * (i + 1) / 26f, r0 = j * 6, r1 = r0 + 6; float Bump(float d, float r) => radius - 26 + 13 * (SpaceNoise.Cloud(On(d, r % 360, 5.5f), 4) - 0.5f) * 2; Vector3 V(float d, float r) => On(d, r, Bump(d, r));
            k.Part(); k.Face(V(d0, r0), V(d0, r1), V(d1, r1), V(d1, r0), On((d0 + d1) / 2, r0 + 3, 1), Rock, false);
        }
        // the plates, row under row, and the windows in the gaps between the rows
        const float High = 104, Gap = 20; float step = Mathf.RadToDeg(High / radius); int rows = (int)((176 - Mouth) / step); for (int i = 0; i < rows; i++)
        {
            float top = Mouth + 1.5f + i * step, low = top + Mathf.RadToDeg((High - Gap) / radius), mid = (top + low) / 2, wide = Mathf.Tau * radius * MathF.Sin(Mathf.DegToRad(mid)); int n = Math.Max(6, (int)(wide / 148)); bool belt = MathF.Abs(mid - 72) < step * 0.5f, waist = MathF.Abs(mid - 72 - step) < step * 0.5f; float shift = k.R(0, 360f / n), lift = waist ? -30 : 0;
            for (int j = 0; j < n; j++)
            {
                if (!belt && !waist && k.Chance(0.045f)) continue; float a = shift + j * 360f / n, b = shift + (j + 1) * 360f / n - Mathf.RadToDeg(5 / radius) / MathF.Sin(Mathf.DegToRad(mid)); bool half = k.Chance(0.4f); float cut = half ? Mathf.Lerp(a, b, k.R(0.3f, 0.7f)) : b;
                foreach (var (s, e) in half ? new[] { (a, cut - 0.35f), (cut, b) } : [(a, b)]) { var p = belt ? Red : waist ? Dark : k.Chance(0.13f) ? Slate : k.Chance(0.3f) ? Pale : Ivory; Plate(top, low, s, e, radius + lift + k.R(-3, 5) - 12, radius + lift + k.R(0, 7), p with { Colour = p.Colour * k.R(0.82f, 1.12f) }); }
            }
            float sill = low + step * 0.5f * Gap / High; int lamps = (int)(wide / 17); if (i < rows - 1) for (int j = 0; j < lamps; j++) { if (k.Chance(0.16f)) continue; float r = j * 360f / lamps, half2 = 180f / lamps * 0.62f, tall = step * Gap / High * 0.26f; k.Part(); k.Face(On(sill - tall, r - half2, radius - 9), On(sill - tall, r + half2, radius - 9), On(sill + tall, r + half2, radius - 9), On(sill + tall, r - half2, radius - 9), On(sill, r, 1), Lit(k.Chance(0.14f) ? White : Gold, k.R(0.10f, 0.42f)), false); }
        }
        // pilasters from pole to pole
        for (int j = 0; j < 12; j++) for (int i = 0; i < 26; i++) { float a = j * 30 + 9, d0 = Mouth + 2 + i * 5.9f, half2 = Mathf.RadToDeg(13 / radius) / MathF.Sin(Mathf.DegToRad(d0 + 3)); if (d0 > 172) break; Plate(d0, d0 + 5.7f, a - half2, a + half2, radius - 6, radius + 19, j % 3 == 0 ? Pale : Ivory with { Colour = Ivory.Colour * 0.86f }); }
        // houses, masts and guns between them
        for (int i = 0; i < 230; i++)
        {
            float d = Mouth + 6 + 120 * MathF.Pow(k.R(), 0.8f), a = k.R(0, 360); if (MathF.Abs(d - 76) < 9) continue; var up = On(d, a, 1); var x = Y.Cross(up).Normalized(); var z = up.Cross(x); float w = k.R(14, 44), l = k.R(14, 60), h = k.R(8, 34); k.Block(up * (radius + h / 2 - 2), x, up, z, new Vector3(w / 2, h / 2 + 3, l / 2), k.Chance(0.3f) ? Slate : k.Chance(0.4f) ? Pale : Ivory);
            if (k.Chance(0.35f)) for (int q = 0; q < 4; q++) k.Block(up * (radius + h * 0.55f) + x * (w * 0.51f) + z * (l * (q - 1.5f) * 0.22f), x, up, z, new Vector3(0.8f, 2.2f, l * 0.07f), Lit(Gold, 0.3f)); if (k.Chance(0.10f)) { k.Pipe(up * (radius + h), up * (radius + h + k.R(40, 110)), 2.2f, Pale, 5, 0.8f, false); k.Lamp(up * (radius + h + 40), up, 8, Signal, 0.7f); }
        }
        // the well: its rim, then gallery under gallery
        float rim = radius * MathF.Sin(Mathf.DegToRad(Mouth)), edge = radius * MathF.Cos(Mathf.DegToRad(Mouth)); const int Sides = 48; Vector3 C(float r, float y, float a) => new(r * MathF.Sin(a), y, r * MathF.Cos(a));
        void Ring(float r0, float y0, float r1, float y1, Vector3 to, Paint p, int each = 1, float share = 1) { for (int j = 0; j < Sides; j += each) { float a = j * Mathf.Tau / Sides, b = a + each * Mathf.Tau / Sides * share; k.Part(); var m = C(1, 0, (a + b) / 2); k.Face(C(r0, y0, a), C(r0, y0, b), C(r1, y1, b), C(r1, y1, a), to == Vector3.Zero ? -m : to == Vector3.One ? m : to, p with { Colour = p.Colour * k.R(0.88f, 1.08f) }); } }
        Ring(rim + 26, edge - 14, rim + 26, edge + 26, Vector3.One, Pale); Ring(rim + 26, edge + 26, rim - 16, edge + 26, Y, Pale); Ring(rim - 16, edge + 26, rim - 16, edge - 34, Vector3.Zero, Red); for (int j = 0; j < 24; j++) { float a = j * Mathf.Tau / 24; k.Wedge(C(rim + 6, edge + 22, a), new Vector3(20, 34, 20), new(0.6f, 0.6f), Ivory); k.Lamp(C(rim - 2, edge + 60, a), Y - C(0.8f, 0, a), 9, White, 0.9f); }
        float y = edge - 34, r2 = rim - 16; for (int g = 0; g < 9; g++)
        {
            const float Tall = 62; float inner = r2 - 19; for (int j = 0; j < 96; j++) { float a = (j + 0.5f) * Mathf.Tau / 96; if (j % 8 == 0) { k.Block(C(r2 - 3, y - Tall / 2, a), new Vector3(MathF.Cos(a), 0, -MathF.Sin(a)), Y, C(1, 0, a), new Vector3(4, Tall / 2, 7), Pale); continue; } for (int q = 0; q < 4; q++) { float w = Mathf.Tau * r2 / 96 * 0.42f; var tone = k.Chance(0.30f) ? new Paint(0.26f, 0.045f, 0.030f, 0) : k.Chance(0.4f) ? new Paint(0.30f, 0.20f, 0.09f, 0) : new Paint(0.17f, 0.10f, 0.055f, 0); k.Block(C(r2, y - 9 - q * 14.5f, a), new Vector3(MathF.Cos(a), 0, -MathF.Sin(a)), Y, C(1, 0, a), new Vector3(w, 5.4f, 5), tone with { Colour = tone.Colour * k.R(0.7f, 1.3f) }, 16); } }
            Ring(r2 + 5, y, r2 + 5, y - Tall, Vector3.Zero, Dark); Ring(r2 - 4, y - 1, r2 - 7, y - 4, Vector3.Zero, Lit(Gold, 0.55f), 1, 0.8f); Ring(r2 + 5, y - Tall, inner, y - Tall, Y, Brass); Ring(inner, y - Tall, inner, y - Tall - 5, Vector3.Zero, Pale); for (int j = 0; j < 8; j++) k.Shine(C(r2 - 60, y - 8, j * Mathf.Tau / 8), Vector3.Zero, Gold, 3.2f, 210);
            y -= Tall; r2 = inner - 4;
        }
        Ring(r2, y, 0.1f, y, Y, Dark); k.Pipe(new Vector3(0, y, 0), new Vector3(0, y + 300, 0), 9, Brass, 12); for (int q = 0; q < 6; q++) { k.Pipe(new Vector3(0, y + 24 + q * 50, 0), new Vector3(0, y + 30 + q * 50, 0), 26 - q * 2, Lit(Gold, 0.8f), 16); } k.Shine(new Vector3(0, y + 240, 0), Vector3.Zero, Gold, 9, 420); k.Burn(new Vector3(0, y + 200, 0), 150, new Color(0.20f, 0.15f, 0.075f));

        void Plate(float d0, float d1, float a0, float a1, float r0, float r1, Paint p)
        {
            k.Part(); Vector3 a = On(d0, a0, r1), b = On(d0, a1, r1), c = On(d1, a1, r1), d = On(d1, a0, r1), a2 = On(d0, a0, r0), b2 = On(d0, a1, r0), c2 = On(d1, a1, r0), e2 = On(d1, a0, r0); var o = On((d0 + d1) / 2, (a0 + a1) / 2, 1); k.Face(a, b, c, d, o, p);
            k.Face(a, b, b2, a2, a - d, p); k.Face(d, c, c2, e2, d - a, p); k.Face(a, d, e2, a2, a - b, p); k.Face(b, c, c2, b2, b - a, p);
        }
    }

    /// <summary>A lift station: the drum the cable hangs from, a deck of docks with a red edge, cargo waiting on it, a crown with a beacon. 860 m across, 700 m high; the ships fly at its deck.</summary>
    public static void Station(SpaceKit k, int seed)
    {
        const float Deck = 430; for (int s = 0; s < 8; s++)
        {
            float a = s * Mathf.Tau / 8; Vector3 o = new(MathF.Sin(a), 0, MathF.Cos(a)), x = new(o.Z, 0, -o.X); bool arm = (s & 1) == 0; float far = arm ? Deck : Deck * 0.70f, half = arm ? 86 : 118;
            k.Block(o * (far / 2 + 60), x, Y, o, new Vector3(half, 17, far / 2 - 60), arm ? Ivory : Slate); k.Block(o * (far / 2 + 60) - Y * 34, x, Y, o, new Vector3(half * 0.7f, 18, far / 2 - 80), Dark); k.Block(o * far, x, Y, o, new Vector3(half + 4, 9, 5), Red);
            k.Beam(o * (far * 0.92f) - Y * 40, o * 96 - Y * 330, 20, 26, Y, Pale); k.Beam(o * (far * 0.55f) - Y * 46, o * 92 - Y * 230, 12, 16, Y, Slate);
            if (arm) { foreach (int e in new[] { -1, 1 }) { k.Block(o * (far - 60) + x * (e * (half + 26)), x, Y, o, new Vector3(24, 26, 74), Pale); k.Beam(o * (far - 150) + x * (e * (half + 22)) + Y * 40, o * (far + 60) + x * (e * (half + 22)) + Y * 40, 10, 14, Y, Slate); for (int q = 0; q < 5; q++) k.Lamp(o * (far - 120 + q * 40) + x * (e * (half - 6)) + Y * 24, Y - x * (e * 0.4f), 8, White, 0.8f); } k.Lamp(o * (far + 66) + Y * 46, o, 13, Signal, 0.9f); }
            for (int q = 0; q < 26; q++) { float f = k.R(170, far - 50), t = k.R(-half + 16, half - 16); var p = k.Chance(0.12f) ? Red : k.Chance(0.4f) ? Slate : k.Chance(0.5f) ? Ivory : Brass; k.Container(o * f + x * t + Y * (17 + 11), k.Chance(0.5f) ? o : x, Y, new Vector3(20, 20, k.R(36, 62)), p with { Colour = p.Colour * 0.9f }, true); }
            for (int q = 0; q < 14; q++) k.Block(o * (far * 0.5f + 60 + (q - 7) * (far - 150) / 15) + x * (half + 0.8f), o, Y, x, new Vector3(6, 4, 1), Lit(Gold, 0.35f)); k.Shine(o * 150 + Y * 170, o - Y * 0.9f, Gold, 9, 520);
        }
        // the drum, floor over floor of windows
        float[] r = [150, 158, 158, 132, 132, 104, 104, 60]; float[] h = [-330, -240, 120, 150, 262, 276, 330, 372]; for (int i = 0; i + 1 < r.Length; i++) k.Pipe(new Vector3(0, h[i], 0), new Vector3(0, h[i + 1], 0), r[i], i == 2 ? Red : i % 2 == 0 ? Ivory : Pale, 28, r[i + 1], i == r.Length - 2);
        void Floors(float rad, float from, float to, int n) { for (float f = from; f < to; f += 15) for (int j = 0; j < n; j++) { if (k.Chance(0.35f)) continue; float a = j * Mathf.Tau / n; Vector3 o = new(MathF.Sin(a), 0, MathF.Cos(a)); k.Block(o * (rad + 0.6f) + Y * f, new Vector3(o.Z, 0, -o.X), Y, o, new Vector3(4.2f, 2.8f, 1), Lit(k.Chance(0.2f) ? White : Gold, k.R(0.15f, 0.45f))); } } Floors(155, 34, 116, 56); Floors(131, 160, 256, 48); Floors(103, 284, 326, 36); Floors(155, -230, -60, 56);
        for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6 + 0.3f; Vector3 o = new(MathF.Sin(a), 0, MathF.Cos(a)); k.Wedge(o * 112 + Y * 262, new Vector3(34, 60, 34), new(0.6f, 0.6f), i % 2 == 0 ? Pale : Slate); k.Pipe(o * 60 + Y * 372, o * 60 + Y * k.R(430, 520), 3, Pale, 6, 1.2f, false); }
        k.Pipe(new Vector3(0, 372, 0), new Vector3(0, 560, 0), 9, Pale, 8, 3); k.Lamp(new Vector3(0, 566, 0), Y, 20, Signal, 1); foreach (int s in new[] { -1, 1 }) foreach (int e in new[] { -1, 1 }) k.Pipe(new Vector3(s * 26, -330, e * 26), new Vector3(s * 26, -760, e * 26), 5, Pale, 7, -1, false); for (int i = 0; i < 3; i++) k.Block(new Vector3(0, -400 - i * 130, 0), new Vector3(78, 14, 78), Slate);
    }

    /// <summary>A guard platform: a six-sided fort 460 m across with three gun houses.</summary>
    public static void Platform(SpaceKit k)
    {
        k.Pipe(new Vector3(0, -46, 0), new Vector3(0, 26, 0), 215, Slate, 6); k.Pipe(new Vector3(0, 26, 0), new Vector3(0, 40, 0), 222, Ivory, 6, 196); k.Pipe(new Vector3(0, -120, 0), new Vector3(0, -46, 0), 90, Dark, 6, 190); k.Pipe(new Vector3(0, -8, 0), new Vector3(0, 6, 0), 226, Red, 6); k.Wedge(new Vector3(0, 40, 0), new Vector3(110, 62, 110), new(0.66f, 0.66f), Pale); k.Pipe(new Vector3(0, 100, 0), new Vector3(0, 200, 0), 4, Pale, 6, 1.5f, false); k.Lamp(new Vector3(0, 204, 0), Y, 14, Signal, 1);
        for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + Mathf.Tau / 12; Vector3 o = new(MathF.Sin(a), 0, MathF.Cos(a)), x = new(o.Z, 0, -o.X); k.Pipe(o * 138 + Y * 40, o * 138 + Y * 54, 48, Dark, 18); k.Block(o * 136 + Y * 72, x, Y, o, new Vector3(34, 18, 40), Ivory); foreach (int s in new[] { -1, 1 }) k.Pipe(o * 170 + x * (s * 15) + Y * 76, o * 290 + x * (s * 15) + Y * 92, 6.5f, Slate, 8, 5); }
        for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6 + Mathf.Tau / 12; Vector3 o = new(MathF.Sin(a), 0, MathF.Cos(a)), x = new(o.Z, 0, -o.X); for (int q = 0; q < 12; q++) k.Block(o * 187.5f + x * ((q - 5.5f) * 14) - Y * 26, x, Y, o, new Vector3(4, 3, 1.5f), Lit(Gold, k.R(0.15f, 0.45f))); a += Mathf.Tau / 12; k.Lamp(new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * 205 + Y * 46, Y, 9, White, 0.8f); }
        k.Shine(new Vector3(0, 170, 0), -Y, White, 7, 380);
    }

    /// <summary>A piece of the orbital ring, 1,640 m of it: an arch over its canyon, houses on its terraces, ships at its docks. Seen from more than ten kilometres: nothing on it is smaller than 14 m.</summary>
    public static void RingPiece(SpaceKit k)
    {
        const float Long = 1640; Paint P(float white) => k.R() < white ? Pale with { Colour = Pale.Colour * k.R(0.8f, 1.1f) } : k.Chance(0.5f) ? Ivory with { Colour = Ivory.Colour * k.R(0.6f, 1f) } : Slate;
        k.Block(new Vector3(0, 205, 0), new Vector3(760, 46, 150), Pale); k.Block(new Vector3(0, 240, 0), new Vector3(300, 40, 90), Ivory); foreach (int e in new[] { -1, 1 }) k.Block(new Vector3(0, 196, e * 76.5f), new Vector3(560, 14, 3), Lit(Gold, 0.30f));
        foreach (int s in new[] { -1, 1 })
        {
            void House(float x, float foot, float z, float w, float h, float l, Paint p)
            {
                k.Block(new Vector3(s * x, foot + h / 2, z), new Vector3(w, h, l), p, 8); if (k.Chance(0.6f)) k.Block(new Vector3(s * x + k.R(-0.15f, 0.15f) * w, foot + h + 14, z + k.R(-0.2f, 0.2f) * l), new Vector3(w * 0.45f, 28, l * 0.4f), P(0.6f), 8); if (k.Chance(0.7f)) foreach (int e in new[] { -1, 1 }) for (int q = 0; q < (int)(h / 34); q++) if (k.Chance(0.7f)) k.Block(new Vector3(s * x + e * (w / 2 + 1), foot + 20 + q * 34, z + k.R(-0.1f, 0.1f) * l), new Vector3(2, 14, l * k.R(0.35f, 0.8f)), Lit(k.Chance(0.2f) ? White : Gold, k.R(0.12f, 0.34f)));
            }
            for (float z = -Long / 2 + 60; z < Long / 2 - 60;) { float l = k.R(110, 300); if (k.Chance(0.85f)) House(k.R(420, 520), 190, z + l / 2, k.R(110, 200), k.R(50, 190), l * 0.86f, P(0.5f)); z += l + k.R(10, 50); }
            for (float z = -Long / 2 + 40; z < Long / 2 - 80;) { float l = k.R(90, 260); if (k.Chance(s > 0 ? 0f : 0.75f)) House(k.R(760, 880), 90, z + l / 2, k.R(100, 220), k.R(30, 110), l * 0.84f, P(0.25f)); z += l + k.R(20, 90); }
            // the docks on the low terrace: walls between the berths, here and there a freighter
            for (int q = 0; q < 4; q++) { float z = (q - 1.5f) * 410; k.Block(new Vector3(s * 1215, 16, z), new Vector3(400, 92, 44), P(0.4f), 8); k.Block(new Vector3(s * 1215, 64, z), new Vector3(330, 4, 14), Lit(White, 0.16f)); if (k.Chance(0.55f)) { float w = k.R(60, 96), l = k.R(180, 300), x = s * k.R(1140, 1280), m = z + 205; k.Block(new Vector3(x, 20, m), new Vector3(l, 60, w), k.Chance(0.3f) ? Brass : Slate); k.Block(new Vector3(x + s * l * 0.42f, 58, m), new Vector3(50, 36, w * 0.7f), Pale); k.Block(new Vector3(x - s * l * 0.51f, 20, m), new Vector3(6, 26, w * 0.7f), Lit(White, 0.35f)); } }
            k.Beam(new Vector3(s * 1470, 60, -Long / 2), new Vector3(s * 1470, 60, Long / 2), 44, 60, Y, Pale, false); for (int q = 0; q < 2; q++) k.Wedge(new Vector3(s * 1470, 60, (q - 0.5f) * 820), new Vector3(90, 130, 90), new(0.5f, 0.5f), Ivory);
        }
    }
}
