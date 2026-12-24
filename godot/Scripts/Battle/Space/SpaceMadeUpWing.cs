using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>A wing that nobody commands, to look at fighters in a real battle before the battle's rules have any (62-work-order-one-fighter, part A, points 5 and 7 to 9). It leaves its carrier through the bow, one after the other, swings out to where there is room, and makes runs at an enemy;
/// what is made for torpedoes drops them from its second run on, and the enemy's close-in guns shoot at whoever is nearest. It takes no part in the battle: nothing it does hurts a ship. Films and checks only.</summary>
public sealed partial class SpaceMadeUpWing
{
    const float Dt = 1 / 30f, Apart = 212, GunsReach = 800, CiwsReach = 2500, Lives = 8, Reload = 1.1f; const int Dots = 6;
    enum Doing { Leaves, Gathers, Attacks, Turns }
    /// <summary>Top speed, seconds for a quarter turn, torpedoes, from how far it drops them. rule of the picture only, after the table in 25-ship-specs (squadrons)</summary>
    static (float Top, float Quarter, int Torpedoes, float From) Of(string cls) => cls switch { "Sickle" => (616, 1.0f, 0, 0), "Thresher" => (504, 2.0f, 8, 500), "Winnower" => (616, 1.3f, 10, 700), "Gleaner" => (616, 1.6f, 0, 0), "Fang" => (672, 1.0f, 0, 0), "Swift" => (616, 1.6f, 4, 500), "Ox" => (504, 2.0f, 8, 500), _ => (560, 2.7f, 12, 500) };

    sealed class Flier
    {
        public SpaceSquadron Q; public int Place; public Doing Now; public int Foe; public Vector3 At; public float Nose, Rate, Speed, High, Next, Began; public int Runs, Dropped; public readonly List<Vector3> Was = []; public readonly List<(float At, float Health, float Shield)> Left = []; public readonly List<SpaceSquadron.Burst> Bursts = [];
        /// <summary>Its place at a moment, a smooth curve through the places it was at every thirtieth of a second.</summary>
        public Vector3 Way(float t) { float x = Math.Clamp((t - Q.Since) / Dt, 0, Was.Count - 1.001f); int k = (int)x; Vector3 P(int i) => Was[Math.Clamp(i, 0, Was.Count - 1)]; return P(k).CubicInterpolate(P(k + 1), P(k - 1), P(k + 2), x - k); }
        public (float At, float Health, float Shield) Has(float t) { int i = Left.Count - 1; while (i > 0 && Left[i].At > t) i--; return Left[i]; }
    }
    /// <summary>A gun that fires at a fighter for a while.</summary>
    sealed record Stream(int Ship, int Gun, Flier At, float From) { public float To = float.PositiveInfinity; }

    readonly SpaceScene _s; readonly int _carrier; readonly float _from; readonly List<Flier> _all = []; readonly List<Stream> _streams = []; readonly (Vector3 At, float R)[] _rocks; readonly Dictionary<int, Vector3> _outs = new(); /* where those who go for this enemy gather */ int _steps; float _now => _from + _steps * Dt;
    public IReadOnlyList<SpaceSquadron> Squadrons { get; }

    /// <summary>other: whoever carries no torpedoes goes for that enemy instead (-1: all go for the same one).</summary>
    public SpaceMadeUpWing(SpaceScene s, int carrier, int foe, int other, float from, params string[] classes)
    {
        _s = s; _carrier = carrier; _from = from; _rocks = s.Rocks().ToArray(); bool you = s.Ships[carrier].You;
        for (int i = 0; i < classes.Length; i++)
        {
            var f = new Flier { Place = i, Foe = other >= 0 && Of(classes[i]).Torpedoes == 0 ? other : foe, High = 90 + 16 * (i % 3) }; f.Q = new SpaceSquadron(classes[i], you, 700 + i) { Since = from + i * 0.5f, Way = f.Way, Health = t => f.Has(t).Health, Shield = t => f.Has(t).Shield, Fired = t => f.Bursts.Where(b => t >= b.At && t < b.At + 1.4f) }; f.Left.Add((from, 1, 1)); _all.Add(f); s.Wing.All.Add(f.Q);
        }
        Squadrons = _all.Select(f => f.Q).ToArray(); s.Wing.Extra = t => { Fly(t); Draw(t); };
    }

    /// <summary>Where the mouth of the hangar is and which way it looks.</summary>
    public (Vector3 At, Vector3 Way) Bow(float t) { var p = _s.Ships[_carrier].Flight.Pose(t); return (p * new Vector3(0, 0, -_s.Ships[_carrier].Kind.Length * 0.5f), -p.Basis.Z.Normalized()); }

