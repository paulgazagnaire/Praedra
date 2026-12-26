using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The fight of a battle log, made ready for the eye: from which barrel every shell leaves, which spot of which hull it strikes, what a ship looks like after it. All of it comes from the log's events
/// (fire, land, shield, destroyed); nothing here hits, hurts or kills. Nothing remembers the picture before: SpaceScene.War.cs draws any moment from these lists.
/// Places in metres, moments in seconds of the battle's clock.
/// </summary>
public sealed partial class SpaceWar
{
    /// <summary>One shell or one slug on its way. Strikes: it ends at To; if not, To is where it passes and it flies on until Ends. Local: the spot on the hull it strikes, in the ship's own axes. Deep: it hits a ship in the gas that the Hand does not see. Off: the way it glances off. Stone: the great rock it ends at after it has missed (at the moment Ends), or that the rules let it strike; -1: none.</summary>
    public readonly record struct Round(Vector3 From, Vector3 To, Vector3 Local, float Leaves, float Lands, float Ends, bool Strikes, int Seed, bool Deep = false, Vector3 Off = default, int Stone = -1);
    /// <summary>One turn of a turret with its shells. Muzzle: the end of its barrels in the ship's own axes. Until: when nothing of it is left to see. Size: how big its gun is (SpaceGuns.Gun).</summary>
    public sealed record Turn(SpaceLog.Shot Shot, Vector3 Muzzle, Vector3 Way, Round[] Rounds, float Until) { internal Burst Stream { get; init; } public float Size { get; init; } = 1; }
    /// <summary>A spot where a heavy shell tore a hull open.</summary>
    public readonly record struct Wound(float At, Vector3 Local, float Wide);

    public const float ShellSpeed = 1100, ShellLong = 170, FliesOn = 2; // checks G4, G8

    public readonly List<Turn> Turns = new();
    /// <summary>By ship: its wounds in the order they came; the moment its hull fell below two thirds, below one third, below a quarter and below a sixth; how it dies.</summary>
    readonly (int Had, float Open, List<(Vector3 At, float Open)> Holes)[] _holes;
    public readonly List<Wound>[] Wounds; public readonly float[] Hurt, Broken, Leaking, Worse, Lost; public readonly Vector3[][] Fires; public readonly Death[] Dies;
    /// <summary>Which of its four fires is the great one, where most of its hull was shot away until it broke, and the place on the deck above it where it comes out.</summary>
    public readonly (int Of, Vector3 Deck)[] Great;
    /// <summary>By ship: when the Hand began to see it and when it lost it.</summary>
    public readonly List<(float From, float To)>[] Sight;
    /// <summary>One swing of a turret: when it begins, how long it takes, the way it points then (on the field; zero = back to where it rests) and when it fires (check G1).</summary>
    public readonly record struct Swing(float At, float Takes, Vector3 Way, float Fires);
    readonly List<Swing>[][] _swings; readonly Dictionary<string, int>[] _guns;
    float _longest = 1;

    /// <summary>How a ship dies, by its size (the table under check L20): how long fires run along it, how many pods leave, how wide the burst is, in how many seconds the hole in the gas closes. Cut: where it breaks, metres astern of its middle; or, when it breaks lengthwise (Aside), metres to starboard.</summary>
    public sealed record Death(float At, float Burn, int Pods, float Wide, float Closes, float Cut, bool Aside = false)
    {
        public float Bursts => At + Burn;
        /// <summary>A ship of more than half a kilometre, and a Rake, does not go in one blast (order 91): in its last two seconds smaller ones run along the hull, from where it was hit last to where it breaks. How long before the great one, and where on the ship.</summary>
        public (float Before, Vector3 Local)[] Runs { get; init; } = [];
    }
    /// <summary>The smaller blasts of a big ship's death: five for an Edict, four for a Barricade, three for an Ark or a Mandate, two for a Homeward. A Rake: three, from the bow aft, at the joints between its two hulls.</summary>
    static (float, Vector3)[] Running(SpaceShips.Kind k, float last, float cut, int seed, bool aside)
    {
        float l = k.Length; if (aside) return Enumerable.Range(0, 3).Select(j => (1.7f - 0.6f * j + 0.2f * H(seed, j + 60), new Vector3(cut, k.Size.Y * (0.05f + 0.2f * H(seed, j + 70)), l * (-0.27f + 0.26f * j)))).ToArray(); if (l < 600) return []; int many = l > 2000 ? 5 : l > 1500 ? 4 : l > 800 ? 3 : 2; if (Math.Abs(last - cut) < l * 0.22f) last = cut + (last >= cut ? 1 : -1) * l * 0.36f; last = Math.Clamp(last, -l * 0.42f, l * 0.42f);
        return Enumerable.Range(0, many).Select(j => (2.1f - 1.9f * (j + 0.35f * H(seed, j + 60)) / many, new Vector3((H(seed, j + 70) - 0.5f) * k.Size.X * 0.42f, k.Size.Y * 0.16f, Mathf.Lerp(last, cut, j / (float)many)))).ToArray();
    }
    readonly SpaceFlight[] _f; readonly SpaceShips.Kind[] _k; readonly IReadOnlyList<SpaceLog.Ship> _ships; readonly SpaceLog.Circle[] _gas;

