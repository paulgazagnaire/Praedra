using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// Specials on screen (Admiral, after #584; rules lead's Step 4 #583 and Step 5 #585). Everything comes from the engine's view and events:
// - the interdiction field (m7-battle-tactical §15.1): a ship with a gravity well switches it on or off from its panel. It covers the whole field,
//   so the field's rim turns violet for both sides; rings breathe round the interdictor; the trapped side gets a banner and an arrow on the rim
//   toward the sector the field comes from (refreshed every 10 s by the engine, not when the ship moves).
// - the Hold beam (§15.2): "Hold beam" in the panel, then a right click on an enemy ship. The beam is drawn while it holds; the held ship's
//   anchor moves one tile every 3 s and the screen slides it there instead of jumping.
// - the jump countdown (§14.3): a ring that fills over every ship counting down, enemies included, "blocked" when a field or a beam stops it.
// - retreat to a chosen edge (§14.3): with Retreat armed, the edge tiles light up and a right click on one sends the picked ships out there.
// - a computer admiral breaking off (§16.4): a banner when the event arrives.
public partial class TacticalScreen
{
    /// <summary>The Hold beam waits for a right click on an enemy ship (set by the panel's Hold beam button).</summary>
    bool _holdArmed;
    /// <summary>Exits picked by a right click on an edge tile, until the engine's path shows them (unit, edge tile).</summary>
    readonly Dictionary<int, Tile> _exits = new();
    /// <summary>A side's fleet breaking off, and the tick the screen heard it (the banner keeps it 15 battle seconds).</summary>
    (Side side, int tick)? _breakOff;
    /// <summary>Each side's break-off as the engine told it (reason, and the enemy capital ship it names), for the feed, banner and report.</summary>
    readonly BreakingOff[] _breakOffSaid = new BreakingOff[2];
    /// <summary>Ships told to be covering their fleet's withdrawal (CoveringWithdrawal).</summary>
    readonly HashSet<int> _covering = new();

    /// <summary>What a break-off says (Admiral on #609): the hit it names ("After destroying your Warrant 2, the Collective breaks off"),
    /// or "The Collective refuses battle". No full stop: the feed adds one, the banner its own end.</summary>
    string BreakOffWords(BreakingOff b)
    {
        string who = Blue(b.Side) ? "your fleet" : TacticalLook.SideName(b.Side);
        string hit = b.Hit < 0 ? null : (IsYours(b.Hit) ? "your " : "") + (_names.TryGetValue(b.Hit, out var n) ? n : b.HitClass ?? NameOf(b.Hit));
        return b.Reason switch
        {
            BreakOffReason.Refused => $"{Cap(who)} refuses battle",
            // it hit something and left (rules lead #611 FiredAndLeft): never "refuses battle" (Admiral)
            BreakOffReason.FiredAndLeft => $"{Cap(who)} breaks off {_firedSaid[(int)b.Side] ??= FiredWordsNow(b.Side)}",
            // a Beaten leave with no ship lost: it fired, then left outmatched (#611; before any shot it is Refused, #616): the Admiral's words
            BreakOffReason.Beaten when LostNoShip(b.Side) => $"{Cap(who)} breaks off: it is badly outmatched",
            BreakOffReason.Beaten => $"{Cap(who)} is beaten and breaks off",
            BreakOffReason.AfterHit or BreakOffReason.Late when hit != null => $"After {(b.HitDestroyed ? "destroying" : "crippling")} {hit}, {who} breaks off",
            _ => $"{Cap(who)} breaks off",
        };
    }
    /// <summary>"after hitting your Decree 2" (the other side's ship that side s's salvos hit most, as this screen was told of them), else
    /// "after an exchange of fire" (Admiral, 2026-12-13: a side that fired never "refused battle").</summary>
    string FiredWords(Side s) => _firedSaid[(int)s] ?? FiredWordsNow(s);
    /// <summary>The words the feed used when side s broke off, kept so the banner and report name the same ship (the hits on its way out
    /// can change which ship was hit most). Null until then.</summary>
    readonly string[] _firedSaid = new string[2];

