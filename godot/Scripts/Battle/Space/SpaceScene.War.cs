using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The fight of a battle log, drawn: shells, pulse guns, CIWS, hits, shields, hurt ships, deaths and wrecks (checks G1 to G8, K1, K2, P1, H1 to H3, L14, L16 to L20). SpaceWar says what happens where and when.
/// Every flash belongs to an event of the log and every event shows: <see cref="Drawn"/> lists what a picture holds, for the count.
/// </summary>
public partial class SpaceScene
{
    public SpaceLog Log => _log;
    SpaceWar _war; readonly List<Wreckage> _wreckage = new();
    /// <summary>What this picture shows of the events: what (flash, impact, pass), the number of its shot, and where. Only filled when asked for.</summary>
    public List<(string What, int Shot, int Shell, Vector3 At)> Drawn;
    /// <summary>For the check: the shots and hits in sight up to that moment, and those of them that were in no picture.</summary>
    public (int Fires, List<string> NoFlash, int Lands, List<string> NoHit) Missing(HashSet<(string What, int Shot)> drawn, float until)
    {
        int fires = 0, lands = 0; var noFlash = new List<string>(); var noHit = new List<string>(); foreach (var turn in _war.Turns)
        {
            var s = turn.Shot; if (s.From >= 0 && s.First && s.Fired < until && _war.Known(s.From, s.Fired)) { fires++; if (!drawn.Contains(("flash", s.N))) noFlash.Add($"{s.Gun} {s.N} at {s.Fired:0.0}"); }
            if (turn.Rounds.Any(r => r.Strikes && !r.Deep && r.Lands < until && (s.End == SpaceLog.End.Rock || InSight(Ships[s.At], r.Lands) > 0))) { lands++; if (!drawn.Contains(("impact", s.N))) noHit.Add($"{s.Gun} {s.N} at {s.Lands:0.0}, {s.End}"); }
        }
        return (fires, noFlash, lands, noHit);
    }
    /// <summary>For the check of the close-in guns (order 60).</summary>
    public (float Circle, float Jump, float Twice, int Many) Streams() => _war.Streams(); public string WorstAim => _war.Worst;
    /// <summary>For the check of the shells that belong to nobody (order 162).</summary>
    public IEnumerable<(int Shot, Vector3 From, Vector3 Speed, Vector3 Head)> Heads(float t) => _war.Heads(t); public List<(float Beyond, float Beside, float Aside, bool Gap, string Says, int Shot)> Straights => _war.Straights;
    /// <summary>For the count: the same picture without the guns, so that it can be seen what an event really puts into it.</summary>
    public bool Mute;
    /// <summary>For measuring: only this shot is drawn (0: all).</summary>
    public int OnlyShot;

    /// <summary>The two halves of a ship that has blown up.</summary>
    static readonly Vector3 NoSide = new(0.70f, 0.74f, 0.78f);
    sealed class Wreckage { public SpaceShip S; public bool Dead; public float Cut = float.NaN; public System.Threading.Tasks.Task<SpaceStump.Made[]> Torn; public MeshInstance3D[] Stump = new MeshInstance3D[2]; public Node3D[] Half = new Node3D[2]; public ShaderMaterial[] Hull = new ShaderMaterial[2], Lit = new ShaderMaterial[2]; }

    static readonly Vector3 PaleShield = new(0.62f, 0.90f, 1.12f), PulseLight = new(0.5f, 0.75f, 1f), Hot = new(7.5f, 7.4f, 7.0f);

    /// <summary>Two halves for every ship of the log, out of sight until it dies.</summary>
    void MakeWreckage(SpaceShip s)
    {
        var w = new Wreckage { S = s };
        for (int h = 0; h < 2; h++)
        {
            w.Hull[h] = (ShaderMaterial)s.Hull.Duplicate(); w.Lit[h] = (ShaderMaterial)s.Lit.Duplicate(); w.Half[h] = SpaceShips.Spawn(s.Kind, w.Hull[h], w.Lit[h]); w.Half[h].Visible = false; _firstShips.AddChild(w.Half[h]);
            foreach (var m in new[] { w.Hull[h], w.Lit[h] }) m.Put("half_side", h == 0 ? -1f : 1f); w.Lit[h].Put("power", 0f); w.Hull[h].Put("engines_on", 0f); w.Lit[h].Put("engines_on", 0f);
        }
        if (_wreckage.Count == 0) w.Half[0].AddChild(new MeshInstance3D { Mesh = SpaceStump.Seed(), MaterialOverride = w.Hull[0] }); // so that Warm draws one of these too, and the first death of a battle waits for nothing
        _wreckage.Add(w);
    }

    IEnumerable<ShaderMaterial> Hulls => _all.Select(q => q.Hull).Concat(_wreckage.SelectMany(w => w.Hull));

    /// <summary>A battle that is being fought: the log has one tick more.</summary>
    /// <summary>A squadron as it is drawn now (unit: its number behind the ships); null while it is aboard.</summary>
    public SpaceSquadron Squadron(int unit) => _sorties?.Of(unit); public SpaceSorties Sorties => _sorties; public SpaceWar War1 => _war;
    public void Grow() { for (int i = _log.Ships.Length; i < _log.Units.Length; i++) _flights[i].Grow(_log.Rows[i][^1], _log.Ahead(i)); _war.Grow(_log); _sorties?.Grow(); }

    void War(float t)
    {
        _war.Seen = t; foreach (var s in Ships) State(s, t);
        foreach (var w in _wreckage) Wreck(w, t); _struck.Marks(_war.Scars, t);
        Poses(t); if (!Mute) foreach (var turn in _war.Now(t).Where(q => OnlyShot == 0 || q.Shot.N == OnlyShot))
            switch (turn.Shot.Gun) { case SpaceLog.Gun.Heavy: Heavy(turn, t); break; case SpaceLog.Gun.Ciws: Ciws(turn, t); break; default: Pulse(turn, t); break; }
        _struck.Done();
    }

    /// <summary>How much of what is drawn next is there: the fire and smoke of a ship go out of sight with it.</summary>
    void Fade(float sight) => Fx.Fade = Bursts.Fade = sight;

    void Say(string what, SpaceWar.Turn turn, Vector3 at, int shell = 0) => Drawn?.Add((what, turn.Shot.N, shell, at));

    // ---------------------------------------------------------------- guns

    const float Behind = 70; // metres
    const float Hangs = 3, Tail = 0.5f; // seconds of its flight: a thin line, nearly grey, hangs behind a shell and goes out from the gun's end; right behind it burns a tail in its side's colour. One line in full colour from ship to ship read as a laser
    /// <summary>A heavy gun (checks G2 to G8): fire and smoke at the muzzle, one white-hot streak for every shell, a tail in its side's colour and a thin line that hangs, and what the shell does at its end.</summary>
    void Heavy(SpaceWar.Turn turn, float t)
    {
        var s = turn.Shot; float age = t - s.Fired; bool unseen = s.From < 0 || !_war.Known(s.From, s.Fired); var tint = (!unseen && Ships[s.From].You ? SpaceLook.You : SpaceLook.Foe) * 0.55f + Vector3.One * 0.05f;
        if (age < MuzzleSmokes && !unseen && s.First) // whoever fires is seen from then on; a shell without a shooter comes from somewhere out of sight, and nothing may flash there
        {
            var at = s.Way != null ? Ships[s.From].Flight.Pose(s.Fired) * turn.Muzzle : turn.Rounds.Aggregate(Vector3.Zero, (a, r) => a + r.From) / turn.Rounds.Length; if (age < MuzzleBurns) Say("flash", turn, at); Muzzle(at, turn.Way, age, turn.Size, Ships[s.From].Flight.Speed(s.Fired));
        }
        float clock = t; for (int shell = 0; shell < turn.Rounds.Length; shell++)
        {
            float big = turn.Size; var r = turn.Rounds[shell]; t = clock; if (s.End == SpaceLog.End.Flying && !r.Fades && t > r.Lands && t < r.Lands + 0.4f) t = r.Lands; // the battle has not said yet what it does
            else if (s.End == SpaceLog.End.Flying && !r.Fades && t >= r.Lands + 0.4f) continue; // the battle ended while it was in the air: nobody knows what it did
            var d = r.To - r.From; float far = d.Length(), run = Math.Max(0.05f, r.Lands - r.Leaves), speed = far / run; d /= far; float gone = Math.Min(t, r.Ends) - r.Leaves, at = speed * gone; var p = r.From + d * at;
            float hang = t - r.Lands, dim = t <= r.Ends ? 1 : 0, waits = hang == 0 ? clock - t : 0, flown = speed * (clock - r.Leaves), left = hang < 0 ? 1 : MathF.Pow(Math.Max(0, 1 - hang / 3.4f), 1.4f), fade = r.Strikes || r.Blow != null || hang <= 0 ? 1 : Math.Clamp((r.Ends - t) / 0.7f, 0, 1);
            // the barrels of one turret do not fire in the same instant: the shells come one behind the other on their lines, and are level again where they strike
            var (which, many) = s.Way != null ? s.Barrel : (shell, turn.Rounds.Length); float back = Math.Min(Behind * (which * 0.62f % 1), 0.3f * Math.Min(at, Math.Max(0, far - at))); var q = p - d * back;
            if (left > 0 || dim > 0) Passes(s, r.From, d, far);
            // both are as straight as the shell flew: a line that sways looks like a shell that bends (order 162). The line goes out from the gun's end, the tail runs in after the shell when that has struck
            if (left > 0 && Math.Max(0, flown - speed * Hangs) is var old && old < at - back) Trail(r.From, d, old, at - back, 7 * big, 5 * big, new Vector3(0.20f, 0.20f, 0.20f) + tint * 0.45f, 0.8f * left, H(r.Seed, 3));
            if (Math.Max(0, flown - speed * Tail) is var tail && tail < at - back) Trail(r.From, d, tail, at - back, 5 * big, 15 * big, tint * 1.7f, fade, H(r.Seed, 4));
            if (dim > 0 && fade > 0) { Say("shell", turn, p, shell); float runs = Math.Min(SpaceWar.ShellLong * (0.6f + 0.4f * big), at - back) - speed * waits; /* it stands at the plate until the battle has said what it does, up to 0.15 s: it used to go out there, just before every strike. Now its light runs in */ float up = Raised(at - back), near = Nearer(q, up); Judge(s, r.From, q, up, at - back, t); if (runs > 0) Fx.Shell(Lift(q - d * runs, up), Lift(q, up), 1.2f * big * near, 3.8f * big * near, Hot * fade); Fx.Glow(Lift(q - d * 9 * big, up), 34 * big * near, new Vector3(0.55f, 0.55f, 0.50f) * (1.8f * fade / (0.8f + many)), 0.5f, 0); }
            if (hang < 0) continue; if (r.Strikes && s.End != SpaceLog.End.Rock && _log.IsCraft(s.At)) { Struck(turn, r, d, hang, 9); continue; } var foe = _log.IsCraft(s.At) ? null : Ships[s.At];
            if (r.Deep) { Dull(r.To, hang, r.Seed); continue; }
            if (!r.Strikes) { if (hang < 0.2f) Say("pass", turn, p, shell); if (r.Blow != null && t >= r.Ends) RockHit(r.Blow.Spot, -d, t - r.Ends, r.Seed, r.Blow); continue; }
            if (s.End == SpaceLog.End.Rock) { if (hang < 0.2f) Say("impact", turn, r.To, shell); RockHit(r.Blow.Spot, -d, hang, r.Seed, r.Blow); continue; }
            float sight = InSight(foe, t); if (sight <= 0) continue; Fade(sight); var now = Spot(foe, r.Local, r.Lands); if (hang < 0.2f) Say("impact", turn, now(hang), shell);
            if (s.Glances(shell)) Glance(now(hang), now(0), r.Off, big * MathF.Sqrt(foe.Flight.Scale), hang, r.Seed);
            else if (s.End is SpaceLog.End.Hull or SpaceLog.End.Armour || s.End == SpaceLog.End.Gone && s.Way != null /* a hulk that burns in one piece */) HullHit(now, -d, BurstWide(foe.Kind.Length) * foe.Flight.Scale * BurstOf(big), hang, r.Seed, sight / (s.Way != null ? MathF.Pow(s.With.All, 0.75f) /* they strike side by side, and their light adds up */ : MathF.Sqrt(Math.Max(1, s.Shells.Count(q => q.Hit) - s.Glanced))), foe.Kind.Name);
            else if (s.End == SpaceLog.End.Shield) ShieldHit(now(hang), -d, hang, r.Seed, sight, (s.Way != null ? s.With.Of == 0 : Array.FindIndex(s.Shells, q => q.Hit) == shell) ? BurstWide(foe.Kind.Length) * foe.Flight.Scale * BurstOf(big) : 0, foe, t);
            else Bounce(now(hang), d, (now(0) - foe.Flight.Place(r.Lands)).Normalized(), hang, r.Seed);
            Fade(1);
        }
    }

