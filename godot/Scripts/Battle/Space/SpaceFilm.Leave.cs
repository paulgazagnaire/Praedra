using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of leaving the field (67-the-raid, part D): `-- --space-trial leave [setup= seed= dice= part=own|theirs|count|behind|lame|why|late|two shots=DIR]`. First the player's own ships with button and key, the way before the click, the count, the ring; then enemies that leave in sight and outside the picture; then the card.
public partial class SpaceFilm
{
    /// <summary>The script of the rules engine, which breaks off so many seconds after the player has seen the first of its ships: all of them leave, or only its small ones.</summary>
    sealed class Leaver(float after, bool all, bool quiet = false, int side = 1) : Rules.ISpaceCommander
    {
        readonly Rules.SimpleEnemy _script = new(side); readonly Nobody _still = new(); int _from = -1; readonly HashSet<int> _sent = new(); public bool Off => _sent.Count > 0; public volatile bool Now; /// <summary>When each of its ships will really be gone, in ticks: its own side knows.</summary>
        public readonly System.Collections.Concurrent.ConcurrentDictionary<int, int> Truth = new();
        public IReadOnlyList<Rules.SpaceOrder> Think(Rules.SpaceView v)
        {
            if (Now) _from = v.Tick; else if (_from < 0 && v.Ships.Any(s => s.Side == side && (s.SeenBy & 2 >> side) != 0)) _from = v.Tick + (int)(after / SpaceLog.Tenth); bool goes = _from >= 0 && v.Tick >= _from; var orders = (quiet ? _still.Think(v) : _script.Think(v)).Where(o => !_sent.Contains(o.Ship)).ToList();
            foreach (var s in v.Ships) if (s.Side == side && s.LeavesAt >= 0) Truth[s.Id] = s.LeavesAt; if (goes) foreach (var s in v.Ships.Where(s => s.Side == side && (all || s.Class.Small) && s.CannotLeave == null && _sent.Add(s.Id))) { orders.RemoveAll(o => o.Ship == s.Id); orders.Add(Rules.SpaceOrder.Retreat(s.Id)); } return orders;
        }
    }

    /// <summary>An enemy that stays where it is and does nothing.</summary>
    sealed class Nobody : Rules.ISpaceCommander { public IReadOnlyList<Rules.SpaceOrder> Think(Rules.SpaceView v) => v.Ships.Where(s => s.Side == 1 && s.Behaviour != Rules.SpaceBehaviour.Passive).Select(s => Rules.SpaceOrder.Behave(s.Id, Rules.SpaceBehaviour.Passive)).ToArray(); }

