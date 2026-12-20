using Praedra.Core.Clock;
using Praedra.Core.Missions;
using static Praedra.Core.Tests.Missions.MissionWorld;

namespace Praedra.Core.Tests.Missions;

// m5-missions §Tests MI89 to MI96: RecallMission (Paul 2026-12-19: gains kept, no refund; a team in flight turns around; a working team makes
// one last guard check, then stays at a held target with support above 60, else goes home).
public class MissionRecallTests
{
    // m5-missions MI89: recalled in the Step it was ordered, before it left: free at home at once, no departure, no draw
    [Fact]
    public void MI89_RecallBeforeLeaving_FreeAtHome()
    {
        var w = new MissionWorld();
        w.Hold(H, Side.Collective, 100);
        w.Agent(Ledger, H, esp: 50, com: 50);
        int id = w.Game.State.Economy.NextObjectId;
        w.Start(Side.Collective, MissionKind.Sabotage, new[] { Ledger }, T);
        long r = w.Submit(s => new RecallMissionOrder(s, Side.Collective, id));
        w.Game.Step();
        Assert.Null(w.Reason(r));
        Assert.Equal(id, w.LastMission);
        Assert.Equal(MissionOutcome.Recalled, w.Events<MissionEnded>().Single().Outcome);
        Assert.Equal(H, w.Events<MissionReturned>().Single().At);
        Assert.Empty(w.Events<MissionDeparted>());
        Assert.Null(w.M.Get(id));
        Assert.Equal(H, w.Ch.Get(Ledger)!.System);
        Assert.Empty(w.Stub!.Requests);
    }

    // m5-missions MI90: Espionage T -> X (7 ticks) leaves in Step 0 (A = 7); recalled in Step 4 it has flown 4 days: it turns back
    // (MissionDeparted Returning to T, arrival day 8), never lands, and is free at T in Step 7
    [Fact]
    public void MI90_RecallInFlight_TurnsBack()
    {
        var w = new MissionWorld();
        w.Hold(T, Side.Collective, 100);
        w.Agent(Ledger, T, esp: 100);
        w.Start(Side.Collective, MissionKind.Espionage, new[] { Ledger }, X);
        w.Game.Step(); // Step 0
        int id = w.LastMission;
        Assert.Equal(7, w.Events<MissionStarted>().Single().ArrivalDay);
        w.Run(3); // Steps 1 to 3
        Assert.Null(w.Try(s => new RecallMissionOrder(s, Side.Collective, id))); // Step 4
        Assert.Equal(MissionOutcome.Recalled, w.Events<MissionEnded>().Single().Outcome);
        var back = w.Events<MissionDeparted>().Last();
        Assert.Equal((true, 4, T, 8), (back.Returning, back.Day, back.Destination, back.ArrivalDay));
        w.Run(2); // Steps 5, 6
        Assert.Empty(w.Events<MissionReturned>());
        w.Game.Step(); // Step 7
        Assert.Equal((8, T), (w.Events<MissionReturned>().Single().Day, w.Events<MissionReturned>().Single().At));
        Assert.Empty(w.Events<MissionLanded>());
        Assert.Equal(T, w.Ch.Get(Ledger)!.System);
        Assert.Null(w.M.Get(id));
    }

    // m5-missions MI96: MI90, but the Collective loses T while the team flies back: it lands at T in Step 7, does not stop on enemy ground,
    // and goes on to H (held, 3 ticks) in Step 8: free at H in Step 10
    [Fact]
    public void MI96_RecallInFlight_HomeLost_GoesOnToAHeldWorld()
    {
        var w = new MissionWorld();
        w.Hold(H, Side.Collective, 100);
        w.Hold(T, Side.Collective, 100);
        w.Agent(Ledger, T, esp: 100);
        w.Start(Side.Collective, MissionKind.Espionage, new[] { Ledger }, X);
        w.Game.Step(); // Step 0
        int id = w.LastMission;
        w.Run(3);
        Assert.Null(w.Try(s => new RecallMissionOrder(s, Side.Collective, id))); // Step 4
        w.Hold(T, Side.Hand, 0);
        w.Run(3); // Steps 5 to 7: lands at T
        Assert.Empty(w.Events<MissionReturned>());
        Assert.Equal(MissionPhase.ReturnPending, w.M.Get(id)!.Phase);
        w.Game.Step(); // Step 8
        var on = w.Events<MissionDeparted>().Last();
        Assert.Equal((true, 8, T, H, 11), (on.Returning, on.Day, on.From, on.Destination, on.ArrivalDay));
        w.Run(2); // Steps 9, 10
        Assert.Equal((11, H), (w.Events<MissionReturned>().Single().Day, w.Events<MissionReturned>().Single().At));
        Assert.Equal(H, w.Ch.Get(Ledger)!.System);
    }

    // Outreach from H to T: the Hand holds both, the Collective's support at T is given; Varo lands and works.
    private static (MissionWorld W, int Id) OutreachWorking(int collectiveSupportAtT)
    {
        var w = new MissionWorld();
        w.Hold(H, Side.Hand, 0);
        w.Hold(T, Side.Hand, collectiveSupportAtT);
        w.Agent(Varo, H, dip: 100);
        w.Start(Side.Hand, MissionKind.Diplomacy, new[] { Varo }, T);
        w.Game.Step();
        int id = w.LastMission;
        w.RunUntilWorking(id);
        Assert.Equal(MissionPhase.Working, w.M.Get(id)!.Phase);
        return (w, id);
    }

