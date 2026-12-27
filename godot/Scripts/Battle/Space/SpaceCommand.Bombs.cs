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
    public sealed record BombWave(int Ship, int Waiting, int[] Coming, int[] From, float Secs) { public int All => Waiting + Coming.Length; }
    readonly List<BombWave> _bombs = new(); int _bombTick = -1; readonly Dictionary<(int By, int At), int> _aimsAt = new(); readonly Dictionary<int, int> _bombsGone = new(); // the last tick in which one ship fired at another; by squadron: when it let go of a torpedo
    const int AimsFor = 100, BombsBack = 500; const float Heads = 0.9f; // ticks: a carrier that has fired at a ship so lately means it; ticks: so long after its torpedoes a bomber has none, the way home and thirty seconds aboard; how straight at the ship it flies, the cosine
    /// <summary>For the checks: the waves the player is told about now, the dearest ship first; how often the battle has stopped for one; whom it stopped for.</summary>
    public IReadOnlyList<BombWave> BombWaves => _bombs; public int BombStops { get; private set; } public int BombStopFor { get; private set; } = -1; /// <summary>For the checks and the films, which know what comes: no such stop unless they ask for it.</summary>
    public bool? StopsForBombs; bool _stopsBombs = true;

    /// <summary>A shot was fired: whom each ship fires at, and which bomber has let go of its torpedoes.</summary>
    void NoteShot(Rules.TurnFired f) { if (f.Ship < 0 || _log.Units[f.Ship].Hand) return; if (_log.IsCraft(f.Ship)) { if (f.Gun == Rules.GunKind.Torpedo) _bombsGone[f.Ship] = _view.Tick; } else if (f.Target >= 0 && !_log.IsCraft(f.Target)) _aimsAt[(f.Ship, f.Target)] = _view.Tick; }

    /// <summary>After every tick: who waits for whose shield. A ship that has been told about stays in it until its shield is half back.</summary>
    void CountBombs()
    {
        if (_bombTick == _view.Tick) return; _bombTick = _view.Tick; var before = _bombs.ToArray(); _bombs.Clear(); if (Watching || Over || !_ready) return;
        var ready = Enumerable.Range(_log.Ships.Length, _log.Crafts.Length).Where(u => !_log.Units[u].Hand && _view.Data[_log.Units[u].Class].Fighter is { Torpedoes: > 0 } && !_log.Downs.Any(d => d.Unit == u) && _view.Tick - _bombsGone.GetValueOrDefault(u, -BombsBack) >= BombsBack).ToArray(); if (ready.Length < _screen.BombsLeast && before.Length == 0) return;
        var outside = new Dictionary<int, Rules.Motion>(); foreach (var f in _view.Fighters) if (f.Side != Side && f.Motion is { } m) outside[f.Id] = m; float near = _screen.BombsNearM;
        var low = Own().Where(s => !s.Class.Small && s.Class.ShieldMilli > 0 && s.Shield * 100 <= s.Class.ShieldMilli * (before.Any(b => b.Ship == s.Id) ? 50 : _screen.BombsShieldPercent)).OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).ToArray(); var taken = new HashSet<int>();
        foreach (var s in low)
        {
            Vector3 it = Place(s.Motion); var old = before.FirstOrDefault(b => b.Ship == s.Id); var coming = new List<int>(); var from = new HashSet<int>(); int waiting = 0; float secs = 0;
            foreach (int u in ready)
            {
                if (taken.Contains(u)) continue; int c = BelongsTo(u); if (outside.TryGetValue(u, out var m))
                {
                    var off = it - Place(m); float far = off.Length(), fast = m.Speed / 1000f; var flies = SpaceLog.Place(m.VX, m.VY); if (far > near || fast < 1) continue; float straight = off.Normalized().Dot(flies.Normalized()); if (straight < Heads || low.Any(o => o != s && !taken.Contains(u) && (Place(o.Motion) - Place(m)) is var other && other.Length() < near && other.Normalized().Dot(flies.Normalized()) > straight)) continue;
                    coming.Add(u); taken.Add(u); float t = far / (fast * 10); if (secs == 0 || t < secs) secs = t;
                }
                else if (c >= 0 && _view.Ship(c) is { } mother && Place(mother.Motion).DistanceTo(it) <= near && (_view.Tick - _aimsAt.GetValueOrDefault((c, s.Id), -9999) <= AimsFor || old?.From.Contains(c) == true && !low.Any(o => o != s && _view.Tick - _aimsAt.GetValueOrDefault((c, o.Id), -9999) <= AimsFor))) { waiting++; from.Add(c); taken.Add(u); }
            }
            if (coming.Count + waiting >= _screen.BombsLeast || old != null && coming.Count > 0) _bombs.Add(new(s.Id, waiting, [.. coming], [.. from.Order()], secs));
        }
    }

    string _bombSays; int _bombFor = -1; bool _bombCame; // the line of news that stands for the wave, whom it is about, and whether it has said already that they come
    /// <summary>In every picture: one red line, for the ship that is worth most, as long as they wait or come. It is written once and kept up to date, and once more when they set out.</summary>
    void TellBombs()
    {
        CountBombs(); int at = _bombSays == null ? -1 : _news.FindIndex(n => n.Text == _bombSays); if (_bombs.Count == 0 || Opening) { if (at >= 0 && _clock - _news[at].At > 1) _news.RemoveAt(at); _bombSays = null; _bombFor = -1; return; }
        var w = _bombs[0]; string says = BombWords(w); bool comes = w.Coming.Length > 0, anew = w.Ship != _bombFor || comes && !_bombCame; if (at >= 0) _news[at] = (w.Ship, says, _clock, true); else if (anew) { _bombSays = says; Put(w.Ship, says, true); } _bombSays = says; _bombFor = w.Ship; _bombCame = comes;
        StopForBombs(w);
    }
    /// <summary>"Nine bombers wait for your Edict's shield." and "Four bombers go for your Edict, five wait. 12 s."</summary>
    string BombWords(BombWave w) => w.Coming.Length == 0 ? $"{Capital(Said(w.Waiting))} bombers wait for your {Which(w.Ship)}'s shield." : $"{Capital(Said(w.Coming.Length))} {(w.Coming.Length == 1 ? "bomber goes" : "bombers go")} for your {Which(w.Ship)}{(w.Waiting > 0 ? $", {Said(w.Waiting)} {(w.Waiting == 1 ? "waits" : "wait")}" : "")}. {Math.Max(1, Mathf.CeilToInt(w.Secs))} s.";
    /// <summary>The same in the ship's row.</summary>
    string BombRow(int ship) => _bombs.FirstOrDefault(b => b.Ship == ship) is not { } w ? null : w.Coming.Length == 0 ? $"{w.Waiting} bombers wait for its shield" : $"{w.Coming.Length} {(w.Coming.Length == 1 ? "bomber comes" : "bombers come")}: {Math.Max(1, Mathf.CeilToInt(w.Secs))} s";
    /// <summary>The line about the wave stands already: "bombers near" and "bombers on it" would say the same once more.</summary>
    bool BombsTold(int ship) => _bombSays != null && _bombFor == ship;

    string _bombStop = "";
    /// <summary>
    /// Once in a battle, the first time, for the ship that is worth most; it is one of the three stops, and it comes before the one for a dying ship: here something can still be done (the Admiral, order 200). Counted on 24 battles of What the Hand Left and Thunderheads, Normal against Normal: it speaks in 22 of them, in all 22 the
    /// torpedoes struck within a minute, half of the time within 13 s, and took 14 to 77 of 100 of the hull, 45 in the middle (69-the-big-night/records/torpedo-warning.txt).
    /// </summary>
    void StopForBombs(BombWave w)
    {
        if (BombStops > 0 || !_stopsBombs || !(StopsForBombs ?? ByHand <= 0) || Watching || Over || Opening || !_begun || !_ready || _host.Paused || _dyingStops >= _screen.DyingStops || Retreats(w.Ship)) return;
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

    readonly List<Vector2> _bombDots = new(); const float BombDash = 5, BombGap = 6; // points
    /// <summary>For the check: how many bombers carried a mark in the last picture, and how many thin lines were drawn.</summary>
    public (int Marks, int Lines) BombMarks { get; private set; }
    /// <summary>Each bomber that means one of his ships carries a mark, those aboard as a row over their carrier, and a thin broken line shows whom they mean; it runs when they come. Nothing of it lies on a panel.</summary>
    void DrawBombs(Overlay on)
    {
        int marks = 0, lines = 0; foreach (var w in _bombs)
        {
            if (_s.Ships[w.Ship] is not { } ship) continue; Vector2 goal = Screen(ship.Flight.Place(_clock)); float stop = Rim1(w.Ship); var flying = _s.Wing.All.Where(q => w.Coming.Contains(q.Id) && q.Flies(_clock)).Select(q => Screen(q.Way(_clock))).ToArray();
            foreach (var at in flying) if (OnField(at)) { on.DrawArc(at, 11, 0, Mathf.Tau, 24, new Color(Red, 0.95f), 1, true); marks++; }
            if (flying.Length > 0) { var mid = flying.Aggregate(Vector2.Zero, (a, b) => a + b) / flying.Length; Dashes(on, mid, goal, 14, stop, 0.95f, true); lines++; }
            foreach (int c in w.From)
            {
                if (_view.Ship(c) == null) continue; int n = Enumerable.Range(_log.Ships.Length, _log.Crafts.Length).Count(u => !_log.Units[u].Hand && BelongsTo(u) == c && StillLoaded(u)); if (n == 0) continue; Vector2 at = Screen(_s.Ships[c].Flight.Place(_clock)); float rim = Rim1(c); Dashes(on, at, goal, rim, stop, 0.6f, false); lines++;
                var nose = Vector2.Up; var row = at + new Vector2(-(n - 1) * 7, -rim - 12); if (!OnField(row)) continue; on.DrawRect(new Rect2(row.X - 9, row.Y - 8, (n - 1) * 14 + 18, 16), new Color(Look.Bg, 0.6f)); for (int i = 0; i < n; i++) { var form = Broad.Select(p => row + new Vector2(i * 14, 0) + nose * p.X + nose.Orthogonal() * p.Y).ToArray(); on.DrawColoredPolygon(form, Red); marks++; }
            }
        }
        BombMarks = (marks, lines);
    }
    bool StillLoaded(int u) => _view.Data[_log.Units[u].Class].Fighter is { Torpedoes: > 0 } && !_log.Downs.Any(d => d.Unit == u) && _view.Tick - _bombsGone.GetValueOrDefault(u, -BombsBack) >= BombsBack && !_view.Fighters.Any(f => f.Id == u && f.Motion != null);
    /// <summary>Half the length of its hull on the screen.</summary>
    float Rim1(int ship) => Math.Max(16, _log.Ships[ship].Length * 0.5f / Pixel());
    bool OnField(Vector2 p) => GetViewportRect().HasPoint(p) && !_panes.Any(q => q.Holds && q.On && q.Box.HasPoint(p));
    void Dashes(Overlay on, Vector2 from, Vector2 to, float leaves, float stops, float strong, bool runs)
    {
        float far = from.DistanceTo(to); if (far < leaves + stops + 10) return; var way = (to - from) / far; _bombDots.Clear(); float step = BombDash + BombGap; for (float d = leaves + (runs ? _real * 40 % step : 0); d + BombDash < far - stops; d += step) { var a = from + way * d; if (OnField(a)) { _bombDots.Add(a); _bombDots.Add(a + way * BombDash); } }
        if (_bombDots.Count > 0) on.DrawMultiline(_bombDots.ToArray(), new Color(Red, strong), 1);
    }
}
