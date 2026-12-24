using System;
using System.Collections.Generic;
using Godot;
using PraedraViewer.Battle;

namespace PraedraViewer;

/// <summary>
/// The illustration of a ship or fighter class, drawn by the game itself (Paul 2026-12-15: "a dithered image for each ... the Bow 3/4
/// view"; and on picture files: "The rule still stand", so no image is stored). The class's own battle model (art/ships, written from
/// the Ship Designer's hull code) is drawn once, off screen, from the design canvas's "Bow 3/4" camera with the ship dither on, at the
/// exact pixel size it will be shown at, and kept as a texture. A class with no model (today only the harvester) has no illustration and
/// keeps its pixel icon. Screens only.
/// </summary>
public static class ShipPortrait
{
    // The design canvas's "Bow 3/4" view (logic.js setView 'bow': theta 0.5, phi 1.25; camera field of view 26 degrees), turned into the
    // game's axes (bow -Z, up +Y, starboard +X): the direction from the ship to the camera.
    const float Theta = 0.5f, Phi = 1.25f, FovDeg = 26f;
    static readonly Vector3 ToCamera = new Vector3(Mathf.Sin(Phi) * Mathf.Cos(Theta), Mathf.Cos(Phi), -Mathf.Sin(Phi) * Mathf.Sin(Theta)).Normalized();
    // The canvas's lights in the game's axes (logic.js ditherMat uKey (60,120,80), uRim (-80,-30,-90), bow +X there).
    static readonly Vector3 Key = new Vector3(80, 120, -60).Normalized(), Rim = new Vector3(-90, -30, 80).Normalized();
    // How much of the picture the ship may fill, across and down.
    const float FillX = 0.88f, FillY = 0.80f;
    // One dither dot = 3 screen pixels (Paul 2026-12-15, picked over the map's 2: at card size 2 barely reads as dither).
    // A small card (the Fleet window's 136 x 80) keeps 2: at 3 a ship that small turns to mush.
    const float DotPx = 3f, SmallDotPx = 2f;
    const int SmallBox = 200;
    /// <summary>The tile under an illustration while it is being drawn, and the light added to the space behind the ship: lighter than the
    /// other picture tiles, so the Hand's dark hulls stand off it (Paul 2026-12-15).</summary>
    public static readonly Color Tile = new("1a2133");
    // Behind every ship: a piece of the map's own galaxy (GalaxyBackdrop.gdshader with the look of galaxy-backdrop.json; Paul 2026-12-15:
    // "the flat background color is so ... boring ... You already have the code to generate the galaxy background. Re-use it"), a
    // different piece for each class, still (no movement), dithered with the illustration's own dot. SpaceSpan: how much of the disc's
    // radius the picture's width shows. SpaceGain: the galaxy's light is kept dim on the map; here it is the picture, so it is raised.
    const float SpaceSpan = 0.42f, SpaceGain = 0.5f;
    static GalaxyLook _look;
    static ImageTexture _flatDensity;
    const int Keep = 96; // pictures kept ready (every class at two box sizes and more); older ones are drawn again when next shown

    static readonly Dictionary<(string Cls, int W, int H), ImageTexture> _made = new();
    static readonly Queue<(string, int, int)> _order = new();
    static readonly Dictionary<float, ShaderMaterial> _hulls = new();

    /// <summary>Does this class have a model to draw an illustration from?</summary>
    public static bool Has(string cls) => cls != null && ShipModels.Find(cls) is { StandIn: false, Model: not null };

    /// <summary>The hull material of illustrations: the battle's ship shader with the dither on and the design canvas's lights.</summary>
    static ShaderMaterial Hull(float dot)
    {
        if (_hulls.TryGetValue(dot, out var m)) return m;
        m = new ShaderMaterial { Shader = ShipModels.HullMaterial.Shader };
        m.SetShaderParameter("dither", true);
        m.SetShaderParameter("dot_px", dot);
        m.SetShaderParameter("key_dir", Key);
        m.SetShaderParameter("rim_dir", Rim);
        return _hulls[dot] = m;
    }

