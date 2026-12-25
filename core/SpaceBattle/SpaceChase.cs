using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>What a whole hunt came to: two battles counted as one. rule: m7-pursuit §C5</summary>
/// <param name="Hunted">Enemy ships at the start of the first battle.</param>
/// <param name="Destroyed">Of them, in both battles.</param>
/// <param name="GotAway">Of them, for good.</param>
/// <param name="OwnLost">Ships of the hunter lost in both battles.</param>
public sealed record ChaseEnd(int Hunter, int Battles, int Hunted, int Destroyed, int GotAway, int OwnLost)
{
    /// <summary>The sentence of the end card.</summary>
    public string Words() => $"{(Battles == 1 ? "One battle" : "Two battles")}, {Destroyed} of {Hunted} enemy {(Hunted == 1 ? "ship" : "ships")} destroyed, {(OwnLost == 0 ? "none" : OwnLost.ToString(System.Globalization.CultureInfo.InvariantCulture))} of yours lost";
}

/// <summary>
/// The chase: the enemy got away, and the side that held the field goes after it to another place, with the ships as they are now. The hunted start with hot jump drives: nobody of them can
/// jump before they are cold. One chase, then it is over. It is made of the end of the first battle, a place and a number and nothing else, so the same chase can be fought again.
/// rule: m7-pursuit §C
/// </summary>
public sealed class SpaceChase
{
    private const string Line = "chase";

    private SpaceChase(SpaceBattle first, int hunter, SpaceScene scene) { First = first; Hunter = hunter; Scene = scene; }

    public SpaceBattle First { get; }
    /// <summary>The side that goes after the other: 0 the Hand, 1 the Collective.</summary>
    public int Hunter { get; }
    /// <summary>The second battle: a place, both fleets as they are, the hunted side with hot drives (<see cref="SpaceScene.HotSide"/>). The hunter stands at start 0.</summary>
    public SpaceScene Scene { get; }
    /// <summary>The dice of the second battle come from those of the first, so nobody has to write them down.</summary>
    public ulong Dice => First.Seed + 1;

    /// <summary>
    /// This side may go after the enemy now: it holds the field, at least one enemy ship got away, at least one of its own can jump, they can hurt somebody there, and the battle was not a
    /// chase itself. rule: m7-pursuit §C1
    /// </summary>
    public static bool Can(SpaceBattle ended, int hunter) => Fits(ended, hunter) && Bites(ended, hunter);
    /// <summary>
    /// Somebody ran from the side that holds the field, and yet it may not go after them: the ships it has there that could hurt them but cannot jump, none when nothing it has left can hurt
    /// them. Null: it may, or there is nobody to go after. The end card says which. rule: m7-pursuit §C1
    /// </summary>
    public static IReadOnlyList<SpaceShip>? WhyNot(SpaceBattle ended, int hunter) =>
        Fits(ended, hunter) && !Bites(ended, hunter) ? ended.Ships.Where(s => s.Side == hunter && s.Fate == ShipFate.OnField && Hurts(ended, hunter, s)).ToList() : null;

    private static bool Fits(SpaceBattle ended, int hunter) => ended.Result is { Reason: not SpaceEndReason.Task } r && r.Winner == hunter && ended.Scene.HotSide < 0 && Hunted(ended, hunter).Any();
    private static bool Bites(SpaceBattle ended, int hunter)
    {
        var hunters = Hunters(ended, hunter).ToList();
        return hunters.Count > 0 && (Aboard(ended, hunters).Any(a => a.Length > 0) || hunters.Any(h => Hurts(ended, hunter, h)));
    }
    private static bool Hurts(SpaceBattle ended, int hunter, SpaceShip s) => Hunted(ended, hunter).Any(t => ended.CanHurtRested(s, t));

    /// <summary>The enemy ships that got away, by id. rule: m7-pursuit §C2</summary>
    public static IEnumerable<SpaceShip> Hunted(SpaceBattle ended, int hunter) => ended.Ships.Where(s => s.Side != hunter && s.Fate is (ShipFate.Left or ShipFate.GotAway));
    /// <summary>The own ships that go along: still there, with engines and a jump drive that work. rule: m7-pursuit §C2</summary>
    public static IEnumerable<SpaceShip> Hunters(SpaceBattle ended, int hunter) =>
        ended.Ships.Where(s => s.Side == hunter && s.Fate == ShipFate.OnField && !s.EnginesOut && s.Hits(SpaceSystem.Jump) < SpaceDamage.Broken);

