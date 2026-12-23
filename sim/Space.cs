using System.Collections.Immutable;
using System.Text;
using Praedra.Core.SpaceBattle;

// `sim space`: the free-flight space battle (m7-space-battle) headless. `run` writes the log of one battle, `film` one web page that plays a set of
// runs from above. Both only give orders and read what the core writes. rule: m7-space-battle §16, §17.5
internal static class SpaceCmd
{
    public const string Usage = """
          dotnet run --project sim -- space run  [--scene first] [--seed 1] [--ticks 1800] [--log <file>]
          dotnet run --project sim -- space film [--out space-film.html] [--only <part of a run's name>]
        space run fights the scene with every ship on attack (no guns yet: flight only) and writes the log (JSON lines, m7-space-battle §16).
        space film writes one self-contained web page that plays each ship's manoeuvres, the rocks, the crossing and the duel without guns.
        """;

    private const int SettleTicks = 30, LongestTicks = 3000, LeadTicks = 30, DuelTicks = 2400;
    private const long Km = 1_000_000;

    /// <summary>One run of the film. Contact: the tick in which the first ship comes within its longest reach of its target, -1 for none.</summary>
    private sealed record Run_(string Group, string Row, string Name, string Note, SpaceBattle Battle, int Contact = -1);

    public static int Run(string[] a)
    {
        if (a.Length > 0 && a[0] == "run") return RunOne(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "film") return Film(a.Skip(1).ToArray());
        throw new ArgumentException("space needs run or film.");
    }

