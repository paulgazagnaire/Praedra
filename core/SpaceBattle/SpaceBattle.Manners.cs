namespace Praedra.Core.SpaceBattle;

public sealed partial class SpaceShip
{
    internal AttackManner Habit;  // how it was told to attack last: what it takes on by itself afterwards it attacks the same way. rule: m7-space-battle §23.5
    internal int KeptOff;         // keeping away: the distance below which it backs off, as its way was laid out for. rule: m7-space-battle §23.2
    internal int EyesUntil;       // keeping away: until then it counts on a friend who saw its target just now. rule: m7-space-battle §23.2
    internal int RoundOff, RoundSince; // from behind: the nearest to the stern that it has come, degrees off it, and since when it has got no nearer. rule: m7-space-battle §23.4
}

// Three manners of attack: close, as always; from as far off as its guns reach; and from behind. rule: m7-space-battle §23
public sealed partial class SpaceBattle
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §23
    private const int KeepAtPercent = 94, GiveWayPercent = 86; // of the reach of its longest gun: it goes on to the one and backs away below the other
    private const int OutOfReachPercent = 105, LeadsAwayPercent = 27; // of the reach of another enemy: out of it and a little more; so much nearer to the target than the ship, for each 100 beside its way, backing away still leads away from that one (75 degrees off the nose)
    private const int InSightPercent = 92;                     // of its own sight: no further off when nobody else sees the target
    private const int BehindDegrees = 45, NotBehindDegrees = 75; // off the stern of its target: so near to it the ship goes in, and so far off it has to go round again
    private const int NearerDegrees = 10, RimPercent = 120;     // it gets on when it has come so much nearer to the stern, or is still so much further off than it goes round
    private const long LongSpareMm = 300_000, LongBackMm = 50_000; // round a very long target: so much further off than the space the two keep it goes on, and backs away
    private const int RimOfFieldPercent = 60;                  // it goes round no further off than this share of the field's radius

    /// <summary>The class of a ship as its helm takes it for this attack: with the ranges that its manner asks for; null = its own. rule: m7-space-battle §22.6, §23.2</summary>
    private SpaceClass? HelmOf(SpaceShip s, SpaceOrder o) => o.Kind == SpaceOrderKind.Move ? AtPace(s, o, o == s.Order ? s.Leg : 0) : o.Kind != SpaceOrderKind.Attack ? null : o.Hunts ? WithTheSlowest(s, o) : o.Manner switch
    {
        AttackManner.Hold => ToHold(s, _ships[o.Target]),
        AttackManner.KeepAway when !AttackFlights.Hounds(s.Class, _ships[o.Target].Class) => FarOff(s, _ships[o.Target]),
        _ => AtLong(s, _ships[o.Target]),
    };

    /// <summary>
    /// A bow-on ship goes on to 90% of good range and backs away below 55%, counted from middle to middle. Round a very long target that would lie inside the space the two keep: so it goes no
    /// nearer than that space and a little more. Null = the target is not that long. rule: m7-space-battle §10.3
    /// </summary>
    private SpaceClass? AtLong(SpaceShip s, SpaceShip t)
    {
        long clear = Clear(s, t);
        if (clear <= _apart || AttackFlights.Hounds(s.Class, t.Class)) return null;
        var c = s.Class;
        if (c.SideOn) return _attacks.PassMm(c) >= clear + LongSpareMm ? null : c with { GoodRangeMm = (int)((clear + LongSpareMm) * 100 / Data.Params.PassPercent) };
        long near = c.PressTo100(Data.Params) / 100, back = c.BackOff100(Data.Params) / 100;
        return near >= clear + LongSpareMm && back >= clear ? null : Ranged(c, Math.Max(near, clear + LongSpareMm), Math.Max(back, clear + LongBackMm));
    }

    /// <summary>At the end of its reach; but when nobody else of its side sees the target it stays near enough to see it itself: guns reach further than eyes. rule: m7-space-battle §23.2</summary>
    private SpaceClass FarOff(SpaceShip s, SpaceShip t)
    {
        long reach = s.Class.LongReachMm, near = reach * KeepAtPercent / 100, band = reach * (KeepAtPercent - GiveWayPercent) / 100;
        long eyes = Data.Params.Fog && !(s.Order?.Target == t.Id && Tick < s.EyesUntil) && !SeenByAnother(s, t) ? s.Class.SightMm * (long)InSightPercent / 100 : long.MaxValue; near = Math.Min(near, eyes);
        if (Data.Params.KeepsFromAll) near = Math.Max(near, Math.Min(ClearOfOthers(s, t, near - band) + band, eyes));
        return Ranged(s.Class, near, near - band);
    }

    /// <summary>
    /// So far off its target, on the line on which it stands from it, a ship that keeps away is out of the reach of the other big enemies too, of all whose guns reach less far than its own; the
    /// distance that was asked about when it is so there already. It follows from where the enemies are, not from how near the ship is just now, or it would swing in and out. Not from one that lies
    /// beside that place or behind it: backing away does not lead out of its reach, or only past it. rule: m7-space-battle §23.2
    /// </summary>
    private long ClearOfOthers(SpaceShip s, SpaceShip t, long off)
    {
        long dx = s.M.Xmm - t.M.Xmm, dy = s.M.Ymm - t.M.Ymm, length = Math.Max(1, SpaceMath.Length(dx, dy)), reach = s.Class.LongReachMm;
        for (bool further = true; further;)
        {
            further = false;
            foreach (var e in _ships)
            {
                if (e.Side == s.Side || e.Id == t.Id || e.Gone || e.Adrift || e.Class.Small || e.Class.LongReachMm <= e.Class.CiwsReachMm || !Remembered(s.Side, e)) continue;
                long keep = e.Class.LongReachMm * (long)OutOfReachPercent / 100; if (keep > reach) continue;
                var at = WhereNow(s.Side, e); long wx = at.Xmm - t.M.Xmm, wy = at.Ymm - t.M.Ymm, along = (wx * dx + wy * dy) / length, across = Math.Abs(wx * dy - wy * dx) / length;
                if (across >= keep || (off - along) * 100 < across * LeadsAwayPercent || along > off) continue;
                long clear = along + SpaceMath.Root(keep * keep - across * across);
                if (clear > off) { off = clear; further = true; }
            }
        }
        return off;
    }

    private bool SeenByAnother(SpaceShip s, SpaceShip t)
    {
        foreach (var f in _units) if (f.Id != s.Id && f.Side == s.Side && f.Out && (Data.Params.KeepsFromAll || f.Squadron == null) && Sight.Sees(ToSee(t, Sight.From(f.Class, f.M.Xmm, f.M.Ymm)), t.Class, t.M)) return true;
        return false;
    }

    /// <summary>Who sees the target changes all the time, and with it the distance it keeps; so does the way in which the hull of a held ship lies.</summary>
    private void KeepRange(SpaceShip s)
    {
        if (s.Order is not { Manner: AttackManner.KeepAway or AttackManner.Hold } o) return;
        if (Data.Params.KeepsFromAll && o.Manner == AttackManner.KeepAway && SeenByAnother(s, _ships[o.Target])) s.EyesUntil = Tick + EyesLastTicks;
        s.Helm = HelmOf(s, o);
    }

    private const int EyesLastTicks = 100; // a squadron that circles sees its target now and then: the ship does not go to and fro with it. rule: m7-space-battle §23.2

    private const long OtherRangeMm = 300_000; // it lays its way out anew when the distance to keep has changed by so much since it did

    /// <summary>Somebody else has come too near, or is gone again: the way it flies was laid out for another distance. rule: m7-space-battle §23.2</summary>
    private bool OtherRange(SpaceShip s)
    {
        if (!Data.Params.KeepsFromAll || s.Order?.Manner != AttackManner.KeepAway) return false;
        if (Math.Abs(s.Flies.BackOffMm - s.KeptOff) <= OtherRangeMm) return false;
        s.KeptOff = s.Flies.BackOffMm; return true;
    }

    /// <summary>
    /// The place that a ship which attacks from behind flies to. Not behind its target yet: round it, outside the reach of its guns, to its stern. Behind it: a small ship and one that
    /// fights with its flank stay there on the move; null for a bow-on ship, which turns its nose on it and presses on from there as in every attack, and for everybody who does not get
    /// any nearer to it. rule: m7-space-battle §23.3, §23.4
    /// </summary>
    private Post? PostBehind(SpaceShip s, SpaceOrder o)
    {
        if (o.Kind != SpaceOrderKind.Attack || o.Manner != AttackManner.FromBehind) return null;
        var t = _ships[o.Target];
        bool mine = o == s.Order, goesRound = mine && s.Attack.Post.Kind == PostKind.Waiting;
        var (nth, of) = Behind(s, t);
        if (OffStern(s, t) > (goesRound ? BehindDegrees : NotBehindDegrees))
            return mine && _done - s.RoundSince >= Data.Params.BehindTicks ? null : Hounder.Round(s.Class, Data.Params, t.Class, SpaceMath.Wrap((long)t.M.H + SpaceMath.HalfTurn), nth, Scene.RadiusMm * RimOfFieldPercent / 100);
        if (AttackFlights.Hounds(s.Class, t.Class)) return SternOf(s, t);
        return s.Class.SideOn ? _attacks.Stern(s.Class, t.Class, nth, of) with { FarMm = Math.Max(_attacks.PassMm(s.Class), Clear(s, t) + LongSpareMm) } : null;
    }

    /// <summary>So many degrees off straight astern of the target.</summary>
    private static int OffStern(SpaceShip s, SpaceShip t) => Math.Abs(SpaceMath.Delta(SpaceMath.Wrap((long)t.M.H + SpaceMath.HalfTurn), SpaceMath.Direction(s.M.Xmm - t.M.Xmm, s.M.Ymm - t.M.Ymm))) / SpaceMath.Degree;

    /// <summary>The how manieth of how many ships of its side it is that go for the stern of the same target.</summary>
    private (int Nth, int Of) Behind(SpaceShip s, SpaceShip t)
    {
        int nth = 0, of = 1;
        foreach (var f in _ships)
        {
            if (f.Id == s.Id || f.Side != s.Side || f.Gone || f.Adrift || f.Order is not { Kind: SpaceOrderKind.Attack, Manner: AttackManner.FromBehind } o || o.Target != t.Id) continue;
            of++;
            if (f.Id < s.Id) nth++;
        }
        return (nth, of);
    }

    /// <summary>True when the attack is flown to a place behind the target, or the place has changed its kind. rule: m7-space-battle §23.3</summary>
    private bool ThinkBehind(SpaceShip s, SpaceShip t)
    {
        if (s.Order!.Manner != AttackManner.FromBehind) return false;
        int off = OffStern(s, t);
        // one that has given up going round stays in and fights: that it glides nearer to the stern while it fires does not send it out again. rule: m7-space-battle §10.11
        if (s.Attack.Post.Kind is PostKind.Waiting or PostKind.Astern && off <= s.RoundOff - NearerDegrees) { s.RoundOff = off; s.RoundSince = _done; }
        else if (s.Attack.Post is { Kind: PostKind.Waiting } way && Apart(s.M, t.M) * 100 > way.FarMm * RimPercent) s.RoundSince = _done;
        var post = PostBehind(s, s.Order);
        if (post == null && s.Attack.Post.Kind is not (PostKind.Waiting or PostKind.Astern)) return false;
        s.LookAt = Tick + ThinkTicks;
        if (post is { } p && p.Kind == s.Attack.Post.Kind) KeepPost(s, t, p, null); else MakePlan(s, PlanReason.Target);
        return true;
    }

    /// <summary>What a ship takes on by itself it attacks as it was told to attack last. rule: m7-space-battle §23.5</summary>
    private SpaceOrder AsBefore(SpaceShip s, int target) => SpaceOrder.Attack(s.Id, target, s.Habit == AttackManner.Hold && !HoldsUnasked(s, _ships[target]) ? AttackManner.Close : s.Habit);

    /// <summary>
    /// By itself it takes only a ship into its beam that it can keep at arm's length, or one that is leaving, and only with the shield for it. Dragging a strong one in is worse than no beam: an Edict that was told to
    /// hold a Rake went on to the Barricade, whose bow has more guns than its own. Without arm's length (`BeamArmM` 0) as before. rule: m7-space-battle §22.3, §23.5
    /// </summary>
    private bool HoldsUnasked(SpaceShip s, SpaceShip t) => CannotHold(s, t) == null && (Data.Params.BeamArmM == 0 || HasPower(s) && (t.Leaving || Arm(s.Class, t.Class, Data.Params) > 0));
}
