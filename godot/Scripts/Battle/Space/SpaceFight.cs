using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The worst case of the light test: eight ships a side, all their squadrons out, every gun firing at the rate the ship data gives, two ships blowing up. Decoration only: where a shell
/// lands means nothing. Everything is worked out from the clock alone, so a second look at the same moment draws the same picture, on a fast computer and on a slow one.
/// </summary>
public sealed class SpaceFight
{
    const float Reload = 20, PulseReload = 10, ShellSpeed = 1100, SlugSpeed = 2000, SlugReach = 1700; // checks G2, P1, G4, K1, K2
    const int Craft = 12; const float CraftShow = 6; // craft in a squadron; drawn six times larger than life (25-ship-specs.md)
    static readonly string[] HandFighters = { "Gleaner", "Sickle", "Thresher", "Winnower" }, CollFighters = { "Swift", "Fang", "Ox", "Breaker" };

    sealed class Guns { public SpaceShip S; public Vector3[] Heavy, Ciws, Pulse; public int Turns, Slugs, Pulses; public List<SpaceShip> Foes; }
    sealed class Squad { public string Cls; public bool You; public SpaceShip Carrier, Target; public float Phase, R, Speed; public Vector3 Mid, Dir; }

    readonly SpaceScene _s; readonly List<Guns> _guns = new(); readonly List<Squad> _squads = new(); readonly Dictionary<string, (MultiMesh mm, List<Squad> list, float[] buf)> _craft = new(StringComparer.Ordinal);
    readonly List<Wreck> _wrecks = new();
    sealed class Wreck { public SpaceShip S; public Node3D Bow, Stern; public ShaderMaterial[] Mats; public float Burst; }

    public int Squadrons => _squads.Count; public int CraftOut => _squads.Count * Craft;
    /// <summary>Seconds from one pair of deaths to the next, and whether the pairs take turns (the heat minute) or the same two die every time (the measured cases).</summary>
    public float Round = 3.5f; public bool TakeTurns;

