using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Where a ship's own lights are (order 139): rows of windows on the big ones, three floodlights that lie on their plates, light in the mouths of their hangars, and a small lamp at bow and stern. How they look is in
/// space_lamps.gdshaderinc; which of them still burn, SpaceScene.War.cs works out (State) for the lamps of the model, and these go with them. Looks only.
/// </summary>
public static class SpaceLamps
{
    /// <summary>Metres: a shorter ship has a lamp at its bow and one at its stern and no more, a fighter none.</summary>
    public const float Small = 350;

    /// <summary>For the stills: off, to compare the look and the price.</summary>
    public static bool On = true;

    /// <summary>Two of the four models Paul approved as they are. They keep to the lamps of their model until he has said yes to more. To the lights of the Mandate and the Rake he said it on 2026-12-26 ("Yes, light them").</summary>
    static readonly string[] Approved = ["Writ", "Wasp"];
    /// <summary>For the stills to judge by: lights on those two too.</summary>
    public static bool All;
    public static bool Has(SpaceShips.Kind k) => On && !k.Fighter && (All || !Approved.Contains(k.Name));

    /// <summary>The Hand's lamps are cold, the Collective's warm; neither is ever near the orange or the blue of the sides.</summary>
    public static Vector3 White(bool hand) => hand ? new(0.80f, 0.94f, 1.08f) : new(1.12f, 0.90f, 0.60f);

    /// <summary>What the hull's shader has to know of them. Set on the ship's own material: Godot copies only what the shader without a battle knows.</summary>
    public static void Fit(SpaceShips.Kind k, ShaderMaterial hull)
    {
        if (!Has(k)) return; const float U = SpaceLook.Unit; bool big = k.Length >= Small; hull.Put("lamps_half", k.Length / U / 2); hull.Put("windows", !big ? 0f : k.Hand ? 1f : 2f); hull.Put("hull_left", 1f);
        if (Asleep(k) is var dark and > 0) hull.Put("asleep", new Vector3(k.Length / 7.5f / U, 34 / U, dark)); if (k.Name == "Edict") hull.Put("outer", new Vector2(k.Size.X * 0.38f / U, 0.62f)); // its long smooth sides would be sewn with them, one row into the next
        if (k.Blind.Length > 0) { hull.Put("blind_from", k.Blind.Select(b => b.From / U).ToArray()); hull.Put("blind_to", k.Blind.Select(b => b.To / U).ToArray()); hull.Put("blind_n", k.Blind.Length); }
        hull.Put("intact", true); hull.Put("same_lights", k.Name is "Mandate" or "Rake"); // these two were approved with the lights they had
        hull.Put("runs_on", !k.Hand && k.Name != "Rake"); if (k.Drives.Length > 0) { hull.Put("drive_at", k.Drives.Take(6).ToArray()); hull.Put("drive_n", Math.Min(6, k.Drives.Length)); } // the Mandate and the Rake list none
        var floods = new Vector4[4]; int n = 0; if (big) foreach (var (at, reach) in Floods(k)) floods[n++] = new Vector4(at.X, at.Y, at.Z, reach) / U;
        hull.Put("flood_at", floods); hull.Put("flood_n", n); var doors = new Vector4[6]; n = 0; float far = Math.Clamp(k.Length * 0.11f, 45, 170);
        foreach (var (at, way) in k.Doors.Take(6)) doors[n++] = new Vector4(at.X - way.X * 12, at.Y - way.Y * 12 + 6, at.Z - way.Z * 12, far) / U;
        hull.Put("door_at", doors); hull.Put("door_n", n); hull.Put("lamp_white", White(k.Hand) * (4.5f * k.SunStrength));
    }

    /// <summary>How much of a hull lies dark in whole pieces: the long smooth ones, where the windows would stand in full rows from end to end. A Decree breaks its rows by itself.</summary>
    static float Asleep(SpaceShips.Kind k) => k.Name switch { "Subpoena" => 0.5f, "Statute" or "Warrant" or "Injunction" or "Mandate II" => 0.4f, _ => 0 };

