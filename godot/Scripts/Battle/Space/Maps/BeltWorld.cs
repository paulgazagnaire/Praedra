using System;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceForm;

namespace PraedraViewer.Battle.Space.Maps;

/// <summary>
/// The small world the belt was made of, far below the ships: a ball with a wound down to its core of dark iron, the plates of its crust hanging before the wound. Cold for a very long time: nothing in it glows.
/// It is ground and no cover, so it is drawn in the small picture of what lies behind the battle (<see cref="SpaceBehind"/>), dull and in dots, like a planet.
/// </summary>
public static class BeltWorld
{
    /// <summary>Metres: its radius, and where its middle lies for a player at 0 degrees: east, under the ships, south.</summary>
    const float Radius = 8200; static readonly Vector3 Middle = new(15500, -24000, -26500);
    const float Core = 0.38f, Skin = 0.70f; // the core's radius and the lower side of its crust, in its own measure: its radius is 1
    /// <summary>A direction as the player sees it at 0 degrees: to the right, up the picture, towards him.</summary>
    static Vector3 Seen(float right, float up, float near) { float a = Mathf.DegToRad(SpaceLook.Slant), c = MathF.Cos(a), s = MathF.Sin(a); return new Vector3(right, up * c + near * s, near * c - up * s).Normalized(); }
    static readonly Vector3 Wound = Seen(0.12f, 0.22f, 0.95f), Bay = Seen(0.72f, 0.52f, 0.48f), Out = (Wound + Bay).Normalized(), Heart = Wound * 0.24f + Bay * 0.06f; // towards where it was hit; where its rim gave way; where the pieces went; the core, which has slid towards the wound
    /// <summary>Its day comes from the side the planet beside it has its day from. The shadows it throws on itself are cast from a little nearer to the player: else the core would lie in the dark behind the rim.</summary>
    static readonly Vector3 Day = Seen(-0.80f, 0.58f, 0.04f), Cast = Seen(-0.80f, 0.54f, 0.24f);

    /// <summary>A plate of the crust: where it sat, how wide it is (radians), how far it has come away, how it has turned since.</summary>
    sealed record Plate(Vector3 At, float Wide, Vector3 Away, Basis Back, (Vector3 N, float D)[] Edges, Vector3 Middle);

