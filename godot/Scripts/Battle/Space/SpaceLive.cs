using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A battle that is being fought: the same log, but it grows with every tick of the rules engine, and it holds only what the player's side may know (sheet m7-space-battle §17.2). The scene draws it with the same code as a finished
/// battle. An enemy that gets lost has no more rows: for the second in which it fades it flies straight on, which is no news to anybody.
/// </summary>
public sealed partial class SpaceLog
{
    /// <summary>It is being fought: it grows, and the player's own screen draws the lines of the guns.</summary>
    public bool Live { get; private set; }
    /// <summary>A turret begins to swing to a target (a live battle: the shot is not known yet).</summary>
    public readonly List<(float At, int Ship, string Mount, int Target)> Aims = new();
    /// <summary>The place in Ships of whoever fired without being seen.</summary>
    public const int Nobody = -1;
    const float Fades = 1.1f; // seconds
    const int Guess = 60; // ticks: longer than any shell flies
    const int After = 3000; // ticks: when the battle is over there is no next tick; the ships go on behind the card until the player leaves
    readonly Dictionary<int, Shot> _open = new(); int[] _gone;

    /// <summary>Millimetres of the rules to metres of the scene, and back.</summary>
    public static Vector3 Place(long xMm, long yMm) => Back(xMm / 1000f, yMm / 1000f);
    public static (long X, long Y) Mm(Vector3 at) { float x = at.X * 1000, y = -at.Z * 1000; (x, y) = Lies switch { 90 => (y, -x), 180 => (-x, -y), 270 => (-y, x), _ => (x, y) }; return ((long)MathF.Round(x), (long)MathF.Round(y)); }
    /// <summary>So many degrees the place is turned to the right for its system: 0, 90, 180 or 270. The picture leaves the place as it was drawn, clouds, light and shadows; whatever the rules say comes into it turned back by as
    /// much, here and nowhere else, and the player's camera starts from the other side. The battle that began last says it. rule: 78-the-campaign-fights §The rules 11</summary>
    public static int Lies { get; private set; }
    /// <summary>East and north as the rules have them, in the scene; and a heading.</summary>
    public static Vector3 Back(float east, float north) => Lies switch { 90 => new(-north, 0, -east), 180 => new(-east, 0, north), 270 => new(north, 0, east), _ => new(east, 0, -north) };
    public static float Nose(int heading) => heading / 1e6f - Lies;

    /// <summary>The field and everybody who will be there. The ships' models have to be made ready before anybody is seen; the rows say who is in sight.</summary>
    public static SpaceLog Start(Rules.SpaceScene scene, Rules.SpaceData data, Rules.SpaceView first, SpaceScreen screen, int own = 0 /* the blue side, where the view belongs to nobody */)
    {
        Lies = scene.Ground?.Turn ?? 0; if (scene.Ground is { Mirrored: true }) throw new NotSupportedException($"'{scene.Name}' is mirrored, and no picture can show that: its ships' left side would be their right one.");
        var log = new SpaceLog { Radius = scene.RadiusMm / 1000f, Live = true, SlugRate = screen.CiwsSlugsPerSecond, OverStone = data.Params.OverStonePercent / 100f, FriendsStop = data.Params.FriendsStopShells, Map = SpaceMap.All.Any(m => m.Id == scene.Name) ? scene.Name : SpaceMap.First, Wide = scene.RadiusMm > 9000000 }; static Circle Round(Rules.Circle c) => Place(c.X, c.Y) is var p ? new(new Vector2(p.X, p.Z), c.R / 1000f) : default;
        foreach (var r in scene.Rocks)
        {
            log.Stones.Add(r.Circles.Select(Round).ToArray()); if (r.Look != null) { using var look = JsonDocument.Parse(r.Look); if (WreckLook.Of(look.RootElement) is { } old) log.Wrecks.Add(old); else log.Rocks.Add((r.Size, null, Look(look.RootElement, r.Size))); continue; }
            foreach (var c in r.Circles) log.Rocks.Add((r.Size, Round(c), null));
        }
        foreach (var g in scene.Gas) log.Gas.Add(g.Circles.Select(Round).ToArray());
        log.Ships = scene.Ships.Select((s, i) =>
        {
            var c = data[s.Class]; var ship = new Ship(i, c.Name, c.Side == (first.Side ?? own), c.LengthMm / 1000f, c.WidthMm / 1000f, c.TopSpeed / 1e5f) { Armoured = c.Armoured, Hull = c.HullMilli / 1000f, Shield = c.ShieldMilli / 1000f };
            foreach (var t in c.Turrets) ship.Turrets[t.Id] = (t.AlongMm / 1000f, t.AcrossMm / 1000f, t.On.ToString().Equals("belly", StringComparison.OrdinalIgnoreCase)); return ship;
        }).ToArray();
        log.Crafts = scene.AllSquadrons.Select((q, i) => { var c = data[q.Class]; return new Ship(log.Ships.Length + i, c.Name, c.Side == (first.Side ?? own), c.LengthMm / 1000f, c.WidthMm / 1000f, c.TopSpeed / 1e5f) { Hull = c.HullMilli / 1000f, Shield = c.ShieldMilli / 1000f, Carrier = q.Carrier }; }).ToArray();
        log.Rows = log.Units.Select(_ => new List<Row>()).ToArray(); log._gone = new int[log.Units.Length]; log.Add(first, []); return log;
    }