    private static Dictionary<string, string> Options(string[] a, params string[] known)
    {
        var o = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < a.Length; i += 2)
        {
            if (!known.Contains(a[i])) throw new ArgumentException($"Unknown option '{a[i]}'.");
            if (i + 1 >= a.Length) throw new ArgumentException($"{a[i]} needs a value.");
            o[a[i]] = a[i + 1];
        }
        return o;
    }

    private static string DesignDir => Path.Combine(Praedra.Core.Setup.GameData.FindRepoRoot(), "data", "design");

    private static int RunOne(string[] a)
    {
        var o = Options(a, "--scene", "--seed", "--ticks", "--log");
        var scene = SpaceScene.Load(DesignDir, o.GetValueOrDefault("--scene", "first"));
        ulong seed = ulong.Parse(o.GetValueOrDefault("--seed", "1"));
        var b = Duel(scene, seed, int.Parse(o.GetValueOrDefault("--ticks", "1800")), out _);
        if (o.TryGetValue("--log", out var file)) File.WriteAllLines(file, b.Log!.Lines);
        Console.WriteLine($"{b.Tick} ticks, plans {string.Join(" ", Enum.GetValues<PlanKind>().Select(k => $"{k} {b.PlansByKind[(int)k]}"))}, hash {b.StateHash():X16}");
        foreach (var s in b.Ships) Console.WriteLine($"  {s.Class.Name}: at {s.Motion.Xmm / 1000}, {s.Motion.Ymm / 1000} m, {s.Motion.Speed / 100_000} m/s, held back {s.TimesHeld} times");
        return 0;
    }

    // ---- the film

    private static int Film(string[] a)
    {
        var o = Options(a, "--out", "--only");
        string only = o.GetValueOrDefault("--only", ""), file = o.GetValueOrDefault("--out", "space-film.html");
        var runs = Runs(only).ToList();
        var js = new StringBuilder("[");
        foreach (var r in runs)
        {
            if (js.Length > 1) js.Append(",\n");
            js.Append($"{{\"group\":\"{r.Group}\",\"row\":\"{r.Row}\",\"name\":\"{r.Name}\",\"note\":\"{r.Note}\",\"contact\":{r.Contact},\"log\":[").AppendJoin(",\n", r.Battle.Log!.Lines).Append("]}");
            Console.WriteLine($"{r.Group} | {r.Row} | {r.Name}: {r.Battle.Tick / 10.0:F1} s");
        }
        js.Append(']');
        using var s = typeof(SpaceCmd).Assembly.GetManifestResourceStream("space-film.html")!;
        string page = new StreamReader(s).ReadToEnd().Replace("/*RUNS*/[]", js.ToString());
        File.WriteAllText(file, page);
        Console.WriteLine($"{runs.Count} runs, {page.Length / 1024} KB: {file}");
        return 0;
    }

    private static IEnumerable<Run_> Runs(string only)
    {
        var data = SpaceData.Default;
        var first = SpaceScene.Load(DesignDir, "first");
        var open = new SpaceScene("open", first.RadiusMm, ImmutableArray<SpaceShape>.Empty, ImmutableArray<SpaceShape>.Empty, ImmutableArray<SpaceStart>.Empty);
        bool Wanted(string name) => name.Contains(only, StringComparison.OrdinalIgnoreCase);
        const string duel = "The duel without guns", alone = "Each ship alone", rocks = "Rocks and each other";
        if (Wanted("duel"))
        {
            var b = Duel(first, 1, DuelTicks, out int contact);
            yield return new(duel, "All four", "The duel", "Mandate against Rake, Writ against Wasp. Everybody attacks, everybody is seen, nobody fires yet.", b, contact);
        }
        foreach (string ship in first.Ships.Select(s => s.Class))
        {
            var rest = new SpaceStart(ship, 0, -2500 * 1000, 0);
            var fast = new SpaceStart(ship, -2 * Km, -1 * Km, 0, true);
            var top = new SpaceStart(ship, 0, 2 * Km, 0);
            if (Wanted("5 km from rest")) yield return new(alone, ship, "5 km from rest", "From rest, nose to the goal, 5 km straight ahead.", Alone(open, data, rest, 0, 5 * Km));
            if (Wanted("right angle")) yield return new(alone, ship, "right angle", "At full speed north. After 3 s: 5 km to the right. The jets bend the way only as far as the nose is ahead of it.", Alone(open, data, fast, 90, 5 * Km));
            if (Wanted("135 degrees")) yield return new(alone, ship, "135 degrees", "At full speed north. After 3 s: 5 km to the right and back.", Alone(open, data, fast, 135, 5 * Km));
            if (Wanted("3 km straight back")) yield return new(alone, ship, "3 km straight back", "From rest, to a point 3 km behind it.", Alone(open, data, top, 180, 3 * Km));
        }
        if (Wanted("all four through one point"))
        {
            const long cx = 500 * 1000, cy = -2800 * 1000, r = 3 * Km;
            var b = SpaceBattle.Create(first with { Ships = ImmutableArray.Create(new SpaceStart("Mandate", cx, cy - r, 0), new SpaceStart("Writ", cx - r, cy, 90 * SpaceMath.Degree),
                new SpaceStart("Rake", cx, cy + r, 180 * SpaceMath.Degree), new SpaceStart("Wasp", cx + r, cy, 270 * SpaceMath.Degree)) }, data, 1, true);
            b.Submit(SpaceOrder.Move(0, (cx, cy + r))); b.Submit(SpaceOrder.Move(1, (cx + r, cy))); b.Submit(SpaceOrder.Move(2, (cx, cy - r))); b.Submit(SpaceOrder.Move(3, (cx - r, cy)));
            yield return new(rocks, "All four", "all four through one point", "Each is sent to the place opposite, all through the same point.", ToRest(b));
        }
        foreach (string ship in first.Ships.Select(s => s.Class))
            if (Wanted("round the large rock"))
            {
                var b = SpaceBattle.Create(first with { Ships = ImmutableArray.Create(new SpaceStart(ship, 200 * 1000, 900 * 1000, 270 * SpaceMath.Degree, true)) }, data, 1, true);
                b.Submit(SpaceOrder.Move(0, (-6300 * 1000, 900 * 1000)));
                yield return new(rocks, ship, "round the large rock", "At full speed straight at the rock, to a place right behind it.", ToRest(b));
            }
    }

    private static SpaceBattle Alone(SpaceScene scene, SpaceData data, SpaceStart start, int turn, long far)
    {
        var b = SpaceBattle.Create(scene with { Ships = ImmutableArray.Create(start) }, data, 1, true);
        if (start.FullSpeed)
        {
            b.Submit(SpaceOrder.Move(0, Ahead(b, 0, 5 * Km)));
            while (b.Tick < LeadTicks) b.Step();
        }
        b.Submit(SpaceOrder.Move(0, Ahead(b, turn, far)));
        return ToRest(b);
    }

    private static (long, long) Ahead(SpaceBattle b, int turn, long far)
    {
        var m = b.Ships[0].Motion;
        int way = SpaceMath.Wrap(m.H + turn * (long)SpaceMath.Degree);
        return (m.Xmm + SpaceMath.Scale(far, SpaceMath.Sin(way)), m.Ymm + SpaceMath.Scale(far, SpaceMath.Cos(way)));
    }

    private static SpaceBattle ToRest(SpaceBattle b)
    {
        do b.Step(); while (b.Tick < LongestTicks && b.Ships.Any(s => s.CurrentPlan != null || s.Motion.Speed > 0));
        for (int k = 0; k < SettleTicks; k++) b.Step();
        b.Log!.End(b, "none", "cap");
        return b;
    }

    /// <summary>Every ship attacks the enemy that stands against it in the scene: first against first.</summary>
    private static SpaceBattle Duel(SpaceScene scene, ulong seed, int ticks, out int contact)
    {
        var b = SpaceBattle.Create(scene, SpaceData.Default, seed, true);
        var sides = b.Ships.GroupBy(s => s.Side).OrderBy(g => g.Key).Select(g => g.ToList()).ToList();
        for (int side = 0; side < sides.Count && sides.Count == 2; side++)
            for (int k = 0; k < sides[side].Count; k++) b.Submit(SpaceOrder.Attack(sides[side][k].Id, sides[1 - side][k % sides[1 - side].Count].Id));
        contact = -1;
        while (b.Tick < ticks)
        {
            b.Step();
            if (contact < 0 && b.Ships.Any(s => s.CurrentOrder is { Target: >= 0 } o && SpaceMath.Length(b.Ships[o.Target].Motion.Xmm - s.Motion.Xmm, b.Ships[o.Target].Motion.Ymm - s.Motion.Ymm) < s.Class.LongReachMm)) contact = b.Tick;
        }
        b.Log!.End(b, "none", "cap");
        return b;
    }
}
