using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The ship he has to bring home (White Lie, The Convoy) or that lies in the dock while he guards it: when it can be gone, and that somebody shoots at it.
// The Admiral, 28 December 23:37 (order 223): a Dodger shot at the Bond for sixteen seconds and nothing said so; and four minutes long "can jump in", then "can jump NOW", and then half a minute more.
public partial class SpaceCommand
{
    // ---------------------------------------------------------------- when it is gone

    readonly Dictionary<int, (int Tick, float Takes)> _guess = new(); const int LooksAgain = 10; // ticks: the guess is made once a second
    /// <summary>
    /// When this ship of his has jumped: at that second of the battle, and so many seconds after R. Before he presses R by the way it would fly (<see cref="SpaceHost.GoneAt"/>), its drive that is still cold, and the count at the edge; until that way is found by a guess straight to the edge.
    /// Who is on the way already: the rules' own forecast for it. NaN: nobody can say (its way is not laid out yet). rule: m7-space-battle §19.4, §31.7
    /// </summary>
    (float At, float Later) GoneAt(int ship)
    {
        if (Retreats(ship)) return Goes(ship) is { } goes ? (_clock + goes.Seconds, goes.Seconds) : (float.NaN, float.NaN); if (_host.GoneAt(ship) is var (at, asked)) return (at * SpaceLog.Tenth, (at - asked) * SpaceLog.Tenth);
        if (!_guess.TryGetValue(ship, out var known) || _view.Tick - known.Tick >= LooksAgain) _guess[ship] = known = (_view.Tick, Rules.WayOut.Takes(_view, ship)); return known.Takes < 0 ? (float.NaN, float.NaN) : (known.Tick * SpaceLog.Tenth + known.Takes, known.Takes);
    }
    /// <summary>The first moment at which anybody the fight is about can be gone: the drive is ready, and its count is over.</summary>
    float FirstJump => Duty.Ready * SpaceLog.Tenth + CountsFor;

    float _costs = float.NaN; const float CostsFor = 5; // since when waiting costs time; so many seconds it has to stay so: a ship that swings round in a fight had the words come and go
    /// <summary>What stands under the clock for whom he brings home. It counts to the moment in which the ship is gone, whatever it does until then; and as soon as waiting costs time it names the key: from then on the clock stands until he presses it.</summary>
    (string Text, Color Ink) BringsHome(string who)
    {
        int[] left = [.. Duty.Ships.Where(i => _view.Ship(i) != null)], can = [.. left.Where(i => _view.Ship(i).CannotLeave == null)]; if (left.Length == 0) return ("", Bright);
        if (can.Length == 0) return ($"{who} cannot jump: {(left.All(i => _view.Ship(i).CannotLeave == "jump") ? $"{(One ? "its jump drive is" : "their jump drives are")} broken" : $"{(One ? "its" : "their")} engines are dead")}", Orange);
        int[] stay = [.. can.Where(i => !Retreats(i))]; _host.ToBringHome = stay; var gone = can.Select(GoneAt).ToArray(); bool known = !gone.Any(g => float.IsNaN(g.At)); float at = known ? gone.Max(g => g.At) : 0, later = known ? gone.Max(g => g.Later) : 0; // the last one of a convoy
        bool all = stay.Length == Duty.Ships.Length && !One; string send = $"Choose {(all ? "the convoy" : string.Join(" and ", stay.Select(i => $"your {Which(i)}")))} and press R"; // who is still to be sent, and nobody who is gone or on the way
        if (!known) return stay.Length == 0 ? ($"{who} is on its way out", Bright) : _clock < FirstJump ? ($"{who} can jump in {Clocked(FirstJump - _clock)}", Bright) /* one of them was sent off a moment ago: that is no reason to call for the other one's key */ : (send, Amber); if (stay.Length == 0) return ($"{who} jumps in {Clocked(Math.Max(0, at - _clock))}", Bright); if (at - FirstJump < 0.5f) _costs = float.NaN; else if (float.IsNaN(_costs)) _costs = _clock; if (!(_clock - _costs >= CostsFor)) return ($"{who} can jump in {Clocked(Math.Max(0, FirstJump - _clock))}", Bright);
        // "can jump in 0:55" stood there and did not run down: who believes a clock waits for its end, and this one has none before he presses R. So here it is no clock but what the key brings (the critic, order 223)
        return ($"{send}: {(all || stay.Length == 1 ? "it jumps" : "they jump")} {Clocked(later)} later", Amber);
    }
    /// <summary>For the checks: in so many seconds this ship can be gone.</summary>
    public float GoneIn(int ship) => GoneAt(ship).At - _clock;

