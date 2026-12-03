using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>How the map colours sectors by the side that holds them (Paul 2026-12-03: "sectors outlines and background change color to
/// reflect the faction controlling them", neighbouring sectors of one side "visually linked"). Three looks to pick from; Off is the map before.</summary>
public enum SectorColouring
{
    /// <summary>Every sector a quiet grey tile, as before 2026-12-03.</summary>
    Off,
    /// <summary>A: held sectors of one side join into one flat-tinted block with one outer edge; the sector lines inside stay faint.</summary>
    Blocs,
    /// <summary>B: the same joined blocks, no flat fill: a band of colour glows inward from the block's edge.</summary>
    Glow,
    /// <summary>C: the colour grows from each held world, so a mixed sector splits where each side really sits; sector tiles stay grey.</summary>
    Reach,
}

// Sector colours by holder. Display only: no game rule reads this (the rule sheets have no "sector control"). What "holds a sector" means
// here, as your side knows the map: the side holding more of its worlds than the other side holds it; the same number on both sides
// (not zero) = contested; nobody holds any = neutral. Unexplored and destroyed worlds count as held by nobody.
public partial class GalaxyView
{
    /// <summary>The look in use. DEFAULT Blocs until Paul picks (2026-12-03); `--sectorlook off|blocs|glow|reach` for screenshots.</summary>
    public static SectorColouring Colouring = SectorColouring.Blocs;
    public enum SectorHold { Neutral, Held, Contested }

    Vector2[] _rawPos;   // the galaxy's own positions, before each sector was drawn tighter (SectorPull)
    TerritoryLayer _territory;

    /// <summary>Who holds a sector, as your side knows it.</summary>
    public (SectorHold Hold, Side? Side) HoldOf(int sector)
    {
        int you = 0, them = 0;
        foreach (int m in _sectors[sector].members)
        {
            if (DrawsDestroyed(m) || IsUnknown?.Invoke(m) == true) continue;
            var o = OwnerOf?.Invoke(m);
            if (o == null) continue;
            if (o == (Player ?? Side.Hand)) you++; else them++;
        }
        var player = Player ?? Side.Hand;
        var enemy = player == Side.Hand ? Side.Collective : Side.Hand;
        if (you == 0 && them == 0) return (SectorHold.Neutral, null);
        if (you == them) return (SectorHold.Contested, null);
        return (SectorHold.Held, you > them ? player : enemy);
    }

    /// <summary>Counts of sectors by hold, for the screenshot log.</summary>
    public string HoldSummary()
    {
        var c = new Dictionary<string, int>();
        for (int k = 0; k < _sectors.Count; k++)
        {
            var (h, s) = HoldOf(k);
            string key = h + (s == null ? "" : s == Player ? " you" : " enemy");
            c[key] = c.GetValueOrDefault(key) + 1;
        }
        return string.Join(", ", c.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key}: {x.Value}"));
    }

    /// <summary>The quiet tile of a sector that is not hovered or open, in the colouring's look. False: draw the old grey tile.</summary>
    bool DrawSectorTile(int k, Vector2[] shape)
    {
        if (Colouring is SectorColouring.Off or SectorColouring.Reach) return false;
        var (hold, side) = HoldOf(k);
        switch (hold)
        {
            case SectorHold.Held:
                // inside a block: Blocs keeps the sector's own line, faint, in the side's colour; Glow shows only the block's edge
                if (Colouring == SectorColouring.Blocs) DrawPolyline(Closed(shape), new Color(SideColor(side.Value), 0.22f), SectorEdgeWidth);
                return true;
            case SectorHold.Contested:
                // contested: the outline in dashes of both colours
                DrawColoredPolygon(shape, new Color(SectorColor, 0.025f));
                DashedTwoColour(Closed(shape), SideColor(Player ?? Side.Hand), SideColor((Player ?? Side.Hand) == Side.Hand ? Side.Collective : Side.Hand));
                return true;
            default:
                return false;
        }
    }

    /// <summary>A closed outline in alternating dashes of two colours, 6 px each.</summary>
    void DashedTwoColour(Vector2[] closed, Color a, Color b)
    {
        const float Dash = 6f;
        float carry = 0f; bool useA = true;
        for (int i = 0; i + 1 < closed.Length; i++)
        {
            var p = closed[i]; var q = closed[i + 1];
            float len = p.DistanceTo(q), t = 0f;
            var dir = len > 0 ? (q - p) / len : Vector2.Zero;
            while (t < len)
            {
                float step = Mathf.Min(Dash - carry, len - t);
                DrawLine(p + dir * t, p + dir * (t + step), new Color(useA ? a : b, 0.8f), SectorEdgeWidth);
                t += step; carry += step;
                if (carry >= Dash - 0.001f) { carry = 0f; useA = !useA; }
            }
        }
    }

    void InitTerritory()
    {
        _territory?.QueueFree();
        _territory = new TerritoryLayer(this);
        AddChild(_territory);
        MoveChild(_territory, _backdrop != null ? _backdrop.GetIndex() + 1 : 0);
    }

    /// <summary>
    /// The coloured territory under the map. The space round the worlds is cut into cells once (a 1024 x 1024 grid over the map); each cell
    /// belongs to the nearest world within <see cref="TerritoryReach"/> map units, as in a sky map where each star claims the space nearest
    /// to it. A cell takes the colour of that world's sector's holder (Blocs, Glow) or of that world's own holder (Reach). Two sectors of
    /// one side side by side share their cells' border, so they read as one territory; sectors of two sides meet on one line between them.
    /// The colours are rebuilt only when what your side knows of the holders changes.
    /// </summary>
    sealed partial class TerritoryLayer : Control
    {
        const int Grid = 1024;
        const float TerritoryReach = 40f, WorldReach = 30f;  // map units
        const int GlowCells = 14;                          // the Glow band's width inward from the edge, in cells (about map units)
        readonly GalaxyView _v;
        readonly short[] _nearSector = new short[Grid * Grid], _nearWorld = new short[Grid * Grid];
        Rect2 _world;
        ImageTexture _sharp, _soft;
        byte[] _sig;
        SectorColouring _builtFor = (SectorColouring)(-1);
        readonly ShaderMaterial _mat;

        public TerritoryLayer(GalaxyView v)
        {
            _v = v;
            MouseFilter = MouseFilterEnum.Ignore;
            ShowBehindParent = true;
            SetAnchorsPreset(LayoutPreset.FullRect);
            TextureFilter = TextureFilterEnum.Linear;
            _mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/SectorTerritory.gdshader") };
            Material = _mat;
            Cells(v._pos, TerritoryReach, _nearSector, sectors: true);
            Cells(v._pos, WorldReach, _nearWorld, sectors: false);
        }

        /// <summary>For each cell, the nearest system within reach (or its sector), -1 for none. Positions as drawn (after SectorPull).</summary>
        void Cells(Vector2[] pos, float reach, short[] into, bool sectors)
        {
            var min = pos.Aggregate(new Vector2(float.MaxValue, float.MaxValue), (a, p) => new Vector2(Mathf.Min(a.X, p.X), Mathf.Min(a.Y, p.Y)));
            var max = pos.Aggregate(new Vector2(float.MinValue, float.MinValue), (a, p) => new Vector2(Mathf.Max(a.X, p.X), Mathf.Max(a.Y, p.Y)));
            min -= new Vector2(TerritoryReach + 4, TerritoryReach + 4); max += new Vector2(TerritoryReach + 4, TerritoryReach + 4);
            float side = Mathf.Max(max.X - min.X, max.Y - min.Y);
            _world = new Rect2(min, new Vector2(side, side));
            float cell = side / Grid;
            var best = new float[Grid * Grid];
            Array.Fill(best, float.MaxValue);
            Array.Fill(into, (short)-1);
            int r = Mathf.CeilToInt(reach / cell);
            for (int i = 0; i < pos.Length; i++)   // index order: equal distances keep the lower index, so the cells never depend on luck
            {
                if (sectors && _v._sectorOf[i] < 0) continue;
                int cx = (int)((pos[i].X - min.X) / cell), cy = (int)((pos[i].Y - min.Y) / cell);
                for (int y = Math.Max(0, cy - r); y <= Math.Min(Grid - 1, cy + r); y++)
                    for (int x = Math.Max(0, cx - r); x <= Math.Min(Grid - 1, cx + r); x++)
                    {
                        var c = new Vector2(min.X + (x + 0.5f) * cell, min.Y + (y + 0.5f) * cell);
                        float d = c.DistanceSquaredTo(pos[i]);
                        if (d > reach * reach || d >= best[y * Grid + x]) continue;
                        best[y * Grid + x] = d;
                        into[y * Grid + x] = (short)(sectors ? _v._sectorOf[i] : i);
                    }
            }
        }

        public override void _Process(double delta)
        {
            var look = GalaxyView.Colouring;
            Visible = look != SectorColouring.Off;
            if (!Visible) return;
            // what your side knows of every world: rebuild the colours only when it changes
            var sig = new byte[_v._pos.Length + 1];
            for (int i = 0; i < _v._pos.Length; i++)
            {
                var o = _v.DrawsDestroyed(i) || _v.IsUnknown?.Invoke(i) == true ? null : _v.OwnerOf?.Invoke(i);
                sig[i] = (byte)(o == null ? 0 : o == (_v.Player ?? Side.Hand) ? 1 : 2);
            }
            sig[^1] = (byte)look;
            if (_sig == null || !sig.AsSpan().SequenceEqual(_sig)) { _sig = sig; Rebuild(look); }
            var m = _mat;
            var player = _v.Player ?? Side.Hand;
            m.SetShaderParameter("you_col", _v.SideColor(player));
            m.SetShaderParameter("enemy_col", _v.SideColor(player == Side.Hand ? Side.Collective : Side.Hand));
            // the 40% veil over the map darkens this layer too (it draws behind the map), so the alphas are set a little higher
            var (fill, edge, glow) = look switch
            {
                SectorColouring.Blocs => (0.38f, 0.9f, 0f),
                SectorColouring.Glow => (0.07f, 1f, 0.6f),
                _ => (0.30f, 0.9f, 0f),
            };
            m.SetShaderParameter("fill_alpha", fill);
            m.SetShaderParameter("edge_alpha", edge);
            m.SetShaderParameter("glow_alpha", glow);
            m.SetShaderParameter("soft_tex", _soft);
            QueueRedraw();
        }

        void Rebuild(SectorColouring look)
        {
            var holds = Enumerable.Range(0, _v._sectors.Count).Select(_v.HoldOf).ToArray();
            var you = new float[Grid * Grid]; var them = new float[Grid * Grid];
            var sharp = new byte[Grid * Grid * 4];
            var player = _v.Player ?? Side.Hand;
            for (int c = 0; c < Grid * Grid; c++)
            {
                byte r = 0, g = 0, b = 0;
                if (look == SectorColouring.Reach)
                {
                    int w = _nearWorld[c];
                    if (w >= 0 && _sig[w] == 1) r = 255; else if (w >= 0 && _sig[w] == 2) g = 255;
                }
                else
                {
                    int k = _nearSector[c];
                    if (k >= 0)
                    {
                        var (h, s) = holds[k];
                        if (h == SectorHold.Held && s == player) r = 255;
                        else if (h == SectorHold.Held) g = 255;
                        else if (h == SectorHold.Contested) b = 255;
                    }
                }
                sharp[c * 4] = r; sharp[c * 4 + 1] = g; sharp[c * 4 + 2] = b; sharp[c * 4 + 3] = 255;
                you[c] = r / 255f; them[c] = g / 255f;
            }
            Blur(you); Blur(them);
            var soft = new byte[Grid * Grid * 4];
            for (int c = 0; c < Grid * Grid; c++)
            {
                soft[c * 4] = (byte)(you[c] * 255); soft[c * 4 + 1] = (byte)(them[c] * 255); soft[c * 4 + 3] = 255;
            }
            _sharp = ImageTexture.CreateFromImage(Image.CreateFromData(Grid, Grid, false, Image.Format.Rgba8, sharp));
            _soft = ImageTexture.CreateFromImage(Image.CreateFromData(Grid, Grid, false, Image.Format.Rgba8, soft));
        }

        /// <summary>A box blur, twice each way: a mask that falls from 1 deep inside to 0.5 at the edge (the Glow band).</summary>
        static void Blur(float[] a)
        {
            var t = new float[a.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < Grid; y++) BoxLine(a, t, y * Grid, 1);
                for (int x = 0; x < Grid; x++) BoxLine(t, a, x, Grid);
            }
        }

        static void BoxLine(float[] src, float[] dst, int start, int stride)
        {
            int r = GlowCells / 2;
            float sum = 0; int n = 0;
            for (int i = 0; i <= Math.Min(r, Grid - 1); i++) { sum += src[start + i * stride]; n++; }
            for (int i = 0; i < Grid; i++)
            {
                dst[start + i * stride] = sum / n;
                int add = i + r + 1, drop = i - r;
                if (add < Grid) { sum += src[start + add * stride]; n++; }
                if (drop >= 0) { sum -= src[start + drop * stride]; n--; }
            }
        }

        public override void _Draw()
        {
            if (_sharp == null) return;
            var a = _v.WorldToScreen(_world.Position); var b = _v.WorldToScreen(_world.End);
            DrawTextureRect(_sharp, new Rect2(a, b - a), false);
        }
    }
}
