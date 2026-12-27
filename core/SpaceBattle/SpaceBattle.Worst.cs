namespace Praedra.Core.SpaceBattle;

public sealed partial class SpaceShip
{
    /// <summary>What it and its squadrons took off the other side, shield and hull, as far as that side can know it: second by second, the last twenty. Thousandths of a point. rule: m7-space-battle §17.7</summary>
    internal readonly long[] HarmBy = new long[SpaceBattle.WorstSeconds + 1]; // and one more, the second that is about to begin
    internal int WasSeenBy; // in the tick before
}

// This part: which enemy does the most harm, for the mark on it. Nothing in the battle asks for it, so it changes no battle. rule: m7-space-battle §17.7 (the Admiral's order 209, 2026-12-27)
public sealed partial class SpaceBattle
{
    internal const int WorstSeconds = 20;       // "harm done in the last 20 s" (order 209)
    private const int WorstQuietSeconds = 10;   // whoever has hit nobody for so long does no harm any more, whatever it did before. DEFAULT
    private const long WorstLeastMilli = 100_000; // as long as all of them together have done less than 100 points in that time, their guns say it: a scratch by a small ship is no news. DEFAULT
    private const int WorstStaysTicks = 50;     // once they have done harm the mark stays where it is for five seconds at least. DEFAULT
    private const int WorstMorePercent = 150;   // and it goes to another one only when that one does, or could do, half as much again. DEFAULT
    private readonly int[] _worst = { -1, -1 }, _worstAt = new int[2];
    private readonly bool[] _worstMet = new bool[2]; // they have done it harm once: from then on a lull is no first sight, and ships that blink in the fog do not take the mark from each other
    private readonly long[] _worstHarm = new long[2]; // what the marked one has done in that time; 0 = it is marked for its guns

    /// <summary>The second to which this tick belongs, 1 to 10 the first, 11 to 20 the second; in a ring.</summary>
    private int HarmSecond(int before = 0) => ((Tick + SecondTicks - 1) / SecondTicks - before + WorstSeconds + 1) % (WorstSeconds + 1);

    /// <summary>
    /// Only what a good eye on the side that is hit can know: nothing by a shooter that it does not see, and what a squadron does counts for its ship only when it saw the squadron start there. rule: m7-space-battle §17.7, §14.13
    /// </summary>
    private void NoteHarm(SpaceShip by, int hurt, long harm)
    {
        if (!Seen(hurt, by)) return;
        var from = by.Squadron is not { } q ? by : q.Carrier >= 0 && (q.SeenOff & Bit(hurt)) != 0 ? _ships[q.Carrier] : null;
        if (from != null) from.HarmBy[HarmSecond()] += harm;
    }

    /// <summary>What it has done in the last twenty seconds; nothing when it has hit nobody in the last ten.</summary>
    private long HarmOf(SpaceShip x)
    {
        long late = 0, all = 0;
        for (int k = 0; k < WorstSeconds; k++) { long one = x.HarmBy[HarmSecond(k)]; all += one; if (k < WorstQuietSeconds) late += one; }
        return late > 0 ? all : 0;
    }

    /// <summary>
    /// Once a second, and until they have done harm also at once when an enemy comes into sight, for each side: of the enemies in sight the one that has done it the most harm in the last twenty seconds. Before they have done any to speak of, the
    /// big one whose guns could do the most to this side's ships; a small one gets no mark for its guns alone. rule: m7-space-battle §17.7
    /// </summary>
    private void FindWorst()
    {
        int came = 0;
        foreach (var s in _ships) { int now = s.Gone ? 0 : s.SeenBy & Bit(1 - s.Side); came |= now & ~s.WasSeenBy; s.WasSeenBy = now; }
        bool second = Tick % SecondTicks == 0;
        if (second) foreach (var s in _ships) s.HarmBy[HarmSecond(-1)] = 0; // the second that comes writes over the oldest one
        for (int side = 0; side < 2; side++)
        {
            if (!second && (_worstMet[side] || (came & Bit(side)) == 0)) continue;
            var seen = _ships.Where(x => x.Side != side && Seen(side, x)).ToList();
            bool shot = seen.Sum(HarmOf) >= WorstLeastMilli;
            _worstMet[side] |= shot;
            if (!shot) seen.RemoveAll(x => x.Class.Small);
            var own = _ships.Where(x => x.Side == side && !x.Gone).Select(x => x.Fighting).ToList();
            long Of(SpaceShip x) => shot ? HarmOf(x) : SpaceDamage.Threat(Data, x.Fighting, own);
            var best = seen.OrderByDescending(Of).ThenBy(x => x.Id).FirstOrDefault(x => Of(x) > 0);
            var was = seen.Find(x => x.Id == _worst[side]);
            bool stays = was != null && (best == was || Of(was) is > 0 and var had && (_worstMet[side] && Tick - _worstAt[side] < WorstStaysTicks || Of(best!) * 100 < had * WorstMorePercent));
            if (!stays) (_worst[side], _worstAt[side]) = (best?.Id ?? -1, Tick);
            _worstHarm[side] = shot && _worst[side] >= 0 ? HarmOf(_ships[_worst[side]]) : 0;
        }
    }

    /// <summary>The marked one as that side sees it in this tick: a mark on nobody is no mark.</summary>
    private (int Id, long Harm) WorstFor(int side) => _worst[side] is >= 0 and var id && Seen(side, _ships[id]) ? (id, _worstHarm[side]) : (-1, 0);
}