    /// <summary>The marks that shells have left on the great rocks, in the order they were found; each counts from its own moment on.</summary>
    public readonly List<SpaceScars.Scar> Scars = new(); readonly SpaceScars _stones;

    public SpaceWar(SpaceLog log, SpaceFlight[] flights, SpaceShips.Kind[] kinds, SpaceScars stones = null)
    {
        _stones = stones; _rate = log.SlugRate; _f = flights; _k = kinds; _ships = log.Units; _many = log.Ships.Length; _gas = log.Gas.SelectMany(g => g).ToArray(); int n = kinds.Length; _holes = new (int, float, List<(Vector3, float)>)[n]; _burntAt = new (int, float, List<(Vector3, float)>)[n]; Wounds = Enumerable.Range(0, n).Select(_ => new List<Wound>()).ToArray(); Hurt = new float[n]; Broken = new float[n]; Leaking = new float[n]; Worse = new float[n]; _worse = new bool[n]; _leaks = new List<Leak>[n]; _leaked = new int[n]; Lost = new float[n]; Fires = new Vector3[n][]; Great = new (int, Vector3)[n]; Dies = new Death[n]; _judged = new int[n]; _burnt = new (int, int, float, float, bool)[n]; Sight = new List<(float, float)>[n];
        _guns = Enumerable.Range(0, n).Select(i => Guns(log.Units[i], kinds[i])).ToArray(); _swings = kinds.Select(k => k.Turrets.Select(_ => new List<Swing>()).ToArray()).ToArray();
        foreach (var s in log.Shots.Concat(log.WingShots.Where(s => !Craft(s.From))).OrderBy(s => s.Fired)) { Turns.Add(Make(s)); Tear(Turns[^1]); } Wings(log);
        foreach (var turn in Turns) Swings(turn);
        for (int i = 0; i < _many; i++) Judge(log, i);
        _shots = log.Shots.Count; _wingTurns = log.WingShots.Count; _aimed = log.Aims.Count; _died = log.Deaths.Count;
    }

    static float H(int a, int b = 0) => SpaceScene.H(a, b);

    // ---------------------------------------------------------------- a battle that is being fought

    readonly List<int> _open = new(); readonly Dictionary<(int, string), Swing> _aims = new(); int _shots, _wingTurns, _aimed, _died; readonly int[] _judged;

    /// <summary>The log has grown by a tick. Shells in the air are laid out anew: where they will strike is a guess until they do.</summary>
    public void Grow(SpaceLog log)
    {
        float now = log.Last * log.Tick;
        for (; _aimed < log.Aims.Count; _aimed++)
        {
            var (at, ship, mount, target) = log.Aims[_aimed]; if (!_guns[ship].TryGetValue(mount ?? "", out int g)) continue; var way = _f[target].Place(at) - _f[ship].Pose(at) * _k[ship].Turrets[g].Pivot; way.Y = 0; float takes = _k[ship].Turrets[g].Kind == "ciws" ? 0.5f : 1.5f;
            if (_bursts.TryGetValue((ship, g), out var fires) && fires[^1].Target != target) Cut(fires[^1], at); Unaim(ship, mount, g); var swing = _aims[(ship, mount)] = new Swing(at, Math.Clamp(takes - 0.1f, 0.15f, 1.35f), way.Normalized(), at + takes); _swings[ship][g].Add(swing);
        }
        void Turned(SpaceLog.Shot s) { if (s.From >= 0 && _guns[s.From].TryGetValue(s.Mount ?? "", out int g)) Unaim(s.From, s.Mount, g); Turns.Add(Make(s)); _open.Add(Turns.Count - 1); Swings(Turns[^1]); }
        for (; _shots < log.Shots.Count; _shots++) Turned(log.Shots[_shots]); for (; _wingTurns < log.WingShots.Count; _wingTurns++) if (!Craft(log.WingShots[_wingTurns].From)) Turned(log.WingShots[_wingTurns]); Wings(log);
        for (int i = _open.Count - 1; i >= 0; i--)
        {
            int k = _open[i]; var turn = Turns[k] = Make(Turns[k].Shot, Turns[k], now); if (turn.Shot.End == SpaceLog.End.Flying || turn.Rounds.Any(r => r.Lands > now)) continue; _open.RemoveAt(i); Tear(turn);
        }
        for (; _died < log.Deaths.Count; _died++) _f[log.Deaths[_died].Ship].Die(log.Deaths[_died].At);
        for (int i = 0; i < _many; i++) Judge(log, i);
    }
    void Unaim(int ship, string mount, int g) { if (_aims.Remove((ship, mount), out var old)) _swings[ship][g].Remove(old); }

