using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PraedraViewer.Battle.Space;

namespace PraedraViewer.Home;

/// <summary>Charter, the capital of the Hand, as a globe that can turn for ever: one city from pole to pole. Its districts lie as in the piece of it under the battle (CharterCity). From this high they have to
/// read as a city at once, so they are planned: streets that cross at right angles, or round roads about a round place, until they meet a neighbour or one of the old seas. Unrolled into a belt: once round the world, and as far towards its poles as the home screen ever shows.</summary>
static class CharterGlobe
{
    /// <summary>Kilometres, as in the battle over it; and how far the belt reaches to both sides of the ring (degrees).</summary>
    public const float Radius = 140, Belt = 32;
    const int Wide = 5760, High = 1024, Coarse = 3; // the picture of the avenues: sixteen points a degree; the one of the ground is so many times coarser
    const float Step = 13;                          // kilometres from district to district
    const int Round = 128, Up = 23;                 // squares for looking up the nearest middles

    readonly record struct Hub(Vector3 At, float Big, float White, float Bright, bool Great);
    readonly record struct Stroke(Vector3 A, Vector3 B, float Bright, float Wide);

    /// <summary>Where a place lies on the belt, both from 0 to 1: once round, and from its northern rim to its southern.</summary>
    static Vector2 On(Vector3 p) => new(MathF.Atan2(p.Z, p.X) / Mathf.Tau + 0.5f, 0.5f - Mathf.RadToDeg(MathF.Asin(Math.Clamp(p.Y, -1, 1))) / (2 * Belt));
    static Vector3 Place(float u, float v) { float a = (u - 0.5f) * Mathf.Tau, b = Mathf.DegToRad((0.5f - v) * 2 * Belt); return new(MathF.Cos(b) * MathF.Cos(a), MathF.Sin(b), MathF.Cos(b) * MathF.Sin(a)); }
    static float Noise(Vector3 p, float move, int layers) => SpaceNoise.Cloud(p + Vector3.One * move, layers);
    /// <summary>So many kilometres over the globe, always straight on: the place, and which way it goes on there.</summary>
    static (Vector3 At, Vector3 Way) Go(Vector3 at, Vector3 way, float far) { var to = (at + way * (far / Radius)).Normalized(); return (to, (way - to * way.Dot(to)).Normalized()); }
    static Vector3 Turn(Vector3 at, Vector3 way, float by) => way * MathF.Cos(by) + at.Cross(way) * MathF.Sin(by);

