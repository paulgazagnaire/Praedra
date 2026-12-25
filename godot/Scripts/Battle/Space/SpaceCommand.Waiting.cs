using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// While a battle is made ready: where it is going to be. The place's name, its one line and its chart, so that the player knows the ground before the first ship moves; and a line that fills.
public partial class SpaceCommand
{
    /// <summary>The place, and its chart as soon as it is drawn: on another thread, as the page before the battle does it.</summary>
    sealed partial class Waiting : Control
    {
        public float Done, Now; Task<(string Title, string Words, Image Chart)> _making; ImageTexture _chart; float _shows; const float Size48 = 48, Wide = 560;

        public void Ask(string design, string place)
        {
            float per = Math.Max(0.5f, GetViewport().GetScreenTransform().Scale.X); int unit = Math.Max(1, Mathf.RoundToInt(per)); float fine = per / unit; int side = Mathf.CeilToInt(Wide * fine), dot = Math.Max(1, Mathf.RoundToInt(2 * fine)); TextureFilter = TextureFilterEnum.Nearest;
            _making = Task.Run(() => { var map = SpaceMap.Of(place); var look = SpacePage.Load(design).Of(place); return (map.Title, look.Words == "" ? map.Words : look.Words, SpaceChart.Paint(look, Rules.SpaceGround.Load(design, place), new Vector2I(side, side), Vector2.One * (side / 2f), side / 2.5f, dot, 0.25f)); });
        }
        public void Step(float dt)
        {
            Now += dt; if (_making is { IsCompletedSuccessfully: true } && _chart == null) _chart = ImageTexture.CreateFromImage(_making.Result.Chart); if (_chart != null) _shows = Math.Min(1, _shows + dt / 0.4f); QueueRedraw();
        }
        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), Colors.Black); float mid = MathF.Round(Size.X / 2), top = MathF.Round(Size.Y / 2 - 390);
            if (_chart != null)
            {
                DrawTextureRect(_chart, new Rect2(mid - Wide / 2, top + 116, Wide, Wide), false, new Color(1, 1, 1, _shows)); Middle(_making.Result.Title, top + 48, 48, Bright); Middle(_making.Result.Words, top + 86, 16, Look.Text);
            }
            float low = top + 720; DrawRect(new Rect2(mid - 160, low, 320, 1), Look.Line); DrawRect(new Rect2(mid - 160, low, MathF.Round(320 * Done), 2), Ui.You); Middle("Making the battle ready", low + 28, 16, Look.Muted);
            for (int i = 0; i < 5; i++) DrawRect(new Rect2(mid - 36 + i * 16, low + 44, 8, 8), new Color(Ui.You, 0.2f + 0.8f * MathF.Pow(0.5f + 0.5f * MathF.Sin(Now * 5 - i * 0.9f), 3))); // these move until the battle is there
            void Middle(string text, float y, int size, Color ink) => DrawString(Ui.WinFace, new Vector2(MathF.Round(mid - Ui.WinFace.GetStringSize(text, HorizontalAlignment.Left, -1, size).X / 2), y), text, HorizontalAlignment.Left, -1, size, ink);
        }
    }

    /// <summary>The place this battle will be fought at.</summary>
    string PlaceOf(string design)
    {
        string id = Chase?.Scene.Name ?? (Choice is { } c ? c.Fight == SpaceChoice.Own ? c.Place : Of(c.Fight) : Setup.StartsWith("map:", StringComparison.Ordinal) ? Setup[4..] : Of(Setup)); return SpaceMap.All.Any(m => m.Id == id) ? id : SpaceMap.First;
        string Of(string fight) => Rules.SpaceFight.All(design).FirstOrDefault(f => f.Id == fight)?.Ground;
    }

    /// <summary>The player's ship is after an enemy that will have left before it comes near enough to fire: that enemy flies on as it does now, the ship at its best speed straight behind it.</summary>
    bool TooFar(Rules.ShipView s, Rules.ShipView foe)
    {
        if (foe.Side == s.Side || Goes(foe.Id) is not { } going || float.IsNaN(going.Seconds)) return false; float reach = s.Class.LongReachMm / 1000f, t = going.Seconds; Vector2 At(Rules.Motion m) => new Vector2(m.Xmm, m.Ymm) / 1000; Vector2 Goes1(Rules.Motion m) => new Vector2(m.VX, m.VY) / 1e5f;
        var gap = At(foe.Motion) - At(s.Motion); if (gap.Length() < reach) return false; float top = Rules.Flight.TopSpeed(s.Class, s.Systems[(int)Rules.SpaceSystem.Engines]) / 1e5f; return (gap + Goes1(foe.Motion) * t).Length() - top * t > reach;
    }
}
