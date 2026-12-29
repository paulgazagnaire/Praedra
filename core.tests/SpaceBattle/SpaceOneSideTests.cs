using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The enemy does not come the same way every time, also where it knows one plan only. Rule sheet: m7-space-battle §30.3 (From one side; Paul, 2026-11-19: it must not be predictable).</summary>
public class SpaceOneSideTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    private const int LineM = 800; // from ship to ship in its line, sheet 30.3

    /// <summary>One minute of its way in against a fleet that lies still: how far to starboard (+) or to port (-) of the way to that fleet each of its big ships is after 30 s and after 60 s, in metres; and who stood for 10 s and turned on the spot by 45 degrees and more.</summary>
    private static (List<long> Asides, List<long> Later, List<string> Spun) WayIn(SpaceFight fight, ulong n, AdmiralDials dials)
    {
        int side = 1 - fight.Side; var b = SB.Create(fight.Scene(Design, Real, n), Real, n, false, true); var foe = new ComputerAdmiral(side, dials, n);
        List<SpaceShip> Big(int of) => b.Ships.Where(s => s.Side == of && !s.Class.Small && !s.Gone && !b.Scene.Ships[s.Id].Waits).ToList();
        (long X, long Y) Middle(int of) { var all = Big(of); return (all.Sum(s => s.M.Xmm) / all.Count, all.Sum(s => s.M.Ymm) / all.Count); }
        var (from, to) = (Middle(side), Middle(fight.Side)); int way = SpaceMath.Direction(to.X - from.X, to.Y - from.Y);
        List<long> Asides() => Big(side).Select(s => (SpaceMath.Scale(s.M.Xmm - from.X, SpaceMath.Cos(way)) - SpaceMath.Scale(s.M.Ymm - from.Y, SpaceMath.Sin(way))) / 1000).ToList();
        var (asides, later) = (new List<long>(), new List<long>()); var spun = new List<string>(); var still = new SortedDictionary<int, (int Ticks, long Turned)>(); var bow = b.Ships.ToDictionary(s => s.Id, s => s.M.H);
        while (b.Tick < 600 && b.Result == null)
        {
            b.Step(); foreach (var o in foe.Think(b.View(side))) b.Submit(o);
            if (b.Tick == 300) asides = Asides();
            if (Asides() is { Count: > 0 } now) later = now;
            foreach (var s in Big(side))
            {
                var (ticks, turned) = s.M.Speed * 10 < s.Class.TopSpeed && b.Tick > 50 ? still.GetValueOrDefault(s.Id) : (-1, 0);
                still[s.Id] = (ticks + 1, turned + (ticks < 0 ? 0 : Math.Abs((long)SpaceMath.Delta(bow[s.Id], s.M.H)))); bow[s.Id] = s.M.H;
                if (still[s.Id] is { Ticks: 100 or > 100 } was && was.Turned >= SpaceMath.Turn / 8 && !spun.Exists(x => x.StartsWith($"{s.Class.Name} {s.Id} "))) spun.Add($"{s.Class.Name} {s.Id} after {b.Tick / 10} s");
            }
        }
        return (asides, later, spun);
    }

    // m7-space-battle T706: on Normal, twelve starts of each fight in which it knows one plan only and has room beside the straight way, against the same start without the rule. Some come, or wait, exactly as before, some to port and some
    // to starboard, by 300 m and more in the middle after a minute, when the first of them comes into sight; its big ships stay together, after 30 s and after a minute: they are spread no wider than side by side in a line, or than without the rule, and 800 m, or 1.2 km when some of them are in the turn already; and none of
    // them stands for ten seconds at the corner and turns on the spot (six of seven times in The Convoy, before it asked whether the way on from there is open)
    [Theory, InlineData("the-convoy"), InlineData("burn-the-books"), InlineData("white-lie"), InlineData("no-cover"), InlineData("rose-weather"), InlineData("black-morning"), InlineData("two-lamps")]
    public void ItComesFromAheadFromTheLeftAndFromTheRight(string id)
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == id); var normal = Real.Admirals[(int)AdmiralGrade.Normal];
        Assert.True(normal.FromOneSide); Assert.True(Real.Admirals[(int)AdmiralGrade.Hard].FromOneSide); Assert.False(Real.Admirals[(int)AdmiralGrade.Easy].FromOneSide); // a beginner sends them one after another
        var by = new (bool AsBefore, long Aside)[12]; var alone = new List<string>(); var spun = new List<string>();
        Parallel.For(0, by.Length, i =>
        {
            ulong n = (ulong)i + 1;
            var (with, without) = (WayIn(fight, n, normal), WayIn(fight, n, normal with { FromOneSide = false }));
            by[i] = (with.Asides.SequenceEqual(without.Asides), with.Later.Sum() / with.Later.Count - without.Later.Sum() / without.Later.Count);
            foreach (var (s, a, z) in new[] { (30, with.Asides, without.Asides), (60, with.Later, without.Later) })
                if (a.Max() - a.Min() > Math.Max(LineM * (a.Count - 1), z.Max() - z.Min()) + (s == 30 ? 800 : 1_200)) lock (alone) alone.Add($"start {n}, {s} s: {string.Join(" ", a)} metres beside the way, without the rule {string.Join(" ", z)}");
            if (with.Spun.Count > 0) lock (spun) spun.Add($"start {n}: {string.Join(", ", with.Spun)}");
        });
        string all = string.Join(" ", by.Select(m => m.AsBefore ? "as-before" : m.Aside.ToString())); output.WriteLine($"{id}: {all}");
        Assert.True(by.Count(m => m.AsBefore) >= 2 && by.Count(m => !m.AsBefore && m.Aside <= -300) >= 2 && by.Count(m => !m.AsBefore && m.Aside >= 300) >= 2, all);
        Assert.Empty(alone);
        Assert.Empty(spun);
    }

    // m7-space-battle T792: The Convoy with a Rake and a Shiv, in the starts in which one of the two stood at its corner and turned on the spot: the way close by the rock led on past it, the way with the little more room that its pilot
    // keeps led back round the other side. Now nobody stands, and in at least three of the five they still come from one side
    [Fact]
    public void ACornerIsJudgedByTheWayItsPilotFlies()
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == "the-convoy"); fight = fight with { Fleets = fight.Fleets.SetItem(1 - fight.Side, SpaceFleet.Parse("Rake+Shiv+Dodger*2")) };
        var normal = Real.Admirals[(int)AdmiralGrade.Normal]; var starts = new ulong[] { 7, 53, 68, 79, 92 }; var spun = new List<string>(); int aside = 0;
        Parallel.ForEach(starts, n =>
        {
            var (with, without) = (WayIn(fight, n, normal), WayIn(fight, n, normal with { FromOneSide = false }));
            if (!with.Asides.SequenceEqual(without.Asides)) Interlocked.Increment(ref aside);
            if (with.Spun.Count > 0) lock (spun) spun.Add($"start {n}: {string.Join(", ", with.Spun)}");
        });
        output.WriteLine($"{aside} of {starts.Length} from one side; {string.Join("; ", spun)}");
        Assert.Empty(spun); Assert.True(aside >= 3, $"only {aside} of {starts.Length} from one side");
    }

    // m7-space-battle T793: What the Hand Left, 120 numbers: when he comes round the side he comes round each of the two in a quarter of the times at least. The critic of T792: judged with the little more room alone he came round the same
    // side 34 times of 34, and no test saw it, for T707 counts the ways of a whole fight
    [Theory, InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void RoundTheTownFromBothSides(AdmiralGrade grade)
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == "what-the-hand-left").On(grade); int side = 1 - fight.Side; int[] round = [0, 0];
        for (ulong n = 1; n <= 120; n++)
        {
            var scene = fight.Scene(Design, Real, n); var b = SB.Create(scene, Real, n, false, true); var foe = (ComputerAdmiral)SpaceFight.Head(scene, side, grade, n);
            b.Step(); foe.Think(b.View(side));
            if (foe.Way is { Plan: AdmiralPlan.Flank } way) round[way.Side < 0 ? 0 : 1]++;
        }
        output.WriteLine($"{grade}: to port {round[0]}, to starboard {round[1]}");
        Assert.True(round.Sum() >= 24 && round.Min() * 4 >= round.Sum(), $"to port {round[0]}, to starboard {round[1]}");
    }

    // m7-space-battle T800: 384 numbers (96 alone give 50 to 22 by chance) of the fights with the most rocks in the way: whatever plan brings him to one side 48 times or more, neither side has more than two of three of them. Each plan by itself, for a side
    // that one plan never takes hides behind another plan's draw; and between the floes he does come round the side. Before, of 96, Between the Floes had 60 to port and 22 to starboard on Normal (round the side 92 times of 92 to port, by a corner of 145
    // degrees), River of Stone 54 to starboard and 23 on Hard, Burn the Books on Hard 54 and 18.
    [Theory, InlineData("between-the-floes", AdmiralGrade.Normal), InlineData("river-of-stone", AdmiralGrade.Normal), InlineData("river-of-stone", AdmiralGrade.Hard), InlineData("burn-the-books", AdmiralGrade.Hard),
        InlineData("no-way-out", AdmiralGrade.Normal), InlineData("no-way-out", AdmiralGrade.Hard), InlineData("the-canyon", AdmiralGrade.Hard)]
    public void NoSideTwiceAsOftenAsTheOther(string id, AdmiralGrade grade)
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == id).On(grade); int side = 1 - fight.Side; var ways = new SortedDictionary<AdmiralPlan, int[]>();
        for (ulong n = 1; n <= 384; n++)
        {
            var scene = fight.Scene(Design, Real, n); var b = SB.Create(scene, Real, n, false, true); var foe = (ComputerAdmiral)SpaceFight.Head(scene, side, grade, n);
            b.Step(); foe.Think(b.View(side));
            if (foe.Way.Side == 0) continue;
            if (!ways.TryGetValue(foe.Way.Plan, out var count)) ways[foe.Way.Plan] = count = new int[2];
            count[foe.Way.Side < 0 ? 0 : 1]++;
        }
        string all = string.Join("; ", ways.Select(w => $"{w.Key} to port {w.Value[0]}, to starboard {w.Value[1]}")); output.WriteLine($"{id}, {grade}: {all}");
        var asked = ways.Where(w => w.Value.Sum() >= 48).ToList();
        Assert.True(asked.Count > 0 && asked.TrueForAll(w => w.Value.Max() * 3 <= w.Value.Sum() * 2), all);
        if (id == "between-the-floes") Assert.Contains(asked, w => w.Key == AdmiralPlan.Flank);
    }

    // m7-space-battle T707: a hundred numbers of each fight on Normal and on Hard: it knows three ways to come, or to wait, at least, and takes none of them more often than 60 times. A way is a plan and a side. Before the rule eleven of the sixteen
    // fights had one way on Normal that it took 96 times of 100 and more; on Hard it lay at home on the straight way 75 to 82 times in three
    [Theory, InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void NoFightKnowsOneWayOnly(AdmiralGrade grade)
    {
        var wrong = new List<string>(); int fights = 0;
        foreach (var fight in SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty).Select(f => f.On(grade)))
        {
            var ways = new SortedDictionary<string, int>(StringComparer.Ordinal); fights++;
            for (ulong n = 1; n <= 100; n++)
            {
                var scene = fight.Scene(Design, Real, n); var b = SB.Create(scene, Real, n, false, true); int side = 1 - fight.Side;
                var foe = (ComputerAdmiral)SpaceFight.Head(scene, side, grade, n);
                b.Step(); foe.Think(b.View(side));
                string way = foe.Way.ToString(); ways[way] = ways.GetValueOrDefault(way) + 1;
            }
            string all = $"{fight.Id}: {string.Join(", ", ways.Select(w => $"{w.Key} {w.Value}"))}"; output.WriteLine(all);
            if (ways.Count < 3 || ways.Values.Max() > 60) wrong.Add(all);
        }
        Assert.Equal(17, fights); // sixteen, and The Roll Call
        Assert.Empty(wrong);
    }
}