    /// <summary>The wing flies on to that moment.</summary>
    void Fly(float t) { for (; _now <= t + 2 * Dt; _steps++) { foreach (var f in _all) if (_prey.Count > 0) Hunt(f, _now); else Step(f, _now); if (_prey.Count == 0) Shoot(_now); } } // two steps ahead: a curve through its places needs the next ones

    static Vector3 Toward(float nose) => new(MathF.Sin(nose), 0, -MathF.Cos(nose)); static float Nose(Vector3 d) => MathF.Atan2(d.X, -d.Z);

    void Step(Flier f, float t)
    {
        if (t < f.Q.Since - 1e-4f || t >= f.Q.Dead) return; var (top, quarter, load, from) = Of(f.Q.Kind.Name); var foe = _s.Ships[f.Foe].Flight; var there = foe.Place(t); bool drops = f.Dropped < load && foe.Shield(t) <= 0;
        if (f.Was.Count == 0) { var (bow, way) = Bow(t); f.At = bow - way * 60 - Vector3.Up * 6; f.Nose = Nose(way); f.Speed = 260; f.Now = Doing.Leaves; f.Began = t; f.Was.Add(f.At); return; }
        float off = f.Place % 2 == 0 ? 1 : -1; int row = (f.Place + 1) / 2; var goal = there; float age = t - f.Began;
        switch (f.Now)
        {
            case Doing.Leaves: goal = f.At + Toward(f.Nose) * 1000; if (age > 0.9f) Turn(Doing.Gathers); break;
            case Doing.Gathers: // each to its own place in the line, half a second behind the one before: from there they turn in, and strike one right after the other
                var out0 = _outs.TryGetValue(f.Foe, out var o0) ? o0 : _outs[f.Foe] = Room(f.At, there); var along = (out0 - there).Normalized(); goal = out0 + new Vector3(-along.Z, 0, along.X) * (off * row * Apart * 0.6f); if (f.At.DistanceTo(goal) < 430 || age > 8) Turn(Doing.Attacks); break;
            case Doing.Attacks:
                float far = f.At.DistanceTo(there with { Y = f.At.Y }), aims = Math.Abs(Mathf.AngleDifference(f.Nose, Nose(there - f.At))); goal = there; if (aims < 0.16f && far < GunsReach && t >= f.Next) { f.Next = t + Reload; f.Bursts.Add(new(t, Dots, Math.Max(60, far - 90), true)); }
                if (drops && aims < 0.2f && far < from) { f.Next = t + 9; GD.Print($"the {f.Q.Kind.Name} number {f.Place} drops its torpedoes {t - _from:0.0} seconds after the wing left"); for (int k = 0; f.Dropped < load; k++, f.Dropped += 2) foreach (int wing in new[] { -1, 1 }) Drops(f, t + k * 0.16f, wing, far - k * 0.16f * top); }
                if (far < (f.Next > t + 8 ? 230 : 380) || age > 9) { f.Runs++; Turn(Doing.Turns); } break;
            case Doing.Turns: goal = there + Toward(Nose(f.At - there) + off * 0.35f) * 2600; if (f.At.DistanceTo(there) > 1750) Turn(Doing.Attacks); break;
        }
        if (f.Now == Doing.Attacks && !drops && f.Next < t + 8) { var past = (there - f.At).Normalized(); goal += new Vector3(-past.Z, 0, past.X) * (off * Math.Clamp((900 - f.At.DistanceTo(there)) * 0.5f, 0, 230)); } // with its guns it passes beside the hull; with torpedoes it goes straight in and over it
        Steer(f, t, goal, top, quarter);
        void Turn(Doing next) { f.Now = next; f.Began = t; }
    }

