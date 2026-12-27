using System;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceForm;

namespace PraedraViewer.Battle.Space.Maps;

/// <summary>The ice of a comet that broke: great flat floes and the bergs that came off them. Shapes in kilometres.</summary>
public static class IceForms
{
    /// <summary>One piece of a plate that broke. How far a place lies outside the piece (below 0: inside), seen from above in the plate as it was, whole: so the shores of two neighbours fit into each other.</summary>
    public delegate float Outline(Vector2 whole);

    /// <summary>A crack that runs from the middle of the plate outward at so many degrees (from the east over the north): how far a place lies on the one side of it. Both neighbours ask the same one.</summary>
    public static float Crack(Vector2 whole, float degrees, int seed)
    {
        float a = Mathf.DegToRad(degrees); var out_ = new Vector2(MathF.Cos(a), MathF.Sin(a)); float along = whole.Dot(out_), beside = out_.Cross(whole);
        return beside + 0.30f * Wave(new Vector3(along * 0.8f, seed, 3.3f), 401) + 0.10f * Wave(new Vector3(along * 2.3f, seed, 7.1f), 402) + 0.028f * Wave(new Vector3(along * 7, seed, 1.7f), 403);
    }

    /// <summary>
    /// A floe: a piece of the plate, its middle, half its size, its top and its foot, all in kilometres. One great crack goes through all of it, a few smaller ones leave that, and hair cracks lie in patches. Drifts, frozen hard and as clear as the rest, lie over a part of it (snow: 1 over all of it, -1 none)
    /// and have buried the cracks. White is only where it broke (space_body.gdshader, ICE).
    /// </summary>
    public static SpaceForm Floe(int seed, Outline piece, Vector2 middle, Vector2 half, float top, float foot, float fine, float peaks = 0, float snow = 0)
    {
        int s = seed * 23; var off = new Vector3(seed * 1.31f, 0, seed * 0.77f); float lies = (half.X > half.Y ? 0 : MathF.PI / 2) + (Hash(seed, 3, 0, 9) - 0.5f) * 0.9f; var way = new Vector2(MathF.Cos(lies), MathF.Sin(lies)); // the great crack runs along the floe
        (float D, float Crack, float Up, float Broke, float Edge) At(Vector3 p)
        {
            var here = new Vector3(p.X, 0, p.Z); var bent = new Vector2(p.X + 0.09f * Wave(here * 1.7f + off, s), p.Z + 0.09f * Wave(here * 1.7f + off, s + 1)); var flat = new Vector3(bent.X, 0.5f, bent.Y);
            var (a, b, who) = Cells(new Vector3(flat.X * 0.58f + 0.10f * Wave(here * 3.7f + off, s + 22), 0.5f, flat.Z * 0.80f + 0.10f * Wave(here * 3.7f + off, s + 23)) + off, s + 2); var (a2, b2, who2) = Cells(new Vector3(flat.X * 5.2f, 0.5f, flat.Z * 5.2f) + off, s + 3); float gap = (b - a) / 0.69f, gap2 = (b2 - a2) / 5.2f;
            float edge = piece(new Vector2(p.X + middle.X, -p.Z + middle.Y)) + 0.05f * ((who2 & 255) / 255f - 0.4f); // small plates have come off the rim
            float under = Math.Max(0, top - p.Y), wall = edge + 0.02f + under * 0.10f - 0.045f * Soft(0.10f, 0.22f, under) + 0.030f * Crests(new Vector3(flat.X * 6, p.Y * 2.2f, flat.Z * 6), 3, s + 6) + 0.035f * Soft(0.0f, 0.05f, gap2) * ((who2 >> 9 & 255) / 255f - 0.5f); // a foot that stands out under the top edge, and flutes
            float drift = Math.Clamp(Soft(0.05f, 0.42f, Waves(new Vector3(p.X * 0.62f, 3, p.Z * 0.80f) + off, 3, s + 14) + 0.55f * snow), 0, 1); // where snow lies thick
            float along = p.X * way.X + p.Z * way.Y, beside = MathF.Abs(p.Z * way.X - p.X * way.Y + 0.24f * Wave(new Vector3(along * 0.9f, seed, 5), s + 11) + 0.07f * Wave(new Vector3(along * 3.1f, seed, 9), s + 12) + 0.018f * Wave(new Vector3(along * 11, seed, 2), s + 13));
            float great = Soft(0.075f + 0.045f * Wave(new Vector3(along * 1.4f, seed, 1), s + 16), 0.018f, beside), some = 0.5f + 0.5f * Wave(here * 0.9f + off, s + 5), middling = Soft(0.024f + 0.030f * some, 0.002f, gap) * Soft(0.38f, 0.62f, some) * (1 - 0.92f * drift), hair = Soft(0.011f, 0, gap2) * Soft(0.10f, 0.35f, Wave(here * 1.15f + off, s + 17)) * (1 - drift);
            float open = Math.Max(great * (1 - 0.35f * drift), 0.42f * middling), ridge = Soft(0.10f, 0.0f, gap) * Soft(0.30f, 0.14f, some), wave = p.X * 0.83f + p.Z * 0.56f + 0.16f * Wave(here * 1.3f + off, s + 20), dune = Wave(new Vector3(wave * 4.4f, 7, (p.Z * 0.83f - p.X * 0.56f) * 1.1f), s + 21); // dunes lie across the wind, one side long, the other steep
            float up = top + 0.050f * ((who >> 9 & 255) / 255f - 0.5f) * ((who >> 9 & 255) < 128 ? 1 : Soft(0, 0.06f, gap)) /* a high plate slopes down to its edge, for a sheer step climbs aslant like a stair; a low one stays low, else the leaning floe reaches farther out than its circles in the ground file */ + 0.012f * ((who2 >> 17 & 255) / 255f - 0.5f) * Soft(0, 0.02f, gap2) * ((who2 >> 5 & 3) == 0 ? 2.5f : 0.2f) * (1 - drift) + 0.075f * ridge * (0.4f + Crests(new Vector3(p.X * 8, 0, p.Z * 8), 2, s + 8)) * (1 - 0.6f * drift) + 0.016f * Waves(new Vector3(p.X * 1.7f, 0, p.Z * 3.6f), 4, s + 9) + drift * (0.022f + 0.034f * (dune + 0.35f * MathF.Abs(dune)));
            up += peaks * Soft(0.10f, 0.45f, Waves(new Vector3(p.X * 0.8f + 0.5f * p.Z, 0, p.Z * 0.8f) + off, 3, s + 18)) * (0.25f + Crests(new Vector3(p.X * 3.1f, 0, p.Z * 3.1f), 3, s + 19) + 0.6f * ((who2 >> 21 & 255) / 255f - 0.5f)) * Soft(0.0f, -0.25f, edge) - 0.30f * open - 0.014f * hair - 0.05f * Soft(-0.07f, 0.02f, edge);
            return (Most(Most(wall, p.Y - up, 0.008f), foot + 0.10f * Wave(p * 2 + off, s + 12) - p.Y, 0.03f) * 0.7f, open, up, Math.Min(-edge, Math.Min(beside - 0.075f, gap - 0.015f - 0.030f * some + 0.5f * Soft(0.55f, 0.40f, some))), edge);
        }
        return Make(p => At(p).D, new Vector3(half.X + 0.1f, Math.Max(top + peaks * 1.6f, -foot) + 0.14f, half.Y + 0.1f), 1 / fine, 0.12f, 0.09f, (p, n) =>
        {
            var a = At(p); float deep = Soft(0.02f, 0.16f, a.Up + 0.24f * a.Crack - p.Y);
            float side = Soft(0.60f, 0.30f, n.Y) * Soft(-0.26f, -0.12f, a.Edge); // on the floe's own sides, not in its cracks, the same number says where cold light comes out
            return (Math.Max(Math.Clamp(a.Broke, 0, 1), side) /* how far it is from where the ice broke: the drawing makes the white rim of it, dot by dot. As white on the corners it had teeth */, Math.Max(a.Crack * deep, deep * 0.45f * Soft(0.4f, 0.0f, MathF.Abs(n.Y))));
        }, p => p.Y > foot + 0.10f * Wave(p * 2 + off, s + 12) + 0.02f); // nobody ever sees it from below
    }

