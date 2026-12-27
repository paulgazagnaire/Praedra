using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check that every power answers in words, for the keys too and while the battle stands (69-the-big-night, reports/silent-powers.md): --space-trial speaks
public partial class SpaceFilm
{
    /// <summary>
    /// What was silent when What the Hand Left was played by hand: a key says what it changed, a refusal goes with the ship it was meant for, a strike is confirmed at the click, and the Hold beam neither lets go nor stays away without a word.
    /// </summary>
    /// <summary>N for small ships alone: from behind comes first, because the pointer over a big one says so with this very key; with a big ship among them the old round (the Admiral, 27 December, 16:03).</summary>
    IEnumerable<int> SpeaksSmall()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "speaks small", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "belt"), Fleets = [Rules.SpaceFleet.Of("Mandate", "Writ", "Writ"), Rules.SpaceFleet.Of("Rake", "Ark")] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (!_c.Paused) Hit(Key.Space); yield return 0; var small = _c.Log.Ships.Where(s => s.Class == "Writ").Select(s => s.Id).ToArray(); int big = _c.Log.Ships.First(s => s.Class == "Mandate").Id; var free = FreeSpot(); foreach (int i in Go(() => free, 0.2f)) yield return i;
        foreach (var (who, words) in new[] { (small, new[] { "Attack from behind", "Attack from afar", "Attack close in" }), (small.Append(big).ToArray(), new[] { "Attack from afar", "Attack from behind", "Attack close in" }) })
        {
            foreach (int i in Choose(who[0])) yield return i; foreach (int more in who.Skip(1)) { Shift(true); Hit(_c.KeyOf(more)); Shift(false); yield return 0; } Check("they are chosen", _c.Chosen.Count == who.Length, $"{_c.Chosen.Count} of {who.Length}");
            foreach (string says in words) { string click = _c.PowerWords("Attack", View.Ship(_c.Chosen[0])); Hit(Key.N); yield return 0; yield return 0; Check("N says what it changed, in the order for these ships", _c.Helps.StartsWith(says), $"{who.Length} chosen: \"{_c.Helps}\", wanted \"{says}\""); Check("and the button had said before what a click gives", click.EndsWith($"Click: {says[(says.StartsWith("Attack ") ? 7 : 0)..]}."), $"{click} / {says}"); }
        }
    }
    IEnumerable<int> Speaks()
    {
        if (Opt("part", "") == "small") { foreach (int i in SpeaksSmall()) yield return i; yield break; }
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "speaks", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "belt"), Fleets = [Rules.SpaceFleet.Parse("Edict(Sickle*2)+Mandate(Sickle*3)"), Rules.SpaceFleet.Of("Rake", "Ark")] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (!_c.Paused) Hit(Key.Space); yield return 0; int Id(string cls) => _c.Log.Ships.First(s => s.Class == cls).Id; int edict = Id("Edict"), mandate = Id("Mandate"), rake = Id("Rake"), ark = Id("Ark");
        // the keys: the pointer is far from the buttons
        var free = FreeSpot(); foreach (int i in Go(() => free, 0.2f)) yield return i; foreach (int i in Choose(edict)) yield return i;
        int backs = 0; foreach (var (key, says) in new[] { (Key.N, "Attack from afar"), (Key.N, "Attack from behind"), (Key.N, "Attack close in"), (Key.V, "Aggressive."), (Key.V, "Passive."), (Key.V, "Defensive."), (Key.T, "Turn. Then"), (Key.T, "Turn: no."), (Key.B, "Back up. Then"), (Key.B, "Back up. Then"), (Key.C, "Quiet. It"), (Key.C, "Quiet off."), (Key.L, "Launch."), (Key.L, "Come home. They stay aboard."), (Key.L, "Launch."), (Key.K, "Strike."), (Key.H, "Hold. Then"), (Key.H, "Hold off. The beam takes nobody"), (Key.H, "Hold.") }) { Hit(key); yield return 0; yield return 0; Check("a key says what it changed", _c.Helps.StartsWith(says), $"{key}: \"{_c.Helps}\", wanted \"{says}\""); if (key == Key.B && ++backs == 2) Check("B twice with nobody in sight says so, and still asks where to", _c.Refused == "No enemy in sight: tap where to", $"{_c.Refused}"); /* order 152: twice is straight away from whoever hurts it */ }
        foreach (int i in Wait(3)) yield return i; Check("and is silent again after a while", !_c.Helps.StartsWith("Hold. "), _c.Helps); Hit(Key.Escape); Shift(true); Hit(_c.KeyOf(mandate)); Shift(false); yield return 0; foreach (string form in new[] { "wedge", "line", "column", "none" }) { Hit(Key.G); yield return 0; yield return 0; Check("a formation is named", _c.Helps.StartsWith($"Formation: {form}"), _c.Helps); }
        Hit(Key.V); yield return 0; foreach (int i in Choose(mandate)) yield return i; Hit(Key.V); yield return 0; Shift(true); Hit(_c.KeyOf(edict)); Shift(false); yield return 0; Hit(Key.V); yield return 0; yield return 0;
        // a refusal is for the ship it was meant for
        foreach (int i in Choose(mandate)) yield return i; Hit(Key.H); yield return 0; Check("a ship without a beam says so", _c.Refused != null, "nothing"); foreach (int i in Choose(edict)) yield return i; Check("the next ship does not wear its refusal", _c.Refused == null, $"{_c.Refused}");
        // to the enemy, until the Rake is seen from near
        foreach (int s in new[] { edict, mandate }) Behave(s); Hit(Key.Space); foreach (int i in Near(rake, 7000)) yield return i; if (View.Ship(rake) == null || !View.Ships.Any(s => s.Id == rake)) { Check("the Rake is found", false, $"{_c.Clock:0} s, the Edict at {Mid(edict)}, {_c.RowSays(edict)}, in sight {View.Ships.Length - Mine().Count()}"); yield break; }
        // the strike: said at the click, while the battle stands, and afterwards
        Hit(Key.Space); yield return 0; foreach (int i in Choose(mandate)) yield return i; Over(Mid(rake), 9000, 0); yield return 0; yield return 0; Hit(Key.K); yield return 0; foreach (int i in Go(() => Spot(rake), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; yield return 0; Check("a strike is confirmed at the click", _c.LineOf(mandate).Contains("go for the Rake"), _c.LineOf(mandate)); foreach (int i in Shot("strike")) yield return i;
        Hit(Key.Space); foreach (int i in Wait(6)) yield return i; Check("and the list goes on saying it", _c.LineOf(mandate).Contains("the Rake"), _c.LineOf(mandate)); Hit(Key.L); yield return 0; yield return 0; Check("the key says that it calls them home", _c.Helps.StartsWith("Come home. They land"), _c.Helps); Check("called home: said at once", _c.LineOf(mandate).Contains("coming home") || _c.LineOf(mandate).Contains("come out"), _c.LineOf(mandate));
        // the beam: takes hold, keeps it through H and through an attack on the same ship, goes to another, lets go at the second H and says so
        foreach (int i in Choose(edict)) yield return i; foreach (int i in Go(() => Spot(rake), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; Hit(Key.H); for (float t = _c.Clock; _c.Clock - t < 200 && !Grip(rake);) yield return 0; Check("the beam holds the Rake", Grip(rake), $"{_c.RowSays(edict)}"); if (!Grip(rake)) yield break;
        Hit(Key.Space); yield return 0; Hit(Key.H); yield return 0; yield return 0; Check("H once: it keeps the one it has", _c.RowSays(edict) == "Holds the Rake" && Holds(rake), _c.RowSays(edict)); Check("and says what comes next", _c.Helps.Contains("lets the Rake go"), _c.Helps); foreach (int i in Shot("beam-asks")) yield return i; Hit(Key.Escape); yield return 0;
        foreach (int i in Go(() => Spot(rake), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; yield return 0; Check("an attack on the ship it holds goes on holding it", Holds(rake), $"{_c.NewestOf(edict)?.Manner}, {_c.RowSays(edict)}");
        if (View.Ships.Any(s => s.Id == ark)) { Hit(Key.H); foreach (int i in Go(() => Spot(ark), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; yield return 0; Check("H, then a click on another: that one is held", Holds(ark), $"{_c.NewestOf(edict)?.Manner} {_c.NewestOf(edict)?.Target}, {_c.RowSays(edict)}"); Check("it does not say that it holds it before it does", !_c.RowSays(edict).StartsWith("Holds"), _c.RowSays(edict)); Hit(Key.Space); foreach (int i in Wait(1)) yield return i; Check("letting go of the first is news", _c.NewsSays("lets the Rake go"), "no line"); Hit(Key.Space); yield return 0; }
        else GD.Print("     the Ark was not in sight: no second ship to hold"); int now = _c.NewestOf(edict)?.Target ?? -1; string his = now < 0 ? "?" : _c.Log.Ships[now].Class; for (int k = 0; k < 2; k++) { Hit(Key.H); yield return 0; } yield return 0; Check("and says that it let go", now < 0 || _c.Helps.StartsWith($"Hold off. The beam lets the {his} go"), _c.Helps); Check("H twice: it lets go and goes on fighting", _c.NewestOf(edict) is { Kind: Rules.SpaceOrderKind.Attack, Manner: not Rules.AttackManner.Hold } o && o.Target == now, $"{_c.NewestOf(edict)?.Manner}, the {his}");
        // no beam while its own shield is down: the ship says so, and never that it is on its way
        Hit(Key.H); yield return 0; Hit(Key.Space); int down = 0, wrong = 0; string last = ""; for (float t = _c.Clock; _c.Clock - t < 240 && down < 40 && View.Ships.Any(s => s.Id == edict) && _c.NewestOf(edict)?.Manner == Rules.AttackManner.Hold;) { yield return 0; if (View.Ship(edict) is not { Shield: 0 } || View.Ship(edict).Beam?.Why != Rules.BeamBlock.Shield) continue; down++; last = _c.RowSays(edict); if (!last.StartsWith("Attacking the ") || !last.EndsWith(". No beam now")) wrong++; }
        if (down == 0) GD.Print("     its shield never came down in this battle"); else Check("its shield is down: it says whom it fights, and that there is no beam", wrong == 0, $"{wrong} of {down}: \"{last}\""); foreach (int i in Shot("beam-shield")) yield return i;

        bool Holds(int on) => _c.NewestOf(edict) is { Kind: Rules.SpaceOrderKind.Attack, Manner: Rules.AttackManner.Hold } h && h.Target == on; bool Grip(int on) => View.Ship(edict)?.Beam is { Holds: true } b && b.Target == on;
        void Behave(int s) => _c.Host.Give(Rules.SpaceOrder.Behave(s, Rules.SpaceBehaviour.Defensive)); Vector3 Mid(int s) => SpaceLog.Place(View.Ship(s).Motion.Xmm, View.Ship(s).Motion.Ymm);
        IEnumerable<int> Near(int on, float metres) { foreach (int s in new[] { edict, mandate }) _c.Host.Give(Rules.SpaceOrder.Move(s, (-View.Ship(s).Motion.Xmm * 1 / 10, -View.Ship(s).Motion.Ymm * 1 / 10))); /* the middle; the enemy comes by himself */ for (float t = _c.Clock; _c.Clock - t < 240 && !(View.Ships.Any(s => s.Id == on) && Mid(on).DistanceTo(Mid(edict)) < metres);) yield return 0; }
        IEnumerable<int> Shot(string name) { if (Opt("shots", "") != "") foreach (int i in Keep(name)) yield return i; }
    }
}
