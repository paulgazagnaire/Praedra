using Praedra.Core.SpaceBattle;

/// <summary>
/// What becomes of those who fled: battles between two computer players at every place in turn, and where some got away, the chase. Says how many of the hunted ships are destroyed, which is
/// what `HotDriveTicks` is set by: about half. Count again when ships, guns or the retreat have changed. rule: m7-pursuit §C4
/// </summary>
internal sealed record Chases(int Battles, int Fought, int Hunted, int Destroyed, int OwnLost, int AllGone, int AllAway, int Seconds)
{
    public override string ToString() => $"{Battles} battles, {Fought} chases: {Destroyed} of {Hunted} hunted ships destroyed ({100 * Destroyed / Math.Max(1, Hunted)} of 100), the hunters lost {OwnLost}; "
        + $"nobody got away {AllGone} times, everybody {AllAway} times; {Seconds} s on average";

    private static readonly string[] Hand = { "Mandate,Writ,Writ", "Mandate,Mandate,Writ", "Mandate,Writ" }, Collective = { "Rake,Wasp,Wasp,Wasp", "Rake,Wasp,Wasp,Wasp,Wasp,Wasp", "Rake,Rake,Wasp,Wasp" };

    /// <summary>Battle k has the place, the fleets, the start and the dice of its number.</summary>
    public static Chases Count(string design, SpaceData data, int first, int last)
    {
        var places = SpaceGround.All(design);
        int fought = 0, hunted = 0, destroyed = 0, own = 0, gone = 0, away = 0, ticks = 0;
        Parallel.For(first, last + 1, k =>
        {
            var b = FirstFight.Play(SpaceScene.Of(places[k % places.Length], Fleet(Hand[k % 3]), Fleet(Collective[k / 3 % 3]), -1, (ulong)k, data), data, (ulong)k, new SimpleEnemy(0), null, new RaidEnemy());
            int hunter = b.Result!.Winner;
            if (hunter < 0 || !SpaceChase.Can(b, hunter)) return;
            var chase = SpaceChase.Start(b, hunter, SpaceChase.Refuge(places, b, 1), (ulong)k);
            ISpaceCommander Lead(int side) => side == hunter ? new SimpleEnemy(side) : new HuntedEnemy(side, new SimpleEnemy(side));
            var c = FirstFight.Play(chase.Scene, data, chase.Dice, Lead(0), null, Lead(1));
            int all = SpaceChase.Hunted(b, hunter).Count(), dead = c.Ships.Count(s => s.Side != hunter && s.Fate == ShipFate.Destroyed);
            Interlocked.Increment(ref fought);
            Interlocked.Add(ref hunted, all); Interlocked.Add(ref destroyed, dead); Interlocked.Add(ref own, c.Ships.Count(s => s.Side == hunter && s.Fate == ShipFate.Destroyed));
            if (dead == all) Interlocked.Increment(ref gone); else if (dead == 0) Interlocked.Increment(ref away);
            Interlocked.Add(ref ticks, c.Result!.Tick);
        });
        return new(last - first + 1, fought, hunted, destroyed, own, gone, away, ticks / Math.Max(1, fought) / 10);
    }

    private static SpaceFleet Fleet(string ships) => SpaceFleet.Of(ships.Split(','));
}
