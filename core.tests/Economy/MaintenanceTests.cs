using Praedra.Core.Clock;
using Praedra.Core.Economy;

namespace Praedra.Core.Tests.Economy;

// Tests of m2-maintenance (ids M1 to M27) on the real costs file. Hook time T = K + 1; events carry Day = T.
// Hand fixture E: 7 mines and 7 refineries (capacity 350); Orbital Shipyard id 100; 4 Mandate ids 101 to 104;
// 10 Pacifier Regiments ids 105 to 114; all completed. Load = 13 + 4 x 71 + 10 x 6 = 357.
public class MaintenanceTests
{
    private const string Home = "Classis";

    private static EcoWorld FixtureE(EcoWorld? w = null)
    {
        w ??= new EcoWorld();
        w.Hold(Home, Side.Hand, 100);
        for (int i = 1; i <= 7; i++) w.Mine(Home, id: i);
        for (int i = 8; i <= 14; i++) w.Refinery(Home, id: i);
        w.Eco.AddFacility(Home, FacilityKind.OrbitalShipyard, id: 100);
        for (int i = 101; i <= 104; i++) w.Eco.AddObject(Side.Hand, "Mandate", id: i);
        for (int i = 105; i <= 114; i++) w.Eco.AddObject(Side.Hand, "Pacifiers", id: i);
        return w;
    }

    private static EcoWorld Pairs(int mines, int refineries, bool extraMineInDelivery = false)
    {
        var w = new EcoWorld();
        w.Hold(Home, Side.Hand, 100);
        for (int i = 0; i < mines; i++) w.Mine(Home);
        for (int i = 0; i < refineries; i++) w.Refinery(Home);
        if (extraMineInDelivery) w.Mine(Home, completed: false);
        return w;
    }

    private static List<ObjectScrapped> Scraps(EcoWorld w) => w.Events<ObjectScrapped>();

    // m2-maintenance M1, M2, M3, M4
    [Theory]
    [InlineData(7, 7, false, 350)]
    [InlineData(7, 3, false, 150)]
    [InlineData(0, 5, false, 0)]
    [InlineData(7, 7, true, 350)]
    public void M1_to_M4_Capacity(int mines, int refineries, bool inDelivery, int capacity) =>
        Assert.Equal(capacity, Pairs(mines, refineries, inDelivery).Eco.Capacity(Side.Hand));

    // m2-maintenance M5
    [Fact]
    public void M5_FixtureELoadIs357AndFreeIsMinusSeven()
    {
        var w = FixtureE();
        Assert.Equal(357, w.Eco.Load(Side.Hand));
        Assert.Equal(-7, w.Eco.Free(Side.Hand));
    }

    // m2-maintenance M6
    [Fact]
    public void M6_MinesAndRefineriesCostNoMaintenance()
    {
        var w = FixtureE();
        w.Mine(Home); w.Refinery(Home);
        Assert.Equal(357, w.Eco.Load(Side.Hand));
        Assert.Equal(400, w.Eco.Capacity(Side.Hand));
    }

    // m2-maintenance M7 (the order itself is construction's; the three Mandate objects it would create are added here)
    [Fact]
    public void M7_QueuedShipsCountAtOnceButAreNotAutoscrappable()
    {
        // B5b 2026-10-18: the autoscrap timer is armed when the overdraft is first seen (B5b §6, [EXE-own] 0x5329f0).
        // These worlds are over from Day 0; the 6.7 hook first sees it at T = 1, so the first firing is T = 11 (was 10).
        var w = new EcoWorld();
        w.Eco.AutoscrapMode = AutoscrapMode.Classic; // the Classic draw (switch); the default is InfrastructureFirst (M23, M24)
        w.Hold(Home, Side.Hand);
        int a = w.Eco.AddObject(Side.Hand, "Mandate"); // 71
        int b = w.Eco.AddObject(Side.Hand, "Indenture");       // 29
        Assert.Equal(100, w.Eco.Load(Side.Hand));
        for (int i = 0; i < 3; i++) w.Eco.AddObject(Side.Hand, "Mandate", completed: false);
        Assert.Equal(313, w.Eco.Load(Side.Hand));
        w.Run(11); // capacity 0: autoscrap fires at hook time 11 over the two completed objects only
        var s = Assert.Single(Scraps(w));
        Assert.Contains(s.Object, new[] { a, b });
        Assert.Single(w.Stub!.Requests.Where(r => r.Max == 1));
    }

