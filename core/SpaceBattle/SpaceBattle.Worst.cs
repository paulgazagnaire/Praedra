namespace Praedra.Core.SpaceBattle;

public sealed partial class SpaceShip
{
    /// <summary>What it and its squadrons took off the other side, shield and hull, second by second: the last twenty seconds. Thousandths of a point. rule: m7-space-battle §17.7</summary>
    internal readonly long[] HarmBy = new long[SpaceBattle.WorstSeconds + 1]; // and one more, the second that is about to begin
}

// This part: which enemy does the most harm, for the mark on it. Nothing in the battle asks for it, so it changes no battle. rule: m7-space-battle §17.7 (the Admiral's order 209, 2026-12-27)
public sealed partial class SpaceBattle
{
    internal const int WorstSeconds = 20;       // "harm done in the last 20 s" (order 209)
    private const long WorstLeastMilli = 100_000; // as long as all of them together have done less than 100 points in that time, their guns say it: a scratch by a small ship is no news. DEFAULT
    private const int WorstStaysTicks = 50;     // the mark stays where it is for five seconds at least. DEFAULT
    private const int WorstMorePercent = 150;   // after that it goes to another one only when that one does half as much again. DEFAULT
    private readonly int[] _worst = { -1, -1 }, _worstAt = new int[2];
    private readonly long[] _worstHarm = new long[2]; // what the marked one has done in that time; 0 = it is marked for its guns

    /// <summary>What a squadron does counts for the ship it flies from.</summary>
    private void NoteHarm(SpaceShip by, long harm)
    {
        var from = by.Squadron is { } q ? q.Carrier >= 0 ? _ships[q.Carrier] : null : by;
        if (from != null) from.HarmBy[Tick / SecondTicks % (WorstSeconds + 1)] += harm;
    }

    /// <summary>
    /// Once a second, for each side: of the enemies in sight the one that has done it the most harm in the last twenty seconds. Before they have done any to speak of, the big one whose guns could do the most
    /// to this side's ships; a small one gets no mark for its guns alone. Only what everybody can see: who shoots at whom, and what a class carries. rule: m7-space-battle §17.7
    /// </summary>
    private void FindWorst()
    {
        if (Tick % SecondTicks != 0) return;
        int next = (Tick / SecondTicks + 1) % (WorstSeconds + 1); // the second that comes writes over the oldest one
        foreach (var s in _ships) s.HarmBy[next] = 0;
        for (int side = 0; side < 2; side++)
        {
            var seen = _ships.Where(x => x.Side != side && Seen(side, x)).ToList();
            bool shot = seen.Sum(x => x.HarmBy.Sum()) >= WorstLeastMilli;
            if (!shot) seen.RemoveAll(x => x.Class.Small);
            var own = _ships.Where(x => x.Side == side && !x.Gone).Select(x => x.Fighting).ToList();
            long Of(SpaceShip x) => shot ? x.HarmBy.Sum() : SpaceDamage.Threat(Data, x.Fighting, own);
            var best = seen.OrderByDescending(Of).ThenBy(x => x.Id).FirstOrDefault(x => Of(x) > 0);
            int was = _worst[side];
            bool stays = best?.Id == was || best != null && seen.Exists(x => x.Id == was) && (Tick - _worstAt[side] < WorstStaysTicks || Of(best) * 100 < Of(_ships[was]) * WorstMorePercent);
            if (!stays) (_worst[side], _worstAt[side]) = (best?.Id ?? -1, Tick);
            _worstHarm[side] = shot && _worst[side] >= 0 ? _ships[_worst[side]].HarmBy.Sum() : 0;
        }
    }
}
