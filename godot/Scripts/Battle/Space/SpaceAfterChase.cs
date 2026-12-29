using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The end of the battle and what comes after it (78-before-and-after-the-battle, D): the card, the chase after those who ran, and in the chase the clock of their hot drives. rule: m7-pursuit §C
public partial class SpaceCommand
{
    /// <summary>This battle is the chase after another one: its fleets, its place and its dice come from there. rule: m7-pursuit §C1</summary>
    public Rules.SpaceChase Chase;
    /// <summary>The player goes after them; he wants to put another battle together.</summary>
    public event Action<Rules.SpaceChase> Pursues; public event Action New;

    /// <summary>The enemy's head: his grade from the page; a hunted fleet leaves as soon as its drives are cold. rule: m7-pursuit §C4</summary>
    Rules.ISpaceCommander Leads(Rules.SpaceScene scene) { if (Campaign != null) { var his = Campaign.Admiral(1 - Side, Choice.Grade); _hunted = his as Rules.HuntedEnemy; _withdraws = his as Rules.Withdrawal; return his; } var head = Against ?? Choice?.Enemy(scene, Seed) ?? Rules.SpaceFight.Enemy(scene, 1 - Side, Rules.AdmiralGrade.Normal, Seed); _withdraws = head as Rules.Withdrawal; return Chase == null || HuntsMe ? head : _hunted = new Rules.HuntedEnemy(1 - Side, head); }
    /// <summary>In this chase the player is the one who ran. rule: m7-pursuit §C7</summary>
    /// <summary>The side that is right behind the other from the start, or -1: in the battle after one that somebody fled from, here or on the map.</summary>
    int Hunter => Chase?.Hunter ?? (Arena is { HotSide: >= 0 and int hot } ? 1 - hot : -1); bool Chased => Hunter >= 0;
    bool HuntsMe => Chased && Hunter != Side; Rules.HuntedEnemy _hunted; Rules.Withdrawal _withdraws; bool _toldDoor;

    /// <summary>What the first line in the corner says of a chase.</summary>
    string ChaseAim() => HuntsMe && _host.OnlyFlees /* nobody could hold them off */ ? "They are right behind you. Run until your drives are cold." : HuntsMe ? "They are right behind you. Run until your drives are cold, and let one ship hold them off if you must." : "You are right behind them. Stop them before their drives are cold.";
    /// <summary>They have made up their mind: who runs, and who turns round for the others. He would see it a few seconds later. rule: m7-pursuit §C4</summary>
    void TellDoor()
    {
        if (_toldDoor || _hunted?.Stands is not { } stand || _clock < 2) return; _toldDoor = true; int all = _view.Ships.Count(s => s.Side != Side); if (stand.Count == 0) return;
        _news.Add((stand[0], stand.Count >= all ? all == 1 ? $"The {_log.Ships[stand[0]].Class} turns round and fights." : "They turn round and fight." : $"The {_log.Ships[stand[0]].Class} turns round to hold you off. The others run.", _clock, false));
    }

    /// <summary>They run from a battle of the campaign: said at once where their jump drives charge, for the light of it lies over the whole field, else as soon as he sees one of them; and who holds him off as soon as he sees that one. rule: m7-campaign-battles §Who runs</summary>
    void TellRuns()
    {
        if (Watching || _withdraws is not { Runs: true } w || _clock < 1) return; /* "holds you off": nobody is held off who only watches */ int left = _log.Ships.Count(s => s.Hand != (Side == 0) && !_away.Contains(s.Id) && !StillWaits(s.Id) && _log.Deaths.All(d => d.Ship != s.Id)); var seen = _view.Ships.Where(s => s.Side != Side).ToList();
        if (!_toldRuns && (seen.Count > 0 || _view.Scene.Charges)) { _toldRuns = true; if (seen.Count != 1 || w.Guard != seen[0].Id) _news.Add((seen.Find(s => s.Id != w.Guard)?.Id ?? -1, left == 1 ? "It runs." : "They run.", _clock, false)); }
        if (w.Jailer >= 0 && w.Jailer != _toldJailer) { _toldJailer = w.Jailer; _toldGuard = true; _news.Add((w.Jailer, $"Your field holds them. They come for the {_log.Ships[w.Jailer].Class}.", _clock, true)); }
        if (_toldGuard) return; if (w.Guard >= 0 && seen.Any(s => s.Id == w.Guard && !s.Leaving)) { _toldGuard = true; _news.Add((w.Guard, $"The {_log.Ships[w.Guard].Class} holds you off while the others run.", _clock, false)); }
        else if (w.WingsGuard && _view.Fighters.Any(f => f.Side != Side && f.Motion != null)) { _toldGuard = true; _news.Add((-1, $"Their squadrons hold you off while the {(left == 1 ? "ship runs" : "ships run")}.", _clock, false)); }
    }
    bool _toldRuns, _toldGuard; int _toldJailer = -1;

