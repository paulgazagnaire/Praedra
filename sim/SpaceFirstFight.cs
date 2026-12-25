using Praedra.Core.SpaceBattle;

/// <summary>
/// What the first fight a player gets has to come to from one exact start, by who leads the Hand: the wins of 40 battles that differ only in their dice. The test T136 and the runner's
/// `space pick` count the same way. From one start the opening decides nearly everything, so most starts give 0 or 40 for one of them: a start is picked, and picked again when a rule of
/// flight or damage has changed. The marks that say whether the fight is good are those of T137, from varied starts. rule: m7-space-battle §2.3 (65-first-fight-without-fighters B2)
/// </summary>
internal sealed record FirstFight(int? Nobody, int? Nearest, int? Big, int? Late10, int? Late20, int? Alone)
{
    public const string Scene = "five-wasps";
    private const int Dice = 40, Look = 8; // battles for each; and so many first, to pass over a start that is far off

    /// <summary>So many battles the mark that is met most narrowly could lose or win more; below 0 it is not met. What is not counted counts for nothing.</summary>
    public int Room => new[] { 8 - Nobody, Nearest - 3, 25 - Nearest, Big - 32, Late10 - 32, Late20 - 24, Big - 8 - Alone }.Min() ?? 0;
    /// <summary>
    /// Something is badly wrong with the fight, whatever the start: who does nothing wins half of it, or who plays well, even late, does not. Which start wins a few more is chance and no fault.
    /// </summary>
    public bool Alarm => Nobody > 20 || Nearest > 30 || Big < 25 || Late10 < 25 || Late20 < 20;
    public override string ToString() => string.Join(", ", new[] { ("nobody", Nobody), ("the nearest", Nearest), ("the big one", Big), ("10 s late", Late10), ("20 s late", Late20), ("without the Writ", Alone) }
        .Where(x => x.Item2 != null).Select(x => $"{x.Item1} {x.Item2}")) + $" of {Dice}; room {Room}";

    /// <summary>All six counts, or only until the first mark that this start does not meet.</summary>
    public static FirstFight From(SpaceScene start, SpaceData data, bool all = true)
    {
        int Of(Func<ISpaceCommander?> hand, bool writ = true) => Wins(start, data, 1, Dice, false, hand, writ);
        var fight = new FirstFight(null, null, null, null, null, null);
        foreach (var count in new Func<FirstFight, FirstFight>[] // the one that most starts fail at first
        {
            f => f with { Nearest = Of(() => new NearestPlayer()) }, f => f with { Big = Of(() => new BigPlayer()) }, f => f with { Alone = Of(() => new BigPlayer(), false) },
            f => f with { Late20 = Of(() => new BigPlayer(200)) }, f => f with { Nobody = Of(() => null) }, f => f with { Late10 = Of(() => new BigPlayer(100)) },
        })
        {
            fight = count(fight);
            if (!all && fight.Room < 0) break;
        }
        return fight;
    }

    /// <summary>Why this start is not worth the whole count, from a few battles; null when it may be one.</summary>
    public static string? FarOff(SpaceScene start, SpaceData data)
    {
        int Of(Func<ISpaceCommander?> hand, bool writ = true) => Wins(start, data, 1, Look, false, hand, writ);
        return Of(() => new NearestPlayer()) is var a && a is 0 or >= Look - 1 ? $"the nearest {a} of {Look}"
            : Of(() => new BigPlayer(100)) is var b && b < Look - 2 ? $"the big one 10 s late {b} of {Look}"
            : Of(() => new BigPlayer(), false) is var c && c >= Look - 1 ? $"without the Writ {c} of {Look}" : null;
    }

    /// <summary>How many of the battles from first to last the Hand wins; battle k has the dice k, and when they are varied the start k as well.</summary>
    public static int Wins(SpaceScene scene, SpaceData data, int first, int last, bool varied, Func<ISpaceCommander?> hand, bool writ = true)
    {
        if (!writ) scene = scene.Without("Writ");
        int wins = 0;
        Parallel.For(first, last + 1, k =>
        {
            if (Play(varied ? scene.Start((ulong)k, data) : scene, data, (ulong)k, hand()).Result!.Winner == 0) Interlocked.Increment(ref wins);
        });
        return wins;
    }

    /// <summary>One battle to its end, against the simple enemy when nobody else is named; tick by tick for whoever wants to look.</summary>
    public static SpaceBattle Play(SpaceScene start, SpaceData data, ulong seed, ISpaceCommander? hand, Action<SpaceBattle>? each = null, ISpaceCommander? foe = null)
    {
        var b = SpaceBattle.Create(start, data, seed);
        var led = new[] { hand, foe ?? new SimpleEnemy(1) };
        while (b.Result == null)
        {
            b.Step(); b.DrainEvents();
            for (int side = 0; side < 2; side++)
                if (led[side] is { } leader) foreach (var order in leader.Think(b.View(side))) b.Submit(order);
            each?.Invoke(b);
        }
        return b;
    }

    /// <summary>It has fought, sees an enemy and has nothing to do. Nobody told it to lie there. rule: m7-space-battle §9</summary>
    public static bool Idle(SpaceBattle b, SpaceShip s) => s is { FightsOn: true, CurrentOrder: null } && b.Ships.Any(e => e.Side != s.Side && !e.Gone && (e.SeenBy >> s.Side & 1) != 0);
}
