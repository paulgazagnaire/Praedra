using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json.Nodes;
using Praedra.Core.Battle;
using Praedra.Core.Data;

namespace Praedra.Core.SpaceBattle;

/// <summary>Where one side of a place starts: the middle of its fleet in millimetres, and where its bows point, in millionths of a degree. rule: m7-space-battle §20.1</summary>
public readonly record struct SideStart(long X, long Y, int Heading);

/// <summary>A named place of the ground that a fight can be about: its middle, and how near to it one has to be, in millimetres. rule: m7-space-battle §31.9</summary>
public readonly record struct GroundMark(string Name, long X, long Y, long ReachMm)
{
    public bool Has(long x, long y) => SpaceMath.Length(x - X, y - Y) <= ReachMm;
}

/// <summary>
/// A place without ships: the field, its rocks and gas, and where the two sides start. One file for each in data/design/space-maps, so that whoever builds a place touches nobody else's.
/// rule: m7-space-battle §20.1
/// </summary>
public sealed record SpaceGround(string Id, long RadiusMm, ImmutableArray<SpaceShape> Rocks, ImmutableArray<SpaceShape> Gas, ImmutableArray<SideStart> Sides)
{
    public const string Folder = "space-maps";
    /// <summary>A field for an Edict is 22 km across instead of 15: places move out by that much, and bodies grow by a fifth. rule: m7-space-battle §20.2</summary>
    public const int WideTo = 22, WideFrom = 15, WideBodyPercent = 120;

    /// <summary>What has a name here, in the order of the file; most places have nothing. rule: m7-space-battle §31.9</summary>
    public ImmutableArray<GroundMark> Marks { get; init; } = ImmutableArray<GroundMark>.Empty;

    /// <summary>It is the place as it is with an Edict in it. rule: m7-space-battle §20.2</summary>
    public bool IsWide { get; private init; }

    /// <summary>
    /// The same place for a fight with an Edict. A rock or a cloud goes further out as one body round its <see cref="SpaceShape.Middle"/> and grows as one body, so what is drawn round that middle
    /// stays what is there. A row `wide` of the file puts one rock elsewhere in this field only (<see cref="SpaceShape.InWide"/>). rule: m7-space-battle §20.2
    /// </summary>
    public SpaceGround Wide => IsWide ? this : this with
    {
        IsWide = true, RadiusMm = Out(RadiusMm), NearMm = Out(NearMm), Rocks = Rocks.Select(Out).ToImmutableArray(), Gas = Gas.Select(Out).ToImmutableArray(),
        Sides = Sides.Select(s => s with { X = Out(s.X), Y = Out(s.Y) }).ToImmutableArray(),
        Marks = Marks.Select(m => m with { X = Out(m.X), Y = Out(m.Y) }).ToImmutableArray(), // it goes out with its body; guns reach no further there
    };

    /// <summary>Two fleets never start nearer to each other here than this, millimetres: a row `near` of the file, for a place whose stones lie so that a ship among them needs long to get out. rule: m7-space-battle §20.3</summary>
    public long NearMm { get; private init; }

    /// <summary>
    /// Where both sides start when the one of start <see cref="ComesFrom"/> attacks: two rows `comes` of the file, for a place whose rocks hide the attackers so well that nobody fires for minutes. They come out of the Deep
    /// among the rocks then; a defender never starts there, it would stand before its own third. Not in the wide field: an Edict finds no way out between two rocks. Empty: this place has none. rule: m7-space-battle §20.3
    /// </summary>
    public ImmutableArray<SideStart> Comes { get; private init; } = ImmutableArray<SideStart>.Empty;
    /// <summary>The start whose side has to be the attacker for <see cref="Comes"/>: 1 as the file has it, 0 when the place is turned halfway round.</summary>
    public int ComesFrom { get; private init; } = 1;

    /// <summary>How far the place is turned to the right, seen from above, in degrees: 0, 90, 180 or 270. <see cref="Mirrored"/>: left and right had changed sides before. rule: 78-the-campaign-fights §The rules 10</summary>
    public int Turn { get; private init; }
    public bool Mirrored { get; private init; }