    /// <summary>One thirtieth of a second on, turning towards that place and around what stands in the way.</summary>
    void Steer(Flier f, float t, Vector3 goal, float top, float quarter)
    {
        float most = Mathf.Pi / 2 / quarter, wants = Nose(goal - f.At), best = 0, least = 1e9f; for (int k = -4; k <= 4; k++) // of nine ways to turn the one that comes nearest to where it wants to go and hits nothing within two seconds
        {
            float rate = most * k / 4, n = f.Nose, cost = 0; var p = f.At; for (int j = 1; j <= 14; j++) { float left = Mathf.AngleDifference(n, wants), turn = Math.Clamp(left, -Math.Abs(rate) * 0.14f, Math.Abs(rate) * 0.14f); n += j < 6 ? rate * 0.14f : turn; p += Toward(n) * (f.Speed * 0.14f); foreach (var (at, r) in _rocks) { float d = new Vector2(p.X - at.X, p.Z - at.Z).Length(); if (d < r + 90) cost += 6 + (r + 90 - d) / 100; } if (j == 3) cost += Math.Abs(Mathf.AngleDifference(n, wants)); if (j < 6) cost += Crowds(f, p, j * 0.14f); }
            if (cost < least - 1e-4f) { least = cost; best = rate; }
        }
        float need = Mathf.AngleDifference(f.Nose, wants) / 0.12f; if (Math.Abs(need) < Math.Abs(best) && Math.Sign(need) == Math.Sign(best)) best = need; f.Rate += Math.Clamp(best - f.Rate, -most * Dt / 0.22f, most * Dt / 0.22f); f.Nose += f.Rate * Dt;
        f.Speed = Mathf.MoveToward(f.Speed, top, 420 * Dt); f.At += Toward(f.Nose) * (f.Speed * Dt); if (t > f.Q.Since + 0.45f) f.At.Y = Mathf.Lerp(f.At.Y, f.High, Dt * 0.9f); f.Was.Add(f.At);
    }

    /// <summary>A place 1.8 km out from the enemy, from where the way in is free, and that is not behind it: there the wing gathers and turns in.</summary>
    Vector3 Room(Vector3 from, Vector3 foe)
    {
        var best = from; float least = 1e9f; for (int i = 0; i < 48; i++)
        {
            var p = foe + Toward(i * Mathf.Tau / 48) * 1800; float cost = p.DistanceTo(from) / 1000; for (float x = 0; x <= 1; x += 0.1f) foreach (var (at, r) in _rocks) { cost += Math.Max(0, 1 - (new Vector2(p.X, p.Z).Lerp(new Vector2(foe.X, foe.Z), x).DistanceTo(new Vector2(at.X, at.Z)) - r) / 350); cost += Math.Max(0, 1 - (new Vector2(p.X, p.Z).Lerp(new Vector2(from.X, from.Z), x).DistanceTo(new Vector2(at.X, at.Z)) - r) / 350); }
            for (float x = 0; x <= 1; x += 0.1f) cost += 4 * Math.Max(0, 1 - from.Lerp(p, x).DistanceTo(foe) / 1000); float turn = Math.Abs(Mathf.AngleDifference(Nose(p - from), Nose(foe - p))); if (turn < 1.2f) cost += (1.2f - turn) * 3; if (cost < least) { least = cost; best = p; }
        }
        return best;
    }

    void Drops(Flier f, float at, int side, float far)
    {
        var foe = _s.Ships[f.Foe]; float lands = at + SpaceWing.Dark + Math.Clamp(far / 620, 0.45f, 1.3f); var local = new Vector3((SpaceScene.H(f.Place * 7 + side, 5) - 0.5f) * foe.Kind.Size.X * 0.5f, foe.Kind.Size.Y * 0.35f, (SpaceScene.H(f.Place * 7 + side, (int)(at * 50)) - 0.5f) * foe.Kind.Length * 0.6f);
        f.Q.Torpedoes.Add(new(at, side, lands, age => foe.Flight.Pose(lands + age) * local, SpaceScene.BurstWide(foe.Kind.Length) * 0.62f));
    }

    /// <summary>Every enemy in sight that has close-in guns shoots at the nearest fighter in reach and stays with it: what meets it takes its shield first, then its health, and after eight seconds of that it is gone.</summary>
    void Shoot(float t)
    {
        foreach (var ship in _s.Ships.Where(o => o.You != _s.Ships[_carrier].You && o.InSight && o.Flight.Dead > t))
        {
            var guns = Enumerable.Range(0, ship.Kind.Turrets.Length).Where(i => ship.Kind.Turrets[i].Kind == "ciws").ToArray(); if (guns.Length == 0) continue; var at = ship.Flight.Place(t); var near = _all.Where(f => f.Was.Count > 0 && t < f.Q.Dead && t > f.Q.Since + 1).OrderBy(f => f.At.DistanceTo(at) + (_streams.Any(q => q.At == f && q.Ship == ship.Index && q.To > t) ? 0 : 9000)).FirstOrDefault(f => f.At.DistanceTo(at) < CiwsReach);
            foreach (var q in _streams.Where(q => q.Ship == ship.Index && q.To > t && q.At != near)) q.To = t; if (near == null) continue; if (!_streams.Any(q => q.Ship == ship.Index && q.To > t)) foreach (int g in guns) _streams.Add(new(ship.Index, g, near, t + 0.3f));
            float flies = near.At.DistanceTo(at) / SpaceWar.SlugSpeed; if (t < _streams.Last(q => q.Ship == ship.Index).From + flies || Ahead(near, t - flies, flies).DistanceTo(near.At) > 70) continue; /* it turned away from what was fired at it */ var (_, health, shield) = near.Left[^1]; float less = Dt / Lives * 1.5f; if (shield > 0) shield = Math.Max(0, shield - less * 2); else health -= less; if (health < 0.5f && near.Left[^1].Health >= 0.5f) GD.Print($"the {near.Q.Kind.Name} number {near.Place} begins to smoke {t - _from:0.0} seconds after the wing left"); near.Left.Add((t, Math.Max(0, health), shield)); if (health <= 0) { near.Q.Dead = t; GD.Print($"the {near.Q.Kind.Name} number {near.Place} is shot down {t - _from:0.0} seconds after the wing left"); }
        }
    }

