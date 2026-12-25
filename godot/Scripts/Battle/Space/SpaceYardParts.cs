using System;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>What a shipyard in orbit is made of, built with <see cref="SpaceKit"/>: docks, the spine that joins them, gantries and cranes, stacks of containers, tanks. Mordant's yards: dark steel, stencils, hazard yellow,
/// white work lamps. Metres; every piece stands at the kit's place, its front towards -Z; screens only.</summary>
public static class SpaceYardParts
{
    public static readonly SpaceKit.Paint Steel = new(0.085f, 0.09f, 0.098f, 0.25f), Dark = new(0.045f, 0.048f, 0.054f, 0.2f), Light = new(0.24f, 0.245f, 0.25f, 0.25f), Yellow = new(0.50f, 0.36f, 0.055f, 0.25f), Red = new(0.33f, 0.055f, 0.035f, 0.3f), Bone = new(0.40f, 0.37f, 0.31f, 0.35f), Black = new(0.02f, 0.02f, 0.022f, 0.1f);
    static readonly Color White = new(1f, 0.93f, 0.80f), Cold = new(0.86f, 0.95f, 1f), Signal = new(1f, 0.10f, 0.05f);
    static readonly Vector3 X = Vector3.Right, Y = Vector3.Up, Z = Vector3.Back;

    /// <summary>A stripe of yellow and black blocks from a to b.</summary>
    public static void Hazard(SpaceKit k, Vector3 a, Vector3 b, float high, float deep, Vector3 up, float step = 14)
    {
        int n = Math.Max(2, (int)(a.DistanceTo(b) / step)); for (int i = 0; i < n; i++) { Vector3 p = a.Lerp(b, i / (float)n), q = a.Lerp(b, (i + 1f) / n); k.Beam(p, q, deep, high, up, (i & 1) == 0 ? Yellow with { Plate = 0 } : Black, false); }
    }

