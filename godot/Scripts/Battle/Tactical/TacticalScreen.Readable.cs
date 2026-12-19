using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.TacticalBattle;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// The readability pass (Admiral, after the film strips: "at which second could a player not tell what is happening, who is winning, or what to
// do next"). Drawing only, from the view and the events the side may know (m7-battle-tactical §18.2, §18.4): nothing here reads the engine's
// hidden state, so an enemy you have not seen counts for nothing.
// 1 who is winning: the fight bar under the clock (your strength on the field against the enemy strength you have seen), a losses line, and
//   roster rows that flash when hit with the hurt ships on top (Hud);
// 2 fire from the dark: a struck ship of yours rings red for 3 s and the feed says so once; the shots fall from above, not from a made-up side;
// 3 the furball: at play zoom a squadron is one marker (arrow, bomber bar, craft count, strength bar) and its count visibly drops;
// 5 hulls tinted by side, wrecks dark at play zoom, a shield flare never bigger than its ship (Wrecks);
// 6 "Go to the fight": G and a camera button, centres on the latest exchange of fire you saw.
public partial class TacticalScreen
{
    // ---------------------------------------------------------------- 1. who is winning

    /// <summary>Every unit of yours the view has shown: its full strength (hull and shields at most).</summary>
    readonly Dictionary<int, long> _ownMax = new();
    /// <summary>Every enemy unit you have seen: its full strength and its strength when last seen (0 once destroyed or gone).</summary>
    readonly Dictionary<int, (long Max, long Now)> _enemySeen = new();
    readonly HashSet<int> _enemyOff = new();
    int _lostShips, _lostSquads, _killedShips, _killedSquads, _jumpedOwn;
    /// <summary>When each unit of yours was last hit (wall seconds), for the roster's flash.</summary>
    readonly Dictionary<int, double> _hitAt = new();
    PanelContainer _fightPanel;
    Control _fightBar;

    static long Strength(UnitView u) => u.Hull + u.Shield;
    static long StrengthMax(UnitView u) => u.HullMax + u.ShieldMax;

    void BuildFightBar()
    {
        _fightPanel = Ui.Hud(10, 4);
        _fightPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
        _fightPanel.GrowHorizontal = GrowDirection.Both;
        _fightPanel.OffsetTop = 58;
        _fightPanel.MouseFilter = MouseFilterEnum.Ignore;
        _fightBar = new Control { CustomMinimumSize = new Vector2(600, 70), MouseFilter = MouseFilterEnum.Ignore };
        _fightBar.Draw += () => PaintFightBar(_fightBar);
        _fightPanel.AddChild(_fightBar);
        _fightPanel.TooltipText = "Your ships' strength on the field (hull and shields) against the enemy strength you have seen. Enemies you have not seen are not counted.";
        AddChild(_fightPanel);
    }

    /// <summary>After each view: what you know of both sides' strength.</summary>
    void FightTrack()
    {
        foreach (var u in _view.Own.Concat(_view.Enemies))
        {
            if (Blue(u.Side)) { _ownMax[u.Id] = Math.Max(_ownMax.GetValueOrDefault(u.Id), StrengthMax(u)); continue; }
            if (_enemyOff.Contains(u.Id)) continue;
            var had = _enemySeen.GetValueOrDefault(u.Id);
            _enemySeen[u.Id] = (Math.Max(had.Max, StrengthMax(u)), Strength(u));
        }
        // an enemy out of sight keeps the strength it had when last seen (its marker), never more
        foreach (var m in _view.Markers)
        {
            if (Blue(m.Side) || _enemyOff.Contains(m.Id) || _view.Enemies.Any(e => e.Id == m.Id)) continue;
            var had = _enemySeen.GetValueOrDefault(m.Id);
            _enemySeen[m.Id] = (Math.Max(had.Max, m.HullMax + m.ShieldMax), m.Hull + m.Shield);
        }
        _fightBar?.QueueRedraw();
    }

