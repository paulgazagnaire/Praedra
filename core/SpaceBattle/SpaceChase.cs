using System.Collections.Immutable;
using Praedra.Core.Battle;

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
/// What will come of a chase, as far as one can know: ships by their id in the battle before it. rule: m7-pursuit §C13
/// </summary>
/// <param name="Sure">Caught whoever leads the hunters.</param>
/// <param name="Maybe">Caught by one head and not by another.</param>
/// <param name="Gone">Caught by nobody.</param>
/// <param name="Lost">Ships of the hunter that one of them lost.</param>
/// <param name="Turn">Nobody runs: they all turn round and fight.</param>
/// <param name="Beaten">One of them lost the chase itself.</param>
public sealed record ChaseOutlook(ImmutableArray<int> Sure, ImmutableArray<int> Maybe, ImmutableArray<int> Gone, ImmutableArray<int> Lost, bool Turn, bool Beaten);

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
    /// <summary>The second battle: a place, both fleets as they are, the hunted side with hot drives (<see cref="SpaceScene.HotSide"/>), the hunter behind it in reach of its guns.</summary>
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

    // so much of what the hunted are worth its own ships must be worth before the computer goes after them: as in the campaign. rule: m7-pursuit §7, §C7
    private const int HandOddsPercent = 130, CollectiveOddsPercent = 200;
    /// <summary>The computer that leads this side goes after those who ran: it may, it is clearly the stronger one, and somebody there can be caught. Never on Easy. rule: m7-pursuit §C7, §C13</summary>
    public static bool Comes(SpaceBattle ended, int hunter, AdmiralGrade grade)
    {
        static long Worth(IEnumerable<SpaceShip> ships) => ships.Sum(s => s.Class.Worth * 100L * s.Hull / Math.Max(1, s.Class.HullMilli));
        return grade != AdmiralGrade.Easy && Can(ended, hunter) && Prey(ended, hunter).Any() && Worth(Hunters(ended, hunter)) * 100 >= Worth(Hunted(ended, hunter)) * (hunter == 0 ? HandOddsPercent : CollectiveOddsPercent);
    }

    /// <summary>
    /// Nobody who ran can do anything to those who would come after them: three transports before three warships. A squadron aboard changes nothing as long as each of the hunters has a shield that works, for no squadron ever takes one down
    /// (48 chases of a Tender or a Nest with every kind: not a point of hull, m7-space-battle §14.11). For them it is a flight and no fight, and the end card says so. rule: m7-pursuit §C7
    /// </summary>
    public static bool OnlyFlight(SpaceBattle ended, int hunter) => Hunted(ended, hunter).ToList() is { Count: > 0 } ran
        && !ran.Exists(t => Hunters(ended, hunter).Any(h => ended.CanHurtRested(t, h))) && (Hunters(ended, hunter).All(SpaceBattle.ShieldsRested) || Aboard(ended, ran).All(a => a.Length == 0));

    /// <summary>The enemy ships that got away, by id. rule: m7-pursuit §C2</summary>
    public static IEnumerable<SpaceShip> Hunted(SpaceBattle ended, int hunter) => ended.Ships.Where(s => s.Side != hunter && s.Fate is (ShipFate.Left or ShipFate.GotAway));
    // who is so much faster than the fastest ship that could hurt it, and has so much of its hull left, gets away: of 119 such ships 7 were caught, of the 219 others 160 (197 chases after the
    // named fights, 2026-12-26). In percent. DEFAULT. rule: m7-pursuit §C13
    private const int TooFastPercent = 130, CrippledPercent = 30;
    /// <summary>
    /// Those of the hunted that can be caught, at a glance: by speed and hull, against the fastest hunter that could hurt them. None: the computer does not go after them. The player's end card
    /// knows better, it asks the chase itself (<see cref="Expect"/>). rule: m7-pursuit §C7, §C13
    /// </summary>
    public static IEnumerable<SpaceShip> Prey(SpaceBattle ended, int hunter)
    {
        var hunters = Hunters(ended, hunter).ToList(); bool wings = Aboard(ended, hunters).Any(a => a.Length > 0); // squadrons can hurt anybody, and their carrier must keep up
        long Fast(SpaceShip t) => hunters.Where(h => ended.CanHurtRested(h, t) || wings && h.Class.Hangar > 0).Select(h => Flight.TopSpeed(h.Class, Hits(h, SpaceSystem.Engines, true, ended.Data.Params))).DefaultIfEmpty(0).Max();
        return Hunted(ended, hunter).Where(t => t.Hull * 100 < t.Class.HullMilli * CrippledPercent || Flight.TopSpeed(t.Class, t.Hits(SpaceSystem.Engines)) * 100 < Fast(t) * TooFastPercent);
    }

    /// <summary>The own ships that go along: still there, with engines and a jump drive that work, and not in a dock. rule: m7-pursuit §C2, m7-space-battle §31.8</summary>
    public static IEnumerable<SpaceShip> Hunters(SpaceBattle ended, int hunter) =>
        ended.Ships.Where(s => s.Side == hunter && s.Fate == ShipFate.OnField && !s.EnginesOut && s.Hits(SpaceSystem.Jump) < SpaceDamage.Broken && ended.Scene.Task?.Docks(s.Id) != true);

    /// <summary>The own ships on the field that cannot go along: without engines, with a broken jump drive, or in a dock. The end card says so before anybody presses the button. rule: m7-pursuit §C2</summary>
    public static IEnumerable<SpaceShip> StayBehind(SpaceBattle ended, int hunter) => ended.Ships.Where(s => s.Side == hunter && s.Fate == ShipFate.OnField).Except(Hunters(ended, hunter));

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
        var scene = SpaceScene.InChase(refuge, Now(hunter, hunters), Now(1 - hunter, hunted), hunter, Apart(ended, hunters, hunted), number, ended.Data);
        return new SpaceChase(ended, hunter, scene with { HotSide = 1 - hunter });
    }

    /// <summary>So far behind the hunted the hunters come out: in reach of the longest gun that can do anything to one of them, so the first shell is under way at once. rule: m7-pursuit §C3</summary>
    private static long Apart(SpaceBattle now, List<SpaceShip> hunters, List<SpaceShip> hunted)
    {
        var p = now.Data.Params;
        int percent = hunters.Any(h => h.Class.Size == SizeClass.Huge) ? p.ChaseReachHugePercent : p.ChaseReachPercent;
        return Math.Max(hunters.Max(h => hunted.Max(t => (long)now.HurtsRestedFrom(h, t))) * percent / 100, p.ChaseStartM * 1000L);
    }

    /// <summary>The same start for a chase of the campaign, which has fleets and no first battle. rule: m7-campaign-battles §The chase</summary>
    internal static SpaceScene InContact(SpaceScene met, SpaceGround refuge, SpaceFleet hunters, SpaceFleet hunted, int hunter, ulong number, SpaceData data)
    {
        var there = SpaceBattle.Create(met, data, number); // they meet somewhere, only to ask who can hurt whom from how far
        List<SpaceShip> Of(bool hunts) => there.Ships.Where(s => s.Side == hunter == hunts).ToList();
        return SpaceScene.InChase(refuge, hunters, hunted, hunter, Apart(there, Of(true), Of(false)), number, data);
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

    /// <summary>
    /// The whole chase, fought by two heads, when everybody who ran is dead before the player could do anything with it: over within `QuickChaseTicks`. Then nobody is taken to another place for it, the
    /// card says at once what came of it. Null: it takes longer or somebody may get away, so it is a battle. rule: m7-pursuit §C11
    /// </summary>
    /// <param name="head">Who leads a side.</param>
    public SpaceBattle? Quick(Func<int, ISpaceCommander> head)
    {
        var b = Battle(false, true);
        var led = new[] { 0, 1 }.Select(side => side == Hunter ? head(side) : new HuntedEnemy(side, head(side))).ToArray();
        while (b.Result == null && b.Tick < First.Data.Params.QuickChaseTicks)
        {
            b.Step();
            for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o);
        }
        return b.Result != null && b.Ships.All(s => s.Side == Hunter || s.Fate == ShipFate.Destroyed) ? b : null;
    }

    /// <summary>
    /// What will come of this chase, asked of the chase itself: it is fought to its end once by each of these heads, with the place, the ships and the dice it will have when a person leads the hunters. The end card says it before
    /// anybody presses the button. rule: m7-pursuit §C13
    /// </summary>
    /// <param name="hunts">The heads that lead the hunters, one chase for each; the first is the one that would fight a chase that is over at once (<see cref="Quick"/>).</param>
    /// <param name="head">Who leads the hunted.</param>
    public ChaseOutlook Expect(IReadOnlyList<Func<ISpaceCommander>> hunts, Func<ISpaceCommander> head) => Asked(hunts.Count, Hunter, i => (hunts[i](), new HuntedEnemy(1 - Hunter, head())));

    /// <summary>
    /// The same when it is the player who ran and nothing he has left can hurt anybody (<see cref="OnlyFlight"/>): once led as the computer leads the hunted, and once with everybody told to leave in the first second.
    /// Gone: who gets away both times; Sure: who is caught both times. rule: m7-pursuit §C13
    /// </summary>
    /// <param name="head">Who leads him when the computer does; <paramref name="hunts"/>: who leads the hunters.</param>
    public ChaseOutlook ExpectFlight(Func<ISpaceCommander> head, Func<ISpaceCommander> hunts) => Asked(2, 1 - Hunter, i => (hunts(), i == 0 ? new HuntedEnemy(1 - Hunter, head()) : new AllLeave(1 - Hunter)));
    /// <summary>One key for the whole fleet: leave.</summary>
    private sealed class AllLeave(int side) : ISpaceCommander
    {
        public IReadOnlyList<SpaceOrder> Think(SpaceView v) => v.Ships.Where(s => s.Side == side && s.CannotLeave == null && s.Order?.Kind != SpaceOrderKind.Retreat).Select(s => SpaceOrder.Retreat(s.Id)).ToArray();
    }

    private ChaseOutlook Asked(int times, int person, Func<int, (ISpaceCommander Hunter, ISpaceCommander Hunted)> heads)
    {
        var ran = Hunted(First, Hunter).Select(s => s.Id).ToArray(); var went = Hunters(First, Hunter).Select(s => s.Id).ToArray();
        var ends = new (bool[] Caught, bool[] Lost, bool Turn, bool Beaten, bool Quick)[times];
        Parallel.For(0, times, i =>
        {
            var b = SpaceBattle.Create(Scene with { Person = person }, First.Data, Dice); var (hunting, hunted) = heads(i); var led = Hunter == 0 ? new[] { hunting, hunted } : new[] { hunted, hunting };
            while (b.Result == null) { b.Step(); for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o); }
            bool[] Gone(int side) => b.Ships.Where(s => s.Side == side).Select(s => s.Fate == ShipFate.Destroyed).ToArray();
            ends[i] = (Gone(1 - Hunter), Gone(Hunter), (hunted as HuntedEnemy)?.Stands?.Count == ran.Length, b.Result.Winner == 1 - Hunter, b.Tick <= First.Data.Params.QuickChaseTicks);
        });
        if (ends[0].Quick && ends[0].Caught.All(c => c)) ends = [ends[0]]; // that one is not guessed, it is what the player will be shown. rule: m7-pursuit §C11
        ImmutableArray<int> Of(int[] ids, Func<int, bool> which) => ids.Where((_, n) => which(n)).ToImmutableArray();
        return new ChaseOutlook(Of(ran, n => ends.All(e => e.Caught[n])), Of(ran, n => ends.Any(e => e.Caught[n]) && !ends.All(e => e.Caught[n])), Of(ran, n => !ends.Any(e => e.Caught[n])),
            Of(went, n => ends.Any(e => e.Lost[n])), ends.All(e => e.Turn), ends.Any(e => e.Beaten));
    }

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
