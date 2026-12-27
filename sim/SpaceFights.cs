using System.Collections.Immutable;
using System.Diagnostics;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;

// `sim space fights`: many battles of one scene, and what came of them. Only measures; every rule is the core's. rule: m7-space-battle §18
internal static partial class SpaceCmd
{
    private const int DamageTicks = 2000;        // the damage of each side is counted over this long after the first shot
    private const int WarmUpTicks = 100;         // the first ticks of a run are the compiler's, not the battle's
    private const int BowDegrees = 45;           // half the arc of the bow
    private const int RestPercent = 5, RestTicks = 100;  // below this share of its top speed for longer than this a ship "stands"
    private const int SlowPercent = 25;          // a side-on ship below this share of its top speed is "slowed"
    private const int AwayPercent = 2;           // of its top speed: a ship that gets away from its target faster than this "flies away" from it
    private const int ComesDegrees = 30;         // a nose further off its target than this comes about
    private const int AsternPercent = 5;         // of its top speed along its keel: it goes astern
    private const int DriftPercent = 50;         // a small ship below this share of its top speed "drifts"
    private const int BlindTicks = 100;          // in the gas with no enemy in its side's sight for longer than this: it "sits blind"
    private const int JumpM = 1500, JumpTicks = 200; // an escort's new place this far from the old one is a jump; two of them within this time and it "changes its mind"

    /// <summary>What one battle came to. HalfLaps: how often a side-on ship went half way round its target. By ship. Attacks, Slowed: side-on attacks, and those that were ever slowed in reach.
    /// Rests: spells of a ship with working engines and an order other than Stop below 5% of the speed its engines give it for more than 10 s.
    /// Courses: how each ship flew from the first shot on.
    /// Bow: for a bow-on ship and its target, the ticks with it in reach, and those with the nose within half the bow's arc of it.</summary>
    private sealed record Outcome_(SpaceBattle B, int SeenToShot, int ShotToEnd, long[] Damage, int[] HalfLaps, int Attacks, int Slowed, long Near, long NearSlow, SortedDictionary<string, (long All, long On)> Bow, List<(string Ship, string Doing, int From, int Ticks)> Rests, Course[] Courses, double SlowestMs);

    private static int Fights(string[] a)
    {
        var o = Options(a, "--scene", "--hand", "--late", "--battles", "--seed", "--set", "--threads", "--list", "--starts", "--without", "--ground", "--fleets", "--wrecks", "--attacker", "--orders", "--place", "--admirals");
        int battles = Whole(o, "--battles", 100), threads = Whole(o, "--threads", Environment.ProcessorCount);
        ulong first = Seed(o);
        string who = o.GetValueOrDefault("--hand", "nearest");
        Hand(who, Late(o)); // an unknown name says so here
        var data = Data(o.GetValueOrDefault("--set", ""));
        foreach (var whole in Scenes(o, data))
        {
            var scene = whole.Without(o.GetValueOrDefault("--without", ""));
            var all = new Outcome_[battles];
            Parallel.For(0, battles, new ParallelOptions { MaxDegreeOfParallelism = threads }, k => all[k] = Measure(Start(o, "moved", scene, data, first + (ulong)k, k == 0), data, first + (ulong)k, Hand(who, Late(o)), o.GetValueOrDefault("--orders", "")));
            Report(scene.Name, who, all, o.ContainsKey("--list"));
        }
        return 0;
    }

    /// <summary>What becomes of the raid, one line for each way to play the Hand; the test T161 counts the same way. rule: m7-space-battle §19.8</summary>
    private static int Raid(string[] a)
    {
        var o = Options(a, "--battles", "--seed", "--row", "--set");
        var data = Data(o.GetValueOrDefault("--set", ""));
        int first = (int)Seed(o), last = first + Whole(o, "--battles", 100) - 1, only = Whole(o, "--row", 0);
        for (int row = 0; row < Raids.Rows.Length; row++) if (only == 0 || only == row + 1) Console.WriteLine(Raids.Count(DesignDir, data, row, first, last));
        return 0;
    }

