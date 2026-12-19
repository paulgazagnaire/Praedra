using Praedra.Core.Clock;
using Praedra.Core.Setup;

namespace Praedra.Core.AI;

/// <summary>
/// When an AI-against-AI test game stops (Paul 2026-12-19: "If the game stalls for 1000 days, then stop, otherwise, stop at 10000", then his
/// "Yes" to the stall definition and "ok" to a 5000-day cap that still records the score at day 3000). Test tooling, not a game rule: it only
/// reads state. A game stops on a win, on a stall, or at <see cref="MaxDays"/>. A stall = for <see cref="StallDays"/> days neither side's
/// held worlds moved by <see cref="StallPercent"/>% of the galaxy or more (max - min over the window; no world changing hands is one case of
/// it). The stall stop only fires from <see cref="StallFrom"/> on (DEFAULT 3000), so every game reaches day 3000 and its day-3000 score is
/// the score the old 3000-day runs gave; 0 lets it fire at any time (faster, but a game stopped early then has no true day-3000 score).
/// Call <see cref="Observe"/> once after every day's step.
/// </summary>
public sealed class StallWatch
{
    public const int DefaultStallDays = 1000, DefaultMaxDays = 5000, DefaultScoreDay = 3000, DefaultStallPercent = 2;

    public int StallDays { get; init; } = DefaultStallDays;
    public int MaxDays { get; init; } = DefaultMaxDays;
    public int ScoreDay { get; init; } = DefaultScoreDay;
    public int StallFrom { get; init; } = DefaultScoreDay;
    public int StallPercent { get; init; } = DefaultStallPercent;

    /// <summary>The score at <see cref="ScoreDay"/>: the winner by then (null = none) and the worlds each side held that day (or on the day
    /// the game was won, if earlier). Null until the game reaches that day or ends.</summary>
    public Score? AtScoreDay { get; private set; }
    /// <summary>Why the game stopped: "win", "stall", "cap", or null while it runs.</summary>
    public string? EndReason { get; private set; }

    public sealed record Score(Side? Winner, int Day, int HandSystems, int CollectiveSystems);

    private readonly List<int> _hand = new(), _collective = new(); // held worlds per observed day, in order
    private int _firstDay = -1;

    /// <summary>True once the game should stop (a winner, a stall or the cap).</summary>
    public bool Done => EndReason != null;

    /// <summary>Records today's held worlds and decides whether the game stops. Returns <see cref="Done"/>.</summary>
    public bool Observe(GameHost host)
    {
        int day = host.Game.Day, h = 0, c = 0;
        foreach (var s in host.Game.State.SystemOwners.Values) { if (s == Side.Hand) h++; else if (s == Side.Collective) c++; }
        if (_firstDay < 0) _firstDay = day;
        _hand.Add(h); _collective.Add(c);
        var winner = host.Victory.Winner;
        if (AtScoreDay == null && (day >= ScoreDay || winner != null)) AtScoreDay = new Score(winner, day, h, c);
        if (winner != null) EndReason = "win";
        else if (day >= StallFrom && Stalled(host.Data.Galaxy.Systems.Count)) EndReason = "stall";
        else if (day >= MaxDays) EndReason = "cap";
        return Done;
    }

    /// <summary>Steps the match until it stops; the watch first records the day the match starts on.</summary>
    public void Run(AiMatch match, Action? afterDay = null)
    {
        if (_firstDay < 0 && Observe(match.Host)) return;
        while (!Done) { match.Step(); afterDay?.Invoke(); Observe(match.Host); }
    }

    /// <summary>The score for a stopped game that ended before <see cref="ScoreDay"/> without a winner (only when <see cref="StallFrom"/> is
    /// below it): its last day's held worlds, carried forward.</summary>
    public Score ScoreOrLast(GameHost host) => AtScoreDay ?? new Score(host.Victory.Winner, host.Game.Day, _hand.Count > 0 ? _hand[^1] : 0, _collective.Count > 0 ? _collective[^1] : 0);

    private bool Stalled(int total)
    {
        int n = _hand.Count;
        if (n <= StallDays) return false; // the window is StallDays days long: StallDays + 1 observations
        return Range(_hand, n - StallDays - 1) * 100 < StallPercent * total && Range(_collective, n - StallDays - 1) * 100 < StallPercent * total;
    }

    private static int Range(List<int> xs, int from)
    {
        int lo = int.MaxValue, hi = int.MinValue;
        for (int i = from; i < xs.Count; i++) { if (xs[i] < lo) lo = xs[i]; if (xs[i] > hi) hi = xs[i]; }
        return hi - lo;
    }
}
