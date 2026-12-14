using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Praedra.Core.Economy;

namespace PraedraViewer;

/// <summary>
/// The lane card (Paul 2026-12-13: "a hover state with infos on what the player gains from this controlled segment"): pointing at a great-route
/// link shows what it pays you in upkeep room, how (the toll, the capital bonus), what your tolls add up to, and a raid on it in amber. A link you
/// don't hold says what holding it would pay. The enemy's tolls are never shown. Same ledger as the Upkeep card, narrower. rule: m6-lane-tolls §T-3,
/// §T-4, §T-5, §T-7. Screens only.
/// </summary>
public partial class GameScreen
{
    const int LaneHoverKey = 1 << 20;
    const int LaneCardW = 320;

    PanelContainer _laneCard;
    int _laneAt = -1;
    double _laneWait;
    /// <summary>For a screenshot: where the pointer would be (headless runs have no mouse).</summary>
    Vector2? _shotPointer;

    HashSet<Praedra.Core.Map.Lane> _cutLanes;
    (Praedra.Core.Setup.GameHost, int) _cutKey;

    /// <summary>Your great-route links a raider has cut: a plain line on the map again, no traffic (Paul 2026-12-13); the card says "cut". rule: m6-lane-tolls §T-5, §T-7 (own side only).</summary>
    bool IsCutLane(Praedra.Core.Map.Lane lane)
    {
        if (S?.Host == null) return false;
        var key = (S.Host, S.Game.Day);
        if (_cutLanes == null || key != _cutKey)
        {
            _cutKey = key;
            _cutLanes = S.Host.Tolls.CutLinks(S.Player).Select(l => G.FindLane(l.A, l.B)).Where(l => l != null).ToHashSet();
        }
        return _cutLanes.Contains(lane);
    }

    /// <summary>The card for the link under the mouse; it shows after the same short rest as a dot's card.</summary>
    void ShowLaneHover(int lane)
    {
        ShowHover(null);
        EnsureLaneCard();
        int key = LaneHoverKey + lane;
        if (key != _laneAt)
        {
            _laneCard.Visible = false;
            _laneWait = HoverRest;
            _laneAt = key;
            foreach (var c in _laneCard.GetChildren()) c.QueueFree();
            if (LaneCard(lane) is { } body) _laneCard.AddChild(body);
            else _laneAt = -1;
            return;
        }
        if (_laneCard.Visible) PlaceLaneCard();
    }

    void HideLaneHover()
    {
        if (_laneCard == null) return;
        _laneCard.Visible = false;
        _laneAt = -1;
    }

    void TickLaneHover(double delta)
    {
        if (_laneCard == null || _laneAt < 0 || _laneCard.Visible) return;
        _laneWait -= delta;
        if (_laneWait > 0) return;
        _laneCard.Visible = true;
        PlaceLaneCard();
    }

