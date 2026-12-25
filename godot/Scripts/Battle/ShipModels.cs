using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Godot;

namespace PraedraViewer.Battle;

/// <summary>
/// The ship models of the played space battle (screens only; nothing here touches the rules). Every model is a file written by
/// tools/ship-models/convert.js from the Ship Designer's own hull code, never drawn by hand; godot/art/ships/index.json lists them.
/// A class with no model (today only the harvester) gets a labelled grey block of its battle size.
///
/// Axes in the game: bow along -Z (Godot's forward), up +Y, starboard +X; metres; origin at the middle of the model's box.
/// One mesh per class, shared by every ship of that class; one hull material and one lit-parts material shared by all ships.
/// </summary>
public static class ShipModels
{
    public const string Dir = "res://art/ships/";

    /// <summary>One row of index.json.</summary>
    public sealed record Entry(string Class, string Side, string Kind, string Model, bool StandIn, int Triangles, float LengthM, float WidthM,
        float HeightM, float? LoreLengthM, string Flag, string Note, bool TurningRing);

    static List<Entry> _entries;
    static readonly Dictionary<string, Model> _cache = new(StringComparer.Ordinal);
    static ShaderMaterial _hull, _glow;

    /// <summary>A loaded class: its meshes (hull and lit parts share one mesh as two surfaces; the Subpoena's ring is a second mesh).</summary>
    public sealed class Model
    {
        public Entry Entry { get; init; }
        public ArrayMesh Mesh { get; init; }
        /// <summary>Lower-detail versions for far ships (the same mesh with its small parts left out; convert.js LODS), nearest first.</summary>
        public ArrayMesh[] Far { get; init; }
        public ArrayMesh Ring { get; init; }
        public Vector3 RingPivot { get; init; }
        /// <summary>Bounding box size in metres (game axes: X beam, Y height, Z length).</summary>
        public Vector3 Size { get; init; }
        public int Triangles { get; init; }
    }

    public static ShaderMaterial HullMaterial => _hull ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Battle/ship_hull.gdshader") };
    public static ShaderMaterial GlowMaterial => _glow ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Battle/ship_glow.gdshader") };

    /// <summary>Every class of combat-ship-stats.csv with its model or stand-in, in index.json order (the Hand's capitals, the Collective's, then fighters).</summary>
    public static IReadOnlyList<Entry> Entries
    {
        get
        {
            if (_entries != null) return _entries;
            using var f = Godot.FileAccess.Open(Dir + "index.json", Godot.FileAccess.ModeFlags.Read)
                ?? throw new IOException("cannot open " + Dir + "index.json: " + Godot.FileAccess.GetOpenError());
            using var doc = JsonDocument.Parse(f.GetAsText());
            var list = new List<Entry>();
            foreach (var c in doc.RootElement.GetProperty("classes").EnumerateArray())
            {
                string S(string k) => c.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                float F(string k) => c.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : 0f;
                bool stand = c.GetProperty("standIn").GetBoolean();
                list.Add(new Entry(S("class"), S("side"), S("kind"), S("model"), stand, (int)F("triangles"), F("lengthM"), F("widthM"), F("heightM"),
                    c.TryGetProperty("loreLengthM", out var lo) && lo.ValueKind == JsonValueKind.Number ? lo.GetSingle() : null,
                    S("flag"), S("note"), c.TryGetProperty("turningRing", out var tr) && tr.ValueKind == JsonValueKind.True));
            }
            return _entries = list;
        }
    }

    public static Entry Find(string cls)
    {
        foreach (var e in Entries) if (string.Equals(e.Class, cls, StringComparison.Ordinal)) return e;
        return null;
    }

    /// <summary>The model of a class (loaded once). Null for a class with no model file (use <see cref="Spawn"/>, which draws its stand-in).</summary>
    public static Model Get(string cls)
    {
        if (_cache.TryGetValue(cls, out var m)) return m;
        var e = Find(cls);
        if (e == null || e.StandIn || e.Model == null) return _cache[cls] = null;
        return _cache[cls] = Read(e);
    }

    // When a far ship swaps to a lower-detail version: when its length fills fewer than this many pixels of a 1,080 px tall view at the
    // battle camera's 40 degree field of view. Screens only, tuned by eye and by the drawing test.
    static readonly float[] FarPixels = { 240, 80 };
    const float RefHeightPx = 1080, RefFovDeg = 40;

