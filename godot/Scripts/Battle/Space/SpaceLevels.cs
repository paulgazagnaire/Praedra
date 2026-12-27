using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// How high every ship is drawn. The battle is flat, and in it friends may pass one another closer than their hulls are long (sheet m7-space-battle §6.1): space is deep. So where two hulls of friends come to lie over one another
/// seen from above, the shorter ship rises over the longer one, softly and before they meet, and sinks back behind it. Always over, never under: nobody loses sight of a ship of their own. It is for the eye only, no rule knows of it.
/// The same with a stone that a big ship passes over (§6.2): the ship rises over it, earlier and more slowly, for it is long and heavy; the stone stays where it is.
/// Made tick by tick out of the ways alone, so any moment can be drawn without the pictures before it. While nobody comes that near, everything is zero.
/// </summary>
public sealed class SpaceLevels
{
    const float Room = 30;                                // metres from the deck below to the keel above
    const float Sees = 4, Full = 0.4f, Looks = 0.25f;     // seconds: it begins to rise so long before the hulls meet, it is up so long before, and it looks ahead in such steps
    const float FromFar = 12, Ripe = 1.5f, Steps = 0.75f; // the same seconds for a stone
    const float Soft = 60;                                // metres: hulls that miss each other by less than this rise a part of it
    const float Climbs = 170;                             // metres a second at most, whatever happens: a ship below may be gone from one moment to the next
    const float Wreck = 45;                               // seconds a dead ship is still flown over (its halves drift on: SpaceFlight.Pose)
    readonly SpaceFlight[] _f; readonly SpaceLog.Ship[] _u; readonly Vector3[] _size; readonly int[] _order; readonly int _ships; readonly float _dt; readonly float[] _none;
    readonly List<float[]> _known = new(), _guess = new(); // by tick: what has happened; behind it what the guess of the ways says, until the next tick

    float _share = 1; Vector3 Size(int unit) => unit < _ships ? _size[unit] * _share : _size[unit];

    readonly (Hull Lies, Vector3 Size, float Top)[][] _stones; // by ship: those it passes over

    /// <summary>sizes: beam, height and length of every unit of the log, in its order. top: how high a stone stands over the height of the ships, metres.</summary>
    public SpaceLevels(SpaceLog log, SpaceFlight[] flights, Vector3[] sizes, Func<SpaceLog.Circle[], float> top)
    {
        float Long(SpaceLog.Circle[] s) => s.Max(a => s.Max(b => a.At.DistanceTo(b.At) + a.R + b.R));
        var tops = new Dictionary<int, float>(); float Top(int stone) => tops.TryGetValue(stone, out float t) ? t : tops[stone] = top(log.Stones[stone]);
        _stones = log.Ships.Select(s => log.Stones.SelectMany((stone, i) => s.Armoured && Long(stone) < s.Length * log.OverStone ? stone.Select(c => (new Hull(true, false, c.At, Vector2.Zero, 0, 0), new Vector3(c.R * 2, 0, c.R * 2), Top(i))) : []).ToArray()).ToArray();
        _f = flights; _u = log.Units.ToArray(); _size = sizes; _ships = log.Ships.Length; _dt = log.Tick; _none = new float[flights.Length];
        _order = Enumerable.Range(0, _ships).OrderByDescending(i => sizes[i].Z).ThenBy(i => i).ToArray(); for (int i = 0; i < flights.Length; i++) flights[i].Rises(this, i);
    }

    /// <summary>The guess of how they fly on has changed; anew: the battle begins from other places.</summary>
    public void Changed(bool anew) { _guess.Clear(); if (anew) { _known.Clear(); _soonAt = -1; } }

    /// <summary>Metres over its usual height at a tick.</summary>
    public float Of(int unit, int tick)
    {
        if (_share != SpaceShipSize.Share) { _share = SpaceShipSize.Share; Changed(true); }
        if (tick < 0) tick = 0; if (tick < _known.Count) return _known[tick][unit];
        int sure = _f.Min(f => f.Known); while (_known.Count <= tick && _known.Count < sure) { _known.Add(Next(_known.Count, _known.Count > 0 ? _known[^1] : null)); _guess.Clear(); }
        if (tick < _known.Count) return _known[tick][unit];
        while (_known.Count + _guess.Count <= tick) _guess.Add(Next(_known.Count + _guess.Count, _guess.Count > 0 ? _guess[^1] : _known.Count > 0 ? _known[^1] : null)); return _guess[tick - _known.Count][unit];
    }

