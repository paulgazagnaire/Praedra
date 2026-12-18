using Praedra.Core.Clock;
using Praedra.Core.Construction;
using Praedra.Core.Control;
using Praedra.Core.Economy;
using Praedra.Core.Setup;
using Xunit;

namespace Praedra.Core.Tests.Supply;

/// <summary>rule: m6-supply-network: regiments and squadrons travel alone only through their side's network (held lanes not cut, the inside of
/// the zone); elsewhere they need a ship. GameSettings.SupplyNetwork, DEFAULT on (Paul 2026-12-18).</summary>
public class SupplyNetworkTests
{
    // four stops of the Charter Road (m6-lane-tolls tests); Away is the first system (by name) on no lane at all
    private static readonly string[] Road = { "Stibium", "Hartwell", "Pyrite", "Charter" };
    private static readonly string Away = GameData.Default.Galaxy.Systems.Select((s, i) => (s.Name, i))
        .Where(x => !GameData.Default.Galaxy.OnRoute(x.i)).Select(x => x.Name).OrderBy(n => n, StringComparer.Ordinal).First();

    /// <summary>A game where nobody holds anything until the test says so; zones off unless asked, so only held lanes join.</summary>
    private static GameHost Host(bool network = true, bool zones = false)
    {
        var data = GameData.Default with { Costs = GameData.Default.Costs.WithMaintenance("Pacifiers", 0) }; // a game with nothing held has no upkeep room
        var h = GameHost.New(1, new GameSettings { SupplyNetwork = network, InfluenceZones = zones, ControlRule = ControlRule.AssaultOnly, IncidentsEnabled = false }, data);
        foreach (var s in h.Game.State.SystemOwners.Keys.ToList()) h.Fleets.SetOwner(s, null);
        return h;
    }

    private static void Hold(GameHost h, Side side, params string[] systems) { foreach (var s in systems) h.Fleets.SetOwner(s, side); }

    private static string? Send(GameHost h, int regiment, string to) => h.Construction.CheckSendRegiment(new SendRegimentOrder(0, Side.Hand, regiment, to));

    // m6-supply-network SN1: off, a regiment goes alone to any held system, as before
    [Fact]
    public void SN1_OffSendsAnywhereHeld()
    {
        var h = Host(network: false);
        Hold(h, Side.Hand, "Charter", Away);
        int r = h.Economy.AddObject(Side.Hand, "Pacifiers", "Charter");
        Assert.Null(Send(h, r, Away));
        Assert.True(h.Network.Connected(Side.Hand, "Charter", Away));
    }

    // m6-supply-network SN2: along lanes held at both ends a regiment goes alone, by a way that stops only inside the network; lose a stop
    // and the far end needs a ship
    [Fact]
    public void SN2_HeldLanesJoinAndALostStopBreaksThem()
    {
        var h = Host();
        Hold(h, Side.Hand, Road);
        Hold(h, Side.Hand, Away);
        int r = h.Economy.AddObject(Side.Hand, "Pacifiers", "Charter");
        Assert.Null(Send(h, r, "Stibium"));
        Assert.All(h.Construction.SendRegimentRoute(new SendRegimentOrder(0, Side.Hand, r, "Stibium")), s => Assert.Contains(s, Road));
        Assert.Equal(RejectReason.NeedsShip, Send(h, r, Away)); // held, but on no held lane
        Hold(h, Side.Collective, "Pyrite");
        Assert.Equal(RejectReason.NeedsShip, Send(h, r, "Stibium"));
        Assert.False(h.Network.Connected(Side.Hand, "Charter", "Hartwell"));
        Assert.True(h.Network.Connected(Side.Hand, "Hartwell", "Stibium"));
    }

    // m6-supply-network SN3: inside one zone a held world on no lane is joined to the cluster's other worlds
    [Fact]
    public void SN3_TheZoneJoinsWorldsOffTheLanes()
    {
        foreach (bool zones in new[] { true, false })
        {
            var h = Host(zones: zones);
            var g = h.Data.Galaxy;
            g.TryFindSystem("Charter", out int c);
            // the nearest world on no lane, inside a full-support Charter's reach
            int x = Enumerable.Range(0, g.Systems.Count).Where(i => i != c && !g.OnRoute(i)).OrderBy(i => h.Influence.Distance(c, i)).ThenBy(i => i).First();
            Assert.True(h.Influence.Distance(c, x) <= h.Influence.Params.FullRadius);
            Hold(h, Side.Hand, "Charter", g.Systems[x].Name);
            h.Economy.SetCollectiveSupport("Charter", 0); // Hand support 100
            Assert.Equal(zones, h.Network.Connected(Side.Hand, "Charter", g.Systems[x].Name)); // no zone, no lane: alone it cannot go
            int r = h.Economy.AddObject(Side.Hand, "Pacifiers", "Charter");
            Assert.Equal(zones ? null : RejectReason.NeedsShip, Send(h, r, g.Systems[x].Name));
        }
    }

