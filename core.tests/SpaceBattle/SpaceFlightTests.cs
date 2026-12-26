using System.Text.RegularExpressions;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>How one ship pushes, turns and stops. rule: m7-space-battle §1 to §5</summary>
public class SpaceFlightTests
{
    // m7-space-battle T1
    [Fact]
    public void NoFloatsClocksOrOtherDiceInTheSpaceBattle()
    {
        string dir = Path.Combine(TestData.RepoRoot, "core", "SpaceBattle");
        var bad = new Regex(@"\b(float|double|decimal|Math\.(Sin|Cos|Tan|Atan|Atan2|Sqrt|Pow|Round|Floor)|MathF|System\.Random|new Random|DateTime|Stopwatch|Guid|Environment|Godot)\b");
        foreach (string file in Directory.GetFiles(dir, "*.cs"))
            foreach (string line in File.ReadLines(file).Where(l => !l.Contains("root = (ulong)Math.Sqrt((double)v);"))) // the one first guess that whole numbers put right: the test after this one
                Assert.False(bad.IsMatch(Regex.Replace(line, "//.*", "")), $"{Path.GetFileName(file)}: {line.Trim()}");
    }

    // m7-space-battle T1: the root is the whole-number one, whatever the processor's first guess was
    [Fact]
    public void RootsAreWholeAndRoundedDown()
    {
        void Holds(long v) { long r = SpaceMath.Root(v); Assert.True((UInt128)(ulong)r * (ulong)r <= (ulong)v && (UInt128)(ulong)(r + 1) * (ulong)(r + 1) > (ulong)v, $"{v}: {r}"); }
        for (long v = 0; v < 100_000; v++) Holds(v);
        var rng = new GameRng(1);
        for (int k = 0; k < 200_000; k++)
        {
            long r = (long)rng.NextInt(1, int.MaxValue) + rng.NextInt(0, 890_000_000); // up to the root of the largest number
            Holds(r * r); Holds(r * r - 1); Holds(r * r + 1);
        }
        Holds(long.MaxValue); Holds(long.MaxValue - 1);
    }

    // m7-space-battle T2
    [Fact]
    public void AnglesAreExact()
    {
        ulong sum = 14695981039346656037UL;
        for (int a = 0; a < SpaceMath.Turn; a += SpaceMath.Degree / 100)
        {
            long s = SpaceMath.Sin(a), c = SpaceMath.Cos(a);
            sum = unchecked((sum ^ (ulong)s) * 1099511628211UL);
            Assert.InRange((s * s + c * c) / (double)(SpaceMath.Unit * SpaceMath.Unit), 0.999999, 1.000001);
        }
        Assert.Equal(SineSum, sum);
        var rng = new GameRng(5);
        for (int k = 0; k < 20_000; k++)
        {
            int a = rng.NextInt(0, SpaceMath.Turn - 1);
            Assert.InRange(Off(a, SpaceMath.Direction(SpaceMath.Scale(4_000_000_000, SpaceMath.Sin(a)), SpaceMath.Scale(4_000_000_000, SpaceMath.Cos(a)))), 0, SpaceMath.Degree / 1000);
        }
    }
    private const ulong SineSum = 17985102485597472917;

