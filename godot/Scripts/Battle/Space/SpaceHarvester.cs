using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Lode's mining engine as one sees it from very far above, for scenery only: a flat platform as wide as the cut it leaves, a row of red drums along its front, a forest of towers under it, halls, stripes and lamps on
/// its back. Built at a tenth of its size (460 m across here, 4.6 km there), its front towards -Z.</summary>
public static class SpaceHarvester
{
    public static void Build(SpaceKit k) => Build(k, false);
    /// <summary>How far under its deck the feet stand, when it stands.</summary>
    public const float Feet = 96;
    /// <summary>stands: every tower under it is a leg with a foot, all of one length; otherwise it floats, and they hang as they like.</summary>
    public static void Build(SpaceKit k, bool stands)
    {
        Vector3 X = Vector3.Right, Y = Vector3.Up, Z = Vector3.Back; SpaceKit.Paint rust = new(0.20f, 0.105f, 0.050f, 0.6f), dark = new(0.050f, 0.045f, 0.042f, 0.4f), pale = new(0.27f, 0.23f, 0.17f, 0.45f), stripe = new(0.46f, 0.35f, 0.05f, 0.35f), drum = new(0.30f, 0.035f, 0.025f, 0.35f); var lamp = new Color(1f, 0.92f, 0.74f);
        for (int i = 0; i < 12; i++) for (int j = 0; j < 8; j++) { float x = (i - 5.5f) * 38, z = (j - 3.5f) * 40; if ((i == 0 || i == 11) && j is 0 or 7) continue; k.Block(new Vector3(x, k.R(-2, 2), z), new Vector3(36.5f, 24, 38.5f), k.Chance(0.3f) ? dark : rust); if (k.Chance(0.62f)) { float h = k.R(5, 26); k.Block(new Vector3(x + k.R(-6, 6), 12 + h / 2, z + k.R(-6, 6)), new Vector3(k.R(10, 28), h, k.R(10, 30)), k.Chance(0.35f) ? pale : k.Chance(0.5f) ? dark : rust); } if (k.Chance(0.55f)) k.Lamp(new Vector3(x + 17, 15, z - 17), Y, 5, lamp, 1); }
        SpaceYardParts.Hazard(k, new Vector3(-228, 13, -158), new Vector3(228, 13, -158), 4, 9, Y, 14); SpaceYardParts.Hazard(k, new Vector3(-228, 13, 158), new Vector3(228, 13, 158), 4, 9, Y, 14); foreach (int s in new[] { -1, 1 }) { k.Block(new Vector3(s * 238, -4, 0), new Vector3(16, 44, 250), stripe); k.Truss(new Vector3(s * 120, 30, 150), new Vector3(s * 120, 34, -170), 22, 18, Y, 3, stripe with { Plate = 0 }); }
        for (int i = 0; i < 9; i++) { float x = (i - 4) * 50; k.Pipe(new Vector3(x - 21, -26, -186), new Vector3(x + 21, -26, -186), 27, drum, 18); for (int q = 0; q < 10; q++) { float a = q * Mathf.Tau / 10; k.Block(new Vector3(x + (q % 2 * 2 - 1) * 9, -26, -186) + new Vector3(0, MathF.Cos(a), MathF.Sin(a)) * 29, X, new Vector3(0, MathF.Cos(a), MathF.Sin(a)), new Vector3(0, -MathF.Sin(a), MathF.Cos(a)), new Vector3(9, 5, 4), dark); } k.Beam(new Vector3(x - 24, -26, -186), new Vector3(x - 24, 6, -150), 7, 14, Y, dark); k.Lamp(new Vector3(x, 14, -164), new Vector3(0, 0.6f, -1), 9, lamp, 1.3f); }
        for (int i = 0; i < 10; i++) for (int j = 0; j < 6; j++) if (k.Chance(0.7f)) { var a = new Vector3((i - 4.5f) * 42 + k.R(-8, 8), -12, (j - 2) * 38 + k.R(-8, 8)); float to = k.R(50, 105); if (stands) { to = Feet - 12; k.Block(new Vector3(a.X, -Feet + 3, a.Z), new Vector3(26, 6, 26), dark); } k.Pipe(a, a + Vector3.Down * to, k.R(5, 10), k.Chance(0.4f) ? pale : dark, 7, stands ? 5 : 3); }
        foreach (float x in new[] { -170f, -60f, 70, 165 }) { k.Pipe(new Vector3(x, 10, 120), new Vector3(x, 74, 120), 13, dark, 12, 9); k.Pipe(new Vector3(x, 74, 120), new Vector3(x, 78, 120), 10, pale, 12); k.Lamp(new Vector3(x, 82, 120), Y, 6, new Color(1, 0.1f, 0.05f), 1); }
    }
}
