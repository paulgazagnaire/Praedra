using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// A stand-in (2026-12-24): it goes when the skies lead's clouds are there.

/// <summary>A thick cloud that hides ships: rounds that run into one another, in metres (x to the right, z towards a camera at 0 degrees, radius).</summary>
public sealed record CloudLook(params (float X, float Z, float R)[] Rounds)
{
    /// <summary>How high it stands over its middle, which lies in the gas.</summary>
    public float High { get; init; } = 337.5f;
    /// <summary>The size of its bulges (smaller number, bigger bulges) and how hard its edge is.</summary>
    public float Coarse { get; init; } = 0.62f; public float Hard { get; init; } = 1.7f;
    /// <summary>Its own colour; null: between the middle and the bright colour of the gas.</summary>
    public Vector3? Colour { get; init; }
    public bool Same(CloudLook o) => High == o.High && Coarse == o.Coarse && Hard == o.Hard && Colour == o.Colour && Rounds.SequenceEqual(o.Rounds);
    public CloudLook Wide() => this with { Rounds = Rounds.Select(r => (r.X * SpaceMap.WidePlaces, r.Z * SpaceMap.WidePlaces, r.R * SpaceMap.WideSizes)).ToArray() };
}
