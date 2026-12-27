using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of order 162 (Paul: "once a projectile leaves the barrel, it is not connected to the ship and targeting system, it flys straight"): --headless ... --space-trial shells [rate=60] [for=50] [setup=...]
public partial class SpaceFilm
{
    /// <summary>
    /// A battle by the game's own clock (see Steady), and every heavy shell in every picture of it: it stays on one straight line, flies at one speed, never goes back, is not drawn beyond the hull it strikes, is there in every picture until it strikes,
    /// ends where the rules say that it struck, and burns on the hull there.
    /// </summary>
    IEnumerable<int> Shells()
    {
        int rate = (int)F("rate", 60); Engine.MaxFps = rate; if (_c.Paused) { Hit(Key.Space); foreach (int i in Wait(0.3f)) yield return i; } var leader = new Rules.SimpleEnemy(_c.Side); int led = 0, pictures = 0; float until, back = 0, off = 0;
        _c.Host.Speed = 4; for (float limit = _now + 60; _now < limit && !_c.Log.Shots.Any(q => q.Way != null);) { if (View.Tick > led) { led = View.Tick; foreach (var o in leader.Think(View)) _c.Host.Give(o); } yield return 0; if (_c.Paused) Hit(Key.Space); } _c.Host.Speed = 1; until = _now + F("for", 50); // four times as fast until the first shell
        var before = new Dictionary<int, (float T, Vector3 Head, Vector3 From, Vector3 Speed)>(); var last = new Dictionary<int, (float T, int Picture)>(); var ends = new Dictionary<int, (int Pictures, float Seconds)>(); _c.Scene.Drawn = new(); _c.Scene.Lifted = new(); var lifts = new Dictionary<int, (float Along, float Up)>(); var sights = new Dictionary<(bool You, SpaceScene.Sight Seen), (int Pictures, HashSet<int> Shells)>(); int liftedShells = 0; float high = 0; var pops = new List<string>();
        while (_now < until && View.Result == null)
        {
            if (View.Tick > led) { led = View.Tick; foreach (var o in leader.Think(View)) _c.Host.Give(o); }
            yield return 0; if (_c.Paused) { Hit(Key.Space); before.Clear(); last.Clear(); _c.Scene.Drawn.Clear(); continue; } pictures++; float now = _c.Clock;
            foreach (var (what, n, _, _) in _c.Scene.Drawn) if (what == "shell") last[n] = (now, pictures); else if (what == "impact" && last.Remove(n, out var l)) ends[n] = (pictures - l.Picture - 1, now - l.T); _c.Scene.Drawn.Clear();
            foreach (var (n, you, along, up, seen) in _c.Scene.Lifted) // over the deck of a friend (order 191)
            {
                var c = sights.GetValueOrDefault((you, seen), (0, new HashSet<int>())); c.Item2.Add(n); sights[(you, seen)] = (c.Item1 + 1, c.Item2); high = Math.Max(high, up); if (up > 0 && (!lifts.TryGetValue(n, out var was) || was.Up <= 0)) liftedShells++;
                if (lifts.TryGetValue(n, out var old) && Math.Abs(up - old.Up) > 120 + Math.Max(up, old.Up) * 1.5f * (along - old.Along) / 60) pops.Add($"shell {n} from {old.Up:0} m to {up:0} m within {along - old.Along:0} m at {now:0.00} s"); lifts[n] = (along, up); // it rises and comes down over 60 m of its way at least; less than 120 m at once is one or two hundredths of its size, and whether a hull hides it is asked above
            }
            _c.Scene.Lifted.Clear();
            foreach (var (n, from, speed, head) in _c.Scene.Heads(now))
            {
                if (before.TryGetValue(n, out var a))
                {
                    float dt = now - a.T, fast = speed.Length(); var d = speed / fast; float on = (head - a.Head).Dot(d), beside = ((head - from) - d * (head - from).Dot(d)).Length(); back = Math.Min(back, on); off = Math.Max(off, beside);
                    Check("a shell stays on its line", a.From == from && a.Speed == speed && beside < 0.5f, $"shell {n} at {now:0.00} s: {beside:0.0} m beside it"); Check("a shell never flies faster than it does", on < fast * dt + 1, $"shell {n} at {now:0.00} s: {on:0} m in {dt:0.000} s"); Check("a shell does not jump back", on > -30, $"shell {n} at {now:0.00} s: {-on:0} m");
                }
                before[n] = (now, head, from, speed);
            }
        }
        var all = _c.Scene.Straights; var met = _c.Log.Shots.Concat(_c.Log.WingShots).Where(s => s.Way != null && s.Gun == SpaceLog.Gun.Heavy).ToArray(); float[] beyond = all.Select(a => a.Beyond).Order().ToArray(), aside = all.Select(a => a.Aside).Order().ToArray(), burns = all.Select(a => a.Beside).Order().ToArray(); string Of(float[] v) => v.Length == 0 ? "none" : $"half {v[v.Length / 2]:0}, 95 of 100 {v[(int)(v.Length * 0.95f)]:0}, most {v[^1]:0}";
        GD.Print($"{pictures} pictures, {met.Length} heavy shells: {met.Count(s => s.End == SpaceLog.End.Rock)} on rocks, {met.Count(s => s.Met != null && s.End != SpaceLog.End.Rock)} on hulls, {met.Count(s => s.End == SpaceLog.End.Missed)} past everybody. Metres drawn beyond the hull before the battle said so: {Of(beyond)}. Beside the place the rules say: {Of(aside)}. From the end of the line to the spot that burns: {Of(burns)}. {all.Count(a => a.Gap)} came through a gap of the model. Farthest back {-back:0} m, farthest off its line {off:0.0} m.");
        foreach (var a in all) Check("it ends where the rules let it strike", a.Aside < 45, $"shell {a.Shot}: {a.Aside:0} m beside; {a.Says}");
        _c.Scene.Lifted = null; foreach (bool you in new[] { true, false }) { (int Pictures, HashSet<int> Shells) Told(SpaceScene.Sight q) => sights.GetValueOrDefault((you, q), (0, new HashSet<int>())); GD.Print($"{(you ? "The player's" : "The enemy's")} heavy shells, in pictures (shells): " + string.Join(", ", Enum.GetValues<SpaceScene.Sight>().Select(q => $"{q} {Told(q).Pictures} ({Told(q).Shells.Count})"))); int all1 = Enum.GetValues<SpaceScene.Sight>().Sum(q => Told(q).Pictures); foreach (var q in new[] { SpaceScene.Sight.Friend, SpaceScene.Sight.OwnShip }) Check(q == SpaceScene.Sight.Friend ? "no friend hides a shell" : "no ship hides the shells of the guns on its own deck", Told(q).Pictures <= all1 * 0.01f, $"{Told(q).Pictures} of {all1}: shells {string.Join(", ", Told(q).Shells.Take(8))}"); }
        GD.Print($"{liftedShells} times a shell was lifted, by {high:0} m at most."); Check("none is lifted or let down at once", pops.Count <= liftedShells * 0.01f, $"{pops.Count} of {liftedShells}: {string.Join("; ", pops.Take(5))}");
        _c.Scene.Drawn = null; GD.Print($"{ends.Count} shells seen until they struck: {ends.Values.Count(o => o.Pictures > 0)} went out before, for {(ends.Count == 0 ? 0 : ends.Values.Max(o => o.Seconds)):0.00} s at most.");
        void Most(string what, IEnumerable<(bool Good, string Says)> each) { var l = each.ToArray(); var bad = l.Where(q => !q.Good).ToArray(); Check(what + ", 95 of 100", l.Length > 0 && bad.Length <= l.Length * 0.05f, $"{bad.Length} of {l.Length}: {string.Join("; ", bad.Take(4).Select(q => q.Says))}"); }
        Most("it is not drawn beyond the hull", all.Select(a => (a.Beyond < 60, $"shell {a.Shot}: {a.Beyond:0} m"))); Most("the hull burns where it ends", all.Where(a => !a.Gap).Select(a => (a.Beside < 90, $"shell {a.Shot}: {a.Beside:0} m, {a.Says}"))); Most("a shell is in every picture until it strikes", ends.Select(o => (o.Value.Pictures <= 0, $"shell {o.Key}: gone for {o.Value.Pictures} pictures, {o.Value.Seconds:0.00} s, {met.FirstOrDefault(m => m.N == o.Key) switch { { } m => $"fired by {m.From} at {m.Fired:0.0} s, {m.End} {m.At} at {m.Lands:0.0} s, way until {m.Way.Value.Item4:0.0}", _ => "" }}"))); Check("there were shells enough", met.Length >= 100, $"{met.Length}");
    }
}
