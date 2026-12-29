using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A place drawn as a chart, from its ground file and in its own colours (70-the-battle-screen, D1): what stops a ship is solid and stands in the sun, what only hides it is dots, and the ground below says where we are.
/// All of it is worked out in code, dot by dot with the 8 by 8 pattern of the map, beside the window; one unit of the picture is one or more whole pixels of the screen, so no dot is ever wider than its neighbour.
/// </summary>
public static partial class SpaceChart
{
    /// <summary>Where the light of every chart comes from: the upper left.</summary>
    const float SunX = -0.72f, SunY = -0.69f;

    /// <summary>Where words stand: there the ground stays dark, and that dissolves over Fade.</summary>
    public readonly record struct Quiet(Rect2 At, float Fade);

    /// <summary>The chart. mid and radius: where the field lies in the picture; dot: how wide a dot of the ground is; beyond: how far the ground goes on past the field, in radii, until only dots and then nothing is left of it (0: it ends there); hulks: the old wrecks that lie there.</summary>
    public static Sheet Paint(SpacePage.Place look, Rules.SpaceGround ground, Vector2I size, Vector2 mid, float radius, int dot, float beyond, Hulk[] hulks = null, params Quiet[] quiet)
    {
        int w = size.X, h = size.Y; var sheet = new Sheet(w, h); var px = sheet.Rgba; float k = radius / (ground.RadiusMm / 1000f); var high = new float[w * h]; float most = 0;
        // the stones: every circle a dome, the highest counts, then grain on it
        foreach (var rock in ground.Rocks) foreach (var c in rock.Circles)
        {
            float r = Math.Max(0.8f, c.R / 1000f * k), cx = mid.X + c.X / 1000f * k, cy = mid.Y - c.Y / 1000f * k; for (int y = Math.Max(0, (int)(cy - r)); y <= Math.Min(h - 1, (int)(cy + r + 1)); y++) for (int x = Math.Max(0, (int)(cx - r)); x <= Math.Min(w - 1, (int)(cx + r + 1)); x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy, d = r * r - dx * dx - dy * dy; if (d <= 0) continue; float v = MathF.Sqrt(d) * Rise + 0.5f; int i = y * w + x; if (v > high[i]) high[i] = v;
            }
        }
        Fill(high, w, h, Math.Max(1, (int)MathF.Round(radius / 62))); var smooth = Smooth(high, w, h, Math.Max(1, (int)MathF.Round(radius / 110))); for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; if (high[i] <= 0) continue; float g = Fbm(x * 0.13f + 7, y * 0.13f + 3, 4) - 0.5f; high[i] = Math.Max(0.4f, smooth[i] * (1 + 0.55f * g) + g * 2.2f); if (look.Id is "ice" or "icering" or "harvested") high[i] = Plate(high[i], (x - mid.X) / radius, (y - mid.Y) / radius, look.Id == "harvested" ? radius * 0.40f : radius); most = Math.Max(most, high[i]); }
        var built = Lay(high, w, h, mid, k, hulks ?? []); if (hulks is { Length: > 0 }) most = Math.Max(most, high.Max());
        int across = (w + dot - 1) / dot; var clouds = Clouds(ground.Gas, across, (h + dot - 1) / dot, mid / dot, k / dot);
        var back = new Color("07080d"); var none = beyond > 0 ? Colors.Transparent : back; var groundInk = Ramp(look.Ground, [0.10f, 0.24f, 0.46f, 0.78f, 1.05f]); var against = Ramp(look.Against, [0.12f, 0.28f, 0.52f, 0.85f, 1.15f]); var gasInk = Ramp(look.Gas, [0.16f, 0.32f, 0.56f, 0.84f, 1.12f]); var stone = Ramp(look.Solid, [0.07f, 0.15f, 0.29f, 0.48f, 0.72f, 0.95f, 1.2f]);
        for (int i = 0; i < 3; i++) gasInk[i] = gasInk[i].Lerp(new Color(look.Ground.R * 0.62f, look.Ground.G * 0.62f, look.Ground.B * 0.62f + 0.10f) * (0.42f + 0.30f * i), 0.75f - 0.25f * i); // the dark side of a cloud has the colour of the place
        bool Dark(int x, int y, float from) => SpaceChart.Dark(high, w, h, most, x, y, from);
        // the ground and the clouds, a dot at a time
        for (int cy = 0; cy * dot < h; cy++) for (int cx = 0; cx * dot < w; cx++)
        {
            float x = (cx + 0.5f) * dot, y = (cy + 0.5f) * dot, u = (x - mid.X) / radius, v = (y - mid.Y) / radius, r = MathF.Sqrt(u * u + v * v), sieve = (SpaceIcons.Sieve(cx, cy) + 0.5f) / 64; int ix = Math.Min(w - 1, (int)x), iy = Math.Min(h - 1, (int)y), at = iy * w + ix;
            float there = beyond > 0 ? r < 0.92f ? 1 : MathF.Pow(1 - Step(0.92f, 0.92f + beyond, r), 2.2f) * 0.72f + 0.28f * (1 - Step(0.92f, 1.08f, r)) : 1 - Step(0.93f, 1.04f, r);             float calm = 1; foreach (var q in quiet) { float qx = Math.Max(Math.Max(q.At.Position.X - x, x - q.At.End.X), 0), qy = Math.Max(Math.Max(q.At.Position.Y - y, y - q.At.End.Y), 0); calm = Math.Min(calm, Step(0, q.Fade, MathF.Sqrt(qx * qx + qy * qy))); } there *= 0.16f + 0.84f * calm;
            var (tone, second) = Below(look.Id, u, v, r, cx, cy, dot / radius); var world = World(look.Id, u, v, dot / radius); if (world is { } w0) tone = w0.Tone; tone *= there; bool shadow = r < 1.1f && most > 0 && Dark(ix, iy, 0); if (shadow) tone *= 0.22f; tone *= 1 - 0.75f * clouds.Under[cy * across + cx]; var ink = Tone(world?.Ink ?? (second ? against : groundInk), tone, sieve, none); if (tone < 0.12f && calm > 0.8f && world == null) ink = Star(cx, cy, ink);
            if (clouds.Body[cy * across + cx] > sieve) ink = Tone(gasInk, Math.Clamp(clouds.Tone[cy * across + cx] * (shadow ? 0.45f : 1), 0.21f, 0.99f), Turned(sieve), back);
            Put(cx, cy, ink);
        }
        Light(sheet, high, built, most, stone, back, look.Id is "ice" or "icering" or "harvested" ? 1.25f : 0.92f, look.Id is "rings" or "icering" or "dustring" ? (x, y) => { float u = (x - mid.X) / radius * 7.5f, v = (y - mid.Y) / radius * 7.5f; return 0.55f + 0.45f * (look.Id switch { "rings" => Rings.OnChart(u, v), "icering" => IceRing.OnChart(u, v), _ => DustRing.OnChart(u, v) }).Sun; } : null); // the stones and the wrecks, as fine as the picture is
        // where the field ends: dots, as on the field itself
        int marks = beyond > 0 ? 180 : 48; for (int i = 0; i < marks; i++) { float a = i * Mathf.Tau / marks; int x = (int)(mid.X + MathF.Cos(a) * radius), y = (int)(mid.Y + MathF.Sin(a) * radius), big = beyond > 0 && i % 15 == 0 ? 2 : 1; for (int dy = 0; dy < big; dy++) for (int dx = 0; dx < big; dx++) if (x + dx >= 0 && y + dy >= 0 && x + dx < w && y + dy < h) Set(x + dx, y + dy, big > 1 ? Look.Muted : new Color("45557f")); }
        return sheet;