    /// <summary>A dock: a floor, two long walls, a closed end at +Z, a mouth at -Z. wide, length: of the room inside.</summary>
    public static void Dock(SpaceKit k, float wide = 700, float length = 1600, float floor = -190, float top = 130, bool slip = true)
    {
        const float Wall = 96, Bay = 80; int bays = (int)MathF.Round(length / Bay); float hw = wide / 2, h = top - floor, mid = (top + floor) / 2, z0 = -length / 2;
        // the floor: plates, a slot along its middle with keel blocks, painted lines
        const float Tile = 40; int nx = (int)(wide / Tile), nz = (int)(length / Tile); float tx = wide / nx, tz = length / nz;
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
        {
            bool slot = Math.Abs(i - (nx - 1) / 2f) < 1.1f; if (slot && j % 9 == 4) continue; if (!slot && k.Chance(0.05f)) continue; float x = (i - (nx - 1) / 2f) * tx, z = z0 + (j + 0.5f) * tz; bool line = i == 2 || i == nx - 3;
            k.Block(new Vector3(x, floor - 5 + (slot ? -9 : k.R(-0.8f, 0.8f)), z), new Vector3(tx - 1.2f, 8, tz - 1.2f), line ? Yellow with { Rust = 0.45f, Colour = Yellow.Colour * 0.8f } : k.Chance(0.2f) ? Dark : Steel, 8);
            if (slot && j % 3 == 1 && slip) k.Wedge(new Vector3(x, floor - 10, z), new Vector3(tx * 0.8f, 34, tz * 0.5f), new(0.55f, 0.7f), Yellow with { Rust = 0.4f });
            if (!slot && k.Chance(0.10f)) k.Block(new Vector3(x + k.R(-6, 6), floor + 5, z + k.R(-6, 6)), new Vector3(k.R(8, 22), k.R(7, 18), k.R(8, 26)), k.Chance(0.3f) ? Red : k.Chance(0.4f) ? Light : Dark, 8);
        }
        for (int j = 0; j <= bays; j++) k.Beam(new Vector3(-hw - 30, floor - 22, z0 + j * Bay), new Vector3(hw + 30, floor - 22, z0 + j * Bay), 12, 26, Y, Dark); foreach (float x in new[] { -0.8f, -0.4f, 0.4f, 0.8f }) k.Beam(new Vector3(x * hw, floor - 44, z0), new Vector3(x * hw, floor - 44, -z0), 18, 26, Y, Dark);
        foreach (int s in new[] { -1, 1 })
        {
            for (int j = 0; j < bays; j++)
            {
                float z = z0 + (j + 0.5f) * Bay, x = s * (hw + Wall / 2); k.Block(new Vector3(x, mid - 8, z), new Vector3(Wall * 0.62f, h - 16, Bay - 3), j % 5 == 2 ? Light with { Colour = Light.Colour * 0.6f } : Steel); // the wall itself
                k.Wedge(new Vector3(s * (hw + Wall * 0.92f), floor - 30, z - Bay * 0.5f), new Vector3(Wall * 0.7f, h + 14, 13), new(0.35f, 1), Dark); // a buttress outside, and a post inside
                k.Block(new Vector3(s * (hw + 9), mid, z - Bay * 0.5f), new Vector3(18, h, 11), Dark);
                foreach (float f in new[] { 0.30f, 0.62f }) { float y = floor + h * f; k.Block(new Vector3(s * (hw + 5), y, z), new Vector3(22, 3, Bay - 2), Light with { Colour = Light.Colour * 0.7f }); k.Beam(new Vector3(s * (hw - 5), y + 7, z - Bay / 2), new Vector3(s * (hw - 5), y + 7, z + Bay / 2), 1, 1, Y, Yellow, false); }
                int what = (int)(k.R() * 8); float py = floor + h * k.R(0.38f, 0.55f); // doors, machines, windows on the inner side
                if (what < 2) k.Block(new Vector3(s * (hw + 12), floor + h * 0.15f, z), new Vector3(16, h * 0.24f, Bay * 0.5f), Yellow with { Rust = 0.4f }); else if (what < 4) k.Block(new Vector3(s * (hw + 10), py, z), new Vector3(26, h * 0.14f, Bay * 0.6f), Dark); else if (what < 6) for (int q = 0; q < 6; q++) k.Block(new Vector3(s * (hw + 17.6f), floor + h * 0.80f, z + (q - 2.5f) * 10), new Vector3(3, 5, 6), new SpaceKit.Paint(new Color(1f, 0.86f, 0.6f), 0, 0, 0.13f, 0));
                for (int q = 0; q < 3; q++) if (k.Chance(0.6f)) k.Block(new Vector3(s * (hw + Wall * k.R(0.84f, 0.95f)), floor + h * k.R(0.12f, 0.85f), z + k.R(-20, 20)), new Vector3(k.R(16, 40), k.R(14, 60), k.R(16, 44)), k.Chance(0.25f) ? Light : Dark); // machines outside
                var lamp = new Vector3(s * (hw - 2), top - 14, z); k.Lamp(lamp, new Vector3(-s, 0.25f, 0.2f), 11, White, 1); k.Shine(lamp, new Vector3(-s * 0.6f, -1, 0), White, 15f, 380);
            }
            for (int q = 0; q < 3; q++) k.Pipe(new Vector3(s * (hw + Wall * 1.02f), floor + 40 + q * 17, z0 + 10), new Vector3(s * (hw + Wall * 1.02f), floor + 40 + q * 17, -z0), 5.5f, q == 1 ? Bone : Light, 8);
            k.Block(new Vector3(s * (hw + Wall * 0.42f), top - 4, 0), new Vector3(Wall * 0.84f, 8, length), Steel); k.Beam(new Vector3(s * (hw + 14), top + 5, z0), new Vector3(s * (hw + 14), top + 5, -z0), 7, 9, Y, Light); k.Beam(new Vector3(s * (hw + 50), top + 5, z0), new Vector3(s * (hw + 50), top + 5, -z0), 7, 9, Y, Light); // the rails of the gantries
            Hazard(k, new Vector3(s * (hw + 1), top - 3, z0), new Vector3(s * (hw + 1), top - 3, -z0), 9, 4, Y, 20);
            { // the towers beside the mouth
                var t = new Vector3(s * (hw + Wall / 2), floor - 40, z0 - 26); k.Wedge(t, new Vector3(Wall * 1.25f, h + 120, 84), new(0.8f, 0.7f), Steel); k.Block(t + new Vector3(0, h + 132, 0), new Vector3(Wall * 1.35f, 24, 74), Light); k.Block(t + new Vector3(0, h + 152, 0), new Vector3(Wall * 0.7f, 18, 44), Dark);
                for (int q = 0; q < 5; q++) { float y = floor + 10 + q * h * 0.21f; Hazard(k, t with { Y = y } + new Vector3(-Wall * 0.56f, 0, -40 + q * 2), t with { Y = y } + new Vector3(Wall * 0.56f, 0, -40 + q * 2), 12, 5, Y, 12); }
                k.Pipe(t + new Vector3(0, h + 160, 0), t + new Vector3(0, h + 230, 0), 2.4f, Light, 6, 1); k.Lamp(t + new Vector3(-s * Wall * 0.4f, h + 118, -44), new Vector3(-s * 0.5f, -0.6f, -1), 13, Cold, 1); k.Shine(t + new Vector3(-s * Wall * 0.4f, h + 118, -44), new Vector3(-s, -1, 0.4f), Cold, 26, 600); k.Lamp(t + new Vector3(0, h + 232, 0), Y, 6, Signal, 0.8f);
            }
        }
        { // the closed end
            float z = -z0 + 40; k.Block(new Vector3(0, mid - 4, z), new Vector3(wide + Wall * 1.7f, h, 74), Steel); for (int i = 0; i <= 10; i++) k.Wedge(new Vector3((i / 10f - 0.5f) * wide, floor - 20, z - 42), new Vector3(16, h + 10, 26), new(1, 0.4f), Dark);
            k.Block(new Vector3(0, floor + h * 0.30f, z - 40), new Vector3(wide * 0.34f, h * 0.55f, 10), Yellow with { Rust = 0.4f }); k.Block(new Vector3(0, floor + h * 0.30f, z - 46), new Vector3(wide * 0.29f, h * 0.48f, 4), Dark); Hazard(k, new Vector3(-hw, top + 2, z - 38), new Vector3(hw, top + 2, z - 38), 12, 6, Y, 20);
            k.Wedge(new Vector3(-wide * 0.28f, top, z), new Vector3(120, 62, 70), new(0.86f, 0.8f), Light); k.Block(new Vector3(-wide * 0.28f, top + 70, z - 6), new Vector3(150, 18, 84), Dark); for (int q = 0; q < 11; q++) k.Block(new Vector3(-wide * 0.28f + (q - 5) * 13, top + 70, z - 49), new Vector3(9, 7, 2), new SpaceKit.Paint(new Color(1f, 0.9f, 0.68f), 0, 0, 0.25f, 0));
            foreach (float x in new[] { 0.05f, 0.22f, 0.39f }) k.Tank(new Vector3(x * wide, top + 34, z - 26), new Vector3(x * wide, top + 34, z + 60), 30, Bone, Steel);
            foreach (float x in new[] { -0.4f, -0.13f, 0.13f, 0.4f }) { var at = new Vector3(x * wide, top - 12, z - 56); k.Lamp(at, new Vector3(0, -0.8f, -1), 11, White, 1); k.Shine(at, new Vector3(0, -0.7f, -1), White, 22, 520); }
        }
    }