    void Tear(Turn turn)
    {
        var s = turn.Shot; if (Craft(s.At) || s.Gun != SpaceLog.Gun.Heavy || s.End != SpaceLog.End.Hull) return;
        for (int k = 0; k < turn.Rounds.Length; k++) if (s.Shells[k].Hit && !s.Glances(k)) Wounds[s.At].Add(new Wound(s.Lands, turn.Rounds[k].Local, SpaceScene.BurstWide(_k[s.At].Length) * SpaceScene.BurstOf(turn.Size)));
    }

    /// <summary>before: the same turn as it was laid out a tick ago. The spot on the hull stays: to find it costs far more than all the rest.</summary>
    Turn Make(SpaceLog.Shot s, Turn old = null, float now = -1)
    {
        if (s.Way is { } flies) return Straight(s, flies.From, flies.Speed, flies.Gone, old);
        var before = old?.Rounds;
        bool seen = s.From >= 0; var gun = Gun(s); var mount = gun.Pivot; var at = seen ? _f[s.From].Pose(s.Fired) : new Transform3D(Basis.Identity, s.Out); var foe = _f[s.At].Pose(s.Lands); int seed = s.N * 17 + 3;
        var aim = (s.Gun == SpaceLog.Gun.Heavy ? s.To : foe.Origin) - at * mount; aim.Y = 0; aim = aim.Normalized(); var muzzle = seen ? gun.Muzzle(gun.Turn(at.Basis.Transposed() * aim)) : Vector3.Zero;
        Round[] rounds; float until; Burst stream = null;
        if (s.Gun == SpaceLog.Gun.Ciws) { stream = old?.Stream ?? Begin(s); rounds = Slugs(s, gun, stream, before, now); until = rounds.Length == 0 ? s.Fired : rounds.Max(r => r.Ends) + 0.5f; }
        else
        {
            rounds = new Round[s.Shells.Length]; var side = aim.Cross(Vector3.Up) * (s.Gun == SpaceLog.Gun.Heavy ? gun.Apart : 0);
            for (int k = 0; k < rounds.Length; k++)
            {
                var q = s.Shells[k]; var from = at * muzzle + side * (k - (rounds.Length - 1) * 0.5f); bool rock = s.End == SpaceLog.End.Rock, told = rock || q.Hit && s.End is not (SpaceLog.End.Gone or SpaceLog.End.Missed), strikes = told && (rock || Known(s.At, s.Lands)); Vector3 local = default, to;
                if (rock) to = s.RockAt + side * (k - (rounds.Length - 1) * 0.5f);
                else if (told && Craft(s.At)) to = foe.Origin;
                else if (told) { var spot = new Vector3(0, 0, -q.Along * _k[s.At].Length); local = before != null && before[k].Local != default ? before[k].Local : _k[s.At].Strike(spot.Z, foe.Basis.Inverse() * (from - foe.Origin) - spot); to = foe * local; }
                else { float half = Body(s.At).Z * 0.5f, off = q.Miss != 0 ? q.Miss : (H(seed, k) < 0.5f ? -1 : 1) * 90; to = foe * new Vector3(0, 0, off > 0 ? -half - off : half - off); }
                rounds[k] = Ends(new Round(from, to, local, s.Fired, s.Lands, told ? s.Lands : s.Lands + FliesOn, strikes, seed + k * 7, told && !strikes && s.Gun == SpaceLog.Gun.Heavy && _gas.Any(g => g.At.DistanceTo(new Vector2(to.X, to.Z)) < g.R)), s, seen ? gun.Size : 1);
            }
            for (int k = 0; k < rounds.Length; k++) if (rounds[k].Strikes && s.Glances(k)) rounds[k] = rounds[k] with { Off = Thrown(foe.Basis, rounds[k]) };
            until = Math.Max(s.Lands + (s.Gun == SpaceLog.Gun.Heavy ? 6.5f : 3), rounds.Max(r => s.End == SpaceLog.End.Rock || r.Stone >= 0 ? r.Ends + RockLasts : 0));
        }
        _longest = Math.Max(_longest, until - s.Fired); return new Turn(s, muzzle, aim, rounds, until) { Stream = stream, Size = seen ? gun.Size : 1 };
    }