    static Row Of(Rules.ShipView s, in Rules.Motion m, in Rules.Thrust t, float before, int seen) => new(true, Place(m.Xmm, m.Ymm), Back(m.VX / 1e5f, m.VY / 1e5f), Turned(before, m), m.W / 1e5f,
        (float)t.Main / s.Class.Push, Math.Min(1, (float)t.Jet / s.Class.Push), t.Jet == 0 ? 0 : Nose(Rules.SpaceMath.Direction(t.JetX, t.JetY)), s.Hull / 1000f, s.Shield / 1000f, seen);

    /// <summary>Before the first tick: the ships stand elsewhere, and everything begins from there.</summary>
    public void Begin(Rules.SpaceView view) { foreach (var l in Rows) l.Clear(); Berths.Clear(); Add(view, []); }

    /// <summary>One tick more: what the player's side knows after it, and what happened in it.</summary>
    public void Add(Rules.SpaceView view, IEnumerable<Rules.SpaceEvent> events)
    {
        Over |= view.Result != null; int all = view.Side == null ? 3 : 0; // nobody leads: there is nothing to hide, whoever is in the picture is drawn (order 111)
        for (int i = 0; i < Ships.Length; i++)
        {
            var l = Rows[i]; var s = view.Ship(i); bool was = l.Count > 0 && l[^1].There; float before = l.Count > 0 ? l[^1].Nose : 0;
            if (s != null) { l.Add(Of(s, s.Motion, s.Thrust, before, s.SeenBy | all)); _gone[i] = 0; } // seen, or it would not be here
            else if (was && ++_gone[i] <= Fades / Tick && !Deaths.Any(d => d.Ship == i) && !Lefts.Any(l => l.Ship == i)) l.Add(On(l[^1]) with { Seen = 0 });
            else l.Add(default);
        }
        foreach (var f in view.Fighters) if (f.Motion is { } m) { var l = Rows[f.Id]; l.Add(new(true, Place(m.Xmm, m.Ymm), Back(m.VX / 1e5f, m.VY / 1e5f), Turned(l.Count > 0 ? l[^1].Nose : 0, m), m.W / 1e5f, 1, 0, 0, f.Hull / 1000f, f.Shield / 1000f, f.SeenBy | all)); _gone[f.Id] = 0; }
        for (int i = Ships.Length; i < Rows.Length; i++)
        {
            var l = Rows[i]; if (l.Count == Rows[0].Count) { if (!Units[i].Hand && (l.Count < 2 || !l[^2].There)) { Berths.Add((view.Tick * Tick, i, AtHome(i, true) ? Berth.Launching : Berth.Flying)); _landing.Remove(i); } else if (!Units[i].Hand && Landing(i) is var lands && lands != _landing.Contains(i)) { if (lands) _landing.Add(i); else _landing.Remove(i); Berths.Add((view.Tick * Tick, i, lands ? Berth.Docking : Berth.Flying)); } continue; }
            bool was = l.Count > 0 && l[^1].There; if (was && !Units[i].Hand && (_landing.Contains(i) || AtHome(i, false)) && !events.Any(e => e is Rules.ShipDestroyed d && d.Ship == i)) Berths.Add((view.Tick * Tick, i, Berth.Aboard)); else if (was && !Units[i].Hand && ++_gone[i] <= Fades / Tick && !Downs.Any(d => d.Unit == i)) { l.Add(On(l[^1]) with { Seen = 0 }); continue; }
            l.Add(default);
        }
        Last = Rows[0].Count - 1; foreach (var e in events) Happened(e); Passed();
        for (int i = 0; i < Units.Length; i++) if (_gone[i] == 1 && (Deaths.Any(d => d.Ship == i) || Lefts.Any(l => l.Ship == i) || Downs.Any(d => d.Unit == i))) Rows[i][^1] = default;
    }
    /// <summary>Nobody tells the player what an enemy squadron does. But one that appears right before the bow of its own ship, in sight, has just left it, and one that vanishes over its hull has come home: that is what the picture shows.</summary>
    bool AtHome(int craft, bool leaves)
    {
        int c = Units[craft].Carrier; if (c < 0 || !Rows[c][^1].There) return false; var ship = Rows[c][^1]; float nose = Mathf.DegToRad(ship.Nose), half = Ships[c].Length / 2; var ahead = new Vector3(MathF.Sin(nose), 0, -MathF.Cos(nose)); var at = Rows[craft][^1].At;
        return (ship.At + ahead * (leaves ? half : Math.Clamp(ahead.Dot(at - ship.At), -half, half))).DistanceTo(at) < 250;
    }
    /// <summary>It flies its last stretch home, as far as anybody can see that: slow, less than 600 m from the hull of a ship of its side and right at it. Then the picture brings it to a door or onto the deck like one of the player's, and not into the side of the hull. One that only flies past does not point at it for long: from then on it is drawn where it is.</summary>
    bool Landing(int craft)
    {
        var r = Rows[craft][^1]; float fast = r.Speed.Length(); if (fast < 1 || fast > Units[craft].TopSpeed * LandsSlow) return false; var at = r.At with { Y = 0 }; var goes = (r.Speed with { Y = 0 }).Normalized();
        for (int i = 0; i < Ships.Length; i++)
        {
            if (Ships[i].Hand != Units[craft].Hand || !Rows[i][^1].There) continue; var s = Rows[i][^1]; float nose = Mathf.DegToRad(s.Nose), half = Ships[i].Length / 2; var ahead = new Vector3(MathF.Sin(nose), 0, -MathF.Cos(nose)); var mid = s.At with { Y = 0 };
            float Gap(Vector3 p) => (mid + ahead * Math.Clamp(ahead.Dot(p - mid), -half, half)).DistanceTo(p); float gap = Gap(at); if (gap < Stretch && Gap(at + goes * gap) < gap * 0.35f + 40) return true;
        }
        return false;
    }
    readonly HashSet<int> _landing = []; const float Stretch = 600 /* SpaceBattle.DockingMm */, LandsSlow = 0.62f /* the least speed is half the top one: FighterLeastPercent */;
    static float Turned(float before, in Rules.Motion m) => before + Mathf.PosMod(Nose(m.H) - before + 180, 360) - 180;
    Row On(Row r) => r with { At = r.At + r.Speed * Tick, Nose = r.Nose + r.Swing * Tick, Main = 0, Jet = 0 };