    // ---------------------------------------------------------------- somebody looks for it

    bool _soughtTold, _foundTold; /// <summary>For the checks: he was told that somebody looks for it, and that it is found.</summary>
    public bool SoughtTold => _soughtTold; public bool FoundTold => _foundTold;
    /// <summary>Once in a battle each: a small enemy flies along the edge and looks for the ship he has to bring home, and one sees it while nobody guards it. Else it is shot out there and he does not know why. rule: m7-space-battle §30.9</summary>
    void TellSought()
    {
        if (Duty == null || !OnGuard) return;
        if (!_foundTold && Rules.RimWatch.Found(_view, Side) is >= 0 and var it) { _foundTold = _soughtTold = true; Put(it, $"Your {Which(it)} is found: they see it, and no big ship of yours is near.", true); }
        if (!_soughtTold && Rules.RimWatch.LooksFor(_view, Side) is >= 0 and var by) { _soughtTold = true; Put(by, $"An enemy {Which(by)} flies along the edge: it looks for {Lowered(Listed(Duty.Ships.Where(i => _view.Ship(i) is { } s && (s.SeenBy >> 1 - Side & 1) == 0)))}.", true); /* one that they see already nobody has to look for */ }
    }

    // ---------------------------------------------------------------- somebody shoots at it