        void Set(int x, int y, Color c) { int i = (y * w + x) * 4; px[i] = (byte)(Math.Clamp(c.R, 0, 1) * 255); px[i + 1] = (byte)(Math.Clamp(c.G, 0, 1) * 255); px[i + 2] = (byte)(Math.Clamp(c.B, 0, 1) * 255); px[i + 3] = (byte)(c.A * 255); }
        void Put(int cx, int cy, Color c) { if (beyond <= 0) { float u = ((cx + 0.5f) * dot - mid.X) / radius, v = ((cy + 0.5f) * dot - mid.Y) / radius; if (u * u + v * v > 1.0f) c = Colors.Transparent; } for (int y = cy * dot; y < Math.Min(h, (cy + 1) * dot); y++) for (int x = cx * dot; x < Math.Min(w, (cx + 1) * dot); x++) Set(x, y, c); }
        static float Turned(float sieve) => (sieve * 64 + 21) % 64 / 64; // the dots of the light do not fall on those of the edge
        static Color Star(int x, int y, Color c) { uint n = Hash(x * 3 + 1, y * 5 + 2); if (n % 1000 > 2) return c; float how = 0.25f + (n >> 12) % 100 / 160f; return new Color(0.62f * how, 0.70f * how, 0.92f * how); }
    }

    /// <summary>On a big chart: from where the two sides come. Yours always comes from the near end. prize: the place that the fight is about, with its dotted ring and its name, as on the field. rule: m7-space-battle §31.9</summary>
    public static void Marks(CanvasItem on, Rules.SpaceGround ground, Vector2 mid, float size, Rules.GroundMark? prize = null)
    {
        if (prize is { } at)
        {
            float per = size / 2 / ground.RadiusMm, ring = at.ReachMm * per; var p = mid + new Vector2(at.X, -at.Y) * per; int dots = (int)(Mathf.Tau * ring / 8);
            for (int i = 0; i < dots; i++) { var d = (p + Vector2.FromAngle(i * Mathf.Tau / dots) * ring).Round(); on.DrawRect(new Rect2(d - Vector2.One, new Vector2(2, 2)), Look.Text with { A = 0.8f }); }
            float wide = Ui.WinFace.GetStringSize(at.Name, HorizontalAlignment.Left, -1, 16).X; var to = new Vector2(p.X - wide / 2, p.Y - ring + 12).Round(); on.DrawRect(new Rect2(to - new Vector2(6, 1), new Vector2(wide + 12, 20)), new Color(0.02f, 0.03f, 0.05f, 0.75f)); // on a dark plate: there may be a rock under it
            on.DrawString(Ui.WinFace, to + new Vector2(0, Ui.WinFace.GetAscent(16)), at.Name, HorizontalAlignment.Left, -1, 16, new Color(0.93f, 0.95f, 1f));
        }
        for (int side = 0; side < 2; side++)
        {
            var ink = side == 0 ? Ui.You : Ui.Enemy; var s = ground.Sides[side]; var p = mid + new Vector2(s.X, -s.Y) * (size / 2 / ground.RadiusMm); float up = side == 0 ? -1 : 1; if (p.Y < mid.Y != (side == 1)) up = -up; for (int row = 0; row < 7; row++) on.DrawRect(new Rect2(MathF.Round(p.X) - row * 2 - 1, MathF.Round(p.Y) - up * row * 2, 4 * row + 2, 2), ink);
            for (int k = 1; k <= 3; k++) for (int d = -k; d <= k; d++) if (((d + k) & 1) == 0) on.DrawRect(new Rect2(MathF.Round(p.X) + d * 4 - 1, MathF.Round(p.Y) - up * (14 + k * 5), 2, 2), ink with { A = 0.7f - k * 0.17f });
        }
    }

    /// <summary>The quarter turn that comes nearest to a heading, 0 to 3.</summary>
    public static int Quarters(int heading) => Mathf.PosMod(Mathf.RoundToInt(heading / (90f * Rules.SpaceMath.Degree)), 4);
    /// <summary>On a big chart, a chase: both fleets where they come out, one right behind the other, their bows the same way. Side 0 is the player's. The chart is turned back by so many quarters. The arrows are slim with a notch behind: an even triangle seems to point another way at 30 degrees.</summary>
    public static void Hunt(CanvasItem on, Rules.SpaceGround ground, Vector2 mid, float size, int quarters)
    {
        for (int side = 0; side < 2; side++)
        {
            var s = ground.Sides[side]; float back = quarters * Mathf.Pi / 2, turn = Mathf.DegToRad(Rules.SpaceMath.Wrap(s.Heading) / (float)Rules.SpaceMath.Degree) - back; var to = new Vector2(MathF.Sin(turn), -MathF.Cos(turn)); var at = ((mid + new Vector2(s.X, -s.Y).Rotated(-back) * (size / 2 / ground.RadiusMm)) / 2).Round() * 2; var ink = side == 0 ? Ui.You : Ui.Enemy;
            for (int y = -26; y <= 26; y += 2) for (int x = -26; x <= 26; x += 2) { var p = new Vector2(x, y); float along = p.Dot(to), across = Math.Abs(p.Dot(to.Orthogonal())); if (along is > -12 and <= 14 && across < (14 - along) * 0.32f + 1 && along + 12 > (8 - across) * 0.9f) on.DrawRect(new Rect2(at + p - Vector2.One, new Vector2(2, 2)), ink); else if (((x + y) & 3) == 0 && along is <= -14 and > -24 && across < 7) on.DrawRect(new Rect2(at + p - Vector2.One, new Vector2(2, 2)), ink with { A = 0.85f + along * 0.03f }); }
        }
    }

    /// <summary>On a small chart: from where the two sides come, the player's below in blue.</summary>
    public static Sheet Arrows(Sheet im, Rules.SpaceGround g, float radius)
    {
        float mid = im.Wide / 2f; for (int side = 0; side < 2; side++)
        {
            var s = g.Sides[side]; float k = radius / g.RadiusMm, a = s.Heading / 1e6f * Mathf.Pi / 180; var to = new Vector2(MathF.Sin(a), -MathF.Cos(a)); var at = new Vector2(mid + s.X * k, mid - s.Y * k); var ink = side == 0 ? Ui.You : Ui.Enemy;
            for (int y = 0; y < im.High; y++) for (int x = 0; x < im.Wide; x++) { var p = new Vector2(x + 0.5f, y + 0.5f) - at; float along = p.Dot(to), across = Math.Abs(p.Dot(to.Orthogonal())); if (along is > -4 and < 5 && across < (5 - along) * 0.62f) im.Set(x, y, ink); else if (along is > -5.5f and < 7.5f && across < (7.5f - along) * 0.62f) im.Set(x, y, new Color("07080d")); }
        }
        return im;
    }

    const float Rise = 0.62f, Slope = 0.62f; // how high a dome stands for its radius, and how far down the light comes
    /// <summary>Something higher stands between this point and the sun.</summary>
    static bool Dark(float[] high, int w, int h, float most, int x, int y, float from) { for (float s = 1.5f; s * Slope + from < most; s += 1.5f) { int qx = (int)(x + SunX * s), qy = (int)(y + SunY * s); if (qx < 0 || qy < 0 || qx >= w || qy >= h) return false; if (high[qy * w + qx] > from + s * Slope) return true; } return false; }
    /// <summary>What stands up, in the sun: stones in the ink of the place, wrecks in their own.</summary>
    static void Light(Sheet sheet, float[] high, byte[] built, float most, Color[] stone, Color back, float sun = 0.92f, Func<int, int, float>? planet = null)
    {
        int w = sheet.Wide, h = sheet.High; for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++)
        {
            int i = y * w + x; float here = high[i]; if (here <= 0) continue; float gx = Slant(high[i - 1], high[i + 1], here), gy = Slant(high[i - w], high[i + w], here); var n = new Vector3(-gx, -gy, 1.15f).Normalized(); float lit = Math.Max(0, n.Dot(new Vector3(SunX * 0.84f, SunY * 0.84f, 0.54f).Normalized()));
            if (Dark(high, w, h, most, x, y, here)) lit *= 0.22f; float tone = 0.08f + lit * sun; if (high[i - 1] <= 0 || high[i - w] <= 0) tone = Math.Max(tone, 0.66f); else if (high[i + 1] <= 0 || high[i + w] <= 0) tone *= 0.55f; else if (built[i] == Rib) tone *= 0.55f; if (planet is not null) tone *= planet(x, y); sheet.Set(x, y, Tone(built[i] == 0 ? stone : Burnt, tone, (SpaceIcons.Sieve(x, y) + 0.5f) / 64, back));
        }
        static float Slant(float a, float b, float here) => (Math.Max(b, here * 0.4f) - Math.Max(a, here * 0.4f)) / 2;
    }

    static Color[] Ramp(Color c, float[] steps) => steps.Select((s, i) => { var d = s <= 1 ? new Color(c.R * s, c.G * s, c.B * s) : c.Lerp(Colors.White, (s - 1) * 1.6f); return i == 0 ? d.Lerp(new Color("0a0d18"), 0.4f) : d; }).ToArray();
    /// <summary>The tone of the ramp this value stands for, with the dots of the next one between.</summary>
    static Color Tone(Color[] ramp, float value, float sieve, Color none) { float at = Math.Clamp(value, 0, 1) * ramp.Length; int step = (int)at; if (at - step > sieve) step++; return step <= 0 ? none : ramp[Math.Min(step, ramp.Length) - 1]; }
    static float Step(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    static float[] Smooth(float[] of, int w, int h, int r)
    {
        var a = of; for (int turn = 0; turn < 2; turn++) { var b = new float[a.Length]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; if (of[i] <= 0) continue; float sum = 0; int n = 0; for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) { int qx = x + dx, qy = y + dy; if (qx < 0 || qy < 0 || qx >= w || qy >= h) continue; float v = a[qy * w + qx]; if (v <= 0) continue; sum += v; n++; } b[i] = sum / n; } a = b; } return a;
    }

    /// <summary>A stone in the ground file is many circles: the notches between them, narrower than a small ship, belong to it.</summary>
    static void Fill(float[] high, int w, int h, int r)
    {
        // how much of the box round each point is stone, and how high it is there: sums over rows and columns, so the size of the box costs nothing
        var many = new int[(w + 1) * (h + 1)]; var sum = new double[(w + 1) * (h + 1)]; for (int y = 0; y < h; y++) for (int x = 0, n = 0; x < w; x++) { float v = high[y * w + x]; if (v > 0) n++; int i = (y + 1) * (w + 1) + x + 1; many[i] = many[i - w - 1] + n; sum[i] = sum[i - 1] + sum[i - w - 1] - sum[i - w - 2] + v; }
        for (int y = r; y < h - r - 1; y++) for (int x = r; x < w - r - 1; x++) { if (high[y * w + x] > 0) continue; int a = (y - r) * (w + 1) + x - r, b = a + 2 * r + 1, c = (y + r + 1) * (w + 1) + x - r, d = c + 2 * r + 1, n = many[d] - many[b] - many[c] + many[a]; if (n * 100 > 52 * (2 * r + 1) * (2 * r + 1)) high[y * w + x] = (float)((sum[d] - sum[b] - sum[c] + sum[a]) / n) * 0.8f; }
    }

    // ---------------------------------------------------------------- noise

    static uint Hash(int x, int y) { uint n = (uint)(x * 374761393 + y * 668265263); n = (n ^ n >> 13) * 1274126177; return n ^ n >> 16; }
    static float Some(int x, int y) => (Hash(x, y) & 0xffff) / 65535f;
    static float Noise(float x, float y) { int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y); float fx = x - ix, fy = y - iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); return Mathf.Lerp(Mathf.Lerp(Some(ix, iy), Some(ix + 1, iy), fx), Mathf.Lerp(Some(ix, iy + 1), Some(ix + 1, iy + 1), fx), fy); }
    static float Fbm(float x, float y, int turns) { float sum = 0, much = 0.5f, all = 0; for (int i = 0; i < turns; i++) { sum += Noise(x, y) * much; all += much; much *= 0.5f; (x, y) = (x * 1.6f - y * 1.2f + 11.3f, x * 1.2f + y * 1.6f - 5.7f); } return sum / all; }
    /// <summary>A stone of ice is a plate: flat on top, with cracks in it.</summary>
    static float Plate(float high, float u, float v, float radius) { float top = radius * 0.050f; if (high < top * 0.6f) return high; float flat = Math.Min(high, top + 0.10f * (high - top)); return Ridge(u * 2.3f + 4, v * 2.3f + 1, 4) > 0.968f ? flat * 0.62f : flat; }
    /// <summary>A thin band: 1 in its middle, 0 beyond its width.</summary>
    static float Line(float d, float at, float wide) => 1 - Step(wide * 0.6f, wide, MathF.Abs(d - at));
    /// <summary>A planet below the field (its middle and radius, in radii of the field): how much light a point of it has, from the upper left as everything on a chart; below 0 beside it.</summary>
    static float Ball(float u, float v, float x, float y, float r) { float dx = (u - x) / r, dy = (v - y) / r, up = 1 - dx * dx - dy * dy; return up <= 0 ? -1 : Math.Clamp(-0.70f * dx - 0.58f * dy + 0.42f * MathF.Sqrt(up), 0, 1); }
    static float Ridge(float x, float y, int turns) { float f = Fbm(x, y, turns); return 1 - Math.Abs(2 * f - 1); }

    // ---------------------------------------------------------------- what lies below each place

    /// <summary>The cracks in The Plume's crust, corner by corner: thin lines that begin and end, never a net.</summary>
    static readonly float[][] Cracks = [[-0.92f, -0.28f, -0.74f, -0.20f, -0.66f, -0.05f, -0.48f, 0.02f], [-0.74f, -0.20f, -0.62f, -0.30f], [-0.86f, 0.30f, -0.66f, 0.36f, -0.58f, 0.50f, -0.36f, 0.56f, -0.28f, 0.70f], [-0.58f, 0.50f, -0.62f, 0.64f], [-0.30f, -0.52f, -0.14f, -0.46f, -0.06f, -0.34f], [0.10f, 0.52f, 0.24f, 0.60f, 0.30f, 0.76f], [0.52f, 0.46f, 0.64f, 0.40f], [-0.30f, 0.32f, -0.20f, 0.36f]];
    static bool Crack(float u, float v, float one)
    {
        foreach (var c in Cracks) for (int k = 0; k + 3 < c.Length; k += 2)
        {
            float dx = c[k + 2] - c[k], dy = c[k + 3] - c[k + 1], t = Math.Clamp(((u - c[k]) * dx + (v - c[k + 1]) * dy) / (dx * dx + dy * dy), 0, 1), x = u - c[k] - t * dx, y = v - c[k + 1] - t * dy, along = (k / 2 + t) / (c.Length / 2 - 1), wide = Math.Max(one * 0.55f, 0.011f * 4 * along * (1 - along));
            if (x * x + y * y < wide * wide) return true;
        }
        return false;
    }
    /// <summary>The stair the machine has cut into The Harvested World: where each step begins across the cut and along it (Harvested.Cuts, as a sign), and where its sheer wall stands.</summary>
    static readonly (float Across, float On)[] Stair = [(-0.70f, -0.16f), (-0.47f, -0.20f), (-0.27f, -0.08f), (-0.01f, -0.12f), (0.24f, 0.02f)]; const float StairWall = 0.56f;
    // a world below the field has colours of its own, not the two of its place
    static readonly float[] WorldSteps = [0.10f, 0.22f, 0.38f, 0.56f, 0.76f, 1.0f]; static Color[] WorldRamp(string ink) => Ramp(new Color(ink), WorldSteps);
    static readonly Color[] DeepSea = WorldRamp("3f7fae"), ShallowSea = WorldRamp("58c0ae"), Shore = WorldRamp("7d8a56"), Air = WorldRamp("7fb4ee"), Husk = WorldRamp("bdb3a2"), Crystal = WorldRamp("9a62e0");
    /// <summary>The world below The Shallows (deep sea, shallows round its islands, the sun on the water) and the broken one below The Belt (a stone husk, hollow, full of violet crystals), where the battle has them. null: beside them, or no such place.</summary>
    static (float Tone, Color[] Ink)? World(string place, float u, float v, float one)
    {
        if (place is SpaceMap.First)
        {
            const float X = 1.06f, Y = 0.30f, R = 0.66f; float dx = (u - X) / R, dy = (v - Y) / R, off = MathF.Sqrt(dx * dx + dy * dy); if (off > 1.035f) return null; float day = 0.30f + 0.70f * Math.Clamp(0.62f - 0.55f * dx - 0.42f * dy, 0, 1); if (off > 1 - Math.Max(0.012f, one / R)) return (0.95f * day * (off > 1 ? 0.55f : 1), Air);
            float land = Fbm(u * 2.9f + 3.1f, v * 2.9f + 8.3f, 5) + 0.10f * (Fbm(u * 9, v * 9 + 3, 3) - 0.5f), gx = u - 0.72f, gy = v - 0.16f, glint = MathF.Exp(-(gx * gx + gy * gy) * 60);
            return land > 0.595f ? (0.60f * day * (0.75f + 0.6f * Fbm(u * 8 + 2, v * 8, 3)), Shore) : land > 0.515f ? (Math.Min(0.78f, day * (0.40f + 4.5f * (land - 0.515f)) + 0.4f * glint), ShallowSea) : (day * 0.40f + 0.55f * glint, DeepSea);
        }
        if (place is "belt")
        {
            const float X = 0.48f, Y = -0.48f, R = 0.36f; float dx = (u - X) / R, dy = (v - Y) / R, off = MathF.Sqrt(dx * dx + dy * dy), edge = 1 + 0.07f * (Fbm(MathF.Atan2(dy, dx) * 1.7f + 9, 3, 3) - 0.5f); 
            float sx = dx - 1.02f, sy = dy - 0.20f, slabX = sx * 0.42f + sy * 0.91f, slabY = sy * 0.42f - sx * 0.91f, rough = 0.9f * (Fbm(u * 8 + 5, v * 8, 3) - 0.5f); if (slabX * slabX / 0.150f + slabY * slabY / 0.034f + rough < 1) return (Math.Clamp(0.42f - 1.1f * slabY - 0.35f * slabX, 0.10f, 0.72f) * (0.65f + 0.7f * Fbm(u * 11, v * 11 + 2, 4)), Husk); // a piece of the shell that leans outward where it broke
            if (off > edge || dx > 0.60f + 0.9f * MathF.Abs(dy - 0.10f) + 0.35f * rough) return null; // broken open towards the sun's far side
            float hx = dx - 0.16f, hy = dy - 0.06f, hole = MathF.Sqrt(hx * hx * 1.05f + hy * hy) / 0.66f + 0.22f * (Fbm(u * 6 + 1, v * 6, 3) - 0.5f), away = (hx * 0.75f + hy * 0.66f) / 0.66f; // the sun comes from the upper left: it reaches the far wall of the hollow
            if (hole < 0.90f) { float sharp = Some((int)MathF.Floor((u * 0.8f + v * 0.6f) / 0.024f), (int)MathF.Floor((v * 0.8f - u * 0.6f) / 0.036f)); return (Math.Clamp(0.34f + 0.46f * away, 0.15f, 0.80f) * (0.45f + 0.90f * sharp), Crystal); }
            if (hole < 1.05f) return (away < 0 ? 0.14f : 0.40f + 0.35f * Fbm(u * 14, v * 14, 3), Husk);
            return (Math.Clamp(0.34f - 0.32f * dx - 0.28f * dy, 0.08f, 0.62f) * (0.62f + 0.75f * Fbm(u * 11, v * 11 + 2, 4)), Husk); // darker than the rocks of the field before it
        }
        return null;
    }

    /// <summary>How bright the ground is at a point of the chart (u, v in radii from the middle, down is positive), and whether it is in the place's second colour. one: how wide a dot is, in radii. A sign of the place, not a map of it: the battle has its own picture of each.</summary>
    static (float Tone, bool Second) Below(string place, float u, float v, float r, int cx, int cy, float one)
    {
        float mix = ((SpaceIcons.Sieve(cx, cy) + 0.5f) / 64 - 0.5f) * 0.12f; switch (place)
        {
            case "rings": // streams that bend round their planet, cold grey, only the river golden, broad and narrow, with two true gaps; the moon to the east has cut its lane into them; and the planet's shadow, aslant over the whole field
            {
                var (from, lane, sun) = Rings.OnChart(u * 7.5f, v * 7.5f); bool In(float a, float b) => from > a && from < b; float fine = Noise(from * 1.9f + 40, 3) * 0.55f + Noise(from * 5.3f + 40, 9) * 0.45f, way = Step(1.5f, 0.6f, MathF.Abs(from - 25.95f)), gap = In(21.0f, 21.7f) || In(21.85f, 22.4f) || In(31.3f, 31.7f) || In(31.85f, 32.2f) ? 1 : 0;
                float light = In(20.6f, 21.0f) || In(32.2f, 32.6f) ? 0.90f : 0.22f + 0.62f * fine; return (light * (1 - 0.94f * Math.Max(gap, 0.8f * (1 - lane))) * (1 - 0.45f * way) * (0.55f + 0.45f * sun), In(24.5f, 27.9f));
            }
            case "dustring": // the ring's own streams bent round their planet, broad and narrow, sand and dark; a clean gap to the south; and the planet's shadow, aslant over the whole field
            {
                var (from, _, sun) = DustRing.OnChart(u * 7.5f, v * 7.5f); bool In(float a, float b) => from > a && from < b; float fine = Noise(from * 1.7f + 40, 3) * 0.5f + Noise(from * 4.9f + 40, 9) * 0.5f, dark = In(13.2f, 15.1f) || In(16.0f, 17.4f) || In(19.0f, 20.1f) || In(22.5f, 23.5f) ? 0.66f : 1, gap = In(25.3f, 25.72f) || In(25.88f, 26.2f) ? 1 : 0;
                return ((0.32f + 0.72f * fine) * dark * (1 - 0.94f * gap) * (0.32f + 0.68f * sun), false);
            }
            case "ice": // the small world the floes broke out of: a shell of ice with a ragged wound, one wall in the shade and the other in the sun, and three cracks that run out of it; streams of vapour elsewhere
            {
                float along = u * 0.64f + v * 0.77f, across = v * 0.64f - u * 0.77f, stream = Fbm(along * 0.9f + 3, across * 5.2f, 4); if (Some(cx * 7, cy * 3) > 0.9965f) return (0.95f, true);
                float wu = (u - 0.27f) / 0.62f, wv = (v + 0.32f) / 0.62f, far = MathF.Sqrt(wu * wu + wv * wv); if (far >= 1) return (0.10f + 0.95f * MathF.Pow(Step(0.36f, 0.86f, stream), 1.4f), stream > 0.735f + mix);
                float hu = u - 0.05f, hv = v + 0.55f, off = MathF.Max(0.001f, MathF.Sqrt(hu * hu + hv * hv)), wound = off / 0.15f + 1.1f * (Fbm(hu / off * 1.7f + 5, hv / off * 1.7f + 2, 3) - 0.5f), away = (hu * 0.66f + hv * 0.72f) / off, ice = Fbm(u * 5, v * 5 + 4, 3);
                if (wound < 1) return (away < 0.2f && wound > 0.62f + 0.3f * away ? 0.04f : away > 0 && wound > 0.70f ? 0.40f + 0.30f * away : 0.24f + 0.16f * ice, false);
                foreach (var (x, y, ends) in new[] { (0.92f, 0.40f, 0.62f), (0.28f, 0.96f, 0.55f), (-0.80f, 0.60f, 0.34f) }) { float out_ = hu * x + hv * y; if (out_ > 0 && out_ < ends && MathF.Abs(hv * x - hu * y + 0.10f * (Noise(out_ * 11 + x * 9, y * 7) - 0.5f)) < 0.012f * (1 - 0.6f * out_ / ends)) return (0.04f, false); }
                return (0.15f + 0.60f * Math.Clamp(0.34f - wu * 0.66f - wv * 0.72f, 0, 1) * (0.65f + 0.7f * ice) + (far > 0.965f ? 0.16f : 0) + (wound < 1.12f && away < -0.1f ? 0.16f : 0), false);
            }
            case "icering": // the same in ice: white streams, each giant in black water that it has cut open itself; and the world's shadow from the other side
            {
                var (from, lane, sun) = IceRing.OnChart(u * 7.5f, v * 7.5f); float fine = Noise(from * 1.7f + 40, 7) * 0.5f + Noise(from * 4.7f + 40, 2) * 0.5f, gap = Math.Max(0.72f * (1 - lane), Math.Max(Line(from, 22.58f, 0.5f), Line(from, 30.1f, 0.65f)));
                return ((0.34f + 0.66f * fine) * (1 - 0.95f * gap) * (0.52f + 0.48f * sun) + (gap < 0.3f && Some(cx * 5, cy * 3) > 0.975f ? 0.10f + 0.25f * sun : 0), false);
            }
            case "belt": // a stream of gold dust on one side, far below on the other the small world it came from (World)
            {
                float along = u * 0.83f + v * 0.56f, across = u * 0.56f - v * 0.83f, stream = Step(0.05f, -0.62f, across + 0.16f * (Fbm(along * 1.6f + 3, 7, 3) - 0.5f)), lane = 0.6f * Noise(along * 0.5f + 2, across * 9 + 4) + 0.4f * Noise(along * 0.9f + 6, across * 26);
                float dust = stream * (0.08f + 0.95f * MathF.Pow(Step(0.36f, 0.78f, lane), 1.5f)); if (dust > 0.15f + mix) return (dust * 0.66f + (Some(cx, cy) > 0.985f ? 0.3f : 0), true); return (0.10f + 0.24f * Step(0.44f, 0.8f, Fbm(u * 1.3f + 5, v * 1.9f + 2, 4)) + (Some(cx, cy) > 0.992f ? 0.4f : 0), false);
            }
            case "moon": // only between its halves it is hot; dust to the north-west, and the planet it fell to pieces over, with a dark bruise and rings of cloud where the missing piece came down
            {
                float heat = MathF.Exp(-(u + 0.02f) * (u + 0.02f) * 62) * MathF.Exp(-(v + 0.02f) * (v + 0.02f) * 15) * (0.20f + 1.5f * Fbm(u * 11, v * 6 + 3, 4)); if (heat > 0.17f + mix) return (0.05f + 0.85f * heat, true); float ball = Ball(u, v, -0.98f, 0.34f, 0.80f), dust = Fbm((u * 0.6f + v * 0.8f) * 1.1f + 9, (v * 0.6f - u * 0.8f) * 3.6f, 5);
                if (ball >= 0) { float bu = u + 0.80f, bv = (v + 0.06f) * 1.25f, a = MathF.Sqrt(bu * bu + bv * bv) / 0.46f + 0.10f * (Fbm(u * 7, v * 7, 3) - 0.5f), ring = Math.Max(Line(a, 0.36f, 0.05f), Math.Max(Line(a, 0.66f, 0.045f), Line(a, 1.0f, 0.04f))); ball = ball * (1 - 0.35f * (1 - Step(0.95f, 1.12f, a))) + 0.34f * ring * (0.4f + ball); }
                return ball >= 0 ? (0.07f + 0.60f * Math.Min(ball, 1), false) : (0.05f + 0.60f * Step(0.42f, 0.82f, dust) * Step(-1.1f, 0.8f, -u - v), false);
            }
            case "plume": // black sheets of lava with a thin light edge, dark red cracks that begin and end, ash in banners down the wind; from the north-west a trunk of ash comes up into the cloud; the last light over the edge of the world in the north
            {
                float edge = v + 0.84f - 0.20f * (u + 0.55f) * (u + 0.55f); if (edge < 0) return (0.03f + 0.75f * MathF.Exp(edge * 16) * Step(1.2f, -0.6f, u), false);
                float t = Math.Clamp(((u + 0.20f) * -0.80f + (v + 0.02f) * -0.50f) / 0.89f, 0, 1), x = u + 0.20f + 0.80f * t, y = v + 0.02f + 0.50f * t, off = MathF.Sqrt(x * x + y * y) / (0.150f - 0.045f * t) - 0.95f * (Puff(u * 7, v * 7) - 0.45f);
                if (off < 1) return (Math.Clamp((0.29f - 0.05f * t) * (1 + 0.95f * (-0.53f * x + 0.85f * y) / 0.15f) + 0.50f * (Puff(u * 7, v * 7) - Puff(u * 7 + 0.16f, v * 7 - 0.05f)), 0.10f, 0.52f), false); // the heads of a column of smoke, its light on the side of the sun, darker than the cloud one can hide in
                if (Crack(u + 0.05f * (Fbm(u * 5 + 5, v * 5 + 1, 3) - 0.5f), v + 0.05f * (Fbm(u * 5 + 1, v * 5 + 8, 3) - 0.5f), one)) return (0.62f, true);
                float torn = Fbm(u * 7 + 2, v * 7 + 9, 4) - 0.5f, sheet = Fbm(u * 1.3f + 3, v * 1.3f + 8, 4) * 7 + 1.5f * torn, rim = Fbm(u * 1.9f + 8, v * 1.9f + 4, 3) > 0.54f ? sheet - MathF.Floor(sheet) : 0, ash = Step(0.50f, 0.80f, Fbm(u * 0.8f - v * 0.2f + 3, v * 6.0f + u * 1.7f + 6, 4));
                return (0.13f + (rim > 0.90f ? 0.16f : 0) + 0.06f * Some((int)MathF.Floor(sheet), 5) + 0.20f * ash + 0.40f * MathF.Exp(-edge * 7) * Step(1.2f, -0.6f, u), false);
            }
            case "veil": // a young star has blown the cloud hollow: black where one fights, its green light in the north-west, and all round it the torn wall, lit on the side that looks at the star
            {
                float x = u + 0.34f, y = v + 0.62f, far = MathF.Sqrt(x * x + y * y), a = MathF.Atan2(y, x); if (far < 0.030f) return (1, true);
                float torn = Fbm(u * 3.1f + 5, v * 3.1f + 2, 5), pillar = MathF.Pow(Noise(a * 3.4f + 20, 6), 2.5f), wall = r + 0.62f * (torn - 0.5f) + 0.34f * pillar - 0.10f * MathF.Max(0, v); const float Rim = 0.80f;
                if (wall > Rim) { float deep = wall - Rim, seam = MathF.Exp(-deep * 9), folds = Ridge(u * 3.5f + 1.5f * torn, v * 3.5f, 4); return (0.07f + (0.95f * seam + 0.42f * MathF.Pow(folds, 3)) * (0.35f + 0.9f * MathF.Exp(-far * 0.75f)), false); }
                float rays = 0.45f + 0.9f * MathF.Pow(Noise(a * 7 + 40, far * 0.8f), 2), light = MathF.Exp(-far * 13) + 0.62f * rays * MathF.Exp(-far * 3.6f); return light > 0.10f + mix * 0.5f ? (Math.Min(light, 1), true) : (0.03f, false);
            }
            case "storm": // one stands in its eye: dark water, and round it two rings of cloud. The sun goes down in the west: day there, night in the east, and in the night one flash
            {
                float x = u - 0.02f, y = v - 0.10f, far = MathF.Sqrt(x * x + y * y), a = MathF.Atan2(y, x), rough = Fbm(u * 2.4f + 3, v * 2.4f + 8, 5), at = far + 0.40f * (rough - 0.5f) + 0.06f * MathF.Cos(a - 0.6f), wall = Step(0.62f, 0.72f, at), gap = Line(at, 0.95f, 0.06f);
                if (wall > 0.35f + mix) { float day = Step(0.62f, -0.85f, u + 0.20f * v), heads = Fbm(u * 3.6f + 1, v * 3.6f, 3) - Fbm((u - 0.06f) * 3.6f + 1, (v - 0.04f) * 3.6f, 3), rim = MathF.Exp(-MathF.Abs(at - 0.70f) * 6), dx = u - 0.74f, dy = v + 0.30f, flash = MathF.Exp(-(dx * dx + dy * dy) * 34); return ((0.09f + (0.10f + 0.80f * day) * (0.36f + 0.42f * rim + 1.7f * heads) + 1.0f * flash * (0.55f + 1.6f * heads)) * (1 - 0.8f * gap), true); }
                return (0.03f + 0.50f * MathF.Pow(Noise(far * 15 + 0.9f * MathF.Sin(a), 3), 1.6f) * Step(0.16f, 0.62f, far) * (0.45f + 0.55f * Step(-0.5f, 0.5f, v)), false);
            }
            case "night": // the edge of the world with the first sun behind it and the aurora over it; below it the lights of a coast in the west, cut off along a hard line: there a whole country has gone dark. Black sea where one fights
            {
                float edge = v + 0.46f - 0.16f * u * u, way = v + 0.86f - 0.14f * MathF.Sin(u * 4.1f + 0.8f), ray = 0.45f + 0.55f * Noise(u * 26 + way * 3, 4); if (edge < 0) { float sun = MathF.Exp(edge * 22); return sun > 0.30f + mix ? (0.20f + 0.62f * sun, true) : (0.03f + (way > 0 ? MathF.Exp(-way * 26) : MathF.Exp(way * 7)) * 0.80f * ray, false); }
                float coast = 0.34f * (Fbm(v * 2.4f + 3, u * 1.2f + 9, 4) - 0.5f), west = -0.20f + coast - u, east = u - 0.62f - 0.7f * coast, land = Math.Max(west, east); if (land < 0) return (0.02f, true);
                float ex = (u + 0.80f) / 0.335f, ey = (v - 0.10f) / 0.27f; if (ex * ex + ey * ey + 1.1f * (Noise(u * 11 + 4, v * 11) - 0.5f) < 1) return (0.045f, true); // it is as dark there as the sea, and its edge is hard
                float lamps = 0; void Town(float x, float y, float size) { float d = MathF.Sqrt((u - x) * (u - x) + (v - y) * (v - y)) / size; lamps = Math.Max(lamps, 1.25f * MathF.Exp(-d * 1.5f)); }
                void Road(float x, float y, float x2, float y2) { var d = new Vector2(x2 - x, y2 - y); float far = d.Length(); d /= far; var p = new Vector2(u - x, v - y); float t = p.Dot(d), bend = 0.10f * (Noise(t * 7 + x * 9, y * 5) - 0.5f) * MathF.Sin(Mathf.Pi * Math.Clamp(t / far, 0, 1)); if (t > 0 && t < far && MathF.Abs(p.Dot(d.Orthogonal()) - bend) < one * 0.75f) lamps = Math.Max(lamps, 0.72f); }
                Town(-0.46f, 0.06f, 0.200f); Town(-0.36f, 0.42f, 0.060f); Town(-0.60f, 0.54f, 0.075f); Town(-0.62f, -0.28f, 0.060f); Town(-0.30f, 0.70f, 0.060f); Town(-0.84f, 0.42f, 0.045f); Town(0.80f, 0.30f, 0.085f); Town(0.72f, -0.10f, 0.045f); Town(0.66f, 0.56f, 0.040f);
                Road(-0.46f, 0.06f, -0.36f, 0.42f); Road(-0.36f, 0.42f, -0.60f, 0.54f); Road(-0.36f, 0.42f, -0.30f, 0.70f); Road(-0.46f, 0.06f, -0.62f, -0.28f); Road(-0.60f, 0.54f, -0.84f, 0.42f); Road(-0.60f, 0.54f, -0.76f, 0.20f); Road(-0.62f, -0.28f, -0.88f, -0.10f); Road(0.80f, 0.30f, 0.72f, -0.10f); Road(0.80f, 0.30f, 0.66f, 0.56f);
                float few = 0.05f * Step(0.02f, 0.10f, land); return Some(cx * 5 + 2, cy * 9 + 4) < lamps + few ? (Math.Min(1, 0.45f + 0.60f * lamps + 0.20f * Some(cx, cy + 77)), true) : (0.13f, true);
            }
            case "graveyard": // dust in long streaks, the back of a giant far below, a pale world to the west and a dead wheel behind the enemy
            {
                float along = u * 0.80f + v * 0.60f, across = v * 0.80f - u * 0.60f, streak = Fbm(along * 0.7f + 21, across * 5.5f + 2, 5), cloud = Fbm(u * 2 + 4, v * 2 + 9, 5); bool shard = Some(cx * 3 + 1, cy * 7) > 0.990f; if (shard) return (0.42f + 0.35f * Some(cx, cy), false);
                float ball = Ball(u, v, -1.14f, 0.12f, 0.46f); if (ball >= 0) return (0.14f + 0.62f * ball * (0.55f + 0.9f * Fbm(u * 1.6f + 3, v * 4.5f + 6, 4)), true);
                float rx = (u - 0.40f) * 0.98f - (v + 0.76f) * 0.20f, ry = ((u - 0.40f) * 0.20f + (v + 0.76f) * 0.98f) / 0.40f, rim = MathF.Sqrt(rx * rx + ry * ry), spoke = Math.Min(MathF.Abs(rx), MathF.Abs(ry)); if (MathF.Abs(rim - 0.41f) < 0.050f && !(rx > 0.05f && ry < -0.1f && rx < 0.24f) || rim < 0.41f && spoke < 0.022f || rim < 0.085f) return (0.42f + 0.22f * Step(-0.3f, 0.4f, ry) + 0.10f * Some(cx, cy * 3), false);
                float hx = (u + 0.06f) * 0.83f - (v - 0.52f) * 0.56f, hy = (u + 0.06f) * 0.56f + (v - 0.52f) * 0.83f; bool giant = MathF.Abs(hy) < 0.17f && hx is > -0.62f and < 0.34f; if (giant && Some(cx + 9, cy * 3) > 0.985f) return (0.75f, true); float plate = giant ? 0.30f + 0.16f * MathF.Floor(3 * Noise(hx * 16, MathF.Floor(hy * 14))) / 2 : 0;
                return (0.04f + Math.Max(plate, 0.50f * Step(0.50f, 0.84f, streak)) + 0.50f * Step(0.46f, 0.80f, cloud) * Step(0.35f, 1.3f, -u - v), false);
            }
            case "yard": // a coast by night: streets and lamps where there is land
            {
                float land = Fbm(u * 1.25f + 8, v * 1.25f + 3, 5) + 0.10f * u, gx = MathF.Abs((u * 7.5f + 50) % 1 - 0.5f), gy = MathF.Abs((v * 7.5f + 50) % 1 - 0.5f); int bx = (int)MathF.Floor(u * 7.5f), by = (int)MathF.Floor(v * 7.5f); if (land < 0.50f) return (land > 0.485f ? 0.34f : 0.05f + 0.22f * Fbm(u * 2 + 3, v * 6 + 30, 4), false);
                bool lamp = gx < 0.06f && gy < 0.06f && Some(bx * 3 + 5, by * 5 + 1) > 0.25f, line = Math.Min(gx, gy) < 0.030f; return lamp ? (0.95f, true) : Some(cx * 3 + 1, cy * 7 + 5) < 0.16f * Step(0.50f, 0.62f, land) ? (0.40f + 0.30f * Some(cx, cy), true) : (line ? 0.30f : 0.10f + 0.16f * Step(0.50f, 0.70f, land), false);
            }
            case "harvested": // the edge of the world runs across the north, and a stair of long straight steps is cut out of it, right through that edge
            {
                float across = u * 0.951f + v * 0.309f, on = u * 0.309f - v * 0.951f, rim = 1.02f - MathF.Sqrt((u + 0.10f) * (u + 0.10f) + (v - 0.40f) * (v - 0.40f)), ash = Fbm(u * 2.6f + 4, v * 2.6f + 8, 5); int step = -1; for (int i = 0; i < Stair.Length; i++) if (across > Stair[i].Across && across < StairWall && on > Stair[i].On) step = i;
                float off = across - Stair[0].Across, wide = Stair[1].Across - Stair[0].Across, by = on - Stair[0].On - 0.10f; if (off > 0.010f && off < wide - 0.010f && by is > -0.030f and < 0.085f && (by > 0 || off % 0.060f < 0.024f)) return (by < 0 ? 0.52f : by < 0.034f ? off % 0.084f < 0.03f ? 0.36f : 0.60f : 0.80f, true); if (off > -0.03f && off < wide + 0.02f && by is > -0.06f and < 0.115f) return (0.06f, false); // the machine that cuts it, across the uppermost step, its teeth towards the fight
                float fire = off > -0.05f && off < wide + 0.03f && by <= -0.03f && rim > 0.04f ? MathF.Exp((by + 0.03f) * 4.5f) * Step(-0.05f, 0.03f, off) * Step(wide + 0.03f, wide - 0.04f, off) : 0; if (fire > 0.16f + 0.75f * ash) return (0.45f + 0.55f * fire, true); // what it tears open burns before its teeth
                if (rim < 0.16f * step + 0.10f && step >= 0 || rim < 0) return (step >= 0 ? 0 : 0.55f * MathF.Exp(rim * 9), false); if (step < 0) return (rim < 0.03f ? 0.75f : 0.05f + 0.34f * Step(0.42f, 0.80f, ash), false);
                float wall = across - Stair[step].Across; return wall < Math.Max(0.040f, 1.5f * one) ? (0.72f - 0.06f * step, false) : (0.38f - 0.075f * step, false); // each wall lies in the sun, each floor is darker than the one above it
            }
            case "charter": // the city: rays out of its middles, single lamps, a dark sea to the south-west, quiet in the middle where one fights; the ring crosses it
            {
                float bow = MathF.Abs(v + 0.52f - 0.42f * u - 0.30f * u * u); if (bow < 0.030f) return (0.75f, false); if (bow < 0.055f) return (0, false);
                float sea = 1.25f * MathF.Exp(-((u + 0.24f) * (u + 0.24f) + (v - 0.46f) * (v - 0.46f)) * 11) + 1.1f * (Fbm(u * 2.1f + 7, v * 2.1f + 2, 4) - 0.5f); if (sea > 0.37f && u < 0.12f && v > 0.05f) return sea > 0.42f ? (0.03f, false) : (0.40f, true); float gx = u * 1.55f + 20, gy = v * 1.55f + 20, near = 9, way = 0, own = 0; // the nearest middle
                for (int y = (int)gy - 1; y <= (int)gy + 1; y++) for (int x = (int)gx - 1; x <= (int)gx + 1; x++) { float dx = x + 0.2f + 0.6f * Some(x, y) - gx, dy = y + 0.2f + 0.6f * Some(x + 31, y) - gy, d = MathF.Sqrt(dx * dx + dy * dy); if (d < near) { near = d; way = MathF.Atan2(dy, dx); own = Some(x, y + 57); } }
                float arm = MathF.Pow(0.5f + 0.5f * MathF.Cos(way * (6 + (int)(own * 3)) + own * 9 + 1.6f * MathF.Sin(near * 9 + own * 5)), 7) * MathF.Exp(-near * 1.9f), lamps = Some(cx * 3 + 2, cy * 5 + 9) < 0.26f * MathF.Exp(-near * 2.6f) ? 0.55f : 0; float light = (0.85f * MathF.Exp(-near * 7) + 0.9f * arm + lamps) * (0.30f + 0.70f * Step(0.55f, 1.15f, MathF.Sqrt(u * u + v * v)));
                return light > 0.30f + mix ? (0.30f + 0.8f * light, own > 0.4f) : (0.05f + 0.25f * light, false);
            }
            default: // The Shallows: one great bank on the side of the sun, a dark channel through the middle, shreds beyond it (and the planet: World)
            {
                float bend = Fbm(u * 1.3f + 1.7f, v * 1.3f + 9.2f, 5) - 0.5f, folds = Fbm(u * 3.1f + v * 1.2f + bend * 1.7f, v * 4.2f + 4 - bend, 5), sun = -0.80f * u - 0.60f * v, bank = Step(0.02f, 0.62f, sun + 1.5f * bend), shreds = Step(0.34f, 0.95f, -sun + 2.0f * bend) * 0.42f;
                float lamp = MathF.Exp(-((u + 0.50f) * (u + 0.50f) + (v - 0.23f) * (v - 0.23f)) * 11); // the cloud shines on the gas round it
                return (0.04f + (bank * 0.62f + shreds) * (0.25f + 0.95f * Step(0.30f, 0.75f, folds)) + 0.62f * lamp * (0.55f + 0.7f * folds), false);
            }
        }
    }
}
