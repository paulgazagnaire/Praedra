using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Close-in guns shoot at torpedoes on their way (order 201, rule: m7-space-battle §14.19): --space-trial pairs [seed=1] [off=1] [own=Mandate+Writ*4] [foe=Barricade(Breaker*6)+Rake*2] [for=300] [shots=DIR]
public partial class SpaceFilm
{
    /// <summary>With the switch on: every stream goes at the pair as it is drawn, a pair that is down ends there and then, before it reaches the hull, and nothing burns on the hull for it. With the switch off nothing of it is seen.</summary>
    IEnumerable<int> Pairs1()
    {
        bool on = Opt("off", "") != "1"; string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"); var rules = Rules.SpaceData.Load(data, Rules.SpaceParams.Load(System.IO.Path.Combine(data, "design")) with { CiwsAtTorpedoes = on, CiwsAtTorpedoGuards = on });
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "pairs", Opens = false, StopsAtContact = false, ByHand = Dt, Led = false, FoughtWith = rules, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse(Opt("own", "Mandate+Writ*4")), Rules.SpaceFleet.Parse(Opt("foe", "Barricade(Breaker*6)+Rake*2"))] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; _c.StopsForDying = false; var said = new List<(float At, string Line)>(); bool alone = Opt("part", "") == "alone"; int others = 0, told = 0; float orders = -9; int seen = 0, kept = 0, late = 0, room = 0, close = 0; var stood = new List<float>(); int wide = 0, streams = 0, burns = 0; var fell = new List<(int N, float At, float Lands, Vector3 Place, Vector3 Hull)>();
        while (View.Result == null && _c.Clock < F("for", 300))
        {
            if (_c.Clock - orders > 2) { orders = _c.Clock; Orders(); } if (_c.Paused) Hit(Key.Space); yield return 0; if (_c.Corner.Any(n => n.StartsWith("Torpedoes hit your ") && n.EndsWith(" that escorts it shoots them down."))) { if (told++ == 0 && Opt("shots", "") != "") foreach (int i in Keep("pairs-alone")) yield return i; } if (_c.Scene.Sorties is not { } all) continue;
            for (; seen < all.Met.Count; seen++)
            {
                var (shot, meets, lands, pair) = all.Met[seen]; if (shot.Ship >= 0 && _c.Log.WingShots.LastOrDefault(s => s.N == shot.N)?.At is int target && target != shot.Ship && !(View.Ship(shot.Ship)?.Order is { Kind: Rules.SpaceOrderKind.Escort } o && o.Target == target)) others++; if (shot.Down) fell.Add((shot.N, meets, lands, pair(meets), pair(lands))); if (shot.Down) { float far = pair(meets).DistanceTo(pair(lands)); stood.Add(far); if (pair(shot.At).DistanceTo(pair(lands)) > 700) { room++; if (far < 150) close++; } } if (shot.Down) GD.Print($"     pair {shot.N}: down {meets - shot.At:0.0} s after the shot, {lands - meets:0.0} s before the hull and {pair(meets).DistanceTo(pair(lands)):0} m from it; at the shot {pair(shot.At).DistanceTo(pair(lands)):0} m; ship {shot.Ship}"); if (shot.Down && (meets > lands - 0.09f && lands > shot.At + 0.2f || meets < shot.At)) late++; if (shot.Ship < 0) continue; streams++;
                var turn = _c.Scene.War1.Turns.LastOrDefault(t => t.Shot.Toward != null && t.Shot.N == shot.N && t.Shot.From == shot.Ship); if (turn == null || turn.Rounds.Length == 0) { GD.Print($"     {shot.At:0.0} s: ship {shot.Ship} has no stream at pair {shot.N}"); wide++; continue; }
                float near = turn.Rounds.Min(r => { var way = (r.To - r.From).Normalized(); float t = Math.Min(r.Lands, lands), best = float.MaxValue; for (float s = r.Leaves; s <= r.Ends; s += 0.02f) best = Math.Min(best, (r.From + way * SpaceWar.PairSpeed * (s - r.Leaves)).DistanceTo(pair(s))); return best; }); if (near > 40) { wide++; GD.Print($"     {shot.At:0.0} s: the slugs of ship {shot.Ship} pass {near:0} m from pair {shot.N}, {turn.Rounds.Length} slugs"); }
            }
            foreach (var (n, at, lands, place, _) in fell.Where(f => _c.Clock > f.At - 0.12f && _c.Clock < f.At + 0.05f && f.Place.DistanceTo(f.Hull) > F("far", 300)).Take(1).ToArray()) if (Opt("shots", "") != "" && kept < 6) { kept++; Over(place, 1600, 0); foreach (int i in Keep($"pairs-{kept}-a")) yield return i; Over(place, 1600, 0); foreach (int i in Keep($"pairs-{kept}-b")) yield return i; }
            foreach (string line in _c.Corner.Where(n => n.EndsWith(" torpedoes.") && said.All(s => s.Line != n || _c.Clock - s.At > 20)).ToArray())
            {
                said.Add((_c.Clock, line)); var shots = _c.Log.WingShots.Where(s => s.Gun == SpaceLog.Gun.Torpedo && s.Fired < _c.Clock - 4.4f).OrderBy(s => s.Fired).ToArray(); int from = shots.Length - 1; while (from > 0 && shots[from].Fired - shots[from - 1].Fired < 4.5f) from--; var wave = shots[from..].Select(s => s.N).ToHashSet(); int down = _c.Log.PairShots.Count(s => s.Down && wave.Contains(s.N));
                Check("the news after a wave has the right numbers", line.Contains($" shot down {down * 2} of {wave.Count * 2} torpedoes."), $"{_c.Clock:0.0} s: \"{line}\", {down} of {wave.Count} pairs"); if (Opt("shots", "") != "" && said.Count == 1) foreach (int i in Keep("pairs-news")) yield return i;
            }
            burns += fell.Count(f => _c.Log.WingShots.Any(s => s.N == f.N && s.HullLost > 0));
        }
        GD.Print($"     {(on ? "on" : "off")}, {_c.Clock:0} s, {View.Result?.Reason}: {_c.Log.WingShots.Count(s => s.Gun == SpaceLog.Gun.Torpedo)} pairs dropped, {streams} turns at them that are seen, {fell.Count} down");
        if (!on) { Check("switched off, no gun fires at a torpedo", _c.Log.PairShots.Count == 0, $"{_c.Log.PairShots.Count}"); yield break; }
        Check("only who escorts it, and the ship itself, shoot at them", others == 0, $"{others}"); if (alone) { Check("after the first wave at a ship nobody escorts the news says who could shoot them down", told > 0 && _c.Corner.Count(n => n.StartsWith("Torpedoes hit your ")) <= 1, $"{told}"); yield break; } Check("whoever has escorts is not told to use them", told == 0, $"{told}"); Check("guns fired at torpedoes and some fell", streams > 0 && fell.Count > 0, $"{streams}, {fell.Count}"); Check("a pair that is down ends before it reaches the hull", late == 0, $"{late} of {fell.Count}"); Check("one that was shot at 700 m or more from the hull does not burst on it: 150 m away or more, two bursts wide", room > 0 && close == 0, $"{close} of {room}; all: {string.Join(" ", stood.Order().Select(d => $"{d:0}"))} m"); Check("the stream goes at the pair as it is drawn", wide == 0, $"{wide} of {streams} pass more than 40 m from it"); Check("the news tells it after a wave", said.Count > 0, $"{said.Count} lines"); if (View.Result != null) { for (int i = 0; i < 25 / Dt && _c.CardSays == ""; i++) yield return 0; foreach (int i in Wait(1)) yield return i; int card = System.Text.RegularExpressions.Regex.Matches(_c.CardSays, @"(\d+) torpedoes").Sum(m => int.Parse(m.Groups[1].Value)), all = 2 * _c.Log.PairShots.Count(s => s.Down); Check("and the end card in the rows of the ships that did it", card == all, $"{card} of {all}: {_c.CardSays}"); if (Opt("shots", "") != "") foreach (int i in Keep("pairs-card")) yield return i; } Check("nothing burns on the hull for it", burns == 0, $"{burns}");