    // m2-maintenance M8
    [Fact]
    public void M8_CancellingQueuedShipsGivesBackMaintenanceButNoRefined()
    {
        var w = new EcoWorld();
        w.Hold(Home, Side.Hand);
        w.Eco.AddObject(Side.Hand, "Mandate"); w.Eco.AddObject(Side.Hand, "Indenture");
        var queued = Enumerable.Range(0, 3).Select(_ => w.Eco.AddObject(Side.Hand, "Mandate", completed: false)).ToList();
        foreach (var id in queued) w.Eco.RemoveObject(id);
        Assert.Equal(100, w.Eco.Load(Side.Hand));
        Assert.Equal(0, w.Eco.Refined(Side.Hand));
    }

    // m2-maintenance M9 (there is no character object; a zero-maintenance object stands in: Repossessors, cost 0)
    [Fact]
    public void M9_ZeroMaintenanceObjectsDoNotChangeLoad()
    {
        var w = FixtureE();
        w.Eco.AddObject(Side.Hand, "Repossessors");
        Assert.Equal(357, w.Eco.Load(Side.Hand));
    }

    // m2-maintenance M10
    [Fact]
    public void M10_NeutralShipyardIsInNoSidesLoad()
    {
        var w = new EcoWorld();
        w.Eco.AddFacility("The Thaw", FacilityKind.OrbitalShipyard);
        Assert.Equal(0, w.Eco.Load(Side.Hand));
        Assert.Equal(0, w.Eco.Load(Side.Collective));
    }

    // m2-maintenance M11
    [Fact]
    public void M11_TimerFirstDueTenDaysAfterTheOverdraftIsSeen()
    {
        // B5b 2026-10-18: the autoscrap timer is armed when the overdraft is first seen (B5b §6, [EXE-own] 0x5329f0).
        // These worlds are over from Day 0; the 6.7 hook first sees it at T = 1, so the first firing is T = 11 (was 10).
        var w = FixtureE();
        w.Run(10); // Steps 0 to 9
        Assert.Empty(Scraps(w));
        Assert.Equal(0, w.Stub!.Count(0, 14));
        w.Run(1); // Step 10: K + 1 = 11
        Assert.Single(Scraps(w));
        Assert.Equal(11, Scraps(w)[0].Day);
    }

    // m2-maintenance M12
    [Fact]
    public void M12_ClassicDrawZeroScrapsTheShipyard()
    {
        // B5b 2026-10-18: the autoscrap timer is armed when the overdraft is first seen (B5b §6, [EXE-own] 0x5329f0).
        // These worlds are over from Day 0; the 6.7 hook first sees it at T = 1, so the first firing is T = 11 (was 10).
        var w = FixtureE();
        w.Eco.AutoscrapMode = AutoscrapMode.Classic; // the Classic draw (switch); the default is InfrastructureFirst (M23, M24)
        w.Stub!.Expect(0, 14, 0);
        w.Run(11);
        var s = Assert.Single(Scraps(w));
        Assert.Equal((100, 10, "Autoscrap"), (s.Object, s.Refund, s.Reason));
        Assert.Equal(344, w.Eco.Load(Side.Hand));
        Assert.Equal(1, w.Stub.Count(0, 14)); // eligible = ids 100 to 114, 15 objects
        Assert.Null(w.Eco.Find(100));
    }

