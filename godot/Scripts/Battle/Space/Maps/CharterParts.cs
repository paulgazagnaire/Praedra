using System;
using Godot;
using Paint = PraedraViewer.Battle.Space.SpaceKit.Paint;

namespace PraedraViewer.Battle.Space;

/// <summary>What the Hand has built over its capital: the Tabularium, the lift stations, the guard platforms. Ivory hull, slate, pale gold light in the windows; one red band, but not round the Tabularium. Metres; screens only.</summary>
static class CharterParts
{
    public static readonly Paint Ivory = new(0.34f, 0.325f, 0.295f, 0.06f), Pale = new(0.44f, 0.43f, 0.40f, 0.04f), Slate = new(0.105f, 0.125f, 0.150f, 0.08f), Dark = new(0.045f, 0.052f, 0.062f, 0.05f), Red = new(0.33f, 0.030f, 0.022f, 0.08f), Rock = new(0.120f, 0.112f, 0.100f, 0), Brass = new(0.30f, 0.21f, 0.09f, 0.10f);
    static readonly Color Gold = new(1f, 0.84f, 0.56f), White = new(0.92f, 0.96f, 1f), Signal = new(1f, 0.10f, 0.05f); static readonly Vector3 Y = Vector3.Up;
    static Paint Lit(Color c, float strong) => new(c, 0, 0, strong, 0);

