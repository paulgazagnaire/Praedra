namespace Praedra.Core.SpaceBattle;

/// <summary>
/// How a ship goes about an attack. Close: to good range, as always. KeepAway: at the end of its reach, and it gives way. FromBehind: to the stern of its target, out of the reach of its
/// strong side. Hold: near enough for its hold beam, which it uses. rule: m7-space-battle §22, §23
/// </summary>
public enum AttackManner { Close, KeepAway, FromBehind, Hold }

public enum BeamStep { Reaches, Holds, Lost }

/// <summary>Why a hold beam does not hold: too far off, a rock in between, its target out of sight, one of the two gone, its projector broken, the ship was told something else, or its own shield is down. rule: m7-space-battle §22.2, §22.5</summary>
public enum BeamBlock { None, Reach, Rock, Unseen, Gone, Broken, Order, Shield }

/// <summary>A hold beam. Power: 0 to 1000 while it takes hold of Target, at 1000 it holds. Why: the ship has the order to hold somebody, and this is in the way yet. rule: m7-space-battle §22</summary>
public sealed record BeamView(int Target, int Power, BeamBlock Why)
{
    public bool Holds => Power >= SpaceBattle.FullPower;
}

/// <summary>What an order to hold would do: the ticks in which its target is in the beam's reach and in which it is held; -1 = not on the way shown, and Why. rule: m7-space-battle §22.7</summary>
public sealed record HoldPreview(int InReachAt, int HeldAt, BeamBlock Why);

public sealed partial class SpaceShip
{
    internal int Hid, SpringsTo = -1, SurpriseTo = -1; // so long it has lain hidden; its first shot until then is a surprise; and all its shots until then
    internal int BeamTarget = -1, BeamTicks; // its hold beam is on this ship, so long already
    /// <summary>The ship whose beam holds it, -1 = none. rule: m7-space-battle §22.3</summary>
    public int CaughtBy { get; internal set; } = -1;
    internal bool Caught => CaughtBy >= 0;
    /// <summary>It cannot fly where it wants: its engines are out, or a beam holds it.</summary>
    internal bool Adrift => EnginesOut || Caught;
    internal SpaceClass? Helm;               // its class with the ranges that the manner of its attack asks for; null = its own
    internal SpaceClass Flies => Helm ?? Class;
}

