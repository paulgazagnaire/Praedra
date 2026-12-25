using System;
using System.Threading.Tasks;
using Godot;
using PraedraViewer.Battle.Space;

namespace PraedraViewer.Home;

/// <summary>
/// A moving picture in dots over the whole window, in the style of the leaders' portraits (Paul 2026-12-25: "Don't forget our style, dithered art"). Everything in <see cref="World"/> is drawn small, one point for one dot,
/// in five steps of brightness, and laid on the window without smoothing. Whatever takes long is made beside the window; until it is there the window stays dark, then the picture comes up dot by dot, the brightest first.
/// </summary>
public abstract partial class DotPicture : Control
{
    /// <summary>Thirty pictures a second: dots do not show more, and a laptop stays cool.</summary>
    const double Every = 1 / 30.0;
    /// <summary>How long a picture takes to come up (seconds).</summary>
    const float Rise = 1.5f;

    protected SubViewport World { get; } = new() { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, RenderTargetClearMode = SubViewport.ClearMode.Always };
    /// <summary>How many dots the picture is wide and high.</summary>
    protected Vector2I Dots { get; private set; } = new(720, 450);
    protected ShaderMaterial Paper { get; private set; }
    /// <summary>Seconds since the picture began to come up.</summary>
    public float Clock { get; private set; }
    /// <summary>The whole picture is there.</summary>
    public bool Up => Clock >= Rise;

    ColorRect _shown; Task _making; bool _built; double _since; int _waited;
    static Task _last = Task.CompletedTask;
    /// <summary>Nothing is being made beside the window any more: the engine may go. (Never wait for it in the window's own thread: what is made there needs the window now and then.)</summary>
    public static bool Quiet => _last.IsCompleted;

    /// <summary>In the window's own time, before anything else: the shaders.</summary>
    protected virtual void Shaders() { }
    /// <summary>Beside the window: maps, models, pictures. Nothing of the tree.</summary>
    protected abstract void Prepare();
    /// <summary>In the window's own time: puts what was prepared into <see cref="World"/>.</summary>
    protected abstract void Build();
    /// <summary>At once, and whenever the window has another size: what does not have to wait for the picture.</summary>
    protected virtual void Early() { }
    /// <summary>The picture is there, or the window has another size.</summary>
    protected virtual void Fit() { }
    /// <summary>Before each picture.</summary>
    protected abstract void Move(float seconds);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; AddChild(World);
        Paper = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Home/dot_picture.gdshader") }; Paper.SetShaderParameter("world", World.GetTexture()); Paper.Put("open", 0f);
        _shown = new ColorRect { Material = Paper, MouseFilter = MouseFilterEnum.Ignore }; AddChild(_shown); Size2(); GetViewport().SizeChanged += Size2;
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Size2;

    /// <summary>One dot is so many whole points of the screen that about 720 of them span a window of the usual shape: two at 1,440 points, four on a Retina screen.</summary>
    void Size2()
    {
        var win = GetViewport() is Window w ? w.Size : (Vector2I)GetViewportRect().Size; var full = GetViewportRect().Size; if (full.X < 1 || full.Y < 1) return; float per = win.X / full.X; int dot = Math.Max(1, Mathf.RoundToInt(2 * per));
        Dots = new Vector2I((win.X + dot - 1) / dot, (win.Y + dot - 1) / dot); World.Size = Dots; _shown.Size = (Vector2)Dots * dot / per; Paper.Put("dots", (Vector2)Dots); Early(); if (_built) Fit();
    }

    public override void _Process(double delta)
    {
        if (!_built)
        {
            if (_waited++ < 2) return; if (_making == null) { Shaders(); _last = _making = _last.ContinueWith(_ => Prepare(), TaskScheduler.Default); } // the words are there before the heavy work begins; one picture after the other, they share their maps
            if (!_making.IsCompleted) return; if (_making.IsFaulted) { GD.PushError("The home screen has no picture: " + _making.Exception.InnerException); SetProcess(false); return; } // the menu works without one
            Build(); _built = true; Fit();
        }
        if (!IsVisibleInTree() || (_since += delta) < Every) return; float step = (float)Math.Min(_since, 0.1); _since = 0; Clock += step; Move(step); Paper.Put("open", Mathf.SmoothStep(0, Rise, Clock)); World.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    /// <summary>What the battle's shaders need round them: no curve of the engine's, half the brightness (space_common.gdshaderinc STORE).</summary>
    protected static WorldEnvironment Air(float glow) => new()
    {
        Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Godot.Environment.AmbientSource.Disabled, ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled, TonemapMode = Godot.Environment.ToneMapper.Linear, TonemapExposure = 0.5f,
            GlowEnabled = true, GlowIntensity = glow, GlowBloom = 0, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive, GlowHdrThreshold = 1.4f, GlowHdrScale = 2,
        },
    };
}
