using System.Collections.Immutable;
namespace Praedra.Core.SpaceBattle;

/// <summary>This part: which plan, and the way in by it, until the guns speak. rule: m7-space-battle §30.3</summary>
public sealed partial class ComputerAdmiral
{
    // the way in. rule: m7-space-battle §30.3
    private const int Never = -1000;              // the points of a plan that makes no sense here
    private const int StepTicks = 10;              // so often it looks at the ships on their way
    private const int GatherS = 45, GatherPercent = 12; // so long into the battle a line stands so far along the way: whoever is fast over there runs into all of it; then it goes on, and nobody waits for the last one. At 30 it was still turning when they came. DEFAULT
    private const long FromThemMm = 10_500_000;    // but no further from where they stood than this: in a wide field the line of whoever comes was left behind, and the first shell fell after 75 s (T208). DEFAULT
    private const int RollFromS = 10, RollMps = 50; // the Hand's line does not stand there, it rolls on, slow enough that every ship keeps its place in it. DEFAULT
    private const long ThereMm = 1_750_000;        // this near to the place where they stood it has come there
    private const long BesideMm = 800_000;         // big ships in a line, side by side: friends pass over and under one another. rule: m7-space-battle §10.8
    private const int StuckTicks = 600;            // the line has not come on by GotOnMm for so long: a rock is in its way. DEFAULT
    private const long GotOnMm = 500_000;
    private const long NewPlaceMm = 900_000;       // a place that has moved less than this is the same place
    private const long ScoutAheadMm = 3_000_000, ScoutBesideMm = 2_200_000;
    private const int Scouts = 2;
    private const long FlankAsideMm = 4_000_000;   // so far beside the straight way the whole fleet stands. DEFAULT. rule: m7-space-battle §30.3 (Flank)
    private static readonly ImmutableArray<int> BendsM = ImmutableArray.Create(3_000, 2_500, 3_500, 2_000, 1_500); // so far beside it their way bends when nobody stands there, the first of these with a corner for all of them: with 4 km whoever lies still waited longer for the first shell. DEFAULT. rule: m7-space-battle §30.3 (All at once)
    private static readonly ImmutableArray<int> BendsAt = ImmutableArray.Create(45, 42, 48, 39, 51, 36, 54, 33, 30, 27); // of the way: there it bends, the first of these with a corner that flows. At 35 the turn is so sharp that the innermost ship stands for half a minute, so the near ones come last. DEFAULT
    private static readonly ImmutableArray<int> SidesM = ImmutableArray.Create(2_500, 2_000, 1_500); // so far to one side they come: the first of these with room for all of them. With 3.5 km whoever leads his ships simply lost two of three battles. DEFAULT. rule: m7-space-battle §30.3 (From one side)
    private const int WaitsAsideM = 1_500;         // who waits stands no further aside: they would sail past him and show him their flank. DEFAULT. rule: m7-space-battle §30.3 (From one side)
    private static readonly ImmutableArray<int> TurnsAt = ImmutableArray.Create(25, 30, 35, 40, 45, 50, 55, 60); // of the way: there whoever stops nowhere turns in, the first of these with room. DEFAULT. rule: m7-space-battle §30.3 (From one side)
    private const int SwingMost = (int)(SpaceMath.Turn * 80L / 360); // no corner at which one of them would turn further than 80 degrees. DEFAULT. rule: m7-space-battle §30.3 (From one side)
    private const long LegMm = 500_000;            // so far before and behind the corner it looks how far it turns there: the way round a rock begins with short pieces that say nothing. DEFAULT. rule: m7-space-battle §30.3 (From one side)
    private const int SwingAtWorst = (int)(SpaceMath.Turn * 100L / 360); // nor than 100 where no corner of that side is better. DEFAULT
    private const long UnevenMm = 1_000_000;       // the two starts of a place do not lie across from each other by more than this. DEFAULT
    private const long AboutMm = 700_000;          // so near to its place in that line a ship must have room. DEFAULT. rule: m7-space-battle §30.3 (From one side)
    private const int SlantPercent = 35;           // the Hand, when it attacks, does not stand there: it flies out on a slant to so far along the way, and from there straight in. The Collective loses with that. DEFAULT
    private const int FlankLooksPercent = 50;      // its bows point to the straight way there: that is where they come by. DEFAULT
    private const long CoverMm = 5_200_000;        // rocks and gas so near to the straight way speak for one side of it
    private const int FlankWaitS = 75, AmbushWaitS = 100, StandWaitS = 90; // nobody came: another plan
    private const int ApartTicks = 150;            // between the first and the last of its big ships, each as fast as it can: whoever is further apart comes all at once. DEFAULT. rule: m7-space-battle §30.3 (All at once)
    private const long LaneMm = 300_000;           // so near beside the way of a friend ahead it flies in its lane. DEFAULT. rule: m7-space-battle §30.3 (All at once)
    private const long PassMm = 50_000;            // so far from hull to hull it may pass that friend. DEFAULT. rule: m7-space-battle §30.3 (All at once)
    private const int LeastPacePercent = 30;       // of its top speed: nobody cruises slower. DEFAULT
    private const int RoundRocksPercent = 3;       // how far outside a rock's room its way goes when it is only reckoned
    private const int HomePercent = 30;            // of the way it goes out before it lets them come when it defends: then the guns speak after 30 to 60 s, and its line stands
    private const long HideRockMm = 300_000, HideGasMm = 700_000, HideAsideMm = 4_200_000; // what hides a big ship, and how far from their way it may lie
    private const int HideFromPercent = 5, HideToPercent = 60, TheirWayPercent = 65; // of the way: where it hides, and from where they are taken to come
    private const long SpotStepMm = 350_000, SpotToMm = 3_500_000;
    private const long ApartSpareMm = 200_000;     // between the places of two friends, more than both need
    private const long AsideMm = 150_000;          // beside a rock, more than it needs to fly

    // how much speaks for a plan: points, none of them a promise; the number of the battle adds up to Whim. rule: m7-space-battle §30.3
    private const int Whim = 60;
    private const int AtHome = 75;                 // who defends has no reason to fly out: the others have to come (Admiral, 2026-12-26). Above everything else but a strike of many bombers. rule: m7-space-battle §30.3
    private const int ChargeAhead = 25;            // where a charge makes sense it has so many points more than the best of the others: it is taken about five times of six. DEFAULT. rule: m7-space-battle §30.13
    private const int ChargeBehind = 11;          // in a fight whose row says `Charge/3` so many less than the best of the others: with one other plan, and a whim of 0 to 60 for each, it is taken every third time (49 x 50 / 2 of 61 x 61). DEFAULT. rule: m7-space-battle §31.1
    private static readonly ImmutableArray<int> ChargesM = ImmutableArray.Create(3_000, 2_500, 2_000); // so far aside, the first of these at which they arrive as one and nobody turns sharply. DEFAULT. rule: m7-space-battle §30.13
    private static readonly ImmutableArray<int> SlantsAt = ImmutableArray.Create(35, 45, 40, 50); // of the way: there a charge turns in, the first of these with such a corner. DEFAULT. rule: m7-space-battle §30.13
    private const int SplitTicks = 250;            // between the first and the last of them, as reckoned: with more it is no charge from that side. In the open it is 8 to 21 s, round the ice of No Way Out 43 to 113. DEFAULT. rule: m7-space-battle §30.13
    private const int WornPercent = 95;            // of hull and shield of all of them: with less somebody shells them from further off than they reach, and lying still is over. DEFAULT. rule: m7-space-battle §30.13
    private const int AlikePercent = 120;          // the fastest of its big ships is no faster than so many percent of the slowest: then they arrive together without a line. DEFAULT
    private const int StrikeFrom = 2;              // squadrons of bombers make a plan of their own