    // m2-maintenance M13
    [Fact]
    public void M13_ClassicDrawFourteenScrapsTheLastRegimentAndTheTimerFiresAgain()
    {
        // B5b 2026-10-18: the autoscrap timer is armed when the overdraft is first seen (B5b §6, [EXE-own] 0x5329f0).
        // These worlds are over from Day 0; the 6.7 hook first sees it at T = 1, so the first firing is T = 11 (was 10).
        var w = FixtureE();
        w.Eco.AutoscrapMode = AutoscrapMode.Classic; // the Classic draw (switch); the default is InfrastructureFirst (M23, M24)
        w.Stub!.Expect(0, 14, 14);
        w.Run(11);
        var s = Assert.Single(Scraps(w));
        Assert.Equal((114, 4), (s.Object, s.Refund));
        Assert.Equal(351, w.Eco.Load(Side.Hand)); // still over capacity 350 by 1
        w.Run(10); // Step 20 (K + 1 = 21)
        Assert.Equal(2, Scraps(w).Count);
        Assert.Equal(21, Scraps(w)[1].Day);
    }

    // m2-maintenance M14
    [Fact]
    public void M14_SmartScrapsRegimentsFirstCheapestLowestIdWithNoDraws()
    {
        // B5b 2026-10-18: the autoscrap timer is armed when the overdraft is first seen (B5b §6, [EXE-own] 0x5329f0).
        // These worlds are over from Day 0; the 6.7 hook first sees it at T = 1, so the first firing is T = 11 (was 10).
        var w = FixtureE();
        w.Eco.AutoscrapMode = AutoscrapMode.Smart;
        w.Run(11);
        Assert.Equal(105, Assert.Single(Scraps(w)).Object);
        Assert.Equal(4, Scraps(w)[0].Refund);
        Assert.Equal(351, w.Eco.Load(Side.Hand));
        w.Run(10);
        Assert.Equal(new[] { 105, 106 }, Scraps(w).Select(x => x.Object).ToArray());
        Assert.Equal(345, w.Eco.Load(Side.Hand));
        Assert.DoesNotContain(w.Stub!.Requests, r => r.Max is 13 or 14); // autoscrap made no draw
    }

    // m2-maintenance M15
    [Fact]
    public void M15_SmartWithOnlyYardsWarnsThenScrapsTheCheapestYard()
    {
        // B5b 2026-10-18: the autoscrap timer is armed when the overdraft is first seen (B5b §6, [EXE-own] 0x5329f0).
        // These worlds are over from Day 0; the 6.7 hook first sees it at T = 1, so the first firing is T = 11 (was 10).
        var w = new EcoWorld();
        w.Hold(Home, Side.Hand);
        w.Mine(Home); w.Refinery(Home); // capacity 50
        w.Eco.AddFacility(Home, FacilityKind.OrbitalShipyard, id: 10);
        w.Eco.AddFacility(Home, FacilityKind.OrbitalShipyard, id: 11);
        w.Eco.AddFacility(Home, FacilityKind.AdvancedShipyard, id: 12);
        w.Eco.AddFacility(Home, FacilityKind.ConstructionYard, id: 13); // load 13 + 13 + 20 + 10 = 56
        w.Eco.AutoscrapMode = AutoscrapMode.Smart;
        w.Run(11);
        var kinds = w.Game.Events.Where(e => e is AutoscrapWarning or ObjectScrapped).Select(e => e.Kind).ToArray();
        Assert.Equal(new[] { "AutoscrapWarning", "ObjectScrapped" }, kinds);
        Assert.Equal(13, Scraps(w)[0].Object); // cost 10 beats cost 20
        Assert.Equal(13, w.Events<AutoscrapWarning>()[0].Object);
    }