    /// <summary>A berg: a block that broke along flat faces, melted into hollows on one side. About 1 in radius.</summary>
    public static SpaceForm Berg(int seed, float fine = 40, Vector3? stretch = null)
    {
        var r = SpaceLook.Rng(seed * 7 + 2); var long3 = stretch ?? new Vector3(1.2f, 0.75f, 0.85f); var cuts = Enumerable.Range(0, 13).Select(_ => (N: Toward(r), D: 0.50f + 0.38f * (float)r())).ToArray(); int s = seed * 29;
        float F(Vector3 q)
        {
            var p = q / long3; float d = p.Length() - 1; if (d > 0.6f) return d * 0.7f; var bent = p + new Vector3(Wave(p * 1.7f, s), Wave(p * 1.7f, s + 1), Wave(p * 1.7f, s + 2)) * 0.07f; foreach (var (n, at) in cuts) d = Most(d, bent.Dot(n) - at, 0.012f);
            var (a, b, who) = Cells(bent * new Vector3(3.2f, 1.8f, 3.2f) + Vector3.One * seed, s + 3); d += ((who & 255) / 255f - 0.5f) * 0.09f * Soft(0, 0.06f, b - a) + 0.05f * Soft(0.07f, 0, b - a); d += 0.10f * Soft(-0.2f, 0.6f, p.X) * Math.Max(0, Wave(bent * 3.1f, s + 4)); return (d - 0.012f * Wave(p * 11, s + 5)) * 0.7f;
        }
        return Make(F, long3 * 1.15f, 1 / fine, 0.30f, 0.32f, (p, n) => (0, 0));
    }

