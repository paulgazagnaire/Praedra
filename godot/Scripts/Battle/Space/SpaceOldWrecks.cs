using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What an earlier battle left in this place (order 108): a class, where it broke (metres ahead of the middle, or to starboard when it broke along its length), and where its two parts lie, in metres of the scene.
/// The rules say all of it (m7-space-battle §33); their circles lie under these very parts.
/// </summary>
public sealed record WreckLook(string Class, int Break, (Vector3 At, float Nose) One, (Vector3 At, float Nose) Other)
{
    /// <summary>The look of a rock when it is a wreck, else null.</summary>
    public static WreckLook Of(JsonElement look)
    {
        if (!look.TryGetProperty("wreck", out var cls)) return null; var parts = look.GetProperty("parts"); return new(cls.GetString(), look.GetProperty("break").GetInt32(), Part(parts[0]), Part(parts[1]));
        static (Vector3, float) Part(JsonElement p) => (SpaceLog.Place(p[0].GetInt64(), p[1].GetInt64()), p[2].GetInt32() / 1000f - SpaceLog.Lies);
    }

    /// <summary>For a picture without a battle: these wrecks (as the rules write them, with commas between) in this place, as if two small ships met there.</summary>
    public static WreckLook[] In(string place, bool wide, string wrecks)
    {
        string data = System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "data")), design = System.IO.Path.Combine(data, "design"); // stills only: the data beside the game's project
        var rules = Rules.SpaceData.Load(data); var ground = Rules.SpaceGround.Load(design, place) with { Wrecks = [.. wrecks.Split(',').Select(Rules.OldWreck.Parse)] };
        return [.. Rules.SpaceScene.Of(wide ? ground.Wide : ground, Rules.SpaceFleet.Of("Writ"), Rules.SpaceFleet.Of("Wasp"), -1, 0, rules).Rocks.Where(r => r.Size == "wreck").Select(r => { using var look = JsonDocument.Parse(r.Look); return Of(look.RootElement); })];
    }

    public bool Aside => Rules.OldWreck.Lengthwise(Class);
    /// <summary>The same number for the same wreck, whoever asks.</summary>
    public int Seed => (int)(MathF.Abs(One.At.X * 7 + One.At.Z * 13) % 9973);
}

/// <summary>
/// Old wrecks as they are drawn: the two parts of the real ship, burnt, frosted, without a light; what a hull is made of where it is torn (the frames and decks of <see cref="SpaceHulk"/>, cut to the ship's own section
/// there); and the plates and girders that came off it. Nothing of it moves, and nothing of it glows.
/// </summary>
public static class SpaceOldWrecks
{
    /// <summary>What was worked out beside the window: for each wreck its two torn ends (null: none) with their places in the ship, and all the loose pieces together.</summary>
    public sealed record Prepared((SpaceForm Form, Transform3D At)?[][] Ends, StrewnLook[] Bits);

    static readonly BuiltLook Metal = new() { Mix = 0.8f, RustA = new(0.08f, 0.09f, 0.10f), RustB = new(0.13f, 0.066f, 0.036f), Dust = new(0.30f, 0.36f, 0.42f), Dusty = 0.5f, Sun = 5.0f, Fill = 0.55f }; // the dust is frost: the ship's own air, frozen
    public static ShaderMaterial Skin() => Metal.Material();
    static readonly BodyLook Bits = new() { Dark = new(0.030f, 0.034f, 0.040f), Pale = new(0.16f, 0.17f, 0.18f), Dust = new(0.34f, 0.40f, 0.46f), Dusty = 0.45f, Edge = 0.9f, Bump = 0.6f, Shine = 0.5f };

