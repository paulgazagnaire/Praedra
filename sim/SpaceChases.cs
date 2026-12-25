using Praedra.Core.SpaceBattle;

/// <summary>
/// What becomes of those who fled: battles between two computer players at every place in turn, and where some got away, the chase. Says how many of the hunted ships are destroyed, which is
/// what `HotDriveTicks` is set by: about half when the hunter plays well, a third when it only clicks. Count again when ships, guns or the retreat have changed. rule: m7-pursuit §C4
/// </summary>
internal sealed record Chases(int Battles, int Fought, int Hunted, int Destroyed, int OwnLost, int AllGone, int AllAway, int[] Seconds, int[] FirstShell)
{
    private const int Soon = 20; // seconds: the hunter's first shell should be under way by then. rule: m7-pursuit §C3

    public override string ToString() => $"{Battles} battles, {Fought} chases: {Destroyed} of {Hunted} hunted ships destroyed ({100 * Destroyed / Math.Max(1, Hunted)} of 100), the hunters lost {OwnLost}; "
        + $"nobody got away {AllGone} times, everybody {AllAway} times; {Of(Seconds)} s long; the hunter's first shell after {Of(FirstShell)} s, within {Soon} s in {FirstShell.Count(s => s <= Soon)}";

    /// <summary>The shortest, the one in the middle and the longest.</summary>
    private static string Of(int[] s) => s.Length == 0 ? "-" : $"{s.Min()}/{s.Order().ElementAt(s.Length / 2)}/{s.Max()}";

    private static readonly string[] Hand = { "Mandate,Writ,Writ", "Mandate,Mandate,Writ", "Mandate,Writ" }, Collective = { "Rake,Wasp,Wasp,Wasp", "Rake,Wasp,Wasp,Wasp,Wasp,Wasp", "Rake,Rake,Wasp,Wasp" };

    /// <summary>Who leads the hunter in the chase, and how long the drives of the hunted stay hot.</summary>
    internal sealed record Trial(string Name, Func<int, ulong, ISpaceCommander?> Hunts, SpaceData Data);

    /// <summary>
    /// Battle k has the place, the fleets, the start and the dice of its number, and is led by the simple enemy on both sides. The chase after it is fought once for each trial.
    /// </summary>
    /// <param name="hunted">Who leads the hunted until they leave, by side and dice.</param>
    public static IEnumerable<(string Name, Chases Sum)> Count(string design, SpaceData data, int first, int last, Trial[] trials, Func<int, ulong, ISpaceCommander?> hunted, Action<string>? each = null)
    {
        var places = SpaceGround.All(design);
        var all = new One?[trials.Length, last - first + 1];
        Parallel.For(first, last + 1, k =>
        {
            var b = FirstFight.Play(SpaceScene.Of(places[k % places.Length], Fleet(Hand[k % 3]), Fleet(Collective[k / 3 % 3]), -1, (ulong)k, data), data, (ulong)k, new SimpleEnemy(0), null, new RaidEnemy());
            int hunter = b.Result!.Winner;
            if (hunter < 0 || !SpaceChase.Can(b, hunter)) return;
            var chase = SpaceChase.Start(b, hunter, SpaceChase.Refuge(places, b, 1), (ulong)k);
            for (int t = 0; t < trials.Length; t++)
            {
                ISpaceCommander Lead(int side) => side == hunter ? trials[t].Hunts(side, chase.Dice)! : new HuntedEnemy(side, hunted(side, chase.Dice)!);
                var c = FirstFight.Play(chase.Scene, trials[t].Data, chase.Dice, Lead(0), null, Lead(1));
                int Lost(bool own) => c.Ships.Count(s => s.Side == hunter == own && s.Fate == ShipFate.Destroyed);
                var one = all[t, k - first] = new One(SpaceChase.Hunted(b, hunter).Count(), Lost(false), Lost(true), c.Result!.Tick / 10, (c.FirstShot[hunter] < 0 ? c.Result.Tick : c.FirstShot[hunter]) / 10);
                each?.Invoke($"{trials[t].Name}: {k} {chase.Scene.Name}: {one.Destroyed} of {one.Hunted}, {one.Seconds} s, first shell {one.FirstShell} s, {c.Result.Reason}; {string.Join(" ", chase.Scene.Ships.Select(s => s.Class))}");
            }
        });
        return trials.Select((t, i) =>
        {
            var o = Enumerable.Range(0, last - first + 1).Select(k => all[i, k]).OfType<One>().ToArray();
            return (t.Name, new Chases(last - first + 1, o.Length, o.Sum(x => x.Hunted), o.Sum(x => x.Destroyed), o.Sum(x => x.OwnLost), o.Count(x => x.Destroyed == x.Hunted), o.Count(x => x.Destroyed == 0), o.Select(x => x.Seconds).ToArray(), o.Select(x => x.FirstShell).ToArray()));
        });
    }

    /// <summary>What one chase came to.</summary>
    private sealed record One(int Hunted, int Destroyed, int OwnLost, int Seconds, int FirstShell);

    private static SpaceFleet Fleet(string ships) => SpaceFleet.Of(ships.Split(','));
}
