using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A battle log of the rules engine (rule sheet m7-space-battle §16, `sim space run --log FILE`): the rocks, the gas, who is there, and for every tenth of a second where each
/// ship is, how fast, and what its engines do. The screen only reads it; nothing here decides anything.
/// Places are in metres in the scene's axes: the log's east is +X, its north is -Z.
/// </summary>
public sealed partial class SpaceLog
{
    public sealed record Circle(Vector2 At, float R);
    /// <summary>Turrets: where each stands, by its name in the events: how far ahead of the middle and how far to starboard, in metres, and whether it hangs under the hull.</summary>
    public sealed record Ship(int Id, string Class, bool Hand, float Length, float Width, float TopSpeed) { public int Carrier = -1; /* a squadron's: the place of its ship in Ships */ public float Hull, Shield; public bool Armoured; public Dictionary<string, (float Along, float Across, bool Belly)> Turrets = new(StringComparer.Ordinal); }
    public enum Gun { Heavy, Pulse, Ciws, Cannon, Torpedo }
    public enum End { Flying, Hull, Shield, Bounced, Missed, Rock, Gone, Armour, Engines, Own }
    /// <summary>How a turn ended, by the word the rules use for it. A word this screen does not know yet is drawn as a hit: a new rule never stops the picture.</summary>
    static End Ended(string word) => Enum.TryParse<End>(word, true, out var end) ? end : End.Hull;
    /// <summary>One shell. Hit: it strikes the hull Along of the length ahead (+) or astern (-) of the middle. If not, it passes Miss metres off its bow (+) or its stern (-).
    /// Marked: on the bare plates of an Edict this one would glance off (order 112).</summary>
    public readonly record struct Shell(bool Hit, float Along, float Miss, bool Marked = false);
    /// <summary>One turn of one turret and how it ended. Moments in seconds. From, At: which ships (places in Ships). Turned: when the turret began to swing to this target, or less than 0. From is Nobody (-1) when the Hand does not see who fired: then the shell comes into sight at Out.</summary>
    public sealed class Shot { public int N, From, At, Rock = -1; public float Fired, Lands, Turned = -1, HullLost, ShieldLost; public Gun Gun; public string Mount, Arc; public Vector3 To, RockAt, Out; public Shell[] Shells; public End End; public int Glanced; /* aims at a place and not at a unit: at a pair of torpedoes (SpaceWar.Pairs) */ public Func<float, Vector3> Toward; public int Aims => Toward != null ? -2 - N : At;
        /// <summary>A shell that flies straight on and belongs to nobody (order 162) is a shot of its own: where the rules have it at the moment Since, metres a second, and when it is gone if nothing stops it. Met: where they say that it came to its end; Along, Across: and on which spot of the hull, parts of its length ahead of the middle and of its width to starboard.
        /// Barrel: which shell of its turn, of how many; the first one shows the flash. With: how many shells of the turn struck the same thing together, and With.Of which of them this is.</summary>
        public (Vector3 From, Vector3 Speed, float Since, float Gone)? Way; public Vector3? Met; public (int Of, int All) Barrel = (0, 1), With = (0, 1); public bool First => Barrel.Of == 0;
        /// <summary>Whether this shell glanced off the plates: of the marked ones that hit, the last Glanced (a shell that still went into the shield did not).</summary>
        public bool Glances(int shell) { if (Glanced == 0 || !Shells[shell].Hit || !Shells[shell].Marked) return false; int later = 0; for (int k = shell + 1; k < Shells.Length; k++) if (Shells[k].Hit && Shells[k].Marked) later++; return later < Glanced; } }
    /// <summary>One ship at one tick. Speed is what it moved with during the tick that ends here. Nose and Swing: degrees and degrees a second, to the right positive, 0 = north, never jumping from 360 to 0.
    /// Main and Jet: 0 to 1. Push: where the jets push the ship, in the same degrees as Nose. Seen: who sees it, 1 the Hand, 2 the Collective, 3 both.</summary>
    public readonly record struct Row(bool There, Vector3 At, Vector3 Speed, float Nose, float Swing, float Main, float Jet, float Push, float Hull, float Shield, int Seen);

