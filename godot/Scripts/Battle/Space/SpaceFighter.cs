using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>A squadron as the picture needs it: one fighter (62-work-order-one-fighter, after Paul: "i think fighters are way too numerous"). Whoever flies it says where it was at any moment up to now, how much of it is left and what it has fired:
/// the speed test, a made-up wing, and later the battle's own log. It never has to say what comes next.</summary>
public sealed class SpaceSquadron(string cls, bool you, int id)
{
    public readonly SpaceShips.Kind Kind = SpaceShips.Get(cls); public readonly bool You = you; public readonly int Id = id;
    /// <summary>Metres it is drawn long. At its true length nobody would find it, at six times that it was lost between the small rocks; every fighter stays well under the smallest ship.</summary>
    public float Drawn => Kind.Drawn;
    public Func<float, Vector3> Way;
    /// <summary>When it left its carrier, when it was shot down, and when it was back aboard.</summary>
    public float Since = float.NegativeInfinity, Dead = float.PositiveInfinity, Home = float.PositiveInfinity;
    /// <summary>For so long before it is in it grows smaller: into the door. Its size then, and while it comes out of its carrier, 0.3 to 1.</summary>
    public float Shrinks = 0.6f; public float Size(float t) => Mathf.Lerp(0.3f, 1, Mathf.SmoothStep(0, 0.9f, t - Since) * (float.IsFinite(Home) && Shrinks > 0 ? Mathf.SmoothStep(0, Shrinks, Home - t) : 1));
    /// <summary>How much of its health and of its shield is left at a moment, 0 to 1.</summary>
    public Func<float, float> Health = _ => 1, Shield = _ => 1;
    /// <summary>When it was drawn last, where, and which way it pointed: the picture runs a little ahead of the battle, and whoever flies it goes on from there when he hears something new.</summary>
    public (float T, Vector3 At, Vector3 Nose) Shown = (float.NegativeInfinity, default, default);
    /// <summary>What it has fired and what is still to be seen at that moment.</summary>
    public Func<float, IEnumerable<Burst>> Fired = _ => []; public readonly List<Torpedo> Torpedoes = [];

    /// <summary>One string of dots (check S1): when, how many, how far they fly in metres, and whether something stops them there.</summary>
    public readonly record struct Burst(float At, int Dots, float Far, bool Hits);
    /// <summary>One torpedo (check S2): when it drops off, on which side (-1, 1), when it arrives, and the place it arrives at so many seconds after that (it moves on with the ship it hits).</summary>
    public readonly record struct Torpedo(float At, int Side, float Lands, Func<float, Vector3> Hits, float Wide) { public bool Misses { get; init; } public string On { get; init; } /// <summary>The number of the turn that dropped it, and when a close-in gun shot it down.</summary>
        public int N { get; init; } = -1; public float Down { get; init; } = float.PositiveInfinity; }
    /// <summary>The way of a torpedo: it falls, lights, and runs faster and faster to the place it ends at.</summary>
    public readonly record struct Run(Vector3 From, Vector3 Lit, Vector3 Nose, float Speed, Vector3 End, float For) { public Vector3 At(float age) => age < SpaceWing.Dark ? From.Lerp(Lit, age / SpaceWing.Dark) : (Lit + Nose * Speed * (age - SpaceWing.Dark)).Lerp(End, MathF.Pow((age - SpaceWing.Dark) / For, 2)); }
    public Run Runs(Torpedo o) { var nose = Nose(o.At); float speed = Speed(o.At); var from = Way(o.At) + nose.Cross(Vector3.Up).Normalized() * (o.Side * Drawn * 0.24f) - Vector3.Up * 6; return new(from, from + nose * speed * SpaceWing.Dark - Vector3.Up * 5, nose, speed, o.Hits(0), o.Lands - o.At - SpaceWing.Dark); }

    /// <summary>Whether the player sees it at a moment; which way it points where it does not move.</summary>
    public Func<float, bool> Seen = _ => true; public Func<float, Vector3> Heads = _ => Vector3.Forward; /// <summary>Which way it points when that is not the way it flies: on its way into its door it flies with its ship.</summary>
    public Func<float, Vector3?> Points = _ => null;

    public bool Flies(float t) => t >= Since && t < Dead && t < Home && Seen(t);
    /// <summary>Which way it points: the way it flies. Where it stands still on the field and only its height changes it keeps its heading: no fighter climbs steeper than some 20 degrees on its way, and a nose that points straight up has no top: Godot refuses it and the rest of the picture with it (QA-239).</summary>
    public Vector3 Nose(float t) { t = Math.Max(t, Since + 0.05f); if (Points(t) is { } way) return way; var d = Way(t) - Way(t - 0.05f); float flat = d.X * d.X + d.Z * d.Z; return flat > 1e-4f && flat > 0.5f * d.LengthSquared() ? d.Normalized() : Heads(t); }
    public float Speed(float t) { t = Math.Max(t, Since + 0.05f); return Way(t).DistanceTo(Way(t - 0.05f)) / 0.05f; }
}

