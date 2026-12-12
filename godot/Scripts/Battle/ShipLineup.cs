using System;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle;

/// <summary>
/// Every ship model of one group side by side at true relative size, each with its name, so a reviewer can check the models
/// against the designs (tactical battle, step 1). `-- --ship-lineup FILE.png hand|collective|fighters|all [--dither]`.
/// Ships stand bow up the screen (north), in a row ordered by length; the octagon tile (1,000 m) is drawn under them for scale.
/// </summary>
public partial class ShipLineup : Control
{
    public string Group = "hand";
    public string ShotPath;
    public bool Dither;
    /// <summary>0 = full models; 1 or 2 = show every ship as its lower-detail version for far views (`--far 1`), to check them.</summary>
    public int Far;

    Camera3D _cam;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var world = new Node3D();
        AddChild(world);
        world.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("10141e"), TonemapMode = Godot.Environment.ToneMapper.Linear } });
        ShipModels.HullMaterial.SetShaderParameter("dither", Dither);

        if (Group.StartsWith("gallery")) { Gallery(world, Group[Math.Min(Group.Length, 8)..]); Shoot(); return; }
        bool fighters = Group == "fighters";
        var list = ShipModels.Entries.Where(e => !e.StandIn && (fighters ? e.Kind == "fighter" : e.Kind == "capital")
            && (Group is "all" or "fighters" || string.Equals(e.Side, Group, StringComparison.OrdinalIgnoreCase))).ToList();
        var models = list.Select(e => (e, size: ShipModels.Get(e.Class)?.Size ?? ShipModels.StandInSize(e.Class)))
            .OrderByDescending(x => x.size.Z).ToList();
        float gap = fighters ? 8 : 160, maxLen = models.Count == 0 ? 1 : models.Max(m => m.size.Z);
        float width = models.Sum(m => m.size.X) + gap * Math.Max(0, models.Count - 1);
        float lead = fighters ? 0 : 1600;             // room for the scale tile at the left
        // an orthographic camera, so every ship is drawn at the same metres per pixel wherever it stands in the row
        float pitch = Mathf.DegToRad(60);
        var view = GetViewportRect().Size;
        float span = Math.Max(maxLen * Mathf.Sin(pitch) * 1.5f, (width + lead) * 1.08f / (view.X / view.Y)); // ortho Size = the visible height
        float px = span / view.Y;                     // metres per screen pixel
        var mid = new Vector3((width - lead) / 2, 0, 0);
        _cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = span, Near = 1, Far = 400000, Current = true };
        world.AddChild(_cam);
        _cam.Position = mid + new Vector3(0, Mathf.Sin(pitch), Mathf.Cos(pitch)) * (maxLen * 4 + 1000);
        _cam.LookAt(mid, Vector3.Up);
        if (!fighters) world.AddChild(Tile(new Vector3(-lead / 2, 0, 0)));

        float x = 0; int nth = 0;
        foreach (var (e, size) in models)
        {
            x += size.X / 2;
            var n = Spawn(e.Class);
            n.Position = new Vector3(x, 0, 0);
            world.AddChild(n);
            string tag = e.StandIn ? "" : "\n" + Math.Round(e.LengthM) + " m" + (e.Flag != null ? "\nlore " + e.LoreLengthM : "");
            world.AddChild(new Label3D
            {
                Text = e.Class + tag, Position = new Vector3(x, 0, size.Z / 2 + (14 + (nth++ % 2) * 52) * px), RotationDegrees = new Vector3(-90, 0, 0),
                PixelSize = px, FontSize = 16, Modulate = e.Flag != null ? new Color("f0c05a") : Look.Text,
                VerticalAlignment = VerticalAlignment.Top, OutlineSize = 0, Font = Ui.WinFace, TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            });
            x += size.X / 2 + gap;
        }

        var title = Ui.Label((Group == "fighters" ? "Fighters and drones" : Group == "hand" ? "The Hand's ships" : Group == "collective" ? "The Collective's ships" : "All ships")
            + " at true relative size" + (fighters ? "" : "; the octagon at left is one battle tile, 1,000 m") + ". Amber = length more than 15% off the lore table. The harvester has no model (stand-in).", null, Look.Text, 16);
        title.Position = new Vector2(16, 12);
        title.AutowrapMode = TextServer.AutowrapMode.Off;
        AddChild(title);
        Shoot();
    }

    void Shoot()
    {
        if (ShotPath != null)
        {
            var t = GetTree().CreateTimer(1.0);
            t.Timeout += () => { GetViewport().GetTexture().GetImage().SavePng(ShotPath); GD.Print("Saved screenshot " + ShotPath); GetTree().Quit(); };
        }
    }

    /// <summary>Every model of a side (hand, collective, fighters) in its own cell, each scaled to fit: for checking shapes, not sizes.</summary>
    void Gallery(Node3D world, string which)
    {
        var list = ShipModels.Entries.Where(e => which == "fighters" ? e.Kind == "fighter" : e.Kind == "capital" && string.Equals(e.Side, which, StringComparison.OrdinalIgnoreCase)).ToList();
        int cols = list.Count <= 8 ? 4 : 5, rows = (list.Count + cols - 1) / cols;
        const float cell = 1000;
        var view = GetViewportRect().Size;
        float pitch = Mathf.DegToRad(55);
        float span = Math.Max(rows * cell * 1.08f, cols * cell * 1.04f / (view.X / view.Y));
        float px = span / view.Y;
        var mid = new Vector3((cols - 1) * cell / 2, 0, (rows - 1) * cell / 2 * Mathf.Sin(pitch) / Mathf.Sin(pitch));
        _cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = span, Near = 1, Far = 400000, Current = true };
        world.AddChild(_cam);
        // the camera looks down at 55 degrees; rows are spread in Z so they stand one cell apart on screen
        float rowStep = cell / Mathf.Sin(pitch);
        mid = new Vector3((cols - 1) * cell / 2, 0, (rows - 1) * rowStep / 2);
        _cam.Position = mid + new Vector3(0, Mathf.Sin(pitch), Mathf.Cos(pitch)) * 20000;
        _cam.LookAt(mid, Vector3.Up);
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i];
            var size = ShipModels.Get(e.Class)?.Size ?? ShipModels.StandInSize(e.Class);
            float k = cell * 0.62f / Math.Max(size.Z, size.X * 1.3f);
            var n = Spawn(e.Class);
            var at = new Vector3(i % cols * cell, 0, i / cols * rowStep);
            n.Position = at + new Vector3(0, 0, -40 * px);
            n.Scale = Vector3.One * k;
            n.RotationDegrees = new Vector3(0, -35, 0); // a three-quarter view from the starboard bow
            world.AddChild(n);
            string tag = e.StandIn ? "  (stand-in, no model)" : "  " + (e.LengthM >= 100 ? Math.Round(e.LengthM).ToString("N0") : e.LengthM.ToString("0.#")) + " m";
            world.AddChild(new Label3D
            {
                Text = e.Class + tag, Position = at + new Vector3(0, 0, rowStep * 0.36f), RotationDegrees = new Vector3(-90 + 90 - 55, 0, 0),
                PixelSize = px, FontSize = 16, Modulate = e.Flag != null ? new Color("f0c05a") : Look.Text, OutlineSize = 0, Font = Ui.WinFace,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            });
        }
        var title = Ui.Label((which == "fighters" ? "Fighters and drones" : which == "hand" ? "The Hand's ships" : "The Collective's ships")
            + ", each scaled to fit its cell (shapes, not sizes)" + (Far > 0 ? ", far version " + Far + " (small parts left out)" : "") + ". Converted from the Ship Designer's code by tools/ship-models.", null, Look.Text, 16);
        title.Position = new Vector2(16, 12);
        title.AutowrapMode = TextServer.AutowrapMode.Off;
        AddChild(title);
    }

    Node3D Spawn(string cls)
    {
        var n = ShipModels.Spawn(cls, far: false);
        var m = ShipModels.Get(cls);
        if (Far > 0 && m != null && m.Far.Length >= Far) n.GetNode<MeshInstance3D>("Hull").Mesh = m.Far[Far - 1];
        return n;
    }

    static MeshInstance3D Tile(Vector3 c)
    {
        float r = 500 / Mathf.Cos(Mathf.Pi / 8) * 0.96f;
        var pts = new Vector3[16];
        for (int i = 0; i < 8; i++)
        {
            float a0 = Mathf.Pi / 8 + i * Mathf.Pi / 4, a1 = a0 + Mathf.Pi / 4;
            pts[i * 2] = c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r;
            pts[i * 2 + 1] = c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r;
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = pts;
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, arrays);
        m.SurfaceSetMaterial(0, new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 1, 1, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha });
        return new MeshInstance3D { Mesh = m };
    }
}
