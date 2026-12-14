using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer;

// A headquarters is drawn as its side's seal, not a sphere in a blue and white double ring (Paul 2026-12-14: "Replace Charter's sphere icon
// on the map by the icon-tile-seal-hand-you icon ... remove the two blue and white circles ... 2px void margin still stands"). The seal is the
// tile icon (PixelIconData.Tile seal-hand / seal-collective) in the owner's map colour, at its size in Paul's Paper frames (16 x 16 at 2x).
// Switch SealHeadquarters; off draws the old sphere and rings.
public partial class GalaxyView
{
    public static bool SealHeadquarters = true;
    /// <summary>Layout px per seal pixel: Paul's icon-tile-seal-hand-you is the 16 x 16 grid at 2x (32 px) in Paper.</summary>
    const int SealScale = 2;

    /// <summary>Is this system drawn as a seal: a headquarters whose holder you know.</summary>
    internal bool DrawsSeal(int i) => SealHeadquarters && IsHq?.Invoke(i) == true && !DrawsDestroyed(i) && IsUnknown?.Invoke(i) != true && OwnerOf?.Invoke(i) != null;

    static string[] SealOf(Praedra.Core.Clock.Side side) => PixelIconData.Tile[side == Praedra.Core.Clock.Side.Hand ? "seal-hand" : "seal-collective"];

    /// <summary>A seal's lit pixels, measured once per grid: the middle of their box, the farthest lit corner from it, and one rectangle per
    /// run of lit pixels in a row (all in grid pixels).</summary>
    sealed class SealShape
    {
        public Vector2 Mid; public float Reach, Left; public Rect2[] Runs;
    }
    static readonly Dictionary<string[], SealShape> _sealShapes = new(ReferenceEqualityComparer.Instance);

    static SealShape ShapeOf(string[] grid)
    {
        if (_sealShapes.TryGetValue(grid, out var s)) return s;
        var runs = new List<Rect2>();
        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
        for (int y = 0; y < grid.Length; y++)
            for (int x = 0; x < grid[y].Length; x++)
            {
                if (!Lit(grid, x, y)) continue;
                x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x + 1); y1 = Math.Max(y1, y + 1);
                if (x == 0 || !Lit(grid, x - 1, y))
                {
                    int e = x; while (e < grid[y].Length && Lit(grid, e, y)) e++;
                    runs.Add(new Rect2(x, y, e - x, 1));
                }
            }
        var mid = new Vector2(x0 + x1, y0 + y1) / 2f;
        float reach = 0;
        foreach (var r in runs)
            foreach (var c in new[] { r.Position, r.End, new Vector2(r.Position.X, r.End.Y), new Vector2(r.End.X, r.Position.Y) })
                reach = Math.Max(reach, c.DistanceTo(mid));
        s = new SealShape { Mid = mid, Reach = reach, Left = x0, Runs = runs.ToArray() };
        _sealShapes[grid] = s;
        return s;
    }

    static bool Lit(string[] grid, int x, int y) { int t = grid[y][x] - '0'; return t >= 1 && t <= 4; }

    /// <summary>The seal of the side whose headquarters this is (Ponytail on #624: a captured Charter still shows the Hand's seal, in its
    /// captor's colour); the holder's when nothing says whose. Only called where DrawsSeal holds, so OwnerOf has a value.</summary>
    string[] SealAt(int i) => SealOf(HqSide?.Invoke(i) ?? OwnerOf(i).Value);

    SealShape SealShapeAt(int i) => ShapeOf(SealAt(i));

    /// <summary>The seal's top left corner, on whole layout pixels so its pixels stay square, with its lit middle on the system's spot.</summary>
    Vector2 SealTopLeft(int i) => (SystemScreen(i) - SealShapeAt(i).Mid * SealScale).Round();

    /// <summary>The middle of the seal as drawn (SphereCentre for a headquarters).</summary>
    Vector2 SealCentre(int i) => SealTopLeft(i) + SealShapeAt(i).Mid * SealScale;

    /// <summary>The seal's farthest lit corner from its middle (SphereRadius + 1 for a headquarters: halos, fire and rings start past it).</summary>
    float SealReach(int i) => SealShapeAt(i).Reach * SealScale;

    /// <summary>How far left of the system's spot its marks reach (sphere or seal, and any ring or fire round it): parked fleets stand past it.</summary>
    public float ReachLeft(int i)
    {
        float round = SystemRadius + RingOut(i);
        if (!DrawsSeal(i) || IsUprising?.Invoke(i) == true || IsBlockaded?.Invoke(i) == true) return round;
        return SystemScreen(i).X - (SealTopLeft(i).X + SealShapeAt(i).Left * SealScale);   // the seal's own left side, not the circle round it
    }

    /// <summary>How far along direction <paramref name="u"/> a lane leaving system <paramref name="i"/> starts: SphereClear for a sphere; past
    /// the last seal pixel on its way, plus SphereMargin and half a lane, for a seal, so the 2 px void hugs the seal's own outline.</summary>
    internal float ClearToward(int i, Vector2 u)
    {
        if (!DrawsSeal(i)) return SphereClear(i);
        var c = SealCentre(i); var tl = SealTopLeft(i);
        const float far = 200f;
        float t = 0;
        foreach (var r in SealShapeAt(i).Runs)
        {
            var box = new Rect2(tl + r.Position * SealScale, r.Size * SealScale).Grow(SphereMargin + 1f);
            if (Through(c, u * far, box, out _, out var t1)) t = Math.Max(t, t1 * far);
        }
        return t;
    }

    /// <summary>Draw the seal in its holder's map colour, four tones as the windows draw it; lanes keep SphereMargin off every pixel.</summary>
    void DrawSeal(int i, Color c)
    {
        var grid = SealAt(i);
        var tl = SealTopLeft(i);
        PixelIcons.Draw(this, grid, tl, SealScale, PixelIcons.RampOf(c), c);
        foreach (var r in SealShapeAt(i).Runs) CutRect(new Rect2(tl + r.Position * SealScale, r.Size * SealScale));
    }
}
