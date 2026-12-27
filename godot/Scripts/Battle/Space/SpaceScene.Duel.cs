using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Ships that fly as a battle log says: engines, trails, jets, wakes. All of it is worked out from the moment alone (SpaceFlight), so a picture does not depend on the pictures before it.
/// The log decides when an engine burns and how hard; how that looks is decided here (checks M2, M7, L15, L20 of 24-the-bar.md and 26-the-look.md).
/// </summary>
public partial class SpaceScene
{
    const float Tenth = 0.1f; // seconds between two puffs of a trail or a jet

    /// <summary>Where a ship stood, and how it was turned, at a moment; without its lean.</summary>
    static Transform3D Stood(SpaceFlight f, float t) => new(new Basis(Vector3.Up, -Mathf.DegToRad(f.Nose(t))), f.Place(t));

    const float Idles = 0.24f; // how brightly an engine that works glows while the ship glides
    readonly Vector4[] _mouths = new Vector4[8]; // where the engines of the ship in hand are (units), and how brightly each still burns
    readonly List<(Vector3 At, float Reach, float Light)> _burning = new(); // the engines of big ships that light the stone beside them
    void Fly(SpaceShip s, float t)
    {
        const float Own = SpaceLook.Unit; var k = s.Kind; var fl = s.Flight; float U = Own * fl.Scale /* a ship that is drawn smaller has smaller flames */; var (fire, since) = fl.Fire(t); float power = fire * s.Power * s.Flames, on = power > 0 ? since : -1, there = Math.Min(1, power * 2) /* it swells and dies down in length and in light at once */, part = SpaceFlight.Flame(on) * power, flare = on < 0.4f ? 1 : Math.Clamp((SpaceFlight.Flame(on) - 0.125f) / 0.475f, 0, 1), spark = Mathf.SmoothStep(0.08f, 0.18f, on); // first a blue glow, then a white spark at every engine, then the flame (check L15)
        s.Burns = (t, power, 0, default); float b = k.Glare; var f = s.Forward;
        float left = 0; int many = Math.Min(8, k.Engines.Length); for (int i = 0; i < many; i++) { _mouths[i] = new Vector4(k.Engines[i].X / Own, k.Engines[i].Y / Own, k.Engines[i].Z / Own, Nozzle(s, i, t)); left += _mouths[i].W / many; }
        s.Lit.Put("mouths", _mouths); s.Lit.Put("mouth_n", left < 1 ? many : 0); float light = on < 0 ? 0 : power * (0.8f + 0.7f * flare) * left; s.Hull.Put("engines_on", light); float idles = Idles * s.Shown; s.Lit.Put("engines_on", Mathf.Lerp(idles, 1, power));
        if (there < 1 && idles > 0 && !Painted) for (int i = 0; i < k.Engines.Length; i++) { float lit = i < many ? _mouths[i].W : 1; if (lit > 0) Fx.Glow(s.World(k.Engines[i]) - f * 0.1f * U, k.Wide[i] * 1.7f * U, SpaceLook.Engine * b * lit * idles * (1 - there), 0.9f, 27); } // a ship that glides: whoever looks can still count the engines that work, and a dead one is black
        if (on >= 0)
        {
            float len = Math.Min(part * s.Long, Longest) / Seen;
            for (int i = 0; i < k.Engines.Length; i++)
            {
                float lit = i < many ? _mouths[i].W : 1; if (lit <= 0) continue; var p = s.World(k.Engines[i]); float half = k.Wide[i], wide = half * U * (1 + 0.6f * flare);
                Fx.Flame(p + f * 0.12f * U, p - f * (len * k.Reach[i] * (0.4f + 0.6f * lit) + Math.Max(0, k.Length * 0.5f - k.Engines[i].Z) * fl.Scale), wide, SpaceLook.Engine * b * lit * there * (0.7f + 0.5f * flare), 0.13f * i + 0.31f + s.Phase); if (!Painted) Fx.Glow(p - f * 0.15f * U, half * (3 + 2 * flare) * U, SpaceLook.Engine * b * lit * there * (0.36f + 0.3f * flare) * (0.4f + 0.6f * power), 0.9f * spark, 27);
            }
            float w = k.Wake; if (Parts.FireLight && k.Length > 500 && light > 0.05f) _burning.Add((s.World(new Vector3(0, 0, k.Length * 0.5f)) - f * len * 0.3f, Math.Clamp(s.Long, 700, 1700), 9 * Math.Min(light, 1.4f)));
            if (Parts.FireLight) Field.Light(s.World(new Vector3(0, 0, k.Length * 0.5f)) - f * len * 0.3f, new Vector3(0.12f, 0.46f, 1.0f) * (k.Length > 600 ? 6.0f : k.Length > 350 ? 3.2f : 4.0f) * light, Math.Max(4.5f, w * 2.1f) * U * (1 + 0.5f * flare));
        }
        if (Painted) return;
        Trail(s, t, b); Jets(s, t); Wake(s, t); Wisp(s, t);
    }