    /// <summary>A shell that hits a ship nobody sees, deep in the gas: a dull glow from inside the cloud, gone in a second. It lies beside the true spot, because the player only knows that the shell hit something in there.</summary>
    void Dull(Vector3 at, float age, int seed)
    {
        if (age > 1 || !Parts.FireLight) return; float a = H(seed, 90) * Mathf.Tau, off = 60 + 120 * H(seed, 91); Field.Light(at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * off, FireLight * (52 * Soft(0, 0.10f, age) * MathF.Pow(1 - age, 1.6f)), 335);
    }

    /// <summary>Where a spot of a hull is so many seconds after a moment; on a wreck it stays with its half.</summary>
    Func<float, Vector3> Spot(SpaceShip s, Vector3 local, float from) => age => { float t = from + age; var die = _war.Dies[s.Index]; return die != null && t > die.Bursts ? HalfAt(s, die, (die.Aside ? local.X : local.Z) < die.Cut ? 0 : 1, t) * local : s.Flight.Pose(t) * local; };

    /// <summary>A pulse gun (check P1): a hard blue-white needle out of its barrels, the bigger the gun; the lamps of the target go out section by section (State) and its shield crackles.</summary>
    void Pulse(SpaceWar.Turn turn, float t)
    {
        var s = turn.Shot; float big = turn.Size, age = t - s.Fired; var ship = s.From < 0 || !_war.Known(s.From, s.Fired) ? null : Ships[s.From]; var p = ship?.World(turn.Muzzle) ?? s.Out; float clear = 0; // the dashes begin no nearer to the barrels than this
        if (ship != null && age < 0.1f)
        {
            float k = 1 - 0.5f * age / 0.1f, dice = s.First ? H(turn.Rounds[0].Seed, 6) : 1; // the other barrels of the turn have no needle of their own; their dashes keep clear of it too
            var line = turn.Rounds.Aggregate(Vector3.Zero, (a, r) => a + (Ahead(r, turn.Way) - r.From).Normalized()).Normalized(); /* the way its dashes fly, not the way to the middle of the target: the needle stood a step beside them */ if (turn.Muzzle.Y >= 0) clear = Needle(p, line, big, age, dice, s.First);
            else // a gun under the belly: from above the hull hides its barrels, so the one needle begins where the shot comes out from behind the hull, on its own line; its light lies on the hull's edge, on the side the gun fires to
            {
                var from = Emerges(ship, turn.Muzzle, p, line); clear = p.DistanceTo(from) + Needle(from, line, big, age, dice, s.First); p += turn.Way * (ship.Kind.Clear(turn.Muzzle, ship.Node.Basis.Inverse() * turn.Way) + 26); p.Y = ship.Node.Position.Y + ship.Kind.Size.Y * 0.36f;
            }
            if (s.First) Say("flash", turn, p); if (Parts.FireLight && s.First) Field.Light(p, PulseLight * 9 * k * big, 230 * big); if (s.First) Lamp(p + turn.Way * 20 - Vector3.Up * 12, PulseLight, 10 * k, 380); // at 230 m it no longer reached the hull at all: the light stands off its edge
        }
        for (int shell = 0; shell < turn.Rounds.Length; shell++)
        {
            var r = turn.Rounds[shell]; if (ship != null) Bolt(r, turn.Way, age, big, clear);
            if (!r.Strikes) { if (age < 0.2f) Say("pass", turn, r.To, shell); continue; } if (age > 0.6f) continue; if (s.End == SpaceLog.End.Rock) { if (age < 0.2f) Say("impact", turn, r.To, shell); Sparks(r.To, -turn.Way, age, r.Seed, new Vector3(1.6f, 2.4f, 3.0f), 8, 0); continue; } if (_log.IsCraft(s.At)) { Struck(turn, r, turn.Way, age, 8); continue; } var foe = Ships[s.At]; float sight = InSight(foe, t); if (sight <= 0) continue; Fade(sight); var hit = Spot(foe, r.Local, r.Lands); if (age < 0.2f) Say("impact", turn, hit(age), shell);
            // sparks jump over the hull around the spot
            for (int i = 0; i < 5; i++)
            {
                int beat = (int)(age * 22); if (H(r.Seed + beat, i) > 1 - age * 1.4f) continue; var q = hit(age) + foe.Node.Basis * (HV(r.Seed + beat * 3, i) * new Vector3(foe.Kind.Size.X * 0.7f, foe.Kind.Size.Y * 0.5f, foe.Kind.Length * 0.3f)) + Vector3.Up * 6;
                var e = q + HV(r.Seed + beat * 7, i + 20) * (18 + foe.Kind.Length * 0.10f); var m = q.Lerp(e, 0.5f) + HV(r.Seed + beat, i + 40) * 16; var c = new Vector3(2.6f, 3.6f, 5.0f) * (1 - age); Fx.Streak(q, m, 0.9f, 1.8f, c); Fx.Streak(m, e, 1.8f, 0.7f, c);
            }
            if (age < 0.25f) Fx.Glow(hit(age), 60 + foe.Kind.Length * 0.06f, PaleShield * (0.8f * (1 - age / 0.25f)), 0.8f, 20);
            Fade(1);
        }
    }

    /// <summary>Where the shot of a gun under the belly comes out from behind its own hull, as the eye sees it: a place on the shot's own line, never above it (raised to the deck the needle stood in empty space, beside its own streak). Beside the hull it can still be hidden by it: whatever leaves over the far edge, also at a slant.</summary>
    Vector3 Emerges(SpaceShip ship, Vector3 muzzle, Vector3 p, Vector3 way)
    {
        const float Under = 15, Step = 20, Most = 900; /* metres: so far its tail begins under the edge; the search */ var turned = ship.Node.Basis.Inverse(); var own = turned * way; var eye = turned * (Cam.GlobalPosition - p); float flat = Math.Max(1, new Vector2(eye.X, eye.Z).Length()), rises = Math.Max(0.3f, eye.Y / flat), x = eye.X / flat, z = eye.Z / flat; var k = ship.Kind;
        int Of(float a, float b) => Mathf.PosMod((int)MathF.Round(Mathf.Atan2(a, b) / Mathf.Tau * 48), 48); var key = (k.Name, (int)MathF.Round(muzzle.X), (int)MathF.Round(muzzle.Z), Of(own.X, own.Z), Of(x, z), (int)MathF.Round(rises * 8)); if (_emerges.TryGetValue(key, out float at)) return p + way * at;
        var sight = new Vector3(x, rises, z).Normalized(); bool Hidden(Vector3 q) => k.Behind(q, sight);
        float past = k.Clear(muzzle, own); at = past; while (at < past + Most && Hidden(muzzle + own * at)) at += Step; at = Math.Max(0, at - Under); _emerges[key] = at; return p + way * at;
    }
    static readonly Dictionary<(string, int, int, int, int, int), float> _emerges = new(); // worked out once for each gun, each of 48 directions of shot and of eye

    /// <summary>The shot at a pulse gun's barrels: a hard blue-white dart in the direction of the shot, broad at the barrels and pointed ahead, gone in a tenth of a second. No glow round it: a ball of light has no direction, was larger than its turret, and from far the same as a lamp or an engine. No smoke and no fire: that is the heavy gun (Muzzle).</summary>
    /// <returns>How far from its beginning the first dash may start: a gap beyond its point, so that the two are never one unbroken line.</returns>
    float Needle(Vector3 p, Vector3 way, float big, float age, float dice, bool drawn)
    {
        float x = age / 0.1f, light = 1 - 0.40f * x, far = 1 + 0.25f * Math.Clamp((Across - 4000) / 4000, 0, 1), whole = (150 + 40 * dice) * big * far, runs = whole * 1.4f * x - 6, wide = big * far * (1 - 0.25f * x); // it flies: point and tail go ahead together
        if (drawn) { var tail = p + way * runs; var point = tail + way * whole; Fx.Piece(tail, point, (13 + 5 * (far - 1) * 4) * wide, 3 * wide, new Vector3(0.6f, 1.6f, 5.0f) * light); Fx.Piece(tail + way * 3, point - way * (whole * 0.12f), 8.5f * wide, 2 * wide, new Vector3(5.5f, 6.5f, 8.0f) * light); } // cut off square behind (Piece): a flame would fade out there
        return runs + whole + 45 * big * far;
    }

    /// <summary>A pulse bolt between flash and sparks (the Admiral on order 162): one short broken streak, a cold white, on the straight line from barrel to hull, there for two or three pictures. Never one unbroken line: it is no laser.</summary>
    void Bolt(in SpaceWar.Round r, Vector3 way, float age, float big, float near)
    {
        const float Lasts = 0.09f, Most = 850; if (age < 0 || age >= Lasts) return; var d = Ahead(r, way) - r.From; float far = d.Length(); if (far < 1) return; d /= far;
        float x = age / Lasts, head = far * Math.Min(1, 0.12f + 0.10f * H(r.Seed, 1) + 1.0f * x), whole = Math.Min(Most, far * 0.36f), light = 1 - 0.55f * x; if (!r.Strikes) light *= 1 - 0.6f * x;
        foreach (var (from, until) in Broken) { float a = head - whole * (until + 0.05f * H(r.Seed, 2)), b = head - whole * from; a = Math.Max(near, a); if (b - a > 4) Fx.Streak(r.From + d * a, r.From + d * b, 0.9f * big, 2.0f * big, BoltLight * (light * (1 - 0.6f * from))); }
    }
    static Vector3 Ahead(in SpaceWar.Round r, Vector3 way) => r.Strikes || r.Own ? r.To : r.To + way * 700; // where a pulse shot flies to; one that misses flies on
    static readonly (float From, float Until)[] Broken = [(0, 0.32f), (0.50f, 0.68f), (0.84f, 0.93f)]; static readonly Vector3 BoltLight = new(3.5f, 4.0f, 4.6f);