    public float Radius { get; private set; }
    /// <summary>The place it is fought in (<see cref="SpaceMap.Id"/>), and whether that is laid out for a wide field.</summary>
    /// <summary>The battle is over: nothing more will be told.</summary>
    public bool Over { get; set; }
    /// <summary>He has let them go: from this moment on none of their squadrons is in the picture, they have left with their ships and do not circle on behind the end card (the critic, 28 December).</summary>
    public float TheyLeave { get; set; } = float.PositiveInfinity;
    public string Map { get; set; } = SpaceMap.First; public bool Wide { get; set; }
    /// <summary>The system one fights at (<see cref="SpacePlace.Over"/>); null: just the place.</summary>
    public string Home { get; set; }
    public const float Tenth = 0.1f; public float Tick { get; private set; } = Tenth;
    /// <summary>Look: how the rock is drawn, when the log says so; null: it is drawn to fill its circle.</summary>
    public readonly List<(string Size, Circle Round, SpaceRocks.Rock Look)> Rocks = new();
    /// <summary>Every stone as the rules know it, wrecks of an earlier battle too: its circles. And how much of its own length a stone may have for a big ship to pass over it (sheet m7-space-battle §6.2).</summary>
    public readonly List<Circle[]> Stones = new(); public float OverStone { get; init; } = 0.2f; /// <summary>Whether a shell ends at a ship of its own side, without harm (`FriendsStopShells`), or flies through it. rule: m7-space-battle §12.17</summary>
    public bool FriendsStop { get; init; }
    /// <summary>The clouds, each a few circles that run into one another.</summary>
    public readonly List<Circle[]> Gas = new();
    public Ship[] Ships { get; private set; }
    /// <summary>By unit (the ships, then the squadrons), then by tick.</summary>
    public List<Row>[] Rows { get; private set; }
    /// <summary>Every shot of the battle, in the order they were fired; the shields that failed or came back; the ships that died. Moments in seconds.</summary>
    public readonly List<Shot> Shots = new(); public readonly List<(float At, int Ship, bool Up)> Shields = new(); public readonly List<(float At, int Ship, int Break)> Deaths = new(); /// <summary>What an earlier battle left here (order 108).</summary>
    public readonly List<WreckLook> Wrecks = new(); /// <summary>The ships that left the field by their jump drive, and by ship the moment in which a drive that counts will be done.</summary>
    public readonly List<(float At, int Ship)> Lefts = new(); public readonly Dictionary<int, float> Jumps = new(); /// <summary>The ships that came out of the Deep in the middle of the battle: when, where, and which way the bow was. rule: m7-space-battle §32</summary>
    public readonly List<(float At, int Ship, Vector3 Place, float Nose)> Arrivals = new();
    /// <summary>By ship: when its engines were hit and how many hits they have then; with four they are out.</summary>
    public readonly List<(float At, int Ship, int Hits)> Engines = new();
    /// <summary>A Hold beam on its way to a ship, or holding it, or gone.</summary>
    public enum Grip { Reaches, Holds, Lost }
    /// <summary>When a ship switched the field on that lets nobody leave, or off; when a Hold beam reached for a ship, held it and lost it (77-ground-and-specials).</summary>
    public readonly List<(float At, int Ship, bool On)> Fields = new(); public readonly List<(float At, int Ship, int Target, Grip State)> Beams = new();
    public int Last { get; private set; }
    public float Seconds => Last * Tick;
    /// <summary>Slugs a second from each close-in gun: a number of the picture, from space-battle.csv.</summary>
    public float SlugRate { get; init; } = 30;