    // ---------------------------------------------------------------- the card

    SpaceAfter _card; /// <summary>The upper edge of the card, also before it can be seen.</summary>
    float CardFrom => _card.Top; public SpaceAfter Card => _card;

    /// <summary>The card, laid out but not shown. The field stays behind it and goes on.</summary>
    void Lay()
    {
        var r = _view.Result; bool won = r.Winner == Side; _page?.QueueFree(); _page = null; var ended = _host.Ended; var (title, ink, left) = Ends(r);
        string why = left ?? r.Reason switch { Rules.SpaceEndReason.Cap => "The time is up.", Rules.SpaceEndReason.Losses => r.Winner < 0 ? "Nobody could hurt the other any more." : won ? "Nobody could hurt the other any more. You lost less." : "Nobody could hurt the other any more. You lost more.", Rules.SpaceEndReason.Helpless => GotAway(!won), Rules.SpaceEndReason.Left => "Everybody has left the field.", _ => GaveUp ?? (won ? "No enemy ship is left." : r.Winner < 0 ? "No ship is left." : "None of your ships is left.") };
        if (left != null && GaveUp is { } gave) why += " " + gave;
        string took = $"{(ReadTo ? "The battle" : "It")} took {Long(r.Tick * SpaceLog.Tenth)}.", more = WhatDecided(r) ?? (!Watching && r.Winner == 1 - Side ? WhyLost() : null) ?? ""; more = (StoodThere(r) + more).TrimEnd(); if (Chase != null && r.Winner == Chase.Hunter)
        {
            // the chase and the battle before it are one story. rule: m7-pursuit §C5
            (title, ink, more) = Hunted(Chase, ended);
        }
        else if (Chase == null && Chased && !Watching && r.Winner == Hunter)
        {
            // a chase of the campaign: the same words, and how close it was. The battle before it was another day's. rule: 78-the-campaign-fights 5
            (title, ink) = Caught(Hunter, ended); more = ""; /* "it died alone, nobody could help it" is no lesson for who is hunted */ if (left == null && r.Reason is not (Rules.SpaceEndReason.Cap or Rules.SpaceEndReason.Losses or Rules.SpaceEndReason.Helpless or Rules.SpaceEndReason.Left) && HotLeft is > 0 and <= Close) why = $"{(HuntsMe ? "None of your ships" : "No enemy ship")} is left, {Mathf.CeilToInt(HotLeft)} s before {(HuntsMe ? "your" : "their")} drives were cold.";
        }
        bool can = !Watching && Campaign == null && Rules.SpaceChase.Can(ended, Side), comes = !Watching && Campaign == null && Rules.SpaceChase.Comes(ended, 1 - Side, Choice?.Grade ?? Rules.AdmiralGrade.Normal); bool flight = comes && Rules.SpaceChase.OnlyFlight(ended, 1 - Side); /* rule: m7-pursuit §C7 */ var mine = comes ? Rules.SpaceChase.Hunted(ended, 1 - Side).ToList() : null; string who = mine is { Count: 1 } ? $"your {mine[0].Class.Name}" : "your ships"; int fled = Rules.SpaceChase.Hunted(ended, Side).Count(), ran = can ? fled : 0; string hot = Long(ended.Data.Params.HotDriveTicks * SpaceLog.Tenth).Replace(" 0 s", "");
        Put(new SpaceAfter { Title = title, Ink = ink, Why = $"{why} {took}{NamesRead(ended)}", More = more, Lesson = Chase == null && more != "", Beaten = !Watching && r.Winner == 1 - Side, Film = Filmed == null && Filmable(ended, Chase), Kept = KeptName(), Side = Side, Sides = !Watching ? ("You", "Enemy") : Side == 0 ? ("The Hand", "The Collective") : ("The Collective", "The Hand"), Visible = false, Victor = VictorOf(ended), Account = Chase == null ? new SpaceAccount(ended, Side, began: FirstShot) : new SpaceAccount(Chase.First, Side, Chase, ended), Go = !comes ? "Pursue" : flight ? SpaceAfter.GetAway : SpaceAfter.FightOn, Runs = flight ? $"They come after you, right behind you. Nothing you have left can hurt them, and for {hot} {who} cannot jump." : comes ? $"They come after you: they will be right behind you, and for {hot} {who} cannot jump." : !can ? "" : $"{Capital(Said(ran))} ran. You come out right behind {(ran == 1 ? "it" : "them")}, and for {hot} {(ran == 1 ? "it" : "they")} cannot jump.", Map = Arena != null, Helps = !Watching && Chase == null && Campaign == null && Arena == null && r.Winner == 1 - Side && SpaceHelp.TipOf(SpaceRecords.Design, Choice?.Fight ?? Setup) is { What: { } what } tip ? $"{what} {tip.How}" : "", Foretells = can || flight, Follow = can ? WhoFollows(ended) : "", Stays = can || Watching || Arena != null ? "" : WhyNot(ended, Capital(Said(fled)), fled == 1 ? "it" : "them") });
        if (can || comes) Foresee(ended, ended.Result.Winner, flight);
    }

