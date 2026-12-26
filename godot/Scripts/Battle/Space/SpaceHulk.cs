using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A great hull in code, whole, broken open or half built: frames every few metres, long beams, plates on them, decks and walls inside, towers and guns outside. One number at every place says how whole it is there
/// (<see cref="Whole"/>): plates go first, then the decks, then the long beams, the frames last. So a hole shows what a hull is made of, and the same recipe makes a wreck and a ship on the slip.
/// It lies with its bow at -Z, its roof up, its middle at the origin. Metres; screens only.
/// </summary>
public sealed class SpaceHulk
{
    /// <summary>One place along the hull: where (metres from the bow), half its width, half its height, and how far its middle is lifted.</summary>
    public readonly record struct Station(float Z, float Wide, float High, float Lift = 0);
    /// <summary>A hole: its middle in the hull's own axes, how wide.</summary>
    public readonly record struct Blast(Vector3 At, float R);

    public int Seed = 1; public Station[] Shape; public Vector2[] Ring = Slab; public Blast[] Blasts = [];
    /// <summary>Where the hull is torn off: at the bow end before this many metres, at the stern end behind that many. The tear is this ragged.</summary>
    public float From = -1e6f, To = 1e6f, Ragged = 150;
    /// <summary>How whole it is before the holes: 1 nothing missing, 0.5 many plates gone, 0.2 a skeleton. Bare: more of the same for one part of it (metres from the bow, how whole there).</summary>
    public float Sound = 0.85f; public (float From, float To, float Sound)[] Bare = [];
    public float Frame = 42, Deck = 34; public float Thick = 5; public bool Towers = true, Engines = true; public int Guns = 6; public float Burnt = 0.5f;
    public SpaceKit.Paint Skin = new(0.16f, 0.17f, 0.17f, 0.45f), Second = new(0.10f, 0.11f, 0.115f, 0.35f), Bone = new(0.13f, 0.125f, 0.115f, 0.7f), Mark = new(0.32f, 0.09f, 0.05f, 0.5f);
    /// <summary>Places (metres, the hull's own axes) where a faint light still burns on the decks, and how far round.</summary>
    public Blast[] Alive = [];
    /// <summary>Places where it still burns, slowly.</summary>
    public Blast[] Fires = [];
    /// <summary>A slip's work in progress: what is not there yet was never burnt or bent.</summary>
    public bool Building;
    /// <summary>What befell it: the paint of a part by its place (the hull's own axes) and by how whole it is there.</summary>
    public Func<Vector3, float, SpaceKit.Paint, SpaceKit.Paint> Tale;
    /// <summary>Where somebody has taken the plates off one by one, down to the frames.</summary>
    public Func<Vector3, bool> Taken;
    public float Length => Shape[^1].Z;

    // what a hull looks like from the front, as points of a ring (1 = its half width and half height): the Hand's slab with a rib along its roof and a trench along each side; a round freighter; a keel ship
    public static readonly Vector2[] Slab = Both(new(0.20f, 1.13f), new(0.24f, 1.0f), new(0.66f, 1.0f), new(1.0f, 0.62f), new(1.0f, 0.24f), new(0.85f, 0.17f), new(0.85f, -0.10f), new(1.0f, -0.17f), new(0.96f, -0.55f), new(0.62f, -1.0f));
    public static readonly Vector2[] Round = Enumerable.Range(0, 20).Select(i => Vector2.FromAngle(Mathf.Pi / 2 - (i + 0.5f) * Mathf.Tau / 20) * (i % 5 == 0 ? 1.06f : 1f)).ToArray();
    public static readonly Vector2[] Keel = Both(new(0.55f, 0.86f), new(0.62f, 1.0f), new(0.95f, 0.92f), new(1.0f, 0.55f), new(0.72f, 0.10f), new(0.52f, -0.45f), new(0.16f, -1.0f));
    /// <summary>Points from the roof's middle down to starboard, and the same for port.</summary>
    static Vector2[] Both(params Vector2[] half) => [.. half, .. half.Reverse().Select(p => new Vector2(-p.X, p.Y))];

    // ---------------------------------------------------------------- noise in space