    public static SpaceLog Read(string path, float until = float.PositiveInfinity)
    {
        var log = new SpaceLog(); using var file = new StreamReader(path); using var head = JsonDocument.Parse(file.ReadLine() ?? throw new InvalidDataException("empty battle log: " + path)); var h = head.RootElement;
        if (h.GetProperty("log").GetString() != "praedra-space") throw new InvalidDataException("not a log of the space battle: " + path);
        static float M(JsonElement e) => (float)(e.GetDouble() / 1000); static Circle Round(JsonElement c) => Back(M(c[0]), M(c[1])) is var p ? new(new Vector2(p.X, p.Z), M(c[2])) : default;
        Lies = h.TryGetProperty("ground", out var ground) && ground.TryGetProperty("turn", out var turned) ? turned.GetInt32() : 0;
        log.Tick = h.GetProperty("tickMs").GetInt32() / 1000f; log.Radius = M(h.GetProperty("field").GetProperty("radius")); if (h.TryGetProperty("map", out var map)) log.Map = map.GetString(); if (h.TryGetProperty("over", out var over)) log.Home = over.GetString(); log.Wide = h.TryGetProperty("wide", out var wide) && wide.GetBoolean();
        foreach (var r in h.GetProperty("rocks").EnumerateArray())
        {
            if (r.TryGetProperty("circles", out var rounds)) log.Stones.Add(rounds.EnumerateArray().Select(Round).ToArray());
            string size = r.GetProperty("size").GetString(); if (r.TryGetProperty("look", out var look)) { if (WreckLook.Of(look) is { } old) log.Wrecks.Add(old); else log.Rocks.Add((size, null, Look(look, size))); continue; }
            foreach (var c in r.GetProperty("circles").EnumerateArray()) log.Rocks.Add((size, Round(c), null));
        }
        foreach (var g in h.GetProperty("gas").EnumerateArray()) log.Gas.Add(g.GetProperty("circles").EnumerateArray().Select(Round).ToArray());
        log.Ships = h.GetProperty("ships").EnumerateArray().Where(s => s.GetProperty("kind").GetString() == "ship").Select(Unit).ToArray(); int Carrier(JsonElement s) { int c = s.TryGetProperty("carrier", out var by) ? by.GetInt32() : -1; return c < 0 ? -1 : Array.FindIndex(log.Ships, o => o.Id == c); }
        log.Crafts = h.GetProperty("ships").EnumerateArray().Where(s => s.GetProperty("kind").GetString() == "squadron").Select(s => { var u = Unit(s); u.Carrier = Carrier(s); return u; }).ToArray();
        static Ship Unit(JsonElement s) => new(s.GetProperty("id").GetInt32(), s.GetProperty("cls").GetString(), s.GetProperty("side").GetString() == "Hand", M(s.GetProperty("length")), M(s.GetProperty("width")), M(s.GetProperty("topSpeed"))) { Armoured = M(s.GetProperty("length")) > 350 /* the log does not say it; small ships are the ones without */, Hull = s.TryGetProperty("hull", out var hp) ? M(hp) : 1, Shield = s.TryGetProperty("shield", out var sp) ? M(sp) : 0 };
        // the columns by name: a log may have more of them than this screen knows
        var cols = h.GetProperty("cols").EnumerateArray().Select(c => c.GetString()).ToList(); int C(string n) { int i = cols.IndexOf(n); return i >= 0 ? i : throw new InvalidDataException("the battle log has no column " + n); }
        int id = C("id"), x = C("x"), y = C("y"), nose = C("h"), vx = C("vx"), vy = C("vy"), main = C("main"), jetDir = C("jetDir"), jet = C("jet"), turn = C("turn"), hull = cols.IndexOf("hull"), shield = cols.IndexOf("shield"), seen = cols.IndexOf("seenBy");
        var place = log.Units.Select((s, i) => (s.Id, i)).ToDictionary(p => p.Id, p => p.i); var rows = log.Units.Select(_ => new List<Row>()).ToArray(); var shots = new Dictionary<int, Shot>(); var aims = new Dictionary<(int, string, int), float>();
        foreach (var s in h.GetProperty("ships").EnumerateArray()) if (place.TryGetValue(s.GetProperty("id").GetInt32(), out int at) && !log.IsCraft(at) && s.TryGetProperty("turrets", out var turrets))
            foreach (var t in turrets.EnumerateArray()) log.Ships[at].Turrets[t.GetProperty("id").GetString()] = (M(t.GetProperty("at")[0]), M(t.GetProperty("at")[1]), t.GetProperty("on").GetString() == "belly");
        for (string line; (line = file.ReadLine()) != null;)
        {
            if (!line.StartsWith("{\"t\":", StringComparison.Ordinal)) continue;
            using var doc = JsonDocument.Parse(line); if (doc.RootElement.GetProperty("t").GetInt32() * log.Tick > until + 1e-3f) break; if (doc.RootElement.TryGetProperty("e", out var what)) { log.Happened(what.GetString(), doc.RootElement, place, shots, aims); continue; }
            if (!doc.RootElement.TryGetProperty("s", out var all)) continue;
            foreach (var l in rows) l.Add(default);
            foreach (var u in all.EnumerateArray())
            {
                if (!place.TryGetValue(u[id].GetInt32(), out int i)) continue; var l = rows[i]; float n = M(u[nose]) - Lies;
                if (l.Count > 1 && l[^2].There) n = l[^2].Nose + Mathf.PosMod(n - l[^2].Nose + 180, 360) - 180;
                l[^1] = new Row(true, Back(M(u[x]), M(u[y])), Back(M(u[vx]), M(u[vy])), n, M(u[turn]), M(u[main]), M(u[jet]), M(u[jetDir]) - Lies, hull < 0 ? 1 : M(u[hull]), shield < 0 ? 0 : M(u[shield]), seen < 0 ? 3 : u[seen].GetInt32());
            }
        }
        log.Rows = rows; log.Last = log.Rows.Length == 0 ? 0 : log.Rows[0].Count - 1; log.Passed(); if (log.Last < 1) throw new InvalidDataException("the battle log has no ticks: " + path);
        return log;
    }

