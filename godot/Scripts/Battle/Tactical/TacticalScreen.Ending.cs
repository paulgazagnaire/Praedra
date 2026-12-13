using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// Every ending gets a centre banner for 4 s before the report opens (Admiral on #610: "never let the report pop up on a silent screen").
// The words come only from the engine's result and the events this side was told of: who was destroyed, who left and why, the closing
// field, nobody able to hurt anybody, ships left dead in space, the time limit.
public partial class TacticalScreen
{
    /// <summary>How long the ending banner shows before the report opens, in real seconds (Admiral on #610).</summary>
    const float EndBannerSeconds = 4f;

    PanelContainer _endBanner;
    float _endBannerLeft = -1;

    /// <summary>The ending banner's words (the scripted runs read them).</summary>
    public string EndBannerText { get; private set; } = "";

    /// <summary>True once the end report is on screen.</summary>
    internal bool ReportOpen => _reportScroll != null;

    /// <summary>The battle has ended: stop, show the banner, open the report after EndBannerSeconds.</summary>
    void BeginEnding()
    {
        _ended = true;
        WriteLog();
        _paused = true;
        UpdateHud();
        var r = _b.Result;
        var (line1, line2, col) = EndingWords(r, _eyes);
        EndBannerText = line2.Length > 0 ? $"{line1} {line2}" : line1;
        _endBanner = Ui.Hud(28, 18);
        _endBanner.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        _endBanner.GrowHorizontal = GrowDirection.Both; _endBanner.GrowVertical = GrowDirection.Both;
        _endBanner.CustomMinimumSize = new Vector2(620, 0);
        _endBanner.MouseFilter = MouseFilterEnum.Ignore;
        var v = Ui.VBox(6);
        v.MouseFilter = MouseFilterEnum.Ignore;
        v.AddChild(Ui.Label(line1, null, col, 28, wrap: false));
        if (line2.Length > 0) v.AddChild(Ui.Label(line2, null, Look.Text, 18));
        foreach (var c in v.GetChildren().OfType<Label>()) c.HorizontalAlignment = HorizontalAlignment.Center;
        _endBanner.AddChild(v);
        AddChild(_endBanner);
        _endBannerLeft = EndBannerSeconds;
        Script?.Log($"END BANNER {EndBannerText}");
    }

    /// <summary>A click or any key skips the ending banner, but not in its first 0.5 s, so a stray click does not eat it (Admiral on #610).</summary>
    const float EndBannerNoSkip = 0.5f;