    static float Hash(int x, int y, int z) { uint h = unchecked((uint)(x * 374761393 + y * 668265263 + z * 1442695041)); h = unchecked((h ^ (h >> 13)) * 1274126177u); h ^= h >> 16; return (h & 0xffffff) / 16777216f; }
    /// <summary>Smooth noise from 0 to 1, one bump to a cell.</summary>
    public static float Noise(Vector3 p)
    {
        int X = (int)MathF.Floor(p.X), Y = (int)MathF.Floor(p.Y), Z = (int)MathF.Floor(p.Z); float u = p.X - X, v = p.Y - Y, w = p.Z - Z; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w); static float L(float a, float b, float t) => a + (b - a) * t;
        return L(L(L(Hash(X, Y, Z), Hash(X + 1, Y, Z), u), L(Hash(X, Y + 1, Z), Hash(X + 1, Y + 1, Z), u), v), L(L(Hash(X, Y, Z + 1), Hash(X + 1, Y, Z + 1), u), L(Hash(X, Y + 1, Z + 1), Hash(X + 1, Y + 1, Z + 1), u), v), w);
    }

    /// <summary>How whole the hull is at a place (in its own axes): over 0 its plates are there.</summary>
    public float Whole(Vector3 p)
    {
        var q = p + Vector3.One * (Seed * 131.7f); float z = p.Z + Length / 2, sound = Sound; foreach (var b in Bare) { float k = Mathf.SmoothStep(b.From - 60, b.From + 60, z) * Mathf.SmoothStep(b.To + 60, b.To - 60, z); sound = Mathf.Lerp(sound, b.Sound, k); }
        float broad = Noise(q / 210), fine = Noise(q / 58); if (Building) { broad = 0.5f + (broad - 0.5f) * 0.3f; fine = 0.5f; } float h = (sound - 0.5f) * 1.5f + (broad - 0.5f) * 1.1f + (fine - 0.5f) * 0.55f; if (sound > 0.95f) h = Math.Max(h, 0.3f);
        foreach (var b in Blasts) { float d = p.DistanceTo(b.At) / b.R + (fine - 0.5f) * 0.55f + (broad - 0.5f) * 0.4f; h -= 2.2f * Math.Clamp((1.25f - d) / 0.55f, 0, 1); }
        float inFrom = z - From + (broad - 0.5f) * Ragged + (fine - 0.5f) * Ragged * 0.5f, inTo = To - z + (broad - 0.5f) * Ragged + (fine - 0.5f) * Ragged * 0.5f, end = Math.Min(inFrom, inTo); h -= 2.4f * Math.Clamp(1 - end / Math.Max(40, Ragged), 0, 1); return end < 0 ? -9 : h;
    }
    const float DeckAt = -0.16f, LongAt = -0.55f, FrameAt = -0.85f; // so whole it must be for a deck, a long beam, a frame to be there still

    // ---------------------------------------------------------------- its shape

    Vector2[] _ring; float[] _z;
    Station At(float z) { int i = 0; while (i < Shape.Length - 2 && Shape[i + 1].Z < z) i++; var (a, b) = (Shape[i], Shape[i + 1]); float f = Math.Clamp((z - a.Z) / Math.Max(1, b.Z - a.Z), 0, 1); return new(z, Mathf.Lerp(a.Wide, b.Wide, f), Mathf.Lerp(a.High, b.High, f), Mathf.Lerp(a.Lift, b.Lift, f)); }
    Vector3 On(Station s, Vector2 r, float inside = 0) { var p = new Vector2(r.X * s.Wide, r.Y * s.High); if (inside != 0) p -= new Vector2(r.X * inside, r.Y * inside) / Math.Max(0.4f, r.Length()); return new Vector3(p.X, p.Y + s.Lift, s.Z - Length / 2); }

    /// <summary>Adds the hull to a kit, at the kit's place.</summary>
    public void Build(SpaceKit k)
    {
        // the ring cut into plates of about a frame's width
        float most = Shape.Max(s => s.Wide), tall = Shape.Max(s => s.High); var ring = new List<Vector2>();
        for (int i = 0; i < Ring.Length; i++) { Vector2 a = Ring[i], b = Ring[(i + 1) % Ring.Length]; int n = Math.Max(1, (int)MathF.Round(new Vector2((b.X - a.X) * most, (b.Y - a.Y) * tall).Length() / (Frame * 0.95f))); for (int j = 0; j < n; j++) ring.Add(a.Lerp(b, j / (float)n)); }
        _ring = ring.ToArray(); int m = _ring.Length, bays = Math.Max(2, (int)MathF.Round(Length / Frame)); var st = new Station[bays + 1]; for (int i = 0; i <= bays; i++) st[i] = At(Length * i / bays);
        var pts = new Vector3[bays + 1, m]; var whole = new float[bays + 1, m]; for (int i = 0; i <= bays; i++) for (int j = 0; j < m; j++) { pts[i, j] = On(st[i], _ring[j]); whole[i, j] = Whole(pts[i, j]); }
        Vector3 P(int i, int j) => pts[i, ((j % m) + m) % m]; float W(int i, int j) => whole[i, ((j % m) + m) % m];
        // which bays one can look into
        var open = new bool[bays]; for (int i = 0; i < bays; i++) for (int j = 0; j < m; j++) if (Math.Min(Math.Min(W(i, j), W(i + 1, j)), Math.Min(W(i, j + 1), W(i + 1, j + 1))) < 0.12f || Gone(P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1))) { open[i] = true; break; }
        bool Open(int i) { for (int d = -2; d <= 2; d++) if (i + d >= 0 && i + d < bays && open[i + d]) return true; return false; }

        for (int i = 0; i < bays; i++) for (int j = 0; j < m; j++) Plate(k, i, j, P, W, Open(i), m, bays);
        for (int i = 0; i <= bays; i++) if (Open(Math.Min(i, bays - 1))) Rib(k, i, st[i], P, W, m);
        for (int i = 0; i < bays; i++) if (Open(i)) { Longs(k, i, P, W, m); Decks(k, i, st, bays); }
        foreach (var f in Fires) for (int q = 0; q < 5; q++) { var at = f.At + new Vector3(k.R(-0.5f, 0.5f), k.R(-0.35f, 0.35f), k.R(-0.5f, 0.5f)) * f.R; k.Shine(at, Vector3.Zero, new Color(1, 0.62f, 0.30f), 7, f.R * 1.1f, true); if (q < 3) k.Burn(at, f.R * 0.55f, new Color(1, 0.66f, 0.34f)); }
        foreach (var a in Alive) { var s = At(a.At.Z + Length / 2); var at = new Vector3(a.At.X * 0.3f, s.Lift + s.High * 1.12f, a.At.Z + 30); k.Pipe(at - Vector3.Up * 12, at + Vector3.Up * 34, 1.6f, Bone, 6, 0.8f); k.Lamp(at + Vector3.Up * 36, Vector3.Up, 13, new Color(1, 0.80f, 0.48f), 0.9f); } // the last lamp on its mast
        if (Engines) Stern(k, st[bays]); Dress(k, st, P, W, m, bays); if (!Building) Loose(k, P, W, m, bays);
    }

    SpaceKit.Paint Worn(SpaceKit.Paint p, float whole) => p with { Burnt = Building ? 0 : Math.Clamp(Burnt * (1 - Mathf.SmoothStep(0, 0.55f, whole)), 0, 1) };

    bool Gone(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Taken != null && Taken((a + b + c + d) / 4);
    static Vector3 Out(Vector3 a, Vector3 b, Vector3 d, Vector3 middle) { var n = (b - a).Cross(d - a).Normalized(); return n.Dot((a + b + d) / 3 - middle) < 0 ? -n : n; }

    /// <summary>One bay of the skin between two frames. Where all of it is there it is one plate, raised a little or not; at the edge of a hole it is cut into sixteen scraps that bend outwards.</summary>
    void Plate(SpaceKit k, int i, int j, Func<int, int, Vector3> P, Func<int, int, float> W, bool seen, int m, int bays)
    {
        Vector3 a = P(i, j), b = P(i + 1, j), c = P(i + 1, j + 1), d = P(i, j + 1); if ((c - a).LengthSquared() < 4 || (d - a).LengthSquared() < 1 && (c - b).LengthSquared() < 1) return;
        var mid = new Vector3(0, (a.Y + b.Y + c.Y + d.Y) / 4 * 0.2f, a.Z); var n = Out(a, b, d.DistanceSquaredTo(a) < 1 ? c : d, mid); float low = Math.Min(Math.Min(W(i, j), W(i + 1, j)), Math.Min(W(i, j + 1), W(i + 1, j + 1))); int id = (int)(Hash(i, j, Seed) * 1000); k.Part();
        var p = id % 11 == 0 ? Second : id % 37 == 5 ? Mark : Skin; p = p with { Colour = p.Colour * (0.90f + 0.20f * Hash(j, i, Seed + 1)) }; if (Gone(a, b, c, d)) return; if (Tale != null) p = Tale((a + b + c + d) / 4, low, p);
        if (low > 0.16f)
        {
            float up = (id % 7) switch { 0 => 3.4f, 1 => 1.6f, 2 => -1.4f, _ => 0 }; var o = n * up; float gap = 0.7f; Vector3 Q(Vector3 v) => v + (((a + b + c + d) / 4) - v).Normalized() * gap + o; Vector3 a1 = Q(a), b1 = Q(b), c1 = Q(c), d1 = Q(d), t = n * -Thick; p = Worn(p, low);
            k.Face(a1, b1, c1, d1, n, p); var side = p with { Colour = p.Colour * 0.6f }; void Edge(Vector3 u, Vector3 v) => k.Face(u, v, v + t, u + t, (u + v) / 2 - (a1 + b1 + c1 + d1) / 4, side, false); Edge(a1, b1); Edge(b1, c1); Edge(c1, d1); Edge(d1, a1); if (seen) k.Face(a1 + t, b1 + t, c1 + t, d1 + t, -n, Bone with { Colour = Bone.Colour * 0.8f }, false); return;
        }
        if (Math.Max(Math.Max(W(i, j), W(i + 1, j)), Math.Max(W(i, j + 1), W(i + 1, j + 1))) < -0.4f) return;
        if (Building) return; // on a slip a plate is there or not yet
        const int S = 3; Span<Vector3> at = stackalloc Vector3[(S + 1) * (S + 1)]; Span<float> h = stackalloc float[(S + 1) * (S + 1)]; Span<Vector3> cut = stackalloc Vector3[8]; Span<bool> torn = stackalloc bool[8]; Span<Vector3> four = stackalloc Vector3[4]; Span<float> hs = stackalloc float[4];
        for (int y = 0; y <= S; y++) for (int x = 0; x <= S; x++) { var v = a.Lerp(b, x / (float)S).Lerp(d.Lerp(c, x / (float)S), y / (float)S); float w = h[y * (S + 1) + x] = Whole(v); float bend = MathF.Pow(1 - Math.Clamp(w / 0.22f, 0, 1), 1.6f) * (Noise(v / 37 + Vector3.One * 7) - 0.28f) * 46; at[y * (S + 1) + x] = v + n * bend; }
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            int q = y * (S + 1) + x; four[0] = at[q]; four[1] = at[q + 1]; four[2] = at[q + S + 2]; four[3] = at[q + S + 1]; hs[0] = h[q]; hs[1] = h[q + 1]; hs[2] = h[q + S + 2]; hs[3] = h[q + S + 1]; int m2 = 0; // what is left of the scrap: its corners that are still there, and the points where the tear crosses its sides
            for (int e = 0; e < 4; e++) { int f = (e + 1) % 4; bool side = e == 0 ? y == 0 : e == 1 ? x == S - 1 : e == 2 ? y == S - 1 : x == 0; if (hs[e] > 0) { torn[m2] = side || hs[f] <= 0 && false; cut[m2++] = four[e]; } if (hs[e] > 0 != hs[f] > 0) { torn[m2] = hs[e] > 0 || side; cut[m2++] = four[e].Lerp(four[f], Math.Clamp(hs[e] / (hs[e] - hs[f]), 0.04f, 0.96f)); } }
            if (m2 < 3) continue; var o = Out(cut[0], cut[1], cut[2], mid); var t = o * -Thick; var pp = Worn(p, (hs[0] + hs[2]) / 2); var under = Bone with { Burnt = pp.Burnt }; var edge = pp with { Colour = new Color(0.20f, 0.19f, 0.17f), Rust = 0.75f, Burnt = pp.Burnt * 0.5f }; var c0 = Vector3.Zero; for (int e = 0; e < m2; e++) c0 += cut[e] / m2;
            for (int e = 1; e + 1 < m2; e += 2) { var last = cut[Math.Min(e + 2, m2 - 1)]; k.Face(cut[0], cut[e], cut[e + 1], last, o, pp, false); k.Face(cut[0] + t, cut[e] + t, cut[e + 1] + t, last + t, -o, under, false); }
            for (int e = 0; e < m2; e++) if (torn[e]) { Vector3 u = cut[e], v = cut[(e + 1) % m2]; k.Face(u, v, v + t, u + t, (u + v) / 2 - c0, edge, false); }
        }
    }

    /// <summary>A frame: a ring of girders just inside the skin.</summary>
    void Rib(SpaceKit k, int i, Station s, Func<int, int, Vector3> P, Func<int, int, float> W, int m)
    {
        float deep = i % 4 == 0 ? 17 : 11, wide = i % 4 == 0 ? 8 : 5; k.Part(); var middle = new Vector3(0, s.Lift, s.Z - Length / 2);
        Vector3 In(Vector3 p) { var o = p - middle; float l = o.Length(); return l < 40 ? p : p - o / l * (Thick + deep / 2); }
        for (int j = 0; j < m; j++)
        {
            float w = Math.Min(W(i, j), W(i, j + 1)); if (w < FrameAt || !Building && w < FrameAt + 0.5f && Hash(i, j / 3, Seed + 9) < 0.30f) continue; Vector3 a = In(P(i, j)), b = In(P(i, j + 1)); if (a.DistanceSquaredTo(b) < 4) continue; var p = Worn(Bone, w); var o = ((a + b) / 2 - middle).Normalized();
            k.Beam(a, b, wide, deep, o, p, W(i, j) < 0 || W(i, j + 1) < 0); if (Building && Hash(i, j, Seed + 77) < 0.035f && w < 0.25f) k.Weld(a + o * 6);
        }
    }

    /// <summary>The long beams between two frames.</summary>
    void Longs(SpaceKit k, int i, Func<int, int, Vector3> P, Func<int, int, float> W, int m)
    {
        for (int j = 0; j < m; j += 2)
        {
            float w = Math.Min(W(i, j), W(i + 1, j)); if (w < LongAt || w > 0.9f) continue; Vector3 a = P(i, j), b = P(i + 1, j), c = new(0, a.Y * 0.3f, a.Z); var o = (a - c).Normalized(); k.Beam(a - o * (Thick + 7), b - (b - new Vector3(0, b.Y * 0.3f, b.Z)).Normalized() * (Thick + 7), j % 6 == 0 ? 7 : 4, j % 6 == 0 ? 12 : 7, o, Worn(Bone, w), W(i, j) < 0);
        }
    }

    /// <summary>How far to the side the hull reaches at a height (metres over its middle).</summary>
    float Side(Station s, float y) { float best = 0, h = (y - s.Lift) / Math.Max(1, s.High); for (int j = 0; j < Ring.Length; j++) { Vector2 a = Ring[j], b = Ring[(j + 1) % Ring.Length]; if (a.Y > h == b.Y > h) continue; best = Math.Max(best, MathF.Abs(a.X + (b.X - a.X) * (h - a.Y) / (b.Y - a.Y))); } return best * s.Wide; }

    /// <summary>The floors of a bay, with pillars, walls and machines on them.</summary>
    void Decks(SpaceKit k, int i, Station[] st, int bays)
    {
        Station s = st[i], t = st[i + 1]; float z0 = s.Z - Length / 2, z1 = t.Z - Length / 2, lo = Math.Max(s.Lift - s.High, t.Lift - t.High) + 14, hi = Math.Min(s.Lift + s.High, t.Lift + t.High) - 14; const float Cell = 38; int n = 0;
        for (float y = lo + 6; y < hi; y += Deck, n++)
        {
            float w0 = Side(s, y) - 20, w1 = Side(t, y) - 20, w = Math.Min(w0, w1); if (w < 12) continue; int c = Math.Max(1, (int)(w * 2 / Cell)); float step = w * 2 / c;
            for (int x = 0; x < c; x++)
            {
                float x0 = -w + x * step, x1 = x0 + step; var mid = new Vector3((x0 + x1) / 2, y, (z0 + z1) / 2); float whole = Whole(mid) - 0.10f; if (whole < DeckAt) continue; k.Part(); var p = Worn(Second with { Colour = Second.Colour * 0.8f, Rust = 0.55f }, whole); float sag = Building ? 0 : MathF.Pow(1 - Math.Clamp((whole - DeckAt) / 0.4f, 0, 1), 2) * -14 * Noise(mid / 60);
                k.Block(mid + new Vector3(0, sag, 0), Vector3.Right, new Vector3(0, 1, sag * 0.012f).Normalized(), Vector3.Back, new Vector3(step / 2, 1.3f, (z1 - z0) / 2), p);
                int id = (int)(Hash(i * 7 + x, n, Seed + 3) * 100); if (id < 26) k.Block(mid + new Vector3(0, Deck * 0.2f, 0), new Vector3(step * 0.55f, Deck * 0.4f, (z1 - z0) * 0.55f), Bone with { Burnt = p.Burnt, Colour = Bone.Colour * (0.6f + id * 0.02f) }, 8); else if (id < 40) k.Pipe(mid + new Vector3(0, 0, -(z1 - z0) * 0.4f), mid + new Vector3(0, Deck, -(z1 - z0) * 0.4f), 2.2f, Bone, 6);
                else if (!Building && Alive.Length > 0)
                { // the last batteries: a few lamps, and their light on the deck
                    float near = 0; foreach (var a in Alive) near = Math.Max(near, 1 - mid.DistanceTo(a.At) / a.R); if (near <= 0 || id > 48 + near * 40) continue; var lamp = mid + new Vector3(0, Deck * 0.78f, 0); k.Lamp(lamp, Vector3.Down, 5.5f, new Color(1, 0.86f, 0.58f), 0.5f); k.Shine(lamp, Vector3.Zero, new Color(1, 0.78f, 0.46f), 4.5f, 130);
                }
            }
            if (i % 4 == 0) for (int x = 0; x < c; x++) { var mid = new Vector3(-w + (x + 0.5f) * step, y + Deck / 2, z0); float whole = Whole(mid); if (whole < DeckAt || Hash(x, n, i + Seed) < 0.22f) continue; k.Block(mid, new Vector3(step, Deck, 2.4f), Worn(Second, whole)); }
        }
    }

    /// <summary>The engines: great dark bells in a stern plate.</summary>
    void Stern(SpaceKit k, Station s)
    {
        float z = s.Z - Length / 2; if (Whole(new Vector3(0, s.Lift, z)) < -0.3f) return; float r = Math.Min(s.High * 0.62f, s.Wide * 0.30f); int n = Math.Max(1, (int)(s.Wide * 1.9f / (r * 2.25f))); var dark = Second with { Colour = new Color(0.05f, 0.05f, 0.055f) };
        k.Block(new Vector3(0, s.Lift, z - 6), new Vector3(s.Wide * 1.75f, s.High * 1.7f, 14), Second);
        for (int i = 0; i < n; i++)
        {
            var at = new Vector3((i - (n - 1) / 2f) * r * 2.25f, s.Lift, z); if (Whole(at) < 0) continue; k.Pipe(at, at + Vector3.Back * r * 0.55f, r * 0.72f, Bone, 20, r * 0.86f, false); k.Pipe(at + Vector3.Back * r * 0.55f, at + Vector3.Back * r * 1.25f, r * 0.94f, Skin, 24, r, false); k.Pipe(at + Vector3.Back * r * 0.1f, at + Vector3.Back * r * 1.25f, r * 0.35f, dark, 24, r * 0.93f, false, true);
            for (int q = 0; q < 8; q++) { float w = q * Mathf.Tau / 8 + 0.2f; var d = new Vector3(MathF.Cos(w), MathF.Sin(w), 0); k.Beam(at + d * r * 0.98f + Vector3.Back * r * 0.5f, at + d * r * 1.06f + Vector3.Back * r * 1.3f, r * 0.10f, r * 0.12f, d, Bone); } k.Pipe(at + Vector3.Back * r * 0.12f, at + Vector3.Back * r * 0.45f, r * 0.2f, Bone, 12, r * 0.07f);
        }
    }

    /// <summary>What stands on the skin: guns, a bridge, housings, vents, pipes.</summary>
    void Dress(SpaceKit k, Station[] st, Func<int, int, Vector3> P, Func<int, int, float> W, int m, int bays)
    {
        for (int i = 1; i < bays - 1; i++) for (int j = 0; j < m; j++)
        {
            float w = Math.Min(Math.Min(W(i, j), W(i + 1, j)), Math.Min(W(i, j + 1), W(i + 1, j + 1))); if (w < 0.22f) continue; Vector3 a = P(i, j), b = P(i + 1, j), c = P(i + 1, j + 1), d = P(i, j + 1), mid = (a + b + c + d) / 4; if (Gone(a, b, c, d)) continue; var n = Out(a, b, d, new Vector3(0, mid.Y * 0.2f, a.Z)); if (n.Y < -0.4f) continue;
            float id = Hash(i * 3, j * 5, Seed + 21); if (id > 0.42f) continue; var z = (b - a).Normalized(); var x = n.Cross(z).Normalized(); float wide = (d - a).Length(), len = (b - a).Length(); var p = Worn(id < 0.2f ? Second : Skin with { Colour = Skin.Colour * 0.86f }, w); if (Tale != null) p = Tale(mid, w, p);
            if (id < 0.10f) { k.Block(mid + n * 3, x, n, z, new Vector3(wide * 0.30f, 6, len * 0.36f), p, 8); k.Block(mid + n * 10, x, n, z, new Vector3(wide * 0.16f, 5, len * 0.22f), p, 8); }
            else if (id < 0.20f) for (int q = 0; q < 5; q++) k.Block(mid + z * (len * (q - 2) * 0.17f) + n * 1.5f, x, n, z, new Vector3(wide * 0.34f, 3.2f, len * 0.045f), p, 8);
            else if (id < 0.27f) { k.Pipe(mid - z * len * 0.48f + n * 3.5f + x * wide * 0.2f, mid + z * len * 0.48f + n * 3.5f + x * wide * 0.2f, 2.6f, Bone, 6); k.Pipe(mid - z * len * 0.48f + n * 3.5f + x * wide * 0.06f, mid + z * len * 0.48f + n * 3.5f + x * wide * 0.06f, 2.6f, Bone, 6); }
            else if (id < 0.33f) { k.Pipe(mid, mid + n * 6, wide * 0.24f, p, 14); k.Pipe(mid + n * 6, mid + n * 9, wide * 0.15f, Bone, 14); }
            else if (id < 0.36f) { k.Pipe(mid, mid + n * (26 + id * 60), 1.7f, Bone, 5, 0.7f); k.Block(mid + n * 18, x, n, z, new Vector3(6, 0.7f, 0.7f), Bone); }
            else k.Block(mid + n * 1.2f, x, n, z, new Vector3(wide * 0.38f, 2.4f, len * 0.12f), p, 8);
        }
        for (int g = 0; g < Guns; g++)
        {
            float z = Length * (0.16f + 0.60f * g / Math.Max(1, Guns - 1)); var s = At(z); float side = g % 2 == 0 ? 0.45f : -0.45f, top = Ring.Max(q => MathF.Abs(q.X - side) < 0.35f ? q.Y : 0) * s.High; var at = new Vector3(side * s.Wide, s.Lift + s.High * Math.Min(1, top / s.High), z - Length / 2); if (Whole(at) < 0.2f || Building && g > 1) continue; Gun(k, at, Math.Clamp(s.Wide * 0.17f, 14, 34), Building ? 0 : (Hash(g, 3, Seed) - 0.5f) * 5, Building ? 0 : (Hash(g, 4, Seed) - 0.6f) * 0.3f);
        }
        if (!Towers) return; { var s = At(Length * 0.72f); var at = new Vector3(0, s.Lift + s.High * 1.02f, Length * 0.22f); if (Whole(at) < 0.1f) return; float u = Math.Clamp(s.High * 0.5f, 30, 90); k.Wedge(at, new Vector3(u * 2.4f, u * 0.55f, u * 4.2f), new(0.86f, 0.92f), Second); k.Wedge(at + new Vector3(0, u * 0.55f, u * 0.4f), new Vector3(u * 1.7f, u * 0.5f, u * 2.5f), new(0.8f, 0.86f), Skin); k.Wedge(at + new Vector3(0, u * 1.05f, u * 0.7f), new Vector3(u * 2.6f, u * 0.28f, u * 0.9f), new(0.94f, 0.8f), Second); k.Wedge(at + new Vector3(0, u * 1.33f, u * 0.8f), new Vector3(u * 0.9f, u * 0.4f, u * 0.7f), new(0.7f, 0.7f), Skin);
            for (int q = 0; q < 5; q++) k.Pipe(at + new Vector3((q - 2) * u * 0.34f, u * 1.3f, u * (0.9f + 0.2f * (q % 2))), at + new Vector3((q - 2) * u * 0.40f, u * (2.0f + 0.5f * Hash(q, 1, Seed)), u * (1.0f + 0.25f * (q % 2))), u * 0.025f, Bone, 5, u * 0.008f); }
    }

    /// <summary>A heavy gun: round foot, slanted house, two barrels. Knocked about a little on a wreck.</summary>
    public void Gun(SpaceKit k, Vector3 at, float size, float turn, float lean)
    {
        var was = k.At; k.At = was * new Transform3D(new Basis(Vector3.Up, turn) * new Basis(Vector3.Back, lean), at); k.Pipe(Vector3.Down * size * 0.2f, Vector3.Up * size * 0.22f, size * 0.95f, Second, 20); k.Wedge(new Vector3(0, size * 0.22f, 0), new Vector3(size * 1.5f, size * 0.62f, size * 1.7f), new(0.72f, 0.66f), Skin); k.Block(new Vector3(0, size * 0.42f, size * 0.95f), new Vector3(size * 0.9f, size * 0.3f, size * 0.4f), Second);
        foreach (int s in new[] { -1, 1 }) { k.Pipe(new Vector3(s * size * 0.36f, size * 0.5f, -size * 0.5f), new Vector3(s * size * 0.36f, size * 0.56f, -size * 2.5f), size * 0.10f, Bone, 8); k.Pipe(new Vector3(s * size * 0.36f, size * 0.5f, -size * 0.5f), new Vector3(s * size * 0.36f, size * 0.53f, -size * 1.3f), size * 0.16f, Second, 8); } k.At = was;
    }

    /// <summary>What hangs out of a wreck: cables from the edges of its holes, bent beams.</summary>
    void Loose(SpaceKit k, Func<int, int, Vector3> P, Func<int, int, float> W, int m, int bays)
    {
        var edges = new List<(Vector3 At, Vector3 Out)>(); for (int i = 1; i < bays; i++) for (int j = 0; j < m; j++) if (W(i, j) is > -0.5f and < 0.05f) { var p = P(i, j); edges.Add((p, (p - new Vector3(0, p.Y * 0.3f, p.Z)).Normalized())); } if (edges.Count == 0) return; int n = Math.Min(70, edges.Count / 3); var wire = new SpaceKit.Paint(0.03f, 0.03f, 0.032f, 0.2f) { Plate = 0 };
        for (int i = 0; i < n; i++)
        {
            var (a, o) = edges[(int)(k.R() * edges.Count)]; var way = (o + new Vector3(k.R(-0.8f, 0.8f), k.R(-0.8f, 0.5f), k.R(-0.9f, 0.9f))).Normalized();
            if (i % 3 != 0) k.Cable(a - o * 14, a + way * k.R(40, 170), new Vector3(k.R(-26, 26), k.R(-30, 10), k.R(-26, 26)), k.R(0.9f, 2.1f), wire, 12); else { var b = a + way * k.R(25, 80); k.Beam(a - o * 12, b, 4.5f, 6.5f, Vector3.Up, Bone with { Burnt = 0.4f }); if (i % 2 == 0) k.Beam(b, b + (way + new Vector3(k.R(-1, 1), k.R(-1, 1), k.R(-1, 1))).Normalized() * k.R(12, 40), 4, 6, Vector3.Up, Bone with { Burnt = 0.4f }); }
        }
    }
}
