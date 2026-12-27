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

    // m7-space-battle T658: an enemy with CIWS 3 km off on every side of a ship under way, the squadron out on that same side: it comes in from the other side, never through the flames astern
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
            if (along < -half) Assert.True(Math.Abs(beside) > b.Ships[0].Class.WidthMm / 2 * 0.8, $"{beside / 1e6:0.00} km beside the way, {(-half - along) / 1e6:0.00} km behind the stern");
        });
        Assert.NotNull(landed);
        Assert.InRange(landed.Value, 20, 400);
        Assert.InRange(stretch, 5, 60);
    }

    // m7-space-battle T659: with nobody near it comes in from where it is, and is aboard within 20 s
    [Theory, InlineData(0), InlineData(60), InlineData(120), InlineData(180), InlineData(240), InlineData(300)]
    public void WithNobodyNearTheyTakeTheShortestWay(int at)
    {
        double sin = Math.Sin(at * Math.PI / 180), cos = Math.Cos(at * Math.PI / 180);
        var b = SB.Create(Open with { Ships = [At("Decree", 0, -3500, 0), At("Wasp", 0, 6500, 180)], Squadrons = [Out((long)(2500 * sin), (long)(2500 * cos) - 3500)] }, Quiet(), 1, false, true);
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        double? came = null;
        int? landed = Lands(b, (f, s) => came ??= Bearing(s, f));
        Assert.NotNull(landed);
        Assert.InRange(landed.Value, 20, 200);
        Assert.InRange(Math.Abs(Off(at, came!.Value)), 0, 70);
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