    // m6-supply-network SN3b: two zone patches far apart are one network by DEFAULT (the whole zone); with SupplyZonePatches each is its own
    [Fact]
    public void SN3b_TwoPatchesAreOneNetworkUnlessSplit()
    {
        foreach (bool patches in new[] { false, true })
        {
            var data = GameData.Default;
            var h = GameHost.New(1, new GameSettings { SupplyZonePatches = patches, ControlRule = ControlRule.AssaultOnly, IncidentsEnabled = false }, data);
            foreach (var w in h.Game.State.SystemOwners.Keys.ToList()) h.Fleets.SetOwner(w, null);
            var g = h.Data.Galaxy;
            g.TryFindSystem("Charter", out int c);
            int far = Enumerable.Range(0, g.Systems.Count).Where(i => h.Economy.SlotsOf(g.Systems[i].Name).Populated)
                .OrderByDescending(i => h.Influence.Distance(c, i)).ThenBy(i => i).First();
            string farName = g.Systems[far].Name;
            Hold(h, Side.Hand, "Charter", farName);
            h.Economy.SetCollectiveSupport("Charter", 0); h.Economy.SetCollectiveSupport(farName, 0);
            Assert.Equal(2, h.Influence.Map().Clusters.Count(cl => cl.Side == Side.Hand));
            Assert.Equal(!patches, h.Network.Connected(Side.Hand, "Charter", farName));
        }
    }

    // m6-supply-network SN4: a raid that cuts a toll link cuts it for the network too
    [Fact]
    public void SN4_ARaidCutBreaksTheJoin()
    {
        var h = Host();
        Hold(h, Side.Hand, Road);
        h.Fleets.AddFleet(Side.Collective, "Raider", new[] { "Dodger" }, "Pyrite");
        Assert.True(h.Network.Connected(Side.Hand, "Charter", "Stibium"));
        for (int i = 0; i < 7 && h.Tolls.CutLinks(Side.Hand).Count == 0; i++) h.Game.Step();
        Assert.Contains(h.Tolls.CutLinks(Side.Hand), l => l.Key == "Charter Road:Charter-Pyrite");
        Assert.False(h.Network.Connected(Side.Hand, "Charter", "Pyrite"));
    }

    // m6-supply-network SN5: a regiment trained for a world the network does not reach is refused; for a joined world it is accepted, and if
    // the world drops out of the network while it trains, it appears at the yard
    [Fact]
    public void SN5_DeliveriesFollowTheNetwork()
    {
        var h = Host();
        Hold(h, Side.Hand, Road);
        Hold(h, Side.Hand, Away);
        if (!h.Economy.Objects.Any(o => o.System == "Charter" && o.Class == "Training Facility")) h.Economy.AddFacility("Charter", FacilityKind.TrainingFacility);
        h.Economy.SetPools(Side.Hand, h.Economy.Raw(Side.Hand), 5000);
        h.Economy.SetCollectiveSupport("Charter", 0); // a calm yard world
        long bad = h.Construction.SubmitBuild(Side.Hand, "Charter", YardFamily.Training, "Pacifiers", 1, Away);
        long good = h.Construction.SubmitBuild(Side.Hand, "Charter", YardFamily.Training, "Pacifiers", 1, "Stibium");
        h.Game.Step();
        Assert.Equal(RejectReason.NeedsShip, h.Game.Events.OfType<OrderRejected>().Single(e => e.Sequence == bad).Reason);
        Assert.DoesNotContain(h.Game.Events.OfType<OrderRejected>(), e => e.Sequence == good);
        Hold(h, Side.Collective, "Hartwell", "Pyrite");
        Hold(h, Side.Hand, "Stibium"); // still held, no longer joined
        for (int i = 0; i < 200 && !h.Game.Events.OfType<UnitCompleted>().Any(e => e.Class == "Pacifiers"); i++) h.Game.Step();
        Assert.True(h.Game.Events.OfType<UnitCompleted>().Any(e => e.Class == "Pacifiers"), string.Join("\n", h.Game.Events.Where(e => e.Day > 0).Select(e => e.ToString()).Take(40)));
        var done = h.Game.Events.OfType<UnitCompleted>().Single(e => e.Class == "Pacifiers");
        Assert.Equal("Charter", done.Destination);
        Assert.Equal("Charter", h.Economy.Objects.Single(o => o.Id == done.Object).System);
        var kept = h.Game.Events.OfType<UnitKeptAtYard>().Single(); // and the player is told why (Ponytail on #636)
        Assert.Equal((done.Object, "Charter", "Stibium"), (kept.Object, kept.Yard, kept.Destination));
    }

    // m6-supply-network SN6: squadrons fly alone only inside the network
    [Fact]
    public void SN6_SquadronsNeedACarrierOutsideTheNetwork()
    {
        var h = Host();
        Hold(h, Side.Collective, Road);
        Hold(h, Side.Collective, Away);
        int sq = h.Economy.AddObject(Side.Collective, "Swift", "Charter");
        long far = h.Fleets.SubmitMoveSquadrons(Side.Collective, new[] { sq }, Away);
        h.Game.Step();
        Assert.Equal(RejectReason.NeedsShip, h.Game.Events.OfType<OrderRejected>().Single(e => e.Sequence == far).Reason);
        long near = h.Fleets.SubmitMoveSquadrons(Side.Collective, new[] { sq }, "Stibium");
        h.Game.Step();
        Assert.DoesNotContain(h.Game.Events.OfType<OrderRejected>(), e => e.Sequence == near);
    }

    // m6-supply-network SN7: a save from before the rule (no SupplyNetwork key) loads off; a new save keeps it on
    [Fact]
    public void SN7_OldSaveLoadsOff()
    {
        var h = GameHost.New(1);
        string text = h.SaveWithSettings();
        Assert.Contains("\"SupplyNetwork\":true", text);
        Assert.True(GameHost.Load(text, null, h.Data).Network.On);
        text = System.Text.RegularExpressions.Regex.Replace(text, "\"SupplyNetwork\":true,?", "");
        var l = GameHost.Load(text, null, h.Data);
        Assert.False(l.Settings.SupplyNetwork);
        Assert.False(l.Network.On);
    }
}