    /// <summary>What becomes of those who got away when the winner goes after them. rule: m7-pursuit §C4</summary>
    private static int Chase(string[] a)
    {
        var o = Options(a, "--battles", "--seed", "--set", "--hunter", "--hunted", "--hot", "--each", "--drawn", "--hand", "--collective", "--runs", "--fights", "--told");
        int first = (int)Seed(o); var data = Data(o.GetValueOrDefault("--set", ""));
        var trials = (from who in o.GetValueOrDefault("--hunter", "click,nearest").Split(',') from hot in o.GetValueOrDefault("--hot", $"{data.Params.HotDriveTicks / 10}").Split(',')
            select new Chases.Trial($"{who,-8} {hot} s hot", (side, dice) => Lead(who, side, dice, data), Data($"{o.GetValueOrDefault("--set", "")},HotDriveTicks={int.Parse(hot) * 10}".TrimStart(',')))).ToArray();
        foreach (var (name, sum) in Chases.Count(DesignDir, data, first, first + Whole(o, "--battles", 30) - 1, trials, (side, dice) => Lead(o.GetValueOrDefault("--hunted", "normal"), side, dice, data), o.ContainsKey("--each") ? Console.Error.WriteLine : null, Whole(o, "--drawn", 0), o.GetValueOrDefault("--hand"), o.GetValueOrDefault("--collective"), o.GetValueOrDefault("--runs") switch { "hand" => 0, "collective" => 1, _ => -1 }, o.GetValueOrDefault("--fights")?.Split(':'), o.ContainsKey("--told"))) Console.WriteLine($"{name}: {sum}");
        return 0;
    }

    /// <summary>
    /// Looks for an exact start of the first fight: the one in the data, then others round it, each counted as T136 does. Prints the one with the most room as rows for the data file.
    /// </summary>
    private static int Pick(string[] a)
    {
        var o = Options(a, "--seed", "--battles");
        var data = SpaceData.Default;
        var scene = SpaceScene.Load(DesignDir, FirstFight.Scene);
        (SpaceScene Start, FirstFight Fight)? best = null;
        ulong first = Seed(o);
        foreach (ulong n in Enumerable.Range(0, Whole(o, "--battles", 30)).Select(k => first + (ulong)k).Prepend(0UL))
        {
            var start = scene.Start(n, data);
            if (n > 0 && FirstFight.FarOff(start, data) is { } why) { Console.WriteLine($"{n}: {why}"); continue; }
            var fight = FirstFight.From(start, data, false);
            Console.WriteLine($"{n}: {fight}");
            if (best == null || fight.Room > best.Value.Fight.Room) best = (start, fight);
        }
        var (at, holds) = best!.Value;
        if (holds.Room < 0) { Console.WriteLine("None of them meets all the marks. Look further with another --seed."); return 1; }
        Console.WriteLine($"The best: {holds}");
        for (int i = 0; i < at.Ships.Length; i++)
            Console.WriteLine($"{scene.Name},ship,{i},{at.Ships[i].Class},{at.Ships[i].X / 1000},{at.Ships[i].Y / 1000},,{at.Ships[i].Heading / SpaceMath.Degree},\"65-first-fight-without-fighters §B1 (Admiral 2026-12-24): picked for its marks with `sim space pick`, to the metre\"");
        return 0;
    }