    // m2-maintenance M23
    [Fact]
    public void M23_InfrastructureFirstIsTheDefaultAndScrapsTheShipyardBeforeAnyUnitWithNoDraws()
    {
        // Paul 2026-11-15: "Scrapping must target infrastructure first". Fixture E's only building with upkeep is the shipyard (id 100).
        var w = FixtureE();
        Assert.Equal(AutoscrapMode.InfrastructureFirst, w.Eco.AutoscrapMode);
        w.Run(11);
        var s = Assert.Single(Scraps(w));
        Assert.Equal((100, 10, "Autoscrap"), (s.Object, s.Refund, s.Reason));
        Assert.Equal(344, w.Eco.Load(Side.Hand)); // under 350: no more firings
        w.Run(10);
        Assert.Single(Scraps(w));
        Assert.DoesNotContain(w.Stub!.Requests, r => r.Max is 13 or 14); // autoscrap made no draw
    }

    // m2-maintenance M24
    [Fact]
    public void M24_InfrastructureFirstOrderDefencesTrainingShipyardsConstructionYardsThenUnitsNeverMinesOrRefineries()
    {
        var w = new EcoWorld();
        w.Hold(Home, Side.Hand);
        w.Mine(Home, id: 1); w.Refinery(Home, id: 2);                       // capacity 50
        w.Eco.AddFacility(Home, FacilityKind.ConstructionYard, id: 10);     // 10
        w.Eco.AddFacility(Home, FacilityKind.OrbitalShipyard, id: 11);      // 13
        w.Eco.AddFacility(Home, FacilityKind.TrainingFacility, id: 12);     // 10
        w.Eco.AddFacility(Home, FacilityKind.Lien150, id: 13);              // 4
        w.Eco.AddFacility(Home, FacilityKind.CovenantI, id: 14);            // 7: highest upkeep first inside the defences
        w.Eco.AddObject(Side.Hand, "Pacifiers", id: 20);                    // 6
        w.Eco.AddObject(Side.Hand, "Mandate", id: 21);                      // 71: load 121, far over 50
        w.Run(11 + 10 * 6);                                                 // seven firings: Steps 10, 20, ... 70
        Assert.Equal(new[] { 14, 13, 12, 11, 10, 20, 21 }, Scraps(w).Select(x => x.Object).ToArray());
        Assert.NotNull(w.Eco.Find(1)); Assert.NotNull(w.Eco.Find(2));      // the mine and the refinery stay
        Assert.Equal(0, w.Eco.Load(Side.Hand));
    }

    // m2-maintenance M25
    [Fact]
    public void M25_InfrastructureFirstScrapsTheBuildingWithTheMostUpkeepSoOneFiringEndsTheOverdraft()
    {
        // Ponytail on #303: cheapest first would take three Lien-150 batteries (upkeep 4 each) to end 9 over; the Escrow (12) ends it at once.
        var w = new EcoWorld();
        w.Hold(Home, Side.Hand);
        w.Mine(Home, id: 1); w.Refinery(Home, id: 2);                       // capacity 50
        for (int i = 10; i < 20; i++) w.Eco.AddFacility(Home, FacilityKind.Lien150, id: i); // 40
        w.Eco.AddFacility(Home, FacilityKind.CovenantI, id: 20);            // 7
        w.Eco.AddFacility(Home, FacilityKind.EscrowI, id: 21);              // 12: load 59
        w.Run(11 + 10 * 3);
        Assert.Equal(21, Assert.Single(Scraps(w)).Object);
        Assert.Equal(47, w.Eco.Load(Side.Hand));
    }

