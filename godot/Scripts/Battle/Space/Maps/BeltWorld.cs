using System;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceForm;

namespace PraedraViewer.Battle.Space.Maps;

/// <summary>
/// The small world the belt was made of, far below the ships: a hollow stone with a great hole in its side, the plates of its crust hanging before the hole. Crystals line its walls from inside, a crust of thousands with a few as long as a country growing out of it (<see cref="BeltGems"/>). Cold for a very long time: nothing in it glows, the sun shines into them.
/// It is ground and no cover, so it is drawn in the small picture of what lies behind the battle (<see cref="SpaceBehind"/>), dull and in dots, like a planet.
/// </summary>
public static class BeltWorld
{
    /// <summary>Metres: its radius, and where its middle lies for a player at 0 degrees: east, under the ships, south.</summary>
    const float Radius = 8200; static readonly Vector3 Middle = new(15000, -24000, -24300);
    const float Hollow = 0.66f, Skin = 0.70f; // the radius of the hollow in it and the lower side of the plates, in its own measure: its radius is 1
    /// <summary>A direction as the player sees it at 0 degrees: to the right, up the picture, towards him.</summary>
    static Vector3 Seen(float right, float up, float near) { float a = Mathf.DegToRad(SpaceLook.Slant), c = MathF.Cos(a), s = MathF.Sin(a); return new Vector3(right, up * c + near * s, near * c - up * s).Normalized(); }
    static readonly Vector3 Wound = Seen(0.12f, 0.22f, 0.95f), Bay = Seen(0.72f, 0.52f, 0.48f), Out = (Wound + Bay).Normalized(); // towards where it was hit; where its rim gave way; where the pieces went
    /// <summary>Its day comes from the side the planet beside it has its day from. The shadows it throws on itself are cast from a little nearer to the player, those in the hollow from much nearer: else all of it would lie in the dark behind the rim.</summary>
    static readonly Vector3 Day = Seen(-0.80f, 0.58f, 0.04f), Cast = Seen(-0.80f, 0.54f, 0.24f), Into = Seen(-0.58f, 0.46f, 0.67f);

    /// <summary>Where the player is, seen from it: from anywhere in the field nearly the same way (within 20 degrees), so what is turned away from it is never built.</summary>
    static readonly Vector3 Eye = (new Vector3(0, 11000, 9000) - Middle).Normalized(); static bool Shows(Vector3 p) => p.LengthSquared() < 0.75f || p.Dot(Eye) > -0.34f * p.Length();

    /// <summary>Whether something at this spot (metres, for a player at 0 degrees) hangs between the player and the hollow and would hide what grew there.</summary>
    public static bool Before(Vector3 p) { var eye = new Vector3(0, 11000, 9000); var hole = Middle + (Wound + Bay * 0.35f) * 0.45f * Radius; var way = (hole - eye).Normalized(); float along = (p - eye).Dot(way), far = (hole - eye).Length(); return along > 0 && along < far + 0.4f * Radius && ((p - eye) * (far / along) - way * far).Length() < 0.62f * Radius; }

    /// <summary>A plate of the crust: where it sat, how wide it is (radians), how far it has come away, how it has turned since.</summary>
    sealed record Plate(Vector3 At, float Wide, Vector3 Away, Basis Back, (Vector3 N, float D)[] Edges, Vector3 Middle);