    // m7-space-battle T4: the ship specs, 15% faster and turning 20% faster (Paul, 2026-12-25)
    [Theory]
    [InlineData("Mandate", 113, 150, 845, 333, 3000, 3333, 2333, false)]
    [InlineData("Writ", 81, 80, 322, 125, 5000, 1700, 1700, false)]
    [InlineData("Rake", 113, 120, 676, 208, 3500, 4000, 2333, true)]
    [InlineData("Wasp", 194, 60, 580, 83, 5000, 2500, 2500, true)]
    public void TheFourFlyLikeTheShipSpecs(string name, int top, int burn, int slide, int quarter, int sight, int reach, int good, bool sideOn)
    {
        var c = Sheet[name];
        var m = new Motion();
        int t = 0;
        while (m.Speed < c.TopSpeed * 999 / 1000) { Flight.Move(ref m, new Thrust(c.Push, 0, 0), c.TopSpeed); t++; }
        Assert.InRange(m.Speed / 100_000, top * 95 / 100, top);
        Assert.InRange(t, burn * 95 / 100, burn * 105 / 100);
        long y = m.Ymm;
        t = 0;
        while (m.VX != 0 || m.VY != 0) { Flight.Move(ref m, Flight.Brake(c, m), c.TopSpeed); t++; }
        Assert.InRange((m.Ymm - y) / M, slide * 95 / 100, slide * 105 / 100);
        Assert.InRange(t, burn * 95 / 100, burn * 105 / 100);
        Assert.InRange(TicksToTurn(c, 90), quarter * 95 / 100, quarter * 105 / 100);
        Assert.Equal(sight, c.SightMm / M);
        Assert.Equal(reach, c.LongReachMm / M);
        // T45 for the four: bow on or side on, and the range they fight at. rule: m7-space-battle §10.1, §10.2
        Assert.Equal(good, c.GoodRangeMm / M);
        Assert.Equal(sideOn, c.SideOn);
    }

    private static int TicksToTurn(SpaceClass c, int degrees)
    {
        var m = new Motion();
        int t = 0;
        while (m.H != degrees * Deg || m.W != 0) { Flight.Swing(c, ref m, degrees * Deg); t++; Assert.True(t < 5000); }
        return t;
    }

    // m7-space-battle T5
    [Theory]
    [InlineData("Mandate", 617)]
    [InlineData("Writ", 233)]
    [InlineData("Rake", 390)]
    [InlineData("Wasp", 158)]
    public void RightAbout(string name, int ticks) => Assert.InRange(TicksToTurn(Sheet[name], 180), ticks - 10, ticks + 10);

    // m7-space-battle T13
    [Theory]
    [InlineData("Mandate")]
    [InlineData("Wasp")]
    public void TheNoseSwingsSmoothlyAndEndsOnTheMark(string name)
    {
        var c = Sheet[name];
        var rng = new GameRng(9);
        for (int k = 0; k < 300; k++)
        {
            var m = new Motion { H = rng.NextInt(0, 359_999) * 1000 };
            int want = rng.NextInt(0, 359_999) * 1000, change = rng.NextInt(0, 1) == 0 ? rng.NextInt(1, 300) : -1, t = 0;
            while (m.H != want || m.W != 0 || t < change)
            {
                if (t == change) want = rng.NextInt(0, 359_999) * 1000; // a new heading in mid-swing
                int w = m.W;
                Flight.Swing(c, ref m, want);
                Assert.InRange(Math.Abs(m.W - w), 0, c.SwingGain);
                Assert.InRange(Math.Abs(m.W), 0, c.SwingRate);
                Assert.True(++t < 3000);
            }
        }
        // the shorter way round; starboard when equal. rule: m7-space-battle §5.1
        var p = new Motion(); Flight.Swing(c, ref p, 270 * Deg); Assert.True(p.W < 0);
        var s = new Motion(); Flight.Swing(c, ref s, 180 * Deg); Assert.True(s.W > 0);
    }

    // m7-space-battle T7: the jets never make a ship faster and never lean more than 45 degrees
    [Fact]
    public void TheJetsOnlyTakeSpeedAway()
    {
        foreach (string name in Four)
        {
            var b = In(First, new SpaceStart(name, 0, -3 * Km, 0));
            var rng = new GameRng(3);
            for (int t = 1; t <= 6000; t++)
            {
                if (t % 400 == 1) b.Submit(SpaceOrder.Move(0, RandomPlace(rng, 6500)));
                var before = b.Ships[0].Motion;
                b.Step();
                var j = b.Ships[0].Thrust;
                if (j.Jet == 0) continue;
                Assert.True(b.Ships[0].Thrust.Jet <= b.Ships[0].Class.Push + 2, $"{name} at {t}");
                Assert.True(SpaceMath.Length(before.VX + j.JetX, before.VY + j.JetY) <= before.Speed + 2, $"{name} at {t}: faster");
                // the last tick to a stop, and the correction of a hair's breadth, have no direction worth measuring
                if (j.Jet > b.Ships[0].Class.Push / 100 && before.Speed > b.Ships[0].Class.Push)
                    Assert.InRange(Off(SpaceMath.Direction(-before.VX, -before.VY), SpaceMath.Direction(j.JetX, j.JetY)), 0, 45 * Deg + Deg / 2);
            }
        }
    }