    /// <summary>True when the event skipped the ending banner (the event is then used up).</summary>
    bool EndingSkip(InputEvent e)
    {
        if (_endBannerLeft < 0 || _endBannerLeft > EndBannerSeconds - EndBannerNoSkip) return false;
        if (e is not (InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true, Echo: false })) return false;
        GetViewport().SetInputAsHandled();
        Script?.Log($"ending banner skipped with {_endBannerLeft:0.0} s left");
        _endBannerLeft = 0;
        EndingProcess(0);
        return true;
    }

    void EndingProcess(float dt)
    {
        if (_endBannerLeft < 0) return;
        _endBannerLeft -= dt;
        if (_endBannerLeft > 0) return;
        _endBannerLeft = -1;
        _endBanner?.QueueFree();
        _endBanner = null;
        ShowReport();
    }

    /// <summary>The ship of yours the enemy broke off after: "your Statute 2" (or its class when the name is not known), and whether it was
    /// sunk (else crippled); null when none. From the event this side was told of, else from the result (rules lead, #609 744286a: the end
    /// tick tells both sides the truth).</summary>
    (string Words, bool Sunk)? BreakOffHit(TacticalResult r, Side me)
    {
        var them = me == Side.Hand ? Side.Collective : Side.Hand;
        var said = _breakOffSaid[(int)them];
        int hit = said != null && said.Hit >= 0 ? said.Hit : r.BreakOffHit[(int)them];
        string cls = said?.HitClass ?? r.BreakOffHitClass[(int)them];
        if (hit < 0) return null;
        // your own ship: you know whether it died
        if (r.Units.FirstOrDefault(u => u.Id == hit && u.Side == me) is UnitRecord hu) return ("your " + NameOfRecord(hu, r), Lost(hu.End));
        return (cls ?? "a ship of yours", said?.HitDestroyed ?? false);
    }

    /// <summary>The banner's two lines and the first line's colour. The order follows the verdict's headline rule.</summary>
    (string Line1, string Line2, Color Col) EndingWords(TacticalResult r, Side me)
    {
        var them = me == Side.Hand ? Side.Collective : Side.Hand;
        var mine = me == Side.Hand ? r.Summary.HandOutcome : r.Summary.CollectiveOutcome;
        var theirs = me == Side.Hand ? r.Summary.CollectiveOutcome : r.Summary.HandOutcome;
        var my = r.Units.Where(u => u.Side == me).ToList();
        bool iOrderedRetreat = JumpedOnYourOrder(r, me) > 0;
        bool pushed = my.Any(u => u.End == UnitEnd.ForcedOut && !SquadronClass(u.ClassName));
        var reason = r.BreakOff[(int)them];

        if (mine == BattleOutcome.Annihilated)
            return ("Your fleet is destroyed.", r.EndedHulks ? "Your last ships are dead in space: hulks without guns or engines." : "", TacticalLook.Danger);
        if (mine == BattleOutcome.Retreated && iOrderedRetreat) return ("Your fleet has left the field.", "It jumped out on your order.", Ui.Warn);
        if (mine == BattleOutcome.Retreated && pushed) return ("Your fleet is pushed off the field.", "Your edge of the field closed on it.", TacticalLook.Danger);
        // your own side's computer admiral broke off (watching two admirals, or a side handed to the computer)
        if (mine == BattleOutcome.Retreated)
            return ("Your fleet has left the field.", r.BreakOff[(int)me] switch
            {
                BreakOffReason.Refused => "It refused battle.",
                BreakOffReason.FiredAndLeft => $"It broke off {FiredWords(me)}.",
                BreakOffReason.Beaten when r.CostLost[(int)me] == 0 => "It broke off: it was badly outmatched.",
                BreakOffReason.Beaten => "It was beaten and broke off.",
                BreakOffReason.AfterHit => "It broke off after a hit.",
                BreakOffReason.Late => "It broke off.",
                _ => "",
            }, Ui.Warn);
        // their last ship went down while it was leaving: destroyed, not "left the field" (found by the outmatched script, a Shiv caught on its way out)
        if (theirs == BattleOutcome.Annihilated)
            return ("The enemy fleet is destroyed.", r.EndedHulks ? "Their last ships are dead in space: hulks without guns or engines."
                : reason != BreakOffReason.None ? "It was breaking off when its last ship went down." : "", Ui.Good);
        if (reason != BreakOffReason.None || theirs == BattleOutcome.Retreated)
        {
            var hit = BreakOffHit(r, me);
            string why = reason switch
            {
                BreakOffReason.Refused => "They refused battle.",
                // the result's reason: a side told "refused" during play that hit something on its way out is FiredAndLeft here (#611)
                BreakOffReason.FiredAndLeft => $"They broke off {FiredWords(them)}.",
                // "beaten" only when they lost more than you, so the banner agrees with the headline (Ponytail on #610)
                BreakOffReason.Beaten when TheyLostMore(r, me) => "They were beaten and broke off.",
                // a Beaten leave with no ship lost: it fired, then left outmatched (rules lead #611; a leave before any shot is Refused, #616):
                // "badly outmatched" (Admiral).
                // Ships lost = the engine's CostLost; the feed reads the same once the battle has ended (BreakOffWords)
                BreakOffReason.Beaten when r.CostLost[1 - (int)me] == 0 => "They broke off: they were badly outmatched.",
                BreakOffReason.Beaten => "They broke off.",
                BreakOffReason.AfterHit or BreakOffReason.Late when hit is { } h => $"They broke off after {(h.Sunk ? "destroying" : "crippling")} {h.Words}.",
                BreakOffReason.AfterHit or BreakOffReason.Late => "They broke off.",
                _ => "",
            };
            return ("The enemy has left the field.", why, Ui.Warn);
        }
        if (r.EndedNoFight) return ("The battle is over.", "Nobody can hurt anybody any more.", Ui.Warn);
        if (r.EndedByCap) return ("The battle is over.", "The 20-minute limit is reached.", Ui.Warn);
        return ("The battle is over.", "", Ui.Warn);
    }

    /// <summary>For the scripted runs: the battle has ended; check the banner came first, then wait (real time) for the report.</summary>
    async System.Threading.Tasks.Task AwaitReport(TacticalScript sc)
    {
        sc.Check(_endBanner != null || ReportOpen, $"the ending banner shows before the report: \"{EndBannerText}\"");
        if (!ReportOpen) sc.Log($"banner up, report still closed ({_endBannerLeft:0.0} s to go)");
        double t0 = Time.GetTicksMsec() / 1000.0;
        while (!ReportOpen && Time.GetTicksMsec() / 1000.0 - t0 < EndBannerSeconds + 3) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        sc.Check(ReportOpen, "the report opens after the banner");
        for (int i = 0; i < 5; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Your capital ships that jumped out while their last order from you was Retreat (Ponytail on #610: a Retreat order later
    /// cancelled, or another ship's, does not make "on your order" true).</summary>
    int JumpedOnYourOrder(TacticalResult r, Side me)
    {
        var last = new Dictionary<int, TacticalOrder>();
        foreach (var o in _b.OrderLog.Where(o => o.Side == me))
            foreach (int id in o.Order.Units) last[id] = o.Order;
        return r.Units.Count(u => u.Side == me && u.End == UnitEnd.Retreated && !SquadronClass(u.ClassName) && last.GetValueOrDefault(u.Id) is RetreatOrder);
    }

    /// <summary>The enemy lost more cost than you (destroyed units and hulks; the result's own sums, sheet §17.4).</summary>
    static bool TheyLostMore(TacticalResult r, Side me) => r.CostLost[1 - (int)me] > r.CostLost[(int)me];
}
