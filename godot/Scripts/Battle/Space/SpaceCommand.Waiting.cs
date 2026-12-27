using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Where a battle is going to be, for the picture while it is made ready (SpaceLoading); whether a ship can still catch its target, and when it can fire at it again.
public partial class SpaceCommand
{
    /// <summary>The place this battle will be fought at.</summary>
    string PlaceOf(string design)
    {
        string id = Chase?.Scene.Name ?? (Choice is { } c ? c.Fight == SpaceChoice.Own ? c.Place : Of(c.Fight) : Setup.StartsWith("map:", StringComparison.Ordinal) ? SpaceGroundFile.Named(Setup).Id : Of(Setup)); return SpaceMap.All.Any(m => m.Id == id) ? id : SpaceMap.First;
        string Of(string fight) => Rules.SpaceFight.All(design).FirstOrDefault(f => f.Id == fight)?.Ground;
    }

    /// <summary>What the list says that a ship of the player's is doing. For our own check.</summary>
    public string Does(int ship) => _view.Ship(ship) is { } s ? Doing(s) : "";
    readonly Dictionary<(int Ship, int Foe), (float At, float When)> _reached = new();
    /// <summary>
    /// In how many seconds a ship has an enemy that leaves in reach of its longest gun, 0 when it has already: that enemy flies on as it does now to the edge and waits there until it jumps, the ship goes
    /// straight for it, and its turn and its way up to full speed cost it time. NaN: the enemy will have jumped before. Null: the enemy does not leave. While drives are hot that wait is long (m7-pursuit §C4).
    /// </summary>
    float? InReach(Rules.ShipView s, Rules.ShipView foe)
    {
        return foe.Side == s.Side || Goes(foe.Id) is not { } going || float.IsNaN(going.Seconds) ? null : InReach(s, foe, going.Seconds, false);
    }
    /// <summary>The same for an enemy who stays where he is (`stays`), or who flies on as he does now; NaN: longer than `most`. The straight way, no rock counted in: nobody is there sooner.</summary>
    float InReach(Rules.ShipView s, Rules.ShipView foe, float most, bool stays)
    {
        Vector2 At(Rules.Motion m) => new Vector2(m.Xmm, m.Ymm) / 1000; Vector2 Speed(Rules.Motion m) => new Vector2(m.VX, m.VY) / 1e5f;
        Vector2 own = At(s.Motion), its = At(foe.Motion), flies = stays ? Vector2.Zero : Speed(foe.Motion); float reach = s.Class.LongReachMm / 1000f, top = Rules.Flight.TopSpeed(s.Class, s.Systems[(int)Rules.SpaceSystem.Engines]) / 1e5f, edge = (_view.Scene.RadiusMm - _view.Data.Params.EdgeM * 1000L) / 1000f; if (own.DistanceTo(its) < reach) return 0; if (top <= 0) return float.NaN;
        float out_ = its.Length() >= edge || flies.LengthSquared() < 1 ? 0 : (MathF.Sqrt(MathF.Pow(its.Dot(flies), 2) + flies.LengthSquared() * (edge * edge - its.LengthSquared())) - its.Dot(flies)) / flies.LengthSquared(); // so long until it is at the edge
        float bow = Mathf.DegToRad(Degrees(s.Motion.H)); float Comes(float t) { var there = its + flies * Math.Min(t, out_); var way = (there - own).Normalized(); float lost = Math.Max(0, 1 - Speed(s.Motion).Dot(way) / top) * s.Class.BurnTicks * SpaceLog.Tenth / 2 + TurnCosts * s.Class.QuarterTicks * SpaceLog.Tenth * Math.Abs(Mathf.AngleDifference(bow, MathF.Atan2(way.X, way.Y))) / (Mathf.Pi / 2); return there.DistanceTo(own) - top * Math.Max(0, t - lost) - reach; }
        float sooner = 1; while (sooner <= most && Comes(sooner) > 0) sooner++; if (sooner > most) { _reached.Remove((s.Id, foe.Id)); return float.NaN; }
        return Calmer(s.Id, foe.Id, sooner);
    }
    /// <summary>The seconds, without the jumps that every new way of the two makes in them.</summary>
    float Calmer(int ship, int foe, float seconds)
    {
        float when = _clock + seconds; if (_reached.TryGetValue((ship, foe), out var before)) when = Mathf.Lerp(before.At, when, 1 - MathF.Exp((before.When - _clock) / Settles)); _reached[(ship, foe)] = (when, _clock); return Math.Max(1, when - _clock);
    }

    readonly Dictionary<int, (int Foe, float Since)> _hidden = new(); const float ShutLong = 3; /* so many seconds a stone has to lie between and the guns have to be silent before the list says so: ships pass behind small ones all the time */
    /// <summary>
    /// A ship that attacks is near enough for its guns, but a rock, a dock or a wreck lies between, so that they are silent: in how many seconds the line is clear, if it flies its way and the enemy flies
    /// straight on, not into a stone. NaN: not on this way. Null: nothing lies between, or it is too far off anyway. rule: m7-space-battle §12.1, §10.11
    /// </summary>
    float? NoShot(Rules.ShipView s, Rules.ShipView foe, Rules.Plan plan)
    {
        long Off(Rules.Motion a, long x, long y) => Rules.SpaceMath.Length(a.Xmm - x, a.Ymm - y); bool Clear(Rules.Motion a, long x, long y) => Off(a, x, y) < s.Class.LongReachMm && _view.Scene.Open(a.Xmm, a.Ymm, s.Class.OverStoneMm, x, y, foe.Class.OverStoneMm);
        var m = foe.Motion; if (foe.Side == s.Side || Off(s.Motion, m.Xmm, m.Ymm) >= s.Class.LongReachMm || Clear(s.Motion, m.Xmm, m.Ymm)) { _hidden.Remove(s.Id); return null; }
        bool fires = false; for (int i = _log.Shots.Count - 1; i >= 0 && _log.Shots[i].Fired > _clock - ShutLong && !fires; i--) fires = _log.Shots[i].From == s.Id && _log.Shots[i].At == foe.Id; /* a turret near its bow or stern may still see past the stone */
        if (!_hidden.TryGetValue(s.Id, out var since) || since.Foe != foe.Id || fires) _hidden[s.Id] = since = (foe.Id, _clock); if (_clock - since.Since < ShutLong) return null; if (plan == null || plan.Frames.Length == 0) return float.NaN;
        int at = _view.Tick - plan.Start; long x = m.Xmm, y = m.Ymm; bool stands = false; for (int k = 5; k <= Math.Max(5, plan.Frames.Length - at); k += 5)
        {
            long nx = (m.X + m.VX * k) / 1000, ny = (m.Y + m.VY * k) / 1000; stands = stands || _view.Scene.InTheWay(foe.Class).Any(r => Rules.SpaceMath.Length(nx - r.X, ny - r.Y) < r.R); if (!stands) (x, y) = (nx, ny);
            if (Clear(plan.Frames[Math.Clamp(at + k, 0, plan.Frames.Length - 1)].M, x, y)) return Calmer(s.Id, foe.Id, k * SpaceLog.Tenth);
        }
        _reached.Remove((s.Id, foe.Id)); return float.NaN;
    }
}
