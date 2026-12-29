using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// What it takes to fight the same battle once more: the set-up, the dice, and every order with its tick and with the way that was shown when it was given. The battle writes it
/// itself (<see cref="SpaceBattle.Record"/>). A way shown is the work of a search that may not have been over, so not the way is kept but the questions that led to it
/// (<see cref="SpaceBattle.Preview(IReadOnlyList{SpaceOrder}, IReadOnlyList{SpacePreview})"/>): asked again in the same ticks they give the same answers. Previews that no order
/// came of leave no trace. rule: m7-space-battle §16.12
/// </summary>
public sealed class SpaceRecord
{
    private const string Head = "praedra-space-battle 1";
    private const int MarkTicks = 100; // so often the state is written down, to tell where a battle that is fought again parts from this one

    /// <summary>One call for a preview that did some work: the orders asked for, what each gave, and the hint a new one began with.</summary>
    internal sealed record Asked(int At, int Tick, ImmutableArray<SpaceOrder> Orders, ImmutableArray<SpacePreview?> Gave, ImmutableArray<Hint?> Hints);
    private sealed record Told(int At, int Tick, SpaceOrder Order);
    private sealed record Mark(int Tick, ulong Hash);

    private readonly List<Told> _orders = new();
    private readonly List<Mark> _marks = new();
    private readonly SortedDictionary<int, Asked> _asked = new();
    private int _at;
    private List<string>? _read; // the lines of a record from a file

    private SpaceRecord(SpaceScene scene, ulong dice, ulong numbers) { Scene = scene.Name; Start = scene.Number; Dice = dice; Numbers = numbers; Ships = scene.Ships; Squadrons = scene.Squadrons; Set = scene.Ground == null ? null : (scene.IsWide, scene.Attacker, scene.FirstSide); if (scene.Ground is { } place) (Turn, Mirrored, Wrecks) = (place.Turn, place.Mirrored, place.Wrecks); Admirals = scene.Admirals; Hot = scene.HotSide; Runs = scene.Runs; Charges = scene.Charges; Person = scene.Person; MostSquadrons = scene.MostSquadrons; Task = scene.Task; Undrawn = scene.Undrawn; ChargeOneIn = scene.ChargeOneIn; EasyGapS = scene.EasyGapS; LampsOn = scene.LampsOn; }

    public string Scene { get; private init; }
    /// <summary>Which start of the scene, see <see cref="SpaceScene.Start"/>; only for whoever reads it: the places themselves are written down.</summary>
    public ulong Start { get; private init; }
    public ulong Dice { get; private init; }
    /// <summary>One number for all of <see cref="SpaceParams"/> and for the hulls of its ships: with other rules it is another battle.</summary>
    public ulong Numbers { get; private init; }
    /// <summary>These are the rules it was fought with.</summary>
    public bool Fits(SpaceData data) => data.Mark(Ships.Select(q => q.Class)) == Numbers;
    public ImmutableArray<SpaceStart> Ships { get; private init; }
    public ImmutableArray<SquadronStart> Squadrons { get; private init; }
    /// <summary>For a battle put together from a place and two fleets: Scene is the place, and this is what else <see cref="SpaceScene.Of(SpaceGround, SpaceFleet, SpaceFleet, int, ulong, SpaceData)"/> was told. rule: m7-space-battle §20.5</summary>
    public (bool Wide, int Attacker, int FirstSide)? Set { get; private init; }
    /// <summary>How the place was turned, see <see cref="SpaceGround.Turned"/>. rule: 78-the-campaign-fights §The rules 10</summary>
    public int Turn { get; private init; }
    public bool Mirrored { get; private init; }
    /// <summary>The old wrecks that lay there. rule: m7-space-battle §33.6</summary>
    public ImmutableArray<OldWreck> Wrecks { get; private init; } = ImmutableArray<OldWreck>.Empty;
    /// <summary>rule: m7-space-battle §28.1</summary>
    public Admirals Admirals { get; private init; }
    /// <summary>The side whose jump drives were hot, see <see cref="SpaceScene.HotSide"/>. rule: m7-pursuit §C6</summary>
    public int Hot { get; private init; } = -1;
    /// <summary>rule: m7-space-battle §32.6</summary>
    public int MostSquadrons { get; private init; }
    /// <summary>The side that could only run, see <see cref="SpaceScene.Runs"/>. rule: m7-campaign-battles §Alone among enemies</summary>
    public int Runs { get; private init; } = -1;
    /// <summary>See <see cref="SpaceScene.Charges"/>. rule: m7-campaign-battles §Who runs</summary>
    public bool Charges { get; private init; }
    /// <summary>See <see cref="SpaceScene.Person"/>. rule: m7-space-battle §9 (order 158)</summary>
    public int Person { get; private init; } = -1;
    /// <summary>rule: m7-space-battle §31.7</summary>
    public SpaceTask? Task { get; private init; }
    public ImmutableArray<AdmiralPlan> Undrawn { get; private init; } = ImmutableArray<AdmiralPlan>.Empty;
    public int ChargeOneIn { get; private init; }
    public int EasyGapS { get; private init; }
    public bool LampsOn { get; private init; }
    /// <summary>Which game wrote it, in the words of the caller, on one line.</summary>
    public string Version { get; set; } = "";
    /// <summary>The last tick written down.</summary>
    public int Ticks { get; private set; }
    /// <summary>False for a file that was cut off: it has no last line, so nobody knows how the battle ended. rule: m7-space-battle §16.12</summary>
    public bool Whole { get; private init; } = true;

