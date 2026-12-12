using Praedra.Core.Clock;

namespace Praedra.Core.TacticalBattle;

// Specials: the interdiction field and the Hold beam (tick step 2). rule: m7-battle-tactical §14.4, §15
public sealed partial class TacticalBattle
{
    /// <summary>Held by a Hold beam whose ship is still on the field. rule: m7-battle-tactical §15.2</summary>
    private bool HeldNow(U u) => u.HeldBy >= 0 && _u[u.HeldBy].OnField;

    /// <summary>At least one live, switched-on enemy interdiction field. rule: m7-battle-tactical §15.1</summary>
    private bool InterdictedNow(int s)
    {
        foreach (var e in _u) if (e.S != s && e.OnField && e.Interdicting) return true;
        return false;
    }

    /// <summary>The compass sector of a tile around the centre tile (the nearest of the 8 directions), or the centre. rule: m7-battle-tactical §15.1</summary>
    private static Compass HintOf(Tile t) => t.X == 0 && t.Y == 0 ? Compass.Centre : (Compass)Dirs.Toward(new Tile(0, 0), t);

    /// <summary>Tick step 2: interdiction status and hints, Hold beam checks and pulls, in id order. rule: m7-battle-tactical §Tick order, §15</summary>
    private void SpecialsTick()
    {
        // 15.1 interdiction: on, refreshed hint, off
        foreach (var u in _u)
        {
            bool live = u.OnField && u.Interdicting;
            if (live && !u.FieldLive)
            {
                u.Hint = HintOf(u.Anchor); u.HintTick = Tick;
                EmitInterdiction(u, true);
            }
            else if (live && Tick > u.HintTick && (Tick - u.HintTick) % _p.HintTicks == 0)
            {
                // refreshed every HintTicks, not when the ship moves; a changed sector is told again
                var h = HintOf(u.Anchor);
                if (h != u.Hint) { u.Hint = h; EmitInterdiction(u, true); }
            }
            else if (!live && u.FieldLive) EmitInterdiction(u, false);
            u.FieldLive = live;
        }
        for (int s = 0; s < 2; s++) TrapHint(s);

        // 15.2 Hold beams: holds that end, then holds that start, then pulls
        foreach (var h in _u)
        {
            if (h.Holding < 0) continue;
            var t = _u[h.Holding];
            bool keep = h.OnField && t.OnField && h.Hits[2] == 0 && h.Kind == OrderKind.HoldBeam && h.Target == t.Id && InBeam(h, t);
            if (!keep) LetGo(h);
        }
        foreach (var h in _u)
        {
            if (!h.OnField || h.Kind != OrderKind.HoldBeam || h.Holding >= 0) continue;
            if (h.Hits[2] > 0) { ClearOrder(h); continue; } // a damaged beam ends the order (counter above 0)
            var t = _u[h.Target];
            if (!t.OnField || HeldNow(t) || !InBeam(h, t)) continue; // one holder per ship: the second waits in position
            h.Holding = t.Id; h.HoldTick = Tick; t.HeldBy = h.Id;
            Emit(new HoldBeamOn(Tick, h.Id, t.Id), MaskOf(h.S));
            Emit(new HoldBeamOn(Tick, _seen[t.S][h.Id] ? h.Id : -1, t.Id), 1 << t.S);
        }
        foreach (var h in _u)
        {
            if (h.Holding < 0) continue;
            var t = _u[h.Holding];
            if (Tick > h.HoldTick && (Tick - h.HoldTick) % _p.PullTicks == 0 && !t.Stepping && !t.Turning) Pull(t, h);
        }
    }

    /// <summary>Own side and observer: one event per field. The trapped side hears only of its single entry (TrapHint). rule: m7-battle-tactical §15.4</summary>
    private void EmitInterdiction(U u, bool on)
    {
        if (on) Emit(new InterdictionOn(Tick, u.Id, SideOf(u.S), u.Hint), MaskOf(u.S));
        else Emit(new InterdictionOff(Tick, u.Id, SideOf(u.S)), MaskOf(u.S));
    }