    /// <summary>How much of a flame's drawn length the eye sees (measured on a black ground, check M7).</summary>
    const float Seen = 0.93f;
    /// <summary>No flame is longer than this (metres): the Edict's flare would reach over a kilometre (check M7).</summary>
    const float Longest = 500;

    /// <summary>What the engines leave behind: a ribbon of glowing gas from each, which hangs where it was blown out, widens and fades. It is one piece from the mouth to its end (order 161: a row of spots was a row of blue balls, seen from near);
    /// a pause of the engines makes it thin, and when they stop, nothing new is added and the ship flies away from it (check M7, last sentence).</summary>
    void Trail(SpaceShip s, float t, float bright)
    {
        const float Lasts = 7, Step = 0.35f; const int Most = (int)(Lasts / Step) + 3; var fl = s.Flight; var engines = s.Kind.Engines; float sight = InSight(s, t), top = Math.Max(1, fl.Ship.TopSpeed); bright *= sight; if (bright <= 0 || engines.Length == 0) return;
        // the places where it bends stand still in time, only its newest end goes with the ship
        Span<float> when = stackalloc float[Most], wide = stackalloc float[Most], glows = stackalloc float[Most], lit = stackalloc float[Most], way = stackalloc float[Most]; Span<Transform3D> was = stackalloc Transform3D[Most]; Span<Vector3> at = stackalloc Vector3[Most]; Span<float> broad = stackalloc float[Most]; int newest = (int)MathF.Ceiling(t / Step) - 1, many = 0;
        // how much gas was blown out: while an engine only rests with a low flame, what it blew over the last seconds runs out slowly. With a third of the gas from one moment to the next, the full burn before a short rest hung as a bright bulb on five dull threads
        const float Low = 0.3f; const int Past = 8; Span<float> fires = stackalloc float[Most + Past + 1]; for (int k = 0; k < fires.Length; k++) fires[k] = fl.Fire(k == 0 ? t : Math.Max(0, (newest - k + 1) * Step)).Flame;
        float Blew(ReadOnlySpan<float> from, float on) { float all = from[0]; if (all <= 0) return 0; for (int k = 1; k < Past; k++) all += Mathf.Lerp(from[k], from[k + 1], on); return Math.Max(from[0], Math.Min(all / Past, from[0] / Low)); }
        for (float then = t; many < Most && then >= 0 && (many == 0 || t - when[many - 1] < Lasts); then = (newest - many + 1) * Step)
        {
            if (!fl.There(then) && then < fl.Dead) break; when[many] = then; was[many] = Stood(fl, then); was[many].Origin += was[many].Basis.Z * (s.Kind.Length * 0.12f * (1 - MathF.Exp(-(t - then) * 1.4f))); float left = Math.Max(0, 1 - (t - then) / Lasts); float blows = Blew(fires[many..], many == 0 ? newest + 1 - t / Step : 0);
            float grows = 1 + (t - then) * 0.40f; wide[many] = grows * (0.45f + 0.55f * blows) * SpaceLook.Unit * fl.Scale * 1.2f; glows[many] = 0.17f * blows * left * left / MathF.Sqrt(grows) * InSight(s, then) * Math.Clamp(fl.Speed(then).Length() / top, 0.4f, 1); many++; // a slow ship blows as much, but not far; the gas gets thinner as it spreads, and a low burn is a weak one more than a narrow one: five threads that swelled to five bright broad bands were a blue balloon behind the Edict
        }
        if (many > 2) s.Burns.Trail = (newest - 1, fl.Fire((when[1] + when[2]) / 2).Flame * bright); if (many < 2) return; var gas = SpaceLook.Engine.Lerp(new Vector3(0.75f, 0.85f, 1), 0.35f) * bright; glows[many - 1] = 0; // it has run out where it ends, also where the ship came into the field
        // a ship rises hundreds of metres within two seconds to let a friend pass below it (SpaceLevels), for the eye only: its gas goes along with it. Left where it was, the band stood upright there and ended cut off flat
        for (int n = 1; n < many; n++) { var o = was[n].Origin; var next = was[n - 1].Origin; float most = 0.3f * new Vector2(o.X - next.X, o.Z - next.Z).Length(); o.Y = Math.Clamp(o.Y, next.Y - most, next.Y + most); was[n].Origin = o; }
        for (int e = 0; e < engines.Length; e++)
        {
            for (int n = 0; n < many; n++) { at[n] = was[n] * (engines[e] * fl.Scale); lit[n] = glows[n] <= 0 ? 0 : glows[n] * Nozzle(s, e, when[n]); }
            for (int n = 0; n < many; n++) { var along = at[n == 0 ? 0 : n - 1] - at[Math.Min(n == 0 ? 2 : n + 1, many - 1)]; way[n] = MathF.Atan2(along.Z, along.X); if (n > 0 && n < many - 1) { var after = at[n - 1] - at[n]; var before = at[n] - at[n + 1]; float la = after.Length(), lb = before.Length(); lit[n] *= Mathf.Lerp(1, Soft(-0.2f, 0.6f, after.Dot(before) / Math.Max(0.01f, la * lb)), Soft(0.5f, 3, Math.Min(la, lb))); /* a piece of a step or two has no direction yet: with the newest one every small ship's trail went half dark for one picture, again and again */ } /* a hulk that is thrown back: the band would fold there, with a hard edge */ } // across the band where two pieces meet: each across itself, they stood in one another like paper cups wherever a ship turned
            // old gas slows down and lies close together: behind a slow ship half a second of flight is ten metres of a band that is a hundred wide. What changes that fast is an edge: the end cut off flat, a full burn behind a low one a blue balloon on threads. So width and light change only with the way along the band, from both its ends
            const float Opens = 0.25f, Kindles = 0.17f / 3; for (int n = 0; n < many; n++) broad[n] = wide[n] * s.Kind.Wide[e];
            for (int n = 1; n < many; n++) { float far = at[n].DistanceTo(at[n - 1]); broad[n] = Math.Min(broad[n], broad[n - 1] + far * Opens); }
            for (int n = 1; n < many; n++) lit[n] = Math.Min(lit[n], lit[n - 1] + Kindles * at[n].DistanceTo(at[n - 1]) / Math.Max(1, broad[n]));
            for (int n = many - 1; n > 0; n--) lit[n - 1] = Math.Min(lit[n - 1], lit[n] + Kindles * at[n].DistanceTo(at[n - 1]) / Math.Max(1, broad[n]));
            for (int n = 1; n < many; n++) if (at[n].DistanceSquaredTo(at[n - 1]) > 1) Fx.Bend(at[n], at[n - 1], broad[n], broad[n - 1], gas, lit[n], lit[n - 1], way[n], way[n - 1]);
        }
    }