    /// <summary>
    /// The illustration of a class for a box of <paramref name="box"/> (in the game's own units), or null when the class has no model.
    /// The texture comes back at once and is empty for the first frame; the ship appears on it as soon as it has been drawn. It has as
    /// many pixels as the box has on the screen, so every dither dot lands on whole screen pixels: show it with <see cref="Rect"/>.
    /// </summary>
    public static Texture2D For(string cls, Vector2I box)
    {
        if (!Has(cls) || box.X < 8 || box.Y < 8) return null;
        if (Engine.GetMainLoop() is not SceneTree tree) return null;
        // the window's pixels per game unit (stretch mode canvas_items; 2 on a Retina screen, under 1 in a window smaller than the base size)
        float scale = Math.Max(0.25f, tree.Root.GetStretchTransform().Scale.X);
        int w = Mathf.RoundToInt(box.X * scale), h = Mathf.RoundToInt(box.Y * scale);
        var key = (cls, w, h);
        if (_made.TryGetValue(key, out var have)) return have;

        var blank = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        var tex = ImageTexture.CreateFromImage(blank);
        _made[key] = tex; _order.Enqueue(key);
        while (_order.Count > Keep) _made.Remove(_order.Dequeue()); // a picture still on screen lives on until its box goes
        Draw(tree, cls, w, h, tex, box.X < SmallBox ? SmallDotPx : DotPx);
        return tex;
    }

    /// <summary>A box showing an illustration pixel for pixel, on the dark tile every unit picture stands on.</summary>
    public static Control Rect(Texture2D tex, Vector2 box)
    {
        var tile = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = box };
        tile.AddThemeStyleboxOverride("panel", Look.Box(Tile));
        var pic = new TextureRect
        {
            Texture = tex, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        pic.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        tile.AddChild(pic);
        return tile;
    }

