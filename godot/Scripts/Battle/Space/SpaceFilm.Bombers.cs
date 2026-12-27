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
            if (View.Ship(ship).Order is { Kind: Rules.SpaceOrderKind.Attack } aim && View.Ship(aim.Target) != null && wing.All(f => f.State is Rules.FighterState.Flying or Rules.FighterState.Aboard) && struck.Add(aim.Target)) { Hit(Key.K); yield return 0; Hit(Key.K); } // twice: at the one its ship attacks
            foreach (var f in wing)
            {
                bool gone = f.Order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target < _c.Log.Ships.Length && Dead(o.Target); if (gone) { Check("no bomber has an order at a ship that is destroyed", false, $"{_c.Clock:0.0} s: {f.Class.Name} {f.Id}, {f.State}, at the {_c.Log.Ships[f.Order.Target].Class}"); }
                if (f.State == Rules.FighterState.Rearming && struck.Any(Dead) && caught.Add(f.Id)) home++;
            }
            string row = _c.RowSays(ship); if (Regex.Match(row, @" at the ([A-Z][A-Za-z ]*?)(,|\.|$)") is { Success: true } at) { said++; if (!_c.Log.Ships.Any(s => !own.Contains(s.Id) && s.Class == at.Groups[1].Value && !Dead(s.Id))) Check("the list does not send them to a destroyed ship", false, $"{_c.Clock:0.0} s: \"{row}\""); }
            foreach (string news in _c.Corner.Where(n => Regex.IsMatch(n, @"shield is down: .* goe?s? in\.")).ToArray()) if (heard.Add(news + (int)(_c.Clock / 20))) { int n = Regex.Matches(news[news.IndexOf(':')..], @"\d+").Sum(m => int.Parse(m.Value)), outside = wing.Count(f => f.Motion != null || f.Leaves && f.State == Rules.FighterState.Aboard); wentIn++; Check("only those that are out go in", n <= outside, $"{_c.Clock:0.0} s: \"{news}\", {outside} are out"); if (Opt("shots", "") != "") foreach (int i in Keep($"go-in-{wentIn}")) yield return i; }
        }
        bool Dead(int id) => _c.Log.Deaths.Any(d => d.Ship == id && _c.Clock - d.At > 0.25f);
        Check("somebody was home after a target had fallen", home > 0, $"{home}: choose another battle"); Check("some went in", wentIn > 0, $"{wentIn}"); GD.Print($"     {_c.Clock:0} s: struck {string.Join(", ", struck.Select(i => _c.Log.Ships[i].Class + (Dead(i) ? " (destroyed)" : "")))}; {home} home when one had fallen, {wentIn} times gone in, the list spoke of their target in {said} pictures, winner {View.Result?.Winner}");
    }

    /// <summary>
    /// The key of the squadrons always asks at whom: --space-trial taken part=asks. While they wait for the shield of one enemy, K and a click on another sends them there, as K alone does nothing; K twice sends them in at the one they wait for. All of it
    /// while the battle stands, as the Admiral did it when fourteen of them went in at the wrong ship (69-the-big-night board, 26 December, 14:25). rule: m7-space-battle §14.7
    /// </summary>
    IEnumerable<int> StrikeAsks()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "asks", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse(Opt("own", "Mandate(Sickle*3 Thresher*3)+Mandate")), Rules.SpaceFleet.Parse(Opt("foe", "Homeward+Jubilee"))] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; int ship = _c.Log.Ships.First(s => s.Class == "Mandate").Id, first = _c.Log.Ships.First(s => s.Class == "Homeward").Id, other = _c.Log.Ships.First(s => s.Class == "Jubilee").Id; foreach (int i in Choose(ship)) yield return i; if (_c.Paused) Hit(Key.Space);
        foreach (int s in Mine().ToArray()) { _c.Host.Give(Rules.SpaceOrder.Behave(s, Rules.SpaceBehaviour.Passive)); _c.Host.Give(Rules.SpaceOrder.Move(s, (0, 0))); } // their shields stay up, and no ship of the player attacks anybody
        foreach (int i in Both()) yield return i; if (!InSight()) { Check("both are in sight", false, $"{_c.Clock:0} s"); yield break; } int given = _c.Given;
        // nobody has a target yet
        Hit(Key.K); yield return 0; yield return 0; Check("K asks at whom", _c.Given == given && _c.Helps.StartsWith("Strike. Click an enemy;"), $"{_c.Given - given} orders, \"{_c.Helps}\""); foreach (int i in At(first)) yield return i; foreach (int i in Ticks()) yield return i; Check("a click says it", All(first), Said()); foreach (int i in Until(first)) yield return i; if (!Waits(first)) { Check("they wait for its shield", false, Said()); yield break; }
        // they wait for the shield of the first
        given = _c.Given; Hit(Key.K); yield return 0; yield return 0; Check("K asks while they wait too", _c.Given == given && _c.Helps.StartsWith("Strike. Click the enemy. K again: the Homeward now"), $"{_c.Given - given} orders, \"{_c.Helps}\""); foreach (int i in Shot("asks")) yield return i; foreach (int i in Ticks()) yield return i; Check("and nobody goes in for that", Wing().All(f => !f.GoesIn), Said());
        foreach (int i in At(other)) yield return i; Check("the list says the new one at once", _c.LineOf(ship).Contains("go for the Jubilee"), _c.LineOf(ship)); foreach (int i in Ticks()) yield return i; Check("the click on another enemy sends them there, and not in", All(other) && Wing().All(f => !f.GoesIn), Said()); foreach (int i in Until(other)) yield return i; if (!Waits(other)) { Check("they wait for its shield too", false, Said()); yield break; }
        // twice: in at once, and it says so before the battle goes on
        Hit(Key.K); yield return 0; Hit(Key.K); yield return 0; yield return 0; Check("K twice says that they go in", _c.Helps == "Strike. They go in at the Jubilee now, shield or not.", _c.Helps); foreach (int i in Shot("in-now")) yield return i; foreach (int i in Ticks()) yield return i; Check("K twice sends them in", All(other) && Wing().Any(f => f.GoesIn), Said());
        foreach (int i in Both()) yield return i; Hit(Key.K); yield return 0; foreach (int i in At(first)) yield return i; foreach (int i in Ticks()) yield return i; Check("and even then a click calls them to another", All(first) && Wing().All(f => !f.GoesIn), Said());
        // two orders while the battle stands: it hears both of them
        foreach (int i in Both()) yield return i; Hit(Key.K); yield return 0; foreach (int i in At(other)) yield return i; Hit(Key.K); yield return 0; foreach (int i in At(first)) yield return i; foreach (int i in Ticks()) yield return i; Check("sent to another and back while the battle stands is not told twice", All(first) && Wing().All(f => !f.GoesIn), Said());
        foreach (int i in Both()) yield return i; Hit(Key.K); yield return 0; foreach (int i in At(other)) yield return i; Hit(Key.K); yield return 0; foreach (int i in At(other)) yield return i; yield return 0; bool shut = View.Ship(other) is { Shield: > 0, Uncovered: false }; Check("told twice while the battle stands it says that they go in", !shut || _c.LineOf(ship).Contains("in at the Jubilee now"), _c.LineOf(ship)); foreach (int i in Ticks()) yield return i; Check("and they do", All(other) && Wing().Any(f => f.GoesIn), Said());
        foreach (int i in Both()) yield return i; Hit(Key.K); yield return 0; foreach (int i in At(first)) yield return i; shut = View.Ship(first) is { Shield: > 0, Uncovered: false }; Hit(Key.K); yield return 0; Hit(Key.K); yield return 0; yield return 0; Check("a click and then K twice, while the battle stands, says that they go in", !shut || _c.Helps == "Strike. They go in at the Homeward now, shield or not.", _c.Helps); foreach (int i in Ticks()) yield return i; Check("and so they do", All(first) && Wing().Any(f => f.GoesIn), Said());

        Rules.FighterView[] Wing() => View.Fighters.Where(f => f.Side == View.Side && f.Carrier == ship).ToArray(); bool InSight() => View.Ship(first) != null && View.Ship(other) != null && View.Ships.Any(s => s.Id == first) && View.Ships.Any(s => s.Id == other);
        bool All(int on) => Wing() is { Length: > 0 } w && w.Any(f => f.Order is { Kind: Rules.SpaceOrderKind.Attack }) && w.All(f => f.Order is { Kind: Rules.SpaceOrderKind.Attack } o ? o.Target == on : f.Order is { Kind: Rules.SpaceOrderKind.Recall }); bool Waits(int on) => Wing().Any(f => f.Waits && f.Order?.Target == on);
        string Said() => $"{_c.Clock:0} s, {first} and {other}: " + string.Join(" ", Wing().Select(f => $"{f.State}/{f.Order?.Kind}/{f.Order?.Target}{(f.Waits ? "/waits" : "")}{(f.GoesIn ? "/in" : "")}"));
        IEnumerable<int> Both() { for (float t = _c.Clock; _c.Clock - t < 240 && !InSight() && View.Result == null;) { if (_c.Paused) Hit(Key.Space); yield return 0; } if (!_c.Paused) Hit(Key.Space); yield return 0; }
        IEnumerable<int> Until(int on) { for (float t = _c.Clock; _c.Clock - t < 90 && !(Waits(on) && InSight()) && View.Result == null;) { if (_c.Paused) Hit(Key.Space); yield return 0; } if (!_c.Paused) Hit(Key.Space); yield return 0; }
        IEnumerable<int> Ticks() { Hit(Key.Space); foreach (int i in Wait(0.4f)) yield return i; Hit(Key.Space); yield return 0; }
        IEnumerable<int> At(int on) { Over(_c.Scene.Ships[on].Flight.Place(_c.Clock), 9000, 0); yield return 0; yield return 0; foreach (int i in Go(() => Spot(on), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; }
        IEnumerable<int> Shot(string name) { if (Opt("shots", "") != "") foreach (int i in Keep(name)) yield return i; }
    }

    /// <summary>
    /// Bombers that wait on their deck, in words: --space-trial taken part=decks. "Launch" sends the Sickles out and makes the Threshers ready; the button then calls home and its bar is empty; nobody says that the way out is shut; when their Mandate
    /// has shot a shield down the news says that they start; called home, no bomber starts. rule: m7-space-battle §14.17 (board order 148)
    /// </summary>
    IEnumerable<int> DecksTold()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "decks", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse(Opt("own", "Mandate(Sickle*3 Thresher*3)+Mandate*2")), Rules.SpaceFleet.Parse(Opt("foe", "Homeward+Jubilee"))] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (!_c.Paused) Hit(Key.Space); yield return 0; int ship = _c.Log.Ships.First(s => s.Class == "Mandate").Id; foreach (int i in Choose(ship)) yield return i;
        foreach (int s in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(s, (0, 0))); Hit(Key.L); yield return 0; yield return 0; Check("the list says at once who comes out and who is ready", _c.LineOf(ship).Contains("3 come out, 3 bombers ready"), _c.LineOf(ship)); foreach (int i in Shot("launch")) yield return i;
        Hit(Key.Space); foreach (int i in Wait(25)) yield return i; Hit(Key.Space); yield return 0; Check("the Sickles are out, the Threshers aboard", Wing().All(f => f.Motion != null == !f.Class.Fighter.Bomber), Said()); Check("the list says it", _c.LineOf(ship).Contains("3 out, 3 bombers ready"), _c.LineOf(ship)); Check("nobody says that the way out is shut", !_c.LineOf(ship).Contains("shut") && !_c.News.Any(n => n.Contains("shut")), _c.LineOf(ship)); Check("the button's bar is empty", _c.WingsWork < 0, $"{_c.WingsWork:0.00}"); foreach (int i in Shot("ready")) yield return i;
        // to the enemy; their ship breaks a shield, and they start by themselves
        Hit(Key.Space); string news = null; float next = 0; for (float t = _c.Clock; _c.Clock - t < 300 && news == null && View.Result == null && View.Ship(ship) != null;)
        {
            yield return 0; if (_c.Paused) Hit(Key.Space); if (_c.Clock > next && View.Ships.Where(s => s.Side != View.Side).ToArray() is { Length: > 0 } foes) { next = _c.Clock + 5; foreach (int s in Mine().ToArray()) if (View.Ship(s).Order is not { Kind: Rules.SpaceOrderKind.Attack }) _c.Host.Give(Rules.SpaceOrder.Attack(s, foes[0].Id)); }
            news = _c.News.FirstOrDefault(n => Regex.IsMatch(n, @"(shield falls|Nobody covers).*(1 Thresher starts|[2-9] Threshers start)\."));
        }
        Hit(Key.Space); yield return 0; Check("the news says that they start", news != null, $"{_c.Clock:0} s, {Said()}, {string.Join(" / ", _c.News)}"); GD.Print($"     {_c.Clock:0} s: {news}; {_c.LineOf(ship)}"); foreach (int i in Shot("start")) yield return i; if (news == null) yield break; Check("and they do", Wing().Any(f => f.Class.Fighter.Bomber && f.Leaves && f.Order?.Kind == Rules.SpaceOrderKind.Attack), Said());
        // home, and no bomber starts any more
        Hit(Key.Space); for (float t = _c.Clock; _c.Clock - t < 60 && !Wing().Any(f => f.OnCall);) yield return 0; Hit(Key.Space); yield return 0; if (Wing().Any(f => f.OnCall) && View.Ship(ship) != null) { Hit(Key.L); yield return 0; yield return 0; Check("called home: it says that no bomber starts", _c.Helps.StartsWith("Come home. They land") && _c.Helps.Contains("no bomber starts"), _c.Helps); Hit(Key.Space); foreach (int i in Wait(0.4f)) yield return i; Check("and none is on call", Wing().All(f => !f.OnCall), Said()); } else GD.Print("     none was home in time to be called");

        Rules.FighterView[] Wing() => View.Fighters.Where(f => f.Side == View.Side && f.Carrier == ship).ToArray(); string Said() => string.Join(" ", Wing().Select(f => $"{f.Class.Name}/{f.State}/{f.Order?.Kind}{(f.Leaves ? "/leaves" : "")}{(f.Ready ? "/ready" : "")}"));
        IEnumerable<int> Shot(string name) { if (Opt("shots", "") != "") foreach (int i in Keep(name)) yield return i; }
    }
}