    string FiredWordsNow(Side s)
    {
        var hit = _salvoLog.Where(x => x.Hits > 0 && IsYours(x.Shooter) == Blue(s) && IsYours(x.Target) != Blue(s))
            .GroupBy(x => x.Target).Select(g => (Id: g.Key, Hits: g.Sum(x => x.Hits))).OrderByDescending(x => x.Hits).ThenBy(x => x.Id).ToList();
        if (hit.Count == 0) return "after an exchange of fire";
        int id = hit[0].Id;
        return $"after hitting {(IsYours(id) ? "your " : "the ")}{NameOf(id)}";
    }

    /// <summary>Side s has lost no ship. Once the battle has ended (an enemy's Beaten reaches you only then, §16.5.8) the engine's CostLost
    /// answers, the same source as the ending banner and the report, so the three never disagree; during play (your own fleet's break-off,
    /// or watching) the kills this screen was told of: every loss of your own side is told to you.</summary>
    bool LostNoShip(Side s) => _b.Result is TacticalResult r ? r.CostLost[(int)s] == 0 : !_killLog.Any(k => IsYours(k.Unit) == Blue(s));
    const int BreakOffShown = 150;
    /// <summary>Seconds a pulled ship takes to slide one tile on screen (the engine moves it in one tick, every 3 s).</summary>
    const float SlideSeconds = 1.2f;

    ImmediateMesh _spec, _specFill;
    List<Tile> _edges;

