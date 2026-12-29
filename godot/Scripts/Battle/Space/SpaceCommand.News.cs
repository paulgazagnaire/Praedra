using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// What the battle says by itself (order 38, part 3): at most three lines in the upper left corner, where no ship lies under them for long, each gone after six seconds, and one card when it is over. No numbers fly over the field.
public partial class SpaceCommand
{
    const float SightStays = 8; /* seconds: an enemy in sight, for the battle does not always stop for it (the Admiral, 27 December) */ const float NewsStays = 6, LostStays = 12, NewsAgain = 20, EndWaits = 4; const int NewsMost = 3; // seconds, seconds for a ship that is gone, seconds until the same line about the same ship may come again, seconds, lines
    readonly List<(int Ship, string Text, float At, bool Lost)> _news = new(); readonly Dictionary<(int, string), float> _said = new(); Rect2 _newsBox; readonly List<(int Ship, Rect2 Box)> _newsRows = new(); bool _told, _aim;
    /// <summary>One side has nothing left (or the rules engine has ended the battle otherwise): the picture goes on, orders are over.</summary>
    bool Over => _view.Result != null;
    /// <summary>For the checks: the lines that stand at the top now, and whether the card is there.</summary>
    public string[] News => _news.Select(n => n.Text).ToArray(); public string NewsOf(int ship) => _news.LastOrDefault(n => n.Ship == ship && n.Lost).Text; public bool Ended => _card is { Visible: true };

    /// <summary>Called for every event of a tick: which of them is news.</summary>
    void Tell(Rules.SpaceEvent e)
    {
        if (Watching && OneSided(e)) return;
        switch (e)
        {
            case Rules.ShieldChanged { Up: false } s when _view.Ship(s.Ship) is { } hurt && hurt.Systems[(int)Rules.SpaceSystem.ShieldGen] >= Rules.SpaceDamage.Broken: Say(s.Ship, "shield gone for good"); break;
            case Rules.ShieldChanged { Up: false } s when !_told: _told = true; Put(s.Ship, $"The {_log.Ships[s.Ship].Class}'s shield is down. {(Pause == 50 ? "Five" : Pause / 10)} seconds without a hit bring it back.{(AndBombers(s.Ship) is { Length: > 0 } near ? $" {near[2..]}." : "")}", false); _said[(s.Ship, "shield down")] = _clock; break; // the first one of a battle says in full what it means (review 56)
            case Rules.ShieldChanged { Up: false } s: Say(s.Ship, "shield down", also: AndBombers(s.Ship)); break;
            case Rules.TurnFired { Gun: Rules.GunKind.Torpedo } t when !Watching && t.Target >= 0 && !_log.IsCraft(t.Target) && Yours(t.Target): if (!BombsTold(t.Target)) Say(t.Target, OnIt); break; // the first torpedoes are on their way
            case Rules.SystemHit { What: Rules.SpaceSystem.Engines } s: Lame(s.Ship, s.Hits); break;
            case Rules.SystemHit { What: Rules.SpaceSystem.Jump } s when Duty != null && DutyIs == Rules.SpaceTaskKind.Escort && Duty.Ships.Contains(s.Ship) && s.Hits >= Rules.SpaceDamage.Broken - 1: Drive(s.Ship, s.Hits); break; // broken, it ends the fight, and nothing had said a word of it (order 224's critic, start 327); hit once or twice it is in two of three battles, and nothing comes of it
            case Rules.SystemHit { What: Rules.SpaceSystem.Weapons } s when _view.Data[_log.Ships[s.Ship].Class].Batteries.IsDefaultOrEmpty: break; // "Your Bond: guns hit": it has none (the critic of build 33)
            case Rules.SystemHit { What: Rules.SpaceSystem.Weapons } s: Say(s.Ship, _view.Ship(s.Ship) is { Guns.IsDefaultOrEmpty: false } g && g.Guns.All(q => q.ShellsLeft == 0) ? "all guns out" : "guns hit"); break;
            case Rules.SightChanged s when s.Side == Side && !Yours(s.Ship): Sighted(s.Ship, s.Seen); break;
            case Rules.ShipDestroyed d: if (_ready && !InPicture(d.Ship)) _fell[d.Ship] = _clock; Say(d.Ship, Yours(d.Ship) ? "lost" : "destroyed", true, Yours(d.Ship) && LostTo(d.Ship) is { Length: > 0 } who ? $" to {who}" + FlyOn(d.Ship) : Yours(d.Ship) ? FlyOn(d.Ship) : ""); if (Own().Count == 0) _news.RemoveAll(n => n.Text == _helpless); NoMore(g => g.Target == d.Ship || g.Ship == d.Ship); break;
            case Rules.OrderTaken { OwnWill: true, Leaves: >= 0, Order: var o } turn when Mine(o.Ship): TurnsTo(o.Ship, turn.Leaves, o.Target, turn.OutOfReach); break;
            case Rules.OrderTaken { OwnWill: true, Order: { Kind: Rules.SpaceOrderKind.Attack } o } go when Mine(o.Ship): GoesOn(o.Ship, o.Target, go.Cause ? _cause : go.HurtsMost ? _worst : ""); break;
            case Rules.OrderTaken { OwnWill: true, Order: { Kind: Rules.SpaceOrderKind.Behaviour } o } when Mine(o.Ship): Put(o.Ship, $"Your {Which(o.Ship)} is found. It fires back.", false); TellStill(o.Ship); break; // rule: m7-space-battle §24.7
            case Rules.DockGivesUp { Done: true } alone: _gaveUp = alone.Ship; if (Reads < 0) _news.RemoveAll(n => n.Ship == alone.Ship); Put(alone.Ship, $"{(Yours(alone.Ship) ? "Your" : "The")} {_log.Ships[alone.Ship].Class}'s crew gives up and blows it up", true); break; // rule: m7-space-battle §31.8
            case Rules.SideHelpless h: // rule: m7-space-battle §15.3
                _news.RemoveAll(n => n.Text == _helpless); if (h.Side != Side) { _harmless = h.On; if (h.On) Decided(); else { _decides = (-1, 0); Restores(true); } } if (h.On && Own().Count > 0) Put(-1, _helpless = HelplessWords(h.Side == Side), false); break;
            case Rules.ShipArrived a: Arrived(a); break;
            case Rules.ShipGotAway gone: _away.Add(gone.Ship); JumpsNow(gone); break;
            case Rules.ShipLeft l: HasLeft(l.Ship); NoMore(g => g.Target == l.Ship || g.Ship == l.Ship); break;
            case Rules.SideTrapped q when q.Side == Side: Trapped(q); break; case Rules.SideTrapped { Outrun: true }: Put(-1, $"Your field lets them go: nobody has hit them for {_view.Data.Params.FieldOutrunTicks / 10} seconds.", false); break;
            case Rules.ContactChanged q when q.Side == Side: TellUnknown(q); break;
            case Rules.BeamChanged q: Beamed(q); break;
            case Rules.FrontMoves or Rules.HidingEnded or Rules.FrontGone: TellFront(e); break;
        }
        void Say(int ship, string what, bool lost = false, string also = "")
        {
            if (_said.TryGetValue((ship, what), out float before) && _clock - before < NewsAgain) return; _said[(ship, what)] = _clock; if (lost && Reads < 0) _news.RemoveAll(n => n.Ship == ship);
            Put(ship, $"{(Yours(ship) ? "Your" : "Enemy")} {Which(ship)}: {what}{also}", lost);
        }
    }
    // ---- the ones that still hold their fire while another one is shot at (order 102)