    static int Number(string words) { var d = words == null ? "" : new string(words.SkipWhile(c => !char.IsDigit(c)).TakeWhile(char.IsDigit).ToArray()); return d == "" ? -1 : int.Parse(d); }
    IEnumerable<int> Again(Rules.ISpaceCommander foe, bool led) { string setup = _c.Setup; ulong seed = _c.Seed; RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Opens = false, StopsAtContact = false, ByHand = Real ? 0 : Dt, Setup = setup, Seed = seed, Against = foe, Led = led }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; }

    IEnumerable<int> Lates()
    {
        // a whole battle: every few seconds the pointer goes onto Retreat for one ship after the other, and the line over the buttons says in amber what the rules expect (order 87)
        if (_c.Paused) Hit(Key.Space); int late = 0, lives = 0, slow = 0; for (int n = 0; n < (int)F("times", 60) && View.Result == null; n++)
        {
            if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(3)) yield return i; if (!_c.Paused) Hit(Key.Space); yield return 0; yield return 0; var mine = Mine().ToArray(); if (mine.Length == 0 || View.Result != null) break; int own = mine.OrderBy(m => View.Ship(m).Hull / (float)View.Ship(m).Class.HullMilli).ElementAt(n % 2 % mine.Length); if (View.Ship(own) is not { CannotLeave: null, Leaving: false }) continue;
            foreach (int i in Choose(own)) yield return i; foreach (int i in Go(() => _c.ButtonAt("Retreat"), 0.1f)) yield return i; foreach (int i in Wait(1.1f)) yield return i; bool want = SpaceCommand.Hurt(View.Ship(own)) && Rules.WayOut.TooLate(View, own), says = _c.Helps.Contains("will hardly live that long"); if (want) late++; else lives++; string what = $"{View.Ship(own).Class.Name} {own} with {View.Ship(own).Hull * 100 / View.Ship(own).Class.HullMilli} of 100 at {_c.Clock:0} s: {_c.Helps}";
            Check("the line says it when the ship will hardly live that long, and only then", says == want, what); Check("no mark at the edge stands on the line", _c.BarLine.HasArea() && !_c.EdgeMarks.Any(e => e.Box.Intersects(_c.BarLine)), $"{_c.BarLine}, {string.Join(" ", _c.EdgeMarks.Select(e => e.Box))}"); if (want && late <= 3) { GD.Print("     " + what); foreach (int i in Keep($"late-{late}")) yield return i; } var p = new Vector2(Size.X * 0.5f, Size.Y * 0.4f); foreach (int i in Go(() => p, 0.1f)) yield return i; yield return 0; Check("away from the button nothing is said", !_c.Helps.Contains("live that long"), _c.Helps);
        }
        GD.Print($"     {late} times too late, {lives} times not"); Check("both have happened", late > 0 && lives > 0, $"{late}, {lives}");
    }

    IEnumerable<int> Leaving()
    {
        string part = Opt("part", ""); if (part == "lost") { foreach (int i in LostOnes()) yield return i; yield break; } if (part is "" or "own") foreach (int i in Own1()) yield return i; if (part is "" or "theirs") foreach (int i in Theirs()) yield return i; if (part is "" or "count") foreach (int i in Counted()) yield return i; if (part is "" or "behind") foreach (int i in Astern()) yield return i; if (part is "" or "lame") foreach (int i in Lamed()) yield return i; if (part is "" or "why") foreach (int i in Told1()) yield return i; if (part is "late") foreach (int i in Lates()) yield return i; if (part is "title") foreach (int i in Titles()) yield return i; if (part is "named") foreach (int i in Named()) yield return i; if (part is "two") foreach (int i in Two()) yield return i; if (part is "escort") foreach (int i in NoEscorts()) yield return i;
    }

    /// <summary>A fight about one ship calls it by its name from the first word to the card, never a convoy, and a ship without guns has none that can be hit (the critic of build 33): a whole battle, `setup=white-lie seed=`. When its drive is ready it is sent off with the very key that the line names.</summary>
    IEnumerable<int> Named()
    {
        int ship = View.Scene.Task.Ships.Single(); string name = _c.Log.Ships[ship].Class; var said = new SortedSet<string>(StringComparer.Ordinal); bool ready = false, bare = View.Data[name].Batteries.IsDefaultOrEmpty;
        void Hears() { foreach (string line in _c.Corner.Append(_c.TaskSays)) if (line != "") said.Add(System.Text.RegularExpressions.Regex.Replace(line, "[0-9]+", "0")); }
        Hears(); foreach (int i in Keep("named-start")) yield return i; while (!_c.Ended && _c.Clock < 900)
        {
            if (_c.Paused) Hit(Key.Space); yield return 0; Hears(); if (ready || !_c.TaskSays.Contains("press R")) continue; ready = true; GD.Print($"     seed {_c.Seed}: at {_c.Clock:0} s \"{_c.TaskSays}\""); Check("when waiting begins to cost time the line names the ship and the key", _c.TaskSays.Contains(name) && _c.TaskSays.Contains("press R"), _c.TaskSays); foreach (int i in Keep("named-ready")) yield return i;
            _c.Led = false; if (!_c.Paused) Hit(Key.Space); foreach (int i in Choose(ship)) yield return i; Hit(Key.R); yield return 0; if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(1)) yield return i; Check("the key does what the line says", View.Ship(ship) is null or { Leaving: true }, $"{View.Ship(ship)?.Order?.Kind}"); Check("then the line is gone", !_c.TaskSays.Contains("press R"), _c.TaskSays); _c.Led = true;
        }
        foreach (int i in Wait(2)) yield return i; string card = _c.CardSays; GD.Print($"     seed {_c.Seed}: {View.Result?.Reason}, {card}"); foreach (string line in said) GD.Print("       " + line); foreach (int i in Keep("named-card")) yield return i;
        Check("nobody speaks of a convoy", !card.Contains("onvoy") && !said.Any(l => l.Contains("onvoy")), string.Join(" | ", said.Append(card).Where(l => l.Contains("onvoy")))); Check("the card names it", card.Contains(name), card); if (bare) Check("no word about guns that it does not have", !said.Any(l => l.Contains(name) && l.Contains("guns")), string.Join(" | ", said.Where(l => l.Contains("guns"))));
    }

    /// <summary>`part=lost setup=white-lie seeds=1,2,3` (a list): battles that somebody else leads, without pictures; of each lost convoy the card says who took it, not what a warship had to suffer (QA-259), and the same number for the same two ships above and below (QA-258).</summary>
    IEnumerable<int> LostOnes()
    {
        string setup = Opt("setup", "white-lie"); int lost = 0, played = 0; var asked = Opt("seeds", "1,2,3").Split(',').Select(int.Parse).ToArray(); foreach (int seed in asked.Concat(Enumerable.Range(11, 8)))   // none lost in the battles asked for: up to eight others
        {
            if (played++ >= asked.Length && lost > 0) break;
            foreach (int i in Fresh(setup, (ulong)seed, true, true)) yield return i; Draws(false); while (View.Result == null) { if (_c.Paused) Hit(Key.Space); yield return 0; } for (int i = 0; i < 40 / Dt && !_c.CardStands; i++) yield return 0; yield return 0; bool mine = View.Result.Winner == 1 - View.Side; string more = _c.Card.More; GD.Print($"     {setup}, seed {seed}: {View.Result.Reason}, {_c.Card.Title} | {_c.Card.Why} | {more} | {_c.Card.Account.Best?.Class} {_c.Card.Account.Line}"); Check("one number for the same two ships", SameNumbers(), more);
            if (!mine || View.Result.Reason != Rules.SpaceEndReason.Task) continue; lost++; var names = View.Scene.Task.Ships.Select(i => _c.Log.Ships[i].Class).ToArray(); Check("a lost convoy: the reason is about the convoy", names.Any(n => more.Contains(n)), more); if (lost == 1) { Draws(true); for (int i = 0; i < 1 / Dt; i++) yield return 0; foreach (int i in Keep($"lost-{setup}-{seed}")) yield return i; }
        }
        Check("a convoy was lost", lost > 0, $"{lost}");
    }
    /// <summary>"The Barricade with its squadrons took 63 of 100 of your Edict" above, "Took 63 of 100 of the Edict's hull" below.</summary>
    bool SameNumbers()
    {
        var above = System.Text.RegularExpressions.Regex.Match(_c.Card.More, @"(?:[Tt]he|[Oo]ne) (\w+(?: I+)?)(?: with its squadrons)? took (\d+) of 100 of your (\w+(?: I+)?)"); var below = System.Text.RegularExpressions.Regex.Match(_c.Card.Account.Line, @"^took (\d+) of 100 of the (\w+(?: I+)?)'s hull"); return !above.Success || !below.Success || above.Groups[1].Value != _c.Card.Account.Best.Class || above.Groups[3].Value != below.Groups[2].Value || above.Groups[2].Value == below.Groups[1].Value;
    }

    /// <summary>The card names what decided the battle: after a defeat the dearest mistake, after a victory the best move, and is silent when nothing stands out (order 85b). `each=N` battles, `seed=`; the sentences stand in the log to be read.</summary>
    IEnumerable<int> Told1()
    {
        string setup = _c.Setup; int named = 0, silent = 0, seed = (int)F("seed", 1) - 1; for (int tries = 0; tries < (int)F("each", 4); tries++)
        {
            var (_, told, result) = Foretold(setup, (ulong)++seed); float ends = result.Tick * SpaceLog.Tenth;
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = false, ByHand = Dt, Led = true, Idle = Idles, Fought = ends - 3, Seed = (ulong)seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; Hit(Key.Space); for (int i = 0; i < 60 / Dt && !_c.Ended; i++) yield return 0; foreach (int i in Wait(1.5f)) yield return i;
            string card = _c.CardSays; GD.Print($"     seed {seed}: winner {result.Winner}, {told}: {card}"); Check("it is the battle that was foretold", View.Result?.Tick == result.Tick && (result.Winner == 0 ? _c.Host.GoodMove : _c.Host.Mistake) == told, $"seed {seed}: {View.Result?.Tick} for {result.Tick}, {_c.Host.Mistake}, {_c.Host.GoodMove}");
            if (told != null && result.Winner >= 0) { named++; Check("the card names a ship of each side", card.Contains(_c.Log.Ships[told.Enemy].Class) && (told.Own < 0 || card.Contains(_c.Log.Ships[told.Own].Class)), card); } else silent++; foreach (int i in Keep($"why-{seed}")) yield return i;
        }
        Check("a card with a reason was found", named > 0, $"{named}, {silent} silent");
    }

    /// <summary>A Mandate nobody guards falls to five Wasps and a Rake, and the card says that an escort was missing (the Admiral, 26 December, 19:01); with a Writ in the fleet it never says so, and not after a victory. `many=2` lost battles of each kind from `seed=1` on.</summary>
    IEnumerable<int> NoEscorts()
    {
        foreach (var (own, alone) in new[] { ("Mandate", true), ("Mandate+Writ", false) })
        {
            int lost = 0; for (int seed = (int)F("seed", 1), last = seed + 8; seed < last && lost < (int)F("many", 2); seed++)
            {
                RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "raid", Choice = new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse(own), Rules.SpaceFleet.Parse("Wasp*5+Rake")] }, Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Led = true, Seed = (ulong)seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0;
                for (int i = 0; i < 6; i++) yield return 0; Hit(Key.Space); yield return 0; while (View.Result == null && _c.Clock < 1200) { _c.Hurry(_c.Clock + 1); yield return 0; } for (int i = 0; i < 60 / Dt && !_c.Ended; i++) yield return 0; foreach (int i in Wait(1.5f)) yield return i;
                string card = _c.CardSays; int hits = _c.Log.Engines.Where(e => e.Ship == 0).Select(e => e.Hits).DefaultIfEmpty(0).Max(); bool beaten = View.Result?.Winner == 1, says = card.Contains("had no escort"); GD.Print($"     {own}, seed {seed}: winner {View.Result?.Winner} after {_c.Clock:0} s, {hits} hits on the engines, {_c.Host.Mistake?.Kind}: {card}"); if (beaten) lost++;
                Check("the card says it when an escort was missing, and only then", says == (beaten && _c.Host.Mistake?.Kind == Rules.StoryKind.NoEscort) && (!says || alone && hits >= 2), $"{own}, seed {seed}: {card}"); if (says) Check("it says what helps, and who it was", card.Contains("One Writ beside it halves the danger.") && card.Contains(_c.Host.Mistake.Count > 1 ? "the Wasps shot up" : "the Wasp shot up"), card); if (beaten) foreach (int i in Keep($"{(alone ? "alone" : "writ")}-{seed}")) yield return i;
            }
            Check("lost battles were found", lost > 0, $"{own}: {lost}");
        }
    }

    /// <summary>The enemy gets what it came for: with the engines dead there is no way out, the button says why, and when the enemy goes home the card says what is left.</summary>
    IEnumerable<int> Lamed()
    {
        var foe = new Leaver(9999, true); /* a battle made for it, in which an engine dies of a few hits: in the raid they die in one start of many since the guns are weaker (four starts and none), and this asks what the screen says then, not how often it happens */ string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"); var soft = Rules.SpaceData.Load(data, Rules.SpaceParams.Load(System.IO.Path.Combine(data, "design")) with { EngineBitePoints = 3, QuietEnds = false }); /* and his own two hold their fire and have no order to attack: their hits stopped the Shiv's soft engines as well, so nobody could go home and the battle ended with "Nobody could hurt the other any more" (red on most starts since copy 33) */ RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Opens = false, StopsAtContact = false, ByHand = Real ? 0 : Dt, Setup = "lame", FoughtWith = soft, Seed = (ulong)F("seed", 1), Against = foe, Choice = new SpaceChoice { Place = "night", Fleets = [Rules.SpaceFleet.Parse("Mandate+Writ"), Rules.SpaceFleet.Parse(Opt("foe", "Shiv+Wasp*4"))] } }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; Hit(Key.Space); int big = Own(0); string name = _c.Log.Ships[big].Class; foreach (int own in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Behave(own, Rules.SpaceBehaviour.Passive)); while (View.Result == null && _c.Clock < 500 && View.Ship(big) is { CannotLeave: null }) yield return 0;
        Check("its engines die in this battle", View.Ship(big)?.CannotLeave == "engines", $"{_c.Clock:0} s, {View.Ship(big)?.CannotLeave}: take another seed"); if (View.Ship(big) == null) yield break; foe.Now = true; foreach (int i in Wait(0.3f)) yield return i; Check("the news says it", _c.News.Contains($"Your {_c.Which(big)}'s engines are dead."), string.Join(" / ", _c.News));
        foreach (int i in Choose(big)) yield return i; foreach (int i in Go(() => _c.ButtonAt("Retreat"), 0.3f)) yield return i; foreach (int i in Wait(0.4f)) yield return i; Check("the button says why not", _c.Helps.EndsWith("it cannot leave."), _c.Helps); foreach (int i in Keep("A-why-not")) yield return i; GD.Print($"     help: {_c.Helps}");
        foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; string click = _c.Refused; Check("a click there is answered with a word", click != null, $"{click}"); foreach (int i in Go(() => new Vector2(Size.X * 0.5f, 90), 0.2f)) yield return i; foreach (int i in Wait(3)) yield return i; Hit(Key.R); yield return 0; Check("and so is the key", _c.Refused != null, $"{_c.Refused}"); foreach (int i in Wait(0.5f)) yield return i; Check("it has no such order", View.Ship(big)?.Order?.Kind != Rules.SpaceOrderKind.Retreat, $"{View.Ship(big)?.Order?.Kind}"); GD.Print($"     refused: {click}");
        while (View.Result == null && _c.Clock < 800) yield return 0; for (int i = 0; i < 25 / Dt && _c.CardSays == ""; i++) yield return 0; foreach (int i in Wait(1)) yield return i; foreach (int i in Keep("B-card")) yield return i; string card = _c.CardSays; GD.Print($"     {View.Result?.Reason}: {card}"); Check("the card says what is left", View.Ship(big) == null || card.StartsWith("Crippled") && card.Contains("got away.") && card.Contains($"Your {_c.Which(big)}'s engines are dead."), card);
    }

    /// <summary>Two of the same are sent home with one key (the Admiral, 29 December, 04:00): the seconds stand at the end of both ways, before the key, after it and in the whole field, and never on each other nor on a ship.</summary>
    IEnumerable<int> Two()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Opens = false, StopsAtContact = false, ByHand = Dt, Setup = "two", Seed = (ulong)F("seed", 1), Against = new Nobody(), Choice = new SpaceChoice { Place = Opt("place", "night"), Fleets = [Rules.SpaceFleet.Parse(Opt("fleet", "Bond+Bond")), Rules.SpaceFleet.Parse("Rake")] } }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; var mine = Mine().ToArray(); if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(1.5f)) yield return i; if (!_c.Paused) Hit(Key.Space);
        Draws(true); foreach (int i in Choose(mine[0])) yield return i; _ctrl = true; Hit(Key.A); _ctrl = false; yield return 0; Check("all of them are chosen", _c.Chosen.Count == mine.Length, $"{_c.Chosen.Count} of {mine.Length}"); foreach (int i in Go(() => _c.ButtonAt("Retreat"), 0.3f)) yield return i; foreach (int i in Wait(2)) yield return i; foreach (int i in Look("before the key")) yield return i; foreach (int i in Keep("two-before")) yield return i;
        Hit(Key.R); foreach (int i in Go(() => new Vector2(Size.X * 0.93f, Size.Y * 0.93f), 0.2f)) yield return i; /* over his ships' card: on the field the pointer itself would ask for a way */ foreach (int i in Wait(1)) yield return i; foreach (int i in Look("after the key")) yield return i; foreach (int i in Keep("two-after")) yield return i; Hit(Key.Space); foreach (int i in Wait(3)) yield return i; foreach (int i in Look("on the way")) yield return i; foreach (int i in Keep("two-on-the-way")) yield return i; Hit(Key.Key0); foreach (int i in Wait(2)) yield return i; foreach (int i in Look("in the whole field")) yield return i; foreach (int i in Keep("two-whole-field")) yield return i;
        IEnumerable<int> Look(string when)
        {
            int all = 0, close = 0; string over = "", ships = ""; for (int k = 0; k < 20 && View.Result == null; k++)
            {
                yield return 0; var said = _c.Others.Where(o => o.Text.StartsWith("Leaves in") || o.Text.StartsWith("Jumps in")).Select(o => o.Box).ToArray(); /* what is left of them when the picture is drawn: words under a panel are taken away */ if (said.Length >= mine.Length) all++; for (int a = 0; a < said.Length; a++) for (int b = a + 1; b < said.Length; b++) if (said[a].Intersects(said[b])) over = $"{said[a]} and {said[b]}";
                var ends = _c.Lying.Where(l => _c.WhenBoxes.ContainsKey(l.Ship)).Select(l => (l.Ship, On: _c.Scene.Cam.UnprojectPosition(l.At), Box: _c.WhenBoxes[l.Ship])).ToArray(); for (int a = 0; a < ends.Length; a++) for (int b = a + 1; b < ends.Length; b++) if (Math.Abs(ends[a].On.X - ends[b].On.X) < (ends[a].Box.Size.X + ends[b].Box.Size.X) / 2 && Math.Abs(ends[a].On.Y - ends[b].On.Y) < ends[a].Box.Size.Y) close++;
                foreach (int m in Mine()) { var at = Spot(m); if (_c.WhenBoxes.Any(w => w.Value.HasPoint(at))) ships = $"{_c.Which(m)} at {at}"; }
            }
            GD.Print($"     {when}: the ends so near that the words would lie on each other in {close} of 20 pictures; {string.Join(", ", _c.Others.Select(o => o.Text))}"); Check($"{when}: the seconds of every one can be read", all >= 18, $"in {all} of 20 pictures"); Check($"{when}: none lies on another", over == "", over); Check($"{when}: nor on a ship", ships == "", ships);
        }
    }

    /// <summary>The player's own ships, in a battle in which nobody disturbs them.</summary>
    IEnumerable<int> Own1()
    {
        foreach (int i in Again(new Nobody(), false)) yield return i; float edge = View.Scene.RadiusMm / 1000f - View.Data.Params.EdgeM; int big = Own(0), small = Own(1); string At(int ship) => $"list {_c.RowSays(ship)}, order {View.Ship(ship)?.Order?.Kind} with {View.Ship(ship)?.Order?.Points.Length} points, leaves at {View.Ship(ship)?.LeavesAt / 10f}, now {_c.Clock:0.0}, field {string.Join(" / ", _c.Others.Select(o => o.Text))}, help {_c.Helps}";
        foreach (int i in Choose(big)) yield return i; Over(_c.Scene.Ships[big].Flight.Place(_c.Clock), 15000, 0); foreach (int i in Wait(0.3f)) yield return i;
        // the way out stands on the field before the click, with the seconds
        foreach (int i in Go(() => _c.ButtonAt("Retreat"), 0.3f)) yield return i; float asked = _now; while (_now - asked < 4 && !_c.Helps.Contains("Gone in")) yield return 0; foreach (int i in Wait(1)) yield return i;
        int before = Number(_c.Helps); Check("the way out is shown before the click", _c.WayShown && _c.Lying.Any(l => l.Ship == big && l.At.Length() > edge), At(big)); Check("and in how many seconds it would be gone", before > 15, At(big)); foreach (int i in Keep("1-before")) yield return i; Check("nothing is ordered yet", View.Ship(big).Order?.Kind != Rules.SpaceOrderKind.Retreat && _c.RowSays(big) != "Leaving", At(big));
        // the click is answered in the next picture, also while the battle stands
        foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; Check("the list answers the click at once", _c.RowSays(big).StartsWith("Leaving"), At(big)); foreach (int i in Go(() => new Vector2(Size.X * 0.5f, 90), 0.2f)) yield return i; foreach (int i in Wait(1)) yield return i; Check("the seconds are those that were shown", Math.Abs(Number(_c.RowSays(big)) - before) <= 1, $"{before} before, {At(big)}"); foreach (int i in Keep("2-ordered")) yield return i;
        Hit(Key.Space); foreach (int i in Wait(2)) yield return i; var s = View.Ship(big); Check("the battle has the order", s.Order?.Kind == Rules.SpaceOrderKind.Retreat && s.Leaving, At(big)); Check("the seconds run with the battle", s.LeavesAt > 0 && Math.Abs(Number(_c.RowSays(big)) - (s.LeavesAt / 10f - _c.Clock)) <= 1.1f, At(big));
        Hit(Key.X); foreach (int i in Wait(0.5f)) yield return i; Check("Stop calls it off", View.Ship(big).Order?.Kind != Rules.SpaceOrderKind.Retreat && !View.Ship(big).Leaving && _c.LeaveWords(big) == null, At(big));
        // the small one by the key, over a waypoint
        foreach (int i in Choose(small)) yield return i; Hit(Key.R); foreach (int i in Wait(0.6f)) yield return i; Check("the key does the same", View.Ship(small).Order?.Kind == Rules.SpaceOrderKind.Retreat, At(small)); foreach (int i in Choose(small)) yield return i; Hit(Key.Space); yield return 0;
        Over(_c.Scene.Ships[small].Flight.Place(_c.Clock), 9000, 0); foreach (int i in Wait(0.3f)) yield return i; var p = FreeSpot(); Shift(true); foreach (int i in Go(() => p, 0.2f)) yield return i; var goal = _c.FieldAt(p); foreach (int i in Click(MouseButton.Right)) yield return i; Shift(false); Hit(Key.Space); foreach (int i in Wait(0.8f)) yield return i; var o = View.Ship(small).Order;
        Check("Shift adds a waypoint before the edge", o?.Kind == Rules.SpaceOrderKind.Retreat && o.Points.Length == 2 && Apart(o.Points[0], goal) < 2.5f * _c.Metres + 15 && SpaceLog.Place(o.Points[1].X, o.Points[1].Y).Length() > edge, At(small)); foreach (int i in Keep("3-waypoint")) yield return i;
        Hit(Key.Space); yield return 0; if (_c.PointsAt(small).Length == 2 && Clear(_c.PointsAt(small)[0])) { foreach (int i in Go(() => _c.PointsAt(small)[0], 0.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; } Hit(Key.Space); foreach (int i in Wait(0.8f)) yield return i; Check("a two-finger tap takes it away again", View.Ship(small).Order is { Kind: Rules.SpaceOrderKind.Retreat, Points.Length: 1 }, At(small));
        // the way out, to the end: the seconds never jump, the ring closes with the count, the ship goes through its ring of light
        _c.Host.Paused = false; float worst = 0, ring = 0, back = 0; int last = -1, steps = 0; string words = ""; bool counted = false; float gone1 = 0; for (int i = 0; i < 400 / Dt && View.Ship(small) != null; i++)
        {
            int n = Number(_c.RowSays(small)); if (n >= 0 && last >= 0 && View.Ship(small).LeavesAt - View.Tick < 400) { worst = Math.Max(worst, Math.Abs(n - last)); steps++; } last = n; if (_c.RowSays(small).StartsWith("Jumps in")) { counted = true; words = _c.RowSays(small); }
            if (_c.Closed.TryGetValue(small, out float share)) { back = Math.Max(back, ring - share); ring = share; if (Math.Abs(share - 0.5f) < Dt / 28) foreach (int k in Keep("4-count")) yield return k; } if (View.Ship(small).LeavesAt - View.Tick < 80 && !_c.InPicture(small)) Over(_c.Scene.Ships[small].Flight.Place(_c.Clock), 3000, 30); if (View.Ship(small).LeavesAt - View.Tick == 2 && _c.Clock - gone1 > 1) { gone1 = _c.Clock; foreach (int k in Keep("5-jump-open")) yield return k; } yield return 0;
        }
        float gone = _c.Clock; Check("the last forty seconds are counted one by one", steps > 300 && worst <= 1, $"{steps} pictures, worst step {worst}"); Check("at the edge it says when it jumps", counted && Number(words) <= 1, words); Check("the ring closes with the count", ring > 0.98f && back <= 0.001f, $"{ring:0.000}, back {back:0.000}"); Check("it is gone when the count is over", View.Ship(small) == null && _c.RowSays(small) == "Got away" || _c.RowSays(small).StartsWith("Jumps"), At(small));
        bool goes = false; float seen = 0; for (int i = 0; i < 2 / Dt; i++) { yield return 0; var ship = _c.Scene.Ships[small]; goes |= ship.Leaves; if (ship.Node.Visible) seen = _c.Clock - gone; if (i % 3 == 0 && i < 36) foreach (int k in Keep($"5-jump-{i:00}")) yield return k; }
        Check("it goes through the ring of light", goes && seen is > 0.3f and < 1, $"{goes}, in sight for {seen:0.00} s"); Check("the news says it", _c.News.Any(n => n.EndsWith("has left the field.")), string.Join(" / ", _c.News)); Check("nobody can choose it any more", !_c.Chosen.Contains(small), "");
    }

    /// <summary>Wasps that lie still and then leave, with a ship of the player's close enough to see it to the end: the count on them, the ring that closes, the ring of light, the news.</summary>
    IEnumerable<int> Counted()
    {
        var foe = new Leaver(F("after", 45), false, true); foreach (int i in Again(foe, false)) yield return i; int by = Own(1); var wasps = _c.View.Scene.Ships.Select((s, i) => (s, i)).Where(s => s.s.Class == "Wasp").Select(s => s.i).ToArray(); var mid = wasps.Select(w => SpaceLog.Place(View.Scene.Ships[w].X, View.Scene.Ships[w].Y)).Aggregate(Vector3.Zero, (a, b) => a + b) / wasps.Length; var to = SpaceLog.Mm(mid.Normalized() * (mid.Length() + 700)); _c.Host.Give(Rules.SpaceOrder.Behave(by, Rules.SpaceBehaviour.Passive)); _c.Host.Give(Rules.SpaceOrder.Behave(Own(0), Rules.SpaceBehaviour.Passive)); _c.Host.Give(Rules.SpaceOrder.Move(by, to)); Hit(Key.Space);
        for (int i = 0; i < 200 / Dt && !foe.Off; i++) yield return 0; Check("a Wasp was seen and they leave", foe.Off, $"{_c.Clock:0} s"); foreach (int i in Wait(1)) yield return i; int there = wasps.Count(w => View.Ship(w) != null); /* only of those he sees; since order 129 they lie farther apart */ Check("the news says that those he sees leave", _c.News.Any(n => n.EndsWith(there > 1 ? "Wasps are leaving." : "Wasp is leaving.")), $"{there} in sight: {string.Join(" / ", _c.News)}");
        var ring = new Dictionary<int, float>(); float back = 0, wrong = 0; int seen = 0, jumped = 0, lit = 0; string news = ""; int look = -1, none = 0; for (int i = 0; i < 150 / Dt && jumped < wasps.Length && none < 3 / Dt; i++)
        {
            yield return 0; none = wasps.Any(w => View.Ship(w) != null) ? 0 : none + 1; foreach (int w in wasps)
            {
                var v = View.Ship(w); if (v == null) { if (ring.Remove(w) && _c.Log.Lefts.Any(l => l.Ship == w)) { jumped++; if (_c.Scene.Ships[w].Leaves) lit++; news = string.Join(" / ", _c.News); if (w == look) for (int k = 0; k < 12; k++) { foreach (int q in Keep($"a-gone-{k:00}")) yield return q; yield return 0; yield return 0; yield return 0; } } continue; }
                if (v.LeavesAt < 0) { if (ring.ContainsKey(w)) back = 1; continue; } if (ring.Count == 0) { look = w; Over(_c.Scene.Ships[w].Flight.Place(_c.Clock), 2600, -20); yield return 0; } if (!_c.Closed.TryGetValue(w, out float now)) { wrong++; continue; }
                seen++; back = Math.Max(back, ring.GetValueOrDefault(w) - now); ring[w] = now; wrong = Math.Max(wrong, Math.Abs(Number(_c.LeaveWords(w)) - (v.LeavesAt / 10f - _c.Clock)) - 1.01f); if (w == look && Math.Abs(now - 0.6f) < Dt / 28) foreach (int q in Keep("a-count")) yield return q;
            }
        }
        Check("the count of their drives is seen", seen > 100, $"{seen} pictures, {jumped} jumped"); Check("the seconds are those of the drive", wrong <= 0, $"{wrong}"); Check("the ring only closes", back <= 0.001f, $"{back}"); Check("each goes through its ring of light", jumped > 0 && lit == jumped, $"{lit} of {jumped}"); Check("the news says that they got away", news.Contains("got away."), news); GD.Print($"     {jumped} jumped in sight; news: {news}");
    }

    /// <summary>A whole battle by the script: two small enemies behind the player's armoured ship are news as long as they are there, and every engine that is lost is.</summary>
    IEnumerable<int> Astern()
    {
        foreach (int i in Again(null, true)) yield return i; Hit(Key.Space); int big = Own(0), both = 0, stood = 0, none = 0, lame = 0, shot = 0; float since = 0, free = 0; string name = _c.Log.Ships[big].Class;
        while (View.Result == null && _c.Clock < 600)
        {
            yield return 0; if (View.Ship(big) is not { } s) break; var me = SpaceLog.Place(s.Motion.Xmm, s.Motion.Ymm); int At(float degrees, float far) => (s.State & 4) != 0 ? 0 : View.Ships.Count(f => f.Side != 0 && f.Class.Small && !f.Leaving && SpaceLog.Place(f.Motion.Xmm, f.Motion.Ymm) - me is var d && d.Length() < far && Math.Abs(Mathf.RadToDeg(Mathf.AngleDifference(Mathf.Atan2(d.X, -d.Z), Mathf.DegToRad(SpaceLog.Nose(s.Motion.H) + 180)))) < degrees);
            // with its engines dead there is nothing left that they can shoot from there: the line goes
            int near = At(45, 2500), loose = At(60, 3000); string line = _c.News.FirstOrDefault(n => n.EndsWith($"behind your {_c.Which(big)}.")); since = near >= 2 ? since + Dt : 0; free = loose == 0 ? free + Dt : 0;
            if (since > 0.1f) { both++; Check("two behind it are news", line != null && Number(line) >= near, $"{near} behind, {loose} about, {_c.Clock:0.0} s: {string.Join(" / ", _c.News)}"); if (both == 20) foreach (int i in Keep("9-behind")) yield return i; } if (free > 0.1f) { none++; Check("nobody there, no line", line == null, $"{_c.Clock:0.0} s: {line}"); } if (line != null) stood++;
            int hits = _c.Log.Engines.Where(e => e.Ship == big).Select(e => e.Hits).DefaultIfEmpty(0).Max(); if (hits > lame) { lame = hits; shot++; string want = hits >= 4 ? $"Your {_c.Which(big)}'s engines are dead." : $"Your {_c.Which(big)} lost an engine, {4 - hits} of 4 left."; Check("a lost engine is news", _c.News.Contains(want), $"{want} against {string.Join(" / ", _c.News)}"); Check("only the last word about them", _c.News.Count(n => n.StartsWith($"Your {name} lost an engine")) <= 1, string.Join(" / ", _c.News)); }
        }
        GD.Print($"     seed {_c.Seed}: over after {_c.Clock:0} s, two behind it for {both * Dt:0} s, the line stood for {stood * Dt:0} s, engines hit {shot} times"); Check("it happened in this battle", both > 0, "take another seed");
    }

    /// <summary>Enemies that leave while the player watches: from afar, close to, and with the camera somewhere else.</summary>
    IEnumerable<int> Theirs()
    {
        var foe = new Leaver(F("after", 6), Opt("all", "1") == "1"); foreach (int i in Again(foe, true)) yield return i; Hit(Key.Space); for (int i = 0; i < 300 / Dt && !foe.Off; i++) yield return 0; foreach (int i in Wait(1)) yield return i;
        Check("the news says that they leave", _c.News.Any(n => n.EndsWith("leaving.")), string.Join(" / ", _c.News)); float next = 0; int shots = 0, clicks = 0, there = 0, gone = 0, on = 0, shared = 0; var hid = new HashSet<int>(); var guess = new Dictionary<int, List<(float At, float Says)>>(); var counting = new HashSet<int>(); var backs = new Dictionary<int, (int Told, int Raw, int Was, int WasRaw, int Most)>(); _dice.Seed = (ulong)F("dice", 1); float when = _c.Clock;
        while (View.Result == null && _c.Clock - when < 300)
        {
            yield return 0;
            foreach (int f in Foes()) if (_c.LeaveWords(f) is { } w)
                {
                    if (!guess.TryGetValue(f, out var list)) guess[f] = list = []; float left = _c.LeaveSeconds(f); if (!float.IsNaN(left) && (list.Count == 0 || _c.Clock - list[^1].At > 5)) list.Add((_c.Clock, left)); if (_c.InPicture(f)) { there++; if (!_c.LeaveBoxes.ContainsKey(f)) { gone++; if (gone % 20 == 1) foreach (int i in Keep($"5-none-{gone}")) yield return i; } } else if (_c.EdgeMarks.Any(m => m.Ship == f)) { bool both = View.Ships.Any(s => s.Id != f && _c.MarkOf(s.Id) == f); string says = char.ToLowerInvariant(w[0]) + w[1..]; if (both) shared++; Check(both ? "one mark speaks for both" : "its mark at the edge has the seconds", _c.WordsOn(f).EndsWith(both ? says.Replace("leaves", "leave") : says) && char.IsDigit(_c.WordsOn(f)[0]) == both, _c.WordsOn(f)); } else if (_c.MarkOf(f) is var one && one != f) Check("the mark that speaks for it is there", !_c.InPicture(one) && _c.WordsOn(f) == _c.WordsOn(one), $"{f} with {one}: {_c.WordsOn(one)}");
                    if (w.StartsWith("Jumps in")) counting.Add(f);
                    if (w.StartsWith("Leaves in about ") && !float.IsNaN(_c.MeasuredNow(f))) { int told = int.Parse(w.Split(' ')[3]), raw = Math.Max(1, Mathf.RoundToInt(_c.MeasuredNow(f) / 5)) * 5; backs[f] = backs.TryGetValue(f, out var b) ? (b.Told + (told > b.Was ? 1 : 0), b.Raw + (raw > b.WasRaw ? 1 : 0), told, raw, Math.Max(b.Most, told - b.Was)) : (0, 0, told, raw, 0); }
                }
            foreach (var (a, box) in _c.LeaveBoxes) { if (_c.NamesAt.Any(q => q.Intersects(box))) { on++; if (on % 20 == 1) foreach (int i in Keep($"5-name-{on}")) yield return i; } bool under = _c.Panelled.Any(q => q.Intersects(box)), still = under && !hid.Add(a); if (!under) hid.Remove(a); Check("the words lie under no panel", !still, /* a line of news that came with this picture has its place from the next one on */ $"ship {a} at {box}, ring {_c.Scene.Cam.UnprojectPosition(_c.Scene.Ships[a].Node.Position)}"); foreach (var (b, other) in _c.LeaveBoxes) if (b > a) Check("the words of two ships do not touch", !box.Intersects(other), $"{a} and {b}"); }
            if (_c.Clock < next) continue; next = _c.Clock + 4; var here = Foes().Where(f => _c.LeaveWords(f) != null).ToArray(); if (here.Length == 0) continue; int look = here[_dice.RandiRange(0, here.Length - 1)]; if (shots++ % 2 == 0) { Over(_c.Scene.Ships[look].Flight.Place(_c.Clock), new[] { 2500f, 6000, 10000 }[shots / 2 % 3], Any(-180, 180)); foreach (int i in Wait(0.3f)) yield return i; foreach (int i in Keep($"6-theirs-{shots:00}")) yield return i; continue; }
            // outside the picture: one click on its mark goes there
            Over(-_c.Scene.Ships[look].Flight.Place(_c.Clock) * 0.8f, 4000, 0); foreach (int i in Wait(0.3f)) yield return i; if (View.Ship(look) == null || !_c.EdgeMarks.Any(m => m.Ship == look)) continue; foreach (int i in Keep($"7-mark-{shots:00}")) yield return i; Vector2 On() => _c.EdgeMarks.Where(m => m.Ship == look).Select(m => m.Box.GetCenter()).FirstOrDefault(_at);
            foreach (int i in Go(On, 0.2f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; foreach (int i in Wait(1.2f)) yield return i; clicks++; Check("a click on the mark goes to the ship", View.Ship(look) == null || _c.InPicture(look), $"ship {look}, {_c.Eye.Look} against {_c.Scene.Ships[look].Flight.Place(_c.Clock)}");
        }
        // the battle can end while a drive still counts: that ship is seen to go too, and the card waits for it
        foreach (var (late, at) in _c.Log.Jumps.Where(j => j.Value > _c.Clock - 0.3f && !_c.Log.Lefts.Any(l => l.Ship == j.Key)).Select(j => (j.Key, j.Value)).OrderBy(j => j.Value).ToArray())
        {
            Over(_c.Scene.Ships[late].Flight.Place(_c.Clock), 3000, 0); while (_c.Clock < at + 0.3f) yield return 0; foreach (int i in Keep("8-the-last-goes")) yield return i; while (_c.Clock < at + 1.3f) yield return 0; foreach (int i in Keep("8-the-last-gone")) yield return i; Check("the last one is seen to jump", !_c.Scene.Ships[late].Node.Visible && _c.CardAt > at + 1, $"ship {late}, jump at {at:0.0}, card at {_c.CardAt:0.0}");
        }
        GD.Print($"     {there} words, {gone} without room, {on} on a name, {shared} times one mark for two"); Check("its seconds stand at the ship, but for one time in twenty: then it looks out from behind a panel", there > 300 && gone * 20 <= there, $"{gone} of {there} without"); Check("they lie on no name, but for one time in fifty", on * 50 <= there, $"{on} of {there}"); int up = backs.Values.Sum(b => b.Told), rawUp = backs.Values.Sum(b => b.Raw); GD.Print($"     {backs.Count} ships with seconds: {up} times the number told went up, {rawUp} times the one measured"); Check("the seconds run down like a clock: up at most once for each ship", up <= backs.Count, $"{up} times, {backs.Count} ships"); int right = 0, said = 0; foreach (var (f, all) in guess.OrderBy(g => g.Key)) if (foe.Truth.TryGetValue(f, out int t)) { GD.Print($"     ship {f}: {string.Join(", ", all.Select(g => $"{g.Says:0} said {t * SpaceLog.Tenth - g.At:0} s before"))}"); foreach (var (at, says) in all) { float left = t * SpaceLog.Tenth - at, off = Math.Abs(says - left); said++; if (off <= Math.Max(5, 0.2f * left)) right++; Check("the seconds are never off by half", off <= Math.Max(8, 0.5f * left), $"ship {f}: {says:0} said {left:0} s before"); } } Check("four in five of them are right to a fifth, or five", said > 5 && right >= 0.8f * said, $"{right} of {said}"); // nobody can know how it will go round a rock GD.Print($"     {guess.Count} ships were seen leaving, {counting.Count} of them until their drive counted"); Check("marks were clicked", clicks > 0, ""); if (View.Result == null) { Check("the battle ends", false, $"{_c.Clock:0} s"); yield break; } for (int i = 0; i < 12 / Dt && !_c.Ended; i++) yield return 0; yield return 0; foreach (int i in Keep("8-card")) yield return i;
        GD.Print($"     seed {_c.Seed}: {View.Result.Reason}, {_c.CardSays}"); if (View.Result.Winner >= 0) Titled(); Check("the card knows who got away", _c.CardSays.Split(" | ").Count(w => w.Contains(": got away")) == _c.Log.Ships.Count(s => !s.Hand && !_c.Log.Deaths.Any(d => d.Ship == s.Id)) + _c.Log.Lefts.Count(l => _c.Log.Ships[l.Ship].Hand), _c.CardSays);
    }

    /// <summary>One side and then the other is told to go home, early and later and later still, and each time the card is asked whether it tells the truth: brought home or not, theirs and ours.</summary>
    IEnumerable<int> Titles()
    {
        string setup = _c.Setup; ulong seed = _c.Seed; var had = new SortedDictionary<string, int>(StringComparer.Ordinal); foreach (int who in new[] { 0, 1 }) foreach (float after in new[] { 1f, 60, 140 })
        {
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Seed = seed, Opens = false, StopsAtContact = false, ByHand = Dt, Led = true, Leader = who == 0 ? new Leaver(after, true, side: 0) : null, Against = who == 1 ? new Leaver(after, true) : null, Fought = after }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; Hit(Key.Space); for (int i = 0; i < 500 / Dt && !_c.Ended; i++) yield return 0; foreach (int i in Wait(1.5f)) yield return i;
            if (View.Result is not { Winner: >= 0 }) { GD.Print($"     {(who == 0 ? "we" : "they")} go after {after:0} s: no end"); continue; } string first = _c.CardSays.Split(" | ")[0]; GD.Print($"     {(who == 0 ? "we" : "they")} go after {after:0} s: {string.Join(" | ", _c.CardSays.Split(" | ").Take(2))}"); Titled(); if (had.TryAdd(first, 1)) foreach (int i in Keep("title-" + first.ToLowerInvariant().Replace(' ', '-'))) yield return i; else had[first]++;
        }
        string all = string.Join(", ", had.Select(h => $"{h.Key} {h.Value}")); GD.Print($"     {setup}: {all}"); Check("a fleet that was saved and one that was not were both there", (had.ContainsKey("You left the field") || had.ContainsKey("You drove them off") || had.ContainsKey("They broke off")) && (had.ContainsKey("You lost") || had.ContainsKey("You won")), all); // which of the four a fight can give depends on the fight
    }

    /// <summary>The title of the card, asked of the rules' own list of the ships: whoever brought at least half of the fleet home, by what the ships are worth, has left the field or was driven off; whoever did not has lost, and the line below says who got away.</summary>
    void Titled()
    {
        var r = View.Result; int me = _c.Side, lost = 1 - r.Winner; var fleet = _c.Host.Ended.Ships.Where(s => s.Side == lost).ToArray(); int all = fleet.Sum(s => s.Class.Worth), home = fleet.Where(s => s.Fate != Rules.ShipFate.Destroyed).Sum(s => s.Class.Worth); bool some = home > 0 && r.Reason is Rules.SpaceEndReason.Left or Rules.SpaceEndReason.Destroyed, half = 2 * home >= all; long Left(int side) => _c.Host.Ended.Ships.Where(s => s.Side == side && (s.Fate == Rules.ShipFate.OnField || side == lost && (s.Fate is Rules.ShipFate.Left or Rules.ShipFate.GotAway))).Sum(s => s.Class.Worth * 100L * Math.Max(0, s.Hull) / s.Class.HullMilli); string drove = Left(lost) > Left(r.Winner) ? "They broke off" : "You drove them off"; string card = _c.CardSays;
        string[] want = !some ? r.Reason == Rules.SpaceEndReason.Helpless && half ? lost == me ? ["You lost", "You left the field"] : [drove] : [lost == me ? "You lost" : "You won"] : lost == me ? [half ? "You left the field" : "You lost"] : half ? [drove, "Crippled"] : ["You won"]; GD.Print($"     {home} of {all} brought home by side {lost}, {r.Reason}");
        Check("the title says who has lost and who has only left", want.Any(w => card.StartsWith(w + " | ")), $"{string.Join(" or ", want)}: {card}"); if (some) Check("and the line below who got away", card.Contains(" got away"), card);
    }
}
