using System;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The skin of a planet: colour, height and clouds for a direction from its middle (y is its axis). The kinds and their numbers are the Planet Maker's, worked out once instead of for every picture.</summary>
sealed class SpaceGlobe
{
    readonly SpacePlanet _p; readonly Vector3 _off; readonly (Vector3 At, float R, float Deep)[] _craters; readonly (float Lat, float Lon, float Size)[] _storms; readonly float _coast;
    /// <summary>How high its highest land stands, in radii: much more than in nature, or nothing would show.</summary>
    public float Tall => _p.Kind switch { PlanetKind.Gas => 0.0016f, PlanetKind.Lava => 0.010f, _ => 0.006f + 0.014f * _p.Mountains };

    public SpaceGlobe(SpacePlanet p)
    {
        _p = p; var r = SpaceLook.Rng(p.Seed * 31 + 7); float R() => (float)r(); _off = new Vector3(R(), R(), R()) * 40;
        Vector3 Any() { float y = R() * 2 - 1, a = R() * Mathf.Tau, s = MathF.Sqrt(1 - y * y); return new Vector3(s * MathF.Cos(a), y, s * MathF.Sin(a)); }
        _craters = Enumerable.Range(0, (int)(p.Craters * 150)).Select(_ => { float q = R(); return (Any(), 0.012f + 0.15f * q * q * q * q, 0.5f + 0.5f * R()); }).ToArray();
        _storms = Enumerable.Range(0, p.Oval != null ? 0 : Math.Clamp(p.Storms, 0, 8)).Select(i => ((R() * 2 - 1) * 0.55f, R() * Mathf.Tau, (i == 0 ? 0.20f : 0.08f) * (0.7f + 0.6f * R()))).ToArray();
        if (p.Sea > 0) { var some = Enumerable.Range(0, 4000).Select(_ => Land(Any())).OrderBy(v => v).ToArray(); _coast = some[(int)Math.Clamp(p.Sea * some.Length, 0, some.Length - 1)]; }
    }

    static float Mix(float a, float b, float t) => a + (b - a) * t;
    Vector3 Ramp(float t) { var c = _p.Colours; t = Math.Clamp(t, 0, 1) * 3; int i = Math.Min((int)t, 2); return c[i].Lerp(c[i + 1], t - i); }

    /// <summary>The rough height of the land: continents that push each other about, with mountain chains on them.</summary>
    float Land(Vector3 q)
    {
        var p = q * (1.35f * Math.Max(0.3f, _p.Scale)) + _off; var w = new Vector3(SpaceNoise.Cloud(p * 1.1f, 3), SpaceNoise.Cloud(p * 1.1f + Vector3.One * 11, 3), SpaceNoise.Cloud(p * 1.1f + Vector3.One * 23, 3)) - Vector3.One * 0.5f;
        float broad = SpaceNoise.Cloud(p + w * 1.5f, 7), chain = SpaceNoise.Ridge(p * 2.1f + w * 1.8f, 6), where = SpaceNoise.Step(0.42f, 0.66f, SpaceNoise.Cloud(p * 0.8f + Vector3.One * 37, 3)); return broad + 0.34f * _p.Mountains * where * (chain - 0.30f);
    }

    public Vector3 At(Vector3 q, out float high) => _p.Kind == PlanetKind.Gas ? Bands(q, out high) : _p.Blown is { } storm ? Sands(q, storm, out high) : Ground(q, out high);

