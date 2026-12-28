using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Squadrons come home on the side of their ship that lies away from the enemy. rule: m7-space-battle §14.3 (Recall)</summary>
public class SpaceHomeTests
{
    private static SpaceData Quiet(bool lee = true) => With(p => p with { Fog = false, DamagePercent = 0, NoFightTicks = 100_000, HelplessTicks = 0, HomeInTheLee = lee });
    private static SquadronStart Out(long xM, long yM) => new("Sickle", -1, xM * M, yM * M, 0);
    /// <summary>Degrees clockwise from the first direction to the second, -180 to 180.</summary>
    private static double Off(double from, double to) => (to - from + 540) % 360 - 180;
    private static double Bearing(in Motion a, in Motion b) => Math.Atan2(b.Xmm - a.Xmm, b.Ymm - a.Ymm) * 180 / Math.PI;

    /// <summary>One squadron flies home; what is said of it in every tick of its last stretch. Null: it never landed.</summary>
    private static int? Lands(SB b, Action<Motion, Motion> last)
    {
        int f = b.Fighters.Single().Id;
        b.Submit(SpaceOrder.Recall(f));
        for (int k = 0; k < 600; k++)
        {
            b.Step();
            var s = b.Fighters.Single();
            if (!s.Out) return k;
            if (s.Squadron!.State == FighterState.Docking) last(s.M, b.Ships[0].M);
        }
        return null;
    }

    // m7-space-battle T658: an enemy with CIWS 3 km off on every side of a ship under way, the squadron out on that same side: it comes in from the other side, never through the flames astern, beside the hull as it is drawn (order 217)
    [Theory]
    [InlineData("Decree", 0), InlineData("Decree", 45), InlineData("Decree", 90), InlineData("Decree", 180), InlineData("Decree", 225), InlineData("Decree", 270), InlineData("Mandate", 0), InlineData("Mandate", 135), InlineData("Mandate", 300), InlineData("Edict", 0), InlineData("Edict", 90)]
    public void TheyLandAwayFromTheEnemy(string carrier, int at)
    {
        double sin = Math.Sin(at * Math.PI / 180), cos = Math.Cos(at * Math.PI / 180); long far = carrier == "Edict" ? 4500 : 3500;
        var b = SB.Create(Open with { Ships = [At(carrier, 0, 0, 0), At("Wasp", (long)(far * sin), (long)(far * cos), 180)], Squadrons = [Out((long)(1900 * sin), (long)(1900 * cos))] }, Quiet(), 1, false, true);
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        b.Submit(SpaceOrder.Move(0, (0, 6000 * M)));
        long half = b.Ships[0].Class.LengthMm / 2; int stretch = 0;
        int? landed = Lands(b, (f, s) =>
        {
            if (stretch++ == 0) Assert.InRange(Math.Abs(Off(Bearing(s, b.Ships[1].M), Bearing(s, f))), 90, 180);
            double h = s.H / (double)SpaceMath.Degree * Math.PI / 180, dx = f.Xmm - s.Xmm, dy = f.Ymm - s.Ymm, along = dx * Math.Sin(h) + dy * Math.Cos(h), beside = dx * Math.Cos(h) - dy * Math.Sin(h);
            if (along < -half) Assert.True(Math.Abs(beside) > b.Ships[0].Class.BoxWidthMm / 2 * 0.8, $"{beside / 1e6:0.00} km beside the way, {(-half - along) / 1e6:0.00} km behind the stern");
        });
        Assert.NotNull(landed);
        Assert.InRange(landed.Value, 20, 400);
        Assert.InRange(stretch, 5, 60);
    }

    // m7-space-battle T659: with nobody near they come in over the bow, tick for tick as with the switch off
    [Theory, InlineData(0), InlineData(60), InlineData(120), InlineData(180), InlineData(240), InlineData(300)]
    public void WithNobodyNearNothingChanges(int at)
    {
        double sin = Math.Sin(at * Math.PI / 180), cos = Math.Cos(at * Math.PI / 180);
        var both = new[] { true, false }.Select(lee =>
        {
            var b = SB.Create(Open with { Ships = [At("Decree", 0, -3500, 0), At("Wasp", 0, 6500, 180)], Squadrons = [Out((long)(2500 * sin), (long)(2500 * cos) - 3500)] }, Quiet(lee), 1, false, true);
            foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
            b.Submit(SpaceOrder.Recall(b.Fighters.Single().Id));
            return b;
        }).ToArray();
        for (int k = 0; k < 600; k++)
        {
            foreach (var b in both) b.Step();
            Assert.Equal(both[1].StateHash(), both[0].StateHash());
        }
        Assert.False(both[0].Fighters.Single().Out);
    }

    // m7-space-battle T661: an enemy comes into reach while a squadron flies in over the bow: it ends its way as it began it. Before it turned in, it takes the side away from the enemy
    [Theory, InlineData(true), InlineData(false)]
    public void WhoHasTurnedInDoesNotTurnRound(bool turnedIn)
    {
        var b = SB.Create(Open with { Ships = [At("Decree", 0, -3500, 0), At("Wasp", 0, 6500, 180)], Squadrons = [Out(0, -6000)] }, Quiet(), 1, false, true);
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        var f = b.Fighters.Single();
        b.Submit(SpaceOrder.Recall(f.Id));
        b.Step();
        for (int k = 0; turnedIn && k < 600 && !f.Squadron!.Lined; k++) b.Step();
        Assert.Equal(turnedIn, f.Squadron!.Lined);
        var foe = b.Ships[1];
        foe.M = foe.M with { X = 0, Y = 0 };
        double? came = null;
        for (int k = 0; k < 600 && f.Out; k++)
        {
            b.Step();
            if (f.Out && f.Squadron!.State == FighterState.Docking) came ??= Math.Abs(Bearing(b.Ships[0].M, f.M));
        }
        Assert.False(f.Out);
        if (turnedIn) Assert.InRange(came!.Value, 0, 25); else Assert.InRange(came!.Value, 90, 180);
    }

