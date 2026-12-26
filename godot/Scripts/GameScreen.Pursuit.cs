using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.Fleets;

namespace PraedraViewer;

/// <summary>
/// The enemy ran: the card at the system where it happened, with Pursue and Let them go (Paul 2026-12-24; order 76 B). The game stands still while it is open, the way to them is
/// drawn on the map. Enter goes after them, Escape lets them go. rule: m7-pursuit
/// </summary>
public partial class GameScreen
{
    const float ChaseWidth = 380, ChaseGap = 30, ChaseReach = 140;
    const int RunnersShown = 6;

    PanelContainer _chaseCard;
    PursuitChance _chase;            // the choice on the card
    List<int> _chasePath;            // the way there
    string _chaseTo;                 // where they fled to, of the places on the card the one picked
    readonly HashSet<string> _chaseSeen = new(); // the choices of today the player has answered, by system; membership only
    readonly Dictionary<long, string> _chaseOrders = new(); // today's orders to pursue and the system each one sets out from; looked up, never iterated
    int _chaseDay = -1;
    Message _chaseReport;            // the report of today's battle, behind the card's link

    internal bool ChaseOpen => _chase != null;

    /// <summary>Opens the card for the first enemy that ran today and is not answered yet. False: there is none. With the stop switched off in Settings the card shows all the same,
    /// for that one day, while the clock runs on.</summary>
    bool ShowChase()
    {
        if (_chaseDay != S.Game.Day)
        {
            _chaseDay = S.Game.Day;
            _chaseSeen.Clear(); _chaseOrders.Clear();
            foreach (var o in S.Game.Queue.OfType<PursueOrder>().Where(o => o.Side == Me)) { _chaseSeen.Add(o.From); _chaseOrders[o.Sequence] = o.From; } // a game saved after the answer
        }
        CloseChase();
        if (S.Winner != null) return false;
        var c = S.Chases.FirstOrDefault(c => !_chaseSeen.Contains(c.From) && c.Refuges.Any(r => S.Host.Pursuits.Plan(Me, c.From, r.To) != null));
        if (c == null) return false;
        if (InMoveMode) CancelMove();
        _chase = c;
        // of several places the one with the most ships first
        _chaseTo = c.Refuges.Where(r => S.Host.Pursuits.Plan(Me, c.From, r.To) != null).OrderByDescending(r => r.Ships.Count).ThenBy(r => r.To, StringComparer.Ordinal).First().To;
        if (!_playing || UiSettings.PausePursuit) FrameChase();   // the map does not jump about under a running clock
        BuildChase();
        return true;
    }

    /// <summary>Both ends of the chase in sight, with room for the card. The map stays where it is when they are.</summary>
    void FrameChase()
    {
        var at = new[] { _chase.From }.Concat(_chase.Refuges.Select(r => r.To)).Select(n => G.TryFindSystem(n, out int i) ? i : -1).Where(i => i >= 0).ToList();
        var free = new Rect2(ChaseWidth / 2, TopClear + 40, Math.Max(100, _view.Size.X - ChaseWidth - (_drawer.Visible ? DrawerWidth : 0)), Math.Max(100, _view.Size.Y - TopClear - 200));
        var on = at.Select(_view.SystemScreen).ToList();
        float reach = on.Skip(1).Select(p => p.DistanceTo(on[0])).DefaultIfEmpty(0).Max();   // the way must be long enough to see
        if (on.All(free.HasPoint) && reach >= ChaseReach) return;
        _view.FrameIn(at, free);
        OnViewChanged();
    }

