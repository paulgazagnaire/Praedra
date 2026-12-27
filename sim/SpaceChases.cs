using Praedra.Core.SpaceBattle;

/// <summary>
/// What becomes of those who fled: battles between two computer players at every place in turn, and where some got away, the chase. Says how many of the hunted ships are destroyed, which is
/// what `HotDriveTicks` is set by: about half when the hunter plays well, a third when it only clicks. Count again when ships, guns or the retreat have changed. rule: m7-pursuit §C4
/// </summary>
internal sealed record Chases(int Battles, int Fought, int Hunted, int Destroyed, int OwnLost, int AllGone, int AllAway, int[] Seconds, int[] FirstShell, int[] Quick, int Big, int BigSoon, Chases.Foretold? Told)
{
    private const int Sudden = 30; // seconds: whoever is gone by then had no time to do anything about it. rule: m7-pursuit §C3
    private const int Soon = 20; // seconds: the hunter's first shell should be under way by then. rule: m7-pursuit §C3

    public override string ToString() => $"{Battles} battles, {Fought} chases: {Destroyed} of {Hunted} hunted ships destroyed ({100 * Destroyed / Math.Max(1, Hunted)} of 100), the hunters lost {OwnLost}; "
        + $"nobody got away {AllGone} times, everybody {AllAway} times; {Of(Seconds)} s long; the hunter's first shell after {Of(FirstShell)} s, within {Soon} s in {FirstShell.Count(s => s <= Soon)}"
        + $"; {BigSoon} of {Big} that are not small destroyed within {Sudden} s"
        + $"; over within 30 s with everybody caught {Quick.Length} times, the others {Of(Seconds.Where((_, i) => !Quick.Contains(i)).ToArray())} s long{(Told == null ? "" : $"; {Told}")}";

    /// <summary>What the end card said of the hunted before the chase, and how many of them were caught then; and in how many chases it said that a ship may be lost, and one was. rule: m7-pursuit §C13</summary>
    internal sealed record Foretold(int Sure, int SureCaught, int Maybe, int MaybeCaught, int Gone, int GoneCaught, int Warned, int WarnedLost, int Unwarned)
    {
        public static Foretold Of(ChaseOutlook o, Func<int, bool> caught, bool lost) => new(o.Sure.Length, o.Sure.Count(caught), o.Maybe.Length, o.Maybe.Count(caught), o.Gone.Length, o.Gone.Count(caught), o.Lost.Length > 0 ? 1 : 0, o.Lost.Length > 0 && lost ? 1 : 0, o.Lost.Length == 0 && lost ? 1 : 0);
        public static Foretold operator +(Foretold a, Foretold b) => new(a.Sure + b.Sure, a.SureCaught + b.SureCaught, a.Maybe + b.Maybe, a.MaybeCaught + b.MaybeCaught, a.Gone + b.Gone, a.GoneCaught + b.GoneCaught, a.Warned + b.Warned, a.WarnedLost + b.WarnedLost, a.Unwarned + b.Unwarned);
        public override string ToString() => $"the card said probably of {Sure}, {SureCaught} were caught, perhaps of {Maybe}, {MaybeCaught} were, hardly of {Gone}, {GoneCaught} were; it warned of a loss {Warned} times, {WarnedLost} times there was one, {Unwarned} times without a word";
    }

    /// <summary>The shortest, the one in the middle and the longest.</summary>
    private static string Of(int[] s) => s.Length == 0 ? "-" : $"{s.Min()}/{s.Order().ElementAt(s.Length / 2)}/{s.Max()}";

    private static readonly string[] Hand = { "Mandate,Writ,Writ", "Mandate,Mandate,Writ", "Mandate,Writ" }, Collective = { "Rake,Wasp,Wasp,Wasp", "Rake,Wasp,Wasp,Wasp,Wasp,Wasp", "Rake,Rake,Wasp,Wasp" };

    /// <summary>Who leads the hunter in the chase, and how long the drives of the hunted stay hot.</summary>
    internal sealed record Trial(string Name, Func<int, ulong, ISpaceCommander?> Hunts, SpaceData Data);