    // m7-space-battle T662: a rock or the edge lies where the ship covers them from the enemy: they take the next free side, and all are in within 90 s
    [Theory, InlineData(0, 0, 1800, 0), InlineData(0, 0, 1500, -1500), InlineData(0, 0, 0, -1900), InlineData(6300, 0, 0, 0), InlineData(0, -6200, 0, 0)]
    public void WhereTheirSideIsNotFreeTheyTakeTheNext(int x, int y, int rockX, int rockY)
    {
        bool rock = rockX != 0 || rockY != 0; double far = rock ? Math.Sqrt(rockX * rockX + rockY * rockY) : Math.Sqrt(x * x + y * y);
        // the enemy opposite the rock or the edge
        var (ex, ey) = rock ? (-rockX * 3500 / far, -rockY * 3500 / far) : (x - x * 3500 / far, y - y * 3500 / far);
        var b = SB.Create(Open with
        {
            Ships = [At("Decree", x, y, 0), At("Wasp", (long)ex, (long)ey, 180)],
            Rocks = rock ? [new SpaceShape(0, "", [new Circle(rockX * M, rockY * M, 800 * M)])] : [],
            Squadrons = [Out(x - 2600, y), Out(x - 1200, y + 2300)]
        }, Quiet(), 1, false, true);
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        Assert.Equal(b.Fighters.Count, b.Ships[0].Class.Hangar);
        foreach (var f in b.Fighters) b.Submit(SpaceOrder.Recall(f.Id));
        for (int k = 0; k < 900 && b.Fighters.Any(f => f.Out); k++) b.Step();
        Assert.All(b.Fighters, f => Assert.False(f.Out || f.Gone));
    }

    // m7-space-battle T663: nobody near, and before the bow no full circle is free: over the bow they never get in; after 30 s near their ship they take the other way
    [Theory, InlineData(true), InlineData(false)]
    public void WhoIsLongBeforeItsShipComesInFromAnotherSide(bool lee)
    {
        var b = SB.Create(Open with { Ships = [At("Decree", 0, 6300, 0), At("Wasp", 0, -6500, 0)], Squadrons = [Out(1500, 4500), Out(-1500, 4500)] }, Quiet(lee), 1, false, true);
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        foreach (var f in b.Fighters) b.Submit(SpaceOrder.Recall(f.Id));
        for (int k = 0; k < 300; k++) b.Step();
        Assert.All(b.Fighters, f => Assert.True(f.Out));
        for (int k = 0; k < 600; k++) b.Step();
        Assert.All(b.Fighters, f => Assert.Equal(!lee, f.Out));
    }

    // m7-space-battle T664: the view says of a squadron in sight, an enemy's too, that it is on its last stretch, in those ticks and no others; of one out of sight it says nothing
    [Theory, InlineData(false), InlineData(true)]
    public void WhoSeesItSeesThatItLands(bool fog)
    {
        var b = SB.Create(Open with { Ships = [At("Decree", 0, -3500, 0), At("Wasp", 0, fog ? 7000 : 0, 180)], Squadrons = [Out(0, -6000)] }, fog ? With(p => p with { DamagePercent = 0, NoFightTicks = 100_000, HelplessTicks = 0 }) : Quiet(), 1, false, true);
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        var f = b.Fighters.Single();
        b.Submit(SpaceOrder.Recall(f.Id));
        int docks = 0;
        for (int k = 0; k < 600 && f.Out; k++)
        {
            b.Step();
            bool now = f.Out && f.Squadron!.State == FighterState.Docking;
            if (now) docks++;
            Assert.Equal(now, b.View(f.Side).Fighters.Single().Docks);
            var seen = b.View(1 - f.Side).Fighters;
            if (fog) Assert.Empty(seen); else if (f.Out) Assert.Equal(now, seen.Single().Docks);
        }
        Assert.True(docks > 0 && !f.Out);
    }

    // m7-space-battle T664: what the screen is told of an enemy's landing, no computer admiral reads
    [Fact]
    public void NoAdmiralReadsThatTheyLand()
    {
        var files = Directory.GetFiles(Path.Combine(TestData.RepoRoot, "core", "SpaceBattle", "Admirals"), "*.cs");
        Assert.NotEmpty(files);
        Assert.All(files, q => Assert.DoesNotContain(".Docks", File.ReadAllText(q)));
        Assert.DoesNotContain(".Docks", File.ReadAllText(Path.Combine(TestData.RepoRoot, "core", "SpaceBattle", "WingHead.cs")));
    }

    // m7-space-battle T660: switched off, they come in over the bow as before
    [Fact]
    public void SwitchedOffTheyComeInOverTheBow()
    {
        var b = SB.Create(Open with { Ships = [At("Decree", 0, -3500, 0), At("Wasp", 0, 6500, 180)], Squadrons = [Out(0, -6000)] }, Quiet(lee: false), 1, false, true);
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        double? came = null;
        Assert.NotNull(Lands(b, (f, s) => came ??= Bearing(s, f)));
        Assert.InRange(Math.Abs(came!.Value), 0, 25);
    }
}