    /// <summary>One turn of a CIWS gun (check K1, order 60): a tight stream of white slugs, each on its straight line (SpaceWar.Ciws.cs); some of those that meet the hull make small sparks on it.</summary>
    void Ciws(SpaceWar.Turn turn, float t)
    {
        var s = turn.Shot; bool seen = s.From >= 0 && _war.Known(s.From, s.Fired);
        for (int i = 0; i < turn.Rounds.Length; i++)
        {
            var r = turn.Rounds[i]; float since = t - r.Leaves; if (since < 0) break; var line = r.To - r.From; float far = line.Length(), speed = far / Math.Max(1e-3f, r.Lands - r.Leaves); var d = line / far;
            if (i == 0 && since < 0.15f && seen) Say("flash", turn, r.From); if (seen && since < 0.034f) { float k = 0.45f + 0.55f * H(r.Seed, 3); if (Parts.FireLight) Field.Light(r.From, new Vector3(1, 0.95f, 0.8f) * 0.9f * k, 170); Fx.Glow(r.From, 14 + 12 * k, new Vector3(1.7f, 1.7f, 1.5f) * k, 1.2f, 8); Fx.Streak(r.From, r.From + d * 26, 4, 1, new Vector3(4, 4, 3.4f) * k); }
            if (t < r.Ends) { float at = since * speed; var (light, times) = Tracer(r.Seed); if (at > 4 && light > 0) Slug(r.From + d * at, d, Math.Min(SpaceWar.SlugLong * times, at), (r.Ends > r.Lands ? Math.Clamp((r.Ends - t) / 0.1f, 0, 1) : 1) * light); continue; }
            float hit = t - r.Lands; if (!r.Strikes) { if (i == 1 && hit < 0.2f) Say("pass", turn, r.To); continue; } if (hit > 1.5f) continue; if (_log.IsCraft(s.At)) { if (i % 3 == 0) Struck(turn, r, d, hit, 4); continue; } float sight = InSight(Ships[s.At], t); if (sight <= 0) continue; Fade(sight);
            var q = Spot(Ships[s.At], r.Local, r.Lands)(hit); if (hit < 0.2f) Say("impact", turn, q);
            switch (turn.Stream.End)
            {
                // on armour it glances off: a small white spark, and the slug flies on along the plates, shorter and dimmer, and is gone after 150 to 300 metres
                case SpaceWar.Ending.Glance:
                    const float Off = 480; float run = 150 + 150 * H(r.Seed, 51), flies = run / Off; if (hit < 0.07f) Fx.Glow(q, 11, new Vector3(2.8f, 2.8f, 2.6f) * (1 - hit / 0.07f), 1.4f, 5); if (hit < flies) Fx.Streak(q + r.Off * Math.Max(0, hit * Off - 13), q + r.Off * hit * Off, 1.3f, 2.6f, new Vector3(3.3f, 3.3f, 3.1f) * Math.Min(1, 1.7f * (1 - hit / flies))); break;
                case SpaceWar.Ending.Shield: if (i % 6 == 0) Sparks(q, d, hit, r.Seed, new Vector3(1.6f, 2.4f, 3.0f), 4, 0); break;
                case SpaceWar.Ending.Engines: if (i % 3 == 0) Sparks(q + Ships[s.At].Forward * -8, Ships[s.At].Forward * 1.2f, hit, r.Seed, new Vector3(3.2f, 3.4f, 3.6f), 7, i % 6 == 0 ? 0.6f : 0); break;
                // a thin hull is torn open: sparks, soot, and here and there a small fire that goes out again
                default: if (i % 3 == 0) Sparks(q, d, hit, r.Seed, new Vector3(3.6f, 2.9f, 1.7f), 5, 1); if (i % 10 == 0) Burning(q, 7, hit, r.Seed, Soft(0, 0.15f, hit) * (1 - Soft(0.7f, 1.5f, hit))); break;
            }
            Fade(1);
        }
    }

    /// <summary>What a shell or a slug strikes out of a fighter: sparks that stay with it, pale on its shield, yellow on its hull.</summary>
    void Struck(SpaceWar.Turn turn, SpaceWar.Round r, Vector3 d, float age, int many)
    {
        var s = turn.Shot; if (age > 0.45f || !_war.Known(s.At, r.Lands)) return; var f = _flights[s.At]; float t = Math.Min(r.Lands + age, f.Dead); var q = f.Pose(t) * r.Local; if (age < 0.2f) Say("impact", turn, q);
        bool shield = s.End is SpaceLog.End.Shield or SpaceLog.End.Bounced; Sparks(q, d, age, r.Seed, shield ? new Vector3(1.6f, 2.4f, 3.0f) : new Vector3(3.6f, 2.9f, 1.7f), many, shield ? 0 : 0.6f);
    }

    /// <summary>What a slug strikes out of a hull: a flash, sparks that fly back the way it came, and soot.</summary>
    internal void Sparks(Vector3 q, Vector3 d, float age, int seed, Vector3 c, int many, float soot)
    {
        if (age > 0.45f) return; float left = 1 - age / 0.45f; if (age < 0.12f) Fx.Glow(q, 24, c * 0.7f * (1 - age / 0.12f), 1.4f, 8); if (soot > 0) Fx.Puff(q, 6 + 16 * age, Soot, 0.5f * soot * left, H(seed, 5), 1.1f * left, seed % 7, 8);
        for (int k = 0; k < many; k++) { var o = (-d * 0.8f + HV(seed, k + 50) * 1.6f + Vector3.Up * 0.3f).Normalized(); float v = 60 + 110 * H(seed, k + 60), run = v * (1 - MathF.Exp(-age * 4)) / 4; Fx.Streak(q + o * run, q + o * (run + 9 * left + 2), 0.5f, 1.0f, c, left); }
    }

    // ---------------------------------------------------------------- what a shell does

    /// <summary>A shell on a shield (check H2): no fire, no smoke. The shield takes the blow: a pale bow of light, facing the gun, that runs out to both sides; the shell breaks into sparks that fly back, and the ripple runs over the hull (State).
    /// wide: as for a hit on that hull; 0 for all but the first of the shells that strike together: they share one bow, or it would be a solid white one.</summary>
    void ShieldHit(Vector3 at, Vector3 back, float age, int seed, float strong, float wide, SpaceShip on, float t)
    {
        if (age > 1.1f) return; if (age < 0.14f) { float k = 1 - age / 0.14f; Fx.Glow(at + back * 8, 70 * strong, PaleShield * 2.0f * k, 1.6f, 14); Fx.Glow(at + back * 20, 210 * strong, PaleShield * 0.30f * k, 0, 50); }
        float light = Math.Max(0, 1 - age / 0.4f); if (light > 0) { if (Parts.FireLight) Field.Light(at, PaleShield * 5 * light * strong, 300); Lamp(at + back * 40 + Vector3.Up * 30, PaleShield, 9 * light * strong, 420); }
        if (age < 0.6f && wide > 0)
        {
            // as wide as the hull it stands before: one width in metres for all was a spark on an Edict. Never so small that it is a spot from the usual view
            float round = Math.Max(Math.Clamp(wide * 0.80f, Math.Clamp(Across * 0.022f, 110, 190), 290), Math.Min(0.60f * on.Kind.Size.X * on.Flight.Scale, 430));
            // and before the hull, not across it: from the spot that is struck to the hull's edge on that side
            var pose = on.Flight.Pose(t); var p = pose.AffineInverse() * at; var way = pose.Basis.Inverse() * back; float Edge(float half, float from, float goes) => Math.Abs(goes) < 1e-3f ? 1e6f : (half - from * Math.Sign(goes)) / Math.Abs(goes); float clear = Math.Clamp(Math.Min(Edge(on.Kind.Size.X * 0.5f, p.X, way.X), Edge(on.Kind.Size.Z * 0.5f, p.Z, way.Z)), 0, 0.8f * round);
            Fx.Brunt(at + back * (34 + clear) + Vector3.Up * 36, back, round, new Vector3(2.6f, 3.1f, 3.4f), strong, H(seed, 8), age / 0.6f);
        }
        for (int i = 0; i < 24; i++)
        {
            float life = 0.25f + 0.7f * H(seed, i + 400); if (age > life) continue; var d = (back * 1.2f + HV(seed, i + 500) * 1.7f).Normalized(); float v = 160 + 480 * H(seed, i + 800) * H(seed, i + 900), far = 6 + v * (1 - MathF.Exp(-age * 3)) / 3, len = Math.Clamp(v * MathF.Exp(-age * 3) * 0.13f, 6, 70);
            var p = at + d * far; Fx.Streak(p, p + d * len, 0.6f, 1.4f, new Vector3(3.4f, 4.6f, 5.4f) * strong, Math.Min(1, 1.6f * (1 - age / life)));
        }
    }

    /// <summary>A shell that the plates throw off: a hard short flash, a fan of sparks along the hull, and what is left of the shell flies away dark red.</summary>
    void Bounce(Vector3 at, Vector3 d, Vector3 outward, float age, int seed)
    {
        if (age > 1) return; var up = (outward with { Y = 0 }).Normalized() + Vector3.Up * 0.5f; var off = (d - 2 * d.Dot(up.Normalized()) * up.Normalized()).Normalized(); if (age < 0.12f) { float k = 1 - age / 0.12f; Fx.Glow(at, 60, new Vector3(3.0f, 2.7f, 2.1f) * k, 1.8f, 10); if (Parts.FireLight) Field.Light(at, FireLight * 5 * k, 260); Lamp(at + off * 20, FireLit, 8 * k, 300); }
        Sparks(at, off, 90, age, seed, 26, 0.9f); float far = 620 * age; Fx.Streak(at + off * far, at + off * (far + 60 * (1 - age)), 1, 2.6f, new Vector3(4.4f, 3.8f, 2.8f) * (1 - age));
    }

    /// <summary>A heavy shell that glances off the plates of an Edict (order 112): a short white spark, and what is left of the shell flies on as a thin line, turned away, for 200 to 400 m. No fire, no smoke, no scar.</summary>
    void Glance(Vector3 spot, Vector3 at, Vector3 off, float big, float age, int seed)
    {
        const float Speed = 620; float run = 200 + 200 * H(seed, 44), flies = run / Speed; if (age > flies + 0.5f) return; var white = new Vector3(4.6f, 4.6f, 4.5f); var q = spot + off * 10 + Vector3.Up * 14;
        if (age < 0.25f) { float k = 1 - age / 0.25f; Fx.Glow(q, 74 * big, white * k, 2.6f, 8); Fx.Glow(q, 230 * big, white * 0.09f * k, 0, 40); if (Parts.FireLight) Field.Light(q + off * 20, new Vector3(1, 1, 0.97f) * 6 * k, 300); }
        // a star of hard white rays, most of them the way it goes
        if (age < 0.32f) for (int i = 0; i < 9; i++) { var d = (off * 0.7f + HV(seed, i + 450) * 1.5f).Normalized(); float v = 260 + 420 * H(seed, i + 460), far = 8 + v * age, left = 1 - age / 0.32f; Fx.Streak(q + d * far, q + d * (far + 60 * left + 4), 0.8f, 2.2f, white * left); }
        // anchored where it struck, so that the eye reads a corner and not another shot
        float gone = Math.Min(age, flies) * Speed, dies = age <= flies ? 1 : 1 - (age - flies) / 0.5f, tires = 1 - 0.5f * gone / run; var from = at + off * 10 + Vector3.Up * 14; var head = from + off * gone;
        Fx.Piece(from, head, 1.0f, 2.8f * big, white * 0.75f * dies * tires); if (age <= flies) Fx.Streak(head - off * Math.Min(45, gone), head, 1.6f, 4.2f * big, Hot * tires);
    }

    // ---------------------------------------------------------------- a ship's own state