    /// <summary>The jets that turn, brake and hold a ship: thin grey puffs that leave on the side away from the push.</summary>
    void Jets(SpaceShip s, float t)
    {
        const float Lasts = 0.95f; var fl = s.Flight; var k = s.Kind; float sight = InSight(s, t), far = 45 + k.Length * 0.16f;
        { var (power, way) = fl.Jet(t); s.Burns.Jet = power * sight; if (power * sight > 0.01f) Blow(s.Node.Transform, way, power * sight, 0, 0, true); } // the jets themselves, narrow where they leave the hull
        for (int n = (int)MathF.Ceiling(Math.Max(0, t - Lasts) / Tenth); n * Tenth <= t; n++) { float then = n * Tenth; var (power, way) = fl.Jet(then); if (power * sight > 0.01f) Blow(Stood(fl, then), way, power * sight, n, t - then, false); }

        void Blow(Transform3D was, Vector3 way, float power, int n, float since, bool jet)
        {
            var local = was.Basis.Orthonormalized().Transposed() * way; bool ahead = Math.Abs(local.Z) > Math.Abs(local.X); float strong = Math.Min(1, power / 0.25f) * (0.35f + 0.65f * power);
            if (k.Jets.Length > 0) // a model whose builder has marked its nozzles: the two or three that lie farthest out on the side the gas leaves to. Bigger ones blow a bigger cloud
            {
                Span<int> taken = stackalloc int[3] { -1, -1, -1 };
                for (int two = 0; two < (k.Length > 900 ? 3 : 2); two++)
                {
                    int best = -1; float most = -1e9f; for (int i = 0; i < k.Jets.Length; i++) // the farthest out; after the first one, one that lies well away from it
                    {
                        var at = k.Jets[i].At; float score = at.X / k.Size.X * local.X * 2 + at.Z / k.Length * local.Z * 2 + at.Y / k.Size.Y * 0.2f; foreach (int o in taken) if (o == i) score -= 99; else if (o >= 0) score += Math.Min(0.5f, (ahead ? Math.Abs(k.Jets[o].At.X - at.X) / k.Size.X : Math.Abs(k.Jets[o].At.Z - at.Z) / k.Length));
                        if (score > most) { most = score; best = i; }
                    }
                    if (best < 0 || most < -50) return; taken[two] = best; One(k.Jets[best].At, 5 + k.Jets[best].Size * 0.45f + k.Length * 0.008f, two);
                }
                return;
            }
            // the two of the four corners that look that way: both on one side when it is pushed sideways, both at the bow when it brakes
            Span<float> scores = stackalloc float[4]; for (int i = 0; i < 4; i++) scores[i] = (i % 2 == 0 ? 1 : -1) * local.X + (i < 2 ? 1 : -1) * local.Z;
            for (int two = 0; two < 2; two++) { int best = 0; for (int i = 1; i < 4; i++) if (scores[i] > scores[best]) best = i; scores[best] = -9; One(new Vector3((best % 2 == 0 ? 1 : -1) * k.Size.X * (ahead ? 0.30f : 0.46f), 0, (best < 2 ? 1 : -1) * k.Length * (ahead ? 0.46f : 0.36f)), 7 + k.Length * 0.020f, two); }

            void One(Vector3 from, float size, int two)
            {
                if (jet) { var mouth = was * from; Fx.Streak(mouth, mouth + way * far * 0.34f, size * 0.16f, size * 0.42f, new Vector3(0.34f, 0.38f, 0.41f) * strong, 0.5f); return; }
                float old = since / Lasts; var p = was * (from * fl.Scale) + way * (far * (1 - MathF.Exp(-old * 2.6f))) + fl.Speed(n * Tenth) * (0.6f * since);
                Fx.Puff(p, size * (0.32f + 1.55f * old), new(0.24f, 0.255f, 0.26f), 0.46f * strong * Math.Min(1, since / 0.07f) * (1 - old) * (1 - old), Frac(n * 0.37f + two * 0.5f + s.Phase), 0, n * 0.7f, 18);
            }
        }
    }