    /// <summary>How a squadron will probably fly on: on along its bend, that opens.</summary>
    public IEnumerable<Row> Ahead(int craft) { var r = Rows[craft][^1]; if (!r.There) yield break; for (int n = 0; n < Guess; n++) { r = On(r) with { Speed = r.Speed.Rotated(Vector3.Up, -Mathf.DegToRad(r.Swing * Tick)), Swing = r.Swing * 0.93f }; yield return r; } }

    /// <summary>
    /// How a ship will probably fly on: an own one as the battle itself says, the bow too; an enemy straight ahead, on along its swing. The picture shows the first moments of it before they have happened, so what is wrong here is a jump ten times
    /// a second: the bow once came from the plan while the ship turned it to an enemy (order 170, Paul: "ships are derping around").
    /// </summary>
    public IEnumerable<Row> Ahead(int ship, Rules.SpaceView view)
    {
        var r = Rows[ship][^1]; if (!r.There) return []; var s = view.Ship(ship); bool over = view.Result != null; int many = over ? After : Guess;
        return s != null && (view.Side == null || s.Side == view.Side) ? s.FliesOn(view.Tick).Take(many).Select(f => r = Of(s, f.M, f.T, r.Nose, r.Seen)) : Enumerable.Range(0, many).Select(_ => r = over ? On(r) with { Speed = r.Speed * 0.985f, Swing = 0 } : On(r));
    }

