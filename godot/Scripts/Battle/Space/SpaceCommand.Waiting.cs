using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Where a battle is going to be, for the picture while it is made ready (SpaceLoading); and whether a ship can still catch its target.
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
        if (foe.Side == s.Side || Goes(foe.Id) is not { } going || float.IsNaN(going.Seconds)) return null; Vector2 At(Rules.Motion m) => new Vector2(m.Xmm, m.Ymm) / 1000; Vector2 Speed(Rules.Motion m) => new Vector2(m.VX, m.VY) / 1e5f;
        Vector2 own = At(s.Motion), its = At(foe.Motion), flies = Speed(foe.Motion); float reach = s.Class.LongReachMm / 1000f, top = Rules.Flight.TopSpeed(s.Class, s.Systems[(int)Rules.SpaceSystem.Engines]) / 1e5f, edge = (_view.Scene.RadiusMm - _view.Data.Params.EdgeM * 1000L) / 1000f; if (own.DistanceTo(its) < reach) return 0; if (top <= 0) return float.NaN;
        float out_ = its.Length() >= edge || flies.LengthSquared() < 1 ? 0 : (MathF.Sqrt(MathF.Pow(its.Dot(flies), 2) + flies.LengthSquared() * (edge * edge - its.LengthSquared())) - its.Dot(flies)) / flies.LengthSquared(); // so long until it is at the edge
        float bow = Mathf.DegToRad(Degrees(s.Motion.H)); float Comes(float t) { var there = its + flies * Math.Min(t, out_); var way = (there - own).Normalized(); float lost = Math.Max(0, 1 - Speed(s.Motion).Dot(way) / top) * s.Class.BurnTicks * SpaceLog.Tenth / 2 + TurnCosts * s.Class.QuarterTicks * SpaceLog.Tenth * Math.Abs(Mathf.AngleDifference(bow, MathF.Atan2(way.X, way.Y))) / (Mathf.Pi / 2); return there.DistanceTo(own) - top * Math.Max(0, t - lost) - reach; }
        float sooner = 1; while (sooner <= going.Seconds && Comes(sooner) > 0) sooner++; if (sooner > going.Seconds) { _reached.Remove((s.Id, foe.Id)); return float.NaN; }
        float when = _clock + sooner; if (_reached.TryGetValue((s.Id, foe.Id), out var before)) when = Mathf.Lerp(before.At, when, 1 - MathF.Exp((before.When - _clock) / Settles)); _reached[(s.Id, foe.Id)] = (when, _clock); return Math.Max(1, when - _clock);
    }
}
