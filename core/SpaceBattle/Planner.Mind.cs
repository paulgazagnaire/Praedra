namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The flight an attacking ship is on, from its frame <paramref name="From"/> on, laid out for a place of this kind. <paramref name="Turned"/>: it has turned about a short while ago.
/// rule: m7-space-battle §10.12
/// </summary>
internal sealed record Begun(Plan Plan, int From, PostKind Kind, bool Turned, bool OnItsWay);

/// <summary>A ship that attacks does not change its mind: a flight that has begun is flown. rule: m7-space-battle §10.12</summary>
internal sealed partial class Planner
{
    public const int MindTicks = 100;          // the nose is compared so far ahead: what a player sees of a new way at once
    private const int AboutDegrees = 45;       // the nose is so far elsewhere by then: the ship turns about
    private const int EndsAboutDegrees = 100;  // or so far at the end of a way to a place: it goes to another side of its target
    private const int SoonerShellTicks = 50;   // clearly better: the first shell so much sooner
    private const int SoonerPercent = 10;      // and by a tenth, while it has not fired yet: more fire later on is no reason then
    private const int MoreShellsPercent = 125; // or a quarter more fire
    private const int NextTicks = 200;         // in the next 20 s
    private const int DeepPercent = 82;        // of the longest reach of its target: who waits and is nearer than that goes out by the way it has begun

    /// <summary>
    /// Another way than the one it is on, and not clearly better: the first shell 5 s sooner, or a quarter more fire in the next 20 s, with the turn that is already made counted for
    /// the way it is on. One that waits out of reach for a shield to fall (§19.6) flies there and back all the time: it is only held to its way out. rule: m7-space-battle §10.12
    /// </summary>
    private bool ForLittle(Search s, Frame[]? before, bool astern, bool toPlace)
    {
        if (s.Q.Begun is not { } on || on.Kind != s.Attack.Post.Kind) return false;
        bool about = TurnsAbout(on, before, astern, toPlace);
        if (!about && on.Kind != PostKind.Waiting) return false;
        if (on.Kind == PostKind.Astern && on.Plan.Frames.Length < EscortTicks(s.Attack)) return false; // something cuts it short: it is flown only until a whole way round turns up. rule: §8 (Escort)
        int lead = before?.Length ?? 0;
        Motion Now(int k) => k < lead ? before![k].M : _frames[Math.Min(k - lead, _frames.Count - 1)].M;
        if (on.Kind == PostKind.Waiting) return s.Kept = lead + _frames.Count > 0 && KeepsOut(s, on, Now, lead + _frames.Count, about);
        s.Kept = true;
        // the engines are bare only from astern: that one follows every turn of its target; and a small ship that chases its prey turns as often as the prey does
        bool leaves = s.Target != null && (on.Kind == PostKind.Astern || Leaves(s.Q.Class, on.Plan, on.From, s.Target));
        if (on.Turned && !(leaves && on.Kind == PostKind.Closing)) return true;
        if (leaves) { s.Kept = false; return false; }
        if (s.Target == null) return lead + _frames.Count + SoonerShellTicks > on.Plan.Frames.Length - on.From; // to where it saw its target last: the sooner way counts
        var (was, fire) = Shoots(s, k => on.Plan.Frames[Math.Min(on.From + k, on.Plan.Frames.Length - 1)].M, on.Plan.Frames.Length - on.From);
        var (now, more) = Shoots(s, Now, lead + _frames.Count);
        if (on.OnItsWay) return now + Math.Max(SoonerShellTicks, was * SoonerPercent / 100) > was;
        return now + SoonerShellTicks > was && more * 100 <= fire * MoreShellsPercent;
    }

    /// <summary>
    /// One that waits for a shield. The shield has mended while it is near: it gets out of reach by the way it has begun, unless another one is out 5 s sooner. It is out: it does not leave
    /// its way for one that leads deep into the enemy's reach. rule: m7-space-battle §10.12, §19.6
    /// </summary>
    private static bool KeepsOut(Search s, Begun on, Func<int, Motion> now, int ticks, bool about)
    {
        if (s.Target is not { } target) return false;
        long reach = target.Class.LongReachMm, deep = reach * DeepPercent / 100;
        Motion Was(int k) => on.Plan.Frames[on.From + k].M;
        int left = on.Plan.Frames.Length - on.From;
        long here = Off(s.Q.From, 0);
        if (here > deep && Nearest(now, ticks) < deep && Nearest(Was, left) >= deep) return true;
        return here <= reach && (about || here > deep) && OutAfter(Was, left) is >= 0 and var was && OutAfter(now, ticks) is var soon && (soon < 0 || soon + SoonerShellTicks > was);

        long Off(in Motion m, int k) => target.At(k) is var t ? SpaceMath.Length(m.Xmm - t.Xmm, m.Ymm - t.Ymm) : 0;
        int OutAfter(Func<int, Motion> at, int all) { for (int k = 0; k < all; k += 5) if (Off(at(k), k) > reach) return k; return -1; }
        long Nearest(Func<int, Motion> at, int all) { long near = long.MaxValue; for (int k = 0; k < all; k += 5) near = Math.Min(near, Off(at(k), k)); return near; }
    }

    /// <summary>It leads into the reach round which it is laid out: the ways round are drawn for a target that stays where it is. rule: m7-space-battle §10.12, §19.6</summary>
    private bool GoesInside(Search s, Frame[]? before)
    {
        if (s.StaysOutMm == 0) return false;
        int lead = before?.Length ?? 0;
        for (int k = 0; k < lead + _frames.Count; k += 5)
            if ((k < lead ? before![k].M : _frames[k - lead].M) is var m && s.Target!.At(k) is var t && SpaceMath.Length(m.Xmm - t.Xmm, m.Ymm - t.Ymm) < s.StaysOutMm) return true;
        return false;
    }