    // ---- the battle writes

    internal static SpaceRecord Of(SpaceBattle b) => new(b.Scene, b.Seed, b.Data.Mark(b.Scene.Ships.Select(q => q.Class)));
    internal void Ask(int tick, IReadOnlyList<SpaceOrder> orders, IReadOnlyList<SpacePreview?> gave, IReadOnlyList<Hint?> hints)
    {
        var a = new Asked(_at++, tick, orders.Select(o => o with { Shown = null }).ToImmutableArray(), gave.ToImmutableArray(), hints.ToImmutableArray());
        foreach (var p in gave) p?.Asked.Add(a);
    }
    internal void Tell(int tick, SpaceOrder order) => _orders.Add(new Told(_at++, tick, order));
    /// <summary>The battle takes this preview: what led to it is written down, and what led to those it was asked for together with.</summary>
    internal void Keep(SpacePreview shown)
    {
        var todo = new Stack<SpacePreview>();
        for (todo.Push(shown); todo.TryPop(out var p);)
        {
            foreach (var a in p.Asked)
                if (_asked.TryAdd(a.At, a)) foreach (var q in a.Gave) if (q != null && q != p) todo.Push(q);
            p.Asked.Clear();
        }
    }
    internal void Stepped(SpaceBattle b)
    {
        Ticks = b.Tick;
        if (b.Tick % MarkTicks == 0 || b.Result != null) _marks.Add(new Mark(b.Tick, b.StateHash()));
    }

    // ---- the file: one line for each question, order and mark, in the order they came

    public void Write(string path) => File.WriteAllLines(path, Lines());

