using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// "Let them go" (order of 28 December, 18:27): when all that is left of theirs runs, one key or one click under the clock ends the battle there and then, with the ships he has left. It stands there as long as it is so: no stop, no window. Under it, if there is one, which of his ships can still destroy one of them: that is what he gives up with the key. rule: m7-space-battle §19.11
public partial class SpaceCommand
{
    float _runsAll = -1, _lookedAt = -1; (int Ship, int Foe)? _stillGets; const float LetGoWide = 132, StaysSo = 2; // seconds that they all run before it stands there, so that it does not flash
    /// <summary>He may let them go, and it stands under the clock.</summary>
    public bool CanLetGo => _runsAll >= 0 && _clock - _runsAll >= StaysSo && !Watching && !Over && !Opening;
    /// <summary>In every picture: since when they all run, and twice a second who of his can still destroy one.</summary>
    void MindRunners()
    {
        if (!_view.MayLetGo || Watching || Over) { _runsAll = -1; _stillGets = null; return; } if (_runsAll < 0) _runsAll = _clock; if (!CanLetGo || _clock - _lookedAt is >= 0 and < 0.5f) return; _lookedAt = _clock;
        if (_stillGets is { } it && _view.Ship(it.Ship) is { } mine && !Retreats(it.Ship) && _view.Ship(it.Foe) is { } foe && Gets(mine, foe) >= StillEnough * Enough(foe)) return; var best = Own().Where(s => !Retreats(s.Id)).SelectMany(s => _view.Ships.Where(f => f.Side != Side && f.Leaving).Select(f => (Pair: (s.Id, f.Id), Share: Gets(s, f) / Enough(f)))).OrderByDescending(p => p.Share).FirstOrDefault(); _stillGets = best.Share >= 1 ? best.Pair : null;
    }
    /// <summary>
    /// What this ship alone can still do to one that runs, before it has jumped: 1 = all of its shield and its hull, by the rules' own damage of its best side (<see cref="Rules.SpaceDamage.PerSecond"/>) in the seconds that it has it in reach. Counted, 28 December (records/let-them-go.txt).
    /// </summary>
    float Gets(Rules.ShipView s, Rules.ShipView foe)
    {
        if (Goes(foe.Id) is not { } going) return 0; float left = going.Kept ? _view.Data.Params.FieldOutrunTicks * SpaceLog.Tenth /* his own field or beam holds it: it cannot go as long as he hits it, and every hit begins these seconds anew. rule: m7-space-battle §21.8 */ : going.Seconds; if (float.IsNaN(left)) return 0; float takes = InReach(s, foe, left, false); if (float.IsNaN(takes) || takes >= left) return 0; var f = foe.Fighting;
        float Best(Rules.Fighting at) => Math.Max(0.001f, Broadsides.Max(a => Rules.SpaceDamage.PerSecond(_view.Data, s.Fighting, a, at))); return (left - takes) / ((foe.Shield > 0 ? foe.Shield / Best(f) : 0) + foe.Hull / Best(f with { Shield = 0 }));
    }
    static readonly Rules.GunArc[] Broadsides = [Rules.GunArc.Bow, Rules.GunArc.Port, Rules.GunArc.Starboard]; static float Enough(Rules.ShipView foe) => foe.Class.Small ? 2 : 1.2f; const float StillEnough = 0.67f; // from so much on it is said: small ones turn away and are missed more often; and it stays down to two thirds of that

    int Runners => _log.Ships.Count(s => s.Hand != (Side == 0) && !_away.Contains(s.Id) && !StillWaits(s.Id) && _log.Deaths.All(d => d.Ship != s.Id));
    /// <summary>For the check: where it stands, and what stands under it.</summary>
    public Rect2 LetGoBox => _balance.Named("letgo")?.Box ?? default; public (int Ship, int Foe)? StillGets => CanLetGo ? _stillGets : null;
    string LetGoWords => Runners == 1 ? "Let it go" : "Let them go"; public string StillSays => StillGets is { } it ? $"Your {Which(it.Ship)} can still destroy the {_log.Ships[it.Foe].Class}" : "";
    float LetGoHigh => !CanLetGo ? 0 : FollowHigh + 6 + (StillGets == null ? 0 : High1);
    void LetThemGo() { if (!CanLetGo || Own().FirstOrDefault() is not { } any) return; _host.Give(Rules.SpaceOrder.LetGo(any.Id)); if (_host.Paused) TogglePause(); }
    /// <summary>He let them go, so they go: one after the other they jump, those in sight. On the card stood "2 Arks got away" and behind it one of them still hung in the picture (played, 28 December).</summary>
    void JumpsNow(Rules.ShipGotAway gone)
    {
        if (_view.Result is not { LetGo: true } || _view.Ship(gone.Ship) == null || gone.Ship >= _log.Ships.Length) return; float now = gone.Tick * SpaceLog.Tenth, at = now + 0.6f + 0.25f * _goesNow++; if (!_log.Jumps.TryGetValue(gone.Ship, out float before) || before > at) _log.Jumps[gone.Ship] = at; if (_goesNow == 1) Listen(new Rules.ShipLeft(gone.Tick, gone.Ship));
    }
    int _goesNow;
    /// <summary>It has just come, or it has moved because a line over it came or went: a click there was meant for what lay under it, and this one cannot be taken back.</summary>
    bool JustThere => _real - _letGoAt < MeansStop && (HoldsStop ?? ByHand <= 0); float _letGoY = -1, _letGoAt = -9;
    /// <summary>Under the clock; returns how much room it took.</summary>
    float WriteLetGo(SpacePane p, float mid, float y)
    {
        if (!CanLetGo) { _letGoY = -1; return 0; } if (_letGoY != y) (_letGoY, _letGoAt) = (y, _real); var box = new Rect2(mid - LetGoWide / 2, y + 2, LetGoWide, FollowHigh); bool on = box.HasPoint(Pointer); if (on) p.Fill(box.Position.X, box.Position.Y, box.Size.X, box.Size.Y, new Color(Ui.You, 0.25f)); p.Frame(box, on ? Ui.You : Look.Line); string key = TacticalLook.KeyLabel(Key.Y);
        float wide = SpacePane.Wide(LetGoWords), all = wide + 10 + SpacePane.Wide(key), x = MathF.Round(mid - all / 2); p.Words(x, box.Position.Y + 2, LetGoWords, on ? Bright : Look.Text); p.Words(x + wide + 10, box.Position.Y + 2, key, Look.Muted); p.Spots.Add(new(box, "letgo", 0)); if (StillSays is { Length: > 0 } says) p.Words(mid, y + FollowHigh + 6, says, Look.Text, middle: true); return LetGoHigh;
    }
}