    // m2-maintenance M26
    [Theory]
    [InlineData(true, new[] { 21, 20, 11, 10, 30, 31 })]    // DEFAULT: Charter's walls after the construction yard
    [InlineData(false, new[] { 11, 10, 21, 20, 30, 31 })]   // switch off: the 2026-11-15 order (QA-138: Charter stripped first)
    public void M26_TheCapitalsDefencesGoAfterEveryOtherBuilding(bool capitalLast, int[] order)
    {
        var w = new EcoWorld();
        w.Eco.CapitalDefencesLast = capitalLast;
        w.Hold("Charter", Side.Hand); w.Hold(Home, Side.Hand);
        w.Mine(Home, id: 1); w.Refinery(Home, id: 2);                        // capacity 50
        w.Eco.AddFacility("Charter", FacilityKind.Lien150, id: 10);          // 4
        w.Eco.AddFacility("Charter", FacilityKind.CovenantI, id: 11);        // 7
        w.Eco.AddFacility(Home, FacilityKind.ConstructionYard, id: 20);      // 10
        w.Eco.AddFacility(Home, FacilityKind.Lien150, id: 21);               // 4
        w.Eco.AddObject(Side.Hand, "Pacifiers", id: 30);                     // 6
        w.Eco.AddObject(Side.Hand, "Mandate", id: 31);                       // 71: load 102
        w.Run(11 + 10 * 5);                                                  // six firings
        Assert.Equal(order, Scraps(w).Select(x => x.Object).ToArray());
    }

    // m2-maintenance M27
    [Theory]
    [InlineData(Praedra.Core.Fog.HqStatus.AtRest, new[] { 20, 10, 31 })]
    [InlineData(Praedra.Core.Fog.HqStatus.InTransit, new[] { 20, 10, 31 })]   // on its way to Sourwater: that world's walls already count
    [InlineData(Praedra.Core.Fog.HqStatus.Destroyed, new[] { 10, 20, 31 })]   // no Hearth, no capital: the plain order
    public void M27_TheCollectivesCapitalIsTheWorldTheHearthRestsOnOrIsGoingTo(Praedra.Core.Fog.HqStatus status, int[] order)
    {
        var w = new EcoWorld();
        w.Hold("Sourwater", Side.Collective); w.Hold(Home, Side.Collective);
        var hq = w.State.Scenario.Hq;
        hq.Status = status;
        if (status == Praedra.Core.Fog.HqStatus.InTransit) { hq.From = Home; hq.Path = new() { Home, "Sourwater" }; }
        else hq.System = "Sourwater";
        w.Mine(Home, id: 1); w.Refinery(Home, id: 2);                        // capacity 50
        w.Eco.AddFacility("Sourwater", FacilityKind.CovenantI, id: 10);      // 7
        w.Eco.AddFacility(Home, FacilityKind.ConstructionYard, id: 20);      // 10
        w.Eco.AddObject(Side.Collective, "Mandate", id: 31);                 // 71: load 88
        w.Run(11 + 10 * 2);
        Assert.Equal(order, Scraps(w).Select(x => x.Object).ToArray());
    }

    // m2-maintenance M28
    [Theory]
    [InlineData(true, false, new[] { 30, 31, 50 }, new[] { 11, 21, 31 })] // one a firing: the world with the most spare, then lowest name; Charter's never count
    [InlineData(true, true, new[] { 30, 31, 50 }, new[] { 11, 11, 11 })]  // SpareRegimentsAtOnce: one firing ends the overdraft (17 over: three regiments)
    [InlineData(false, false, new[] { 20, 30 }, new[] { 11, 21 })]        // DEFAULT off: the shipyard first, then the cheapest unit
    public void M28_SpareRegimentsGoBeforeAnyBuilding(bool spareFirst, bool atOnce, int[] order, int[] days)
    {
        var w = new EcoWorld();
        w.Eco.SpareRegimentsFirst = spareFirst;
        w.Eco.SpareRegimentsAtOnce = atOnce;
        w.Eco.RequiredGarrisonOf = s => s == Home ? 1 : 0;                   // Classis needs 1 (+1 buffer): 2 spare; Sourwater 0 (+1): 1 spare
        w.Hold("Charter", Side.Hand); w.Hold(Home, Side.Hand); w.Hold("Sourwater", Side.Hand);
        w.Mine(Home, id: 1); w.Refinery(Home, id: 2);                        // capacity 50
        w.Eco.AddFacility(Home, FacilityKind.OrbitalShipyard, id: 20);       // 13
        for (int i = 30; i < 34; i++) w.Eco.AddObject(Side.Hand, "Pacifiers", Home, id: i);        // 4 x 6
        for (int i = 50; i < 52; i++) w.Eco.AddObject(Side.Hand, "Pacifiers", "Sourwater", id: i); // 2 x 6
        for (int i = 40; i < 43; i++) w.Eco.AddObject(Side.Hand, "Pacifiers", "Charter", id: i);   // 3 x 6, the capital: load 67
        w.Run(11 + 10 * 3);
        Assert.Equal(order, Scraps(w).Select(x => x.Object).ToArray());
        Assert.Equal(days, Scraps(w).Select(x => x.Day).ToArray());
        if (spareFirst) Assert.NotNull(w.Eco.Find(20));                      // the shipyard stays
    }

