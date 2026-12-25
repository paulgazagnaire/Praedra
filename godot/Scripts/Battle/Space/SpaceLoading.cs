using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The picture while a battle is made ready: the place's painted chart, its name and its line, the player's fleet on the left, the enemy's on the right, one thing a player can do at a time, and how far it is.
/// Whoever comes from the page before the battle sees its chart stay where it was. rule: 78-before-and-after-the-battle B
/// </summary>
public sealed partial class SpaceLoading : Control
{
    /// <summary>How far it is, 0 to 1, and for how many seconds it has been going on.</summary>
    public float Done, Now;
    /// <summary>The picture of the place is there. For our own check.</summary>
    public bool Drawn => _chart != null;
    /// <summary>The chart the page has painted, so that it need not be done twice.</summary>
    public static (string Place, float Points, Texture2D Of) Painted;

    const float Edge = 16, Each = 2.6f; const int Long = 480; static readonly Color White = new("e6eaf6");
    string _title, _line; bool _chase, _hunts; int _side; Rules.SpaceGround _ground; SpacePage.Place _place; ImmutableArray<Rules.SpaceFleet> _fleets; Task<Sheet> _painting; Texture2D _chart; float _points; ShaderMaterial _shade; (string What, string How)[] _tips = [];

    /// <summary>What the battle will be, as far as it is known before it is laid out.</summary>
    public static SpaceLoading Of(string design, string place, int side, ImmutableArray<Rules.SpaceFleet> fleets, Rules.SpaceData rules, string line = null, string over = null, Rules.SpaceGround chase = null, bool hunts = false, Func<Rules.SpaceGround, Rules.SpaceGround> found = null)
    {
        var all = Rules.SpaceGround.All(design); var ground = all.FirstOrDefault(g => g.Id == place) ?? all.First(g => g.Id == SpaceMap.First); if (chase != null) ground = chase; else if (found != null) ground = found(ground); else if (!fleets.IsDefaultOrEmpty) ground = ground.For(fleets, rules); var map = SpaceMap.Of(ground.Id); var look = SpacePage.Load(design).Of(ground.Id);
        return new SpaceLoading { _title = map.Title, _line = line ?? (string.IsNullOrEmpty(over) || map.KeepsWorld ? "" : $"Over {over}. ") + (look.Words == "" ? map.Words : look.Words), _chase = chase != null, _hunts = hunts, _side = side, _ground = ground, _place = look, _fleets = fleets, _tips = SpaceHelp.Tips() };
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.Nearest; _shade = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Battle/Space/space_before.gdshader") };
        var under = new ColorRect { Material = _shade, MouseFilter = MouseFilterEnum.Ignore, ShowBehindParent = true }; AddChild(under); under.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); float per = Math.Max(0.5f, GetViewport().GetScreenTransform().Scale.X); _points = SpaceBefore.ChartOf(Size);
        if (Painted.Of != null && Painted.Place == _ground.Id && Math.Abs(Painted.Points - _points) < 1) _chart = Painted.Of;
        else { float fine = per / Math.Max(1, Mathf.RoundToInt(per)); int side = Mathf.CeilToInt(_points * SpaceBefore.Spread * fine), dot = Math.Max(1, Mathf.RoundToInt(2 * fine)); _painting = Task.Run(() => SpaceChart.Paint(_place, _ground, new Vector2I(side, side), Vector2.One * (side / 2f), _points / 2 * fine, dot, SpaceBefore.Spread - 1)); }
    }

    public override void _Draw()
    {
        float per = Math.Max(0.5f, GetViewport().GetScreenTransform().Scale.X), mid = Size.X / 2; _shade.Put("page", Size); _shade.Put("dot", MathF.Max(1, MathF.Round(2 * per))); _shade.Put("per", per);
        _shade.Put("gas", new Vector3(_place.Ground.R, _place.Ground.G, _place.Ground.B)); _shade.Put("solid", new Vector3(_place.Solid.R, _place.Solid.G, _place.Solid.B));
        if (_painting is { IsCompleted: true } done) { _painting = null; if (done.IsFaulted) GD.PushWarning($"no chart: {done.Exception.InnerException?.Message}"); else _chart = done.Result.Texture(); }
        var at = SpaceBefore.ChartMidOf(Size); if (_chart != null)
        {
            var wide = _chart.GetSize() * Math.Max(1, Mathf.RoundToInt(per)) / per; int quarters = _hunts ? SpaceChart.Quarters(_ground.Sides[0].Heading) : 0;
            DrawSetTransform((at * per).Round() / per, -quarters * Mathf.Pi / 2); DrawTextureRect(_chart, new Rect2(((-wide / 2) * per).Round() / per, wide), false); DrawSetTransform(Vector2.Zero); // a hunter sees the place as in the battle: they run upwards. By quarters, so that its points stay points
            if (_chase) SpaceChart.Hunt(this, _ground, at, _points, quarters); else SpaceChart.Marks(this, _ground, at, _points);
        }
        Middle(_title, mid, 8, White, 48); Middle(_line, mid, 62, Look.Text); for (int k = 0; k < 2; k++) Fleet(k == 0 ? _side : 1 - _side, k == 0);
        if (_tips.Length > 0) { float turn = Now / Each; var (what, how) = _tips[(int)turn % _tips.Length]; float rest = turn - MathF.Floor(turn), alpha = Math.Clamp(Math.Min(rest, 1 - rest) * 8, 0, 1), wide = Wide(what) + 14 + Wide(how), x = mid - wide / 2; Put(what, x, Size.Y - 112, Look.Muted with { A = alpha }); Put(how, x + Wide(what) + 14, Size.Y - 112, White with { A = alpha }); }
        float left = MathF.Round(mid - Long / 2), low = Size.Y - 70; DrawRect(new Rect2(left, low, Long, 2), Look.Line); DrawRect(new Rect2(left, low, MathF.Round(Long * Math.Clamp(Done, 0, 1)), 2), Ui.You); Put("Making the battle ready", left, low + 10, Look.Muted);
        for (int i = 0; i < 5; i++) DrawRect(new Rect2(left + Long - 72 + i * 16, low + 17, 8, 8), new Color(Ui.You, 0.2f + 0.8f * MathF.Pow(0.5f + 0.5f * MathF.Sin(Now * 5 - i * 0.9f), 3))); // these move until the battle is there
    }

    /// <summary>One fleet as it stood on the page: the player's on the left, the enemy's on the right, with its bows towards him.</summary>
    void Fleet(int side, bool you)
    {
        if (_fleets.IsDefaultOrEmpty) return; var ink = you ? Ui.You : Ui.Enemy; string who = side == 0 ? "The Hand" : "The Collective"; float y = 110; Put(who, you ? Edge : Size.X - Edge - Wide(who, 32), y, ink, 32); y += 48;
        foreach (var ship in _fleets[side].Ships)
        {
            var icon = SpaceIcons.Class(ship.Class, you ? "you" : "enemy"); float x = you ? Edge : Size.X - Edge - icon.GetWidth(); DrawTextureRect(icon, new Rect2(x, y + 4, you ? icon.GetWidth() : -icon.GetWidth(), icon.GetHeight()), false); Put(ship.Class, you ? Edge + 42 : Size.X - Edge - 42 - Wide(ship.Class), y, Look.Text);
            if (ship.Squadrons.Length > 0) { string aboard = ship.Squadrons.Length == 1 ? "1 squadron" : $"{ship.Squadrons.Length} squadrons"; Put(aboard, you ? Edge + 150 : Size.X - Edge - 150 - Wide(aboard), y, Look.Muted); } y += 24;
        }
    }

    static Font Face => Ui.WinFace; static float Wide(string text, int size = 16) => Face.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
    void Put(string text, float x, float y, Color ink, int size = 16) => DrawString(Face, new Vector2(MathF.Round(x), MathF.Round(y + Face.GetAscent(size))), text, HorizontalAlignment.Left, -1, size, ink);
    void Middle(string text, float x, float y, Color ink, int size = 16) => Put(text, x - Wide(text, size) / 2, y, ink, size);
}
