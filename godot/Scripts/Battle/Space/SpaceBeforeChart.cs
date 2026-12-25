using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A place as a chart, drawn from its ground file: solid things as solid shapes, thick gas as dots, the edge as a light dotted line, everything in the place's own two colours. Rock is round and lit from one side, ice is a bright plate
/// with a thick edge, dead steel has ribs. One point of the picture is one pixel of the screen, so it is made again when the window grows. rule: 78-before-and-after-the-battle B2
/// </summary>
public static class SpaceBeforeChart
{
    /// <summary>So much of the field's radius from the middle to the picture's side: the edge line has air round it.</summary>
    public const float Wide = 1.107f;

    static readonly float[] Bayer = Enumerable.Range(0, 64).Select(i => { int x = i & 7, y = i >> 3, v = 0; for (int k = 0; k < 3; k++) v += new[] { 0, 2, 3, 1 }[((y >> k) & 1) * 2 + ((x >> k) & 1)] << (2 * (2 - k)); return (v + 0.5f) / 64; }).ToArray();
    /// <summary>The pattern of 8 by 8 that everything here dissolves in.</summary>
    public static float Dot(int x, int y) => Bayer[(y & 7) * 8 + (x & 7)];

    /// <param name="size">The picture's side in pixels.</param>
    /// <param name="dot">A dot's side in pixels: two points of the page.</param>
    /// <param name="edge">With the edge of the field.</param>
    public static Image Draw(Rules.SpaceGround ground, SpacePage.Place ink, int size, int dot, bool edge)
    {
        var at = new byte[size * size * 4]; float half = size / 2f, per = half / (ground.RadiusMm * Wide);
        void Put(int x, int y, Color c, float a) { if (x < 0 || y < 0 || x >= size || y >= size || a <= 0) return; int i = (y * size + x) * 4; float had = at[i + 3] / 255f, all = a + had * (1 - a); for (int k = 0; k < 3; k++) at[i + k] = (byte)Math.Clamp((c[k] * a + at[i + k] / 255f * had * (1 - a)) / all * 255 + 0.5f, 0, 255); at[i + 3] = (byte)(all * 255 + 0.5f); }

        // thick gas: how deep one is in it says how close the dots stand
        if (ground.Gas.Length > 0)
        {
            var deep = new float[size * size]; foreach (var cloud in ground.Gas) foreach (var c in cloud.Circles)
            {
                float cx = half + c.X * per, cy = half - c.Y * per, r = c.R * per * 1.1f; int x0 = Math.Max(0, (int)(cx - r)), x1 = Math.Min(size - 1, (int)(cx + r)), y0 = Math.Max(0, (int)(cy - r)), y1 = Math.Min(size - 1, (int)(cy + r));
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float d = MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r; if (d < 1) { ref float v = ref deep[y * size + x]; v = 1 - (1 - v) * (1 - 0.62f * MathF.Min(1, (1 - d) * 2.6f)); } }
            }
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) { int cx = x / dot, cy = y / dot, mx = Math.Min(size - 1, cx * dot + dot / 2), my = Math.Min(size - 1, cy * dot + dot / 2); float v = deep[my * size + mx]; if (v > 0 && v * 0.92f > Dot(cx, cy)) Put(x, y, ink.Gas.Lerp(Colors.White, v > 0.8f ? 0.12f : 0), 0.9f); }
        }

        // solid things: the union of their circles as a hill, so that light falls on them
        var light = new Vector3(-0.55f, -0.55f, 0.63f).Normalized(); foreach (var rock in ground.Rocks)
        {
            var round = rock.Circles.Select(c => (X: half + c.X * per, Y: half - c.Y * per, R: MathF.Max(c.R * per, 0.62f))).ToArray(); float x0 = round.Min(c => c.X - c.R), x1 = round.Max(c => c.X + c.R), y0 = round.Min(c => c.Y - c.R), y1 = round.Max(c => c.Y + c.R);
            for (int y = Math.Max(0, (int)y0 - 1); y <= Math.Min(size - 1, (int)y1 + 1); y++) for (int x = Math.Max(0, (int)x0 - 1); x <= Math.Min(size - 1, (int)x1 + 1); x++)
            {
                float cover = 0, inside = -1, high = 0; Vector3 way = Vector3.Back;
                foreach (var c in round) { float dx = x + 0.5f - c.X, dy = y + 0.5f - c.Y, d = MathF.Sqrt(dx * dx + dy * dy); cover = MathF.Max(cover, Math.Clamp(c.R - d + 0.5f, 0, 1)); inside = MathF.Max(inside, c.R - d); if (d < c.R && MathF.Sqrt(c.R * c.R - d * d) is var h && h > high) { high = h; way = new Vector3(dx, dy, h) / c.R; } }
                if (cover <= 0) continue; int px = x / dot, py = y / dot; var tone = ink.Solid;
                if (size >= 100) switch (ink.Look) // a tiny chart only shows where things are
                {
                    case "ice": tone = inside < dot * 1.1f ? (x + 0.5f - (x0 + x1) / 2 + y + 0.5f - (y0 + y1) / 2 > 0 ? ink.Gas : ink.Solid.Lerp(Colors.White, 0.5f)) : ink.Solid.Darkened(way.Z < 0.93f && 0.35f > Dot(px, py) ? 0.22f : 0.06f); break;
                    case "steel": tone = inside < dot * 0.75f ? ink.Solid.Lerp(Colors.White, 0.22f) : (px + py) % 4 == 0 ? ink.Solid.Darkened(0.1f) : ink.Solid.Darkened(0.58f); break;
                    default: float lit = 0.5f + 0.72f * way.Dot(light); tone = lit > 0.62f + 0.5f * Dot(px, py) ? ink.Solid.Lerp(Colors.White, 0.18f) : lit > 0.12f + 0.5f * Dot(px, py) ? ink.Solid.Darkened(0.16f) : ink.Solid.Darkened(0.52f); break;
                }
                Put(x, y, tone, cover);
            }
        }

        if (edge)
        {
            float r = ground.RadiusMm * per; int marks = (int)(MathF.Tau * r / (dot * 2.6f)), wide = Math.Max(1, dot / 2); for (int i = 0; i < marks; i++) { float a = i * MathF.Tau / marks; int x = (int)(half + r * MathF.Cos(a)), y = (int)(half + r * MathF.Sin(a)); for (int j = 0; j < wide * wide; j++) Put(x + j % wide, y + j / wide, Look.Text, 0.62f); }
        }
        return Image.CreateFromData(size, size, false, Image.Format.Rgba8, at);
    }

    /// <summary>Where a side comes in, on a chart so many points wide: from its middle.</summary>
    public static Vector2 Start(Rules.SpaceGround ground, int which, float size) { var s = ground.Sides[which]; return new Vector2(s.X, -s.Y) * (size / 2 / (ground.RadiusMm * Wide)); }
}