    private (long X, long Y) _home, _theirs;       // the middle of its ships at the start, and of theirs
    private long _way;                             // from one to the other
    private int _axis;                             // and the heading
    private int _planAt, _round, _bendAt = BendsAt[0], _bendM = BendsM[0]; // since when; Flank stands to starboard (+1) or to port (-1); its way bends there, percent
    private bool _blocked;                         // on neither side is there a corner for all of them where their way would bend: nobody goes round
    private long? _straight;                       // on the straight way the last of them is there so many ticks after the first; asked once in a look, by the first corner
    private bool _changed;                         // this is no longer its first plan
    private readonly SortedDictionary<int, (long X, long Y)> _sentTo = new();
    private readonly List<(ShipView Ship, (long X, long Y) At)> _placed = new(); // where its ships are sent in this look
    private RaidEnemy? _raid;
    private readonly SortedDictionary<int, int> _pace = new(); // by big ship: how fast it comes, millimetres a tick
    private readonly SortedDictionary<int, (long X, long Y)> _bend = new(); // by big ship: where it turns in when they come from the side
    private SimpleEnemy? _charge;                  // who leads the charge: the simple head, from the first order to the last. rule: m7-space-battle §30.13
    private long _gotTo; private int _gotAt;       // how far along the last ship of the line has come, and when it had

    /// <summary>They came to it: whoever defends can wait for them, for the clock is on its side. Not when it is to stop certain ships: those do not come to it. rule: m7-space-battle §27, §30.3, §30.9</summary>
    private bool Defends => _p.View.Scene.Attacker == 1 - _side && !Hunts;

    /// <summary>So far along the way it forms up. rule: m7-space-battle §30.3</summary>
    private long FormsAt => Math.Max(_way * GatherPercent / 100, _way - FromThemMm);

    /// <summary>It came to them. rule: m7-space-battle §27</summary>
    private bool Attacks => _p.View.Scene.Attacker == _side;

    /// <summary>
    /// The Collective comes to an enemy who may lie still and wait, and one of its big ships is so slow, or has so long a way, that it would be there <see cref="ApartTicks"/> after the first: then nobody stands on
    /// the way in, straight or from the side, and all of them arrive in one moment. Not when it hunts or has a task, nor a beginner. rule: m7-space-battle §30.3 (All at once)
    /// </summary>
    private bool AllAtOnce => _d.AllAtOnce && Attacks && !Hand && Goal == null && !Prey && !Hunts && (_apart ??= Apart());

    private bool? _apart;                          // asked once, when it sets out

    private bool Apart()
    {
        var needs = _p.Big.Where(s => !Picture.Drifts(s)).Select(s => Needs(s, WayIn(s))).ToList();
        return needs.Count > 1 && needs.Max() - needs.Min() > ApartTicks;
    }

    /// <summary>They are on their way at their paces: small ships that come to look do not break them up, the guns fire at those in passing. Until one of them is hurt, or a big enemy is near. rule: m7-space-battle §30.3 (All at once)</summary>
    private bool KeepsTogether => _stage == Stage.Approach && !_changed && _pace.Count > 0 && AllAtOnce && !_p.Big.Exists(s => _whole.TryGetValue(s.Id, out long was) && s.Hull < was);
    private readonly SortedDictionary<int, long> _whole = new(); // by big ship: its hull when they set out: one that came hurt from another battle does not count as hit

    private static long Needs(ShipView s, (long Far, long Turn) way) => way.Turn + way.Far * 1000 / s.Class.TopSpeed;

    /// <summary>Where they come from and where the enemy is thought to be: the way that every plan is laid along.</summary>
    private void Aim((long X, long Y) from, (long X, long Y) to)
    {
        (_home, _theirs) = (from, to);
        _way = Math.Max(1, SpaceMath.Length(to.X - from.X, to.Y - from.Y));
        _axis = SpaceMath.Direction(to.X - from.X, to.Y - from.Y);
    }

    private void ChoosePlan()
    {
        var from = Picture.Middle(_p.Own.Select(s => s.Motion));
        var foes = _p.Foes.Count > 0 ? Picture.Middle(_p.Foes.Select(f => f.M)) : TheirStart(from);
        Aim(from, foes); AimAtGoal(from, foes);
        _round = BetterSide(); _straight = null;
        _planAt = _p.Tick;
        if (!_d.Plans) { Take(AdmiralPlan.Press); return; }
        var whims = Points().Select(_ => _rng.NextInt(0, Whim)).ToList(); // drawn for each plan, so that one more plan changes nothing for the others
        var best = Best();
        if (AllAtOnce && best != AdmiralPlan.Press) { FindCorner(); best = Best(); } // looked for only when it counts: it takes longer than all the rest of this look
        Take(best);
        if (!_d.FromOneSide) return;
        if (best is AdmiralPlan.Press or AdmiralPlan.StandOff || best == AdmiralPlan.Charge && Defends) _aside = OneSide();
        if (best == AdmiralPlan.Flank) OtherSide();

        AdmiralPlan Best()
        {
            var first = AdmiralPlan.Press; int most = int.MinValue;
            foreach (var ((plan, p), whim) in Points().Zip(whims))
            {
                if (_d.OnlyPlan == 0 && (p <= Never || _p.View.Scene.Undrawn.Contains(plan))) continue; // it makes no sense here, or the fight leaves it out. rule: m7-space-battle §31.1
                if (_d.OnlyPlan > 0 ? (int)plan == _d.OnlyPlan - 1 : p + whim > most) (first, most) = (plan, p + whim);
            }
            return first;
        }
    }

    /// <summary>The way in that it has taken: the plan, and the side to which they stand or come, -1 port, 0 straight ahead, 1 starboard. For tests and counts.</summary>
    internal (AdmiralPlan Plan, int Side) Way => (Plan, Plan == AdmiralPlan.Flank ? _round : _slant ?? Math.Sign(_aside));

    private int _turnsAt = TurnsAt[0];             // there it turns in, percent of the way
    private long _aside;                           // so far to port (-) or to starboard they come, or wait; 0 = on the straight way

    /// <summary>
    /// Straight ahead, to port or to starboard, each as likely as the others: whoever plays a fight again does not know where they come from. All of them together, never two halves. Where one side has no room for all of them it
    /// is the other one, and where neither has, the straight way. rule: m7-space-battle §30.3 (From one side)
    /// </summary>
    private long OneSide()
    {
        int side = _rng.NextInt(-1, 1);
        var line = (_p.Big.Count > 0 ? _p.Big : _p.Small).Where(s => !Picture.Drifts(s)).ToList();
        if (side == 0 || line.Count == 0) return 0;
        foreach (int to in new[] { side, -side })
        {
            // the first corner of this side where none of them turns sharply or is there long before the others; else the first without a sharp turn; else the first with one that is not too sharp; else the other side
            (long Aside, int At)? second = null, third = null;
            var asides = (Defends && _d.WaitsAsideM > 0 ? SidesM.Where(m => m <= WaitsAsideM).Prepend(_d.WaitsAsideM) : SidesM.Where(m => !Defends || m <= WaitsAsideM)).Select(m => to * m * 1000L).ToList();
            var corners = asides.SelectMany(aside => TurnsAt.Select(at => (Aside: aside, At: at)));
            if (Forms) corners = asides.Select(aside => (Aside: aside, At: 0)).Concat(corners); // whoever forms up does it where it always does, if there is room and no sharp turn; the Hand's line does not stop there, it rolls on
            foreach (var (aside, at) in corners)
            {
                _turnsAt = at;
                if (!Enumerable.Range(0, line.Count).All(i => Room(line[i], Off(TurnsInAt(aside), aside + (2 * i - line.Count + 1) * BesideMm / 2)))) continue;
                if (Defends) return aside; // it stays there
                var turns = Corners(line, aside);
                int swing = turns.Max(c => Swing(c.Ship, c.At, c.On));
                if (Hand && at == 0 && swing <= SwingAtWorst || swing <= SwingMost && (Forms || Spread(turns, true) <= Math.Max(SplitTicks, _straight ??= Spread(turns, false)))) return aside;
                if (swing <= SwingMost) second ??= (aside, at); else if (swing <= SwingAtWorst) third ??= (aside, at);
            }
            if ((second ?? third) is { } found) { _turnsAt = found.At; return found.Aside; }
        }
        return 0;
    }

