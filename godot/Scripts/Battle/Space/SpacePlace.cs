using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The place of one battle as it is drawn: the look of a <see cref="SpaceMap"/> with the rocks and clouds this battle has. There are three kinds: a place as its class describes it (the light test's and the maps' stills),
/// the place of the zoomed-in target picture (stills only), and the place a battle log tells of.</summary>
public sealed record SpacePlace
{
    public SpaceMap Map { get; init; }
    /// <summary>The system one fights at, as the map calls it: its planet hangs behind the field. Null: the planet the place has of its own.</summary>
    public string Over { get; init; }
    /// <summary>The field's radius in metres; a wide one has everything farther apart (order 77 A).</summary>
    public float Radius { get; init; } = SpaceLook.FieldRadius; public bool Wide { get; init; }
    /// <summary>The worn stones of the target pictures; and the bodies of all other places.</summary>
    public IReadOnlyList<SpaceRocks.Rock> Rocks { get; init; } = []; public IReadOnlyList<SpaceBody> Bodies { get; init; } = []; public IReadOnlyList<StrewnLook> Strewn { get; init; } = [];
    public IReadOnlyList<CloudLook> Clouds { get; init; } = [];
    /// <summary>What its bodies come from: as long as somebody holds the place they are not worked out again.</summary>
    public SpaceMap.Standing Built { get; init; }
    /// <summary>What earlier battles left here (order 108). It is no part of what is worked out once for a place.</summary>
    public IReadOnlyList<WreckLook> Wrecks { get; init; } = [];
    public SunLook Sun { get; init; } = new();
    /// <summary>The player sees it from another side: so many degrees it is turned to the right for its system (0, 90, 180, 270). Rocks, clouds and gas are drawn as ever and he comes from the other side; but sun, planets, far sky and
    /// everything else that lies behind the field goes with him, so that the light and the planet are for every player what they were made for. rule: 78-the-campaign-fights §The rules 11</summary>
    public int Lies { get; init; }
    /// <summary>So far its sky goes round with him.</summary>
    public int SkyLies => Map.Stands ? 0 : Lies;
    /// <summary>From the sky as a place describes it to the sky as it hangs here.</summary>
    public Basis Sky => new(Vector3.Up, Mathf.DegToRad(SkyLies));
    /// <summary>Null: no gas sheet.</summary>
    public GasLook Gas { get; init; } = new();
    /// <summary>The other twelve ships of the heaviest battle have room here (the light test).</summary>
    public bool Crowd { get; init; } = true;
    /// <summary>Its pictures stand still at the moment of a target picture, with that picture's fire.</summary>
    public bool Target { get; init; } = true;
    public (float near, float reach, float dense, float upTo, float scale) Specks { get; init; } = (120, 190, 0.0566f, 18, 1);

    /// <summary>Two battles in the same place: everything that was worked out for one is right for the other, but for the planet when they are fought at two systems.</summary>
    static bool Alike(GasLook a, GasLook b) => a == null || b == null ? a == b : a with { Shape = [] } == b with { Shape = [] } && a.Shape.SequenceEqual(b.Shape);
    public bool Same(SpacePlace o) => o != null && Map.Id == o.Map.Id && Radius == o.Radius && Wide == o.Wide && Lies == o.Lies && Alike(Gas, o.Gas) && Sun == o.Sun && Rocks.SequenceEqual(o.Rocks) && Clouds.Count == o.Clouds.Count && Clouds.Zip(o.Clouds).All(p => p.First.Same(p.Second));

    /// <summary>A place as its class describes it.</summary>
    public static SpacePlace Field(string map = null, bool wide = false, int lies = 0, string over = null)
    {
        var m = SpaceMap.Of(map); return new SpacePlace { Map = m, Over = over, Rocks = m.Rocks, Sun = m.Sun.Over(m.Stands ? 0 : lies), Lies = lies, Gas = m.Gas, Crowd = m.Id == SpaceMap.First, Target = m.Id == SpaceMap.First }.Drawn(wide);
    }

    /// <summary>How high a stone of the rules stands over the height of the ships, metres: the highest point of whatever is drawn within its circles.</summary>
    public float Top(SpaceLog.Circle[] stone)
    {
        bool In(Vector3 at, float more) => stone.Any(c => new Vector2(at.X, at.Z).DistanceTo(c.At) < c.R + more); float top = 0;
        foreach (var r in Rocks) if (In(r.At * SpaceLook.Unit, 0)) top = Math.Max(top, (r.At.Y + r.R * SpaceRocks.Tall(r)) * SpaceLook.Unit);
        foreach (var w in Wrecks) if (In(w.One.At, 0) || In(w.Other.At, 0)) top = Math.Max(top, SpaceShips.Get(w.Class).Size.Y / 2);
        foreach (var b in Bodies) if (In(b.At, b.Form.Radius * b.Size * 1.5f)) { var at = b.Place; foreach (var v in b.Form.V) if (at * v is var p && p.Y > top && In(p, 0)) top = p.Y; }
        return top;
    }