    string _still; int _fireRows; /* of words above the button, from the moment the line came: it never gets more of them and leaves the place of those it lost free, or the button would slide from under the hand. So too when it went and comes again soon: a hand may be on its way there */ float _stoodAt = -99; const float RowsKept = 10; Rect2 _fireBox; const float FireWide = 56, FireHigh = 24;
    /// <summary>The player's ships that hold their fire and have guns to end that with.</summary>
    int[] Still1() => Own().Where(s => BehaviourOf(s) == Rules.SpaceBehaviour.Passive && s.Class.LongReachMm > 0).Select(s => s.Id).ToArray();
    /// <summary>One of them was hit. Whoever stays quiet does so by himself, that may be a trap: but nobody forgets him. rule: m7-space-battle §24.7</summary>
    void TellStill(int hit) { if (_still != null) _news.RemoveAll(n => n.Text == _still); else if (_real - _stoodAt > RowsKept) _fireRows = 0; _still = null; if (Still1().Where(i => i != hit).ToArray() is { Length: > 0 } those) Put(-1, SayStill(those), false); }
    /// <summary>What the line says now. Three of seven are lost and their names would fit: but on two rows instead of one, so they stay "4 of your ships".</summary>
    string SayStill(int[] those) { _still = StillWords(those, false); int rows = LinesOf(_still).Count(); if (_fireRows == 0) _fireRows = rows; else if (rows > _fireRows) _still = StillWords(those, true); return _still; }
    /// <summary>"Your Statute and your Warrant still hold their fire."</summary>
    string StillWords(int[] those, bool counted) { var all = those.Select(i => _log.Ships[i]).OrderByDescending(s => s.Length).GroupBy(s => s.Class).Select(g => g.Count() == 1 ? $"your {g.Key}" : $"your {g.Count()} {g.Key}s").ToArray(); return $"{Capital(all.Length > 3 || counted ? $"{those.Length} of your ships" : all.Length == 1 ? all[0] : string.Join(", ", all[..^1]) + " and " + all[^1])} still {(those.Length == 1 ? "holds its" : "hold their")} fire."; }
    /// <summary>In every picture: the line names those who are quiet now, and goes with the last of them. It stands above the others: a button must not move away from the hand when an older line goes.</summary>
    void LayStill() { int at = _still == null ? -1 : _news.FindIndex(n => n.Text == _still); if (at < 0) { _still = null; return; } var those = Still1(); if (those.Length == 0) { _news.RemoveAt(at); _still = null; } else { var line = _news[at] with { Text = SayStill(those) }; _news.RemoveAt(at); _news.Insert(0, line); _stoodAt = _real; } }
    /// <summary>The button on that line: exactly those fire again.</summary>
    void Wake() { var those = Still1(); _news.RemoveAll(n => n.Text == _still); _still = null; if (those.Length > 0) Give(those.Select(i => Rules.SpaceOrder.Behave(i, Rules.SpaceBehaviour.Defensive)).ToArray()); }

