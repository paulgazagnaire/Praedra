using System;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Where a battle is going to be, for the picture while it is made ready (SpaceLoading); and whether a ship can still catch its target.
public partial class SpaceCommand
{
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
