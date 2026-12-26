using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The gas's memory (checks L16 and L20): a picture of the field from above, drawn anew every frame. Its left half holds the light that falls on the gas,
/// its right half the holes and wakes in it. The gas, the rocks and the specks look their light up in it, so a hundred muzzle flashes cost no more than one.</summary>
public partial class SpaceField : SubViewport
{
    public const int Px = 1024;                 // pixels across one half
    /// <summary>Metres across the picture.</summary>
    public readonly float Span;
    const int Most = 512;

    readonly ArrayMesh _bands = new(); readonly List<Vector3> _bv = new(); readonly List<Vector2> _bu = new(); readonly List<Color> _bc = new(); readonly List<int> _bi = new();
    readonly MultiMesh _mm; readonly float[] _buf = new float[Most * 12]; int _n;

    /// <summary>furrow: the bands are the roads that hulls leave in dust and pebbles, not wakes in the gas (<see cref="SpaceMap.Furrow"/>).</summary>
    public SpaceField(float span, bool furrow = false)
    {
        Span = span;
        Size = new Vector2I(Px * 2, Px); UseHdr2D = true; Disable3D = true; TransparentBg = false; RenderTargetClearMode = ClearMode.Always; RenderTargetUpdateMode = UpdateMode.Always;
        var back = new ColorRect { Color = Colors.Black, Size = new Vector2(Px * 2, Px) }; AddChild(back);
        _mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D, UseCustomData = true, Mesh = new QuadMesh { Size = new Vector2(2, 2) }, InstanceCount = Most, VisibleInstanceCount = 0 };
        AddChild(new MultiMeshInstance2D { Multimesh = _mm, Material = new ShaderMaterial { Shader = SpaceLook.Shader("space_field") } });
        AddChild(new MeshInstance2D { Mesh = _bands, Material = new ShaderMaterial { Shader = furrow ? SpaceLook.Shader("space_wake", "FURROW") : SpaceLook.Shader("space_wake") } });
    }

    readonly Godot.Collections.Array _lists = HeldLists.New(); // filled anew in every picture
    public void Begin() { _n = 0; _bv.Clear(); _bu.Clear(); _bc.Clear(); _bi.Clear(); }

    void Put(Vector2 mid, Vector2 x, Vector2 y, float a, float b, float c, float d)
    {
        if (_n >= Most) return; int k = _n++ * 12;
        _buf[k] = x.X; _buf[k + 1] = y.X; _buf[k + 2] = 0; _buf[k + 3] = mid.X; _buf[k + 4] = x.Y; _buf[k + 5] = y.Y; _buf[k + 6] = 0; _buf[k + 7] = mid.Y;
        _buf[k + 8] = a; _buf[k + 9] = b; _buf[k + 10] = c; _buf[k + 11] = d;
    }

    Vector2 At(Vector3 p, bool dents) => new((p.X / Span + 0.5f + (dents ? 1 : 0)) * Px, (p.Z / Span + 0.5f) * Px);

    /// <summary>0 in the order view: fire that stands still lights nothing.</summary>
    public float Dim = 1;
    /// <summary>The height of the gas (metres).</summary>
    public float Low = -150;
    /// <summary>Light on the gas from a point: colour times strength, and how wide it reaches (metres).</summary>
    public void Light(Vector3 p, Vector3 colour, float reach)
    {
        colour *= Dim; if (Dim < 0.01f) return;
        float up = (p.Y - Low) / reach, half = reach * 1.789f / Span * Px;
        Put(At(p, false), new Vector2(half, 0), new Vector2(0, half), colour.X, colour.Y, colour.Z, Math.Min(0.99f, up * up));
    }

    /// <summary>A hole torn into the gas: how wide (metres), how open (0 to 1), how strong its rim.</summary>
    public void Hole(Vector3 p, float wide, float open, float rim)
    {
        float half = wide * 1.6f / Span * Px;
        Put(At(p, true), new Vector2(half, 0), new Vector2(0, half), open, rim, 0, 1.5f);
    }

    /// <summary>The wake behind a ship under way: from its stern backwards.</summary>
    public void Wake(Vector3 stern, Vector3 forward, float width, float strength)
    {
        var back = -new Vector2(forward.X, forward.Z).Normalized(); float len = width * 22 / Span * Px, half = width * 9 / Span * Px; var from = At(stern, true);
        Put(from + back * len / 2, back * len / 2, new Vector2(-back.Y, back.X) * half, strength, 0, 0, 3.5f);
    }

    /// <summary>A wake along the way a ship came, newest place first: where, which way it moved there, how old that is (in widths of the wake), how strong. half: metres to each side. push: for a furrow, half the width of the hull (tenths of a unit). open: how open its furrow through a thick cloud still is at each place.</summary>
    const int Across = 12; // in so many strips, or a tight bend would show ribs
    public void Band(ReadOnlySpan<(Vector3 at, Vector3 way, float x, float strong)> band, float half, int push = 0, ReadOnlySpan<float> open = default)
    {
        int from = _bv.Count;
        for (int i = 0; i < band.Length; i++)
        {
            var (at, way, x, strong) = band[i]; var mid = At(at, true); var side = new Vector2(-way.Z, way.X) * (half / Span * Px); var c = new Color(strong, open.IsEmpty ? 0 : open[i], 0);
            for (int s = 0; s <= Across; s++) { float y = s * 2f / Across - 1; var p = mid + side * y; _bv.Add(new Vector3(p.X, p.Y, 0)); _bu.Add(new Vector2(x + 2 * push, y)); _bc.Add(c); }
            if (i > 0) for (int s = 0; s < Across; s++) { int k = from + i * (Across + 1) + s, o = k - Across - 1; _bi.AddRange([o, o + 1, k + 1, o, k + 1, k]); }
        }
    }

    public void End()
    {
        _mm.Buffer = _buf; _mm.VisibleInstanceCount = _n; _bands.ClearSurfaces(); if (_bi.Count == 0) return;
        var arrays = _lists;
        arrays[(int)Mesh.ArrayType.Vertex] = _bv.ToArray(); arrays[(int)Mesh.ArrayType.TexUV] = _bu.ToArray(); arrays[(int)Mesh.ArrayType.Color] = _bc.ToArray(); arrays[(int)Mesh.ArrayType.Index] = _bi.ToArray(); _bands.Fill(Mesh.PrimitiveType.Triangles, arrays);
    }
}
