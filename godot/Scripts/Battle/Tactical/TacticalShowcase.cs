using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Praedra.Core.TacticalBattle;

namespace PraedraViewer.Battle;

/// <summary>
/// Review pictures without a battle (the Admiral's review of step 1): `-- --battle-scene overhang OUT_DIR` puts two Mandates and two Arks on
/// neighbouring tiles, bow to stern and side by side, at true size (hulls are never rescaled to fit a tile); `-- --battle-scene fighters OUT_DIR`
/// shows squadrons drawn at 1x, 3x and 6x their true size beside a Mandate, at the battle's opening zoom and a closer one. Same grid, slant and
/// models as the battle screen. Screens only; nothing here is a rule.
/// </summary>
public partial class TacticalShowcase : Control
{
    public string Kind = "overhang";
    public string OutDir = "user://battle-scenes";

    Node3D _world;
    Camera3D _cam;
    readonly List<(Vector3 at, string text, Color c)> _labels = new();
    TacticalOverlay _overlay;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _world = new Node3D();
        AddChild(_world);
        _world.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("06070a") } });
        _cam = new Camera3D { Fov = 40, Near = 5, Far = 400000, Current = true };
        _world.AddChild(_cam);
        _overlay = new TacticalOverlay { Paint = Paint };
        AddChild(_overlay);
        Grid(9, 4);
        if (Kind == "fighters") Fighters(); else Overhang();
        _ = Run();
    }

    void Grid(int halfX, int halfY)
    {
        var im = new ImmediateMesh();
        im.SurfaceBegin(Mesh.PrimitiveType.Lines, TacticalLook.Lines);
        for (int x = -halfX; x <= halfX; x++) for (int y = -halfY; y <= halfY; y++) TacticalLook.TileOutline(im, TacticalLook.World(new Tile(x, y)), new Color(1, 1, 1, 0.05f));
        im.SurfaceEnd();
        _world.AddChild(new MeshInstance3D { Mesh = im });
    }

    void Ship(string cls, Tile t, int facing, Color side)
    {
        var n = ShipModels.Spawn(cls, far: true);
        n.Position = TacticalLook.World(t);
        n.Rotation = new Vector3(0, TacticalLook.Yaw(facing), 0);
        _world.AddChild(n);
        var im = new ImmediateMesh();
        im.SurfaceBegin(Mesh.PrimitiveType.Lines, TacticalLook.Lines);
        TacticalLook.TileOutline(im, TacticalLook.World(t), new Color(side, 0.5f), 1f, 3f);
        im.SurfaceEnd();
        _world.AddChild(new MeshInstance3D { Mesh = im });
    }

    void Overhang()
    {
        // bow to stern: one tile ahead of the other along the facing (north); side by side: neighbours across it
        Ship("Mandate", new Tile(-6, 1), 0, TacticalLook.You); Ship("Mandate", new Tile(-6, 0), 0, TacticalLook.You);
        Ship("Mandate", new Tile(-4, 1), 0, TacticalLook.You); Ship("Mandate", new Tile(-3, 1), 0, TacticalLook.You);
        Ship("Ark", new Tile(1, 1), 0, TacticalLook.Enemy); Ship("Ark", new Tile(1, 0), 0, TacticalLook.Enemy);
        Ship("Ark", new Tile(3, 1), 0, TacticalLook.Enemy); Ship("Ark", new Tile(4, 1), 0, TacticalLook.Enemy);
        // and diagonal neighbours, the tightest a broadside line gets
        Ship("Ark", new Tile(6, 1), 1, TacticalLook.Enemy); Ship("Ark", new Tile(7, 0), 1, TacticalLook.Enemy);
        _labels.Add((TacticalLook.World(-6, 2.2f), "Mandate bow to stern", TacticalLook.You));
        _labels.Add((TacticalLook.World(-3.5f, 2.2f), "Mandate side by side", TacticalLook.You));
        _labels.Add((TacticalLook.World(1, 2.2f), "Ark bow to stern", TacticalLook.Enemy));
        _labels.Add((TacticalLook.World(3.5f, 2.2f), "Ark side by side", TacticalLook.Enemy));
        _labels.Add((TacticalLook.World(6.5f, 2.2f), "Ark diagonal", TacticalLook.Enemy));
    }

    void Fighters()
    {
        Ship("Mandate", new Tile(-2, 0), 2, TacticalLook.You);
        float[] scales = { 1, 3, 6 };
        for (int i = 0; i < 3; i++)
        {
            Squadron("Gleaner", new Tile(i * 2, 0), scales[i], 2);
            Squadron("Fang", new Tile(i * 2, -2), scales[i], 6);
            _labels.Add((TacticalLook.World(i * 2, 1.0f), $"{scales[i]:0}x", Colors.White));
        }
        _labels.Add((TacticalLook.World(-2, 1.0f), "Mandate (1,070 m)", TacticalLook.You));
        _labels.Add((TacticalLook.World(-2, -1.6f), "Hand: Gleaner squadrons (8 m craft). Collective: Fang squadrons (10.6 m), 12 craft each", Colors.White));
    }

    /// <summary>A squadron: 12 craft in three loose fours, drawn <paramref name="scale"/> times true size.</summary>
    void Squadron(string cls, Tile t, float scale, int facing)
    {
        var m = ShipModels.Get(cls);
        if (m == null) return;
        var c = TacticalLook.World(t);
        var f = TacticalLook.FacingVector(facing).Normalized();
        var side = new Vector3(-f.Z, 0, f.X);
        // three fours in a loose wedge, 110 m apart whatever the drawing scale: a squadron keeps its true spread inside its tile
        const float gap = 110f;
        for (int g = 0; g < 3; g++)
            for (int k = 0; k < 4; k++)
            {
                var lead = c + side * ((g - 1) * gap * 2.4f) - f * (Math.Abs(g - 1) * gap * 1.2f);
                var off = k == 0 ? Vector3.Zero : side * ((k % 2 == 0 ? 1 : -1) * gap * 0.6f * ((k + 1) / 2)) - f * (gap * 0.7f * ((k + 1) / 2) + (k == 3 ? gap * 0.7f : 0));
                var mi = new MeshInstance3D { Mesh = m.Far.Length > 0 ? m.Far[0] : m.Mesh, Position = lead + off + Vector3.Up * (g * 30), Scale = Vector3.One * scale, Rotation = new Vector3(0, TacticalLook.Yaw(facing), 0) };
                _world.AddChild(mi);
            }
        var im = new ImmediateMesh();
        im.SurfaceBegin(Mesh.PrimitiveType.Lines, TacticalLook.Lines);
        TacticalLook.TileOutline(im, c, new Color(cls == "Fang" ? TacticalLook.Enemy : TacticalLook.You, 0.5f), 1f, 3f);
        im.SurfaceEnd();
        _world.AddChild(new MeshInstance3D { Mesh = im });
    }

    void Aim(Vector3 pivot, float dist, float yaw = 0)
    {
        float p = Mathf.DegToRad(TacticalScreen.Pitch);
        _cam.Position = pivot + new Vector3(Mathf.Sin(yaw) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(yaw) * Mathf.Cos(p)) * dist;
        _cam.LookAt(pivot, Vector3.Up);
        _overlay.QueueRedraw();
    }

    void Paint(CanvasItem ci)
    {
        var font = Ui.WinFace ?? ThemeDB.FallbackFont;
        foreach (var (at, text, c) in _labels)
        {
            if (_cam.IsPositionBehind(at)) continue;
            var p = _cam.UnprojectPosition(at);
            float w = font.GetStringSize(text, HorizontalAlignment.Left, -1, 16).X;
            ci.DrawStringOutline(font, p - new Vector2(w / 2, 0), text, HorizontalAlignment.Left, -1, 16, 4, new Color(0, 0, 0, 0.9f));
            ci.DrawString(font, p - new Vector2(w / 2, 0), text, HorizontalAlignment.Left, -1, 16, c);
        }
        ci.DrawString(font, new Vector2(16, 28), Kind == "fighters" ? $"Fighter scale, slant {_pitchShown:0}°, camera {_cam.Position.DistanceTo(_pivot) / 1000:0.#} km" : $"Hull overhang on 1,000 m tiles (true size), slant {_pitchShown:0}°", HorizontalAlignment.Left, -1, 18, Look.Text);
    }

    Vector3 _pivot;
    float _pitchShown = 55;

    async System.Threading.Tasks.Task Shot(string file, Vector3 pivot, float dist, float yaw = 0, float pitch = -1)
    {
        _pivot = pivot;
        float keep = TacticalScreen.Pitch;
        if (pitch > 0) TacticalScreen.Pitch = pitch;
        _pitchShown = TacticalScreen.Pitch;
        Aim(pivot, dist, yaw);
        TacticalScreen.Pitch = keep;
        for (int i = 0; i < 20; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        string dir = ProjectSettings.GlobalizePath(OutDir);
        Directory.CreateDirectory(dir);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir, file));
        GD.Print($"picture {file}");
    }

    async System.Threading.Tasks.Task Run()
    {
        if (Kind == "fighters")
        {
            await Shot("fighters-1x-3x-6x-opening-zoom.png", TacticalLook.World(1, -1), 31500);
            await Shot("fighters-1x-3x-6x-play-zoom.png", TacticalLook.World(1, -1), 9000);
            await Shot("fighters-1x-3x-6x-close.png", TacticalLook.World(2, -1), 4000);
        }
        else
        {
            await Shot("overhang-wide.png", TacticalLook.World(0.5f, 0.6f), 13000);
            await Shot("overhang-mandates-close.png", TacticalLook.World(-4.5f, 0.6f), 5200);
            await Shot("overhang-arks-close.png", TacticalLook.World(4, 0.6f), 6500);
            await Shot("overhang-from-above.png", TacticalLook.World(0.5f, 0.6f), 11000, 0, 89.5f);
        }
        GetTree().Quit();
    }
}