    public SpaceFight(SpaceScene s, Node3D root)
    {
        _s = s; if (root.GetChildCount() == 0) return;
        var all = new List<SpaceShip>(); s.Set(new SpaceParts()); all.AddRange(s.Ships); var data = GameBoot.LoadData().NewBattle; int n = 0;
        foreach (var ship in all)
        {
            var c = data.Class(ship.Kind.Name); int Sum(WeaponKind w) => c.Batteries.Where(b => b.Weapon == w).Sum(b => b.Guns);
            Vector3[] At(string kind) { var a = ship.Kind.Turrets.Where(t => t.Kind == kind).Select(t => t.At).ToArray(); return a.Length > 0 ? a : ship.Kind.Turrets.Select(t => t.At).ToArray(); }
            _guns.Add(new Guns { S = ship, Heavy = At("heavy"), Ciws = At("ciws"), Pulse = At("pulse"), Turns = (Sum(WeaponKind.HeavyCannon) + 1) / 2, Slugs = Sum(WeaponKind.LaserCannon), Pulses = (Sum(WeaponKind.IonCannon) + 1) / 2, Foes = all.Where(o => o.You != ship.You).OrderBy(o => o.Home.DistanceSquaredTo(ship.Home)).Take(4).ToList() });
            for (int q = 0; q < c.FighterSquadrons; q++, n++)
            {
                var f = ship.You ? HandFighters : CollFighters; var foes = all.Where(o => o.You != ship.You).ToList();
                _squads.Add(new Squad { Cls = f[q % f.Length], You = ship.You, Carrier = ship, Target = foes[n * 5 % foes.Count], Phase = n * 2.4f, R = 420 + n * 97 % 900, Speed = 420 + n * 53 % 240 });
            }
        }
        foreach (var g in _squads.GroupBy(q => q.Cls).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var k = SpaceShips.Get(g.Key); var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = k.Meshes[^1], InstanceCount = g.Count() * Craft };
            root.AddChild(new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-20000, -3000, -20000), new Vector3(40000, 6000, 40000)) }); // a craft is too small to throw one (check L5: from the Wasp up)
            _craft[g.Key] = (mm, g.ToList(), new float[g.Count() * Craft * 12]);
        }
        // every pair that can die: the two of the measured cases are big ships whose burst is 700 m wide (table "How a ship dies")
        foreach (string cls in new[] { "Mandate II", "Homeward", "Decree", "Jubilee", "Warrant", "Nest" })
        {
            var ship = all.First(x => x.Kind.Name == cls); var k = ship.Kind; var w = new Wreck { S = ship, Burst = k.Length > 600 || cls == "Jubilee" ? 700 : k.Length, Mats = new ShaderMaterial[4] };
            for (int h = 0; h < 2; h++)
            {
                var hull = new ShaderMaterial { Shader = SpaceLook.Shader("space_hull", "WRECK") }; foreach (string p in new[] { "steel", "sun_dir", "sun_strength", "paint", "hot", "dark_from", "dark_to", "dark_n", "sky_light", "gas_light", "shade_map", "shade_top", "shade_span", "shade_high" }) hull.SetShaderParameter(p, k.Hull.GetShaderParameter(p));
                var lit = new ShaderMaterial { Shader = SpaceLook.Shader("space_lit", "WRECK") }; lit.SetShaderParameter("power", 0.05f); hull.SetShaderParameter("engines_on", 0f);
                foreach (var m in new[] { hull, lit }) { m.SetShaderParameter("cut", 0.06f * k.Length / SpaceLook.Unit); m.SetShaderParameter("half_side", h == 0 ? -1f : 1f); }
                w.Mats[h * 2] = hull; w.Mats[h * 2 + 1] = lit; var node = SpaceShips.Spawn(k, hull, lit); node.Visible = false; root.AddChild(node); if (h == 0) w.Bow = node; else w.Stern = node;
            }
            _wrecks.Add(w);
        }
    }

    static float H(int a, int b = 0) { uint h = unchecked((uint)(a * 374761393 + b * 668265263)); h = unchecked((h ^ (h >> 13)) * 1274126177u); h ^= h >> 16; return (h & 0xffffff) / 16777216f; }
    static Vector3 HV(int a, int b) => new(H(a, b) - 0.5f, H(a, b + 101) - 0.5f, H(a, b + 202) - 0.5f);

    public void Draw(float t)
    {
        Deaths(t); Squads(t); int id = 0;
        foreach (var g in _guns) { id += 1000; if (g.S.Node.Visible) Fire(g, t, id); }
    }

    // ---------------------------------------------------------------- guns

    void Fire(Guns g, float t, int id)
    {
        var fx = _s.Fx; var tint = g.S.You ? SpaceLook.You : SpaceLook.Foe;
        // heavy guns: the turrets take turns, spread evenly over the reload; two shells a turn (check G2)
        for (int k = 0; k < g.Turns; k++)
        {
            float since = Mathf.PosMod(t - k * Reload / g.Turns - id * 0.37f, Reload); int shot = (int)MathF.Floor((t - k * Reload / g.Turns - id * 0.37f) / Reload), seed = id + k * 7 + shot * 131;
            var foe = g.Foes[(int)(H(seed) * g.Foes.Count) % g.Foes.Count]; if (!foe.Node.Visible) continue;
            var from = g.S.World(g.Heavy[k % g.Heavy.Length]); var aim = new Vector3((H(seed, 1) - 0.5f) * foe.Kind.Size.X * 0.7f, foe.Kind.Size.Y * 0.22f, (H(seed, 2) - 0.5f) * foe.Kind.Length * 0.8f);
            var to = foe.World(aim); var line = to - from; float far = line.Length(), flight = far / ShellSpeed; var d = line / far; if (since > flight + 2.6f) continue;
            if (since < 1) _s.Muzzle(from, d, since < 0.15f ? 1 - since / 0.15f : 0, 1 - since);
            var side = d.Cross(Vector3.Up).Normalized() * 22;
            for (int two = -1; two <= 1; two += 2)
            {
                bool hits = H(seed, 5 + two) < 0.65f; float end = hits ? flight : flight + 1.2f; if (since > end) continue;
                var p = from + side * two * 0.5f + d * (ShellSpeed * since) + (hits ? Vector3.Zero : side * two * 4 * since / flight); float len = Math.Min(170, ShellSpeed * since);
                fx.Trail(p - d * Math.Min(1900, ShellSpeed * since), p, 19, 7, tint * 0.55f + Vector3.One * 0.05f, 0.85f, H(seed, two + 3), 0.55f); fx.Streak(p - d * len, p, 2.3f, 5.2f, new(7.5f, 7.4f, 7.0f)); fx.Glow(p - d * 11, 38, new(0.55f, 0.55f, 0.50f), 0.5f, 0);
            }
            if (since > flight && H(seed, 4) < 0.65f) Hit(to, -d, foe.Kind.Length, since - flight, seed);
        }
        // pulse guns: no bolt, a hard flash at the gun, and the target's shield crackles (check P1)
        for (int k = 0; k < g.Pulses; k++)
        {
            float since = Mathf.PosMod(t - k * PulseReload / g.Pulses - id * 0.21f, PulseReload); if (since > 0.5f) continue; var foe = g.Foes[k % g.Foes.Count]; var p = g.S.World(g.Pulse[k % g.Pulse.Length]);
            if (since < 0.1f) { fx.Glow(p, 70, new(2.2f, 2.8f, 4), 2, 20); if (_s.Parts.FireLight) _s.Field.Light(p, new Vector3(0.5f, 0.75f, 1) * 7, 260); }
            if (foe.Node.Visible) for (int i = 0; i < 4; i++) { var q = foe.World(new Vector3((H(id + k, i) - 0.5f) * foe.Kind.Size.X, foe.Kind.Size.Y * 0.4f, (H(id + k, i + 9) - 0.5f) * foe.Kind.Length)); fx.Streak(q, q + HV(id + k * 5 + (int)(since * 20), i) * 90, 1, 2.5f, new Vector3(2, 2.6f, 4) * (1 - since * 2)); }
        }
        // CIWS: ten slugs a second from each gun, fanned over 15 degrees, at the nearest squadron or ship in reach (check K1)
        if (g.Slugs == 0) return; Vector3 aimAt = default; float best = 1e12f; Vector3 me = g.S.Node.Position;
        foreach (var q in _squads) if (q.You != g.S.You) { float dd = q.Mid.DistanceSquaredTo(me); if (dd < best) { best = dd; aimAt = q.Mid; } }
        for (int gun = 0; gun < g.Slugs; gun++)
        {
            var from = g.S.World(g.Ciws[gun % g.Ciws.Length]); var d0 = (aimAt - from).Normalized(); float beat = t * 10 + H(id, gun); int now = (int)MathF.Floor(beat);
            for (int k = 0; k < 9; k++) { float age = (beat - now + k) / 10; if (age * SlugSpeed > SlugReach) break; var d = (d0 + HV(id + gun * 3, now - k) * 0.26f * new Vector3(1, 0.5f, 1)).Normalized(); _s.Speck(from + d * (age * SlugSpeed + 20), d); }
            if (gun < g.Ciws.Length) fx.Glow(from + d0 * 14, 14, new(1.5f, 1.5f, 1.35f), 1, 10);
        }
    }

    /// <summary>A shell lands on a hull (checks H1 and L16): a flash, a burst that grows to a quarter of the ship's length, fire, then smoke; sparks fan back. It lights the gas.</summary>
    void Hit(Vector3 p, Vector3 back, float length, float age, int seed)
    {
        var fx = _s.Fx; float size = Math.Min(140, length * 0.25f) * Math.Min(1, 0.35f + age * 1.6f), heat = age < 0.12f ? 1.7f : Math.Max(0, 1.05f - age * 0.62f), gone = Math.Clamp((2.5f - age) / 0.8f, 0, 1);
        for (int i = 0; i < 4; i++) fx.Puff(p + HV(seed, i) * size * 0.7f + back * size * 0.3f + Vector3.Up * age * 14, size * (0.5f + 0.4f * H(seed, i + 40)), new(0.055f, 0.048f, 0.042f), gone, H(seed, i + 20), heat * (1 - 0.18f * i), i, 27);
        if (age > 0.5f) for (int i = 0; i < 3; i++) fx.Puff(p + new Vector3(0, 20 + age * 30 + i * 22, 0) + HV(seed, i + 60) * size, size * (0.6f + 0.25f * age), new(0.030f, 0.032f, 0.033f), 0.45f * gone, H(seed, i + 70), 0.05f, i, 36);
        float light = age < 0.05f ? 1 : Math.Max(0, 1 - age / 1.25f); light *= light;
        if (light > 0) { fx.Glow(p + back * 20, 170, new Vector3(1.05f, 0.72f, 0.34f) * light, 0.45f, 60); if (_s.Parts.FireLight) _s.Field.Light(p, new Vector3(1.0f, 0.70f, 0.33f) * 14 * light, 330); if (age < 0.4f) _s.Lamp(p + back * 60 + Vector3.Up * 40, new(1.0f, 0.70f, 0.33f), 5 * light, 700); }
        if (age < 0.9f) for (int i = 0; i < 16; i++) { var d = (back * 0.9f + HV(seed, i + 80) * 1.7f).Normalized(); float at = (40 + 420 * H(seed, i + 120)) * (0.15f + age); fx.Streak(p + d * at, p + d * (at + 16 + 45 * H(seed, i + 140)), 0.8f, 2.2f, new(5.5f, 3.9f, 1.9f), 1 - age / 0.9f); }
    }

    // ---------------------------------------------------------------- squadrons

    void Squads(float t)
    {
        foreach (var (_, (mm, list, buf)) in _craft)
        {
            int k = 0;
            foreach (var q in list)
            {
                float a = t * q.Speed / q.R + q.Phase; var c = q.Target.Node.Position; q.Dir = new Vector3(-Mathf.Sin(a), 0.12f * Mathf.Cos(a * 0.7f), Mathf.Cos(a)).Normalized(); q.Mid = c + new Vector3(Mathf.Cos(a) * q.R, 60 + 110 * Mathf.Sin(a * 0.7f), Mathf.Sin(a) * q.R);
                var b = Basis.LookingAt(q.Dir, Vector3.Up) * new Basis(Vector3.Back, -0.6f); var scaled = b.Scaled(Vector3.One * CraftShow); float len = 10;
                for (int i = 0; i < Craft; i++)
                {
                    float w = i % 4 - 1.5f; int row = i / 4; var p = q.Mid + b * new Vector3(w * 95, row * 18 - 18, row * 120 + Math.Abs(w) * 40) + HV(i, (int)(q.Phase * 7)) * 24;
                    buf[k++] = scaled.X.X; buf[k++] = scaled.Y.X; buf[k++] = scaled.Z.X; buf[k++] = p.X; buf[k++] = scaled.X.Y; buf[k++] = scaled.Y.Y; buf[k++] = scaled.Z.Y; buf[k++] = p.Y; buf[k++] = scaled.X.Z; buf[k++] = scaled.Y.Z; buf[k++] = scaled.Z.Z; buf[k++] = p.Z;
                    var tail = p + b.Z * len * CraftShow * 0.4f; _s.Fx.Flame(tail, tail + b.Z * 90, 7, SpaceLook.Engine * 1.5f, H(i, (int)q.Phase)); _s.Fx.Glow(tail, 15, SpaceLook.Engine, 1, 0);
                    // short strings of dots from its guns, now and then (check S1)
                    float burst = Mathf.PosMod(t * 0.8f + H(i, 5) + q.Phase, 1); if (burst < 0.35f) { var nose = p - b.Z * 40; for (int s = 0; s < 6; s++) { float at = (burst * 1.25f - s * 0.03f) * 1500; if (at > 0) _s.Fx.Streak(nose - b.Z * at, nose - b.Z * (at + 18), 1, 2.2f, new(3.2f, 3.2f, 2.8f)); } }
                }
            }
            mm.Buffer = buf;
        }
    }

    // ---------------------------------------------------------------- two ships die

    void Deaths(float t)
    {
        foreach (var w in _wrecks) { w.S.Node.Visible = true; w.Bow.Visible = w.Stern.Visible = false; }
        if (_wrecks.Count == 0) return;
        float since = t - 30; int round = (int)MathF.Floor(since / Round), pair = TakeTurns ? round % 3 : 0;
        for (int i = 0; i < 2; i++) Die(_wrecks[pair * 2 + i], since - round * Round - (i == 0 ? 0.55f : 1.75f), (TakeTurns ? round * 2 : 0) + i + 900);
        // in the heat minute the dead come back out of the Deep, in a pale ring of light (check L21)
        if (TakeTurns && round > 0) for (int i = 0; i < 2; i++) { float age = since - round * Round; if (age > 0.6f) continue; var s = _wrecks[(round - 1) % 3 * 2 + i].S; float k = 1 - age / 0.6f; _s.Fx.Glow(s.Node.Position, s.Kind.Length * 0.8f, new Vector3(1.6f, 1.9f, 2.0f) * k, 1.5f, 60); _s.Field.Light(s.Node.Position, new Vector3(0.7f, 0.9f, 1) * 16 * k, s.Kind.Length); }
    }

    /// <summary>A ship dies (check L18): small fires run along the hull, then one burst breaks it in two, lights the gas and tears it open; pieces fly off on black smoke, the halves glide on, dark.</summary>
    void Die(Wreck w, float age, int seed)
    {
        var s = w.S; var fx = _s.Fx; float len = s.Kind.Length, wide = w.Burst; Vector3 mid = s.World(new Vector3(0, 0, len * 0.06f)), f = s.Forward;
        if (age < 0)
        {
            for (int i = 0; i < 9; i++) { float on = Mathf.PosMod(age * 2.2f + H(seed, i), 1); var p = s.World(new Vector3((H(seed, i + 10) - 0.5f) * s.Kind.Size.X * 0.7f, s.Kind.Size.Y * 0.3f, (i / 8f - 0.5f) * len * 0.85f)); fx.Puff(p, 26 + 34 * on, new(0.05f, 0.045f, 0.04f), 1 - on, H(seed, i + 30), 1.3f - on, i, 20); if (i % 3 == 0) _s.Field.Light(p, new Vector3(1, 0.72f, 0.36f) * 3 * (1 - on), 170); }
            return;
        }
        s.Node.Visible = false; w.Bow.Visible = w.Stern.Visible = true;
        for (int h = 0; h < 2; h++)
        {
            var n = h == 0 ? w.Bow : w.Stern; float dir = h == 0 ? 1 : -1, slow = 90 * (1 - MathF.Exp(-age * 0.8f)); var basis = s.Node.Basis * Basis.FromEuler(new Vector3(-0.10f * dir * age, 0.05f * dir * age, 0.13f * dir * age));
            n.Transform = new Transform3D(basis, s.Node.Position + f * dir * slow - Vector3.Up * age * age * 3); w.Mats[h * 2].SetShaderParameter("glow_edge", Math.Max(0, 1.4f - age * 0.45f));
        }
        float grow = Math.Min(1, 0.25f + age * 2.6f), fade = Math.Clamp((4.2f - age) / 1.6f, 0, 1), heat = age < 0.3f ? 1.9f : Math.Max(0.02f, 1.35f - age * 0.8f);
        for (int i = 0; i < 26; i++)
        {
            var o = HV(seed, i); o.Y *= 0.6f; float far = 0.95f * grow * (0.4f + 0.6f * MathF.Sqrt(Math.Min(1, age))); var p = mid + o * wide * far + Vector3.Up * age * 16; fx.Puff(p, wide * (0.13f + 0.12f * H(seed, i + 40)) * (0.6f + 0.5f * grow + 0.10f * age), new(0.050f, 0.044f, 0.040f), 0.95f * fade, H(seed, i + 60), heat * (1.15f - 1.1f * o.Length()), i * 0.7f, 60);
        }
        float light = age < 0.06f ? 1 : Math.Max(0, 1 - age / 1.25f); light = MathF.Pow(light, 1.35f);
        if (light > 0) { fx.Glow(mid, wide * 1.15f, new Vector3(1.6f, 1.2f, 0.66f) * light, 0.6f, 120); _s.Lamp(mid + Vector3.Up * 160, new(1.0f, 0.76f, 0.42f), 26 * light, wide * 3); if (_s.Parts.FireLight) _s.Field.Light(mid, new Vector3(1.0f, 0.72f, 0.36f) * 34 * light, wide * 1.05f); }
        _s.Field.Hole(mid, wide * 0.62f * Math.Min(1, 0.3f + age * 2.2f), Math.Clamp(1.15f - age * 0.1f, 0, 1), Math.Clamp(1.1f - age * 0.16f, 0, 1));
        if (age < 1.5f) for (int i = 0; i < 90; i++) { var d = HV(seed, i + 200); d.Y *= 0.7f; d = d.Normalized(); float v = 250 + 900 * H(seed, i + 400), at = v * (1 - MathF.Exp(-age * 1.6f)) / 1.6f; fx.Streak(mid + d * at, mid + d * (at + 26 + v * 0.05f), 1, 3, new(5.5f, 4.1f, 2.1f), Math.Clamp(1.3f - age, 0, 1)); }
        for (int i = 0; i < 12; i++) // burning pieces on trails of black smoke
        {
            var d = HV(seed, i + 500); d.Y = Math.Abs(d.Y) * 0.6f; d = d.Normalized(); float v = 140 + 240 * H(seed, i + 520); var from = mid + d * wide * 0.12f;
            for (int k = 0; k < 7; k++) { float a = age - k * 0.12f; if (a <= 0) break; var p = from + d * v * (1 - MathF.Exp(-a * 0.7f)) / 0.7f - Vector3.Up * a * a * 5; fx.Puff(p, 11 + 8 * k + 6 * age, new(0.022f, 0.022f, 0.022f), 0.65f * fade * (1 - k / 8f), H(seed, i * 8 + k), k == 0 ? Math.Max(0, 1.5f - age * 0.4f) : 0, k, 18); }
        }
    }
}