    void EnsureLaneCard()
    {
        if (_laneCard != null) return;
        _laneCard = new PanelContainer { Name = "LaneCard", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _laneCard.AddThemeStyleboxOverride("panel", Ui.WindowBox(10, 8));
        _laneCard.SetMeta(UiTest.FullName, "Lane card");
        _mapHolder.AddChild(_laneCard);
    }

    /// <summary>Beside the link, never over it: on the side of the link's upper normal, its nearest corner 16 px from the pointer; flipped to the
    /// other side at the map's top edge, and kept inside the map.</summary>
    void PlaceLaneCard()
    {
        _laneCard.ResetSize();
        var mouse = _shotPointer ?? _mapHolder.GetLocalMousePosition();
        var size = _laneCard.GetCombinedMinimumSize();
        var d = _view.HoveredLane >= 0 ? _view.LaneDir(_view.HoveredLane) : Vector2.Right;
        var n = new Vector2(-d.Y, d.X);
        if (n.Y > 0 || (n.Y == 0 && n.X < 0)) n = -n;   // the normal pointing up (or right on a level link)
        Vector2 At(Vector2 nn)
        {
            var corner = mouse + nn * 16f;
            float x = nn.X >= 0 ? corner.X : corner.X - size.X;
            float y = nn.Y <= 0 ? corner.Y - size.Y : corner.Y;
            return new Vector2(x, y);
        }
        var p = At(n);
        if (p.Y < 4) p = At(-n);   // no room above: the other side
        p.X = Math.Clamp(p.X, 4, Math.Max(4, _mapHolder.Size.X - size.X - 8));
        p.Y = Math.Clamp(p.Y, 4, Math.Max(4, _mapHolder.Size.Y - size.Y - 8));
        _laneCard.Position = p;
    }

    /// <summary>For a screenshot: point at the great-route link between two systems and show its card at once (--lanecard Fiducia Navalia).</summary>
    public void ShotLaneCard(string a, string b)
    {
        if (!G.TryFindSystem(a, out int ia) || !G.TryFindSystem(b, out int ib)) { GD.PrintErr($"no system {a} or {b}"); return; }
        var lane = G.FindLane(a, b);
        int k = lane == null ? -1 : G.Lanes.ToList().IndexOf(lane);
        if (k < 0) { GD.PrintErr($"no lane {a} to {b}"); return; }
        _shotPointer = _view.LaneMid(k) + new Vector2(0, -2);
        _view.ShotHoverLane(k);
        OnViewChanged();
        TickLaneHover(HoverRest + 1);
    }

    static string Room(long hundredths) => (hundredths / 100.0).ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>The card's body for a great-route link, or null when the link pays no toll (tolls off, or not a toll link).</summary>
    Control LaneCard(int laneIndex)
    {
        var tolls = S.Host.Tolls;
        if (!tolls.LaneTolls) return null;
        var lane = G.Lanes[laneIndex];
        string a = lane.NameA, b = lane.NameB;
        var links = tolls.Links.Where(l => (l.A == a && l.B == b) || (l.A == b && l.B == a)).ToList();   // two routes over one stretch: two links
        if (links.Count == 0) return null;
        var me = S.Player;
        var paying = tolls.PayingLinks(me).Select(l => l.Key).ToHashSet(StringComparer.Ordinal);
        var cut = tolls.CutLinks(me);
        var cutKeys = cut.Select(l => l.Key).ToHashSet(StringComparer.Ordinal);
        var joined = tolls.JoinedLinks(me);
        var joinedKeys = joined.Select(l => l.Key).ToHashSet(StringComparer.Ordinal);
        int per = tolls.Params.TollPerLink, bonus = tolls.BonusPercentOf(me);
        string capital = tolls.CapitalOf(me);
        long gain = links.Sum(l => paying.Contains(l.Key) ? (long)per * (100 + (joinedKeys.Contains(l.Key) ? bonus : 0)) : 0);
        // the cap: never promise more room than it leaves (Ponytail on #618). What the link adds is today's room less the room without it.
        var payingList = tolls.PayingLinks(me);
        int roomNow = tolls.RoomOf(me, payingList);
        int roomWithout = tolls.RoomOf(me, payingList.Where(l => !links.Any(x => x.Key == l.Key)).ToList());
        long over = 0;   // hundredths the cap takes off this link
        if (gain > 0 && gain > (roomNow - roomWithout) * 100L && roomNow >= tolls.Params.TollCap) { over = gain - (roomNow - roomWithout) * 100L; gain -= over; }

        var v = new VBoxContainer { CustomMinimumSize = new Vector2(LaneCardW, 0), MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 16);
        v.AddChild(EcoHead("TOLL", gain > 0 ? "+" + Room(gain) : "0", "upkeep room", null));

        // amber, only when a raid is on this link: cut now, or a raider near it counting down (the alert's words, rule: m6-lane-tolls §T-7)
        string raid = null;
        int soonest = int.MaxValue;   // two raiders in reach: the nearer cut is the one to say (Ponytail on #618)
        foreach (var t in tolls.RaidTimers(me))
        {
            var mine = links.Where(l => t.CutLinks.Contains(l.Key)).ToList();
            if (mine.Count > 0) { raid = $"Cut by a raider at {t.Stop}. It pays again the day the raider leaves."; break; }
            var reach = tolls.WouldCut(t.Stop, me);
            if (!links.Any(l => reach.Any(r => r.Key == l.Key))) continue;
            int? k = tolls.DaysToMoreCut(t.Days, reach.Count);
            if (k is not int days || days >= soonest) continue;
            soonest = days;
            raid = t.Cutting ? $"Raider at {t.Stop}: {Ui.Count(t.CutLinks.Count, "link", "links")} cut, more in {Ui.Count(days, "day", "days")}."
                : $"Raider at {t.Stop}: tolls cut in {Ui.Count(days, "day", "days")}.";
        }
        if (raid != null) v.AddChild(LaneWords(raid, Ui.Warn));

        v.AddChild(EcoDivider());
        var ledger = EcoLedger(v);
        var here = EcoSection(ledger, $"{a.ToUpperInvariant()} TO {b.ToUpperInvariant()}", Room(gain));
        foreach (var l in links)
        {
            if (paying.Contains(l.Key))
            {
                EcoLine(here, $"{l.Route} toll", Room(per * 100L));
                if (joinedKeys.Contains(l.Key)) EcoLine(here, $"Joined to {capital}, +{bonus}%", Room((long)per * bonus));
            }
            else if (cutKeys.Contains(l.Key)) EcoLine(here, $"{l.Route} toll", "0", EcoNote.Say("cut", Ui.Warn));
            else EcoLine(here, $"{l.Route} toll", "0");
        }
        if (over > 0) EcoLine(here, $"Over the cap of {tolls.Params.TollCap}", "-" + Room(over));

        int room = S.Host.Economy.TollRoom(me);
        var all = EcoSection(ledger, "ALL YOUR TOLLS", $"{room} of {tolls.Params.TollCap}");
        EcoLine(all, Ui.Count(paying.Count, "link pays", "links pay") + (cut.Count > 0 ? "," : ""), "",
            cut.Count > 0 ? EcoNote.Say($"{cut.Count} cut by raiders", Ui.Warn) : default);
        if (joined.Count > 0 && capital != null) EcoLine(all, $"{joined.Count} joined to {capital}", "");

        // what holding it takes, in plain words (the card is a hover: no info marks to point at)
        bool mineNow = links.Any(l => paying.Contains(l.Key) || cutKeys.Contains(l.Key));
        string how;
        if (mineNow) how = "Pays while you hold both ends.";
        else
        {
            var (ka, oa) = S.KnownOwnerOf(a);
            var (kb, ob) = S.KnownOwnerOf(b);
            bool enemyBoth = ka && kb && oa != null && oa != me && ob != null && ob != me;
            var need = new[] { (a, oa), (b, ob) }.Where(e => e.Item2 != me).Select(e => e.Item1).ToList();   // the ends you don't hold yet
            // once held, it is joined when an end is near the capital or on a stretch already joined (rule: m6-lane-tolls §T-4)
            var joinedStops = joined.SelectMany(l => new[] { l.A, l.B }).ToHashSet(StringComparer.Ordinal);
            bool wouldJoin = capital != null && new[] { a, b }.Any(x => tolls.NearCapital(me, x) || joinedStops.Contains(x));
            long could = (long)per * (100 + (wouldJoin ? bonus : 0)) * links.Count;
            long left = Math.Max(0, tolls.Params.TollCap - roomNow) * 100L;   // the cap: never promise more than it leaves (Ponytail on #618)
            bool full = could > left;
            if (full) could = left;
            how = enemyBoth ? "The enemy holds both ends."
                : full && could == 0 ? $"Your tolls are at the cap of {tolls.Params.TollCap}: holding {string.Join(" and ", need)} adds no room."
                : $"Hold {string.Join(" and ", need)} to earn {Room(could)} room" + (full ? $", up to the cap of {tolls.Params.TollCap}." : wouldJoin ? $", joined to {capital}." : ".");
        }
        v.AddChild(LaneWords(how, Look.Muted));
        return v;
    }

    static Label LaneWords(string text, Color col)
    {
        var l = Look.Words(text, 16, col);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.AddThemeConstantOverride("line_spacing", 0);
        l.CustomMinimumSize = new Vector2(LaneCardW, 0);
        return l;
    }
}