    /// <summary>How much of a ship the Hand sees (0 to 1). What a ship leaves behind goes out with it when it gets lost in the gas, and nothing is added while nobody sees it.</summary>
    float InSight(SpaceShip s, float t) => _war?.Shown(s.Index, Math.Min(t, s.Flight.Dead - 0.01f)) ?? 1;
    static float Frac(float x) => x - MathF.Floor(x);

    /// <summary>The wake follows the way the ship came, not the way it looks: it is strong where the ship was fast and closes with time. Slow: a moving ship's wake closes more slowly than the one
    /// in the target pictures, because its length is what shows how fast the ship goes.</summary>
    void Wake(SpaceShip s, float t)
    {
        if (_place.Map.Furrow > 0) { Furrow(s, t); return; }
        const float U = SpaceLook.Unit; const int N = 40; const float Slow = 0.6f; var k = s.Kind; var fl = s.Flight; float sight = InSight(s, t), w = k.Wake * U, top = Math.Max(20, fl.Ship.TopSpeed), most = 22 * w / top / Slow, shut = 14 + k.Length / top, deep = 0.55f + 0.45f * Math.Min(1, w / 330); // a Writ scratches a thread into a cloud, a Mandate opens it. shut: seconds until the cloud has closed again, 16 behind a Writ, 23 behind a Mandate, a minute behind an Edict, or the furrow of a ship so long and slow would be shorter than its hull
        Span<(Vector3 at, Vector3 way, float x, float strong)> band = stackalloc (Vector3, Vector3, float, float)[N]; Span<float> open = stackalloc float[N]; var way = s.Forward;
        for (int i = 0; i < N; i++)
        {
            float old = most * i / (N - 1), then = Math.Max(0, t - old); var v = fl.Speed(then); float fast = v.Length() / top; if (fast > 0.02f) way = v / v.Length();
            float strong = Mathf.SmoothStep(0.03f, 0.55f, fast) * (then > 0 ? sight * InSight(s, then) : 0);
            band[i] = (fl.Place(then) - way * (k.Length * 0.3f), way, old * top / w * Slow, strong); open[i] = strong * deep * (1 - Mathf.SmoothStep(shut * 0.5f, shut, old)); if (open[i] > 0.01f) _clouds?.Cut(band[i].at, w * 3);
        }
        Field.Band(band, w * 9, open: open);
    }