    /// <summary>Where nobody lives, so that no window is lit there. In the axes of the model files: metres to the bow, up, to starboard, the lowest corner and the highest. The lamps the model itself has there stay.</summary>
    static (float X, float Y, float Z, float ToX, float ToY, float ToZ)[] Empty(string cls) => cls switch
    {
        "Hauler" => [(-158, -Far, -Far, Far, Far, Far)], // the rock it carries before it and the claws that hold it; the crew's own drift in the stone is in the model
        "Mender" => [(76, -Far, -Far, Far, Far, Far), (-153, -44, -82, -107, -24, -42)], // the armour wall, what holds it, and the magazine behind it; and its two radiators
        "Ark" => [(-Far, -Far, 58, -335, Far, Far), (-Far, -Far, -Far, -335, Far, -58)], // the engines on both sides of its house
        "Shiv" => [(240, -Far, -Far, Far, Far, Far), (-Far, -Far, -Far, -285, Far, Far), (170, -3, -58, 240, 17, 53)], // the blade, solid armour, and the engines; the root of the blade, between the shells
        "Nest" => [(-90, 15, -84, 250, 23.5f, 80), (33, -15, -52, 112, 23, -4)], // the deck its fighters land on, and the lift in it
        _ => [],
    };
    const float Far = 5000;
    /// <summary>The same as boxes in the game's axes. game: turns a place of the model file into the game's axes from the ship's middle.</summary>
    public static (Vector3 From, Vector3 To)[] Blind(string cls, Func<double, double, double, Vector3> game) => Empty(cls).Select(b => { Vector3 p = game(b.X, b.Y, b.Z), q = game(b.ToX, b.ToY, b.ToZ); return (p.Min(q), p.Max(q)); }).ToArray();

    /// <summary>On masts over the plates: one near the bow, where the name stands, one amidships and one before the stern, on alternate sides. The Collective's stand where somebody found room for them.</summary>
    static (Vector3 At, float Reach)[] Floods(SpaceShips.Kind k) { lock (_floods) return _floods.TryGetValue(k.Name, out var known) ? known : _floods[k.Name] = Masts(k).ToArray(); }
    static readonly Dictionary<string, (Vector3, float)[]> _floods = new(StringComparer.Ordinal);
    static IEnumerable<(Vector3 At, float Reach)> Masts(SpaceShips.Kind k)
    {
        (float X, float Z)[] at = k.Hand ? [(0.30f, -0.39f), (-0.22f, -0.10f), (0.18f, 0.22f)] : [(0.24f, -0.30f), (-0.16f, 0.06f), (0.10f, 0.33f)];
        float high = Math.Clamp(k.Length * 0.035f, 14, 90); foreach (var (x, z) in at) { var p = k.Above(x * k.Size.X, z * k.Length); if (p.Y == 0) p = k.Above(0, z * k.Length); yield return (p + Vector3.Up * high, high * 4.2f); }
    }

    static readonly Dictionary<string, Vector3[]> _ends = new(StringComparer.Ordinal);
    /// <summary>The highest place at the bow and at the stern: a small lamp each.</summary>
    public static Vector3[] Ends(SpaceShips.Kind k)
    {
        if (_ends.TryGetValue(k.Name, out var known)) return known;
        Vector3 Top(float share) { Vector3 best = default; float high = float.NegativeInfinity; foreach (float x in new[] { 0, -0.1f, 0.1f, -0.25f, 0.25f, -0.4f, 0.4f }) { var p = k.Above(x * k.Size.X, share * k.Length); if (p.Y != 0 && p.Y > high) { high = p.Y; best = p; } } return best + Vector3.Up * 4; }
        return _ends[k.Name] = [Top(-0.485f), Top(0.45f)];
    }
}

public partial class SpaceScene
{
    /// <summary>Its own lamps go with the sections of the model's lamps (_lampsOn, already worked out), its windows deck by deck with its hull. The Hand's lamp at the stern goes on and off once in two seconds, the same on all its ships; the Collective's each as it likes.</summary>
    void Lamps(SpaceShip s, float t, float shown, float hull, float dying)
    {
        s.Hull.Put("lamps", _lampsOn); s.Hull.Put("hull_left", dying >= 0 ? 0.4f : 0.12f + 0.88f * Math.Clamp(hull / 0.9f, 0, 1)); if (!SpaceLamps.Has(s.Kind)) return;
        var ends = SpaceLamps.Ends(s.Kind); var white = SpaceLamps.White(s.Kind.Hand); float big = Math.Max(1, Metre * 0.75f) * Math.Clamp(s.Long / 900, 0.8f, 1.6f);
        for (int i = 0; i < 2; i++)
        {
            float beat = i == 0 ? 1 : s.Kind.Hand ? Mathf.PosMod(t, 2) < 1.1f ? 1 : 0.15f : Mathf.PosMod(t * (0.41f + 0.2f * H(s.Index, 3)) + H(s.Index, 5), 1) < 0.7f ? 1 : 0.1f, on = shown * beat * _lampsOn[i == 0 ? 0 : 7]; if (on < 0.02f) continue;
            var p = s.World(ends[i]); Fx.Glow(p, 7 * big, white * (2.2f * on), 1.7f, 4); Fx.Glow(p, 28 * big, white * (0.20f * on), 0, 10);
        }
    }
}