    /// <summary>A unit destroyed (or lost with its carrier): counted for the losses line, and its strength gone from the bar.</summary>
    void OnLossCounted(int id)
    {
        bool squad = _draw.TryGetValue(id, out var d) ? d.Squad : Unit(id)?.IsSquadron ?? _aboard.Contains(id);
        if (IsYours(id)) { if (squad) _lostSquads++; else _lostShips++; }
        else
        {
            if (squad) _killedSquads++; else _killedShips++;
            Off(id);
        }
        _fightBar?.QueueRedraw();
    }

    /// <summary>A unit jumped out or was pushed off the field: not lost, but no longer on the field.</summary>
    void OnGoneCounted(int id)
    {
        if (IsYours(id)) { if (!_aboard.Contains(id)) _jumpedOwn++; }
        else Off(id);
        _fightBar?.QueueRedraw();
    }

    void Off(int id)
    {
        _enemyOff.Add(id);
        if (_enemySeen.TryGetValue(id, out var e)) _enemySeen[id] = (e.Max, 0);
    }

    void OnHitCounted(Damage d)
    {
        if (d.HullLost + d.ShieldLost <= 0 && d.CraftLost <= 0) return;
        if (IsYours(d.Target)) _hitAt[d.Target] = Time.GetTicksMsec() / 1000.0;
    }

    /// <summary>How long ago a unit of yours was last hit, in seconds (a large number if never).</summary>
    double SinceHit(int id) => _hitAt.TryGetValue(id, out var t) ? Time.GetTicksMsec() / 1000.0 - t : 999;

    void PaintFightBar(Control c)
    {
        var font = Ui.Operator ?? Ui.WinFace ?? ThemeDB.FallbackFont;
        float w = c.Size.X, mid = w / 2;
        long ownNow = _view.Own.Concat(_view.Enemies).Where(u => Blue(u.Side)).Sum(Strength);
        long ownMax = Math.Max(1, _ownMax.Values.Sum());
        long enNow = _enemySeen.Values.Sum(e => e.Now), enMax = _enemySeen.Values.Sum(e => e.Max);
        int enCount = _enemySeen.Count(e => e.Value.Now > 0);
        float scale = Math.Max(ownMax, enMax);
        var you = TacticalLook.YouLight;
        var them = TacticalLook.EnemyLight;
        // the words: yours left, theirs right
        // the numbers at the clock's weight (Admiral, #602 review: readable at a glance), the words beside them smaller
        string ownPct = $"{100 * ownNow / ownMax}%", enPct = enMax == 0 ? "" : $"{100 * enNow / Math.Max(1, enMax)}%";
        var big = Ui.WinFace ?? font;
        float ownW = big.GetStringSize(ownPct, HorizontalAlignment.Left, -1, 24).X;
        c.DrawString(big, new Vector2(0, 22), ownPct, HorizontalAlignment.Left, -1, 24, you);
        c.DrawString(font, new Vector2(ownW + 8, 21), "YOURS", HorizontalAlignment.Left, -1, 15, you);
        if (enMax == 0) c.DrawString(font, new Vector2(mid, 21), "NO ENEMY SEEN YET", HorizontalAlignment.Right, mid, 15, them);
        else
        {
            float enW = big.GetStringSize(enPct, HorizontalAlignment.Left, -1, 24).X;
            c.DrawString(big, new Vector2(w - enW, 22), enPct, HorizontalAlignment.Left, -1, 24, them);
            c.DrawString(font, new Vector2(mid, 21), $"{(_fogOff ? "ENEMY" : "ENEMY SEEN")} ({enCount} on the field)", HorizontalAlignment.Right, mid - enW - 8, 15, them);
        }
        // the bar: a tug of war from the centre, each side's full strength as a dim ghost, what is left bright; the longer bar is the stronger
        float y = 30, h = 14, half = mid - 2;
        c.DrawRect(new Rect2(0, y, w, h), new Color(0, 0, 0, 0.55f));
        float ghostL = half * ownMax / scale, nowL = half * ownNow / scale;
        c.DrawRect(new Rect2(mid - ghostL, y, ghostL, h), new Color(TacticalLook.You, 0.22f));
        c.DrawRect(new Rect2(mid - nowL, y, nowL, h), TacticalLook.You);
        if (enMax > 0)
        {
            float ghostR = half * enMax / scale, nowR = half * enNow / scale;
            c.DrawRect(new Rect2(mid, y, ghostR, h), new Color(TacticalLook.Enemy, 0.22f));
            c.DrawRect(new Rect2(mid, y, nowR, h), TacticalLook.Enemy);
        }
        c.DrawRect(new Rect2(mid - 1, y - 3, 2, h + 6), Colors.White);
        // where each side started (its 100%): a thin tick at the end of its ghost
        c.DrawRect(new Rect2(mid - ghostL - 1, y - 3, 2, h + 6), you);
        if (enMax > 0) c.DrawRect(new Rect2(mid + half * enMax / scale - 1, y - 3, 2, h + 6), them);
        // the losses, yours against theirs
        string Count(int n, string one) => n == 1 ? $"1 {one}" : $"{n} {one}s";
        string lost = _lostShips + _lostSquads == 0 ? "none" : string.Join(", ", new[] { _lostShips > 0 ? Count(_lostShips, "ship") : null, _lostSquads > 0 ? Count(_lostSquads, "squadron") : null }.Where(x => x != null));
        string killed = _killedShips + _killedSquads == 0 ? "none" : string.Join(", ", new[] { _killedShips > 0 ? Count(_killedShips, "ship") : null, _killedSquads > 0 ? Count(_killedSquads, "squadron") : null }.Where(x => x != null));
        string line = $"You lost {lost}   ·   You destroyed {killed}" + (_jumpedOwn > 0 ? $"   ·   {_jumpedOwn} of yours jumped out" : "");
        c.DrawString(font, new Vector2(0, 66), line, HorizontalAlignment.Center, w, 16, Look.Text);
    }