    /// <summary>
    /// A giant of the ring: a block as long as a mountain that broke along flat faces. Half its length and breadth at the height of the ships (about it 0), how high it stands over that and how far down it goes, in kilometres. Tip: so many radians it lies over on its side, about its length; it is as broad and as high
    /// for all that. Low: of that height so much stays, for one that would hide ships from a low view. Part: 0 all of it; -1 and 1 the two halves of one that broke across, so far apart. Sun: where the light comes from, as the block lies: it comes through where the ice is thin.
    /// </summary>
    public static SpaceForm Giant(int seed, float half, float broad, float high, float deep, Vector3 sun, float fine, float tip = 0, int part = 0, float apart = 0, Broke broke = Broke.Slab, float low = 1)
    {
        int s = seed * 37 + 900; var r = SpaceLook.Rng(seed * 13 + 5); float R() => (float)r(); int many = 7 + seed % 3; float first = R() * MathF.Tau, ct = MathF.Cos(tip), st = MathF.Sin(tip), lies = MathF.Abs(st);
        // as it was when it still lay flat: its old top and foot are two level faces, everything else is broken
        float old = lies < 0.1f ? high : broad * lies, wide = lies < 0.1f ? broad : Math.Max((high - old * MathF.Abs(ct)) / lies, broad * MathF.Abs(ct) * 1.12f); var sides = new (Vector3 N, float D)[many];
        for (int i = 0; i < many; i++)
        {
            float a = first + (i + 0.55f * (R() - 0.5f)) * MathF.Tau / many, c = MathF.Cos(a), t = MathF.Sin(a), far = MathF.Pow(MathF.Pow(MathF.Abs(c) * half, 1.7f) + MathF.Pow(MathF.Abs(t) * wide, 1.7f), 1 / 1.7f) * (0.90f + 0.10f * R()), up = lies < 0.1f ? 0.06f + 0.34f * R() * R() + (i % 3 == 0 ? 0.16f : 0) : 0.24f * (R() - 0.5f); // no wall is upright, one in three lies far back
            var n = new Vector3(c, up, t).Normalized(); sides[i] = (n, far * n.X * c + far * n.Z * t);
        }
        // the old top: one great face, a little aslant; a second one that takes a shoulder off; a step where a slab came away
        float b1 = R() * MathF.Tau, b2 = b1 + 2.2f + R(), b3 = R() * MathF.Tau; var top = new Vector3(0.13f * MathF.Cos(b1), 1, 0.13f * MathF.Sin(b1)).Normalized(); var shoulder = new Vector3(0.55f * MathF.Cos(b2), 1, 0.55f * MathF.Sin(b2)).Normalized(); float cut = old * 0.96f + 0.20f * wide; var step = new Vector2(MathF.Cos(b3), MathF.Sin(b3)); float from = (0.10f + 0.25f * R()) * wide, fall = old * (0.22f + 0.2f * R()), corner = (0.05f + 0.25f * R()) * half; var aside = new Vector2(-step.Y, step.X); var second = (step + 0.95f * aside).Normalized(); // no two of them broke the same way, or nine blocks are nine loaves with a cut in them
        (float D, float Edge, float Step, uint Plate, float Up) At(Vector3 at)
        {
            var p = new Vector3(at.X, at.Y * ct + at.Z * st, at.Z * ct - at.Y * st); var bent = p + 0.045f * new Vector3(Wave(p * 1.6f, s), Wave(p * 1.6f, s + 1), Wave(p * 1.6f, s + 2)); var (a, b, who) = Cells(bent * new Vector3(2.6f, 1.7f, 2.6f) + Vector3.One * seed, s + 3); var (a2, b2_, who2) = Cells(bent * new Vector3(8, 5, 8) + Vector3.One * seed, s + 4);
            float chip = 0.075f * ((who & 255) / 255f - 0.5f) + 0.022f * ((who2 & 255) / 255f - 0.5f), side = -9; foreach (var (n, d) in sides) side = Math.Max(side, bent.Dot(n) - d); side += chip + Undercut * Math.Max(0, -at.Y - 0.03f); // flat pieces have come off the walls, and below the ships they go back: a ship close to a wall stands beside it in the picture and not in it
            if (part != 0) side = Math.Max(side, -part * (bent.X + 0.16f * Wave(new Vector3(2, p.Y * 1.1f, p.Z * 1.5f), s + 15) + 0.05f * Wave(new Vector3(5, p.Y * 4, p.Z * 4.6f), s + 16)) + apart + 0.5f * chip); // both halves ask the same break, so they would still fit
            var flat = new Vector2(bent.X, bent.Z); float cleft = flat.Dot(step) - from + 0.10f * Wave(p * 1.3f, s + 7), rough = 0.03f * ((who2 >> 8 & 255) / 255f - 0.5f), down = 0; if (broke == Broke.Corner) cleft = Math.Min(cleft + 0.8f * from, flat.Dot(aside) - corner + 0.12f * Wave(p * 1.1f, s + 8));
            else if (broke == Broke.Stairs) { float next = flat.Dot(second) - from + 0.60f * wide + 0.09f * Wave(p * 1.2f, s + 8); down = 0.8f * Soft(-0.012f, 0.012f, next + rough); if (MathF.Abs(next) < MathF.Abs(cleft)) cleft = next; } else if (broke == Broke.Whole) cleft = -9;
            float steps = down > 0 ? down + (flat.Dot(step) - from + 0.10f * Wave(p * 1.3f, s + 7) > 0 ? 0.8f : 0) : Soft(-0.012f, 0.012f, cleft + rough), over = Math.Max(bent.Dot(top) - old + fall * steps, bent.Dot(shoulder) - cut) + 0.018f * ((who2 >> 16 & 255) / 255f - 0.5f) * Soft(0, 0.05f, b2_ - a2) + 0.010f * Waves(p * 3, 3, s + 9);
            if (lies >= 0.1f) over = Math.Max(over, -bent.Y - old + 0.5f * chip); // lying over, its foot is a wall like the others
            float under = -deep - at.Y + 0.12f * Wave(p * 1.7f, s + 11); return (Most(Most(side, over, 0.010f), under, 0.05f) * 0.75f, Math.Min(-side, MathF.Abs(cleft) + 0.02f), Soft(-0.06f, 0.06f, cleft) * 2 - 1, who2, over);
        }
        float reach = Math.Max(Math.Max(broad * 1.2f, half * 0.75f) + (lies < 0.1f ? 0 : 0.35f), wide * 1.12f);
        Vector3 Raised(Vector3 p) => p.Y > 0 ? new Vector3(p.X, p.Y / low, p.Z) : p; // pressed flat from the height of the ships on: how it is cut there, and so the way round it, stays what it was
        return Make(p => At(Raised(p)).D * low, new Vector3(half * 1.08f, Math.Max(high * low + 0.35f, deep + 0.15f), reach), 1 / fine, 0.35f, 0.12f, (p, n) =>
        {
            var a = At(Raised(p)); float on = (broke switch { Broke.Whole => 0.05f, Broke.Corner => -0.34f, Broke.Stairs => 0.2f, _ => 0.34f }) * a.Step + 0.34f * Waves(new Vector3(p.X * 0.8f, 3, p.Z * 0.8f) + Vector3.One * seed, 2, s + 13) + 0.06f * ((a.Plate & 255) / 255f - 0.5f), frost = Soft(-0.06f, 0.10f, on); // it lies on whole broken plates and mostly on one side of the step: with an even edge it was a map with coasts
            float through = 0, turned = Soft(0.25f, -0.10f, n.Dot(sun)); if (turned > 0 && p.Y > -0.3f) { float thick = 0.5f; foreach (float t in Looks) if (At(Raised(p - n * 0.012f + sun * t)).D > 0) { thick = t; break; } through = turned * MathF.Exp(-thick / 0.13f); } // the light that has come through from the other side
            return (n.Y > 0.6f ? Math.Clamp(a.Edge, 0, 1) * (1 - frost) : 0, MathF.Cbrt(through));
        }, p => p.Y > -deep + 0.03f);
    }
    const float Undercut = 0.45f;
    /// <summary>How the top of a giant broke: a slab came off one side, a slab came off one corner, two came off one after the other, or nothing did.</summary>
    public enum Broke { Slab, Corner, Stairs, Whole }
    static readonly float[] Looks = [0.03f, 0.06f, 0.10f, 0.15f, 0.22f, 0.31f, 0.42f];
}