    /// <summary>What becomes of the place's colours over this system's world.</summary>
    public Basis Dye => PlanetLook.Of(Over) is { } world ? Map.Dye(world) : Basis.Identity;
    /// <summary>With the things of its class, all of them farther apart in a wide field.</summary>
    SpacePlace Drawn(bool wide)
    {
        const float P = SpaceMap.WidePlaces, S = SpaceMap.WideSizes; var built = Map.AsBuilt; var dye = Dye; var bodies = built.Bodies.Select(b => b.Dyed(dye)).ToArray(); var sky = Sky; var strewn = built.Strewn.Select(s => s.InSky && Lies != 0 ? s with { At = s.At.Select(t => new Transform3D(sky * t.Basis, sky * t.Origin)).ToArray() } : s).ToArray(); float sunny = PlanetLook.Of(Over) is { } world ? Map.Sunny(world) : 0; var clouds = Map.Clouds().Select(c => c.Dyed(dye, sunny)).ToArray(); if (clouds.Length > 8) throw new ArgumentException($"{Map.Id} has {clouds.Length} thick clouds, the picture draws 8 at most");
        if (!wide) return this with { Built = built, Sun = Sun.Dyed(dye), Bodies = bodies, Strewn = strewn, Clouds = clouds }; Vector3 Out(Vector3 v) => new(v.X * P, v.Y * S, v.Z * P);
        return this with
        {
            Built = built, Sun = Sun.Dyed(dye), Wide = true, Radius = MathF.Round(SpaceLook.FieldRadius * P / 100) * 100, Clouds = clouds.Select(c => c.Wide()).ToArray(), Bodies = bodies.Select(b => b.Wide()).ToArray(),
            Gas = Gas == null ? null : Gas with { Shape = Gas.Shape.Select(s => (s.X * P, s.Z * P, s.R * P, s.More)).ToArray() },
            Strewn = strewn.Select(s => s with { At = s.At.Select(t => new Transform3D(t.Basis, s.InWide?.Invoke(t.Origin) ?? Out(t.Origin))).ToArray() }).ToArray(), Rocks = Rocks.Select(r => r with { At = Out(r.At), R = r.R * S }).ToArray(),
        };
    }

    public static SpacePlace CloseUp() => new()
    {
        Map = SpaceMap.Of(SpaceMap.First), Rocks = SpaceRocks.CloseUp(), Clouds = [new CloudLook((-43 * 45, 26.5f * 45, 13.2f * 45)) { High = 6.2f * 45, Coarse = 1, Hard = 3 }], Gas = new GasLook { Fade = 0.0056f, Sunlight = 1.26f, Haze = 0.60f, Open = 0.15f }, Radius = 7500, Crowd = false, Specks = (95, 95, 0.095f, 15, 0.55f),
    };

    /// <summary>The place of a battle log: every rock fills its circle as well as a rock can and never reaches out of it, every cloud covers its circles. A place with bodies of its own is drawn by its class.</summary>
    public static SpacePlace Of(SpaceLog log)
    {
        const float U = SpaceLook.Unit; var rocks = new List<SpaceRocks.Rock>(); int n = 0; var map = SpaceMap.Of(log.Map); var place = new SpacePlace { Map = map, Sun = map.Sun.Over(map.Stands ? 0 : SpaceLog.Lies), Lies = SpaceLog.Lies, Gas = map.Gas, Target = false, Over = map.KeepsWorld || string.IsNullOrEmpty(log.Home) ? null : log.Home }.Drawn(log.Wide) with { Radius = log.Radius, Wrecks = log.Wrecks };
        if (log.Gas.Count > 8) throw new System.IO.InvalidDataException($"this battle has {log.Gas.Count} thick clouds and the picture can only draw 8: a cloud nobody sees would hide ships without a sign");
        if (map.Id != SpaceMap.First) return place;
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
        return place with { Rocks = rocks, Clouds = log.Gas.Select(g => Cloud(g.Select(c => (c.At.X, c.At.Y, c.R)).ToArray())).ToArray() };
        // the place's own cloud where the rules have the same circles, else these circles drawn after the same recipe
        CloudLook Cloud((float X, float Z, float R)[] rounds)
        {
            bool Same((float X, float Z, float R) a, (float X, float Z, float R) b) => MathF.Abs(a.X - b.X) + MathF.Abs(a.Z - b.Z) + MathF.Abs(a.R - b.R) < 6;
            return place.Clouds.FirstOrDefault(c => c.Rounds.Length == rounds.Length && c.Rounds.All(a => rounds.Any(b => Same(a, b)))) ?? (place.Clouds.Count > 0 ? place.Clouds[0] with { Rounds = rounds, Heads = [] } : new CloudLook(rounds));
        }
    }
}