    void BuildSpecials()
    {
        _spec = new ImmediateMesh();
        _world.AddChild(new MeshInstance3D { Name = "Specials", Mesh = _spec, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _specFill = new ImmediateMesh();
        _world.AddChild(new MeshInstance3D { Name = "SpecialsFill", Mesh = _specFill, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _edges = _b.Field.Tiles.Where(_b.Field.IsEdge).OrderBy(t => t.Y).ThenBy(t => t.X).ToList();
    }

    public static readonly Color Violet = new("b48cff");
    public static readonly Color Beam = new("7fe8d8");

    bool HasWell(UnitView u) => !u.IsSquadron && (Class(u.ClassName)?.GravityWell ?? 0) > 0;
    bool HasHoldBeam(UnitView u) => !u.IsSquadron && Class(u.ClassName) is TClass c && c.HoldBeamPower >= _p.HoldBeamMinPower && c.HoldBeamReach > 0;
    int BeamReach(UnitView u) => Class(u.ClassName)?.HoldBeamReach ?? 0;

    /// <summary>An enemy interdiction field is on against this side (your ships cannot jump out).</summary>
    bool Trapped => _you != null && !_fogOff ? _view.Interdicted.Count > 0 : _you is Side me && _b.View(me).Interdicted.Count > 0;
    IReadOnlyList<InterdictionHint> TrapHints => _you is Side me ? (_fogOff ? _b.View(me).Interdicted : _view.Interdicted) : Array.Empty<InterdictionHint>();

    /// <summary>A unit's jump countdown is stopped now: an enemy field is on against its side, or a Hold beam holds it (§14.4).</summary>
    bool JumpBlocked(UnitView u) =>
        u.HeldBy != -1 || AllUnits.Any(x => x.Side != u.Side && x.Interdicting) || (Blue(u.Side) && Trapped);

    static string CompassWords(Compass c) => c switch
    {
        Compass.N => "north", Compass.NE => "north-east", Compass.E => "east", Compass.SE => "south-east",
        Compass.S => "south", Compass.SW => "south-west", Compass.W => "west", Compass.NW => "north-west", _ => "centre of the field",
    };

    /// <summary>Where a compass sector lies on the field, as a unit vector on the ground: one of the 6 hex directions (N, NE, SE, S, SW, NW;
    /// the engine never sends E or W). rule: m7-battle-tactical §15.1</summary>
    static Vector3 CompassVector(Compass c)
    {
        int d = Array.IndexOf(Dirs.AsCompass, c);
        return d >= 0 ? TacticalLook.FacingVector(d) : TacticalLook.Bearing(c == Compass.E ? 90f : 270f);
    }

    // ---------------------------------------------------------------- orders

    /// <summary>Interdiction field on or off for each picked ship with a gravity well (m7-battle-tactical §11 Special, §15.1).</summary>
    public void OrderInterdiction(IEnumerable<int> ships, bool on)
    {
        foreach (var id in ships) Send(new InterdictionOrder(id, on), $"{NameOf(id)} interdiction {(on ? "on" : "off")}");
    }

    /// <summary>Hold beam on an enemy ship (Target -1 lets go). rule: m7-battle-tactical §11 Special, §15.2</summary>
    public long OrderHoldBeam(int ship, int target) =>
        Send(new HoldBeamOrder(ship, target), target < 0 ? $"{NameOf(ship)} let go" : $"{NameOf(ship)} Hold beam on {NameOf(target)}");

    /// <summary>Retreat by a chosen edge: each picked ship gets its own edge tile, the nearest free ones to the tile you clicked (known debris
    /// left out), so they do not queue on one tile. rule: m7-battle-tactical §14.3 (RetreatOrder.Edges)</summary>
    public long OrderRetreatTo(Tile clicked)
    {
        var ids = PickedOwn().Where(u => !u.IsSquadron).Select(u => u.Id).OrderBy(x => x).ToList();
        if (PickedOwn().Any(u => u.IsSquadron)) Feed("Squadrons cannot jump out on their own: recall them to a carrier before it leaves.", TacticalLook.Warn);
        if (ids.Count == 0) return -1;
        var known = new HashSet<Tile>(_view.KnownDebris);
        var free = _edges.Where(t => !known.Contains(t)).OrderBy(t => Field.Dist2(t, clicked)).ThenBy(t => t.Y).ThenBy(t => t.X).ToList();
        if (free.Count == 0) return -1;
        var edges = new List<Tile>();
        for (int i = 0; i < ids.Count; i++) edges.Add(free[Math.Min(i * 2, free.Count - 1)]); // every other edge tile: big hulls need room
        for (int i = 0; i < ids.Count; i++) _exits[ids[i]] = edges[i];
        return Send(new RetreatOrder(ids, edges), $"retreat by the edge at {clicked}");
    }

    /// <summary>A right click while Retreat is armed (on an edge tile) or the Hold beam is armed (on an enemy ship). True when it was used.</summary>
    bool SpecialRightClick(Vector2 at)
    {
        if (_holdArmed)
        {
            int target = PickAt(at);
            if (target < 0 && Ground(at) is Vector3 g0 && _view.Markers.FirstOrDefault(m => m.Tiles.Contains(TacticalLook.TileAt(g0))) is MarkerView mk) target = mk.Id;
            if (target >= 0 && !IsYours(target))
            {
                foreach (var u in PickedOwn().Where(HasHoldBeam)) OrderHoldBeam(u.Id, target);
                _holdArmed = false; _viewDirty = true;
                return true;
            }
            // armed: a right click that finds no enemy ship stays an aim (it never becomes a move); Esc or a new pick drops it (Admiral, #604)
            CursorNote("Hold beam: right-click an enemy ship (Esc cancels)", TacticalLook.Danger);
            return true;
        }
        if (_retreatArmed && Ground(at) is Vector3 g && TacticalLook.TileAt(g) is var t && _b.Field.In(t) && _b.Field.IsEdge(t))
        {
            _retreatArmed = false; _viewDirty = true;
            OrderRetreatTo(t);
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- events

    void OnSpecialEvent(TacticalEvent e)
    {
        switch (e)
        {
            case InterdictionOn on when Blue(on.By):
                Feed($"{NameOf(on.Unit)}'s interdiction field is on: no enemy ship can jump out anywhere on the field.", Ui.Text2);
                break;
            case InterdictionOn on:
                PlayUi("alarm-interdiction", -6);
                Feed(on.Unit >= 0 ? $"Enemy interdiction field from {NameOf(on.Unit)}: your ships cannot jump out until it is off or destroyed."
                    : $"Enemy interdiction field: your ships cannot jump out. It comes from the {CompassWords(on.Hint)} of the field.", TacticalLook.Danger);
                break;
            case InterdictionOff off:
                Feed(Blue(off.By) ? $"{NameOf(off.Unit)}'s interdiction field is off." : "An enemy interdiction field is off.", Ui.Text2);
                break;
            case HoldBeamOn h:
                PlayUi("alarm-interdiction", -10);
                if (IsYours(h.Target)) Feed($"{NameOf(h.Target)} is caught in {(h.Holder >= 0 ? NameOf(h.Holder) + "'s" : "an unseen ship's")} Hold beam: it cannot move or jump out, and it is pulled in.", TacticalLook.Danger);
                else Feed($"{NameOf(h.Holder)} holds {NameOf(h.Target)} in its Hold beam and pulls it in.", IsYours(h.Holder) ? Ui.Good : TacticalLook.Enemy);
                break;
            case HoldBeamOff h:
                Feed(IsYours(h.Target) ? $"{NameOf(h.Target)} is free of the Hold beam." : $"{NameOf(h.Holder)} let go of {NameOf(h.Target)}.", Ui.Text2);
                break;
            case CountdownBlocked c when IsYours(c.Unit):
                PlayUi("alarm-interdiction", -6);
                Feed($"{NameOf(c.Unit)}'s jump was stopped: {(c.Cause == BlockCause.Interdiction ? "an enemy interdiction field is on" : "a Hold beam holds it")}. The countdown starts again once it is free.", TacticalLook.Danger);
                break;
            case CountdownBlocked c:
                Feed($"{NameOf(c.Unit)}'s jump was stopped by {(c.Cause == BlockCause.Interdiction ? "the interdiction field" : "the Hold beam")}.", Ui.Good);
                break;
            case BreakingOff b:
                _breakOff = (b.Side, b.Tick);
                _breakOffSaid[(int)b.Side] = b;
                PlayUi("alarm-sighted", -4);
                Feed(BreakOffWords(b) + ".", Blue(b.Side) ? Ui.Text2 : TacticalLook.Warn);
                _bannerTick = -1;
                break;
            case CoveringWithdrawal cw:
                // the ship that cannot get out turns to fight while its fleet leaves (rules lead #609, §16.4.11)
                _covering.Add(cw.Unit);
                Feed($"{NameOf(cw.Unit)} is covering the withdrawal.", IsYours(cw.Unit) ? Ui.Text2 : TacticalLook.Warn);
                break;
        }
    }

    static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    void PlayAtUnit(string sound, int id, float db) { if (_draw.TryGetValue(id, out var d) && d.Visible) PlayAt(sound, d.Shown, db); }

    // ---------------------------------------------------------------- banner lines (Warnings.cs calls this)

    void SpecialBannerLines(List<(string text, Color c)> lines, ref bool danger)
    {
        if (_view.Phase != Phase.Running || _ended) return;
        // a computer admiral breaking off (Steam: a fleeing enemy the player is not told about is hated)
        if (_breakOff is (Side bs, int at) && _view.Tick - at < BreakOffShown)
            lines.Add((_breakOffSaid[(int)bs] is BreakingOff said ? BreakOffWords(said) + ": it heads for the edge to jump out." : $"{Cap(TacticalLook.SideName(bs))} fleet is breaking off.", Ui.Warn));
        // trapped: an enemy field covers the whole field
        var hints = TrapHints;
        if (hints.Count > 0)
        {
            var h = hints.OrderByDescending(x => x.Unit).First();
            // the arrow on the rim carries the bearing's freshness (Admiral, #589 review)
            string from = h.Unit >= 0 ? $"from {NameOf(h.Unit)}" : h.Hint == Compass.Centre ? "somewhere near the centre" : $"somewhere to the {CompassWords(h.Hint)}";
            bool waiting = _own.Any(u => Mine(u) && u.CountdownTicksLeft >= 0);
            lines.Add(($"Enemy interdiction field, {from}. No ship of yours can jump until it is off or destroyed.", waiting ? TacticalLook.Danger : Ui.Warn));
            danger |= waiting;
        }
        // your ships held by a Hold beam
        var held = _own.Where(u => Mine(u) && u.HeldBy != -1).ToList();
        if (held.Count > 0)
        {
            lines.Add(($"{string.Join(", ", held.Take(3).Select(u => NameOf(u.Id)))}{(held.Count > 3 ? $" and {held.Count - 3} more" : "")} {(held.Count == 1 ? "is" : "are")} held by a Hold beam: no moving, no jumping out. Damage or destroy the holder.", TacticalLook.Danger));
            danger = true;
        }
    }

    // ---------------------------------------------------------------- drawing in the field (each frame)

    void DrawSpecials()
    {
        _spec.ClearSurfaces();
        _specFill.ClearSurfaces();
        float now = (float)Time.GetTicksMsec() / 1000f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(now * 4f);
        int lines = 0, fills = 0;
        _spec.SurfaceBegin(Mesh.PrimitiveType.Lines, TacticalLook.Over);
        _specFill.SurfaceBegin(Mesh.PrimitiveType.Triangles, TacticalLook.Lines);

        // the interdiction field covers the whole field: the rim turns violet while any field is on, for both sides
        var fields = AllUnits.Where(u => u.Interdicting).ToList();
        var hints = TrapHints;
        if (fields.Count > 0 || hints.Count > 0)
        {
            float r = RimRadius(_b.Field);
            // a band, not a hairline (Admiral, #589 review: too thin to notice at play zoom)
            fills += Band(_specFill, Vector3.Zero, r - 120, r + 380, new Color(Violet, 0.22f + 0.18f * pulse), 160, 3);
            for (int k = 0; k < 2; k++) lines += Circle(_spec, Vector3.Zero, r + k * 260, new Color(Violet, 0.75f + 0.2f * pulse), 160, 6);
            // rings breathing out of each interdictor you see
            foreach (var u in fields)
                if (_draw.TryGetValue(u.Id, out var d) && d.Visible)
                    for (int k = 0; k < 3; k++)
                    {
                        float ph = (now * 0.5f + k / 3f) % 1f;
                        lines += Circle(_spec, d.Shown, TacticalLook.T * (0.8f + 2.6f * ph), new Color(Violet, 0.6f * (1 - ph)), 48, 8);
                    }
            // the trapped side's hint: an arrow on the rim toward the sector the field comes from (an unseen interdictor only)
            foreach (var h in hints.Where(x => x.Unit < 0 && x.Hint != Compass.Centre))
            {
                var dir = CompassVector(h.Hint);
                var side = new Vector3(-dir.Z, 0, dir.X);
                var tip = dir * (r - 300);
                float s = 900;
                for (int k = 0; k < 3; k++)
                {
                    var c = tip - dir * (k * 520 + 520 * ((now * 0.8f) % 1f));
                    var col = new Color(Violet, 0.9f - 0.25f * k);
                    _spec.SurfaceSetColor(col);
                    _spec.SurfaceAddVertex(c - dir * s * 0.6f - side * s * 0.6f + Vector3.Up * 8); _spec.SurfaceAddVertex(c + Vector3.Up * 8);
                    _spec.SurfaceAddVertex(c + Vector3.Up * 8); _spec.SurfaceAddVertex(c - dir * s * 0.6f + side * s * 0.6f + Vector3.Up * 8);
                    lines += 2;
                }
            }
        }

        // Hold beams: a pale beam from the holder to the held ship, with pulses running toward the holder (the pull)
        foreach (var h in AllUnits.Where(u => u.Holding >= 0))
        {
            if (!_draw.TryGetValue(h.Id, out var dh) || !dh.Visible || !_draw.TryGetValue(h.Holding, out var dt) || !dt.Visible) continue;
            var a = dh.Shown + Vector3.Up * 90; var b = dt.Shown + Vector3.Up * 90;
            var across = (b - a).Cross(Vector3.Up).Normalized() * 70;
            // a ribbon you can see at play zoom (Admiral, #589 review), its edges bright, a core line in the middle
            var w = across * 2.4f;
            _specFill.SurfaceSetColor(new Color(Beam, 0.22f + 0.15f * pulse));
            _specFill.SurfaceAddVertex(a - w); _specFill.SurfaceAddVertex(b - w); _specFill.SurfaceAddVertex(b + w);
            _specFill.SurfaceAddVertex(a - w); _specFill.SurfaceAddVertex(b + w); _specFill.SurfaceAddVertex(a + w);
            fills += 2;
            _spec.SurfaceSetColor(new Color(Beam, 0.75f + 0.25f * pulse));
            _spec.SurfaceAddVertex(a + w); _spec.SurfaceAddVertex(b + w);
            _spec.SurfaceAddVertex(a - w); _spec.SurfaceAddVertex(b - w);
            _spec.SurfaceAddVertex(a); _spec.SurfaceAddVertex(b);
            lines += 3;
            for (int k = 0; k < 4; k++)
            {
                float ph = 1f - (now * 0.7f + k / 4f) % 1f;
                var p = a.Lerp(b, ph);
                var along = (a - b).Normalized() * 160;
                _spec.SurfaceSetColor(new Color(Beam, 0.95f));
                _spec.SurfaceAddVertex(p + w * 1.4f); _spec.SurfaceAddVertex(p + along);
                _spec.SurfaceAddVertex(p + along); _spec.SurfaceAddVertex(p - w * 1.4f);
                lines += 2;
            }
        }

        // retreat armed: the edge tiles you can pick light up
        if (_retreatArmed)
        {
            var known = new HashSet<Tile>(_view.KnownDebris);
            foreach (var t in _edges)
            {
                if (known.Contains(t)) continue;
                bool hov = _hover == t;
                TacticalLook.TileFill(_specFill, TacticalLook.World(t), new Color(Ui.Warn, hov ? 0.35f : 0.06f + 0.06f * pulse), 0.92f, 2f);
                TacticalLook.TileOutline(_spec, TacticalLook.World(t), new Color(Ui.Warn, hov ? 0.95f : 0.45f), 0.92f, 4f);
                fills++; lines++;
            }
        }
        // where your retreating ships leave: the engine's planned exit (the last tile of the path), or the edge you picked until it plans
        foreach (var u in _own.Where(u => Mine(u) && u.Order == OrderKind.Retreat || u.CountdownTicksLeft >= 0 && Mine(u)))
        {
            Tile? exit = u.CountdownTicksLeft >= 0 ? u.Anchor : u.Path is { Count: > 0 } p ? p[^1] : _exits.TryGetValue(u.Id, out var e) ? e : null;
            if (exit is not Tile x) continue;
            var c = TacticalLook.World(x);
            TacticalLook.TileOutline(_spec, c, new Color(Ui.Warn, 0.85f), 0.8f, 5f);
            var outw = c.Length() > 1 ? c.Normalized() : Vector3.Forward;
            TacticalLook.Chevron(_spec, c + outw * 120, TacticalLook.FacingOf(outw), new Color(Ui.Warn, 0.95f), 0.3f, 6f);
            lines += 2;
        }
        foreach (var id in _exits.Keys.ToList())
            if (Unit(id) is not UnitView u || u.Order != OrderKind.Retreat && u.CountdownTicksLeft < 0) _exits.Remove(id);

        // the picked ship's firing sides, as outlines (Field.cs fills them faintly)
        foreach (var (a, b, c) in _arcLines) { _spec.SurfaceSetColor(c); _spec.SurfaceAddVertex(a); _spec.SurfaceAddVertex(b); lines++; }

        if (lines == 0) { _spec.SurfaceSetColor(Colors.Transparent); _spec.SurfaceAddVertex(Vector3.Zero); _spec.SurfaceAddVertex(Vector3.Zero); }
        if (fills == 0) { _specFill.SurfaceSetColor(Colors.Transparent); _specFill.SurfaceAddVertex(Vector3.Zero); _specFill.SurfaceAddVertex(Vector3.Zero); _specFill.SurfaceAddVertex(Vector3.Zero); }
        _spec.SurfaceEnd();
        _specFill.SurfaceEnd();
    }

    static int Band(ImmediateMesh im, Vector3 c, float r0, float r1, Color col, int n, float y)
    {
        im.SurfaceSetColor(col);
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.Tau / n, a1 = (i + 1) * Mathf.Tau / n;
            Vector3 P(float r, float a) => c + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            im.SurfaceAddVertex(P(r0, a0)); im.SurfaceAddVertex(P(r1, a0)); im.SurfaceAddVertex(P(r1, a1));
            im.SurfaceAddVertex(P(r0, a0)); im.SurfaceAddVertex(P(r1, a1)); im.SurfaceAddVertex(P(r0, a1));
        }
        return n;
    }

    static int Circle(ImmediateMesh im, Vector3 c, float r, Color col, int n, float y)
    {
        im.SurfaceSetColor(col);
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.Tau / n, a1 = (i + 1) * Mathf.Tau / n;
            im.SurfaceAddVertex(c + new Vector3(Mathf.Cos(a0) * r, y, Mathf.Sin(a0) * r));
            im.SurfaceAddVertex(c + new Vector3(Mathf.Cos(a1) * r, y, Mathf.Sin(a1) * r));
        }
        return n;
    }

    /// <summary>Jump countdowns over the markers (yours and the enemy's: a jump spooling up is seen by both, §18.2): a ring that fills to the
    /// jump, the seconds left, "blocked" while a field or a beam stops it. Drawn on the overlay; the script reads what was drawn.</summary>
    public readonly List<string> CountdownsShown = new();
    /// <summary>Your ships that were told to back out (BackingOut), with the tick: "backing out" shows over them while they step astern.</summary>
    readonly Dictionary<int, int> _backingOut = new();
    /// <summary>The "backing out" notices drawn this frame (ship names; the script reads them).</summary>
    public readonly List<string> BackingShown = new();

    void PaintSpecials(CanvasItem ci, Font font)
    {
        CountdownsShown.Clear();
        foreach (var d in _draw.Values)
        {
            if (!d.Visible || d.Gone || d.Squad || MarkerAt(d) is not Vector2 p) continue;
            var u = Unit(d.Id);
            if (u == null || u.CountdownTicksLeft < 0) continue;
            bool blocked = JumpBlocked(u);
            float r = TacticalLook.MarkerSize(d.C?.Size ?? SizeClass.Medium) + 9;
            float done = _p.JumpTicks <= 0 ? 1 : 1f - (float)u.CountdownTicksLeft / _p.JumpTicks;
            var col = blocked ? TacticalLook.Danger : Blue(u.Side) ? TacticalLook.YouLight : TacticalLook.EnemyLight;
            ci.DrawArc(p, r, 0, Mathf.Tau, 40, new Color(0, 0, 0, 0.8f), 5);
            ci.DrawArc(p, r, 0, Mathf.Tau, 40, new Color(col, 0.25f), 3);
            if (!blocked) ci.DrawArc(p, r, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * Math.Clamp(done, 0, 1), 40, col, 3);
            // a carrier whose countdown is over waits up to 10 s for its recalled wing (§14.3, QA-152)
            string text = blocked ? "jump blocked" : u.WaitingForWing ? "waiting for wing" : $"jump {Countdown(u.CountdownTicksLeft)}";
            Text(ci, font, p + new Vector2(-30, -r - 8), text, col);
            CountdownsShown.Add($"{NameOf(u.Id)}: {text}");
        }
        // backing out: one of your capital ships with no way forward steps one hex astern at half speed (#596); the words show while it
        // steps astern and for a moment after the event, never on an enemy (the event is the owner's only)
        BackingShown.Clear();
        foreach (var (id, tick) in _backingOut.OrderBy(x => x.Key).ToList())
        {
            var u = Unit(id);
            if (u == null || !_draw.TryGetValue(id, out var d) || d.Gone) { _backingOut.Remove(id); continue; }
            var step = TacticalLook.World(u.StepTo) - TacticalLook.World(u.StepFrom);
            bool astern = u.StepFrom != u.StepTo && step.Dot(TacticalLook.FacingVector(u.Facing)) < 0;
            if (!astern && _view.Tick - tick > 20) { _backingOut.Remove(id); continue; }
            if (MarkerAt(d) is not Vector2 p) continue;
            float r = TacticalLook.MarkerSize(d.C?.Size ?? SizeClass.Medium) + 9;
            Text(ci, font, p + new Vector2(-34, r + 22), "backing out", TacticalLook.Warn);
            BackingShown.Add(NameOf(id));
        }
        PaintUnderFire(ci, font);
        // the trapped side's hint in words, at the arrow on the rim
        foreach (var h in TrapHints.Where(x => x.Unit < 0 && x.Hint != Compass.Centre))
        {
            var at3 = CompassVector(h.Hint) * ((_b.Field.Radius - 1.5f) * TacticalLook.T);
            if (_cam.IsPositionBehind(at3)) continue;
            Text(ci, font, _cam.UnprojectPosition(at3) + new Vector2(-70, 24), "interdictor this way", Violet);
        }
    }

    // ---------------------------------------------------------------- the panel: specials of the picked ships

    void SpecialRows(List<UnitView> picked)
    {
        var wells = picked.Where(HasWell).ToList();
        var beams = picked.Where(HasHoldBeam).ToList();
        foreach (var u in picked.Where(u => u.HeldBy != -1))
            _unitBox.AddChild(Ui.Label($"{NameOf(u.Id)} is held by {(u.HeldBy >= 0 ? NameOf(u.HeldBy) + "'s" : "an unseen ship's")} Hold beam: it cannot move or jump out.", null, TacticalLook.Danger, 13));
        if (wells.Count == 0 && beams.Count == 0) return;
        var row = _actionRow;
        if (wells.Count > 0)
        {
            bool on = wells.All(u => u.Interdicting);
            row.AddChild(Ui.Button(on ? "Interdiction: on" : "Interdiction: off", () => OrderInterdiction(wells.Select(u => u.Id), !on),
                "The gravity well covers the whole field: while it is on, no enemy ship can jump out anywhere. The enemy is told it is on and roughly where it comes from. Destroy the interdictor to break it."));
        }
        if (beams.Count > 0)
        {
            var holding = beams.Where(u => u.Holding >= 0 || u.Order == OrderKind.HoldBeam).ToList();
            row.AddChild(Ui.Button(_holdArmed ? "Hold beam: right-click a ship" : "Hold beam", () => { _holdArmed = !_holdArmed; _viewDirty = true; },
                $"Then right-click an enemy ship smaller than this one (no squadrons). It closes to {BeamReach(beams[0])} tiles, holds it (no moving, no jumping out) and pulls it in, one tile every {_p.PullTicks / 10} s."));
            if (holding.Count > 0) row.AddChild(Ui.Button("Let go", () => { foreach (var u in holding) OrderHoldBeam(u.Id, -1); }, "Switch the Hold beam off."));
        }
    }

    /// <summary>The notes under the action row: Hold beam armed, interdiction field on.</summary>
    void SpecialNotes(List<UnitView> picked)
    {
        var wells = picked.Where(HasWell).ToList();
        if (_holdArmed && picked.Any(HasHoldBeam)) _unitBox.AddChild(Ui.Label("Hold beam ready: right-click an enemy ship. Esc to cancel.", null, Beam, 13));
        if (wells.Any(u => u.Interdicting)) _unitBox.AddChild(Ui.Label("Interdiction field on: no enemy ship can jump out.", null, Violet, 13));
    }
}