    /// <summary>
    /// Those of the hunters that could hurt the hunted, when each of them needs longer across the field than the drives stay hot and no squadron goes along: then the hunted are only caught if they come. Null: somebody can reach them.
    /// To be slower than they are is no such reason: of 30 battles (2026-12-25) a whole Mandate caught 10 of 15 faster ships, for most of them come and fight; one with half its engines 2 of 8.
    /// </summary>
    public static IReadOnlyList<SpaceShip>? TooSlow(SpaceBattle ended, int hunter)
    {
        long hot = ended.Data.Params.HotDriveTicks, across = 2 * ended.Scene.RadiusMm;
        bool Reaches(SpaceShip s) => Flight.TopSpeed(s.Class, Hits(s, SpaceSystem.Engines, true, ended.Data.Params)) * hot / 1000 >= across; // a top speed is in thousandths of a millimetre a tick
        var hunters = Hunters(ended, hunter).ToList();
        if (hunters.Count == 0 || Aboard(ended, hunters).Any(a => a.Length > 0) || hunters.Any(h => Reaches(h) && Hurts(ended, hunter, h))) return null;
        return hunters.Where(h => Hurts(ended, hunter, h)).ToList();
    }

    /// <summary>Where they fled to: one of the other places, always the same for the same battle and number. rule: m7-pursuit §C3</summary>
    public static SpaceGround Refuge(IReadOnlyList<SpaceGround> places, SpaceBattle ended, ulong number)
    {
        var others = places.Where(g => g.Id != ended.Scene.Name).OrderBy(g => g.Id, StringComparer.Ordinal).ToList();
        return others.Count == 0 ? places[0] : others[(int)((ended.Seed + number) % (ulong)others.Count)];
    }

    public static SpaceChase Start(SpaceBattle ended, int hunter, SpaceGround refuge, ulong number)
    {
        if (!Can(ended, hunter)) throw new InvalidOperationException("Nobody got away from this side, or it cannot go after them.");
        var hunters = Hunters(ended, hunter).ToList();
        var hunted = Hunted(ended, hunter).ToList();
        // rule: m7-pursuit §C2: hull and systems as they are, but for the engines of the hunters, the shield full again, the squadrons that are left; the Admirals go along. rule: m7-space-battle §28.1
        SpaceFleet Now(int side, List<SpaceShip> ships)
        {
            var aboard = Aboard(ended, ships);
            return new(ships.Select((s, i) => new FleetShip(s.Class.Name) { HullMilli = s.Hull, Hits = Enum.GetValues<SpaceSystem>().Select(k => Hits(s, k, side == hunter, ended.Data.Params)).ToImmutableArray(), Squadrons = aboard[i] }).ToImmutableArray()) { Leadership = ended.Scene.Admirals[side] };
        }
        var scene = SpaceScene.Of(refuge, Now(hunter, hunters), Now(1 - hunter, hunted), hunter, number, ended.Data, true);
        return new SpaceChase(ended, hunter, scene with { HotSide = 1 - hunter });
    }

    /// <summary>
    /// The hits a system has when the second battle begins. The hunters' crews mend the engines on the way, for without them they catch nobody: of 26 ships hunted by lame ones 2 were destroyed,
    /// with this 8; of all 153 it is 80 and not 74 (60 battles, 2026-12-25). Those who ran have their hands full with the drives. rule: m7-pursuit §C2
    /// </summary>
    private static int Hits(SpaceShip s, SpaceSystem system, bool hunts, SpaceParams p) => hunts && system == SpaceSystem.Engines ? Math.Min(s.Hits(system), p.ChaseEngineHits) : s.Hits(system);