    const float Close = 30; // seconds: a chase that ended so shortly before the drives were cold says so
    /// <summary>The title of a chase's card, by how many were caught. rule: m7-pursuit §C5</summary>
    (string Title, Color Ink) Caught(int hunter, Rules.SpaceBattle ended)
    {
        int hunted = ended.Ships.Count(s => s.Side != hunter), caught = ended.Ships.Count(s => s.Side != hunter && s.Fate == Rules.ShipFate.Destroyed);
        if (hunter != Side) return (caught == hunted ? "They hunted you down" : caught > 0 ? $"{Capital(Said(hunted - caught))} of {Said(hunted)} got away" : "You got away", caught == hunted ? Orange : Look.Text);
        return (caught == hunted ? $"You hunted {(hunted == 1 ? "it" : "them")} down" : caught > 0 ? $"You caught {Said(caught)} of {Said(hunted)}" : hunted == 1 ? "It got away" : "They got away", caught > 0 ? Ui.You : Look.Text);
    }

    /// <summary>What a chase came to: the title of its card and the line about both battles. rule: m7-pursuit §C5</summary>
    (string Title, Color Ink, string More) Hunted(Rules.SpaceChase chase, Rules.SpaceBattle ended)
    {
        var (title, ink) = Caught(chase.Hunter, ended); var end = chase.End(ended);
        return (title, ink, chase.Hunter == Side ? $"{end.Words()}." : $"Two battles, {(end.Hunted == 1 ? end.Destroyed == 1 ? "your only ship lost" : "your ship got away" : $"{end.Destroyed} of your {end.Hunted} ships lost")}, {(end.OwnLost == 0 ? "none" : end.OwnLost)} of theirs.");
    }
    static string Said(int n) => n is > 0 and <= 8 ? new[] { "one", "two", "three", "four", "five", "six", "seven", "eight" }[n - 1] : n.ToString();