    /// <summary>
    /// The same place as another system has it. The rocks and the gas turn, the fleets stay: start 0 is always the one whose bows point to 0 degrees, start 1 the one opposite. Turned halfway round, each
    /// fleet stands where the other one stood; turned a quarter, there is no start in the place's own data, and both stand on the middle line, as far out as ever. rule: 78-the-campaign-fights §The rules 10
    /// </summary>
    public SpaceGround Turned(int degrees, bool mirrored)
    {
        if (degrees is not (0 or 90 or 180 or 270)) throw new ArgumentException($"A place turns by 0, 90, 180 or 270 degrees, not by {degrees}.");
        if (Turn != 0 || Mirrored) throw new InvalidOperationException($"'{Id}' is turned or mirrored already.");
        if (degrees == 0 && !mirrored) return this;
        (long X, long Y) To(long x, long y)
        {
            if (mirrored) x = -x;
            return degrees switch { 90 => (y, -x), 180 => (-x, -y), 270 => (-y, x), _ => (x, y) };
        }
        ImmutableArray<Circle> There(ImmutableArray<Circle> all) => all.Select(c => To(c.X, c.Y) is var (x, y) ? new Circle(x, y, c.R) : c).ToImmutableArray();
        SpaceShape Round(SpaceShape s) => s with { Circles = There(s.Circles), Rim = There(s.Rim), Look = Moved(s.Look, To), InWide = s.InWide is { } far ? To(far.X, far.Y) : null };
        SideStart Start(int k)
        {
            var own = Sides[degrees == 180 ? 1 - k : k];
            var (x, y) = degrees is 0 or 180 ? To(own.X, own.Y) : (0, own.Y);
            return new SideStart(x, y, Sides[k].Heading);
        }
        SideStart Coming(int k) => Comes[degrees == 180 ? 1 - k : k] is var own && To(own.X, own.Y) is var (x, y) ? new SideStart(x, y, Comes[k].Heading) : own;
        return this with
        {
            Turn = degrees, Mirrored = mirrored, Rocks = Rocks.Select(Round).ToImmutableArray(), Gas = Gas.Select(Round).ToImmutableArray(), Sides = ImmutableArray.Create(Start(0), Start(1)),
            Comes = Comes.IsEmpty || degrees is 90 or 270 ? ImmutableArray<SideStart>.Empty : ImmutableArray.Create(Coming(0), Coming(1)),
            ComesFrom = degrees == 180 ? 0 : 1,
            // it goes round with its body. Halfway round it lies before the other fleet: a fight about a place is not to be turned like that. rule: m7-space-battle §31.9
            Marks = Marks.Select(m => To(m.X, m.Y) is var (x, y) ? m with { X = x, Y = y } : m).ToImmutableArray(),
        };
    }

    /// <summary>
    /// The big ships that earlier battles left here, as the place lies in its own file; a battle takes those that fit (<see cref="SpaceScene.Of(SpaceGround, SpaceFleet, SpaceFleet, int, ulong, SpaceData)"/>).
    /// Empty: nobody fought here lately, or whoever sets up the battle does not want them. rule: 78-the-campaign-fights §The rules 12, m7-space-battle §33.1
    /// </summary>
    public ImmutableArray<OldWreck> Wrecks { get; init; } = ImmutableArray<OldWreck>.Empty;

    /// <summary>Where an old wreck lies in the place as it is turned and as wide as it is now: millimetres, millionths of a degree. rule: m7-space-battle §33.1</summary>
    internal (long X, long Y, int Heading) Here(OldWreck w)
    {
        long x = w.X * RadiusMm / 1000, y = w.Y * RadiusMm / 1000, h = (Mirrored ? -w.Heading : w.Heading) + Turn;
        if (Mirrored) x = -x;
        (x, y) = Turn switch { 90 => (y, -x), 180 => (-x, -y), 270 => (-y, x), _ => (x, y) };
        return (x, y, SpaceMath.Wrap(h * SpaceMath.Degree));
    }