    Vector3 Ground(Vector3 q, out float high)
    {
        float land = Land(q), fine = SpaceNoise.Cloud(q * 22 * _p.Scale + _off, 4), dips = 0, rays = 0;
        foreach (var (at, r, deep) in _craters)
        {
            float d2 = (q - at).LengthSquared(); if (d2 > r * r * 9) continue; float d = MathF.Sqrt(d2) / r; if (d < 1.35f) dips += deep * (d < 1 ? -(1 - d * d) * 0.55f + 0.30f * SpaceNoise.Step(0.72f, 1.0f, d) : 0.30f * (1.35f - d) / 0.35f) * MathF.Sqrt(r) * 2.2f;
            rays += deep * 0.5f * (1 - d / 3) * (1 - d / 3) * (r < 0.05f ? 1 : 0.4f);
        }
        float cold = Math.Abs(q.Y) + 0.10f * (land - 0.5f) * 4 + 0.05f * (fine - 0.5f); var c = _p.Colours;
        if (_p.Sea > 0 && land < _coast) // under water: flat, darker the deeper
        {
            float deep = Math.Clamp((_coast - land) * 7, 0, 1); high = _coast; var sea = c[0].Lerp(c[1], 0.45f * (1 - deep)) * (0.55f + 0.45f * (1 - deep)); if (_p.Ice > 0) { float ice = SpaceNoise.Step(1.02f - 0.55f * _p.Ice, 1.08f - 0.55f * _p.Ice, cold); sea = sea.Lerp(c[4], ice); } return sea;
        }
        float up = _p.Sea > 0 ? Math.Clamp((land - _coast) * 2.6f + 0.12f, 0, 1) : Math.Clamp((land - 0.5f) * 2.3f + 0.5f, 0, 1); high = land + dips * 0.35f + 0.05f * (fine - 0.5f) * (0.4f + _p.Mountains);
        // the colour goes with the height, but not only: dry and damp country, dust that the wind has drawn out along the belts
        float kind = SpaceNoise.Cloud(q * new Vector3(3.1f, 5.6f, 3.1f) * _p.Scale + _off * 1.7f, 5), dust = SpaceNoise.Cloud(q * new Vector3(2.2f, 11, 2.2f) + _off * 0.6f, 5);
        var col = Ramp(0.10f + 0.62f * up + 0.55f * (kind - 0.5f) + 0.22f * (fine - 0.5f)); col = col.Lerp(c[3], 0.55f * SpaceNoise.Step(0.55f, 0.78f, dust) * (1 - 0.6f * _p.Mountains * up)); col *= 0.80f + 0.40f * fine; col = col.Lerp(c[4], Math.Clamp(rays, 0, 0.6f));
        float snow = SpaceNoise.Step(0.86f, 1.0f, up + 0.2f * (fine - 0.5f)) * 0.6f * _p.Mountains; if (_p.Ice > 0) snow = Math.Max(snow, SpaceNoise.Step(0.98f - 0.55f * _p.Ice, 1.05f - 0.55f * _p.Ice, cold)); col = col.Lerp(c[4], snow);
        if (_p.Kind == PlanetKind.Ice) { float crack = SpaceNoise.Step(0.80f, 0.97f, SpaceNoise.Ridge(q * 3.4f * _p.Scale + _off, 4)); col = col.Lerp(c[0], crack * 0.75f); high -= crack * 0.05f; }
        if (_p.Kind == PlanetKind.Lava) { float crack = SpaceNoise.Step(0.82f, 0.98f, SpaceNoise.Ridge(q * 4.2f * _p.Scale + _off, 5)) * SpaceNoise.Step(0.62f, 0.40f, land); col = col.Lerp(new Vector3(1.0f, 0.86f, 0.52f), crack); high -= crack * 0.05f; }
        return col;
    }

    // a desert as one sees it from far off: a few large quiet countries in two sands, highlands of bone, and one storm that is thousands of kilometres long
    Vector3 Sands(Vector3 q, (float Up, float Round, float Long, float High, float Steep) s, out float high)
    {
        var p = q * (1.15f * _p.Scale) + _off; var w = new Vector3(SpaceNoise.Cloud(p * 1.3f, 3), SpaceNoise.Cloud(p * 1.3f + Vector3.One * 11, 3), SpaceNoise.Cloud(p * 1.3f + Vector3.One * 23, 3)) - Vector3.One * 0.5f; var c = _p.Colours;
        float land = SpaceNoise.Cloud(p + w * 1.4f, 6), upland = SpaceNoise.Cloud(p * 1.2f + w * 1.9f + Vector3.One * 37, 6), grain = SpaceNoise.Cloud(q * 24 + _off, 4) - 0.5f, blown = SpaceNoise.Cloud(q * new Vector3(2.4f, 13, 2.4f) + w * 1.5f + _off * 0.6f, 5) - 0.5f; // the wind draws the sand out along the belts
        float dark = SpaceNoise.Step(0.47f, 0.56f, land + 0.10f * blown), bone = SpaceNoise.Step(0.53f, 0.63f, upland + 0.05f * grain); var col = c[2].Lerp(c[1], dark); col = col.Lerp(c[3], bone); col *= 1 + 0.20f * blown + 0.10f * grain;
        high = 0.10f * bone * SpaceNoise.Ridge(q * 7 + w * 1.6f + _off, 5) + 0.012f * blown;
        var d = Storm(q, w, s); col *= 1 - d.Ahead; high = high * (1 - d.Dust) + d.Dust * d.High; return col.Lerp(c[4].Lerp(c[2], d.Low) * d.Tone, d.Dust * 0.92f);
    }

