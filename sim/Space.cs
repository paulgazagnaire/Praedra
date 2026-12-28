using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Praedra.Core.SpaceBattle;

// `sim space`: the free-flight space battle (m7-space-battle) headless. `run` writes the log of one battle, `film` one web page that plays a set of
// runs from above. Both only give orders and read what the core writes. rule: m7-space-battle §16, §17.5
internal static partial class SpaceCmd
{
    public const string Usage = """
          dotnet run --project sim -- space run    [--scene first] [--seed 1] [--starts fixed] [--hand script] [--late <s>] [--set <Name>=<value>,...] [--log <file>] [--record <file>]
          dotnet run --project sim -- space run    --ground shallows --fleets Mandate,Writ/Rake,Wasp [--attacker none] [--orders <orders>] [...]    (fights and battle take these too)
          dotnet run --project sim -- space fights [--scene first,...] [--hand nearest] [--late <s>] [--battles 100] [--starts moved] [--without <class>] [--set <Name>=<value>,...] [--threads <n>]
          dotnet run --project sim -- space battle [--out space-battle-film.html] [--seed 1]
          dotnet run --project sim -- space film   [--out space-film.html] [--only <part of a run's name>]
          dotnet run --project sim -- space pick   [--seed 1] [--battles 30]
          dotnet run --project sim -- space raid   [--battles 100] [--seed 1] [--row 1..5] [--set <Name>=<value>,...]
          dotnet run --project sim -- space chase  [--battles 30] [--seed 1] [--set <Name>=<value>,...] [--hunter click,nearest,simple,normal,hard] [--hot 90,120] [--hunted normal] [--each on] [--drawn 6 (any ships, one to so many a side, transports too)] [--fights normal:normal (after the named fights, led so: the player's side, the enemy)] [--told on (what the end card said before the chase, against what came of it)]
          dotnet run --project sim -- space replay <record> [--log <file>] [--out <film.html>]
        space run fights one battle of a scene to its end and writes the log (JSON lines, m7-space-battle §16). --hand is who leads the Hand:
        idle (no orders), nearest (every ship attacks the nearest enemy), big (what can break a shield attacks the biggest enemy, --late seconds after
        it came into sight; escorts go on escorting), once (every ship attacks the first
        enemy it sees and gets no other order), hunt (as big, and the small ships go for those behind the Mandate) or script (as the enemy).
        --starts: fixed is the start in the data, moved another one for every seed (the game's "Another start"). --without leaves out the ships of a class.
        --set changes numbers of data/design/space-battle.csv for this run, for example PressPercent=0,VolleyFire=true.
        --ground is a place of data/design/space-maps instead of a scene (turned and mirrored: rings@90, rings@180m), --fleets who meets there: the first fleet stands at start 0. A ship may start hurt,
        Mandate:40 has 40% of its hull left. --attacker is hand, collective or none.
        --wrecks puts big ships of an earlier battle there as cover: class, where in thousandths of the field's radius to the east and to the north, heading, and where it broke in metres
        ahead of its middle, as in Mandate:300:-200:45:80,Ark:0:100:200:100. Every battle of space run ends with the list of those it leaves behind, ready for the next one at that place.
        --orders gives some ships their orders by hand, from a second of the battle on: 0:0:keepaway:2,30:1:field:on lets ship 0 attack ship 2 from far off and ship 1 switch its field on after
        30 s. What: attack, keepaway, frombehind, hold, escort (each with a ship), field (on, off, self), contact (the number of one), retreat, stop, passive;
        or for several ships at once line, column or wedge and a place in metres: 0:0+1+2:line:0;3000.
        --collective idle (run): nobody gives it orders; with --hand idle too both sides hide, and the attackers' edge moves in.
        --place puts ships of the defender down before the clock starts, in metres: 2:0;4000,3:900;5000.
        --admirals 80,none is the leadership of the Admiral of the Hand and of the Collective (0,0 without it): all guns of a side hit harder by a quarter of it, in per cent.
        space fights fights many battles from slightly different starts and prints who won, how long they took, laps, slowed attacks and the slowest tick
        (true only with --threads 1).
        space pick looks for a new exact start of the first fight a player gets (five-wasps) among so many other starts, the first with the number --seed,
        and prints the best one as rows for data/design/space-scenes.csv. For after a change to how ships fly or hurt, when T136 fails and T137 does not.
        space raid counts what becomes of the raid (scene raid, led by its own enemy) for each way to play the Hand.
        space chase lets the winner go after those who got away, and counts how many of them are destroyed (about half: that is what HotDriveTicks is for).
        space replay fights a battle again from its record (--record of space run, or the file the game writes) and says whether it was the same one.
        space battle writes one self-contained web page that plays whole battles: shells, shields, and what each side sees.
        space film writes one self-contained web page that plays each ship's manoeuvres, the rocks, the crossing and the duel without guns.
        """;