    /// <summary>
    /// The trapped side's single entry (Admiral on #585 and #587): the live enemy field nearest its capital ships on the field (squared anchor
    /// distance, the smallest over its ships; with none, to the centre; ties lowest id) and the sector of that field's anchor. It is chosen when
    /// the first field comes on and chosen again only every HintTicks counted from that tick, never when the nearest field changes in between,
    /// so its timing tells nothing; the direction may flip at a refresh. The trapped side hears InterdictionOn when the entry appears or a
    /// refresh changes its hint, InterdictionOff when the last field goes. rule: m7-battle-tactical §15.1, §15.4
    /// </summary>
    private void TrapHint(int s)
    {
        int o = 1 - s;
        bool any = false;
        foreach (var f in _u) if (f.S == o && f.FieldLive) { any = true; break; }
        if (!any)
        {
            if (_trapUnit[s] >= 0) Emit(new InterdictionOff(Tick, _seen[s][_trapUnit[s]] ? _trapUnit[s] : -1, SideOf(o)), 1 << s);
            _trapUnit[s] = -1;
            return;
        }
        bool fresh = _trapUnit[s] < 0;
        if (fresh) _trapStart[s] = Tick;
        else if ((Tick - _trapStart[s]) % _p.HintTicks != 0) return;
        int best = -1;
        long bestD = long.MaxValue;
        foreach (var f in _u)
        {
            if (f.S != o || !f.FieldLive) continue;
            long d = long.MaxValue;
            foreach (var m in _u)
                if (m.S == s && m.OnField && !m.C.IsSquadron) { long dx = m.Anchor.X - f.Anchor.X, dy = m.Anchor.Y - f.Anchor.Y; d = Math.Min(d, dx * dx + dy * dy); }
            if (d == long.MaxValue) d = (long)f.Anchor.X * f.Anchor.X + (long)f.Anchor.Y * f.Anchor.Y;
            if (d < bestD) { bestD = d; best = f.Id; } // id order: ties keep the lowest id
        }
        var h = HintOf(_u[best].Anchor);
        bool tell = fresh || h != _trapHint[s];
        _trapUnit[s] = best; _trapHint[s] = h; _trapTick[s] = Tick;
        if (tell) Emit(new InterdictionOn(Tick, _seen[s][best] ? best : -1, SideOf(o), h), 1 << s);
    }

    /// <summary>The target is in sight of the holder's side and within beam reach, nearest footprint tiles with a line clear of debris (QA-151). rule: m7-battle-tactical §4.8, §15.2</summary>
    private bool InBeam(U h, U t) =>
        _seen[h.S][t.Id] && NearPair(h.Tiles, h.Id, t.Tiles, t.Id, (x, y) => _field.Clear(x, y)) is (Tile f, Tile a) && Field.Within(f, a, h.C.HoldBeamReach);

    private void LetGo(U h)
    {
        var t = _u[h.Holding];
        h.Holding = -1;
        if (t.HeldBy == h.Id) t.HeldBy = -1;
        Emit(new HoldBeamOff(Tick, h.Id, t.Id), MaskOf(h.S));
        Emit(new HoldBeamOff(Tick, _seen[t.S][h.Id] ? h.Id : -1, t.Id), 1 << t.S);
        // the freed ship takes up its order again from where the pull left it
        if (t.OnField && !t.Stepping && !t.Turning && t.Countdown < 0) Replan(t, false);
    }

    /// <summary>One step straight toward the holder: the neighbour anchor that most reduces the footprint distance (ties neighbour order), if its
    /// tiles are free; none once the two stand next to each other. A countdown under way is cancelled: the ship must reach an edge again. rule: m7-battle-tactical §15.2</summary>
    private void Pull(U t, U h)
    {
        long now = FootDist2(t.Tiles, h.Tiles);
        if (now <= 2) return; // next to the holder (a diagonal neighbour counts)
        int bestDir = -1; long best = now; List<Tile>? bestFoot = null;
        for (int d = 0; d < 8; d++)
        {
            var n = new Tile(t.Anchor.X + Dirs.Dx[d], t.Anchor.Y + Dirs.Dy[d]);
            var foot = Foot(t.C, n, t.Facing);
            if (!foot.All(x => FreeFor(t, x))) continue;
            if (Dirs.Diagonal(d) && !CornerOk(t.Anchor, n)) continue;
            long nd = FootDist2(foot, h.Tiles);
            if (nd < best) { best = nd; bestDir = d; bestFoot = foot; }
        }
        if (bestDir < 0) return;
        foreach (var x in t.Tiles) if (_occ[_field.Idx(x)] == t.Id + 1) _occ[_field.Idx(x)] = 0;
        Unreserve(t);
        t.Anchor = new Tile(t.Anchor.X + Dirs.Dx[bestDir], t.Anchor.Y + Dirs.Dy[bestDir]);
        t.Tiles = bestFoot!;
        Mark(t);
        t.SightAnchor = new Tile(int.MinValue, 0);
        t.Path.Clear(); t.PathIdx = 0; t.HasPlanAim = false; t.HasClaim = false; t.Wait = 0;
        if (t.Countdown >= 0) { t.Countdown = -1; t.CountBlocked = false; }
    }

    private static long FootDist2(IReadOnlyList<Tile> a, IReadOnlyList<Tile> b)
    {
        long best = long.MaxValue;
        foreach (var x in a) foreach (var y in b) best = Math.Min(best, Field.Dist2(x, y));
        return best;
    }
}