    /// <summary>How a rock is drawn, as the scene file and the log say it.</summary>
    static SpaceRocks.Rock Look(JsonElement l, string size)
    {
        static Vector3 V(JsonElement e) => new((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble()); var at = V(l.GetProperty("at")) / SpaceLook.Unit; var flat = Back(at.X, at.Y);
        return new(l.GetProperty("shape").GetInt32(), flat with { Y = at.Z }, (float)l.GetProperty("r").GetDouble() / SpaceLook.Unit, V(l.GetProperty("stretch")), V(l.GetProperty("turn")), Enum.Parse<SpaceRocks.Size>(size, true));
    }

    void Happened(string what, JsonElement e, Dictionary<int, int> place, Dictionary<int, Shot> shots, Dictionary<(int, string, int), float> aims)
    {
        float t = e.GetProperty("t").GetInt32() * Tick; int Who(string n) => place.TryGetValue(e.GetProperty(n).GetInt32(), out int i) ? i : -1; static float M(JsonElement v) => (float)(v.GetDouble() / 1000);
        switch (what)
        {
            case "aim": if (Who("id") is >= 0 and int aimer) aims[(aimer, e.GetProperty("mount").GetString(), Who("target"))] = t; break;
            case "fire":
                if (Who("id") is not (>= 0 and int from) || Who("target") is not (>= 0 and int at)) break;
                if (e.TryGetProperty("ways", out var ways))
                {
                    var goal = e.GetProperty("to"); float since = -1; if (aims.Remove((from, e.GetProperty("mount").GetString(), at), out float swung)) since = swung;
                    Leave(new Shot { N = e.GetProperty("n").GetInt32(), From = from, At = at, Fired = t, Lands = e.GetProperty("land").GetInt32() * Tick, Turned = since, Gun = Enum.Parse<Gun>(e.GetProperty("gun").GetString(), true), Mount = e.GetProperty("mount").GetString(), Arc = e.GetProperty("arc").GetString(), To = Back(M(goal[0]), M(goal[1])) }, e.GetProperty("from").GetInt32(),
                        ways.EnumerateArray().Select(w => new Praedra.Core.SpaceBattle.ShellWay(w[0].GetInt64(), w[1].GetInt64(), w[2].GetInt64(), w[3].GetInt64(), w[4].GetInt32())).ToArray()); break;
                }
                var to = e.GetProperty("to"); var s = new Shot { N = e.GetProperty("n").GetInt32(), From = from, At = at, Fired = t, Lands = e.GetProperty("land").GetInt32() * Tick, Gun = Enum.Parse<Gun>(e.GetProperty("gun").GetString(), true), Mount = e.GetProperty("mount").GetString(), Arc = e.GetProperty("arc").GetString(), To = Back(M(to[0]), M(to[1])) };
                s.Shells = e.GetProperty("shots").EnumerateArray().Select(q => new Shell(q[0].GetInt32() == 1, q[1].GetInt32() / 1000f, q[2].GetInt32(), q.GetArrayLength() > 3 && q[3].GetInt32() == 1)).ToArray(); if (aims.Remove((from, s.Mount, at), out float turned)) s.Turned = turned;
                shots[s.N] = s; (IsCraft(from) || IsCraft(at) ? WingShots : Shots).Add(s); break;
            case "land":
                if (e.TryGetProperty("strikes", out var strikes))
                {
                    Struck(e.GetProperty("n").GetInt32(), t, Who("target"), Ended(e.GetProperty("end").GetString()), M(e.GetProperty("hull")), M(e.GetProperty("shield")), e.TryGetProperty("glanced", out var thrown) ? thrown.GetInt32() : 0, e.TryGetProperty("rock", out var stone) ? stone.GetInt32() : -1,
                        strikes.EnumerateArray().Select(q => new Praedra.Core.SpaceBattle.ShellStrike(q[0].GetInt32(), q[1].GetInt64(), q[2].GetInt64(), q[3].GetInt32(), q[4].GetInt32(), q[5].GetInt32())).ToArray()); break;
                }
                if (!shots.TryGetValue(e.GetProperty("n").GetInt32(), out var l)) break; l.Lands = t; l.End = Ended(e.GetProperty("end").GetString()); l.HullLost = M(e.GetProperty("hull")); l.ShieldLost = M(e.GetProperty("shield")); l.Glanced = e.TryGetProperty("glanced", out var off) ? off.GetInt32() : 0;
                if (l.End == End.Rock) { l.Rock = e.GetProperty("rock").GetInt32(); var p = e.GetProperty("at"); l.RockAt = Back(M(p[0]), M(p[1])); } break;
            case "shield": if (Who("id") is >= 0 and int up && !IsCraft(up)) Shields.Add((t, up, e.GetProperty("up").GetInt32() == 1)); break;
            case "system": if (Who("id") is >= 0 and int lame && !IsCraft(lame) && e.GetProperty("what").GetString() == "engines") Engines.Add((t, lame, e.GetProperty("hits").GetInt32())); break;
            case "destroyed": if (Who("id") is >= 0 and int dead) { if (IsCraft(dead)) Downs.Add((t, dead)); else Deaths.Add((t, dead, e.TryGetProperty("break", out var broke) ? broke.GetInt32() : 0)); } break;
            case "wing": if (Who("id") is >= 0 and int craft) Berths.Add((t, craft, Enum.Parse<Berth>(e.GetProperty("state").GetString(), true))); break;
            case "field": if (Who("id") is >= 0 and int snare) Fields.Add((t, snare, e.GetProperty("on").GetInt32() == 1)); break;
            case "beam": if (Who("id") is >= 0 and int holder) Beams.Add((t, holder, Who("target"), Enum.Parse<Grip>(e.GetProperty("what").GetString(), true))); break;
            case "leaving": if (Who("id") is >= 0 and int stays && e.GetProperty("on").GetInt32() == 0) Jumps.Remove(stays); break;
            case "jump": if (Who("id") is >= 0 and int counts) Jumps[counts] = e.GetProperty("at").GetInt32() * Tick; break;
            case "left": if (Who("id") is >= 0 and int left) Lefts.Add((t, left)); break;
            case "shotat": { var at1 = e.GetProperty("at"); PairShots.Add(new(t, e.GetProperty("n").GetInt32(), Who("id"), e.GetProperty("mount").GetString(), new Vector3(M(at1[0]), 0, -M(at1[1])), e.GetProperty("down").GetInt32() == 1)); break; }
            case "arrived": if (Who("id") is >= 0 and int comes) { var here = e.GetProperty("at"); Arrivals.Add((t, comes, new Vector3(M(here[0]), 0, -M(here[1])), M(e.GetProperty("h")))); } break;
        }
    }
}

/// <summary>
/// One ship's way through a log as the eye wants it: a smooth curve through place and speed instead of straight lines between the tenths, a hull that leans into a bend, and how long its
/// engines have burned. Everything is a function of the moment alone, so any moment can be drawn without the ones before it.
/// </summary>
public sealed class SpaceFlight
{
    readonly List<SpaceLog.Row> _r = new(); int _known; readonly float _dt; public readonly SpaceLog.Ship Ship; // _known: so many rows have happened; behind them stands a guess of where it goes on (a live battle only)
    /// <summary>How big it is drawn, of its model: the player may choose that for the ships (SpaceShipSize).</summary>
    public float Scale => _ship ? SpaceShipSize.Share : 1; readonly bool _ship;
    readonly float _leanMost, _leanSlow, _swingFull; int _there = -1;
    /// <summary>When it was destroyed (seconds); from then on it glides, turns and rolls on by itself.</summary>
    public float Dead { get; private set; } = float.PositiveInfinity; readonly float _roll; float _ends = float.NegativeInfinity; // Dead: the last tick with a row of it; _ends: the tick of its end, one later, when the first fire of its death is drawn

