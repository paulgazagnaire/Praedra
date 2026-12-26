using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Godot;
using PraedraViewer.Battle.Space;

namespace PraedraViewer.Home;

/// <summary>
/// Where you choose your side: the Chair and Tavi Varsk, face to face, as tall as the window, a hard slanted line between them. Blue lies behind the side you play and orange behind the enemy, as everywhere in the game;
/// the sides have no colours of their own. The side under the pointer burns brighter. The two faces are pixel data (art/leaders/two-sides.json, tools/home-screen), never an image file.
/// </summary>
public partial class TwoSides : DotPicture
{
    /// <summary>You play the Collective.</summary>
    public bool Collective;
    /// <summary>The side under the pointer: 0 the Hand, 1 the Collective, -1 neither.</summary>
    public int Over = -1;

    const float Slant = 0.22f; const string File = "res://art/leaders/two-sides.json";
    static Image[] _faces; ShaderMaterial _sides; ColorRect _sheet; float _pick, _hand = 1, _foe = 0.7f;

    /// <summary>Which side lies at a point of the window.</summary>
    public int At(Vector2 point) => point.X < Size.X / 2 + (0.5f - point.Y / Size.Y) * Slant * Size.Y ? 0 : 1;

    static Image Face(Godot.Collections.Dictionary d)
    {
        int w = d["w"].AsInt32(), h = d["h"].AsInt32(); byte[] Open(string what) { using var z = new ZLibStream(new MemoryStream(Convert.FromBase64String(d[what].AsString())), CompressionMode.Decompress); var all = new byte[w * h]; z.ReadExactly(all); return all; }
        var inks = Convert.FromHexString(d["inks"].AsString()); byte[] points = Open("points"), cover = Open("cover"), data = new byte[w * h * 4];
        for (int y = 0; y < h; y++) { int solid = 0; for (int x = 0; x < w; x++) { int i = y * w + x; solid = (solid + cover[i]) & 255; for (int k = 0; k < 3; k++) data[i * 4 + k] = inks[points[i] * 3 + k]; data[i * 4 + 3] = (byte)solid; } }
        var im = Image.CreateFromData(w, h, false, Image.Format.Rgba8, data); im.GenerateMipmaps(); return im;
    }

    protected override bool Alone => true;
    protected override void Prepare()
    {
        if (_faces == null) { var root = Json.ParseString(Godot.FileAccess.GetFileAsString(File)).AsGodotDictionary(); _faces = new[] { "hand", "collective" }.Select(k => Face(root[k].AsGodotDictionary())).ToArray(); } Made(0.4f); _ = SpaceLook.GasMap; Made(0.6f);
    }

    protected override IEnumerable<bool> Build()
    {
        while (!Ready) yield return false;
        World.Disable3D = true; _sides = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Home/two_sides.gdshader") }; _sides.Put("hand", ImageTexture.CreateFromImage(_faces[0])); _sides.Put("foe", ImageTexture.CreateFromImage(_faces[1])); _sides.Put("gas_map", SpaceLook.GasMap); _sides.Put("slant", Slant);
        World.AddChild(_sheet = new ColorRect { Material = _sides }); Paper.Put("contrast", 1.1f); _pick = Collective ? 1 : 0;
    }

    /// <summary>How far over the window's foot the words begin; the two stand in the dark from there down.</summary>
    public const float Words = 262;
    protected override void Fit() { _sheet.Size = Dots; _sides.Put("size", (Vector2)Dots); _sides.Put("fall", new Vector2(Size.Y - Words - 216, Size.Y - Words + 26) / Size.Y); }

    protected override void Move(float seconds)
    {
        float Lit(int side) => (Collective == (side == 1) ? 1 : 0.62f) + (Over == side ? 0.22f : 0); _pick = Mathf.MoveToward(_pick, Collective ? 1 : 0, seconds * 2.2f); _hand = Mathf.MoveToward(_hand, Lit(0), seconds * 2); _foe = Mathf.MoveToward(_foe, Lit(1), seconds * 2);
        _sides.Put("now", Clock); _sides.Put("pick", _pick); _sides.Put("lit_hand", _hand); _sides.Put("lit_foe", _foe);
    }
}