    /// <summary>A gantry that runs on a dock's rails: a lattice bridge across, legs, a crab with a plate hanging from it. It is a mesh of its own, because it moves.</summary>
    public static void Gantry(SpaceKit k, float wide = 700, float top = 130, float crab = 0.2f, bool load = true)
    {
        float hw = wide / 2 + 32, y = top + 96; k.Truss(new Vector3(-hw - 60, y, 0), new Vector3(hw + 60, y, 0), 46, 40, Y, 4.5f, Yellow with { Rust = 0.3f, Plate = 0 }, 22);
        foreach (int s in new[] { -1, 1 }) { foreach (int e in new[] { -1, 1 }) { k.Beam(new Vector3(s * (hw - 18), top + 10, e * 52), new Vector3(s * hw, y - 18, e * 20), 9, 12, X, Yellow); k.Beam(new Vector3(s * (hw + 18), top + 10, e * 52), new Vector3(s * hw, y - 18, e * 20), 9, 12, X, Yellow); } k.Block(new Vector3(s * hw, top + 12, 0), new Vector3(58, 12, 128), Dark); k.Block(new Vector3(s * (hw + 40), y + 30, 0), new Vector3(60, 28, 44), Light); }
        var c = new Vector3(crab * wide, y + 26, 0); k.Block(c, new Vector3(52, 22, 60), Red); k.Block(c + Y * 18, new Vector3(30, 14, 40), Dark); foreach (int s in new[] { -1, 1 }) foreach (int e in new[] { -1, 1 }) k.Pipe(c + new Vector3(s * 18, -20, e * 18), c + new Vector3(s * (load ? 26 : 8), -118, e * (load ? 40 : 8)), 0.9f, Black, 5);
        if (load) k.Block(c + new Vector3(0, -122, 0), new Vector3(70, 6, 104), Bone); else k.Block(c + new Vector3(0, -124, 0), new Vector3(24, 14, 24), Yellow);
        for (int i = 0; i < 6; i++) { var at = new Vector3((i / 5f - 0.5f) * wide, y - 24, 0); k.Lamp(at, -Y, 8, White, 0.9f); k.Shine(at, -Y, White, 13, 320); } k.Lamp(new Vector3(-hw - 60, y + 26, 0), Y, 6, Signal, 0.7f); k.Lamp(new Vector3(hw + 60, y + 26, 0), Y, 6, Signal, 0.7f);
    }

