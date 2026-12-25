using Praedra.Core.SpaceBattle;

/// <summary>
/// What becomes of a raid, by who leads the Hand: in how many of so many battles from varied starts it works (the engines of the Mandate are dead, or it is destroyed), how many Wasps
/// that costs, and what becomes of the Rake. The test T161 and the runner's `space raid` count the same way. rule: m7-space-battle §19.8 (67-the-raid §C5)
/// </summary>
internal sealed record Raids(string Who, int Battles, int Work, int Destroyed, int WaspsLost, int RakeHome, int RakeDead)
{
    /// <summary>The Rake was destroyed after the raid was given up, in this many of a hundred.</summary>
    public int Caught => Battles == Work ? 0 : 100 * RakeDead / (Battles - Work);
    public override string ToString() => $"{Who}: works {Work} of {Battles} (the Mandate destroyed in {Destroyed}); then {WaspsLost / (double)Math.Max(1, Work):F1} Wasps lost and the Rake home {RakeHome} times; "
        + $"given up {Battles - Work}, the Rake destroyed in {Caught} of 100 of them";

    public static readonly (string Who, int Writs, Func<ISpaceCommander?> Hand)[] Rows =
    {
        ("nobody", 2, () => null), ("the big one", 2, () => new BigPlayer()), ("the big one, and the Writs hunt", 2, () => new HuntPlayer()),
        ("the big one, with one Writ", 1, () => new BigPlayer()), ("the big one, without a Writ", 0, () => new BigPlayer()),
    };

    /// <summary>One row from the starts first to last. With one Writ it is the first fight, led by the raid: its ships start round the same places.</summary>
    public static Raids Count(string design, SpaceData data, int row, int first, int last)
    {
        var (who, writs, hand) = Rows[row];
        var scene = SpaceScene.Load(design, writs == 2 ? RaidEnemy.Scene : FirstFight.Scene);
        if (writs == 0) scene = scene.Without("Writ");
        int work = 0, destroyed = 0, wasps = 0, home = 0, dead = 0;
        Parallel.For(first, last + 1, k =>
        {
            bool crippled = false;
            var b = FirstFight.Play(scene.Start((ulong)k, data), data, (ulong)k, hand(), b => crippled |= b.Ships[0].EnginesOut || b.Ships[0].Gone, new RaidEnemy());
            var rake = b.Ships.First(s => s.Side == 1 && !s.Class.Small);
            bool lost = rake.Fate == ShipFate.Destroyed;
            if (!crippled) { if (lost) Interlocked.Increment(ref dead); return; }
            Interlocked.Increment(ref work);
            if (b.Ships[0].Fate == ShipFate.Destroyed) Interlocked.Increment(ref destroyed);
            if (!lost) Interlocked.Increment(ref home);
            Interlocked.Add(ref wasps, b.Ships.Count(s => s.Side == 1 && s.Class.Small && s.Fate == ShipFate.Destroyed));
        });
        return new(who, last - first + 1, work, destroyed, wasps, home, dead);
    }
}
