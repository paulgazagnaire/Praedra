using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The torpedo warning (the Admiral's order 200). Bombers wait aboard until a big ship's shield is as good as down, and then all of a carrier come at once (rule: m7-space-battle §14.7, §14.17): from the shield to the first torpedo it is about ten seconds, so whoever warns
// when they set out warns too late. The news is that they wait for it. What is said here the player can know: which enemy carriers he sees, what they came with (the page before the battle lists it), which of their bombers he saw shot down or fire, and whom each carrier fires at.
public partial class SpaceCommand
{
    /// <summary>Enemy bombers that mean one big ship of the player's: those still waiting, aboard or beside their carriers, and those on their way with their torpedoes; the carriers; seconds until the first one is there, 0: none is on its way.</summary>
    public sealed record BombWave(int Ship, int Waiting, int[] Coming, int[] From, float Secs) { public int All => Waiting + Coming.Length; /* since when the first one is on its way, in ticks; and whether they go: from the first half of them on, or a second after the first, for they leave the deck one after the other, and "One bomber goes, seven wait" was no news */ public int Came { get; init; } = -1; public bool Go { get; init; } /* all that belong to it: the number that is told. Once they go it is everybody from the carriers that have begun to let them go (all of a carrier come at once), those still on deck too, and only one that is shot down leaves it; a carrier that keeps its own is not in it: "Eight bombers wait", then "Two bombers go", then three, four, three, six, five, nine in five seconds read as good news while ten came */ public IReadOnlySet<int> Who { get; init; } = new HashSet<int>(); public bool Strikes { get; init; } /* its first torpedoes have hit: no seconds any more */ public bool Bare { get; init; } /* the shield is as good as down: nobody waits for it any more, they may come at any moment, and "wait for your Rake's shield" stood for 20 s over a Rake without one */ }
    readonly List<BombWave> _bombs = new(); int _bombTick = -1; readonly Dictionary<(int By, int At), int> _aimsAt = new(); readonly Dictionary<int, (int Tick, int At, List<int> Pairs)> _bombsGone = new(); // the last tick in which one ship fired at another; by squadron: when it let go of its torpedoes, at whom, and all the pairs of this run: a squadron lets go of several, one after the other
    readonly Dictionary<int, (bool Out, int Since)> _deck1 = new(); /* by squadron: whether he sees it outside, and since when that is so */ const int AimsFor = 100, BombsBack = 300, RunsIn = 200; const int BombsBare = 10; /* of 100 of the shield: below it they set out (rule: m7-space-battle §14.17) */ const float Heads = 0.9f, LetsGoM = 2600, StrikesIn = 3.5f, DeckToHit = 12, AimsS = 4.5f; // ticks: a carrier that has fired at a ship so lately means it; so long aboard and a bomber has torpedoes again; whoever is out longer than that and has not let go of them is on no run, unless it flies straight at the ship; the cosine for that; metres from the hull at which they let go in the middle, and seconds from there to the hit; and as counted over 104 runs in What the Hand Left and Thunderheads (records/torpedo-warning.txt): seconds from the deck to the hit, from however near (they fly out to aim), and what is added to the way to where they let go: right to 2 s in 64 of 100, to 3 s in 78
    /// <summary>For the checks: the waves the player is told about now, the dearest ship first; how often the battle has stopped for one; whom it stopped for.</summary>
    public IReadOnlyList<BombWave> BombWaves => _bombs; public int BombStops { get; private set; } public int BombStopFor { get; private set; } = -1; /// <summary>For the checks and the films, which know what comes: no such stop unless they ask for it.</summary>
    public bool? StopsForBombs; bool _stopsBombs = true;

    /// <summary>A shot was fired: whom each ship fires at, and which bomber has let go of its torpedoes.</summary>
    void NoteShot(Rules.TurnFired f) { if (f.Ship < 0) return; if (_log.Units[f.Ship].Hand) { if (f.Gun != Rules.GunKind.Ciws && f.Target >= 0 && !_log.IsCraft(f.Target)) { if (!_shotsAt.TryGetValue(f.Target, out var at)) _shotsAt[f.Target] = at = new(); at.Add(_view.Tick); } return; } if (_log.IsCraft(f.Ship)) { if (f.Gun == Rules.GunKind.Torpedo) { var run = _bombsGone.TryGetValue(f.Ship, out var let) && let.At == f.Target ? let.Pairs : new List<int>(); run.Add(f.N); _bombsGone[f.Ship] = (_view.Tick, f.Target, run); if (f.Target >= 0) { _pairs.Add(f.N); _lastPair = _clock; } } } else if (f.Target >= 0 && !_log.IsCraft(f.Target)) _aimsAt[(f.Ship, f.Target)] = _view.Tick; }

    /// <summary>After every tick: who waits for whose shield. A ship that has been told about stays in it until its shield is half back.</summary>
    void CountBombs()
    {
        if (_bombTick == _view.Tick) return; _bombTick = _view.Tick; var before = _bombs.ToArray(); _bombs.Clear(); if (Watching || Over || !_ready) return;
        var bombers = Enumerable.Range(_log.Ships.Length, _log.Crafts.Length).Where(u => !_log.Units[u].Hand && _view.Data[_log.Units[u].Class].Fighter is { Torpedoes: > 0 } && !_log.Downs.Any(d => d.Unit == u)).ToArray(); TellBare(bombers); if (bombers.Length < _screen.BombsLeast && before.Length == 0) return;
        var outside = new Dictionary<int, Rules.Motion>(); foreach (var f in _view.Fighters) if (f.Side != Side && f.Motion is { } m) outside[f.Id] = m; var taken = new HashSet<int>();
        foreach (int u in bombers) { bool isOut = outside.ContainsKey(u); if (!_deck1.TryGetValue(u, out var deck) || deck.Out != isOut) _deck1[u] = deck = (isOut, _view.Tick); if (!isOut && _bombsGone.ContainsKey(u) && _view.Tick - deck.Since >= BombsBack) _bombsGone.Remove(u); }
        var struck1 = _bombsGone.Values.Where(g => _view.Tick - g.Tick <= StrikesIn * 10).GroupBy(g => g.At).Where(g => g.Count() >= _screen.BombsLeast || before.Any(b => b.Ship == g.Key)).Select(g => g.Key).ToHashSet(); /* their torpedoes are in the air: from then on it is about whom they fly at, whatever its shield. The line told of the Mandate while 22 pairs came down on the Decree II */
        var low = Own().Where(s => !s.Class.Small && s.Class.ShieldMilli > 0 && (struck1.Contains(s.Id) || s.Shield * 100 <= s.Class.ShieldMilli * (before.Any(b => b.Ship == s.Id) ? 50 : _screen.BombsShieldPercent))).OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).ToArray();
        foreach (var s in low)
        {
            Vector3 it = Place(s.Motion); var old = before.FirstOrDefault(b => b.Ship == s.Id); var coming = new List<int>(); var from = new HashSet<int>(); var who = new HashSet<int>(); int waiting = 0; bool struck = old is { Strikes: true }; float secs = float.MaxValue;
            foreach (int u in bombers)
            {
                if (taken.Contains(u)) continue; int c = BelongsTo(u); bool means = c >= 0 && Means(c, s.Id, old, low);
                if (_bombsGone.TryGetValue(u, out var gone))
                {
                    // its torpedoes are on their way, until they land or an escort has shot them down: the wave strikes only when a pair has hit. By the clock alone "Five bombers strike your Mandate" stood over "Your Writs shot down 12 of 12 torpedoes."
                    if (gone.At != s.Id) continue; float now = _view.Tick * SpaceLog.Tenth, flies = StrikesIn - (_view.Tick - gone.Tick) * SpaceLog.Tenth; if (flies < -StrikesIn * 2) continue; var left = _log.WingShots.Where(q => q.End != SpaceLog.End.Gone && gone.Pairs.Contains(q.N)).ToArray(); if (old?.Who.Contains(u) == true && left.Any(q => q.Lands <= now && q.Shells.Any(h => h.Hit))) struck = true; if (!left.Any(q => q.Lands > now)) continue;
                    coming.Add(u); taken.Add(u); secs = Math.Min(secs, Math.Max(0.1f, flies)); continue;
                }
                if (outside.TryGetValue(u, out var m))
                {
                    var off = it - Place(m); float far = off.Length(), since = (_view.Tick - _deck1[u].Since) * SpaceLog.Tenth; if (far > _screen.BombsNearM || !(means && since * 10 <= RunsIn || Heads < Straight(s, m) && !low.Any(o => o != s && Straight(o, m) > Straight(s, m)))) continue;
                    coming.Add(u); taken.Add(u); secs = Math.Min(secs, Math.Max(DeckToHit - since, Math.Max(0, far - LetsGoM) / _log.Units[u].TopSpeed + AimsS));
                }
                else if (means && Place(_view.Ship(c).Motion).DistanceTo(it) <= _screen.BombsNearM) { waiting++; who.Add(u); from.Add(c); taken.Add(u); }
            }
            if (coming.Count + waiting >= _screen.BombsLeast || old != null && coming.Count > 0) { int came = coming.Count == 0 ? -1 : old is { Came: >= 0 } ? old.Came : _view.Tick; bool go = came >= 0 && (old is { Go: true } || coming.Count >= waiting || _view.Tick - came >= 10); if (go) { var set = coming.Concat(old is { Go: true } ? old.Who.Where(bombers.Contains) : []).ToHashSet(); var decks = set.Select(BelongsTo).ToHashSet(); who.RemoveWhere(u => !decks.Contains(BelongsTo(u))); who.UnionWith(set); } else who.UnionWith(coming); _bombs.Add(new(s.Id, waiting, [.. coming], [.. from.Order()], coming.Count == 0 ? 0 : secs) { Came = came, Go = go, Who = who, Strikes = go && struck, Bare = s.Shield * 100 <= s.Class.ShieldMilli * (old is { Bare: true } ? 25 : BombsBare) }); }
        }
        if (_bombs.Count > 1 && !_bombs[0].Go && _bombs.FindIndex(b => b.Go) is > 0 and var first) { var b = _bombs[first]; _bombs.RemoveAt(first); _bombs.Insert(0, b); } // the line is about those that come, not about a dearer ship for which they only wait
        float Straight(Rules.ShipView s, Rules.Motion m) => (Place(s.Motion) - Place(m)).Normalized().Dot(SpaceLog.Place(m.VX, m.VY).Normalized());
    }
    /// <summary>This carrier, which he sees, has fired at the ship just now; or it did before and has turned to no other one since.</summary>
    bool Means(int carrier, int ship, BombWave old, Rules.ShipView[] low)
    {
        bool aims(int at) => _aimsAt.TryGetValue((carrier, at), out int tick) && _view.Tick - tick <= AimsFor; return _view.Ship(carrier) != null && (aims(ship) || old?.From.Contains(carrier) == true && !low.Any(o => o.Id != ship && aims(o.Id)));
    }

    string _bombSays; int _bombFor = -1; bool _bombCame; double _bombAnew = -99; /* when it was written anew, in seconds of the wall clock: it blinks three times then */ float _bombSeen = -99; const float BombLineStays = 1.5f; // the line of news that stands for the wave, whom it is about, and whether it has said already that they come
    /// <summary>In every picture: one red line, for the ship that is worth most, as long as they wait or come. It is written once and kept up to date, and once more when they set out.</summary>
    void TellBombs()
    {
        CountBombs(); int at = _bombSays == null ? -1 : _news.FindIndex(n => n.Text == _bombSays); if (_bombs.Count == 0 || Opening) { if (at >= 0 && !Opening && _clock >= _bombSeen && _clock - _bombSeen <= BombLineStays) return; if (at >= 0) _news.RemoveAt(at); /* also under the pointer: after the click on its button the hand rests there, and "5 s." stood still for half a minute */ _bombSays = null; _bombFor = -1; return; } _bombSeen = _clock; // over: the line goes with it, after a moment, for a wave can be gone for half a second and come back. It was let go of here without being taken away, and "Two bombers go for your Injunction. 7 s." stood for seven seconds more
        var w = _bombs[0]; string says = BombWords(w); bool comes = w.Go, anew = w.Ship != _bombFor || comes && !_bombCame; if (at >= 0) _news[at] = (w.Ship, says, _clock, true); else if (anew) { _bombSays = says; Put(w.Ship, says, true); } if (anew) _bombAnew = _real; _bombSays = says; _bombFor = w.Ship; _bombCame = comes;
        StopForBombs(w);
    }
    /// <summary>"Nine bombers wait for your Edict's shield." and "Four bombers go for your Edict. 12 s."; those still aboard stand over their carrier</summary>
    string BombWords(BombWave w) => !w.Go ? w.Bare ? $"{Capital(Many(w.Who.Count))} bombers are ready to strike your {Which(w.Ship)}." : $"{Capital(Many(w.Who.Count))} bombers wait for your {Which(w.Ship)}'s shield." : w.Strikes ? $"{Capital(Many(w.Who.Count))} {(w.Who.Count == 1 ? "bomber strikes" : "bombers strike")} your {Which(w.Ship)}." : $"{Capital(Many(w.Who.Count))} {(w.Who.Count == 1 ? "bomber goes" : "bombers go")} for your {Which(w.Ship)}. {Math.Max(1, Mathf.CeilToInt(w.Secs))} s.";
    /// <summary>The ink of that line: a brighter red than elsewhere, for the white news beside it outshone it, and three blinks when it is new.</summary>
    Color BombInk => _real - _bombAnew is >= 0 and < 1.5 and var s && s % 0.5 >= 0.25 ? Bright : Alarm; static readonly Color Alarm = new("ff9a90");
    static string Many(int n) => n switch { 9 => "nine", 10 => "ten", 11 => "eleven", 12 => "twelve", _ => Said(n) };
    /// <summary>The same in the ship's row.</summary>
    string BombRow(int ship) => _bombs.FirstOrDefault(b => b.Ship == ship) is not { } w ? null : !w.Go ? w.Bare ? $"{w.Who.Count} bombers ready to strike it" : $"{w.Who.Count} bombers wait for its shield" : w.Strikes ? $"{w.Who.Count} {(w.Who.Count == 1 ? "bomber strikes" : "bombers strike")} it" : $"{w.Who.Count} {(w.Who.Count == 1 ? "bomber comes" : "bombers come")}: {Math.Max(1, Mathf.CeilToInt(w.Secs))} s";
    /// <summary>The line about the wave stands already: "bombers near" and "bombers on it" would say the same once more.</summary>
    bool BombsTold(int ship) => _bombSays != null && _bombFor == ship;

    readonly HashSet<int> _pairs = new(); float _lastPair; const float WaveOver = 4.5f; const int WaveLeast = 4; // the pairs of torpedoes let go at his ships since the last word about them, and when the last one was; seconds after it until all of them have struck or fallen; pairs that are worth a line
    /// <summary>"Your Writs shot down 12 of 18 torpedoes." when a wave is over: what close-in guns are worth, as it was in this battle, and no advice (the Admiral, 27 December, 18:12): counted on 48 battles they took the torpedoes' share of the dearest ship from 34 to 16 of 100 when all of them shot (69-the-big-night/records/torpedo-warning.txt); now only who escorts it does. rule: m7-space-battle §14.19 (7)</summary>
    void TellSaved()
    {
        if (_pairs.Count == 0 || Over) return; TellAlone(); if (_clock - _lastPair < WaveOver) return; var by = _log.PairShots.Where(s => s.Down && s.Ship >= 0 && _pairs.Contains(s.N)).Select(s => s.Ship).ToArray(); int all = _pairs.Count; _pairs.Clear(); if (Watching || by.Length == 0 || all < WaveLeast) return;
        var who = by.Distinct().ToArray(); var classes = who.Select(i => _log.Ships[i].Class).Distinct().ToArray(); Put(who.Length == 1 ? who[0] : -1, $"Your {(who.Length == 1 ? Which(who[0]) : classes.Length == 1 ? classes[0] + "s" : "ships")} shot down {by.Length * 2} of {all * 2} torpedoes.", false);
    }

    /// <summary>Only who escorts a ship shoots at the torpedoes that fly at it, and every ship at those that fly at itself. rule: m7-space-battle §14.19 (7)</summary>
    bool OnlyGuards => _view.Data.Params.CiwsAtTorpedoes;
    /// <summary>The word at the order: somebody who is chosen would shoot torpedoes down for that ship.</summary>
    bool ShieldsIt(int ship) => OnlyGuards && !_view.Data[_log.Ships[ship].Class].Small && _chosen.Any(i => i != ship && _view.Ship(i) is { } s && CiwsWorks(s));
    /// <summary>As he has ordered it, also while the clock stands: until the next tick the view does not know it.</summary>
    bool Escorts(Rules.ShipView s, int ship) => s.Id != ship && ShootsPairs(s) && OrderOf(s.Id) is { Kind: Rules.SpaceOrderKind.Escort } o && o.Target == ship;
    /// <summary>It has close-in guns that work, and does not hold its fire. A big one with such guns shoots them down for its ward as well.</summary>
    bool ShootsPairs(Rules.ShipView s) => BehaviourOf(s) != Rules.SpaceBehaviour.Passive && CiwsWorks(s); static bool CiwsWorks(Rules.ShipView s) => s.Guns.Any(g => g.Gun == Rules.GunKind.Ciws && g.ShellsLeft > 0); int _bombersLeft; float _bombersAt = -1000; const float BetweenWaves = 20; // seconds: so long they are about although none of them carries a torpedo just now
    /// <summary>For the list: what this escort does as long as their bombers are about.</summary>
    bool StopsPairs(Rules.ShipView s, int ship) => OnlyGuards && (_bombersLeft > 0 || _clock - _bombersAt < BetweenWaves) && !_view.Data[_log.Ships[ship].Class].Small && Escorts(s, ship);
    readonly HashSet<int> _escorted = new(); bool _toldBare; int _bareSince = -1; const int BareFor = 10; // big ones that somebody has escorted in this battle; ticks
    /// <summary>"Nobody escorts your Decree II now: torpedoes get through." The first order for everybody, and the moment in which a big enemy's shield is down, end the escort without a word (the critic of 27 December). Once in a battle, when a carrier with loaded bombers is in sight and he still has a small ship that could.</summary>
    void TellBare(int[] bombers)
    {
        _bombersLeft = bombers.Length; if (_bombersLeft > 0) _bombersAt = _clock; if (!OnlyGuards) return; var own = Own().ToArray(); var bare = new List<Rules.ShipView>(); foreach (var s in own) if (!s.Class.Small) { if (own.Any(e => Escorts(e, s.Id))) _escorted.Add(s.Id); else if (_escorted.Contains(s.Id) && !Retreats(s.Id)) bare.Add(s); }
        if (_toldBare || bare.Count == 0 || !own.Any(e => e.Class.Small && CiwsWorks(e) && !Retreats(e.Id)) || !bombers.Any(u => BelongsTo(u) is >= 0 and var c && _view.Ship(c) != null)) { _bareSince = -1; return; }
        if (_bareSince < 0) _bareSince = _view.Tick; if (_view.Tick - _bareSince < BareFor) return; _toldBare = true; int ship = bare.OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).First().Id; Put(ship, $"Nobody escorts your {Which(ship)} now: torpedoes get through.", false);
    }

    bool _toldAlone; const int PairsHome = 2; /// <summary>Once in a battle, as soon as two pairs have struck a big ship that nobody escorts, while he has a small ship that could: whoever does not know the rule finds it out here (the Admiral, 27 December, 21:46). Not when the wave is over: by then the Mandate of the check was gone, and the line never came. Also over a ship that it cost: he has others.</summary>
    void TellAlone()
    {
        if (_toldAlone || Watching || !OnlyGuards) return; var struck = _log.WingShots.Where(s => s.Gun == SpaceLog.Gun.Torpedo && s.Lands <= _clock && _pairs.Contains(s.N) && Yours(s.At) && !_view.Data[_log.Ships[s.At].Class].Small && s.Shells.Any(q => q.Hit) && _log.PairShots.All(p => p.N != s.N || !p.Down)).GroupBy(s => s.At).Where(g => g.Count() >= PairsHome).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).ToArray();
        foreach (int ship in struck)
        {
            if (_view.Ships.Any(s => s.Side == Side && Escorts(s, ship))) continue; var there = _s.Ships[ship].Node.Position; var could = Own().Where(s => s.Class.Small && s.Id != ship && CiwsWorks(s) && !Retreats(s.Id)).OrderBy(s => Place(s.Motion).DistanceTo(there)).ThenBy(s => s.Id).FirstOrDefault(); if (could == null) continue;
            _toldAlone = true; string cls = could.Class.Name, a = $"{("AEIOU".Contains(cls[0]) ? "An" : "A")} {cls}"; bool gone = _view.Ship(ship) == null;
            // over a ship that is gone "a Writ that escorts it shoots them down" sent him to a wreck: then it is about the next big one that he has, and without one it is what it would have been
            var next = !gone ? null : Own().Where(s => !s.Class.Small && !Retreats(s.Id)).OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).FirstOrDefault();
            Put(gone ? next?.Id ?? -1 : ship, !gone ? $"Torpedoes hit your {Which(ship)}. {a} that escorts it shoots them down." : next != null ? $"Torpedoes hit your {Which(ship)}, and nobody escorted it. {a} that escorts your {Which(next.Id)} shoots them down." : $"Torpedoes hit your {Which(ship)}, and nobody escorted it. {a} beside it would have shot at them.", true); return;
        }
    }

    // ---- one click that answers the line (order 201; the Admiral, 29 December, 03:06)

    int[] _guards = []; int _guardsFor = -1, _guardRows; Rect2 _guardBox; const int GuardsMost = 2; /* one takes 66 of 100 pairs down, two take 79 (records/bombers-225) */ const int GuardsApart = 45; /* degrees between the two */ const float GuardsWithin = 60; // seconds of flight: who is farther off comes too late
    bool Guarding(int ship, int whom) => OrderOf(ship) is { Kind: Rules.SpaceOrderKind.Escort } o && o.Target == whom;
    /// <summary>
    /// The nearest small ships that could go and escort it: two of them with those that do already. They fly, their close-in guns work, they are there within a minute. Not the ship the battle is about nor whoever escorts that one, not whoever leaves or lies in its dock, and nobody who shoots them down
    /// for another big ship. Whom he has sent to a place goes last.
    /// </summary>
    int[] CouldGuard(int ship)
    {
        if (!OnlyGuards || Watching || Over || _view.Ship(ship) == null || Retreats(ship)) return []; int there = Own().Count(s => Escorts(s, ship)); if (there >= GuardsMost) return [];
        return [.. Own().Where(s => s.Id != ship && s.Class.Small && CiwsWorks(s) && (s.State & 4) == 0 && s.HeldBy == null && !Retreats(s.Id) && !Docked(s.Id) && !About(s.Id) && !Escorts(s, ship) && !Busy(OrderOf(s.Id)) && Secs(s) <= GuardsWithin)
            .OrderBy(s => OrderOf(s.Id)?.Kind == Rules.SpaceOrderKind.Move).ThenBy(Secs).ThenBy(s => s.Id).Take(GuardsMost - there).Select(s => s.Id)];
        bool About(int i) => Duty != null && OnGuard && Duty.Ships.Contains(i); bool Busy(Rules.SpaceOrder o) => o is { Kind: Rules.SpaceOrderKind.Escort } && o.Target != ship && (About(o.Target) || _view.Ship(o.Target) is { Class.Small: false });
        float Secs(Rules.ShipView s) => Math.Max(0, Apart(s.Id, ship) - _view.Data.Params.CiwsAtTorpedoM) / _log.Units[s.Id].TopSpeed;
    }
    /// <summary>In every picture: who would go, and the line above all the others while there is a button on it, so that it does not slide away from the hand when an older one goes. Its rows never get fewer while it is about the same ship.</summary>
    void LayGuards()
    {
        int at = _bombSays == null || _bombs.Count == 0 ? -1 : _news.FindIndex(n => n.Text == _bombSays); _guards = at < 0 ? [] : CouldGuard(_bombFor); if (_guards.Length == 0) { _guardsFor = -1; return; }
        if (_guardsFor != _bombFor) { _guardsFor = _bombFor; _guardRows = LinesOf(BombWords(_bombs[0] with { Go = true, Strikes = false, Secs = 10 })).Count(); } _guardRows = Math.Max(_guardRows, LinesOf(_bombSays).Count()); var line = _news[at]; _news.RemoveAt(at); _news.Insert(0, line);
    }
    /// <summary>
    /// Between the line and its button, always one row: why nobody shoots those torpedoes down. "2 Writs are near, but escort nobody.": a Writ that sees them fly past and does not fire has to say why (the Admiral, 29 December, 03:39).
    /// </summary>
    string GuardWhy()
    {
        int[] near = [.. _guards.Where(i => Apart(i, _guardsFor) <= _view.Data.Params.CiwsAtTorpedoM && OrderOf(i)?.Kind != Rules.SpaceOrderKind.Escort)]; string[] of = [.. near.Select(i => _log.Ships[i].Class).Distinct()];
        if (Own().Any(s => Guarding(s.Id, _guardsFor) && CiwsWorks(s) && BehaviourOf(s) == Rules.SpaceBehaviour.Passive)) return "Its escort holds its fire."; if (near.Length == 1) return $"{("AEIOU".Contains(of[0][0]) ? "An" : "A")} {of[0]} is near, but escorts nobody."; if (near.Length > 1) return $"{near.Length} {(of.Length == 1 ? of[0] + "s" : "small ships")} are near, but escort nobody.";
        return Own().Any(s => Escorts(s, _guardsFor)) ? "Only one ship shoots their torpedoes down." : Own().Any(s => Guarding(s.Id, _guardsFor)) ? "Its escort has no guns against torpedoes." : "Nobody escorts it.";
    }
    /// <summary>"Send 2 Writs to escort the Mandate": the name too, for the line can go over to another ship under the hand</summary>
    string GuardWords()
    {
        string who = string.Join(" and ", _guards.Select(i => _log.Ships[i].Class).GroupBy(c => c).Select(g => g.Count() > 1 ? $"{g.Count()} {g.Key}s" : $"{("AEIOU".Contains(g.Key[0]) ? "an" : "a")} {g.Key}")), says = $"Send {who} to escort the {Which(_guardsFor)}"; return SpacePane.Wide(says) <= NewsWide ? says : $"Send {_guards.Length} ships to escort the {Which(_guardsFor)}";
    }
    /// <summary>The button: they go to the side of it that the bombers come from, the second one beside it; on the far side a Writ hardly stops anything (T684). Whoever holds its fire is told to shoot.</summary>
    void SendGuards()
    {
        var go = _guards; int ship = _guardsFor; if (go.Length == 0 || _bombs.FirstOrDefault(b => b.Ship == ship) is not { } w || _view.Ship(ship) is not { } it) return; var there = Place(it.Motion);
        var from = _view.Fighters.Where(f => w.Coming.Contains(f.Id) && f.Motion != null).Select(f => f.Motion.Value).Concat(w.From.Where(c => _view.Ship(c) != null).Select(c => _view.Ship(c).Motion)).OrderBy(m => Place(m).DistanceTo(there)).Cast<Rules.Motion?>().FirstOrDefault(); int side = from is { } m1 ? SideOf(ship, m1) : 0;
        var taken = Own().Where(s => Escorts(s, ship)).Select(s => OrderOf(s.Id).Bearing).ToList(); var orders = new List<Rules.SpaceOrder>();
        foreach (int i in go)
        {
            int place = new[] { 0, 1, -1, 2 }.Select(k => Rules.SpaceMath.Wrap(side + (long)k * GuardsApart * Rules.SpaceMath.Degree)).First(p => taken.All(t => Math.Abs(Rules.SpaceMath.Delta(t, p)) >= (GuardsApart - 10) * Rules.SpaceMath.Degree)); taken.Add(place);
            if (BehaviourOf(_view.Ship(i)) == Rules.SpaceBehaviour.Passive) orders.Add(Rules.SpaceOrder.Behave(i, Rules.SpaceBehaviour.Defensive)); orders.Add(Rules.SpaceOrder.Escort(i, ship, place));
        }
        Give([.. orders]); _guards = [];
    }
    readonly Dictionary<string, (Rect2 Box, int For, float At)> _laid = new(); const float TooFresh = 0.35f;
    /// <summary>A button on a line of news that has just come, has moved or is about another ship now takes no click: it was meant for what stood there before. "Fire" can lie where the other one was a moment ago, and a double click would have woken everybody who hides.</summary>
    void NoteButton(string name, Rect2 box, int of) { if (!box.HasArea()) _laid.Remove(name); else if (!_laid.TryGetValue(name, out var was) || was.Box.Position != box.Position || was.For != of) _laid[name] = (box, of, _real); }
    bool JustLaid(string name) => _laid.TryGetValue(name, out var l) && _real - l.At < TooFresh;
    /// <summary>For the checks: who would go now.</summary>
    public IReadOnlyList<int> WouldEscort => _guards; public string WhyBare => _guards.Length == 0 ? "" : GuardWhy(); public string ButtonSays => _guards.Length == 0 ? "" : GuardWords();

    string _bombStop = "";
    /// <summary>
    /// OFF (BombsStops 0; the Admiral, 27 December, 13:33): nothing that the player can do then helps, neither Writs beside the ship nor his own fighters nor flying away (Rules lead, 13:29, reports/rules.md), and a stop that asks a question without an answer is worse than none. It stays off now that CIWS shoots at torpedoes (order 201; the Admiral, 18:12): a Writ on the right side saves a ship that stands alone, but in 48 whole battles it made no difference where he put them; they are near enough by themselves.
    /// Once in a battle, the first time, for the ship that is worth most; it is one of the three stops, and it comes before the one for a dying ship. Counted on 24 battles of What the Hand Left and Thunderheads, Normal against Normal: it speaks in 22 of them, in all 22 the
    /// torpedoes struck within a minute, half of the time within 13 s, and took 14 to 77 of 100 of the hull, 45 in the middle (69-the-big-night/records/torpedo-warning.txt).
    /// </summary>
    void StopForBombs(BombWave w)
    {
        if (BombStops >= (StopsForBombs == true ? 1 : _screen.BombsStops) || !_stopsBombs || !(StopsForBombs ?? ByHand <= 0) || Watching || Over || Opening || !_begun || !_ready || _host.Paused || _dyingStops >= _screen.DyingStops || Retreats(w.Ship)) return;
        if (_meets >= 0 || _clock - _sightStop < NotJustNow || _dyingStops > 0 && _clock - _dyingAt < NotSoSoon || _left || _right || MenuUp || HalfOrder && _real - _halfAt < 3) return; // it has just stopped or is about to, or a hand is in the middle of an order
        BombStops++; BombStopFor = w.Ship; _dyingStops++; _dyingAt = _clock; _dyingSince = _stoppedAt = _real; _host.Paused = true; _stopFor = _bombStop = BombWords(w) + " "; _wasChosen ??= [.. _chosen]; _askedFor = [w.Ship]; Choose([w.Ship]); ShowBombs(w);
    }
    /// <summary>The second line under the clock while it stands for a wave: what it does, as counted. What helps against it stands here as soon as somebody has counted that it does.</summary>
    string BombHelps() => _bombStop == "" || _stopFor != _bombStop ? "" : _screen.BombsTakePercent == 0 ? "" : $"Such a wave takes {OutOf100(_screen.BombsTakePercent)} of a ship's hull.";
    /// <summary>The view takes in the ship and those the bombers wait on, as wide as it is or wider; when that is too much, the nearest of them.</summary>
    void ShowBombs(BombWave w)
    {
        _panels = true; var from = (_eye.Look, _eye.Across); float most = Math.Min(Math.Max(_screen.CameraWidest, from.Across), _eye.Whole.Across); var on = w.From.Where(c => _view.Ship(c) != null).OrderBy(c => Apart(c, w.Ship)).ToArray(); (Vector3 Look, float Across)? to = null;
        for (int n = on.Length; n >= 0 && to == null; n--) to = Meeting([w.Ship, .. on[..n]], from, most); _panels = false; _restsAt = _mouse; _goal = null; _width = 0; if (to is { } there && (there.Look != _eye.Look || there.Across != _eye.Across)) _eye.Go(look: there.Look, across: there.Across);
    }

    // ---------------------------------------------------------------- on the field

    static readonly Vector2[] Loaded = [new(8, 0), new(3, 1.6f), new(-1.5f, 6.5f), new(-4, 6.5f), new(-2.5f, 1.6f), new(-6, 2.6f), new(-5, 0), new(-6, -2.6f), new(-2.5f, -1.6f), new(-4, -6.5f), new(-1.5f, -6.5f), new(3, -1.6f)]; // a bomber from above: the broad mark of one that flies, standing upright in a row, looked like the hearts of an old platform game
    readonly List<Vector2> _bombDots = new(), _bombFirst = new(); const float BombDash = 5, BombGap = 6, BombFlock = 90; // points
    /// <summary>For the check: how many bombers carried a mark in the last picture, and how many thin lines were drawn.</summary>
    public (int Marks, int Lines) BombMarks { get; private set; }
    /// <summary>Each bomber that means one of his ships carries a mark, those aboard as a row over their carrier, and a thin broken line shows whom they mean; it runs when they come. Nothing of it lies on a panel.</summary>
    void DrawBombs(Overlay on)
    {
        int marks = 0, lines = 0; foreach (var w in _bombs)
        {
            if (_s.Ships[w.Ship] is not { } ship) continue; Vector2 goal = Screen(ship.Flight.Place(_clock)); float stop = Rim1(w.Ship); var flying = _s.Wing.All.Where(q => w.Coming.Contains(q.Id) && q.Flies(_clock)).Select(q => Screen(q.Way(_clock))).ToArray();
            foreach (var at in flying) if (OnField(at)) { on.DrawArc(at, 11, 0, Mathf.Tau, 24, new Color(Red, 0.95f), 1, true); marks++; }
            _bombFirst.Clear(); foreach (var at in flying.OrderBy(p => p.DistanceSquaredTo(goal))) if (_bombFirst.All(f => f.DistanceTo(at) > BombFlock)) { _bombFirst.Add(at); Dashes(on, at, goal, 14, stop, 0.95f, true); lines++; } // one line for those that fly close together, from the first of them
            foreach (int c in w.From)
            {
                if (_view.Ship(c) == null) continue; int n = Enumerable.Range(_log.Ships.Length, _log.Crafts.Length).Count(u => !_log.Units[u].Hand && BelongsTo(u) == c && StillLoaded(u)); if (n == 0) continue; Vector2 at = Screen(_s.Ships[c].Flight.Place(_clock)); float rim = Rim1(c); Dashes(on, at, goal, rim, stop, 0.6f, false); lines++;
                var nose = Vector2.Up; var row = at + new Vector2(-(n - 1) * 8, -rim - 12); if (!OnField(row)) continue; on.DrawRect(new Rect2(row.X - 9, row.Y - 10, (n - 1) * 16 + 18, 18), new Color(Look.Bg, 0.6f)); for (int i = 0; i < n; i++) { var form = Loaded.Select(p => row + new Vector2(i * 16, 0) + nose * p.X + nose.Orthogonal() * p.Y).ToArray(); on.DrawColoredPolygon(form, Red); marks++; }
            }
        }
        BombMarks = (marks, lines);
    }
    bool StillLoaded(int u) => _view.Data[_log.Units[u].Class].Fighter is { Torpedoes: > 0 } && !_log.Downs.Any(d => d.Unit == u) && !_bombsGone.ContainsKey(u) && !_view.Fighters.Any(f => f.Id == u && f.Motion != null);
    /// <summary>Half the length of its hull on the screen.</summary>
    float Rim1(int ship) => Math.Max(16, _log.Ships[ship].Length * 0.5f / Pixel());
    bool OnField(Vector2 p) => GetViewportRect().HasPoint(p) && !_panes.Any(q => q.Holds && q.On && q.Box.HasPoint(p));
    void Dashes(Overlay on, Vector2 from, Vector2 to, float leaves, float stops, float strong, bool runs)
    {
        float far = from.DistanceTo(to); if (far < leaves + stops + 10) return; var way = (to - from) / far; _bombDots.Clear(); float step = BombDash + BombGap; for (float d = leaves + (runs ? _real * 40 % step : 0); d + BombDash < far - stops; d += step) { var a = from + way * d; if (OnField(a)) { _bombDots.Add(a); _bombDots.Add(a + way * BombDash); } }
        if (_bombDots.Count > 0) on.DrawMultiline(_bombDots.ToArray(), new Color(Red, strong), 1);
    }
}