    /// <summary>Where the gun expects a fighter so many seconds after that moment: it goes on turning as it turns now.</summary>
    static Vector3 Ahead(Flier f, float t, float after)
    {
        t = Math.Max(t, f.Q.Since + 0.25f); var v = (f.Way(t) - f.Way(t - 0.1f)) / 0.1f; var u = (f.Way(t - 0.1f) - f.Way(t - 0.2f)) / 0.1f; float turns = u.SignedAngleTo(v, Vector3.Up) / 0.1f; if (Math.Abs(turns) < 0.02f) return f.Way(t) + v * after;
        float a = turns * after, along = MathF.Sin(a) / turns, aside = (1 - MathF.Cos(a)) / turns; return f.Way(t) + v * along + Vector3.Up.Cross(v) * aside;
    }

    /// <summary>The streams, as those of the battle are drawn (check K1): every slug leaves the way the gun points at that moment and flies straight.</summary>
    void Draw(float t)
    {
        const float Rate = 30; foreach (var q in _streams)
        {
            if (t > q.To + 2.6f || t < q.From) continue; var ship = _s.Ships[q.Ship]; var gun = ship.Kind.Turrets[q.Gun];
            for (int j = (int)MathF.Ceiling(Math.Max(q.From, t - 2.5f) * Rate); j / Rate <= Math.Min(t, q.To); j++)
            {
                float left = (j + 0.85f * SpaceScene.H(q.Ship * 977 + q.Gun * 31, j)) / Rate, age = t - left; if (age < 0 || left >= Math.Min(q.To, q.At.Q.Dead)) continue; var from = ship.Flight.Pose(left) * gun.At; var at = q.At.Way(left); float far = from.DistanceTo(at); for (int i = 0; i < 2; i++) far = from.DistanceTo(Ahead(q.At, left, far / SpaceWar.SlugSpeed));
                float walks = Math.Max(0, 1 - (left - q.From) / 0.45f); var aim = Ahead(q.At, left, far / SpaceWar.SlugSpeed) + new Vector3(MathF.Sin(left * 1.9f + q.Gun), 0.3f * MathF.Sin(left * 2.7f + q.Gun), MathF.Cos(left * 2.3f + q.Gun * 2)) * (8 + far * 0.003f) + q.At.Q.Nose(left) * (70 * walks * walks); var d = (aim - from).Normalized(); d = (d + SpaceScene.HV(q.Gun * 7 + q.Ship, j) * 0.008f).Normalized(); float gone = age * SpaceWar.SlugSpeed, ends = far + 260; if (gone > far - 40 && j % 3 == 0 && left + far / SpaceWar.SlugSpeed is var lands && lands <= t + 0.03f && lands < q.At.Q.Dead && (from + d * far).DistanceTo(q.At.Way(lands)) < 45) { _s.Sparks(q.At.Way(Math.Min(t, q.At.Q.Dead)) + (SpaceScene.HV(j, q.Gun) * 0.5f) * q.At.Q.Drawn, d, t - lands, j * 7 + q.Gun, q.At.Has(lands).Shield > 0 ? new Vector3(1.6f, 2.4f, 3.0f) : new Vector3(3.6f, 2.9f, 1.7f), 4, 0); continue; }
                if (gone > ends) continue;
                _s.Slug(from + d * gone, d, Math.Min(SpaceWar.SlugLong, gone), Math.Clamp((ends - gone) / 110, 0, 1)); if (age < 0.034f) _s.Fx.Glow(from, 18, new Vector3(1.7f, 1.7f, 1.5f), 1.2f, 8);
            }
        }
    }
}