    /// <summary>The enemies that are neither destroyed nor away as far as he knows, and do not wait any more, the longest first.</summary>
    SpaceLog.Ship[] StillHere() => _log.Ships.Where(s => !s.Hand && !StillWaits(s.Id) && !_away.Contains(s.Id) && !_log.Deaths.Any(d => d.Ship == s.Id)).OrderByDescending(s => s.Length).ToArray();
    /// <summary>Those of them who could fly away: "The Tender runs", "your Snare's field does not let it go" were said of a ship that lies in its dock. rule: m7-space-battle §31.8</summary>
    SpaceLog.Ship[] Free1() => StillHere().Where(s => Duty?.Docks(s.Id) != true).ToArray();
    /// <summary>It stands until it is over and counts the seconds: the line was gone after six, the list went on with "Attacking the Rake", and out of nothing came "You lost" (the critic of build 29).</summary>
    void TellHelpless() { if (_view.Helpless is not int side || _news.FindIndex(n => n.Text == _helpless) is not (>= 0 and var k)) return; _helpless = HelplessWords(side == Side); _news[k] = _news[k] with { Text = _helpless, At = _clock }; }
    /// <summary>Who can hurt nobody any more, and when it is over, for both of them: only the loser was told (the critic of build 31; the Admiral, 27 December, 09:14). rule: m7-space-battle §15.3</summary>
    string HelplessWords(bool ours)
    {
        string end = ours ? "You lose" : "You win", when = _view.HelplessIn > 0 ? $" {end} in {(_view.HelplessIn + 9) / 10} s." : _view.HelplessShot ? $" {end} {_view.Data.Params.ShotToEndTicks / 10} s after {(ours ? "their" : "your")} last hit." : ""; if (ours) return "You have nothing left that can hurt them." + when;
        string runs = Runs(); return "Nothing they have left can hurt you." + when + (runs == "" ? "" : " " + runs) + (KeptBy is { } by ? $" Your {by.Class.Name}'s field does not let {(Free1().Length == 1 ? "it" : "them")} go." : "");
    }
    string _helpless; string Runs() { var left = Free1(); return left.Length == 0 ? "" : $"The {string.Join(" and the ", left.GroupBy(s => s.Class).Select(g => g.Key + (g.Count() > 1 ? "s" : "")))} {(left.Length == 1 ? "runs" : "run")}."; }
    readonly HashSet<int> _away = new();
    /// <summary>A line about a kill, and which of the player's ships go on to whom after it. Line: the way it stands there now; Old: some of it is not true any more.</summary>
    sealed class Kill { public int Ship; public string Text, Line; public float At; public bool Old; public readonly List<(int Ship, int Target, string Why)> On = new(); }
    readonly List<Kill> _kills = new();
    /// <summary>A ship of the player's whose enemy is gone takes the next one by itself: the line about the kill says so (64-played-a-third-time, point 9). rule: m7-space-battle §9</summary>
    const int GoOnMost = 90; /* letters, about three lines of the corner: more than that is counted instead of named */ const string _worst = ": it hurts the most", _cause = ": that is what you came for";
    void GoesOn(int ship, int target, string why) // _worst: it goes past a nearer one, _cause: the battle is about that one. rule: m7-space-battle §9 (orders 121 and 158)
    {
        int at = _news.FindLastIndex(n => n.Lost && n.Ship >= 0 && !Yours(n.Ship) && Lost(n.Ship) && _clock - n.At < 3); if (at < 0) return; // the ship of that line is gone: the word that a place is nearly lost names one that lives
        var line = _news[at]; var kill = _kills.Find(k => k.Ship == line.Ship && k.Line == line.Text); if (kill == null) _kills.Add(kill = new Kill { Ship = line.Ship, Text = line.Text, Line = line.Text, At = line.At });
        NoMore(g => g.Ship == ship); kill.On.Add((ship, target, why)); Write(kill);
    }
    /// <summary>
    /// "They go on to the Rake" is true until the Rake is gone or they go somewhere else; then only the kill itself is left of that line. Three enemies died in 15 seconds, and three such sentences stood below one another,
    /// of which only the last one was true (five battles as a stranger, 29 December).
    /// </summary>
    void NoMore(Predicate<(int Ship, int Target, string Why)> which) { _kills.RemoveAll(k => !_news.Exists(n => n.Ship == k.Ship && n.Text == k.Line)); foreach (var k in _kills) k.Old |= k.On.RemoveAll(which) > 0; } // written anew in the next picture, unless the pointer lies on a line: then they stand still
    void Write(Kill kill)
    {
        kill.Old = false; int at = _news.FindIndex(n => n.Ship == kill.Ship && n.Text == kill.Line); if (at < 0) return;
        var to = kill.On.GroupBy(g => _log.Ships[g.Target].Class).Select(g => (Name: g.Key, All: g.ToArray(), One: g.All(q => q.Target == g.First().Target))).ToArray(); string Why(IEnumerable<string> all) => all.FirstOrDefault(w => w != "" && (w != _worst || to.Length == 1)); // two enemies cannot both hurt the most
        string words = string.Join(" ", to.Select(g => $"{Listed(g.All.Select(q => q.Ship))} {(g.All.Length == 1 ? "goes" : "go")} on to the {(g.One && g.Name == _log.Ships[kill.Ship].Class ? "next " : "")}{g.Name}{(g.One ? Why(g.All.Select(q => q.Why)) : "s")}.")); // two of a class are "the Wasps": the same sentence twice read like a mistake; and "Decree II: destroyed. They go on to the Decree II" too
        if (to.Length > 1 && words.Length > GoOnMost) words = $"{kill.On.Count} ships go on: {string.Join(", ", to.OrderByDescending(g => g.All.Length).Select(g => $"{g.All.Length} to the {g.Name}{(g.One ? "" : "s")}"))}."; // the list says who; eight ships at four enemies were eight lines
        kill.Line = to.Length == 0 ? kill.Text : $"{kill.Text}. {words}"; _news[at] = _news[at] with { Text = kill.Line };
    }
    readonly List<(int Ship, int From, int To, float At)> _turned = new();
    /// <summary>
    /// A ship leaves the enemy it took by itself for another one: it does not see it any more, or it is small and a big one has come. Said once for all that do it within three seconds; right after a kill
    /// the line that says who goes on where is put right instead. rule: m7-space-battle §9 (order 147)
    /// </summary>
    void TurnsTo(int ship, int from, int to, bool runs = false)
    {
        if (_kills.LastOrDefault() is { } last && _clock - last.At < 3 && last.On.Exists(g => g.Ship == ship)) { GoesOn(ship, to, ""); return; } NoMore(g => g.Ship == ship);
        string Line() => $"{Listed(_turned.Select(t => t.Ship))} {(runs ? $"cannot reach the {_log.Ships[from].Class}: on to" : (_turned.Count == 1 ? "has " : "have ") + (_view.Ship(from) == null ? $"lost sight of the {_log.Ships[from].Class}: on to" : $"left the {_log.Ships[from].Class} for"))} the {(_log.Ships[to].Class == _log.Ships[from].Class ? "next " : "")}{_log.Ships[to].Class}.";
        _turned.RemoveAll(t => _clock - t.At >= 3 || t.From != from || t.To != to); int at = _turned.Count == 0 ? -1 : _news.FindIndex(n => n.Text == Line());
        _turned.Add((ship, from, to, _clock)); if (at >= 0) _news[at] = _news[at] with { Text = Line() }; else Put(ship, Line(), false);
    }
    /// <summary>"Mandate", and one of two that the player has "Mandate (2)": the number before it in the list, and its key. "Your Mandate has half of its hull left" came twice in one battle, for two Mandates (the Admiral, 27 December, 08:37).</summary>
    public string Which(int ship) => _log.Ships[ship].Class + (Yours(ship) && Array.IndexOf(_numbered, ship) is >= 0 and < 9 and var n && _log.Ships.Count(s => s.Hand && s.Class == _log.Ships[ship].Class) > 1 ? $" ({n + 1})" : "");
    /// <summary>"The Mandate and the Writ", "The Rake and 2 Wasps", and one of several: "A Wasp", "An Ark".</summary>
    string Listed(IEnumerable<int> ships)
    {
        var all = ships.Select(s => _log.Ships[s]).OrderByDescending(s => s.Length).GroupBy(s => s.Class).Select((g, i) => { string word = _log.Ships.Count(s => s.Class == g.Key && s.Hand == g.First().Hand) > 1 ? ("AEIOU".Contains(g.Key[0]) ? "an" : "a") : "the"; return g.Count() > 1 ? $"{g.Count()} {g.Key}s" : $"{(i == 0 ? Capital(word) : word)} {g.Key}"; }).ToArray(); return all.Length < 2 ? string.Concat(all) : string.Join(", ", all[..^1]) + " and " + all[^1];
    }
    /// <summary>What the card says of a side that had nothing left to fight with: what it lost, then who got away (65-first-fight-without-fighters, C9). rule: m7-space-battle §15.3</summary>
    string GotAway(bool hand)
    {
        var dead = _log.Deaths.Where(d => Yours(d.Ship) == hand).Select(d => d.Ship).ToArray(); var away = _away.Where(s => Yours(s) == hand).Order().ToArray(); return (dead.Length == 0 ? "" : $"{Listed(dead)} {(dead.Length == 1 ? "is" : "are")} {(hand ? "lost" : "destroyed")}. ") + $"{Listed(away)} got away.";
    }
    /// <summary>A line that stays as long as it is true.</summary>
    bool Pinned(string text) => text == _helpless || text == _still || text == _lastCall || text == _bombSays;
    void Put(int ship, string text, bool lost)
    {
        _news.Add((ship, text, _clock, lost)); if (_news.Count <= NewsMost) return; int from = Reads + 1, last = _news.Count - 1; if (!lost && ship >= 0 && Yours(ship) && _view.Ship(ship) is { Class.Small: false }) { int old = _news.FindIndex(from, n => !Pinned(n.Text) && _clock - n.At >= NewsStays); if (old < 0) old = _news.FindIndex(from, n => !Pinned(n.Text)); if (old >= 0 && old < last && _news.FindIndex(from, n => !n.Lost && !Pinned(n.Text) && !_sighted.Contains(n.Text)) == last) { _news.RemoveAt(old); return; } } /* three lines that are kept longer stood there, and "Your Edict: shield down" was gone before anybody could read it */ int k = _news.FindIndex(from, n => !n.Lost && !Pinned(n.Text) && !_sighted.Contains(n.Text)); if (k < 0) k = _news.FindIndex(from, n => !Pinned(n.Text)); /* a second ship lost took the line of the bombers away, and it was not written again */ if (k < 0) k = from; if (from == 0 || k < _news.Count - 1) _news.RemoveAt(k); // the oldest goes; a lost ship last, and the word that one side can hurt nobody any more; but none from there up to where the pointer is
    }
    /// <summary>For the checks: how the news calls these ships.</summary>
    public string Called(params int[] ships) => Listed(ships);
    /// <summary>For the checks: which of his ships goes on to whom, as the lines of news that stand there say it.</summary>
    public IEnumerable<(int Ship, int Target, string Line)> GoOnNow => _kills.Where(k => _news.Exists(n => n.Ship == k.Ship && n.Text == k.Line)).SelectMany(k => k.On.Select(g => (g.Ship, g.Target, k.Line)));
    /// <summary>For the checks: what stands in the corner now.</summary>
    public IEnumerable<string> Corner => _news.Select(n => n.Text);
    /// <summary>The line of news under the pointer, or -1. While there is one the lines stand still: none goes, none moves up (64-played-a-third-time, point 3).</summary>
    int Reads => _overPanel ? -1 : _newsRows.FindIndex(r => r.Box.HasPoint(_mouse)); readonly List<(Rect2 Box, float At)> _wentAway = new();
    /// <summary>A line that stood here has gone within the last second, or another one took its place a moment ago: a click was meant for that one.</summary>
    bool JustGone(Vector2 p) { float ago = _wentAway.Where(g => g.Box.HasPoint(p)).Select(g => _real - g.At).DefaultIfEmpty(9).Min(); return ago < (_newsRows.Any(r => r.Box.HasPoint(p)) || EdgeAt(p) >= 0 ? 0.35f : 1); /* the mark of a ship can take its place: then that is meant, and soon */ }

