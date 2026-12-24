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
public sealed class SpaceLog
{
    public sealed record Circle(Vector2 At, float R);
    public sealed record Ship(int Id, string Class, bool Hand, float Length, float Width, float TopSpeed);
    /// <summary>One ship at one tick. Speed is what it moved with during the tick that ends here. Nose and Swing: degrees and degrees a second, to the right positive, 0 = north, never jumping from 360 to 0.
    /// Main and Jet: 0 to 1. Push: where the jets push the ship, in the same degrees as Nose.</summary>
    public readonly record struct Row(bool There, Vector3 At, Vector3 Speed, float Nose, float Swing, float Main, float Jet, float Push);

    public float Radius { get; private set; }
    public float Tick { get; private set; } = 0.1f;
    /// <summary>Look: how the rock is drawn, when the log says so; null: it is drawn to fill its circle.</summary>
    public readonly List<(string Size, Circle Round, SpaceRocks.Rock Look)> Rocks = new();
    /// <summary>The clouds, each a few circles that run into one another.</summary>
    public readonly List<Circle[]> Gas = new();
    public Ship[] Ships { get; private set; }
    /// <summary>By ship, then by tick.</summary>
    public Row[][] Rows { get; private set; }
    public int Last { get; private set; }
    public float Seconds => Last * Tick;

    public static SpaceLog Read(string path)
    {
        var log = new SpaceLog(); using var file = new StreamReader(path); using var head = JsonDocument.Parse(file.ReadLine() ?? throw new InvalidDataException("empty battle log: " + path)); var h = head.RootElement;
        if (h.GetProperty("log").GetString() != "praedra-space") throw new InvalidDataException("not a log of the space battle: " + path);
        static float M(JsonElement e) => (float)(e.GetDouble() / 1000); static Circle Round(JsonElement c) => new(new Vector2(M(c[0]), -M(c[1])), M(c[2]));
        static SpaceRocks.Rock Look(JsonElement l, string size)
        {
            static Vector3 V(JsonElement e) => new((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble()); var at = V(l.GetProperty("at")) / SpaceLook.Unit;
            return new(l.GetProperty("shape").GetInt32(), new Vector3(at.X, at.Z, -at.Y), (float)l.GetProperty("r").GetDouble() / SpaceLook.Unit, V(l.GetProperty("stretch")), V(l.GetProperty("turn")), Enum.Parse<SpaceRocks.Size>(size, true));
        }
        log.Tick = h.GetProperty("tickMs").GetInt32() / 1000f; log.Radius = M(h.GetProperty("field").GetProperty("radius"));
        foreach (var r in h.GetProperty("rocks").EnumerateArray())
        {
            string size = r.GetProperty("size").GetString(); if (r.TryGetProperty("look", out var look)) { log.Rocks.Add((size, null, Look(look, size))); continue; }
            foreach (var c in r.GetProperty("circles").EnumerateArray()) log.Rocks.Add((size, Round(c), null));
        }
        foreach (var g in h.GetProperty("gas").EnumerateArray()) log.Gas.Add(g.GetProperty("circles").EnumerateArray().Select(Round).ToArray());
        log.Ships = h.GetProperty("ships").EnumerateArray().Where(s => s.GetProperty("kind").GetString() == "ship").Select(s => new Ship(s.GetProperty("id").GetInt32(), s.GetProperty("cls").GetString(), s.GetProperty("side").GetString() == "Hand", M(s.GetProperty("length")), M(s.GetProperty("width")), M(s.GetProperty("topSpeed")))).ToArray();
        // the columns by name: a log may have more of them than this screen knows
        var cols = h.GetProperty("cols").EnumerateArray().Select(c => c.GetString()).ToList(); int C(string n) { int i = cols.IndexOf(n); return i >= 0 ? i : throw new InvalidDataException("the battle log has no column " + n); }
        int id = C("id"), x = C("x"), y = C("y"), nose = C("h"), vx = C("vx"), vy = C("vy"), main = C("main"), jetDir = C("jetDir"), jet = C("jet"), turn = C("turn");
        var place = log.Ships.Select((s, i) => (s.Id, i)).ToDictionary(p => p.Id, p => p.i); var rows = log.Ships.Select(_ => new List<Row>()).ToArray();
        for (string line; (line = file.ReadLine()) != null;)
        {
            if (!line.StartsWith("{\"t\":", StringComparison.Ordinal) || !line.Contains("\"s\":", StringComparison.Ordinal)) continue;
            using var doc = JsonDocument.Parse(line); if (!doc.RootElement.TryGetProperty("s", out var all)) continue;
            foreach (var l in rows) l.Add(default);
            foreach (var u in all.EnumerateArray())
            {
                if (!place.TryGetValue(u[id].GetInt32(), out int i)) continue; var l = rows[i]; float n = M(u[nose]);
                if (l.Count > 1 && l[^2].There) n = l[^2].Nose + Mathf.PosMod(n - l[^2].Nose + 180, 360) - 180;
                l[^1] = new Row(true, new Vector3(M(u[x]), 0, -M(u[y])), new Vector3(M(u[vx]), 0, -M(u[vy])), n, M(u[turn]), M(u[main]), M(u[jet]), M(u[jetDir]));
            }
        }
        log.Rows = rows.Select(l => l.ToArray()).ToArray(); log.Last = log.Rows.Length == 0 ? 0 : log.Rows[0].Length - 1; if (log.Last < 1) throw new InvalidDataException("the battle log has no ticks: " + path);
        return log;
    }
}

/// <summary>
/// One ship's way through a log as the eye wants it: a smooth curve through place and speed instead of straight lines between the tenths, a hull that leans into a bend, and how long its
/// engines have burned. Everything is a function of the moment alone, so any moment can be drawn without the ones before it.
/// </summary>
public sealed class SpaceFlight
{
    readonly SpaceLog.Row[] _r; readonly float _dt; public readonly SpaceLog.Ship Ship;
    readonly List<(float From, float To, float Full)> _burns = new(); // seconds; Full: the last moment it still burned hard
    readonly float _leanMost, _leanSlow, _swingFull;