    // m2-maintenance M29
    [Theory]
    [InlineData(false, new[] { 30 })]   // no enemy world one step away: a spare regiment goes
    [InlineData(true, new[] { 20 })]    // the Collective holds a world one step away: Classis is the front, its regiments are never spare
    public void M29_RegimentsOnTheFrontAreNeverSpare(bool front, int[] order)
    {
        var w = new EcoWorld();
        w.Eco.SpareRegimentsFirst = true;
        w.Eco.RequiredGarrisonOf = _ => 0;
        w.Hold(Home, Side.Hand);
        if (front) w.Hold(TestData.RealGalaxy.Systems[TestData.RealGalaxy.NearOf(EcoWorld.IndexOf(Home))[0]].Name, Side.Collective);
        w.Mine(Home, id: 1); w.Refinery(Home, id: 2);                        // capacity 50
        w.Eco.AddFacility(Home, FacilityKind.OrbitalShipyard, id: 20);       // 13
        for (int i = 30; i < 37; i++) w.Eco.AddObject(Side.Hand, "Pacifiers", Home, id: i); // 7 x 6: load 55
        w.Run(11 + 10 * 2);
        Assert.Equal(order, Scraps(w).Select(x => x.Object).ToArray());
    }

    // m2-maintenance M16
    [Fact]
    public void M16_LoadEqualToCapacityDoesNothingAndDrawsNothing()
    {
        var w = new EcoWorld();
        w.Hold(Home, Side.Hand);
        w.Mine(Home); w.Refinery(Home);
        for (int i = 0; i < 5; i++) w.Eco.AddFacility(Home, FacilityKind.ConstructionYard); // load 50 = capacity 50
        w.Run(10);
        Assert.Empty(Scraps(w));
        Assert.Equal(0, w.Stub!.Count(0, 4));
    }

    private static int Submit(EcoWorld w, int obj, Side side = Side.Hand) =>
        (int)w.Game.Submit(seq => new ScrapObjectOrder(seq, side, obj));

    // m2-maintenance M17
    [Fact]
    public void M17_PlayerScrapIsImmediateWithRefund()
    {
        var w = FixtureE();
        Submit(w, 101);
        w.Run(1);
        var s = Assert.Single(Scraps(w));
        Assert.Equal((101, 56, "Order", Side.Hand), (s.Object, s.Refund, s.Reason, s.Side));
        Assert.Equal(357 - 71, w.Eco.Load(Side.Hand));
        Assert.Equal(56, w.Eco.Refined(Side.Hand));
        Assert.Single(w.Events<OrderAccepted>());
    }