        // the big ones go at the nearest big enemy; the small ones escort the first big one, or (part=alone) lie where they are
        void Orders()
        {
            var big = View.Ships.Where(s => s.Side == View.Side && !s.Class.Small).ToArray(); var foes = View.Ships.Where(s => s.Side != View.Side).OrderBy(s => s.Class.Small).ToArray(); if (big.Length == 0) return;
            foreach (var s in big) if (foes.Length > 0 && s.Order?.Kind != Rules.SpaceOrderKind.Attack) _c.Host.Give(Rules.SpaceOrder.Attack(s.Id, foes.OrderBy(f => f.Class.Small).ThenBy(f => Math.Abs(f.Motion.Xmm - s.Motion.Xmm) + Math.Abs(f.Motion.Ymm - s.Motion.Ymm)).First().Id)); else if (foes.Length == 0 && s.Order == null) _c.Host.Give(Rules.SpaceOrder.Move(s.Id, (0, 0)));
            foreach (var s in View.Ships.Where(s => s.Side == View.Side && s.Class.Small)) if (alone) { if (s.Order?.Kind != Rules.SpaceOrderKind.Stop) _c.Host.Give(Rules.SpaceOrder.Stop(s.Id)); } else if (s.Order is not { Kind: Rules.SpaceOrderKind.Escort }) _c.Host.Give(Rules.SpaceOrder.Escort(s.Id, big[0].Id));
        }
    }
}
