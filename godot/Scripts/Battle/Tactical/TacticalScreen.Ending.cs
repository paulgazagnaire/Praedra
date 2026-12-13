using System;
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

    /// <summary>"your Statute 2" (or its class when the name is not known) for the hit the enemy broke off after; null when none.</summary>
    string BreakOffHitWords(TacticalResult r, Side me)
    {
        var them = me == Side.Hand ? Side.Collective : Side.Hand;
        var said = _breakOffSaid[(int)them];
        if (said == null || said.Hit < 0) return null;
        return r.Units.FirstOrDefault(u => u.Id == said.Hit && u.Side == me) is UnitRecord hu ? "your " + NameOfRecord(hu, r) : said.HitClass ?? "a ship of yours";
    }

    /// <summary>The banner's two lines and the first line's colour. The order follows the verdict's headline rule.</summary>
    (string Line1, string Line2, Color Col) EndingWords(TacticalResult r, Side me)
    {
        var them = me == Side.Hand ? Side.Collective : Side.Hand;
        var mine = me == Side.Hand ? r.Summary.HandOutcome : r.Summary.CollectiveOutcome;
        var theirs = me == Side.Hand ? r.Summary.CollectiveOutcome : r.Summary.HandOutcome;
        var my = r.Units.Where(u => u.Side == me).ToList();
        bool iOrderedRetreat = _b.OrderLog.Any(o => o.Side == me && o.Order is RetreatOrder);
        bool pushed = my.Any(u => u.End == UnitEnd.ForcedOut && !SquadronClass(u.ClassName));
        var reason = r.BreakOff[(int)them];

        if (mine == BattleOutcome.Annihilated)
            return ("Your fleet is destroyed.", r.EndedHulks ? "Your last ships are dead in space: hulks without guns or engines." : "", TacticalLook.Danger);
        if (mine == BattleOutcome.Retreated && iOrderedRetreat) return ("Your fleet has left the field.", "It jumped out on your order.", Ui.Warn);
        if (mine == BattleOutcome.Retreated && pushed) return ("Your fleet is pushed off the field.", "Your edge of the field closed on it.", TacticalLook.Danger);
        if (mine == BattleOutcome.Retreated) return ("Your fleet has left the field.", "", Ui.Warn);
        if (reason != BreakOffReason.None || theirs == BattleOutcome.Retreated)
        {
            string hit = BreakOffHitWords(r, me);
            var said = _breakOffSaid[(int)them];
            string why = reason switch
            {
                BreakOffReason.Refused => "They refused battle.",
                BreakOffReason.Beaten => "They were beaten and broke off.",
                BreakOffReason.AfterHit or BreakOffReason.Late when hit != null => $"They broke off after {(said!.HitDestroyed ? "sinking" : "crippling")} {hit}.",
                BreakOffReason.AfterHit or BreakOffReason.Late => "They broke off.",
                _ => "",
            };
            return ("The enemy has left the field.", why, Ui.Warn);
        }
        if (theirs == BattleOutcome.Annihilated)
            return ("The enemy fleet is destroyed.", r.EndedHulks ? "Their last ships are dead in space: hulks without guns or engines." : "", Ui.Good);
        if (r.EndedNoFight) return ("The battle is over.", "Nobody can hurt anybody any more.", Ui.Warn);
        if (r.EndedByCap) return ("The battle is over.", "The 20-minute limit is reached.", Ui.Warn);
        return ("The battle is over.", "", Ui.Warn);
    }

    /// <summary>An enemy that left the field, named by the exchange (Admiral on #610): from the cost each side lost, within 10% either way
    /// is even. Driven off shows in the victory colour, even in plain text, winning the exchange in the warning colour, never the victory colour.</summary>
    static (string Head, int Mood) EnemyLeftHead(int myLostCost, int theirLostCost)
    {
        int most = Math.Max(myLostCost, theirLostCost);
        if (10 * (theirLostCost - myLostCost) > most) return ("Enemy driven off", 1);
        if (10 * (myLostCost - theirLostCost) > most) return ("Enemy withdrew after winning the exchange", 0);
        return ("Enemy withdrew", 2);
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
}
