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
    public sealed record BombWave(int Ship, int Waiting, int[] Coming, int[] From, float Secs) { public int All => Waiting + Coming.Length; /* since when the first one is on its way, in ticks; and whether they go: from the first half of them on, or a second after the first, for they leave the deck one after the other, and "One bomber goes, seven wait" was no news */ public int Came { get; init; } = -1; public bool Go { get; init; } }
    readonly List<BombWave> _bombs = new(); int _bombTick = -1; readonly Dictionary<(int By, int At), int> _aimsAt = new(); readonly Dictionary<int, (int Tick, int At)> _bombsGone = new(); // the last tick in which one ship fired at another; by squadron: when it let go of its torpedoes, and at whom
    readonly Dictionary<int, (bool Out, int Since)> _deck1 = new(); /* by squadron: whether he sees it outside, and since when that is so */ const int AimsFor = 100, BombsBack = 300, RunsIn = 200; const float Heads = 0.9f, LetsGoM = 2600, StrikesIn = 3.5f, DeckToHit = 12, AimsS = 4.5f; // ticks: a carrier that has fired at a ship so lately means it; so long aboard and a bomber has torpedoes again; whoever is out longer than that and has not let go of them is on no run, unless it flies straight at the ship; the cosine for that; metres from the hull at which they let go in the middle, and seconds from there to the hit; and as counted over 104 runs in What the Hand Left and Thunderheads (records/torpedo-warning.txt): seconds from the deck to the hit, from however near (they fly out to aim), and what is added to the way to where they let go: right to 2 s in 64 of 100, to 3 s in 78
    /// <summary>For the checks: the waves the player is told about now, the dearest ship first; how often the battle has stopped for one; whom it stopped for.</summary>
    public IReadOnlyList<BombWave> BombWaves => _bombs; public int BombStops { get; private set; } public int BombStopFor { get; private set; } = -1; /// <summary>For the checks and the films, which know what comes: no such stop unless they ask for it.</summary>
    public bool? StopsForBombs; bool _stopsBombs = true;

    /// <summary>A shot was fired: whom each ship fires at, and which bomber has let go of its torpedoes.</summary>
    void NoteShot(Rules.TurnFired f) { if (f.Ship < 0 || _log.Units[f.Ship].Hand) return; if (_log.IsCraft(f.Ship)) { if (f.Gun == Rules.GunKind.Torpedo) _bombsGone[f.Ship] = (_view.Tick, f.Target); } else if (f.Target >= 0 && !_log.IsCraft(f.Target)) _aimsAt[(f.Ship, f.Target)] = _view.Tick; }

    /// <summary>After every tick: who waits for whose shield. A ship that has been told about stays in it until its shield is half back.</summary>
    void CountBombs()
    {
        if (_bombTick == _view.Tick) return; _bombTick = _view.Tick; var before = _bombs.ToArray(); _bombs.Clear(); if (Watching || Over || !_ready) return;
        var bombers = Enumerable.Range(_log.Ships.Length, _log.Crafts.Length).Where(u => !_log.Units[u].Hand && _view.Data[_log.Units[u].Class].Fighter is { Torpedoes: > 0 } && !_log.Downs.Any(d => d.Unit == u)).ToArray(); if (bombers.Length < _screen.BombsLeast && before.Length == 0) return;
        var outside = new Dictionary<int, Rules.Motion>(); foreach (var f in _view.Fighters) if (f.Side != Side && f.Motion is { } m) outside[f.Id] = m; var taken = new HashSet<int>();
        foreach (int u in bombers) { bool isOut = outside.ContainsKey(u); if (!_deck1.TryGetValue(u, out var deck) || deck.Out != isOut) _deck1[u] = deck = (isOut, _view.Tick); if (!isOut && _bombsGone.ContainsKey(u) && _view.Tick - deck.Since >= BombsBack) _bombsGone.Remove(u); }
        var low = Own().Where(s => !s.Class.Small && s.Class.ShieldMilli > 0 && s.Shield * 100 <= s.Class.ShieldMilli * (before.Any(b => b.Ship == s.Id) ? 50 : _screen.BombsShieldPercent)).OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).ToArray();
        foreach (var s in low)
        {
            Vector3 it = Place(s.Motion); var old = before.FirstOrDefault(b => b.Ship == s.Id); var coming = new List<int>(); var from = new HashSet<int>(); int waiting = 0; float secs = float.MaxValue;
            foreach (int u in bombers)
            {
                if (taken.Contains(u)) continue; int c = BelongsTo(u); bool means = c >= 0 && Means(c, s.Id, old, low);
                if (_bombsGone.TryGetValue(u, out var gone)) { float flies = StrikesIn - (_view.Tick - gone.Tick) * SpaceLog.Tenth; if (gone.At != s.Id || flies <= 0) continue; coming.Add(u); taken.Add(u); secs = Math.Min(secs, flies); continue; } // its torpedoes are on their way
                if (outside.TryGetValue(u, out var m))
                {
                    var off = it - Place(m); float far = off.Length(), since = (_view.Tick - _deck1[u].Since) * SpaceLog.Tenth; if (far > _screen.BombsNearM || !(means && since * 10 <= RunsIn || Heads < Straight(s, m) && !low.Any(o => o != s && Straight(o, m) > Straight(s, m)))) continue;
                    coming.Add(u); taken.Add(u); secs = Math.Min(secs, Math.Max(DeckToHit - since, Math.Max(0, far - LetsGoM) / _log.Units[u].TopSpeed + AimsS));
                }
                else if (means && Place(_view.Ship(c).Motion).DistanceTo(it) <= _screen.BombsNearM) { waiting++; from.Add(c); taken.Add(u); }
            }
            if (coming.Count + waiting >= _screen.BombsLeast || old != null && coming.Count > 0) { int came = coming.Count == 0 ? -1 : old is { Came: >= 0 } ? old.Came : _view.Tick; _bombs.Add(new(s.Id, waiting, [.. coming], [.. from.Order()], coming.Count == 0 ? 0 : secs) { Came = came, Go = came >= 0 && (coming.Count >= waiting || _view.Tick - came >= 10) }); }
        }
        float Straight(Rules.ShipView s, Rules.Motion m) => (Place(s.Motion) - Place(m)).Normalized().Dot(SpaceLog.Place(m.VX, m.VY).Normalized());
    }
    /// <summary>This carrier, which he sees, has fired at the ship just now; or it did before and has turned to no other one since.</summary>
    bool Means(int carrier, int ship, BombWave old, Rules.ShipView[] low)
    {
        bool aims(int at) => _aimsAt.TryGetValue((carrier, at), out int tick) && _view.Tick - tick <= AimsFor; return _view.Ship(carrier) != null && (aims(ship) || old?.From.Contains(carrier) == true && !low.Any(o => o.Id != ship && aims(o.Id)));
    }

    string _bombSays; int _bombFor = -1; bool _bombCame; // the line of news that stands for the wave, whom it is about, and whether it has said already that they come
    /// <summary>In every picture: one red line, for the ship that is worth most, as long as they wait or come. It is written once and kept up to date, and once more when they set out.</summary>
    void TellBombs()
    {
        CountBombs(); int at = _bombSays == null ? -1 : _news.FindIndex(n => n.Text == _bombSays); if (_bombs.Count == 0 || Opening) { if (at >= 0 && _clock - _news[at].At > 1) _news.RemoveAt(at); _bombSays = null; _bombFor = -1; return; }
        var w = _bombs[0]; string says = BombWords(w); bool comes = w.Go, anew = w.Ship != _bombFor || comes && !_bombCame; if (at >= 0) _news[at] = (w.Ship, says, _clock, true); else if (anew) { _bombSays = says; Put(w.Ship, says, true); } _bombSays = says; _bombFor = w.Ship; _bombCame = comes;
        StopForBombs(w);
    }
    /// <summary>"Nine bombers wait for your Edict's shield." and "Four bombers go for your Edict, five wait. 12 s."</summary>
    string BombWords(BombWave w) => !w.Go ? $"{Capital(Said(w.All))} bombers wait for your {Which(w.Ship)}'s shield." : $"{Capital(Said(w.Coming.Length))} {(w.Coming.Length == 1 ? "bomber goes" : "bombers go")} for your {Which(w.Ship)}{(w.Waiting > 0 ? $", {Said(w.Waiting)} {(w.Waiting == 1 ? "waits" : "wait")}" : "")}. {Math.Max(1, Mathf.CeilToInt(w.Secs))} s.";
    /// <summary>The same in the ship's row.</summary>
    string BombRow(int ship) => _bombs.FirstOrDefault(b => b.Ship == ship) is not { } w ? null : !w.Go ? $"{w.All} bombers wait for its shield" : $"{w.Coming.Length} {(w.Coming.Length == 1 ? "bomber comes" : "bombers come")}: {Math.Max(1, Mathf.CeilToInt(w.Secs))} s";
    /// <summary>The line about the wave stands already: "bombers near" and "bombers on it" would say the same once more.</summary>
    bool BombsTold(int ship) => _bombSays != null && _bombFor == ship;

    string _bombStop = "";
    /// <summary>
    /// OFF (BombsStops 0; the Admiral, 27 December, 13:33): nothing that the player can do then helps, neither Writs beside the ship nor his own fighters nor flying away (Rules lead, 13:29, reports/rules.md), and a stop that asks a question without an answer is worse than none. It comes when CIWS shoots at torpedoes (order 201).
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
                var nose = Vector2.Up; var row = at + new Vector2(-(n - 1) * 7, -rim - 12); if (!OnField(row)) continue; on.DrawRect(new Rect2(row.X - 9, row.Y - 8, (n - 1) * 14 + 18, 16), new Color(Look.Bg, 0.6f)); for (int i = 0; i < n; i++) { var form = Broad.Select(p => row + new Vector2(i * 14, 0) + nose * p.X + nose.Orthogonal() * p.Y).ToArray(); on.DrawColoredPolygon(form, Red); marks++; }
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