    public SpaceFlight(SpaceLog log, int ship)
    {
        Ship = log.Units[ship]; _ship = !log.IsCraft(ship); _dt = log.Tick; _roll = ship % 2 == 0 ? 1 : -1;
        // the lean is for the eye only: up to 20 degrees for a Wasp (215 m), 5 for a Mandate (900 m), soft at both ends, slower on a big ship
        _leanMost = Math.Clamp(4300 / Ship.Length, 2, 20); _leanSlow = 0.22f + Ship.Length / 1000 * 0.55f; _swingFull = 2280 / Ship.Length;
        foreach (var r in log.Rows[ship]) Add(r); _known = _r.Count; foreach (var d in log.Deaths) if (d.Ship == ship) Die(d.At); foreach (var d in log.Downs) if (d.Unit == ship) Die(d.At);
    }

    void Add(SpaceLog.Row r)
    {
        int k = _r.Count;
        // where it is not there (yet, or no more, or out of sight) it waits at its nearest place, so that nothing of it is ever drawn from the middle of the field
        if (r.There) { for (int q = _there + 1; q < k; q++) _r[q] = Waits(r); _there = k; } else if (_there >= 0) r = Waits(_r[_there]);
        _r.Add(r); Heats(r, k);
    }
    static SpaceLog.Row Waits(SpaceLog.Row near) => near with { There = false, Speed = default, Swing = 0, Main = 0, Jet = 0 };