    /// <summary>For the checks: a click here would be dropped, it could still be meant for the line of news that has just gone.</summary>
    internal bool TooSoon(Vector2 p) => JustGone(p);

    /// <summary>In every picture, before anything is put beside the lines: which of them stand, and where.</summary>
    void LayNews()
    {
        if (Reads < 0) foreach (var k in _kills) if (k.Old) Write(k); TellDoor(); TellRuns(); MindRunners(); TellPlace(); StopForPlace(); StopForWard(); TellHelpless(); TellBombs(); LayLastCall(); TellSaved(); if (!_aim && !Opening) { _aim = true; if (_view.Tick == 0) _news.Add((-1, Duty != null ? TaskAim() : Chased ? ChaseAim() : Watching ? "Two Admirals fight. You watch." : _view.Scene.Attacker == Side ? $"You attack. {(_view.Scene.LampsOn ? "You have seen their lamps: the marks show where." : "Find them.")}{MoreOfYours()}" : _view.Scene.Attacker == 1 - Side ? $"They attack. Stop them.{MoreOfThem()}{MoreOfYours()}" : _comes.Length > 0 ? "Find them and destroy them." : "Find the enemy ships and destroy them.", _clock, false)); if (_view.Tick == 0 && Watching) _news.Add((-1, "Move the mouse to look where you like.", _clock, false)); } if (Reads >= 0) for (int i = 0; i < _news.Count; i++) _news[i] = _news[i] with { At = Math.Max(_news[i].At, _clock - Stays(_news[i]) + 1) }; _news.RemoveAll(n => _clock - n.At > Stays(n)); var before = _newsRows.ToArray(); _newsRows.Clear(); float y = 12, most = 0;
        LayStill(); LayGuards(); _fireBox = _guardBox = default; foreach (var n in _news) { var lines = LinesOf(n.Text).ToArray(); bool sends = n.Text == _bombSays && _guards.Length > 0; float wide = lines.Max(l => SpacePane.Wide(l)) + 48, high = 4 + (n.Text == _still ? _fireRows : sends ? _guardRows + 1 : lines.Length) * 20; if (n.Text == _still) { _fireBox = new Rect2(16, y + high + 2, FireWide, FireHigh); high += FireHigh + 8; } if (sends) { _guardBox = new Rect2(16, y + high + 2, SpacePane.Wide(GuardWords()) + 24, FireHigh); high += FireHigh + 8; wide = Math.Max(wide, Math.Max(_guardBox.End.X - 12, SpacePane.Wide(GuardWhy()) + 48)); } _newsRows.Add((n.Ship, new Rect2(12, y, wide, high))); y += high; most = Math.Max(most, wide); }
        NoteButton("fire", _fireBox, 0); NoteButton("guards", _guardBox, _guardsFor);
        _wentAway.RemoveAll(g => _real - g.At > 1); _wentAway.AddRange(before.Where(r => !_newsRows.Any(n => n.Ship == r.Ship && n.Box.Position == r.Box.Position)).Select(r => (r.Box, _real))); _newsBox = _news.Count == 0 ? default : new Rect2(12, 12, most, y - 12);
    }
    float Stays((int, string Text, float At, bool Lost) n) => n.Text == _lastCall ? _clock - n.At + LostStays : n.Lost || n.Text == _still ? LostStays : _sighted.Contains(n.Text) ? SightStays : NewsStays;

