using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// For our own check (`-- --space-door PICTURE.png`): from the main menu to a battle, to its end and back with nothing but real clicks, and every button on the way pressed once. The battle itself runs faster than a player's.
/// Pictures PICTURE-N.png of every page. only=page: no battle, only the page before it, in half a minute; only=admirals: only who leads the fleets; only=waits: only the page while a battle is made ready, for every fight; only=wings: only the battle with squadrons aboard both fleets; only=fights:7: the named fights from the eighth on, each to its end; only=again: one battle again and again from its card, 24 times; only=sweep: the same while the memory is swept a thousand times a second, which presses out faults that kill the game once in a night; only=task: The Convoy, from the corner that says what it is about to the card that says that it got through; only=watch: two computer Admirals fight The Convoy, and the player only watches, to the card; only=often: twelve battles one after the other; only=film: a battle watched again from its card, see SpaceDoorCheck.Film.cs; only=kept: the battles the player keeps, see SpaceDoorCheck.Kept.cs. Leaves with 1 when something is not where it should be.
/// </summary>
public partial class SpaceDoorCheck : Node
{
    public Control Main; public string Path; IEnumerator<bool> _steps; int _good, _bad, _shot, _pictures; double _until;

    /// <summary>One step on. A step that breaks is a check that failed, and the last one.</summary>
    bool Goes() { try { return _steps.MoveNext(); } catch (Exception e) { _bad++; GD.PrintErr($"no   it broke: {e}"); return false; } }
    public override void _Process(double delta)
    {
        _steps ??= Steps().GetEnumerator(); _until -= delta; _pictures--; if (_until > 0 || _pictures > 0) return; if (Goes()) { _pictures = _until > 0 ? 3 : 0; /* a slow machine needs seconds for a picture, and a click is answered in the next one or the one after it */ return; } GD.Print($"{(_bad == 0 ? "ok  " : "no  ")} the door: {_good} of {_good + _bad}"); SetProcess(false); GetTree().Quit(_bad == 0 && _good > 0 ? 0 : 1);
    }