    const int MostMarks = 20; // as many as the hull's shader takes
    readonly Vector4[] _scars = new Vector4[MostMarks], _ripples = new Vector4[4]; readonly Vector2[] _scarHeat = new Vector2[MostMarks]; readonly float[] _lampsOn = new float[8]; readonly Vector2[] _rippleHow = new Vector2[4];

    readonly Vector4[] _gunAt = new Vector4[SpaceGuns.Most]; readonly Vector2[] _gunKick = new Vector2[SpaceGuns.Most];
    /// <summary>Its turrets point where they point, and the barrels that have just fired slide home (checks G1, G3).</summary>
    void Guns(SpaceShip s, float t)
    {
        var guns = s.Kind.Turrets; int n = Math.Min(guns.Length, SpaceGuns.Most);
        for (int g = 0; g < n; g++) { var (turn, kick) = _war.Stands(s.Index, g, t); var q = guns[g]; _gunAt[g] = new Vector4(q.Pivot.X, q.Pivot.Z, MathF.Cos(turn), MathF.Sin(turn)); _gunKick[g] = new Vector2(q.Ahead.X, q.Ahead.Z) * (q.Kind == "heavy" ? q.Long * 0.17f * kick : 0); }
        var wreck = _wreckage.Find(w => w.S == s); foreach (var m in wreck == null ? [s.Hull, s.Lit] : new[] { s.Hull, s.Lit, wreck.Hull[0], wreck.Hull[1], wreck.Lit[0], wreck.Lit[1] }) { m.Put("gun_at", _gunAt); m.Put("gun_kick", _gunKick); m.Put("gun_n", n); }
    }

    /// <summary>What shells have torn into a hull, twenty marks: first the great wounds, patches where all plates are gone (order 141), then the fields of soot that stay (Admiral 2026-12-26: between hurt and dying), then the newest single ones; on a big ship that dies, the soot of the blasts that ran along it too.</summary>
    int Scars(SpaceShip s, float t)
    {
        const float U = SpaceLook.Unit; int n = 0, i = s.Index; void Mark(Vector3 at, float wide, float heat, float great = 0) { if (n >= MostMarks) return; _scars[n] = new Vector4(at.X / U, at.Y / U, at.Z / U, wide / U); _scarHeat[n++] = new(heat, great); }
        foreach (var (at, open) in _war.Holes(i, t)) Mark(at, 2 * MathF.Sqrt(open / MathF.PI), 0, 1); // twice as wide as what is open: the shader opens the inner half, and round it lies soot
        foreach (var (at, lost, wide) in _war.Burnt(i, t)) Mark(at, s.Kind.Length * wide, 0, -Soft(0, 0.03f, lost));
        if (_war.Dies[i] is { } die) foreach (var (before, at) in die.Runs) if (t > die.Bursts - before) Mark(at, RunWide(s.Kind) * 0.42f * Soft(0, 0.8f, t - die.Bursts + before), 0);
        var wounds = _war.Wounds[i]; for (int k = wounds.Count - 1; k >= 0 && n < MostMarks; k--) { var w = wounds[k]; if (w.At > t) continue; float age = t - w.At; Mark(w.Local, w.Wide * 0.20f * Soft(0, 0.3f, age), MathF.Exp(-age / 2.6f)); }
        return n;
    }

    /// <summary>For the clouds: where a ship that the player saw burns and breaks. While it burns the cloud over it goes thin, its blast tears it open, and it closes over the wreck half a minute later.</summary>
    IEnumerable<(Vector3 At, float Round, float Gone)> Blasts(float t)
    {
        foreach (var s in Ships) if (s.Index >= 0 && _war.Dies[s.Index] is { } die && t >= die.At && Math.Max(s.Least, _war.Shown(s.Index, Math.Min(t, s.Flight.Dead - 0.01f))) > 0) { float since = t - die.Bursts, len = s.Long; yield return (s.Node.Position, len * (0.75f + 0.35f * Soft(0, 0.6f, since)) + 120, (0.55f * Soft(0, 1.5f, t - die.At) + 0.45f * Soft(0, 0.3f, since)) * (1 - Soft(22, 34, since))); }
    }

    /// <summary>What the fight has done to a ship: scars, dark sections, smoke, fires, engines that stutter (checks H3, L14), the ripple over its shield and the flicker when that fails (H2), how much of it is in sight.</summary>
    void State(SpaceShip s, float t)
    {
        if (s.Stands != null) { Arrives(s); return; }
        if (s.Leaves = ComesOut(s, t) || Departs(s, t)) return;
        const float U = SpaceLook.Unit; int i = s.Index; var fl = s.Flight; var die = _war.Dies[i]; float shown = Math.Max(s.Least, _war.Shown(i, Math.Min(t, fl.Dead - 0.01f))), dying = die == null ? -1 : t - die.At;
        s.Node.Visible = shown > 0 && (fl.There(t) || dying >= 0 && t < die.Bursts); s.Shown = dying >= 0 ? 0 : shown; s.Flames = shown; s.InSight = _war.InSight(i, t); s.Power = 1; if (!s.Node.Visible) return; float hull = dying >= 0 ? 0 : fl.Hull(t), len = s.Kind.Length;
        int n = Scars(s, t);
        // ripples and pulses: what hit its shield or its lamps in the last moments
        int r = 0; var flick = Vector2.Zero; Array.Clear(_rippleHow); Span<float> pulse = stackalloc float[8]; pulse.Clear(); float newest = float.PositiveInfinity, earlier = float.PositiveInfinity, struck = 0;
        foreach (var turn in _war.Now(t))
        {
            var shot = turn.Shot; if (shot.At != i || t < shot.Lands || shot.Gun == SpaceLog.Gun.Ciws || shot.End == SpaceLog.End.Rock || shot.With.Of > 0) continue; float age = t - shot.Lands; bool pulsed = shot.Gun == SpaceLog.Gun.Pulse;
            foreach (var round in turn.Rounds)
            {
                if (!round.Strikes) continue; float lasts = pulsed ? 0.55f : 0.4f;
                if (age < lasts && r < 4 && (pulsed || shot.End == SpaceLog.End.Shield)) { float x = age / lasts; _ripples[r] = new Vector4(round.Local.X / U, round.Local.Y / U, round.Local.Z / U, (0.05f + (pulsed ? 0.85f : 0.36f) * x) * len / U); _rippleHow[r++] = new Vector2((pulsed ? 1.1f : len > 600 ? 2.4f : 1.8f) * (1 - x) * Math.Min(1, age / 0.03f + 0.4f), pulsed ? 1 : 0); }
                if (pulsed && age < 2.4f) { if (age < newest) { if (newest > age + 0.2f) earlier = newest; newest = age; struck = round.Local.Z / len; } else if (age > newest + 0.2f) earlier = Math.Min(earlier, age); }
                if (pulsed) break; // the second beam of the same turn does the same to the lamps
            }
        }
        // a single pulse puts out its lamps from where it struck to both ends, for a second. While more of them come, only the lamps next to the newest go out: under the pulse guns of an Edict a whole ship lay dark until it died, like a wreck
        for (int k = 0; k < 8 && newest < 2.4f; k++) { float far = Math.Abs((k + 0.5f) / 8 - 0.5f - struck), off = 0.05f + far * 1.05f; bool alone = float.IsInfinity(earlier); pulse[k] = (alone ? 1 : 1 - Soft(0.06f, 0.22f, far)) * Soft(off, off + 0.08f, newest) * Soft(off + (alone ? 1.25f : 0.6f), off + (alone ? 1.15f : 0.5f), newest); }
        const float Fails = 0.75f; var tears = default(Vector4); // it tears where the last thing struck it
        foreach (var (at, ship, up) in _log.Shields) if (ship == i && !up && t >= at && t < at + Fails)
        {
            float age = t - at, x = age / Fails; var spot = _war.Struck(i, at, t); flick = new Vector2((len > 600 ? 1.5f : 1.1f) * Math.Min(1, 0.5f + age / 0.06f) * Soft(1, 0.55f, x), x); tears = new Vector4(spot.X / U, spot.Y / U, spot.Z / U, len * 1.15f * MathF.Pow(x / 0.55f, 0.8f) / U);
        }
        // lamps: every section has a place in the queue, the ones next to the wound go first
        var wound = _war.Fires[i][0]; float lost = (0.86f - hull) / 0.86f * 8; Span<int> rank = stackalloc int[8]; for (int k = 0; k < 8; k++) { int before = 0; float d = Math.Abs((k + 0.5f) / 8 - 0.5f - wound.Z / len); for (int o = 0; o < 8; o++) { float e = Math.Abs((o + 0.5f) / 8 - 0.5f - wound.Z / len); if (e < d || e == d && o < k) before++; } rank[k] = before; }
        for (int k = 0; k < 8; k++)
        {
            float on = Math.Clamp(rank[k] + 1 - lost, 0, 1); if (dying >= 0) on = dying < (0.15f + 0.65f * H(i, k + 7)) * die.Burn * 0.7f && H(i + (int)(dying * 14), k) > 0.4f && hull >= 0 && rank[k] > 3 ? 1 : 0; else if (on is > 0 and < 1) on = Mathf.Lerp(0.12f, 1, Soft(0.7f - on, 1.3f - on, Wavers(i * 31 + k * 7, t * 2.5f))); /* it goes and comes slowly: eleven times a second it was a broken picture, not a broken lamp (order 161) */ if (s.Kind.Name == "Mender" && dying < 0) on = Math.Max(on, 0.85f); /* a hospital keeps its wards lit to the end */ _lampsOn[k] = on * (1 - pulse[k]);
        }
        var m = s.Hull; m.Put("scars", _scars); m.Put("scar_heat", _scarHeat); m.Put("scar_n", n); m.Put("inner", hull < 0.25f || dying >= 0 ? Soft(0.25f, 0.08f, hull) * (0.8f + 0.2f * MathF.Sin(t * 7 + i * 3)) * shown : 0f); m.Put("ripples", _ripples); m.Put("ripple_how", _rippleHow); m.Put("ripple_far", len * 0.25f / U); m.Put("flicker", flick); m.Put("fails", tears); m.Put("there", shown * s.Thin); m.Put("through", 1e6f); m.Put("burnt", dying < 0 ? 0.55f * Soft(0.55f, 0.08f, hull) : 0.55f + 0.15f * Soft(0, die.Burn, dying));
        Guns(s, die == null ? t : Math.Min(t, die.At)); if (die == null || dying < 0) Gear(s, t); else m.Put("coil_glow", Vector3.Zero);
        Lamps(s, t, shown * s.Thin, hull, dying); s.Lit.Put("lamps", _lampsOn); s.Lit.Put("there", shown * s.Thin); s.Lit.Put("through", 1e6f); if (!_log.Jumps.ContainsKey(i)) foreach (var both in new[] { m, s.Lit }) { both.Put("past", -1e6f); both.Put("pale", 0f); }
        if (flick.X > 0.05f && Parts.FireLight) Field.Light(s.Node.Position, PaleShield * 2.5f * flick.X, len * 0.8f);
        // smoke that stays, from the moment it is hurt; two fires that keep burning, from the moment it is broken
        // and at the very end four, with more smoke than ship
        // from two thirds on it drags a trail behind it, and that is what tells from far away how it is (order 141); over the wounds themselves there is only a little smoke, or one would not see the ship
        Drags(s, t, t, shown); if (t >= _war.Hurt[i]) Smoke(s, wound, _war.Hurt[i], t, 0.85f * shown, t < _war.Broken[i] ? 0.75f : 0.95f); if (t >= _war.Broken[i]) Smoke(s, _war.Fires[i][1], _war.Broken[i], t, 0.85f * shown, 0.85f);
        for (int k = 2; k < 4; k++) if (t >= _war.Lost[i]) Smoke(s, _war.Fires[i][k], _war.Lost[i], t, 0.9f * shown, 0.95f);
        float calms = dying < 0 && t >= _war.Broken[i] ? Soft(45, 70, _war.Quiet(i, t)) : 0; // nobody has hit it for a minute: it only smoulders
        // on a giant one great fire where most of its hull was shot away, and small ones elsewhere: four of the same size, half of them behind a wall of the hull, were a brown smear from far (Admiral 2026-12-26, 14:14)
        float giant = Giant(len), wide = FireWide(len) * (1 + 0.35f * Soft(1 / 3f, 0.08f, hull)) * (1 + 0.45f * Soft(2500, 8000, Across)) * (1 - 0.5f * calms); var great = _war.Great[i];
        for (int k = 0; k < 4; k++)
        {
            float since = t - (k < 2 ? _war.Broken[i] : _war.Lost[i]), own = k == great.Of ? 1 - giant : Mathf.Lerp(1, 0.6f, giant); if (since < 0) continue;
            if (own > 0.05f) Burning(s.World(_war.Fires[i][k]), wide * own, since, i * 10 + k, shown, FireWide(len) * 3.6f * fl.Scale); /* its light reaches only the plates round it: four that lit the whole ship turned it to gold */ if (own < 0.95f && k == great.Of) Blaze(s, great.Deck, wide * (1.3f + 0.9f * Soft(1200, 3000, len)) * giant * (dying < 0 ? 1 : 1 + 0.35f * Soft(0, die.Burn * 0.7f, dying)), since, i * 10 + 5, shown, FireWide(len) * 5 * fl.Scale);
        }
        if (t >= _war.Leaking[i]) Leaking(s, t, hull, shown, dying);
        if (hull < 1 / 3f) s.Power = 0.72f + 0.28f * Wavers(i * 97, t * 1.1f); // engines that labour: slowly up and down. They stuttered eight times a second, and that looked broken (order 161)
        if (dying >= 0) { Dying(s, die, dying); return; }
        foreach (var (at, ship, hits) in _log.Engines) if (ship == i && hits >= 4 && at <= t) { for (int k = 0; k < Math.Min(3, s.Kind.Engines.Length); k++) Smoke(s, s.Kind.Engines[k], at, t, 0.7f * shown, 0.8f); break; } // the engines are out: dark, and they smoke
    }

