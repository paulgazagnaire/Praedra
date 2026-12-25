using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Where the fighters of every carrier leave and land (74-every-ship §C), read off the openings of its model: the middle of each door and the way out of it. In the axes of the model files: metres to the bow, up, to starboard.</summary>
public static class SpaceHangars
{
    static (float X, float Y, float Z, float Ahead, float Up, float Aside)[] Of(string cls) => cls switch
    {
        "Edict" => [(320, 0, -52, 1, 0, 0), (320, 0, 0, 1, 0, 0), (320, 0, 52, 1, 0, 0)], // the one mouth at the back of its dock, 216 m wide
        "Mandate" or "Mandate II" => [(430, 0, -24, 1, 0, 0), (430, 0, 24, 1, 0, 0)], // through the tunnel in the bow
        "Decree" => [(-189, -1, 75, 0, 0, 1), (-189, -1, -75, 0, 0, -1)], "Decree II" => [(-162, -1, 75, 0, 0, 1), (-162, -1, -75, 0, 0, -1)], "Injunction" => [(-39, 0, 74, 0, 0, 1)],
        "Tender" => [(205, 0, 56, 1, 0, 0), (205, 0, -56, 1, 0, 0), (205, 0, 72, 1, 0, 0), (205, 0, -72, 1, 0, 0), (205, 0, 88, 1, 0, 0), (205, 0, -88, 1, 0, 0)], // off the ends of its six rails
        "Statute" or "Grudge" => [(-165, -4, 55, 0, 0, 1)], "Ark" => [(-124, -25, 36, 0, 0, 1), (-124, -25, -36, 0, 0, -1)],
        "Barricade" => [(-150, 4, 103, 0, 0, 1), (-60, 4, -103, 0, 0, -1), (45, 4, 103, 0, 0, 1), (150, 4, -103, 0, 0, -1), (240, 4, 103, 0, 0, 1)], // five doors at its waist, three starboard and two port
        "Homeward" => [(75, 1, 39, 0, 0, 1), (75, 1, -39, 0, 0, -1)], // the hole through the ship
        "Jubilee" => [(166, 14, 96, 0.35f, 0.12f, 1)], // over its wing
        "Nest" => [(179, -15, -49, 0, 0, -1), (95, -15, -49, 0, 0, -1), (10, -15, -49, 0, 0, -1), (137, -15, -49, 0, 0, -1), (52, -15, -49, 0, 0, -1), (-32, -15, -49, 0, 0, -1)], // six stables along its port side
        "Mender" => [(-15, -8, 37, 0, 0, 1)], _ => [],
    };

    /// <summary>The doors of a class. game: turns a place of the model file into the game's axes from the ship's middle.</summary>
    public static (Vector3 At, Vector3 Way)[] Doors(string cls, Func<double, double, double, Vector3> game) => Of(cls).Select(d => (game(d.X, d.Y, d.Z), new Vector3(d.Aside, d.Up, -d.Ahead).Normalized())).ToArray();

    const int Lamps = 7; static readonly Dictionary<(string, Vector3), Vector3[]> _rows = new();

    /// <summary>Two rows of small lamps on the deck beside the door, that light up one after the other towards it (out) or away from it (home), and the light of the hangar that falls out of the door.</summary>
    public static void Lights(SpaceScene s, SpaceShip ship, (Vector3 At, Vector3 Way) door, float t, float on, bool home)
    {
        if (!_rows.TryGetValue((ship.Kind.Name, door.At), out var row)) _rows[(ship.Kind.Name, door.At)] = row = Row(ship.Kind, door).ToArray(); var white = ship.You ? new Vector3(1.5f, 1.9f, 2.3f) : new Vector3(2.3f, 1.9f, 1.3f); float big = Math.Max(1, s.Metre * 0.75f) * Math.Clamp(ship.Kind.Length / 900, 1, 1.8f); // blue-white with yours, lamp-white with theirs; from far away as large as a point has to be
        for (int i = 0; i < row.Length; i++)
        {
            float place = i / 2 / (float)Lamps, wave = Mathf.PosMod((home ? -1 : 1) * place - t * -1.7f * (home ? 1 : -1), 1), lit = 0.25f + 1.6f * MathF.Exp(-wave * 4); var p = ship.World(row[i]); s.Fx.Glow(p, 7 * big, white * (0.9f * lit * on), 1.7f, 4); s.Fx.Glow(p, 26 * big, white * (0.10f * lit * on), 0, 10);
        }
        var mouth = ship.World(door.At + door.Way * 10); s.Fx.Glow(mouth, 60, white * (0.28f * on), 0.4f, 20); s.Lamp(mouth + Vector3.Up * 14, white * 0.45f, 5 * on, 230);
    }

    /// <summary>The rows run along the deck to a door that looks ahead, and from the middle of the ship to a door in its side.</summary>
    static IEnumerable<Vector3> Row(SpaceShips.Kind k, (Vector3 At, Vector3 Way) door)
    {
        bool ahead = Math.Abs(door.Way.Z) > 0.7f; for (int i = 0; i < Lamps; i++) foreach (int side in new[] { -1, 1 })
        {
            float back = (Lamps - 1 - i) * (ahead ? 38 : Math.Min(16, Math.Abs(door.At.X) / Lamps)); var p = door.At - door.Way with { Y = 0 } * back + (ahead ? new Vector3(side * (k.Doors.Length > 3 ? 7 : 15), 0, 0) : new Vector3(0, 0, side * 24)); yield return k.Above(p.X, p.Z) + Vector3.Up * 2.5f;
        }
    }
}