    /// <summary>
    /// The squadrons each of these ships takes along: its own that are not lost, then those whose carrier does not go, by id, in the first ship with a free place. On the way they are mended and
    /// get new torpedoes, as aboard any carrier; for whom there is no place, that one stays behind. rule: m7-pursuit §C2
    /// </summary>
    private static ImmutableArray<string>[] Aboard(SpaceBattle ended, List<SpaceShip> ships)
    {
        var aboard = ships.Select(_ => new List<string>()).ToArray();
        var homeless = new List<SpaceShip>();
        foreach (var f in ended.Fighters.Where(f => f.Side == ships[0].Side && f.Fate != ShipFate.Destroyed))
            if (ships.FindIndex(s => s.Id == f.Carrier) is >= 0 and var own) aboard[own].Add(f.Class.Name); else homeless.Add(f);
        foreach (var f in homeless)
            if (Enumerable.Range(0, ships.Count).FirstOrDefault(i => aboard[i].Count < ships[i].Class.Hangar, -1) is >= 0 and var free) aboard[free].Add(f.Class.Name);
        return aboard.Select(a => a.ToImmutableArray()).ToArray();
    }

    /// <summary>The second battle, ready for its first tick.</summary>
    public SpaceBattle Battle(bool log = false, bool events = false) => SpaceBattle.Create(Scene, First.Data, Dice, log, events);

    /// <summary>What the hunt came to, once the second battle is over; <paramref name="second"/> null: there was none. rule: m7-pursuit §C5</summary>
    public static ChaseEnd End(SpaceBattle first, SpaceBattle? second, int hunter)
    {
        int Destroyed(SpaceBattle? b, int side) => b?.Ships.Count(s => s.Side == side && s.Fate == ShipFate.Destroyed) ?? 0;
        int hunted = first.Ships.Count(s => s.Side != hunter), destroyed = Destroyed(first, 1 - hunter) + Destroyed(second, 1 - hunter);
        return new ChaseEnd(hunter, second == null ? 1 : 2, hunted, destroyed, hunted - destroyed, Destroyed(first, hunter) + Destroyed(second, hunter));
    }
    public ChaseEnd End(SpaceBattle second) => End(First, second, Hunter);

    // ---- the record: that of the first battle, a line for the chase, that of the second. rule: m7-pursuit §C6

    public IReadOnlyList<string> Lines(SpaceBattle second) => First.Record.Lines().Append($"{Line} {Hunter}").Concat(second.Record.Lines()).ToList();
    public void Write(string path, SpaceBattle second) => File.WriteAllLines(path, Lines(second));

    /// <summary>The records of a file: one battle, or two when there was a chase.</summary>
    public static (SpaceRecord First, SpaceRecord? Second) Read(IReadOnlyList<string> lines, string name = "record")
    {
        int at = Enumerable.Range(0, lines.Count).FirstOrDefault(i => lines[i].StartsWith(Line + " ", StringComparison.Ordinal), -1);
        return at < 0 ? (SpaceRecord.Of(lines, name), null) : (SpaceRecord.Of(lines.Take(at).ToList(), name), SpaceRecord.Of(lines.Skip(at + 1).ToList(), $"{name} (the chase)"));
    }
}

/// <summary>
/// Leads a hunted side: it fights as its own head tells it, and gets away as soon as its drives allow: each ship sets out for the edge so that it is there when they are cold.
/// rule: m7-pursuit §C4
/// </summary>
public sealed class HuntedEnemy(int side, ISpaceCommander fights) : ISpaceCommander
{
    private const int ThinkTicks = 10; // rule: m7-space-battle §18
    private readonly SortedSet<int> _leaves = new();

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        var orders = new List<SpaceOrder>();
        if (v.Helpless != side && v.Tick % ThinkTicks == 0)
            foreach (var s in v.Ships.Where(s => s.Side == side && s.CannotLeave == null && !_leaves.Contains(s.Id)))
            {
                long far = Math.Max(0, v.Scene.RadiusMm - SpaceMath.Length(s.Motion.Xmm, s.Motion.Ymm));
                long takes = far * 1000 / Math.Max(1, s.Class.TopSpeed) + s.Class.QuarterTicks + s.Class.BurnTicks / 2;
                if (v.Tick + takes >= v.Scene.HotUntil(side, v.Data.Params)) { _leaves.Add(s.Id); orders.Add(SimpleEnemy.Away(v, s)); }
            }
        orders.AddRange(fights.Think(v).Where(o => !_leaves.Contains(o.Ship)));
        return orders;
    }
}
