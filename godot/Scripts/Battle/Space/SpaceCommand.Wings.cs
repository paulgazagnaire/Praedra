using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The squadrons of the player's carriers (70-the-battle-screen, B3 and B4; sheet m7-space-battle §14). They belong to their ship: whoever is chosen launches them, sends them and calls them home. In the list every squadron is one small mark behind the name of its ship.
public partial class SpaceCommand
{
    bool _strikes; // the next click says where the squadrons go: at an enemy, to guard a friend, or round a place
    readonly Dictionary<int, (bool Out, int Tick)> _winged = new(); // by carrier: launched or called home in this tick, not in the battle's view yet

    IEnumerable<Rules.FighterView> Wing(int ship) => _view.Fighters.Where(f => f.Side == Side && f.Carrier == ship);
    static bool IsOut(Rules.FighterView f) => f.State is Rules.FighterState.Launching or Rules.FighterState.Flying or Rules.FighterState.Docking;
    /// <summary>Out, or on its way out.</summary>
    bool GoesOut(Rules.FighterView f) => _winged.TryGetValue(f.Carrier, out var w) && w.Tick >= _view.Tick ? w.Out : IsOut(f) && f.Order?.Kind != Rules.SpaceOrderKind.Recall || f.Leaves || f.OnCall;
    /// <summary>A bomber on a deck that waits (§14.17): "Launch" makes it ready, and it starts when a shield falls.</summary>
    bool OfDeck(Rules.FighterView f) => _view.Data.Params.BombersStartPercent < 100 && f.Class.Fighter.Bomber && !IsOut(f);
    /// <summary>It is on its way through the bay now.</summary>
    bool Comes(Rules.FighterView f) => !IsOut(f) && GoesOut(f) && (!OfDeck(f) || f.Leaves && !f.OnCall);
    /// <summary>It was sent at an enemy and waits for its shield, beside a friend or on its deck.</summary>
    static bool WaitsFor(Rules.FighterView f) => f.Waits || f.Ready && f.Order != null;
    /// <summary>The squadrons of the chosen ships; with those that have none and are chosen themselves (SpaceCommand.Strays.cs).</summary>
    Rules.FighterView[] Carried() => _chosen.SelectMany(Wing).ToArray(); Rules.FighterView[] Wings() => [.. Carried(), .. Loose()];

    // ---------------------------------------------------------------- the two buttons