    /// <summary>The avenues (r: how bright), and the ground: r how much light a district burns, g how deep in an old sea (0.5 is the shore), b from gold to white, alpha how near the middle of its district. heart: where the oldest district lies. made: hears after each piece what share of the whole picture it was.</summary>
    public static (ImageTexture Avenues, ImageTexture Ground) Grow(Vector3 heart, Action<float> made)
    {
        var r0 = SpaceLook.Rng(4711); float R0() => (float)r0(); Vector3 Any() { float z = R0() * 2 - 1, a = R0() * Mathf.Tau, s = MathF.Sqrt(1 - z * z); return new(s * MathF.Cos(a), z, s * MathF.Sin(a)); }
        // the old seas: how deep in one a place lies; bays, points and islands come from the noise
        var all = new List<(Vector3 At, float Big)>(); for (int i = 0; i < 400 && all.Count < 34; i++) { var p = Any(); float big = 8 + 8 * R0(); if (p.DistanceTo(heart) * Radius < big + 13 || all.Any(s => s.At.DistanceTo(p) * Radius < (s.Big + big) * 1.15f)) continue; all.Add((p, big)); } var seas = all.Where(s => MathF.Abs(s.At.Y) < 0.75f).ToArray();
        float Sea(Vector3 way)
        {
            float Deep(Vector3 q) { float f = -9; foreach (var (at, big) in seas) f = Math.Max(f, 1 - q.DistanceTo(at * Radius) / big); return f; } var p = way * Radius; float first = Deep(p); if (first < -1.4f) return first; // far from every shore
            float f = Deep(p + new Vector3(Noise(p * 0.055f, 3, 3) - 0.5f, Noise(p * 0.055f, 11, 3) - 0.5f, Noise(p * 0.055f, 23, 3) - 0.5f) * 26); return f < -0.8f ? f : f + 1.35f * (Noise(p * 0.15f, 7, 5) - 0.5f);
        }
        int wide = Wide / Coarse, high = High / Coarse; var sea = new float[wide * high]; Parallel.For(0, high, y => { for (int x = 0; x < wide; x++) sea[y * wide + x] = Sea(Place((x + 0.5f) / wide, (y + 0.5f) / high)); });
        made(0.1f); float Wet(Vector3 p) { var q = On(p); return SpaceNoise.Step(0.27f, 0.43f, sea[Math.Clamp((int)(q.Y * high), 0, high - 1) * wide + Math.Clamp((int)(q.X * wide), 0, wide - 1)]); }
        // the middles of the districts, evenly over the globe, a little out of line
        var hubs = new List<Hub> { new(heart, 1.45f, 0.42f, 0.8f, true) }; int many = (int)(4 * MathF.PI * Radius * Radius / (Step * Step * 0.866f)); for (int i = 0; i < many; i++)
        {
            float z = 1 - 2 * (i + 0.5f) / many, a = i * 2.399963f, s = MathF.Sqrt(1 - z * z); var p = (new Vector3(s * MathF.Cos(a), z, s * MathF.Sin(a)) + Any() * (0.36f * Step / Radius)).Normalized(); bool great = R0() < 0.08f; float big = great ? 1.35f : 0.55f + 0.75f * R0() * R0() + 0.2f * R0(), white = great ? 0.4f : R0() * R0(), bright = great ? 0.8f : 0.45f + 0.5f * R0();
            if (MathF.Abs(p.Y) > MathF.Sin(Mathf.DegToRad(Belt + 1)) || p.DistanceTo(heart) * Radius < 15 || Wet(p) > 0.1f) continue; hubs.Add(new(p, big, white, bright, great));
        }
        // which middles can be the nearest one, looked up by squares
        var close = new int[Round * Up][]; Parallel.For(0, close.Length, i => { var mid = Place((i % Round + 0.5f) / Round, (i / Round + 0.5f) / Up); close[i] = [.. Enumerable.Range(0, hubs.Count).Where(h => hubs[h].At.DistanceTo(mid) * Radius < 2.6f * Step)]; });
        int Nearest(Vector3 p, Vector2 q, out float d, out float second) { int best = -1; d = second = 1e9f; foreach (int i in close[Math.Clamp((int)(q.Y * Up), 0, Up - 1) * Round + Math.Clamp((int)(q.X * Round), 0, Round - 1)]) { float f = hubs[i].At.DistanceTo(p) * Radius / hubs[i].Big; if (f < d) { second = d; d = f; best = i; } else if (f < second) second = f; } return best; }
        var lines = new List<Stroke>[hubs.Count]; Parallel.For(0, hubs.Count, i => lines[i] = District(i)); made(0.2f);
        // drawn in sixteen slices of the belt, first every other one: no two hands on the same point
        var avenue = new float[Wide * High]; var slices = Enumerable.Range(0, hubs.Count).ToLookup(i => Math.Min(15, (int)(On(hubs[i].At).X * 16))); for (int turn = 0; turn < 2; turn++) Parallel.For(0, 8, i => { foreach (int h in slices[i * 2 + turn]) foreach (var s in lines[h]) Draw(avenue, s); }); made(0.1f);
        static byte B(float v) => (byte)Math.Clamp((int)(v * 255 + 0.5f), 0, 255); var ink = new byte[Wide * High]; Parallel.For(0, High, y => { for (int k = y * Wide; k < (y + 1) * Wide; k++) ink[k] = B(avenue[k]); });
        var ground = new byte[wide * high * 4]; Parallel.For(0, high, y =>
        {
            for (int x = 0; x < wide; x++)
            {
                var q = new Vector2((x + 0.5f) / wide, (y + 0.5f) / high); var p = Place(q.X, q.Y); int hub = Nearest(p, q, out float d, out _), k = y * wide + x; float burn = 0, white = 0, middle = 0;
                if (hub >= 0) { var h = hubs[hub]; float far = d * h.Big; middle = MathF.Exp(-far / (1.15f * h.Big)) * h.Bright; burn = h.Bright * (0.20f + 0.80f * MathF.Exp(-far / (3.5f * h.Big))) * (0.35f + 1.1f * SpaceNoise.Step(0.30f, 0.68f, Noise(p * (Radius * 0.16f), 41, 3))); white = h.White + 0.35f * middle; }
                ground[k * 4] = B(burn); ground[k * 4 + 1] = B(0.5f + 0.5f * (sea[k] - 0.35f)); ground[k * 4 + 2] = B(white); ground[k * 4 + 3] = B(middle);
            }
        });
        made(0.1f); static ImageTexture Picture(int w, int h, Image.Format as_, byte[] data) { var i = Image.CreateFromData(w, h, false, as_, data); i.GenerateMipmaps(); return ImageTexture.CreateFromImage(i); }
        return (Picture(Wide, High, Image.Format.R8, ink), Picture(wide, high, Image.Format.Rgba8, ground));

        List<Stroke> District(int i)
        {
            var h = hubs[i]; var r = SpaceLook.Rng(911 + i * 7919); float R() => (float)r(); var own = new List<Stroke>(1000); var east = Vector3.Up.Cross(h.At).Normalized();
            float heading = R() * Mathf.Tau, block = 0.95f + 0.40f * R(), room = 9.4f * h.Big; bool round = R() < (h.Great ? 0.45f : 0.07f); Vector3 Toward(float angle) => Turn(h.At, east, heading + angle);
            // a piece of a round road about the middle
            void Bend(float far, float from, float much, float bright, float wide, bool main) { int m = Math.Max(2, (int)(far * much / 0.5f)); Vector3 At(int k) => Go(h.At, Toward(from + much * k / m), far).At; for (int k = 0; k < m; k++) if (Free(At(k)) && Free(At(k + 1)) && (main || !Park(At(k)))) own.Add(new(At(k), At(k + 1), bright, wide)); }
            if (round)
            {
                // a round place in the middle, avenues straight out from it, some great and some small; round roads from avenue to avenue; further out new streets begin between the avenues
                int arms = h.Great ? 11 : 6 + (int)(R() * 3); float step = 0.62f * block; var ways = Enumerable.Range(0, arms + 1).Select(a => (a + 0.45f * (R() - 0.5f)) * Mathf.Tau / arms).ToArray(); ways[arms] = ways[0] + Mathf.Tau;
                for (int a = 0; a < arms; a++) { bool main = R() < 0.55f; var (at, on) = Go(h.At, Toward(ways[a]), step); Street(at, on, room * (main ? 0.65f + 0.45f * R() : 0.35f + 0.4f * R()), h.Bright * (main ? 0.8f : 0.5f), main ? 0.10f : 0.07f, true); }
                for (int q = 1; q * step < room; q++) for (int a = 0; a < arms; a++)
                {
                    float far = q * step, thin = 1 - far / room, from = ways[a], part = ways[a + 1] - from; bool main = q is 1 or 6; if (R() > (main ? 0.12f : 0.25f) + 0.4f * (1 - thin)) Bend(far, from, part, h.Bright * (main ? 0.85f : 0.36f + 0.16f * R()) * (0.45f + 0.55f * thin), main ? 0.10f : 0.07f, main);
                    if (q % 3 == 0) { int more = (int)(far * part / (0.8f * block)); for (int c = 1; c < more; c++) { var (at, on) = Go(h.At, Toward(from + c / (float)more * part), far); Street(at, on, step * (R() < 0.6f ? 3 : 5), h.Bright * 0.46f * (0.45f + 0.55f * thin), 0.07f, false); } }
                }
            }
            else
            {
                // streets that cross at right angles, every eighth one an avenue
                float half = block / 2; int n = (int)(room / half), shift = (int)(R() * 4) * 2; for (int dir = 0; dir < 2; dir++) for (int k = -n; k <= n; k++)
                {
                    bool main = (k + 400 + shift) % 8 == 0, small = (k & 1) != 0; float width = MathF.Sqrt(1 - k * k / ((n + 1f) * (n + 1f))); Vector3 across = Toward(dir * MathF.PI / 2), along = Toward((dir + 1) * MathF.PI / 2), at = Go(h.At, across, k * half).At; along = (along - at * at.Dot(along)).Normalized();
                    for (int way = -1; way <= 1; way += 2) Street(at, along * way, room * width * (main ? 0.85f + 0.3f * R() : small ? 0.35f + 0.45f * R() : 0.5f + 0.55f * R()), h.Bright * (main ? 0.95f : small ? 0.30f : 0.48f) * (0.5f + 0.5f * width), main ? 0.10f : 0.07f, main);
                }
                // some have a round road about them, some an avenue that cuts across
                float extra = R(); if (extra < 0.16f) Bend(room * (0.36f + 0.16f * R()), 0, Mathf.Tau * (0.5f + 0.5f * R()), h.Bright * 0.6f, 0.09f, true); else if (extra < 0.55f) { float slant = (0.6f + 0.35f * R()) * (R() < 0.5f ? 1 : -1); var at = Go(h.At, Toward(slant + MathF.PI / 2), (R() - 0.5f) * 3).At; for (int way = 0; way < 2; way++) { var along = Toward(slant + way * MathF.PI); Street(at, (along - at * at.Dot(along)).Normalized(), room * (0.8f + 0.3f * R()), h.Bright * 0.85f, 0.10f, true); } }
            }
            // the great roads from district to district: in long bends, round the water where they can, over it on a bridge where not
            for (int j = i + 1; j < hubs.Count; j++)
            {
                var at = h.At; var goal = hubs[j].At; if (at.DistanceTo(goal) * Radius > Step * 1.45f || SpaceLook.Hash(i, j, 3) > 0.62f) continue; float b = (0.34f + 0.3f * SpaceLook.Hash(i, j, 5)) * 0.8f; Vector3 To(Vector3 p) => (goal - p * goal.Dot(p)).Normalized(); var way = Turn(at, To(at), 0.6f * (SpaceLook.Hash(i, j, 9) - 0.5f));
                for (int k = 0; k < 60 && at.DistanceTo(goal) * Radius > 0.8f; k++)
                {
                    float left = at.DistanceTo(goal) * Radius, bend = left < 4 ? 0.6f : 0.14f; var to = To(at); way = Turn(at, way, Math.Clamp(MathF.Atan2(at.Dot(way.Cross(to)), way.Dot(to)), -bend, bend));
                    if (left > 2.5f && Wet(Go(at, way, 1.2f).At) > 0.10f) { float l = Wet(Go(at, Turn(at, way, -0.6f), 1.2f).At), r2 = Wet(Go(at, Turn(at, way, 0.6f), 1.2f).At); if (Math.Min(l, r2) < 0.5f) way = Turn(at, way, l < r2 ? -0.5f : 0.5f); } var (next, on) = Go(at, way, 0.8f); if (Wet(at) > 0.05f || at.DistanceTo(h.At) * Radius > 3.4f * h.Big && left > 3.4f * hubs[j].Big) own.Add(new(at, next, b, 0.08f)); at = next; way = on;
                }
            }
            return own;
            bool Free(Vector3 p) => Wet(p) <= 0.10f && Nearest(p, On(p), out float d, out float second) == i && second - d >= 0.04f;
            bool Park(Vector3 p) => Noise(p * (Radius * 0.42f), 61, 2) < 0.36f; // no streets there
            void Street(Vector3 at, Vector3 way, float far, float bright, float wide, bool main)
            {
                if (!Free(at)) return; const float piece = 0.55f; for (float gone = 0; gone < far; gone += piece) { var (to, on) = Go(at, way, piece); if (!Free(to)) return; if (main || !Park(at)) { float lit = bright * (1 - 0.55f * gone / far) * (main ? 0.85f + 0.5f * R() : 0.45f + 1.1f * R()) * (1 + (round ? 0.15f : 0.8f) * MathF.Exp(-to.DistanceTo(h.At) * Radius / (2.4f * h.Big))); own.Add(new(at, to, lit, wide)); } at = to; way = on; }
            }
        }
    }