/// <summary>Every fighter in the picture, whoever flies it: one draw for each class, and behind each its flame, the trail in the colour of its side, and its smoke when it is hurt. What makes it easy to find and to tell apart are its size, its flame and its trail.</summary>
public partial class SpaceWing : Node3D
{
    public readonly List<SpaceSquadron> All = [];
    /// <summary>Whatever else belongs to a made-up wing.</summary>
    public Action<float> Extra;
    sealed class Craft { public SpaceShips.Kind Kind; public MultiMesh Mesh; public float[] Buffer = []; public int Many; }
    readonly Dictionary<string, Craft> _craft = new(StringComparer.Ordinal);

    const float TrailLasts = 1.2f, SmokeLasts = 1.5f, SmokeEvery = 0.04f, BurstLasts = 1.7f; const int Pieces = 12; // seconds; straight pieces the trail is drawn in
    /// <summary>Dots of a burst: metres a second, seconds from one to the next; seconds a torpedo falls before it lights, and seconds its trail hangs.</summary>
    public const float DotSpeed = 1500, DotEvery = 0.034f, Dark = 0.1f, Hangs = 2.6f;

    public void Draw(SpaceScene s, float t)
    {
        foreach (var c in _craft.Values) c.Many = 0; Extra?.Invoke(t);
        foreach (var q in All)
        {
            if (t < q.Since) continue; foreach (var o in q.Torpedoes) if (t >= o.At) Torpedo(s, q, o, t); if (t > Math.Min(q.Dead, q.Home) + BurstLasts || !q.Seen(Math.Min(t, q.Dead - 0.05f))) continue;
            if (q.Flies(t)) Body(q, t); Behind(s.Fx, q, t, s.Metre); Smoke(s, q, t); foreach (var b in q.Fired(t)) Dots(s, q, b, t); if (t >= q.Dead) Bursts(s, q, t - q.Dead);
        }
        foreach (var c in _craft.Values)
        {
            c.Mesh.VisibleInstanceCount = c.Many; if (c.Many == 0) continue; c.Mesh.Buffer = c.Buffer; float pixels = c.Kind.Drawn / s.Metre; var model = c.Kind.Meshes[pixels > Near ? 0 : Math.Min(c.Kind.Meshes.Length - 1, pixels > Middle ? 1 : 2)]; if (c.Mesh.Mesh != model) c.Mesh.Mesh = model;
        }
    }

    /// <summary>So many pixels long (in a picture 1,080 high) a fighter needs its full model, and the one with its smallest parts left out.</summary>
    const float Near = 110, Middle = 45;

