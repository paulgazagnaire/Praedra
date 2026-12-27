using System;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// The one fighter that stands for a squadron, under the player's pointer (62-work-order-one-fighter, points 4 and 5). It has neither ring nor name until he points at it.
public partial class SpaceCommand
{
    /// <summary>How far around its middle a fighter answers, at every zoom: 14 points of a picture 1,280 wide (62-work-order-one-fighter, point 5), and this picture is 1,440 wide. Not times Tall: that is for letters.</summary>
    public const float FighterRoom = 15.75f;
    SpaceSquadron _fighter;
    /// <summary>The fighter under the pointer.</summary>
    public SpaceSquadron Fighter => _fighter;

    /// <summary>The nearest fighter to this point of the picture. Close up it answers on all of its length.</summary>
    SpaceSquadron FighterAt(Vector2 p)
    {
        SpaceSquadron best = null; float least = 1e9f;
        foreach (var q in _s.Wing.All) { if (!q.Flies(_clock)) continue; float off = Screen(q.Way(_clock)).DistanceTo(p); if (off < least && off <= Math.Max(FighterRoom, q.Drawn * 0.5f / Pixel(q.Way(_clock)))) (best, least) = (q, off); }
        return best;
    }

    float FighterRing(SpaceSquadron q) => Math.Max(q.Drawn * 0.8f, FighterRoom * 1.15f * Pixel(q.Way(_clock)));
    /// <summary>The ring of a ship, smaller: four broken quarters that turn with it.</summary>
    void DrawFighterRing()
    {
        if (_fighter == null) return; var at = _fighter.Way(_clock); var nose = _fighter.Nose(_clock); float turn = MathF.Atan2(nose.X, -nose.Z), gap = 0.10f; for (int i = 0; i < 4; i++) { float mid = turn + i * Mathf.Pi / 2; _over.Circle(at, FighterRing(_fighter), _fighter.You ? SpaceLook.You : SpaceLook.Foe, 3, mid - Mathf.Pi / 4 + gap, mid + Mathf.Pi / 4 - gap); }
    }
    /// <summary>Its class, and below it the two bars a hurt ship has: health and shield.</summary>
    void DrawFighterWords(Overlay on)
    {
        if (_fighter == null) return; float k = Tall, wide = 62 * k; var at = _fighter.Way(_clock); var below = Screen(at + new Vector3(MathF.Sin(Mathf.DegToRad(_eye.Turn)), 0, MathF.Cos(Mathf.DegToRad(_eye.Turn))) * FighterRing(_fighter)); int letters = Mathf.RoundToInt(Letters * k); string name = _fighter.Kind.Name; float text = Ui.WinFace.GetStringSize(name, HorizontalAlignment.Left, -1, letters).X;
        on.DrawRect(new Rect2(below + new Vector2(-text / 2 - 6 * k, 3 * k), new Vector2(text + 12 * k, 25 * k)), new Color(Look.Bg, 0.72f)); on.DrawString(Ui.WinFace, (below + new Vector2(-text / 2, 23 * k)).Round(), name, HorizontalAlignment.Left, -1, letters, _fighter.You ? Blue : Orange); Bars(on, (below + new Vector2(-wide / 2, 32 * k)).Round(), wide, _fighter.Health(_clock), _fighter.Shield(_clock), 1, _fighter.You);
    }
}