    public static Prepared Prepare(IReadOnlyList<WreckLook> wrecks)
    {
        if (wrecks.Count == 0) return null; SpaceGrain.Of(BodyStuff.Metal); var ends = new (SpaceForm, Transform3D)?[wrecks.Count][];
        Parallel.For(0, wrecks.Count, i => ends[i] = wrecks[i].Aside ? [null, null] : [End(wrecks[i], -1), End(wrecks[i], 1)]);
        // loose pieces: most of them where it broke, small ones only (they stop nobody), a little over and under it
        var bits = Enumerable.Range(0, 4).Select(which => new StrewnLook(SpaceBuilt.Scrap(which, 170 + which), BodyStuff.Metal, [.. wrecks.SelectMany(w =>
        {
            float length = SpaceShips.Get(w.Class).Length; var from = Torn(w, w.One, 0); var to = Torn(w, w.Other, 1); return StrewnLook.Strew((int)Math.Clamp(length / 45, 9, 42), w.Seed * 5 + which, r =>
            {
                float u = (float)r(), a = (float)(r() * Math.Tau), far = length * (0.03f + 0.42f * (float)(r() * r())); var at = from.Lerp(to, u * 1.4f - 0.2f) + new Vector3(far * MathF.Cos(a), 0, far * MathF.Sin(a)); at.Y = (float)(r() - 0.6) * Math.Min(150, length * 0.16f);
                return (at, (4 + 17 * (float)(r() * r() * r())) / 100);
            });
        })]) { Look = Bits }).ToArray(); return new Prepared(ends, bits);
    }

    /// <summary>How a part lies in the scene (0 the bow or starboard, 1 the other), the ship's own axes, and where it is cut: on which axis, at how many metres, and which side of that is left.</summary>
    public static (Transform3D At, bool Aside, float Cut, float Side) Lies(WreckLook w, int h, Vector3 sun)
    {
        var k = SpaceShips.Get(w.Class); float cut = w.Aside ? w.Break : -w.Break; // the scene counts metres astern
        var (at, nose) = h == 0 ? w.One : w.Other; float side = w.Aside ? h == 0 ? 1 : -1 : h == 0 ? -1 : 1, size = w.Aside ? k.Size.X : k.Length, mid = (cut + side * size * 0.5f) * 0.5f; int seed = w.Seed + h;
        // it rolled as it drifted apart, further than it pitched: seen from above it still has its whole length. One part leans its roof into the sun and the other a little out of it, so that a wreck is never two black shapes
        var lies = new Basis(Vector3.Up, -Mathf.DegToRad(nose)); float into = lies.X.Dot(sun) > 0 ? -1 : 1, pitch = (SpaceScene.H(seed, 2) - 0.5f) * 0.30f, roll = into * (h == w.Seed % 2 ? 0.10f + 0.24f * SpaceScene.H(seed, 3) : -0.08f - 0.24f * SpaceScene.H(seed, 3)); var turn = lies * Basis.FromEuler(new Vector3(pitch, 0, roll));
        return (new Transform3D(turn, at - turn * (w.Aside ? new Vector3(mid, 0, 0) : new Vector3(0, 0, mid))), w.Aside, cut, side);
    }

    /// <summary>The plates of the old wrecks as a shell meets them (<see cref="SpaceScars"/>).</summary>
    public static IEnumerable<SpaceScars.Thing> Plates(IReadOnlyList<WreckLook> wrecks, Vector3 sun)
    {
        foreach (var w in wrecks) for (int h = 0; h < 2; h++)
            {
                var (at, aside, cut, side) = Lies(w, h, sun); var skin = SpaceShips.Get(w.Class).Skin; var left = new List<Vector3>();
                for (int t = 0; t + 2 < skin.Length; t += 3) { var mid = (skin[t] + skin[t + 1] + skin[t + 2]) / 3; if (((aside ? mid.X : mid.Z) - cut) * side < 0) continue; left.Add(at * skin[t]); left.Add(at * skin[t + 1]); left.Add(at * skin[t + 2]); }
                yield return new(SolidKind.Steel, [.. left]);
            }
    }

    /// <summary>Where the torn end of a part is, in the scene.</summary>
    static Vector3 Torn(WreckLook w, (Vector3 At, float Nose) part, int h)
    {
        var k = SpaceShips.Get(w.Class); if (w.Aside) return part.At; float half = k.Length / 2 - (h == 0 ? w.Break : -w.Break); var bow = new Vector3(MathF.Sin(Mathf.DegToRad(part.Nose)), 0, -MathF.Cos(Mathf.DegToRad(part.Nose))); return part.At - bow * ((h == 0 ? 1 : -1) * half / 2);
    }