    /// <summary>A live battle: one more tick has happened, and this is how it will probably go on (its own plan, or straight on). The guess is thrown away with the next tick.</summary>
    public void Grow(SpaceLog.Row now, IEnumerable<SpaceLog.Row> ahead) { Guess([]); Add(now); _known = _r.Count; Guess(ahead); }
    /// <summary>Before the first tick: it stands there now.</summary>
    public void Stands(SpaceLog.Row now) { if (_known > 1) return; _r.Clear(); _there = -1; _heat.Clear(); Add(now); _known = 1; _levels?.Changed(true); }
    public void Guess(IEnumerable<SpaceLog.Row> ahead) { _r.RemoveRange(_known, _r.Count - _known); _r.AddRange(ahead); _levels?.Changed(false); }

    public void Die(float at) { if (Dead < float.PositiveInfinity) return; Dead = Math.Max(0, _there) * _dt; _ends = at; }

    const float Slows = Praedra.Core.SpaceBattle.SpaceBattle.WreckGlideTicks * SpaceLog.Tenth, Swings = Praedra.Core.SpaceBattle.SpaceBattle.WreckSwingTicks * SpaceLog.Tenth; // seconds: how a dead ship's way and swing die down. The rules hand on where a wreck comes to rest: the same numbers
    /// <summary>How it lies at this moment, lean and all. A dead ship keeps its way and slows over half a minute, its swing dies down, and it rolls over a little.</summary>
    public Transform3D Pose(float t)
    {
        float then = Math.Min(t, Dead), past = Math.Max(0, t - Dead), slow = Slows, nose = Nose(then) + (past > 0 ? Swing(Dead - _dt) * Swings * (1 - MathF.Exp(-past / Swings)) : 0), roll = Lean(then) + (past > 0 ? _roll * 24 * (1 - MathF.Exp(-past * past / 90)) : 0);
        var lies = new Basis(Vector3.Up, -Mathf.DegToRad(nose)) * new Basis(Vector3.Back, -Mathf.DegToRad(roll)); float big = Scale; return new(big == 1 ? lies : lies * Basis.FromScale(Vector3.One * big), Place(then) + (past > 0 ? Speed(Dead - _dt) * slow * (1 - MathF.Exp(-past / slow)) : default));
    }
    /// <summary>About how it will lie at a moment to come, without its lean: enough to lay a shell on it, and cheap.</summary>
    public Transform3D Soon(float t) { var at = Flat(t); at.Y = High + (_levels?.Soon(_unit, (int)MathF.Round(t / _dt)) ?? 0); return new(new Basis(Vector3.Up, -Mathf.DegToRad(Nose(t))) * Basis.FromScale(Vector3.One * Scale), at); }
    /// <summary>The state of the hull, 1 whole to 0, at this moment, and of the shield. Whether the Hand sees it.</summary>
    public float Hull(float t) => At(Tick(t)).Hull / Math.Max(1, Ship.Hull);
    public float Shield(float t) => At(Tick(t)).Shield / Math.Max(1, Ship.Shield);
    public bool Seen(float t) => (At(Tick(t)).Seen & 1) != 0;