    /// <summary>Where each of them turns in when they come so far aside, and where it flies from there.</summary>
    private List<(ShipView Ship, (long X, long Y) At, (long X, long Y) On)> Corners(List<ShipView> ships, long aside)
    {
        long Beside(int i) => (2 * i - ships.Count + 1) * BesideMm / 2;
        return ships.OrderBy(s => Where((s.Motion.Xmm, s.Motion.Ymm)).Aside).ThenBy(s => s.Id).Select((s, i) => (s, Spot(s, Off(TurnsInAt(aside), aside + Beside(i))), Off(_way, Beside(i)))).ToList();
    }

    /// <summary>So many ticks after the first of them the last one is there, by way of these corners or straight on.</summary>
    private long Spread(List<(ShipView Ship, (long X, long Y) At, (long X, long Y) On)> corners, bool round)
    {
        var needs = corners.Select(c => Needs(c.Ship, WayIn(c.Ship, round ? c.At : null))).ToList();
        return needs.Max() - needs.Min();
    }

    /// <summary>
    /// How far it turns at that corner, round the rocks before and behind it. Where rocks close the way on from there it stood at the corner, turned on the spot and came back to the straight way, six of seven times in The Convoy.
    /// Asked for both ways that its pilot may take: close by the rocks, and with the little more room it keeps where there is some. In The Convoy the way close by led on past the rock, the one with more room back round its other side, and
    /// in 5 of 96 starts a ship stood there. rule: m7-space-battle §30.3 (From one side)
    /// </summary>
    private int Swing(ShipView s, (long X, long Y) by, (long X, long Y) to) => Math.Max(Swing(s, by, to, false), Swing(s, by, to, true));

    private int Swing(ShipView s, (long X, long Y) by, (long X, long Y) to, bool easy)
    {
        var there = Path(s, (s.Motion.Xmm, s.Motion.Ymm), by, by, easy); there.Reverse();
        (long X, long Y) Leg(List<(long X, long Y)> path) => path.Find(p => SpaceMath.Length(p.X - by.X, p.Y - by.Y) >= LegMm) is var p && p != default ? p : path[^1];
        var (last, next) = (Leg(there), Leg(Path(s, by, to, by, easy)));
        return Math.Abs(SpaceMath.Delta(SpaceMath.Direction(by.X - last.X, by.Y - last.Y), SpaceMath.Direction(next.X - by.X, next.Y - by.Y)));
    }

    /// <summary>The way of this ship round the rocks: as near to them as it may, or (easy) with the little more room that its pilot keeps, but never more than there is at that corner. rule: m7-space-battle §7.10, §30.3 (From one side)</summary>
    private List<(long X, long Y)> Path(ShipView s, (long X, long Y) from, (long X, long Y) to, (long X, long Y) corner, bool easy)
    {
        long lines = 0;
        var rooms = new List<Circle>();
        foreach (var r in _p.View.Scene.InTheWay(s.Class))
        {
            long tight = r.R + s.Class.RockRoomMm, off = SpaceMath.Length(r.X - corner.X, r.Y - corner.Y);
            if (SpaceMath.Length(r.X - to.X, r.Y - to.Y) >= tight) rooms.Add(new Circle(r.X, r.Y, easy ? Math.Max(tight, Math.Min(Planner.Easy(tight), off - 1)) : tight));
        }
        var way = Routes.Find(from.X, from.Y, to.X, to.Y, rooms, _p.View.Scene.RadiusMm - EdgeSpareMm, RoundRocksPercent, true, ref lines, true).FirstOrDefault();
        var path = new List<(long X, long Y)> { from };
        if (way == null) path.Add(to); else for (int i = 0; i < way.X.Length; i++) path.Add((way.X[i], way.Y[i]));
        return path;
    }

    /// <summary>It finds a free place there, or so near that the line is still a line.</summary>
    private bool Room(ShipView s, (long X, long Y) p) => Spot(s, p) is var q && Free(s.Class, q) && SpaceMath.Length(q.X - p.X, q.Y - p.Y) <= AboutMm;

    /// <summary>
    /// Far out beside the way as well: every second time on the side with fewer rocks to hide them, if it has room for all of them, none of them has to turn sharply at the corner, and none comes long after the others. In Thunderheads they came from the same side 60 times of 100. rule: m7-space-battle §30.3 (From one side)
    /// </summary>
    private void OtherSide()
    {
        if (_rng.NextInt(0, 1) == 0) return;
        if (AllAtOnce)
        {
            var had = (_bendAt, _bendM);
            foreach (var (m, at) in BendsToTry)
            {
                (_bendAt, _bendM) = (at, m);
                if (Flows(-_round)) { _round = -_round; return; }
            }
            (_bendAt, _bendM) = had;
            return;
        }
        var line = _p.Big.Where(s => !Picture.Drifts(s)).ToList();
        if (Enumerable.Range(0, line.Count).All(i => Room(line[i], Off(FlankAlong, -_round * FlankAsideMm + (2 * i - line.Count + 1) * BesideMm / 2)))) _round = -_round;
    }

    /// <summary>There the line stands on its way in, or begins to roll. rule: m7-space-battle §30.3</summary>
    private long StandsAt => Defends ? FormsAt : TurnsIn;

    /// <summary>On its way in it stands or rolls for a while, so that the fast ones over there come into its line first. rule: m7-space-battle §30.3</summary>
    private bool Forms => !_changed && Goal == null && !_strong && !Prey && !Hunts && !AllAtOnce;

    /// <summary>So far along the way they are when they are furthest to one side: who waits does it there, no further from home than on the straight way, who forms up too, and who stops nowhere turns in there.</summary>
    private long TurnsIn => TurnsInAt(_aside);
    private long TurnsInAt(long aside) => Defends && Math.Abs(aside) > WaitsAsideM * 1000L ? _way * HomePercent / 100 : Defends ? SpaceMath.Root(Math.Max(0, _way * HomePercent / 100 * (_way * HomePercent / 100) - aside * aside)) : aside == 0 ? FormsAt : Math.Max(FormsAt, _way * _turnsAt / 100);

    /// <summary>
    /// Where they came out of the Deep, before anybody has been seen: across from where it stands itself. Not in a place whose two starts lie at different distances from the middle (The Ice Ring): there both know the other start from
    /// the chart. Reckoned across, White Lie's way in was 4 km long instead of 7.5, and led past them. rule: m7-space-battle §30.3
    /// </summary>
    private (long X, long Y) TheirStart((long X, long Y) from)
    {
        if (_p.View.Scene.Ground is { Sides: { Length: 2 } sides } && SpaceMath.Length(sides[0].X + sides[1].X, sides[0].Y + sides[1].Y) > UnevenMm)
        {
            var theirs = SpaceMath.Length(sides[0].X - from.X, sides[0].Y - from.Y) < SpaceMath.Length(sides[1].X - from.X, sides[1].Y - from.Y) ? sides[1] : sides[0];
            return (theirs.X, theirs.Y);
        }
        return (-from.X, -from.Y);
    }