    /// <summary>How brightly an engine burns, 0 to 1: with every engine hit a quarter of the ship's engine light goes out for good, from one side to the other, so that the player can count how lame it is (order 61). It stutters before it goes.</summary>
    float Nozzle(SpaceShip s, int engine, float t)
    {
        if (_log == null) return 1; int hits = 0, before = 0; float at = -9; foreach (var (when, ship, now) in _log.Engines) if (ship == s.Index && when <= t) { before = hits; hits = now; at = when; } if (hits == 0) return 1;
        int many = s.Kind.Engines.Length, rank = 0; for (int k = 0; k < many; k++) if (s.Kind.Engines[k].X < s.Kind.Engines[engine].X || s.Kind.Engines[k].X == s.Kind.Engines[engine].X && k < engine) rank++; float Lit(int h) => Math.Clamp(many * (1 - h / 4f) - rank, 0, 1);
        return Lit(t - at < 0.9f && H((int)(t * 16), s.Index * 7 + engine) > (t - at) / 0.9f ? before : hits);
    }

    /// <summary>0 for a ship up to 350 m, 1 from 700 m on.</summary>
    static float Giant(float length) => Soft(350, 700, length);
    /// <summary>A number from 0 to 1 that wanders softly from one value to the next, one for every whole step of x.</summary>
    static float Wavers(int seed, float x) { int n = (int)MathF.Floor(x); return Mathf.Lerp(H(seed, n), H(seed, n + 1), Soft(0, 1, x - n)); }
    static float FireWide(float length) => Math.Clamp(length * 0.055f, 13, 46);

    /// <summary>A fire that keeps burning on a hull.</summary>
    void Burning(Vector3 p, float r, float age, int seed, float strong = 1, float light = 0)
    {
        float grow = Soft(0, 0.5f, age) * strong; if (grow <= 0.02f) return; if (light <= 0) light = r * 9; float f = 0.85f + 0.15f * MathF.Sin(age * 13 + seed) + 0.10f * MathF.Sin(age * 29 + seed * 3);
        for (int k = 0; k < 3; k++) { float turn = age * 1.1f + k / 3f + H(seed, 1), cycle = Frac(turn), born = MathF.Floor(turn) * 7 + k; var lean = new Vector3(H(seed, (int)born) - 0.5f, 0, H(seed, (int)born + 50) - 0.5f) * r * (0.5f + 0.9f * cycle); Bursts.Ball(p + lean + Vector3.Up * r * (0.2f + 1.6f * cycle), r * (0.62f + 0.75f * cycle) * grow, Soot, 0.95f * (1 - cycle * cycle), (1.45f - 1.25f * cycle) * f, H(seed + 3, (int)born), 0.15f + 0.6f * cycle, age * 0.3f + k); } // tongues of fire that rise, tear and go out, never a smooth ball
        Fx.Glow(p + Vector3.Up * r * 0.5f, r * 2.2f, new Vector3(0.32f, 0.27f, 0.20f) * f * grow, 0.5f, 14); /* pale: a yellow one over dark plates and smoke is a brown smear */ if (Parts.FireLight) Field.Light(p, FireLight * 3.4f * f * grow, light); Lamp(p + Vector3.Up * r * 0.9f, FireLit, 7 * f * grow, light * FieldReach);
    }

    static readonly Vector3 Gas = new(1.00f, 1.12f, 1.18f); static readonly float[] Own = [1.2f, 0.72f, 1, 0.5f];
    /// <summary>From half its hull on a ship leaks (order 141): every hole that a heavy hit tears open blows out its air, straight away from the plate, and is empty two seconds later (Admiral 2026-12-27, 03:27: half as bright, half as long). Below a sixth some of it catches fire. A ship that dies blows out of its last holes once more, one after the other.
    /// Long white cones that stood there for half a minute, five at once and at every angle, were feathers stuck into the ship. Who is about to die is told by the smoke now (Drags).</summary>
    void Leaking(SpaceShip s, float t, float hull, float shown, float dying)
    {
        const float Blows = 2; var leaks = _war.Leaks(s.Index); float len = s.Kind.Length, first = dying >= 0 ? 1 : 0.6f + 0.4f * Soft(0.40f, 0.15f, hull), far = Math.Min(Math.Clamp(len * 0.29f, 115, 410) * first * Math.Clamp(Across / 3600, 1, 2.1f), len * 0.25f + 75) * s.Flight.Scale; int newest = leaks.Count - 1; while (newest > 0 && leaks[newest].From > t) newest--;
        for (int k = 0; k < leaks.Count; k++)
        {
            float old = t - leaks[k].From, again = dying - 0.45f * (newest - k); if (dying >= 0 && k > newest - 4 && k <= newest && again >= 0 && old > Blows) old = again; if (old < 0 || old >= Blows) continue;
            int seed = s.Index * 17 + k * 5; float own = Own[k % 4] * (0.8f + 0.4f * H(seed, 12)) /* one blows hard, the others weaker: three alike side by side looked like the lamps of a car */, burns = t >= _war.Lost[s.Index] && H(seed, 4) < 0.55f ? Soft(0, 0.10f, old) * Soft(1.1f, 0.3f, old) : 0;
            var way = (s.Node.Basis * leaks[k].Way).Normalized(); var hole = s.World(leaks[k].Local);
            float whole = far * own, spent = Soft(0.45f, Blows, old), tip = whole * Soft(0, 0.22f, old) * (0.72f + 0.28f * MathF.Sqrt(old / Blows)), dry = whole * 0.35f * Soft(0.9f, Blows, old); if (tip < 5) continue; // it never draws back into its hole: the hole runs dry, and the gas that is out flies on
            Fx.Leak(hole + way * dry, hole + way * tip, Math.Max(tip * 0.19f, Across * 0.0024f), Gas * 0.46f, shown, H(seed, 9), burns, spent);
            if (burns > 0.05f) Fx.Glow(hole + way * tip * 0.2f, tip * 0.30f, new Vector3(0.44f, 0.38f, 0.28f) * burns, 0.4f, 20);
        }
    }

    /// <summary>The way smoke drifts: straight away from the sun, all over the field.</summary>
    Vector3 Lee => new Vector3(-_place.Sun.Way.X, 0, -_place.Sun.Way.Z).Normalized();