    public IReadOnlyList<string> Lines()
    {
        if (_read != null) return _read;
        var lines = new List<string> { Head, $"version {Version.ReplaceLineEndings(" ")}", $"scene {Scene} {Start}", $"dice {Dice}", $"numbers {Numbers}" };
        if (Set is { } set) lines.Add($"ground {(set.Wide ? 1 : 0)} {set.Attacker} {set.FirstSide}" + (Turn != 0 || Mirrored ? $" {Turn} {(Mirrored ? 1 : 0)}" : "")); // as it always was, for a place that is not turned
        if (!Wrecks.IsEmpty) lines.Add($"wrecks {string.Join(' ', Wrecks)}");
        if (Admirals != default) lines.Add($"admirals {Admirals.Hand} {Admirals.Collective}");
        if (Hot >= 0) lines.Add($"hot {Hot}");
        if (MostSquadrons > 0) lines.Add($"squadrons {MostSquadrons}");
        if (Runs >= 0) lines.Add($"runs {Runs}");
        if (Charges) lines.Add("charges");
        if (Person >= 0) lines.Add($"person {Person}");
        if (Task is { } task) lines.Add($"task {task.Kind} {task.Side} {task.Ready} {task.Ships.Length}{string.Concat(task.Ships.Select(i => $" {i}"))}{(task.Home > 0 || task.Place != null ? $" {task.Home}" : "")}{(task.Place is { } p ? $" {p.X} {p.Y} {p.ReachMm} {Joined(p.Name)}{(task.OneCount ? " 1" : "")}" : "")}"); // one count: only where it is so, older records have none
        if (Task is { All: true }) lines.Add("all"); // every ship of the task has to get away. rule: m7-space-battle §31.7
        if (!Undrawn.IsEmpty) lines.Add($"undrawn {string.Join(' ', Undrawn)}");
        if (ChargeOneIn > 0) lines.Add($"rarecharge {ChargeOneIn}");
        if (EasyGapS > 0) lines.Add($"gap {EasyGapS}");
        if (LampsOn) lines.Add("lamps");
        foreach (var s in Ships)
            lines.Add($"ship {Joined(s.Class)} {s.X} {s.Y} {s.Heading} {(s.FullSpeed ? 1 : 0)} {s.Escorts}"
                + (Set == null && s.Bearing == 0 && s.HullMilli < 0 && s.Hits.IsEmpty && s.Squadrons.IsEmpty && !s.Waits ? "" // as a record always was
                    : $" {s.Bearing} {s.HullMilli} {s.Hits.Length}{string.Concat(s.Hits.Select(h => $" {h}"))} {s.Squadrons.Length}{string.Concat(s.Squadrons.Select(q => $" {Joined(q)}"))}{(s.Waits ? " 1" : "")}")); // rule: m7-space-battle §32.1
        foreach (var q in Squadrons) lines.Add($"squadron {Joined(q.Class)} {q.Carrier} {q.X} {q.Y} {q.Heading}");
        var numbers = new Dictionary<SpacePreview, int>(ReferenceEqualityComparer.Instance); // only ever asked for the number of one
        int Number(SpacePreview? p) => p == null ? -1 : numbers.TryGetValue(p, out int n) ? n : numbers[p] = numbers.Count;
        // in the order they came: a preview gets its number in the first line that names it
        var rows = _asked.Values.Select(a => (a.At, What: (object)a)).Concat(_orders.Select(o => (o.At, What: (object)o))).OrderBy(r => r.At);
        foreach (var (_, what) in rows) lines.Add(what is Asked a ? AskLine(a) : OrderLine((Told)what));
        foreach (var m in _marks) lines.Add($"mark {m.Tick} {m.Hash}");
        lines.Add($"end {Ticks}");
        return lines;

        string OrderLine(Told o) => $"order {o.Tick} {Number(o.Order.Shown)} {Text(o.Order)}";
        string AskLine(Asked a) => $"ask {a.Tick}" + string.Concat(a.Orders.Select((o, i) => $" | {Number(a.Gave[i])} {Text(a.Hints[i])} {Text(o)}"));
    }

    /// <summary>A name as one word of a line: `Mandate II`.</summary>
    private static string Joined(string name) => name.Replace(' ', '_');
    private static string Apart(string word) => word.Replace('_', ' ');

    private static string Text(SpaceOrder o)
    {
        var s = new StringBuilder().Append(o.Kind).Append(' ').Append(o.Ship).Append(' ').Append(o.Target).Append(' ').Append(o.Bearing).Append(' ')
            .Append(o.Facing is int f ? f.ToString(CultureInfo.InvariantCulture) : "-").Append(' ').Append(o.Behaviour).Append(' ').Append(o.Points.IsDefault ? 0 : o.Points.Length);
        if (!o.Points.IsDefault) foreach (var (x, y) in o.Points) s.Append(' ').Append(x).Append(' ').Append(y);
        if (o.Switch != default) s.Append(" +").Append(o.Switch); // only what is not as it always was
        if (o.Manner != default) s.Append(" +").Append(o.Manner);
        if (o.Contact > 0) s.Append(" +contact").Append(o.Contact);
        if (o.Hunts) s.Append(" +hunts");
        if (o.Pace > 0) s.Append(" +pace").Append(o.Pace);
        if (o.JoinPace > 0) s.Append(" +join").Append(o.JoinPace);
        if (o.Leader >= 0) s.Append(" +leader").Append(o.Leader);
        if (o.Turn > 0) s.Append(" +turn").Append(o.Turn);
        if (o.Until >= 0) s.Append(" +until").Append(o.Until);
        if (o.Covers) s.Append(" +covers");
        return s.ToString();
    }
    private static string Text(Hint? h) => h == null ? "-" : $"{h.Route.X.Length} {h.X} {h.Y} {h.Corners}{string.Concat(h.Route.X.Select((x, i) => $" {x} {h.Route.Y[i]} {(h.Route.Hard[i] ? 1 : 0)}"))}";

