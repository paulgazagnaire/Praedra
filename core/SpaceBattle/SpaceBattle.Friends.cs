namespace Praedra.Core.SpaceBattle;

/// <summary>Big friends pass over and under one another; they do not fly inside one another. rule: m7-space-battle §6.1 (order 184)</summary>
public sealed partial class SpaceBattle
{
    private const int InsideAheadTicks = 200, InsideStep = 5; // so far ahead a big ship looks whether its flight will lie inside that of a friend, and in such steps

    private readonly int[] _overSince; // two ships by number, the smaller one first: the tick since which their hulls lie over one another; 0 = they do not

    private ref int OverSince(SpaceShip a, SpaceShip b) => ref _overSince[Math.Min(a.Id, b.Id) * _ships.Length + Math.Max(a.Id, b.Id)];

    private static bool BigFriends(SpaceShip a, SpaceShip b) => a.Id != b.Id && a.Side == b.Side && !a.Class.Small && !b.Class.Small && !a.Gone && !b.Gone;

    private static bool LieOver(SpaceClass a, in Motion m, SpaceClass b, in Motion n)
    {
        long dx = m.Xmm - n.Xmm, dy = m.Ymm - n.Ymm, far = (a.LengthMm + a.WidthMm + b.LengthMm + b.WidthMm) / 2;
        return Math.Abs(dx) < far && Math.Abs(dy) < far && new Hulls(a, m.H, b, n.H).Air(dx, dy) < 0;
    }

    /// <summary>For how long two ships lie over one another now.</summary>
    private void NoteHulls()
    {
        foreach (var a in _ships)
            foreach (var b in _ships)
                if (a.Id < b.Id && !a.Class.Small && !b.Class.Small && a.Side == b.Side)
                {
                    ref int since = ref OverSince(a, b);
                    since = !BigFriends(a, b) || !LieOver(a.Class, a.M, b.Class, b.M) ? 0 : since == 0 ? Tick : since;
                }
    }

    /// <summary>What a big ship is told of a big friend: for so long the two lie over one another already. rule: m7-space-battle §6.1 (order 184)</summary>
    private Mover Abreast(SpaceShip s, SpaceOrder o, SpaceShip x, Mover m) =>
        !BigFriends(s, x) || x.Adrift || !GoesFirst(x, s) || Try184.NoMove && o.Kind is not (SpaceOrderKind.Attack or SpaceOrderKind.Escort) ? m
            : m.Abreast(OverSince(s, x) is > 0 and var since ? Math.Max(1, _done - since) : 0, o.Kind == SpaceOrderKind.Attack && x.Order is { Kind: SpaceOrderKind.Attack } a && a.Target == o.Target);

    private List<Mover> Friends(SpaceShip s, SpaceOrder o)
    {
        var friends = new List<Mover>();
        if (!s.Class.Small)
            foreach (var x in _ships)
                if (BigFriends(s, x) && !x.Adrift && (Try184.Both || GoesFirst(x, s))) friends.Add(AsSeenBy(s, x).Abreast(OverSince(s, x) is > 0 and var since ? Math.Max(1, _done - since) : 0, false));
        return friends;
    }

    /// <summary>Of two big friends the shorter makes way, and of two of a length the later one in the list.</summary>
    private static bool GoesFirst(SpaceShip x, SpaceShip s) => (x.Class.LengthMm, -x.Id).CompareTo((s.Class.LengthMm, -s.Id)) > 0;

    /// <summary>
    /// Somebody laid out a new flight since: with it this ship would fly inside a friend. The one that makes way looks for another flight: of two the shorter, and of two of a length the later one in the list.
    /// </summary>
    private bool WillLieInside(SpaceShip s)
    {
        s.InsideAt = Tick + LookTicks;
        if (Try184.NoLook || Slides(s)) return false;
        if (s.Class.Small || s.Plan is not { } p || s.Order == null || s.YieldsTo >= 0 || Try184.NoMove && s.Order is not { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort }) return false;
        foreach (var x in _ships)
        {
            if (!BigFriends(s, x) || x.Adrift || !GoesFirst(x, s)) continue;
            var o = AsSeenBy(s, x);
            int over = OverSince(s, x) is > 0 and var since ? _done - since : 0;
            for (int n = 0, k = _done - p.Start; n < InsideAheadTicks && k + n < p.Frames.Length; n += InsideStep)
            {
                over = LieOver(s.Class, n == 0 ? s.M : p.Frames[k + n - 1].M, x.Class, o.At(n)) ? over + InsideStep : 0;
                if (over <= Lookout.InsideTicks) continue;
                s.MeetsAt = _done + n; s.InsideAt = Tick + DodgeTicks;
                return true;
            }
        }
        return false;
    }
}

internal static class Try184
{
    [ThreadStatic] public static string? Tag, Why;
    static bool On(string n) => Environment.GetEnvironmentVariable(n) == "1";
    public static readonly bool NoLook = On("NOLOOK"), NoBear = On("NOBEAR"), NoDrift = On("NODRIFT"), NoMove = On("NOMOVE"), NoSlide = On("NOSLIDE"), Dbg = On("DBG"), Both = On("BOTH"), NoSecond = On("NOSECOND"), NoLater = On("NOLATER");
}