    /// <summary>The other way round: a wreck that lies here now, as the place's own file has it.</summary>
    internal OldWreck Own(OldWreck w, long x, long y, int heading)
    {
        (x, y) = Turn switch { 90 => (-y, x), 180 => (-x, -y), 270 => (y, -x), _ => (x, y) };
        int h = SpaceMath.Wrap(heading - Turn * (long)SpaceMath.Degree);
        if (Mirrored) (x, h) = (-x, SpaceMath.Wrap(-(long)h));
        return w with { X = (int)(x * 1000 / RadiusMm), Y = (int)(y * 1000 / RadiusMm), Heading = h / SpaceMath.Degree };
    }

    /// <summary>The point a rock is drawn at goes with it. What the rock itself looks like from the other side is the screen's business: it reads <see cref="Turn"/> and <see cref="Mirrored"/>.</summary>
    private static string? Moved(string? look, Func<long, long, (long X, long Y)> to)
    {
        if (look == null || JsonNode.Parse(look) is not JsonObject o || o["at"] is not JsonArray { Count: 3 } at) return look;
        var (x, y) = to(Whole(at[0]), Whole(at[1]));
        o["at"] = new JsonArray(x, y, at[2]!.DeepClone());
        return o.ToJsonString();
    }

    /// <summary>The place as two fleets find it: the wide field as soon as a ship of the size huge fights. rule: m7-space-battle §20.2</summary>
    public SpaceGround For(IEnumerable<SpaceFleet> fleets, SpaceData data) => fleets.Any(f => f.Ships.Any(s => data[s.Class].Size == SizeClass.Huge)) ? Wide : this;

    /// <summary>
    /// The place as two fleets find it, the first at start 0: wide or not, and both starts so near to each other that the first shell flies within a minute (<see cref="SpaceScene.Apart"/>), but never
    /// further off than the file has them. Both sides stand further in by the same. attacker: 0 the Hand, 1 the Collective, -1 both come. rule: m7-space-battle §20.2, §20.3
    /// </summary>
    public SpaceGround For(SpaceFleet first, SpaceFleet second, int attacker, SpaceData data)
    {
        var g = For(new[] { first, second }, data);
        if (first.Ships.Length == 0 || second.Ships.Length == 0) return g;
        var (a, b) = (g.Sides[0], g.Sides[1]);
        long file = SpaceMath.Length(b.X - a.X, b.Y - a.Y), nearer = (file - Math.Max(NearMm, SpaceScene.Apart(first, second, attacker, data))) / 2;
        if (nearer <= 0) return g;
        long dx = (b.X - a.X) * nearer / file, dy = (b.Y - a.Y) * nearer / file;
        return g with { Sides = ImmutableArray.Create(a with { X = a.X + dx, Y = a.Y + dy }, b with { X = b.X - dx, Y = b.Y - dy }) };
    }

    /// <summary>The place as this battle finds it: <see cref="For(SpaceFleet, SpaceFleet, int, SpaceData)"/>, and where the attackers come out of the Deep among its rocks when it has such a start (<see cref="Comes"/>). rule: m7-space-battle §20.3</summary>
    public SpaceGround Between(SpaceFleet first, SpaceFleet second, int attacker, SpaceData data)
    {
        var g = For(first, second, attacker, data);
        if (Comes.IsEmpty || g.IsWide || attacker < 0) return g;
        var coming = ComesFrom == 0 ? first : second;
        return !coming.Ships.IsEmpty && data[coming.Ships[0].Class].Side == attacker ? g with { Sides = Comes } : g;
    }

    private static long Out(long v) => v * WideTo / WideFrom;
    private static long Grown(long v) => v * WideBodyPercent / 100;
    private static SpaceShape Out(SpaceShape s)
    {
        var (mx, my) = s.Middle;
        var (x, y) = s.InWide ?? (Out(mx), Out(my));
        ImmutableArray<Circle> There(ImmutableArray<Circle> all) => all.Select(c => new Circle(x + Grown(c.X - mx), y + Grown(c.Y - my), Grown(c.R))).ToImmutableArray();
        return s with { Circles = There(s.Circles), Rim = There(s.Rim), Look = Out(s.Look, x, y), InWide = null };
    }