    private static void Report(string scene, string who, Outcome_[] all, bool list)
    {
        int Wins(int side) => all.Count(x => x.B.Result!.Winner == side);
        string Seconds(IEnumerable<int> ticks) { var t = ticks.Order().ToList(); return t.Count == 0 ? "-" : $"{At(.1)}/{At(.5)}/{At(.9)} s"; string At(double q) => (t[Math.Min(t.Count - 1, (int)(t.Count * q))] / 10.0).ToString("F0"); }
        Console.WriteLine($"{scene}, Hand {who}: {all.Length} battles, Hand {Wins(0)}, Collective {Wins(1)}, nobody {Wins(-1)}");
        Console.WriteLine($"  start to first sight {Seconds(all.Select(x => Earliest(x.B.FirstSight)))}, first sight to first shot {Seconds(all.Select(x => x.SeenToShot))}, first shot to the end {Seconds(all.Select(x => x.ShotToEnd))} (10%/50%/90%), shots within 8 s of the first sight in {all.Count(x => x.SeenToShot < 80)}, longest silence {all.Max(x => x.B.Result!.LongestSilence) / 10.0:F1} s");
        Console.WriteLine($"  damage in the {DamageTicks / 10} s after the first shot: Hand {all.Average(x => x.Damage[0]) / 1000:F0}, Collective {all.Average(x => x.Damage[1]) / 1000:F0} points a battle");
        Console.WriteLine($"  ships lost a battle: {string.Join(", ", all[0].B.Ships.GroupBy(s => s.Class.Name).Select(g => $"{g.Key} {all.Average(x => x.B.Ships.Count(s => s.Gone && s.Class.Name == g.Key)):F2} of {g.Count()}"))}");
        foreach (var g in all[0].B.Ships.Where(s => s.Class.SideOn).GroupBy(s => s.Class.Name))
        {
            var laps = all.SelectMany(x => g.Select(s => x.HalfLaps[s.Id])).Order().ToList();
            Console.WriteLine($"  half laps of a {g.Key} round its target in a battle: {laps.Average():F1}, none in {laps.Count(n => n == 0)} of {laps.Count}, at most {laps[^1]}");
        }
        Console.WriteLine($"  side-on attacks below {SlowPercent}% speed at least once: {all.Sum(x => x.Slowed)} of {all.Sum(x => x.Attacks)}, {100.0 * all.Sum(x => x.NearSlow) / Math.Max(1, all.Sum(x => x.Near)):F0}% of their time");
        var spells = all.SelectMany((x, k) => x.Rests.Select(r => (r.Ship, r.Doing, r.From, r.Ticks, Battle: k + 1))).OrderByDescending(r => r.Ticks).ToList();
        Console.WriteLine($"  stood still for more than {RestTicks / 10} s: {spells.Count} times{(spells.Count == 0 ? "" : " (" + string.Join(", ", spells.GroupBy(r => r.Ship + " " + r.Doing).Select(g => $"{g.Key} {g.Count()}, longest {g.Max(r => r.Ticks) / 10} s in battle {g.First().Battle} from {g.First().From / 10} s")) + ")")}");
        if (list) foreach (var r in spells) Console.WriteLine($"    battle {r.Battle} from tick {r.From} for {r.Ticks / 10.0:F0} s: {r.Ship} {r.Doing}");
        foreach (var g in all[0].B.Ships.Where(s => !s.Class.SideOn && !s.Class.Small).GroupBy(s => s.Class.Name))
        {
            var c = all.SelectMany((x, k) => g.Select(s => (C: x.Courses[s.Id], Battle: k + 1))).ToList();
            double at = Math.Max(1, c.Sum(q => q.C.Attacks));
            var worst = c.MaxBy(q => q.C.LongestAway);
            Console.WriteLine($"  {g.Key} flies away from a target that is far enough off {100 * c.Sum(q => q.C.Away) / at:F1}% of its attacks, longer than 3 s in one go in {c.Count(q => q.C.LongestAway > 30)} battles, longest {worst.C.LongestAway / 10} s in battle {worst.Battle} from {worst.C.LongestAwayFrom / 10} s; astern {100 * c.Sum(q => q.C.Astern) / at:F0}%");
        }
        foreach (var g in all[0].B.Ships.Where(s => s.Class.Small).GroupBy(s => s.Class.Name))
        {
            var c = all.SelectMany(x => g.Select(s => x.Courses[s.Id])).ToList();
            Console.WriteLine($"  {g.Key} below {DriftPercent}% of its speed {100.0 * c.Sum(q => q.Drifts) / Math.Max(1, c.Sum(q => q.Ticks)):F0}% of the fight; new escort place more than {JumpM} m away {c.Sum(q => q.Jumps)} times, twice within {JumpTicks / 10} s {c.Sum(q => q.Turnabouts)} times");
        }
        var bows = all.SelectMany(x => x.Bow).GroupBy(x => x.Key).OrderBy(g => g.Key, StringComparer.Ordinal);
        Console.WriteLine($"  nose within {BowDegrees} degrees of the target in reach: {string.Join(", ", bows.Select(g => $"{g.Key} {100.0 * g.Sum(x => x.Value.On) / g.Sum(x => x.Value.All):F0}%"))} of the time");
        var blind = all.SelectMany((x, k) => x.B.Ships.Select(s => (x.Courses[s.Id].LongestBlind, x.Courses[s.Id].BlindFrom, s.Class.Name, x.Courses[s.Id].BlindDoing, Battle: k + 1))).Where(q => q.LongestBlind > BlindTicks).OrderByDescending(q => q.LongestBlind).ToList();
        Console.WriteLine($"  blind in the gas for more than {BlindTicks / 10} s: in {blind.Select(q => q.Battle).Distinct().Count()} battles{(blind.Count == 0 ? "" : $", longest {blind[0].LongestBlind / 10} s, {string.Join(", ", blind.GroupBy(q => q.Name + " " + q.BlindDoing).Select(g => $"{g.Key} {g.Count()}"))}")}");
        if (list) foreach (var q in blind) Console.WriteLine($"    battle {q.Battle} from tick {q.BlindFrom} for {q.LongestBlind / 10} s blind in the gas: {q.Name} {q.BlindDoing}");
        foreach (var g in all.SelectMany(x => x.B.Ships.Where(s => x.Courses[s.Id].Hounds > 0).Select(s => (s.Class.Name, C: x.Courses[s.Id]))).GroupBy(q => q.Name).OrderBy(g => g.Key, StringComparer.Ordinal))
            Console.WriteLine($"  {g.Key} after the engines of a big ship: {g.Count()} times, {g.Average(q => q.C.Hounds) / 10:F0} s each from the first time at its stern, {100.0 * g.Sum(q => q.C.AtStern) / g.Sum(q => q.C.Hounds):F0}% of that in the stern quarter and in reach, {100.0 * g.Sum(q => q.C.HoundsSlow) / g.Sum(q => q.C.Hounds):F0}% below {DriftPercent}% of its speed");
        foreach (var g in all.SelectMany(x => x.B.Ships.Where(s => s.Class.Armoured).Select(s => (s.Class.Name, Out: x.Courses[s.Id].EnginesOutAt < 0 ? -1 : x.Courses[s.Id].EnginesOutAt - Math.Max(0, Earliest(x.B.FirstShot))))).GroupBy(q => q.Name).OrderBy(g => g.Key, StringComparer.Ordinal))
            if (g.Where(q => q.Out >= 0).Select(q => q.Out).OrderBy(t => t).ToList() is { Count: > 0 } outs) Console.WriteLine($"  {g.Key} loses its engines in {outs.Count} of {g.Count()}, {outs[outs.Count / 2] / 10} s after the first shot (median)");
        Console.WriteLine($"  slowest tick {all.Max(x => x.SlowestMs):F1} ms");
    }