    /// <summary>One shell that belongs to nobody (order 162): on the field it is always at the place where the rules have it, wherever its target flies meanwhile. The rules stop it at the box of a hull; it flies the last metres on, the same way, to the hull that is drawn.</summary>
    Turn Straight(SpaceLog.Shot s, Vector3 from, Vector3 speed, float gone, Turn old)
    {
        bool seen = s.From >= 0, pulse = s.Gun == SpaceLog.Gun.Pulse; var gun = Gun(s); var at = seen ? _f[s.From].Pose(s.Fired) : new Transform3D(Basis.Identity, s.Out); var aim = speed.Normalized(); float fast = pulse ? 1e6f : speed.Length(); int seed = s.N * 17 + 3;
        var muzzle = seen ? gun.Muzzle(gun.Turn(at.Basis.Transposed() * aim)) : Vector3.Zero; from.Y = seen ? (at * muzzle).Y : 0; Round round;
        if (old?.Rounds[0] is { Strikes: true } done) round = done;
        else if (s.Met is not { } met)
        {
            // it goes down to the height of the ships until it is where the gunner aimed, and fades in its last second
            float passes = Math.Max(s.Fired + 0.1f, gone - 0.7f), far = fast * (passes - s.Fired), aimed = Math.Max(1, from.DistanceTo(s.To)); if (pulse) far = aimed;
            round = new Round(from, from + aim * far + Vector3.Up * (-from.Y * far / aimed), default, s.Fired, pulse ? s.Fired : passes, pulse ? s.Fired : gone, false, seed);
        }
        else if (s.End == SpaceLog.End.Rock) { round = Ends(new Round(from, met, default, s.Fired, s.Lands, s.Lands, true, seed), s, seen ? gun.Size : 1); }
        else if (Craft(s.At)) round = new Round(from, met with { Y = _f[s.At].Pose(s.Lands).Origin.Y }, default, s.Fired, s.Lands, s.Lands, Known(s.At, s.Lands), seed);
        else
        {
            var k = _k[s.At]; var foe = _f[s.At].Pose(s.Lands); var way = foe.Basis.Inverse() * aim; var into = foe.Basis.Inverse() * (met - foe.Origin); float z = Math.Clamp(Math.Abs(way.X) > 0.12f ? into.Z - way.Z * into.X / way.X : into.Z + way.Z * k.Length * 0.12f, -k.Length * 0.47f, k.Length * 0.47f);
            var local = k.Strike(z, -way); float on = Math.Max(0, (foe * local - met).Dot(aim)), lands = pulse ? s.Lands : s.Lands + on / fast; var to = met + aim * on; to.Y = (foe * local).Y; bool strikes = Known(s.At, s.Lands);
            round = new Round(from, to, local, s.Fired, lands, lands, strikes, seed, !strikes && !pulse && _gas.Any(g => g.At.DistanceTo(new Vector2(to.X, to.Z)) < g.R));
            if (strikes && s.Glances(0)) round = round with { Off = Thrown(foe.Basis, round) };
        }
        float until = Math.Max(round.Lands + (pulse ? 3 : 6.5f), s.End == SpaceLog.End.Rock || round.Stone >= 0 ? round.Ends + RockLasts : 0); _longest = Math.Max(_longest, until - s.Fired);
        return new Turn(s, muzzle, aim, [round], until) { Size = seen ? gun.Size : 1 };
    }

    /// <summary>The way a heavy shell flies on that the plates of an Edict throw off (order 112): away from the side it struck, flatter than it came, and upwards, so that one sees it leave the hull from above too.</summary>
    static Vector3 Thrown(Basis hull, Round r)
    {
        var d = (hull.Inverse() * (r.To - r.From)).Normalized(); bool flank = Math.Abs(d.X) > 0.4f * Math.Abs(d.Z); float away = 0.45f + 0.5f * H(r.Seed, 41), up = 0.20f + 0.35f * H(r.Seed, 42), slides = (flank ? d.Z : d.X) + (H(r.Seed, 43) < 0.5f ? -1 : 1) * (0.4f + 0.8f * H(r.Seed, 45));
        return hull * (flank ? new Vector3(-MathF.Sign(d.X) * away, up, slides) : new Vector3(slides, up, -MathF.Sign(d.Z) * away)).Normalized();
    }

    /// <summary>Where a heavy shell comes to its end on the stone that is drawn (order 142): one that misses flies on until a great rock stands in its way, and one that the rules let end at a rock's circle ends on the rock itself.
    /// Both leave a mark. The rules know nothing of it.</summary>
    Round Ends(Round r, SpaceLog.Shot s, float size)
    {
        if (_stones == null || s.Gun != SpaceLog.Gun.Heavy || s.End == SpaceLog.End.Flying || r.Deep || r.Strikes && s.End != SpaceLog.End.Rock) return r; var way = r.To - r.From; float far = way.Length(), speed = far / Math.Max(0.05f, r.Lands - r.Leaves); way /= far; bool rock = s.End == SpaceLog.End.Rock;
        const float Before = 80, Behind = 600; float past = rock ? far - Before : far, most = rock ? Before + Behind : speed * FliesOn; if (_stones.Meets(r.From + way * past, way, most) is not var (off, stone, face)) return r;
        // the camera looks down on the field: a shell that flies a little higher strikes the shoulder of the rock and not its flank, and one sees what it did
        var at = r.From + way * (past + off); foreach (float lift in Lifts) { var over = at + Vector3.Up * lift - r.From; float reach = over.Length(); over /= reach; if (_stones.Meets(r.From + over * past, over, reach - past + 250) is not var (on, same, looks) || same != stone || past + on > past + most) continue; way = over; at = r.From + way * (past + on); face = looks; break; }
        float ends = rock ? r.Lands : r.Leaves + (at - r.From).Length() / speed; r = r with { To = rock ? at : r.From + way * far, Ends = ends, Stone = stone }; SpaceScars.Add(Scars, ends, stone, at, face, way, ScarWide * _stones.Wider(stone) * MathF.Sqrt(size) * (0.75f + 0.5f * H(r.Seed, 7))); return r;
    }
    static readonly float[] Lifts = [150, 110, 70, 35];
    const float ScarWide = 68; public const float RockLasts = 9.5f;