    /// <summary>A ship that breaks out of a cloud drags a wisp of it along: torn strands in the cloud's own colour, on the way the ship really took, that fall behind it and dissolve. Worked out from the flight
    /// alone, so it is the same after a jump in time. Only for a ship the player sees now and saw when it came out.</summary>
    void Wisp(SpaceShip s, float t)
    {
        const float Step = 0.5f; float sight = InSight(s, t); if (_clouds == null || _clouds.Mats.Count == 0 || Parts.Step < 6 || sight <= 0.01f) return;
        var fl = s.Flight; var k = s.Kind; float wide = k.Size.X * fl.Scale, slow = MathF.Sqrt(Math.Clamp(wide / Math.Max(1, fl.Ship.TopSpeed) / 2.2f, 1, 6)), Lasts = 9 * slow, Drag = 4.5f * slow; // slow: how many times longer everything takes behind a ship as wide and slow as an Edict (a Mandate: 1)
        Vector3 Stern(float then) { var was = Stood(fl, Math.Max(0, then)); return was * new Vector3(0, 0, k.Length * 0.40f); }
        int first = Math.Max(1, (int)MathF.Ceiling((t - Lasts - 1.3f * slow) / Step)), last = (int)(t / Step), cloud = first <= last ? _clouds.At(Stern((first - 1) * Step)) : -1;
        for (int n = first; n <= last; n++)
        {
            float o = n * Step; int was = cloud; cloud = _clouds.At(Stern(o)); if (was < 0 || cloud >= 0) continue;
            float strong = sight * InSight(s, o) * Mathf.SmoothStep(0.05f, 0.5f, fl.Speed(o).Length() / Math.Max(1, fl.Ship.TopSpeed)); if (strong < 0.02f) continue;
            var l = _clouds.Look(was); var sun = _place.Sun; var c = sun.Colour * sun.Strength * l.Lit!.Value; c = c.Lerp(Vector3.One * c.Dot(new Vector3(0.3f, 0.6f, 0.1f)), 0.3f) * 0.95f + l.Body!.Value * 3; int many = Math.Clamp((int)(k.Length / 75), 5, 16);
            for (int i = 0; i < many; i++)
            {
                float seed = Frac(i * 0.618f + n * 0.37f + s.Phase), side = Frac(i * 0.755f + 0.31f * n) * 2 - 1, from = o + slow * (3.4f * Frac(i * 0.569f + 0.17f) - 2.2f), old = t - from, age = old / slow; if (old <= 0) continue;
                float then = from + Drag * (1 - MathF.Exp(-old / Drag)), back = (2.4f + 0.40f * age) * slow * slow * (0.55f + 0.9f * Frac(i * 0.911f + 0.4f)), left = 1 - old / Lasts; if (left <= 0) continue; // it is pulled along at first and hangs in space at last
                var head = Stern(then); var tail = Stern(then - back); var way = head - tail; if (way.LengthSquared() < 100) continue; var across = new Vector3(-way.Z, 0, way.X).Normalized() * (wide * 0.55f * side); var up = Vector3.Up * (wide * 0.35f * (Frac(i * 0.43f + 0.2f) * 2 - 1));
                Fx.Wisp(tail + across * 1.3f + up, head + across * (0.8f + 0.10f * age) + up, wide * (0.30f + 0.045f * age), wide * (0.17f + 0.035f * age), c, strong * 0.85f * Math.Min(1, age / 0.8f) * Math.Min(1, (t - o) / slow) * MathF.Pow(left, 1.2f), seed);
            }
        }
    }

