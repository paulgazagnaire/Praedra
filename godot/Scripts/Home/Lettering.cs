using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Home;

/// <summary>The game's name in letters drawn by the game itself, no font: Roman capitals as cut in stone, thick stems and thin bars. One point of the picture is one dot.</summary>
public static class Lettering
{
    const float T = 0.175f, Thin = 0.058f, Foot = 0.042f, Out = 0.075f; // shares of the letters' height: a stem, a thin bar, a serif, how far a serif reaches out

    // ---------------------------------------------------------------- shapes; x to the right, y up from the foot of the letters, the letters 1 high
    delegate bool In(float x, float y);
    static bool Box(float x, float y, float x0, float y0, float x1, float y1) => x >= x0 && x <= x1 && y >= y0 && y <= y1;
    static bool Oval(float x, float y, float cx, float cy, float rx, float ry) { float a = (x - cx) / rx, b = (y - cy) / ry; return a * a + b * b <= 1; }
    /// <summary>A bar between two heights, its left edge going from x0 (at y0) to x1 (at y1), so wide.</summary>
    static bool Slope(float x, float y, float x0, float y0, float x1, float y1, float wide) { if (y < y0 || y > y1) return false; float l = x0 + (x1 - x0) * (y - y0) / (y1 - y0); return x >= l && x <= l + wide; }
    /// <summary>A stem with its feet: serifs that swell out of it.</summary>
    static bool Stem(float x, float y, float x0, bool top = true, bool foot = true, float reach = Out)
    {
        if (Box(x, y, x0, 0, x0 + T, 1)) return true; const float R = 0.075f;
        bool Serif(float up) { if (up < 0 || up > Foot + R) return false; float o = x < x0 ? x0 - x : x - x0 - T; if (o < 0 || o > reach) return false; if (up <= Foot) return true; float q = up - Foot; return o < R && (R - o) * (R - o) + (R - q) * (R - q) >= R * R && o + q < R; }
        return foot && Serif(y) || top && Serif(1 - y);
    }
    static bool Bowl(float x, float y, float from, float mid, float cy, float rx, float ry) => // from the stem out and back to it, thick at its side
        x >= from && (x <= mid ? Math.Abs(y - cy) <= ry && Math.Abs(y - cy) >= ry - Thin : Oval(x, y, mid, cy, rx, ry) && !Oval(x, y, mid, cy, rx - T * 1.06f, ry - Thin));
    static bool P(float x, float y) => Stem(x, y, Out) || Bowl(x, y, Out + T, 0.36f, 0.725f, 0.36f, 0.275f);
    static bool R(float x, float y) => Stem(x, y, Out) || Bowl(x, y, Out + T, 0.36f, 0.735f, 0.35f, 0.265f) || y < 0.50f && (Slope(x, y, 0.655f, 0.0f, 0.315f, 0.50f, T * 1.18f) || Box(x, y, 0.62f, 0, 0.93f, Foot));
    static bool A(float x, float y)
    {
        const float L = 0.10f, Top = 0.445f, End = 0.70f; if (y > 1) return false; // the thin way up, the thick way down
        bool left = Slope(x, y, L, 0, Top + 0.02f, 1, Thin * 1.25f), right = Slope(x, y, End, 0, Top - 0.065f, 1, T * 1.12f), bar = Box(x, y, 0.2f, 0.30f, 0.76f, 0.30f + Thin) && x > L + (Top - L) * y && x < End + (Top - 0.065f - End) * y + 0.02f;
        return left || right || bar || Box(x, y, 0.0f, 0, 0.27f, Foot) || Box(x, y, End - 0.08f, 0, End + T * 1.12f + 0.075f, Foot);
    }
    static bool E(float x, float y)
    {
        if (Stem(x, y, Out)) return true; const float End = 0.66f;
        bool top = Box(x, y, Out, 1 - Thin, End - 0.02f, 1) || x > End - 0.13f && x < End - 0.02f && y <= 1 && y >= 1 - Thin - (x - (End - 0.13f)) * 1.35f, low = Box(x, y, Out, 0, End + 0.02f, Thin) || x > End - 0.14f && x < End + 0.02f && y >= 0 && y <= Thin + (x - (End - 0.14f)) * 1.25f;
        const float M = 0.52f; bool mid = Box(x, y, Out, M, End - 0.14f, M + Thin) || x > End - 0.21f && x < End - 0.14f && Math.Abs(y - M - Thin / 2) <= Thin / 2 + (x - (End - 0.21f)) * 1.1f; return top || low || mid;
    }
    static bool D(float x, float y) => Stem(x, y, Out) || Bowl(x, y, Out + T, 0.36f, 0.5f, 0.50f, 0.5f);
    /// <summary>The letters, how wide each is, and the space to the next one, so that the eye sees the same everywhere: an R and an A leave a hole between them, so their feet run into each other, as cut in stone.</summary>
    static readonly (In Of, float Wide, float Next)[] Word = [(P, 0.72f, 0.15f), (R, 0.93f, -0.09f), (A, 0.97f, 0.09f), (E, 0.68f, 0.19f), (D, 0.86f, 0.17f), (R, 0.93f, -0.09f), (A, 0.97f, 0)];

    /// <summary>The name so many dots high: white where a letter is.</summary>
    public static Image Draw(int high)
    {
        float wide = Word.Sum(l => l.Wide + l.Next); int w = (int)MathF.Ceiling(wide * high) + 2; var data = new byte[w * high]; const int N = 4; float x0 = 1;
        foreach (var (of, lw, next) in Word)
        {
            int from = (int)x0, to = Math.Min(w - 1, (int)(x0 + lw * high) + 1); float start = MathF.Round(x0);
            for (int y = 0; y < high; y++) for (int x = from; x <= to; x++) { int n = 0; for (int i = 0; i < N * N; i++) if (of((x + (i % N + 0.5f) / N - start) / high, 1 - (y + (i / N + 0.5f) / N) / high)) n++; if (n * 2 >= N * N) data[y * w + x] = 255; }
            x0 += (lw + next) * high;
        }
        return Image.CreateFromData(w, high, false, Image.Format.L8, data);
    }
}
