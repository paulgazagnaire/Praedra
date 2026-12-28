using System;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// How big the ships are drawn, of their models: 65 in a hundred, locked (Paul, 27 December 2026: "I like ships at size 65. Lock this."; order 216). Until then it was a dial to try out (order 125): what somebody chose there is not read any more. The box in which the rules
/// keep a ship clear of rocks and of its friends is as big (BoxPercent in space-battle.csv). Everything about a ship shrinks round its middle: hull, shadow, turrets and the mouths of their guns, doors, flames, the spots where hits land, its ring and how high it rises over a
/// friend. Squadrons, rocks and what the circles of the guns reach stay as they are.
/// </summary>
public static class SpaceShipSize
{
    public const int Locked = 65;
    /// <summary>In a hundred, and as a share of one.</summary>
    public static int Percent { get; private set; } = Locked; public static float Share => Percent / 100f;

    /// <summary>For the films and stills alone, to lay a picture beside an older one.</summary>
    public static void ForFilm(int percent) => Percent = Math.Clamp(percent, 10, 100);
}