    public static SpaceRecord Read(string path) => Of(File.ReadAllLines(path), path);

    public static SpaceRecord Of(IReadOnlyList<string> lines, string name = "record")
    {
        if (lines.Count == 0 || lines[0] != Head) throw new FormatException($"{name} is no record of a space battle, or one of another version of the file.");
        string scene = "", version = "";
        ulong start = 0, dice = 0, numbers = 0;
        int end = 0;
        bool whole = false;
        (bool, int, int)? set = null;
        Admirals admirals = default;
        int hot = -1, runs = -1, person = -1, turn = 0, most = 0, gap = 0; bool charges = false, lamps = false;
        bool mirrored = false;
        SpaceTask? task = null;
        var wrecks = ImmutableArray.CreateBuilder<OldWreck>();
        var undrawn = ImmutableArray.CreateBuilder<AdmiralPlan>(); int oneIn = 0;
        var ships = ImmutableArray.CreateBuilder<SpaceStart>();
        var squadrons = ImmutableArray.CreateBuilder<SquadronStart>();
        for (int i = 1; i < lines.Count; i++)
        {
            var w = new Words(lines[i], $"{name}, line {i + 1}");
            switch (w.Next())
            {
                case "version": version = lines[i]["version".Length..].Trim(); break;
                case "scene": scene = w.Next(); start = w.Mark(); break;
                case "dice": dice = w.Mark(); break;
                case "numbers": numbers = w.Mark(); break;
                case "hot": hot = w.Int(); break;
                case "squadrons": most = w.Int(); break;
                case "runs": runs = w.Int(); break;
                case "charges": charges = true; break;
                case "person": person = w.Int(); break;
                case "rarecharge": oneIn = w.Int(); break;
                case "gap": gap = w.Int(); break;
                case "lamps": lamps = true; break;
                case "undrawn": while (w.More) undrawn.Add(Enum.Parse<AdmiralPlan>(w.Next())); break;
                case "all": task = task! with { All = true }; break;
                case "task": var kind = Enum.Parse<SpaceTaskKind>(w.Next()); int guard = w.Int(), ready = w.Int(); task = new SpaceTask(kind, guard, w.Many(w.Int(), (ref Words x) => x.Int()), ready, w.More ? w.Int() : 0); if (w.More) task = task with { Place = new GroundMark(X: w.Long(), Y: w.Long(), ReachMm: w.Long(), Name: w.Next().Replace('_', ' ')) }; if (w.More) task = task with { OneCount = w.Int() == 1 }; break;
                case "ground": set = (w.Int() == 1, w.Int(), w.Int()); if (w.More) (turn, mirrored) = (w.Int(), w.Int() == 1); break;
                case "wrecks": while (w.More) wrecks.Add(OldWreck.Parse(w.Next())); break;
                case "admirals": admirals = new Admirals(w.Int(), w.Int()); break;
                case "ship":
                    var ship = new SpaceStart(Apart(w.Next()), w.Long(), w.Long(), w.Int(), w.Int() == 1) { Escorts = w.Int() };
                    if (w.More) ship = ship with { Bearing = w.Int(), HullMilli = w.Long(), Hits = w.Many(w.Int(), (ref Words x) => x.Int()), Squadrons = w.Many(w.Int(), (ref Words x) => Apart(x.Next())) };
                    if (w.More) ship = ship with { Waits = w.Int() == 1 };
                    ships.Add(ship);
                    break;
                case "squadron": squadrons.Add(new SquadronStart(Apart(w.Next()), w.Int(), w.Long(), w.Long(), w.Int())); break;
                case "end": end = w.Int(); whole = true; break;
                case "ask" or "order" or "mark": end = Math.Max(end, w.Int()); break; // the rest is read when it is fought
                case var other: throw w.Wrong($"'{other}'");
            }
        }
        return new SpaceRecord(new SpaceScene(scene, 1, ImmutableArray<SpaceShape>.Empty, ImmutableArray<SpaceShape>.Empty, ships.ToImmutable()) { Number = start, Squadrons = squadrons.ToImmutable() }, dice, numbers)
            { Version = version, Ticks = end, Whole = whole, Set = set, Turn = turn, Mirrored = mirrored, Wrecks = wrecks.ToImmutable(), Admirals = admirals, Hot = hot, Runs = runs, Charges = charges, Person = person, MostSquadrons = most, Task = task, Undrawn = undrawn.ToImmutable(), ChargeOneIn = oneIn, EasyGapS = gap, LampsOn = lamps, _read = lines.ToList() };
    }