    /// <summary>
    /// Battle k has the place, the fleets, the start and the dice of its number, and is led by the simple enemy on both sides. The chase after it is fought once for each trial.
    /// </summary>
    /// <param name="hunted">Who leads the hunted until they leave, by side and dice.</param>
    /// <param name="told">Say also what the end card would have said before the chase; then a person leads the hunters, as there. rule: m7-pursuit §C13</param>
    /// <param name="named">Not those fleets but the named fights in turn, led by these two grades: the player's side, the enemy.</param>
    public static IEnumerable<(string Name, Chases Sum)> Count(string design, SpaceData data, int first, int last, Trial[] trials, Func<int, ulong, ISpaceCommander?> hunted, Action<string>? each = null, int drawn = 0, string? handFleet = null, string? collectiveFleet = null, int runs = -1, string[]? named = null, bool told = false)
    {
        var places = SpaceGround.All(design);
        var all = new One?[trials.Length, last - first + 1];
        Parallel.For(first, last + 1, k =>
        {
            var b = named != null ? Named(design, data, (ulong)k, named) : FirstFight.Play(SpaceScene.Of(places[k % places.Length], drawn > 0 ? Drawn(data, 0, drawn, k) : Fleet(handFleet ?? Hand[k % 3]), drawn > 0 ? Drawn(data, 1, drawn, k) : Fleet(collectiveFleet ?? Collective[k / 3 % 3]), -1, (ulong)k, data), data, (ulong)k, runs == 0 ? new RunsAtOnce(0) : new SimpleEnemy(0), null, runs == 1 ? new RunsAtOnce(1) : new RaidEnemy());
            int hunter = b.Result!.Winner;
            if (hunter < 0 || !SpaceChase.Can(b, hunter)) return;
            var chase = SpaceChase.Start(b, hunter, SpaceChase.Refuge(places, b, 1), (ulong)k);
            var says = told ? chase.Expect([() => new ComputerAdmiral(hunter, AdmiralGrade.Normal, chase.Dice), () => new SimpleEnemy(hunter)], () => hunted(1 - hunter, chase.Dice)!) : null;
            for (int t = 0; t < trials.Length; t++)
            {
                ISpaceCommander Lead(int side) => side == hunter ? trials[t].Hunts(side, chase.Dice)! : new HuntedEnemy(side, hunted(side, chase.Dice)!);
                var c = FirstFight.Play(told ? chase.Scene with { Person = hunter } : chase.Scene, trials[t].Data, chase.Dice, Lead(0), null, Lead(1));
                int Lost(bool own) => c.Ships.Count(s => s.Side == hunter == own && s.Fate == ShipFate.Destroyed);
                var died = c.Ships.Where(s => s.Side != hunter).Zip(SpaceChase.Hunted(b, hunter)).Where(p => p.First.Fate == ShipFate.Destroyed).Select(p => p.Second.Id).ToHashSet();
                var one = all[t, k - first] = new One(SpaceChase.Hunted(b, hunter).Count(), Lost(false), Lost(true), c.Result!.Tick / 10, (c.FirstShot[hunter] < 0 ? c.Result.Tick : c.FirstShot[hunter]) / 10,
                    c.Ships.Count(s => s.Side != hunter && !s.Class.Small), c.Ships.Count(s => s.Side != hunter && !s.Class.Small && s.Fate == ShipFate.Destroyed && s.Tally.GoneAt <= Sudden * 10), says == null ? null : Foretold.Of(says, died.Contains, Lost(true) > 0));
                each?.Invoke($"{trials[t].Name}: {k} {chase.Scene.Name}: {one.Destroyed} of {one.Hunted}, {one.Seconds} s, first shell {one.FirstShell} s, {c.Result.Reason}{(one.Told == null ? "" : $", said {says!.Sure.Length} to {says.Sure.Length + says.Maybe.Length}{(says.Turn ? ", they turn" : "")}{(says.Beaten ? " and win" : "")}, lost {one.OwnLost}")}; {string.Join(" ", chase.Scene.Ships.Select(s => s.Class))}");
            }
        });
        return trials.Select((t, i) =>
        {
            var o = Enumerable.Range(0, last - first + 1).Select(k => all[i, k]).OfType<One>().ToArray();
            return (t.Name, new Chases(last - first + 1, o.Length, o.Sum(x => x.Hunted), o.Sum(x => x.Destroyed), o.Sum(x => x.OwnLost), o.Count(x => x.Destroyed == x.Hunted), o.Count(x => x.Destroyed == 0), o.Select(x => x.Seconds).ToArray(), o.Select(x => x.FirstShell).ToArray(), o.Select((x, k) => (x, k)).Where(x => x.x.Destroyed == x.x.Hunted && x.x.Seconds <= 30).Select(x => x.k).ToArray(), o.Sum(x => x.Big), o.Sum(x => x.BigSoon), told ? o.Select(x => x.Told!).Aggregate((x, y) => x + y) : null));
        });
    }

    /// <summary>One of the named fights, in turn, with squadrons and all: what a player really hunts after. Led by two computer admirals, the player's side first. rule: m7-pursuit §C3</summary>
    private static SpaceBattle Named(string design, SpaceData data, ulong n, string[] led)
    {
        var all = SpaceFight.All(design); var f = all[(int)(n % (ulong)all.Length)].On(Enum.Parse<AdmiralGrade>(led[1], true));
        ISpaceCommander Led(int i, int side, ulong dice) => new ComputerAdmiral(side, data.Admirals[(int)Enum.Parse<AdmiralGrade>(led[i], true)], dice);
        ISpaceCommander player = Led(0, f.Side, n), foe = Led(1, 1 - f.Side, n + 1_000_003);
        return FirstFight.Play(f.Scene(design, data, n), data, n, f.Side == 0 ? player : foe, null, f.Side == 0 ? foe : player);
    }

    /// <summary>It leaves before anybody has fired, so its ships are whole when the chase begins.</summary>
    private sealed class RunsAtOnce(int side) : ISpaceCommander
    {
        public IReadOnlyList<SpaceOrder> Think(SpaceView view) => view.Ships.Where(s => s.Side == side && !s.Leaving && s.Order?.Kind != SpaceOrderKind.Retreat).Select(s => SpaceOrder.Retreat(s.Id)).ToList();
    }

    /// <summary>What one chase came to.</summary>
    private sealed record One(int Hunted, int Destroyed, int OwnLost, int Seconds, int FirstShell, int Big, int BigSoon, Foretold? Told);

    /// <summary>Any ships of a side, one to so many of them, as somebody puts them together who tries things out: transports and carriers too.</summary>
    private static SpaceFleet Drawn(SpaceData data, int side, int most, int k)
    {
        var rng = new Praedra.Core.Clock.GameRng((ulong)(2 * k + side) * 7919 + 13);
        var of = data.Classes.Where(c => c.Fighter == null && c.Side == side).Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        return SpaceFleet.Of(Enumerable.Range(0, rng.NextInt(1, most)).Select(_ => of[rng.NextInt(0, of.Length - 1)]).ToArray());
    }

    private static SpaceFleet Fleet(string ships) => SpaceFleet.Of(ships.Split(','));
}