    /// <summary>The names on one line and what they do on the next, when it is too long for one.</summary>
    IEnumerable<string> LinesOf(string text) => text == _still && SpacePane.Wide(text) > NewsWide && text.LastIndexOf(" still ", StringComparison.Ordinal) is var cut and > 0 ? Broken(text[..cut], NewsWide).Append(text[(cut + 1)..]) : text == _helpless && text.IndexOf(". You lose", StringComparison.Ordinal) is var end and > 0 ? Broken(text[..(end + 1)], NewsWide).Append(text[(end + 2)..]) : Broken(Neutral(text), NewsWide);
    const float NewsWide = 296; // points a line of news may be wide before it breaks: the icons of the fleets begin beside it
    /// <summary>The icon of the ship it is about, and what happened to it: the newest and the gravest bright, the others quiet.</summary>
    void WriteNews(SpacePane p)
    {
        foreach (var (n, (_, row)) in _news.Zip(_newsRows))
        {
            float left = Math.Clamp((Stays(n) - (_clock - n.At)) / 0.4f, 0, 1); bool over = n.Ship >= 0 && n.Ship == _edgeOver, own = n.Ship >= 0 && Yours(n.Ship); var ink = over || _clock - n.At < 2.5f || n.Lost || n.Text == _still || n.Text == _helpless && _view.Helpless == Side ? Bright : Look.Muted; if (n.Text == _bombSays && !over) ink = BombInk; if (n.Text == _lastCall && !over) ink = Alarm; if (n.Ship >= 0) Icon(p, 16, row.Position.Y + 4, _log.Ships[n.Ship].Class, n.Text == _lastCall ? "danger" : own ? "you" : "enemy", left);
            var lines = LinesOf(n.Text).ToArray(); float y = row.Position.Y + 2 + (n.Text == _still ? _fireRows - lines.Length : n.Text == _bombSays && _guardBox.HasArea() ? Math.Max(0, _guardRows - lines.Length) : 0) * 20; /* right above their button */ foreach (string line in lines) { p.Words(n.Ship >= 0 ? 56 : 16, y, line, new Color(ink, left)); y += 20; } if (over) p.Fill(row.Position.X, row.Position.Y, 2, row.Size.Y, own ? Ui.You : Ui.Enemy);
        }
        NewsButton(_fireBox, "Fire", "fire"); if (_guards.Length > 0 && _guardBox.HasArea()) p.Words(56, _guardBox.Position.Y - 22, GuardWhy(), Look.Text); if (_guards.Length > 0) NewsButton(_guardBox, GuardWords(), "guards");
        void NewsButton(Rect2 box, string says, string name) { if (!box.HasArea()) return; bool on = box.HasPoint(Pointer); if (on) p.Fill(box.Position.X, box.Position.Y, box.Size.X, box.Size.Y, new Color(Ui.You, 0.25f)); p.Frame(box, on ? Ui.You : Look.Line); p.Words(box.GetCenter().X, box.Position.Y + 2, says, on ? Bright : Look.Text, middle: true); p.Spots.Add(new(box, name, 0)); }
        p.Box = _newsBox; p.Dark = new Rect2(-10, -10, Math.Max(280, _newsBox.End.X + 4), _newsBox.End.Y + 8); p.Fades = new Vector4(0, 0, 130, 46);
    }