    /// <summary>Whether the Hand sees what a shell does to a ship. If not (the ship is deep in the gas), the shell is gone where it lands: no fire and no smoke gives the place away. A heavy one leaves a dull glow in the gas (Deep).</summary>
    public bool Known(int ship, float t) => _ships[ship].Hand || _f[ship].Seen(Math.Min(t, _f[ship].Dead - 0.01f));

    /// <summary>Which turret of the model each turret of the log is: the one of the same name, or for the first four models, whose turrets have none, the nearest one. The log may have the whole set a few metres to one side, so both sets are laid over one another by their middles first.</summary>
    static Dictionary<string, int> Guns(SpaceLog.Ship ship, SpaceShips.Kind k)
    {
        var map = new Dictionary<string, int>(StringComparer.Ordinal); if (ship.Turrets.Count == 0 || k.Turrets.Length == 0) return map; if (k.Turrets.All(g => g.Id != null)) { for (int i = 0; i < k.Turrets.Length; i++) map[k.Turrets[i].Id] = i; return map; } Vector2 a = default, b = default; foreach (var t in ship.Turrets.Values) a += new Vector2(t.Across, -t.Along) / ship.Turrets.Count; foreach (var g in k.Turrets) b += new Vector2(g.At.X, g.At.Z) / k.Turrets.Length; if (ship.Turrets.Count != k.Turrets.Length) b = a;
        float middle = k.Turrets.Average(g => g.At.Y); foreach (var (id, t) in ship.Turrets.OrderBy(q => q.Key, StringComparer.Ordinal)) map[id] = Enumerable.Range(0, k.Turrets.Length).MinBy(i => (new Vector2(k.Turrets[i].At.X, k.Turrets[i].At.Z) - b - new Vector2(t.Across, -t.Along) + a).Length() + (k.Turrets[i].At.Y < middle == t.Belly ? 0 : 20) + (map.ContainsValue(i) ? 5 : 0));
        return map;
    }
    SpaceGuns.Gun Gun(SpaceLog.Shot s) => s.From < 0 ? new SpaceGuns.Gun("heavy", default, default, Vector3.Forward, 0, 180) : _guns[s.From].TryGetValue(s.Mount ?? "", out int g) ? _k[s.From].Turrets[g] : new SpaceGuns.Gun("heavy", default, new Vector3(0, _k[s.From].Size.Y * 0.4f, 0), Vector3.Forward, 24, 180);

    /// <summary>A turret begins to swing when the log says it aims, points at its target when it fires, stays there, and goes back to its rest when nothing follows for some seconds.</summary>
    void Swings(Turn turn)
    {
        var s = turn.Shot; if (s.From < 0 || !s.First || !_guns[s.From].TryGetValue(s.Mount ?? "", out int g)) return; if (turn.Stream != null) { SwingsTo(s, g, turn.Stream); return; } var l = _swings[s.From][g]; float last = l.Count > 0 ? l[^1].Fires : -99, begins = s.Turned >= 0 && s.Turned < s.Fired ? s.Turned : s.Fired - 1.5f;
        if (l.Count > 0) { if (begins - last > 8) l.Add(new Swing(last + 5, 2.5f, Vector3.Zero, last)); else begins = Math.Max(begins, last + 0.1f); }
        l.Add(new Swing(begins, Math.Clamp(s.Fired - begins - 0.1f, 0.15f, 1.35f), turn.Way, s.Fired));
    }

    /// <summary>How a turret stands at this moment: how far it has turned (radians) and how far its barrels have slid back (0 to 1).</summary>
    public (float Turn, float Kick) Stands(int ship, int gun, float t)
    {
        if (_bursts.TryGetValue((ship, gun), out var fires)) return (Follows(ship, gun, fires, t), 0); var l = _swings[ship][gun]; int lo = 0, hi = l.Count; while (lo < hi) { int m = (lo + hi) / 2; if (l[m].At <= t) lo = m + 1; else hi = m; } if (lo == 0) return (0, 0);
        var now = l[lo - 1]; var g = _k[ship].Turrets[gun]; var back = _f[ship].Pose(t).Basis.Transposed(); float Goal(Swing w) => w.Way == Vector3.Zero ? 0 : g.Turn(back * w.Way);
        float from = lo > 1 ? Goal(l[lo - 2]) : 0, turn = from + Mathf.AngleDifference(from, Goal(now)) * Mathf.SmoothStep(0, 1, Math.Clamp((t - now.At) / now.Takes, 0, 1)), since = t - (t >= now.Fires ? now.Fires : lo > 1 ? l[lo - 2].Fires : -99);
        return (turn, since < 0 || since > 0.8f ? 0 : since < 0.05f ? since / 0.05f : MathF.Pow(1 - (since - 0.05f) / 0.75f, 1.6f));
    }