    static readonly float[] Fades = [.. Enumerable.Range(0, 502).Select(i => MathF.Exp(-(i + 0.5f) / 100))];
    static void Draw(float[] line, Stroke s)
    {
        const float Px = Mathf.Tau * Radius / Wide; var size = new Vector2(Wide, High); var a = On(s.A) * size; var b = On(s.B) * size; if (a.X - b.X > Wide / 2) b.X += Wide; else if (b.X - a.X > Wide / 2) a.X += Wide; float w = Math.Max(s.Wide / Px, 0.62f), fine = 1 / (w * w);
        int x0 = (int)MathF.Floor(Math.Min(a.X, b.X) - w * 2.2f), x1 = (int)MathF.Ceiling(Math.Max(a.X, b.X) + w * 2.2f), y0 = Math.Max(0, (int)MathF.Floor(Math.Min(a.Y, b.Y) - w * 2.2f)), y1 = Math.Min(High - 1, (int)MathF.Ceiling(Math.Max(a.Y, b.Y) + w * 2.2f)); var way = b - a; float len = 1 / Math.Max(way.LengthSquared(), 1e-4f);
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { var q = new Vector2(x + 0.5f, y + 0.5f); float f = Math.Clamp((q - a).Dot(way) * len, 0, 1), d = (a + way * f).DistanceSquaredTo(q) * fine; if (d > 5) continue; float v = s.Bright * Fades[(int)(d * 100)]; int k = y * Wide + (x % Wide + Wide) % Wide; if (v > line[k]) line[k] = v; }
    }
}