    // ---------------------------------------------------------------- the end

    /// <summary>When a side has nothing left the camera goes to its last ship; four seconds after that one has broken up the card comes, at the lower edge.</summary>
    void End() { SayKeys(_step); if (!Over) return; if (_host.Paused) _host.Paused = false; /* stopped in the very picture in which it ended: nobody could start it any more */ TellOutlook(); if (_from != null) CloseFilm(); else if (_card == null) Finale(); else if (!_card.Visible && _clock >= _cardAt) { _card.Visible = true; _s.NoNames(); } if (_card is { Visible: true }) TurnsHome(); }

    /// <summary>Nobody is told to keep a small ship at a stern who had none: a troop transport is no escort (Specials lead, 27 December, 19:55).</summary>
    string AtStern => _log.Ships.Any(s => Yours(s.Id) && _view.Data[s.Class] is { Small: true, Troops: 0 }) ? " Keep a small ship at its stern." : "";
    /// <summary>What decided the battle, in one or two sentences on the card: of a lost one the mistake that cost the most, of a won one the move that brought the most, by damage (order 85b). Null when nothing stands out. rule: m7-space-battle §15.7</summary>
    string WhatDecided(Rules.SpaceResult r)
    {
        if (!Watching && r.Winner == Side && Stuck(r) is { Length: 1 } stuck && _host.Ended.Ships[stuck[0]] is { EnginesOut: true } still && still.Hull * 100L / still.Class.HullMilli is var hull) return hull >= 20 ? $"It still had {hull}% of its hull. You need not break a ship to stop it." : "Its engines died first. You need not break a ship to stop it."; /* and nothing about the bait: "Two of your ships fired at the Statute together" stood there (order 224) */
        if (!Watching && r.Winner == 1 - Side && Stuck(r) is { Length: 1 } lies && _host.Ended.Ships[lies[0]].EnginesOut && _host.Mistake is not { Kind: Rules.StoryKind.Engines } && _host.Ended.EnginesShotBy(lies[0]).Distinct().ToArray() is { Length: > 0 } by) return $"{Capital(SpaceDeed.Many(by.Select(i => _log.Ships[i].Class)))} shot its engines out."; /* somebody was at its stern already: no advice, but not one about another ship either */
        if ((ConvoyLost(r) ?? Waited(r)) is { } convoy) return convoy; if (Watching || r.Winner < 0 || (r.Winner == Side ? _host.GoodMove : _host.Mistake) is not { } s) return null; if (s.Kind == Rules.StoryKind.Swarmed && (LeftAlone() ?? (Killed(s.Own) is { First: true } killed ? killed.Says : null) ?? (s.Share > 1 ? null : Unfought()) /* before a "together" that ends without an advice; with one it stays the best line of the card */) is { } sole) return sole; if (s.Kind == Rules.StoryKind.Ignored && s.Friend >= 0 && s.Share < 50 && WhyLost() is { } took) return took; /* "Take that one first" about a Shiv that did a third of it, while the Rake they fired at destroyed three ships (the Admiral, 27 December, 14:37): only whoever did half of it is worth that word */ string own = Name(s.Own), foe = Name(s.Enemy), friend = Name(s.Friend), a = own != "" && "AEIOU".Contains(own[0]) ? "An" : "A"; string Guns(string only) => s.Guns * 2 == s.Of ? only + "half its guns" : s.Guns == 0 ? "none of its guns" : $"{only}{s.Guns} of its {s.Of} guns"; string where = s.Behind ? "behind" : s.Ahead ? "in front of" : "beside";
        return s.Kind switch
        {
            Rules.StoryKind.Ignored when s.Friend >= 0 => $"All your guns were on {(friend == foe ? "one" : "the")} {friend} from {At(s.From)} to {At(s.To)}, and {(friend == foe ? "another one" : $"the {foe}")} {(s.Share >= 50 ? $"did {(s.Share >= 98 ? "all" : "most of")} the damage to your {own}" : $"did {s.Share}% of the damage to your {own}")}. Take that one first.",
            Rules.StoryKind.Ignored => $"Nobody fired at {OneOf(s.Enemy)} from {At(s.From)} to {At(s.To)}. {(s.Share >= 50 ? $"It did {(s.Share >= 98 ? "all" : "most of")} the damage to your {own}." : $"It did {s.Share}% of the damage to your {own}.")}",
            Rules.StoryKind.Alone => $"Your {own} died alone, {s.ApartMm / 1e6:0.#} km from your {(friend == own ? "other " : "")}{friend}: nobody could help it.",
            Rules.StoryKind.FewGuns => $"The {foe} stood {where} your {own} for {Long(s.Ticks * SpaceLog.Tenth)}. {a} {own} has {Guns("only ")} {(s.Behind ? "astern" : s.Ahead ? "ahead" : "to the side")}: {(s.Behind && !_view.Data[own].SideOn ? "let nobody get behind it" : $"keep its {(_view.Data[own].SideOn ? "side to" : "bow on")} the enemy")}.",
            Rules.StoryKind.IntoGuns => $"{(s.Count == 1 ? "A squadron of yours was" : $"{Capital(Few(s.Count))} of your squadrons were")} shot down at the {foe} while its shield was up. {(s.Told ? "Do not send them in before it is down." : "It had come back before they were there.")}",
            Rules.StoryKind.Engines => $"The engines of your {own} were hit {s.Count} times from behind, most of all by the {foe}.{AtStern}",
            Rules.StoryKind.NoEscort => $"Your {own} had no escort: the {foe}{(s.Count > 1 ? "s" : "")} shot up its engines{(friend == "" ? "" : $" and the {friend} did the rest")}.{(own == "Mandate" ? " One Writ beside it halves the danger." : AtStern)}", // counted in 60 raids: its engines are out in 48, with one Writ beside it in 19
            Rules.StoryKind.CameBack => $"The shield of the {foe} was down when {(s.Told ? "your ships" : $"your {own}")} let go of it at {At(s.From)}, and it came back{(s.Count == 1 ? "" : $". That happened {(s.Count == 2 ? "twice" : $"{Few(s.Count)} times")}")}. Stay on one ship until it is gone.",
            Rules.StoryKind.Swarmed => $"{(s.Count > 2 || foe == friend ? $"{Capital(Few(s.Count))} of them" : $"The {foe} and the {friend}")} fired at your {own} together: it was gone in {Long(Math.Max(1, (s.To - s.From) * SpaceLog.Tenth))}.{(s.Share > 1 ? $" Your big guns went at {Few(s.Share)} different ones meanwhile: do the same to them." : "")}", // no "turn it away": whoever did won 13 of 42 fights, whoever stayed 16 (order 179)
            Rules.StoryKind.Bombed => $"Their squadrons shot {s.Share}% of the hull off your {own} once its shield was down. Let a small ship escort it: its CIWS shoots them down.",
            Rules.StoryKind.Swept => $"The edge of the field closed over {(s.Count == 1 ? $"your {own}" : $"{Few(s.Count)} of your ships")} at {At(s.From)}{(s.Share == 0 ? ", without a shot. Whoever comes out of the Deep has to go and look for them." : ": for 3 minutes you came no nearer and hit nothing big.")}",
            Rules.StoryKind.Together => s.Count > 2 || own == friend ? $"{Capital(Few(s.Count))} of your ships fired at the {foe} together: it was gone in {Long(Math.Max(1, (s.To - s.From) * SpaceLog.Tenth))}." : $"Your {own} and your {friend} fired at the {foe} together: it was gone in {Long(Math.Max(1, (s.To - s.From) * SpaceLog.Tenth))}.",
            Rules.StoryKind.Kept => $"Your {own} kept {(s.Count == 1 || foe == "" ? "their squadrons" : $"the {foe}")} off your {friend}.",
            Rules.StoryKind.Struck => $"Your squadrons shot {s.Share}% of the hull off the {foe}{(friend == "" ? "" : $" once your {friend} had broken its shield")}.",
            _ => $"Your {own} stood {where} the {foe} for {Long(s.Ticks * SpaceLog.Tenth)}, where that one has {Guns("only ")}.",
        };
        string Name(int ship) => ship < 0 ? "" : _log.Ships[ship].Class; static string At(int tick) => $"{tick / 600}:{tick / 10 % 60:00}";
    }
    static string Long(float seconds) { int s = (int)seconds; return s < 60 ? $"{s} s" : $"{s / 60} min {s % 60} s"; }