    // m5-missions MI91: working at T, which the Hand holds at 61 support: the recalled team stays at T, free; no trip home
    [Fact]
    public void MI91_RecallWorking_AboveTheLine_StaysAtTheTarget()
    {
        var (w, id) = OutreachWorking(39);
        Assert.Null(w.Try(s => new RecallMissionOrder(s, Side.Hand, id)));
        Assert.Equal(MissionOutcome.Recalled, w.Events<MissionEnded>().Single().Outcome);
        Assert.Equal(T, w.Events<MissionReturned>().Single().At);
        Assert.DoesNotContain(w.Events<MissionDeparted>(), d => d.Returning);
        Assert.Null(w.M.Get(id));
        Assert.Equal(T, w.Ch.Get(Varo)!.System);
    }

    // m5-missions MI92: the same at exactly 60 support (the line is "above 60"): the team goes home to H, leaving in the same Step
    [Fact]
    public void MI92_RecallWorking_AtTheLine_GoesHome()
    {
        var (w, id) = OutreachWorking(40);
        int day = w.Game.Day;
        Assert.Null(w.Try(s => new RecallMissionOrder(s, Side.Hand, id)));
        Assert.Equal(MissionOutcome.Recalled, w.Events<MissionEnded>().Single().Outcome);
        var dep = w.Events<MissionDeparted>().Last();
        Assert.Equal((true, day, H), (dep.Returning, dep.Day, dep.Destination));
        w.Run(3);
        Assert.Equal(H, w.Events<MissionReturned>().Single().At);
        Assert.Equal(H, w.Ch.Get(Varo)!.System);
    }

    // Hand Espionage on T, which the Collective holds; no guards while the team flies in and lands.
    private static (MissionWorld W, int Id) SpyWorking()
    {
        var w = new MissionWorld();
        w.Hold(H, Side.Hand, 0);
        w.Hold(T, Side.Collective, 100);
        w.Agent(Varo, H, esp: 60);
        w.Start(Side.Hand, MissionKind.Espionage, new[] { Varo }, T);
        w.Game.Step();
        int id = w.LastMission;
        w.RunUntilWorking(id);
        Assert.Equal(MissionPhase.Working, w.M.Get(id)!.Phase);
        return (w, id);
    }

    // m5-missions MI93: no guard at T: the last check draws nothing (no betrayal draw either); the team goes home (T is not the Hand's)
    [Fact]
    public void MI93_RecallWorking_NoGuards_NoDraw()
    {
        var (w, id) = SpyWorking();
        int from = w.Stub!.Requests.Count;
        Assert.Null(w.Try(s => new RecallMissionOrder(s, Side.Hand, id)));
        Assert.Empty(w.RequestsSince(from));
        Assert.Equal(MissionOutcome.Recalled, w.Events<MissionEnded>().Single().Outcome);
        Assert.Equal(H, w.Events<MissionDeparted>().Last().Destination);
    }

    // m5-missions MI94: a Strikers regiment arrives at T while the team works; on recall it gets one detection draw (the stub's 0 detects):
    // the mission is foiled at the target (code 4) and ends Foiled, not Recalled; no betrayal draw
    [Fact]
    public void MI94_RecallWorking_LastGuardCheckCanFoil()
    {
        var (w, id) = SpyWorking();
        w.Unit(Side.Collective, Guerrillas, T);
        int betrayals = w.Events<MissionBetrayalRoll>().Count;
        Assert.Null(w.Try(s => new RecallMissionOrder(s, Side.Hand, id)));
        Assert.True(w.Events<MissionDetectionRoll>().Single().Detected);
        Assert.Equal(MissionModule.FoilCodeAtTarget, w.Events<MissionFoiled>().Single().EndCode);
        Assert.Equal(MissionOutcome.Foiled, w.Events<MissionEnded>().Single().Outcome);
        Assert.Equal(betrayals, w.Events<MissionBetrayalRoll>().Count);
    }

    // m5-missions MI95: refusals: an unknown mission (UnknownMission), another side's (NotYours), a team already on its way home (AlreadyReturning)
    [Fact]
    public void MI95_Refusals()
    {
        var (w, id) = OutreachWorking(40);
        long unknown = w.Submit(s => new RecallMissionOrder(s, Side.Hand, 9999));
        long notYours = w.Submit(s => new RecallMissionOrder(s, Side.Collective, id));
        long first = w.Submit(s => new RecallMissionOrder(s, Side.Hand, id));
        long second = w.Submit(s => new RecallMissionOrder(s, Side.Hand, id));
        w.Game.Step();
        Assert.Equal(MissionReject.UnknownMission, w.Reason(unknown));
        Assert.Equal(RejectReason.NotYours, w.Reason(notYours));
        Assert.Null(w.Reason(first));
        Assert.Equal(MissionReject.AlreadyReturning, w.Reason(second));
        Assert.Equal(MissionReject.AlreadyReturning, w.Try(s => new RecallMissionOrder(s, Side.Hand, id))); // flying home
    }
}
