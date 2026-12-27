using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The ships of the new space battle: the Ship Designer's rebuilt models, in files of their own (godot/art/ships-battle/, tools/ship-models `node convert.js --battle`). Paul approved the Mandate,
/// the Writ, the Rake and the Wasp on 2026-12-23 and all others for battles on 2026-12-24; the map and the windows keep today's models. Unlike
/// <see cref="ShipModels"/> the meshes carry normals, so that they can take real light and throw real shadows.
/// </summary>
public static class SpaceShips
{
    public const string Dir = "res://art/ships-battle/";

    public sealed class Kind
    {
        public string Name; public bool Hand;
        /// <summary>Full model first, then the two with small parts left out (convert.js LODS).</summary>
        public ArrayMesh[] Meshes;
        public Vector3 Size;                       // metres: beam, height, length
        public Vector3[] Engines;                  // in game axes from the ship's middle
        /// <summary>By engine: half the width of its flame (units), and how long its flame is beside the ship's longest.</summary>
        public float[] Wide, Reach; public float Glare;
        /// <summary>The nozzles that turn and brake it: where, and how big (metres). Empty: the four corners of the hull.</summary>
        public (Vector3 At, float Size)[] Jets = [];
        /// <summary>A ring that turns about the ship's long axis (the Subpoena), its far models too, and the middle it turns about.</summary>
        public ArrayMesh[] Ring; public Vector3 RingAt;
        /// <summary>The lit hearts of the coils of a ship that lets nobody leave (Subpoena, Snare), in order round their ring; the ring's middle and how wide it is; whether it lies flat.</summary>
        public Vector3[] Wells = []; public Vector4 Coil; public bool Flat;
        public SpaceGuns.Gun[] Turrets;
        /// <summary>Where fighters leave and land, and the way out of there.</summary>
        public (Vector3 At, Vector3 Way)[] Doors = []; public (Vector3 From, Vector3 To)[] Blind = []; public Vector4[] Drives = []; // and where nobody lives (SpaceLamps)
        public ShaderMaterial Hull, Lit;
        public float SunStrength; public Color Mean; public int Triangles;
        /// <summary>The hull's faces, three corners each, in metres from its middle, without its smallest parts: to find where a shell strikes it.</summary>
        public Vector3[] Skin;
        public Vector4[] DarkFrom, DarkTo; public Vector2 Hot; public Vector4 Paint;
        public float Length => Size.Z;
        /// <summary>A fighter is drawn far over life (62-work-order-one-fighter): metres drawn, and how many times life; its shadows, plates and edges are as fine as on a ship of that size. A ship is drawn as long as it is.</summary>
        public bool Fighter => Size.Z < 40; public float Drawn => Fighter ? 90 + 3 * Size.Z : Size.Z; public float Grown => Drawn / Size.Z;
        /// <summary>How wide its wake is on the gas (units).</summary>
        public float Wake => Name switch { "Mandate" => 3.6f, "Wasp" => 2.0f, "Writ" => 1.5f, _ => Math.Clamp(Size.X / SpaceLook.Unit * 0.4f, 1.4f, 7) };
    }

    static readonly Dictionary<string, Kind> _kinds = new(StringComparer.Ordinal);

    // How strongly the sun lights each approved hull (check L11: dark hulls need far more light than white ones), from the target pictures (scene.js).
    static readonly Dictionary<string, float> Sunlight = new(StringComparer.Ordinal) { ["Mandate"] = 20, ["Writ"] = 11.5f, ["Rake"] = 3.3f, ["Wasp"] = 5 };

    public static Kind Get(string cls)
    {
        lock (_kinds) return _kinds.TryGetValue(cls, out var k) ? k : _kinds[cls] = Load(cls);
    }

    static JsonDocument _index;
    static IEnumerable<JsonElement> Listed()
    {
        if (_index == null)
        {
            using var f = Godot.FileAccess.Open(Dir + "index.json", Godot.FileAccess.ModeFlags.Read) ?? throw new IOException("cannot open " + Dir + "index.json: " + Godot.FileAccess.GetOpenError());
            _index = JsonDocument.Parse(f.GetAsText());
        }
        return _index.RootElement.GetProperty("classes").EnumerateArray();
    }
    /// <summary>Every class with a model for these battles: 29 ships, then 8 fighters.</summary>
    public static IEnumerable<string> All { get { lock (_kinds) return Listed().Select(c => c.GetProperty("class").GetString()).ToArray(); } }
    static JsonElement? Approved(string cls)
    {
        foreach (var c in Listed()) if (c.GetProperty("class").GetString() == cls) return c;
        return null;
    }