    readonly List<(int Tick, int Ship, int By, Rules.GunKind Gun, long Harm)> _atWard = new(); const int WardLasts = 30; // ticks: so long a hit counts as fire that goes on
    bool _wardAsked, _wardTold; string _wardWords = ""; /// <summary>For the checks: it has stopped because of that, and it has said that its shield holds.</summary>
    public bool WardStopped => _wardAsked; public bool WardTold => _wardTold;
    /// <summary>A hit on the ship the fight is about, by somebody who shoots at it: a shell that was meant for another ship and flew on is not that.</summary>
    void NoteWard(Rules.TurnLanded l, int by, Rules.GunKind gun, int meant)
    {
        if (Duty == null || !OnGuard || l.Hits <= 0 || meant != l.Target || !Duty.Ships.Contains(l.Target)) return; _atWard.RemoveAll(h => l.Tick - h.Tick > WardLasts); _atWard.Add((l.Tick, l.Target, by, gun, l.Shield + l.Hull));
    }
    /// <summary>Who shoots at this one now, whoever does the most harm first; -1: somebody out of sight.</summary>
    int[] OnWard(int ship, bool harm) => [.. _atWard.Where(h => h.Ship == ship && _view.Tick - h.Tick <= WardLasts && (!harm || h.Harm > 0)).GroupBy(h => _log.IsCraft(h.By) ? BelongsTo(h.By) : h.By).OrderByDescending(g => g.Sum(h => h.Harm)).ThenBy(g => g.Key).Select(g => g.Key)];
    /// <summary>"The Dodger fires at your Bond", "The Rake and a Grudge fire at ...", "The squadrons of the Rake strike ...", "Somebody out of sight fires at ...".</summary>
    string WardHit(int ship, int[] by)
    {
        string whom = $"your {Which(ship)}"; int[] seen = [.. by.Where(b => b >= 0)]; bool craft = _atWard.Where(h => h.Ship == ship && h.Harm > 0).ToArray() is { Length: > 0 } hits && hits.All(h => _log.IsCraft(h.By) || h.Gun == Rules.GunKind.Torpedo);
        return seen.Length == 0 ? _view.Ships.Any(f => f.Side != Side && _view.Ship(ship) is { } s && Apart(f, s) <= f.Class.LongReachMm / 1000f) ? $"{Capital(whom)} is under fire" /* whoever it was has come into sight since, and he looked for a fifth one that was not there (the critic) */ : $"Somebody out of sight fires at {whom}" : craft ? $"Squadrons of {Lowered(Listed(seen))} strike {whom}" : $"{Listed(seen)} {(seen.Length == 1 ? "fires" : "fire")} at {whom}";
    }
    /// <summary>
    /// Once in a battle: somebody shoots at the ship the fight is about and does it harm. The battle stops, that ship and whoever shoots are in the picture, and the line under the clock says who it is.
    /// CIWS on a shield does no harm however white its stream is (m7-space-battle §12): then a line of news says that it holds, and the one stop is kept for whoever hurts it.
    /// </summary>
    void StopForWard()
    {
        if (Duty == null || !OnGuard || Watching || Over || Opening || !_ready || _host.Paused || _atWard.Count == 0) return; int ship = _atWard.Where(h => _view.Tick - h.Tick <= WardLasts && _view.Ship(h.Ship) != null).GroupBy(h => h.Ship).OrderByDescending(g => g.Sum(h => h.Harm)).ThenBy(g => g.Key).Select(g => g.Key).DefaultIfEmpty(-1).First(); if (ship < 0) return; // of a convoy the one that is hurt most: the last dot of a CIWS stream on the other one hid it
        if (OnWard(ship, true) is not { Length: > 0 } by) { if (!_wardTold && !_wardAsked && OnWard(ship, false) is { Length: > 0 } white) { _wardTold = true; Put(ship, WardHit(ship, white) + (_view.Ship(ship).Shield > 0 && _atWard.All(h => h.Gun == Rules.GunKind.Ciws) ? ": only CIWS, its shield holds." : ": no harm done yet."), true); } return; }
        if (_wardAsked || !StopsAtContact || !_stopsSight || _left || _right || MenuUp || HalfOrder && _real - _halfAt < 3 || _meets >= 0 || _clock - _sightStop < (_view.Ship(ship).Shield > 0 ? NotJustNow : 1) /* without a shield every second counts */ || _dyingStops > 0 && _clock - _dyingAt < NotJustNow) return; // it has only just stopped, or a hand is in the middle of an order: as long as they go on shooting it comes a moment later
        _wardAsked = true; _sightStop = _clock; _stoppedAt = _real; _host.Paused = true; _stopFor = _wardWords = WardHit(ship, by) + ". "; int[] seen = [.. by.Where(b => b >= 0 && _view.Ship(b) != null)]; foreach (int b in seen) _closing[b] = -1; _restsAt = _mouse; _arrives = _real + SpaceEye.Takes * 0.8f;
        if (ShowWard(ship, seen) is { } to) _eye.Go(look: to.Look, across: to.Across); if (!Chased) _ours = !_eye.Follows; _goal = null; _width = 0;
    }
    /// <summary>It and whoever shoots at it, and as many of his other ships as there is room for, the nearest first.</summary>
    (Vector3 Look, float Across)? ShowWard(int ship, int[] by)
    {
        var at = _s.Ships[ship].Flight.Place(_clock); var own = Own().Where(s => s.Id != ship).Select(s => s.Id).OrderBy(i => _s.Ships[i].Flight.Place(_clock).DistanceTo(at)).ToArray(); var from = (_eye.Look, _eye.Across); var blocks = Blocks();
        foreach (int n in new[] { own.Length, own.Length / 2, 1, 0 }.Where(n => n <= own.Length).Distinct()) if (Frame([.. Circles([ship, .. by, .. own[..n]])], from, _screen.CameraWidestBig, blocks, LeastRoom) is { } to) return to; return Frame([.. Circles([ship, .. by])], from, _screen.CameraWidestBig, blocks);
    }
    /// <summary>Its row in the list while they shoot at it, chosen or not: nothing stood there but its name (White Lie as a stranger, 1:47).</summary>
    string WardRow(Rules.ShipView s) => Duty == null || !OnGuard || !IsAbout(s.Id) || OnWard(s.Id, false) is not { Length: > 0 } by ? null : by.FirstOrDefault(b => b >= 0, -1) is var who && who < 0 ? "Under fire" : $"Under fire: {_log.Ships[who].Class}{(OnWard(s.Id, true).Length == 0 ? ", no harm" : "")}";
}