    /// <summary>The library in the first moon, a lantern in the dark: what was rock is hollowed out and built round, and the rest of the moon still hangs on its foot and up one flank (MoonCut). Ribs of dark stone run from its crown down into the rock, every fourth a spine that stands over both; between them tall windows, shelf over shelf behind them. At its top the great well one looks down into: gallery under gallery of sealed books.
    /// No band runs round it and no row of lights, or it is a battle station; no pale ribs and no round belly, or it is a gourd (strangers were asked, order 188). radius: 800 m at the height of the ships.</summary>
    public static void Tabularium(SpaceKit k, float radius = 800)
    {
        const float Mouth = 24, Foot = 146, High = 1.24f, Square = 3.1f; const int Ribs = 24; // degrees from its pole to the rim of the well and to where it goes into the rock; how much higher than wide; 2 is an egg, more is a drum
        float Swell(float down) { float a = Mathf.DegToRad(down); return MathF.Pow(MathF.Pow(MathF.Max(MathF.Sin(a), 0), Square) + MathF.Pow(MathF.Abs(MathF.Cos(a)) / High, Square), -1 / Square); }
        float Flat(float down, float round) { float off = Mathf.PosMod(round, 60) - 30; return Mathf.Lerp(1, 0.866f / MathF.Cos(Mathf.DegToRad(off)), 0.36f * SpaceNoise.Step(Mouth + 2, 52, down) * SpaceNoise.Step(Foot - 2, 128, down)); } // six sides, a spine at each corner; round at the well and at the foot
        Vector3 On(float down, float round, float r) { float a = Mathf.DegToRad(down), b = Mathf.DegToRad(round); return new Vector3(MathF.Sin(a) * MathF.Sin(b) * Flat(down, round), MathF.Cos(a), MathF.Sin(a) * MathF.Cos(b) * Flat(down, round)) * (r * Swell(down)); }
        const float GateTop = 50, GateLow = 115; bool Gate(float down, float round) => down > GateTop && down < GateLow && Mathf.PosMod(round + 45, 120) < 30; // three great gates into the reading halls, in every second side: from 75, 195 and 315 degrees, 30 wide
        float Turn(float metres, float down) => Mathf.RadToDeg(metres / (radius * Swell(down) * MathF.Max(MathF.Sin(Mathf.DegToRad(down)), 0.05f))); // so many metres to the side, in degrees round
        var stone = new Paint(0.104f, 0.099f, 0.090f, 0.12f); Paint Under(Paint p, float y0) { float under = Mathf.Lerp(1, 0.07f, SpaceNoise.Step(330, 470, -y0)); return p with { Colour = p.Colour * under, Rust = p.Rust * under, Burnt = 1 - under }; } // deep under the gas no shadow is kept (space_sun_at), and the sun would lie on its foot
        // the old rock, dark behind the glass
        for (int i = 0; i < 24; i++) for (int j = 0; j < 48; j++)
        {
            float d0 = Mouth + (180 - Mouth) * i / 24f, d1 = Mouth + (180 - Mouth) * (i + 1) / 24f, r0 = j * 7.5f, r1 = r0 + 7.5f; float Bump(float d, float r) => radius - 66 + 9 * (SpaceNoise.Cloud(On(d, r % 360, 5.5f), 4) - 0.5f) * 2; Vector3 V(float d, float r) => On(d, r, Bump(d, r)); if (Gate((d0 + d1) / 2, r0 + 3.75f) || Buried(V(d0, r0)) && Buried(V(d0, r1))) continue;
            k.Part(); k.Face(V(d0, r0), V(d0, r1), V(d1, r1), V(d1, r0), On((d0 + d1) / 2, r0 + 3.75f, 1), Under(Dark, On(d0, 0, radius).Y), false);
        }
        for (int j = 0; j < Ribs; j++)
        {
            const float Each = 360f / Ribs; float a = j * Each; bool spine = j % 4 == 0;
            for (float d = Mouth - 1; d < Foot; d += 5.8f) // a rib, and the crest on it
            {
                float d1 = MathF.Min(d + 5.75f, Foot), mid = (d + d1) / 2; if (Gate(mid, a - 1) || Gate(mid, a + 1) || Deep(On(d, a, radius))) continue; float broad = spine ? 17 : 6 + 6 * MathF.Sin(Mathf.DegToRad(mid)); var p = Under(stone with { Colour = stone.Colour * k.R(0.92f, 1.08f) }, On(mid, a, radius).Y);
                Plate(d, d1, a - Turn(broad, mid), a + Turn(broad, mid), radius - 70, radius - (spine ? 0 : 8), p); if (spine) Plate(d, d1, a - Turn(broad * 0.4f, mid), a + Turn(broad * 0.4f, mid), radius - 8, radius + 22, p with { Colour = p.Colour * 1.3f });
            }
            if (spine)
            { // it runs on over the crown
                var o = On(90, a, 1).Normalized(); var x = Y.Cross(o); var head = On(Mouth, a, radius - 14); k.Beam(head - Y * 30, head + Y * 215 - o * 18, 34, 46, o, stone); k.Beam(head + Y * 205 - o * 18, head + Y * 330 - o * 26, 13, 18, o, stone with { Colour = stone.Colour * 1.3f }); k.Lamp(head + Y * 336 - o * 26, Y, 15, Gold, 1);
            }
            // between two ribs: three windows side by side, shelves of books behind glass, one over the other; every bay begins at a height of its own, so that no row runs round; whole wings are walled up or lie dark
            float down = Mouth + 2.5f + 3 * k.R(); while (down < Foot - 3)
            {
                float end = MathF.Min(down + 3.5f + 1.5f * k.R(), Foot - 1), mid = (down + end) / 2, free = Each / 2 - Turn(13 + (spine ? 4 : 0), mid), c = a + Each / 2; if (free < 0.8f || Buried(On(down, c, radius))) { down = end; continue; }
                if (Gate(mid, c)) { down = MathF.Max(end, GateLow + 0.6f); continue; } if (Gate(end, c)) end = GateTop - 0.4f; float y0 = On(mid, c, radius).Y, wing = SpaceNoise.Cloud(On(mid, c, 1.7f) + Vector3.One * 9, 3), awake = Math.Clamp((wing - 0.42f) * 7, 0.16f, 1);
                void Front(float d0, float d1, float a0, float a1, float far, Paint p, bool worn) { k.Part(); k.Face(On(d0, a0, far), On(d0, a1, far), On(d1, a1, far), On(d1, a0, far), On((d0 + d1) / 2, (a0 + a1) / 2, 1), p, worn); }
                if (wing < 0.40f) { Front(down, end, c - free, c + free, radius - 40, Under(stone with { Colour = stone.Colour * k.R(0.55f, 0.75f) }, y0), true); down = end; continue; }
                for (int w = -1; w <= 1; w++)
                {
                    float m = c + w * free * 0.66f, half = free * 0.28f; bool dark = k.Chance(0.12f); for (int s = 0; s < 3; s++)
                    {
                        var tone = k.Chance(0.25f) ? new Color(1f, 0.36f, 0.12f) : k.Chance(0.12f) ? Gold : new Color(1f, 0.58f, 0.22f); float strong = (dark ? 0.15f : 1) * awake * k.R(0.05f, 0.22f);
                        Front(Mathf.Lerp(down, end - 0.45f, s / 3f), Mathf.Lerp(down, end - 0.45f, (s + 0.80f) / 3f), m - half, m + half, radius - 52, Lit(tone * 0.36f, MathF.Min(strong * 2.8f, 1)), false); // dark glass that glows: in the sun it stays a window
                    }
                }
                var bar = Under(stone with { Colour = stone.Colour * 0.7f }, y0); foreach (int w in new[] { -1, 1 }) Front(down, end - 0.05f, c + (w * 0.33f - 0.035f) * free, c + (w * 0.33f + 0.035f) * free, radius - 40, bar, true); Front(end - 0.40f, end - 0.05f, c - free, c + free, radius - 44, bar, true); down = end;
            }
        }
        for (float a = Flank - 44; a < Flank + 44; a += 2) { if (Math.Min(Crest(a), Crest(a + 2)) < 40) continue; Vector3 S(float round, float y) => Leans.Transposed() * (Way(round) * 780 + Y * y); k.Part(); k.Face(S(a, Seam + 6), S(a + 2, Seam + 6), S(a + 2, -Seam - 6), S(a, -Seam - 6), Way(a + 1), Rock, false); } // where the two pieces of its rock meet (MoonCut)
        // the gates: a pale frame, and deep inside gallery over gallery of a reading hall, the light of it falling out
        foreach (float side in new[] { 75f, 195f, 315f })
        {
            const float Wide = 30, Back = 615; var frame = Pale with { Colour = Pale.Colour * 0.55f, Rust = 0 }; var inside = stone with { Rust = 0 };
            for (int q = 0; q < 13; q++) { float d0 = Mathf.Lerp(GateTop, GateLow, q / 13f), d1 = Mathf.Lerp(GateTop, GateLow, (q + 1) / 13f); foreach (float e in new[] { 0f, Wide }) { var x = On(90, side + Wide / 2 + (e > 0 ? -90 : 90), 1); k.Part(); k.Face(On(d0, side + e, radius - 60), On(d0, side + e, Back), On(d1, side + e, Back), On(d1, side + e, radius - 60), x, inside); Plate(d0, d1 - 0.05f, side + e - 1.1f, side + e + 1.1f, radius - 72, radius + 12, frame); } }
            for (int q = 0; q < 6; q++) { float a0 = side + Wide * q / 6, a1 = side + Wide * (q + 1) / 6; k.Part(); k.Face(On(GateTop, a0, radius - 60), On(GateTop, a1, radius - 60), On(GateTop, a1, Back), On(GateTop, a0, Back), -Y, inside); k.Part(); k.Face(On(GateLow, a0, radius - 60), On(GateLow, a1, radius - 60), On(GateLow, a1, Back), On(GateLow, a0, Back), Y, inside); Plate(GateTop - 1.6f, GateTop + 0.8f, a0, a1 - 0.05f, radius - 72, radius + 12, frame); Plate(GateLow - 0.8f, GateLow + 1.8f, a0, a1 - 0.05f, radius - 72, radius + 12, frame); }
            const int Floors = 8; for (int g = 0; g < Floors; g++)
            {
                float d0 = Mathf.Lerp(GateTop, GateLow, g / (float)Floors), d1 = Mathf.Lerp(GateTop, GateLow, (g + 1f) / Floors); for (int q = 0; q < 6; q++) { float a0 = side + Wide * q / 6, a1 = side + Wide * (q + 1) / 6; k.Part(); k.Face(On(d1 - 0.7f, a0, Back + 46), On(d1 - 0.7f, a1, Back + 46), On(d1, a1, Back), On(d1, a0, Back), Y, Brass); k.Part(); k.Face(On(d1 - 1.5f, a0, Back + 47), On(d1 - 1.5f, a1, Back + 47), On(d1 - 0.5f, a1, Back + 47), On(d1 - 0.5f, a0, Back + 47), On(d1, (a0 + a1) / 2, 1), Lit(Gold * 0.5f, 0.75f), false); }
                for (int q = 0; q < 20; q++) for (int s = 0; s < 4; s++) { float a0 = side + Wide * (q + 0.10f) / 20, a1 = side + Wide * (q + 0.90f) / 20, s0 = Mathf.Lerp(d0 + 0.4f, d1 - 1.9f, s / 4f), s1 = Mathf.Lerp(d0 + 0.4f, d1 - 1.9f, (s + 0.8f) / 4f); if (q % 5 == 4) { if (s == 0) { k.Part(); k.Face(On(d0, a0, Back + 6), On(d0, a1, Back + 6), On(d1, a1, Back + 6), On(d1, a0, Back + 6), On(d1, a0, 1), frame, false); } continue; } var tone = k.Chance(0.4f) ? new Color(0.50f, 0.075f, 0.035f) : k.Chance(0.5f) ? new Color(0.50f, 0.25f, 0.08f) : new Color(0.38f, 0.17f, 0.06f); k.Part(); k.Face(On(s0, a0, Back + 2), On(s0, a1, Back + 2), On(s1, a1, Back + 2), On(s1, a0, Back + 2), On(s0, a0, 1), Lit(tone, k.R(0.20f, 0.60f)), false); }
            }
            foreach (float d in new[] { 64f, 90f }) k.Shine(On(d, side + Wide / 2, radius - 130), Vector3.Zero, Gold, 3, 420); for (int q = 0; q < 5; q++) k.Lamp(On(GateLow - 1, side + Wide * (q + 0.5f) / 5, radius + 14), Y, 8, White, 0.8f);
            for (int q = 0; q < 6; q++) foreach (float far in new[] { 628f, 658f }) { var at = On(GateLow - 0.6f, side + Wide * (q + 0.5f) / 6, far); var o = On(90, side + Wide / 2, 1).Normalized(); k.Block(at, Y.Cross(o), Y, o, new Vector3(19, 7, 7), Brass with { Colour = Brass.Colour * 0.5f }); k.Block(at + Y * 9, Y.Cross(o), Y, o, new Vector3(13, 2, 2.5f), Lit(Gold * 0.6f, 0.7f)); } // rows of desks, a lamp on each
            { var o = On(90, side + Wide / 2, 1).Normalized(); var was = k.At; k.At = new Transform3D(new Basis(-Y.Cross(o), Y, -o), On(GateLow, side + Wide * 0.56f, 760) + Y * 42); Freighter(k, (int)side); k.At = was; } // new books come in
        }
        // where the moon was cut for it: lamps along the benches, the mouths of old galleries, blocks that were never fetched
        foreach (var quarry in Quarries)
        {
            var o = Way(quarry.Round); var x = Y.Cross(o); for (int b = 0; b < quarry.Benches; b++)
            {
                float Bench = quarry.Bench, y0 = quarry.Top - Bench * b, far = quarry.Face + quarry.Tread * b, half = quarry.Half * (0.80f - 0.13f * b); for (int q = 0; q < 7; q++) if (k.Chance(!quarry.Lived ? 0.3f : b == 0 ? 1 : 0.6f)) k.Lamp(o * (far - 8) + x * ((q - 3) / 3f * half - 30 + k.R(-20, 20)) + Y * (y0 + 9), Y, 9, Gold, 0.9f);
                for (int q = 0; q < (quarry.Lived ? 2 : 0); q++) { float to = k.R(-half, half * 0.7f) - 30; k.Block(o * (far + 3) + x * to + Y * (y0 - Bench + 24), x, Y, o, new Vector3(9, 18, 5), Lit(new Color(1f, 0.46f, 0.14f) * 0.35f, 0.55f)); if (k.Chance(0.7f)) k.Block(o * (far + quarry.Tread * 0.5f) + x * (to + k.R(60, 120)) + Y * (y0 - Bench + 12), x, Y, o, new Vector3(k.R(14, 26), 13, 13), Rock with { Colour = Rock.Colour * 1.3f }); }
            }
        }

        // the well: its rim, then gallery under gallery
        float rim = radius * Swell(Mouth) * MathF.Sin(Mathf.DegToRad(Mouth)), edge = radius * Swell(Mouth) * MathF.Cos(Mathf.DegToRad(Mouth)); const int Sides = 48; Vector3 C(float r, float y, float a) => new(r * MathF.Sin(a), y, r * MathF.Cos(a));
        void Ring(float r0, float y0, float r1, float y1, Vector3 to, Paint p, int each = 1, float share = 1) { for (int j = 0; j < Sides; j += each) { float a = j * Mathf.Tau / Sides, b = a + each * Mathf.Tau / Sides * share; k.Part(); var m = C(1, 0, (a + b) / 2); k.Face(C(r0, y0, a), C(r0, y0, b), C(r1, y1, b), C(r1, y1, a), to == Vector3.Zero ? -m : to == Vector3.One ? m : to, p with { Colour = p.Colour * k.R(0.88f, 1.08f) }); } }
        Ring(rim + 26, edge - 14, rim + 26, edge + 26, Vector3.One, Pale); Ring(rim + 26, edge + 26, rim - 16, edge + 26, Y, Pale); Ring(rim - 16, edge + 26, rim - 16, edge - 34, Vector3.Zero, Red); for (int j = 0; j < 24; j++) { float a = j * Mathf.Tau / 24; k.Wedge(C(rim + 6, edge + 22, a), new Vector3(20, 34, 20), new(0.6f, 0.6f), Ivory); k.Lamp(C(rim - 2, edge + 60, a), Y - C(0.8f, 0, a), 9, White, 0.9f); }
        float y = edge - 34, r2 = rim - 16; for (int g = 0; g < 9; g++)
        {
            const float Tall = 62; float inner = r2 - 19; for (int j = 0; j < 96; j++) { float a = (j + 0.5f) * Mathf.Tau / 96; if (j % 8 == 0) { k.Block(C(r2 - 3, y - Tall / 2, a), new Vector3(MathF.Cos(a), 0, -MathF.Sin(a)), Y, C(1, 0, a), new Vector3(4, Tall / 2, 7), Pale); continue; } for (int q = 0; q < 4; q++) { float w = Mathf.Tau * r2 / 96 * 0.42f; var tone = k.Chance(0.30f) ? new Paint(0.26f, 0.045f, 0.030f, 0) : k.Chance(0.4f) ? new Paint(0.30f, 0.20f, 0.09f, 0) : new Paint(0.17f, 0.10f, 0.055f, 0); k.Block(C(r2, y - 9 - q * 14.5f, a), new Vector3(MathF.Cos(a), 0, -MathF.Sin(a)), Y, C(1, 0, a), new Vector3(w, 5.4f, 5), tone with { Colour = tone.Colour * k.R(0.7f, 1.3f) }, 1 | 2 | 8 | 16); } }
            Ring(r2 + 5, y, r2 + 5, y - Tall, Vector3.Zero, Dark); Ring(r2 - 4, y - 1, r2 - 7, y - 4, Vector3.Zero, Lit(Gold, 0.55f), 1, 0.8f); Ring(r2 + 5, y - Tall, inner, y - Tall, Y, Brass); Ring(inner, y - Tall, inner, y - Tall - 5, Vector3.Zero, Pale); for (int j = 0; j < 8; j++) k.Shine(C(r2 - 60, y - 8, j * Mathf.Tau / 8), Vector3.Zero, Gold, 3.2f, 210);
            y -= Tall; r2 = inner - 4;
        }
        Ring(r2, y, 0.1f, y, Y, Dark); k.Pipe(new Vector3(0, y, 0), new Vector3(0, y + 300, 0), 9, Brass, 12); k.Pipe(new Vector3(0, y + 60, 0), new Vector3(0, y + 285, 0), 13, Lit(Gold * 0.5f, 0.5f), 12); k.Shine(new Vector3(0, y + 240, 0), Vector3.Zero, Gold, 9, 420); k.Burn(new Vector3(0, y + 200, 0), 150, new Color(0.20f, 0.15f, 0.075f));

        void Plate(float d0, float d1, float a0, float a1, float r0, float r1, Paint p)
        {
            k.Part(); Vector3 a = On(d0, a0, r1), b = On(d0, a1, r1), c = On(d1, a1, r1), d = On(d1, a0, r1), a2 = On(d0, a0, r0), b2 = On(d0, a1, r0), c2 = On(d1, a1, r0), e2 = On(d1, a0, r0); var o = On((d0 + d1) / 2, (a0 + a1) / 2, 1); k.Face(a, b, c, d, o, p);
            k.Face(a, b, b2, a2, a - d, p); k.Face(d, c, c2, e2, d - a, p); k.Face(a, d, e2, a2, a - b, p); k.Face(b, c, c2, b2, b - a, p);
        }
    }

