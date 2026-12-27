using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using PraedraViewer.Battle.Space;

namespace PraedraViewer.Home;

/// <summary>
/// A moving picture in dots over the whole window, in the style of the leaders' portraits (Paul 2026-12-25: "Don't forget our style, dithered art"). Everything in <see cref="World"/> is drawn small, one point for one dot,
/// in five steps of brightness, and laid on the window without smoothing. Whatever takes long is made beside the window; until it is there a line says how far it is ("Loading 42%"), then the picture comes up dot by dot, the brightest first (Paul 2026-12-26: "give me a loader so i dont have a black screen as the first thing the player will see").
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

    /// <summary>How far it is with the making of the picture, 0 to 1: it never stands still for long and never goes back.</summary>
    protected float Done { get; private set; }
    /// <summary>How high the line stands that says so, as a share of the window's height.</summary>
    protected virtual float SaysAt => 0.5f;
    /// <summary>It shares nothing with a picture that may still be in the making: it need not wait for that one.</summary>
    protected virtual bool Alone => false;
    float _made; readonly object _tell = new(); Label _says; float _waits; const float Quick = 0.25f; // a picture that is there in a quarter of a second needs no such line
    /// <summary>A piece of the work beside the window, and its share of the whole.</summary>
    protected Action Part(float share, Action work) => () => { work(); Made(share); };
    protected void Made(float share) { lock (_tell) _made += share; }

    ColorRect _shown; Task _making; IEnumerator<bool> _pieces; bool _built; double _since; int _waited;
    static Task _last = Task.CompletedTask;
    /// <summary>Nothing is being made beside the window any more: the engine may go. (Never wait for it in the window's own thread: what is made there needs the window now and then.)</summary>
    public static bool Quiet => _last.IsCompleted;

    /// <summary>In the window's own time, before anything else: the shaders.</summary>
    protected virtual void Shaders() { }
    /// <summary>Beside the window: maps, models, pictures. Nothing of the tree.</summary>
    protected abstract void Prepare();
    /// <summary>In the window's own time, piece by piece, one in a frame: puts what is prepared into <see cref="World"/>. true: this piece is drawn at once, unseen. The first time a computer draws a new kind of thing, its graphics chip needs up to a second to get ready for it
    /// (4.6 seconds in one go on Paul's Mac after each new copy of the game, 2026-12-26, and the window stood still); so it gets them one by one, while the rest is still being made. It ends when all is there (<see cref="Ready"/>).</summary>
    protected abstract IEnumerable<bool> Build();
    /// <summary>Whatever is made beside the window is there.</summary>
    protected bool Ready => _making.IsCompletedSuccessfully;
    /// <summary>At once, and whenever the window has another size: what does not have to wait for the picture.</summary>
    protected virtual void Early() { }
    /// <summary>In every frame until the picture begins to come up: what else shows how far it is (Done).</summary>
    protected virtual void Wait() { }
    /// <summary>For the log, once: how long the start took on this computer, from the click on.</summary>
    static double _menu = -1, _still; static ulong _drawnAt; static bool _told; static double Since => (DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalSeconds;
    void Say(float seconds)
    {
        ulong now = Time.GetTicksMsec(); if (_menu < 0) _menu = Since; else _still = Math.Max(_still, (now - _drawnAt) / 1000.0); _drawnAt = now; // the clock on the wall: the engine never says more than 0.13 seconds for one picture
        // it goes on a little by itself between two pieces, but not far
        Done += Math.Max(0, _made - Done) * (1 - MathF.Exp(-8 * seconds)) + Math.Max(0, Math.Min(0.97f, _made + 0.35f * (1 - _made)) - Done) * (1 - MathF.Exp(-0.5f * seconds));
        _says.Visible = (_waits += seconds) > Quick; _says.Text = $"Loading {(int)(Done * 100)}%"; Wait();
    }
    /// <summary>The picture is there, or the window has another size.</summary>
    protected virtual void Fit() { }
    /// <summary>Before each picture.</summary>
    protected abstract void Move(float seconds);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; AddChild(World);
        Paper = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Home/dot_picture.gdshader") }; Paper.SetShaderParameter("world", World.GetTexture()); Paper.Put("open", 0f);
        _shown = new ColorRect { Material = Paper, MouseFilter = MouseFilterEnum.Ignore }; AddChild(_shown);
        AddChild(_says = Look.Words("", 32, Look.Quiet)); _says.HorizontalAlignment = HorizontalAlignment.Center; _says.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); _says.AnchorTop = _says.AnchorBottom = SaysAt; _says.Visible = false; Size2(); GetViewport().SizeChanged += Size2;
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
            Say((float)delta); if (_waited++ < 2) return; // the words are there before the heavy work begins
            if (_making == null) { Shaders(); _making = Alone ? Task.Run(Prepare) : _last.ContinueWith(_ => Prepare(), TaskScheduler.Default); _last = Task.WhenAll(_last, _making); _pieces = Build().GetEnumerator(); } // one picture after the other, they share their maps
            if (_making.IsFaulted) { GD.PushError("The home screen has no picture: " + _making.Exception.InnerException); _says.Visible = false; SetProcess(false); return; } // the menu works without one
            if (_pieces.MoveNext()) { if (_pieces.Current) World.RenderTargetUpdateMode = SubViewport.UpdateMode.Once; return; } _says.Visible = false; _built = true; Fit(); if (!_told) { _told = true; GD.Print($"The start: the menu after {_menu:0.0} s, the first picture after {Since:0.0} s, the longest standstill between them {_still:0.0} s."); }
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