    const int Coarse = 5; readonly List<float[]> _soon = new(); int _soonAt = -1;
    /// <summary>About how high a unit will be at a tick to come, for shells that are laid on it (order 162): in steps of half a second, and worked out again only every half second. Tick by tick it took 15 to 20 ms for every turn that was fired.</summary>
    public float Soon(int unit, int tick)
    {
        int now = Math.Max(0, _f.Min(f => f.Known) - 1); if (tick <= now) return Of(unit, tick); Of(unit, now); if (_soonAt < 0 || now < _soonAt || now >= _soonAt + Coarse) { _soon.Clear(); _soonAt = now; }
        int step = (tick - _soonAt + Coarse - 1) / Coarse; while (_soon.Count < step) _soon.Add(Next(_soonAt + (_soon.Count + 1) * Coarse, _soon.Count > 0 ? _soon[^1] : _known[_soonAt], Coarse)); return _soon[step - 1][unit];
    }

    readonly record struct Hull(bool There, bool Dead, Vector2 At, Vector2 Speed, float Nose, float Swing);
    float[] Next(int tick, float[] before, int steps = 1)
    {
        Span<Hull> h = stackalloc Hull[_ships]; for (int i = 0; i < _ships; i++) h[i] = Lies(_f[i], tick); float[] now = null; float most = Climbs * _dt * steps;
        for (int a = 0; a < _ships; a++)
        {
            int i = _order[a]; float goal = 0, was = before?[i] ?? 0;
            if (h[i].Dead) goal = was; // it breaks up where it is
            else if (h[i].There) foreach (var s in _stones[i]) { float over = Over(h[i], Size(i), s.Lies, s.Size, FromFar, Ripe, Steps); if (over > 0) goal = Math.Max(goal, over * (s.Top + Size(i).Y / 2 + Room)); }
            if (h[i].There && !h[i].Dead) for (int b = 0; b < a; b++) { int j = _order[b]; if (_u[j].Hand != _u[i].Hand || !h[j].There) continue; float over = Over(h[i], Size(i), h[j], Size(j)); if (over > 0) goal = Math.Max(goal, over * ((now?[j] ?? 0) + (Size(i).Y + Size(j).Y) / 2 + Room)); }
            Set(i, goal, was);
        }
        // a squadron flies over the decks: over the deck of a ship that has risen it rises as well
        if (now != null || before != null && before != _none) for (int i = _ships; i < _f.Length; i++)
        {
            float goal = 0, was = before?[i] ?? 0; var me = Lies(_f[i], tick); if (me.There && now != null) for (int j = 0; j < _ships; j++) if (now[j] > 0 && h[j].There) goal = Math.Max(goal, now[j] * Over(me, Size(i), h[j], Size(j))); Set(i, goal, was);
        }
        return now ?? _none;
        void Set(int i, float goal, float was) { if (before != null) goal = Math.Clamp(goal, was - most, was + most); if (goal > 0.01f) (now ??= new float[_f.Length])[i] = goal; }
    }

    static Hull Lies(SpaceFlight f, int tick)
    {
        var (there, at, speed, nose, swing) = f.Lies(tick, Wreck); return new(there, tick * f.Tenth > f.Dead, new Vector2(at.X, at.Z), new Vector2(speed.X, speed.Z), Mathf.DegToRad(nose), Mathf.DegToRad(swing));
    }

    /// <summary>0 to 1: how much these two lie over one another, now or in the next seconds or in the last ones, the nearer the more.</summary>
    static float Over(in Hull a, Vector3 sa, in Hull b, Vector3 sb, float sees = Sees, float full = Full, float looks = Looks)
    {
        var d = b.At - a.At; var v = b.Speed - a.Speed; float reach = (sa.Length() + sb.Length()) / 2 + Soft, far = d.Length(); if (far > reach + v.Length() * sees) return 0; float best = 0;
        for (float t = -sees; t <= sees; t += looks)
        {
            float soon = Math.Clamp((sees - Math.Abs(t)) / (sees - full), 0, 1); soon = soon * soon * (3 - 2 * soon); if (soon <= best) continue; float gap = Apart(d + v * t, a.Nose + a.Swing * t, sa, b.Nose + b.Swing * t, sb); if (gap < Soft) best = Math.Max(best, soon * (gap <= 0 ? 1 : 1 - gap / Soft));
        }
        return best;
    }
    /// <summary>Metres between two hulls seen from above, each as long and as wide as its box; less than 0: they lie over one another.</summary>
    static float Apart(Vector2 d, float na, Vector3 sa, float nb, Vector3 sb)
    {
        Vector2 a = new(MathF.Sin(na), -MathF.Cos(na)), b = new(MathF.Sin(nb), -MathF.Cos(nb)); float same = Math.Abs(a.Dot(b)), cross = Math.Abs(a.X * b.Y - a.Y * b.X); float la = sa.Z / 2, wa = sa.X / 2, lb = sb.Z / 2, wb = sb.X / 2;
        float Along(Vector2 way) => Math.Abs(d.Dot(way)); return Math.Max(Math.Max(Along(a) - la - lb * same - wb * cross, Along(a.Orthogonal()) - wa - lb * cross - wb * same), Math.Max(Along(b) - lb - la * same - wa * cross, Along(b.Orthogonal()) - wb - la * cross - wa * same));
    }
}