    void Happened(Rules.SpaceEvent what)
    {
        float t = what.Tick * Tick;
        switch (what)
        {
            case Rules.TurretAims e when e.Ship >= 0: Aims.Add((t, e.Ship, e.Mount, e.Target)); break;
            case Rules.TurnFired { Ways.IsEmpty: false } e:
                var turn = new Shot { N = e.N, From = e.Ship, At = e.Target, Fired = e.FromTick * Tick, Lands = e.Land * Tick, Gun = Enum.Parse<Gun>(e.Gun.ToString(), true), Mount = e.Mount, Arc = e.Arc.ToString().ToLowerInvariant(), To = Place(e.ToX, e.ToY) };
                for (int i = Aims.Count - 1; i >= 0 && Aims[i].At > t - 20; i--) if (Aims[i].Ship == turn.From && Aims[i].Mount == turn.Mount && Aims[i].Target == turn.At) { turn.Turned = Aims[i].At; Aims.RemoveAt(i); break; }
                Leave(turn, e.FromTick, e.Ways.AsSpan()); break;
            case Rules.TurnLanded { Strikes.IsEmpty: false } e: Struck(e.N, t, e.Target, Ended(e.End.ToString()), e.Hull / 1000f, e.Shield / 1000f, e.Glanced, e.Rock, e.Strikes.AsSpan()); break;
            case Rules.TurnFired e:
                var s = new Shot
                {
                    N = e.N, From = e.Ship, At = e.Target, Fired = e.Ship >= 0 ? t : e.FromTick * Tick, Lands = e.Land * Tick, Gun = Enum.Parse<Gun>(e.Gun.ToString(), true), Mount = e.Mount, Arc = e.Arc.ToString().ToLowerInvariant(), To = Place(e.ToX, e.ToY),
                    Out = Place(e.FromX, e.FromY), Shells = e.Shots.Select(q => new Shell(q.Hit, q.Along / 1000f, q.MissM, q.Glances)).ToArray(),
                };
                for (int i = Aims.Count - 1; i >= 0 && Aims[i].At > t - 20; i--) if (Aims[i].Ship == s.From && Aims[i].Mount == s.Mount && Aims[i].Target == s.At) { s.Turned = Aims[i].At; Aims.RemoveAt(i); break; }
                _open[s.N] = s; (s.From >= 0 && IsCraft(s.From) || IsCraft(s.At) ? WingShots : Shots).Add(s); break;
            case Rules.TurnLanded e:
                if (!_open.Remove(e.N, out var l)) break; l.Lands = t; l.End = Ended(e.End.ToString()); l.HullLost = e.Hull / 1000f; l.ShieldLost = e.Shield / 1000f; l.Glanced = e.Glanced; if (l.End == End.Rock) { l.Rock = e.Rock; l.RockAt = Place(e.AtX, e.AtY); } break;
            case Rules.ShieldChanged e when !IsCraft(e.Ship): Shields.Add((t, e.Ship, e.Up)); break;
            case Rules.SystemHit { What: Rules.SpaceSystem.Engines } e when !IsCraft(e.Ship): Engines.Add((t, e.Ship, e.Hits)); break;
            case Rules.ShipDestroyed e: if (IsCraft(e.Ship)) Downs.Add((t, e.Ship)); else Deaths.Add((t, e.Ship, e.BreakM)); break;
            case Rules.WingChanged e: Berths.Add((t, e.Unit, Enum.Parse<Berth>(e.State.ToString()))); break;
            case Rules.FieldChanged e: Fields.Add((t, e.Ship, e.On)); break;
            case Rules.BeamChanged e: Beams.Add((t, e.Ship, e.Target, Enum.Parse<Grip>(e.What.ToString()))); break;
            case Rules.ShipLeaving { On: false } e: Jumps.Remove(e.Ship); break;
            case Rules.ShipJumps e: Jumps[e.Ship] = e.At * Tick; break;
            case Rules.ShipLeft e: Lefts.Add((t, e.Ship)); break;
            case Rules.ShipArrived e: Arrivals.Add((t, e.Ship, Place(e.X, e.Y), e.Heading / 1e6f)); break;
        }
    }
}