    // m7-space-battle T8
    [Fact]
    public void TurningNeverChangesTheWay()
    {
        foreach (string name in Four)
        {
            var c = Sheet[name];
            Motion a = new() { VX = c.TopSpeed / 2, VY = c.TopSpeed / 3 }, b = a;
            for (int t = 0; t < 3000; t++)
            {
                Flight.Move(ref a, Thrust.None, c.TopSpeed);
                Flight.Move(ref b, Thrust.None, c.TopSpeed);
                Flight.Swing(c, ref b, t < 1500 ? 179 * Deg : 0);
                Assert.Equal((a.X, a.Y, a.VX, a.VY), (b.X, b.Y, b.VX, b.VY));
            }
        }
    }

    // m7-space-battle T9, T59
    [Fact]
    public void FromRestAShipStartsAlongItsKeel()
    {
        var rng = new GameRng(11);
        int most = 0, sum = 0;
        for (int k = 0; k < 80; k++)
        {
            var b = In(Open, new SpaceStart(Four[k % 4], 0, 0, rng.NextInt(0, 359) * Deg));
            b.Submit(SpaceOrder.Move(0, RandomPlace(rng, 6000)));
            int nose = 0;
            while (b.Ships[0].Motion.Speed == 0) { nose = b.Ships[0].Motion.H; b.Step(); }
            int off = Off(Way(b.Ships[0].Motion), nose);
            Assert.True(off < Deg / 10 || off > SpaceMath.HalfTurn - Deg / 10, $"{off}");
            int burns = 0;
            bool lit = false;
            foreach (var f in b.Ships[0].CurrentPlan!.Frames) { if (f.T.Main != 0 && !lit) burns++; lit = f.T.Main != 0; }
            most = Math.Max(most, burns); sum += burns;
        }
        // one to get under way and one to turn into the way; some more where it keeps way on through a long turn (T79)
        Assert.True(most <= 4 && sum <= 80 * 2, $"at most {most} burns, {sum} in all");
    }

    // m7-space-battle T59: a point within 45 degrees of the nose over open space takes two burns at most
    [Fact]
    public void AheadOfTheNoseTwoBurnsAreEnough()
    {
        var rng = new GameRng(12);
        for (int k = 0; k < 80; k++)
        {
            int heading = rng.NextInt(0, 359);
            var b = In(Open, new SpaceStart(Four[k % 4], 0, 0, heading * Deg));
            int to = SpaceMath.Wrap((heading + rng.NextInt(-45, 45)) * (long)Deg);
            long far = rng.NextInt(300, 6500) * M;
            b.Submit(SpaceOrder.Move(0, (SpaceMath.Scale(far, SpaceMath.Sin(to)), SpaceMath.Scale(far, SpaceMath.Cos(to)))));
            int burns = 0;
            bool lit = false;
            ToRest(b, 3000, () => { bool now = b.Ships[0].Thrust.Main != 0; if (now && !lit) burns++; lit = now; });
            Assert.InRange(burns, 1, 2);
        }
    }

    // m7-space-battle T10
    [Fact]
    public void BackingKeepsTheNoseAndHalfTheSpeed()
    {
        foreach (string name in Four)
        {
            var b = In(Open, new SpaceStart(name, 0, 3 * Km, 0));
            b.Submit(SpaceOrder.Back(0, 0, -3 * Km));
            long fastest = 0;
            ToRest(b, 3000, () => { Assert.Equal(0, b.Ships[0].Motion.H); fastest = Math.Max(fastest, b.Ships[0].Motion.Speed); });
            Assert.InRange(fastest, Sheet[name].TopSpeed * 49 / 100, Sheet[name].TopSpeed / 2);
            Assert.InRange(Away(b.Ships[0].Motion, 0, -3 * Km), 0, 25 * M);
        }
    }