    Rules.SpaceChase _next; System.Threading.Tasks.Task<Rules.SpaceBattle> _quick;
    /// <summary>The chase after this battle, and in the background whether it would be over before he could give an order: a lone transport with a whole fleet right behind it. rule: m7-pursuit §C11</summary>
    void Foresee(Rules.SpaceBattle ended, int hunter, bool flight)
    {
        string design = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data", "design"); ulong number = Seed % 999_999 + 1; var next = _next = Rules.SpaceChase.Start(ended, hunter, Rules.SpaceChase.Refuge(Rules.SpaceGround.All(design), ended, number), number);
        var grade = Choice?.Grade ?? Rules.AdmiralGrade.Normal; int side = Side; _quick = System.Threading.Tasks.Task.Run(() => next.Quick(k => Rules.SpaceFight.Enemy(next.Scene, k, k == side ? Rules.AdmiralGrade.Normal : grade, next.Dice)));
        // led once as the computer leads and once as one click for the whole fleet does: what both catch he will catch. rule: m7-pursuit §C13
        _outlook = flight ? System.Threading.Tasks.Task.Run(() => next.ExpectFlight(() => Rules.SpaceFight.Enemy(next.Scene, side, Rules.AdmiralGrade.Normal, next.Dice), () => Rules.SpaceFight.Enemy(next.Scene, 1 - side, grade, next.Dice))) : hunter != side ? null : System.Threading.Tasks.Task.Run(() => next.Expect([() => Rules.SpaceFight.Enemy(next.Scene, side, Rules.AdmiralGrade.Normal, next.Dice), () => new Rules.SimpleEnemy(side)], () => Rules.SpaceFight.Enemy(next.Scene, 1 - side, grade, next.Dice)));
    }
    /// <summary>That chase is not shown: the card turns over to what came of it. rule: m7-pursuit §C11</summary>
    void TurnCard(Rules.SpaceBattle ended)
    {
        _outlook = null; // what would come of it has come: an answer that is late must not be written on this card
        var (title, ink, more) = Hunted(_next, ended); bool mine = _next.Hunter == Side; int seconds = Mathf.CeilToInt(ended.Tick * SpaceLog.Tenth), ran = ended.Ships.Count(s => s.Side != _next.Hunter); var old = _card;
        Put(new SpaceAfter { Title = title, Ink = ink, Why = mine ? $"You came out right behind {(ran == 1 ? "it" : "them")}. It took {seconds} s." : $"They came out right behind you. It took {seconds} s.", More = more, Film = Filmable(ended, _next), Seen = false, Kept = KeptName(), Side = Side, Victor = VictorOf(ended), Account = new SpaceAccount(_next.First, Side, _next, ended) }); old.QueueFree();
    }
    void Put(SpaceAfter card) { _card = card; card.Does += what => { switch (what) { case "pursue": Pursue(); break; case "again": Again?.Invoke(); break; case "another": Another?.Invoke(); break; case "keep": KeepIt(); break; case "new": New?.Invoke(); break; case "watch": WatchAgain(); break; case "leave": if (Campaign != null) Settle(); else Leave?.Invoke(); break; } }; AddChild(card); }

    /// <summary>Somebody ran and there is no chase: without this line the player looks for the button. rule: m7-pursuit §C1</summary>
    string WhyNot(Rules.SpaceBattle ended, string ran, string them) => Rules.SpaceChase.WhyNot(ended, Side) is not { } stay ? "" : stay.Count == 0 ? $"{ran} ran, but nothing you have left can hurt {them}."
        : stay.Count == 1 ? $"{ran} ran. Your {stay[0].Class.Name} could hurt {them}, but its {Broke(stay)}." : $"{ran} ran. Of your ships that could hurt {them}, {Plural(stay)}.";

    System.Threading.Tasks.Task<Rules.ChaseOutlook> _outlook;
    /// <summary>What will come of the chase stands on the card as soon as it has been fought to its end in the background: long before the card itself can be seen, on a slow machine a moment later. rule: m7-pursuit §C13</summary>
    void TellOutlook()
    {
        if (_card is { Comes: true, Known: false } card && _quick is null or { IsCompleted: true }) { var ran = _host.Ended.Ships.Where(s => s.Side == Side && s.Fate is Rules.ShipFate.Left or Rules.ShipFate.GotAway).ToList(); card.Knows(_quick is { IsCompletedSuccessfully: true, Result: { } over } ? $"They come after you and are on your {(ran.Count == 1 ? ran[0].Class.Name : "ships")} at once. It is over in {Mathf.CeilToInt(over.Tick * SpaceLog.Tenth)} s, too short for an order." : ""); }
        if (_outlook is not { IsCompleted: true } task) return; if (_card is { Comes: true, Known: false }) return; /* first whether there is anything to do at all */ _outlook = null; if (!task.IsCompletedSuccessfully) { GD.PushError($"the chase could not be foretold: {task.Exception}"); return; }
        if (_card.Comes) { if (!_card.NoFight) _card.Follow = Escape(task.Result); return; } _card.Outlook = task.Result; string says = WorthIt(_host.Ended, task.Result), who = _card.Follow; if (SpacePane.Wide($"{says} {who}") > GetViewportRect().Size.X - 40 && who.IndexOf(" Of the others") is > 0 and int more) who = who[..more]; /* else it would be cut off at both ends */ _card.Follow = $"{says} {who}".TrimEnd();
    }
    /// <summary>For the checks: the card says all it has to say.</summary>
    public bool Foretold => _card != null && _outlook == null && (!_card.Comes || _card.Known);

