using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// "Let them go" (order of 28 December, 18:27): when all that is left of theirs runs, one key or one click under the clock ends the battle there and then, with the ships he has left. It stands there as long as it is so: no stop, no window. Under it, if there is one, which of his ships can still destroy one of them: that is what he gives up with the key. rule: m7-space-battle §19.11
public partial class SpaceCommand
{
    /// <summary>Who of his can still destroy one that runs: one ship, or as few as it takes together, the one that does the most first.</summary>
    public sealed record Doers(int[] Ships, int Foe); float _runsAll = -1, _lookedAt = -1; Doers _stillGets; const float LetGoWide = 132, StaysSo = 2; // seconds that they all run before it stands there, so that it does not flash
    /// <summary>He may let them go, and it stands under the clock.</summary>
    public bool CanLetGo => _runsAll >= 0 && _clock - _runsAll >= StaysSo && !Watching && !Over && !Opening;
    /// <summary>In every picture: since when they all run, and twice a second who of his can still destroy one.</summary>
    void MindRunners()
    {
        if (!_view.MayLetGo || Watching || Over) { _runsAll = -1; _stillGets = null; return; } if (_runsAll < 0) _runsAll = _clock; if (!CanLetGo || _clock - _lookedAt is >= 0 and < 0.5f) return; _lookedAt = _clock;
        float Share(int ship, int foe) => _view.Ship(ship) is { } mine && Hunts(mine) && _view.Ship(foe) is { } its ? Gets(mine, its) / Enough(its) : 0; if (_stillGets is { } it && it.Ships.Sum(s => Share(s, it.Foe)) >= StillEnough) return;
        // the dearest one that he can have, not the easiest; and only when nobody can do it alone the fewest who can together. It was silent then, as if there were nothing to win (the Admiral, 29 December). Counted, those sent together: records/let-them-go-together.txt
        var all = _view.Ships.Where(f => f.Side != Side && f.Leaving).OrderByDescending(f => f.Class.Worth).Select(f => (Foe: f.Id, By: Own().Where(Hunts).Select(s => (s.Id, Share: Share(s.Id, f.Id))).Where(p => p.Share > 0).OrderByDescending(p => p.Share).ToArray())).Where(p => p.By.Sum(b => b.Share) >= 1).ToArray(); _stillGets = null;
        if (all.FirstOrDefault(p => p.By[0].Share >= 1) is { By: not null } alone) _stillGets = new([alone.By[0].Id], alone.Foe); else if (all.Length > 0) { int n = 0; float sum = 0; while (sum < 1) sum += all[0].By[n++].Share; _stillGets = new([.. all[0].By.Take(n).Select(b => b.Id)], all[0].Foe); }
    }
    /// <summary>It can still go after somebody: it does not run itself, it has guns, and it is not dying. "Your Decree II can still destroy the Wasp" stood over one with 9 of its hull left, and four pictures later it was gone (its own check, 28 December). Dying as the stop has it (SpaceCommand.Dying.cs).</summary>
    bool Hunts(Rules.ShipView s) => !Retreats(s.Id) && s.Guns.Any(g => g.Gun != Rules.GunKind.Ciws) && s.Hull * 100 >= s.Class.HullMilli * _screen.DyingPercent && !(s.Hull * 100 < s.Class.HullMilli * _screen.DyingBelowPercent && StillFor(s.Id) <= _screen.DyingSeconds);
    /// <summary>
    /// What this ship alone can still do to one that runs, before it has jumped: 1 = all of its shield and its hull, by the rules' own damage of its best side (<see cref="Rules.SpaceDamage.PerSecond"/>) in the seconds that it has it in reach. Counted, 28 December (records/let-them-go.txt).
    /// </summary>
    float Gets(Rules.ShipView s, Rules.ShipView foe)
    {
        if (Goes(foe.Id) is not { } going) return 0; float left = going.Kept ? _view.Data.Params.FieldOutrunTicks * SpaceLog.Tenth /* his own field or beam holds it: it cannot go as long as he hits it, and every hit begins these seconds anew. rule: m7-space-battle §21.8 */ : going.Seconds; if (float.IsNaN(left)) return 0; float takes = InReach(s, foe, left, false); if (float.IsNaN(takes) || takes >= left) return 0; var f = foe.Fighting;
        float Best(Rules.Fighting at) => Math.Max(0.001f, Broadsides.Max(a => Rules.SpaceDamage.PerSecond(_view.Data, s.Fighting, a, at))); return (left - takes) / ((foe.Shield > 0 ? foe.Shield / Best(f) : 0) + foe.Hull / Best(f with { Shield = 0 }));
    }
    static readonly Rules.GunArc[] Broadsides = [Rules.GunArc.Bow, Rules.GunArc.Port, Rules.GunArc.Starboard]; static float Enough(Rules.ShipView foe) => foe.Class.Small ? 2 : 1.2f; const float StillEnough = 0.67f; // from so much on it is said: small ones turn away and are missed more often; and it stays down to two thirds of that