    /// <summary>It leans into its turn, and grows to its drawn size as it comes out of its carrier.</summary>
    void Body(SpaceSquadron q, float t)
    {
        if (!_craft.TryGetValue(q.Kind.Name, out var c))
        {
            _craft[q.Kind.Name] = c = new Craft { Kind = q.Kind, Mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = q.Kind.Meshes[^1] } };
            AddChild(new MultiMeshInstance3D { Multimesh = c.Mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-20000, -3000, -20000), new Vector3(40000, 6000, 40000)) }); // a fighter is too small to throw one (check L5: from the Wasp up)
        }
        if (c.Many * 12 == c.Buffer.Length) { c.Mesh.InstanceCount = All.Count(o => o.Kind == q.Kind); Array.Resize(ref c.Buffer, c.Mesh.InstanceCount * 12); }
        var nose = q.Nose(t); var before = q.Nose(t - 0.2f); float turns = new Vector2(before.X, before.Z).AngleTo(new Vector2(nose.X, nose.Z)) / 0.2f; if (t - q.Since < 0.3f) turns = 0; float big = q.Kind.Grown * q.Size(t);
        var b = (Basis.LookingAt(nose, Vector3.Up) * new Basis(Vector3.Back, -Math.Clamp(turns * 1.6f, -1.15f, 1.15f))).Scaled(Vector3.One * big); var p = q.Way(t); q.Shown = (t, p, nose); int k = c.Many++ * 12; var f = c.Buffer;
        f[k] = b.X.X; f[k + 1] = b.Y.X; f[k + 2] = b.Z.X; f[k + 3] = p.X; f[k + 4] = b.X.Y; f[k + 5] = b.Y.Y; f[k + 6] = b.Z.Y; f[k + 7] = p.Y; f[k + 8] = b.X.Z; f[k + 9] = b.Y.Z; f[k + 10] = b.Z.Z; f[k + 11] = p.Z;
    }

    static Vector3 Stern(SpaceSquadron q, float t) => q.Way(t) - q.Nose(t) * q.Drawn * q.Size(t) * 0.42f;

    /// <summary>The flame, and the trail along the way it really flew: every point of it is where the stern was at that moment, so it bends where the fighter bent. After its end the trail stays where it is and fades from its tail on.
    /// metre: metres in a pixel of a picture 1,080 high; from far away the trail stays as wide as a thin line needs to be seen.</summary>
    static void Behind(SpaceFx fx, SpaceSquadron q, float t, float metre)
    {
        float seed = SpaceScene.H(q.Id, 2), drawn = q.Drawn, now = Math.Min(t, Math.Min(q.Dead, q.Home)), from = Math.Max(t - TrailLasts, q.Since); if (now <= from) return; var head = Stern(q, now);
        if (q.Flies(t)) { var nose = q.Nose(t); float big = drawn * q.Size(t); fx.Flame(head, head - nose * big * 0.9f, big * 0.085f, SpaceLook.Engine * 1.5f, seed); fx.Glow(head, big * 0.17f, SpaceLook.Engine, 1, 0); }
        var ink = (q.You ? SpaceLook.You : SpaceLook.Foe) * 2.1f; float wide = Math.Max(drawn / 14, 4.0f * metre), thin = 0.9f * metre, step = (now - from) / Pieces, was = 1 - (t - now) / TrailLasts;
        for (int i = 1; i <= Pieces; i++)
        {
            float then = now - i * step, left = Math.Max(0, 1 - (t - then) / TrailLasts); var tail = Stern(q, then); fx.Piece(tail, head, wide * left * 0.5f + thin, wide * was * 0.5f + thin, ink, MathF.Pow((left + was) / 2, 0.7f)); head = tail; was = left;
        }
    }

    /// <summary>Below half its health it drags dark smoke, below a quarter it burns as well (check S5).</summary>
    static void Smoke(SpaceScene s, SpaceSquadron q, float t)
    {
        float now = Math.Min(t, Math.Min(q.Dead, q.Home)); if (q.Health(now) >= 0.5f && q.Flies(t)) return;
        for (int n = (int)MathF.Ceiling(Math.Max(q.Since, t - SmokeLasts) / SmokeEvery); n * SmokeEvery <= now; n++)
        {
            float then = n * SmokeEvery, old = t - then, x = old / SmokeLasts, health = q.Health(then); if (health >= 0.5f) continue; bool burns = health < 0.25f; int seed = q.Id * 977 + n;
            var p = q.Way(then) - q.Nose(then) * q.Drawn * (burns ? 0.02f + 0.3f * SpaceScene.H(seed, 5) : 0.2f) + (SpaceScene.HV(seed, 1) * 0.25f + Vector3.Up * (0.10f + 0.5f * x)) * q.Drawn * (0.4f + x); float r = q.Drawn * ((burns ? 0.17f : 0.14f) + 0.22f * MathF.Sqrt(x)), heat = burns ? 1.3f * Math.Max(0, 1 - old / 0.45f) * (0.75f + 0.5f * SpaceScene.H(seed, 4)) : 0;
            s.Fx.Puff(p, r, SpaceScene.Soot.Lerp(SpaceScene.Ash, x), 0.85f * (1 - x) * Mathf.SmoothStep(0, 0.08f, old), SpaceScene.H(seed, 3), heat, seed % 7, 0);
        }
        if (!q.Flies(t) || q.Health(t) >= 0.25f) return; float flares = 0.7f + 0.6f * SpaceScene.H(q.Id, (int)(t * 18)); var at = q.Way(t) - q.Nose(t) * q.Drawn * 0.12f; s.Fx.Glow(at, q.Drawn * 0.7f, new Vector3(0.75f, 0.58f, 0.28f) * flares, 0.3f, 0); if (s.Parts.FireLight) s.Field.Light(at, new Vector3(1, 0.86f, 0.55f) * 1.6f * flares, 230);
    }

    /// <summary>Its end: one flash about twice its length, that drifts on a little the way it flew.</summary>
    static void Bursts(SpaceScene s, SpaceSquadron q, float age)
    {
        float wide = q.Drawn, grow = SpaceScene.Curve(age, [0, 0.05f, 0.2f, 0.5f, 1.7f], [0.35f, 0.75f, 0.95f, 1.0f, 1.12f]), heat = SpaceScene.Curve(age, [0, 0.10f, 0.3f, 0.65f, 1.0f], [2.3f, 2.0f, 1.2f, 0.5f, 0]), thick = 1 - Mathf.SmoothStep(0.55f, BurstLasts, age); int id = q.Id * 131 + 7; var mid = q.Way(q.Dead) + q.Nose(q.Dead) * q.Speed(q.Dead) * 0.30f * (1 - MathF.Exp(-age * 3)) / 3 * 2;
        if (age < 0.16f) s.Fx.Glow(mid, wide * 1.9f, new Vector3(5.5f, 5.0f, 3.9f) * (1 - age / 0.16f), 2, 0);
        for (int i = 0; i < 8; i++) { float w = i * 2.4f + SpaceScene.H(id, 1) * 6, off = i == 0 ? 0 : 0.30f + 0.25f * SpaceScene.H(id, i + 10); s.Bursts.Ball(mid + new Vector3(MathF.Cos(w), 0.5f * MathF.Sin(w * 1.7f), MathF.Sin(w)) * off * wide * grow, wide * (i == 0 ? 0.52f : 0.32f + 0.14f * SpaceScene.H(id, i + 20)) * grow, SpaceScene.Soot.Lerp(SpaceScene.Ash, age / BurstLasts), 0.95f * thick, heat * (0.8f + 0.4f * SpaceScene.H(id, i + 30)), SpaceScene.H(id, i + 40), 0.10f + 0.7f * age / BurstLasts, age * 0.1f); }
        if (age < 0.7f) for (int i = 0; i < 16; i++) { var o = (SpaceScene.HV(id, i + 50) * new Vector3(2, 1, 2)).Normalized(); float far = wide * (0.3f + (0.7f + 1.3f * SpaceScene.H(id, i + 90)) * (1 - MathF.Exp(-age * 4))); s.Fx.Streak(mid + o * far, mid + o * (far + 16 * (1 - age / 0.7f) + 3), 0.6f, 1.2f, new Vector3(6, 4.9f, 2.9f), 1 - age / 0.7f); }
        if (age < 0.8f && s.Parts.FireLight) { float k = MathF.Pow(1 - age / 0.8f, 2); s.Field.Light(mid, new Vector3(1, 0.84f, 0.52f) * 12 * k, wide * 3.2f); s.Lamp(mid, new Vector3(1, 0.84f, 0.52f), 14 * k, wide * 4); }
    }

    /// <summary>One string of dots out of its nose (check S1). Every dot leaves the way the nose points at that moment and flies straight on.</summary>
    static void Dots(SpaceScene s, SpaceSquadron q, SpaceSquadron.Burst b, float t)
    {
        for (int i = 0; i < b.Dots; i++)
        {
            float left = b.At + i * DotEvery, age = t - left, far = age * DotSpeed; if (age < 0 || left >= q.Dead) break; var nose = q.Nose(left); var from = q.Way(left) + nose * q.Drawn * 0.46f; if (age < 0.04f) s.Fx.Glow(from, q.Drawn * 0.10f, new Vector3(2.4f, 2.3f, 1.9f), 1.3f, 0);
            if (far < b.Far) { var (light, times) = s.Tracer(q.Id * 4001 + (int)(left * 30)); if (light > 0) s.Fx.Streak(from + nose * Math.Max(0, far - 17 * times), from + nose * far, 1.5f, 2.9f, new Vector3(4.0f, 3.9f, 3.3f) * ((b.Hits ? 1 : Math.Clamp((b.Far - far) / 120, 0, 1)) * light)); }
            else if (b.Hits && far < b.Far + 0.4f * DotSpeed && i % 2 == 0) s.Sparks(from + nose * b.Far, nose, age - b.Far / DotSpeed, q.Id * 31 + (int)(left * 30), new Vector3(3.6f, 3.2f, 2.3f), 4, 0);
        }
    }

    /// <summary>A torpedo (check S2) drops off dark, lights a tenth of a second later and runs faster and faster; its trail hangs for a while. What it does to the ship it hits is the fire of a shell.</summary>
    static void Torpedo(SpaceScene s, SpaceSquadron q, SpaceSquadron.Torpedo o, float t)
    {
        bool down = o.Down < o.Lands; float ends = Math.Min(o.Lands, o.Down), hit = t - ends; if (hit > 6) return; var run = q.Runs(o);
        Vector3 At(float age) => run.At(age); float now = Math.Min(t, ends) - o.At; var p = At(now); var d = (p - At(Math.Max(0, now - 0.02f))).Normalized();
        if (hit < 0) { s.Fx.Puff(p - d * 9, 7, new Vector3(0.02f, 0.022f, 0.025f), 1, 0.3f, 0, 0, 0); if (now >= Dark) { s.Fx.Flame(p - d * 14, p - d * (14 + 60), 6, new Vector3(3.0f, 2.8f, 2.2f), SpaceScene.H(q.Id, (int)(o.At * 10))); s.Fx.Glow(p - d * 14, 26, new Vector3(1.9f, 1.8f, 1.5f), 1.4f, 0); } }
        float away = Math.Max(1, s.Metre / 2.6f), flash = Math.Min(0.09f * away, 0.18f), since = now - Dark;
        if (since >= 0 && since < flash && hit < 0)
        {   // the moment it lights, larger and longer from 5 km across outwards: a hot point and the blast behind it. As one glow it was a smooth white disc 600 m wide
            float k = 1 - since / flash; int seed = q.Id * 71 + (int)(o.At * 100) + o.Side; var hot = new Vector3(2.6f, 2.5f, 2.1f) * k; var tail = p - d * 14; s.Fx.Glow(tail, 48 * away, hot, 2.2f, 0);
            s.Fx.Flame(tail, tail - d * (120 * away * (0.6f + 0.4f * k)), 11 * away, hot * 1.3f, SpaceScene.H(seed, 1));
            for (int i = 0; i < 6; i++) { var way = (-d + SpaceScene.HV(seed, i + 2) * 0.9f).Normalized(); float far = away * (22 + 70 * (1 - k) * (0.5f + SpaceScene.H(seed, i + 20))); s.Fx.Streak(tail + way * far, tail + way * (far + 26 * away * k + 4), 0.9f * away, 0.5f * away, hot * 1.6f, k); }
        }
        const int Parts = 12; var ink = (q.You ? SpaceLook.You : SpaceLook.Foe) * 0.30f + Vector3.One * 0.22f; var head = p; float was = Fresh(now), thin = 1.125f * s.Metre; /* never thinner than 1.5 points of a picture 1,280 wide */
        for (int i = 1; i <= Parts && now > Dark; i++) { float then = Mathf.Lerp(now, Dark, i / (float)Parts), left = Fresh(then); var tail = At(then); if (left > 0 || was > 0) s.Fx.Piece(tail, head, Math.Max(thin, 3 + 9 * (1 - left)), Math.Max(thin, 3 + 9 * (1 - was)), ink, 0.8f * (left + was) / 2); head = tail; was = left; }
        if (hit >= 0 && down) ShotDown(s, p, d, hit, q.Id * 53 + (int)(o.At * 100) + o.Side);
        else if (hit >= 0 && !o.Misses) s.HullHit(o.Hits, -d, o.Wide, hit, q.Id * 53 + (int)(o.At * 100) + o.Side, 0.6f, o.On);
        float Fresh(float then) => MathF.Pow(Math.Max(0, 1 - (t - o.At - then) / Hangs), 1.3f);
    }

    /// <summary>A torpedo that a close-in gun has met (rule: m7-space-battle §14.19): a short flash, sparks that fly on the way it flew, and a little smoke. No wreck: nobody shall look for one.</summary>
    static void ShotDown(SpaceScene s, Vector3 p, Vector3 d, float since, int seed)
    {
        const float Flash = 0.4f, Smoke = 1.8f; float away = Math.Clamp(s.Metre / 2.6f, 1, 2.5f); if (since < Flash)
        {
            float k = 1 - since / Flash; var hot = new Vector3(2.8f, 2.2f, 1.3f) * k; s.Fx.Glow(p, (30 + 26 * (1 - k)) * away, hot, 2, 0);
            for (int i = 0; i < 9; i++) { var way = (d * 0.7f + SpaceScene.HV(seed, i + 2)).Normalized(); float far = (18 + 150 * (1 - k * k) * (0.4f + 0.6f * SpaceScene.H(seed, i + 20))) * away; s.Fx.Streak(p + way * Math.Max(0, far - 34 * away), p + way * far, 0.8f * away, 0.5f * away, hot * 1.5f, k); }
        }
        if (since < Smoke) for (int i = 0; i < 3; i++) { float old = since / Smoke; s.Fx.Puff(p + d * (40 * MathF.Sqrt(old)) + SpaceScene.HV(seed, i + 40) * (8 + 26 * old), (9 + 20 * MathF.Sqrt(old)) * away, new Vector3(0.10f, 0.10f, 0.11f), 0.75f * (1 - old), SpaceScene.H(seed, i + 50), 0.4f * Math.Max(0, 1 - since / 0.3f), 0, 0); }
    }
}