    /// <summary>The torn end of a part, in the ship's own axes: a stump of frames, beams and decks that fills the hull there and stands out of it. side: -1 the bow part, 1 the stern part.</summary>
    static (SpaceForm, Transform3D)? End(WreckLook w, int side)
    {
        var k = SpaceShips.Get(w.Class); float cut = -w.Break, near = side * Math.Min(34, k.Length * 0.04f); if (Section(k, cut + near) is not var (middle, half, _) || half.X < 14 || half.Y < 9) return null;
        // the hulk's own measures are those of a great hull: a smaller one is built larger and drawn smaller, with its floors as near as its size allows
        float big = Math.Clamp(105 / half.Y, 1, 3.2f), inside = 30 + half.X * 0.16f, outside = 16 + half.X * 0.36f, length = (inside + outside) * big; const float Within = 0.86f; float wide = half.X * Within * big, high = half.Y * Within * big; var c = new Vector3(k.Mean.R, k.Mean.G, k.Mean.B) * (k.SunStrength / Metal.Sun); float most = Math.Max(c.X, Math.Max(c.Y, c.Z)); c *= Math.Clamp(most, 0.09f, 0.20f) / Math.Max(most, 1e-4f);
        var ring = Section(k, cut + near, cut + side * inside, cut + side * (inside + 10)).Value.Ring; // no frame may come through the roof where the hull is lower further in: it is lower at its inner end, and the top floor ends under its roof
        var hulk = new SpaceHulk
        {
            Seed = w.Seed % 97 + (side > 0 ? 100 : 0), Shape = side < 0 ? [new(0, wide * 0.90f, high * 0.70f), new(inside * big, wide, high), new(length, wide, high)] : [new(0, wide, high), new(outside * big, wide, high), new(length, wide * 0.90f, high * 0.70f)], Ring = ring, Frame = 40, Deck = (2 * high - 33) / Math.Max(1, MathF.Round((2 * high - 33) / 40)), Sound = 0.64f, Ragged = outside * big * 0.7f, Towers = false, Engines = false, Guns = 0, Burnt = 0.22f,
            Skin = new SpaceKit.Paint(c.X, c.Y, c.Z, 0.35f), Second = new SpaceKit.Paint(c.X * 0.7f, c.Y * 0.7f, c.Z * 0.72f, 0.35f), Bone = new SpaceKit.Paint(0.20f, 0.185f, 0.17f, 0.6f),
        };
        if (side < 0) hulk.To = length - outside * big * 0.35f; else hulk.From = outside * big * 0.35f;
        return (SpaceBuilt.Form(hulk.Seed, hulk.Build), new Transform3D(Basis.FromScale(Vector3.One / big), new Vector3(middle.X, middle.Y, cut + side * (inside - outside) / 2)));
    }

    /// <summary>The hull cut across at one place: the lines where its skin is cut.</summary>
    static List<(Vector2 A, Vector2 B)> Cut(SpaceShips.Kind k, float z)
    {
        var cuts = new List<(Vector2 A, Vector2 B)>(); var s = k.Skin; Span<Vector2> two = stackalloc Vector2[3];
        for (int t = 0; t + 2 < s.Length; t += 3)
        {
            int n = 0; for (int e = 0; e < 3; e++) { Vector3 a = s[t + e], b = s[t + (e + 1) % 3]; if (a.Z > z == b.Z > z) continue; var p = a.Lerp(b, (z - a.Z) / (b.Z - a.Z)); two[n++] = new Vector2(p.X, p.Y); }
            if (n == 2) cuts.Add((two[0], two[1]));
        }
        return cuts;
    }