    /// <summary>A hole that gas shoots out of: where it is on the hull, and which way it blows (both in the ship).</summary>
    public readonly record struct Leak(Vector3 Local, Vector3 Way, float From);
    readonly List<Leak>[] _leaks; readonly int[] _leaked; readonly bool[] _worse;
    /// <summary>Where a ship leaks, and since when. From the moment its hull is below a half: the two widest holes that shells have torn into it until then, a good way from one another; without two of them, the places that burn. Below a quarter the four widest blow, all at once.
    /// After that every heavy hit opens another one where it struck, but no two within Opens seconds, so that never more than four blow at full strength.</summary>
    public List<Leak> Leaks(int i)
    {
        const float Opens = 6; var k = _k[i]; Leak At(Vector3 q, int n, float from) => new(q, new Vector3(Math.Abs(q.X) < k.Size.X * 0.08f ? n % 2 == 0 ? 1 : -1 : Math.Sign(q.X), 0.42f, 1.7f * (H(i * 13 + n, 77) - 0.5f)).Normalized(), from);
        List<Vector3> Widest(float till, int most) { var at = new List<Vector3>(); foreach (var w in Wounds[i].Where(w => w.At <= till + 0.05f).OrderByDescending(w => w.Wide).ThenByDescending(w => w.At)) if (at.Count < most && at.All(q => Math.Abs(q.Z - w.Local.Z) > k.Length * 0.15f)) at.Add(w.Local); return at; }
        if (_leaks[i] is not { } l)
        {
            var at = Widest(Leaking[i], 2);
            foreach (var f in Fires[i] ?? []) if (at.Count < 2) at.Add(f); l = _leaks[i] = at.Select((q, n) => At(q, n, Leaking[i] + n * 0.2f)).ToList();
        }
        if (!_worse[i] && float.IsFinite(Worse[i])) { _worse[i] = true; foreach (var (q, n) in Widest(Worse[i], 4).Select((q, n) => (q, n))) { float from = Worse[i] + n * 0.2f; int at = l.Count; while (at > 0 && l[at - 1].From > from) at--; l.Insert(at, At(q, 7 + n, from)); } }
        for (; _leaked[i] < Wounds[i].Count; _leaked[i]++) { var w = Wounds[i][_leaked[i]]; if (w.At > Leaking[i] + 0.05f && (l.Count <= 4 && l[^1].From < Leaking[i] + 1 ? w.At > Leaking[i] + 2 : w.At > l[^1].From + Opens)) l.Add(At(w.Local, l.Count, w.At)); }
        return l;
    }
    /// <summary>How much of its plan (length times width) is torn open when so much of a hull is lost (order 141): nothing until a fifth, one or two patches at 60 of 100, four or five that run together at 30, a third of what one sees at 10.</summary>
    static float Open(float lost) => SpaceScene.Curve(lost, [0, 0.20f, 0.40f, 0.70f, 0.90f, 1], [0, 0, 0.10f, 0.28f, 0.44f, 0.52f]);
    /// <summary>The great wounds of a ship until now (order 141): at most five patches of its hull where all plates are gone, each with how much is open (square metres). A new one breaks open where most shells have struck so far, a good way from the others; what the hull loses after that goes to the patch next to the shell. So none ever moves or closes.</summary>
    public List<(Vector3 At, float Open)> Holes(int i, float t)
    {
        var all = Wounds[i]; var (had, open, holes) = _holes[i]; if (holes == null || had > 0 && all[had - 1].At > t) { had = 0; open = 0; holes = new(); }
        var k = _k[i]; float area = k.Length * k.Size.X, near = k.Length * 0.17f, dead = _f[i].Dead - 0.01f; Vector3 Bite(Vector3 q) => new(q.X * 0.62f, q.Y, q.Z);
        for (; had < all.Count && all[had].At <= t; had++)
        {
            float lost = 1 - Math.Clamp(_f[i].Hull(Math.Min(all[had].At + 0.1f, dead)), 0, 1), now = Open(lost) * area; if (now <= open) continue; int may = Math.Min(5, 1 + (int)((lost - 0.2f) / 0.14f)); // 34 of 100 lost: two, 62: four, 76: five
            if (holes.Count < may)
            {
                float most = 0; Vector3 at = default; for (int n = Math.Max(0, had - 60); n <= had; n++) { var q = all[n].Local; if (holes.Any(h => Math.Abs(h.At.Z - q.Z) < near && Math.Abs(h.At.X - Bite(q).X) < near)) continue; float sum = 0; for (int m = Math.Max(0, had - 60); m <= had; m++) if (all[m].Local.DistanceTo(q) < near * 0.6f) sum += all[m].Wide * all[m].Wide; if (sum > most) { most = sum; at = q; } }
                if (most > 0) { holes.Add((Bite(at), now - open)); open = now; continue; }
            }
            if (holes.Count == 0) continue; int to = 0; for (int h = 1; h < holes.Count; h++) if (holes[h].At.DistanceTo(Bite(all[had].Local)) < holes[to].At.DistanceTo(Bite(all[had].Local))) to = h; holes[to] = (holes[to].At, holes[to].Open + now - open); open = now;
        }
        _holes[i] = (had, open, holes); return holes;
    }