    static Kind Load(string cls)
    {
        var own = Approved(cls); var old = ShipModels.Find(cls) ?? throw new InvalidDataException("no ship model for " + cls);
        var all = ShipModels.ReadParts(own is JsonElement e ? Dir + e.GetProperty("model").GetString() : ShipModels.Dir + old.Model); var parts = all.Where(p => p.Kind < 2).ToList(); var ring = all.Where(p => p.Kind >= 2).ToList();
        var mn = new Vector3(1e9f, 1e9f, 1e9f); var mx = -mn;
        foreach (var p in all) foreach (var v in p.V) { mn = mn.Min(v); mx = mx.Max(v); }
        var mid = (mn + mx) / 2; var k = new Kind { Name = cls, Hand = old.Side == "Hand", Size = mx - mn, Triangles = all.Sum(p => p.Idx.Length / 3) };
        // the file's axes (bow +X, up +Y, starboard +Z) to the game's (bow -Z, up +Y, starboard +X), from the middle of the model
        Vector3 G(double x, double y, double z) => new Vector3((float)z, (float)y, -(float)x) - mid;
        double[] D(JsonElement a) => a.EnumerateArray().Select(v => v.GetDouble()).ToArray();
        Vector3 G3(JsonElement a) { var d = D(a); return G(d[0], d[1], d[2]); }
        SpaceGuns.Box Turret(JsonElement t)
        {
            var d = D(t.GetProperty("box")); bool Has(string what, out JsonElement x) => t.TryGetProperty(what, out x);
            return new(Has("id", out var id) ? id.GetString() : null, t.GetProperty("kind").GetString(), G(d[1], d[2], d[4]), G(d[0], d[3], d[5]), Has("pivot", out var pivot) ? G3(pivot) : null, Has("ahead", out var ahead) ? G3(ahead) + mid : null, Has("fixed", out var built) && built.GetBoolean(), Has("barrels", out var many) ? many.GetInt32() : 0);
        }
        byte[][] marks; if (own is JsonElement listed) k.Turrets = SpaceGuns.Find(parts, listed.GetProperty("turrets").EnumerateArray().Select(Turret).ToArray(), mid, out marks);
        else { k.Turrets = GuessTurrets(k); marks = new byte[parts.Count][]; }
        int far = parts.Min(p => p.Lods.Length); k.Meshes = new ArrayMesh[far + 1];
        var faces = new Faces[(far + 1) * parts.Count]; System.Threading.Tasks.Parallel.For(0, faces.Length, j => { int l = j / parts.Count, i = j % parts.Count; faces[j] = Cut(parts[i], l == 0 ? parts[i].Idx : parts[i].Lods[l - 1], mid, marks[i], true, k.Grown); }); // the far models have lit edges too, or a ship went dark in the very picture in which it changes its model
        for (int l = 0; l <= far; l++) { k.Meshes[l] = new ArrayMesh(); for (int i = 0; i < parts.Count; i++) Add(k.Meshes[l], faces[l * parts.Count + i]); }
        if (ring.Count > 0)
        {
            k.RingAt = ring[0].Pivot - mid; k.Ring = new ArrayMesh[Math.Min(far, ring.Min(p => p.Lods.Length)) + 1];
            for (int l = 0; l < k.Ring.Length; l++) { k.Ring[l] = new ArrayMesh(); foreach (var p in ring) Add(k.Ring[l], Cut(p, l == 0 ? p.Idx : p.Lods[l - 1], mid, null, false)); }
        }
        k.Doors = SpaceHangars.Doors(cls, G); k.Blind = SpaceLamps.Blind(cls, G);
        if (cls is "Subpoena" or "Snare") FindWells(k, cls == "Subpoena" ? ring : parts, mid);
        k.Skin = parts.Where(p => p.Kind == 0).SelectMany(p => (p.Lods.Length > 0 ? p.Lods[0] : p.Idx).Select(i => p.V[i] - mid)).ToArray();
        k.Mean = MeanTop(parts.First(p => p.Kind == 0));
        k.Hull = new ShaderMaterial { Shader = SpaceLook.Shader("space_hull") }; k.Lit = new ShaderMaterial { Shader = SpaceLook.Shader("space_lit") };
        foreach (var m in k.Meshes.Concat(k.Ring ?? [])) for (int s = 0; s < m.GetSurfaceCount(); s++) m.SurfaceSetMaterial(s, m.SurfaceGetName(s) == "lit" ? k.Lit : k.Hull);
        k.DarkFrom = new Vector4[8]; k.DarkTo = new Vector4[8]; int dark = 0; k.Hot = new Vector2(1e5f, 1e6f); k.Paint = new Vector4(k.Hand ? 0.62f : 0.46f, 0.68f, 1, k.Hand ? 0 : 0.1f);
        if (own is JsonElement o)
        {
            var light = o.GetProperty("light");
            k.Engines = light.GetProperty("engines").EnumerateArray().Select(G3).ToArray(); var bells = light.GetProperty("engines").EnumerateArray().Select(a => a.GetArrayLength() > 3 ? (float)a[3].GetDouble() : 0).ToArray();
            if (bells.Length > 0 && bells.All(b => b > 0)) { float big = bells.Max(); k.Wide = bells.Select(b => Math.Min(b * 0.62f, 40) / SpaceLook.Unit).ToArray(); k.Reach = bells.Select(b => MathF.Pow(b / big, 0.7f)).ToArray(); } // a flame is as wide as its engine; the small ones burn shorter
            k.Drives = k.Engines.Zip(bells, (at, wide) => new Vector4(at.X, at.Y, at.Z, wide) / SpaceLook.Unit).Where(d => d.W > 0).ToArray();
            if (light.TryGetProperty("jets", out var jets)) k.Jets = jets.EnumerateArray().Select(a => (G3(a), (float)a[3].GetDouble())).ToArray();
            foreach (var b in light.GetProperty("dark").EnumerateArray()) { var d = D(b); Vector3 p = G(d[1], d[2], d[4]) / SpaceLook.Unit, q = G(d[0], d[3], d[5]) / SpaceLook.Unit; k.DarkFrom[dark] = new Vector4(p.X, p.Y, p.Z, (float)d[6]); k.DarkTo[dark++] = new Vector4(q.X, q.Y, q.Z, 0); }
            if (light.GetProperty("hot").ValueKind == JsonValueKind.Array) { var h = D(light.GetProperty("hot")); k.Hot = new Vector2(-(float)h[0] - mid.Z, -(float)h[1] - mid.Z) / SpaceLook.Unit; }
            if (light.GetProperty("paint").ValueKind == JsonValueKind.Array) { var h = D(light.GetProperty("paint")); k.Paint = new Vector4((float)h[0], (float)h[1], (float)h[2], (float)h[3]); } else k.Paint = new Vector4(0.44f, 0.7f, 1, 0);
        }
        else k.Engines = FindEngines(parts, mid, k.Size);
        var (_, half, glare) = Burn(k); k.Wide ??= Enumerable.Repeat(half, k.Engines.Length).ToArray(); k.Reach ??= Enumerable.Repeat(1f, k.Engines.Length).ToArray(); k.Glare = glare;
        // a class with no number of its own yet: a hull of the same brightness gets the same sun as the four approved ones (their law: a light hull 3, a dark one 20)
        k.SunStrength = Sunlight.TryGetValue(cls, out float s0) ? s0 : (k.Fighter ? k.Hand ? 2.8f : 1.6f : 1) * Math.Clamp(0.30f / Math.Max(0.012f, k.Mean.G), 2.8f, 16f);
        k.Hull.Put("steel", SpaceLook.Noise); k.Hull.Put("sun_dir", SpaceLook.Sun);
        k.Hull.Put("sun_strength", k.SunStrength); k.Hull.Put("paint", k.Paint); k.Hull.Put("hot", k.Hot);
        k.Hull.Put("dark_from", k.DarkFrom); k.Hull.Put("dark_to", k.DarkTo); k.Hull.Put("dark_n", dark);
        // the light the engines throw forward onto their own hull (scene.js "L": strength and reach of the four approved ships; the others by size)
        var (shine, reach, back) = k.Name switch { "Mandate" => (9f, 18f, 1.2f), "Wasp" => (5f, 13.2f, 1.3f), "Writ" => (3f, 9.6f, 0.6f), "Rake" => (4f * 0.42f, 12f, 0.8f), _ when k.Fighter => (k.Hand ? 3f : 1.4f, k.Length / SpaceLook.Unit * 0.5f, 0.4f / k.Grown), // else its whole hull swims in its own engine's light and looks pale
            _ => (k.Hand ? 5.5f : 1.9f, Math.Clamp(k.Length / SpaceLook.Unit * 0.75f, 8, 26), 1f) };
        var middle = k.Engines.Length == 0 ? new Vector3(0, 0, 1e5f) : k.Engines.Aggregate(Vector3.Zero, (a, b) => a + b) / k.Engines.Length / SpaceLook.Unit + new Vector3(0, 0, back);
        k.Hull.Put("engine_at", middle); k.Hull.Put("engine_light", new Vector3(0.12f, 0.46f, 1.0f) * shine); k.Hull.Put("engine_reach", reach); k.Hull.Put("graze", k.Name == "Mandate" ? 0.25f : 0.6f); k.Hull.Put("lamp_part", k.Hand ? 1f : 0.24f);
        var relief = SpaceRelief.Of(parts.Select((p, i) => (p.V, p.Idx, marks[i])).ToArray(), mid, k.Size, k.Grown);
        k.Hull.Put("ground", relief.Ground); k.Hull.Put("horizon", relief.Horizon); k.Hull.Put("relief_at", relief.Frame); k.Hull.Put("relief_step", relief.Step); k.Hull.Put("grown", k.Grown); if (k.Fighter) { k.Hull.Put("clear", 0.45f); k.Hull.Put("clear_at", Math.Max(0.004f, k.Mean.G * (k.Hand ? 0.8f : 1))); k.Hull.Put("fog_far", 0f); } // the smallest thing on the screen needs the most contrast
        if (cls.EndsWith(" II")) k.Hull.Put("bars", new Vector4(0.035f, 0.115f, 0.021f, 0) * k.Length / SpaceLook.Unit); // the second of its name wears the number on its back: two broad red rings, to be told from the first from far above
        k.Lit.Put("mouth_from", k.Engines.Length == 0 ? 1e5f : k.Engines.Min(p => p.Z) / SpaceLook.Unit - 0.45f);
        float sky = k.Hand ? 2.1f : 0.62f; // the weak light from everywhere, by side as in the target pictures
        k.Hull.Put("sky_light", new Vector3(0.10f, 0.135f, 0.15f) * sky); k.Hull.Put("gas_light", new Vector3(0.07f, 0.17f, 0.145f) * sky);
        return k;
    }