    // ---------------------------------------------------------------- 2. fire from the dark, 6. the latest exchange of fire

    /// <summary>Ships of yours under fire from a shooter you cannot see: when (wall seconds), and when the feed last said so.</summary>
    readonly Dictionary<int, double> _darkAt = new();
    readonly Dictionary<int, int> _darkSaid = new();
    Vector3? _lastFire;
    double _lastFireAt = -1;

    void OnFireSeen(Salvo s)
    {
        if (!_draw.TryGetValue(s.Target, out var tgt) || !tgt.Visible) return;
        double now = Time.GetTicksMsec() / 1000.0;
        bool shooterSeen = s.Shooter >= 0 && _draw.TryGetValue(s.Shooter, out var sh) && sh.Visible;
        _lastFire = shooterSeen ? (_draw[s.Shooter].Shown + tgt.Shown) / 2 : tgt.Shown;
        _lastFireAt = now;
        if (shooterSeen || _fogOff || !IsYours(s.Target)) return;
        _darkAt[s.Target] = now;
        // one line per ship per 20 s of battle (a cooldown counts battle time: Admiral on #630)
        if (s.Tick - _darkSaid.GetValueOrDefault(s.Target, -9999) > 200)
        {
            _darkSaid[s.Target] = s.Tick;
            Feed($"{NameOf(s.Target)} is under fire from an unseen ship.", TacticalLook.Warn, FeedRank.Warning, focus: s.Target);
        }
    }