    public SpaceFlight(SpaceLog log, int ship)
    {
        Ship = log.Ships[ship]; _r = (SpaceLog.Row[])log.Rows[ship].Clone(); _dt = log.Tick;
        // where it is not there (yet, or no more) it waits at its nearest place, so that nothing of it is ever drawn from the middle of the field
        int first = Array.FindIndex(_r, r => r.There), last = Array.FindLastIndex(_r, r => r.There); if (first < 0) first = last = 0;
        for (int k = 0; k < _r.Length; k++) if (!_r[k].There) { var near = _r[Math.Clamp(k, first, last)]; _r[k] = near with { There = false, Speed = default, Swing = 0, Main = 0, Jet = 0 }; }
        for (int k = 1; k < _r.Length; k++)
        {
            if (_r[k].Main <= 0) continue; int a = k, full = k; for (; k < _r.Length && _r[k].Main > 0; k++) if (_r[k].Main >= 0.85f * _r[full].Main) full = k;
            _burns.Add(((a - 1) * _dt, (k - 1) * _dt, full * _dt));
        }
        // the lean is for the eye only: up to 20 degrees for a Wasp (215 m), 5 for a Mandate (900 m), soft at both ends, slower on a big ship
        _leanMost = Math.Clamp(4300 / Ship.Length, 2, 20); _leanSlow = 0.22f + Ship.Length / 1000 * 0.55f; _swingFull = 2280 / Ship.Length;
    }

    public IReadOnlyList<(float From, float To, float Full)> Burns => _burns;
    public bool There(float t) => At(Tick(t)).There;
    int Tick(float t) => (int)MathF.Ceiling(t / _dt - 1e-3f);
    SpaceLog.Row At(int k) => _r[Math.Clamp(k, 0, _r.Length - 1)];

    // the speed at a tick itself: a row holds the speed of the tick that ends there
    Vector3 Speed(int k) => k <= 0 ? At(0).Speed : k >= _r.Length - 1 ? At(k).Speed : (At(k).Speed + At(k + 1).Speed) * 0.5f;
    float Swing(int k) => k <= 0 ? At(0).Swing : k >= _r.Length - 1 ? At(k).Swing : (At(k).Swing + At(k + 1).Swing) * 0.5f;

    public Vector3 Place(float t)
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
    (int, float) Part(float t) { float x = Math.Clamp(t / _dt, 0, _r.Length - 1); int k = Math.Min((int)x, _r.Length - 2); return (k, x - k); }

    /// <summary>Degrees to the right the hull leans: what the swing was over the last moments, the newest least, so that it neither starts nor ends with a jerk.</summary>
    public float Lean(float t)
    {
        float sum = 0, all = 0; for (int i = 0; i < 24; i++) { float ago = (i + 0.5f) / 24 * 6 * _leanSlow, w = ago * MathF.Exp(-ago / _leanSlow); sum += w * Swing(t - ago); all += w; }
        return _leanMost * Math.Clamp(sum / all / _swingFull, -1, 1);
    }

    /// <summary>How hard the main engines push at this moment, 0 to 1, just as the log has it.</summary>
    public float Main(float t) => Math.Max(0, At(Tick(t)).Main);
    public (float power, float push) Jet(float t) { var r = At(Tick(t)); return (r.Jet, r.Push); }
    /// <summary>How long the engines have been burning without a break (seconds); less than 0: they are dark.</summary>
    public float Burning(float t) { foreach (var b in _burns) if (t > b.From + 1e-4f && t <= b.To + 1e-4f) return t - b.From; return -1; }

    /// <summary>How long the flame is, in ship lengths (check M7): 0.6 at the order, 0.4 after a second, 0.25 after two, then 0.12. It shoots out within a quarter of a second (M2) and stands in full after a third (L15).</summary>
    public static float Flame(float burning)
    {
        if (burning <= 0) return 0; ReadOnlySpan<float> t = [0, 0.10f, 0.32f, 0.45f, 1, 2, 3.5f], v = [0.03f, 0.10f, 0.6f, 0.6f, 0.4f, 0.25f, 0.125f];
        for (int i = 1; i < t.Length; i++) if (burning < t[i]) { float f = (burning - t[i - 1]) / (t[i] - t[i - 1]); return Mathf.Lerp(v[i - 1], v[i], i < 4 ? f : f * (1.5f - 0.5f * f)); }
        return v[^1];
    }
}
