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
        public int Turn, Shell, By; public string Mount; public bool Heavy; public float Fired, Gone; public Vector3 At, Speed; public (float T, Vector3 At, Rules.ShellEnd End, int Ship, float Along, float Across)? Met; public readonly List<(float T, Vector3 Head)> Seen = new(); public (Vector3 At, float Off, float Along)? Burns; public float Inside = -1; // the last picture in which it was in a ship of its own side
        public Vector3 Place(float t) => At + Speed * (t - Fired); public override string ToString() => $"shell {Turn}.{Shell}, fired at {Fired:0.0} s";
    }

    /// <summary>Every heavy shell is drawn on one straight line at one speed, where the battle has it at that moment, and ends when and where the battle ends it. Nothing is drawn that is not in the record, and nothing in the record is missing in the pictures.</summary>
    IEnumerable<int> Laid()
    {
        Engine.MaxFps = 60; if (_c.Paused) { Hit(Key.Space); foreach (int i in Wait(0.3f)) yield return i; } var leader = new Rules.SimpleEnemy(_c.Side); int led = 0; var pictures = new List<float>(); float until = _now + F("for", 90), last = 0, begins = _c.Clock; var all = new Dictionary<(int, int), Laying>(); var drawn = _c.Scene.Drawn = new();
        static Vector3 Field(long x, long y) => new(x / 1000f, 0, -y / 1000f); static Vector3 Flown(in Rules.ShellWay w) => new(w.VX / 1e5f, 0, -w.VY / 1e5f); // north is up; micrometres a tick, ten ticks a second
        // a place on the field as a ship sees it, by the battle's own numbers: half its length, how far ahead of its middle the place lies, and how far beyond its side
        (float Half, float Ahead, float Beyond) Lies(Rules.ShipView q, Vector3 at) { var u = _c.Log.Units[q.Id]; float turn = q.Motion.H / (float)Rules.SpaceMath.Turn * Mathf.Tau; var bow = new Vector3(Mathf.Sin(turn), 0, -Mathf.Cos(turn)); var d = at - Field(q.Motion.Xmm, q.Motion.Ymm); d.Y = 0; return (u.Length / 2, d.Dot(bow), Math.Abs(d.Dot(bow.Cross(Vector3.Up))) - u.Width / 2); }
        _c.Hears = events =>
        {
            foreach (var e in events)
                if (e is Rules.TurnFired f) for (int k = 0; k < f.Ways.Length; k++) all[(f.N, k)] = new Laying { Turn = f.N, Shell = k, By = f.Ship, Mount = f.Mount, Heavy = f.Gun == Rules.GunKind.Heavy, Fired = f.FromTick / 10f, Gone = f.Ways[k].Last / 10f, At = Field(f.Ways[k].X, f.Ways[k].Y), Speed = Flown(f.Ways[k]) };
                else if (e is Rules.TurnLanded l) foreach (var q in l.Strikes) if (all.TryGetValue((l.N, q.Shell), out var s)) { Check("a shell strikes once", s.Met == null, $"{s}"); s.Met = ((l.Tick - 1 + q.Part / 1000f) / 10, Field(q.X, q.Y), l.End, l.End == Rules.ShellEnd.Rock ? -1 : l.Target, q.Along / 1000f, q.Across / 1000f); }
        };
        while (_now < until && View.Result == null)
        {
            _c.Host.Speed = F("speed", 2); if (View.Tick > led) { led = View.Tick; foreach (var o in leader.Think(View)) _c.Host.Give(o); }
            drawn.Clear(); yield return 0; if (_c.Paused) { Hit(Key.Space); continue; } last = _c.Clock; if (pictures.Count == 0 || last > pictures[^1]) pictures.Add(last);
            foreach (var (what, shot, _, at) in drawn)
            {
                if (what is not ("shell" or "impact") || !all.TryGetValue((shot / 8, shot % 8), out var s)) { if (what == "shell") Check("nothing is drawn that is not in the record", false, $"shot {shot} at {last:0.0} s"); continue; }
                if (what == "impact") { if (s.Burns == null && s.Met is { Ship: >= 0 } hit && last > hit.T - 0.2f && last < hit.T + 0.9f && View.Ship(hit.Ship) is { } foe) { var (half, ahead, wide) = Lies(foe, at); s.Burns = (at, Math.Max(Math.Abs(ahead) - half, wide), Math.Abs(ahead - hit.Along * 2 * half)); } }
                else if (s.Seen.Count == 0 || s.Seen[^1].Head != at) s.Seen.Add((last, at)); // where it waits for a moment for the battle to say what it does, it is one place
                if (what == "shell" && s.By >= 0 && View.Ships.Any(q => q.Id != s.By && _c.Log.Units[q.Id].Hand == _c.Log.Units[s.By].Hand && Lies(q, at) is var (half, ahead, beyond) && Math.Abs(ahead) < half && beyond < 0)) s.Inside = last;
            }
        }
        _c.Hears = null; static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length(); static string Of(IEnumerable<float> v) { var o = v.Order().ToArray(); return o.Length == 0 ? "none" : $"half {o[o.Length / 2]:0.0}, 95 of 100 {o[(int)(o.Length * 0.95f)]:0.0}, 99 of 100 {o[(int)(o.Length * 0.99f)]:0.0}, most {o[^1]:0.0}"; }
        var heavy = all.Values.Where(s => s.Heavy && s.Fired > begins + 0.2f && (s.Met?.T ?? s.Gone) < last - 1).ToArray(); List<float> bends = new(), speeds = new(), off = new(), ends = new(), beside = new(), late = new(), burns = new(), along = new(), high = new(), near = new(), distant = new(); List<(bool, string)> climbs = new(), strikes = new(), fires = new(), shown = new();
        foreach (var s in heavy)
        {
            float end = s.Met?.T ?? s.Gone; var times = pictures.Where(t => t > s.Fired + 0.2f && t < end - 0.05f).ToArray(); if (times.Length == 0) continue; // no picture in that time: the computer was busy
            shown.Add((s.Seen.Count > 0, $"{s}, {end - s.Fired:0.0} s in the air")); if (s.Seen.Count < 4) continue;
            var (t0, a) = s.Seen[0]; var (t1, b) = s.Seen[^2]; var way = (b - a).Normalized(); float fast = (b - a).Length() / (t1 - t0), bend = s.Seen.Max(q => ((q.Head - a) - way * (q.Head - a).Dot(way)).Length()), uneven = s.Seen.SkipLast(1).Max(q => Math.Abs((q.Head - a).Dot(way) - fast * (q.T - t0))), far = s.Seen.SkipLast(1).Max(q => Flat(q.Head - s.Place(q.T)));
            bends.Add(bend); speeds.Add(uneven); off.Add(far); Check("no bend", bend < 0.5f, $"{s}: {bend:0.00} m beside its line"); Check("one speed", uneven < 1, $"{s}: {uneven:0.0} m"); float up = s.Seen.Max(q => Math.Abs(q.Head.Y)); high.Add(up); climbs.Add((up < 1500, $"{s}: {up:0} m high"));
            var d = s.Speed.Normalized(); var at = s.Met?.At ?? s.Place(s.Gone); float on = (s.Seen[^1].Head - at).Dot(d), aside = Math.Abs((a + way * fast * (end - t0) - at).Dot(d.Cross(Vector3.Up))); beside.Add(aside); if (s.Met is { End: not Rules.ShellEnd.Rock }) ends.Add(Math.Max(0, on)); late.Add(s.Seen[^1].T - end);
            if (s.Met != null) strikes.Add((aside < 45, $"{s}: {aside:0} m beside")); else Check("who meets nobody flies on to the end", s.Seen[^1].T >= times[^1] - 0.01f, $"{s}: last seen at {s.Seen[^1].T:0.0}, gone at {s.Gone:0.0} s");
            if (s.Burns is { } fire) { burns.Add(fire.Off); along.Add(fire.Along); (end - s.Fired < 0.95f ? near : distant).Add(Fire(s)); fires.Add((Fire(s) < 60, $"{s}: {Fire(s):0} m")); Check("the fire is on the ship that the battle says", fire.Off < 60, $"{s}: {fire.Off:0} m off it"); }
        }
        var pulse = all.Values.Where(s => !s.Heavy && s.Burns != null).ToArray(); foreach (var s in pulse) Check("a pulse shell's sparks are on the ship that the battle says", s.Burns.Value.Off < 60, $"{s}: {s.Burns.Value.Off:0} m off it");
        var spared = all.Values.Where(s => s.By >= 0 && s.Met is { Ship: >= 0 } m && !_c.Log.IsCraft(m.Ship) && _c.Log.Units[m.Ship].Hand == _c.Log.Units[s.By].Hand).ToArray(); GD.Print($"{spared.Length} shells ended at a ship of their own side, {spared.Count(s => !s.Heavy)} of them from pulse guns: {string.Join(", ", spared.GroupBy(s => s.Met.Value.End).Select(g => $"{g.Key} {g.Count()}"))}."); // order 169; Gone: at a wreck that still burns
        foreach (var s in spared) Check("a shell that a friend stops does nothing and shows nothing", s.Met.Value.End is Rules.ShellEnd.Own or Rules.ShellEnd.Gone && s.Burns == null, $"{s}: {s.Met.Value.End}, {(s.Burns == null ? "nothing drawn" : "a hit drawn")}");
        var through = heavy.Where(s => s.Inside > 0 && s.Seen.Count >= 4).ToArray(); GD.Print($"{through.Length} heavy shells flew over a ship of their own side, {through.Count(s => s.Seen[^1].T > s.Inside + 0.1f)} of them were seen beyond it."); // order 169: a friend is no wall
        if (!View.Data.Params.FriendsStopShells) foreach (var s in through) Check("a shell flies on through a friend", s.Met is { End: Rules.ShellEnd.Rock } || s.Seen[^1].T > s.Inside || !pictures.Any(q => q > s.Inside && q < (s.Met?.T ?? s.Gone) - 0.05f) /* no picture in that time: the computer was busy */, $"{s}: last seen in the ship at {s.Inside:0.00} s, {(s.Met is { } m ? $"{m.End} at {m.T:0.00} s" : $"gone at {s.Gone:0.00} s")}");
        // how far the fire lies from the line on which the shell was drawn; flat: as seen from straight above
        static float Fire(Laying s, bool flat = false) { if (s.Burns is not { } b) return -1; var w = s.Seen[^2].Head - s.Seen[0].Head; var d = b.At - s.Seen[0].Head; if (flat) w.Y = d.Y = 0; return (d - w.Normalized() * d.Dot(w.Normalized())).Length(); }
        if (Opt("csv", "") is { Length: > 0 } csv)
            System.IO.File.WriteAllLines(csv, heavy.Where(s => s.Seen.Count > 3).Select(s =>
            {
                var d = s.Speed.Normalized(); var side = d.Cross(Vector3.Up); string At((float T, Vector3 Head) q) => FormattableString.Invariant($"{q.T - s.Fired:0.000},{(q.Head - s.Place(q.T)).Dot(d):0},{(q.Head - s.Place(q.T)).Dot(side):0},{q.Head.Y:0}");
                return FormattableString.Invariant($"{s.Turn}.{s.Shell},{(s.By < 0 ? "?" : _c.Log.Units[s.By].Class)},{s.Mount},{s.Fired:0.0},{(s.Met?.T ?? s.Gone) - s.Fired:0.00},{s.Met?.End.ToString() ?? "passed"},{At(s.Seen[0])},{At(s.Seen[^2])},{(s.Seen[^1].T - s.Fired):0.00},{(s.Met is { } m ? (s.Seen[^1].Head - m.At).Dot(d) : 0):0},{(s.Met is { Ship: >= 0 } h ? _c.Log.Units[h.Ship].Class : "")},{(s.Met is { } g ? g.Along * 1000 : 0):0},{(s.Met is { } c ? c.Across * 1000 : 0):0},{Fire(s):0},{Fire(s, true):0},{(s.Burns is { } b ? b.At.Y : 0):0},{s.Burns?.Along ?? -1:0},{s.Burns?.Off ?? -1:0}");
            }).Prepend("shell,by,mount,fired,flies,end,t0,on0,aside0,up0,t1,on1,aside1,up1,last,beyond,target,along,across,fireline,fireflat,firehigh,firealong,fireoff"));
        GD.Print($"{pictures.Count} pictures from {begins:0} to {last:0} s, {heavy.Length} heavy shells, {bends.Count} of them in four pictures or more, {heavy.Sum(s => s.Seen.Count)} places: {heavy.Count(s => s.Met is { End: not Rules.ShellEnd.Rock })} on hulls, {heavy.Count(s => s.Met is { End: Rules.ShellEnd.Rock })} on rocks, {heavy.Count(s => s.Met == null)} past everybody.");
        GD.Print($"Metres off the straight line: {Of(bends)}.\nMetres off one speed: {Of(speeds)}.\nMetres between the picture and the battle at the same moment: {Of(off)}.\nMetres above or below the field: {Of(high)}.\nMetres drawn beyond the edge of the hull: {Of(ends)}.\nMetres beside the place where the battle ends it: {Of(beside)}.\nSeconds after its end: {Of(late)}.\nMetres from the fire to the ship it belongs to: {Of(burns)}; along the hull from the place the battle says: {Of(along)}.\nMetres from the line of the shell to the fire, strikes under a kilometre ({near.Count}): {Of(near)}; the others ({distant.Count}): {Of(distant)}.\nOff the ship and along the hull for {pulse.Length} pulse shells: {Of(pulse.Select(s => s.Burns.Value.Off))}; {Of(pulse.Select(s => s.Burns.Value.Along))}.");
        GD.Print($"The slowest pictures (news, scene, pointer, question, lines, lists): {string.Join("; ", _c.Slowest.OrderDescending().Take(6).Select(q => $"{q.Took:0} ms at {q.At:0} s: {q.Of}"))}.");
        // the picture guesses who will be struck, and how high that hull lies then: that cannot always come true
        void Most(string what, List<(bool Good, string Says)> each, float share) { var bad = each.Where(q => !q.Good).ToArray(); Check($"{what}, {share * 100:0} of 100", bad.Length <= each.Count * (1 - share), $"{bad.Length} of {each.Count}: {string.Join("; ", bad.Take(4).Select(q => q.Says))}"); }
        Most("every shell of the record is drawn (one that begins inside a hull is not)", shown, 0.99f); Most("it does not climb past the camera", climbs, 0.95f); Most("it strikes on the line on which the battle has it strike", strikes, 0.97f); Most("it ends where the fire is", fires, 0.8f);
        Check("there were shells enough", bends.Count >= (int)F("least", 1000), $"{bends.Count}");
    }
}