    [Fact]
    public void ScrapOrderRejections()
    {
        var w = FixtureE();
        w.Eco.AddObject(Side.Hand, "Mandate", id: 200, completed: false);
        Submit(w, 999); Submit(w, 101, Side.Collective); Submit(w, 200);
        w.Run(1);
        Assert.Equal(new[] { RejectReason.UnknownObject, RejectReason.NotYours, RejectReason.NotCompleted },
            w.Events<OrderRejected>().Select(r => r.Reason).ToArray());
        Assert.Equal(357 + 71, w.Eco.Load(Side.Hand));
    }

    // m2-maintenance M18
    [Fact]
    public void M18_ScrappingAMineRefundsTenAndLowersCapacity()
    {
        var w = FixtureE();
        Submit(w, 1);
        w.Run(1);
        Assert.Equal(10, Scraps(w)[0].Refund);
        Assert.Equal(300, w.Eco.Capacity(Side.Hand));
        Assert.True(w.Eco.Load(Side.Hand) > w.Eco.Capacity(Side.Hand));
    }

    // m2-maintenance M19 (the planet-killer shield's refund of 12) is gone with the shield (cut: data/design/cut-classes.csv).

    // m2-maintenance M20
    [Fact]
    public void M20_CollectiveFiresBeforeHandOnTheSameDay()
    {
        // B5b 2026-10-18: the autoscrap timer is armed when the overdraft is first seen (B5b §6, [EXE-own] 0x5329f0).
        // These worlds are over from Day 0; the 6.7 hook first sees it at T = 1, so the first firing is T = 11 (was 10).
        var w = FixtureE();
        w.Eco.AutoscrapMode = AutoscrapMode.Classic; // the Classic draw (switch); the default is InfrastructureFirst (M23, M24)
        w.Hold("Caminus", Side.Collective);
        w.Mine("Caminus"); w.Refinery("Caminus");
        for (int i = 0; i < 3; i++) w.Eco.AddObject(Side.Collective, "Ark"); // 210 over capacity 50
        w.Run(11);
        Assert.Equal(new[] { Side.Collective, Side.Hand }, Scraps(w).Select(s => s.Side).ToArray());
        int a = w.Stub!.Requests.IndexOf((0, 2)), e = w.Stub.Requests.IndexOf((0, 14));
        Assert.True(a >= 0 && e > a);
    }

    // m2-maintenance M21
    [Fact]
    public void M21_OnlyCompletedObjectsAreEligible()
    {
        // B5b 2026-10-18: the autoscrap timer is armed when the overdraft is first seen (B5b §6, [EXE-own] 0x5329f0).
        // These worlds are over from Day 0; the 6.7 hook first sees it at T = 1, so the first firing is T = 11 (was 10).
        var w = new EcoWorld();
        w.Eco.AutoscrapMode = AutoscrapMode.Classic; // the Classic draw (switch); the default is InfrastructureFirst (M23, M24)
        w.Hold(Home, Side.Hand);
        int done = w.Eco.AddObject(Side.Hand, "Pacifiers");
        w.Eco.AddObject(Side.Hand, "Pacifiers", completed: false);
        w.Run(11);
        Assert.Equal(done, Assert.Single(Scraps(w)).Object);
        Assert.Equal(1, w.Stub!.Count(0, 0)); // list of one
    }

    // m2-maintenance M22
    [Fact]
    public void M22_SameSeedSameHashAndDrawsMatchFirings()
    {
        (string hash, long draws, int scraps, int firstCycles) Run()
        {
            var w = FixtureE(new EcoWorld(seed: 5));
            w.Eco.AutoscrapMode = AutoscrapMode.Classic; // the Classic draw (switch)
            w.Run(2000);
            return (GameSave.StateHash(w.Game), w.Game.Rng.Draws, Scraps(w).Count, w.E.Objects.Values.Count(o => o.FirstDone));
        }
        var a = Run(); var b = Run();
        Assert.Equal(a.hash, b.hash);
        Assert.True(a.scraps > 0);
        Assert.Equal(a.firstCycles + a.scraps, a.draws); // support 100 gives no smuggling draws; one pick per firing over capacity
    }
}