    /// <summary>What speaks for each plan here: the place, both fleets, who came to whom, and the character. rule: m7-space-battle §30.3</summary>
    private List<(AdmiralPlan, int)> Points()
    {
        bool defends = Defends, attacks = Attacks, takes = Goal != null && attacks; // who came for a place cannot wait for them, nor can who has to stop them. rule: m7-space-battle §30.9, §30.10
        long own = _p.Own.Sum(s => Left(s.Class, s.Hull)), foes = Math.Max(1, _p.Foes.Sum(f => Left(f.Class, f.Hull)));
        int stronger = (int)Math.Clamp(own * 100 / foes - 100, -50, 50);
        int cover = Math.Min(5, Hides().Count);
        int reach = (int)Math.Clamp((Reach(_p.Own.Select(s => s.Class)) - Reach(_p.Foes.Select(f => f.Class))) / 40_000, -30, 30);
        int bigFoes = _p.Foes.Count(f => !f.Class.Small);
        long lone = _p.Foes.Where(f => !f.Class.Small).Sum(f => (long)f.Class.Cost), escorts = _p.Foes.Where(f => f.Class.Small).Sum(f => (long)f.Class.Cost);
        var all = new List<(AdmiralPlan, int)>
        {
            (AdmiralPlan.Press, 45 + stronger / 4 + (Hand ? 12 : 0) + (attacks ? 5 : defends ? -20 : 0) - cover * 2),
            (AdmiralPlan.Flank, takes || Hunts || _blocked || _p.Big.Count + _p.Small.Count / 3 < 2 || _p.Big.Count == 0 ? Never : 35 + cover * 2 + (attacks ? 15 : defends ? -15 : 0)),
            // worth nothing in its hands, so it leaves that to the player; a trial can still ask for it. It keeps its place in the list, or every draw after it would be another one. rule: m7-space-battle §30.3, §30.11
            (AdmiralPlan.Ambush, Never),
            (AdmiralPlan.StandOff, attacks || Hunts ? Never : 45 + reach / 2 + (Hand ? 5 : -5) + (defends ? AtHome : 0)),
        };
        int bombers = _p.View.Fighters.Count(f => f.Side == _side && f.Class.Fighter!.Bomber);
        if (bombers >= StrikeFrom && bigFoes > 0 && _p.Big.Count > 0) all.Add((AdmiralPlan.StripAndStrike, 45 + Math.Min(30, bombers * 6)));
        if (_d.Specials && !Stays && bigFoes == 1 && escorts * 4 < lone && _p.Small.Count >= 4 && _p.Big.Count > 0 && _p.Foes.Exists(f => !f.Class.Small && f.Class.Armoured)) all.Add((AdmiralPlan.Raid, 60 + (Hand ? 0 : 20) - stronger));
        // the last one, so that every draw before it stays the same. rule: m7-space-battle §30.13
        if (_d.Charge && Charges) all.Add((AdmiralPlan.Charge, all.Max(a => a.Item2) + (_p.View.Scene.ChargeOneIn switch { 0 => ChargeAhead, 2 => 0, _ => -ChargeBehind })));
        return all;
    }

    /// <summary>
    /// Everybody together, without a line. Who is come to lies still at home until a big enemy is in reach of its guns: the others arrive one after the other, and the longer their way, the further apart. Whoever only shows himself and stops lures nobody out. Who attacks has to come and sails at
    /// once, but only when it has three big ships or more and all are about equally fast, so that they arrive together. Never when it hunts certain ships, in a chase, or when nobody came to anybody. rule: m7-space-battle §30.13
    /// </summary>
    private bool Charges =>
        !Hunts && _p.Big.Count > 0 && _p.View.Scene is { HotSide: < 0, Runs: < 0 } && (Defends || Attacks && _p.Big.Count > 2 && _p.Big.Max(s => s.Class.TopSpeed) * 100L <= _p.Big.Min(s => s.Class.TopSpeed) * (long)AlikePercent);

    /// <summary>
    /// The charge goes on. There is nothing to weigh, only: do they come, does it still hurt anybody, may the ship that it guards go, and is there still somebody. Whoever has lost sight of them all after the first fight
    /// searches, holds and guards as in every other plan. False = it is over. rule: m7-space-battle §30.13
    /// </summary>
    private bool Charging(SpaceView v)
    {
        if (_p.Seen.Count > 0) _seenAt = v.Tick;
        long left = _p.Own.Sum(s => (long)s.Hull + s.Shield); _full = Math.Max(_full, left);
        _off |= Attacks || Prey || left * 100 < _full * WornPercent || _p.Seen.Exists(f => !f.Class.Small && _p.Big.Exists(s => Picture.Far(s.Motion, f.M) < s.Class.LongReachMm));
        if (_off && _stage != Stage.Fight && Contact()) { _stage = Stage.Fight; _foughtAt = v.Tick; } // a scout that comes and goes lures nobody out
        if (_off) Hurts(); // who lies in wait has not given up because nobody has been hurt for two minutes: in Night Shift a whole fleet went home while the others lay still
        Slip();
        if (!_off && _aside != 0 && (v.Tick % StepTicks == 1 || v.Tick <= 1)) LieAside();
        if (_stage != Stage.Fight || v.Tick - _seenAt <= LostTicks) return true;
        Change(AdmiralPlan.Press);
        return false;
    }

    /// <summary>Who waits for them does it at home, or aside where the number says so, all of them together: whoever comes finds them at another place each time. rule: m7-space-battle §30.13, §30.3 (From one side)</summary>
    private void LieAside()
    {
        Line(_p.Big, TurnsIn, _aside, bows: Towards(TurnsIn, _aside));
        for (int i = 0; i < _p.Small.Count; i++) Beside(_p.Small[i], _p.Big[i % _p.Big.Count]);
    }

    private bool _off; private long _full;         // the charge: they sail; hull and shield of all of them while they still lie at home

    /// <summary>
    /// The orders of the charge: the simple head's, but not for a ship that has just been told something else or is on its way out. Who attacks comes straight, from the left or from the right, as the number says, and always
    /// all together: each big ship as far aside as the others, and from there straight on. rule: m7-space-battle §30.13
    /// </summary>
    private SpaceOrder[] Together(SpaceView v)
    {
        if (!_off) return _orders.ToArray();
        _slant ??= Attacks ? Slant() : 0;
        var told = (_charge ??= new SimpleEnemy(_side)).Think(v).Where(o => _orders.TrueForAll(x => x.Ship != o.Ship) && v.Ship(o.Ship)?.Order?.Kind != SpaceOrderKind.Retreat);
        return _orders.Concat(told.Select(Slanted)).ToArray();

        SpaceOrder Slanted(SpaceOrder o) // only its first way, and only while there is nobody to shoot at
        {
            if (!Attacks || _p.Seen.Count > 0 || o.Kind != SpaceOrderKind.Move || o.Points.Length != 1 || v.Ship(o.Ship) is not { Class.Small: false } s || !_slanted.Add(o.Ship)) return o;
            // straight on: side by side to where they stood, in the order they lie in now. The simple head sends each to a post of its own to look for somebody, and a gap that it just fits through leads one of them there alone
            return o with { Points = _slant == 0 ? [Abreast(s)] : o.Points.Insert(0, Aside(s, _slant.Value)) };
        }
    }

    /// <summary>The side that the number draws. Where rocks would send one ship round alone, so that it comes <see cref="SplitTicks"/> after the others, or make one of them turn sharply at every corner there, it is the other side, and if that is no better straight on:
    /// in Burn the Books an Ark stood 10 to 17 s and turned on the spot in 20 of 45 charges from port, at the one gap in the ice of No Way Out in 6 of 6. rule: m7-space-battle §30.13</summary>
    private int Slant()
    {
        int side = _rng.NextInt(-1, 1);
        if (side == 0) return 0;
        foreach (int to in new[] { side, -side })
            foreach (var (m, at) in ChargesM.SelectMany(m => SlantsAt.Select(at => (m, at))))
            {
                (_slantM, _slantAt) = (m, at);
                if (AsOne(to) && Smooth(_p.Big.Where(s => !Picture.Drifts(s)).Select(s => (s, Aside(s, to))))) return to;
            }
        return 0;

        bool AsOne(int to)
        {
            var needs = _p.Big.Where(s => !Picture.Drifts(s)).Select(s => Needs(s, WayIn(s, Aside(s, to)))).ToList();
            return needs.Count > 0 && needs.Max() - needs.Min() <= SplitTicks;
        }
    }