    /// <summary>A ship of yours hit from the dark: its hex rings red for 3 s (the view gives no bearing yet, so every edge rings).</summary>
    void PaintDarkFire(CanvasItem ci)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        foreach (var (id, at) in _darkAt)
        {
            double age = now - at;
            if (age > 3 || !_draw.TryGetValue(id, out var d) || !d.Visible || d.Gone || Unit(id) is not UnitView u) continue;
            float a = (float)(1 - age / 3) * (0.6f + 0.4f * Mathf.Sin((float)now * 14f));
            foreach (var t in u.Tiles)
            {
                var corners = TacticalLook.TileCorners(TacticalLook.World(t), 0.97f, 20f);
                var pts = new List<Vector2>();
                foreach (var p3 in corners) { if (_cam.IsPositionBehind(p3)) { pts.Clear(); break; } pts.Add(_cam.UnprojectPosition(p3)); }
                if (pts.Count < 6 || !pts.All(p => float.IsFinite(p.X) && float.IsFinite(p.Y))) continue;
                for (int i = 0; i < 6; i++)
                {
                    // a wedge on each edge: thick in the middle of the edge, so it reads as "hit from out there", not as a selection
                    var p0 = pts[i]; var p1 = pts[(i + 1) % 6];
                    var mid = (p0 + p1) / 2;
                    ci.DrawLine(p0.Lerp(mid, 0.35f), p1.Lerp(mid, 0.35f), new Color(0, 0, 0, 0.7f * a), 7);
                    ci.DrawLine(p0.Lerp(mid, 0.35f), p1.Lerp(mid, 0.35f), new Color(TacticalLook.Danger, a), 4);
                }
            }
        }
    }

    void GoToFight()
    {
        if (_lastFire is not Vector3 at) { Feed("No exchange of fire seen yet.", Ui.Text3, FeedRank.Notice); return; }
        _pivotGoal = new Vector3(at.X, 0, at.Z);
    }

    // ---------------------------------------------------------------- 3. squadrons at play zoom

    /// <summary>Lost squadrons: a ring that opens where it died (2D, over the marker layer), for a second.</summary>
    readonly List<(Vector3 At, double T, Color C)> _squadBursts = new();

    void SquadronBurst(Draw d) => _squadBursts.Add((d.Shown + Vector3.Up * 100, Time.GetTicksMsec() / 1000.0, SideColor(d.Side)));

    /// <summary>Single craft only when close; at play zoom the marker alone stands for the squadron.</summary>
    bool CraftClose => _dist < TacticalLook.SquadCraftDist;

    void SquadronsProcess()
    {
        bool close = CraftClose;
        foreach (var d in _draw.Values)
            if (d.Squad && !d.Gone)
                for (int i = 0; i < d.Craft.Length; i++) d.Craft[i].Visible = close && i < d.CraftNow;
    }

    void PaintSquadBursts(CanvasItem ci)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        _squadBursts.RemoveAll(b => now - b.T > 1.2);
        foreach (var (at, t, c) in _squadBursts)
        {
            if (_cam.IsPositionBehind(at)) continue;
            var p = _cam.UnprojectPosition(at);
            if (!ci.GetViewportRect().Grow(100).HasPoint(p)) continue;
            float k = (float)((now - t) / 1.2);
            ci.DrawArc(p, 6 + 26 * k, 0, Mathf.Tau, 24, new Color(0, 0, 0, 0.6f * (1 - k)), 5);
            ci.DrawArc(p, 6 + 26 * k, 0, Mathf.Tau, 24, new Color(c.Lerp(Colors.White, 0.4f), 1 - k), 2.5f);
        }
    }

    // ---------------------------------------------------------------- 5. hulls tinted by side

    readonly Dictionary<bool, ShaderMaterial> _sideHull = new();

    /// <summary>The hull material of a side: the ships' own light with the side's colour mixed in (orange stronger: the Collective's white hulls
    /// must not read as yours), so a hull tells its side with every outline off.</summary>
    ShaderMaterial SideHull(Side s)
    {
        bool blue = Blue(s);
        if (!_sideHull.TryGetValue(blue, out var m))
        {
            m = (ShaderMaterial)ShipModels.HullMaterial.Duplicate();
            m.SetShaderParameter("tint", blue ? new Color(TacticalLook.You, TacticalLook.YouHullTint) : new Color(TacticalLook.Enemy, TacticalLook.EnemyHullTint));
            _sideHull[blue] = m;
        }
        return m;
    }

    void TintSide(Node n, Side s)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null)
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                if (mi.Mesh.SurfaceGetMaterial(i) == ShipModels.HullMaterial) mi.SetSurfaceOverrideMaterial(i, SideHull(s));
        foreach (var c in n.GetChildren()) TintSide(c, s);
    }
}
