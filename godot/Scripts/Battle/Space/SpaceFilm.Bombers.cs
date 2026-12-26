using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of what is said about bombers that are home for new torpedoes: --space-trial taken part=bombers
public partial class SpaceFilm
{
    /// <summary>
    /// A Mandate leads its six bombers at one enemy after the other, and nobody tells the bombers anything while they are home. The list never says that they are at a ship that is destroyed, none of them has an order at one,
    /// and the news that they go in names only those that are out. rule: m7-space-battle §14.5
    /// </summary>
    IEnumerable<int> BombersTold()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "bombers", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse(Opt("own", "Mandate II(Winnower*3 Thresher*3)+Decree*2+Writ*2")), Rules.SpaceFleet.Parse(Opt("foe", "Grudge*2+Snare+Hauler*2+Dodger"))] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; int ship = _c.Log.Ships.First(s => s.Class == "Mandate II").Id; foreach (int i in Choose(ship)) yield return i; if (_c.Paused) Hit(Key.Space);
        foreach (int s in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(s, (0, 0))); Hit(Key.L); int home = 0, wentIn = 0, said = 0; var own = Mine().ToHashSet(); var struck = new HashSet<int>(); var caught = new HashSet<int>(); var heard = new HashSet<string>(); float next = 0;
        while (View.Result == null && _c.Clock < F("for", 300) && View.Ship(ship) != null)
        {
            yield return 0; if (_c.Paused) Hit(Key.Space); var wing = View.Fighters.Where(f => f.Side == View.Side && f.Carrier == ship).ToArray(); var foes = View.Ships.Where(s => s.Side != View.Side).ToArray();
            if (_c.Clock > next) { next = _c.Clock + 3; foreach (int s in Mine().ToArray()) if (View.Ship(s).Order is not { Kind: Rules.SpaceOrderKind.Attack } && foes.Length > 0) _c.Host.Give(Rules.SpaceOrder.Attack(s, foes.MinBy(t => _c.Scene.Ships[s].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[t.Id].Flight.Place(_c.Clock))).Id)); }
            // the player sends them at the ship that his Mandate attacks, once for each, and never at another one while they are home
            if (View.Ship(ship).Order is { Kind: Rules.SpaceOrderKind.Attack } aim && View.Ship(aim.Target) != null && wing.All(f => f.State is Rules.FighterState.Flying or Rules.FighterState.Aboard) && struck.Add(aim.Target)) Hit(Key.K);
            foreach (var f in wing)
            {
                bool gone = f.Order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target < _c.Log.Ships.Length && Dead(o.Target); if (gone) { Check("no bomber has an order at a ship that is destroyed", false, $"{_c.Clock:0.0} s: {f.Class.Name} {f.Id}, {f.State}, at the {_c.Log.Ships[f.Order.Target].Class}"); }
                if (f.State == Rules.FighterState.Rearming && struck.Any(Dead) && caught.Add(f.Id)) home++;
            }
            string row = _c.RowSays(ship); if (Regex.Match(row, @" at the ([A-Z][A-Za-z ]*?)(,|\.|$)") is { Success: true } at) { said++; if (!_c.Log.Ships.Any(s => !own.Contains(s.Id) && s.Class == at.Groups[1].Value && !Dead(s.Id))) Check("the list does not send them to a destroyed ship", false, $"{_c.Clock:0.0} s: \"{row}\""); }
            foreach (string news in _c.Corner.Where(n => Regex.IsMatch(n, @"shield is down: .* goe?s? in\.")).ToArray()) if (heard.Add(news + (int)(_c.Clock / 20))) { int n = Regex.Matches(news[news.IndexOf(':')..], @"\d+").Sum(m => int.Parse(m.Value)), outside = wing.Count(f => f.Motion != null); wentIn++; Check("only those that are out go in", n <= outside, $"{_c.Clock:0.0} s: \"{news}\", {outside} are out"); if (Opt("shots", "") != "") foreach (int i in Keep($"go-in-{wentIn}")) yield return i; }
        }
        bool Dead(int id) => _c.Log.Deaths.Any(d => d.Ship == id && _c.Clock - d.At > 0.25f);
        Check("somebody was home after a target had fallen", home > 0, $"{home}: choose another battle"); Check("some went in", wentIn > 0, $"{wentIn}"); GD.Print($"     {_c.Clock:0} s: struck {string.Join(", ", struck.Select(i => _c.Log.Ships[i].Class + (Dead(i) ? " (destroyed)" : "")))}; {home} home when one had fallen, {wentIn} times gone in, the list spoke of their target in {said} pictures, winner {View.Result?.Winner}");
    }
}