    /// <summary>A piece of the yard's spine along X: a box girder with ring frames, halls, tanks, pipes and cooling fins.</summary>
    public static void Spine(SpaceKit k, float x0, float x1, float wide = 230)
    {
        float len = x1 - x0, hw = wide / 2; int n = Math.Max(2, (int)MathF.Round(len / 90)); float step = len / n; k.Truss(new Vector3(x0, 0, 0), new Vector3(x1, 0, 0), wide * 0.72f, 190, Y, 9, Steel, n);
        k.Block(new Vector3((x0 + x1) / 2, -10, 0), new Vector3(len, 104, wide * 0.44f), Dark); foreach (int s in new[] { -1, 1 }) for (int q = 0; q < 3; q++) k.Pipe(new Vector3(x0, 62 + q * 5, s * (28 + q * 15)), new Vector3(x1, 62 + q * 5, s * (28 + q * 15)), 6, q == 0 ? Bone : q == 1 ? Light : Red, 8);
        for (int i = 0; i <= n; i++)
        {
            float x = x0 + i * step; foreach (int s in new[] { -1, 1 }) { k.Beam(new Vector3(x, -112, s * hw * 0.8f), new Vector3(x, 112, s * hw * 0.8f), 15, 22, Z, Steel); k.Beam(new Vector3(x, s * 106, -hw * 0.86f), new Vector3(x, s * 106, hw * 0.86f), 15, 20, Y, Steel); }
            var lamp = new Vector3(x, 124, 0); k.Lamp(lamp, Y, 7, i % 3 == 0 ? Signal : White, 0.8f); if (i == n) break; float m = x + step / 2;
            foreach (int s in new[] { -1, 1 })
            {
                float id = k.R(); if (id < 0.34f) { k.Block(new Vector3(m, k.R(-30, 40), s * hw * 0.9f), new Vector3(step * 0.86f, k.R(70, 130), 62), id < 0.1f ? Yellow with { Rust = 0.4f } : id < 0.22f ? Light : Steel); for (int q = 0; q < 7; q++) k.Block(new Vector3(m + (q - 3) * step * 0.11f, k.R(-10, 20), s * (hw * 0.9f + 31.5f)), new Vector3(5, 4, 1.4f), new SpaceKit.Paint(new Color(1f, 0.88f, 0.64f), 0, 0, 0.2f, 0)); }
                else if (id < 0.58f) k.Tank(new Vector3(m - step * 0.28f, 10, s * hw * 0.98f), new Vector3(m + step * 0.28f, 10, s * hw * 0.98f), 36, id < 0.46f ? Bone : Light, Steel); else if (id < 0.74f) for (int q = 0; q < 4; q++) k.Block(new Vector3(m + (q - 1.5f) * step * 0.2f, 20, s * (hw + 40)), new Vector3(2.4f, 120, 110), Light with { Rust = 0.15f });
                var at = new Vector3(m, 100, s * hw * 0.7f); k.Shine(at + new Vector3(0, 60, s * 50), new Vector3(0, -1, -s * 0.6f), White, 12, 260);
            }
            if (k.Chance(0.5f)) { k.Wedge(new Vector3(m, 110, 0), new Vector3(step * 0.7f, k.R(24, 60), 80), new(0.8f, 0.8f), k.Chance(0.3f) ? Light : Dark); }
        }
        foreach (float x in new[] { x0, x1 }) { float s = x == x0 ? -1 : 1; k.Block(new Vector3(x + s * 8, 0, 0), new Vector3(20, 236, wide * 0.98f), Steel); foreach (float y in new[] { -78f, 0f, 78f }) Hazard(k, new Vector3(x + s * 20, y, -hw * 0.9f), new Vector3(x + s * 20, y, hw * 0.9f), 14, 5, Y, 16); foreach (int e in new[] { -1, 1 }) { var at = new Vector3(x + s * 22, 104, e * hw * 0.8f); k.Lamp(at, new Vector3(s, -0.3f, 0), 13, Cold, 1); } }
    }