    T Find<T>(Func<T, bool> which) where T : Control { var all = new List<Node> { Main }; for (int i = 0; i < all.Count; i++) all.AddRange(all[i].GetChildren()); return all.OfType<T>().LastOrDefault(b => b.IsVisibleInTree() && which(b)); }
    void Check(string what, bool good) { if (good) _good++; else _bad++; GD.Print($"{(good ? "ok  " : "no  ")} {what}"); }
    void Press(Control on) => Press(on.GetGlobalTransform() * (on.Size / 2));
    void Press(Vector2 where)
    {
        var at = Main.GetViewport().GetScreenTransform() * where; Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at }); foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at });
    }
    /// <summary>A click on the button with this text.</summary>
    IEnumerable<bool> Click(string text) { var b = Find<BaseButton>(q => UiTest.TextOf(q) == text); Check($"the button \"{text}\" is there", b != null); if (b != null) Press(b); _until = 0.4; yield return true; }
    IEnumerable<bool> Shot(string page) { _until = 0.3; yield return true; GetViewport().GetTexture().GetImage().SavePng(Path.Replace(".png", "") + $"-{++_shot}.png"); GD.Print($"     picture {_shot}: {page}"); yield return true; }
    IEnumerable<bool> Until(Func<bool> there, double most) { double from = Time.GetTicksMsec(); for (int pictures = 0; !there() && (pictures < 30 || Time.GetTicksMsec() - from < most * 1000); pictures++) yield return true; }
    /// <summary>The page before the battle, and a click on something of it by its name.</summary>
    SpaceBefore Page => Find<SpaceBefore>(_ => true);
    IEnumerable<bool> On(string name) { var at = Page?.Where(name); if (at == null) { Check($"\"{name}\" is on the page", false); yield break; } Press(name.StartsWith("ship ") ? at.Value.Position + new Vector2(60, 12) : at.Value.GetCenter()); /* a ship by its name: further right are its squadrons */ _until = 0.15; yield return true; }
    /// <summary>The pointer goes there and does nothing.</summary>
    IEnumerable<bool> Hover(string name) { var at = Page?.Where(name); Check($"\"{name}\" is on the page", at != null); if (at == null) yield break; var to = Main.GetViewport().GetScreenTransform() * at.Value.GetCenter(); Input.ParseInputEvent(new InputEventMouseMotion { Position = to, GlobalPosition = to }); _until = 1.5; yield return true; }
    IEnumerable<bool> Drawn() { foreach (bool b in Until(() => Page?.Drawn == true, 30)) yield return b; Check("the charts are drawn", Page?.Drawn == true); }
    /// <summary>Each fight has its two Admirals; a click on one opens the list of all who could be it, everybody in it can be taken, "No Admiral" too, and a click beside it closes it. It stays the same fight, and the next one has its own two again. 79-the-admiral-has-a-face 1</summary>
    IEnumerable<bool> Leaders()
    {
        foreach (bool b in Hover("start")) yield return b; /* away from a ship: its picture lies over the last lines of the list */ var pairs = new HashSet<string>(); foreach (string f in Page.Names.Where(n => n.StartsWith("fight ")).ToArray()) { foreach (bool b in On(f)) yield return b; var (h, c) = Page.Admirals; if (!LeaderArt.Has(h) || !LeaderArt.Has(c)) Check($"{f} has two Admirals with a face: '{h}' and '{c}'", false); pairs.Add(h + c); } Check($"the fights have {pairs.Count} pairs of Admirals", pairs.Count > 5); string fight = Page.Now.Fight; var usual = Page.Admirals; foreach (bool b in Shot("the last fight with its two Admirals")) yield return b;
        foreach (int side in new[] { 0, 1 })
        {
            foreach (bool b in On($"admiral {side}")) yield return b; var all = Page.Names.Where(n => n.StartsWith($"admiral {side} ")).ToArray(); Check($"the list of side {side} has {all.Length - 1} Admirals and none", all.Length - 1 >= (side == 0 ? 9 : 6) && all[^1].EndsWith("No Admiral")); foreach (bool b in Shot($"who can lead side {side}")) yield return b;
            foreach (string one in all) { if (Page.Where(one) == null) foreach (bool b in On($"admiral {side}")) yield return b; foreach (bool b in On(one)) yield return b; string now = side == 0 ? Page.Admirals.Hand : Page.Admirals.Collective, want = one[10..]; if (now != (want == "No Admiral" ? "" : want)) Check($"a click on {want} takes him: '{now}'", false); }
            if (side == 1) continue; bool mine = Page.Now.Side == 0; Check($"only one has an Admiral: '{Page.WorthOf(0)}' and '{Page.WorthOf(1)}'", Page.WorthOf(0) == (mine ? "This makes it harder." : "This makes it easier.") && Page.WorthOf(1).EndsWith("% harder.")); foreach (bool b in Shot("only one has an Admiral")) yield return b;
        }
        Check($"it is still {fight}, with nobody aboard", Page.Now.Fight == fight && Page.Admirals == ("", "") && Page.WorthOf(0) + Page.WorthOf(1) == ""); foreach (bool b in Shot("no Admirals")) yield return b; foreach (bool b in On("admiral 0")) yield return b; Press(new Vector2(12, 60)); /* beside it at every "Interface size" */ _until = 0.2; yield return true; Check("a click beside the list closes it and does nothing else", Page.Where("admirals close") == null && Page.Now.Fight == fight);
        foreach (bool b in On("fight " + fight)) yield return b; Check("the fight has its own two again", Page.Admirals == usual);
    }
    /// <summary>The page while a battle is made ready: both Admirals of every fight stand at the head of their fleets, aboard their ship and with a line; in a chase one runs and one hunts; "No Admiral" has no head. each: a picture of every fight. 79-the-admiral-has-a-face 1, order 115</summary>
    IEnumerable<bool> Waits(bool each)
    {
        foreach (bool b in Hover("start")) yield return b; // away from a ship: its picture lies over the last lines of the list
        string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"), design = System.IO.Path.Combine(data, "design"); var all = Praedra.Core.SpaceBattle.SpaceLeaders.Load(data); int good = 0, tips = 0; var ground = Praedra.Core.SpaceBattle.SpaceGround.All(design)[0]; var fights = Page.Names.Where(n => n.StartsWith("fight ") && n != "fight " + SpaceChoice.Own).ToArray(); SpaceLoading bar = null;
        SpaceLoading Of(int side, (string, string) led, int hunter = -1) => SpaceLoading.Of(design, Page.Now.Place, side, Page.Now.Fleets, Page.Data, all, led, hunter < 0 ? null : hunter == side ? "They fled here. You come out right behind them." : "They came after you, and your jump drives are still hot.", chase: hunter < 0 ? null : ground, hunts: hunter == side);
        IEnumerable<bool> Look(SpaceLoading page, string what) { bar?.Free(); Page.GetParent().AddChild(bar = page); bar.Now = 0.8f; foreach (bool b in Until(() => bar.HasChart, 20)) yield return b; bar.QueueRedraw(); foreach (bool b in Shot(what)) yield return b; }
        foreach (string f in fights)
        {
            foreach (bool b in On(f)) yield return b; int side = Page.Now.Side; var page = Of(side, Page.Admirals); var (h, c) = page.Heads; bool fine = h.Name == Page.Admirals.Hand && c.Name == Page.Admirals.Collective && h.Aboard.StartsWith("Aboard the ") && c.Aboard.StartsWith("Aboard the ") && h.Says != "" && c.Says != ""; if (fine) good++; else Check($"{f}: {h}, {c}", false); yield return true; var (what, how) = SpaceHelp.TipOf(design, f[6..]); string tip = what == null ? "" : $"{what} {how}"; if (Page.HelpSays != tip) Check($"{f}: the tip on the page is \"{Page.HelpSays}\" instead of \"{tip}\"", false); else if (tip != "") tips++; if (!each) page.Free(); else { page.Tells(design, f[6..], true); foreach (bool b in Look(page, $"waiting for {f[6..]}")) yield return b; }
        }
        Check($"{good} of {fights.Length} fights wait with both Admirals", good == fights.Length && good > 9); Check($"{tips} fights have their tip over \"To battle\"", tips > 5); foreach (int side in new[] { 0, 1 }) { var page = Of(side, Page.Admirals, side); var (h, c) = page.Heads; Check($"the hunted runs: {h.Aboard} {c.Aboard}", (side == 0 ? h : c).Aboard.StartsWith("After them in the ") && (side == 0 ? c : h).Aboard.StartsWith("On the run in the ")); foreach (bool b in Look(page, "waiting for a chase")) yield return b; }
        var none = Of(0, ("", Page.Admirals.Collective)); Check("No Admiral has no head", none.Heads.Hand.Name == null && none.Heads.Collective.Name != null); foreach (bool b in Look(none, "waiting without an Admiral")) yield return b; bar.Free();
    }
    /// <summary>Every place, both arrows, every class of both sides, eight at the most, away again, squadrons, fair enemies, the switches, a surprise; and the page is as it was after coming back.</summary>
    IEnumerable<bool> ThePage()
    {
        IEnumerable<bool> Clicks(params string[] names) { foreach (string n in names) foreach (bool b in On(n)) yield return b; }
        int Worth(int side) => Page.Now.Fleets[side].Worth(Page.Data); /* with its squadrons, the number the page shows */ string was = Page.Now.Place; foreach (string p in Page.Places) { foreach (bool b in On("place " + p)) yield return b; if (Page.Now.Place != p) Check($"a click on the small chart of {p} shows it", false); } Check($"{Page.Places.Count} places can be clicked", Page.Now.Place == Page.Places[^1]);
        foreach (bool b in On("next")) yield return b; Check("the arrow behind the last place leads to the first", Page.Now.Place == Page.Places[0]); Key(Godot.Key.Left); _until = 0.2; yield return true; Check("the left key leads back", Page.Now.Place == Page.Places[^1]); Key(Godot.Key.Right); _until = 0.2; yield return true; Check("and the right key on", Page.Now.Place == Page.Places[0]);
        foreach (bool b in Clicks("place harvested", "place shallows")) yield return b; string home = Page.Now.Over; Check($"the Shallows lie over one of their systems: {home}", Page.Homes.Contains(home)); foreach (bool b in On("over next")) yield return b; Check($"the small arrow leads to the next one: {Page.Now.Over}", Page.Now.Over != home); foreach (bool b in On("over before")) yield return b; Check("and the other one back", Page.Now.Over == home);
        for (int i = 0; i < Page.Homes.Length && Page.Lies == 0; i++) foreach (bool b in On("over next")) yield return b; Check($"{Page.Now.Over} sees the Shallows turned half round", Page.Lies == 180); foreach (bool b in Drawn()) yield return b; foreach (bool b in Shot($"turned over {Page.Now.Over}, you defend")) yield return b; string there = Page.Now.Over; foreach (bool b in Clicks(Page.Now.Comes == SpaceChoice.Role.Attack ? "comes 0" : "comes 1")) yield return b; Check("who attacks there comes from the other side", Page.Now.Over == there && Page.Lies == 0); foreach (bool b in Drawn()) yield return b; foreach (bool b in Shot($"over {there}, you attack")) yield return b; foreach (bool b in Clicks("comes 0")) yield return b;
        foreach (bool b in On("over")) yield return b; Check($"a click on the name draws another: {Page.Now.Over}", Page.Homes.Contains(Page.Now.Over)); foreach (bool b in Shot("over " + Page.Now.Over)) yield return b; foreach (bool b in On("place harvested")) yield return b; Check("The Harvested World keeps its own", Page.Now.Over == "" && Page.Where("over") == null);
        foreach (int side in new[] { 0, 1 })
        {
            while (Page.Now.Fleets[side].Ships.Length > 0) { int had = Page.Now.Fleets[side].Ships.Length; foreach (bool b in On($"ship {side} 0")) yield return b; if (Page.Now.Fleets[side].Ships.Length != had - 1) { Check("a click on a ship takes it away", false); yield break; } }
            int all = 0; foreach (string add in Page.Names.Where(n => n.StartsWith($"add {side} ")).ToArray()) { foreach (bool b in On(add)) yield return b; all++; string cls = add[6..]; if (!Page.Now.Fleets[side].Ships.Any(q => q.Class == cls)) Check($"a click adds a {cls}", false); while (Page.Now.Fleets[side].Ships.Length > 6) foreach (bool b in On($"ship {side} 6")) yield return b; } Check($"side {side}: each of its {all} classes comes with a click", all is 14 or 15);
            string one = side == 0 ? "add 0 Writ" : "add 1 Wasp"; for (int i = 0; i < 9; i++) foreach (bool b in On(one)) yield return b; Check("eight ships and no more", Page.Now.Fleets[side].Ships.Length == 8); while (Page.Now.Fleets[side].Ships.Length > 2) foreach (bool b in On($"ship {side} 2")) yield return b;
        }
        var wing = Page.Names.FirstOrDefault(n => n.StartsWith("wing 0 0 ")); if (wing != null) { string before = Page.Now.Fleets[0].Line; foreach (bool b in On(wing)) yield return b; Check($"a click on a squadron changes its kind: {before} to {Page.Now.Fleets[0].Line}", Page.Now.Fleets[0].Line != before); }
        var seen = new HashSet<string>(); for (int i = 0; i < 5; i++) { foreach (bool b in On("fair")) yield return b; seen.Add(Page.Now.Theirs.Line); if (Math.Abs(Worth(0) - Worth(1)) * 100 > Worth(0) * 10) Check($"a fair enemy is worth the same: {Worth(0)} and {Worth(1)}", false); } Check($"five clicks, {seen.Count} fair enemies", seen.Count >= 4);
        // QA-215: ships that break no shield are no even fight, whatever they are worth
        foreach (bool b in On("lead 0")) yield return b; while (Page.Now.Fleets[0].Ships.Length > 0) foreach (bool b in On("ship 0 0")) yield return b; foreach (bool b in Clicks("add 0 Writ", "add 0 Writ", "add 0 Writ", "fair")) yield return b;
        Check($"three Writs against {Page.Now.Theirs.Line}: {Page.Bites(Page.Now)?.Words}", Page.Bites(Page.Now) == ("You cannot break a shield.", true)); foreach (bool b in Shot("three Writs")) yield return b;
        foreach (bool b in Clicks("add 0 Mandate", "fair")) yield return b; Check("with a Mandate it is a fight again", Page.Bites(Page.Now) == null);
        foreach (bool b in Clicks("lead 1", "comes 1", "enemy 2")) yield return b; Check("the switches: the Collective, attack, hard", Page.Now is { Side: 1, Comes: SpaceChoice.Role.Attack, Grade: Praedra.Core.SpaceBattle.AdmiralGrade.Hard, Attacker: 1 }); foreach (bool b in Shot("the Collective, hard")) yield return b;
        foreach (bool b in Clicks("lead 2", "place ice", "add 0 Edict")) yield return b; Check("he leads nobody and watches, an Edict in the Ice Field", Page.Now is { Watch: true, Side: 1, Place: "ice" } && Page.Now.Mine.Ships.Concat(Page.Now.Theirs.Ships).Any(s => s.Class == "Edict")); foreach (bool b in Shot("nobody leads, an Edict in the ice")) yield return b; foreach (bool b in Clicks("place belt", "lead 1")) yield return b; Check("he leads the Collective again", Page.Now is { Watch: false, Side: 1 }); if (Page.Stuck.Length > 0) Check($"too long for a place: {string.Join(", ", Page.Stuck)}", false);
        for (int i = 0; i < 5; i++) { foreach (bool b in On("surprise")) yield return b; int n = Page.Now.Mine.Ships.Length; if (n is < 3 or > 8 || Math.Abs(Worth(0) - Worth(1)) * 100 > Worth(1) * 10) Check($"a surprise is three to eight ships against a fair enemy: {Page.Now.Mine.Line} against {Page.Now.Theirs.Line}", false); } Check("five surprises", true); foreach (bool b in Shot("a surprise")) yield return b;
        var kept = Page.Now; Key(Godot.Key.Escape); _until = 0.5; yield return true; Check("Escape leads to the main menu", Page == null); foreach (bool b in Click("Battle test mode")) yield return b; Check("the page is as it was", Page.Now.Place == kept.Place && Page.Now.Mine.Line == kept.Mine.Line && Page.Now.Theirs.Line == kept.Theirs.Line && Page.Now.Side == 1 && Page.Now.Grade == kept.Grade);
        foreach (bool b in Clicks("lead 0", "comes 0", "enemy 1")) yield return b;
    }
    /// <summary>A click on a button of the card after the battle, by its name there.</summary>
    IEnumerable<bool> Card(string name) { /* it is made when the battle ends and shown some seconds later, and its buttons have a place only when it has been drawn once */ foreach (bool b in Until(() => Battle?.Ended == true && Battle.Card.At(name) != null, 10)) yield return b; var at = Battle?.Ended == true ? Battle.Card.At(name) : null; Check($"\"{name}\" is on the card", at != null); if (at != null) Press(at.Value); _until = 0.4; yield return true; }
    /// <summary>The first fight of the list, started with the big button.</summary>
    IEnumerable<bool> First() { foreach (bool b in On(Page.Names.First(n => n.StartsWith("fight ")))) yield return b; foreach (bool b in On("start")) yield return b; }
    SpaceCommand Battle => Find<SpaceCommand>(_ => true);
    /// <summary>A click on the question mark of the battle: it is a word of the picture there, not a button of the engine.</summary>
    IEnumerable<bool> Ask() { _until = 0.6; yield return true; /* a hand takes that long after Escape */ var at = Battle?.ButtonAt("help") ?? -Vector2.One; Check("the question mark is there", at.X > 0); if (at.X > 0) Press(at); foreach (bool b in Until(() => Find<Button>(q => q.Text == "Back to the battle") != null, 10)) yield return b; _until = 0.4; yield return true; }
    static void Key(Key key) { foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down }); }
    /// <summary>The battle is there, and Escape has ended the way in.</summary>
    IEnumerable<bool> There()
    {
        foreach (bool b in Until(() => Battle?.Raised == true, 240)) yield return b; yield return true; Check("the battle is there", Battle?.Raised == true); if (Battle?.Raised != true) yield break; Key(Godot.Key.Escape); int pictures = 0; foreach (bool b in Until(() => !Battle.Opening || pictures++ > 60, 240)) yield return b; /* the way home takes 0.6 s, and no picture counts for more than 0.1 s, however long it took to draw: so pictures are counted, not seconds */ Check($"Escape ends the way in, after {pictures} pictures", !Battle.Opening); yield return true;
    }
    /// <summary>No copy goes out mute (order 131): every file the table names is in the game, a heavy gun has fired and was played, and something came out of the battle's channel. A machine without loudspeakers mixes all the same.</summary>
    IEnumerable<bool> Hears()
    {
        foreach (bool b in There()) yield return b; if (Battle?.Sounds is not { } s) yield break; SpaceSounds.Choice = 2; var heard = s.Heard = new(); foreach (bool b in Rush()) yield return b;
        int shots = heard.Count(h => h.Event == "heavy fires" && h.How == "plays"); Check($"the battle is heard: {shots} heavy shots, at most {s.Loudest:0} dB{(s.Missing.Count == 0 ? "" : ", not in the game: " + string.Join(", ", s.Missing))}", s.Missing.Count == 0 && shots > 0 && s.Loudest > -40);
    }
    /// <summary>The battle is there; it is started with the space bar and runs forty times as fast, to its end.</summary>
    IEnumerable<bool> ToTheEnd()
    {
        foreach (bool b in There()) yield return b; if (Battle?.Raised != true) yield break; foreach (bool b in Rush()) yield return b;
    }
    /// <summary>
    /// One fight 24 times in one sitting, from its card: with other dice, from another start, and so on. With the sweeps the game died of the engine's C# library in the 1st to 4th battle until that was mended (2026-12-25; tools/mend-godotsharp):
    /// whatever gives the engine an address the sweep may move shows itself here within minutes.
    /// </summary>
    IEnumerable<bool> Again(bool sweep)
    {
        if (sweep) new System.Threading.Thread(() => { for (int n = 0; ; n++) { GC.Collect(n % 8 == 0 ? 1 : 0, GCCollectionMode.Forced, true, true); System.Threading.Thread.Sleep(1); } }) { IsBackground = true }.Start();
        foreach (bool b in First()) yield return b;
        for (int i = 0; i < 24; i++)
        {
            _until = 0.5; yield return true; foreach (bool b in ToTheEnd()) yield return b; if (Battle?.Ended != true) yield break;
            foreach (bool b in Card(i % 2 == 0 ? "again" : "another")) yield return b; Check($"battle {i + 1} in a row, {GC.GetTotalMemory(false) >> 20} MB", true);
        }
    }

    /// <summary>The battle runs forty times as fast, to its end.</summary>
    IEnumerable<bool> Rush()
    {
        GetViewport().Disable3D = true; Engine.MaxFps = 10; /* the battle gets the computer, not the picture */ Key(Godot.Key.Space); Battle.Host.Speed = 40; double from = Time.GetTicksMsec(), until = from + 240000; while (!Battle.Ended && Time.GetTicksMsec() < until) { _until = 0.5; yield return true; if (Battle.Paused && !Battle.Ended) Key(Godot.Key.Space); } /* it stops when the first enemy comes in sight, and again for the first that can break a shield */ Check("it ends with the card", Battle.Ended); Engine.MaxFps = 0; GD.Print($"     {Battle.View.Tick} ticks in {(Time.GetTicksMsec() - from) / 1000:0} s");
    }

    /// <summary>A surprise in which both fleets have squadrons aboard, until squadrons have fired at each other or at ships, one is down and one is back in its hangar. The screen has to know the same squadrons in the same order as the battle: on 2026-12-25 it did not, and stood still at the first fighter in sight.</summary>
    IEnumerable<bool> Wings()
    {
        bool fought = false; for (int go = 1; go <= 3 && !fought; go++) foreach (bool b in WingsOnce(go == 3, f => fought = f)) yield return b; // by chance two fleets can fight to the end without losing a squadron: then another surprise. A computer leads both: against a fleet that lies still no squadron takes off in 6 battles of 30, against one that is led in none of 40
    }
    IEnumerable<bool> WingsOnce(bool last, Action<bool> tell)
    {
        foreach (bool b in Hover("start")) yield return b; // away from a ship: its picture lies over the last lines of the list
        bool Carries(SpaceChoice c) => c.Fleets.All(f => f.Ships.Sum(s => s.Squadrons.Length) >= 4); for (int i = 0; i == 0 || i < 60 && !Carries(Page.Now); i++) foreach (bool b in On("surprise")) yield return b; var chosen = Page.Now; Check($"a surprise with squadrons on both sides: {chosen.Mine.Line} against {chosen.Theirs.Line}", Carries(chosen)); if (!Carries(chosen)) yield break;
        foreach (bool b in On("start")) yield return b; _until = 0.5; yield return true; foreach (bool b in There()) yield return b; if (Battle?.Raised != true) yield break; var log = Battle.Log; int aboard = chosen.Fleets.Sum(f => f.Ships.Sum(s => s.Squadrons.Length)); Check($"the screen knows {log.Crafts.Length} of {aboard} squadrons", log.Crafts.Length == aboard);
        bool Fought() => log.WingShots.Count > 0 && log.Downs.Count > 0; Battle.Host.Mine = new Praedra.Core.SpaceBattle.ComputerAdmiral(Battle.Side, Praedra.Core.SpaceBattle.AdmiralGrade.Normal, 7); GetViewport().Disable3D = true; Engine.MaxFps = 10; Key(Godot.Key.Space); Battle.Host.Speed = 40; double from = Time.GetTicksMsec(), until = from + 180000; int stood = 0; long tick = -1;
        while (!Battle.Ended && !Fought() && stood < 40 && Time.GetTicksMsec() < until) { _until = 0.5; yield return true; if (Battle.Paused && !Battle.Ended) Key(Godot.Key.Space); stood = Battle.View.Tick == tick ? stood + 1 : 0; tick = Battle.View.Tick; }
        GetViewport().Disable3D = false; Engine.MaxFps = 0; Battle.Host.Speed = 1; Check($"squadrons have fought after {Battle.View.Tick} ticks and {(Time.GetTicksMsec() - from) / 1000:0} s: {log.Berths.Count} times out of a hangar or into one, {log.WingShots.Count} shots, {log.Downs.Count} down{(Fought() || last ? "" : ": once more")}", Fought() || !last && Battle.View.Result != null); tell(Fought() || Battle.View.Result == null); Check("the battle did not stand still", stood < 40); foreach (bool b in Shot("squadrons in the fight")) yield return b; foreach (bool b in Stand()) yield return b;
        if (Battle.View.Result != null) { /* it is over: the last wreck burns before the card comes */ GetViewport().Disable3D = true; /* no picture counts for more than 0.1 s of the battle: drawn by a slow machine the last seconds take minutes. On 2026-12-26 one long first picture took in the whole battle at once, 493 s of it, and played after it at its own pace it was not through after four minutes: so it runs on as fast as before */ Battle.Host.Speed = 40; foreach (bool b in Until(() => Battle.Ended, 240)) yield return b; Battle.Host.Speed = 1; GetViewport().Disable3D = false; foreach (bool b in Card("new")) yield return b; } else { foreach (bool b in Ask()) yield return b; foreach (bool b in Click("Leave the battle")) yield return b; } Check("back on the page", Page != null);
    }

    /// <summary>The clock stands, or the battle is over: from here on it cannot end between a look and a click. On 2026-12-25 it did, 0.6 s after the look: the question mark was gone, and nothing after it could be clicked.</summary>
    IEnumerable<bool> Stand() { for (int i = 0; i < 20 && !Battle.Paused && Battle.View.Result == null; i++) { Key(Godot.Key.Space); _until = 0.5; yield return true; } _until = 0.3; yield return true; }

    static IEnumerable<bool> All(params IEnumerable<bool>[] parts) { foreach (var p in parts) foreach (bool b in p) yield return b; }
    /// <summary>Twelve battles one after the other, each left after some seconds: what the last one leaves behind is cleared away while the next one runs. On 2026-12-25 the game died once in its third battle, in the thread that does this.</summary>
    IEnumerable<bool> Often()
    {
        for (int i = 0; i < 12; i++)
        {
            foreach (bool b in First()) yield return b; if (i == 0) { _until = 1.5; yield return true; foreach (bool b in Shot("the loading picture")) yield return b; } foreach (bool b in There()) yield return b; if (Battle?.Raised != true) yield break; Key(Godot.Key.Space); _until = 3; yield return true; GC.Collect(); _until = 1; yield return true;
            foreach (bool b in All(Ask(), Click("Leave the battle"))) yield return b; Check($"battle {i + 1} is left, {GC.GetTotalMemory(false) >> 20} MB", Page != null); if (Page == null) yield break; GC.Collect(); _until = 0.5; yield return true;
        }
    }

    /// <summary>All places one after the other in one sitting, twice: what the whole program holds after each. The second time round nothing may be new.</summary>
    IEnumerable<bool> Tour()
    {
        for (int round = 1; round <= 2; round++) foreach (string place in Page.Places.ToArray())
        {
            foreach (bool b in All(On("place " + place), On("start"), There())) yield return b; if (Battle?.Raised != true) yield break; Key(Godot.Key.Space); _until = 2; yield return true; Holds($"round {round}, in {place}");
            foreach (bool b in All(Ask(), Click("Leave the battle"))) yield return b; Check($"{place} is left", Page != null); if (Page == null) yield break; for (int i = 0; i < 2; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); _until = 0.5; yield return true; } Holds($"round {round}, after {place}");
        }
        static void Holds(string when) => GD.Print($"HOLDS {when}: whole program {System.Environment.WorkingSet >> 20} MB, C# {GC.GetTotalMemory(false) >> 20}, pictures {(long)Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) >> 20}, points {(long)Performance.GetMonitor(Performance.Monitor.RenderBufferMemUsed) >> 20}, objects {Performance.GetMonitor(Performance.Monitor.ObjectCount)}, nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)}, orphans {Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount)}, resources {Performance.GetMonitor(Performance.Monitor.ObjectResourceCount)}");
    }

    /// <summary>Nobody leads: a fight of the list between two computer Admirals, watched to its card.</summary>
    IEnumerable<bool> Watches()
    {
        foreach (bool b in All(Hover("start"), On("fight the-convoy"), On("lead 2"), On("start"))) yield return b; _until = 0.5; yield return true; foreach (bool b in There()) yield return b; if (Battle?.Raised != true) yield break; Check($"he watches: {Battle.TaskSays}", Battle.Watching); _until = 3; yield return true; foreach (bool b in Shot("a watched battle")) yield return b;
        foreach (bool b in Rush()) yield return b; if (!Battle.Ended) yield break; GetViewport().Disable3D = false; _until = 1.5; yield return true; foreach (bool b in Shot($"its card: {Battle.CardSays}")) yield return b; Check("the card asks nobody to pursue", Battle.Card.At("pursue") == null); foreach (bool b in Card("new")) yield return b; Check("back on the page", Page != null);
    }

    /// <summary>The Convoy: its task in the corner, its clock, and its card when the troop ships are sent off as soon as they can jump. rule: m7-space-battle §31.7</summary>
    IEnumerable<bool> Convoy()
    {
        string f = Page.Names.First(n => n == "fight the-convoy"); foreach (bool b in All(Hover("start"), On(f), On("start"))) yield return b; _until = 0.5; yield return true; foreach (bool b in There()) yield return b; if (Battle?.Raised != true) yield break; Check($"the clock says when they can jump: {Battle.TaskSays}", Battle.TaskSays.StartsWith($"The convoy can jump in {(Battle.View.Scene.Task.Ready + Battle.View.Data.Params.JumpTicks - Battle.View.Tick) / 600}:")); _until = 3; yield return true; foreach (bool b in Shot("the task in the corner")) yield return b;
        var task = Battle.View.Scene.Task; Battle.Host.Mine = new Sender(task); string says = ""; GetViewport().Disable3D = true; Key(Godot.Key.Space); Battle.Host.Speed = 20; double until = Time.GetTicksMsec() + 240000; while (!Battle.Ended && Time.GetTicksMsec() < until) { _until = 0.2; yield return true; if (Battle.TaskSays != "") says = Battle.TaskSays; if (Battle.Paused && !Battle.Ended) Key(Godot.Key.Space); } GetViewport().Disable3D = false;
        Check($"the last word of the clock: {says}", says != ""); Check($"it ended with its task: {Battle.View.Result?.Reason}, {Battle.CardSays}", Battle.Ended && Battle.CardSays.Contains("onvoy")); _until = 1.5; yield return true; foreach (bool b in Shot("the card of the convoy")) yield return b; foreach (bool b in Card("new")) yield return b;
    }
    /// <summary>Every fight of the list that has a task, or the one named, led by two computers to its end: everything that stood under the clock and in the corner, a picture of the start, of every new word and of the card. rule: m7-space-battle §31.7 to §31.9</summary>
    IEnumerable<bool> Tasks(string only)
    {
        foreach (bool b in Hover("start")) yield return b; string design = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data", "design"); foreach (var f in Praedra.Core.SpaceBattle.SpaceFight.All(design).Where(f => f.Task != "" && (only == "" || f.Id == only)))
        {
            foreach (bool b in All(On("fight " + f.Id), On("start"))) yield return b; _until = 0.5; yield return true; foreach (bool b in There()) yield return b; if (Battle?.Raised != true) yield break; _until = 6; yield return true; foreach (bool b in Shot($"{f.Id}: {string.Join(" | ", Battle.Corner)}")) yield return b;
            var leads = new Praedra.Core.SpaceBattle.ComputerAdmiral(Battle.Side, Praedra.Core.SpaceBattle.AdmiralGrade.Normal, 7); var duty = Battle.View.Scene.Task; Battle.Host.Mine = duty.Side == Battle.Side ? leads : duty.Kind switch { Praedra.Core.SpaceBattle.SpaceTaskKind.Hold => new Goer(Battle.Side, duty.Place.Value), Praedra.Core.SpaceBattle.SpaceTaskKind.Raid => new Raider(Battle.Side, duty, leads), _ => leads }; var said = new HashSet<string>(); if (Battle.Paused) Key(Godot.Key.Space); double until = Time.GetTicksMsec() + 420000; GetViewport().Disable3D = true; Battle.Host.Speed = 20;
            while (!Battle.Ended && Time.GetTicksMsec() < until)
            {
                _until = 0.1; yield return true; if (Battle.Paused && !Battle.Ended) Key(Godot.Key.Space); string bare = System.Text.RegularExpressions.Regex.Replace(Battle.TaskSays, "[0-9]+", "0"); if (bare == "" || Battle.Ended || !said.Add(bare)) continue;
                Battle.Host.Speed = 1; GetViewport().Disable3D = false; _until = 1; yield return true; foreach (bool b in Shot($"at {Battle.View.Tick / 10} s: {Battle.TaskSays} | {string.Join(" | ", Battle.Corner)}")) yield return b; GetViewport().Disable3D = true; Battle.Host.Speed = 20;
            }
            GetViewport().Disable3D = false; Check($"{f.Id} ended: {Battle.View.Result}", Battle.Ended); _until = 1.5; yield return true; foreach (bool b in All(Shot($"its card: {Battle.CardSays}"), Card("new"))) yield return b; if (Page == null) yield break;
        }
    }
    /// <summary>Everybody goes to the place that the battle is about, the big ones round its middle, and fires from there.</summary>
    sealed class Goer(int side, Praedra.Core.SpaceBattle.GroundMark goal) : Praedra.Core.SpaceBattle.ISpaceCommander
    {
        bool _sent; public IReadOnlyList<Praedra.Core.SpaceBattle.SpaceOrder> Think(Praedra.Core.SpaceBattle.SpaceView v) { if (_sent) return []; _sent = true; return v.Ships.Where(s => s.Side == side).Select((s, i) => Praedra.Core.SpaceBattle.SpaceOrder.Move(s.Id, (goal.X + (i % 3 - 1) * 1_200_000L, goal.Y + goal.ReachMm * 3 / 5 + i / 3 * 700_000L))).ToList(); }
    }
    /// <summary>A computer leads the raid until it has found the raid's prey; then everybody fires at that and nothing else, and when it is burnt everybody goes home at once.</summary>
    sealed class Raider(int side, Praedra.Core.SpaceBattle.SpaceTask task, Praedra.Core.SpaceBattle.ISpaceCommander leads) : Praedra.Core.SpaceBattle.ISpaceCommander
    {
        bool _found, _home;
        public IReadOnlyList<Praedra.Core.SpaceBattle.SpaceOrder> Think(Praedra.Core.SpaceBattle.SpaceView v)
        {
            var own = v.Ships.Where(s => s.Side == side); if (v.TaskLeft == 0) { if (_home) return []; _home = true; return own.Select(s => Praedra.Core.SpaceBattle.SpaceOrder.Retreat(s.Id)).ToList(); }
            var prey = task.Ships.Where(i => v.Ship(i) != null).ToArray(); if (prey.Length == 0) return _found ? [] : leads.Think(v); if (_found) return []; _found = true; return own.Select(s => Praedra.Core.SpaceBattle.SpaceOrder.Attack(s.Id, prey[0])).ToList();
        }
    }
    /// <summary>The warships stay where they are and fire, the convoy is sent off when its drives are ready.</summary>
    sealed class Sender(Praedra.Core.SpaceBattle.SpaceTask task) : Praedra.Core.SpaceBattle.ISpaceCommander
    {
        bool _sent; public IReadOnlyList<Praedra.Core.SpaceBattle.SpaceOrder> Think(Praedra.Core.SpaceBattle.SpaceView v) { if (_sent || v.Tick < task.Ready) return []; _sent = true; return task.Ships.Where(i => v.Ship(i) != null).Select(i => Praedra.Core.SpaceBattle.SpaceOrder.Retreat(i)).ToList(); }
    }

    /// <summary>The named fights of the list, from the one with this number on, each fought to its end with a computer on both sides, and its card.</summary>
    IEnumerable<bool> Fights(int from)
    {
        foreach (bool b in Hover("start")) yield return b; /* no ship under the pointer: its plan covers the end of the list */ foreach (string f in Page.Names.Where(n => n.StartsWith("fight ")).Skip(from).ToArray())
        {
            foreach (bool b in All(On(f), On("start"))) yield return b; _until = 0.5; yield return true; foreach (bool b in There()) yield return b; if (Battle?.Raised != true) yield break; Battle.Host.Mine = new Praedra.Core.SpaceBattle.ComputerAdmiral(Battle.Side, Praedra.Core.SpaceBattle.AdmiralGrade.Normal, 7); foreach (bool b in Rush()) yield return b; if (!Battle.Ended) yield break;
            foreach (bool b in All(Shot($"{f}, the end"), Card("new"))) yield return b; Check($"{f}: back on the page, {GC.GetTotalMemory(false) >> 20} MB", Page != null); if (Page == null) yield break;
        }
    }

    /// <summary>Names made and thrown away on two threads while .NET moves things about: with Godot's library as it comes the game is dead within seconds (tools/mend-godotsharp).</summary>
    IEnumerable<bool> Names()
    {
        bool go = true; long made = 0; var threads = Enumerable.Range(0, 3).Select(t => new System.Threading.Thread(() => { for (int i = 0; System.Threading.Volatile.Read(ref go); i++) if (t == 2) { GC.Collect(1, GCCollectionMode.Forced, true, true); System.Threading.Thread.Sleep(2); } else { _ = new StringName("n" + i % 5000); System.Threading.Interlocked.Increment(ref made); } }) { IsBackground = true }).ToArray();
        GD.Print("     names thrown away for ten seconds: if this is the last line, Godot's library is not mended (tools/mend-godotsharp)"); foreach (var t in threads) t.Start(); _until = 10; yield return true; System.Threading.Volatile.Write(ref go, false); foreach (var t in threads) t.Join(); Check($"{made / 1000} thousand names thrown away, and the game lives", made > 100_000);
    }

    /// <summary>Lists handed to a mesh while another thread throws away whatever nobody holds: not one surface may be missing. Straight to the engine, without HeldLists: the library itself has to hold them (tools/mend-godotsharp). Only the packed game can show the fault: from the source .NET holds everything to the end of a method.</summary>
    IEnumerable<bool> Lists()
    {
        bool go = true; int filled = 0, missing = 0; var mesh = new ArrayMesh(); var v = new Vector3[600]; var ix = Enumerable.Range(0, 600).ToArray(); var sweep = new System.Threading.Thread(() => { while (System.Threading.Volatile.Read(ref go)) { GC.Collect(0, GCCollectionMode.Forced, true); GC.WaitForPendingFinalizers(); } }) { IsBackground = true }; sweep.Start();
        void One() { var lists = HeldLists.New(); lists[(int)Mesh.ArrayType.Vertex] = v; lists[(int)Mesh.ArrayType.Index] = ix; mesh.ClearSurfaces(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, lists); }
        ulong end = Time.GetTicksMsec() + 5000; while (Time.GetTicksMsec() < end) { for (int i = 0; i < 200; i++, filled++) { One(); if (mesh.GetSurfaceCount() != 1) missing++; } _until = 0; yield return true; }
        System.Threading.Volatile.Write(ref go, false); sweep.Join(); Check($"{filled} lists handed over while memory is swept, {missing} lost", missing == 0 && filled > 500);
    }

    /// <summary>A ship has a model for near and simpler ones for far. All of them must be measured to the same middle, or there is a distance at which none is drawn and the hull vanishes in flight.</summary>
    IEnumerable<bool> Whole()
    {
        var holes = new List<string>(); int swaps = 0; (float Wide, string Name) most = default;
        foreach (string name in SpaceShips.All)
        {
            var k = SpaceShips.Get(name); var ship = SpaceShips.Spawn(k); var far = ship.GetChildren().OfType<MeshInstance3D>().Where(m => !m.Name.ToString().StartsWith("Ring")).ToArray(); swaps += far.Length - 1;
            if (far.Length > 1 && far.Any(m => m.CustomAabb.Size == Vector3.Zero || m.CustomAabb != far[0].CustomAabb)) holes.Add(name); ship.Free();
            for (int i = 1; i < k.Meshes.Length; i++) { float wide = k.Meshes[i].GetAabb().GetCenter().DistanceTo(k.Meshes[i - 1].GetAabb().GetCenter()); if (wide > most.Wide) most = (wide, name); }
            yield return true;
        }
        Check($"{swaps} swaps between near and far models, none leaves a hole (measured each to its own middle: up to {most.Wide:0} m, {most.Name})", holes.Count == 0 && swaps > 20); if (holes.Count > 0) GD.Print("     holes: " + string.Join(", ", holes));
    }

    /// <summary>The other side of a fight with a task: the page says that it is a plain battle from there, and a click back brings the fight itself back (the Admiral, 27 December, 13:12).</summary>
    IEnumerable<bool> PlainSide()
    {
        foreach (bool b in On("fight the-convoy")) yield return b; int side = Page.Now.Side; Check("the fight itself says nothing about a plain battle", !Page.Plain && Page.Now.Fight == "the-convoy"); foreach (bool b in All(On($"lead {1 - side}"), Shot("the other side of a fight with a task"))) yield return b; Check("from the other side it is a plain battle, and the page says so", Page.Plain && Page.Now.Side == 1 - side); foreach (bool b in On("enemy 2")) yield return b; Check("also when he changes who is how hard", Page.Plain);
        foreach (bool b in On($"lead {side}")) yield return b; Check("a click back brings the fight back, with its task", !Page.Plain && Page.Now.Fight == "the-convoy" && Page.Now.Side == side && (int)Page.Now.Grade == 2); 
        // the same after the page was closed and opened again, as after every battle
        foreach (bool b in All(On($"lead {1 - side}"), On("back"), Click("Battle test mode"), Drawn())) yield return b; Check("opened again, the page still knows that this is the other side of a fight", Page.Plain && Page.Now.Side == 1 - side);
        foreach (bool b in On($"lead {side}")) yield return b; Check("and a click back brings the fight back with its task", !Page.Plain && Page.Now.Fight == "the-convoy" && Page.Now.Side == side);
        foreach (bool b in On("fight black-morning")) yield return b; foreach (bool b in On($"lead {1 - Page.Now.Side}")) yield return b; Check("an enemy with his lamps on is the first side's too: from the other side of The Black Morning it is a plain battle", Page.Plain);
        // the same on the page that stays open and on one opened anew: a look at another fight in between, another Admiral; and a row he has set himself makes it his own battle (its critic, 29 December)
        foreach (bool anew in new[] { false, true })
        {
            string how = anew ? "opened again" : "on the same page"; IEnumerable<bool> Other(params string[] then) => All([On("fight the-convoy"), On($"lead {1 - side}"), .. then.Select(On), .. anew ? new[] { On("back"), Click("Battle test mode"), Drawn() } : []]);
            foreach (bool b in All(Other(), On("fight five-wasps"), On("own"), On($"lead {side}"))) yield return b; Check($"{how}: a look at another fight, his own battle, and back: The Convoy", Page.Now.Fight == "the-convoy" && Page.Now.Side == side);
            foreach (bool b in All(Other("fight five-wasps"), On("own"), On($"lead {side}"))) yield return b; Check($"{how}, while another fight was shown: the same", Page.Now.Fight == "the-convoy" && Page.Now.Side == side);
            foreach (bool b in All(On("fight the-convoy"), On($"lead {1 - side}"), On("admiral 1"))) yield return b; string one = Page.Names.First(n => n.StartsWith("admiral 1 ") && !n.EndsWith("No Admiral") && n[10..] != Page.Admirals.Collective); foreach (bool b in On("admiral 1")) yield return b;
            foreach (bool b in All(Other("admiral 1", one), On($"lead {side}"))) yield return b; Check($"{how}, with another Admiral: The Convoy, and {one[10..]} leads them", Page.Now.Fight == "the-convoy" && Page.Admirals.Collective == one[10..]);
            foreach (bool b in All(Other("comes 2"), On($"lead {side}"))) yield return b; Check($"{how}, \"Both arrive\" set by him: his own battle, and both arrive", Page.Now.Fight == SpaceChoice.Own && Page.Now.Comes == SpaceChoice.Role.Both);
        }
        foreach (bool b in All(On("enemy 1"), On("fight five-wasps"))) yield return b; foreach (bool b in On($"lead {1 - Page.Now.Side}")) yield return b; Check("and nothing is said where there was no task", !Page.Plain); foreach (bool b in All(On("fight what-the-hand-left"), Shot("the list of fights"))) yield return b;
        // whoever takes the other side of a fight attacks where the first one defends; what he has set himself stays (the Specials lead, 27 December, 19:55)
        var other = new List<string>(); int turned = 0; var moved = new List<string>();
        foreach (var f in Praedra.Core.SpaceBattle.SpaceFight.All(SpaceRecords.Design))
        {
            foreach (bool b in On("fight " + f.Id)) yield return b; int comes = Page.Now.Attacker; foreach (bool b in On($"lead {1 - f.Side}")) yield return b; if (Page.Now.Side != 1 - f.Side || Page.Now.Attacker != comes) other.Add(f.Id); turned++;
            if (!f.Fleets.IsEmpty) { var was = f.Scene(SpaceRecords.Design, Page.Data, 0); var now = Page.Now.Scene(SpaceRecords.Design, Page.Data, 0); if (now.Ground.Turn != 180 || Enumerable.Range(0, 2).Any(s => Middle(was, s, 1) is var a && Middle(now, s, -1) is var c && (Math.Abs(a.X - c.X) > 1000 || Math.Abs(a.Y - c.Y) > 1000))) moved.Add(f.Id); }
        }
        Check($"in {turned} fights the same side attacks, whichever he leads{(other.Count > 0 ? ", but not in " + string.Join(", ", other) : "")}", turned > 10 && other.Count == 0); Check($"and both fleets stand where they stand in the fight{(moved.Count > 0 ? ", but not in " + string.Join(", ", moved) : "")}", moved.Count == 0);
        (long X, long Y) Middle(Praedra.Core.SpaceBattle.SpaceScene s, int side, int way) { var all = s.Ships.Where(q => !q.Waits && Page.Data[q.Class].Side == side).ToArray(); return (way * all.Sum(q => q.X) / all.Length, way * all.Sum(q => q.Y) / all.Length); }
        foreach (bool b in All(On("fight burn-the-books"), Rest(1), Shot("Burn the Books"), On("lead 1"), Rest(1), Shot("Burn the Books from the other side"), On("comes 0"), On("comes 1"))) yield return b; Check("the place does not turn when he presses that row", Page.Lies == 180);
        foreach (bool b in On("fight the-convoy")) yield return b; var views = Praedra.Core.SpaceBattle.SystemPlaces.Load(SpaceRecords.Design); for (int i = 0; i <= Page.Homes.Length && (Page.Now.Over == "" || views[Page.Now.Over].Turned != 180); i++) foreach (bool b in On("over next")) yield return b; string over = Page.Now.Over;
        foreach (bool b in On($"lead {1 - side}")) yield return b; Check($"nor for the system he has chosen: {over}", over != "" && Page.Now.Over == over && Page.Lies == 180); foreach (bool b in On($"lead {side}")) yield return b; Check("and back", Page.Lies == 0 && Page.Now.Fight == "the-convoy");
        const string Floes = "fight between-the-floes"; foreach (bool b in On(Floes)) yield return b; int first = Page.Now.Side, other1 = 1 - first; string more = $"add {first} {(first == 0 ? "Writ" : "Wasp")}"; bool Stands(int side, SpaceChoice.Role role) => Page.Now.Side == side && Page.Now.Comes == role;
        foreach (bool b in All(On($"lead {other1}"), Shot("the other side of Between the Floes"), On(more), On($"lead {first}"))) yield return b; Check("a ship more on the other side and back: he defends as before", Page.Now.Fight == SpaceChoice.Own && Stands(first, SpaceChoice.Role.Defend));
        foreach (bool b in All(On(Floes), On(more), On($"lead {other1}"))) yield return b; Check("a ship more first and then the other side: that one attacks", Stands(other1, SpaceChoice.Role.Attack));
        var (shown, _, _) = SpaceChoice.Read(Page.Data, SpaceMap.All.Select(m => m.Id).ToHashSet(), new HashSet<string>()); Check("the game closed and opened again knows it", shown.Side == other1 && shown.Theirs.Line == Page.Now.Theirs.Line && shown.From(first).Comes == SpaceChoice.Role.Defend);
        var leaders = Praedra.Core.SpaceBattle.SpaceLeaders.Load(System.IO.Path.GetDirectoryName(SpaceRecords.Design)); var kept = new SpaceKept { Id = 1, Name = "", Says = SpaceKept.Words(Page.Now, 1, leaders) }.Open(Page.Data, SpaceMap.All.Select(m => m.Id).ToHashSet(), leaders).Battle; Check("a battle that was kept knows it too", kept.Side == other1 && kept.Comes == SpaceChoice.Role.Attack && kept.From(first).Comes == SpaceChoice.Role.Defend);
        foreach (bool b in All(On(Floes), On($"lead {other1}"), On("comes 0"), On($"lead {first}"))) yield return b; Check("a row he has set himself stays as he has set it", Stands(first, SpaceChoice.Role.Defend)); foreach (bool b in On($"lead {other1}")) yield return b; Check("also when he goes back once more", Stands(other1, SpaceChoice.Role.Defend));
        foreach (bool b in On("fight what-the-hand-left")) yield return b; // where the next check begins
    }

    IEnumerable<bool> Steps()
    {
        _until = 1; yield return true; foreach (bool b in Names()) yield return b; foreach (bool b in Lists()) yield return b; foreach (bool b in Whole()) yield return b; if (OS.GetCmdlineUserArgs().Contains("only=lists")) yield break;
        foreach (bool b in All(Click("Battle test mode"), On("old"), Shot("the old battle"), Click("The new battle"), Drawn(), Shot("the page"), Hover("add 0 Mandate"), Shot("a ship under the pointer"), Hover("start"), Hover("fight black-morning"), Shot("a fight under the pointer"))) yield return b; Check("the page lists the fights", Page != null && Page.Names.Any(n => n.StartsWith("fight "))); if (Page == null) yield break; string only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("only=")); if (only == "only=kept") { foreach (bool b in All(Keeping(), OldList())) yield return b; yield break; } if (only == "only=kept-five") { foreach (bool b in Five()) yield return b; yield break; } if (only == "only=tour") { foreach (bool b in Tour()) yield return b; yield break; } if (only == "only=often") { foreach (bool b in Often()) yield return b; yield break; } if (only is "only=again" or "only=sweep") { foreach (bool b in Again(only == "only=sweep")) yield return b; yield break; } if (only == "only=watch") { foreach (bool b in Watches()) yield return b; yield break; } if (only?.StartsWith("only=tasks") == true) { foreach (bool b in Tasks(only.Split(':').ElementAtOrDefault(1) ?? "")) yield return b; yield break; } if (only == "only=task") { foreach (bool b in Convoy()) yield return b; yield break; } if (only?.StartsWith("only=fights") == true) { foreach (bool b in Fights(int.TryParse(only["only=fights".Length..].TrimStart(':'), out int from) ? from : 0)) yield return b; yield break; } if (only?.StartsWith("only=film") == true) { foreach (bool b in Films(only["only=film".Length..].TrimStart(':'))) yield return b; yield break; } if (only == "only=wings") { foreach (bool b in Wings()) yield return b; yield break; }
        if (only is null or "" or "only=plain") foreach (bool b in PlainSide()) yield return b; if (only == "only=plain") yield break; if (only is null or "" or "only=hard") foreach (bool b in HowHard().Concat(OnHardAlso())) yield return b; if (only == "only=hard") yield break; if (only != "only=waits") foreach (bool b in Leaders()) yield return b; if (only == "only=admirals") yield break; foreach (bool b in Waits(only == "only=waits")) yield return b; if (only == "only=waits") yield break; foreach (bool b in ThePage()) yield return b; if (only == "only=page") yield break; foreach (bool b in Wings()) yield return b;
        foreach (bool b in All(On("help"), Shot("its controls"), Click("Close"), On("help"))) yield return b; Key(Godot.Key.Escape); _until = 0.5; yield return true; Check("Escape closes the controls", Find<Button>(b => b.Text == "Close") == null && Page != null); foreach (bool b in All(On("back"))) yield return b; Check("Back leads to the main menu", Page == null); foreach (bool b in Click("Battle test mode")) yield return b;
        foreach (bool b in First()) yield return b; _until = 2; yield return true; foreach (bool b in Shot("the loading picture")) yield return b;
        var drawn = new List<(ulong Start, ulong Dice)>(); void Draws() { if (Battle != null) drawn.Add((Battle.Start, Battle.Seed)); } foreach (bool b in There()) yield return b; Draws(); foreach (bool b in All(Ask(), Shot("the question mark in the battle"), Click("Back to the battle"), Ask(), Click("Leave the battle"))) yield return b; Check("Leave the battle leads to the page", Battle == null && Page != null);
        foreach (bool b in First()) yield return b; _until = 0.5; yield return true; foreach (bool b in Hears()) yield return b; Draws(); foreach (bool b in Shot("the end")) yield return b; ulong seed = Battle?.Seed ?? 0, start = Battle?.Start ?? 0; string setup = Battle?.Setup;
        foreach (bool b in Card("again")) yield return b; Check("Again starts the same fight with other dice", Battle is { } again && again.Setup == setup && again.Seed == seed + 1 && again.Start == start); foreach (bool b in ToTheEnd()) yield return b;
        foreach (bool b in Card("another")) yield return b; Check("Another start puts the ships elsewhere", Battle is { } other && other.Setup == setup && other.Start == start + 1); foreach (bool b in ToTheEnd()) yield return b; foreach (bool b in Card("new")) yield return b; Check("New battle leads to the page", Battle == null && Page != null);
        foreach (bool b in First()) yield return b; _until = 0.5; yield return true; foreach (bool b in There()) yield return b; Draws(); Check($"three fights from the door have three starts and three dice: {string.Join(", ", drawn)}", drawn.Count == 3 && drawn.Select(d => d.Start).Distinct().Count() == 3 && drawn.Select(d => d.Dice).Distinct().Count() == 3 && drawn.All(d => d.Start > 0)); foreach (bool b in All(Ask(), Click("Leave the battle"))) yield return b;
        var files = System.IO.Directory.Exists(SpaceRecords.Folder) ? System.IO.Directory.GetFiles(SpaceRecords.Folder).OrderDescending(StringComparer.Ordinal).ToArray() : []; Check($"three battles are written down, {files.Length} files", files.Length is >= 3 and <= 20); foreach (string file in files.Take(3)) { var (same, what) = SpaceFilm.Again(file); Check($"fought again: {what}", same); yield return true; }
    }
}
