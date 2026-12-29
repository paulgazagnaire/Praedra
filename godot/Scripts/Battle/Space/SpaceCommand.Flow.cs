using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Choosing a destination flows (Paul, 26 December, 21:13; order 171 on the 69-the-big-night board). The ghost lies under the pointer in the picture of the move, whatever the answer from the battle's thread takes;
// its way follows it and gets exact a moment later. Whatever an answer changes, bow, way, wedges, lines of fire, glides there. What needs a quiet hand to be read, the reach of the guns and what the ship sees, steps back while the pointer runs.
public partial class SpaceCommand
{
    const int Samples = 128; const float Waits1 = 0.3f, Waits2 = 1, Keeps0 = 0.4f, Eases = 15, MostTurn = 400, MostHop = 5, Returns = 30, Fast = 700, Slow1 = 250, Tenth1 = 0.1f, Quiet1 = 0.12f; // points of a way that is drawn; seconds a ghost stays with the pointer when the answer has no place for it, and when there is no answer yet; so long one that was gone is still the same; how fast things glide (a fifth of a second); degrees a second; ship's lengths a second; how fast it comes back from beside a ship to the pointer; pixels a second at which the pointer runs, and below which it is quiet; over so many seconds
    sealed class Flow
    {
        public long Picture = -9; public Vector3 Off, Push, At, Hand; public float Nose, Sees, Waits; public bool Nosed, Laid, Bound, Left, Comes; public float Seen = -9; public IReadOnlyList<(long X, long Y)> Sight; public Vector3 SightFrom;
        public readonly Vector3[] Bows = new Vector3[Samples], Drawn = new Vector3[Samples], Want = new Vector3[Samples]; public readonly float[] Burns = new float[Samples], Burnt = new float[Samples]; public Rules.Plan Of; public int From; // how far the way swings out from the straight line, at so many places; where its engines burn
        public readonly float[] Arcs = new float[4]; public readonly Dictionary<int, (Rules.FireLine Line, float Lit)> Lines = new();
    }
    readonly Dictionary<int, Flow> _flows = new(); float _calm = 1, _calmTo = 1, _slowFor; readonly Queue<(float Far, float Dt)> _trail = new(); Vector2 _wasAt = new(-1, -1); Vector3 _snugBy;
    static float Along(Vector3 way) => Mathf.RadToDeg(MathF.Atan2(way.X, -way.Z));
    float Glide(float by = Eases) => 1 - MathF.Exp(-_step * by);

    /// <summary>For the checks: how the way of that ship runs in this picture, from the ship to its ghost.</summary>
    public IReadOnlyList<Vector3> WayDrawn(int ship) => _flows.TryGetValue(ship, out var f) && f.Laid && Engine.GetFramesDrawn() - f.Picture < 3 ? f.Drawn : [];
    /// <summary>For the checks: 1 while the pointer is quiet, 0 while it runs.</summary>
    public float Calm => _calm;
    /// <summary>For the checks: every ghost of this picture; and how bright its way is.</summary>
    public IReadOnlyList<(int Ship, Vector3 At, float Nose)> GhostsNow => _ghosts; public float WayLit => _lit;

    /// <summary>How fast the pointer goes. It counts as running at once and as quiet a moment later.</summary>
    void Calms(float dt)
    {
        if (dt <= 0) return; _trail.Enqueue((_wasAt.X < 0 ? 0 : _mouse.DistanceTo(_wasAt) / Tall, dt)); _wasAt = _mouse; while (_trail.Count > 1 && _trail.Sum(s => s.Dt) - _trail.Peek().Dt > Tenth1 - dt / 2) _trail.Dequeue(); // a trackpad does not move the pointer in every picture: the way of a tenth of a second counts, and a little faster or slower changes nothing, else the rings flicker (the critic, 26 December)
        float to = 1 - Mathf.SmoothStep(Slow1, Fast, _trail.Sum(s => s.Far) / _trail.Sum(s => s.Dt)); if (to < _calmTo && (to <= 0 || _calmTo - to > 0.15f)) (_calmTo, _slowFor) = (to, 0); else if (to > _calmTo && (to >= 1 || to - _calmTo > 0.15f)) { if ((_slowFor += dt) > Quiet1) _calmTo = to; } else _slowFor = 0; /* they step back at once and come up when the hand has been slower for a moment: one stroke of an uneven hand is one stepping back, not three */ _calm = Mathf.MoveToward(_calm, _calmTo, dt * (_calmTo < _calm ? 10 : 5));
    }

