using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The second check of order 162, by somebody who has read the sheet (80-real-shells, 3 and 6) and not how the picture is made: the shells that are drawn, laid beside what the battle itself wrote down. --headless ... --space-trial laid [for=90] [speed=2] [setup=...]
public partial class SpaceFilm
{
    /// <summary>One shell. From the battle's own record: where it is at Fired, metres on the field, how fast it flies, when it is gone, and what stopped it where. From the pictures: every place where it was drawn, and where the hull burned first.</summary>
    sealed class Laying
    {
        public int Turn, Shell, By; public string Mount; public bool Heavy; public float Fired, Gone; public Vector3 At, Speed; public (float T, Vector3 At, Rules.ShellEnd End)? Met; public readonly List<(float T, Vector3 Head)> Seen = new(); public Vector3? Burns;
        public Vector3 Place(float t) => At + Speed * (t - Fired); public override string ToString() => $"shell {Turn}.{Shell}, fired at {Fired:0.0} s";
    }

    /// <summary>Every heavy shell is drawn on one straight line at one speed, where the battle has it at that moment, and ends when and where the battle ends it. Nothing is drawn that is not in the record, and nothing in the record is missing in the pictures.</summary>
    IEnumerable<int> Laid()
    {
        Engine.MaxFps = 60; if (_c.Paused) { Hit(Key.Space); foreach (int i in Wait(0.3f)) yield return i; } var leader = new Rules.SimpleEnemy(_c.Side); int led = 0, pictures = 0; float until = _now + F("for", 90), last = 0, begins = _c.Clock; var all = new Dictionary<(int, int), Laying>(); var drawn = _c.Scene.Drawn = new();
        static Vector3 Field(long x, long y) => new(x / 1000f, 0, -y / 1000f); static Vector3 Flown(in Rules.ShellWay w) => new(w.VX / 1e5f, 0, -w.VY / 1e5f); // north is up; micrometres a tick, ten ticks a second
        _c.Hears = events =>
        {
            foreach (var e in events)
                if (e is Rules.TurnFired f) for (int k = 0; k < f.Ways.Length; k++) all[(f.N, k)] = new Laying { Turn = f.N, Shell = k, By = f.Ship, Mount = f.Mount, Heavy = f.Gun == Rules.GunKind.Heavy, Fired = f.FromTick / 10f, Gone = f.Ways[k].Last / 10f, At = Field(f.Ways[k].X, f.Ways[k].Y), Speed = Flown(f.Ways[k]) };
                else if (e is Rules.TurnLanded l) foreach (var q in l.Strikes) if (all.TryGetValue((l.N, q.Shell), out var s)) { Check("a shell strikes once", s.Met == null, $"{s}"); s.Met = ((l.Tick - 1 + q.Part / 1000f) / 10, Field(q.X, q.Y), l.End); }
        };
        while (_now < until && View.Result == null)
        {
            _c.Host.Speed = F("speed", 2); if (View.Tick > led) { led = View.Tick; foreach (var o in leader.Think(View)) _c.Host.Give(o); }
            drawn.Clear(); yield return 0; if (_c.Paused) { Hit(Key.Space); continue; } pictures++; last = _c.Clock;
            foreach (var (what, shot, _, at) in drawn)
            {
                if (what is not ("shell" or "impact") || !all.TryGetValue((shot / 8, shot % 8), out var s)) { if (what == "shell") Check("nothing is drawn that is not in the record", false, $"shot {shot} at {last:0.0} s"); continue; }
                if (what == "impact") s.Burns ??= at; else if (s.Seen.Count == 0 || s.Seen[^1].Head != at) s.Seen.Add((last, at)); // where it waits for a moment for the battle to say what it does, it is one place
            }
        }
        _c.Hears = null; static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length(); static string Of(IEnumerable<float> v) { var o = v.Order().ToArray(); return o.Length == 0 ? "none" : $"half {o[o.Length / 2]:0.0}, 95 of 100 {o[(int)(o.Length * 0.95f)]:0.0}, 99 of 100 {o[(int)(o.Length * 0.99f)]:0.0}, most {o[^1]:0.0}"; }
        var heavy = all.Values.Where(s => s.Heavy && s.Fired > begins + 0.2f && (s.Met?.T ?? s.Gone) < last - 1).ToArray(); List<float> bends = new(), speeds = new(), off = new(), ends = new(), beside = new(), late = new(), burns = new();
        foreach (var s in heavy)
        {
            float end = s.Met?.T ?? s.Gone; if (end - s.Fired < 0.1f) continue; Check("every shell of the record is drawn", s.Seen.Count > 0, $"{s}, {end - s.Fired:0.0} s in the air"); if (s.Seen.Count < 3) continue;
            var (t0, a) = s.Seen[0]; var (t1, b) = s.Seen[^2]; var way = (b - a).Normalized(); float fast = (b - a).Length() / (t1 - t0), bend = s.Seen.Max(q => ((q.Head - a) - way * (q.Head - a).Dot(way)).Length()), uneven = s.Seen.SkipLast(1).Max(q => Math.Abs((q.Head - a).Dot(way) - fast * (q.T - t0))), far = s.Seen.SkipLast(1).Max(q => Flat(q.Head - s.Place(q.T)));
            bends.Add(bend); speeds.Add(uneven); off.Add(far); Check("no bend", bend < 0.5f, $"{s}: {bend:0.00} m beside its line"); Check("one speed", uneven < 1, $"{s}: {uneven:0.0} m"); Check("where the battle has it at that moment", far < 45, $"{s}: {far:0} m");
            var d = s.Speed.Normalized(); var at = s.Met?.At ?? s.Place(s.Gone); float on = (s.Seen[^1].Head - at).Dot(d), aside = Math.Abs((s.Seen[^1].Head - at).Dot(d.Cross(Vector3.Up))); beside.Add(aside); if (s.Met is { End: not Rules.ShellEnd.Rock }) ends.Add(Math.Max(0, on)); late.Add(s.Seen[^1].T - end);
            Check("it ends on the line on which the battle ends it", aside < 45, $"{s}: {aside:0} m beside"); if (s.Met == null) Check("who meets nobody flies on to the end", s.Seen[^1].T > s.Gone - 0.15f, $"{s}: last seen at {s.Seen[^1].T:0.0}, gone at {s.Gone:0.0} s");
            if (s.Met is { End: not Rules.ShellEnd.Rock } && s.Burns is { } fire) burns.Add(Flat(fire - at));
        }
        var pulse = all.Values.Where(s => !s.Heavy && s.Met is { End: not Rules.ShellEnd.Rock } && s.Burns != null).Select(s => Flat(s.Burns.Value - s.Met.Value.At)).ToArray();
        if (Opt("csv", "") is { Length: > 0 } csv)
            System.IO.File.WriteAllLines(csv, heavy.Where(s => s.Seen.Count > 2).Select(s =>
            {
                var d = s.Speed.Normalized(); var side = d.Cross(Vector3.Up); string At((float T, Vector3 Head) q) => FormattableString.Invariant($"{q.T - s.Fired:0.000},{(q.Head - s.Place(q.T)).Dot(d):0},{(q.Head - s.Place(q.T)).Dot(side):0},{q.Head.Y:0}");
                return FormattableString.Invariant($"{s.Turn}.{s.Shell},{(s.By < 0 ? "?" : _c.Log.Units[s.By].Class)},{s.Mount},{s.Fired:0.0},{(s.Met?.T ?? s.Gone) - s.Fired:0.00},{s.Met?.End.ToString() ?? "passed"},{At(s.Seen[0])},{At(s.Seen[^2])},{(s.Seen[^1].T - s.Fired):0.00},{(s.Met is { } m ? (s.Seen[^1].Head - m.At).Dot(d) : 0):0}");
            }).Prepend("shell,by,mount,fired,flies,end,t0,on0,aside0,up0,t1,on1,aside1,up1,last,beyond"));
        GD.Print($"{pictures} pictures from {begins:0} to {last:0} s, {heavy.Length} heavy shells, {bends.Count} of them in three pictures or more, {heavy.Sum(s => s.Seen.Count)} places: {heavy.Count(s => s.Met is { End: not Rules.ShellEnd.Rock })} on hulls, {heavy.Count(s => s.Met is { End: Rules.ShellEnd.Rock })} on rocks, {heavy.Count(s => s.Met == null)} past everybody.");
        GD.Print($"Metres off the straight line: {Of(bends)}.\nMetres off one speed: {Of(speeds)}.\nMetres between the picture and the battle at the same moment: {Of(off)}.\nMetres drawn beyond the edge of the hull: {Of(ends)}.\nMetres beside the place where the battle ends it: {Of(beside)}.\nSeconds after its end: {Of(late)}.\nMetres from there to the fire on the hull: {Of(burns)}.\nThe same for {pulse.Length} pulse shells: {Of(pulse)}.");
        Check("there were shells enough", bends.Count >= (int)F("least", 1000), $"{bends.Count}");
    }
}
