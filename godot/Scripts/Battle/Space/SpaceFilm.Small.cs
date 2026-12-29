using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Three small ones from the five battles that were played as a stranger (records/five-battles-as-a-stranger). --space-trial small part=empty|wall|pointer|gone|once|first|held|corner [seed=1]
public partial class SpaceFilm
{
    IEnumerable<int> Smalls() => Opt("part", "empty") switch { "wall" => Wall(), "pointer" => OnlyLooks(), "gone" => GoneShip(), "once" => OnceIsNoHand(), "first" => FirstSecond(), "held" => HeldStill(), "corner" => InCorner(), "home" => TurnsHome(), _ => EmptyBays() };
    IEnumerable<int> Stage(string own, Rules.SpaceFleet foes, params string[] based) => Stage(new Nobody(), own, foes, based);
    IEnumerable<int> Stage(Rules.ISpaceCommander foe, string own, Rules.SpaceFleet foes, params string[] based)
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Setup = "small", Seed = (ulong)F("seed", 1), Against = foe, Choice = new SpaceChoice { Place = Opt("place", "night"), Fleets = [Rules.SpaceFleet.Parse(own), foes], Based = [.. based] } }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
    }

    /// <summary>Two bombers without a deck drop all they have: the list says so, and not that they guard somebody.</summary>
    IEnumerable<int> EmptyBays()
    {
        /* two Writs alone can hurt nobody: that battle was lost after 15 s, and the check waited for its enemy until the 200th; an enemy who is Passive and lies still is not seen at all (24.5) */ foreach (int i in Stage(new Rules.SimpleEnemy(1), "Mandate+Writ*2", Rules.SpaceFleet.Parse("Homeward"), "Thresher", "Thresher")) yield return i; Rules.FighterView[] Up() => [.. View.Fighters.Where(f => f.Side == View.Side)]; int foe = _c.Log.Ships.First(s => s.Class == "Homeward").Id; string first = _c.FlockLine(true); Check("while they have some they guard a ship", first.Contains("guard"), first);
        if (_c.Paused) Hit(Key.Space); while (View.Ship(foe) == null && View.Result == null && _c.Clock < 200) { if (_c.Paused) Hit(Key.Space); yield return 0; } if (View.Ship(foe) == null) { Check("the Homeward comes in sight", false, $"{_c.Clock:0} s, {View.Result?.Reason}; " + string.Join(", ", _c.Log.Ships.Select(s => { var at = _c.Scene.Ships[s.Id].Flight.Place(_c.Clock); return $"{s.Class} {at.X / 1000:0.0} {-at.Z / 1000:0.0} {View.Ship(s.Id)?.Order?.Kind}"; }))); yield break; } foreach (var f in Up()) _c.Host.Give(Rules.SpaceOrder.Attack(f.Id, foe)); foreach (int i in Wait(1)) yield return i; foreach (var f in Up()) _c.Host.Give(Rules.SpaceOrder.Attack(f.Id, foe)); // told a second time they go in, shield or not
        while (View.Result == null && _c.Clock < 300 && Up().Any(f => f.Torpedoes > 0)) { if (_c.Paused) Hit(Key.Space); yield return 0; } Check("they drop them", Up().Length > 0 && Up().All(f => f.Torpedoes == 0), $"{_c.Clock:0} s, {Up().Length} left"); foreach (int i in Wait(1)) yield return i;
        string at = _c.FlockLine(true); GD.Print($"     {_c.Clock:0} s: {at}"); Check("the list says that nothing is left", at.EndsWith(Up().Length == 1 ? "1 has no torpedoes left" : $"{Up().Length} have no torpedoes left"), at);
        foreach (var f in Up()) _c.Host.Give(Rules.SpaceOrder.Stop(f.Id)); foreach (int i in Wait(6)) yield return i; at = _c.FlockLine(true); GD.Print($"     {_c.Clock:0} s, nobody sends them: {at}, {string.Join(", ", Up().Select(f => $"order {f.Order?.Kind}, guards {f.Guards}"))}"); Check("and so it does when nobody sends them", at.Contains("no torpedoes left"), at); Draws(true); yield return 0; yield return 0; foreach (int i in Keep("empty")) yield return i;
    }

    /// <summary>The end card stands over the last wreck; when that has burnt out, the view turns to a ship that is left, and that one lies in what the card leaves free.</summary>
    IEnumerable<int> TurnsHome()
    {
        foreach (int i in Stage(new Rules.SimpleEnemy(1), "Mandate*2+Decree+Writ", Rules.SpaceFleet.Parse("Rake"))) yield return i; if (_c.Paused) Hit(Key.Space); while (!_c.Ended && _c.Clock < 420) { if (_c.Paused) Hit(Key.Space); yield return 0; } Check("the battle ends with a card", _c.Ended, $"{_c.Clock:0} s"); if (!_c.Ended) yield break; float card = _c.Clock; Check("over the wreck", _c.LastShip >= 0 && _c.TurnedTo < 0, $"{_c.LastShip}");
        foreach (int i in Wait(6)) yield return i; Check("it stays there for a while", _c.TurnedTo < 0, ""); foreach (int i in Wait(24)) yield return i; int ship = _c.TurnedTo; var p = ship < 0 ? default : _c.Scene.Cam.UnprojectPosition(_c.Scene.Ships[ship].Flight.Pose(_c.Clock).Origin); GD.Print($"     {_c.Clock - card:0} s after the card: over {(ship < 0 ? "nobody" : _c.Log.Ships[ship].Class)} at {p}, the card begins at {_c.CardTop:0}");
        Check("then a ship that is left", ship >= 0 && View.Ship(ship) is { Flagship: true } s && s.Side == View.Side, $"{ship}"); Check("and it stands over the card", Math.Abs(p.X / Size.X - 0.5f) < 0.1f && p.Y > 0.05f * Size.Y && p.Y < _c.CardTop, $"{p}"); Draws(true); yield return 0; yield return 0; foreach (int i in Keep("home")) yield return i;
    }

    /// <summary>Enemies who fall one after the other: only the last line says who goes on to whom, the older ones say what has happened.</summary>
    IEnumerable<int> Wall()
    {
        var foes = Rules.SpaceFleet.Parse(Opt("foe", "Rake*5")); foes = foes with { Ships = [.. foes.Ships.Select(s => s with { HullMilli = 450_000 })] }; foreach (int i in Stage(new Rules.SimpleEnemy(1), Opt("fleet", "Mandate*3+Decree*2"), foes)) yield return i; if (_c.Paused) Hit(Key.Space);
        int kills = 0, most = 0, twice = 0, dead = 0, said = 0; string bad = ""; float last = -99, soonest = 1e9f, told = -99; bool kept = false; foreach (int m in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(m, (0, -1_500_000)));
        while (View.Result == null && _c.Clock < 420)
        {
            if (_c.Paused) Hit(Key.Space); yield return 0; if (_c.Clock - told > 8 && View.Ships.FirstOrDefault(s => s.Side != View.Side) is { } seen) { told = _c.Clock; /* not in every picture: a way that is asked for anew each time is never found; and whoever stands idle after a kill gets a new target */ foreach (int m in Mine().ToArray()) if (View.Ship(m)?.Order?.Kind != Rules.SpaceOrderKind.Attack) _c.Host.Give(Rules.SpaceOrder.Attack(m, seen.Id)); }
            int now = _c.Log.Deaths.Count(d => !_c.Log.Ships[d.Ship].Hand); if (now > kills) { kills = now; soonest = Math.Min(soonest, _c.Clock - last); last = _c.Clock; }
            var on = _c.GoOnNow.ToArray(); said = Math.Max(said, on.Length); most = Math.Max(most, _c.Corner.Count(t => t.Contains(" on to the "))); foreach (var (_, target, line) in on) if (_c.Log.Deaths.Any(d => d.Ship == target)) { dead++; bad = line; } if (on.GroupBy(o => o.Ship).Any(g => g.Select(o => o.Line).Distinct().Count() > 1)) { twice++; bad = string.Join(" / ", on.Select(o => o.Line).Distinct()); }
            if (!kept && kills >= 3 && _c.Clock - last > 1.5f && on.Length > 0) { kept = true; GD.Print($"     {_c.Clock:0} s, {kills} fell: {string.Join(" / ", _c.Corner)}"); Draws(true); yield return 0; yield return 0; foreach (int i in Keep("wall")) yield return i; Draws(false); }
        }
        GD.Print($"     {_c.Clock:0} s, {View.Result?.Reason}, {_c.CardSays}: {kills} fell, the two nearest {soonest:0.0} s apart; at most {most} lines with \"on to the\" at once"); Check("some of them fell one after the other", kills >= 3 && soonest < 15, $"{kills}, {soonest:0.0} s"); Check("the news said who goes on", said > 0, ""); Check("nobody goes on to one that is dead", dead == 0, $"{dead} pictures: {bad}"); Check("and nobody to two at once", twice == 0, $"{twice} pictures: {bad}");
    }

    /// <summary>All attack one enemy, and the pointer rests on another one: that is a question, and nothing on the field may look as if they had been sent there.</summary>
    IEnumerable<int> OnlyLooks()
    {
        foreach (int i in Stage("Mandate+Decree+Warrant", Rules.SpaceFleet.Parse("Ark*2"))) yield return i; if (_c.Paused) Hit(Key.Space); foreach (int m in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(m, (0, 3_500_000))); int[] Foes() => [.. View.Ships.Where(s => s.Side != View.Side).Select(s => s.Id).Order()];
        while (Foes().Length < 2 && _c.Clock < 200) { if (_c.Paused) Hit(Key.Space); yield return 0; } if (Foes().Length < 2) { Check("two of them come in sight", false, $"{_c.Clock:0} s"); yield break; } int one = Foes()[0], other = Foes()[1]; foreach (int m in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Attack(m, one)); foreach (int i in Wait(6)) yield return i;
        Draws(true); foreach (int i in Choose(Mine().First())) yield return i; _ctrl = true; Hit(Key.A); _ctrl = false; yield return 0; Over((_c.Scene.Ships[one].Flight.Place(_c.Clock) + _c.Scene.Ships[other].Flight.Place(_c.Clock) + _c.Scene.Ships[Mine().First()].Flight.Place(_c.Clock)) / 3, 13000, 0); yield return 0; foreach (int i in Go(() => new Vector2(Size.X * 0.5f, 90), 0.2f)) yield return i; foreach (int i in Wait(1)) yield return i; foreach (int i in Keep("pointer-1-away")) yield return i;
        foreach (int i in Go(() => Spot(other), 0.2f)) yield return i; foreach (int i in Go(() => Spot(other), 1.2f)) yield return i; foreach (int i in Keep("pointer-2-on-the-other")) yield return i; Check("they still attack the first one", Mine().All(m => View.Ship(m).Order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == one), "");
        Hit(Key.Space); foreach (int i in Go(() => Spot(other), 1.2f)) yield return i; foreach (int i in Keep("pointer-3-standing")) yield return i;
    }

    /// <summary>He went to a ship to stay with it (its number while it is chosen), and it is lost: the view goes back to the fight by itself, and stays with it. River of Stone, 2:28 to 4:36 (order 233).</summary>
    IEnumerable<int> GoneShip()
    {
        RemoveChild(_c); _c.QueueFree(); var mine = Rules.SpaceFleet.Parse("Decree+Mandate+Writ"); mine = mine with { Ships = mine.Ships.SetItem(0, mine.Ships[0] with { HullMilli = 60_000 }) }; AddChild(_c = new SpaceCommand { Opens = false, StopsForDying = false, ByHand = Dt, Setup = "small", Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "night"), Fleets = [mine, Rules.SpaceFleet.Parse(Opt("foe", "Rake*4"))] } }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
        int ill = _c.Log.Ships.First(s => s.Class == "Decree").Id, big = _c.Log.Ships.First(s => s.Class == "Mandate").Id; if (_c.Paused) Hit(Key.Space); void Goes() { if (_c.Paused) Hit(Key.Space); if (View.Ships.Where(s => s.Side != View.Side).OrderBy(s => s.Id).FirstOrDefault() is { } foe) { foreach (int m in Mine().ToArray()) if (View.Ship(m)?.Order?.Kind != Rules.SpaceOrderKind.Attack) _c.Host.Give(Rules.SpaceOrder.Attack(m, foe.Id)); } }
        foreach (int m in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(m, (0, 0))); while (!View.Ships.Any(s => s.Side != View.Side) && _c.Clock < 200) { Goes(); yield return 0; } foreach (int i in Wait(3)) { Goes(); yield return i; }
        foreach (int i in Choose(ill)) yield return i; Hit(_c.KeyOf(ill)); yield return 0; yield return 0; Check("its number while it is chosen: the view stays with it", _c.Eye.Follows && !_c.Keeps, $"{_c.Eye.Follows}, {_c.Keeps}"); while (View.Ship(ill) != null && View.Result == null && _c.Clock < 400) { Goes(); yield return 0; } if (View.Ship(ill) != null || View.Result != null) { Check("it is lost", false, $"{_c.Clock:0} s, {View.Result?.Reason}"); yield break; }
        float lost = _c.Clock, back = -1, alone = 0, longest = 0; while (View.Result == null && _c.Clock < lost + 90) { Goes(); float was = _c.Clock; yield return 0; if (back < 0 && _c.Keeps) back = _c.Clock - lost; if (_c.Clock <= was) continue; bool seen = View.Ships.Any(s => _c.Fires(s.Id) && _c.InPicture(s.Id)) || !View.Ships.Any(s => _c.Fires(s.Id)); alone = seen ? 0 : alone + _c.Clock - was; longest = Math.Max(longest, alone); }
        GD.Print($"     lost at {lost:0} s; the game has the view {back:0.0} s later; at most {longest:0.0} s with nobody who fires in the picture, until {_c.Clock:0} s"); Check("the game has the view again", back is >= 0 and < 5, $"{back:0.0} s"); Check("and the fight stays in the picture", longest < 3, $"{longest:0.0} s"); Draws(true); yield return 0; yield return 0; foreach (int i in Keep("gone")) yield return i;
    }

    /// <summary>The game has chosen a ship for him, at the start or at a stop: its number once, and one click on its row, leave the view with the game; twice goes there and stays with it (order 233).</summary>
    IEnumerable<int> OnceIsNoHand()
    {
        foreach (int i in Stage("Mandate+Decree+Writ", Rules.SpaceFleet.Parse("Rake"))) yield return i; if (_c.Paused) Hit(Key.Space); Draws(true); foreach (int i in Wait(2)) yield return i; int first = _c.Chosen.FirstOrDefault(-1); Check("the game has chosen the first one", _c.Chosen.Count == 1, $"{_c.Chosen.Count}"); if (first < 0) yield break; string Says() => $"follows {_c.Eye.Follows}, the game's {_c.Keeps}";
        Hit(_c.KeyOf(first)); yield return 0; yield return 0; Check("its number once: the view stays the game's", !_c.Eye.Follows && _c.Keeps, Says()); foreach (int i in Wait(3)) yield return i; Hit(_c.KeyOf(first)); yield return 0; yield return 0; Check("and once more after three seconds", !_c.Eye.Follows && _c.Keeps, Says());
        foreach (int i in Wait(0.4f)) yield return i; Hit(_c.KeyOf(first)); yield return 0; yield return 0; Check("twice goes to it and stays with it", _c.Eye.Follows && !_c.Keeps && _c.Following.Ships.SequenceEqual([first]), Says()); foreach (int i in Wait(2)) yield return i; Hit(Key.F); foreach (int i in Wait(2)) yield return i; Lend(true); foreach (int i in Wait(1)) yield return i;
        int other = Mine().First(m => m != first); Hit(_c.KeyOf(other)); yield return 0; foreach (int i in Go(() => _c.RowAt(other), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; Check("one click on the row of a ship that is chosen: the view stays the game's", !_c.Eye.Follows && _c.Keeps, Says()); foreach (int i in Wait(1.5f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; Check("and the second click goes to it", _c.Eye.Follows && !_c.Keeps && _c.Following.Ships.SequenceEqual([other]), Says());
    }

    /// <summary>Nobody touches the camera and no enemy is in sight yet: his ships fly eight kilometres, and the view goes with them from the first second on.</summary>
    IEnumerable<int> FirstSecond()
    {
        foreach (int i in Stage("Mandate+Decree+Writ*2", Rules.SpaceFleet.Parse("Rake"))) yield return i; if (_c.Paused) Hit(Key.Space); yield return 0; Over(_c.Scene.Ships[Mine().First()].Flight.Place(_c.Clock), F("wide", 15000) /* wider than the widest picture of a fight, as every battle opens */, 0); int big = Mine().First(); var at = _c.Scene.Ships[big].Flight.Place(_c.Clock); foreach (int m in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(m, ((long)(at.X * 1000) + 11_000_000, (long)(-at.Z * 1000) + 1_000_000)));
        float gone = 0, longest = 0, wide = _c.Eye.Across, widest = 0; int looks = 0; Check("the game has the view", _c.Keeps, ""); while (_c.Clock < F("for", 110) && !View.Ships.Any(s => s.Side != View.Side)) { float was = _c.Clock; yield return 0; if (_c.Paused) Hit(Key.Space); looks++; bool whole = Mine().All(_c.InPicture); gone = whole ? 0 : gone + _c.Clock - was; longest = Math.Max(longest, gone); widest = Math.Max(widest, Math.Abs(MathF.Log(_c.Eye.Across / wide))); }
        GD.Print($"     {_c.Clock:0} s, {looks} pictures, {_c.Scene.Ships[big].Flight.Place(_c.Clock).DistanceTo(at) / 1000:0.0} km flown; at most {longest:0.0} s with one of his outside; from {wide:0} m to {_c.Eye.Across:0} m across"); Check("they flew far", _c.Scene.Ships[big].Flight.Place(_c.Clock).DistanceTo(at) > 6000, ""); Check("it came no nearer and went no further by itself", widest < 0.03f, $"{MathF.Exp(widest):0.00} times"); Check("none of his is out of the picture", longest < 2, $"{longest:0.0} s"); Draws(true); yield return 0; yield return 0; foreach (int i in Keep("first")) yield return i;
    }

    /// <summary>The view goes with his ships; while the pointer rests on the place where a way would lead to, and on a ship, it stands still for four seconds, and then it goes on (order 233).</summary>
    IEnumerable<int> HeldStill()
    {
        foreach (int i in Stage("Mandate+Decree", Rules.SpaceFleet.Parse("Rake"))) yield return i; if (_c.Paused) Hit(Key.Space); yield return 0; int big = Mine().First(); var at = _c.Scene.Ships[big].Flight.Place(_c.Clock); Over(at, 9000, 0); foreach (int m in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(m, ((long)(at.X * 1000) + 11_000_000, (long)(-at.Z * 1000) + 1_000_000))); foreach (int i in Wait(25)) yield return i; Draws(true); yield return 0;
        foreach (int i in Choose(big)) yield return i; foreach (int i in Go(() => new Vector2(Size.X * 0.03f, Size.Y * 0.5f), 0.3f)) yield return i; Draws(false); foreach (int i in Wait(8)) yield return i; Draws(true); yield return 0; Hit(Key.T); /* the ship shall turn to where the pointer lies: while the battle runs that is a way that is only shown */ foreach (int i in Rests("on the place of a way", () => Size * new Vector2(0.4f, 0.62f))) yield return i; Hit(Key.Escape); yield return 0; if (_c.Chosen.Count > 0) Hit(Key.Escape); yield return 0; Check("nobody is chosen", _c.Chosen.Count == 0, ""); Draws(false); foreach (int i in Wait(5)) yield return i; Draws(true); yield return 0; foreach (int i in Rests("on a ship", () => Spot(big))) yield return i;

        IEnumerable<int> Rests(string what, Func<Vector2> to)
        {
            foreach (int i in Go(to, 0.3f)) yield return i; var was = _c.Eye.Look; float width = _c.Eye.Across; foreach (int i in Wait(3)) yield return i; float held = _c.Eye.Look.DistanceTo(was), wide = Math.Abs(_c.Eye.Across - width); int on = _c.Pointed; bool hand = _c.UnderHisHand; foreach (int i in Wait(1.5f)) yield return i; bool still = _c.UnderHisHand; Draws(false); float went = 0; for (int i = 0; i < 40 / Dt && went < 200; i++) { yield return 0; went = _c.Eye.Look.DistanceTo(was); } Draws(true); yield return 0;
            GD.Print($"     {what} (ship under the pointer: {on}): {held:0} m in 3 s, {went:0} m at most 45 s later"); Check($"{what}: the view stands still", held < 5 && wide < 5 && hand, $"{held:0} m, {wide:0} m wider, held {hand}"); Check($"{what}: after four seconds the hand has let go", !still, ""); Check($"{what}: and goes on when the hand has let go", went > 200, $"{went:0} m");
        }
    }

    /// <summary>The stop when one of theirs begins to take the place he guards, in the middle of a fight (Among the Dead, 0:51): the fight had been pushed into the upper left corner, half of it under the news.</summary>
    IEnumerable<int> InCorner()
    {
        SpaceCommand.AsListed = true; string setup = Opt("setup", "among-the-dead"); /* the Collective guards the wreck here */ foreach (int i in Fresh(setup, (ulong)F("seed", 4405), false, true)) yield return i; var place = View.Scene.Task.Place.Value; var mid = SpaceLog.Place(place.X, place.Y) with { Y = 0 }; if (_c.Paused) Hit(Key.Space); yield return 0;
        var all = Mine().Where(m => _c.Log.Ships[m].Class != "Hauler").ToArray(); var from = all.Select(m => _c.Scene.Ships[m].Flight.Place(_c.Clock)).Aggregate(Vector3.Zero, (a, b) => a + b) / all.Length; var way = ((mid - from) with { Y = 0 }).Normalized(); var goal = mid - way * F("before", 2000); foreach (int m in all) { var to = goal + (_c.Scene.Ships[m].Flight.Place(_c.Clock) - from); if (m == all[^1]) to += Vector3.Right * F("apart", 4000); /* one small ship far to the right of all the others, as it was in that battle */ _c.Host.Give(Rules.SpaceOrder.Move(m, ((long)(to.X * 1000), (long)(-to.Z * 1000)))); }
        bool sent = false; while (_c.PlaceStops == 0 && View.Result == null && _c.Clock < 200) { yield return 0; if (_c.PlaceStops > 0) break; if (!sent && View.Ships.FirstOrDefault(s => s.Side != View.Side) is { } foe && _c.Clock > 30) { sent = true; foreach (int m in all[..^1]) _c.Host.Give(Rules.SpaceOrder.Attack(m, foe.Id)); } if (_c.Paused) { foreach (int i in Wait(1.5f)) yield return i; Hit(Key.Space); } }
        if (_c.PlaceStops == 0) { Check("they begin to take it", false, $"{_c.Clock:0} s"); yield break; } Draws(true); foreach (int i in Wait(2)) yield return i; var fight = View.Ships.Where(s => !s.Class.Small || s.Side != View.Side).Select(s => _c.Scene.Cam.UnprojectPosition(_c.Scene.Ships[s.Id].Node.Position)).ToArray(); var middle = fight.Aggregate(Vector2.Zero, (a, b) => a + b) / fight.Length; float off = Math.Abs(middle.X / Size.X - 0.5f), down = Math.Abs(middle.Y / Size.Y - 0.5f); int seen = View.Ships.Count(s => _c.InPicture(s.Id));
        GD.Print($"     {setup}: {_c.Clock:0} s, {_c.WaitsSays}; {seen} of {View.Ships.Length} in the picture, their middle at {middle.X / Size.X:0.00} {middle.Y / Size.Y:0.00}, {_c.Eye.Across:0} m across"); var (first, taken) = _c.PlaceViews; var ships = View.Ships.Select(s => _c.Scene.Ships[s.Id].Flight.Place(_c.Clock)).ToArray(); var mass = ships.Aggregate(Vector3.Zero, (a, b) => a + b) / ships.Length; if (first.Across > 0) GD.Print($"     the first picture that held them all: {first.Across:0} m across, the middle of the ships at {_c.WouldSee(first, mass).X:0.00} {_c.WouldSee(first, mass).Y:0.00}; taken: {taken.Across:0} m, {_c.WouldSee(taken, mass).X:0.00} {_c.WouldSee(taken, mass).Y:0.00}"); int[] hidden = [.. View.Ships.Where(s => s.Side != View.Side && !_c.InPicture(s.Id)).Select(s => s.Id)]; Check("none of theirs lies under a panel or outside", hidden.Length == 0, string.Join(", ", hidden.Select(_c.Which))); Check("the fight is not in a corner", off < 0.22f && down < 0.25f, $"{middle.X / Size.X:0.00} {middle.Y / Size.Y:0.00}"); foreach (int i in Keep($"corner-{setup}")) yield return i;
    }
}
