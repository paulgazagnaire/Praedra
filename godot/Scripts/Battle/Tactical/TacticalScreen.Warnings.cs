using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.TacticalBattle;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// Warnings a player must not miss (Admiral, #582 review: "a player who sits back must never lose ships quietly"). A banner under the top bar,
// not a feed line: the closing field's countdown from 30 s before a row of your edge closes, your ships and squadrons standing on that row,
// and squadrons with no carrier to land on. The row about to close is shaded on the field and flashes for its last 10 s. Every number comes
// from the engine's view (TicksToClose, ClosedRows, StrandedNow) and its rows (ClosingTiles); the screen decides nothing.
public partial class TacticalScreen
{
    /// <summary>The banner shows from this many ticks before a row closes (30 s), and the row flashes from FlashTicks (10 s).</summary>
    const int BannerTicks = 300, FlashTicks = 100;

    PanelContainer _banner;
    VBoxContainer _bannerBox;
    MeshInstance3D _rowFlash;
    int _bannerTick = -1;
    bool _bannerDanger;
    /// <summary>The next row of your edge to close while the countdown is on (empty otherwise): drawn on the field.</summary>
    List<Tile> _nextRow = new();
    readonly Dictionary<(Side, int), IReadOnlyList<Tile>> _rowsCache = new();
    /// <summary>The banner's lines now (the scripted run reads them).</summary>
    public readonly List<string> BannerLines = new();