    /// <summary>The place of a big ship in the line over there when the charge comes straight. rule: m7-space-battle §30.13</summary>
    private (long X, long Y) Abreast(ShipView s)
    {
        var line = _p.Big.OrderBy(x => Where((x.Motion.Xmm, x.Motion.Ymm)).Aside).ThenBy(x => x.Id).Select(x => x.Id).ToList();
        return Spot(s, Off(_way, (2 * line.IndexOf(s.Id) - line.Count + 1) * BesideMm / 2));
    }

    /// <summary>Where a big ship turns in when the charge comes from this side.</summary>
    private (long X, long Y) Aside(ShipView s, int to) => Spot(s, Off(_way * _slantAt / 100, Where((s.Motion.Xmm, s.Motion.Ymm)).Aside + to * _slantM * 1000L));

    private int _slantM = ChargesM[0], _slantAt = SlantsAt[0]; // so far aside, metres; so far along the way, percent
    private int? _slant;                           // the side from which a charge comes: -1 port, 0 straight, 1 starboard
    private readonly HashSet<int> _slanted = new(); // the ships that have been told so; asked, never walked through

    private static long Reach(IEnumerable<SpaceClass> all)
    {
        long sum = 0, cost = 0;
        foreach (var c in all) if (!c.Small) { sum += (long)c.LongReachMm * c.Cost; cost += c.Cost; }
        return cost == 0 ? 0 : sum / cost;
    }

    // ---- the way in

    private void Approach()
    {
        if (_p.Tick % StepTicks != 1 && _p.Tick > 1) return;
        if (Beginner) { OneByOne(); return; }
        int since = (_p.Tick - _planAt) / 10;
        switch (Plan)
        {
            case AdmiralPlan.Flank: Flank(since); break;
            case AdmiralPlan.Ambush:
                Lurk();
                if (since > AmbushWaitS && !Defends) Change(AdmiralPlan.Press);
                break;
            case AdmiralPlan.StandOff:
                if (Defends) { Line(_p.Big, TurnsIn, _aside, bows: Towards(TurnsIn, _aside)); Screen(TurnsIn); } // the scouts stay on the straight way
                else Screen(0, 0); // they stay where they are, dark, and nobody looks ahead. No line: whoever came in ahead of the others would turn its stern to the enemy and fly back
                LieQuiet();
                if (since > StandWaitS && !Defends) Change(AdmiralPlan.Press);
                break;
            default: Press(); break;
        }
    }

    /// <summary>What it did has not worked: another plan, and everybody sees it. rule: m7-space-battle §30.3</summary>
    private void Change(AdmiralPlan plan)
    {
        _changed = true;
        if (Plan == AdmiralPlan.Flank && Goal == null && _p.Big.Count > 0) Aim(Picture.Middle(_p.Big.Select(s => s.Motion)), _theirs); // from there straight at them: nobody turns back to the old way first
        _planAt = _p.Tick; _sentTo.Clear(); _gotAt = 0;
        Loud();
        Take(plan);
    }

    /// <summary>Whoever lay quiet may fire again.</summary>
    private void Loud() { foreach (var s in _p.Own) if (s.Behaviour == SpaceBehaviour.Passive) _orders.Add(SpaceOrder.Behave(s.Id, SpaceBehaviour.Defensive)); }

    /// <summary>In a line, bow on, straight at them. Whoever is not clearly stronger lets the fast ones over there come into it first: the line of the Hand rolls on slowly, the Collective's stands and then goes all at once; when it attacks with a slow ship among the fast ones nobody stands, and all of it arrives together. rule: m7-space-battle §30.3 (Press, All at once)</summary>
    private void Press()
    {
        var line = _p.Big.Count > 0 ? _p.Big : _p.Small;
        long back = line.Where(s => !Picture.Drifts(s)).Select(Along).DefaultIfEmpty(_way).Min();
        long to = _way;
        if (!_changed && Goal == null && !_strong && !Prey && !Hunts)
        {
            long stand = StandsAt;
            if (Hand && _p.Tick < StandWaitS * 10) to = Math.Min(_way, stand + Math.Max(0, _p.Tick / 10 - RollFromS) * RollMps * 1000L);
            else if (!Hand && !AllAtOnce && _p.Tick < GatherS * 10) to = stand;
        }
        if (back > _gotTo + GotOnMm || _gotAt == 0) (_gotTo, _gotAt) = (back, _p.Tick);
        if (_aside != 0 && !_changed && to == _way && _sentTo.Count == 0) TurnIn(line);
        if (AllAtOnce && _pace.Count == 0) Paces();
        long aside = to < _way && _aside != 0 ? _aside * (_way - to) / Math.Max(1, _way - StandsAt) : 0; // a line that rolls on comes in on a slant
        Line(line, to, aside, _p.Tick - _gotAt > StuckTicks, Towards(to, aside));
        if (_p.Big.Count > 0) Screen(to < _way ? to - StandsAt + FormsAt : back); // while it stands or rolls the scouts are ahead of its place at once, not of its slowest ship; and no further ahead when that place lies further on, beside the way: there they saw one little ship, and it took itself for the stronger one
        if (Goal == null && back > _way - ThereMm) { _stage = Stage.Search; _quietSince = Math.Max(1, _seenAt); } // it stands where they stood
    }

    /// <summary>From there their bows look at the place where the enemy is thought to be; null = along the way.</summary>
    private int? Towards(long along, long aside) => aside == 0 ? null : SpaceMath.Direction(_theirs.X - Off(along, aside).X, _theirs.Y - Off(along, aside).Y);

    /// <summary>Who stops nowhere on the way in flies it with one bend, side by side, in the order they have when they set out. rule: m7-space-battle §30.3 (From one side)</summary>
    private void TurnIn(List<ShipView> ships)
    {
        var line = ships.Where(s => !Picture.Drifts(s)).OrderBy(s => Where((s.Motion.Xmm, s.Motion.Ymm)).Aside).ThenBy(s => s.Id).ToList();
        for (int i = 0; i < line.Count; i++) { _bend[line[i].Id] = Spot(line[i], Off(TurnsIn, _aside + (2 * i - line.Count + 1) * BesideMm / 2)); _placed.Add((line[i], _bend[line[i].Id])); } // two of them never turn at the same corner
    }