    // the storm: a wall in front, clear cut and heaped up; behind it the dust hangs in threads and thins out. Low: how much of it is the sand below; Ahead: the shadow it throws before it
    (float Dust, float Tone, float Low, float High, float Ahead) Storm(Vector3 q, Vector3 w, (float Up, float Round, float Long, float High, float Steep) s)
    {
        float along = Mathf.Wrap(MathF.Atan2(q.Z, q.X) - s.Round, -MathF.PI, MathF.PI) / s.Long; if (MathF.Abs(along) > 1.15f) return default;
        float lobes = SpaceNoise.Cloud(q * new Vector3(4.2f, 3.0f, 4.2f) + w * 0.8f + _off * 1.3f, 3) - 0.5f, bend = 1.1f * s.High * MathF.Sin(along * 3.6f + 0.6f) + 3.4f * s.High * lobes, up = (q.Y - s.Up - s.Steep * along - bend) / (s.High * (1 - 0.60f * along * along)), heaps = SpaceNoise.Cloud(q * new Vector3(11, 13, 11) + w * 3 + _off, 5) - 0.5f, puffs = SpaceNoise.Cloud(q * 34 + _off, 4) - 0.5f;
        float front = up + 2.0f * heaps + 0.9f * puffs, wall = SpaceNoise.Step(-0.12f, 0.30f, front), threads = SpaceNoise.Cloud(q * new Vector3(4, 24, 4) + w * 5 + _off, 5) - 0.5f, tail = SpaceNoise.Step(2.6f, 0.10f, up + 4.2f * threads + 0.8f * heaps), ends = SpaceNoise.Step(1.10f, 0.45f, MathF.Abs(along) + 0.9f * heaps + 0.8f * threads);
        return (wall * tail * ends, 0.95f + 0.62f * heaps + 0.30f * puffs, 0.55f * SpaceNoise.Step(0.3f, 2.2f, up), (0.10f + 0.60f * heaps + 0.20f * puffs) * SpaceNoise.Step(1.8f, 0.1f, up), 0.26f * SpaceNoise.Step(-0.8f, -0.05f, front) * (1 - wall) * ends);
    }

    /// <summary>The same storm over a planet that somebody else has painted (a system's own, <see cref="SpaceHome"/>): how thick the dust is, how light, how high it stands; and the thin dust that hangs over all of the world, drawn out along the wind.</summary>
    public (float Dust, float Tone, float High, float Veil) Over(Vector3 q)
    {
        var p = q * (1.15f * _p.Scale) + _off; var w = new Vector3(SpaceNoise.Cloud(p * 1.3f, 3), SpaceNoise.Cloud(p * 1.3f + Vector3.One * 11, 3), SpaceNoise.Cloud(p * 1.3f + Vector3.One * 23, 3)) - Vector3.One * 0.5f;
        float blown = SpaceNoise.Cloud(q * new Vector3(2.4f, 13, 2.4f) + w * 1.5f + _off * 0.6f, 5) - 0.5f; var d = Storm(q, w, _p.Blown.Value); return (d.Dust * 0.92f, d.Tone * (1 - 0.35f * d.Low) * (1 - d.Ahead), d.High, Math.Clamp(0.80f + 1.2f * blown, 0.5f, 0.95f));
    }

    // a gas planet: broad and narrow belts, fading towards the poles, torn where they rub against each other
    float Belt(float la) { float ph = MathF.PI * _p.Belts * 0.5f * (la + 0.045f * (SpaceNoise.Cloud(new Vector3(la * 2.3f + 3, _off.X, 0.5f), 2) - 0.5f) * 2); return (MathF.Sin(ph + _off.X) + 0.55f * MathF.Sin(1.63f * ph + _off.Y + 1) + 0.5f * MathF.Sin(0.41f * ph + _off.Z)) * 0.49f * Mix(1, 0.45f, SpaceNoise.Step(0.62f, 0.95f, MathF.Abs(la))); }