    void BuildChase()
    {
        if (_chaseCard == null)
        {
            _chaseCard = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, Name = "ChaseCard", Theme = Ui.WindowTheme };
            _chaseCard.AddThemeStyleboxOverride("panel", Ui.WindowBox(16, 14));
            _mapHolder.AddChild(_chaseCard);
        }
        Ui.Clear(_chaseCard);
        using var look = Ui.Window();
        var plan = S.Host.Pursuits.Plan(Me, _chase.From, _chaseTo);
        var refuge = _chase.Refuges.First(r => r.To == _chaseTo);
        var v = Ui.VBox(10);
        v.CustomMinimumSize = new Vector2(ChaseWidth - 32, 0);
        _chaseCard.AddChild(v);
        v.AddChild(Look.Words("They ran.", 24, Look.Text));
        v.AddChild(ChaseText(S.FledWords(refuge), Look.Text));
        v.AddChild(RunnersRow(refuge));
        if (_chase.Refuges.Count > 1)
        {
            // they scattered: one of the places
            var row = Ui.HBox(6);
            foreach (var r in _chase.Refuges)
            {
                var p = S.Host.Pursuits.Plan(Me, _chase.From, r.To);
                string to = r.To;
                var b = Ui.Chip($"{r.To} {r.Ships.Count}", () => { _chaseTo = to; BuildChase(); }, p == null ? "None of your fleets can catch them there." : $"{Ui.Count(r.Ships.Count, "ship", "ships")} fled to {r.To}, {Ui.Count(p.Days, "day", "days")} away.", to == _chaseTo);
                b.Disabled = p == null;
                row.AddChild(b);
            }
            v.AddChild(row);
        }
        var buttons = Ui.HBox(8);
        var go = FleetAction("Pursue", "Pursue", AcceptChase, "Your ships that fought here jump after them, hurt as they are (Enter).");
        go.AddThemeStyleboxOverride("normal", ButtonBox(Look.Text));   // the brighter line: Enter presses it
        var no = FleetAction("Let them go", "Let them go", DeclineChase, "Your ships stay here (Esc).");
        foreach (var b in new[] { go, no })
        {
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (b.GetChild(0).GetChild(0) is BoxContainer words) words.Alignment = BoxContainer.AlignmentMode.Center;
        }
        buttons.AddChild(go); buttons.AddChild(no);
        v.AddChild(buttons);
        if (plan != null) v.AddChild(ChaseText($"{S.GoingWords(plan)} {S.LeftWords(plan)}", Look.Muted));
        if (_chaseReport?.System == _chase.From)
        {
            var link = Ui.Link("Battle report", () => ShowReport(_chaseReport), "What happened in the battle. It also stays in Logs.");
            link.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            v.AddChild(link);
        }
        _chasePath = plan?.Path.Select(n => G.TryFindSystem(n, out int i) ? i : -1).ToList();
        ShowChaseWay();
        _chaseCard.Visible = true;
        _chaseCard.ResetSize();
        PlaceChase();
        _view.QueueRedraw();
    }

    static readonly Color HullGone = new("8c2c30"); // the part of a hull that is shot away

    /// <summary>The ships that ran, as they were when they jumped: each one's picture and what is left of its hull. rule: m7-pursuit §3.</summary>
    Control RunnersRow(PursuitRefuge r)
    {
        var row = Ui.HBox(6);
        row.MouseFilter = MouseFilterEnum.Ignore;
        var ships = r.Ships.Select(S.Host.Economy.Find).Where(o => o != null)
            .OrderByDescending(o => SizeOfClass(o.Class)).ThenBy(o => o.Class, StringComparer.Ordinal).ThenBy(o => o.Id).ToList();
        foreach (var o in ships.Take(ships.Count > RunnersShown ? RunnersShown - 1 : RunnersShown))
        {
            row.AddChild(ShipTile(o.Class, o.Side == Praedra.Core.Clock.Side.Hand, Ui.Enemy, Fm.ClassOf(o) is { Hull: > 0 } c ? o.Hull / (float)c.Hull : 1f));
        }
        if (ships.Count > RunnersShown) row.AddChild(Look.Words($"+{ships.Count - RunnersShown + 1}", 16, Look.Muted));
        return row;
    }

    /// <summary>One ship on a card of the map: its picture and what is left of its hull.</summary>
    Control ShipTile(string cls, bool hand, Color ink, float hull)
    {
        var tile = new PanelContainer { CustomMinimumSize = new Vector2(53, 40), MouseFilter = MouseFilterEnum.Pass };
        tile.AddThemeStyleboxOverride("panel", Look.Box(Look.PicTile));
        tile.TooltipText = $"{cls}, hull {Mathf.RoundToInt(hull * 100)}%";
        var v = Ui.VBox(0);
        v.MouseFilter = MouseFilterEnum.Ignore;
        var icon = UnitIcon.For(UnitIcon.Kind.Ship, hand, ink, SizeOfClass(cls), new Vector2(53, 36), cls: cls);
        v.AddChild(icon);
        // a hurt ship must look hurt at a glance: amber, and what is missing dark red and never under 6 px of the 53
        v.AddChild(hull >= 1 ? new ThinBar { Share = 1, Fill = Look.Accent, Track = Look.Divider, CustomMinimumSize = new Vector2(53, 4) }
            : new ThinBar { Share = Mathf.Min(hull, 47 / 53f), Fill = HullInk(hull) ?? Ui.Warn, Track = HullGone, CustomMinimumSize = new Vector2(53, 4) });
        tile.AddChild(v);
        return tile;
    }

    static Label ChaseText(string text, Color color)
    {
        var l = Look.Words(text, 16, color);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(ChaseWidth - 32, 0);
        return l;
    }

    /// <summary>The way there on the map while the card is open; again after a move was planned meanwhile, which draws its own.</summary>
    void ShowChaseWay()
    {
        _view.PathPreview = _chasePath;
        _view.PathRouteHop = null; _view.PathTraps = null; _view.Waypoints = null;
        _view.PathColor = new Color(1f, 1f, 1f, 0.9f);
        _view.NamedSystem = G.TryFindSystem(_chaseTo, out int named) ? named : -1;
        _view.QueueRedraw();
    }

    /// <summary>Beside the system, on the side away from where they fled, inside the map. Every frame: the map may be moved under it.</summary>
    void PlaceChase()
    {
        if (_chase == null || _chaseCard is not { Visible: true } || !G.TryFindSystem(_chase.From, out int from) || !G.TryFindSystem(_chaseTo, out int to)) return;
        if (!InMoveMode && _view.PathPreview == null && _chasePath != null) ShowChaseWay();
        var size = _chaseCard.Size.Max(_chaseCard.GetCombinedMinimumSize());
        Vector2 a = _view.SystemScreen(from), b = _view.SystemScreen(to);
        float right = _mapHolder.Size.X - 8 - (_drawer.Visible ? DrawerWidth : 0);
        bool left = b.X >= a.X;
        if (left && a.X - ChaseGap - size.X < 8) left = false; else if (!left && a.X + ChaseGap + size.X > right) left = true;
        var p = new Vector2(left ? a.X - ChaseGap - size.X : a.X + ChaseGap, a.Y - size.Y / 2);
        p = new Vector2(Mathf.Clamp(p.X, 8, Math.Max(8, right - size.X)), Mathf.Clamp(p.Y, TopClear + 8, Math.Max(TopClear + 8, _mapHolder.Size.Y - 8 - size.Y)));
        _chaseCard.Position = p.Round();
    }

    void AcceptChase()
    {
        if (_chase == null) return;
        var plan = S.Host.Pursuits.Plan(Me, _chase.From, _chaseTo);
        if (plan == null) { DeclineChase(); return; }
        foreach (int id in plan.Going) ReplaceFleetMove(id);   // a move given to them today gives way: the last order wins
        _chaseOrders[S.Pursue(plan)] = plan.From;
        S.Say($"Order sent: {S.GoingWords(plan)}", MsgKind.Info, plan.To);
        AddLogItem(S.Messages[^1], false);
        Toast($"After them: {plan.To}, day {plan.ArrivalDay}.", MsgKind.Info);
        AnswerChase();
    }

    void DeclineChase()
    {
        if (_chase == null) return;
        S.Say($"You let the enemy go to {_chaseTo}.", MsgKind.Info, _chase.From);
        AddLogItem(S.Messages[^1], false);
        AnswerChase();
    }

    /// <summary>This choice is made; the next one of the same day, if there is one.</summary>
    void AnswerChase()
    {
        _chaseSeen.Add(_chase.From);
        CloseChase();
        _panelDirty = true; _fleetListDirty = true;
        RefreshMgmt();
        // the day's report was of another battle: it opens now, as it would have without the card
        if (!ShowChase() && _chaseReport is { } r && !_chaseSeen.Contains(r.System ?? "") && UiSettings.PauseBattle) ShowReport(r);
        RefreshTop();
    }

    void CloseChase()
    {
        if (_chase == null) return;
        _chase = null; _chaseTo = null;
        if (_chaseCard != null) _chaseCard.Visible = false;
        _view.PathPreview = null; _view.PathRouteHop = null; _view.NamedSystem = -1;
        _view.QueueRedraw();
    }

    /// <summary>The order to pursue was taken back before the clock moved: the choice is open again.</summary>
    void ChaseCancelled(long seq)
    {
        if (!_chaseOrders.Remove(seq, out string from)) return;
        _chaseSeen.Remove(from);
        ShowChase();
    }

    string TurnBackTip(Pursuit p) => $"Call off the pursuit: your ships turn round and fly back to {p.From}, and the enemy at {p.To} is free to leave.";

    void TurnBack(Fleet f)
    {
        if (S.PursuitOf(f) is not { } p) return;
        S.TurnBack(f);
        Sent($"{S.NameOf(f)} turns back to {p.From}", p.From);
    }

    /// <summary>The clock waits for the answer: whoever presses Space sees the card once more instead of losing the choice.</summary>
    bool ChaseHoldsClock()
    {
        if (_chase == null || !UiSettings.PausePursuit) return false;
        FrameChase(); PlaceChase();
        Toast("They ran: pursue them, or let them go?", MsgKind.Info);
        return true;
    }

    // ---- played by the tests
    internal string PlayChaseText() => _chaseCard is { Visible: true } ? LabelsIn(_chaseCard) : null;
    internal void PlayChase(bool go) { if (go) AcceptChase(); else DeclineChase(); }
}