    static readonly SpaceKit.Paint[] Boxes = [Yellow, Red, Bone, Steel, new(0.10f, 0.19f, 0.17f, 0.3f), Light, new(0.22f, 0.15f, 0.10f, 0.4f), Bone, Yellow];
    /// <summary>A block of containers in a frame: nx along X, ny up, nz along Z; some places are empty.</summary>
    public static void Stack(SpaceKit k, int nx, int ny, int nz, float full = 0.86f)
    {
        var one = new Vector3(27, 27, 82); var cell = new Vector3(33, 32, 90); var half = new Vector3(nx * cell.X, ny * cell.Y, nz * cell.Z) / 2; int colour = 0;
        for (int z = 0; z < nz; z++) for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++)
        {
            if (k.Chance(0.45f)) colour = (int)(k.R() * Boxes.Length); if (!k.Chance(full - 0.10f * y / ny)) continue; if (x > 0 && x < nx - 1 && y > 0 && y < ny - 1 && z > 0 && z < nz - 1) continue; // nobody sees the inner ones
            var at = new Vector3((x + 0.5f) * cell.X, (y + 0.5f) * cell.Y, (z + 0.5f) * cell.Z) - half; k.Container(at, Z, Y, one, Boxes[colour] with { Colour = Boxes[colour].Colour * k.R(0.75f, 1.1f) }, y < ny - 1);
        }
        for (int z = 0; z <= nz; z++) { float w = z * cell.Z - half.Z; for (int x = 0; x <= nx; x += nx) k.Beam(new Vector3(x * cell.X - half.X, -half.Y - 12, w), new Vector3(x * cell.X - half.X, half.Y + 10, w), 6, 6, X, Dark); foreach (int s in new[] { -1, 1 }) k.Beam(new Vector3(-half.X, s * (half.Y + 8), w), new Vector3(half.X, s * (half.Y + 8), w), 6, 6, Y, Dark); }
        for (int x = 0; x <= nx; x += nx) foreach (int s in new[] { -1, 1 }) { k.Beam(new Vector3(x * cell.X - half.X, s * (half.Y + 8), -half.Z), new Vector3(x * cell.X - half.X, s * (half.Y + 8), half.Z), 7, 7, Y, Dark); foreach (int e in new[] { -1, 1 }) k.Lamp(new Vector3(x * cell.X - half.X, half.Y + 16, e * half.Z), Y, 6, s > 0 ? White : Signal, 0.7f); }
    }

    /// <summary>A town of containers: blocks of uneven height on a lattice floor, straight streets between them with lamps on masts, a crane that straddles one of them. It lies along Z, 1,560 m long and 720 m wide.</summary>
    public static void Terminal(SpaceKit k)
    {
        const float Road = 66; int[] wide = [6, 8, 5], deep = [4, 3, 4, 3]; float W = wide.Sum() * 33 + Road * 2, L = deep.Sum() * 90 + Road * 3, foot = -96; var was = k.At; float x0 = -W / 2;
        for (int a = 0; a < wide.Length; a++)
        {
            float z0 = -L / 2; for (int b = 0; b < deep.Length; b++)
            {
                int id = a * 4 + b, high = new[] { 4, 7, 3, 6, 6, 2, 8, 5, 3, 6, 5, 4 }[id]; float mx = x0 + wide[a] * 16.5f, mz = z0 + deep[b] * 45; k.At = was * new Transform3D(Basis.Identity, new Vector3(mx, foot + high * 16, mz)); if (id == 5) { k.At = was * new Transform3D(Basis.Identity, new Vector3(mx, foot + 60, mz)); Tanks(k, 2, 1, 50); } else Stack(k, wide[a], high, deep[b], 0.90f); z0 += deep[b] * 90 + Road;
            }
            x0 += wide[a] * 33 + Road;
        }
        k.At = was; for (float z = -L / 2; z <= L / 2 + 1; z += L / 14) k.Beam(new Vector3(-W / 2 - 16, foot - 22, z), new Vector3(W / 2 + 16, foot - 22, z), 12, 20, Y, Dark); for (int i = 0; i <= 6; i++) k.Beam(new Vector3((i / 6f - 0.5f) * W, foot - 40, -L / 2 - 20), new Vector3((i / 6f - 0.5f) * W, foot - 40, L / 2 + 20), 14, 22, Y, Steel);
        x0 = -W / 2; for (int a = 0; a < 2; a++) { x0 += wide[a] * 33 + Road; float x = x0 - Road / 2; k.Block(new Vector3(x, foot - 9, 0), new Vector3(Road * 0.8f, 5, L), Dark with { Plate = 1 }); Hazard(k, new Vector3(x, foot - 5, -L / 2), new Vector3(x, foot - 5, L / 2), 1.5f, 3, Y, 24); for (float z = -L / 2 + 40; z < L / 2; z += 130) { k.Pipe(new Vector3(x + 26, foot - 8, z), new Vector3(x + 26, foot + 120, z), 2.2f, Light, 6, 1.2f); var at = new Vector3(x + 22, foot + 121, z); k.Lamp(at, new Vector3(-0.3f, -1, 0), 10, White, 1); k.Shine(at, -Y, White, 20, 300); } }
        { float z0 = -L / 2; for (int b = 0; b < 3; b++) { z0 += deep[b] * 90 + Road; k.Block(new Vector3(0, foot - 9, z0 - Road / 2), new Vector3(W, 5, Road * 0.8f), Dark); } }
        k.At = was * new Transform3D(Basis.Identity, new Vector3(-W / 2 + 6 * 33 + Road / 2 + 120, 0, -L * 0.12f)); foreach (int s in new[] { -1, 1 }) foreach (int e in new[] { -1, 1 }) k.Beam(new Vector3(s * 175, foot - 10, e * 34), new Vector3(s * 175, 210, e * 26), 11, 13, X, Yellow); k.Truss(new Vector3(-240, 226, 0), new Vector3(260, 226, 0), 44, 36, Y, 4.5f, Yellow with { Plate = 0 }, 14); k.Block(new Vector3(60, 250, 0), new Vector3(46, 20, 52), Red); k.Container(new Vector3(60, 150, 0), Z, Y, new Vector3(27, 27, 82), Bone); foreach (int s in new[] { -1, 1 }) k.Pipe(new Vector3(60 + s * 10, 165, 0), new Vector3(60 + s * 10, 240, 0), 1, Black, 5); foreach (float x in new[] { -200f, -80, 40, 160 }) { var at = new Vector3(x, 204, 0); k.Lamp(at, -Y, 11, White, 1); k.Shine(at, -Y, White, 24, 420); } k.Lamp(new Vector3(-240, 252, 0), Y, 7, Signal, 0.9f); k.Lamp(new Vector3(260, 252, 0), Y, 7, Signal, 0.9f); k.At = was;
    }

    /// <summary>A crane on a mast: a long lattice arm with a counterweight. The arm turns, so it is a mesh of its own.</summary>
    public static void Arm(SpaceKit k, float reach)
    {
        k.Truss(new Vector3(0, 0, 60), new Vector3(0, 0, -reach), 22, 22, Y, 3.2f, Yellow with { Plate = 0 }); k.Block(new Vector3(0, -6, 74), new Vector3(38, 40, 44), Dark); k.Block(new Vector3(0, 22, 0), new Vector3(30, 22, 30), Light); k.Beam(new Vector3(0, 12, 0), new Vector3(0, 74, 4), 6, 8, Z, Yellow); k.Pipe(new Vector3(0, 74, 4), new Vector3(0, 12, -reach * 0.7f), 0.9f, Black, 5); k.Pipe(new Vector3(0, 74, 4), new Vector3(0, 12, 70), 0.9f, Black, 5);
        k.Pipe(new Vector3(0, -10, -reach * 0.84f), new Vector3(0, -96, -reach * 0.84f), 0.9f, Black, 5); k.Block(new Vector3(0, -102, -reach * 0.84f), new Vector3(20, 12, 20), Red); k.Lamp(new Vector3(0, 14, -reach), Y, 6, Signal, 0.8f); k.Lamp(new Vector3(0, -14, -reach * 0.5f), -Y, 8, White, 0.9f);
    }
    public static void Mast(SpaceKit k, float from, float to) { k.Truss(new Vector3(0, from, 0), new Vector3(0, to, 0), 30, 30, Z, 4, Yellow with { Plate = 0 }); k.Block(new Vector3(0, to, 0), new Vector3(42, 14, 42), Dark); k.Block(new Vector3(0, from, 0), new Vector3(90, 26, 90), Steel); }

    /// <summary>Round tanks in a frame.</summary>
    public static void Tanks(SpaceKit k, int nx, int nz, float r)
    {
        for (int x = 0; x < nx; x++) for (int z = 0; z < nz; z++) { var at = new Vector3((x - (nx - 1) / 2f) * r * 2.3f, 0, (z - (nz - 1) / 2f) * r * 3.6f); k.Tank(at + Z * r * -1.1f, at + Z * r * 1.1f, r, k.Chance(0.25f) ? Yellow with { Rust = 0.35f } : Bone, Steel); }
        float hx = nx * r * 1.15f + 12, hz = nz * r * 1.8f + 10; foreach (int s in new[] { -1, 1 }) { k.Beam(new Vector3(-hx, s * r * 1.12f, -hz), new Vector3(-hx, s * r * 1.12f, hz), 10, 10, Y, Dark); k.Beam(new Vector3(hx, s * r * 1.12f, -hz), new Vector3(hx, s * r * 1.12f, hz), 10, 10, Y, Dark); for (int z = 0; z <= nz; z++) { float w = (z / (float)nz * 2 - 1) * hz; k.Beam(new Vector3(-hx, s * r * 1.12f, w), new Vector3(hx, s * r * 1.12f, w), 9, 9, Y, Dark); k.Beam(new Vector3(s * hx, -r * 1.12f, w), new Vector3(s * hx, r * 1.12f, w), 9, 9, X, Dark); k.Lamp(new Vector3(s * hx, r * 1.2f, w), Y, 6, White, 0.8f); } }
    }
}