    void BuildWarnings()
    {
        // across the top between the roster and the right edge, under the top bar; as tall as its lines
        _banner = Ui.Hud(14, 8);
        _banner.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        _banner.OffsetLeft = 250; _banner.OffsetRight = -250; _banner.OffsetTop = 186; // under the fight bar and its objective lines
        _banner.GrowVertical = GrowDirection.End;
        _banner.MouseFilter = MouseFilterEnum.Ignore;
        _bannerBox = Ui.VBox(4);
        _bannerBox.MouseFilter = MouseFilterEnum.Ignore;
        _banner.AddChild(_bannerBox);
        _banner.Visible = false;
        AddChild(_banner);
        _rowFlash = new MeshInstance3D { Name = "ClosingRow", Mesh = new ImmediateMesh(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _world.AddChild(_rowFlash);
    }

    IReadOnlyList<Tile> Rows(Side s, int rows)
    {
        if (!_rowsCache.TryGetValue((s, rows), out var t)) _rowsCache[(s, rows)] = t = _b.ClosingTiles(s, rows);
        return t;
    }

    /// <summary>Can any unit of this side fire now: a capital ship with a working gun or a torpedo it can still fire, or a squadron with a
    /// weapon (docked ones too: they can launch)? From your own view only.</summary>
    bool SideCanFire(Side side) => _own.Any(u => u.Side == side && (u.FirepowerMilli?.Any(x => x > 0) == true || (u.TorpedoesLeft > 0 && (u.Hits == null || u.Hits.Count < 2 || u.Hits[1] < 4))))
        || _own.Any(u => u.Side == side && u.DockedSquadrons is { Count: > 0 });

    /// <summary>Whole seconds left, rounded up, as the clock shows them ("0:08").</summary>
    static string Countdown(int ticks) => TacticalLook.Clock((ticks + 9) / 10 * 10);

    void WarningsProcess(float dt)
    {
        if (_view.Tick != _bannerTick || _viewDirty) { _bannerTick = _view.Tick; BannerRefresh(); }
        // the banner breathes while something of yours is about to be lost
        float pulse = 0.5f + 0.5f * Mathf.Sin((float)Time.GetTicksMsec() / 1000f * 6f);
        _banner.SelfModulate = _bannerDanger ? new Color(1, 1, 1, 0.75f + 0.25f * pulse) : Colors.White;
        // new wrapped lines are first measured at no width (very tall); shrink to them every frame so the box never stays tall (closing-4 picture, hex pass)
        if (_banner.Visible && _banner.Size.Y > _bannerBox.GetCombinedMinimumSize().Y + 40) _banner.OffsetBottom = _banner.OffsetTop;
        DrawNextRow(pulse);
    }

    void BannerRefresh()
    {
        var lines = new List<(string text, Color c)>();
        _nextRow = new List<Tile>();
        _bannerDanger = false;
        bool running = _view.Phase == Phase.Running && !_ended;
        int eyes = (int)_eyes;
        int left = _view.TicksToClose[eyes];
        // while the hulk warning shows, the battle ends in seconds whatever the edge does: no closing line (Admiral on #630)
        bool hulked = running && _b.HulkStretch is (Side hside, _) && hside == _eyes;
        if (running && !hulked && left >= 0 && left <= BannerTicks)
        {
            // your edge: the countdown, and what stands on the row that closes next (rule: m7-battle-tactical §17.2: a unit whose anchor tile closes
            // is pushed out, a squadron is lost)
            int closed = _view.ClosedRows[eyes];
            var now = new HashSet<Tile>(Rows(_eyes, closed));
            _nextRow = Rows(_eyes, closed + 1).Where(t => !now.Contains(t)).ToList();
            var row = new HashSet<Tile>(_nextRow);
            string when = Countdown(left);
            bool urgent = left <= FlashTicks;
            // no ship of yours can fire: the line does not tell it to (Admiral on #630)
            bool fire = SideCanFire(_eyes);
            lines.Add((closed == 0 ? (fire ? $"Fire or advance: your edge of the field closes in {when}" : $"Advance or retreat: your edge of the field closes in {when}")
                : fire ? $"Your edge is closing: the next row goes in {when}. Fire or advance." : $"Your edge is closing: the next row goes in {when}. Advance or retreat.", urgent ? TacticalLook.Danger : Ui.Warn));
            var onRow = _own.Where(u => (_you == null || Mine(u)) && row.Contains(u.Anchor)).OrderBy(u => u.IsSquadron).ThenBy(u => u.Id).ToList();
            if (onRow.Count > 0)
            {
                var ships = onRow.Where(u => !u.IsSquadron).ToList();
                var squads = onRow.Where(u => u.IsSquadron).ToList();
                string Names(List<UnitView> us) => us.Count <= 3 ? string.Join(", ", us.Select(u => NameOf(u.Id))) : $"{string.Join(", ", us.Take(2).Select(u => NameOf(u.Id)))} and {us.Count - 2} more";
                if (ships.Count > 0)
                    lines.Add(($"{Names(ships)} {(ships.Count == 1 ? "stands" : "stand")} on that row: move {(ships.Count == 1 ? "it" : "them")} or {(ships.Count == 1 ? "it is" : "they are")} pushed off the field in {when}.", TacticalLook.Danger));
                if (squads.Count > 0)
                    lines.Add(($"{(squads.Count == 1 ? $"Squadron {NameOf(squads[0].Id)} is" : $"{squads.Count} squadrons ({Names(squads)}) are")} on that row: move {(squads.Count == 1 ? "it" : "them")} or {(squads.Count == 1 ? "it is" : "they are")} lost in {when}.", TacticalLook.Danger));
                _bannerDanger = true;
            }
        }
        // the other side's edge (you see their countdown too: they must come to you)
        int other = 1 - eyes;
        int oleft = _view.TicksToClose[other];
        if (running && oleft >= 0 && oleft <= BannerTicks)
        {
            lines.Add(($"The enemy's edge closes in {Countdown(oleft)}: they must attack.", Ui.Text2));
            // a closed row is out of bounds for everyone (QA-154): your units on the enemy's next row are pushed off too
            var oside = (Side)other;
            int oclosed = _view.ClosedRows[other];
            var onow = new HashSet<Tile>(Rows(oside, oclosed));
            var orow = Rows(oside, oclosed + 1).Where(t => !onow.Contains(t)).ToList();
            var orowSet = new HashSet<Tile>(orow);
            var mineThere = _own.Where(u => (_you == null || Mine(u)) && orowSet.Contains(u.Anchor)).OrderBy(u => u.IsSquadron).ThenBy(u => u.Id).ToList();
            if (mineThere.Count > 0)
            {
                string names = mineThere.Count <= 3 ? string.Join(", ", mineThere.Select(u => NameOf(u.Id))) : $"{string.Join(", ", mineThere.Take(2).Select(u => NameOf(u.Id)))} and {mineThere.Count - 2} more";
                bool one = mineThere.Count == 1;
                lines.Add(($"{names} {(one ? "stands" : "stand")} on the enemy's closing row: move {(one ? "it" : "them")} or {(one ? "it is" : "they are")} pushed off the field in {Countdown(oleft)}.", TacticalLook.Danger));
                _nextRow.AddRange(orow);
                _bannerDanger = true;
            }
        }
        // squadrons with no carrier to land on: lost at the end unless a berth frees (m7-battle-tactical §13.6)
        int stranded = _you is not Side me ? 0 : _fogOff ? _b.View(me).StrandedNow : _view.StrandedNow; // the observer view (fog off) has no side
        if (running && stranded > 0)
        {
            lines.Add(($"{(stranded == 1 ? "1 squadron has" : $"{stranded} squadrons have")} no carrier with room to land on: lost when the battle ends. Recall {(stranded == 1 ? "it" : "them")} to a carrier with free berths.", TacticalLook.Danger));
            _bannerDanger = true;
        }

        // your last ships are hulks the enemy can hurt: the engine ends the battle after HulkTicks (m7-battle-tactical §17.3; Admiral on #630)
        if (hulked && _b.HulkStretch is (Side, int from))
        {
            lines.Add(($"Your last ships can neither fight nor leave: the battle ends in {Countdown(Math.Max(1, from + _p.HulkTicks - _view.Tick))}.", TacticalLook.Danger));
            _bannerDanger = true;
        }
        SpecialBannerLines(lines, ref _bannerDanger);
        string key = string.Join("\n", lines.Select(l => l.text));
        if (key == string.Join("\n", BannerLines)) return;
        BannerLines.Clear();
        BannerLines.AddRange(lines.Select(l => l.text));
        foreach (Node c in _bannerBox.GetChildren()) { _bannerBox.RemoveChild(c); c.QueueFree(); }
        foreach (var (text, c) in lines)
        {
            var l = Ui.Label(text, null, c, 18);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.HorizontalAlignment = HorizontalAlignment.Center;
            l.MouseFilter = MouseFilterEnum.Ignore;
            _bannerBox.AddChild(l);
        }
        _banner.Visible = lines.Count > 0;
        _banner.AddThemeStyleboxOverride("panel", Look.Box(_bannerDanger ? new Color(0.30f, 0.04f, 0.05f, 0.88f) : new Color(0.06f, 0.07f, 0.10f, 0.88f)));
        _banner.OffsetBottom = _banner.OffsetTop; // shrink to the new lines (the container grows back to fit them)
    }

    /// <summary>The row of your edge that closes next: a red shade while the countdown runs, flashing for its last 10 s.</summary>
    void DrawNextRow(float pulse)
    {
        var im = (ImmediateMesh)_rowFlash.Mesh;
        im.ClearSurfaces();
        if (_nextRow.Count == 0) return;
        int left = _view.TicksToClose[(int)_eyes];
        float a = left <= FlashTicks ? 0.10f + 0.30f * pulse : 0.09f;
        im.SurfaceBegin(Mesh.PrimitiveType.Triangles, TacticalLook.Lines);
        foreach (var t in _nextRow) TacticalLook.TileFill(im, TacticalLook.World(t), new Color(TacticalLook.Danger, a), 0.96f, -1f);
        im.SurfaceEnd();
    }
}
