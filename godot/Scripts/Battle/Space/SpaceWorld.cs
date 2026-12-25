using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A world right under a field, so large and so near that a baked skin would be a blur (<see cref="SpacePlanet"/> is for the ones far away): a ball asked for along every line of sight by a shader of the place itself, sharp at every
/// height of the camera. The shaders include world_common.gdshaderinc: there it has a map in kilometres round the point that looks up at the field, x to the east, y to the south.
/// </summary>
public static class SpaceWorld
{
    /// <summary>It lies under the field as the player sees it, whichever side he comes from (<see cref="SpaceSeen.Sky"/>). middle: metres from the middle of the field; radius: metres. day: the way to the sun as the world sees it (its night may begin under the field).</summary>
    public static ShaderMaterial Under(Node3D root, SpaceSeen seen, string shader, Vector3 middle, float radius, Vector3 day)
    {
        var m = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader(shader), RenderPriority = -88 }); middle = seen.Sky * middle; var pole = -middle.Normalized(); var x = seen.Sky.X; x = (x - pole * x.Dot(pole)).Normalized();
        m.Put("middle", middle / 1000); m.Put("radius", radius / 1000); m.Put("pole", pole); m.Put("map_x", x); m.Put("map_y", x.Cross(pole)); m.Put("day_from", seen.Sky * day.Normalized());
        m.Put("gas_map", SpaceLook.GasMap); m.Put("grain", SpaceLook.Noise);
        root.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = m, IgnoreOcclusionCulling = true, CustomAabb = new Aabb(Vector3.One * -4e5f, Vector3.One * 8e5f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); seen.Ball?.Invoke(middle, radius); return m;
    }
    /// <summary>A direction: degrees as on a compass, degrees over the horizon.</summary>
    public static Vector3 Way(float from, float up) { float a = Mathf.DegToRad(from), u = Mathf.DegToRad(up); return new Vector3(MathF.Sin(a) * MathF.Cos(u), MathF.Sin(u), -MathF.Cos(a) * MathF.Cos(u)); }
    /// <summary>Where a place on such a world's map lies in the field's own metres. at: kilometres on the map; high: metres over its ground.</summary>
    public static Transform3D On(Vector3 middle, float radius, Vector2 at, float high, float heading)
    {
        var pole = -middle.Normalized(); var x = Vector3.Right; x = (x - pole * x.Dot(pole)).Normalized(); var y = x.Cross(pole); float r = radius / 1000, far = at.Length(), w = far / r; var side = far < 1e-4f ? x : (x * at.X + y * at.Y) / far; var n = pole * MathF.Cos(w) + side * MathF.Sin(w);
        var ahead = (-y * MathF.Cos(Mathf.DegToRad(heading)) + x * MathF.Sin(Mathf.DegToRad(heading))); ahead = (ahead - n * ahead.Dot(n)).Normalized(); return new Transform3D(new Basis(ahead.Cross(n), n, -ahead), middle + n * (radius + high));
    }

    /// <summary>A picture from a function of its place (0 to 1), four channels.</summary>
    public static ImageTexture Paint(int n, Func<float, float, Color> at)
    {
        var d = new byte[n * n * 4]; Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { var c = at((x + 0.5f) / n, (y + 0.5f) / n); int i = (y * n + x) * 4; d[i] = B(c.R); d[i + 1] = B(c.G); d[i + 2] = B(c.B); d[i + 3] = B(c.A); } }); var im = Image.CreateFromData(n, n, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
        static byte B(float v) => (byte)Math.Clamp((int)(v * 255 + 0.5f), 0, 255);
    }

    /// <summary>A piece of works and halls that repeats: straight streets, each block cut in two again and again. r streets, g single lamps, b how busy a block is, alpha roofs in rows.</summary>
    public static ImageTexture Works(int n, int seed)
    {
        var r = SpaceLook.Rng(seed); float R() => (float)r(); var street = new float[n * n]; var lamp = new float[n * n]; var busy = new float[n * n]; var roof = new float[n * n]; int W(int v) => ((v % n) + n) % n;
        void Line(int x0, int y0, int x1, int y1, float bright, float wide)
        {
            bool flat = y0 == y1; int len = flat ? x1 - x0 : y1 - y0, half = (int)MathF.Ceiling(wide * 1.6f); for (int i = 0; i <= len; i++) for (int o = -half; o <= half; o++) { int x = W(flat ? x0 + i : x0 + o), y = W(flat ? y0 + o : y0 + i), k = y * n + x; street[k] = Math.Max(street[k], bright * MathF.Exp(-o * o / (wide * wide))); }
            int step = 5 + (int)(R() * 7); for (int i = step / 2; i < len; i += step) { if (R() < 0.25f) continue; float b = bright * (0.35f + 0.65f * R()); int cx = flat ? x0 + i : x0, cy = flat ? y0 : y0 + i; for (int a = -2; a <= 2; a++) for (int c = -2; c <= 2; c++) { int k = W(cy + a) * n + W(cx + c); lamp[k] = Math.Max(lamp[k], b * MathF.Exp(-(a * a + c * c) / 1.1f)); } }
        }
        void Cut(int x0, int y0, int x1, int y1, int deep, float life)
        {
            int w = x1 - x0, h = y1 - y0; life = Math.Clamp(life + (R() - 0.5f) * 0.5f, 0.05f, 1); if (Math.Min(w, h) < 22 || deep > 3 && R() < 0.14f)
            {
                bool rows = R() < 0.55f, across = w > h; int gap = 4 + (int)(R() * 4); float tone = 0.25f + 0.75f * R(); for (int y = y0 + 3; y < y1 - 2; y++) for (int x = x0 + 3; x < x1 - 2; x++) { int k = W(y) * n + W(x); busy[k] = life; roof[k] = rows ? ((across ? x : y) % gap < gap / 2 ? tone : tone * 0.35f) : tone * 0.6f; }
                if (life > 0.55f && R() < 0.5f) { int cx = (x0 + x1) / 2, cy = (y0 + y1) / 2; for (int a = -5; a <= 5; a++) for (int c = -5; c <= 5; c++) { int k = W(cy + a) * n + W(cx + c); lamp[k] = Math.Max(lamp[k], MathF.Exp(-(a * a + c * c) / 5f)); } } return;
            }
            float f = 0.32f + 0.36f * R(), bright = deep switch { 0 => 1f, 1 => 0.9f, 2 => 0.7f, 3 => 0.5f, 4 => 0.36f, _ => 0.24f } * (0.5f + 0.5f * life), wide = deep < 2 ? 1.9f : deep < 4 ? 1.3f : 0.9f;
            if (w > h * (0.8f + 0.4f * R())) { int c = x0 + (int)(w * f); Line(c, y0, c, y1, bright, wide); Cut(x0, y0, c, y1, deep + 1, life); Cut(c, y0, x1, y1, deep + 1, life); } else { int c = y0 + (int)(h * f); Line(x0, c, x1, c, bright, wide); Cut(x0, y0, x1, c, deep + 1, life); Cut(x0, c, x1, y1, deep + 1, life); }
        }
        Cut(0, 0, n, n, 0, 0.55f); return Paint(n, (u, v) => { int k = (int)(v * n) * n + (int)(u * n); return new Color(street[k], lamp[k], busy[k], roof[k]); });
    }
}