    int Runners => _log.Ships.Count(s => !s.Hand /* the log's blue side is always his */ && !_away.Contains(s.Id) && !StillWaits(s.Id) && _log.Deaths.All(d => d.Ship != s.Id));
    /// <summary>For the check: where it stands, and what stands under it.</summary>
    public Rect2 LetGoBox => _balance.Named("letgo")?.Box ?? default; public Doers StillGets => CanLetGo ? _stillGets : null;
    public string LetGoWords => Runners == 1 ? "Let it go" : "Let them go"; public string StillSays => StillGets is not { } it ? "" : $"{it.Ships.Length switch { 1 => $"Your {Which(it.Ships[0])}", 2 => $"Together your {Which(it.Ships[0])} and {Which(it.Ships[1])}", var n => $"{Capital(Few(n))} of your ships together" }} can still destroy the {_log.Ships[it.Foe].Class}";
    /// <summary>A click on that line is like one on a line of news: the ship is chosen and the picture goes to the one it can have. The order he gives himself.</summary>
    void ShowStill() { if (StillGets is not { } it) return; Choose(it.Ships); Did("edge"); Sends(); _eye.Go(look: Known(it.Foe)); }
    float LetGoHigh => _runsAll < 0 || Watching || Over || Opening ? 0 : FollowHigh + 6 + High1; // from the moment on in which they run: no ship's word lies there when it comes, and nothing below it moves when the second line does
    void LetThemGo() { if (!CanLetGo || Own().FirstOrDefault() is not { } any) return; _host.Give(Rules.SpaceOrder.LetGo(any.Id)); if (_host.Paused) TogglePause(); }
    /// <summary>He let them go, so they go: one after the other they jump, those in sight. On the card stood "2 Arks got away" and behind it one of them still hung in the picture (played, 28 December).</summary>
    void JumpsNow(Rules.ShipGotAway gone)
    {
        if (_view.Result is not { LetGo: true }) return; float now = gone.Tick * SpaceLog.Tenth; _log.TheyLeave = Math.Min(_log.TheyLeave, now + 0.8f); if (_view.Ship(gone.Ship) == null || gone.Ship >= _log.Ships.Length) return; float at = now + 0.6f + 0.25f * _goesNow++; if (!_log.Jumps.TryGetValue(gone.Ship, out float before) || before > at) _log.Jumps[gone.Ship] = at; if (_goesNow == 1) Listen(new Rules.ShipLeft(gone.Tick, gone.Ship));
    }
    int _goesNow;
    /// <summary>It has just come: a click there was meant for what lay under it, and this one cannot be taken back.</summary>
    bool JustThere => _real - _letGoAt < MeansStop && (HoldsStop ?? ByHand <= 0); float _letGoAt = -1; (Rect2 Box, float At) _stoodGo, _stoodStill;
    /// <summary>One of the two stood there a moment ago, and the click was on its way: it must not fall through on the field and let go of the ship he had chosen (its own check, 28 December: the Wasp was out of reach in the picture in which the line was clicked).</summary>
    bool JustLeft(Vector2 at) => new[] { _stoodGo, _stoodStill }.Any(s => s.At > 0 && _real - s.At < 0.35f && s.Box.HasPoint(at));
    /// <summary>Under the clock; returns how much room it took.</summary>
    float WriteLetGo(SpacePane p, float mid, float y)
    {
        if (!CanLetGo) { _letGoAt = -1; return LetGoHigh; } if (_letGoAt < 0) _letGoAt = _real; var box = new Rect2(mid - LetGoWide / 2, y + 2, LetGoWide, FollowHigh); bool on = box.HasPoint(Pointer); p.Fill(box.Position.X, box.Position.Y, box.Size.X, box.Size.Y, new Color(Ui.You, on ? 0.30f : 0.14f)); p.Frame(box, on ? Ui.You : new Color(Ui.You, 0.7f)); string key = TacticalLook.KeyLabel(Key.Y); // the one thing to do in this moment: a frame of the quiet line was not seen (the critic)
        float wide = SpacePane.Wide(LetGoWords), all = wide + 10 + SpacePane.Wide(key), x = MathF.Round(mid - all / 2); p.Words(x, box.Position.Y + 2, LetGoWords, Bright); p.Words(x + wide + 10, box.Position.Y + 2, key, on ? Look.Text : Look.Muted); p.Spots.Add(new(box, "letgo", 0)); _stoodGo = (box, _real);
        if (StillSays is { Length: > 0 } says) { float half = SpacePane.Wide(says) / 2 + 6; var line = new Rect2(mid - half, y + FollowHigh + 5, 2 * half, High1); p.Words(mid, y + FollowHigh + 6, says, line.HasPoint(Pointer) ? Bright : Look.Text, middle: true); p.Spots.Add(new(line, "still", 0)); _stoodStill = (line, _real); } return LetGoHigh;
    }
}
