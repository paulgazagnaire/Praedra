using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The little pictures of the battle screen: the icons of the orders (16 by 16, in the hand of the game's other icons: 1 dark, 2 middle, 3 light, 4 brightest), each class's own icon, and the dots that fill the frame of an order at work. All of it is code; each is drawn once and kept.</summary>
public static class SpaceIcons
{
    public static readonly string[] Stop =
    [
        "................",
        "................",
        "...3333333333...",
        "...3222222221...",
        "...3222222221...",
        "...3222222221...",
        "...3222222221...",
        "...3222222221...",
        "...3222222221...",
        "...3222222221...",
        "...3222222221...",
        "...3222222221...",
        "...1111111111...",
        "................",
        "................",
        "................",
    ];
    public static readonly string[] Back =
    [
        "................",
        "................",
        "................",
        ".....3..........",
        "....32..........",
        "...322..........",
        "..3222333333....",
        ".32222222222....",
        "..12222222222...",
        "...122111112221.",
        "....12.....1221.",
        ".....1......221.",
        "............221.",
        "...........221..",
        "................",
        "................",
    ];
    public static readonly string[] Turn =
    [
        "................",
        "......3333......",
        "....33222233....",
        "...322....223...",
        "..32........23..",
        "..32.....3..23..",
        ".........32.....",
        ".....3333222....",
        "..32222222222...",
        ".....1111222....",
        ".........12.....",
        "..32.....1..23..",
        "...322....223...",
        "....11222211....",
        "......1111......",
        "................",
    ];
    public static readonly string[] Defensive =
    [
        "................",
        "..333333333333..",
        "..322222222221..",
        "..322224422221..",
        "..322224422221..",
        "..322444444221..",
        "..322444444221..",
        "..322224422221..",
        "...3222442221...",
        "...3222222221...",
        "....32222221....",
        ".....322221.....",
        "......3221......",
        ".......31.......",
        "................",
        "................",
    ];
    public static readonly string[] Aggressive =
    [
        "................",
        ".33..........33.",
        ".322........223.",
        "..322......223..",
        "...322....223...",
        "....322..223....",
        ".....322223.....",
        "......3223......",
        "......2332......",
        ".....322221.....",
        ".3..322..221..1.",
        ".3232222.2221211",
        "..322.......211.",
        "..3222.....2111.",
        ".322.11...11.21.",
        ".11...........1.",
    ];
    public static readonly string[] Passive =
    [
        "................",
        "................",
        "................",
        "................",
        ".33..........33.",
        "..322......223..",
        "...3222222222...",
        "....12222221....",
        "......1111......",
        "...3...33...3...",
        "..32...32...23..",
        "..1....22....1..",
        ".......11.......",
        "................",
        "................",
        "................",
    ];
    public static readonly string[] Close =
    [
        "................",
        "................",
        "...........333..",
        "...........322..",
        "....3......322..",
        "....32.....322..",
        "....322....322..",
        ".3333322...322..",
        ".22222222..322..",
        ".11112222..322..",
        "....122....322..",
        "....12.....322..",
        "....1......322..",
        "...........111..",
        "................",
        "................",
    ];
    public static readonly string[] Afar =
    [
        "................",
        "................",
        "................",
        ".33..........33.",
        ".32..........32.",
        ".32..3....3..32.",
        ".32.32....32.32.",
        ".32322222222232.",
        ".32122222222132.",
        ".32.12....12.32.",
        ".32..1....1..32.",
        ".32..........32.",
        ".11..........11.",
        "................",
        "................",
        "................",
    ];
    public static readonly string[] Behind =
    [
        "................",
        ".....333333.....",
        "...3322222233...",
        "..3221....1223..",
        "..32........32..",
        "..32..3333..32..",
        "..32..3222..32..",
        "..32..3222..32..",
        "..32..1111..32..",
        "..32........32..",
        "..32...3....32..",
        "..322.32...322..",
        "...1232222222...",
        "....1322222.1...",
        "......12........",
        ".......1........",
    ];
    public static readonly string[] Line =
    [
        "................",
        "................",
        "................",
        ".......33.......",
        "......3221......",
        "..33..3221..33..",
        ".3221.3221.3221.",
        ".3221.3221.3221.",
        ".3221.3221.3221.",
        ".3221.3221.3221.",
        ".3221.1111.3221.",
        ".1111......1111.",
        "................",
        "................",
        "................",
        "................",
    ];
    public static readonly string[] Column =
    [
        "................",
        ".......33.......",
        "......3221......",
        "......3221......",
        ".......11.......",
        "................",
        ".......33.......",
        "......3221......",
        "......3221......",
        ".......11.......",
        "................",
        ".......33.......",
        "......3221......",
        "......3221......",
        ".......11.......",
        "................",
    ];
    public static readonly string[] Formation =
    [
        "................",
        ".......33.......",
        "......3221......",
        "......3221......",
        ".......11.......",
        "................",
        "...33......33...",
        "..3221....3221..",
        "..3221....3221..",
        "...11......11...",
        "................",
        "33............33",
        "221..........322",
        "221..........322",
        "11............11",
        "................",
    ];
    public static readonly string[] Go =
    [
        "................",
        "...........3333.",
        "..........32222.",
        ".........322.22.",
        "............2.2.",
        "...........22.2.",
        "..........22....",
        ".........22.....",
        "........22......",
        ".......22.......",
        "......22........",
        ".....21.........",
        "..3321..........",
        ".32221..........",
        ".2221...........",
        "..11............",
    ];
    public static readonly string[] Quiet =
    [
        "................",
        "......3333......",
        "....33222211....",
        "...322.........1",
        "..322...........",
        "..32............",
        ".322............",
        ".322............",
        ".322............",
        ".322............",
        "..32............",
        "..322........1..",
        "...3222....221..",
        "....11222222....",
        "......1111......",
        "................",
    ];
    public static readonly string[] Retreat =
    [
        "................",
        "..33333333......",
        "..3222222.......",
        "..322...........",
        "..322....3......",
        "..322....32.....",
        "..322....322....",
        "..322333332221..",
        "..322222222222..",
        "..322111112221..",
        "..322....122....",
        "..322....12.....",
        "..322....1......",
        "..3222222.......",
        "..11111111......",
        "................",
    ];
    public static readonly string[] Launch =
    [
        "................",
        ".......3........",
        "......322.......",
        ".....32222......",
        "....3222222.....",
        "...322222222....",
        ".....2222.......",
        ".....2222.......",
        ".....1111.......",
        "................",
        "..3..........3..",
        "..32........32..",
        "..322222222222..",
        "..1111111111111.",
        "................",
        "................",
    ];
    public static readonly string[] Strike =
    [
        "................",
        ".........33.....",
        "..........322...",
        "...........322..",
        "....33333333322.",
        "..3322222222222.",
        "..1122222222222.",
        "....11111111122.",
        "...........122..",
        "..........122...",
        ".........11.....",
        "................",
        "..33..33..33....",
        "..22..22..22....",
        "..11..11..11....",
        "................",
    ];
    public static readonly string[] Home =
    [
        "................",
        "......3322......",
        "......3222......",
        "......2222......",
        "......2222......",
        "...3322222222...",
        "....22222222....",
        ".....222222.....",
        "......2222......",
        ".......11.......",
        "..3..........3..",
        "..32........32..",
        "..322222222222..",
        "..111111111111..",
        "................",
        "................",
    ];
    public static readonly string[] Field =
    [
        "................",
        ".....333333.....",
        "...33......33...",
        "..3..........3..",
        "..3...3333...3..",
        ".3...3....3...3.",
        ".3..3......3..3.",
        ".3..3..44..3..3.",
        ".3..3..44..3..3.",
        ".3..3......3..3.",
        ".3...3....3...3.",
        "..3...3333...3..",
        "..3..........3..",
        "...33......33...",
        ".....333333.....",
        "................",
    ];
    public static readonly string[] HoldBeam =
    [
        "................",
        ".33.............",
        ".322............",
        ".3222...........",
        "..1222..........",
        "...1444.........",
        "....1444........",
        ".....1444.......",
        "......1444......",
        ".......1444.....",
        "........144.....",
        ".........3333...",
        "........32222...",
        "........32222...",
        "........11111...",
        "................",
    ];
    public static readonly string[] Ask =
    [
        "................",
        ".....333333.....",
        "....32222221....",
        "...322....221...",
        "...322....221...",
        "...111....221...",
        ".........2221...",
        "........2221....",
        ".......2221.....",
        ".......221......",
        ".......221......",
        "................",
        ".......332......",
        ".......221......",
        "................",
        "................",
    ];
    public static readonly string[] Star =
    [
        "...4....",
        "...3....",
        ".44344..",
        "..3332..",
        "..323...",
        ".32..2..",
        "........",
        "........",
    ];

    static readonly Dictionary<(object, string), ImageTexture> _made = new();
    /// <summary>An icon in the four tones of a ramp of the game: you, enemy, danger, words, idle.</summary>
    public static ImageTexture Of(string[] grid, string ramp)
    {
        if (grid == null) return null; if (_made.TryGetValue((grid, ramp), out var known)) return known; var ink = PixelIcons.Ramp(ramp); int wide = 0; foreach (string l in grid) wide = Math.Max(wide, l.Length);
        var im = Image.CreateEmpty(wide, grid.Length, false, Image.Format.Rgba8); for (int y = 0; y < grid.Length; y++) for (int x = 0; x < grid[y].Length; x++) if (grid[y][x] is >= '1' and <= '4' and char c) im.SetPixel(x, y, ink[c - '0']);
        return _made[(grid, ramp)] = ImageTexture.CreateFromImage(im);
    }
    /// <summary>The icon of a class of ships or of squadrons.</summary>
    public static ImageTexture Class(string name, string ramp) { string slug = PixelIcons.Slug(name); return Of(PixelIconData.Ships.TryGetValue(slug, out var s) ? s : PixelIconData.Craft.GetValueOrDefault(slug), ramp); }

    static readonly ImageTexture[] _dots = new ImageTexture[65];
    /// <summary>A frame of 52 points that fills with dots, share 0 to 1: the order is at work.</summary>
    public static ImageTexture Dots(float share)
    {
        int n = Math.Clamp((int)MathF.Round(share * 64), 0, 64); if (_dots[n] != null) return _dots[n]; const int Size = 26; var im = Image.CreateEmpty(Size * 2, Size * 2, false, Image.Format.Rgba8); var ink = new Color(Ui.You, 0.42f);
        for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) if (Sieve(x, y) < n) { im.SetPixel(x * 2, y * 2, ink); im.SetPixel(x * 2 + 1, y * 2, ink); im.SetPixel(x * 2, y * 2 + 1, ink); im.SetPixel(x * 2 + 1, y * 2 + 1, ink); } return _dots[n] = ImageTexture.CreateFromImage(im);
    }
    /// <summary>The 8 by 8 pattern of the map (MapDither.gdshaderinc), 0 to 63.</summary>
    public static int Sieve(int x, int y) { int xy = x ^ y; return (xy & 1) << 5 | (y & 1) << 4 | (xy & 2) << 2 | (y & 2) << 1 | (xy & 4) >> 1 | (y & 4) >> 2; }

    // ---------------------------------------------------------------- a ship from above

    /// <summary>A ship from above, bow to the right, drawn from its model: points of the picture in a metre, and the picture itself.</summary>
    public sealed class Plan { public Image Raw; public float Scale; ImageTexture _of; public ImageTexture Of => _of ??= ImageTexture.CreateFromImage(Raw); }
    static readonly ConcurrentDictionary<(string, int), Plan> _plans = new();
    /// <summary>No longer than long points and no wider than wide. Its plates are shaded in four tones with the dots of the map, its edge is one bright line. It is worked out beside the window (see <see cref="SpaceCommand"/>), and once for each class.</summary>
    public static Plan From(SpaceShips.Kind k, int longest, int widest) => _plans.GetOrAdd((k.Name, longest), _ =>
    {
        float scale = Math.Min(longest / k.Size.Z, widest / k.Size.X); int w = Math.Max(4, (int)MathF.Ceiling(k.Size.Z * scale)) + 3, h = Math.Max(4, (int)MathF.Ceiling(k.Size.X * scale)) + 3; const int Fine = 2; int fw = w * Fine, fh = h * Fine; var top = new float[fw * fh]; var light = new float[fw * fh]; Array.Fill(top, float.NegativeInfinity);
        var sun = new Vector3(-0.45f, 0.75f, -0.35f).Normalized(); float s = scale * Fine; for (int t = 0; t + 2 < k.Skin.Length; t += 3)
        {
            Vector3 a = k.Skin[t], b = k.Skin[t + 1], c = k.Skin[t + 2]; var n = (b - a).Cross(c - a); if (n.LengthSquared() < 1e-9f) continue; n = n.Normalized(); if (n.Y < 0) n = -n; float shade = Math.Clamp(n.Dot(sun), 0, 1);
            Vector2 A = On(a), B = On(b), C = On(c); float area = (B - A).Cross(C - A); if (Math.Abs(area) < 1e-6f) continue; int x0 = Math.Max(0, (int)Math.Min(A.X, Math.Min(B.X, C.X))), x1 = Math.Min(fw - 1, (int)Math.Max(A.X, Math.Max(B.X, C.X)) + 1), y0 = Math.Max(0, (int)Math.Min(A.Y, Math.Min(B.Y, C.Y))), y1 = Math.Min(fh - 1, (int)Math.Max(A.Y, Math.Max(B.Y, C.Y)) + 1);
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { var p = new Vector2(x + 0.5f, y + 0.5f); float u = (B - p).Cross(C - p) / area, v = (C - p).Cross(A - p) / area, q = 1 - u - v; if (u < -0.001f || v < -0.001f || q < -0.001f) continue; float high = u * a.Y + v * b.Y + q * c.Y; int i = y * fw + x; if (high > top[i]) (top[i], light[i]) = (high, shade); }
        }
        // four tones: how the plate lies to the light, and a step down where something higher stands beside it
        Color[] ink = [new("0b101b"), new("131b30"), new("1c2849"), new("2b3b68")]; var edge = new Color("6f86c0"); var im = Image.CreateEmpty(w, h, false, Image.Format.Rgba8); float tall = Math.Max(1, k.Size.Y); bool There(int x, int y) { if (x < 0 || y < 0 || x >= w || y >= h) return false; int many = 0; for (int j = 0; j < Fine; j++) for (int i = 0; i < Fine; i++) if (top[(y * Fine + j) * fw + x * Fine + i] > float.NegativeInfinity) many++; return many * 2 >= Fine * Fine; }
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            if (!There(x, y)) continue; if (!There(x - 1, y) || !There(x + 1, y) || !There(x, y - 1) || !There(x, y + 1)) { im.SetPixel(x, y, edge); continue; }
            float high = High(x, y), lit = 0; for (int j = 0; j < Fine; j++) for (int i = 0; i < Fine; i++) lit += light[(y * Fine + j) * fw + x * Fine + i] / (Fine * Fine); float over = Math.Max(High(x - 1, y), High(x, y - 1)) - high; float tone = 0.15f + lit * 0.85f + Math.Clamp(-over / tall * 3, 0, 0.5f) - Math.Clamp(over / tall * 4, 0, 0.8f); int step = Math.Clamp((int)(tone * 3 + (Sieve(x, y) + 0.5f) / 64), 0, 3); im.SetPixel(x, y, ink[step]);
        }
        return new Plan { Raw = im, Scale = scale };
        Vector2 On(Vector3 p) => new((-p.Z) * s + fw / 2f, p.X * s + fh / 2f); float High(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? 0 : Math.Max(-tall, top[(y * Fine) * fw + x * Fine]);
    });
}