    readonly (int Had, float Left, List<(Vector3 At, float Lost)> Fields)[] _burntAt;
    /// <summary>Where a ship is burnt until now (Admiral 2026-12-26: between hurt and dying): at most five fields of soot, each with the part of the hull that was shot away there. Every shell that tears into the hull blackens the field nearest to it, or begins a new one a good way from the others. So a ship shows from its first wound on where it is hit and how badly, long before the plates go, and nothing it has suffered ever heals.</summary>
    public List<(Vector3 At, float Lost)> Burnt(int i, float t)
    {
        var all = Wounds[i]; var (had, left, fields) = _burntAt[i]; if (fields == null || had > 0 && all[had - 1].At > t) { had = 0; left = 1; fields = new(); }
        var k = _k[i]; float near = k.Length * 0.17f, dead = _f[i].Dead - 0.01f;
        while (had < all.Count && all[had].At <= t)
        {
            int to = had; while (to < all.Count && all[to].At <= t && all[to].At < all[had].At + 0.1f) to++; // one salvo lands together: what the hull lost is shared among its shells
            float hull = Math.Clamp(_f[i].Hull(Math.Min(all[had].At + 0.15f, dead)), 0, 1), each = Math.Max(0, left - hull) / (to - had); left = hull;
            for (; had < to; had++)
            {
                if (each <= 0) continue; var q = all[had].Local; int at = -1; for (int n = 0; n < fields.Count; n++) if (at < 0 || fields[n].At.DistanceTo(q) < fields[at].At.DistanceTo(q)) at = n;
                if (at < 0 || fields.Count < 5 && fields[at].At.DistanceTo(q) > near) fields.Add((q, each)); else { var (mid, lost) = fields[at]; fields[at] = (mid.Lerp(q, Math.Min(0.5f, each / (lost + each)) * (fields[at].At.DistanceTo(q) > near ? 0 : 1)), lost + each); }
            }
        }
        _burntAt[i] = (had, left, fields); return fields;
    }

    /// <summary>Seconds since a shell last tore into this ship.</summary>
    public float Quiet(int i, float t) { float last = float.NegativeInfinity; var w = Wounds[i]; for (int k = w.Count - 1; k >= 0 && k >= w.Count - 40; k--) if (w[k].At <= t) last = Math.Max(last, w[k].At); return t - last; }

    /// <summary>Seconds a dying ship burns before it breaks: Mandate and Jubilee are large, Rake and Warrant medium, Writ and Wasp small.</summary>
    public static float Burns(float length) => length > 1500 ? 20 : length > 600 ? 6 : length > 350 ? 3 : 1.5f;