    // ---- fought again

    /// <summary>The first mark at which the battle that was fought again was not the one written down any more; null: it is the same one from the first tick to the last.</summary>
    public int? PartsAt { get; private set; }

    /// <summary>
    /// Fights it again, up to the last tick that was written down. The field comes from the scene of that name, the places from here. With the same rules it is the same battle to
    /// the last millimetre, else <see cref="PartsAt"/> says so. rule: m7-space-battle §16.12
    /// </summary>
    public SpaceBattle Again(string designDir, SpaceData data, bool log = false, bool events = false, Action<SpaceBattle>? stepped = null)
    {
        var b = Begin(designDir, data, log, events); var tell = Teller();
        PartsAt = Fits(data) ? null : 0;
        var lines = Lines();
        tell(b);
        while (b.Tick < Ticks && b.Result == null) { b.Step(); stepped?.Invoke(b); tell(b); }
        var now = b.Record._marks.ToDictionary(m => m.Tick, m => m.Hash);
        foreach (string line in lines)
        {
            var w = new Words(line, "mark");
            if (w.Next() != "mark") continue;
            int tick = w.Int();
            if (PartsAt == null && (!now.TryGetValue(tick, out ulong hash) || hash != w.Mark())) PartsAt = tick;
        }
        return b;
    }

    /// <summary>
    /// For whoever steps the battle himself, to look on: called before every tick, it hands over all that was asked and ordered before that tick when the battle was fought. For one battle, from its beginning.
    /// rule: m7-space-battle §16.12
    /// </summary>
    public Action<SpaceBattle> Teller()
    {
        var shown = new Dictionary<int, SpacePreview?>(); // by number; only ever asked for one
        var lines = Lines(); int i = 0;
        return b =>
        {
            for (; i < lines.Count; i++)
            {
                var w = new Words(lines[i], $"line {i + 1}");
                string what = w.Next();
                if (what is not ("ask" or "order")) continue;
                if (w.Int() > b.Tick) return;
                if (what == "order") { int n = w.Int(); b.Submit(Order(ref w) with { Shown = n < 0 ? null : shown.GetValueOrDefault(n) }); continue; }
                var orders = new List<SpaceOrder>(); var numbers = new List<int>(); var hints = new List<Hint?>();
                while (w.More) { w.Next(); numbers.Add(w.Int()); hints.Add(ReadHint(ref w)); orders.Add(Order(ref w)); }
                var gave = b.Preview(orders, numbers.Select(n => n < 0 ? null : shown.GetValueOrDefault(n)).ToList(), hints);
                for (int k = 0; k < gave.Count; k++) if (numbers[k] >= 0) shown[numbers[k]] = gave[k];
            }
        };
    }

    /// <summary>The same battle before its first tick.</summary>
    public SpaceBattle Begin(string designDir, SpaceData data, bool log = false, bool events = false) =>
        SpaceBattle.Create(Field(designDir, data) with { Ships = Ships, Squadrons = Squadrons, Number = Start, Admirals = Admirals, HotSide = Hot, Runs = Runs, Charges = Charges, Person = Person, MostSquadrons = MostSquadrons, Task = Task, Undrawn = Undrawn, ChargeOneIn = ChargeOneIn, EasyGapS = EasyGapS, LampsOn = LampsOn }, data, Dice, log, events);