    /// <summary>What a flight will come to, before he presses the button: "You will probably get one of them away, perhaps both." rule: m7-pursuit §C13</summary>
    static string Escape(Rules.ChaseOutlook o)
    {
        int safe = o.Gone.Length, most = safe + o.Maybe.Length, ran = most + o.Sure.Length; string All(int n) => n < ran ? $"{Said(n)} of them" : n == 2 ? "both" : $"all {Said(n)}";
        if (ran == 1) return most == 0 ? "It will hardly get away." : safe == 0 ? "It may get away, but it will be close." : "It will probably get away.";
        return most == 0 ? $"You will hardly get {(ran == 2 ? "either" : "any")} of them away." : safe == 0 ? $"You may get {(most == 1 ? "one" : most == 2 ? "one or two" : "some")} of them away." : $"You will probably get {All(safe)} away{(most > safe ? $", perhaps {(most == ran ? All(most) : Said(most))}" : "")}.";
    }

    /// <summary>Whether it is worth it, before he presses the button: "You will probably catch one of them, perhaps two. It may cost you the Writ." rule: m7-pursuit §C13</summary>
    static string WorthIt(Rules.SpaceBattle ended, Rules.ChaseOutlook o)
    {
        int sure = o.Sure.Length, most = sure + o.Maybe.Length, ran = most + o.Gone.Length, lost = o.Lost.Length; string they = ran == 1 ? "It" : "They", get = o.Turn ? "destroy" : "catch"; string All(int n) => n < ran ? Said(n) : n == 2 ? "both" : $"all {Said(n)}";
        var first = lost > 0 ? ended.Ships[o.Lost[0]] : null; string price = lost == 0 ? "" : lost > 1 ? $" It may cost you {Said(lost)} ships." : $" It may cost you {(ended.Ships.Count(s => s.Class == first.Class && s.Fate == Rules.ShipFate.OnField) > 1 ? SpaceDeed.Many([first.Class.Name]) : $"the {first.Class.Name}")}.";
        if (o.Turn && o.Beaten) return $"{they} will not run: {(ran == 1 ? "it is" : "they are")} strong enough to turn round and beat you.{price}"; // rule: m7-pursuit §C4b
        string turn = o.Turn ? $"{they} will not run but turn round and fight. " : "";
        return turn + (most == 0 ? $"You will hardly {get} {(ran == 1 ? "it" : ran == 2 ? "either of them" : "any of them")}{(o.Turn ? "" : " in that time")}." : ran == 1 ? sure == 1 ? $"You will probably {get} it." : $"You may {get} it, but it will be close."
            : sure == 0 ? $"You may {get} {(most == 1 ? "one" : most == 2 ? "one or two" : "some")} of them." : $"You will probably {get} {All(sure)}{(sure < ran ? " of them" : "")}{(most > sure ? $", perhaps {All(most)}" : "")}.") + price;
    }