    // m7-space-battle T11
    [Theory]
    [InlineData(1, 75)]
    [InlineData(2, 50)]
    [InlineData(3, 25)]
    public void DamagedEnginesPushLess(int hits, int percent)
    {
        var c = Sheet["Rake"];
        Assert.Equal(c.Push * percent / 100, Flight.MainPush(c, hits));
        Assert.Equal(c.TopSpeed * percent / 100, Flight.TopSpeed(c, hits));
        var b = In(Open, new SpaceStart("Rake", 0, -6 * Km, 0, true));
        b.Submit(SpaceOrder.Move(0, (0, 5 * Km)));
        for (int k = 0; k < 20; k++) b.Step();
        long v = b.Ships[0].Motion.Speed;
        b.SetEngineHits(0, hits);
        b.Step();
        // a faster ship keeps its speed until it brakes to stop; braking is as strong as ever. rule: m7-space-battle §4.7, §4.8
        Assert.Equal(v, b.Ships[0].Motion.Speed);
        long most = 0;
        ToRest(b, 6000, () => { long now = b.Ships[0].Motion.Speed; most = Math.Max(most, v - now); Assert.True(now <= v); v = now; });
        Assert.InRange(most, c.Push * 85 / 100, c.Push + 1);
        Assert.InRange(Away(b.Ships[0].Motion, 0, 5 * Km), 0, 25 * M);
    }

    // m7-space-battle T11, T12
    [Fact]
    public void WithoutEnginesItDriftsStillTurnsAndStopsDead()
    {
        // at the edge
        var b = In(Open, new SpaceStart("Rake", 0, 3 * Km, 0, true));
        b.SetEngineHits(0, 4);
        b.Step();
        long v = b.Ships[0].Motion.Speed;
        for (int k = 0; k < 100; k++) { b.Step(); Assert.Equal(v, b.Ships[0].Motion.Speed); Assert.Equal(0, b.Ships[0].Motion.Xmm); }
        b.Submit(SpaceOrder.Move(0, (0, 0)));
        b.Step();
        Assert.Null(b.Ships[0].CurrentPlan); // refused
        for (int k = 0; k < 600; k++) { b.Step(); Assert.True(b.Ships[0].Motion.Ymm <= Open.RadiusMm); }
        Assert.Equal(0, b.Ships[0].Motion.Speed);
        // at a rock
        var r = First.RockCircles[0];
        b = In(First, new SpaceStart("Wasp", r.X + 4 * Km, r.Y, 270 * Deg, true));
        b.SetEngineHits(0, 4);
        for (int k = 0; k < 600; k++) { b.Step(); Assert.True(Away(b.Ships[0].Motion, r.X, r.Y) >= r.R + Sheet["Wasp"].RockRoomMm); }
        Assert.Equal(0, b.Ships[0].Motion.Speed);
        // at an enemy: half of both lengths and 40 m of air, room for both to turn on the spot; and it turns to the enemy all the way
        b = In(Open, new SpaceStart("Mandate", 0, -4 * Km, 0, true), new SpaceStart("Wasp", 0, 0, 90 * Deg));
        b.SetEngineHits(0, 4);
        for (int k = 0; k < 600; k++) { b.Step(); Assert.True(Air(b.Ships[0], b.Ships[1]) > 0); }
        Assert.Equal(0, b.Ships[0].Motion.Speed);
        Assert.InRange(Away(b.Ships[0].Motion, b.Ships[1].Motion), 610 * M, 650 * M);
    }

    // m7-space-battle §Numbers: the code's defaults are the data file's numbers
    [Fact]
    public void DefaultsAreTheDataFile()
    {
        var code = new SpaceParams();
        foreach (var p in SpaceParams.Props()) Assert.Equal(p.GetValue(code), p.GetValue(SpaceData.Default.Params));
    }

    // m7-space-battle §2.2: a scene with other rocks has the circles of those rocks
    [Fact]
    public void ASceneWithOtherRocksHasTheirCircles()
    {
        Assert.Equal(3, First.RockCircles.Length);
        Assert.Empty((First with { Rocks = Open.Rocks }).RockCircles);
        Assert.Equal(First.RockCircles.AsEnumerable(), (Open with { Rocks = First.Rocks }).RockCircles);
    }
}