    private SpaceScene Field(string designDir, SpaceData data)
    {
        if (Set is not { } set) return SpaceScene.Load(designDir, Scene);
        var g = SpaceGround.Load(designDir, Scene).Turned(Turn, Mirrored) with { Wrecks = Wrecks };
        // with the starts of this battle, not those of the file: the defender's front, and so the edge that closes, lies across the way between them. Who came later had no part in that. rule: m7-space-battle §20.3, §26.1
        SpaceFleet Fleet(int side) => new(Ships.Where(s => !s.Waits && data[s.Class].Side == side).Select(s => new FleetShip(s.Class) { Hits = s.Hits }).ToImmutableArray());
        return SpaceScene.In((set.Wide ? g.Wide : g).Between(Fleet(set.FirstSide), Fleet(1 - set.FirstSide), set.Attacker, data), set.Attacker, set.FirstSide, data);
    }

    private static SpaceOrder Order(ref Words w)
    {
        var kind = w.Name<SpaceOrderKind>();
        int ship = w.Int(), target = w.Int(), bearing = w.Int();
        int? facing = w.Next() is var f && f == "-" ? null : w.Whole(f);
        var how = w.Name<SpaceBehaviour>();
        var points = new (long, long)[w.Int()];
        for (int i = 0; i < points.Length; i++) points[i] = (w.Long(), w.Long());
        var o = new SpaceOrder(ship, kind) { Target = target, Bearing = bearing, Facing = facing, Behaviour = how, Points = points.ToImmutableArray() };
        while (w.Plus() is { } more)
            o = more == "hunts" ? o with { Hunts = true } : more == "covers" ? o with { Covers = true } : Number(ref w, more, "until") is { } until ? o with { Until = until } : Number(ref w, more, "contact") is { } contact ? o with { Contact = contact } : Number(ref w, more, "pace") is { } pace ? o with { Pace = pace } : Number(ref w, more, "join") is { } join ? o with { JoinPace = join }
                : Number(ref w, more, "leader") is { } leader ? o with { Leader = leader } : Number(ref w, more, "turn") is { } turn ? o with { Turn = turn } : Enum.TryParse(more, out FieldSwitch to) ? o with { Switch = to } : Enum.TryParse(more, out AttackManner manner) ? o with { Manner = manner } : throw w.Wrong($"'+{more}'");
        return o;

        static int? Number(ref Words w, string word, string name) => word.StartsWith(name, StringComparison.Ordinal) ? w.Whole(word[name.Length..]) : null;
    }

    private static Hint? ReadHint(ref Words w)
    {
        string first = w.Next();
        if (first == "-") return null;
        int n = w.Whole(first);
        long hx = w.Long(), hy = w.Long();
        ulong corners = w.Mark();
        long[] x = new long[n], y = new long[n];
        var hard = new bool[n];
        for (int i = 0; i < n; i++) (x[i], y[i], hard[i]) = (w.Long(), w.Long(), w.Int() == 1);
        return new Hint(new Route(x, y, hard), hx, hy, corners);
    }

    /// <summary>The words of a line, one after the other.</summary>
    private struct Words(string line, string where)
    {
        private readonly string[] _words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        private int _at;
        public readonly bool More => _at < _words.Length;
        /// <summary>The next word when it begins with a plus, without it.</summary>
        public string? Plus() => More && _words[_at][0] == '+' ? _words[_at++][1..] : null;
        public string Next() => More ? _words[_at++] : throw Wrong("the end of the line");
        public readonly FormatException Wrong(string what) => new($"{where}: {what} is not what a record of a space battle has there.");
        public readonly int Whole(string word) => int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : throw Wrong($"'{word}'");
        public int Int() => Whole(Next());
        public long Long() => Next() is var word && long.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out long n) ? n : throw Wrong($"'{word}'");
        public ulong Mark() => Next() is var word && ulong.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out ulong n) ? n : throw Wrong($"'{word}'");
        public delegate T Read<T>(ref Words w);
        public ImmutableArray<T> Many<T>(int n, Read<T> one)
        {
            var all = ImmutableArray.CreateBuilder<T>();
            for (int i = 0; i < n; i++) all.Add(one(ref this));
            return all.ToImmutable();
        }
        public T Name<T>() where T : struct, Enum => Next() is var word && Enum.TryParse(word, out T value) && Enum.IsDefined(value) ? value : throw Wrong($"'{word}'");
    }
}