    void Judge(SpaceLog log, int i)
    {
        var f = _f[i]; var k = _k[i]; float below(float part, float found) { if (found is > 0 and < float.PositiveInfinity) return found; for (int t = _judged[i]; t <= log.Last; t++) if (f.There(t * log.Tick) && f.Hull(t * log.Tick) < part) return t * log.Tick; return float.PositiveInfinity; }
        Hurt[i] = below(2 / 3f, Hurt[i]); Broken[i] = below(1 / 3f, Broken[i]); Leaking[i] = below(1 / 2f, Leaking[i]); Worse[i] = below(1 / 4f, Worse[i]); Lost[i] = below(1 / 6f, Lost[i]); int then = _judged[i]; _judged[i] = log.Last; int Till(float at) => Wounds[i].Count(w => w.At <= Math.Min(at, 1e6f) + 0.05f); bool breaks = float.IsFinite(Broken[i]); var key = (Till(Hurt[i]), breaks ? Till(Broken[i]) : 0, Hurt[i], Broken[i], Dies[i] == null && log.Deaths.Any(d => d.Ship == i)); if (Fires[i] != null && _burnt[i] == key) { Look(log, i, then + 1); return; } _burnt[i] = key;
        // it burns where it was hit: the smoke comes from the wound that took it below two thirds, the fires from that one and from another a good way off
        var by = Wounds[i].Where(w => w.At <= Math.Min(Hurt[i], 1e6f) + 0.05f).ToList(); var first = by.Count > 0 ? by[^1].Local : k.Strike(k.Length * 0.12f, Vector3.Right); var later = Wounds[i].Where(w => w.At <= Broken[i] + 0.05f && Math.Abs(w.Local.Z - first.Z) > k.Length * 0.18f).ToList();
        if (Fires[i] is { } old && !breaks) Fires[i] = [first, old[1], old[2], old[3]]; // the others only burn once it is below a third, and to find places on the hull costs a picture several milliseconds
        else
        {
            var second = later.Count > 0 ? later[^1].Local : k.Strike(first.Z > 0 ? first.Z - k.Length * 0.35f : first.Z + k.Length * 0.35f, first.X > 0 ? Vector3.Left : Vector3.Right);
            // where most of the hull was shot away so far it burns worst: a field of soot tells where that is, the shell next to its middle a spot that lies on the hull
            Vector3 deck(Vector3 p) => k.Above(p.X * 0.55f, Math.Clamp(p.Z, -k.Length * 0.40f, k.Length * 0.40f)); if (breaks) Great[i] = (0, deck(first));
            if (breaks && Burnt(i, Broken[i] + 0.05f) is { Count: > 0 } fields)
            {
                var worst = fields.MaxBy(b => b.Lost).At; var until = Wounds[i].Where(w => w.At <= Broken[i] + 0.05f).ToList(); var at = until.MinBy(w => w.Local.DistanceTo(worst)).Local; bool apart = Math.Abs(at.Z - first.Z) > k.Length * 0.18f; if (apart) second = at; else at = first;
                Great[i] = (apart ? 1 : 0, deck(at));
            }
            // two more places at the very end: the middles of the two longest stretches that do not burn yet
            float[] ends = [-k.Length * 0.46f, Math.Min(first.Z, second.Z), Math.Max(first.Z, second.Z), k.Length * 0.46f]; var free = Enumerable.Range(0, 3).OrderByDescending(q => ends[q + 1] - ends[q]).Take(2).Select(q => (ends[q] + ends[q + 1]) / 2).ToArray();
            Fires[i] = [first, second, k.Strike(free[0], first.X > 0 ? Vector3.Left : Vector3.Right), k.Strike(free[1], first.X > 0 ? Vector3.Right : Vector3.Left)];
        }
        if (Dies[i] == null) foreach (var d in log.Deaths) if (d.Ship == i)
        {
            float l = k.Length; var (pods, wide, closes) = l > 2000 ? (12, 2400f, 18f) : l > 1500 ? (12, 2000f, 17f) : l > 1000 ? (8, 1400f, 13f) : l > 600 ? (6, 700f, 10f) : l > 350 ? (4, l, 7f) : (2, l, 5f);
            bool aside = Praedra.Core.SpaceBattle.OldWreck.Lengthwise(k.Name); float cut = aside ? d.Break : -d.Break; var hits = Wounds[i].Where(w => w.At <= d.At + 0.05f).ToList(); // the rules say where: at the weak line next to the wound that did it (74-every-ship §C)
            Dies[i] = new Death(d.At, Burns(l), pods, wide, closes, cut, aside) { Runs = Running(k, hits.Count > 0 ? hits.MaxBy(w => w.At).Local.Z : first.Z, cut, i * 41 + 5, aside) };
        }
        Look(log, i, Sight[i] == null ? 0 : then + 1);
    }
    readonly (int, int, float, float, bool)[] _burnt;

    /// <summary>When the Hand saw the ship, carried on from this tick.</summary>
    void Look(SpaceLog log, int i, int from)
    {
        var f = _f[i]; var seen = Sight[i] ??= new List<(float, float)>(); if (log.Ships[i].Hand) { if (seen.Count == 0) seen.Add((-10, float.PositiveInfinity)); return; }
        for (int t = from; t <= log.Last; t++)
        {
            float at = t * log.Tick; bool now = f.There(at) && f.Seen(at); if (at > f.Dead) break; bool was = seen.Count > 0 && float.IsPositiveInfinity(seen[^1].Item2);
            if (now && !was) seen.Add((t == 0 ? -10 : at, float.PositiveInfinity)); else if (!now && was) seen[^1] = (seen[^1].Item1, at);
        }
    }

    /// <summary>How much of a ship the Hand sees at this moment: it fades in within a second and out again (0 to 1).</summary>
    public float Shown(int ship, float t)
    {
        float best = 0; foreach (var (from, to) in Sight[ship]) { if (from > t) break; best = Math.Max(Math.Min(1, t - from), 0) * (t < to ? 1 : 0) + (t >= to ? Math.Clamp(1 - (t - to), 0, 1) * Math.Min(1, to - from) : 0); } return best;
    }

    /// <summary>The Hand sees it now; one that has just gone out of sight still fades away.</summary>
    public bool InSight(int ship, float t) => Sight[ship].Any(s => s.From <= t && t < s.To);

    /// <summary>Every turn of a turret of which something can still be seen at this moment.</summary>
    public IEnumerable<Turn> Now(float t)
    {
        int lo = 0, hi = Turns.Count; float from = t - _longest; while (lo < hi) { int m = (lo + hi) / 2; if (Turns[m].Shot.Fired < from) lo = m + 1; else hi = m; }
        for (int i = lo; i < Turns.Count && Turns[i].Shot.Fired <= t; i++) if (Turns[i].Until >= t) yield return Turns[i];
    }
}
