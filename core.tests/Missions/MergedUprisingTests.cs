using Praedra.Core.Characters;
using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Missions;
using Praedra.Core.Setup;
using static Praedra.Core.Tests.Missions.MissionWorld;

namespace Praedra.Core.Tests.Missions;

// m5-missions §Merged uprising mission (Paul 2026-12-04: "For the Hand, this is the same mission: Propaganda campaign. it works both ways.";
// "the collective should only have one also", named "Word of mouth"; the Hand's renamed "Awareness campaign", Paul's pick on the Lore Master's card; not on the side's own calm worlds: "agree"), tests MI80 to MI83; and
// §Targets (Lying in wait) AmbushWaitMaxDays 90 (Paul 2026-12-04), MI84, and old saves pinned at 30 load with 90, MI85.
public class MergedUprisingTests
{
    // T and X held by the Hand (X in revolt: Collective support 100, no garrison), H and Drift Harbour by the Collective (Drift Harbour in revolt),
    // Afar neutral. The first Step raises the two uprisings (slot 6.1), as in MI51.
    private static MissionWorld Worlds()
    {
        var w = new MissionWorld();
        w.Hold(T, Side.Hand, 0); w.Hold(X, Side.Hand, 100);
        w.Hold(H, Side.Collective, 100); w.Hold(DriftHarbour, Side.Collective, 0);
        w.Hold(Afar, null, 50);
        w.Game.Step();
        Assert.True(w.Host.Support.IsUprising(X) && w.Host.Support.IsUprising(DriftHarbour));
        Assert.False(w.Host.Support.IsUprising(T) || w.Host.Support.IsUprising(H));
        return w;
    }

    // m5-missions MI80: legality: a world the other side holds and the side's own world in revolt are legal; its own calm worlds and neutral
    // worlds are refused (BadTarget), for each side (the Incite and Subdue target rules, §Targets lines Incite Uprising and Subdue Uprising)
    [Fact]
    public void MI80_Legality()
    {
        var w = Worlds();
        foreach (var (side, enemyCalm, enemyRevolt, ownRevolt, ownCalm) in new[] { (Side.Hand, H, DriftHarbour, X, T), (Side.Collective, T, X, DriftHarbour, H) })
        {
            Assert.NotNull(w.M.UprisingKindFor(side, enemyCalm));
            Assert.NotNull(w.M.UprisingKindFor(side, enemyRevolt));
            Assert.NotNull(w.M.UprisingKindFor(side, ownRevolt));
            Assert.Null(w.M.UprisingTargetReason(side, enemyCalm));
            Assert.Null(w.M.UprisingTargetReason(side, ownRevolt));
            Assert.Null(w.M.UprisingKindFor(side, ownCalm));
            Assert.Null(w.M.UprisingKindFor(side, Afar));
            Assert.Equal(MissionReject.BadTarget, w.M.UprisingTargetReason(side, ownCalm));
            Assert.Equal(MissionReject.BadTarget, w.M.UprisingTargetReason(side, Afar));
        }
    }

    // m5-missions MI81: it resolves to Incite Uprising on a world the other side holds (calm or in revolt) and to Subdue Uprising on the side's
    // own world in revolt; the order sent with that kind is accepted and runs under that kind's rules
    [Fact]
    public void MI81_ResolvesToTheRightKind()
    {
        var w = Worlds();
        Assert.Equal(MissionKind.InciteUprising, w.M.UprisingKindFor(Side.Hand, H));
        Assert.Equal(MissionKind.InciteUprising, w.M.UprisingKindFor(Side.Hand, DriftHarbour));
        Assert.Equal(MissionKind.SubdueUprising, w.M.UprisingKindFor(Side.Hand, X));
        Assert.Equal(MissionKind.InciteUprising, w.M.UprisingKindFor(Side.Collective, T));
        Assert.Equal(MissionKind.InciteUprising, w.M.UprisingKindFor(Side.Collective, X));
        Assert.Equal(MissionKind.SubdueUprising, w.M.UprisingKindFor(Side.Collective, DriftHarbour));
        Assert.True(MissionModule.IsUprisingKind(MissionKind.InciteUprising) && MissionModule.IsUprisingKind(MissionKind.SubdueUprising));
        Assert.False(MissionModule.IsUprisingKind(MissionKind.Diplomacy));

        w.Agent(Ledger, DriftHarbour, lead: 100);
        w.Agent(Nobody, DriftHarbour, lead: 100);
        long subdue = w.Start(Side.Collective, w.M.UprisingKindFor(Side.Collective, DriftHarbour)!.Value, new[] { Ledger }, DriftHarbour);
        long incite = w.Start(Side.Collective, w.M.UprisingKindFor(Side.Collective, X)!.Value, new[] { Nobody }, X);
        w.Game.Step();
        Assert.Null(w.Reason(subdue));
        Assert.Null(w.Reason(incite));
        var started = w.Events<MissionStarted>().ToDictionary(e => e.Target, e => e.MissionKind);
        Assert.Equal(MissionKind.SubdueUprising, started[DriftHarbour]);
        Assert.Equal(MissionKind.InciteUprising, started[X]);
    }