// The hold beam: a ship that stops another one, and pulls it nearer. rule: m7-space-battle §22
public sealed partial class SpaceBattle
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §22.6
    private const int HoldAtPercent = 75;    // it goes so near to its target, of the reach of its beam
    private const int HoldBackPercent = 80;  // and backs away only when it is nearer than this share of the distance to which it drags
    private const int LeastApartPercent = 120; // and than this share of the clear space
    private const int ArmPercent = 95;       // at arm's length: no further off than this share of its reach
    private const long BandMm = 200_000;     // between going on and backing away there is this much at least
    private const int HoldLookStep = 5;      // the preview looks at the way this often

    private bool HasBeams => _ships.Any(s => s.Class.HasBeam);

    private static bool BeamWorks(SpaceShip s) => !s.Gone && s.Class.HasBeam && s.Hits(SpaceSystem.HoldBeam) < SpaceDamage.Broken;
    private static SpaceOrder? Holding(SpaceShip s) => s.Order is { Kind: SpaceOrderKind.Attack, Manner: AttackManner.Hold } o ? o : null;

    /// <summary>The beam draws on the shield: it takes hold with so much of it, and lets go when it is gone. rule: m7-space-battle §22.2, §22.5</summary>
    private bool HasPower(SpaceShip s) => Data.Params.BeamShieldPercent == 0 || s.Class.ShieldMilli == 0 || s.Shield > 0 && s.Shield * 100 >= SpaceDamage.ShieldCap(s.Class, s.Hull) * Data.Params.BeamShieldPercent;

    /// <summary>Why this ship can never hold that one, or null. rule: m7-space-battle §22.1</summary>
    private string? CannotHold(SpaceShip s, SpaceShip t) => !s.Class.HasBeam ? "nobeam" : !BeamWorks(s) ? "broken" : t.Side != s.Side && TooBig(s, t) ? "size" : null;

    private bool TooBig(SpaceShip s, SpaceShip t) => t.Class.LengthMm * 100L >= (long)s.Class.LengthMm * Data.Params.BeamSizePercent;

    /// <summary>What keeps a beam between these two from holding: hull line to hull line for the reach, middle to middle for the rocks. Gas does not stop it. rule: m7-space-battle §22.2</summary>
    private BeamBlock Between(SpaceClass c, in Motion m, SpaceClass d, in Motion n, int percent = 100) => Gap(c, m, d, n) > Data.Params.BeamReachM * 10L * percent ? BeamBlock.Reach
        : !Routes.Clear(m.Xmm, m.Ymm, n.Xmm, n.Ymm, Scene.RockCircles) ? BeamBlock.Rock : BeamBlock.None;

    /// <summary>Every beam reaches, holds or lets go; then who is held, and who is free again. rule: m7-space-battle §22.2, §22.5, §Tick order</summary>
    private void Beams()
    {
        if (!HasBeams) return;
        int whole = Data.Params.BeamHoldTicks;
        foreach (var s in _ships)
        {
            if (!s.Class.HasBeam) continue;
            if (s.BeamTarget >= 0)
            {
                var t = _ships[s.BeamTarget];
                bool holds = s.BeamTicks >= whole;
                var why = s.Gone || t.Gone ? BeamBlock.Gone : !BeamWorks(s) ? BeamBlock.Broken : Wants(s) != t.Id ? BeamBlock.Order : s.Shield <= 0 && !HasPower(s) ? BeamBlock.Shield : Between(s.Class, s.M, t.Class, t.M, holds ? Data.Params.BeamLetsGoPercent : 100);
                if (why != BeamBlock.None) { Tell(new BeamChanged(Tick, s.Id, t.Id, BeamStep.Lost, why), AllSides); s.BeamTarget = -1; s.BeamTicks = 0; }
                else if (!holds && ++s.BeamTicks == whole) Tell(new BeamChanged(Tick, s.Id, t.Id, BeamStep.Holds, BeamBlock.None), AllSides);
            }
            if (s.BeamTarget < 0 && !s.Gone && Wants(s) is >= 0 and var to && Blocks(s, to) == BeamBlock.None)
            {
                s.BeamTarget = to; s.BeamTicks = 1;
                Tell(new BeamChanged(Tick, s.Id, to, BeamStep.Reaches, BeamBlock.None), AllSides);
            }
        }
        foreach (var t in _ships)
        {
            int by = Array.FindIndex(_ships, s => s.BeamTarget == t.Id && s.BeamTicks >= whole);
            bool was = t.Caught;
            t.CaughtBy = by;
            if (was != t.Caught && !t.Gone) { if (was) Release(t); else Catch(t); }
        }
    }

    public int Surprises { get; private set; }
    public bool[] TrialNoBeam { get; } = new bool[2];

    /// <summary>Whom its beam is for: the one it was told to hold; else a second one beside the one its guns are on, the dearest that it can hold at arm's length, and it keeps to that one. -1 = nobody.</summary>
    private int Wants(SpaceShip s)
    {
        if (Holding(s) is { } o) return o.Target;
        if (!Data.Params.BeamSecond || TrialNoBeam[s.Side] || !BeamWorks(s) || s.Behaviour == SpaceBehaviour.Passive) return -1;
        int on = s.Order is { Kind: SpaceOrderKind.Attack } a ? a.Target : -1;
        bool Good(SpaceShip t) => t.Side != s.Side && !t.Gone && t.Id != on && !t.Class.Small && !TooBig(s, t) && Arm(s.Class, t.Class, Data.Params) > 0;
        if (s.BeamTarget >= 0 && Good(_ships[s.BeamTarget])) return s.BeamTarget;
        int best = -1;
        foreach (var t in _ships)
            if (Good(t) && !t.Caught && !Array.Exists(_ships, x => x.Id != s.Id && x.BeamTarget == t.Id) && Blocks(s, t.Id) == BeamBlock.None && (best < 0 || t.Class.Cost > _ships[best].Class.Cost)) best = t.Id;
        return best;
    }

    private BeamBlock Blocks(SpaceShip s, SpaceOrder o) => Blocks(s, o.Target);
    private BeamBlock Blocks(SpaceShip s, int target) => !BeamWorks(s) ? BeamBlock.Broken : _ships[target] is var t && t.Gone ? BeamBlock.Gone : !Seen(s.Side, t) ? BeamBlock.Unseen : !HasPower(s) ? BeamBlock.Shield : Between(s.Class, s.M, t.Class, t.M);

    /// <summary>A held ship keeps its order, but flies nothing. rule: m7-space-battle §22.3</summary>
    private static void Catch(SpaceShip t)
    {
        t.Plan = t.Waits = null; t.Search = null; t.WaitsFor = null; t.B = Burners.Dark;
        t.RetryAt = t.YieldsTo = t.ShutBy = t.NoWaySince = -1;
    }

    /// <summary>Free again: it goes on with its order. A count goes on at the edge only; dragged off it, the ship has to go back there and begin anew. rule: m7-space-battle §22.4</summary>
    private void Release(SpaceShip t)
    {
        if (t.JumpAt >= 0 && !AtEdge(t.M)) t.JumpAt = -1;
        if (t.Order != null) MakePlan(t, PlanReason.Blocked);
    }

    /// <summary>A ship without engines that nothing holds: it cannot brake. rule: m7-space-battle §4.8, §22.3</summary>
    private static bool Drifts(SpaceShip s) => s.EnginesOut && !s.Caught;

    /// <summary>
    /// One tick of a held ship: its way changes by no more than its own brakes could do, to a stop, or to a slow drag towards the ship that holds it while that is far enough off.
    /// Its nose is its own. rule: m7-space-battle §22.3
    /// </summary>
    private Motion Dragged(SpaceShip s)
    {
        var m = s.M;
        var by = _ships[s.CaughtBy];
        long wx = 0, wy = 0, dx = by.M.Xmm - m.Xmm, dy = by.M.Ymm - m.Ymm, d = SpaceMath.Length(dx, dy), drag = Data.Params.BeamDragMps * 100_000L;
        long gap = Gap(by.Class, by.M, s.Class, m), arm = Arm(by.Class, s.Class, Data.Params);
        if (d > 0 && gap > (arm > 0 ? arm : Data.Params.BeamDragToM * 1000L)) { wx = dx * drag / d; wy = dy * drag / d; }
        else if (d > 0 && gap < arm - BandMm) { wx = -dx * drag / d; wy = -dy * drag / d; }
        long ax = wx - m.VX, ay = wy - m.VY, a = SpaceMath.Length(ax, ay), push = s.Class.Push;
        if (a > push) { ax = ax * push / a; ay = ay * push / a; }
        m.VX += ax; m.VY += ay; m.X += m.VX; m.Y += m.VY;
        Nose(s, ref m);
        return m;
    }

    /// <summary>
    /// How far off a ship holds that one, hull line to hull line, when it is one whose guns do not reach as far as the beam and its own: just out of their reach. 0 = it does not. rule: m7-space-battle §22.3
    /// </summary>
    public static long Arm(SpaceClass c, SpaceClass t, SpaceParams p)
    {
        long arm = t.LongReachMm + p.BeamArmM * 1000L;
        return p.BeamArmM > 0 && arm * 100 <= p.BeamReachM * 1000L * ArmPercent && arm <= c.LongReachMm ? arm : 0;
    }

    /// <summary>A beam shines: who holds and who is held are seen wherever they are, even in gas. rule: m7-space-battle §22.4</summary>
    private static bool InBeam(SpaceShip s) => s.BeamTicks > 0 || s.Caught;

    private BeamView? BeamOf(SpaceShip s, bool own) => !s.Class.HasBeam || !own && s.BeamTicks == 0 ? null
        : new BeamView(s.BeamTarget, s.BeamTicks * FullPower / Data.Params.BeamHoldTicks, own && s.BeamTicks == 0 && Holding(s) is { } o ? Blocks(s, o) : BeamBlock.None);

    /// <summary>Flies the way shown ahead: when is the target in reach, as far as this side can tell where that one goes. rule: m7-space-battle §22.7</summary>
    private HoldPreview HoldShown(SpaceShip s, SpaceShip t, Plan? way)
    {
        var real = _ships[s.Id];
        int left = Data.Params.BeamHoldTicks - 1;
        if (real.BeamTarget == t.Id) return new HoldPreview(_done, _done + Math.Max(0, left + 1 - real.BeamTicks), BeamBlock.None);
        if (!HasPower(real)) return new HoldPreview(-1, -1, BeamBlock.Shield);
        var now = Between(s.Class, s.M, t.Class, t.M);
        if (now == BeamBlock.None) return new HoldPreview(_done + 1, _done + 1 + left, now);
        var goes = AsSeenBy(s, t);
        for (int k = way == null ? 0 : Math.Max(0, _done - way.Start); way != null && k < way.Frames.Length; k += HoldLookStep)
            if (Between(s.Class, way.Frames[k].M, t.Class, goes.At(way.Start + k + 1 - _done)) == BeamBlock.None) return new HoldPreview(way.Start + k + 1, way.Start + k + 1 + left, BeamBlock.None);
        return new HoldPreview(-1, -1, now);
    }

    /// <summary>Goes on to the one distance, middle to middle, and backs away below the other. A place it flies to round a rock is at the first one.</summary>
    private SpaceClass Ranged(SpaceClass c, long near, long back) => c with { GoodRangeMm = (int)(near * 100 / Data.Params.HoldPercent), PressToMm = (int)near, BackOffMm = (int)back };

    /// <summary>Its class with the ranges of a ship that holds another one. rule: m7-space-battle §22.6</summary>
    private SpaceClass ToHold(SpaceShip s, SpaceShip t)
    {
        var (c, p) = (s.Class, Data.Params);
        // near enough for the beam wherever on the hull of the target it ends, but no further off than its guns like it, and no nearer than it drags: the hulls count as they lie now
        long nose = c.LengthMm / 2, both = Math.Max(nose, Apart(s.M, t.M) - Gap(c, s.M, t.Class, t.M)), near = Math.Max(Math.Min(c.PressTo100(p) / 100, p.BeamReachM * 10L * HoldAtPercent + nose), p.BeamDragToM * 1000L + both);
        if (Arm(c, t.Class, p) is > 0 and var arm) return Ranged(c, arm + both, arm + both - BandMm);
        long back = Math.Min(near - BandMm, Math.Max(_apart * LeastApartPercent / 100, p.BeamDragToM * 10L * HoldBackPercent + both));
        return Ranged(c, near, back);
    }
}