    /// <summary>The trail of a ship that has lost a third of its hull (order 141), and each state has its own shape, so that one can tell them apart with the whole field in the picture. Hurt: a thin thread, one or two of the ship's own lengths, that tears into points. Below a third of the hull: twice as wide, in clumps. In the last quarter: it glows where it comes out, and sparks fly out of it.
    /// Grey in the sun of the place (every place lies before dark gas, and black smoke would not show there), narrow at the engine next to the worst wound, and where the ship has been; it never lies over its own ship; a ship that stands smokes away from the sun. It was as wide as the ship and came out of the middle of its side: the weakest thing in two battles seen from the distance one plays at (Admiral 2026-12-27, 01:41).
    /// now: until when it smoked (a ship that is gone smokes no more, its trail thins out).</summary>
    void Drags(SpaceShip s, float now, float t, float strong)
    {
        // off: how much of the field is in the picture. last: in the last quarter of its hull the smoke is darker and stays longer
        const float Every = 1.2f; int i = s.Index; float from = _war.Hurt[i]; if (now < from || strong <= 0) return; var f = s.Flight; var k = s.Kind; float len = s.Long, off = Soft(2500, 8000, Across), left = Soft(9, 0, t - now) * strong; if (left <= 0) return;
        float worse = Soft(_war.Broken[i] - 1, _war.Broken[i] + 3, now), last = Soft(_war.Worse[i] - 1, _war.Worse[i] + 9, now), dark = Soft(_war.Worse[i] - 1, _war.Worse[i] + 4, now), lasts = 20 * (1 + 0.35f * worse + 0.35f * last), end = f.Dead - 0.1f; var lee = Lee;
        var wound = _war.Fires[i][0]; var mouth = k.Engines.Length == 0 ? new Vector3(wound.X, 0, k.Length * 0.48f) : k.Engines.MinBy(e => Math.Abs(e.X - wound.X)); // it comes out where something is broken: at the engine next to its worst wound
        Vector3 Way(float then) { var speed = f.Speed(Math.Min(then, end)); float fast = speed.Length(), goes = Soft(4, 22, fast); return (lee * (1 - goes) - speed / Math.Max(fast, 1) * goes) with { Y = 0 }; } // against the way it flies, also when it backs off from the enemy or slides sideways; a ship that stands: away from the sun
        Vector3 At(float then)
        {
            float old = t - then; var pose = f.Pose(then); var way = Way(then); var side = pose.Basis.Inverse() * way;
            // from the wound the way the smoke goes, to the edge of the hull: so it moves round the ship without a jump when that turns, slides or backs off, and the trail stays one. Straight astern it comes out of the engine
            float x = k.Size.X * 0.475f, z = k.Length * 0.475f, wx = Math.Clamp(wound.X, -0.9f * x, 0.9f * x), wz = Math.Clamp(wound.Z, -0.9f * z, 0.9f * z), out1 = Math.Min((x - wx * Math.Sign(side.X)) / Math.Max(Math.Abs(side.X), 1e-3f), (z - wz * Math.Sign(side.Z)) / Math.Max(Math.Abs(side.Z), 1e-3f));
            var at = new Vector3(wx + side.X * out1, -0.10f * k.Size.Y, wz + side.Z * out1).Lerp(mouth, Soft(0.55f, 0.9f, side.Z / Math.Max(side.Length(), 1e-3f)));
            return pose * at + (way * 16 + lee * 5 + Vector3.Down * 1.6f) * old;
        }
        float Bad(float then) => 0.5f * worse + 0.5f * Soft(_war.Broken[i] - 1, _war.Broken[i] + 2, then); float thin = Math.Min(Across * (0.0013f + 0.0010f * worse + 0.0005f * last), k.Size.X * 0.2f); /* from far a thread of two points is lost in the ground: four, seven, nine points */ float Half(float then) => Math.Max(thin, len * (0.034f + 0.036f * Bad(then)) * (1 + 0.25f * off) * (0.42f + 1.0f * MathF.Sqrt((t - then) / 14))); float Dark(float then) => 1 - 0.15f * dark * (0.5f + 0.5f * Soft(_war.Worse[i] - 9, _war.Worse[i] - 1, then));
        const int Most = 40; Span<Vector3> p = stackalloc Vector3[Most]; Span<float> when = stackalloc float[Most], thick = stackalloc float[Most]; int many = 0; var tint = new Vector3(0.146f, 0.142f, 0.139f) * (1 + 0.25f * off); var here = f.Pose(Math.Min(now, t)).AffineInverse(); float gone = 0, reach = len * (1.5f + 0.7f * worse + 0.5f * last);
        for (int n = (int)MathF.Ceiling(now / Every); many < Most; n--) // where it has been, a point every second or so, from the ship backwards
        {
            float then = many == 0 ? now : Math.Max(n * Every, from); p[many] = At(then); when[many] = then; if (many > 0) gone += p[many].DistanceTo(p[many - 1]);
            var on = here * p[many]; float beside = Math.Max(Math.Abs(on.X) / (k.Size.X * 0.5f), Math.Abs(on.Z) / (k.Length * 0.5f)); // it never lies over the ship itself, wherever that has turned since
            float a = then <= from ? 0 : left * (1 - Soft(0, 2.5f, t - now) * Soft(6, 0, now - then)) /* the smoke of a ship that is gone thins at that end too, it does not hang there like a stick */ * (many == 0 ? 1 : Soft(0, Every, now - then)) * Soft(0.80f, 1.05f, beside) * MathF.Sqrt(Math.Max(0, 1 - gone / reach) * Math.Max(0, 1 - (t - then) / lasts)) * Math.Min(1, _war.Shown(i, Math.Min(then, end)) + s.Least); thick[many++] = a; if (then <= from || gone > reach || t - then > lasts) break;
        }
        // clouds one after the other, each with its own pattern: a band would show its folds wherever a slow ship turns or doubles back
        for (int n = 0; n < many; n++)
        {
            if (thick[n] < 0.01f || when[n] <= from) continue; var newer = p[Math.Max(n - 1, 0)]; var older = n == 0 ? At(Math.Max(now - Every, from)) : p[Math.Min(n + 1, many - 1)]; float r = Half(when[n]), gap = newer.DistanceTo(older) / (n == 0 || n == many - 1 ? 1 : 2) + 1, close = r / gap; int nth = n == 0 ? -1 : (int)MathF.Round(when[n] / Every); /* the one at the mouth is always the same: one that was born anew every step twitched */
            float k1 = Soft(2.4f, 1.6f, close) * (1 - Bursts.Fewer), k2 = Soft(4.8f, 3.2f, close), k3 = Soft(9.6f, 6.4f, close), stays = n == 0 ? 1 : nth % 2 != 0 ? k1 : nth % 4 != 0 ? k2 : nth % 8 != 0 ? k3 : 1; if (stays < 0.01f) continue; gap /= 0.5f * k1 + 0.25f * k2 + 0.125f * k3 + 0.125f; // where they lie close, every second one goes, softly
            var d = older - newer; d = d.Length() > 1 ? d.Normalized() : Vector3.Right; float full = 0.72f - 0.14f * worse + (0.66f + 0.26f * worse) * H(i + 40, nth), old = Soft(0, 6, now - when[n]); /* no two alike: puffs of one size in one line are a string of beads from near */ Fx.Smoke(p[n] + d.Cross(Vector3.Up) * (r * 1.1f * (H(i + 41, nth) - 0.5f) * old), d * Math.Max(r, 1.5f * gap) * (0.6f + 0.4f * full), r * full, tint * Dark(when[n]) * (0.62f + 0.38f * old), stays * thick[n], H(i, nth), 0.30f / (Math.Min(len, 900) * 0.13f), (1.1f - 0.42f * Soft(900, 2500, len)) /* on a giant, embers here and there: a white patch as wide as three engines was popcorn */ * dark * Soft(2.5f, 0, t - now) * Soft(9, 2, now - when[n]) * Soft(Math.Min(0.6f * len, 500), 0.1f * len, p[n].DistanceTo(p[0])) * (0.8f + 0.2f * MathF.Sin(t * 9 + nth * 2.1f))); /* a giant's smoke is torn as finely as anybody's, or it is a cloud cut out of paper */
        }
        for (int n = (int)MathF.Floor(now / 0.14f); n * 0.14f > Math.Max(t - 5, _war.Worse[i]); n--) // sparks in it: they fly off fast, slow down and go out. Long ones that hung there for ten seconds were matchsticks
        {
            float then = n * 0.14f, old = t - then, burns = 1.0f + 3.4f * H(n, i + 3) * H(n, i + 4); if (old > burns) continue; var d = (HV(n * 13 + i, 5) * 1.2f + Way(then) * 0.9f + Vector3.Up * 0.3f) * (0.4f + 1.1f * H(n, i + 6)) * Math.Clamp(len, 250, 1100) * 0.13f; float slows = MathF.Exp(-old * 0.9f); var q = At(then) + d * ((1 - slows) / 0.9f); float big = Math.Max(1.5f, Across * 0.00085f) * (0.7f + 0.6f * H(n, i + 7)); var w = d * (0.09f * slows + 0.01f) + d.Normalized() * big;
            Fx.Streak(q - w, q + w, big, 1.6f * big, new Vector3(8.5f, 6.9f, 3.9f) * strong * (1 - old / burns) * (0.65f + 0.35f * MathF.Sin(old * 19 + n)));
        }
    }

    /// <summary>Smoke that keeps coming out of a wound and stays behind as the ship flies on.</summary>
    void Smoke(SpaceShip s, Vector3 local, float from, float t, float strong, float wide = 1)
    {
        const float Every = 0.36f; float lasts = 4.6f + 1.8f * wide, r = Math.Clamp(s.Kind.Length * 0.062f, 15, 46) * wide * s.Flight.Scale; var lee = Lee * 9;
        for (int n = (int)MathF.Ceiling(Math.Max(from, t - lasts) / Every); n * Every <= t; n++)
        {
            float then = n * Every, old = t - then, x = old / lasts; var p = s.Flight.Pose(then) * local + s.Flight.Speed(Math.Min(then, s.Flight.Dead - 0.1f)) * (0.35f * (1 - MathF.Exp(-old))) + new Vector3(H(n, 1) - 0.5f, 0.7f, H(n, 2) - 0.5f) * r * 1.4f * MathF.Sqrt(old) + lee * old;
            Bursts.Ball(p, r * (0.7f + 1.5f * MathF.Sqrt(x)), Soot.Lerp(Ash * 1.35f, 0.3f + x * 0.7f), Bursts.Puff(n, 0.9f * strong * (1 - x) * Soft(0, 0.25f, old)), 0.35f * Math.Max(0, 1 - old * 2.5f), H(n, 3), 0.14f + 0.55f * x, old * 0.12f);
        }
    }

    /// <summary>The great fire of a giant: it comes out through the deck, a little way along the hull, highest in its middle. Its tongues are white where they come out, and go with the wind; a pale glow, because a yellow one over dark plates is brown.</summary>
    void Blaze(SpaceShip s, Vector3 deck, float r, float age, int seed, float strong, float light)
    {
        const int Tongues = 7; float grow = Soft(0, 2.5f, age) * strong; if (grow <= 0.02f) return; float f = 0.88f + 0.12f * MathF.Sin(age * 11 + seed) + 0.08f * MathF.Sin(age * 27 + seed * 3);
        for (int k = 0; k < Tongues; k++)
        {
            float turn = age * (0.75f + 0.3f * H(seed, k + 3)) + k / (float)Tongues, cycle = Frac(turn), along = (k * 0.618f + 0.5f) % 1 - 0.5f, size = r * (1 - 1.1f * Math.Abs(along)); int born = (int)MathF.Floor(turn) * 11 + k;
            var p = s.World(deck + new Vector3((H(seed, born) - 0.5f) * r * 0.7f, 0, along * r * 3.4f)) + Vector3.Up * size * (0.1f + 1.7f * cycle) + Lee * r * 0.5f * cycle * cycle;
            Bursts.Ball(p, size * (0.62f + 0.75f * cycle) * grow, Soot, 0.95f * (1 - cycle * cycle * cycle), (1.75f - 1.0f * cycle) * f, H(seed + 3, born), 0.02f + 0.50f * cycle, age * 0.3f + k);
        }
        var mid = s.World(deck) + Vector3.Up * r * 0.6f; Fx.Glow(mid, r * 2.2f, new Vector3(0.42f, 0.37f, 0.29f) * f * grow, 0.6f, 14); if (Parts.FireLight) Field.Light(mid, FireLight * 5 * f * grow, light); Lamp(mid + Vector3.Up * r * 0.6f, FireLit, 14 * f * grow, light * FieldReach);
    }

    // ---------------------------------------------------------------- how a ship dies, and what stays

    /// <summary>First part of a death (check L18): fires light up one by one along the hull, its lamps go out, the pods leave.</summary>
    void Dying(SpaceShip s, SpaceWar.Death die, float age)
    {
        int seed = s.Index * 31 + 7, many = 4 + (int)(die.Burn * 1.6f); float len = s.Kind.Length, r = FireWide(len) * 1.15f * s.Flight.Scale;
        for (int k = 0; k < many; k++)
        {
            float lit = age - die.Burn * 0.85f * MathF.Pow(k / (float)many, 0.8f); if (lit < 0) continue; float z = (((k * 0.618f + H(seed, 3)) % 1) - 0.5f) * 0.86f * len; var local = s.Kind.Strike(z, new Vector3(H(seed, k) - 0.5f, 0.6f, 0.1f), true); var p = s.World(local);
            float own = H(seed, k + 20); Burning(p, r * Mathf.Lerp(0.7f + 0.6f * own, 0.35f + 0.6f * own * own, Giant(len)), lit + 0.2f, seed + k, 1); /* on a giant most of them are small */ if (lit < 0.5f) { float w = r * 3.2f; float heat = Curve(lit, [0, 0.12f, 0.5f], [1.9f, 1.3f, 0.3f]); Bursts.Ball(p + Vector3.Up * r * 0.5f, w * Curve(lit, [0, 0.15f, 0.5f], [0.3f, 0.7f, 0.9f]), Ash, 1 - lit / 0.5f, heat, H(seed, k + 40), lit, lit); if (Parts.FireLight) Field.Light(p, FireLight * 12 * (1 - lit / 0.5f), w * 4); Sparks(p, Vector3.Up, w, lit, seed + k * 9, 14, 0.9f); }
        }
        Pods(s, die, age); Running(s, die, die.At + age);
    }