    /// <summary>
    /// How fast each big ship comes, so that the toughest is the first in reach and all others <see cref="AdmiralDials.BehindS"/> later: whoever has the longest way or the slowest ship flies as fast as it can, the others
    /// cruise. The way is reckoned round the rocks, with the turn into it. Once, when they set out. rule: m7-space-battle §30.3 (All at once)
    /// </summary>
    private void Paces()
    {
        var all = _p.Big.Where(s => !Picture.Drifts(s)).Select(s => (Ship: s, Way: WayIn(s, _bend.TryGetValue(s.Id, out var by) ? by : null))).ToList();
        if (all.Count == 0) return;
        int first = all.OrderByDescending(a => a.Ship.Hull + a.Ship.Shield).ThenBy(a => a.Ship.Id).First().Ship.Id;
        long Behind(ShipView s) => s.Id == first ? 0 : _d.BehindS * 10L;
        // when the first one is. Whoever comes at its top speed brakes into the bend and picks up speed behind it: the turn costs it as much again (a Barricade 233 to 255 s where 199 had been reckoned)
        long there = all.Max(a => Needs(a.Ship, a.Way) + (_bend.ContainsKey(a.Ship.Id) ? a.Way.Turn : 0) - Behind(a.Ship));
        foreach (var (s, _) in all) _whole[s.Id] = s.Hull;
        foreach (var (s, way) in all) _pace[s.Id] = (int)Math.Clamp(way.Far / Math.Max(1, there + Behind(s) - way.Turn), s.Class.TopSpeed * LeastPacePercent / 100_000, s.Class.TopSpeed / 1000);
        // whoever sets out in the lane of a friend ahead does not overtake it there: a tenth faster it would fly inside its hull for a minute. Where their ways part before it is beside the friend it may:
        // else a whole Ark came 45 s after everybody because a Shiv ahead of it had the shorter way. rule: m7-space-battle §6.1 (order 184), §30.3 (All at once)
        var ahead = all.Select(a => (a.Ship, At: Where((a.Ship.Motion.Xmm, a.Ship.Motion.Ymm)))).OrderByDescending(a => a.At.Along).ThenBy(a => a.Ship.Id).ToList();
        var line = ahead.OrderBy(a => a.At.Aside).ThenBy(a => a.Ship.Id).Select(a => a.Ship.Id).ToList();
        (long X, long Y) To(ShipView s) => _bend.TryGetValue(s.Id, out var by) ? by : Off(_way, (2 * line.IndexOf(s.Id) - line.Count + 1) * BesideMm / 2);
        for (int i = 1; i < ahead.Count; i++)
            for (int k = 0; k < i; k++)
            {
                var (one, friend) = (ahead[i], ahead[k]);
                long hulls = (one.Ship.Class.WidthMm + friend.Ship.Class.WidthMm) / 2;
                if (Math.Abs(one.At.Aside - friend.At.Aside) < hulls + LaneMm && Passes(one.Ship, To(one.Ship), friend.Ship, To(friend.Ship)) < hulls + PassMm) _pace[one.Ship.Id] = Math.Min(_pace[one.Ship.Id], _pace[friend.Ship.Id]);
            }
    }

    private bool _anew; // reckoned a second time

    /// <summary>
    /// Big enemies are in sight, and none of them comes. Whoever comes to meet them is fought from the first moment as before: to fly on at their paces, or straight on until the guns reach, they lost 21 of 22 battles of
    /// What the Hand Left instead of two of three. rule: m7-space-battle §30.3 (All at once)
    /// </summary>
    private bool LieStill => _p.Seen.Exists(f => !f.Class.Small) && _p.Seen.TrueForAll(f => f.Class.Small || f.M.Speed * 10 < f.Class.TopSpeed);

    /// <summary>
    /// The first big enemy is in sight: once more, from where each of them is by now, for the rocks and the turns on the way have cost one more and another less than was reckoned at home. Whoever is behind flies as fast as it can,
    /// the others wait for it on the way, not at their guns. rule: m7-space-battle §30.3 (All at once)
    /// </summary>
    private void Anew()
    {
        _anew = true;
        foreach (var s in _p.Big) if (_bend.TryGetValue(s.Id, out var by) && Along(s) >= Where(by).Along - ThereMm) _bend.Remove(s.Id);
        Paces();
        foreach (var s in _p.Big)
            if (s.Order is { Kind: SpaceOrderKind.Move, Pace: > 0 } o && _pace.TryGetValue(s.Id, out int pace) && pace != o.Pace)
                Give(SpaceOrder.Move(s.Id, _bend.TryGetValue(s.Id, out var by) ? new[] { by, o.Points[^1] } : new[] { o.Points[^1] }) with { Facing = o.Facing, Pace = pace });
    }

    /// <summary>How near two ships come to each other on their ways, each straight on at its pace.</summary>
    private long Passes(ShipView a, (long X, long Y) toA, ShipView b, (long X, long Y) toB)
    {
        (long X, long Y) Speed(ShipView s, (long X, long Y) to)
        {
            long far = Math.Max(1, SpaceMath.Length(to.X - s.Motion.Xmm, to.Y - s.Motion.Ymm));
            return ((to.X - s.Motion.Xmm) * _pace[s.Id] / far, (to.Y - s.Motion.Ymm) * _pace[s.Id] / far);
        }
        var (u, v) = (Speed(a, toA), Speed(b, toB));
        long dx = b.Motion.Xmm - a.Motion.Xmm, dy = b.Motion.Ymm - a.Motion.Ymm, vx = v.X - u.X, vy = v.Y - u.Y;
        long ticks = Math.Clamp(-(dx * vx + dy * vy) / Math.Max(1, vx * vx + vy * vy), 0, SpaceMath.Length(toA.X - a.Motion.Xmm, toA.Y - a.Motion.Ymm) / Math.Max(1, _pace[a.Id]));
        return SpaceMath.Length(dx + vx * ticks, dy + vy * ticks);
    }

    /// <summary>So far it has to fly until it can fire at where they stood, and so many ticks it needs to turn into that way.</summary>
    private (long Far, long Turn) WayIn(ShipView s, (long X, long Y)? by = null)
    {
        (long X, long Y) at = (s.Motion.Xmm, s.Motion.Ymm);
        long far = 0, turn = 0; int bow = s.Motion.H;
        foreach (var to in by is { } bend ? new[] { bend, _theirs } : new[] { _theirs })
        {
            long lines = 0;
            var rooms = _p.View.Scene.InTheWay(s.Class).Select(r => new Circle(r.X, r.Y, r.R + s.Class.RockRoomMm)).Where(r => SpaceMath.Length(r.X - to.X, r.Y - to.Y) >= r.R).ToList();
            var way = Routes.Find(at.X, at.Y, to.X, to.Y, rooms, _p.View.Scene.RadiusMm - EdgeSpareMm, RoundRocksPercent, true, ref lines, true).FirstOrDefault();
            far += way == null ? SpaceMath.Length(to.X - at.X, to.Y - at.Y) : Routes.Length(at.X, at.Y, way);
            var next = way == null ? to : (X: way.X[0], Y: way.Y[0]);
            int into = SpaceMath.Direction(next.X - at.X, next.Y - at.Y);
            turn += Math.Abs((long)SpaceMath.Delta(bow, into)) * 4 * s.Class.QuarterTicks / SpaceMath.Turn;
            (at, bow) = (to, into);
        }
        return (Math.Max(1, far - s.Class.LongReachMm), turn);
    }

    /// <summary>So far along the way they stand there.</summary>
    private long FlankAlong => Hand && Attacks ? Math.Max(FormsAt, _way * SlantPercent / 100) : FormsAt;

    /// <summary>All of them stand far out beside the straight way, bows on it, so that whoever comes flies past their guns; the scouts stay on it. Nobody goes round alone. rule: m7-space-battle §30.3 (Flank)</summary>
    private void Flank(int since)
    {
        if (AllAtOnce && !_changed) { Bend(); return; }
        if (Hunts || since > FlankWaitS || Attacks && _p.Tick >= GatherS * 10) { Change(AdmiralPlan.Press); return; } // who defends does not come to them: from there, all together
        long along = FlankAlong;
        var (place, on) = (Off(along, _round * FlankAsideMm), Off(_way * FlankLooksPercent / 100, 0));
        Line(_p.Big, along, _round * FlankAsideMm, bows: SpaceMath.Direction(on.X - place.X, on.Y - place.Y)); Screen(along);
    }

    /// <summary>All of them round the side without a stop: one way with a bend in it, at the paces with which they arrive together, side by side in the order they have when they set out. rule: m7-space-battle §30.3 (All at once)</summary>
    private void Bend()
    {
        if (_pace.Count == 0)
        {
            var (line, bend, look) = Corner(_round);
            for (int i = 0; i < line.Count; i++) { _bend[line[i].Id] = Spot(line[i], Beside(bend, look, i, line.Count)); _placed.Add((line[i], _bend[line[i].Id])); } // two of them never turn at the same corner
            Paces();
            for (int i = 0; i < line.Count; i++) Send(line[i], Spot(line[i], Beside(_theirs, look, i, line.Count)), line[i].Class.SideOn ? null : look, _bend[line[i].Id]);
        }
        long back = _p.Big.Where(s => !Picture.Drifts(s)).Select(Along).DefaultIfEmpty(_way).Min();
        Screen(back); // the scouts look ahead on the straight way, no further than the big ones have come: else they are there half a minute before anybody else
        if (back > _way - ThereMm || _p.Big.TrueForAll(s => s.Order == null) && _p.Tick - _planAt > GatherS * 10) Change(AdmiralPlan.Press); // nobody there: on from here
    }