    // ---------------------------------------------------------------- the question mark

    bool _ranOn; Control _page; public bool Reading => _page != null; public Rect2 PageBox => _page?.GetChild<Control>(0).GetGlobalRect() ?? default; public Vector2 Question => _balance.Named("help")?.Box.GetCenter() ?? new Vector2(-1, -1);
    /// <summary>The controls, mouse and trackpad side by side. The battle waits while the player reads.</summary>
    public void ToggleControls()
    {
        if (Over) return; if (_page != null) { _page.QueueFree(); _page = null; GrabFocus(); _host.Paused = !_ranOn; Where(); return; } // it goes on if it was running when he opened the page
        _ranOn = !_host.Paused; _host.Paused = true; var keys = new HBoxContainer(); keys.AddThemeConstantOverride("separation", 0); foreach (var (text, does) in Campaign != null ? [("Back to the battle", ToggleControls), ("Your Admiral fights on", () => { _page.Hide(); Settle(); }), ("Main menu", () => Menu?.Invoke())] : new (string, Action)[] { ("Back to the battle", ToggleControls), ("Again", () => Again?.Invoke()), ("Leave the battle", () => New?.Invoke()) }) { var b = SpaceHelp.Square(text, does); b.SizeFlagsHorizontal = SizeFlags.ExpandFill; keys.AddChild(b); }
        var under = new VBoxContainer(); under.AddThemeConstantOverride("separation", 0); under.AddChild(Switches()); under.AddChild(keys); AddChild(_page = SpaceHelp.Middle(SpaceHelp.Controls(under), () => Tall));
    }

    /// <summary>"two", "three": a small number in a sentence.</summary>
    static string Few(int n) => n is > 0 and <= 8 ? new[] { "one", "two", "three", "four", "five", "six", "seven", "eight" }[n - 1] : n.ToString();
}