    /// <summary>What has room inside the hull at all of these places: the middle of the first cut, half its width and height, and the outline from the roof's middle round to starboard (1 = half the width, half the height). Null: there is no hull there.</summary>
    static (Vector2 Middle, Vector2 Half, Vector2[] Ring)? Section(SpaceShips.Kind k, params float[] places)
    {
        var first = Cut(k, places[0]); if (first.Count < 3) return null; Vector2 low = first[0].A, high = low; foreach (var (a, b) in first) { low = low.Min(a).Min(b); high = high.Max(a).Max(b); }
        var middle = (low + high) / 2; var half = (high - low) / 2; if (half.X < 1 || half.Y < 1) return null; const int Ways = 32; var far = new float[Ways]; Array.Fill(far, 1.5f);
        foreach (float z in places)
        {
            var cuts = z == places[0] ? first : Cut(k, z); if (cuts.Count < 3) continue;
            for (int i = 0; i < Ways; i++)
            {
                float most = 0.12f; var d = Way(i); foreach (var (a0, b0) in cuts) { Vector2 a = (a0 - middle) / half, e = (b0 - middle) / half - a; float across = d.Cross(e); if (MathF.Abs(across) < 1e-7f) continue; float on = a.Cross(d) / -across, off = a.Cross(e) / across; if (on is >= 0 and <= 1 && off > most) most = off; }
                far[i] = Math.Min(far[i], most);
            }
        }
        return (middle, half, [.. Enumerable.Range(0, Ways).Select(i => Way(i) * Math.Min(far[i], Enumerable.Range(-2, 5).Select(j => far[(i + j + Ways) % Ways]).Order().ElementAt(1)))]); // a mast or a barrel is no hull: nothing stands out further than its neighbours do
        static Vector2 Way(int i) { float turn = (i + 0.5f) * Mathf.Tau / Ways; return new Vector2(MathF.Sin(turn), MathF.Cos(turn)); }
    }
}

public sealed partial class SpaceScene
{
    /// <summary>One part of an old wreck, as it hangs in the scene.</summary>
    sealed record OldPart(Node3D Node, ShaderMaterial Hull, ShaderMaterial Lit, SpaceShips.Kind Kind);
    readonly List<OldPart> _old = new(); readonly List<ShaderMaterial> _oldMats = new(); Node3D _oldRoot;

    IEnumerable<string> Remember(IReadOnlyList<WreckLook> wrecks, SpaceOldWrecks.Prepared made)
    {
        if (made == null) yield break; AddChild(_oldRoot = new Node3D()); var metal = SpaceOldWrecks.Skin(); _oldMats.Add(metal); var bits = new SpaceBodies(new SpaceBodies.Prepared([], made.Bits, null, null)); _oldRoot.AddChild(bits); _oldMats.AddRange(bits.Mats);
        for (int i = 0; i < wrecks.Count; i++) { Lay(wrecks[i], made.Ends[i], metal); yield return "an old wreck"; }
    }

    void Lay(WreckLook w, (SpaceForm Form, Transform3D At)?[] ends, ShaderMaterial metal)
    {
        var k = SpaceShips.Get(w.Class);
        for (int h = 0; h < 2; h++)
        {
            var (at, _, cut, side) = SpaceOldWrecks.Lies(w, h, _place.Sun.Way); int seed = w.Seed + h;
            var hull = (ShaderMaterial)k.Hull.Duplicate(); var lit = (ShaderMaterial)k.Lit.Duplicate(); var node = SpaceShips.Spawn(k, hull, lit);
            foreach (var m in new[] { hull, lit }) { m.Put("half_side", side); m.Put("cut", cut / SpaceLook.Unit); m.Put("cut_aside", w.Aside ? 1f : 0f); m.Put("engines_on", 0f); m.Put("grey_as", NoSide); } lit.Put("power", 0f);
            hull.Put("glow_edge", 0f); hull.Put("burnt", 0.72f + 0.20f * H(seed, 1)); hull.Put("frost", 1f); hull.Put("scars", _scars); hull.Put("scar_n", 0);
            node.Transform = at;
            if (ends[h] is var (form, place)) node.AddChild(new MeshInstance3D { Mesh = form.Mesh, Transform = place, MaterialOverride = metal, VisibilityRangeEnd = 26000 }); // from further off it is a dark end
            _oldRoot.AddChild(node); _old.Add(new OldPart(node, hull, lit, k));
        }
    }

    /// <summary>The shaders and the light of the old wrecks; the same as for a ship that broke in this battle.</summary>
    void DressOld(bool shade)
    {
        if (_oldRoot == null) return; _oldRoot.Visible = Parts.Step >= 3; foreach (var m in _oldMats) Dress(m);
        foreach (var p in _old) { p.Hull.Shader = SpaceLook.Shader("space_hull", shade ? ["WAR", "WRECK"] : ["NO_SHADE", "WAR", "WRECK"]); p.Lit.Shader = SpaceLook.Shader("space_lit", "WRECK"); Suit(p.Hull, p.Kind); }
    }
}