    // What is left of the first moon under and beside the Tabularium, metres from the middle of the library, as it leans. Where ships fly it stays within the library's own wall, and it is made in two pieces that end just over and just under that height, with a strip of the library's own shape between them: so the wall a ship finds there is the library's, and its circle in the rules is the whole truth.
    public const float Lean = -13; public static readonly Basis Leans = new(Vector3.Right, Mathf.DegToRad(Lean)); // the library leans to the player, so that one looks down its well; its rock leans with it
    public const float MoonSize = 980; public static readonly Vector3 MoonAt = new(-190, -750, 110);
    const float Flank = 270, Sill = -372, Seam = 6; // the side up which the rock stands, degrees round it (0 is south, 90 east); the sill of the gates; so far over and under the height of the ships its two pieces end
    static readonly (float Round, float Top, float Face, float Tread, float Half, float Bench, int Benches, bool Lived)[] Quarries = [(330, Sill, 870, 52, 430, 92, 5, true), (256, -190, 850, 95, 300, 140, 3, false)]; // where the rock was cut, under a gate and on the flank in the sun: from what height, how far out the first wall stands, how deep a bench is, half its width, how high a bench is and how many; whether anybody still works in it
    static readonly (Vector3 At, float Wide)[] Shoulders = [(Way(330) * 600 - Y * 700, 500), (Way(256) * 620 - Y * 500, 450)]; // and the shoulders of rock that they were cut into
    static Vector3 Way(float round) => new(MathF.Sin(Mathf.DegToRad(round)), 0, MathF.Cos(Mathf.DegToRad(round)));
    static float Aside(float round, float from) => Mathf.PosMod(round - from + 180, 360) - 180;
    /// <summary>How high the rock stands at the library's wall there: highest on its flank, broken off towards the gates.</summary>
    static float Crest(float round) { float off = MathF.Abs(Aside(round, Flank)); return off > 44 ? -2000 : 330 - 700 * SpaceNoise.Step(4, 46, off) - 260 * MathF.Abs(SpaceForm.Wave(new Vector3(round * 0.085f, 0.5f, 0.5f), 77)) - 90 * SpaceForm.Hash((int)MathF.Floor(round / 6.5f), 3, 5, 9); }
    /// <summary>Whatever of the library lies so deep in the rock that nobody sees it.</summary>
    static bool Buried(Vector3 p) => p.Y < Crest(Mathf.RadToDeg(MathF.Atan2(p.X, p.Z))) - 60 || Deep(p);
    static bool Deep(Vector3 p) => ((p - MoonAt) / new Vector3(1.05f, 0.92f, 1)).Length() < MoonSize * 0.70f;
    /// <summary>What is cut out of the rock for the library, and what of it stands up its flank (shape measure, the distance to the bare rock there).</summary>
    public static float MoonCut(Vector3 q, float d, bool upper)
    {
        var p = q * MoonSize + MoonAt; var level = Leans * p; d *= MoonSize; float far = new Vector2(p.X, p.Z).Length(), round = Mathf.RadToDeg(MathF.Atan2(p.X, p.Z));
        if (far > 300 && far < 1300)
        {
            var (first, second, who) = SpaceForm.Cells(p / 170, 41); float chunk = ((who & 255) / 255f - 0.5f) * SpaceForm.Soft(0, 0.14f, second - first), rough = SpaceForm.Crests(p / 210, 4, 43) - 0.45f;
            d = Math.Min(d, SpaceForm.Most(far - 796 - 44 * chunk - 34 * rough, (p.Y - Crest(round) - 60 * chunk - 30 * rough) * 0.7f, 14) * 0.7f);
            foreach (var (at, wide) in Shoulders) d = Math.Min(d, (((p - at) / new Vector3(1, 0.9f, 1)).Length() - wide - 70 * chunk - 60 * rough) * 0.7f);
        }
        d = Math.Max(d, Math.Max((new Vector2(level.X, level.Z).Length() - 808 - Math.Max(0, -level.Y - 170) * 1.5f - Math.Max(0, level.Y - 150) * 0.25f) * 0.55f, upper ? Seam - level.Y : level.Y + Seam)); // where ships fly it stays within the library's own wall
        for (int g = 0; g < 3; g++) d = Math.Max(d, -Math.Max(Math.Max(MathF.Abs(p.Dot(Way(90 + g * 120 + 90))) - 236, Sill - p.Y), 560 - p.Dot(Way(90 + g * 120)))); // before each gate a landing cut flat
        foreach (var (at, top, face, tread, half, high, many, _) in Quarries) // and the quarries, bench under bench
        {
            float cut = 1e9f, out_ = p.Dot(Way(at)); for (int b = 0; b < many; b++) cut = Math.Min(cut, Math.Max(top - high * (b + 1) - p.Y, face + tread * b - out_)); d = Math.Max(d, -Math.Max(cut, MathF.Abs(p.Dot(Way(at + 90)) + 40) - half));
        }
        return d / MoonSize;
    }
    /// <summary>The lamps of the quarry on the dark side, on the rock round them: a line of light before its benches (shape measure).</summary>
    public static readonly (Vector3, Vector3, Vector3, float) QuarryLight = ((Way(330) * 1040 + Way(60) * 330 - Y * 520 - MoonAt) / MoonSize, (Way(330) * 1040 - Way(60) * 330 - Y * 520 - MoonAt) / MoonSize, new Vector3(4.2f, 3.1f, 1.7f), 0.30f);
    /// <summary>False for what of the rock lies inside the library's walls.</summary>
    public static bool MoonSeen(Vector3 q) { var p = q * MoonSize + MoonAt; return p.Y < -860 || new Vector2(p.X, p.Z).Length() > 800 * MathF.Pow(1 - MathF.Pow(Math.Min(MathF.Abs(p.Y) / 992, 1), 3.1f), 1 / 3.1f) * 0.93f - 120; }

