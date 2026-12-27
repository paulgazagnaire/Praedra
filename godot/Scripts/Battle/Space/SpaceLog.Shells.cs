using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Shells that have left the barrel belong to nobody (order 162): each flies straight on until something stands in its way. In the log each is a shot of its own, because the shells of one turn may strike different ships at different moments, or nobody.
public sealed partial class SpaceLog
{
    readonly Dictionary<(int Turn, int Shell), Shot> _free = new();
    /// <summary>The shells are counted from here on, far above every turn of a gun: the second shell of turn 4 and turn 33 itself were both number 33, and whoever looks a shot up by its number took one for the other.</summary>
    const int Own = 10_000_000;

    /// <summary>The shells of one turn leave their barrels. rule: m7-space-battle §12.15</summary>
    void Leave(Shot turn, int from, ReadOnlySpan<Rules.ShellWay> ways)
    {
        for (int k = 0; k < ways.Length; k++)
        {
            var w = ways[k]; var one = new Shot
            {
                N = Own + turn.N * 8 + k, From = turn.From, At = turn.At, Fired = turn.Fired, Lands = turn.Lands, Turned = turn.Turned, Gun = turn.Gun, Mount = turn.Mount, Arc = turn.Arc, To = turn.To, Out = Place(w.X, w.Y), Shells = [new Shell(false, 0, 0)],
                Barrel = (k, ways.Length), Way = (Place(w.X, w.Y), Back(w.VX / 1e6f / Tick, w.VY / 1e6f / Tick), from * Tick, w.Last * Tick),
            };
            _free[(turn.N, k)] = one; (IsCraft(one.At) ? WingShots : Shots).Add(one);
        }
    }

    /// <summary>Some of them have struck a ship or a rock, together. rule: m7-space-battle §12.15</summary>
    void Struck(int turn, float t, int target, End end, float hull, float shield, int glanced, int rock, ReadOnlySpan<Rules.ShellStrike> strikes)
    {
        for (int k = 0; k < strikes.Length; k++)
        {
            var q = strikes[k]; if (!_free.Remove((turn, q.Shell), out var one)) continue; one.Lands = one.Gun == Gun.Pulse ? one.Fired : t + (q.Part / 1000f - 1) * Tick; one.Met = Place(q.X, q.Y); one.End = end; one.With = (k, strikes.Length);
            if (end == End.Rock) { one.Rock = rock; one.RockAt = one.Met.Value; continue; }
            if (target >= 0) one.At = target; bool off = k >= strikes.Length - glanced; one.HullLost = hull / strikes.Length; one.ShieldLost = shield / strikes.Length; one.Glanced = off ? 1 : 0; one.Shells = [new Shell(true, q.Along / 1000f, 0, off)];
        }
    }

    /// <summary>Whoever has met nobody until its last tick has flown past everything there is.</summary>
    void Passed() { foreach (var (key, s) in _free.Where(f => f.Value.Way.Value.Gone <= Last * Tick + 1e-3f).ToArray()) { s.End = End.Missed; s.Lands = s.Way.Value.Gone; _free.Remove(key); } }
}