    // m5-missions MI82: the names: the Hand's "Awareness campaign", the Collective's "Word of mouth"; the switch is on by default and reaches the module
    [Fact]
    public void MI82_NamesAndSwitch()
    {
        Assert.Equal("Awareness campaign", MissionModule.UprisingMissionName(Side.Hand));
        Assert.Equal("Word of mouth", MissionModule.UprisingMissionName(Side.Collective));
        Assert.True(new MissionParams().MergedUprisingMission);
        Assert.True(GameHost.New(1).Missions.Params.MergedUprisingMission);
        var off = GameHost.New(1, new GameSettings { Missions = new MissionParams { MergedUprisingMission = false } });
        Assert.False(off.Missions.Params.MergedUprisingMission);
    }

    // m5-missions MI83: the switch only merges what the player sees and orders: with it off the two missions are as before, and an AI game is
    // the same game either way (same state hash), because both core kinds and their rules are unchanged
    [Fact]
    [Trait("Category", "Play")]
    public void MI83_SwitchOffIsTheSameGame()
    {
        string Run(bool merged)
        {
            var h = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE,
                Settings = new GameSettings { Missions = new MissionParams { MergedUprisingMission = merged } } });
            var m = new AiMatch(h, AiLevels.For(AiLevel.Medium), AiLevels.For(AiLevel.Medium));
            m.RunTo(200);
            Assert.Equal(merged, h.Missions.Params.MergedUprisingMission);
            Assert.Contains(h.Game.Events.OfType<MissionStarted>(), e => MissionModule.IsUprisingKind(e.MissionKind)); // the kinds still run
            return h.StateHash();
        }
        Assert.Equal(Run(false), Run(true));
    }

    // m5-missions MI84: AmbushWaitMaxDays is 90 (Paul 2026-12-04, was 30), and a team waits when the leader's reach day is at most that many
    // days after its landing (the MI78 setup: max = the gap waits, max = the gap - 1 does not)
    [Fact]
    public void MI84_AmbushWaitIsNinetyDays()
    {
        Assert.Equal(90, new MissionParams().AmbushWaitMaxDays);
        Assert.Equal(90, GameHost.New(1).Missions.Params.AmbushWaitMaxDays);
        int gap = Gap(new MissionParams());
        Assert.True(gap is > 1 and <= 90, $"gap {gap}");
        Assert.Equal(gap, Gap(new MissionParams { AmbushWaitMaxDays = gap }));   // waits
        Assert.Equal(-1, Gap(new MissionParams { AmbushWaitMaxDays = gap - 1 })); // TargetInvalid on landing
    }

    // MI78's ambush: Forty-One walks from X to T; a Hand spy success on T records his inbound sighting; Ravilla's Abduction names T and lands
    // before him. The reach day minus the landing day when the team lies in wait, -1 when the mission ends TargetInvalid on landing.
    private static int Gap(MissionParams p)
    {
        var w = new MissionWorld(p);
        w.Agent(Ravilla, H, com: 100);
        w.Agent(FortyOne, X);
        w.Submit(s => new MoveCharacterOrder(s, Side.Collective, FortyOne, T));
        w.Game.Step();
        bool done = false;
        w.Game.RegisterHook("6.8", ctx => { if (done) return; done = true; w.Host.Fog.EspionageSuccess(ctx, Side.Hand, T); });
        w.Game.Step();
        int reach = w.Host.Fog.InboundReachDay(Side.Hand, FortyOne, T)!.Value;
        w.Start(Side.Hand, MissionKind.Abduction, new[] { Ravilla }, T, targetChar: FortyOne);
        w.Game.Step();
        w.Run(10);
        if (w.Events<MissionEnded>().Any(e => e.Outcome == MissionOutcome.TargetInvalid)) return -1;
        return reach - w.Events<MissionLanded>().Single().Day;
    }

    // m5-missions MI85: a save pinned with AmbushWaitMaxDays 30 (the DEFAULT before 2026-12-04) loads with 90, as #377 did for the 240-day win;
    // the state is the same; another value (here 45, and 0 = off) loads as saved
    [Fact]
    public void MI85_AnOldSaveWithThirtyDaysLoadsWithNinety()
    {
        foreach (var (pinned, loaded) in new[] { (30, 90), (45, 45), (0, 0) })
        {
            var h = NewGame.Create(GameData.Default, new NewGameOptions { Seed = 1, Preset = StartPreset.MedA,
                Settings = new GameSettings { DealMode = DealMode.File, Missions = new MissionParams { AmbushWaitMaxDays = pinned } } });
            h.Game.Step();
            string save = h.SaveWithSettings();
            Assert.Contains($"\"AmbushWaitMaxDays\":{pinned},", save);
            var l = GameHost.Load(save);
            Assert.Equal(loaded, l.Missions.Params.AmbushWaitMaxDays);
            Assert.Equal(h.StateHash(), l.StateHash());
        }
    }
}