    public bool There(float t) => At(Tick(t)).There || t >= Dead && t < _ends;
    int Tick(float t) => (int)MathF.Ceiling(t / _dt - 1e-3f);
    SpaceLog.Row At(int k) => _r[Math.Clamp(k, 0, _r.Count - 1)];

    // the speed at a tick itself: a row holds the speed of the tick that ends there
    Vector3 Speed(int k) => k <= 0 ? At(0).Speed : k >= _r.Count - 1 ? At(k).Speed : (At(k).Speed + At(k + 1).Speed) * 0.5f;
    float Swing(int k) => k <= 0 ? At(0).Swing : k >= _r.Count - 1 ? At(k).Swing : (At(k).Swing + At(k + 1).Swing) * 0.5f;

    /// <summary>Metres over the plane the ships lie in: a fighter's.</summary>
    public float High;
    /// <summary>Metres it has risen to let a friend pass below it (SpaceLevels), or, over a friend that has, with it.</summary>
    public float Risen(float t) { if (_levels == null) return 0; var (k, f) = Part(t); return Mathf.Lerp(_levels.Of(_unit, k), _levels.Of(_unit, k + 1), f); }
    SpaceLevels _levels; int _unit; internal void Rises(SpaceLevels levels, int unit) { _levels = levels; _unit = unit; }
    /// <summary>So many ticks have happened; seconds in one.</summary>
    internal int Known => _known; internal float Tenth => _dt;
    /// <summary>How it lies at a tick; for so many seconds after its end as Pose lets it drift on.</summary>
    internal (bool There, Vector3 At, Vector3 Speed, float Nose, float Swing) Lies(int k, float after)
    {
        float past = k * _dt - Dead; if (past <= 0) return (At(k).There, At(k).At, Speed(k), Nose(k * _dt), Swing(k)); if (past > after) return default;
        int end = (int)MathF.Round(Dead / _dt); var v = Speed(Dead - _dt); float left = MathF.Exp(-past / Slows); return (true, At(end).At + v * (Slows * (1 - left)), v * left, Nose(Dead) + Swing(Dead - _dt) * Swings * (1 - MathF.Exp(-past / Swings)), 0);
    }
    /// <summary>The way it points, in the plane.</summary>
    public Vector3 Heading(float t) { float a = Mathf.DegToRad(Nose(t)); return new Vector3(MathF.Sin(a), 0, -MathF.Cos(a)); }
    public Vector3 Place(float t) => Flat(t) + new Vector3(0, High + Risen(t), 0);
    /// <summary>The same in the plane, without its height.</summary>
    public Vector3 Flat(float t)
    {
        var (k, f) = Part(t); Vector3 a = At(k).At, b = At(k + 1).At, u = Speed(k) * _dt, v = Speed(k + 1) * _dt; float g = f * f, h = g * f;
        return a * (2 * h - 3 * g + 1) + u * (h - 2 * g + f) + b * (3 * g - 2 * h) + v * (h - g);
    }
    public Vector3 Speed(float t) { var (k, f) = Part(t); return Speed(k).Lerp(Speed(k + 1), f); }
    /// <summary>Degrees to the right of north.</summary>
    public float Nose(float t)
    {
        var (k, f) = Part(t); float a = At(k).Nose, b = At(k + 1).Nose, u = Swing(k) * _dt, v = Swing(k + 1) * _dt, g = f * f, h = g * f;
        return a * (2 * h - 3 * g + 1) + u * (h - 2 * g + f) + b * (3 * g - 2 * h) + v * (h - g);
    }
    public float Swing(float t) { var (k, f) = Part(t); return Mathf.Lerp(Swing(k), Swing(k + 1), f); }
    (int, float) Part(float t) { float x = Math.Clamp(t / _dt, 0, _r.Count - 1); int k = Math.Min((int)x, _r.Count - 2); return (k, x - k); }

    /// <summary>Degrees to the right the hull leans: what the swing was over the last moments, the newest least, so that it neither starts nor ends with a jerk.</summary>
    public float Lean(float t)
    {
        float sum = 0, all = 0; for (int i = 0; i < 24; i++) { float ago = (i + 0.5f) / 24 * 6 * _leanSlow, w = ago * MathF.Exp(-ago / _leanSlow); sum += w * Swing(t - ago); all += w; }
        return _leanMost * Math.Clamp(sum / all / _swingFull, -1, 1);
    }