    /// <summary>Where the way round this side bends, the heading from there, and the big ships from port to starboard of it.</summary>
    private (List<ShipView> Line, (long X, long Y) At, int Look) Corner(int side)
    {
        var bend = Off(Math.Max(FormsAt, _way * _bendAt / 100), side * _bendM * 1000L);
        int look = SpaceMath.Direction(_theirs.X - bend.X, _theirs.Y - bend.Y); long sin = SpaceMath.Sin(look), cos = SpaceMath.Cos(look);
        return (_p.Big.Where(s => !Picture.Drifts(s)).OrderBy(s => SpaceMath.Scale(s.Motion.Xmm - _home.X, cos) - SpaceMath.Scale(s.Motion.Ymm - _home.Y, sin)).ThenBy(s => s.Id).ToList(), bend, look);
    }

    /// <summary>The place of the ship with this number in a line of so many, across this heading.</summary>
    private static (long X, long Y) Beside((long X, long Y) p, int look, int i, int of)
    {
        long a = (2 * i - of + 1) * BesideMm / 2;
        return (p.X + SpaceMath.Scale(a, SpaceMath.Cos(look)), p.Y - SpaceMath.Scale(a, SpaceMath.Sin(look)));
    }

    /// <summary>
    /// The usual corner on the better side, then on the other, then those a little nearer or further along the way: the first that <see cref="Flows"/>. In a ruined town the usual one alone is never free, and they would come the
    /// same way every time. None: nobody goes round. rule: m7-space-battle §30.3 (All at once)
    /// </summary>
    private void FindCorner()
    {
        foreach (var (m, at) in BendsToTry)
            foreach (int side in new[] { _round, -_round })
            {
                (_bendAt, _bendM) = (at, m);
                if (Flows(side)) { _round = side; return; }
            }
        _blocked = true;
    }

    /// <summary>All the corners there are, in the order in which they are looked at.</summary>
    private static IEnumerable<(int M, int At)> BendsToTry => BendsM.SelectMany(m => BendsAt.Select(at => (m, at)));

    /// <summary>There is room at that corner for every one of them where it belongs in the line, or so near that the line is still a line. rule: m7-space-battle §30.3 (All at once)</summary>
    private bool Roomy(int side)
    {
        var (line, bend, look) = Corner(side);
        return Enumerable.Range(0, line.Count).All(i => Room(line[i], Beside(bend, look, i, line.Count)));
    }

    /// <summary>There is room for all of them at that corner, none of them turns sharply there, and the last one is not there long after the first. Between the Floes had one corner with room, of 145 degrees and only to port:
    /// they came round that side 92 times of 92, and in one battle of four one of them was there 45 s after the others or later. The way with the little more room may turn up to SwingAtWorst: with 80 degrees for both it was the same side 34 times of 34 in What the Hand Left. rule: m7-space-battle §30.3 (All at once, From one side)</summary>
    private bool Flows(int side)
    {
        if (!Roomy(side)) return false;
        var (line, bend, look) = Corner(side);
        var bends = line.Select((s, i) => (Ship: s, At: Spot(s, Beside(bend, look, i, line.Count)), On: _theirs)).ToList();
        return Smooth(bends.Select(c => (c.Ship, c.At))) && Spread(bends, true) <= Math.Max(SplitTicks, _straight ??= Spread(bends, false));
    }

    /// <summary>None of them turns sharply at its corner on the way to where they are thought to be. The way with the little more room that a pilot keeps may turn a little further. rule: m7-space-battle §30.3 (All at once), §30.13</summary>
    private bool Smooth(IEnumerable<(ShipView Ship, (long X, long Y) At)> corners) => corners.All(c => Swing(c.Ship, c.At, _theirs, false) <= SwingMost && Swing(c.Ship, c.At, _theirs, true) <= SwingAtWorst);

    /// <summary>To starboard or to port of the straight way: where more rocks and clouds hide the ships. rule: m7-space-battle §30.3 (Flank)</summary>
    private int BetterSide()
    {
        long right = 0;
        var scene = _p.View.Scene;
        foreach (var c in scene.RockCircles.Concat(scene.Gas.SelectMany(g => g.Circles)))
        {
            var (along, aside) = Where((c.X, c.Y));
            if (along < 0 || along > _way || Math.Abs(aside) < HideRockMm || Math.Abs(aside) > CoverMm) continue;
            right += Math.Sign(aside) * c.R / 1000;
        }
        return right > 0 || right == 0 && _rng.NextInt(0, 1) == 1 ? 1 : -1;
    }

