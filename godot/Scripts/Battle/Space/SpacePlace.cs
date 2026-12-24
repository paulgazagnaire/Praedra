using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>What the place of a battle is made of: its rocks, its cloud, the planet far below, how its low sun falls. There are three: the field of the wide target picture (also the light test's),
/// the place of the zoomed-in one (stills only), and the place a battle log tells of.</summary>
public sealed record SpacePlace
{
    public List<SpaceRocks.Rock> Rocks { get; init; }
    /// <summary>The cloud as balls that run into one another: middle and three radii each (units); the middle stands in the gas.</summary>
    public (Vector3 at, Vector3 radii)[] Cloud { get; init; }
    public float Coarse { get; init; } = 0.62f; public float Hard { get; init; } = 1.7f;
    /// <summary>The planet: x, z, radius, height (units).</summary>
    public Vector4 Planet { get; init; } = new(176, 150, 150, -34);
    public float SunFade { get; init; } = 0.0038f; public float Sunlight { get; init; } = 1.76f; public float Haze { get; init; } = 0.85f;
    /// <summary>The other twelve ships of the heaviest battle have room here (the light test).</summary>
    public bool Crowd { get; init; } = true;
    /// <summary>Its pictures stand still at the moment of a target picture, with that picture's fire.</summary>
    public bool Target { get; init; } = true;
    public (float near, float reach, float dense, float upTo, float scale) Specks { get; init; } = (120, 190, 0.0566f, 18, 1);

    const float Foot = SpaceLook.GasY / SpaceLook.Unit + 0.6f; // where a cloud's middle stands

    /// <summary>A round piece of a cloud: its circle in metres, x to the right, y away from a camera at 0 degrees.</summary>
    static (Vector3 at, Vector3 radii) Puff(float x, float y, float r) => (new Vector3(x, 0, -y) / SpaceLook.Unit + Vector3.Up * Foot, new Vector3(r / SpaceLook.Unit, 7.5f, r / SpaceLook.Unit));

    public static SpacePlace Field() => new() { Rocks = SpaceRocks.Field(), Cloud = [Puff(-4030, -1960, 1100), Puff(-3030, -1560, 900), Puff(-4630, -1160, 800)] };

    public static SpacePlace CloseUp() => new()
    {
        Rocks = SpaceRocks.CloseUp(), Cloud = [(new Vector3(-43, Foot, 26.5f), new Vector3(14.5f, 6.2f, 12))], Coarse = 1, Hard = 3, Planet = new(84, 64, 74, -34), SunFade = 0.0056f, Sunlight = 1.26f, Haze = 0.60f, Crowd = false, Specks = (95, 95, 0.095f, 15, 0.55f),
    };

    /// <summary>The place of a battle log: every rock fills its circle as well as a rock can and never reaches out of it, every cloud covers its circles.</summary>
    public static SpacePlace Of(SpaceLog log)
    {
        const float U = SpaceLook.Unit; var rocks = new List<SpaceRocks.Rock>(); int n = 0;
        if (log.Gas.Count > 1) throw new System.IO.InvalidDataException($"this battle has {log.Gas.Count} thick clouds and the picture can only draw one: a cloud nobody sees would hide ships without a sign");
        foreach (var (size, round, look) in log.Rocks)
        {
            if (look != null) { rocks.Add(look); continue; }
            var (shape, stretch, turn, sunk, s) = size switch
            {
                "large" => (211, new Vector3(1.2f, 0.8f, 0.95f), new Vector3(0.3f, 0.7f, 0.1f), 0.26f, SpaceRocks.Size.Large),
                "medium" => (11, new Vector3(1.15f, 0.92f, 0.95f), new Vector3(0.9f, 2.1f, 0.4f), 0.22f, SpaceRocks.Size.Medium),
                _ => (37, new Vector3(1.2f, 0.85f, 1), new Vector3(0, 0, 0), 0.4f, SpaceRocks.Size.Small),
            };
            turn.Y += n++ * 1.9f; var rock = new SpaceRocks.Rock(shape, Vector3.Zero, 1, stretch, turn, s); float r = round.R / U / SpaceRocks.Wide(rock);
            rocks.Add(rock with { R = r, At = new Vector3(round.At.X / U, -sunk * r, round.At.Y / U) });
        }
        return new() { Rocks = rocks, Cloud = log.Gas.SelectMany(g => g).Select(c => Puff(c.At.X, -c.At.Y, c.R)).ToArray(), Planet = log.Rocks.All(r => r.Look != null) ? new SpacePlace().Planet : new(125, 255, 150, -34), Target = false }; // a log that says how its rocks look has the field of the target picture
    }
}