    /// <summary>The camera distance at which a ship of this length is <paramref name="px"/> pixels long (reference view, see FarPixels).</summary>
    public static float DistanceForPixels(float lengthM, float px) => lengthM * RefHeightPx / (px * 2 * Mathf.Tan(Mathf.DegToRad(RefFovDeg / 2)));

    /// <summary>A node for one ship of a class: the model, or for a class with no model a plain grey block of its battle size with its name on it.
    /// With <paramref name="far"/> the ship swaps to its lower-detail versions as the camera moves away (Godot visibility ranges).</summary>
    public static Node3D Spawn(string cls, bool far = true)
    {
        var root = new Node3D { Name = cls.Replace(' ', '_') };
        var m = Get(cls);
        if (m == null) { root.AddChild(StandIn(cls)); return root; }
        var hull = new MeshInstance3D { Name = "Hull", Mesh = m.Mesh };
        root.AddChild(hull);
        if (far && m.Far.Length > 0)
        {
            float prev = 0; var box = m.Mesh.GetAabb(); foreach (var f in m.Far) box = box.Merge(f.GetAabb()); // one box for all: Godot measures the distance to the middle of each model's box, and between two middles the ship was not drawn at all
            for (int i = 0; i <= m.Far.Length; i++)
            {
                float next = i < m.Far.Length ? DistanceForPixels(m.Size.Z, FarPixels[Math.Min(i, FarPixels.Length - 1)]) : 0;
                var mi = i == 0 ? hull : new MeshInstance3D { Name = "Far" + i, Mesh = m.Far[i - 1] };
                mi.CustomAabb = box; mi.VisibilityRangeBegin = prev; mi.VisibilityRangeEnd = next;
                if (i > 0) root.AddChild(mi);
                prev = next;
            }
        }
        if (m.Ring != null) root.AddChild(new MeshInstance3D { Name = "Ring", Mesh = m.Ring, Position = m.RingPivot });
        return root;
    }

    /// <summary>The battle footprint of a class with no model, in metres (beam, height, length). The harvester takes 9 tiles in the battle
    /// (a 3 x 3 block, m7-battle-tactical §4.1; a tile is about 1,000 m), so its block is three tiles across. The lore harvester is
    /// about 40 km across: far bigger than any battlefield, so the battle shows its footprint, not its true size.</summary>
    public static Vector3 StandInSize(string cls) => cls == "harvester" ? new Vector3(3000, 600, 3000) : new Vector3(300, 100, 300);