    /// <summary>
    /// When not all of the player's ships go along: who does, and why the others do not. "Only your Writ can follow: the Mandate's engines are dead." Empty: everybody goes. rule: m7-pursuit §C2 (order 119)
    /// </summary>
    string WhoFollows(Rules.SpaceBattle ended)
    {
        var stay = Rules.SpaceChase.StayBehind(ended, Side).ToList(); var go = Rules.SpaceChase.Hunters(ended, Side).ToList(); if (stay.Count == 0) return ""; bool twins = go.Any(s => stay.Any(t => t.Class == s.Class)); // of the same class: "your Mandate" could be either of them
        string lead = go.Count == 1 ? $"Only {(twins ? "one" : "your")} {go[0].Class.Name} can follow" : stay.Count == 1 ? $"{(twins ? "One" : "Your")} {stay[0].Class.Name} stays behind" : $"{Capital(Said(go.Count))} of your {Said(go.Count + stay.Count)} ships can follow";
        if (stay.Find(s => ended.Scene.Task?.Docks(s.Id) == true) is { } docked) // rule: m7-space-battle §31.8
        {
            stay.Remove(docked); string lies = $"{docked.Class.Name} lies in its dock";
            return stay.Count > 1 ? $"{lead}. The {lies}. Of the others, {Plural(stay)}." : stay.Count == 1 ? $"{lead}. The {lies}, and the {stay[0].Class.Name}'s {Broke(stay)}." : go.Count > 1 ? $"{lead}: it lies in its dock." : $"{lead}: the {lies}.";
        }
        return stay.Count > 1 ? $"{lead}. Of the others, {Plural(stay)}." : $"{lead}: {(go.Count > 1 ? "its" : twins ? "the other's" : $"the {stay[0].Class.Name}'s")} {Broke(stay)}.";
    }
    static string Broke(IReadOnlyList<Rules.SpaceShip> one) => one[0].EnginesOut ? "engines are dead" : "jump drive is broken";
    static string Plural(IReadOnlyList<Rules.SpaceShip> many) { int engines = many.Count(s => s.EnginesOut), drives = many.Count - engines; return drives == 0 ? "all have dead engines" : engines == 0 ? "all have a broken jump drive" : $"{Said(engines)} {(engines == 1 ? "has" : "have")} dead engines and {Said(drives)} a broken jump drive"; }

    /// <summary>After them, or they after him: to the place where the others fled, with what is left. rule: m7-pursuit §C3</summary>
    void Pursue()
    {
        if (_next == null) return; if (_quick is { } quick && System.Threading.Tasks.Task.WaitAny([quick], 400) == 0 && quick.IsCompletedSuccessfully && quick.Result is { } over) TurnCard(over); else Pursues?.Invoke(_next);
    }

    // ---------------------------------------------------------------- the clock of the hot drives

    const float Soon = 60; // seconds: from here on it is amber
    /// <summary>What stands under the battle's clock in a chase: how long they still cannot jump. Empty in any other battle. rule: m7-pursuit §C4</summary>
    public string HotSays { get { if (!Chased) return ChargeSays; if (Over) return ""; float left = HotLeft; string whose = HuntsMe ? "Your" : "Their"; return left > 0 ? $"{whose} drives are still hot: {(int)MathF.Ceiling(left) / 60}:{(int)MathF.Ceiling(left) % 60:00}" : left > -6 ? $"{whose} drives are cold" : ""; } }
    float HotLeft => _view.Scene.HotUntil(Chased ? 1 - Hunter : 1 - Side, _view.Data.Params) * SpaceLog.Tenth - _clock;
    /// <summary>The same in a battle of the campaign, as soon as they are seen to run or he has told one of his ships to: nobody can jump before the drives are charged. rule: m7-campaign-battles §Who runs</summary>
    string ChargeSays
    {
        get
        {
            bool ours = _view.Ships.Any(s => s.Side == Side && Retreats(s.Id)); if (!_view.Scene.Charges || Over || !_toldRuns && !ours) return ""; if (_toldRuns && _view.Ships.Any(s => s.Side == Side && s.Field is { Power: >= 1000 })) return "Your field holds them here"; float left = HotLeft; string whose = _toldRuns ? "Their" : "Your";
            return left > 0 ? $"{whose} jump drives are charging: {(int)MathF.Ceiling(left) / 60}:{(int)MathF.Ceiling(left) % 60:00}" : left > -6 ? $"{whose} jump drives are charged" : "";
        }
    }
    /// <summary>Written under the clock of the battle; returns how much room it took.</summary>
    float WriteHot(SpacePane p, float mid, float y) { string says = HotSays; if (says == "") return WriteTask(p, mid, y); p.Words(mid, y, says, HotLeft > Soon ? Bright : HotLeft > 0 ? Amber : HuntsMe || !Chased && !_toldRuns ? Ui.You : Ui.Enemy, middle: true); return 20; }

    /// <summary>For the checks, with ByHand: the battle goes on without pictures until this moment.</summary>
    public void Hurry(float until) { if (_clock >= until) return; float end = Math.Min(until, _clock + 20); while (_view.Tick * SpaceLog.Tenth < end && _view.Result == null) { Script(); _host.Work(true); Take(); } _clock = _s.Now = Math.Max(_clock, _view.Tick * SpaceLog.Tenth); }
}
