using System;
using Godot;

namespace PraedraViewer.Battle.Space;

// The end of a battle (board order 154): of a fleet of which next to nothing is left everybody sees every ship, past rocks and out of clouds. So nobody searches for the last one: each has a mark that beats, on the field and at the edge of the picture, and one click brings the view there. rule: m7-space-battle §19.10
public partial class SpaceCommand
{
    const float BeatEvery = 1.5f, BeatFar = 0.55f, BeatLeast = 26; // seconds from one beat to the next; how much wider than the ship's ring one runs until it is gone, and at least so many points
    const string Seen1 = "They see your last ships everywhere now.", Sees1 = "You see their last ships everywhere now.";
    bool _seenAll, _seesAll;

    /// <summary>A ship of the enemy's fleet that is as good as beaten.</summary>
    public bool IsBeaten(int ship) => !Over && !Watching && _view.Broken == 1 - Side && !Yours(ship) && _view.Ship(ship) != null;
    /// <summary>How far this beat has come, 0 to 1. Every ship beats in the same moment: one sign, not eight.</summary>
    float Beat => _real / BeatEvery % 1;

    /// <summary>Said once for each side, when it first comes true and there is room for it: the fleet can grow whole again beside an enemy that loses as much, and fall once more.</summary>
    void TellBeaten()
    {
        if (Over || Watching || _view.Broken is not { } side) return; if (side == Side ? _seenAll : _seesAll) return;
        string says = side == Side ? Seen1 : Sees1; Put(-1, says, false); bool stands = _news.Exists(n => n.Text == says); /* three ships lost a moment ago keep their lines: then it comes as soon as one of them goes, or nobody ever read it */ if (side == Side) _seenAll = stands; else _seesAll = stands;
    }

    /// <summary>A ring that runs out from the ship's own and fades.</summary>
    void DrawBeaten()
    {
        if (Over || _view.Broken != 1 - Side) return; float x = Beat, far = 1 - (1 - x) * (1 - x), light = (1 - x) * Math.Min(1, x * 8);
        foreach (var v in _view.Ships) if (IsBeaten(v.Id) && Here(_s.Ships[v.Id])) { float r = SpaceScene.SideRing(_s.Ships[v.Id]); _over.Circle(Lifted(v.Id), r + far * Math.Max(r * BeatFar, BeatLeast * Pixel()), Foe * (1.8f * light), 2.6f); }
    }
    /// <summary>The same at the edge: the arrowhead runs outward from itself.</summary>
    void BeatAt(Overlay on, Vector2 at, Vector2 way, float h, Color ink)
    {
        float x = Beat, far = 1 + 1.3f * (1 - (1 - x) * (1 - x)); var side = new Vector2(-way.Y, way.X) * h * 0.5f * far; var mid = at + way * h * 0.05f; Vector2 tip = mid + way * h * far, back = mid - way * h * far, notch = mid - way * h * 0.5f * far;
        on.DrawPolyline([tip, back + side, notch, back - side, tip], new Color(ink, (1 - x) * Math.Min(1, x * 8)), 1, true);
    }
}