    /// <summary>The road a hull leaves in the dust and the pebbles of a place (order 144): open under the hull, and behind it along the way its stern really came; it closes from its sides, a wide one more slowly. x: 0 open, 1 closed.</summary>
    void Furrow(SpaceShip s, float t)
    {
        const int Hull = 4, N = Hull + 18; var k = s.Kind; var fl = s.Flight; float half = k.Size.X * 0.5f * fl.Scale, sight = InSight(s, t), closes = _place.Map.Furrow * (0.7f + half / 330); if (sight <= 0) return;
        Span<(Vector3 at, Vector3 way, float x, float strong)> band = stackalloc (Vector3, Vector3, float, float)[N]; var way = s.Forward; var here = fl.Place(t);
        for (int i = 0; i < Hull; i++) { float along = i / (float)Hull; band[i] = (here + way * (k.Length * fl.Scale * (0.5f - along)), way, 0, sight * Mathf.SmoothStep(0, 0.55f, along)); }
        for (int i = Hull; i < N; i++)
        {
            float old = closes * (i - Hull) / (N - 1 - Hull), then = Math.Max(0, t - old); var pose = fl.Pose(then); var stern = pose * new Vector3(0, 0, k.Length * 0.5f); var step = band[i - 1].at - stern; step.Y = 0; if (step.Length() > 1) way = step.Normalized();
            band[i] = (stern, way, old / closes, then > 0 ? sight * InSight(s, then) : 0); if (band[i].strong > 0.01f) _clouds?.Cut(stern, half * 3);
        }
        Field.Band(band, half * Roads, (int)MathF.Round(half / SpaceLook.Unit * 10));
    }
    const float Roads = 2.2f; // the band is so many times as wide as the hull: the rim lies beside the road (space_wake.gdshader)
}