    /// <summary>How wide the blasts are that run along a big hull before the great one.</summary>
    static float RunWide(SpaceShips.Kind k) => k.Length > 1000 ? Math.Clamp(k.Length * 0.19f, 270, 540) : k.Length * 0.24f;
    /// <summary>The blasts that run along a hull in its last two seconds, each a little bigger than the one before (order 91); on a Rake they break the joints between its two hulls, one after the other.</summary>
    void Running(SpaceShip s, SpaceWar.Death die, float t)
    {
        for (int j = 0; j < die.Runs.Length; j++) { var (before, local) = die.Runs[j]; float from = die.Bursts - before, age = t - from; if (age is < 0 or > 6) continue; Blast(Spot(s, local, from)(age), s.Flight.Pose(Math.Min(t, die.Bursts)).Basis.Z.Normalized(), RunWide(s.Kind) * s.Flight.Scale * (0.75f + 0.12f * j), age, 5, s.Index * 71 + 37 + j * 19, true); }
    }

    /// <summary>Escape pods: each pops out sideways, lights its small motor and flies away with a lamp in its side's colour.</summary>
    void Pods(SpaceShip s, SpaceWar.Death die, float age)
    {
        const float Lasts = 12; int seed = s.Index * 53 + 11; if (age > die.Burn + Lasts) return; var lamp = s.You ? SpaceLook.You : SpaceLook.Foe;
        for (int k = 0; k < die.Pods; k++)
        {
            float leaves = die.Burn * (0.25f + 0.6f * k / Math.Max(1, die.Pods - 1)), old = age - leaves; if (old < 0 || old > Lasts) continue; int side = k % 2 == 0 ? 1 : -1; var then = s.Flight.Pose(die.At + leaves); var from = then * new Vector3(side * s.Kind.Size.X * 0.42f, 0, (H(seed, k) - 0.5f) * 0.6f * s.Kind.Length);
            var d = (then.Basis * new Vector3(side, 0.10f + 0.2f * H(seed, k + 5), (H(seed, k + 9) - 0.5f) * 1.2f)).Normalized(); float far = 40 * Math.Min(old, 0.8f) + Math.Max(0, old - 0.8f) * 85; var p = from + d * far + s.Flight.Speed(die.At - 0.1f) * old * 0.8f; float fade = Math.Clamp((Lasts - old) / 3, 0, 1);
            Fx.Streak(p - d * 9, p + d * 9, 3.6f, 3.0f, new Vector3(1.5f, 1.5f, 1.45f) * fade); if (old > 0.8f) { Fx.Flame(p - d * 8, p - d * 46, 5, SpaceLook.Engine * 1.4f * fade, H(seed, k + 13)); Fx.Glow(p - d * 9, 13, SpaceLook.Engine * fade, 0.8f, 0); }
            if (Frac(old * 1.3f + k * 0.3f) < 0.35f) Fx.Glow(p, 26, lamp * 1.1f * fade, 1.2f, 0);
        }
    }

    /// <summary>Where one half of a broken ship is: both keep the ship's way, drift apart, turn slowly and sink into the gas, where they stay (check L19). 0: the bow, 1: the stern.</summary>
    Transform3D HalfAt(SpaceShip s, SpaceWar.Death die, int half, float t)
    {
        float age = Math.Max(0, t - die.Bursts), len = s.Kind.Length, h = half == 0 ? -1 : 1, size = die.Aside ? s.Kind.Size.X : len, mid = (die.Cut + h * size * 0.5f) * 0.5f; int seed = s.Index * 19 + half; var at = s.Flight.Pose(t); var b = s.Flight.Pose(die.Bursts).Basis;
        float apart = (die.Aside ? len * 0.10f : len * 0.17f) * (1 - MathF.Exp(-age / 2.2f)) + len * 0.05f * (1 - MathF.Exp(-age / 14)), turn = 1 - MathF.Exp(-age / 9), sink = Soft(2, 30, age), pitch = -h * (0.16f + 0.16f * H(seed, 1)) * turn; var own = Basis.FromEuler(new Vector3(die.Aside ? 0.5f * pitch : pitch, (H(seed, 2) - 0.5f) * 1.1f * turn, (H(seed, 3) - 0.5f) * 1.3f * turn + (die.Aside ? 1.6f * pitch : 0)));
        float slip = (H(seed, 4) - 0.5f) * len * 0.12f * turn; var middle = at.Origin + b * (die.Aside ? new Vector3(mid + h * apart, 0, slip) : new Vector3(slip, 0, mid + h * apart)); middle.Y += (SpaceLook.GasY + s.Kind.Size.Y * 0.05f) * sink; return new Transform3D(b * own, middle - b * own * (die.Aside ? new Vector3(mid, 0, 0) : new Vector3(0, 0, mid)));
    }

    /// <summary>The burst that breaks a ship in two, and its halves (checks L16, L18 to L20).</summary>
    void Wreck(Wreckage w, float t)
    {
        var s = w.S; var die = _war.Dies[s.Index]; if (die != null && w.Torn == null && t >= die.At && Tears(s.Kind, die)) Stumps(s.Kind, die.Cut); bool dead = die != null && t >= die.At; if (dead != w.Dead) { w.Dead = dead; foreach (var m in new[] { s.Hull, s.Lit, w.Hull[0], w.Hull[1], w.Lit[0], w.Lit[1] }) m.Put("grey_as", dead ? NoSide : GreyAs(s.You)); foreach (var m in new[] { s.Hull, w.Hull[0], w.Hull[1] }) m.Put("stands_lit", dead ? 0 : Lighter(s.Kind)); } /* in the order view a wreck is nobody's any more */ float age = die == null ? -1 : t - die.Bursts; w.Half[0].Visible = w.Half[1].Visible = age >= 0; if (age < 0) return; Drags(s, die.Bursts, t, Math.Max(s.Least, _war.Shown(s.Index, s.Flight.Dead - 0.01f))); if (w.Cut != die.Cut) { w.Cut = die.Cut; foreach (var m in w.Hull.Concat(w.Lit)) { m.Put("cut", die.Cut / SpaceLook.Unit); m.Put("cut_aside", die.Aside ? 1f : 0f); } } float len = s.Kind.Length, wide = die.Wide * s.Flight.Scale; int seed = s.Index * 71 + 29;
        bool torn = Tear(w, die), big = len > 1000; var (left, right) = torn ? SpaceStump.Span(s.Kind, die.Cut) : (0, 0); int fires = !torn ? 3 : big ? 5 : 4; float cools = big ? 9 : torn ? 6 : 3.5f; int scars = Scars(s, die.Bursts); for (int k = 0; k < scars; k++) _scarHeat[k].X *= MathF.Exp(-age / 2.6f);
        for (int h = 0; h < 2; h++)
        {
            var at = HalfAt(s, die, h, t); w.Half[h].Transform = at; var m = w.Hull[h]; float side = h == 0 ? -1 : 1, embers = Soft(170, 60, age); /* they stay in the break for two minutes, with a faint glow over them */ if (torn && embers > 0 && age > 1) Fx.Glow(at * new Vector3((left + right) * 0.5f, 0, die.Cut + side * SpaceStump.Deep(s.Kind, die.Cut) * 0.3f), s.Kind.Size.X * 0.55f * s.Flight.Scale, FireLight * (0.16f * embers * (0.85f + 0.15f * MathF.Sin(t * 1.7f + seed + h))), 0.6f, 20); m.Put("glow_edge", Math.Max(0.7f * MathF.Exp(-age / cools) * Soft(cools * 3.2f, cools * 1.8f, age), 0.34f * embers)); m.Put("burnt", 0.6f + 0.25f * Soft(0, 4, age)); m.Put("bare", Soft(cools * 0.8f, cools * 3, age)); m.Put("cold", Soft(cools * 0.6f, cools * 0.6f + 14, age)); m.Put("scars", _scars); m.Put("scar_heat", _scarHeat); m.Put("scar_n", scars);
            for (int k = 0; k < fires; k++) // fires in the break; on the biggest ships they last half a minute
            {
                float strong = big ? Math.Clamp(1 - (age - 9 - 15 * H(seed + h, k)) / 8, 0, 1) : Math.Clamp(1 - (age - 4 - 5 * H(seed + h, k)) / 5, 0, 1); if (strong <= 0) continue;
                var spot = die.Aside ? new Vector3(die.Cut + side * (12 + 10 * k), (H(seed + h, k + 9) - 0.3f) * s.Kind.Size.Y * 0.4f, (H(seed + h, k + 5) - 0.5f) * len * 0.6f) : new Vector3(torn ? Mathf.Lerp(left, right, 0.12f + 0.76f * H(seed + h, k + 5)) : (H(seed + h, k + 5) - 0.5f) * s.Kind.Size.X * 0.7f, (H(seed + h, k + 9) - 0.3f) * s.Kind.Size.Y * 0.4f, die.Cut + side * (torn ? SpaceStump.Deep(s.Kind, die.Cut) * (0.1f + 0.35f * H(seed + h, k + 13)) : len * (0.03f + 0.05f * k)));
                Burning(at * spot, FireWide(len) * (big ? 0.75f + 0.5f * H(seed + h, k + 17) : 1.2f) * s.Flight.Scale, age + 1, seed + h * 7 + k, strong);
            }
        }
        if (torn || die.Aside) Litter(s, die, t, age, seed); Running(s, die, t);
        Pods(s, die, die.Burn + age); var mid = s.Flight.Pose(die.Bursts) * (die.Aside ? new Vector3(die.Cut, 0, 0) : new Vector3(0, 0, die.Cut)) + s.Flight.Speed(die.At - 0.1f) * (1.2f * (1 - MathF.Exp(-age / 1.2f))); Blast(mid, s.Flight.Pose(die.Bursts).Basis.Z.Normalized(), wide, age, die.Closes, seed);
    }

