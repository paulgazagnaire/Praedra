using Praedra.Core.SpaceBattle;

/// <summary>
/// `sim space admirals ... --watch FILE`: what a battle looks like to somebody who watches it. How long ships with an attack order do not fire (board order 80), and, minute by minute, who is
/// left, how much damage falls and how far apart the two sides are (order 84: the battles without an end). One line each, comma separated; the measuring only, no rules.
/// </summary>
internal static partial class SpaceCmd
{
    private static TextWriter? _watch;

    private sealed class Watcher(SpaceBattle b)
    {
        private const int QuietTicks = 100, MinuteTicks = 600; // so long without a shell is a pause: longer than any gun loads
        private sealed class Of { public int Told, Quiet, Near, Run, NearRun, Longest, LongestNear, Shot = -1, Target = -1; }
        private readonly Of[] _of = b.Ships.Select(_ => new Of()).ToArray();
        private readonly long[] _done = new long[2];
        private readonly List<string> _minutes = new();
        private readonly (int At, long Hull, int Gone, int Held)[] _leaves = b.Ships.Select(_ => (-1, 0L, -1, 0)).ToArray(); // a ship that goes alone, while others of its side fight on (board order 87), and for how long a beam or a field had it

        private readonly (int To, int At, long Done, long Took, long Shield, long Gaps, int First)[] _holds = b.Ships.Select(_ => (-1, 0, 0L, 0L, 0L, 0L, 0)).ToArray(); // the beam of a ship: on whom, since when, and what both did until then
        private readonly List<string> _held = new();

        /// <summary>One line for each hold: who, whom, from when, how long, how far apart at the start and in the middle, what the holder did to all and the held one did to all in that time, the shield of the holder at the start and the end, and why it ended.</summary>
        public void Beam(BeamChanged e)
        {
            var (s, t) = (b.Ships[e.Ship], b.Ships[e.Target]);
            long Done(SpaceShip x) => (x.Tally.ShieldDone + x.Tally.HullDone) / 1000;
            long Percent(SpaceShip x) => x.Shield * 100 / Math.Max(1, x.Class.ShieldMilli);
            if (e.What == BeamStep.Holds) _holds[s.Id] = (t.Id, b.Tick, Done(s), Done(t), Percent(s), 0, (int)(SpaceMath.Length(s.Motion.Xmm - t.Motion.Xmm, s.Motion.Ymm - t.Motion.Ymm) / 1000));
            else if (e.What == BeamStep.Lost && _holds[s.Id].To == t.Id)
            {
                var h = _holds[s.Id]; int ticks = Math.Max(1, b.Tick - h.At);
                _held.Add($"hold,{{0}},{s.Side},{s.Class.Name},{t.Class.Name},{h.At / 10},{ticks / 10},{h.First},{h.Gaps / ticks},{Done(s) - h.Done},{Done(t) - h.Took},{h.Shield},{Percent(s)},{(e.Why == BeamBlock.Gone ? s.Gone ? "holder" : "target" : e.Why)},{t.Hull * 100 / t.Class.HullMilli}");
                _holds[s.Id].To = -1;
            }
        }

        public void Fired(TurnFired t)
        {
            if (t.Ship < _of.Length && (t.Gun != GunKind.Ciws || b.Ships[t.Ship].Class.LongReachMm <= b.Ships[t.Ship].Class.CiwsReachMm)) _of[t.Ship].Shot = b.Tick;
        }

        public void Tick()
        {
            foreach (var s in b.Ships) if (_holds[s.Id].To is >= 0 and var to) _holds[s.Id].Gaps += SpaceMath.Length(s.Motion.Xmm - b.Ships[to].Motion.Xmm, s.Motion.Ymm - b.Ships[to].Motion.Ymm) / 1000;
            foreach (var s in b.Ships)
            {
                ref var leaves = ref _leaves[s.Id];
                if (s.Gone && leaves.Gone < 0) leaves.Gone = b.Tick;
                if (leaves.At < 0 && !s.Gone && !s.Class.Small && s.CurrentOrder?.Kind == SpaceOrderKind.Retreat && b.Ships.Any(x => x.Side == s.Side && !x.Gone && !x.Class.Small && x.CurrentOrder?.Kind != SpaceOrderKind.Retreat))
                    leaves = (b.Tick, s.Hull * 100 / s.Class.HullMilli, -1, 0);
                if (leaves.At >= 0 && !s.Gone && (s.CaughtBy >= 0 || s.JumpHeld == JumpHold.Field)) leaves.Held++;
                var o = _of[s.Id];
                var target = !s.Gone && s.CurrentOrder is { Kind: SpaceOrderKind.Attack } a && a.Target < b.Ships.Count && !b.Ships[a.Target].Gone ? b.Ships[a.Target] : null;
                if (target == null) { o.Run = o.NearRun = 0; continue; }
                bool fires = o.Shot >= 0 && b.Tick - o.Shot < QuietTicks;
                bool near = SpaceMath.Length(target.Motion.Xmm - s.Motion.Xmm, target.Motion.Ymm - s.Motion.Ymm) <= s.Class.LongReachMm;
                o.Told++;
                if (o.Shot == b.Tick) o.Run = o.NearRun = 0; else { o.Run++; o.NearRun = near ? o.NearRun + 1 : 0; }
                if (!fires) { o.Quiet++; if (near) o.Near++; }
                if (o.Shot >= 0) o.Longest = Math.Max(o.Longest, o.Run); // the way in is no pause
                o.LongestNear = Math.Max(o.LongestNear, o.NearRun);
            }
            if (b.Tick % MinuteTicks != 0 && b.Result == null) return;
            var parts = new[] { 0, 1 }.Select(side =>
            {
                long done = b.Ships.Where(s => s.Side == side).Sum(s => s.Tally.ShieldDone + s.Tally.HullDone) / 1000, now = done - _done[side]; _done[side] = done;
                return $"{now} {string.Join(" ", b.Ships.Where(s => s.Side == side && !s.Gone).Select(s => $"{s.Class.Name}:{s.Hull * 100 / s.Class.HullMilli}{(s.EnginesOut ? "x" : "")}{s.CurrentOrder?.Kind.ToString()[..2]}"))} +{b.Fighters.Count(f => f.Side == side && !f.Gone)}";
            }).ToArray();
            long far = b.Ships.Where(s => s.Side == 0 && !s.Gone).SelectMany(s => b.Ships.Where(t => t.Side == 1 && !t.Gone).Select(t => SpaceMath.Length(t.Motion.Xmm - s.Motion.Xmm, t.Motion.Ymm - s.Motion.Ymm))).DefaultIfEmpty(-1).Min();
            _minutes.Add($"minute,{{0}},{b.Tick / 10},{parts[0]},{parts[1]},{far / 1000}");
        }

        public void Tell(string of)
        {
            lock (_watch!)
            {
                foreach (var s in b.Ships) { var o = _of[s.Id]; _watch.WriteLine($"quiet,{of},{s.Side},{s.Class.Name},{o.Told / 10},{o.Quiet / 10},{o.Near / 10},{o.Longest / 10},{o.LongestNear / 10}"); }
                foreach (var s in b.Ships) if (_leaves[s.Id] is { At: >= 0 } l) _watch.WriteLine($"leave,{of},{s.Side},{s.Class.Name},{l.Hull},{l.At / 10},{l.Gone / 10},{s.Fate},{l.Held / 10}");
                foreach (string h in _held) _watch.WriteLine(string.Format(h, of));
                foreach (string m in _minutes) _watch.WriteLine(string.Format(m, of));
                _watch.Flush();
            }
        }
    }
}