    /// <summary>Its shape, and where its greatest plates hang (middle and radius, in its own measure): no star may shine through them. The shadows it throws on itself never change, so they come finished with it.</summary>
    public static (SpaceForm Stone, Mesh Gems, (Vector3 At, float Wide)[] Hides) Form(int seed, float fine)
    {
        var r = SpaceLook.Rng(seed); int s = seed * 53; float F1() => (float)r(); var x = Out.Cross(Vector3.Up).Normalized(); var y = Out.Cross(x);
        var pits = Enumerable.Range(0, 70).Select(_ => (N: Toward(r), R: 0.045f + 0.19f * (float)Math.Pow(r(), 3.0))).ToArray();
        // three canyons run from the wound over the old ground, wide where they begin, and end somewhere
        var rifts = new[] { (1.2f, 1.1f, 0.045f), (2.9f, 1.0f, 0.050f), (5.1f, 1.5f, 0.070f) }.Select(k => { var to = (Wound.Cross(Vector3.Up).Normalized() * MathF.Cos(k.Item1) + Wound.Cross(Wound.Cross(Vector3.Up).Normalized()) * MathF.Sin(k.Item1)); return (To: to, N: Wound.Cross(to).Normalized(), Long: k.Item2, Wide: k.Item3); }).ToArray();
        Plate Of(float round, float off, float wide, float up, float aside, float turn)
        {
            var at = (Out * MathF.Cos(off) + (x * MathF.Cos(round) + y * MathF.Sin(round)) * MathF.Sin(off)).Normalized(); var way = at * up + Toward(r) * aside; var a = at.Cross(MathF.Abs(at.Y) < 0.8f ? Vector3.Up : Vector3.Right).Normalized(); var b = at.Cross(a);
            var edges = Enumerable.Range(0, 6).Select(i => { float w = (i + 0.75f * F1()) / 6 * Mathf.Tau; return ((a * MathF.Cos(w) + b * MathF.Sin(w)).Normalized(), wide * (0.70f + 0.45f * F1())); }).ToArray(); return new Plate(at, wide, way, new Basis(Toward(r), turn).Transposed(), edges, at * 0.85f + way);
        }
        var plates = new[] { Of(0.4f, 0.55f, 0.34f, 0.55f, 0.05f, 0.45f), Of(2.0f, 0.62f, 0.27f, 0.75f, 0.10f, 0.8f), Of(3.3f, 0.50f, 0.30f, 0.62f, 0.08f, 0.6f), Of(4.7f, 0.66f, 0.22f, 0.95f, 0.12f, 1.2f), Of(5.6f, 0.20f, 0.19f, 1.20f, 0.14f, 1.8f) };
        var crumbs = Enumerable.Range(0, 26).Select(_ => { var way = (Out + Toward(r) * 0.75f).Normalized(); return (At: way * (0.75f + 1.15f * F1()), R: 0.018f + 0.060f * MathF.Pow(F1(), 2.5f)); }).Where(c => !Before(Middle + c.At * Radius)).ToArray(); // none hangs before the hole

        float Crust(Vector3 p, float far) // the old ground: craters in craters
        {
            var way = p / Math.Max(far, 1e-3f); float d = far - 1; foreach (var (n, w) in pits) { float a = (way - n).LengthSquared(); if (a < 2.56f * w * w) { a = MathF.Sqrt(a) / w; float deep = 0.20f + 0.16f * Soft(0.16f, 0.06f, w); d += w * (a < 1 ? deep * (1.22f - a * a * a) - deep * 0.44f : -deep * 0.22f * Soft(1.6f, 1, a)); } }
            return d - 0.022f * Waves(way * 5 + Vector3.One * seed, 4, s) - 0.008f * Crests(p * 11, 3, s + 8);
        }
        float Body(Vector3 p)
        {
            float far = p.Length(); if (far > 1.25f) return far - 1.02f; var way = p / Math.Max(far, 1e-3f); float d = far > 0.8f ? Crust(p, far) : far - 1;
            // the hole: a round one and beside it a bay where the rim gave way; the beds break off one behind the other, here in one cliff, there in steps
            if ((p - Wound * 0.98f).LengthSquared() < 2.1f || (p - Bay * 1.05f).LengthSquared() < 1.8f) // nowhere else does it reach the ground
            {
                var bent = p + new Vector3(Wave(p * 2.3f, s + 20), Wave(p * 2.3f, s + 21), Wave(p * 2.3f, s + 22)) * 0.10f; float beds = Math.Clamp((far - Hollow) / (1 - Hollow), 0, 1) * 4 + 0.7f * Wave(p * 1.9f, s + 23), whole = MathF.Floor(beds), step = (whole + Soft(0.72f, 1, beds - whole)) / 4;
                float ledge = 0.05f + 0.26f * Soft(-0.35f, 0.45f, Wave(p * 1.4f + Vector3.One * 9, s + 24)), rough = 0.10f * Wave(p * 2.1f + Vector3.One * 5, s + 25) + 0.07f * Crests(bent * 3.7f, 5, s + 26);
                float bowl = Math.Max(0.80f + ledge * step + rough - (bent - Wound * 0.98f).Length(), 0.66f + 0.8f * ledge * step + rough - (bent - Bay * 1.05f).Length()); d = Most(d, bowl, 0.012f);
            }
            if (far > 0.72f) foreach (var (to, n, reach, wide) in rifts)
            {
                float along = MathF.Atan2(way.Dot(to), way.Dot(Wound)); if (along < 0 || along > reach + 0.1f) continue;
                float open = wide * MathF.Pow(Math.Clamp(1 - along / reach, 0, 1), 0.7f), off = MathF.Abs(way.Dot(n) + 0.11f * Wave(p * 2.0f, s + 30) + 0.035f * Wave(p * 6, s + 31)); d = Most(d, Math.Min(open * Soft(0.76f, 1.0f, far) - off, far - 0.76f), 0.02f);
            }
            return far < 0.85f ? Most(d, Hollow - 0.02f + 0.075f * Wave(p * 2.3f, s + 32) + 0.105f * Crests(p * 3.6f, 4, s + 33) - far, 0.012f) : d;
        }
        float Piece(Plate k, Vector3 p)
        {
            float near = (p - k.Middle).Length() - k.Wide * 1.25f - 0.20f; if (near > 0.12f) return near; var q = k.Back * (p - k.Middle) + k.At * 0.85f; float far = q.Length(), d = Math.Max(Crust(q, far), Skin + 0.08f * Wave(q * 3, s + 40) - far); var way = q / Math.Max(far, 1e-3f);
            float beds = (far - Skin) / (1 - Skin) * 4, step = (MathF.Floor(beds) + Soft(0.5f, 1, beds - MathF.Floor(beds))) / 4, rough = 0.05f * Crests(q * 6, 3, s + 41) + 0.06f * Wave(q * 4, s + 42) + 0.09f * (1 - step) - 0.05f; foreach (var (n, at) in k.Edges) d = Most(d, way.Dot(n) - at + rough, 0.012f); return d;
        }
        float F(Vector3 p)
        {
            float d = Body(p); foreach (var k in plates) d = Math.Min(d, Piece(k, p)); foreach (var (at, w) in crumbs) { float a = (p - at).Length() - w; if (a < d) d = Math.Min(d, a < w ? a + w * 0.5f * Wave(p / w * 1.1f, s + 50) : a); } return d * 0.75f;
        }
        float Bulk(Vector3 p) // the same without its grain: enough for the shadows it throws on itself
        {
            float d = p.Length() - 0.985f; if (d < 0.3f) d = Math.Max(d, Math.Max(0.93f - (p - Wound * 0.98f).Length(), 0.78f - (p - Bay * 1.05f).Length())); d = Math.Max(d, Hollow - p.Length());
            foreach (var k in plates) { float near = (p - k.Middle).Length() - k.Wide - 0.1f; if (near > d) continue; if (near < 0.05f) { var q = k.Back * (p - k.Middle) + k.At * 0.85f; float far = q.Length(); near = Math.Max(Math.Max(far - 0.985f, Skin - far), -9); foreach (var (n, at) in k.Edges) near = Math.Max(near, q.Dot(n) - at * far); } d = Math.Min(d, near); }
            return d;
        }
        (float, float) Own(Vector3 p, Vector3 n)
        {
            bool inside = p.Length() < Hollow + 0.10f && n.Dot(p) < 0; var from = inside ? Into : Cast; float bed = Math.Clamp((p.Length() - Hollow + 0.02f) / (1.02f - Hollow), 0, 1); foreach (var k in plates) if (Piece(k, p) < 0.02f) { bed = Math.Clamp(((k.Back * (p - k.Middle) + k.At * 0.85f).Length() - Hollow) / (1 - Hollow), 0.10f, 1); break; }
            float lit = n.Dot(from) < -0.1f ? 0 : 1, t = 0.04f; for (int i = 0; i < 18 && t < 2.4f && lit > 0.02f; i++) { float d = Bulk(p + n * 0.015f + from * t); lit = Math.Min(lit, 0.5f + 0.5f * d / (0.06f * t + 0.004f)); t += Math.Clamp(d, 0.035f, 0.5f); }
            return (bed * 0.95f, Math.Clamp(lit, 0, 1));
        }
        var gems = System.Threading.Tasks.Task.Run(() => Grown(seed + 400, Body, Bulk)); return (Make(F, new Vector3(1.75f, 2.0f, 1.5f), 1 / fine, 0.22f, 0.03f, Own, Shows), gems.Result, [.. plates.OrderByDescending(k => k.Wide).Take(3).Select(k => (k.Middle, k.Wide * 1.05f))]); // side by side: a player waits for both
    }