    private const int SettleTicks = 30, LongestTicks = 3000, LeadTicks = 30, DuelTicks = 2400;
    private const long Km = 1_000_000;

    /// <summary>One run of the film. Contact: the tick in which the first ship comes within its longest reach of its target, -1 for none.</summary>
    private sealed record Run_(string Group, string Row, string Name, string Note, SpaceBattle Battle, int Contact = -1);

    public static int Run(string[] a)
    {
        if (a.Length > 0 && a[0] == "run") return RunOne(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "fights") return Fights(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "pick") return Pick(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "admirals") return Admirals(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "worth") return Worths(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "quick") return Quick(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "raid") return Raid(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "campaign") return SpaceCampaign.Run(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "chase") return Chase(a.Skip(1).ToArray());
        if (a.Length > 1 && a[0] == "replay") return Replay(a[1], a.Skip(2).ToArray());
        if (a.Length > 0 && a[0] == "battle") return Battles(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "film") return Film(a.Skip(1).ToArray());
        throw new ArgumentException("space needs run, fights, pick, raid, chase, replay <record>, battle or film.");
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

    private static int Whole(Dictionary<string, string> o, string name, int otherwise) =>
        !o.TryGetValue(name, out var text) ? otherwise : int.TryParse(text, out int n) && n > 0 ? n : throw new ArgumentException($"{name} needs a whole number above 0, not '{text}'.");
    private static int Late(Dictionary<string, string> o) => o.ContainsKey("--late") ? Whole(o, "--late", 0) * 10 : 0; // a second has ten ticks
    private static ulong Seed(Dictionary<string, string> o) =>
        ulong.TryParse(o.GetValueOrDefault("--seed", "1"), out ulong seed) ? seed : throw new ArgumentException($"--seed needs a whole number, not '{o["--seed"]}'.");

    /// <summary>The numbers of the data file, some of them changed: Name=value, with the names of <see cref="SpaceParams"/>.</summary>
    private static SpaceData Data(string changes)
    {
        if (changes == "") return SpaceData.Default;
        var p = SpaceData.Default.Params with { };
        foreach (string change in changes.Split(','))
        {
            int cut = change.IndexOf('=');
            var number = cut < 0 ? null : typeof(SpaceParams).GetProperty(change[..cut]);
            if (number == null) throw new ArgumentException($"--set needs <Name>=<value> with a name of {SpaceParams.File}, not '{change}'.");
            string value = change[(cut + 1)..];
            if (number.PropertyType == typeof(bool) && bool.TryParse(value, out bool on)) number.SetValue(p, on);
            else if (number.PropertyType == typeof(int) && int.TryParse(value, out int n)) number.SetValue(p, n);
            else throw new ArgumentException($"'{value}' is no value for {number.Name}.");
        }
        return SpaceData.Load(Path.GetDirectoryName(DesignDir)!, p);
    }

    /// <summary>Who leads the Hand. Idle: nobody gives an order, the ships do what they do by themselves.</summary>
    private static ISpaceCommander? Hand(string who, int late = 0) => who switch
    {
        "idle" => null,
        "nearest" => new NearestPlayer(),
        "big" => new BigPlayer(late),
        "once" => new OncePlayer(),
        "hunt" => new HuntPlayer(),
        "script" => new SimpleEnemy(0),
        _ => throw new ArgumentException($"Unknown leader '{who}'."),
    };

    /// <summary>One battle to its end; the Collective is led by the script, in the raid by the raid's head. rule: m7-space-battle §18, §19.7</summary>
    private static SpaceBattle Fight(SpaceScene scene, SpaceData data, ulong seed, ISpaceCommander? hand, bool log, Action<SpaceBattle>? stepped = null, Action? before = null, string orders = "", bool collectiveIdle = false)
    {
        var b = SpaceBattle.Create(scene, data, seed, log);
        var leaders = new[] { hand, collectiveIdle ? null : RaidEnemy.Leads(scene) };
        if (ByHands(orders) is { Count: > 0 } told) for (int side = 0; side < 2; side++) leaders[side] = new WithOrders(leaders[side], told);
        while (b.Result == null)
        {
            before?.Invoke();
            b.Step();
            stepped?.Invoke(b);
            for (int side = 0; side < 2; side++)
                if (leaders[side] is { } leader) foreach (var order in leader.Think(b.View(side))) b.Submit(order);
        }
        return b;
    }

    /// <summary>The scenes by name, or the places with two fleets in them. rule: m7-space-battle §20.3</summary>
    private static IEnumerable<SpaceScene> Scenes(Dictionary<string, string> o, SpaceData data)
    {
        var admirals = o.GetValueOrDefault("--admirals", "0,0").Split(',').Select(w => w == "none" ? -1 : int.TryParse(w, NumberStyles.None, CultureInfo.InvariantCulture, out int l) ? l : -2).ToArray();
        if (admirals.Length != 2 || admirals.Contains(-2)) throw new ArgumentException("--admirals needs the leadership of the Hand's and of the Collective's, or none: 80,none.");
        return Fields(o, data).Select(s => s with { Admirals = new Admirals(admirals[0], admirals[1]) }); // rule: m7-space-battle §28.1
    }

    private static IEnumerable<SpaceScene> Fields(Dictionary<string, string> o, SpaceData data)
    {
        if (!o.TryGetValue("--ground", out var grounds)) return o.GetValueOrDefault("--scene", "first").Split(',').Select(name => SpaceScene.Load(DesignDir, name));
        if (o.ContainsKey("--scene")) throw new ArgumentException("--ground or --scene, not both.");
        var fleets = o.GetValueOrDefault("--fleets", "Mandate,Writ/Rake,Wasp").Split('/').Select(f => new SpaceFleet(f.Split(',').Select(s => Ship(s, data)).ToImmutableArray())).ToArray();
        if (fleets.Length != 2) throw new ArgumentException("--fleets needs two fleets with a / between them.");
        int attacker = o.GetValueOrDefault("--attacker", "none") switch { "hand" => 0, "collective" => 1, "none" => -1, var no => throw new ArgumentException($"--attacker is hand, collective or none, not '{no}'.") };
        var wrecks = o.TryGetValue("--wrecks", out var old) ? old.Split(',').Select(OldWreck.Parse).ToImmutableArray() : ImmutableArray<OldWreck>.Empty; // rule: m7-space-battle §33.7
        return grounds.Split(',').Select(id => SpaceScene.Of(Ground(DesignDir, id) with { Wrecks = wrecks }, fleets[0], fleets[1], attacker, 0, data));
    }

    /// <summary>A place by its id, turned with `@90`, mirrored with `@0m`: rings@270m. rule: 78-the-campaign-fights §The rules 10</summary>
    private static SpaceGround Ground(string designDir, string text)
    {
        var w = text.Split('@');
        if (w.Length == 1) return SpaceGround.Load(designDir, text);
        bool mirrored = w[1].EndsWith('m');
        return w.Length == 2 && int.TryParse(mirrored ? w[1][..^1] : w[1], NumberStyles.None, CultureInfo.InvariantCulture, out int degrees) ? SpaceGround.Load(designDir, w[0]).Turned(degrees, mirrored)
            : throw new ArgumentException($"'{text}': a turned place is <place>@<degrees>, with an m behind it when it is mirrored: rings@90m.");
    }

    /// <summary>`--place <ship>:<x>;<y>`, several with commas: the defender puts these ships down there, in metres, or at the nearest place where they may stand. rule: m7-space-battle §26</summary>
    private static SpaceScene Placed(SpaceScene scene, Dictionary<string, string> o, SpaceData data, bool tell)
    {
        foreach (string one in o.GetValueOrDefault("--place", "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var w = one.Split(':', ';');
            if (w.Length != 3 || !int.TryParse(w[0], out int ship) || !long.TryParse(w[1], out long x) || !long.TryParse(w[2], out long y)) throw new ArgumentException($"--place '{one}': it is <ship>:<x>;<y> in metres.");
            if (scene.NearestPlace(ship, x * 1000, y * 1000, data, scene.Third?.Heading) is not { } at) throw new ArgumentException($"--place '{one}': ship {ship} is not the defender's, or there is no room. --attacker says who comes.");
            if (tell && at != (x * 1000, y * 1000)) Console.WriteLine($"Ship {ship} may not stand at {x}, {y} ({scene.Why(ship, x * 1000, y * 1000, data, scene.Third?.Heading)}): it stands at {at.X / 1000}, {at.Y / 1000}.");
            scene = scene.Put(ship, at.X, at.Y, scene.Third!.Value.Heading, data);
        }
        return scene;
    }

    private static FleetShip Ship(string text, SpaceData data)
    {
        string[] words = text.Split(':');
        var ship = new FleetShip(words[0].Trim());
        return words.Length == 1 ? ship : int.TryParse(words[1], out int percent) && percent is > 0 and <= 100 ? ship with { HullMilli = data[ship.Class].HullMilli * percent / 100 }
            : throw new ArgumentException($"'{text}': a hurt ship is <class>:<percent of its hull>.");
    }

    /// <summary>The start as it stands in the data (fixed), or another one by the seed (moved).</summary>
    private static SpaceScene Start(Dictionary<string, string> o, string otherwise, SpaceScene scene, SpaceData data, ulong seed, bool tell = true) => Placed(o.GetValueOrDefault("--starts", otherwise) switch
    {
        "fixed" => scene,
        "moved" => scene.Start(seed, data),
        var no => throw new ArgumentException($"--starts is fixed or moved, not '{no}'."),
    }, o, data, tell);

    private static int RunOne(string[] a)
    {
        var o = Options(a, "--scene", "--seed", "--starts", "--hand", "--collective", "--late", "--set", "--log", "--record", "--ground", "--fleets", "--wrecks", "--attacker", "--orders", "--place", "--admirals");
        var data = Data(o.GetValueOrDefault("--set", ""));
        var scene = Scenes(o, data).Single();
        scene = Start(o, "fixed", scene, data, Seed(o));
        var b = Fight(scene, data, Seed(o), Hand(o.GetValueOrDefault("--hand", "script"), Late(o)), true, orders: o.GetValueOrDefault("--orders", ""),
            collectiveIdle: o.GetValueOrDefault("--collective", "script") switch { "idle" => true, "script" => false, var no => throw new ArgumentException($"--collective is script or idle, not '{no}'.") });
        if (o.TryGetValue("--log", out var file)) File.WriteAllLines(file, b.Log!.Lines);
        if (o.TryGetValue("--record", out var record)) { b.Record.Version = "sim space run"; b.Record.Write(record); }
        Tell(b);
        return 0;
    }

    /// <summary>A battle fought again from its record, with the whole log. rule: m7-space-battle §16.12</summary>
    private static int Replay(string file, string[] a)
    {
        var o = Options(a, "--log", "--out");
        var (first, chase) = SpaceChase.Read(File.ReadAllLines(file), file); // two battles in one file when somebody was pursued
        var fought = new List<(string Name, SpaceBattle Battle)>(); bool same = true;
        foreach (var record in chase == null ? new[] { first } : new[] { first, chase })
        {
            var b = record.Again(DesignDir, SpaceData.Default, true);
            if (record == chase) Console.WriteLine("The chase:");
            Say(record, b); fought.Add((record == chase ? "The chase" : "Replay", b)); same &= record.PartsAt == null && record.Whole;
        }
        if (o.TryGetValue("--log", out var log)) File.WriteAllLines(log, fought.SelectMany(f => f.Battle.Log!.Lines));
        if (o.TryGetValue("--out", out var film)) Page("space-battle-film.html", film, fought.Select(f => FilmRow(f.Name, f.Battle)).ToList());
        return same ? 0 : 1;
    }

    private static void Say(SpaceRecord record, SpaceBattle b)
    {
        Console.WriteLine($"{record.Scene}, start {record.Start}, dice {record.Dice}{(record.Version == "" ? "" : $", written by {record.Version}")}");
        Tell(b);
        Console.WriteLine(record.PartsAt switch
        {
            null when !record.Whole => "The same battle as far as this record goes, but it was cut off: its end is missing.",
            null => "The same battle, to the millimetre.",
            0 => $"NOT the same battle: the numbers of {SpaceParams.File} have changed since.",
            int tick => $"NOT the same battle: it parts from the record between {Math.Max(0, tick - 100) / 10} and {tick / 10} s. The rules or the ships have changed since.",
        });
    }

    private static void Tell(SpaceBattle b)
    {
        string end = b.Result is { } r ? $"{Outcome(b)} after {b.Tick / 10.0:F1} s ({r.Reason}), longest silence {r.LongestSilence / 10.0:F1} s" : $"Not over after {b.Tick / 10.0:F1} s";
        Console.WriteLine($"{end}, hash {b.StateHash():X16}");
        foreach (var s in b.Ships)
            Console.WriteLine($"  {s.Class.Name}: {(s.Gone ? $"{(s.Fate == ShipFate.Left ? "left" : "destroyed")} at {s.Tally.GoneAt / 10.0:F1} s" : $"hull {s.Hull / 1000} of {s.Class.HullMilli / 1000}, shield {s.Shield / 1000}")}; fired {s.Tally.Fired} shells, "
                + $"{s.Tally.Hit} on their way to hit, {s.Tally.TakenByRock} taken by a rock, {s.Tally.Bounced} bounced off; damage {s.Tally.ShieldDone / 1000} to shields, {s.Tally.HullDone / 1000} to hulls");
        for (int side = 0; b.Result != null && side < 2; side++) Console.WriteLine($"  what the card tells the {(side == 0 ? "Hand" : "Collective")}: {b.MistakeOf(side)?.ToString() ?? "no mistake"} / {b.GoodMoveOf(side)?.ToString() ?? "no good move"}"); // rule: m7-space-battle §15.7
        if (!b.Wrecks.IsEmpty) Console.WriteLine($"  leaves behind: {string.Join(',', b.Wrecks)}"); // rule: m7-space-battle §33.5
    }

    private static string Outcome(SpaceBattle b) => b.Result!.Winner switch { 0 => "The Hand wins", 1 => "The Collective wins", _ => "Nobody wins" };

    // ---- the films

    /// <summary>One web page with whole battles seen from above: battle n of `fights` for every seed n that is asked for.</summary>
    private static int Battles(string[] a)
    {
        var o = Options(a, "--out", "--scene", "--seeds", "--hand", "--set", "--ground", "--fleets", "--wrecks", "--attacker", "--orders", "--place", "--admirals");
        var data = Data(o.GetValueOrDefault("--set", ""));
        var scene = Scenes(o, data).Single();
        var js = o.GetValueOrDefault("--seeds", "1").Split(',').Select(n =>
        {
            ulong seed = ulong.TryParse(n, out ulong k) ? k : throw new ArgumentException($"--seeds needs whole numbers, not '{n}'.");
            var b = Fight(Placed(scene.Start(seed, data), o, data, true), data, seed, Hand(o.GetValueOrDefault("--hand", "script")), true, orders: o.GetValueOrDefault("--orders", ""));
            Console.WriteLine($"Battle {n}: {Story(b)}");
            return FilmRow($"Battle {n}", b);
        }).ToList();
        return Page("space-battle-film.html", o.GetValueOrDefault("--out", "space-battle-film.html"), js);
    }

    private static string FilmRow(string name, SpaceBattle b) =>
        $"{{\"name\":\"{name}\",\"note\":\"{Story(b)}\",\"contact\":{b.FirstSight.Where(t => t >= 0).DefaultIfEmpty(0).Min()},{Lines(b)}}}";

    /// <summary>What happens in a battle, told from its log: first shot, shields that go down for the first time, ships lost, the end.</summary>
    private static string Story(SpaceBattle b)
    {
        static string At(int tick) => $"{tick / 600}:{tick / 10 % 60:D2}";
        var told = new List<string>();
        var down = new HashSet<int>();
        bool shot = false;
        foreach (string line in b.Log!.Lines.Skip(1))
        {
            using var doc = System.Text.Json.JsonDocument.Parse(line);
            var r = doc.RootElement;
            if (!r.TryGetProperty("e", out var kind)) continue;
            int tick = r.GetProperty("t").GetInt32();
            string Ship() => b.Ships[r.GetProperty("id").GetInt32()].Class.Name;
            if (kind.GetString() == "fire" && !shot) { shot = true; told.Add($"first shot {At(tick)}"); }
            if (kind.GetString() == "shield" && r.GetProperty("up").GetInt32() == 0 && down.Add(r.GetProperty("id").GetInt32())) told.Add($"shield of the {Ship()} down {At(tick)}");
            if (kind.GetString() == "destroyed") told.Add($"{Ship()} lost {At(tick)}");
        }
        return $"{string.Join(", ", told)}. {Outcome(b)}{(b.Result!.Reason == SpaceEndReason.Losses ? ", it lost less and nobody can hurt anybody any more" : "")}.";
    }

    private static int Film(string[] a)
    {
        var o = Options(a, "--out", "--only");
        var js = Runs(o.GetValueOrDefault("--only", "")).Select(r =>
        {
            Console.WriteLine($"{r.Group} | {r.Row} | {r.Name}: {r.Battle.Tick / 10.0:F1} s");
            return $"{{\"group\":\"{r.Group}\",\"row\":\"{r.Row}\",\"name\":\"{r.Name}\",\"note\":\"{r.Note}\",\"contact\":{r.Contact},{Lines(r.Battle)}}}";
        }).ToList();
        return Page("space-film.html", o.GetValueOrDefault("--out", "space-film.html"), js);
    }

    private static string Lines(SpaceBattle b) => "\"log\":[" + string.Join(",\n", b.Log!.Lines) + "]";

    /// <summary>The page with these runs written into it.</summary>
    private static int Page(string name, string file, List<string> runs)
    {
        using var s = typeof(SpaceCmd).Assembly.GetManifestResourceStream(name)!;
        string page = new StreamReader(s).ReadToEnd().Replace("/*RUNS*/[]", "[" + string.Join(",\n", runs) + "]");
        File.WriteAllText(file, page);
        Console.WriteLine($"{runs.Count} runs, {page.Length / 1024} KB: {file}");
        return 0;
    }

    private static IEnumerable<Run_> Runs(string only)
    {
        var data = Data("Guns=false,Fog=false"); // flight only: everybody is seen, nobody fires
        var first = SpaceScene.Load(DesignDir, "first");
        var open = new SpaceScene("open", first.RadiusMm, ImmutableArray<SpaceShape>.Empty, ImmutableArray<SpaceShape>.Empty, ImmutableArray<SpaceStart>.Empty);
        bool Wanted(string name) => name.Contains(only, StringComparison.OrdinalIgnoreCase);
        const string duel = "The duel without guns", alone = "Each ship alone", rocks = "Rocks and each other";
        if (Wanted("duel"))
        {
            var b = Duel(first, data, out int contact);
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
        b.Log!.End(b);
        return b;
    }

    /// <summary>Every ship attacks the enemy that stands against it in the scene: first against first.</summary>
    private static SpaceBattle Duel(SpaceScene scene, SpaceData data, out int contact)
    {
        var b = SpaceBattle.Create(scene, data, 1, true);
        var sides = b.Ships.GroupBy(s => s.Side).OrderBy(g => g.Key).Select(g => g.ToList()).ToList();
        for (int side = 0; side < sides.Count && sides.Count == 2; side++)
            for (int k = 0; k < sides[side].Count; k++) b.Submit(SpaceOrder.Attack(sides[side][k].Id, sides[1 - side][k % sides[1 - side].Count].Id));
        contact = -1;
        while (b.Tick < DuelTicks)
        {
            b.Step();
            if (contact < 0 && b.Ships.Any(s => s.CurrentOrder is { Target: >= 0 } o && SpaceMath.Length(b.Ships[o.Target].Motion.Xmm - s.Motion.Xmm, b.Ships[o.Target].Motion.Ymm - s.Motion.Ymm) < s.Class.LongReachMm)) contact = b.Tick;
        }
        b.Log!.End(b);
        return b;
    }
}