    /// <summary>Its shape. The shadows it throws on itself never change, so they come finished with it.</summary>
    public static SpaceForm Form(int seed, float fine)
    {
        var r = SpaceLook.Rng(seed); int s = seed * 53; float F1() => (float)r(); var x = Out.Cross(Vector3.Up).Normalized(); var y = Out.Cross(x);
        var pits = Enumerable.Range(0, 70).Select(_ => (N: Toward(r), R: 0.045f + 0.30f * (float)Math.Pow(r(), 3.0))).ToArray();
        // three canyons run from the wound over the old ground, wide where they begin, and end somewhere
        var rifts = new[] { (0.5f, 1.45f, 0.070f), (2.4f, 1.0f, 0.050f), (4.3f, 1.75f, 0.085f) }.Select(k => { var to = (Wound.Cross(Vector3.Up).Normalized() * MathF.Cos(k.Item1) + Wound.Cross(Wound.Cross(Vector3.Up).Normalized()) * MathF.Sin(k.Item1)); return (To: to, N: Wound.Cross(to).Normalized(), Long: k.Item2, Wide: k.Item3); }).ToArray();
        Plate Of(float round, float off, float wide, float up, float aside, float turn)
        {
            var at = (Out * MathF.Cos(off) + (x * MathF.Cos(round) + y * MathF.Sin(round)) * MathF.Sin(off)).Normalized(); var way = at * up + Toward(r) * aside; var a = at.Cross(MathF.Abs(at.Y) < 0.8f ? Vector3.Up : Vector3.Right).Normalized(); var b = at.Cross(a);
            var edges = Enumerable.Range(0, 6).Select(i => { float w = (i + 0.75f * F1()) / 6 * Mathf.Tau; return ((a * MathF.Cos(w) + b * MathF.Sin(w)).Normalized(), wide * (0.70f + 0.45f * F1())); }).ToArray(); return new Plate(at, wide, way, new Basis(Toward(r), turn).Transposed(), edges, at * 0.85f + way);
        }
        var plates = new[] { Of(0.4f, 0.55f, 0.34f, 0.55f, 0.05f, 0.45f), Of(2.0f, 0.62f, 0.27f, 0.75f, 0.10f, 0.8f), Of(3.3f, 0.50f, 0.30f, 0.62f, 0.08f, 0.6f), Of(4.7f, 0.66f, 0.22f, 0.95f, 0.12f, 1.2f), Of(5.6f, 0.20f, 0.19f, 1.20f, 0.14f, 1.8f) };
        var crumbs = Enumerable.Range(0, 26).Select(_ => { var way = (Out + Toward(r) * 0.75f).Normalized(); return (At: way * (0.75f + 1.15f * F1()), R: 0.018f + 0.060f * MathF.Pow(F1(), 2.5f)); }).ToArray();

        float Crust(Vector3 p, float far) // the old ground: craters in craters
        {
            var way = p / Math.Max(far, 1e-3f); float d = far - 1; foreach (var (n, w) in pits) { float a = (way - n).LengthSquared(); if (a < 2.56f * w * w) { a = MathF.Sqrt(a) / w; float deep = 0.20f + 0.16f * Soft(0.16f, 0.06f, w); d += w * (a < 1 ? deep * (1.22f - a * a * a) - deep * 0.44f : -deep * 0.22f * Soft(1.6f, 1, a)); } }
            return d - 0.022f * Waves(way * 5 + Vector3.One * seed, 4, s) - 0.008f * Crests(p * 11, 3, s + 8);
        }
        float Body(Vector3 p)
        {
            float far = p.Length(); if (far > 1.25f) return far - 1.02f; var way = p / Math.Max(far, 1e-3f); float d = far > 0.8f ? Crust(p, far) : far - 1;
            // the wound: a bowl down to the core and beside it a bay where the rim gave way; the beds break off one behind the other, here in one cliff, there in steps
            if ((p - Wound * 0.98f).LengthSquared() < 1.62f || (p - Bay * 1.05f).LengthSquared() < 1.35f) // nowhere else does it reach the ground
            {
                var bent = p + new Vector3(Wave(p * 2.3f, s + 20), Wave(p * 2.3f, s + 21), Wave(p * 2.3f, s + 22)) * 0.10f; float beds = Math.Clamp((far - Core) / (1 - Core), 0, 1) * 4 + 0.7f * Wave(p * 1.9f, s + 23), whole = MathF.Floor(beds), step = (whole + Soft(0.72f, 1, beds - whole)) / 4;
                float ledge = 0.05f + 0.26f * Soft(-0.35f, 0.45f, Wave(p * 1.4f + Vector3.One * 9, s + 24)), rough = 0.10f * Wave(p * 2.1f + Vector3.One * 5, s + 25) + 0.07f * Crests(bent * 3.7f, 5, s + 26);
                float bowl = Math.Max(0.56f + ledge * step + rough - (bent - Wound * 0.98f).Length(), 0.44f + 0.8f * ledge * step + rough - (bent - Bay * 1.05f).Length()); d = Most(d, bowl, 0.012f);
            }
            if (far > 0.72f) foreach (var (to, n, reach, wide) in rifts)
            {
                float along = MathF.Atan2(way.Dot(to), way.Dot(Wound)); if (along < 0 || along > reach + 0.1f) continue;
                float open = wide * MathF.Pow(Math.Clamp(1 - along / reach, 0, 1), 0.7f), off = MathF.Abs(way.Dot(n) + 0.11f * Wave(p * 2.0f, s + 30) + 0.035f * Wave(p * 6, s + 31)); d = Most(d, Math.Min(open * Soft(0.76f, 1.0f, far) - off, far - 0.76f), 0.02f);
            }
            float core = (p - Heart).Length() - Core * 1.04f; if (core > 0.25f) return Math.Min(d, core); core += 0.025f * Waves(p * 5, 3, s + 32) - 0.060f * Crests(p * 3.1f + Vector3.One, 3, s + 33); return Least(d, core, 0.02f);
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
            float d = p.Length() - 0.985f; if (d < 0.3f) d = Math.Max(d, Math.Max(0.67f - (p - Wound * 0.98f).Length(), 0.55f - (p - Bay * 1.05f).Length())); d = Math.Min(d, (p - Heart).Length() - Core);
            foreach (var k in plates) { float near = (p - k.Middle).Length() - k.Wide - 0.1f; if (near > d) continue; if (near < 0.05f) { var q = k.Back * (p - k.Middle) + k.At * 0.85f; float far = q.Length(); near = Math.Max(Math.Max(far - 0.985f, Skin - far), -9); foreach (var (n, at) in k.Edges) near = Math.Max(near, q.Dot(n) - at * far); } d = Math.Min(d, near); }
            return d;
        }
        (float, float) Own(Vector3 p, Vector3 n)
        {
            float bed = (p - Heart).Length() < Core * 1.20f ? 0 : Math.Clamp((p.Length() - Core) / (1 - Core), 0.14f, 1); foreach (var k in plates) if (Piece(k, p) < 0.02f) { bed = Math.Clamp(((k.Back * (p - k.Middle) + k.At * 0.85f).Length() - Core) / (1 - Core), 0, 1); break; }
            float lit = n.Dot(Cast) < -0.1f ? 0 : 1, t = 0.04f; for (int i = 0; i < 18 && t < 2.4f && lit > 0.02f; i++) { float d = Bulk(p + n * 0.015f + Cast * t); lit = Math.Min(lit, 0.5f + 0.5f * d / (0.06f * t + 0.004f)); t += Math.Clamp(d, 0.035f, 0.5f); }
            return (bed * 0.95f, Math.Clamp(lit, 0, 1));
        }
        return Make(F, new Vector3(1.75f, 2.0f, 1.5f), 1 / fine, 0.22f, 0.03f, Own);
    }

    /// <summary>Puts it into the place. It hangs where the player sees it, however the place lies (<see cref="SpaceSeen.Sky"/>).</summary>
    public static void Lie(Node3D root, SpaceSeen seen, SpaceForm form)
    {
        var skin = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/belt_world") }; skin.Put("grain", SpaceGrain.Of(BodyStuff.Stone)); skin.Put("day", seen.Sky * Day); seen.Dress(skin);
        root.AddChild(seen.Behind(new MeshInstance3D { Mesh = form.Mesh, Transform = new Transform3D(seen.Sky.Scaled(Vector3.One * Radius), seen.Sky * Middle), MaterialOverride = skin, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true, ExtraCullMargin = 2000 }));
        seen.Small.Msaa3D = Viewport.Msaa.Msaa4X; seen.Ball(seen.Sky * Middle, Radius * 0.99f); // no star shines through it; behind it lies nothing else that the big picture draws
    }
}
