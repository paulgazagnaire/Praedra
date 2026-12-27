using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of how squadrons come home (board order 186): --space-trial home [own="Decree(Sickle*2)+Writ" foe=... from=degrees]
public partial class SpaceFilm
{
    /// <summary>
    /// A carrier with an enemy near it that can fire at squadrons: its squadrons are called home. They come in from the side that lies away from that enemy, are drawn flying through no engine flame, and land. rule: m7-space-battle §14.3 (Recall)
    /// </summary>
    IEnumerable<int> ComesHome()
    {
        foreach (string own in Opt("own", "Decree(Sickle*2)+Writ|Mandate(Sickle*3 Thresher*3)+Writ").Split('|'))
        {
            RemoveChild(_c); _c.QueueFree();
            AddChild(_c = new SpaceCommand { Setup = "home", Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Against = new Nobody(), Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse(own), Rules.SpaceFleet.Parse(Opt("foe", "Rake+Wasp*2"))] } }); MoveChild(_c, 0);
            while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
            int big = _c.Log.Ships.Where(s => s.Hand).OrderByDescending(s => s.Length).First().Id, near = -1; string name = _c.Log.Ships[big].Class; int[] Out() => [.. View.Fighters.Where(f => f.Side == View.Side && f.Motion != null).Select(f => f.Id)];
            // to 4.5 km from the nearest enemy, its bow on it, and everybody out
            foreach (int s in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(s, (s == big ? 0 : 1_200_000, 0))); _c.Host.Give(Rules.SpaceOrder.Launch(big));
            float Far() { var s = View.Ship(big); if (s == null || View.Ships.All(e => e.Side == View.Side)) return 99; var e = View.Ships.Where(e => e.Side != View.Side).MinBy(e => Km(e.Motion, s.Motion)); near = e.Id; return Km(e.Motion, s.Motion); }
            if (_c.Paused) Hit(Key.Space); float wish = F("km", 4.5f); bool sent = false; while (Far() > wish && _c.Clock < 200 && View.Result == null) { if (_c.Paused) Hit(Key.Space); if (!sent && near >= 0) { sent = true; var e = View.Ship(near).Motion; _c.Host.Give(Rules.SpaceOrder.Move(big, (e.Xmm, e.Ymm))); } yield return 0; }
            if (near < 0 || Far() > wish + 1) { Check($"{name}: an enemy is near", false, $"{Far():0.0} km after {_c.Clock:0} s"); continue; }
            // it flies on past the enemy, so that its engines burn
            var foe = View.Ship(near).Motion; var at = View.Ship(big).Motion; var past = new Vector2(foe.Xmm - at.Xmm, foe.Ymm - at.Ymm).Normalized().Rotated(Mathf.DegToRad(F("turn", 60))) * 9e6f; _c.Host.Give(Rules.SpaceOrder.Move(big, (at.Xmm + (long)past.X, at.Ymm + (long)past.Y))); foreach (int i in Wait(F("wait", 6))) yield return i; if (View.Ship(near) is { } there) foe = there.Motion;
            int[] flew = Out(); Check($"{name}: its squadrons are out", flew.Length > 0, $"{flew.Length}"); _c.Host.Give(Rules.SpaceOrder.Recall(big)); var ship = _c.Scene.Ships[big]; var k = ship.Kind; float len = System.Math.Min(0.6f * k.Length, 500) / 0.93f; float called = _c.Clock; int n = 0; var burnt = new List<string>(); var sides = new List<string>(); var seen = new HashSet<int>(); float shot = 0;
            for (float until = called + 60; _c.Clock < until && Out().Length > 0 && View.Ship(big) != null;)
            {
                if (_c.Paused) Hit(Key.Space); Over(ship.Flight.Place(_c.Clock), F("across", 8500), 0); yield return 0; float t = _c.Clock; var pose = ship.Flight.Pose(t); var back = pose.AffineInverse();
                foreach (int f in Out())
                {
                    if (_c.Scene.Squadron(f) is not { } q || !q.Flies(t)) continue; var p = back * q.Way(t); // the ship's own axes: +Z is astern
                    if (ship.Flight.Fire(t).Flame > 0.05f) for (int e = 0; e < k.Engines.Length; e++) if (Mathf.Abs(p.X - k.Engines[e].X) < k.Wide[e] * SpaceLook.Unit * 1.6f + 40 && p.Z > k.Length / 2 && p.Z < k.Length / 2 + len) { burnt.Add($"{View.Fighters.First(x => x.Id == f).Class.Name} {f} at {t - called:0.0} s: {p.X:0} beside, {p.Z - k.Length / 2:0} m behind the stern"); break; }
                    if (View.Fighters.First(x => x.Id == f).State == Rules.FighterState.Docking && seen.Add(f))
                    {
                        var mine = View.Ship(big).Motion; float to = Mathf.RadToDeg(Mathf.Abs(new Vector2(foe.Xmm - mine.Xmm, foe.Ymm - mine.Ymm).AngleTo(new Vector2(Now(f).Xmm - mine.Xmm, Now(f).Ymm - mine.Ymm)))); sides.Add($"{to:0}"); Check($"{name}: it comes in on the side away from the enemy", to > 90, $"{to:0} degrees from the enemy");
                    }
                }
                if (seen.Count > 0 && t >= shot && n < 12) { shot = t + F("every", 0.8f); n++; if (Opt("shots", "") != "") foreach (int i in Keep($"home-{name.ToLowerInvariant().Replace(' ', '-')}-{n:00}")) yield return i; }
            }
            Check($"{name}: all of them are home", Out().Length == 0, $"{Out().Length} still out after {_c.Clock - called:0} s"); Check($"{name}: none flies through the engine flames", burnt.Count == 0, $"{burnt.Count} pictures: {string.Join("; ", burnt.Take(4))}"); GD.Print($"{name}: {flew.Length} squadrons home in {_c.Clock - called:0.0} s, from {string.Join(", ", sides)} degrees off the enemy");
        }
        Rules.Motion Now(int f) => View.Fighters.First(x => x.Id == f).Motion ?? default;
        static float Km(Rules.Motion a, Rules.Motion b) => new Vector2(a.Xmm / 1e6f - b.Xmm / 1e6f, a.Ymm / 1e6f - b.Ymm / 1e6f).Length();
    }
}