    /// <summary>A hover card for one ship or squadron: its illustration (380 x 213) over the card's own words, or null with no model.</summary>
    public static Control Card(string cls, string text)
    {
        const int w = 380, h = w * 9 / 16;
        if (For(cls, new Vector2I(w, h)) is not Texture2D tex) return null;
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 8);
        v.AddChild(Rect(tex, new Vector2(w, h)));
        if (!string.IsNullOrEmpty(text))
        {
            var words = Look.Words(text, 12, Look.Text); // the game's hover words, not the default font
            words.AutowrapMode = TextServer.AutowrapMode.WordSmart; words.CustomMinimumSize = new Vector2(w, 0);
            v.AddChild(words);
        }
        return v;
    }

    /// <summary>Where the camera stands and what it looks at so the whole ship fills the picture: (camera position, target, bounding radius).</summary>
    public static (Vector3 Eye, Vector3 Target, float Radius) Frame(IReadOnlyList<Vector3> points, float aspect)
    {
        // the camera's own axes for this view direction
        var back = ToCamera; var right = Vector3.Up.Cross(back).Normalized(); var up = back.Cross(right);
        float ty = Mathf.Tan(Mathf.DegToRad(FovDeg / 2)), tx = ty * aspect;
        var mid = Vector3.Zero; float radius = 0;
        foreach (var p in points) radius = Math.Max(radius, p.Length());
        if (radius <= 0) return (back, Vector3.Zero, 1);
        float dist = radius / ty;
        // a perspective view has no closed answer: measure what the ship covers, re-centre and step in or out, a few times
        for (int pass = 0; pass < 6; pass++)
        {
            var eye = mid + back * dist;
            float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
            foreach (var p in points)
            {
                var d = p - eye; float depth = -d.Dot(back);
                if (depth <= 1e-3f) continue;
                float x = d.Dot(right) / (depth * tx), y = d.Dot(up) / (depth * ty);
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
            }
            mid += right * ((x0 + x1) / 2 * tx * dist) + up * ((y0 + y1) / 2 * ty * dist);
            float fill = Math.Max((x1 - x0) / 2 / FillX, (y1 - y0) / 2 / FillY);
            if (fill > 1e-4f) dist *= fill;
        }
        return (mid + back * dist, mid, radius);
    }

    /// <summary>The ship over its piece of space. The space is lifted by <see cref="Tile"/> so no hull is darker than what is behind it.</summary>
    static Image Compose(Image ship, Image back, int w, int h, int d)
    {
        var o = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        o.Fill(Tile);
        if (back != null && !back.IsEmpty() && back.GetWidth() * d >= w && back.GetHeight() * d >= h)
        {
            if (back.GetFormat() != Image.Format.Rgba8) back.Convert(Image.Format.Rgba8);
            back.Resize(back.GetWidth() * d, back.GetHeight() * d, Image.Interpolation.Nearest);
            byte[] b = back.GetData(), t = o.GetData();
            int bwid = back.GetWidth();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int bi = (y * bwid + x) * 4, ti = (y * w + x) * 4;
                    for (int c = 0; c < 3; c++) t[ti + c] = (byte)Math.Min(255, t[ti + c] + (int)(b[bi + c] * SpaceGain));
                }
            o = Image.CreateFromData(w, h, false, Image.Format.Rgba8, t);
        }
        o.BlendRect(ship, new Rect2I(0, 0, w, h), Vector2I.Zero);
        return o;
    }

    /// <summary>The galaxy shader set to show one class's own piece of the disc, still, one buffer pixel per dot.</summary>
    static ShaderMaterial SpaceMaterial(string cls, int bw, int bh)
    {
        _look ??= GalaxyLook.Load();
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/GalaxyBackdrop.gdshader") };
        GalaxyBackdrop.ApplyLook(m, _look);
        _flatDensity ??= ImageTexture.CreateFromImage(Image.CreateFromData(1, 1, false, Image.Format.L8, new byte[] { 128 })); // no map here: evenly crowded
        m.SetShaderParameter("density", _flatDensity);
        // where in the disc: from the class's name, so a class always has the same sky and two classes rarely share one
        uint hsh = 2166136261; foreach (char ch in cls) hsh = (hsh ^ ch) * 16777619;
        float ang = (hsh & 0xffff) / 65535f * Mathf.Tau, rad = 0.22f + ((hsh >> 16) & 0xff) / 255f * 0.5f;
        float R = GalaxyBackdrop.DiscRadius;
        m.SetShaderParameter("galaxy_center", Vector2.Zero);
        m.SetShaderParameter("galaxy_radius", R);
        m.SetShaderParameter("view_size", new Vector2(bw, bh));
        m.SetShaderParameter("view_center", new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad * R);
        m.SetShaderParameter("px_per_unit", bw / (SpaceSpan * R));
        m.SetShaderParameter("pixel_scale", 1f);
        m.SetShaderParameter("buffer_px", new Vector2(bw, bh));
        m.SetShaderParameter("time", 0f);
        m.SetShaderParameter("move", Vector4.Zero);
        m.SetShaderParameter("glitch_a", new Vector4(0f, 8f, 0.3f, 8f)); // no glitch tiles: they would fight the ship for the eye
        return m;
    }

    /// <summary>A picture in linear light turned into the screen's colours, 8 bits each.</summary>
    static Image ToScreen(Image linear)
    {
        if (linear.GetFormat() != Image.Format.Rgbaf) linear.Convert(Image.Format.Rgbaf);
        byte[] raw = linear.GetData(), o = new byte[raw.Length / 4];
        var v = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(raw);
        for (int i = 0; i < o.Length; i++)
        {
            float c = Math.Clamp(v[i], 0f, 1f);
            if (i % 4 != 3) c = c <= 0.0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1 / 2.4f) - 0.055f; // the fourth is how solid the dot is
            o[i] = (byte)(c * 255f); // rounded down: closest to what Compatibility draws
        }
        return Image.CreateFromData(linear.GetWidth(), linear.GetHeight(), false, Image.Format.Rgba8, o);
    }

    static async void Draw(SceneTree tree, string cls, int w, int h, ImageTexture into, float dot)
    {
        try { await DrawNow(tree, cls, w, h, into, dot); }
        catch (Exception e) { _made.Remove((cls, w, h)); GD.PushError("Ship illustration of " + cls + " failed: " + e); } // not kept empty: the next card tries again
    }

    static async System.Threading.Tasks.Task DrawNow(SceneTree tree, string cls, int w, int h, ImageTexture into, float dot)
    {
        var model = ShipModels.Get(cls);
        if (model == null) return;
        var port = new SubViewport
        {
            Size = new Vector2I(w, h), OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Disabled, // hard edges: a dither has no half tones
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false, GuiDisableInput = true,
        };
        // Mobile draws 3D in 10 bits of linear light, too coarse for a dark hull (its shadows came out up to 6 of 255 too light): ask for the finer
        // buffer. The picture then comes back in linear light. Compatibility draws in the screen's own colours and needs none of this.
        port.UseHdr2D = RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility";
        SubViewport space = null;
        try
        {
            var ship = ShipModels.Spawn(cls, far: false);
            var points = new List<Vector3>();
            foreach (var child in ship.GetChildren())
            {
                if (child is not MeshInstance3D mi || mi.Mesh == null) continue;
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                    if (mi.Mesh.SurfaceGetMaterial(s) == ShipModels.HullMaterial) mi.SetSurfaceOverrideMaterial(s, Hull(dot));
                // each surface's own corners (shared ones once), not a copy of every triangle
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                    foreach (var p in mi.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array()) points.Add(mi.Transform * p);
            }
            port.AddChild(ship);
            // the space behind: one buffer pixel per dither dot, as the map draws it
            int d = Math.Max(1, Mathf.RoundToInt(dot)), bw = (w + d - 1) / d, bh = (h + d - 1) / d;
            space = new SubViewport { Size = new Vector2I(bw, bh), Disable3D = true, TransparentBg = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, GuiDisableInput = true };
            space.AddChild(new ColorRect { Material = SpaceMaterial(cls, bw, bh), Size = new Vector2(bw, bh), MouseFilter = Control.MouseFilterEnum.Ignore });
            tree.Root.CallDeferred(Node.MethodName.AddChild, space);
            var (eye, target, radius) = Frame(points, (float)w / h);
            float dist = eye.DistanceTo(target);
            var cam = new Camera3D { Fov = FovDeg, Near = Math.Max(dist - radius * 2.2f, dist * 0.02f), Far = dist + radius * 2.2f, Current = true };
            port.AddChild(cam);
            cam.LookAtFromPosition(eye, target, Vector3.Up);
            tree.Root.CallDeferred(Node.MethodName.AddChild, port); // deferred: the picture may be asked for while the tree is being built
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            // two drawn frames: the first may already have been on its way when the picture was asked for
            await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (GodotObject.IsInstanceValid(port))
            {
                var img = port.GetTexture()?.GetImage(); // null with no screen (headless test runs): the picture stays empty
                var back = GodotObject.IsInstanceValid(space) ? space.GetTexture()?.GetImage() : null;
                if (img != null && !img.IsEmpty() && img.GetWidth() == w && img.GetHeight() == h)
                {
                    if (port.UseHdr2D) img = ToScreen(img);
                    if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
                    into.Update(Compose(img, back, w, h, d));
                }
            }
        }
        finally
        {
            // whatever happened above, neither buffer may stay in the tree: it would be drawn every frame for the rest of the session
            if (GodotObject.IsInstanceValid(port)) port.QueueFree();
            if (space != null && GodotObject.IsInstanceValid(space)) space.QueueFree();
        }
    }
}

/// <summary>A card whose hover shows its class's illustration over its usual words (the Fleet window's ships and squadrons). Screens only.</summary>
public partial class ShipHoverCard : PanelContainer
{
    public string Cls;
    public override Control _MakeCustomTooltip(string forText) => ShipPortrait.Card(Cls, forText);
}