    IEnumerable<Can> WingButtons()
    {
        var all = Carried(); if (all.Length == 0) { foreach (var c in LooseButtons()) yield return c; yield break; } bool ready = all.Any(f => !GoesOut(f)), any = all.Any(GoesOut); int coming = all.Count(f => IsOut(f) && f.Order?.Kind == Rules.SpaceOrderKind.Recall && !f.OnCall), leaving = all.Count(Comes);
        yield return new(any && !ready ? "Come home" : "Launch", Key.L, any && !ready ? SpaceIcons.Home : SpaceIcons.Launch, On: any && !ready, Works: coming > 0 ? 1 - coming / (float)all.Length : leaving > 0 ? Math.Max(0.12f, 1 - leaving / (float)all.Length) : -1, Own: true); // until the last one is out, or in
        yield return new("Strike", Key.K, SpaceIcons.Strike, On: _strikes, Works: StruckBy(Wings()) >= 0 ? 1 : -1, Own: true);
    }
    readonly Dictionary<int, int> _shut = new(); const int ShutTicks = 30; // by carrier: since when squadrons that were told to come out are aboard and none does
    /// <summary>After every tick: with a rock or a ship right before its bow no squadron comes out, and nothing on the field shows it. rule: m7-space-battle §14.2 (order 132)</summary>
    void ShutIns()
    {
        foreach (var s in Own()) { bool waits = false, comes = false; foreach (var f in Wing(s.Id)) { waits |= f.Leaves && !f.OnCall && f.State == Rules.FighterState.Aboard; comes |= f.State == Rules.FighterState.Launching; } if (!waits) _shut.Remove(s.Id); else if (comes || !_shut.ContainsKey(s.Id)) _shut[s.Id] = _view.Tick; }
    }
    /// <summary>For the check: how far the button says the squadrons have come, below 0: nothing is going on.</summary>
    public float WingsWork => WingButtons().Select(c => c.Works).DefaultIfEmpty(-1).First();
    bool ShutIn(int ship) => _shut.TryGetValue(ship, out int since) && _view.Tick - since >= ShutTicks;
    /// <summary>The enemy these squadrons have been sent at, or -1.</summary>
    static int StruckBy(IEnumerable<Rules.FighterView> wing) => wing.Where(f => f.Order is { Kind: Rules.SpaceOrderKind.Attack }).GroupBy(f => f.Order.Target).OrderByDescending(g => g.Count(IsOut)).ThenByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).DefaultIfEmpty(-1).First(); /* most of those that are out: not the ones that take torpedoes aboard */

    void LaunchOrHome()
    {
        var all = Carried(); if (all.Length == 0) { if (_loose.Count > 0) LooseHome(); else Refuse(_chosen.Count == 0 ? "Choose a ship first" : "It carries no squadrons", Pointer); return; } bool launch = all.Any(f => !GoesOut(f));
        foreach (int i in _chosen) if (Wing(i).ToArray() is { Length: > 0 } wing) { int decks = wing.Count(OfDeck), others = wing.Length - decks; _toldWing[i] = _real; _wingNews[i] = (launch ? (others > 0 ? Do1(others, "come out") + (decks > 0 ? ", " : "") : "") + (decks > 0 ? Ready1(decks) : "") : wing.Count(IsOut) is > 0 and int back ? $"{back} coming home" : Do1(wing.Length, "stay aboard"), _view.Tick); }
        foreach (int i in _chosen.Where(i => Wing(i).Any())) { _winged[i] = (launch, _view.Tick); Send(launch ? Rules.SpaceOrder.Launch(i) : Rules.SpaceOrder.Recall(i)); } if (!launch) CallLoose(); Sent();
    }
    /// <summary>It always asks at whom, and the next click says it. Pressed twice it is the enemy that <see cref="Twice"/> names. Once alone never sends anybody: all fourteen went in at a Dodger when the Admiral wanted them at the Grudge (26 December, 14:25).</summary>
    void Strike1()
    {
        var all = Wings(); if (all.Length == 0) { _strikes = false; Refuse(_chosen.Count == 0 ? "Choose a ship first" : "It carries no squadrons", Pointer); return; } _backing = _turns = _holds = false;
        if (_strikes && Twice(all) is >= 0 and int on) { StrikeAt(on); _struckAt = _real; } else if (_strikes && _chosen.Select(ShipsAim).FirstOrDefault(t => t >= 0, -1) is >= 0 and int same && all.All(f => f.Order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == same)) { _strikes = false; _struckAt = _real; _struckSays = $"They go for the {_log.Units[same].Class} already."; } /* nothing to send, but pressed twice it is all the same: whoever clicks another enemy now means that one */ else _strikes = !_strikes;
    }
    /// <summary>Whom the button means when it is pressed twice: the one whose shield they wait for (told a second time they go in, shield or not), else the one that their carrier attacks and they do not yet; -1: nobody.</summary>
    int Twice(Rules.FighterView[] all) => GoInAt(all) is >= 0 and int shut ? shut : _chosen.Select(ShipsAim).FirstOrDefault(t => t >= 0, -1) is >= 0 and int on && all.Any(f => f.Order is not { Kind: Rules.SpaceOrderKind.Attack } o || o.Target != on) ? on : -1;
    float _struckAt = -99; const float StrikeAsks = 2; // seconds
    /// <summary>The key, pressed twice, has just sent them. Whoever clicks an enemy now means that one (the Admiral, 25 December, 11:18).</summary>
    bool JustStruck => _real - _struckAt < StrikeAsks && Wings().Length > 0;
    /// <summary>The enemy whose shield these squadrons wait for, beside a friend; -1: none does. rule: m7-space-battle §14.7</summary>
    int WaitAt(IEnumerable<Rules.FighterView> wing) => wing.Where(f => WaitsAt(f) >= 0).GroupBy(WaitsAt).OrderByDescending(g => g.Count(IsOut)).ThenByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).DefaultIfEmpty(-1).First();
    /// <summary>The same for one squadron. While the battle stands its view does not know yet at whom it has just been sent: then it will wait if it has torpedoes and that shield is up.</summary>
    int WaitsAt(Rules.FighterView f) => ToldTo(f) is { Kind: Rules.SpaceOrderKind.Attack } o && _view.Ship(o.Target) is { } foe && (_looseTold.ContainsKey(f.Id) ? f.Torpedoes > 0 && foe is { Shield: > 0, Uncovered: false } : WaitsFor(f)) ? o.Target : -1;
    /// <summary>The same for the chosen ships, unless one was sent at another target after its squadrons: then the key means that one.</summary>
    int GoInAt(Rules.FighterView[] all) => WaitAt(all) is >= 0 and int on && !_chosen.Any(i => ShipsAim(i) is >= 0 and int to && to != on && _sent.GetValueOrDefault(i, -1) > _struck.GetValueOrDefault(i, 0)) ? on : -1;
    /// <summary>What this ship attacks, as far as anybody sees it; -1: nothing.</summary>
    int ShipsAim(int ship) => OrderOf(ship) is { Kind: Rules.SpaceOrderKind.Attack } o && _view.Ship(o.Target) != null ? o.Target : -1;
    readonly Dictionary<int, float> _struck = new(); // when the squadrons of each carrier were last sent at somebody
    readonly Dictionary<int, float> _toldWing = new(); /* the same for any order they got */ readonly Dictionary<int, (string Words, int Tick)> _wingNews = new(); const float WingTells = 4; // seconds; by carrier: what its squadrons have been told in this tick, not in the battle's view yet
    /// <summary>The line in the list answers in the moment of the click, also while the battle stands.</summary>
    void Told(string words) { foreach (int i in _chosen) if (Wing(i).Count() is > 0 and int n) { _toldWing[i] = _real; _wingNews[i] = (Do1(n, words), _view.Tick); } FlocksSay(Loose(), words); }
    /// <summary>"6 go for the Rake", "1 goes for the Rake".</summary>
    static string Do1(int n, string words) { string verb = words.Split(' ')[0]; return $"{n} {(n != 1 ? words : words == "on their way" ? "on its way" : words == "land and wait" ? "lands and waits" : (verb is "go" ? "goes" : verb is "have" ? "has" : verb is "come" or "wait" or "stay" or "guard" or "circle" or "fight" or "land" ? verb + "s" : verb) + words[verb.Length..])}"; }
    string _struckSays; // the last strike in words: in the pause the battle's view does not know of it yet
    void StrikeAt(int on)
    {
        bool now = Wings().Any(f => WaitsAt(f) == on); string cls = _log.Units[on].Class; _struckSays = now ? $"Strike. They go in at the {cls} now, shield or not." : $"Strike. They go for the {cls}{TorpedoWord(on)}."; Told(now ? $"go in at the {cls} now" : $"go for the {cls}"); foreach (int i in _chosen) _struck[i] = _real; foreach (var f in Wings()) Send(Rules.SpaceOrder.Attack(f.Id, on)); _rings.Add((default, _real, true, on)); foreach (int i in _chosen.Where(i => Wing(i).Any())) _winged[i] = (true, _view.Tick); Sent();
    }
    /// <summary>A click while the squadrons wait for a word.</summary>
    void TakeStrike(int on, Vector2 at)
    {
        if (on >= 0 && !Mine(on)) { StrikeAt(on); return; } var all = Wings(); if (on >= 0) { Told($"go to guard the {_log.Ships[on].Class}"); foreach (var f in all) Send(Rules.SpaceOrder.Escort(f.Id, on)); _rings.Add((default, _real, false, on)); }
        else { Told("go there"); var to = Ground(at); var mm = SpaceLog.Mm(to); foreach (var f in all) Send(Rules.SpaceOrder.Move(f.Id, mm)); _rings.Add((to, _real, false, -1)); } foreach (int i in _chosen.Where(i => Wing(i).Any())) _winged[i] = (true, _view.Tick); Sent();
    }
    void Send(Rules.SpaceOrder o) { if (Watching) return; _host.Give(o); Given++; if (o.Ship >= _log.Ships.Length && o.Kind != Rules.SpaceOrderKind.Behaviour) _looseTold[o.Ship] = (o, _view.Tick); }
    void Sent() { _ordered = true; _backing = _turns = _holds = _strikes = false; _barUntil = -99; _gaveAt = _real; Restores(true); }

    // ---------------------------------------------------------------- in words

    /// <summary>"4 Breakers and 2 Oxen", "1 Fang".</summary>
    static string Counts1(IEnumerable<Rules.FighterView> wing) { var k = wing.GroupBy(f => f.Class.Name).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Count()} {(g.Count() == 1 ? g.Key : g.Key == "Ox" ? "Oxen" : g.Key + "s")}").ToArray(); return k.Length < 2 ? string.Concat(k) : string.Join(", ", k[..^1]) + " and " + k[^1]; }
    string WingWords(string name)
    {
        var all = name == "Strike" ? Wings() : Carried(); if (all.Length == 0) return name != "Strike" && _loose.Count > 0 ? LooseHomeWords() : name + "."; int arms = all.Count(f => f.State == Rules.FighterState.Rearming); switch (name)
        {
            case "Launch" when all.Any(f => !GoesOut(f) && OfDeck(f)): { var decks = all.Where(f => !GoesOut(f) && OfDeck(f)).ToArray(); var guards = all.Where(f => !GoesOut(f) && !OfDeck(f)).ToArray(); return $"Launch. {(guards.Length > 0 ? $"{Counts1(guards)} guard{(guards.Length == 1 ? "s" : "")} the ship; " : "")}{Counts1(decks)} wait{(decks.Length == 1 ? "s" : "")} aboard for a shield to fall."; }
            case "Launch": { var inside = all.Where(f => !GoesOut(f)).ToArray(); int wait = inside.Length > 0 && inside.All(f => f.State == Rules.FighterState.Rearming) ? inside.Min(f => f.ReadyAt) - _view.Tick : 0; return $"Launch. {Counts1(inside)}{(wait > 0 ? $" come out in {(wait + 9) / 10} s, rearmed" : inside.Length == 1 ? " guards its ship until you send it" : " guard their ship until you send them")}."; }
            case "Come home" when !all.Any(f => IsOut(f) || Comes(f)): return "Launch. The bombers are ready and start when a shield falls. Click: they stay aboard, whatever falls.";
            case "Come home" when !all.Any(IsOut): return $"Launch. {(_chosen.Any(ShutIn) ? "The way out is shut: turn the ship." : "They are coming out.")} Click: {(all.Length == 1 ? "it stays" : "they stay")} aboard.";
            case "Come home": return $"Come home. {(all.Length == 1 ? "It lands and takes" : "They land and take")} new torpedoes aboard{(all.Any(f => f.OnCall) ? ", and no bomber starts" : "")}.{(arms > 0 ? $" {arms} rearm now." : "")}";
            case "Strike":
                int on = StruckBy(all); int twice = Twice(all), shut = GoInAt(all); if (_strikes) return twice < 0 ? "Strike. Click an enemy; one of yours: guard it; free space: circle there." : $"Strike. Click the enemy. {TacticalLook.KeyLabel(Key.K)} again: the {_log.Ships[twice].Class}{(twice == shut ? " now, shield or not" : ", as their ship does")}."; int next = _chosen.Select(ShipsAim).FirstOrDefault(t => t >= 0, -1); if (shut >= 0) return $"Strike. They wait until the {_log.Ships[shut].Class}'s shield is down. Click: another target, or in at once."; if (on >= 0 && (next < 0 || next == on)) return $"Strike. They go for {(on < _log.Ships.Length ? $"the {_log.Ships[on].Class}{TorpedoWord(on)}" : "their squadrons")}. Click: another target.";
                return $"Strike with {Counts1(all)}. Then click the target{(next >= 0 ? $", or press twice: the {_log.Ships[next].Class}" : "")}.";
        }
        return name + ".";
    }
    string TorpedoWord(int on) => Wings() is var all1 && !all1.Any(f => f.Torpedoes > 0) || _view.Ship(on) is not { } foe ? "" : foe.Uncovered ? "; nobody covers it: torpedoes now" : foe.Shield > 0 ? all1.Any(f => f.GoesIn && f.Order?.Target == on) ? ", shield or not" : "; they wait until its shield is down" : "; its shield is down: torpedoes now";

    /// <summary>What the key says when it has just called them home, and not what it would do once more.</summary>
    string HomeWords() { var all = Carried(); if (all.Length == 0) return LooseHomeWords(); int back = all.Count(IsOut); return $"Come home. {(back == 0 ? all.Length == 1 ? "It stays aboard" : "They stay aboard" : back == 1 ? "It lands and takes new torpedoes aboard" : "They land and take new torpedoes aboard")}{(all.Any(f => f.OnCall) ? ", and no bomber starts" : "")}."; }

    /// <summary>At the pointer, while the squadrons wait for a word.</summary>
    /// <summary>How many enemies in sight can fire their CIWS at squadrons that fly at this one: itself and whoever stands beside it.</summary>
    int Guards(int on) => _view.Ship(on) is not { } goal ? 0 : _view.Ships.Count(s => s.Side != Side && s.Class.CiwsReachMm > 0 && (s.Id == on || Gap(s, goal) < s.Class.CiwsReachMm));
    (string, string, bool)? OnStrike()
    {
        int on = _edgeOver >= 0 ? _edgeOver : _under; if (on < 0) return ("Circle here", "or click an enemy", false); if (Mine(on)) return ("Guard", $"the {_log.Ships[on].Class}", false); if (_shown?.Strikes is not { } s || s.On != on || s.List.Count == 0) return ("Strike", $"the {_log.Ships[on].Class}", false);
        if (Wings().Any(f => WaitsAt(f) == on)) return ("Go in now", "shield or not", false); if (s.List.Any(q => q.Now)) return ("Strike", _view.Ship(on)?.Uncovered == true ? "nobody covers it: torpedoes now" : "torpedoes now", false); if (s.List.All(q => q.Glances && (q.Empty || !Wings().Any(f => f.Class.Name == q.Class && f.Torpedoes > 0)))) return ("Strike", "no torpedoes: no harm to it", true); if (Guards(on) is > 1 and int guns) return ("Strike", $"{guns} ships guard it with CIWS", true); int lives = s.List.Where(q => q.LivesTicks >= 0).Select(q => q.LivesTicks).DefaultIfEmpty(-1).Min();
        if (s.List.Any(q => q.ShieldUp)) return ("Strike", "they wait for its shield", false); return lives is >= 0 and < 80 ? ("Strike", $"its CIWS kills in {(lives + 9) / 10} s", true) : ("Strike", "with guns", false);
    }

    /// <summary>What the squadrons of a ship do, for its line in the list; null: they are all aboard and ready.</summary>
    string WingDoes(int ship)
    {
        var all = Wing(ship).ToArray(); if (all.Length == 0) return null; if (_wingNews.TryGetValue(ship, out var said) && said.Tick >= _view.Tick) return said.Words; int outside = all.Count(IsOut), leaving = all.Count(f => f.Leaves && f.State == Rules.FighterState.Aboard), calls = all.Count(f => f.Ready && f.Order == null), arms = all.Count(f => f.State == Rules.FighterState.Rearming); string also = (calls > 0 ? $", {Ready1(calls)}" : "") + (arms > 0 ? $", {arms} rearm" : "");
        if (outside + leaving == 0) return also == "" ? null : also[2..]; int on = StruckBy(all), back = all.Count(f => IsOut(f) && f.Order?.Kind == Rules.SpaceOrderKind.Recall), n = outside + leaving; if (back == outside && leaving == 0) return $"{back} coming home{also}";
        return (WaitAt(all) is >= 0 and int shut ? Do1(n, $"wait for the {_log.Ships[shut].Class}'s shield") : on < 0 ? leaving == 0 ? $"{n} out" : outside == 0 ? Do1(n, "come out") : $"{outside} of {n} out" : on < _log.Ships.Length ? $"{n} at the {_log.Ships[on].Class}" : $"{n} at squadrons") + also;
    }
    /// <summary>"3 bombers ready": they stand on their deck and start by themselves when a shield falls. rule: m7-space-battle §14.17</summary>
    static string Ready1(int n) => $"{n} bomber{(n == 1 ? "" : "s")} ready";

    /// <summary>The same in as few words as there are, for a ship that has something to tell itself.</summary>
    string WingBrief(int ship) { var all = Wing(ship).ToArray(); int n = all.Count(f => IsOut(f) || WaitsFor(f)), on = StruckBy(all); return n == 0 || on < 0 ? null : on >= _log.Ships.Length ? $"{n} out" : WaitAt(all) >= 0 ? Do1(n, $"wait at the {_log.Ships[on].Class}") : $"{n} at the {_log.Ships[on].Class}"; }

    /// <summary>One mark for every squadron a ship came with: bright while it is out, amber while it takes new torpedoes aboard, a dot when it is lost. A bomber that has its torpedoes is a point taller.</summary>
    void WingMarks(SpacePane p, int ship, float x, float y, float room)
    {
        var crafts = Enumerable.Range(_log.Ships.Length, _log.Units.Length - _log.Ships.Length).Where(u => BelongsTo(u) == ship).ToArray(); if (crafts.Length == 0) return; int rows = crafts.Length * 6 > room ? 2 : 1, row = (crafts.Length + rows - 1) / rows; for (int i = 0; i < crafts.Length; i++)
        {
            var f = _view.Fighters.FirstOrDefault(q => q.Id == crafts[i]); float px = x + i % row * 6, py = y + i / row * 8 + (rows == 1 ? 4 : 0); if (f == null) { p.Fill(px + 1, py + 3, 2, 2, Look.Dim); continue; } float high = f.Torpedoes > 0 ? 6 : 4; p.Fill(px, py + 6 - high, 4, high, IsOut(f) ? Pulse1 : f.State == Rules.FighterState.Rearming ? Amber : Look.Soft);
        }
    }

    // ---------------------------------------------------------------- the news of them

    readonly Dictionary<int, int> _shutBy = new(); // by carrier: the enemy whose shield its squadrons waited for a tick ago
    readonly Dictionary<int, int[]> _stood = new(); // by carrier: the bombers that stood ready on their deck a tick ago, with no order of their own
    /// <summary>Every tick: the shield they waited for is down, and they go in.</summary>
    void TellWaits()
    {
        TellOpen();
        foreach (int c in _view.Fighters.Where(f => f.Side == Side).Select(f => f.Carrier).Distinct().ToArray())
        {
            var wing = Wing(c).ToArray(); int on = WaitAt(wing); if (_shutBy.TryGetValue(c, out int was) && on < 0 && _view.Ship(was) != null && wing.Where(f => (IsOut(f) || f.Leaves && f.State == Rules.FighterState.Aboard) /* one that takes torpedoes aboard comes later */ && !WaitsFor(f) && !f.GoesIn && f.Order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == was).ToArray() is { Length: > 0 } go) Put(was, $"The {_log.Ships[was].Class}'s shield is down: {Counts1(go)} go{(go.Length == 1 ? "es" : "")} in.", false);
            if (on >= 0) _shutBy[c] = on; else _shutBy.Remove(c);
            if (_stood.TryGetValue(c, out var stood)) foreach (var g in wing.Where(f => (f.Leaves || IsOut(f)) && !f.Ready && f.Order is { Kind: Rules.SpaceOrderKind.Attack } && f.Order.Target < _log.Ships.Length && stood.Contains(f.Id)).GroupBy(f => f.Order.Target)) StartAt(g.Key, [.. g]); // by their own will. rule: m7-space-battle §14.17
            _stood[c] = wing.Where(f => f.Ready && f.Order == null).Select(f => f.Id).ToArray();
        }
    }

    readonly Dictionary<int, (float At, Rules.FighterView[] Who, string Line)> _starts = new(); const float StartTogether = 5; // by enemy ship: who started at it just now, and the line that says so; seconds
    /// <summary>"The Ark's shield falls: 6 Threshers start.": one line for all of his carriers. "3 Threshers start." stood there twice (the Admiral, 27 December, 14:13).</summary>
    void StartAt(int on, Rules.FighterView[] go)
    {
        var was = _starts.TryGetValue(on, out var before) && _clock - before.At <= StartTogether ? before : (At: _clock, Who: [], Line: null); Rules.FighterView[] all = [.. was.Who, .. go]; string line = $"{(_view.Ship(on) is { Uncovered: true } ? $"Nobody covers the {_log.Ships[on].Class}" : $"The {_log.Ships[on].Class}'s shield falls")}: {Counts1(all)} start{(all.Length == 1 ? "s" : "")}.";
        int at = was.Line == null ? -1 : _news.FindIndex(n => n.Text == was.Line); if (at >= 0) _news[at] = _news[at] with { Text = line }; else Put(on, line, false); _starts[on] = (was.At, all, line);
    }

    readonly Dictionary<int, float> _openAt = new(); // by own ship: when the player was told last that nobody covers it
    /// <summary>Enemy squadrons fly, and one of the player's troop ships has just left the last ring: they fly in under its shield. rule: m7-space-battle §14.16</summary>
    void TellOpen()
    {
        if (!_metCraft) return; foreach (var s in _view.Ships) if (s.Side == Side && s.Uncovered) { if (!_openAt.ContainsKey(s.Id)) Put(s.Id, $"Nobody covers your {s.Class.Name}: squadrons get through its shield.", false); /* no "a ship with CIWS must stay beside it": a stranger did not know which one has it, and whoever sent one lost battles by it (order 223: Night Shift, six starts, 47 instead of 68 of 100 of the fleet left) */ _openAt[s.Id] = _clock; } else if (_openAt.TryGetValue(s.Id, out float at) && _clock - at > OpenAgain) _openAt.Remove(s.Id);
    }
    const float OpenAgain = 20; // it must have been covered for so long before the player is told again

    bool _metCraft; readonly Dictionary<int, float> _lostCraft = new(); // the player has been told that the enemy has squadrons; by carrier, when a lost squadron was told last
    void TellCraft(Rules.SpaceEvent e)
    {
        switch (e)
        {
            case Rules.SightChanged s when !Watching && s.Seen && s.Side == Side && !_metCraft && !_log.Units[s.Ship].Hand: _metCraft = true; Put(-1, "Enemy squadrons are out. CIWS stops them, and squadrons of your own.", false); break;
            case Rules.ShipDestroyed d when _log.Units[d.Ship].Hand || Watching:
                if (LostCraft(d.Ship) is not var (c, text, about)) break; int at = _news.FindLastIndex(n => n.Ship == c && n.Text.Contains(about)); if (at >= 0) _news[at] = _news[at] with { Text = text, At = _clock }; else Put(c, text, false); break;
        }
    }
}