    // ---------------------------------------------------------------- engines, as the eye sees them (order 161, after Paul: "make sure that when they are accelerating, it's a continuous burn")

    /// <summary>So many seconds the flames and jets are behind the battle. The picture runs up to 0.15 s ahead of the last tick (SpaceCommand.Slack), and what an engine does there nobody knows yet: asked for that moment every engine was dark, in two pictures of three.
    /// So all of it is worked out from ticks that have happened, and a battle that is being fought, its film and "Watch it again" show the same fire.</summary>
    public const float Lag = 0.2f;
    const float Swells = 0.3f, Dies = 0.5f, Rests = 3, Low = 0.3f, Blows = 0.25f; // seconds: from dark to a full flame, from full to dark, how long a pause in one flight keeps a low flame, and how high that is; seconds in which a jet comes and goes
    /// <summary>At a tick. Flame: 0 to 1. Lit: the moment it was lit; a pause that kept its low flame does not count. Rest: so long the engine has not pushed. Jet: where its jets push the ship, as long as they are strong.</summary>
    readonly record struct Heat(float Flame, float Lit, float Rest, Vector2 Jet);
    readonly List<Heat> _heat = new(); // one for every tick that has happened

    void Heats(SpaceLog.Row r, int k)
    {
        var was = k > 0 ? _heat[k - 1] : default; bool on = r.Main > 0; float rest = on ? 0 : was.Rest + _dt, goal = on ? 0.5f + 0.5f * r.Main : r.There && rest <= Rests ? Math.Min(Low, was.Flame) : 0, a = Mathf.DegToRad(r.Push);
        _heat.Add(new(k == 0 ? 0 : Mathf.MoveToward(was.Flame, goal, _dt / (goal > was.Flame ? Swells : Dies)), on && was.Flame <= 0 ? Math.Max(0, k - 1) * _dt : was.Lit, rest, k == 0 ? default : was.Jet.MoveToward(new Vector2(MathF.Sin(a), -MathF.Cos(a)) * r.Jet, _dt / Blows)));
    }
    /// <summary>What was the last thing known at this moment, and how far it is to the next. Behind the last tick everything stays as it is; only when no tick comes any more (the battle is over) it dies down.</summary>
    (Heat, Heat, float, float) Heated(float t) { int last = _heat.Count - 1; if (last < 0) return default; float x = Math.Max(0, (t - Lag) / _dt); int k = Math.Min((int)x, Math.Max(0, last - 1)); return (_heat[k], _heat[Math.Min(k + 1, last)], Math.Min(1, x - k), Math.Clamp(1.5f - (x - last) * _dt, 0, 1)); }

    /// <summary>How strong the flame is, 0 to 1, and for how long it has been burning without a break, in seconds; less than 0: it is dark.</summary>
    public (float Flame, float Burning) Fire(float t) { var (a, b, f, left) = Heated(t); float flame = Mathf.Lerp(a.Flame, b.Flame, f) * left; return flame <= 0 ? (0, -1) : (flame, Math.Max(0, t - Lag - (b.Flame > 0 ? b.Lit : a.Lit))); }
    /// <summary>How hard the jets blow, 0 to 1, and the way their gas leaves.</summary>
    public (float Power, Vector3 Way) Jet(float t) { var (a, b, f, left) = Heated(t); var push = a.Jet.Lerp(b.Jet, f) * left; float power = push.Length(); return power < 1e-3f ? (0, default) : (power, new Vector3(-push.X, 0, -push.Y) / power); }

    /// <summary>How long the flame is, in ship lengths (check M7): 0.6 at the order, 0.4 after a second, 0.25 after two, then 0.12. It shoots out within a quarter of a second (M2) and stands in full after a third (L15).</summary>
    public static float Flame(float burning)
    {
        if (burning <= 0) return 0; ReadOnlySpan<float> t = [0, 0.10f, 0.32f, 0.45f, 1, 2, 3.5f], v = [0.03f, 0.10f, 0.6f, 0.6f, 0.4f, 0.25f, 0.125f];
        for (int i = 1; i < t.Length; i++) if (burning < t[i]) { float f = (burning - t[i - 1]) / (t[i] - t[i - 1]); return Mathf.Lerp(v[i - 1], v[i], i < 4 ? f : f * (1.5f - 0.5f * f)); }
        return v[^1];
    }
}