    Vector3 Bands(Vector3 q, out float high)
    {
        float storm = 0, eye = 0; foreach (var (lat, lon, size) in _storms) // a storm twists the belts round itself
        {
            float k = MathF.Sqrt(Math.Max(1 - lat * lat, 0.05f)), dl = Mathf.Wrap(MathF.Atan2(q.Z, q.X) - lon, -MathF.PI, MathF.PI) * k; var d2 = new Vector2(dl / (size * 1.9f), (q.Y - lat) / size); float d = d2.Length(); if (d > 2.3f) continue;
            float a = (lat > 0 ? 1 : -1) * 3.4f * MathF.Exp(-d * d * 1.35f); var t = d2.Rotated(a) - d2; float y2 = Math.Clamp(q.Y + t.Y * size, -0.995f, 0.995f), s = MathF.Sqrt(1 - y2 * y2) / MathF.Sqrt(Math.Max(1 - q.Y * q.Y, 0.01f)); q = new Vector3(q.X * s, y2, q.Z * s).Rotated(Vector3.Up, t.X * size * 1.9f / k); storm += MathF.Exp(-d * d * 0.35f); eye = Math.Max(eye, SpaceNoise.Step(1.0f, 0.5f, d));
        }
        float calm = 1; if (_p.Oval is { } o) // the belts part before it and close behind it
        {
            float k = MathF.Sqrt(Math.Max(1 - o.Up * o.Up, 0.05f)), along = Mathf.Wrap(MathF.Atan2(q.Z, q.X) - o.Round, -MathF.PI, MathF.PI) * k / (o.Size * o.Long), up = (q.Y - o.Up) / o.Size, d = MathF.Sqrt(along * along + up * up);
            if (d < 3.2f)
            {
                float turn = MathF.Atan2(up, along) + 2.2f * d, arms = SpaceNoise.Cloud(new Vector3(MathF.Cos(turn) * 1.5f, MathF.Sin(turn) * 1.5f, d * 2.4f) + _off, 4) - 0.5f, torn = SpaceNoise.Cloud(q * new Vector3(16, 34, 16) + _off, 4) - 0.5f; // it turns: threads wound into it, a torn edge
                float push = 0.85f * MathF.Exp(-d * d * 0.55f); q = new Vector3(q.X, Math.Clamp(q.Y - up * o.Size * push, -0.995f, 0.995f), q.Z).Normalized();
                eye = SpaceNoise.Step(1.10f, 0.50f, d + 0.55f * torn + 0.35f * arms) * Math.Clamp(0.86f + 0.9f * arms, 0.45f, 1); calm = 1 - 0.7f * SpaceNoise.Step(1.2f, 0.4f, d);
            }
        }
        float la = MathF.Asin(Math.Clamp(q.Y, -0.999f, 0.999f)) * 0.63662f, s0 = Belt(la), edge = MathF.Exp(-s0 * s0 * 9), st = _p.Stirred * calm; var p = q * new Vector3(3.4f, 6.5f, 3.4f) + _off; float amp = st * (0.02f + 0.26f * edge) * (1 + 1.6f * storm), wy = SpaceNoise.Cloud(p, 5) - 0.5f, wz = SpaceNoise.Cloud(p * 2.7f + Vector3.One * 17.3f, 5) - 0.5f;
        float t0 = 0.06f + 0.88f * SpaceNoise.Step(-0.62f, 0.62f, Belt(la + amp * (wy * 1.6f + wz * 0.7f))); t0 += (SpaceNoise.Cloud(q * new Vector3(4, 18, 4) + _off + Vector3.One * 11, 5) - 0.5f) * st * (0.16f + 0.18f * edge) * (1 + storm) + (SpaceNoise.Cloud(q * new Vector3(5, 14, 5) + _off + Vector3.One * 97, 5) - 0.5f) * (0.22f + 0.2f * st) * (1 - 0.6f * edge) + (SpaceNoise.Cloud(q * new Vector3(13, 70, 13) + _off, 3) - 0.5f) * 0.10f * st;
        var c = Ramp(t0); high = t0; return c.Lerp(_p.Colours[4], eye * (_p.Oval != null ? 0.85f : 0.55f));
    }

    /// <summary>How thick the clouds are over a place: belts of weather, storms with arms, small heaps at their edges.</summary>
    public float Cloud(Vector3 q)
    {
        float l = Math.Abs(q.Y); var c = q; foreach (var (lat, lon, size) in _storms) { float k = MathF.Sqrt(1 - lat * lat); var eye = new Vector3(k * MathF.Cos(lon), lat, k * MathF.Sin(lon)); float d2 = 1 - q.Dot(eye); c = c.Rotated(eye, (lat > 0 ? 1 : -1) * 2.3f * MathF.Exp(-d2 / (0.02f + size * 0.25f))); }
        float zonal = 0.07f * MathF.Exp(-l * l / 0.017f) - 0.05f * MathF.Exp(-(l - 0.40f) * (l - 0.40f) / 0.017f) + 0.10f * MathF.Exp(-(l - 0.78f) * (l - 0.78f) / 0.022f); var p = c * new Vector3(2, 3.4f, 2) + _off * 1.3f; var w = new Vector3(SpaceNoise.Cloud(p * 1.2f, 3), SpaceNoise.Cloud(p * 1.2f + Vector3.One * 7, 3), SpaceNoise.Cloud(p * 1.2f + Vector3.One * 13, 3)) - Vector3.One * 0.5f;
        float body = SpaceNoise.Cloud(p + w * 1.3f, 7) + zonal, heaps = SpaceNoise.Cloud(c * 26 + _off, 4), from = Mix(0.74f, 0.36f, Math.Clamp(_p.Clouds, 0, 1)); return SpaceNoise.Step(from, from + 0.26f, body + 0.17f * (heaps - 0.5f)) * (0.72f + 0.5f * heaps);
    }
}