    /// <summary>Flame length and half width (units) and brightness of the four approved ships, as in the target pictures; the others by their size.</summary>
    internal static (float Long, float Half, float Bright) Burn(Kind k) => k.Name switch
    {
        "Mandate" => (4.6f, 0.62f, 1.5f), "Wasp" => (3.4f, 0.36f, 1.7f), "Writ" => (1.7f, 0.24f, 1.3f), "Rake" => (2.6f, 0.46f, 1.4f),
        _ => (Math.Clamp(k.Length * 0.17f, 60, 420) / SpaceLook.Unit, Math.Clamp(k.Size.X * 0.055f, 9, 46) / SpaceLook.Unit, 1.4f),
    };

    /// <summary>The corners of one surface, ready for the graphics card.</summary>
    sealed record Faces(string Name, Vector3[] V, Vector3[] N, Color[] C, byte[] Edges, int[] Ix);

    /// <summary>Cuts a part into faces: corners are split where faces meet at an angle, so every face stays flat. lined: a triangle's corners also know how far the hull's edges are, and whether its face has room for a window (SpaceRelief.Edges).</summary>
    static Faces Cut(ShipModels.Part p, int[] ix, Vector3 mid, byte[] marks, bool lined, float grown = 1)
    {
        if (ix.Length == 0) return null; lined &= (p.Kind & 1) == 0; bool[] slim = null; var far = lined ? SpaceRelief.Edges(p.V, ix, out slim, grown) : null; var own = lined ? new List<Half>(ix.Length * 4) : null;
        var v = new List<Vector3>(ix.Length); var n = new List<Vector3>(ix.Length); var c = new List<Color>(ix.Length); var idx = new int[ix.Length]; var at = new Dictionary<(int, int, Vector4), int>(ix.Length);
        for (int t = 0; t < ix.Length; t += 3)
        {
            Vector3 a = p.V[ix[t]], b = p.V[ix[t + 1]], d = p.V[ix[t + 2]]; var nor = (b - a).Cross(d - a); float len = nor.Length(); nor = len > 1e-9f ? nor / len : Vector3.Up;
            int key = ((int)MathF.Round(nor.X * 200) + 256) * 1048576 + ((int)MathF.Round(nor.Y * 200) + 256) * 1024 + (int)MathF.Round(nor.Z * 200) + 256;
            for (int i = 0; i < 3; i++)
            {
                int o = t + (i == 0 ? 0 : 3 - i), corner = ix[o]; var edges = lined ? new Vector4(far[o * 3], far[o * 3 + 1], far[o * 3 + 2], slim[t / 3] ? 2 : 1) : default; // Godot's front faces run clockwise
                if (!at.TryGetValue((corner, key, edges), out int k))
                {
                    at[(corner, key, edges)] = k = v.Count; v.Add(p.V[corner] - mid); n.Add(nor); c.Add(p.C[corner].SrgbToLinear() with { A = marks == null ? 1 : marks[corner] / 255f });
                    if (lined) { own.Add((Half)edges.X); own.Add((Half)edges.Y); own.Add((Half)edges.Z); own.Add((Half)edges.W); }
                }
                idx[t + i] = k;
            }
        }
        return new((p.Kind & 1) == 1 ? "lit" : "hull", v.ToArray(), n.ToArray(), c.ToArray(), lined ? MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(own)).ToArray() : null, idx);
    }

    static void Add(ArrayMesh target, Faces f)
    {
        if (f == null) return; var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = f.V; arrays[(int)Mesh.ArrayType.Normal] = f.N; arrays[(int)Mesh.ArrayType.Color] = f.C; arrays[(int)Mesh.ArrayType.Index] = f.Ix; if (f.Edges != null) arrays[(int)Mesh.ArrayType.Custom0] = f.Edges;
        target.Fill(Mesh.PrimitiveType.Triangles, arrays, f.Edges != null ? (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaHalf << (int)Mesh.ArrayFormat.FormatCustom0Shift) : 0);
        target.SurfaceSetName(target.GetSurfaceCount() - 1, f.Name);
    }

    /// <summary>The hearts of the coils: the lit faces in the colour that their builder gave to nothing else on the ship.</summary>
    static void FindWells(Kind k, List<ShipModels.Part> parts, Vector3 mid)
    {
        k.Flat = k.Ring == null; bool Heart(Color c) => k.Flat ? c.B > c.R * 1.15f && c.R > c.G * 1.02f && c.B > 0.7f : c.R > 0.9f && c.G is > 0.25f and < 0.45f && c.B < 0.3f; var found = new List<(Vector3 At, int N)>();
        foreach (var p in parts.Where(p => (p.Kind & 1) == 1)) for (int i = 0; i < p.V.Length; i++) if (Heart(p.C[i]))
            { var v = p.V[i] - mid; int f = found.FindIndex(q => (q.At / q.N - v).Length() < 45); if (f < 0) found.Add((v, 1)); else found[f] = (found[f].At + v, found[f].N + 1); }
        if (found.Count < 2) return; var at = found.Select(f => f.At / f.N).ToArray(); var c = k.Flat ? at.Aggregate((a, b) => a + b) / at.Length : k.RingAt; float Angle(Vector3 v) => k.Flat ? MathF.Atan2(v.Z - c.Z, v.X - c.X) : MathF.Atan2(v.Y - c.Y, v.X - c.X);
        k.Wells = at.OrderBy(Angle).ToArray(); c /= SpaceLook.Unit; k.Coil = new Vector4(c.X, c.Y, c.Z, at.Average(v => (v / SpaceLook.Unit - c).Length()));
    }

    /// <summary>The usual colour of the plates that look up (linear, by area): how light or dark a hull is.</summary>
    static Color MeanTop(ShipModels.Part p)
    {
        Vector3 sum = default; float w = 0;
        for (int t = 0; t < p.Idx.Length; t += 3)
        {
            Vector3 a = p.V[p.Idx[t]], n = (p.V[p.Idx[t + 1]] - a).Cross(p.V[p.Idx[t + 2]] - a); if (n.Y <= 0) continue;
            var c = p.C[p.Idx[t]].SrgbToLinear(); sum += new Vector3(c.R, c.G, c.B) * n.Y; w += n.Y;
        }
        sum /= Math.Max(w, 1e-6f); return new Color(sum.X, sum.Y, sum.Z);
    }

    /// <summary>Where a ship of today's models burns: the lit parts at its very stern, those that lie together taken as one engine.</summary>
    static Vector3[] FindEngines(List<ShipModels.Part> parts, Vector3 mid, Vector3 size)
    {
        var found = new List<(Vector3 at, float w)>();
        foreach (var p in parts.Where(p => p.Kind == 1))
            for (int t = 0; t < p.Idx.Length; t += 3)
            {
                Vector3 a = p.V[p.Idx[t]] - mid, b = p.V[p.Idx[t + 1]] - mid, c = p.V[p.Idx[t + 2]] - mid, m = (a + b + c) / 3;
                if (m.Z < size.Z * 0.36f) continue; float w = (b - a).Cross(c - a).Length(); if (w < 0.5f) continue;
                int i = found.FindIndex(q => new Vector2(q.at.X / q.w - m.X, q.at.Y / q.w - m.Y).Length() < Math.Max(8, size.X * 0.10f));
                if (i < 0) found.Add((m * w, w)); else found[i] = (found[i].at + m * w, found[i].w + w);
            }
        var best = found.OrderByDescending(f => f.w).Take(6).Select(f => f.at / f.w).ToArray();
        return best.Length > 0 ? best : new[] { new Vector3(0, 0, size.Z * 0.48f) };
    }

    /// <summary>Until a class has a model with known turrets, its guns stand in two rows along its upper edges (the light test only needs a place to fire from).</summary>
    static SpaceGuns.Gun[] GuessTurrets(Kind k)
    {
        var l = new List<SpaceGuns.Gun>(); int rows = k.Length > 1500 ? 6 : k.Length > 450 ? 4 : 2;
        for (int i = 0; i < rows; i++) foreach (int s in new[] { -1, 1 })
            { var at = new Vector3(s * k.Size.X * 0.36f, k.Size.Y * 0.28f, -k.Length * (0.38f - 0.7f * i / Math.Max(1, rows - 1))); l.Add(new SpaceGuns.Gun(i % 2 == 0 ? "heavy" : "ciws", at, at, Vector3.Forward, i % 2 == 0 ? 24 : 7, 180)); }
        return l.ToArray();
    }

    static readonly Dictionary<(string, int, int), Vector3> _struck = new();

    /// <summary>Where on its hull a shell strikes: z metres astern of the middle, coming from there (a direction in the ship's own axes). rough: near enough for one slug of a burst (to a fiftieth of the length).</summary>
    public static Vector3 Strike(this Kind k, float z, Vector3 from, bool rough = false)
    {
        if (rough) return Near(k, Mathf.PosMod((int)MathF.Round(Mathf.Atan2(from.X, from.Z) / Mathf.Tau * Ways), Ways), (int)MathF.Round(z / k.Length * Spots));
        from = new Vector3(from.X, Math.Max(from.Y, 0) + 0.42f * new Vector2(from.X, from.Z).Length(), from.Z).Normalized(); // it comes in a little from above, so that what it does can be seen
        return Cast(k, z, from);
    }

    /// <summary>The highest place of the hull over a spot of its plan; beside the hull its middle height.</summary>
    public static Vector3 Above(this Kind k, float x, float z)
    {
        float high = float.NegativeInfinity; var s = k.Skin; // only the plates in its cell of the plan: an Edict has 37,000
        foreach (int t in _plans.GetOrAdd(k.Name, _ => new Plan(s)).Over(x, z))
        {
            Vector3 a = s[t], b = s[t + 1], c = s[t + 2]; float area = (b.X - a.X) * (c.Z - a.Z) - (c.X - a.X) * (b.Z - a.Z); if (Math.Abs(area) < 1e-3f) continue;
            float u = ((x - a.X) * (c.Z - a.Z) - (c.X - a.X) * (z - a.Z)) / area, v = ((b.X - a.X) * (z - a.Z) - (x - a.X) * (b.Z - a.Z)) / area; if (u >= 0 && v >= 0 && u + v <= 1) high = Math.Max(high, a.Y + u * (b.Y - a.Y) + v * (c.Y - a.Y));
        }
        return new Vector3(x, float.IsNegativeInfinity(high) ? 0 : high, z);
    }

    static readonly Dictionary<(string, int, int, int), float> _clear = new();
    /// <summary>How far a line from a spot under the hull runs, seen from above, until it comes out beside it for good. Worked out once for each spot and each of 48 directions.</summary>
    public static float Clear(this Kind k, Vector3 from, Vector3 way)
    {
        const int Steps = 20; int turn = Mathf.PosMod((int)MathF.Round(Mathf.Atan2(way.X, way.Z) / Mathf.Tau * 48), 48); var key = (k.Name, (int)MathF.Round(from.X), (int)MathF.Round(from.Z), turn); if (_clear.TryGetValue(key, out float known)) return known;
        float a = turn / 48f * Mathf.Tau, x = MathF.Sin(a), z = MathF.Cos(a), box = Math.Max(0, Math.Min((k.Size.X * 0.5f - from.X * MathF.Sign(x)) / Math.Max(0.02f, Math.Abs(x)), (k.Length * 0.5f - from.Z * MathF.Sign(z)) / Math.Max(0.02f, Math.Abs(z)))), far = 0;
        for (int i = Steps; i > 0; i--) if (k.Above(from.X + x * box * i / Steps, from.Z + z * box * i / Steps).Y != 0) { far = box * i / Steps; break; } // the last place with hull over it
        return _clear[key] = far;
    }

    const int Ways = 24, Spots = 50; // directions all round, places along the hull
    /// <summary>The answer for one of 24 directions and one of 50 places: worked out once. It comes in from above, at 48 degrees.</summary>
    static Vector3 Near(Kind k, int way, int spot)
    {
        lock (_struck) if (_struck.TryGetValue((k.Name, way, spot), out var known)) return known;
        float w = way * Mathf.Tau / Ways; var p = Cast(k, spot * k.Length / Spots, new Vector3(Mathf.Sin(w), 1.12f, Mathf.Cos(w)).Normalized()); lock (_struck) return _struck[(k.Name, way, spot)] = p;
    }
    /// <summary>All these answers beforehand, on a thread that only takes the time nobody else needs: asked for in the middle of a fight they cost a millisecond each, forty of them in one picture.</summary>
    public static void Prepare(IEnumerable<Kind> kinds)
    {
        var all = kinds.DistinctBy(k => k.Name).ToArray(); new System.Threading.Thread(() => { foreach (var k in all) _plans.GetOrAdd(k.Name, _ => new Plan(k.Skin)); foreach (var k in all) for (int spot = -Spots / 2; spot <= Spots / 2; spot++) for (int way = 0; way < Ways; way++) Near(k, way, spot); }) { IsBackground = true, Priority = System.Threading.ThreadPriority.Lowest, Name = "where shells strike" }.Start();
    }

    /// <summary>Where a shell that flies along this line, seen from above, strikes the hull that is drawn (order 162), all in the ship's own axes: the first plate on its way, and of that the upper edge, so that what it does can be seen from above. How high the line is does not count:
    /// the rules know no height, and a shell is laid on the place that this says when it leaves its barrel. Null: the model has a gap there.</summary>
    public static Vector3? Meets(this Kind k, Vector3 start, Vector3 way)
    {
        const float Soon = 200; way.Y = 0; way = way.Normalized(); float high = k.Size.Y, best = float.PositiveInfinity, at = 0; foreach (float y in new[] { 0.05f * high, 0, 0.25f * high, -0.15f * high, 0.4f * high })
        {
            if (First(k, start with { Y = y }, way) is float far && far < best) (best, at) = (far, y); if (best < Soon) break; // over the low bow of an Edict the first of them only meets the tower, more than a kilometre behind it
        }
        if (best < float.PositiveInfinity)
        {
            var on = start with { Y = at } + way * best; var down = (way + Vector3.Down * 0.42f).Normalized(); return First(k, on - down * k.Length, down) is float near && near > k.Length - 80 ? on - down * (k.Length - near) : on;
        }
        return null;
    }
    /// <summary>The plates of a hull, sorted by where they lie in its plan: a line only asks those it comes by. All 37,000 of an Edict took 7 ms for one shell, and a volley of twelve stopped the picture.</summary>
    sealed class Plan
    {
        const int Along = 96; readonly float _cell, _x, _z; readonly int _wide, _long; readonly int[][] _in;
        public Plan(Vector3[] s)
        {
            var low = s.Aggregate((a, b) => a.Min(b)); var high = s.Aggregate((a, b) => a.Max(b)); _cell = Math.Max(1, (high.Z - low.Z) / Along); _x = low.X - _cell; _z = low.Z - _cell; _wide = (int)((high.X - _x) / _cell) + 2; _long = (int)((high.Z - _z) / _cell) + 2; var all = new List<int>[_wide * _long];
            for (int t = 0; t < s.Length; t += 3)
            {
                var a = s[t].Min(s[t + 1]).Min(s[t + 2]); var b = s[t].Max(s[t + 1]).Max(s[t + 2]); // half a cell of room all round, because a line is looked at every half cell
                for (int x = (int)((a.X - _x) / _cell - 0.5f); x <= (int)((b.X - _x) / _cell + 0.5f); x++) for (int z = (int)((a.Z - _z) / _cell - 0.5f); z <= (int)((b.Z - _z) / _cell + 0.5f); z++) if (x >= 0 && z >= 0 && x < _wide && z < _long) (all[x + z * _wide] ??= new()).Add(t);
            }
            _in = all.Select(l => l?.ToArray()).ToArray();
        }
        /// <summary>The cells a line comes by, in their order, and how far along the line each begins.</summary>
        public IEnumerable<(int[] Plates, float From)> On(Vector3 at, Vector3 way)
        {
            float flat = new Vector2(way.X, way.Z).Length(); if (flat < 1e-4f) yield break; float step = _cell / 2 / flat, begin = 0, end = float.PositiveInfinity;
            foreach (var (p, d, low, high) in new[] { (at.X, way.X, _x, _x + _wide * _cell), (at.Z, way.Z, _z, _z + _long * _cell) }) { if (Math.Abs(d) < 1e-6f) { if (p < low || p > high) yield break; continue; } float a = (low - p) / d, b = (high - p) / d; begin = Math.Max(begin, Math.Min(a, b)); end = Math.Min(end, Math.Max(a, b)); }
            int last = -1; for (float f = begin; f <= end + step; f += step) { int x = (int)((at.X + way.X * f - _x) / _cell), z = (int)((at.Z + way.Z * f - _z) / _cell), n = x + z * _wide; if (x < 0 || z < 0 || x >= _wide || z >= _long || n == last) continue; last = n; if (_in[n] is { } l) yield return (l, f); }
        }
        public float Cell => _cell;
        /// <summary>The plates over or under a spot of the plan.</summary>
        public int[] Over(float x, float z) { float i = (x - _x) / _cell, j = (z - _z) / _cell; return i >= 0 && j >= 0 && i < _wide && j < _long && _in[(int)i + (int)j * _wide] is { } l ? l : []; }
    }
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Plan> _plans = new();

    /// <summary>Whether a plate of the hull stands on this line: whether the place it begins at is hidden from an eye on that side. In the ship's own axes.</summary>
    public static bool Behind(this Kind k, Vector3 at, Vector3 way) => First(k, at, way) != null;

    /// <summary>How far off the first plate on a line is.</summary>
    static float? First(Kind k, Vector3 at, Vector3 way)
    {
        var s = k.Skin; float best = float.PositiveInfinity; var plan = _plans.GetOrAdd(k.Name, _ => new Plan(s)); float room = 2 * plan.Cell / Math.Max(1e-4f, new Vector2(way.X, way.Z).Length());
        foreach (var (plates, from) in plan.On(at, way))
        {
            if (from > best + room) break; foreach (int t in plates)
            {
                Vector3 a = s[t], e = s[t + 1] - a, f = s[t + 2] - a, p = way.Cross(f); float det = e.Dot(p); if (det is < 1e-6f and > -1e-6f) continue; float inv = 1 / det; var q = at - a; float u = q.Dot(p) * inv; if (u < 0 || u > 1) continue;
                var r = q.Cross(e); float v = way.Dot(r) * inv; if (v < 0 || u + v > 1) continue; float far = f.Dot(r) * inv; if (far >= 0 && far < best) best = far;
            }
        }
        return best < float.PositiveInfinity ? best : null;
    }

    static Vector3 Cast(Kind k, float z, Vector3 from)
    {
        z = Math.Clamp(z, -k.Length * 0.49f, k.Length * 0.49f); ReadOnlySpan<Vector3> tries = [new(0, 0.05f, 0), new(0, -0.15f, 0), new(0, 0.25f, 0), new(0, 0, 0.02f), new(0, 0, -0.02f), new(-0.1f, 0, 0), new(0.1f, 0, 0), new(-0.2f, 0, 0), new(0.2f, 0, 0), new(-0.3f, 0, 0), new(0.3f, 0, 0)]; var s = k.Skin;
        foreach (var o in tries)
        {
            var at = new Vector3(o.X * k.Size.X, o.Y * k.Size.Y, z + o.Z * k.Length); // the first plate it meets on its way to the middle of the ship, or a little behind it
            if (First(k, at + from * 2 * k.Length, -from) is float far && far < 3 * k.Length) return at + from * (2 * k.Length - far);
        }
        var near = new Vector3(0, 0, z); float least = 1e9f; foreach (var v in s) { float d = v.DistanceSquaredTo(new Vector3(0, 0, z)); if (d < least) { least = d; near = v; } } return near;
    }

    // A ship swaps to the model with small parts left out when it gets shorter than this on a screen 1,080 pixels high (as ShipModels.FarPixels, but earlier:
    // in the fighting view lettering, bolts and thin lines are to be gone, check L13).
    static readonly float[] FarPixels = { 260, 90 };

    /// <summary>One box round all the models of a ship. Godot measures the distance at which it swaps them to the middle of each model's own box; a far model without its masts has another middle, and between the two
    /// distances the ship was not drawn at all: a hull vanished for a second in the middle of its flight, or for good when the camera stood still there.</summary>
    static Aabb Around(ArrayMesh[] models) { var box = models[0].GetAabb(); foreach (var m in models) box = box.Merge(m.GetAabb()); return box; }

    /// <summary>A ship for the scene. Its far models stand by from the start; the camera's distance picks one.</summary>
    public static Node3D Spawn(Kind k, ShaderMaterial hull = null, ShaderMaterial lit = null)
    {
        var root = new Node3D { Name = k.Name.Replace(' ', '_') }; float from = 0; var box = Around(k.Meshes); var ringBox = k.Ring is { Length: > 0 } ? Around(k.Ring) : box;
        for (int i = 0; i < k.Meshes.Length; i++)
        {
            float to = i + 1 < k.Meshes.Length ? k.Length * 1080 / (FarPixels[i] * 2 * Mathf.Tan(Mathf.DegToRad(SpaceLook.Fov / 2))) : 0;
            var mi = new MeshInstance3D { Mesh = k.Meshes[i], CustomAabb = box, VisibilityRangeBegin = from, VisibilityRangeEnd = to };
            if (hull != null) for (int s = 0; s < k.Meshes[i].GetSurfaceCount(); s++) mi.SetSurfaceOverrideMaterial(s, k.Meshes[i].SurfaceGetName(s) == "lit" ? lit : hull);
            root.AddChild(mi);
            if (i < (k.Ring?.Length ?? 0))
            {
                bool last = i == k.Ring.Length - 1; var turns = new MeshInstance3D { Name = "Ring" + i, Mesh = k.Ring[i], CustomAabb = ringBox, VisibilityRangeBegin = from, VisibilityRangeEnd = last ? 0 : to };
                if (hull != null) for (int s = 0; s < k.Ring[i].GetSurfaceCount(); s++) turns.SetSurfaceOverrideMaterial(s, k.Ring[i].SurfaceGetName(s) == "lit" ? lit : hull);
                root.AddChild(turns);
            }
            from = to;
        }
        return root;
    }

    /// <summary>Turns the ring of a ship that has one (radians about its long axis).</summary>
    public static void TurnRing(Kind k, Node3D ship, float angle)
    {
        if (k.Ring == null) return; var b = new Basis(Vector3.Back, angle); var at = new Transform3D(b, k.RingAt - b * k.RingAt); // the corners stay in the ship's own axes, for the plates and the lamps
        for (int i = 0; i < k.Ring.Length; i++) ship.GetNode<Node3D>("Ring" + i).Transform = at;
    }
}