    static Node3D StandIn(string cls)
    {
        var size = StandInSize(cls);
        var n = new Node3D { Name = "StandIn" };
        var mat = new StandardMaterial3D { AlbedoColor = new Color("6b6f78"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = mat } });
        var edge = new StandardMaterial3D { AlbedoColor = new Color("9a9ea8"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(size.X * 0.2f, size.Y * 1.02f, size.Z * 0.2f), Material = edge }, Position = new Vector3(0, 0, -size.Z * 0.35f) }); // bow mark
        n.AddChild(new Label3D
        {
            Text = cls.ToUpperInvariant() + "\nSTAND-IN: NO MODEL YET", PixelSize = size.X / 900f, Position = new Vector3(0, size.Y * 0.5f + 5, 0),
            RotationDegrees = new Vector3(-90, 0, 0), Modulate = Colors.White, OutlineSize = 0, FontSize = 64,
        });
        return n;
    }

    // ---------------------------------------------------------------- file reading (layout in tools/ship-models/convert.js)

    /// <summary>One part of a ship file: corners in game axes and metres (not yet centred), sRGB colours, triangles, the lower-detail triangle lists.</summary>
    internal sealed record Part(int Kind, Vector3[] V, Color[] C, int[] Idx, int[][] Lods, Vector3 Pivot);

    /// <summary>Reads a ship file from any folder (this one's, or the new space battle's own: Space/SpaceShips.cs).</summary>
    internal static List<Part> ReadParts(string path)
    {
        byte[] gz = Godot.FileAccess.GetFileAsBytes(path);
        if (gz == null || gz.Length == 0) throw new IOException("cannot read " + path + ": " + Godot.FileAccess.GetOpenError());
        using var ms = new MemoryStream();
        using (var z = new GZipStream(new MemoryStream(gz), CompressionMode.Decompress)) z.CopyTo(ms);
        ms.Position = 0;
        var r = new BinaryReader(ms);
        if (new string(r.ReadChars(4)) != "PSHP") throw new InvalidDataException("not a ship file: " + path);
        int version = r.ReadUInt16(); if (version != 2) throw new InvalidDataException(path + ": ship file version " + version + ", this game reads 2");
        int parts = r.ReadUInt16(); float mpu = r.ReadSingle();
        var raw = new List<Part>();
        for (int p = 0; p < parts; p++)
        {
            int kind = r.ReadByte(); r.ReadBytes(3);
            int nv = (int)r.ReadUInt32(), ni = (int)r.ReadUInt32();
            var mn = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var sz = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var pivot = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var v = new Vector3[nv]; var c = new Color[nv]; var idx = new int[ni];
            for (int i = 0; i < nv; i++)
            {
                var q = new Vector3(r.ReadUInt16(), r.ReadUInt16(), r.ReadUInt16()) / 65535f;
                var m = (mn + q * sz) * mpu;                 // model axes, metres: bow +X, up +Y, starboard +Z
                v[i] = new Vector3(m.Z, m.Y, -m.X);          // game axes: bow -Z, up +Y, starboard +X
            }
            for (int i = 0; i < nv; i++) c[i] = Color.Color8(r.ReadByte(), r.ReadByte(), r.ReadByte());
            bool wide = nv > 65535;
            for (int i = 0; i < ni; i++) idx[i] = wide ? (int)r.ReadUInt32() : r.ReadUInt16();
            int nl = r.ReadByte(); var lods = new int[nl][];
            for (int l = 0; l < nl; l++)
            {
                r.ReadSingle(); int n = (int)r.ReadUInt32(); lods[l] = new int[n];
                for (int i = 0; i < n; i++) lods[l][i] = wide ? (int)r.ReadUInt32() : r.ReadUInt16();
            }
            var pv = pivot * mpu;
            raw.Add(new Part(kind, v, c, idx, lods, new Vector3(pv.Z, pv.Y, -pv.X)));
        }
        return raw;
    }

    static Model Read(Entry e)
    {
        var raw = ReadParts(Dir + e.Model);
        var bmin = new Vector3(1e9f, 1e9f, 1e9f); var bmax = -bmin;
        foreach (var p in raw) foreach (var v in p.V) { bmin = bmin.Min(v); bmax = bmax.Max(v); }
        var centre = (bmin + bmax) / 2;
        int farN = raw.Count == 0 ? 0 : raw.Min(x => x.Lods.Length);
        ArrayMesh hull = new(), ring = null; Vector3 ringPivot = Vector3.Zero; int tris = 0;
        var far = new ArrayMesh[farN]; for (int l = 0; l < farN; l++) far[l] = new ArrayMesh();
        foreach (var (kind, v, c, idx, lods, pivot) in raw)
        {
            bool isRing = kind >= 2, isGlow = (kind & 1) == 1;
            var shift = isRing ? pivot : centre;
            for (int i = 0; i < v.Length; i++) v[i] -= shift;
            if (isRing) ringPivot = pivot - centre;
            void Add(ArrayMesh target, int[] ix)
            {
                if (ix.Length == 0) return;
                // Godot draws clockwise faces as the front; both sides are drawn (cull off), so only keep the winding consistent
                var w = (int[])ix.Clone(); for (int i = 0; i < w.Length; i += 3) (w[i + 1], w[i + 2]) = (w[i + 2], w[i + 1]);
                var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex] = v; arrays[(int)Mesh.ArrayType.Color] = c; arrays[(int)Mesh.ArrayType.Index] = w;
                target.Fill(Mesh.PrimitiveType.Triangles, arrays);
                target.SurfaceSetMaterial(target.GetSurfaceCount() - 1, isGlow ? GlowMaterial : HullMaterial);
            }
            Add(isRing ? (ring ??= new ArrayMesh()) : hull, idx);
            if (!isRing) for (int l = 0; l < farN; l++) Add(far[l], lods[l]);
            tris += idx.Length / 3;
        }
        return new Model { Entry = e, Mesh = hull, Far = far, Ring = ring, RingPivot = ringPivot, Size = bmax - bmin, Triangles = tris };
    }
}
