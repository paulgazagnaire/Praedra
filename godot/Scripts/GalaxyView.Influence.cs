using System;
using System.Collections.Generic;
using Godot;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>One world that projects a zone: its system index, its side and its reach in map units (its group's bonus included).
/// rule: m6-influence-zones §Z1 to §Z3.</summary>
public readonly record struct ZoneSource(int System, Side Side, int Radius);

// Influence zones on the map (Paul 2026-12-04: zones that grow out of held systems replace sectors; look B "Pixel", his card the same day).
// Display of the core's zones (rule: m6-influence-zones §Z8): each projecting world is a circle of its radius around its own map position;
// circles of one side merge; where both sides reach, the higher pressure (radius minus distance) wins. As your side knows the map: the owner
// passes the sources it knows, never the enemy's live state. The look is drawn in the galaxy's own dots (InfluenceZones.gdshader).
public partial class GalaxyView
{
    /// <summary>Zones replace sectors (switch InfluenceZones). Set before <see cref="Init"/>: worlds are then drawn at their own map_x / map_y
    /// (no sector pull), so a circle on screen means what the rule means, and the sector tiles, names, hover and clicks are gone.</summary>
    public bool ZonesOn;

    /// <summary>The worlds that project, as your side knows them. Set by the owner.</summary>
    public Func<IReadOnlyList<ZoneSource>> ZoneSources;

    ZoneGroup _zones;
    /// <summary>Playtest: how many projecting worlds the drawn field was built from (-1: no zones drawn).</summary>
    internal int ZoneSourcesDrawn => _zones?.SourcesDrawn ?? -1;
    /// <summary>Playtest: one frame of the zones' upkeep (the playtest runs without frames).</summary>
    internal void RefreshZones() => _zones?._Process(0);

    // the field: per cell of CellUnits map units, each side's pressure, in a two-channel half-float texture
    const float CellUnits = 2f;
    // Paul's "organically merge": circles of one side join through a smooth maximum (log-sum-exp) instead of meeting at a sharp notch. It
    // draws at most ln(2)/Merge = 2.3 map units past the circles, in the gaps between two of them; which side a world is in stays the rule's.
    const double Merge = 0.3;
    const float FieldLow = -32f;   // pressure floor far from every zone, map units
    const float FieldPad = 100f;   // map units around the worlds (the largest reach is MaxRadius 80)
    /// <summary>One art pixel of the zones, in dots of the galaxy's dither (1: the very dots of the galaxy picture under them).</summary>
    const int ZoneDots = 1;

    void InitZones()
    {
        _zones?.QueueFree();
        _zones = null;
        if (!ZonesOn) return;
        _zones = new ZoneGroup(this);
        AddChild(_zones);
        MoveChild(_zones, _backdrop != null ? _backdrop.GetIndex() + 1 : 0);
    }

    /// <summary>
    /// The zones over the galaxy picture and under the map's lanes and worlds. A child draws the field (each side's pressure per cell) through
    /// a mask shader into this group: red = your zone, green = the enemy's, blue = depth inside it; the group's shader lays that on the map in
    /// the side's colour, in the galaxy's dots. The field is worked out again only when the sources change; panning and zooming only move it.
    /// </summary>
    sealed partial class ZoneGroup : CanvasGroup
    {
        readonly GalaxyView _v;
        readonly ShaderMaterial _mat;
        readonly FieldSprite _field;
        public int SourcesDrawn => _field.SourcesDrawn;

        public ZoneGroup(GalaxyView v)
        {
            _v = v;
            ShowBehindParent = true;
            FitMargin = 0; ClearMargin = 0;
            _mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/InfluenceZones.gdshader") };
            Material = _mat;
            _field = new FieldSprite(v);
            AddChild(_field);
        }

        public override void _Process(double delta)
        {
            var player = _v.Player ?? Side.Hand;
            _mat.SetShaderParameter("you_col", _v.SideColor(player));
            _mat.SetShaderParameter("enemy_col", _v.SideColor(player == Side.Hand ? Side.Collective : Side.Hand));
            // one art pixel = one dot of the galaxy's dither, on the backdrop's grid, so the zones are drawn in the same pixels as the galaxy
            // under them (screen pixels per layout pixel as the backdrop counts them: the window's real pixels, Retina included)
            float screenPx = _v.GetWindow().Size.X / Mathf.Max(1f, _v.GetViewportRect().Size.X) * _v.GetGlobalTransformWithCanvas().Scale.X;
            float dot = (_v._backdrop?.DotPx ?? Mathf.Max(1f, Mathf.Round(screenPx))) * ZoneDots;
            _mat.SetShaderParameter("dot_px", dot);
            var o = (_v._backdrop ?? (CanvasItem)_v).GetGlobalTransformWithCanvas().Origin * screenPx;
            _mat.SetShaderParameter("grid_origin", new Vector2(Mathf.PosMod(o.X, dot), Mathf.PosMod(o.Y, dot)));
            _field.Refresh(_v.PxPerUnit * screenPx / dot);
        }

        sealed partial class FieldSprite : Node2D
        {
            readonly GalaxyView _v;
            readonly ShaderMaterial _mask;
            ImageTexture _tex;
            Rect2 _rect;   // map units
            IReadOnlyList<ZoneSource> _src;
            public int SourcesDrawn => _src?.Count ?? 0;

            public FieldSprite(GalaxyView v)
            {
                _v = v;
                _mask = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/InfluenceMask.gdshader") };
                Material = _mask;
                TextureFilter = TextureFilterEnum.Linear;
            }

            /// <param name="unitsToDots">map units to the look's dots at the current zoom</param>
            public void Refresh(float unitsToDots)
            {
                var v = _v;
                if (v.Galaxy == null || v.ZoneSources == null) return;
                var src = v.ZoneSources();
                // the owner hands the same list until the sources change (once a day at most)
                if (!ReferenceEquals(src, _src)) { _src = src; Build(src, v.Player ?? Side.Hand); QueueRedraw(); }
                _mask.SetShaderParameter("units_to_dots", unitsToDots);
                float ppu = v.PxPerUnit;
                Position = v.Size / 2f - v.ViewCenter * ppu;
                Scale = new Vector2(ppu, ppu);
            }

            static float Smooth(double sum) => sum <= 0 ? FieldLow : Math.Max(FieldLow, (float)(Math.Log(sum) / Merge));

            void Build(IReadOnlyList<ZoneSource> src, Side player)
            {
                var v = _v;
                var min = v._min - new Vector2(FieldPad, FieldPad);
                var max = v._max + new Vector2(FieldPad, FieldPad);
                int w = Mathf.CeilToInt((max.X - min.X) / CellUnits), h = Mathf.CeilToInt((max.Y - min.Y) / CellUnits);
                _rect = new Rect2(min, new Vector2(w * CellUnits, h * CellUnits));
                // per side: the sum of exp(Merge * pressure), whose log is the smooth maximum
                var sumY = new double[w * h]; var sumE = new double[w * h];
                foreach (var s in src)
                {
                    var sum = s.Side == player ? sumY : sumE;
                    var p = v._pos[s.System];
                    float reach = s.Radius + 12 * CellUnits;   // exact values well past the edge, so the merged and filtered edge falls in the right place
                    int x0 = Math.Max(0, (int)((p.X - reach - min.X) / CellUnits)), x1 = Math.Min(w - 1, (int)((p.X + reach - min.X) / CellUnits));
                    int y0 = Math.Max(0, (int)((p.Y - reach - min.Y) / CellUnits)), y1 = Math.Min(h - 1, (int)((p.Y + reach - min.Y) / CellUnits));
                    for (int y = y0; y <= y1; y++)
                    {
                        float cy = min.Y + (y + 0.5f) * CellUnits - p.Y;
                        for (int x = x0; x <= x1; x++)
                        {
                            float cx = min.X + (x + 0.5f) * CellUnits - p.X;
                            sum[y * w + x] += Math.Exp(Merge * (s.Radius - Mathf.Sqrt(cx * cx + cy * cy)));
                        }
                    }
                }
                // half floats (16 bit): an 8-bit field left small zones ragged where two sides' pressures run close
                var bytes = new byte[w * h * 4];
                for (int k = 0; k < w * h; k++)
                {
                    BitConverter.TryWriteBytes(bytes.AsSpan(4 * k, 2), (Half)Smooth(sumY[k]));
                    BitConverter.TryWriteBytes(bytes.AsSpan(4 * k + 2, 2), (Half)Smooth(sumE[k]));
                }
                var img = Image.CreateFromData(w, h, false, Image.Format.Rgh, bytes);
                if (_tex == null || _tex.GetWidth() != w || _tex.GetHeight() != h) _tex = ImageTexture.CreateFromImage(img);
                else _tex.Update(img);
                _mask.SetShaderParameter("field", _tex);
            }

            public override void _Draw()
            {
                if (_tex != null) DrawTextureRect(_tex, _rect, false);
            }
        }
    }
}