    /// <summary>The crystals: a crust of small ones all over the walls of the hollow, shoulder to shoulder, and three families of great ones that grow out of it. Only those that a player can ever look at.</summary>
    static Mesh Grown(int seed, Func<Vector3, float> stone, Func<Vector3, float> bulk)
    {
        const int Crust = 1500; var r = SpaceLook.Rng(seed); float F1() => (float)r(); var at = new System.Collections.Generic.List<BeltGems.Gem>();
        Vector3? Wall(Vector3 way) { var p = way * 0.40f; for (int k = 0; k < 40; k++) { float d = stone(p); if (d < 0.004f) return p; p += way * Math.Clamp(d, 0.004f, 0.1f); if (p.Length() > 0.80f) return null; } return null; } // null: it looks out through the hole
        var families = new[] { (At: Seen(0.80f, -0.42f, -0.30f), Many: 11, Long: 0.33f), (At: Seen(-0.10f, -0.90f, -0.30f), Many: 8, Long: 0.27f), (At: Seen(0.30f, 0.45f, -0.80f), Many: 8, Long: 0.24f) };
        foreach (var (home, many, reach) in families) for (int i = 0; i < many; i++)
        {
            var way = (home + Toward(r) * (i == 0 ? 0 : 0.34f)).Normalized(); if (Wall(way) is not { } p) continue; float l = reach * (i == 0 ? 1 : 0.30f + 0.60f * F1()), w = l * (0.17f + 0.09f * F1());
            at.Add(new(p + way * 0.02f, (-way + Toward(r) * 0.34f).Normalized(), w, l));
        }
        var ways = Enumerable.Range(0, Crust).Select(i => { float up = 1 - 2 * (i + 0.5f) / Crust, k = MathF.Sqrt(1 - up * up), round = i * 2.39996f; return (new Vector3(k * MathF.Cos(round), up, k * MathF.Sin(round)) + Toward(r) * 0.03f).Normalized(); }).ToArray(); var walls = new Vector3?[Crust];
        System.Threading.Tasks.Parallel.For(0, Crust, i => { if (ways[i].Dot(Wound) <= 0.80f) walls[i] = Wall(ways[i]); }); // feeling for the wall is what takes long
        for (int i = 0; i < Crust; i++)
        {
            var way = ways[i]; if (walls[i] is not { } p) continue;
            float much = F1(), w = 0.017f + 0.024f * much * much, l = w * (2.3f + 2.0f * F1()); at.Add(new(p + way * w * 0.4f, (-way + Toward(r) * 0.42f).Normalized(), w, l));
        }
        float Lit(Vector3 p) { float lit = 1, t = 0.05f; for (int i = 0; i < 14 && t < 2.2f && lit > 0.02f; i++) { float d = bulk(p + Into * t); lit = Math.Min(lit, 0.5f + 0.5f * d / (0.06f * t + 0.004f)); t += Math.Clamp(d, 0.04f, 0.5f); } return Math.Clamp(lit, 0, 1); }
        return BeltGems.Cut(at, r, (_, p) => Lit(p), Eye);
    }