    private static Outcome_ Measure(SpaceScene scene, SpaceData data, ulong seed, ISpaceCommander? hand, string orders = "")
    {
        long[] damage = { 0, 0 };
        int attacks = 0, slowed = 0, shot = -1;
        long near = 0, nearSlow = 0;
        var bow = new SortedDictionary<string, (long All, long On)>(StringComparer.Ordinal);
        double slowest = 0;
        var rests = new List<(string, string, int, int)>();
        var since = scene.Ships.Select(_ => -1).ToArray();
        var laps = scene.Ships.Select(_ => new Lap()).ToArray();
        var courses = scene.Ships.Select(_ => new Course()).ToArray();
        long start = Stopwatch.GetTimestamp();
        var b = Fight(scene, data, seed, hand, false, b =>
        {
            if (b.Tick > WarmUpTicks) slowest = Math.Max(slowest, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            if (shot < 0) shot = Earliest(b.FirstShot);
            if (shot >= 0 && b.Tick == shot + DamageTicks) damage = Done(b);
            foreach (var s in b.Ships)
            {
                bool rests_ = !s.Gone && !s.EnginesOut && (s.CurrentOrder is { Kind: not SpaceOrderKind.Stop } || FirstFight.Idle(b, s)) && s.Motion.Speed * 100 < Flight.TopSpeed(s.Class, s.EngineHits) * RestPercent;
                if (rests_ && since[s.Id] < 0) since[s.Id] = b.Tick;
                else if (since[s.Id] >= 0 && (!rests_ || b.Result != null))
                {
                    if (b.Tick - since[s.Id] > RestTicks) rests.Add(($"{s.Class.Name}", s.CurrentOrder?.Kind.ToString() ?? "without an order", since[s.Id], b.Tick - since[s.Id]));
                    since[s.Id] = -1;
                }
                if (s.Gone) continue;
                courses[s.Id].Watch(b, s, shot >= 0);
                if (s.Class.SideOn) Watch(b, s, laps[s.Id]);
                else if (Aim(b, s) is { } off)
                {
                    string who = $"{s.Class.Name} on {b.Ships[s.CurrentOrder!.Target].Class.Name}";
                    var (ticks, on) = bow.GetValueOrDefault(who);
                    bow[who] = (ticks + 1, on + (off <= BowDegrees * SpaceMath.Degree ? 1 : 0));
                }
            }
        }, () => start = Stopwatch.GetTimestamp(), orders);
        if (shot < 0 || b.Tick < shot + DamageTicks) damage = Done(b);
        int seen = Earliest(b.FirstSight);
        foreach (var l in laps) { l.Close(); attacks += l.Attacks; slowed += l.Slowed; near += l.Near; nearSlow += l.NearSlow; }
        return new(b, shot < 0 ? 0 : shot - seen, shot < 0 ? 0 : b.Tick - shot, damage, laps.Select(l => l.Halves).ToArray(), attacks, slowed, near, nearSlow, bow, rests, courses, slowest);
    }

    /// <summary>How a ship flies from the first shot on: away from its own target although it is further off than it wants to be, astern, too slow for a small ship; and
    /// how often an escort changes its mind about its place.</summary>
    private sealed class Course
    {
        public int Ticks, Away, LongestAway, LongestAwayFrom, Astern, Attacks, Drifts, Jumps, Turnabouts;
        /// <summary>In the gas while its side sees no enemy, after the first sight: the longest time in one go, and what the ship was doing.</summary>
        public int LongestBlind, BlindFrom;
        public string BlindDoing = "";
        private int _blind, _away, _jumpedAt = -JumpTicks - 1;
        private (long X, long Y)? _place;
        /// <summary>A small ship on an attack on an armoured one: ticks since it first came to its stern, those in the stern quarter and in reach, and the slow ones. The tick in which its own engines were shot out, -1 = never.</summary>
        public int Hounds, AtStern, HoundsSlow, EnginesOutAt = -1;
        private int _houndsWhom = -1;

        public void Watch(SpaceBattle b, SpaceShip s, bool shot)
        {
            var place = b.EscortPlace(s.Id);
            if (place is { } p && _place is { } q && SpaceMath.Length(p.X - q.X, p.Y - q.Y) > JumpM * 1000L) { Jumps++; if (b.Tick - _jumpedAt <= JumpTicks) Turnabouts++; _jumpedAt = b.Tick; }
            _place = place;
            _blind = s.InGas && !s.EnginesOut && b.FirstSight[s.Side] >= 0 && !b.Ships.Any(e => e.Side != s.Side && !e.Gone && (e.SeenBy >> s.Side & 1) != 0) ? _blind + 1 : 0;
            if (_blind > LongestBlind) (LongestBlind, BlindFrom, BlindDoing) = (_blind, b.Tick - _blind, $"{s.CurrentOrder?.Kind}");
            if (s.EnginesOut && !s.Gone && EnginesOutAt < 0) EnginesOutAt = b.Tick;
            if (!shot || s.EnginesOut) return;
            var prey = s.Class.Small && s.CurrentOrder is { Kind: SpaceOrderKind.Attack } a && b.Ships[a.Target] is { Gone: false, Class.Armoured: true } x ? x : null;
            if (prey != null)
            {
                bool there = SpaceBattle.Behind(prey.Motion, s.Motion) && SpaceMath.Length(prey.Motion.Xmm - s.Motion.Xmm, prey.Motion.Ymm - s.Motion.Ymm) < s.Class.LongReachMm;
                if (there) _houndsWhom = prey.Id;
                if (_houndsWhom != prey.Id) return; // still on its way there
                Hounds++; if (there) AtStern++;
                if (s.Motion.Speed * 100 < Flight.TopSpeed(s.Class, s.EngineHits) * DriftPercent) HoundsSlow++;
                return;
            }
            _houndsWhom = -1;
            Ticks++;
            var m = s.Motion;
            long top = Flight.TopSpeed(s.Class, s.EngineHits);
            if (s.CurrentOrder is { Kind: SpaceOrderKind.Attack } o && !b.Ships[o.Target].Gone && !s.Class.SideOn && !s.Class.Small)
            {
                Attacks++;
                if (SpaceMath.Scale(m.VX, SpaceMath.Sin(m.H)) + SpaceMath.Scale(m.VY, SpaceMath.Cos(m.H)) < -top * AsternPercent / 100) Astern++;
                var t = b.Ships[o.Target].Motion;
                long dx = m.Xmm - t.Xmm, dy = m.Ymm - t.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy));
                // while its nose comes round to the target it may glide on, wherever that leads. rule: m7-space-battle §10.6
                int off = SpaceMath.Delta(m.H, SpaceMath.Direction(-dx, -dy));
                bool swings = Math.Abs(off) > ComesDegrees * SpaceMath.Degree && Math.Sign(off) == Math.Sign(m.W);
                bool away = !swings && (b.Ships[o.Target].SeenBy >> s.Side & 1) != 0 && d * 100 > s.Class.GoodRangeMm * (long)b.Data.Params.PressToPercent && (dx * m.VX + dy * m.VY) / d > top * AwayPercent / 100;
                _away = away ? _away + 1 : 0;
                if (away) Away++;
                if (_away > LongestAway) { LongestAway = _away; LongestAwayFrom = b.Tick - _away; }
            }
            else _away = 0;
            if (s.Class.Small && m.Speed * 100 < top * DriftPercent) Drifts++;
        }
    }

    private static int Earliest(IReadOnlyList<int> ticks) => ticks.Where(t => t >= 0).DefaultIfEmpty(-1).Min();
    private static long[] Done(SpaceBattle b) => new[] { 0, 1 }.Select(side => b.Ships.Where(s => s.Side == side).Sum(s => s.Tally.ShieldDone + s.Tally.HullDone)).ToArray();

    /// <summary>One side-on ship on its way round its target.</summary>
    private sealed class Lap
    {
        public int Halves, Attacks, Slowed, Target = -1, Last;
        public long Near, NearSlow, Round;
        public bool WasSlow, InReach;
        public void Close() { if (InReach) { Attacks++; if (WasSlow) Slowed++; } InReach = WasSlow = false; Round = 0; Target = -1; }
    }

    /// <summary>How far the nose is off the target, null without a target in reach.</summary>
    private static long? Aim(SpaceBattle b, SpaceShip s)
    {
        if (s.CurrentOrder is not { Kind: SpaceOrderKind.Attack } o || b.Ships[o.Target].Gone) return null;
        long dx = b.Ships[o.Target].Motion.Xmm - s.Motion.Xmm, dy = b.Ships[o.Target].Motion.Ymm - s.Motion.Ymm;
        return SpaceMath.Length(dx, dy) > s.Class.LongReachMm ? null : Math.Abs(SpaceMath.Delta(s.Motion.H, SpaceMath.Direction(dx, dy)));
    }

    private static void Watch(SpaceBattle b, SpaceShip s, Lap l)
    {
        int target = s.CurrentOrder is { Kind: SpaceOrderKind.Attack } o && !b.Ships[o.Target].Gone && !s.EnginesOut ? o.Target : -1;
        if (target != l.Target) { l.Close(); l.Target = target; }
        if (target < 0) return;
        long dx = s.Motion.Xmm - b.Ships[target].Motion.Xmm, dy = s.Motion.Ymm - b.Ships[target].Motion.Ymm;
        if (SpaceMath.Length(dx, dy) > s.Class.LongReachMm) return;
        int at = SpaceMath.Direction(dx, dy);
        if (l.InReach)
        {
            l.Round += SpaceMath.Delta(l.Last, at);
            if (Math.Abs(l.Round) >= 180L * SpaceMath.Degree) { l.Halves++; l.Round = 0; }
        }
        l.InReach = true; l.Last = at; l.Near++;
        if (s.Motion.Speed * 100 < s.Class.TopSpeed * SlowPercent) { l.NearSlow++; l.WasSlow = true; }
    }
}