    /// <summary>
    /// The flight it is on leads away from its target, which flew elsewhere than expected, and no rock lies between that it would have to go round: nobody holds on to that.
    /// rule: m7-space-battle §10.12
    /// </summary>
    public bool Leaves(SpaceClass c, Plan plan, int from, Mover target)
    {
        Motion At(int k) => plan.Frames[Math.Clamp(from + k, 0, plan.Frames.Length - 1)].M;
        var (m, t, then, there) = (At(0), target.At(0), At(MindTicks), target.At(MindTicks));
        long off = SpaceMath.Length(there.Xmm - then.Xmm, there.Ymm - then.Ymm);
        return off > SpaceMath.Length(t.Xmm - m.Xmm, t.Ymm - m.Ymm) + LeavesMm
            && !Reaches(c, then, target.Class, there) && _scene.Open(m, c, t, target.Class);
    }

    private const long LeavesMm = 100_000; // so much further off in ten seconds

    /// <summary>The next ten seconds look quite different, or the way ends with the nose elsewhere.</summary>
    private bool TurnsAbout(Begun on, Frame[]? before, bool astern, bool toPlace)
    {
        int lead = before?.Length ?? 0, all = lead + _frames.Count;
        if (all == 0) return false;
        var now = MindTicks < lead ? before![MindTicks].M : _frames.Count == 0 ? before![^1].M : _frames[Math.Min(MindTicks - lead, _frames.Count - 1)].M;
        return astern != on.Plan.Astern || TurnsAbout(on.Plan, on.From, now.H) || toPlace && Off((_frames.Count > 0 ? _frames[^1] : before![^1]).M.H, on.Plan.Frames[^1].M.H) > EndsAboutDegrees * SpaceMath.Degree;
    }

    /// <summary>About how long the way round the rocks to this place takes, with the turn into it; null: there is none. rule: m7-space-battle §10.12</summary>
    /// <param name="along">it passes the rocks with the first of the ships that got this order together. rule: m7-space-battle §7.11</param>
    public long? FliesFor(Search s, (long X, long Y) place, out bool along)
    {
        along = true;
        var (c, m) = (s.Q.Class, s.Q.From);
        if (PlainRoutes(s, m, new List<(long X, long Y)> { place }) is not { Count: > 0 } ways) return null;
        if (s.Q.Side is { } side) along = side.Along(m.Xmm, m.Ymm, ways[0], _scene);
        return ways.Min(r => Routes.Length(m.Xmm, m.Ymm, r) * 1000 / Flight.TopSpeed(c, s.Q.EngineHits) + SwingTicks(c, m, SpaceMath.Direction(r.X[0] - m.Xmm, r.Y[0] - m.Ymm)));
    }

    /// <summary>As a move looks for its way: it may turn on the spot, and the plain way wins. rule: m7-space-battle §10.12</summary>
    public static PlanRequest AsMove(PlanRequest q) => q with { MaySpin = true, KeepsWay = false, Plain = true };

    private static bool TurnsAbout(Plan was, int from, int now) => Off(was.Frames[Math.Clamp(from + MindTicks, 0, was.Frames.Length - 1)].M.H, now) > AboutDegrees * SpaceMath.Degree;
    /// <summary>The same for two plans, the second one new.</summary>
    public static bool TurnsAbout(Plan was, int from, Plan now) => was.Astern != now.Astern || TurnsAbout(was, from, now.Frames[Math.Min(MindTicks, now.Frames.Length - 1)].M.H);
    private static int Off(int a, int b) => Math.Abs(SpaceMath.Delta(a, b));

    /// <summary>After how many ticks a flight brings the first shell, and how much fire in the next 20 s. One that ends without a shell fires when it has turned there, or never when the target is out of reach.</summary>
    private (long First, long Fire) Shoots(Search s, Func<int, Motion> at, int ticks)
    {
        var (c, target) = (s.Q.Class, s.Target!);
        long first = -1, fire = 0;
        for (int k = 0; k < ticks && (first < 0 || k < NextTicks); k += 5)
        {
            int f = Bears(c, at(k), target.Class, target.At(k));
            if (f == 0) continue;
            if (first < 0) first = k;
            if (k < NextTicks) fire += f;
        }
        if (first >= 0) return (first, fire);
        var (m, t) = (at(ticks - 1), target.At(ticks));
        if (!_scene.Open(m, c, t, target.Class)) return (LongestFlight, 0);
        long far = Math.Max(0, SpaceMath.Length(t.Xmm - m.Xmm, t.Ymm - m.Ymm) - c.LongReachMm);
        return (ticks + c.QuarterTicks + far * 1000 / Flight.TopSpeed(c, s.Q.EngineHits), 0);
    }

    /// <summary>The guns that count bear: the flank of a side-on ship, the bow of any other big one, every side of a small one.</summary>
    private int Bears(SpaceClass c, in Motion m, SpaceClass tc, in Motion t) => c.SideOn ? Fire(c, m, tc, t)
        : !c.Small && Off(m.H, SpaceMath.Direction(t.Xmm - m.Xmm, t.Ymm - m.Ymm)) > SpaceMath.QuarterTurn / 2 || !Reaches(c, m, tc, t) ? 0
        : SpaceMath.Length(t.Xmm - m.Xmm, t.Ymm - m.Ymm) <= c.GoodRangeMm ? GoodWorth : FarWorth;
}
