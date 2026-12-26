using System;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Nobody hides for ever: when nobody has met anybody for a while the attackers' edge moves in. The dots are drawn by SpaceRim; here is where they stand in this picture, and the words. rule: m7-space-battle §27
public partial class SpaceCommand
{
    const float EdgeWarns = 45; // seconds before the edge reaches a ship of the player's in which it says so

    /// <summary>The edge will take this ship of the player's soon, as it flies now. It is said where the seconds of a ship that leaves stand.</summary>
    Going? Reached(Rules.ShipView s) => s.FrontAt >= 0 && s.FrontAt * SpaceLog.Tenth - _clock is var left && left <= EdgeWarns ? new Going(Math.Max(0, left), false, true, true) : null;

    /// <summary>For every picture: the battle's view is a little ahead of what is drawn, so the edge is drawn where it was at that moment.</summary>
    void ShowFront()
    {
        if (_view.Front is not { } f) { _s.Rim.Front = null; return; }
        float a = Mathf.DegToRad(Deg(f.Heading)); var way = new Vector3(MathF.Sin(a), 0, -MathF.Cos(a));
        float late = f.Held || f.Stopped ? 0 : Math.Clamp(_view.Tick * SpaceLog.Tenth - _clock, 0, 1);
        _s.Rim.Front = (SpaceLog.Place(f.X, f.Y) - way * (late * _view.Data.Params.FrontMps), way, f.Side == Side);
    }

    /// <summary>One line of news when it begins and one when it is over.</summary>
    void TellFront(Rules.SpaceEvent e)
    {
        switch (e)
        {
            case Rules.FrontMoves { Metres: 0, Idle: true } m: Put(-1, m.Side == Side ? "You attack, but for 3 minutes you have come no nearer and hit nothing big. The field closes in behind you." : "For 3 minutes the attackers have come no nearer and hit nothing big. The field closes in behind them.", false); break;
            case Rules.FrontMoves { Metres: 0 } m: Put(-1, $"Nobody fights. The field closes in behind {(m.Side == Side ? "you" : "the attackers")}.", false); break;
            case Rules.HidingEnded: Put(-1, "The field has closed as far as its middle. Everybody is seen from now on.", false); break;
            case Rules.FrontGone { First: false }: Put(-1, "A hit. The whole field is open again.", false); break;
            case Rules.FrontGone: Put(-1, "The first shot. The whole field is open again.", false); break;
        }
    }
}