    /// <summary>
    /// The ship at the end of that order: under the pointer itself. Beside a rock, and where the rules move the end of the way, it lies a little off the pointer, and it glides there. Which way it lies comes from the newest answer; a new one turns it, it does not jump.
    /// </summary>
    (int, Vector3, float)? Ghost(Rules.SpaceOrder o)
    {
        var way = _shown?.Ways.FirstOrDefault(w => w.Order.Ship == o.Ship && w.Plan != null); if (o.Kind == Rules.SpaceOrderKind.Retreat && way is not { Ahead: 0 }) return null; bool bound = !o.Points.IsEmpty && o.Kind != Rules.SpaceOrderKind.Retreat;
        if (!_flows.TryGetValue(o.Ship, out var f)) _flows[o.Ship] = f = new Flow(); bool fresh = _real - f.Seen > Keeps0; if (!bound && way == null && (fresh || (f.Waits += _calm < 0.5f ? 0 : _step) > (_shown == null ? Waits2 : Waits1))) return null; /* while the pointer runs it only crosses that ship */ f.Picture = Engine.GetFramesDrawn(); f.Seen = _real; var pointer = Ground(_mouse); float most = _s.Ships[o.Ship].Long * MostHop * _step;
        if (bound)
        {
            var goal = SpaceLog.Place(o.Points[^1].X, o.Points[^1].Y); var snug = _want.Length == 1 ? _snugBy : Vector3.Zero; var hand = goal - snug; if (!fresh && !f.Bound) { f.Off = f.At - hand; f.Comes = f.Left; } f.Left = false; f.Waits = 0;
            if (way is { Ahead: 0 } && Same(way.Order, o)) f.Push = Place(way.Plan.Rest) - goal; else if (fresh || Free(o.Ship, goal)) f.Push = Vector3.Zero; // how far the rules move the end; for a place that they have not answered yet: not at all when nothing lies there, else as far as beside it
            var rests = (snug + f.Push) * Mathf.SmoothStep(0.2f, 0.5f, _calm); /* while the pointer runs the ghost is under it and nowhere else; beside a rock or a hull it lies when he slows down there */ if (f.Comes && !fresh) { f.Off += ((rests - f.Off) * Glide(Returns)).LimitLength(Math.Max(most * 4, f.Off.DistanceTo(rests) * 0.25f)); f.Comes = f.Off.DistanceTo(rests) > most; } /* it lay beside a ship that the pointer has left: back under the pointer in a tenth of a second */ else { f.Off = fresh ? rests : Towards1(f.Off, rests, most); f.Comes = false; } f.At = hand + f.Off;
        }
        else if (way == null || !fresh && !f.Left && _calm < 0.5f) f.At += pointer - f.Hand; // the pointer only runs across that ship: the ghost stays with it, and goes to its place beside the ship when he slows down there.
        // the pointer has just come upon a ship, and nobody has said yet where this one would lie: a moment longer it goes with him
        else { f.At = fresh ? Place(way.Plan.Rest) : Towards1(f.At, Place(way.Plan.Rest), most); f.Waits = 0; f.Left = true; }
        (f.Hand, f.Bound) = (pointer, bound);
        float to = o.Facing is int look ? Deg(look) : way is { Ahead: 0 } ? Deg(way.Plan.Rest.H) : fresh ? Along(f.At - _s.Ships[o.Ship].Flight.Place(_clock)) : f.Nose; bool knows = (bound || f.Left) && (o.Facing != null || way is { Ahead: 0 }); if (!bound && !f.Left && !fresh) to = f.Nose;
        if (fresh) f.Nose = to; /* nobody has said yet which way it will lie: along its way is the best guess, and from there it turns */ else { float left = Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(f.Nose), Mathf.DegToRad(to))), turn = Math.Abs(left) < 0.5f ? left : Math.Sign(left) * Math.Min(Math.Abs(left) * Glide(), MostTurn * _step); f.Nose += turn; } // only a way from the rules engine, or the player himself, turns the bow
        f.Nosed = knows || !fresh && f.Nosed; if (f.Nosed) _noses[o.Ship] = f.Nose; if (fresh) { f.Laid = false; f.Sees = 0; f.Sight = null; f.Lines.Clear(); Array.Clear(f.Arcs); } return (o.Ship, f.At, f.Nose);
    }
    /// <summary>The outline at the end of a way that has been given: it lies as the ghost lay when he clicked, and goes on from there to where the exact way ends. The ghost at the pointer goes its own way meanwhile.</summary>
    (Vector3 At, float Nose) ComesRound(int ship, Vector3 at, float to)
    {
        if (!_tapped.TryGetValue(ship, out var e)) return (at, to); float left = Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(e.Nose), Mathf.DegToRad(to))); if (_real - _sent.GetValueOrDefault(ship, -9) > 1 && e.At.DistanceTo(at) < 1 && Math.Abs(left) < 1) { _tapped.Remove(ship); return (at, to); }
        e = (Towards1(e.At, at, _s.Ships[ship].Long * MostHop * _step), e.Nose + (Math.Abs(left) < 0.5f ? left : Math.Sign(left) * Math.Min(Math.Abs(left) * Glide(), MostTurn * _step))); _tapped[ship] = e; return e;
    }
    readonly Dictionary<int, (Vector3 At, float Nose)> _tapped = new(); // where the ghost lay at the click, and where its outline has come to since
    /// <summary>A fifth of a second to there, but no further in one picture than that.</summary>
    Vector3 Towards1(Vector3 from, Vector3 to, float most) { var d = to - from; float far = d.Length(), go = Math.Min(far * Glide(), most); return far < 1 ? to : from + d * (go / far); }
    /// <summary>Nothing lies there that the ship's hull would touch: no rock, no ship.</summary>
    bool Free(int ship, Vector3 at)
    {
        if (_view.Ship(ship) is not { } s) return true; float room = s.Class.RockRoomMm / 1000f, half = s.Class.BoxLengthMm / 2000f; foreach (var c in _view.Scene.RockCircles) if (SpaceLog.Place(c.X, c.Y).DistanceTo(at) < c.R / 1000f + room) return false;
        foreach (var o in _view.Ships) if (o.Id != ship) { float far = half + o.Class.BoxLengthMm / 2000f + 200; if (_s.Ships[o.Id].Flight.Place(_clock).DistanceTo(at) < far || PlanOf(o.Id) is { } plan && Place(plan.Rest).DistanceTo(at) < far) return false; } return true;
    }

    /// <summary>
    /// The way to the ghost. It always begins at the ship and ends at the ghost; how far it swings out between the two is what the answers say, and that glides from one answer to the next: a way that changes sides swings over, it does not jump.
    /// </summary>
    void Flows(Rules.Plan plan, int ship, float strong, bool ends, bool asks = false)
    {
        if (!_flows.TryGetValue(ship, out var f)) return; int k = Math.Max(0, (int)(_clock / SpaceLog.Tenth) - plan.Start), n = plan.Frames.Length; if (k >= n - 1) return; if (!ReferenceEquals(f.Of, plan) || f.From != k) { Lay(); f.Of = plan; f.From = k; }
        var from = Lifted(ship); var to = ends ? f.At : Place(plan.Rest); float g = f.Laid ? Glide() : 1; f.Laid = true;
        for (int i = 0; i < Samples; i++) { f.Bows[i] = f.Bows[i].Lerp(f.Want[i], g); f.Burns[i] = Mathf.Lerp(f.Burns[i], f.Burnt[i], g); f.Drawn[i] = from.Lerp(to, i / (float)(Samples - 1)) + f.Bows[i]; }
        if (asks) { Dashed++; Broken(f, ship, strong); return; }
        for (int i = 0; i < Samples - 1;) { bool burns = f.Burns[i] > 0.5f; int end = i + 1; while (end < Samples - 1 && f.Burns[end] > 0.5f == burns) end++; Stroke(f.Drawn.AsSpan(i, end - i + 1), ship, burns, strong); i = end; }

        void Lay()
        {
            int step = Math.Max(1, (n - k) / 600); float all = 0; var at = Place(plan.Frames[k].M); var before = at; for (int i = k + step; i < n + step - 1; i += step) { var p = Place(plan.Frames[Math.Min(i, n - 1)].M); all += p.DistanceTo(before); before = p; } // so many metres
            var last = Place(plan.Rest); before = at; float gone = 0; int s = 0; for (int i = k; s < Samples; i += step)
            {
                var frame = plan.Frames[Math.Min(i, n - 1)]; var p = Place(frame.M); float leg = p.DistanceTo(before); while (s < Samples && (gone + leg >= all * s / (Samples - 1) - 0.01f || i >= n - 1)) { float x = s / (float)(Samples - 1), on = leg < 1e-3f ? 1 : Math.Clamp((all * x - gone) / leg, 0, 1); f.Want[s] = before.Lerp(p, on) - at.Lerp(last, x); f.Burnt[s] = frame.T.Main != 0 ? 1 : 0; s++; }
                gone += leg; before = p;
            }
        }
    }
    /// <summary>For the check: so many ways are drawn as a question now.</summary>
    public int Dashed { get; private set; }
    const float AskOn = 14, AskOff = 9; readonly Vector3[] _dash = new Vector3[Samples + 2]; // pixels of a long dash, and between two of them
    /// <summary>
    /// The pointer only rests on an enemy: the way the ship would take is a question, so it is drawn in long dashes, and so are the lines of fire to that one (<see cref="Fire"/>). What has been ordered is a whole line. All of them were whole, and a stranger believed for
    /// twelve seconds that his ships went for the wrong Ark: it was his own pointer that lay on it (The Canyon, 29 December).
    /// </summary>
    void Broken(Flow f, int ship, float strong)
    {
        int n = 0; bool lit = true; float left = AskOn * Pixel(); _dash[n++] = f.Drawn[0]; for (int i = 1; i < Samples; i++)
        {
            var a = f.Drawn[i - 1]; var b = f.Drawn[i]; bool burns = f.Burns[i] > 0.5f; float far = a.DistanceTo(b);
            while (far > left) { a += (b - a) * (left / far); far -= left; if (lit) { _dash[n++] = a; Stroke(_dash.AsSpan(0, n), ship, burns, strong); } lit = !lit; n = 0; _dash[n++] = a; left = (lit ? AskOn : AskOff) * Pixel(); }
            left -= far; _dash[n++] = b; if (i == Samples - 1 && lit && n > 1) Stroke(_dash.AsSpan(0, n), ship, burns, strong);
        }
    }

    /// <summary>One stretch of a way: bright where the main engines burn, thin where the ship glides. It shows faintly through rocks, and not on the ship itself.</summary>
    void Stroke(ReadOnlySpan<Vector3> p, int ship, bool burns, float strong)
    {
        _ink.Line(p, (burns ? Way * 1.25f : Way * 0.55f) * strong, burns ? 3.4f : 1.5f); var here = _s.Ships[ship].Flight.Place(_clock); float off = _s.Ships[ship].Long * 0.55f; while (p.Length > 0 && p[0].DistanceTo(here) < off) p = p[1..]; _over.Line(p, (burns ? Way * 0.30f : Way * 0.16f) * strong, burns ? 2.6f : 1.4f);
    }

    /// <summary>The way that is on the screen, for a place beside the one it was worked out for: what the player saw when he clicked stays until the exact one is there.</summary>
    static Rules.Plan Bent(Rules.Plan p, (long X, long Y) to)
    {
        long dx = (to.X - p.Frames[^1].M.Xmm) * 1000, dy = (to.Y - p.Frames[^1].M.Ymm) * 1000; int n = p.Frames.Length; var frames = new Rules.Frame[n]; for (int i = 0; i < n; i++) { var m = p.Frames[i].M; double x = (i + 1.0) / n; m.X += (long)(dx * x); m.Y += (long)(dy * x); frames[i] = new Rules.Frame(m, p.Frames[i].T); }
        return new Rules.Plan { Frames = frames, Start = p.Start, LastBurn = p.LastBurn, Astern = p.Astern, Kind = p.Kind, GoalX = to.X, GoalY = to.Y, Bold = p.Bold };
    }

    // ---------------------------------------------------------------- the aids: guns, sight, lines of fire

    /// <summary>What the ship could do there: the reach of its guns with the sides that would fire, what it sees, who can shoot at whom. All of it hangs on the ghost and not on the place the answer was for; it comes up when the pointer slows down.</summary>
    void Aids(SpaceHost.Way w, float lit)
    {
        int ship = w.Order.Ship; if (_view.Ship(ship) == null || !_flows.TryGetValue(ship, out var f)) return; bool there = w.Ahead == 0 && Place(w.Plan.Rest).DistanceTo(f.At) < 60 + 3 * Pixel();
        if ((_sights || Shows1) && w.Sight.Count > 2) { bool same = f.Sight != null && f.SightFrom.DistanceTo(Place(w.Plan.Rest)) < 60; if (!same && f.Sees < 0.03f || there && same) { f.Sight = w.Sight; f.SightFrom = Place(w.Plan.Rest); same = true; } f.Sees = Mathf.MoveToward(f.Sees, there && same ? _calm : 0, _step * 6); if (f.Sees > 0) _ink.Line(f.Sight.Select(p => SpaceLog.Place(p.X, p.Y)).ToArray(), Pale * (0.6f * lit * f.Sees), 1.2f, true); }
        foreach (var l in w.Lines) { var (was, much) = f.Lines.GetValueOrDefault(l.Enemy); if (was != null && (was.Out != l.Out || was.Back != l.Back)) much = Math.Min(much, 0.3f); f.Lines[l.Enemy] = (l, much); }
        foreach (int foe in f.Lines.Keys.ToArray()) { var (l, much) = f.Lines[foe]; much = Mathf.MoveToward(much, w.Lines.Any(q => q.Enemy == foe) ? 1 : 0, _step * 6); if (much <= 0) { f.Lines.Remove(foe); continue; } f.Lines[foe] = (l, much); Fire(l, f.At, f.Nose, ship, lit * much * (0.35f + 0.65f * _calm)); }
    }
    /// <summary>How strong the thick arc of each side is that would fire from there.</summary>
    float[] Arcs(int ship, HashSet<Rules.GunArc> fire) { var f = _flows[ship]; for (int i = 0; i < f.Arcs.Length; i++) f.Arcs[i] = Mathf.MoveToward(f.Arcs[i], fire.Contains((Rules.GunArc)i) ? 1 : 0, _step * 6); return f.Arcs; }
}