    /// <summary>Behind rocks and in gas beside their way, still and quiet. rule: m7-space-battle §30.3 (Ambush)</summary>
    private void Lurk()
    {
        var free = Hides();
        foreach (var s in _p.Big)
        {
            if (Picture.Drifts(s)) continue;
            if (!_sentTo.ContainsKey(s.Id))
            {
                var taken = _sentTo.Values.ToList();
                var place = free.Where(h => taken.All(t => SpaceMath.Length(t.X - h.X, t.Y - h.Y) > BesideMm) && Free(s.Class, h)).OrderBy(h => Picture.Far(s.Motion, h)).ThenBy(h => h.X).ThenBy(h => h.Y)
                    .Select(h => ((long X, long Y)?)h).FirstOrDefault() ?? Spot(s, (s.Motion.Xmm, s.Motion.Ymm));
                Send(s, place, SpaceMath.Direction(Off(_way * TheirWayPercent / 100, 0).X - place.X, Off(_way * TheirWayPercent / 100, 0).Y - place.Y));
                if (_d.Quiet && s.Behaviour != SpaceBehaviour.Passive) _orders.Add(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
            }
        }
        for (int i = 0; i < _p.Small.Count; i++) if (_p.Big.Count > 0) Beside(_p.Small[i], _p.Big[i % _p.Big.Count]);
    }

    /// <summary>Places beside their way where a ship is not seen from it. rule: m7-space-battle §30.3 (Ambush)</summary>
    private List<(long X, long Y)> Hides()
    {
        var scene = _p.View.Scene;
        var from = Off(_way * TheirWayPercent / 100, 0);
        var c = (_p.Big.Count > 0 ? _p.Big : _p.Own).MaxBy(s => s.Class.LengthMm)!.Class;
        var all = new List<(long X, long Y)>();
        foreach (var r in scene.RockCircles)
        {
            if (r.R < HideRockMm) continue;
            long dx = r.X - from.X, dy = r.Y - from.Y, d = Math.Max(1, SpaceMath.Length(dx, dy)), off = r.R + c.RockRoomMm + AsideMm;
            Add((r.X + dx * off / d, r.Y + dy * off / d));
        }
        foreach (var g in scene.Gas.SelectMany(g => g.Circles)) if (g.R >= HideGasMm) Add((g.X, g.Y));
        return all;

        void Add((long X, long Y) p)
        {
            var (along, aside) = Where(p);
            if (along < _way * HideFromPercent / 100 || along > _way * HideToPercent / 100 || Math.Abs(aside) > HideAsideMm || !Free(c, p)) return;
            if (all.Exists(a => SpaceMath.Length(a.X - p.X, a.Y - p.Y) < BesideMm)) return;
            all.Add(p);
        }
    }

    private readonly List<int> _row = new();       // the big ships from port to starboard, as the line was laid

    /// <summary>
    /// These ships side by side, so far along the way and so far beside it. The order in the line is the one they have when it is laid, so nobody crosses a friend's bow; and it stays while they are on their way: a line beside the way
    /// lies on a slant, one overtakes another there, and two of them were sent to each other's places and back again within eleven seconds. rule: m7-space-battle §30.3
    /// </summary>
    /// <param name="past">A place in a rock is put behind it, on the way on, not beside it: else it changes sides with each step, and a ship too long to turn there never gets past.</param>
    /// <param name="bows">Where the line looks, and it lies across that: along the way if nothing else is said.</param>
    private void Line(List<ShipView> ships, long along, long aside, bool past = false, int? bows = null)
    {
        int look = bows ?? _axis, turned = SpaceMath.Wrap(look - _axis); long sin = SpaceMath.Sin(turned), cos = SpaceMath.Cos(turned);
        long Abreast(ShipView s) { var (a, b) = Where((s.Motion.Xmm, s.Motion.Ymm)); return SpaceMath.Scale(b, cos) - SpaceMath.Scale(a, sin); }
        var line = ships.Where(s => !Picture.Drifts(s)).OrderBy(Abreast).ThenBy(s => s.Id).ToList();
        if (_sentTo.Count > 0 && line.Count == _row.Count && line.TrueForAll(s => _row.Contains(s.Id))) line = line.OrderBy(s => _row.IndexOf(s.Id)).ToList();
        else { _row.Clear(); _row.AddRange(line.Select(s => s.Id)); }
        (long X, long Y) Place(int i) { long a = (2 * i - line.Count + 1) * BesideMm / 2; return Off(along - SpaceMath.Scale(a, sin), aside + SpaceMath.Scale(a, cos)); }
        if (past) while (along < _way && Enumerable.Range(0, line.Count).Any(i => !Free(line[i].Class, Place(i)))) along += SpotStepMm;
        for (int i = 0; i < line.Count; i++) Send(line[i], Spot(line[i], Place(i)), line[i].Class.SideOn ? null : look, Bends(line[i]));
    }

    /// <summary>The corner that is still ahead of it on a way in from one side.</summary>
    private (long X, long Y)[] Bends(ShipView s) => Plan == AdmiralPlan.Press && !_changed && _bend.TryGetValue(s.Id, out var by) && Along(s) < Where(by).Along - Math.Min(ThereMm, TurnsIn / 2) ? new[] { by } : Array.Empty<(long X, long Y)>();

    /// <summary>The small ones: two look round the corners in front, the others stay with the big ones. rule: m7-space-battle §30.5</summary>
    private void Screen(long along, int most = Scouts)
    {
        int nth = 0, scouts = _p.Small.Count > 1 ? Math.Min(most, (_p.Small.Count + 1) / 2) : 0;
        foreach (var s in _p.Small)
        {
            if (Lies(s)) _vain[s.Id] = _p.Tick; // whoever looks out from a place where it is being hit goes back to a big friend, also while those lie quiet, and does not come again soon. rule: m7-space-battle §30.5 (T645)
            if (nth < scouts && !(_vain.TryGetValue(s.Id, out int hit) && _p.Tick - hit < VainTicks)) Send(s, Spot(s, Off(Math.Min(_way, along + ScoutAheadMm), (2 * nth - scouts + 1) * ScoutBesideMm)), null);
            else if (_p.Big.Count > 0) Beside(s, _p.Big[nth % _p.Big.Count]);
            nth++;
        }
    }

    private void Beside(ShipView s, ShipView friend)
    {
        if (Picture.Drifts(s) || Looks(s) || s.Id == friend.Id || s.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == friend.Id) return;
        Give(SpaceOrder.Escort(s.Id, friend.Id, Place(s, friend)));
    }

    /// <summary>It is on its way to something that it only heard, and that is still there: nobody calls it back every second for that. rule: m7-space-battle §30.8</summary>
    private bool Looks(ShipView s) => s.Order?.Contact > 0 && _p.View.Contacts.Any(c => c.Number == s.Order.Contact);

    /// <summary>Sends a ship there, unless it is on its way already.</summary>
    private void Send(ShipView s, (long X, long Y) to, int? facing, params (long X, long Y)[] by)
    {
        if (Picture.Drifts(s) || Looks(s)) return;
        bool same = _sentTo.TryGetValue(s.Id, out var had) && SpaceMath.Length(had.X - to.X, had.Y - to.Y) < NewPlaceMm && s.Order?.Kind == SpaceOrderKind.Move;
        if (same && Alone(s, had)) { _placed.Add((s, had)); return; }
        _placed.Add((s, to));
        if (Picture.Far(s.Motion, to) < DoneMm && s.Order == null) return;
        _sentTo[s.Id] = to;
        Give(SpaceOrder.Move(s.Id, by.Append(to).ToArray()) with { Facing = facing, Pace = _stage == Stage.Approach && AllAtOnce && !_changed ? _pace.GetValueOrDefault(s.Id) : 0 });
    }

    // ---- places along the way from home to them

    private (long X, long Y) Off(long along, long aside) =>
        (_home.X + SpaceMath.Scale(along, SpaceMath.Sin(_axis)) + SpaceMath.Scale(aside, SpaceMath.Cos(_axis)), _home.Y + SpaceMath.Scale(along, SpaceMath.Cos(_axis)) - SpaceMath.Scale(aside, SpaceMath.Sin(_axis)));

    private (long Along, long Aside) Where((long X, long Y) p)
    {
        long dx = p.X - _home.X, dy = p.Y - _home.Y;
        return (SpaceMath.Scale(dx, SpaceMath.Sin(_axis)) + SpaceMath.Scale(dy, SpaceMath.Cos(_axis)), SpaceMath.Scale(dx, SpaceMath.Cos(_axis)) - SpaceMath.Scale(dy, SpaceMath.Sin(_axis)));
    }

    private long Along(ShipView s) => Where((s.Motion.Xmm, s.Motion.Ymm)).Along;

    /// <summary>No friend is sent to a place so near to this one that the second of the two could not get there. rule: m7-space-battle §30.5, §6.1</summary>
    private bool Alone(ShipView s, (long X, long Y) p) => _placed.TrueForAll(t => t.Ship.Id == s.Id || SpaceMath.Length(t.At.X - p.X, t.At.Y - p.Y) >= _p.View.Data.Params.ClearMm(s.Class, t.Ship.Class) + ApartSpareMm);

    // sixteenths of a turn from its way in: behind it first, in front of it last. A line that has no room for all of them becomes two rows close together, instead of one that is pushed out towards the enemy
    // ship by ship: 193 of 288 battles against the simple enemy, 169 with the places beside it first (2026-12-26). rule: m7-space-battle §30.3
    private static readonly int[] Round = { 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15, 0 };

    /// <summary>The nearest place to this one where the ship has room. It looks from its own way in, never from the north of the map: both sides alike. rule: m7-space-battle §30.3</summary>
    private (long X, long Y) Spot(ShipView s, (long X, long Y) p)
    {
        long most = _p.View.Scene.RadiusMm - 2 * EdgeSpareMm, far = SpaceMath.Length(p.X, p.Y);
        if (far > most) p = (p.X * most / far, p.Y * most / far);
        if (Free(s.Class, p) && Alone(s, p)) return p;
        for (long r = SpotStepMm; r <= SpotToMm; r += SpotStepMm)
            foreach (int k in Round)
            {
                int h = SpaceMath.Wrap(_axis + (long)SpaceMath.Turn / 16 * k);
                (long X, long Y) q = (p.X + SpaceMath.Scale(r, SpaceMath.Sin(h)), p.Y + SpaceMath.Scale(r, SpaceMath.Cos(h)));
                if (Free(s.Class, q) && Alone(s, q)) return q;
            }
        return p;
    }
}