    static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, float), System.Threading.Tasks.Task<SpaceStump.Made[]>> _stumps = new();
    /// <summary>The torn ends of a hull are worked out beside the game while the ship burns, and hung on its halves. Not on the smallest ships, and not on the Rake, which breaks between its two hulls.</summary>
    static bool Tears(SpaceShips.Kind k, SpaceWar.Death die) => k.Length > 350 && !die.Aside;
    bool Tear(Wreckage w, SpaceWar.Death die)
    {
        var k = w.S.Kind; if (!Tears(k, die)) return false; if (w.Torn != null) return true; w.Torn = Stumps(k, die.Cut); var made = w.Torn.Result; float deep = SpaceStump.Deep(k, die.Cut) / SpaceLook.Unit;
        for (int h = 0; h < 2; h++) { w.Hull[h].Put("cut_deep", deep); if (made[h].Ix.Length == 0) continue; w.Stump[h] = new MeshInstance3D { Mesh = made[h].Mesh(), MaterialOverride = w.Hull[h] }; w.Half[h].AddChild(w.Stump[h]); }
        return true;
    }
    static System.Threading.Tasks.Task<SpaceStump.Made[]> Stumps(SpaceShips.Kind k, float cut) => _stumps.GetOrAdd((k.Name, cut), _ => System.Threading.Tasks.Task.Run(() => SpaceStump.Of(k, cut)));

    /// <summary>What drifts out of the gap: plates of the hull, slow, tumbling, dark, glowing at the edge at first; they thin out within the minute.</summary>
    void Litter(SpaceShip s, SpaceWar.Death die, float t, float age, int seed)
    {
        float len = s.Kind.Length, deep = SpaceStump.Deep(s.Kind, die.Cut), seen = Math.Clamp(Across / 6000, 1, 1.4f); int many = len > 2000 ? 26 : len > 1000 ? 18 : 9, stay = many / 2; /* half of them stay for the whole battle (order 142): one sees that something broke here */ Transform3D[] half = [HalfAt(s, die, 0, t), HalfAt(s, die, 1, t)]; var (left, right) = SpaceStump.Span(s.Kind, die.Aside ? 0 : die.Cut);
        for (int i = 0; i < many; i++)
        {
            bool stays = i < stay; float life = stays ? 1e9f : 28 + 30 * H(seed, i + 510); if (age > life) continue; int h = i % 2; float side = h == 0 ? 1 : -1; var from = new Vector3(Mathf.Lerp(left, right, 0.1f + 0.8f * H(seed, i + 520)), (H(seed, i + 530) - 0.4f) * s.Kind.Size.Y * 0.6f, die.Cut + side * deep * 0.2f); if (die.Aside) from = new Vector3(from.Z, from.Y, (H(seed, i + 520) - 0.5f) * len * 0.7f);
            var d = new Vector3((H(seed, i + 540) - 0.5f) * 1.4f, 0.10f + 0.5f * H(seed, i + 550), side * (0.25f + 0.9f * H(seed, i + 560))); if (die.Aside) d = new Vector3(d.Z, d.Y, d.X); float far = deep * (0.9f * (1 - MathF.Exp(-age / 1.6f)) + (stays ? 1.3f * (1 - MathF.Exp(-age / 30)) : 0.045f * age)) * (0.5f + 1.1f * H(seed, i + 570)), size = deep * (0.05f + 0.16f * H(seed, i + 580) * H(seed, i + 590)) * seen * s.Flight.Scale, turn = H(seed, i + 600) * 6 + age * (0.15f + 0.7f * H(seed, i + 610));
            var axis = HV(seed, i + 620).Normalized(); var x = new Vector3(axis.Y, -axis.X, 0).Normalized().Rotated(axis, turn); var y = axis.Cross(x).Rotated(x, 0.9f); var steel = H(seed, i + 640) < 0.5f ? new Vector3(0.070f, 0.068f, 0.062f) : new Vector3(s.Kind.Mean.R, s.Kind.Mean.G, s.Kind.Mean.B) * 0.8f;
            Fx.Plate(half[h] * (from + d * far), x * size, y * size * (0.4f + 0.5f * H(seed, i + 630)), steel, Math.Min(1, (life - age) * 0.25f), H(seed, i + 650), 0.9f * MathF.Exp(-age / 5));
        }
    }

    const float Stays = 0.30f; // how much of a great burst's light is left on gas, stone and hulls once its flash is out
    /// <summary>One great burst: white, then cream and yellow in its folds, then black smoke that thins out. along: the ship's length runs that way, and so does the fire at first.</summary>
    public void Blast(Vector3 mid, Vector3 along, float wide, float age, float closes, int seed, bool part = false)
    {
        float r = wide * 0.5f, slow = wide > 1300 ? 1.35f : part ? 0.45f : 1; bool great = wide > 1300; var side = along.Cross(Vector3.Up).Normalized();
        if (age < 9 * slow)
        {
            float grow = Curve(age / slow, [0, 0.08f, 0.3f, 0.8f, 3, 9], [0.22f, 0.50f, 0.82f, 1.0f, 1.12f, 1.3f]); int Many = part ? 6 : great ? 16 : 18, Heart = part ? 2 : 4; /* the greatest cover half the picture: fewer rounds, or the graphics chip pays four times over for what lies behind the first ones */ // four great balls in the middle that stay hot longest, and the rest thrown out around them
            for (int i = 0; i < Many; i++)
            {
                bool heart = i < Heart; float late = i == 0 ? 0 : 0.22f * H(seed, i), a = age / slow - late; if (a < 0) continue; float ring = i == 0 ? 0 : heart ? 0.30f : (great ? 0.40f : 0.50f) + 0.40f * H(seed, i + 30), w = i * 2.4f + H(seed, 9) * 6, big = great ? i == 0 ? 0.54f : heart ? 0.39f : 0.24f + 0.17f * H(seed, i + 60) : i == 0 ? 0.62f : heart ? 0.46f : 0.27f + 0.20f * H(seed, i + 60);
                var o = along * MathF.Cos(w) * ring * 1.05f + side * MathF.Sin(w) * ring * 0.80f + Vector3.Up * (H(seed, i + 90) - 0.40f) * 0.75f * ring; float heat = heart ? Curve(a, [0, 0.12f, 0.6f, 1.4f, 2.4f, 3.6f], [2.4f, 2.1f, 1.6f, 1.05f, 0.60f, 0]) : Curve(a, [0, 0.10f, 0.4f, 0.9f, 1.8f, 2.6f], [2.1f, 1.7f, 1.15f, 0.72f, 0.36f, 0]) * (0.75f + 0.45f * H(seed, i + 75));
                float ends = 5.2f + 3.4f * H(seed, i + 120), left = 1 - Soft(1.6f, ends, a); if (left <= 0) continue; var drift = o * r * 0.16f * a / (1 + a * 0.4f) + Vector3.Up * r * 0.03f * a;
                Bursts.Ball(mid + o * r * grow + drift, r * big * (0.55f + 0.45f * grow) * (1 + 0.06f * a), Soot.Lerp(Ash, Soft(1, 6, a)), left * Math.Min(1, 0.4f + a * 6), heat, H(seed, i + 150), Curve(a, [0, 0.5f, 2.5f, 8], great ? [0, 0.10f, 0.40f, 0.95f] : [0, 0.10f, 0.30f, 0.85f]), a * 0.06f + i);
            }
        }
        bool small = wide < 350; // a small ship: hardly any halo, or it hangs there like a lamp in fog; the gas under it takes the light instead
        float white = Curve(age, [0, 0.10f, 0.5f, 1.0f], [1, 0.9f, 0.35f, 0]); if (white > 0) Fx.Glow(mid, r * 0.95f, new Vector3(1.5f, 1.25f, 0.85f) * white, 0.8f, r * 0.4f); float whites = small || great || part ? 0.14f : 0.22f; /* a whole ship of middling size is small from where one plays: a little longer, or one misses it */ if (age < whites) Fx.Glow(mid, wide * (small ? 0.62f : 1.5f), new Vector3(3.2f, 2.8f, 2.1f) * (1 - age / whites), 1.2f, r);
        float light = age < 0.06f ? 1 : MathF.Pow(Math.Max(0, 1 - age / 1.9f), 1.8f);
        if (great && age < 0.6f) // the biggest ships: for a moment every ship and stone within three kilometres stands in their light (order 91)
        { float k = age < 0.10f ? 1 : MathF.Pow(1 - (age - 0.10f) / 0.5f, 1.5f), all = Math.Clamp(wide * 1.25f, 2200, 3000); if (Parts.FireLight) Field.Light(mid, FlashLight * 20 * k, all); Lamp(mid + Vector3.Up * r * 0.5f, FlashLight, 90 * k, all * FieldReach); }
        // the glow over everything is only the flash: for two seconds it lay as a grey veil over half the picture, black space grey, the fire pale before it.
        // What the burst lights (gas, stone, hulls) stays lit longer, but then by the fire: warmer and much weaker, or the gas is a sheet of chalk and the stone plaster until it is over
        if (light > 0.003f) { float flash = age < 0.06f ? 1 : MathF.Pow(Math.Max(0, 1 - (age - 0.06f) / 0.34f), 2); if (!small && flash > 0.003f) { Fx.Glow(mid, wide * 1.7f, FlashLight * (0.25f * flash), 0.1f, r); Fx.Glow(mid, wide * 1.05f, FlashLight * (0.60f * flash), 0.1f, r); } /* two, so that it is a glare that falls off: one wide one was a grey disc with a rim on black */ float falls = small ? light : Math.Max(flash, Stays * light); var by = small ? FireLit : FlashLight.Lerp(FireLit, 0.6f * Soft(0.10f, 0.45f, age)); if (Parts.FireLight) Field.Light(mid, small ? FireLight * 62 * falls : by * (34 * falls), small ? wide * 1.35f + 180 : wide * 1.5f); Lamp(mid + Vector3.Up * r * 0.8f, by, 66 * falls, (small ? wide * 1.35f + 180 : wide * 1.5f) * FieldReach); }
        // the hole in the gas: torn open at once, with hardly a rim (a bright one is a ring that runs out of an explosion, which we do not want), and closed again after its own time
        float open = Curve(age, [0, 0.25f, closes * 0.45f, closes], [0.2f, 1, 0.8f, 0]); // of four holes that run into one another, so that no clean ring is drawn
        for (int i = 0; i < (part ? 1 : 4) && open > 0; i++) { float a = i * 1.7f + H(seed, 300) * 6, far = i == 0 ? 0 : wide * (0.20f + 0.18f * H(seed, i + 310)); Field.Hole(mid + (along * MathF.Cos(a) + side * MathF.Sin(a)) * far, wide * (i == 0 ? 0.70f : 0.34f + 0.26f * H(seed, i + 320)) * Curve(age, [0, 0.5f, closes], [0.3f, 1, 1.12f]), open * (i == 0 ? 0.9f : 0.6f), i == 0 ? 0 : Curve(age, [0, 0.4f, closes * 0.3f, closes * 0.8f], [0, 0.14f, 0.12f, 0])); }
        Sparks(mid, Vector3.Up, wide * 0.55f, age * (part ? 0.8f : 0.55f), seed, part ? 30 : 110, 1);
        if (age < 7.5f && !part) for (int i = 0; i < 12; i++) // burning pieces on trails of black smoke
        {
            float turn = i * 2.4f + 1.7f * H(seed, i + 210); var d = (along * MathF.Cos(turn) + side * MathF.Sin(turn) + Vector3.Up * (0.1f + 0.7f * H(seed, i + 200))).Normalized(); float v = wide * (0.12f + 0.50f * H(seed, i + 220) * H(seed, i + 230)), burns = 2.2f + 2.6f * H(seed, i + 240); Vector3 At(float a) => mid + d * (r * 0.25f + v * (1 - MathF.Exp(-a * 0.55f)) / 0.55f) - Vector3.Up * a * a * 2.2f;
            for (int k = 0; k < 7; k++) { float then = (MathF.Floor(age / 0.22f) - k) * 0.22f; if (then < 0) break; float old = age - then, x = old / 1.7f; if (x >= 1 || then > burns) continue; Bursts.Ball(At(then), wide * (0.018f + 0.030f * x), Soot, 0.8f * (1 - x) * Math.Clamp((burns - then) + 0.3f, 0, 1), 0.7f * Math.Max(0, 1 - old * 3) * Math.Max(0, 1 - then / burns), H(seed + i, (int)(then * 10)), 0.15f + 0.5f * x, i); }
            if (age < burns) { var p = At(age); float big = Math.Clamp(wide * 0.012f, 1.6f, 5) * (0.5f + H(seed, i + 260)); Fx.Streak(p - d * big * 1.6f, p + d * big * 1.8f, big, big * 0.5f, new Vector3(5.5f, 4.2f, 2.2f) * (1 - age / burns) * (0.6f + 0.4f * MathF.Sin(age * 17 + i * 2))); Fx.Glow(p, wide * 0.03f, new Vector3(1.4f, 1.05f, 0.5f) * (1 - age / burns), 1, 10); }
        }
    }
}