    /// <summary>Puts it into the place. It hangs where the player sees it, however the place lies (<see cref="SpaceSeen.Sky"/>).</summary>
    public static void Lie(Node3D root, SpaceSeen seen, (SpaceForm Stone, Mesh Gems, (Vector3 At, float Wide)[] Hides) form)
    {
        var skin = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/belt_world") }; skin.Put("grain", SpaceGrain.Of(BodyStuff.Stone)); skin.Put("day", seen.Sky * Day); seen.Dress(skin);
        root.AddChild(seen.Behind(new MeshInstance3D { Mesh = form.Stone.Mesh, Transform = new Transform3D(seen.Sky.Scaled(Vector3.One * Radius), seen.Sky * Middle), MaterialOverride = skin, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true, ExtraCullMargin = 2000 }));
        if (BeltGems.Of(seen) is { } grew) skin.Put("sheen", grew.Pale * 0.72f); if (BeltGems.Skin(seen, seen.Sky * Into) is not { } gem) { skin.Put("bare", 1.0f); skin.Put("into", seen.Sky * Into); } else root.AddChild(seen.Behind(new MeshInstance3D { Mesh = form.Gems, Transform = new Transform3D(seen.Sky.Scaled(Vector3.One * Radius), seen.Sky * Middle), MaterialOverride = gem, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true, ExtraCullMargin = 2000 }));
        seen.Small.Msaa3D = Viewport.Msaa.Msaa4X; seen.Ball(seen.Sky * Middle, Radius * 0.99f); foreach (var (at, wide) in form.Hides) seen.Ball(seen.Sky * (Middle + at * Radius), wide * Radius); // no star shines through it; behind it lies nothing else that the big picture draws
    }
}