    /// <summary>The drawn rock goes with it: `at` in metres, the third number is its height, `r` its size. x and y: where it goes, in millimetres.</summary>
    private static string? Out(string? look, long x, long y)
    {
        if (look == null || JsonNode.Parse(look) is not JsonObject o) return look;
        if (o["at"] is JsonArray { Count: 3 } at) o["at"] = new JsonArray(x / 1000, y / 1000, Grown(Whole(at[2])));
        if (o["r"] is { } r) o["r"] = Grown(Whole(r));
        return o.ToJsonString();
    }
    /// <summary>A number of a look as it stands there, without what is behind the point.</summary>
    internal static long Whole(JsonNode? n) => n?.ToJsonString() is { } text && long.TryParse(text.Split('.')[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long v) ? v
        : throw new DataLoadException($"{Folder}: a rock's look has '{n?.ToJsonString()}' where a number of metres belongs.");

    /// <summary>Every place there is, by id. rule: m7-space-battle §20.1</summary>
    public static ImmutableArray<SpaceGround> All(string designDir)
    {
        string folder = Path.Combine(designDir, Folder);
        return !Directory.Exists(folder) ? ImmutableArray<SpaceGround>.Empty
            : Directory.GetFiles(folder, "*.csv").Select(f => Path.GetFileNameWithoutExtension(f)).Order(StringComparer.Ordinal).Select(id => Load(designDir, id)).ToImmutableArray();
    }

    public static SpaceGround Load(string designDir, string id)
    {
        string file = Path.Combine(designDir, Folder, id + ".csv");
        if (!File.Exists(file)) throw new DataLoadException($"{Folder}: no place '{id}'.");
        return Rimmed(Load(CsvTable.Load(file), id), Path.Combine(designDir, RimFile));
    }

    /// <summary>What a player sees of the rocks beyond their circles, one row for each circle of it: written by the screen (`--space-still x rims=all`), for it alone knows what is drawn. rule: m7-space-battle §6.1 (order 216)</summary>
    private const string RimFile = "space-rims.csv";
    private static SpaceGround Rimmed(SpaceGround g, string file)
    {
        if (!File.Exists(file)) return g;
        var t = CsvTable.Load(file);
        t.Require("place", "rock", "x_m", "y_m", "radius_m");
        var by = new SortedDictionary<int, List<Circle>>();
        for (int r = 0; r < t.RowCount; r++)
        {
            if (t.Get(r, "place").Trim() != g.Id) continue;
            int rock = t.GetInt(r, "rock");
            if (!g.Rocks.Any(s => s.Id == rock)) throw new DataLoadException($"{t.Where(r)}: '{g.Id}' has no rock {rock}.");
            if (!by.TryGetValue(rock, out var all)) by[rock] = all = new List<Circle>();
            all.Add(new Circle(t.GetInt(r, "x_m") * 1000L, t.GetInt(r, "y_m") * 1000L, t.GetInt(r, "radius_m") * 1000L));
        }
        return by.Count == 0 ? g : g with { Rocks = g.Rocks.Select(s => by.TryGetValue(s.Id, out var all) ? s with { Rim = all.ToImmutableArray() } : s).ToImmutableArray() };
    }

    internal static SpaceGround Load(CsvTable t, string id)
    {
        t.Require("scene", "kind", "id", "name", "x_m", "y_m", "radius_m", "heading_deg", "source");
        long radius = 0, near = 0;
        SortedDictionary<int, (string Size, List<Circle> C)> rocks = new(), gas = new();
        var looks = new SortedDictionary<int, string>();
        var inWide = new SortedDictionary<int, (long X, long Y)>();
        SideStart?[] sides = new SideStart?[2], comes = new SideStart?[2];
        var marks = new List<GroundMark>();
        for (int r = 0; r < t.RowCount; r++)
        {
            string kind = t.Get(r, "kind").Trim(), name = t.Get(r, "name").Trim();
            int n = t.GetInt(r, "id");
            if (t.Get(r, "scene").Trim() != id) throw new DataLoadException($"{t.Where(r)}: this file is the place '{id}', not '{t.Get(r, "scene").Trim()}'.");
            if (kind == "look") { looks[n] = name; continue; }
            long x = t.GetInt(r, "x_m") * 1000L, y = t.GetInt(r, "y_m") * 1000L;
            switch (kind)
            {
                case "field": radius = Size(); break;
                case "near": near = Size(); break; // rule: m7-space-battle §20.3
                case "rock": Add(rocks); break;
                case "gas": Add(gas); break;
                case "wide": if (!inWide.TryAdd(n, (x, y))) throw new DataLoadException($"{t.Where(r)}: rock {n} has two places in the wide field."); break; // rule: m7-space-battle §20.2
                case "mark": // rule: m7-space-battle §31.9
                    if (name.Length == 0 || marks.Exists(m => m.Name == name)) throw new DataLoadException($"{t.Where(r)}: a mark needs a name of its own.");
                    marks.Add(new GroundMark(name, x, y, Size()));
                    break;
                case "side" or "comes": // rule: m7-space-battle §20.1, §20.3
                    var starts = kind == "side" ? sides : comes;
                    if (n is < 0 or > 1 || starts[n] != null) throw new DataLoadException($"{t.Where(r)}: a place has one {kind} 0 and one {kind} 1.");
                    starts[n] = new SideStart(x, y, SpaceMath.Wrap(t.GetInt(r, "heading_deg") * (long)SpaceMath.Degree));
                    break;
                default: throw new DataLoadException($"{t.Where(r)}: a place has no '{kind}'.");
            }
            long Size() => t.GetInt(r, "radius_m") is > 0 and int m ? m * 1000L : throw new DataLoadException($"{t.Where(r)}: a radius must be above 0.");
            void Add(SortedDictionary<int, (string Size, List<Circle> C)> d)
            {
                if (!d.TryGetValue(n, out var s)) d[n] = s = (name, new List<Circle>());
                s.C.Add(new Circle(x, y, Size()));
            }
        }
        if (radius <= 0) throw new DataLoadException($"{t.Source}: '{id}' has no field.");
        if (sides[0] is not { } one || sides[1] is not { } two) throw new DataLoadException($"{t.Source}: '{id}' needs a side 0 and a side 1.");
        if (comes[0] == null != (comes[1] == null)) throw new DataLoadException($"{t.Source}: '{id}' needs a comes 0 and a comes 1, or neither.");
        foreach (var s in new[] { one, two }.Concat(comes.OfType<SideStart>())) if (SpaceMath.Length(s.X, s.Y) >= radius) throw new DataLoadException($"{t.Source}: a side of '{id}' starts off the field.");
        foreach (int n in looks.Keys) if (!rocks.ContainsKey(n)) throw new DataLoadException($"{t.Source}: '{id}' has a look for rock {n}, but no such rock.");
        foreach (var (n, at) in inWide)
        {
            if (!rocks.ContainsKey(n)) throw new DataLoadException($"{t.Source}: '{id}' has a place in the wide field for rock {n}, but no such rock.");
            if (SpaceMath.Length(at.X, at.Y) >= Out(radius)) throw new DataLoadException($"{t.Source}: rock {n} of '{id}' stands off the wide field.");
        }
        ImmutableArray<SpaceShape> Shapes(SortedDictionary<int, (string Size, List<Circle> C)> d) => d.Select(k => new SpaceShape(k.Key, k.Value.Size, k.Value.C.ToImmutableArray())).ToImmutableArray();
        return new SpaceGround(id, radius, Shapes(rocks).Select(s => s with { Look = looks.GetValueOrDefault(s.Id), InWide = inWide.TryGetValue(s.Id, out var at) ? at : null }).ToImmutableArray(), Shapes(gas), ImmutableArray.Create(one, two)) { NearMm = near, Comes = comes.OfType<SideStart>().ToImmutableArray(), Marks = marks.ToImmutableArray() };
    }
}
