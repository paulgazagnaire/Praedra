namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Big friends pass over and under one another; they do not fly inside one another. Every big ship lays out its flight so, and the one that makes way looks for another one when a friend has laid out
/// a new one meanwhile. It is no wall: nobody waits for it. rule: m7-space-battle §6.1 (order 184)
/// </summary>
public sealed partial class SpaceBattle
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int InsideAheadTicks = 200;    // so far ahead a big ship looks whether its flight will lie inside that of a friend: then it lays out another one
    private const int InsideStep = 5;            // in such steps

    private readonly bool _bigPairs;    // one side at least has two big ships, and the rule is on
    private readonly int[] _overSince; // two ships by number, the smaller one first: the tick since which their hulls lie over one another; 0 = they do not
    private readonly int[] _insideAt;  // the next tick each ship looks whether it will fly inside a friend

    private ref int OverSince(SpaceShip a, SpaceShip b) => ref _overSince[Math.Min(a.Id, b.Id) * _ships.Length + Math.Max(a.Id, b.Id)];
    /// <summary>For so many ticks two hulls lie over one another by now.</summary>
    private int OverFor(SpaceShip a, SpaceShip b) => OverSince(a, b) is > 0 and var since ? Math.Max(1, _done - since) : 0;

    private static bool BigFriends(SpaceShip a, SpaceShip b) => a.Id != b.Id && a.Side == b.Side && !a.Class.Small && !b.Class.Small && !a.Gone && !b.Gone;

    /// <summary>Of two big friends the shorter makes way, and of two of a length the later one in the list.</summary>
    private static bool GoesFirst(SpaceShip x, SpaceShip s) => (x.Class.LengthMm, -x.Id).CompareTo((s.Class.LengthMm, -s.Id)) > 0;

    private static bool LieOver(SpaceClass a, in Motion m, SpaceClass b, in Motion n)
    {
        long dx = m.Xmm - n.Xmm, dy = m.Ymm - n.Ymm, far = (a.LengthMm + a.WidthMm + b.LengthMm + b.WidthMm) / 2;
        return Math.Abs(dx) < far && Math.Abs(dy) < far && new Hulls(a, m.H, b, n.H).Air(dx, dy) < 0;
    }

    private void NoteHulls()
    {
        if (!_bigPairs) return;
        foreach (var a in _ships)
            foreach (var b in _ships)
                if (a.Id < b.Id && a.Side == b.Side && !a.Class.Small && !b.Class.Small)
                {
                    ref int since = ref OverSince(a, b);
                    since = !BigFriends(a, b) || !LieOver(a.Class, a.M, b.Class, b.M) ? 0 : since == 0 ? Tick : since;
                }
    }

    /// <summary>All its big friends as the planner of a big ship sees them, those that make way for it too: whoever lays out a flight now does it so that nobody has to.</summary>
    private List<Mover> FriendsOf(SpaceShip s)
    {
        var friends = new List<Mover>();
        if (!_bigPairs || s.Class.Small) return friends;
        foreach (var x in _ships)
            if (BigFriends(s, x) && !x.Adrift)
                friends.Add(AsSeenBy(s, x).Beside(OverFor(s, x), GoesFirst(x, s)));
        return friends;
    }

    /// <summary>With the flights as they are now this ship would fly inside a friend that goes first: it looks for another flight.</summary>
    private bool WillLieInside(SpaceShip s)
    {
        if (!_bigPairs || s.Class.Small) return false;
        _insideAt[s.Id] = Tick + LookTicks;
        if (s.Plan is not { } p || s.Order == null || s.YieldsTo >= 0) return false;
        foreach (var x in _ships)
        {
            if (!BigFriends(s, x) || x.Adrift || !GoesFirst(x, s)) continue;
            var flies = AsSeenBy(s, x);
            int over = OverFor(s, x), most = 0;
            if (over > 0 && Data.Params.StepAsidePercent > 0) (over, most) = (1, Lookout.StepAsideTicks); // it is coming apart from it: whoever asks it again every few seconds only keeps it from getting under way
            for (int n = 0, k = _done - p.Start; n < InsideAheadTicks && k + n < p.Frames.Length; n += InsideStep)
            {
                var (at, other) = (n == 0 ? s.M : p.Frames[k + n - 1].M, flies.At(n));
                over = LieOver(s.Class, at, x.Class, other) ? over + InsideStep : 0;
                if (over == 0) most = 0; else if (most == 0) most = Lookout.MostInside(s.Class, at, x.Class, other, Data.Params.InsideTicks);
                if (over <= most) continue;
                s.MeetsAt = _done + n; _insideAt[s.Id] = Tick + DodgeTicks;
                return true;
            }
        }
        return false;
    }

    private void AddFriends(ref StateMark h)
    {
        if (_bigPairs) foreach (var ticks in new[] { _overSince, _insideAt }) foreach (int at in ticks) h.Add(at);
    }
}
