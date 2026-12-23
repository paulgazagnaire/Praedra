using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The thin glowing lines that lie flat on the field, and the names that curve along them (check L22). Blue is you, orange the enemy.</summary>
public partial class SpaceLines : Node3D
{
    readonly List<(Node3D ring, Node3D ship)> _rings = new(); readonly List<(Node3D word, Node3D ship)> _words = new();
    readonly List<ShaderMaterial> _mats = new();

    /// <summary>The ring round a ship: four broken quarters, one for each side of the hull; for a big ship a thick piece shows the side that fires.</summary>
    public void Ship(Node3D ship, string name, bool you, float radius, float strength, bool thick)
    {
        var c = you ? SpaceLook.You : SpaceLook.Foe;
        Add(ship, radius, c * strength, 3.0f, true, 0); if (thick) Add(ship, radius * 1.068f, c * strength * 0.9f, 5.8f, false, 1);
        var pale = c * 0.75f + Vector3.One * 0.28f;
        float line = (2.0f + radius / SpaceLook.Unit * 0.07f) * SpaceLook.Unit; Word(ship, name.ToUpperInvariant(), radius * 1.1f + 47 + line * 0.45f, 0.12f, new Vector3(Math.Min(1, pale.X), Math.Min(1, pale.Y), Math.Min(1, pale.Z)), line, true);
    }

    /// <summary>A labelled circle: how far a kind of gun reaches (check K2).</summary>
    public void Reach(Node3D ship, string word, bool you, float radius)
    {
        var c = you ? SpaceLook.You : SpaceLook.Foe;
        Add(ship, radius, c * 0.34f, 1.7f, false, 2); Word(ship, word, radius + 105, 0.21f, c, 118, false);
    }

    // kind: 0 quarters, 1 a thick arc ahead, 2 whole
    void Add(Node3D ship, float r, Vector3 colour, float px, bool quarters, int kind)
    {
        const int N = 192; var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>();
        for (int i = 0; i <= N; i++)
        {
            float a = Mathf.Tau * i / N; var d = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));
            v.Add(d * r); v.Add(d * r); n.Add(d); n.Add(d); uv.Add(new Vector2(-1, px)); uv.Add(new Vector2(1, px));
            if (i == N) break; float mid = (i + 0.5f) / N;
            if (kind == 0) { float q = Mathf.PosMod(mid * 4 + 0.5f, 1); if (q < 0.03f || q > 0.97f) continue; } // gaps at the four corners
            if (kind == 1 && Math.Abs(Mathf.PosMod(mid + 0.5f, 1) - 0.5f) > 0.105f) continue;
            int k = i * 2; ix.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = n.ToArray(); arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arrays[(int)Mesh.ArrayType.Index] = ix.ToArray();
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        var mat = new ShaderMaterial { Shader = SpaceLook.Shader("space_line"), RenderPriority = 5 }; mat.SetShaderParameter("colour", colour); m.SurfaceSetMaterial(0, mat); _mats.Add(mat);
        var mi = new MeshInstance3D { Mesh = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 200 }; AddChild(mi); _rings.Add((mi, ship));
    }

    /// <summary>A word laid flat along a circle around the ship, bent with it (scene.js "label"). It stays on the camera's side of the circle (near) or on the far one;
    /// off: radians to the left of the middle. r and height in metres; the height is that of the line, a little more than that of the letters.</summary>
    void Word(Node3D ship, string text, float r, float off, Vector3 c, float height, bool near)
    {
        var tex = Letters(text); float wide = height * tex.GetWidth() / tex.GetHeight() / r; const int N = 40; var v = new Vector3[N * 2 + 2]; var uv = new Vector2[N * 2 + 2]; var ix = new List<int>();
        for (int i = 0; i <= N; i++)
        {
            float x = i / (float)N, a = (x - 0.5f) * wide + (near ? -off : off);
            for (int k = 0; k < 2; k++)
            {
                float up = 0.5f - k, rr = near ? r - up * height : r + up * height; v[i * 2 + k] = near ? new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * rr : new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)) * rr; uv[i * 2 + k] = new Vector2(x, k);
            }
            if (i < N) { int k = i * 2; ix.AddRange(new[] { k, k + 2, k + 3, k, k + 3, k + 1 }); }
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = v; arrays[(int)Mesh.ArrayType.TexUV] = uv; arrays[(int)Mesh.ArrayType.Index] = ix.ToArray();
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays); var mat = new ShaderMaterial { Shader = SpaceLook.Shader("space_word"), RenderPriority = 12 }; mat.SetShaderParameter("word", tex); mat.SetShaderParameter("colour", c); m.SurfaceSetMaterial(0, mat);
        var mi = new MeshInstance3D { Mesh = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(mi); _words.Add((mi, ship));
    }

    /// <summary>A word in the game's own letters as a picture with smaller copies of itself, so that it stays clean when it is small on the screen.</summary>
    static ImageTexture Letters(string text)
    {
        const int Px = 64, High = 80; var size = new Vector2I(Px, 0); var im = Image.CreateEmpty(Px * text.Length + 16, High, false, Image.Format.Rgba8); float at = 4;
        if (Ui.OperatorBold is FontFile f)
        {
            float up = f.GetAscent(Px), down = f.GetDescent(Px), line = High / 2f + (up - down) / 2;
            foreach (char ch in text)
            {
                int g = f.GetGlyphIndex(Px, ch, 0); f.RenderGlyph(0, size, g); int page = f.GetGlyphTextureIdx(0, size, g);
                if (page >= 0) { var sheet = f.GetTextureImage(0, size, page); var rect = f.GetGlyphUVRect(0, size, g); var o = f.GetGlyphOffset(0, size, g); sheet.Convert(Image.Format.Rgba8); im.BlendRect(sheet, new Rect2I((Vector2I)rect.Position, (Vector2I)rect.Size), new Vector2I((int)(at + o.X), (int)(line + o.Y))); }
                at += f.GetCharSize(ch, Px).X;
            }
        }
        var cut = Image.CreateEmpty((int)at + 4, High, false, Image.Format.R8); for (int y = 0; y < High; y++) for (int x = 0; x < cut.GetWidth(); x++) cut.SetPixel(x, y, new Color(im.GetPixel(x, y).A, 0, 0));
        cut.GenerateMipmaps(); return ImageTexture.CreateFromImage(cut);
    }

    /// <summary>Follows the ships and turns the names towards the camera. scale: screen pixels in one pixel of a picture 1,920 wide.</summary>
    public void Follow(float cameraYaw, float scale)
    {
        foreach (var (ring, ship) in _rings) { ring.Position = ship.Position with { Y = 0 }; ring.Rotation = new Vector3(0, ship.Rotation.Y, 0); ring.Visible = ship.Visible; }
        foreach (var (word, ship) in _words) { word.Position = ship.Position with { Y = 0 }; word.Rotation = new Vector3(0, cameraYaw, 0); word.Visible = ship.Visible; }
        foreach (var m in _mats) m.SetShaderParameter("screen_scale", scale);
    }
}