    /// <summary>A lift station: the drum the cable hangs from, a deck of docks with a red edge, cargo waiting on it, a crown with a beacon. 860 m across, 700 m high; the ships fly at its deck.</summary>
    public static void Station(SpaceKit k, int seed)
    {
        const float Deck = 430; Paint worn = Ivory with { Colour = Ivory.Colour * 0.58f }, pier = Pale with { Colour = Pale.Colour * 0.58f }; // the decks lie flat to the sun among the ships: in full ivory they were twice as bright as a Mandate
        for (int s = 0; s < 8; s++)
        {
            float a = s * Mathf.Tau / 8; Vector3 o = new(MathF.Sin(a), 0, MathF.Cos(a)), x = new(o.Z, 0, -o.X); bool arm = (s & 1) == 0; float far = arm ? Deck : Deck * 0.70f, half = arm ? 86 : 118; var lift = Y * (arm ? 1.6f : 0); // the decks run into each other beside the drum: no two of them at the same height, or they flicker
            k.Block(o * (far / 2 + 60) + lift, x, Y, o, new Vector3(half, 17, far / 2 - 60), arm ? worn : Slate); k.Block(o * (far / 2 + 60) - Y * 34 + lift, x, Y, o, new Vector3(half * 0.7f, 18, far / 2 - 80), Dark); k.Block(o * far, x, Y, o, new Vector3(half + 4, 9, 5), Red);
            k.Beam(o * (far * 0.92f) - Y * 40, o * 96 - Y * 330, 20, 26, Y, Pale); k.Beam(o * (far * 0.55f) - Y * 46, o * 92 - Y * 230, 12, 16, Y, Slate);
            if (arm) { foreach (int e in new[] { -1, 1 }) { k.Block(o * (far - 60) + x * (e * (half + 26)), x, Y, o, new Vector3(24, 26, 74), pier); k.Beam(o * (far - 150) + x * (e * (half + 22)) + Y * 40, o * (far + 60) + x * (e * (half + 22)) + Y * 40, 10, 14, Y, Slate); for (int q = 0; q < 5; q++) k.Lamp(o * (far - 120 + q * 40) + x * (e * (half - 6)) + Y * 24, Y - x * (e * 0.4f), 8, White, 0.8f); } k.Lamp(o * (far + 66) + Y * 46, o, 13, Signal, 0.9f); }
            for (int q = 0; q < 26; q++) { float f = k.R(170, far - 50), t = k.R(-half + 16, half - 16); var p = k.Chance(0.12f) ? Red : k.Chance(0.4f) ? Slate : k.Chance(0.5f) ? Ivory : Brass; k.Container(o * f + x * t + Y * (17 + 11 + q * 0.12f), k.Chance(0.5f) ? o : x, Y, new Vector3(20, 20, k.R(36, 62)), p with { Colour = p.Colour * 0.62f }, true); }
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

    /// <summary>A piece of the orbital ring's back, 1,640 m of it: terraces of houses and the piers of the docks. Never nearer than forty kilometres, so nothing in it is smaller than a dot; its lamps are the ring's own (charter_ring).</summary>
    public static void RingPiece(SpaceKit k)
    {
        k.Pieces = 420; const float Long = 1640; Paint P(float white) => k.R() < white ? Pale with { Colour = Pale.Colour * k.R(0.8f, 1.1f) } : k.Chance(0.5f) ? Ivory with { Colour = Ivory.Colour * k.R(0.6f, 1f) } : Slate;
        k.Block(new Vector3(0, 215, 0), new Vector3(760, 60, 150), Pale); k.Block(new Vector3(0, 260, 0), new Vector3(300, 40, 90), Ivory);
        foreach (int s in new[] { -1, 1 })
        {
            for (float z = -Long / 2 + 60; z < Long / 2 - 60;) { float l = k.R(110, 300), w = k.R(110, 200), h = k.R(60, 230), x = s * k.R(420, 520); if (k.Chance(0.85f)) { k.Block(new Vector3(x, 190 + h / 2, z + l / 2), new Vector3(w, h, l * 0.86f), P(0.5f)); if (h > 130) k.Block(new Vector3(x, 190 + h + 25, z + l / 2), new Vector3(w * 0.5f, 50, l * 0.4f), P(0.7f)); } z += l + k.R(20, 60); }
            for (float z = -Long / 2 + 40; z < Long / 2 - 80;) { float l = k.R(110, 280), h = k.R(50, 130); if (k.Chance(s > 0 ? 0f : 0.7f)) k.Block(new Vector3(s * k.R(760, 880), 90 + h / 2, z + l / 2), new Vector3(k.R(120, 220), h, l * 0.84f), P(0.25f)); z += l + k.R(40, 110); }
            for (int q = 0; q < 4; q++) { float z = (q - 1.5f) * 410; k.Block(new Vector3(s * 1215, 26, z), new Vector3(400, 112, 60), P(0.4f)); if (k.Chance(0.5f)) k.Block(new Vector3(s * k.R(1140, 1280), 30, z + 205), new Vector3(k.R(200, 320), 80, k.R(70, 110)), k.Chance(0.3f) ? Brass : Slate); }
            if (k.Chance(0.6f)) { float z = k.R(-500, 500); k.Block(new Vector3(s * 1760, -20, z), new Vector3(560, 90, 130), P(0.6f)); k.Block(new Vector3(s * 2040, -20, z), new Vector3(120, 150, 420), Ivory); } // a pier that stands out over the edge
        }
    }

    /// <summary>The head of a lift on the ring: a drum round it, 2 km wide, four arms, a red band; under it the cable goes down into the city.</summary>
    public static void RingHead(SpaceKit k)
    {
        k.Pieces = 700;
        foreach (int s in new[] { -1, 1 }) { k.Block(new Vector3(s * 1720, -190, 0), new Vector3(360, 900, 1500), Pale); k.Block(new Vector3(s * 1915, -190, 0), new Vector3(40, 130, 1420), Red); k.Wedge(new Vector3(s * 1720, 340, 0), new Vector3(360, 170, 1500), new(0.5f, 0.8f), Ivory); k.Block(new Vector3(s * 2120, -190, 0), new Vector3(420, 150, 260), Slate); k.Block(new Vector3(s * 2420, -190, 0), new Vector3(220, 330, 900), Ivory); foreach (int e in new[] { -1, 1 }) k.Block(new Vector3(s * 1720, -120, e * 752), new Vector3(240, 90, 8), Lit(Gold, 0.5f)); }
        k.Block(new Vector3(0, -700, 0), new Vector3(3600, 230, 1300), Pale); k.Pipe(new Vector3(0, -800, 0), new Vector3(0, -1250, 0), 620, Slate, 14, 380); k.Pipe(new Vector3(0, -1250, 0), new Vector3(0, -1300, 0), 400, Lit(Gold, 0.8f), 14); k.Block(new Vector3(0, 420, 0), new Vector3(3600, 150, 520), Pale); k.Block(new Vector3(0, 520, 0), new Vector3(900, 260, 420), Ivory); k.Block(new Vector3(0, 700, 0), new Vector3(300, 160, 200), Red);
    }

    /// <summary>What is cut out of the rock with the dock (shape measure): a flat face, a quay before it, a hall behind it.</summary>
    public static float DockCut(Vector3 q, float d) => MathF.Max(MathF.Max(d, -MathF.Max(0.50f - q.Z, -0.17f - q.Y)), -MathF.Max(MathF.Max(MathF.Abs(q.X) - 0.33f, MathF.Abs(q.Y + 0.035f) - 0.135f), MathF.Abs(q.Z - 0.15f) - 0.45f));
    /// <summary>The dock in it, metres, its mouth to +Z: a hall full of light, a freighter at each side, a quay with lamps, offices over the gate.</summary>
    public static void Dock(SpaceKit k)
    {
        for (int i = 0; i < 9; i++) for (int j = 0; j < 5; j++) if (i > 4 || j is > 0 and < 4) { float w = i > 4 ? 190 : 216, x0 = (j - 2) * w; k.Block(new Vector3(x0, -168, -200 + i * 118), new Vector3(w - 5, 14 + k.R(0, 4), 113), i < 6 ? new Paint(new Color(0.46f, 0.37f, 0.23f) * k.R(0.7f, 1.1f), 0, 0, 0.10f + 0.055f * (5 - i), 0) : k.Chance(0.3f) ? Slate : Dark with { Colour = Dark.Colour * k.R(0.9f, 1.7f) }); } // inside, the light of the hall lies on the floor k.Block(new Vector3(0, -40, -286), new Vector3(660, 270, 10), Dark);
        for (int r = 0; r < 7; r++) for (int c = 0; c < 22; c++) if (k.Chance(0.8f)) k.Block(new Vector3((c - 10.5f) * 28, -140 + r * 32, -279), new Vector3(17, 13, 5), Lit(k.Chance(0.8f) ? Gold : White, k.R(0.7f, 1f)));
        foreach (float x in new[] { -210f, 0, 210 }) k.Block(new Vector3(x, 88, 130), new Vector3(26, 8, 760), Lit(Gold, 1)); foreach (int s in new[] { -1, 1 }) { k.Block(new Vector3(s * 322, -20, 120), new Vector3(8, 16, 740), Lit(Gold, 0.8f)); for (int i = 0; i < 6; i++) k.Block(new Vector3(s * 316, -40, -200 + i * 130), new Vector3(24, 260, 22), Pale); }
        foreach (float z in new[] { -120f, 120, 360 }) k.Lamp(new Vector3(0, -20, z), Vector3.Back, 150, Gold, 0.22f);
        // the gate
        foreach (int s in new[] { -1, 1 }) { k.Block(new Vector3(s * 362, -36, 506), new Vector3(64, 330, 60), Ivory); k.Wedge(new Vector3(s * 362, 129, 506), new Vector3(64, 60, 60), new(0.4f, 0.6f), Pale); k.Lamp(new Vector3(s * 362, 200, 512), Vector3.Back, 14, Signal, 1); }
        k.Block(new Vector3(0, 122, 506), new Vector3(790, 52, 66), Ivory); k.Block(new Vector3(0, 122, 541), new Vector3(660, 16, 6), Red); k.Block(new Vector3(0, 154, 512), new Vector3(560, 14, 44), Pale);
        for (int r = 0; r < 4; r++) { float w = 460 - r * 80; k.Block(new Vector3(0, 184 + r * 44, 500 - r * 14), new Vector3(w, 36, 60), r % 2 == 0 ? Pale : Ivory); for (int c = 0; c < (int)(w / 24); c++) if (k.Chance(0.75f)) k.Block(new Vector3((c + 0.5f) * 24 - w / 2, 186 + r * 44, 531 - r * 14), new Vector3(12, 10, 3), Lit(Gold, k.R(0.3f, 0.9f))); }
        k.Pipe(new Vector3(0, 340, 455), new Vector3(0, 470, 455), 7, Pale, 6, 2, false); k.Lamp(new Vector3(0, 474, 455), Y, 16, Signal, 1);
        // the quay
        foreach (int s in new[] { -1, 1 }) { k.Block(new Vector3(s * 440, -120, 640), new Vector3(90, 80, 260), Slate); k.Block(new Vector3(s * 440, -74, 610), new Vector3(70, 14, 130), Ivory); for (int i = 0; i < 9; i++) { k.Block(new Vector3(s * 250, -156, 330 + i * 56), new Vector3(9, 6, 9), Lit(White, 1)); k.Lamp(new Vector3(s * 250, -150, 330 + i * 56), Y, 9, White, 0.8f); } k.Beam(new Vector3(s * 372, -150, 800), new Vector3(s * 372, -10, 800), 18, 18, Vector3.Back, Pale); k.Beam(new Vector3(s * 372, -10, 800), new Vector3(s * 150, 10, 800), 16, 20, Y, Red); k.Lamp(new Vector3(s * 372, 4, 800), Y, 11, Signal, 1); }
        for (int i = 0; i < 26; i++) k.Container(new Vector3(k.R(-470, 470), -146 + 26 * (i % 3 == 0 ? 1 : 0), k.R(560, 780)), Vector3.Right, Y, new Vector3(28, 26, 58), k.Chance(0.3f) ? Red : k.Chance(0.5f) ? Ivory : Brass, true);
        k.At = new Transform3D(Basis.Identity.Scaled(Vector3.One * 1.5f), new Vector3(-120, -104, 330)); Freighter(k, 1); k.At = new Transform3D(new Basis(Y, 0.06f).Scaled(Vector3.One * 1.2f), new Vector3(150, -112, 60)); Freighter(k, 2); k.At = Transform3D.Identity;
        k.Shine(new Vector3(-362, 160, 545), new Vector3(0.25f, -0.55f, 0.8f).Normalized(), White, 12, 620); k.Shine(new Vector3(362, 160, 545), new Vector3(-0.25f, -0.55f, 0.8f).Normalized(), White, 12, 620);
    }

    /// <summary>What is cut out of the rock with the guns: a yard sunk into its top, a lower ledge to the west.</summary>
    public static float GunCut(Vector3 q, float d) => MathF.Max(MathF.Max(d, -MathF.Max(MathF.Max(MathF.Abs(q.X - 0.05f) - 0.44f, MathF.Abs(q.Z) - 0.53f), 0.34f - q.Y)), -MathF.Max(MathF.Max(q.X + 0.56f, MathF.Abs(q.Z - 0.1f) - 0.34f), 0.05f - q.Y));
    /// <summary>The guns of the capital in it, metres: three great turrets that look north-west, barracks, magazines, a landing ground on the ledge.</summary>
    public static void GunYard(SpaceKit k)
    {
        const float F = 300; for (int i = 0; i < 9; i++) for (int j = 0; j < 7; j++) k.Block(new Vector3(42 + (j - 3) * 105, F - 6 + k.R(-3, 3), (i - 4) * 99), new Vector3(101, 24, 95), k.Chance(0.35f) ? Slate : Dark with { Colour = Dark.Colour * k.R(0.9f, 1.8f) });
        for (int s = -1; s <= 1; s += 2) { for (int i = 0; i < 8; i++) if (k.Chance(0.8f)) k.Wedge(new Vector3(42 + s * 352, F + 4, (i - 3.5f) * 108), new Vector3(24, 34, 92), new(0.5f, 0.9f), k.Chance(0.25f) ? Red : Pale); }
        var to = new Vector3(-0.70f, 0, -0.71f); var x = new Vector3(-to.Z, 0, to.X); foreach (var (gx, gz) in new[] { (-130f, -260f), (110f, -20f), (-140f, 215f) })
        {
            k.At = new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.84f), new Vector3(gx, F + 6, gz)); k.Pipe(Vector3.Zero, Y * 26, 128, Slate, 20); k.Pipe(Y * 26, Y * 38, 114, Red, 20); k.Block(Y * 80 - to * 14, x, Y, to, new Vector3(80, 40, 100), Ivory); k.Block(Y * 132 - to * 34, x, Y, to, new Vector3(50, 13, 60), Slate); k.Block(Y * 82 + to * 82, x, Y, to, new Vector3(68, 26, 20), Slate); foreach (int s in new[] { -1, 1 }) k.Block(Y * 84 + x * (s * 84) - to * 20, x, Y, to, new Vector3(6, 26, 70), Pale);
            foreach (int s in new[] { -1, 1 }) { var a = x * (s * 36) + Y * 88; k.Pipe(a + to * 80, a + to * 210 + Y * 22, 19, Pale, 12); k.Pipe(a + to * 200 + Y * 20, a + to * 400 + Y * 54, 13, Slate, 12, 11); k.Pipe(a + to * 392 + Y * 53, a + to * 420 + Y * 58, 17, Ivory, 12); } k.Lamp(Y * 152 - to * 60, Y, 12, Signal, 1);
            for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; k.Block(new Vector3(MathF.Sin(a) * 146, 6, MathF.Cos(a) * 146), new Vector3(9, 8, 9), Lit(Gold, 0.9f)); }
        }
        k.At = Transform3D.Identity; for (int i = 0; i < 6; i++) { float z = -385 + i * 150, h = 40 + 24 * (i % 3), w = 84 + 22 * (i % 2); if (i == 2) continue; k.Block(new Vector3(322, F + 6 + h / 2, z), new Vector3(w, h, 104), i % 2 == 0 ? Ivory : Slate); k.Block(new Vector3(330, F + 12 + h, z + 12), new Vector3(w * 0.5f, 14, 50), Pale); for (int r = 0; r < (int)(h / 19); r++) for (int c = 0; c < 7; c++) if (k.Chance(0.75f)) k.Block(new Vector3(321 - w / 2, F + 20 + r * 19, z + (c - 3) * 13), new Vector3(4, 8, 7), Lit(Gold, k.R(0.5f, 1))); }
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) { var p = new Vector3(s * 215 + 30, F + 6, s * 70 + (i - 1) * 250); k.Pipe(p, p + Y * 54, 5, Pale, 6); k.Lamp(p + Y * 58, Y, 10, White, 1); }
        for (int i = 0; i < 12; i++) k.Pipe(new Vector3(90 + i % 4 * 44, F + 6, 330 + i / 4 * 40), new Vector3(90 + i % 4 * 44, F + 40, 330 + i / 4 * 40), 15, k.Chance(0.4f) ? Brass : Slate, 12, 12);
        k.Shine(new Vector3(300, F + 90, -240), new Vector3(-0.8f, -0.6f, 0).Normalized(), White, 9, 480); k.Shine(new Vector3(300, F + 90, 150), new Vector3(-0.8f, -0.6f, 0).Normalized(), White, 9, 480);
        for (int i = 0; i < 5; i++) for (int j = 0; j < 2; j++) k.Block(new Vector3(-560 - j * 112, 42 + k.R(-3, 2), 85 + (i - 2) * 112), new Vector3(108, 16, 108), k.Chance(0.3f) ? Slate : Dark with { Colour = Dark.Colour * k.R(0.9f, 1.8f) }); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; var p = new Vector3(-616 + 88 * MathF.Sin(a), 54, -40 + 88 * MathF.Cos(a)); k.Block(p, new Vector3(8, 5, 8), Lit(White, 1)); k.Lamp(p + Y * 5, Y, 8, White, 0.8f); }
        k.At = new Transform3D(new Basis(Y, 0.4f), new Vector3(-616, 74, 200)); Freighter(k, 2); k.At = Transform3D.Identity;
    }

    /// <summary>The mast on a beacon rock, 300 m high: three legs, a cage of light, a red lamp.</summary>
    public static void Mast(SpaceKit k)
    {
        for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3; Vector3 o = new(MathF.Sin(a), 0, MathF.Cos(a)); k.Beam(o * 62 - Y * 60, o * 9 + Y * 190, 9, 9, Y, Pale); k.Beam(o * 34 + Y * 70, new Vector3(MathF.Sin(a + 2.0944f), 0, MathF.Cos(a + 2.0944f)) * 34 + Y * 70, 5, 5, Y, Slate); }
        k.Pipe(new Vector3(0, 186, 0), new Vector3(0, 196, 0), 26, Red, 12); k.Pipe(new Vector3(0, 196, 0), new Vector3(0, 232, 0), 17, Lit(White, 0.8f), 10); k.Pipe(new Vector3(0, 232, 0), new Vector3(0, 242, 0), 24, Ivory, 12, 12); k.Pipe(new Vector3(0, 242, 0), new Vector3(0, 300, 0), 3, Pale, 6, 1, false); k.Lamp(new Vector3(0, 214, 0), Y, 34, White, 1); k.Lamp(new Vector3(0, 304, 0), Y, 14, Signal, 1);
    }

    /// <summary>A freighter that runs for the ground: 190 m, bow to -Z, boxes on its back, three engines burning.</summary>
    public static void Freighter(SpaceKit k, int seed)
    {
        k.Block(new Vector3(0, 0, 6), new Vector3(34, 26, 150), Slate); k.Wedge(new Vector3(0, 10, -68), new Vector3(30, 22, 34), new(0.7f, 0.6f), Pale); k.Block(new Vector3(0, 21, -84), new Vector3(20, 4, 3), Lit(Gold, 0.6f)); for (int i = 0; i < 4; i++) foreach (int s in new[] { -1, 1 }) k.Container(new Vector3(s * 17, 19, -28 + i * 30), Vector3.Back, Y, new Vector3(28, 26, 27), (seed + i + s) % 3 == 0 ? Red : (seed + i) % 2 == 0 ? Ivory : Brass, true);
        k.Block(new Vector3(0, 4, 88), new Vector3(58, 34, 28), Ivory); foreach (int s in new[] { -1, 0, 1 }) { k.Pipe(new Vector3(s * 18, 4, 100), new Vector3(s * 18, 4, 110), 8, Lit(new Color(0.75f, 0.88f, 1f), 0.9f), 8); k.Lamp(new Vector3(s * 18, 4, 116), Vector3.Back, 17, new Color(0.75f, 0.88f, 1f), 0.8f); } k.Lamp(new Vector3(0, 36, -60), Y, 7, Signal, 0.8f);
    }
}
