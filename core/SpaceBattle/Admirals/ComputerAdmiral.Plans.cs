namespace Praedra.Core.SpaceBattle;

/// <summary>This part: which plan, and the way in by it, until the guns speak. rule: m7-space-battle §30.3</summary>
public sealed partial class ComputerAdmiral
{
    // the way in. rule: m7-space-battle §30.3
    private const int StepTicks = 10;              // so often it looks at the ships on their way
    private const long BoundMm = 3_500_000;        // a line goes on in bounds of so much, measured from its last ship
    private const long BesideMm = 1_500_000;       // big ships in a line, side by side
    private const long NewPlaceMm = 900_000;       // a place that has moved less than this is the same place
    private const long ScoutAheadMm = 3_000_000, ScoutBesideMm = 2_200_000;
    private const int Scouts = 2;
    private const int FlankPercent = 40, PackPercent = 70; // of the cost of the big ships goes round; of the Collective's more, and on both sides. rule: m7-space-battle §30.3
    private const long FlankOutMm = 5_200_000;     // so far beside the straight way
    private const int PinPercent = 30;             // of the way: there the others hold them
    private const int FlankWaitS = 75, AmbushWaitS = 100, StandWaitS = 90; // nobody came: another plan
    private const int StandPercent = 12;           // of the way it goes out before it lets them come
    private const long HideRockMm = 300_000, HideGasMm = 700_000, HideAsideMm = 4_200_000; // what hides a big ship, and how far from their way it may lie
    private const int HideFromPercent = 5, HideToPercent = 60, TheirWayPercent = 65; // of the way: where it hides, and from where they are taken to come
    private const long SpotStepMm = 350_000, SpotToMm = 3_500_000;
    private const long AsideMm = 150_000;          // beside a rock, more than it needs to fly

    // how much speaks for a plan: points, none of them a promise; the number of the battle adds up to Whim. rule: m7-space-battle §30.3
    private const int Whim = 60;
    private const int RehearseS = 300, WhimPercent = 8; // a rehearsal lasts so long; and the whim, in parts of what its own ships cost
    private const int StrikeFrom = 2;              // squadrons of bombers make a plan of their own

    private (long X, long Y) _home, _theirs;       // the middle of its ships at the start, and of theirs
    private long _way;                             // from one to the other
    private int _axis;                             // and the heading
    private int _planAt, _round;                   // since when; the flank goes round to starboard (+1) or to port (-1)
    private readonly SortedSet<int> _flank = new();
    private readonly SortedDictionary<int, (long X, long Y)> _sentTo = new();
    private RaidEnemy? _raid;

    /// <summary>They came to it: whoever defends can wait for them, for the clock is on its side. rule: m7-space-battle §27, §30.3</summary>
    private bool Defends => _p.View.Scene.Attacker == 1 - _side;

    private void ChoosePlan()
    {
        _home = Picture.Middle(_p.Own.Select(s => s.Motion));
        _theirs = _p.Foes.Count > 0 ? Picture.Middle(_p.Foes.Select(f => f.M)) : (-_home.X, -_home.Y);
        _way = Math.Max(1, SpaceMath.Length(_theirs.X - _home.X, _theirs.Y - _home.Y));
        _axis = SpaceMath.Direction(_theirs.X - _home.X, _theirs.Y - _home.Y);
        _round = BetterSide();
        _planAt = _p.Tick;
        if (!_d.Plans) { Take(AdmiralPlan.Press); return; }
        var points = Points();
        var best = AdmiralPlan.Press; int most = int.MinValue;
        foreach (var (plan, p) in points)
        {
            int with = p + _rng.NextInt(0, Whim); // drawn for each plan, so that one more plan changes nothing for the others
            if (_d.OnlyPlan > 0 ? (int)plan == _d.OnlyPlan - 1 : with > most) (best, most) = (plan, with);
        }
        if (_d.Rehearse > 0 && _d.OnlyPlan == 0 && best != AdmiralPlan.Raid && _p.Foes.Count > 0 && _p.Big.Count > 0) best = Rehearsed(points);
        Take(best);
        if (best == AdmiralPlan.Flank) PickFlank();
    }

    /// <summary>
    /// Each plan played on the sand table to the end, once against an enemy that comes and once against one that waits, as likely as either is; the best one, with a little whim, is taken.
    /// rule: m7-space-battle §30.3
    /// </summary>
    private AdmiralPlan Rehearsed(List<(AdmiralPlan Plan, int Points)> points)
    {
        _table ??= new SandTable(_p.View.Data, _p.View.Scene) { Onward = _d.Onward };
        int comes = Defends ? 100 : _p.View.Scene.Attacker == _side ? 30 : 50;
        long cost = _p.Own.Sum(s => (long)s.Class.Cost) * 1000;
        var best = AdmiralPlan.Press; long most = long.MinValue; string told = "";
        _table.Rehearses = true;
        foreach (var (plan, p) in points)
        {
            long whim = cost * _rng.NextInt(0, WhimPercent) / 100;
            if (p <= 0 || plan == AdmiralPlan.Raid) continue;
            long v = 0;
            foreach (bool waits in new[] { false, true })
            {
                int weight = waits ? 100 - comes : comes;
                if (weight == 0) continue;
                _table.Set(_p.Own, _p.Foes, _ => waits); _table.Bombers(_p.View);
                v += _table.Play(Jobs(plan), RehearseS) * weight / 100;
            }
            told += $" {plan} {v * 100 / cost}";
            if (v + whim > most) (best, most) = (plan, v + whim);
        }
        _table.Rehearses = false;
        if (_d.Rehearse > 1) _story.Add("(" + told.Trim() + ")");
        return best;
    }

    /// <summary>What everybody does first by this plan, as jobs on the table.</summary>
    private Job[] Jobs(AdmiralPlan plan)
    {
        var own = _p.Own; var jobs = new Job[own.Count];
        if (plan == AdmiralPlan.Flank) PickFlank(); else _flank.Clear();
        var free = plan == AdmiralPlan.Ambush ? Hides() : new List<(long X, long Y)>();
        var line = _p.Big.Where(s => !_flank.Contains(s.Id)).OrderBy(s => Where((s.Motion.Xmm, s.Motion.Ymm)).Aside).ThenBy(s => s.Id).ToList();
        int percent = plan switch { AdmiralPlan.StandOff => StandPercent, AdmiralPlan.Flank => PinPercent, _ => 0 }, nth = 0;
        for (int i = 0; i < own.Count; i++)
        {
            var s = own[i];
            if (s.Class.Small && !(_flank.Contains(s.Id) && _p.Big.All(b => !_flank.Contains(b.Id)))) { jobs[i] = new Job(Errand.Follow, own.IndexOf(_p.Big[_p.Small.IndexOf(s) % _p.Big.Count])); continue; }
            if (_flank.Contains(s.Id))
            {
                int to = Hand || nth % 2 == 0 ? _round : -_round;
                jobs[i] = Goes(Spot(s.Class, Off(_way / 2, to * (FlankOutMm + (Hand ? nth : nth / 2) * BesideMm))), null) with { Who = SandTable.OnFrom }; nth++;
                continue;
            }
            if (plan is AdmiralPlan.Press or AdmiralPlan.StripAndStrike) { var f = _p.Foes.OrderBy(f => f.Class.Small).ThenBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).First(); jobs[i] = new Job(Errand.Attack, own.Count + _p.Foes.IndexOf(f)); continue; }
            if (plan == AdmiralPlan.Ambush && free.Where(h => Free(s.Class, h)).OrderBy(h => Picture.Far(s.Motion, h)).ThenBy(h => h.X).ThenBy(h => h.Y).Select(h => ((long X, long Y)?)h).FirstOrDefault() is { } hide)
            {
                free.RemoveAll(h => SpaceMath.Length(h.X - hide.X, h.Y - hide.Y) <= BesideMm);
                var from = Off(_way * TheirWayPercent / 100, 0);
                jobs[i] = Goes(hide, SpaceMath.Direction(from.X - hide.X, from.Y - hide.Y)); continue;
            }
            int k = line.IndexOf(s);
            jobs[i] = Goes(Spot(s.Class, Off(_way * percent / 100, (2 * k - line.Count + 1) * BesideMm / 2)), s.Class.SideOn ? null : _axis);
        }
        return jobs;
    }

    /// <summary>What speaks for each plan here: the place, both fleets, who came to whom, and the character. rule: m7-space-battle §30.3</summary>
    private List<(AdmiralPlan, int)> Points()
    {
        bool defends = Defends, attacks = _p.View.Scene.Attacker == _side;
        long own = _p.Own.Sum(s => Left(s.Class, s.Hull)), foes = Math.Max(1, _p.Foes.Sum(f => Left(f.Class, f.Hull)));
        int stronger = (int)Math.Clamp(own * 100 / foes - 100, -50, 50);
        int cover = Math.Min(5, Hides().Count);
        int reach = (int)Math.Clamp((Reach(_p.Own.Select(s => s.Class)) - Reach(_p.Foes.Select(f => f.Class))) / 40_000, -30, 30);
        int bigFoes = _p.Foes.Count(f => !f.Class.Small);
        long lone = _p.Foes.Where(f => !f.Class.Small).Sum(f => (long)f.Class.Cost), escorts = _p.Foes.Where(f => f.Class.Small).Sum(f => (long)f.Class.Cost);
        var all = new List<(AdmiralPlan, int)>
        {
            (AdmiralPlan.Press, 45 + stronger / 4 + (Hand ? 12 : 0) + (attacks ? 10 : defends ? -20 : 0) - cover * 2),
            (AdmiralPlan.Flank, _p.Big.Count + _p.Small.Count / 3 < 2 || _p.Big.Count == 0 ? -1000 : 45 + (Hand ? -5 : 12) + cover * 2 + (attacks ? 5 : defends ? -15 : 0)),
            (AdmiralPlan.Ambush, cover < Math.Min(2, _p.Big.Count) ? -1000 : 35 + cover * 3 + (defends ? 20 : attacks ? -20 : 0) - stronger / 4 + (Hand ? -8 : 8)),
            (AdmiralPlan.StandOff, 45 + reach / 2 + (Hand ? 5 : -5) + (defends ? 15 : attacks ? -10 : 0)),
        };
        int bombers = _p.View.Fighters.Count(f => f.Side == _side && f.Class.Fighter!.Bomber);
        if (bombers >= StrikeFrom && bigFoes > 0 && _p.Big.Count > 0) all.Add((AdmiralPlan.StripAndStrike, 45 + Math.Min(30, bombers * 6)));
        if (_d.Specials && bigFoes == 1 && escorts * 4 < lone && _p.Small.Count >= 4 && _p.Big.Count > 0 && _p.Foes.Exists(f => !f.Class.Small && f.Class.Armoured)) all.Add((AdmiralPlan.Raid, 60 + (Hand ? 0 : 20) - stronger));
        return all;
    }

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
        int since = (_p.Tick - _planAt) / 10;
        switch (Plan)
        {
            case AdmiralPlan.Flank: Flank(since); break;
            case AdmiralPlan.Ambush:
                Lurk();
                if (since > AmbushWaitS && !Defends) Change(AdmiralPlan.Press);
                break;
            case AdmiralPlan.StandOff:
                Line(_p.Big, _way * StandPercent / 100, 0); Screen(_way * StandPercent / 100);
                if (since > StandWaitS && !Defends) Change(AdmiralPlan.Press);
                break;
            default: Press(); break;
        }
    }

    /// <summary>What it did has not worked: another plan, and everybody sees it. rule: m7-space-battle §30.3</summary>
    private void Change(AdmiralPlan plan)
    {
        _planAt = _p.Tick; _flank.Clear(); _sentTo.Clear();
        Loud();
        Take(plan);
    }

    /// <summary>Whoever lay quiet may fire again.</summary>
    private void Loud() { foreach (var s in _p.Own) if (s.Behaviour == SpaceBehaviour.Passive) _orders.Add(SpaceOrder.Behave(s.Id, SpaceBehaviour.Defensive)); }

    /// <summary>In a line, bow on, straight at them. rule: m7-space-battle §30.3 (Press)</summary>
    private void Press()
    {
        var line = _p.Big.Count > 0 ? _p.Big : _p.Small;
        long back = line.Where(s => !Picture.Drifts(s)).Select(Along).DefaultIfEmpty(_way).Min(), to = Math.Min(_way, back + BoundMm);
        Line(line, to, 0);
        if (_p.Big.Count > 0) Screen(back);
        if (back > _way - BoundMm / 2) { _stage = Stage.Search; _quietSince = Math.Max(1, _seenAt); } // it stands where they stood
    }

    /// <summary>One part holds them, the other goes round. rule: m7-space-battle §30.3 (Flank)</summary>
    private void Flank(int since)
    {
        var round = _p.Own.Where(s => _flank.Contains(s.Id) && !Picture.Drifts(s)).ToList();
        if (round.Count == 0 || since > FlankWaitS) { Change(AdmiralPlan.Press); return; }
        var pin = _p.Big.Where(s => !_flank.Contains(s.Id)).ToList();
        Line(pin, _way * PinPercent / 100, 0); Screen(_way * PinPercent / 100);
        int nth = 0;
        foreach (var s in round.OrderBy(s => s.Class.Small).ThenBy(s => s.Id))
        {
            if (s.Class.Small && nth > 0) { Beside(s, round[0]); continue; }
            // the Hand in one column, the Collective as a pack: one to starboard, the next to port
            int to = Hand || nth % 2 == 0 ? _round : -_round;
            long aside = FlankOutMm + (Hand ? nth : nth / 2) * BesideMm; nth++;
            var turn = Spot(s.Class, Off(_way / 2, to * aside));
            var end = Spot(s.Class, Off(_way, to * aside / 2));
            Send(s, end, null, turn);
        }
    }

    private void PickFlank()
    {
        _flank.Clear();
        long cost = 0, all = _p.Big.Sum(s => (long)s.Class.Cost);
        foreach (var s in _p.Big.OrderByDescending(s => s.Class.TopSpeed).ThenBy(s => s.Id))
        {
            if (_flank.Count > 0 && (cost + s.Class.Cost) * 100 > all * (Hand ? FlankPercent : PackPercent) || _flank.Count == _p.Big.Count - 1) break;
            _flank.Add(s.Id); cost += s.Class.Cost;
        }
        if (_flank.Count == 0) foreach (var s in _p.Small.Take(Math.Max(2, _p.Small.Count / 2))) _flank.Add(s.Id);                 // one big ship: the small ones go round
        else foreach (var s in _p.Small.Skip(1).Where((_, i) => i % 2 == 1)) _flank.Add(s.Id);
    }

    /// <summary>To starboard or to port of the straight way: where rocks and clouds hide the ships that go round. rule: m7-space-battle §30.3 (Flank)</summary>
    private int BetterSide()
    {
        long right = 0;
        var scene = _p.View.Scene;
        foreach (var c in scene.RockCircles.Concat(scene.Gas.SelectMany(g => g.Circles)))
        {
            var (along, aside) = Where((c.X, c.Y));
            if (along < 0 || along > _way || Math.Abs(aside) < HideRockMm || Math.Abs(aside) > FlankOutMm) continue;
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
                    .Select(h => ((long X, long Y)?)h).FirstOrDefault() ?? Spot(s.Class, (s.Motion.Xmm, s.Motion.Ymm));
                Send(s, place, SpaceMath.Direction(Off(_way * TheirWayPercent / 100, 0).X - place.X, Off(_way * TheirWayPercent / 100, 0).Y - place.Y));
                if (s.Behaviour != SpaceBehaviour.Passive) _orders.Add(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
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

    /// <summary>These ships side by side across the way, so far along it. The order in the line is the one they have now: nobody crosses a friend's bow.</summary>
    private void Line(List<ShipView> ships, long along, long aside)
    {
        var line = ships.Where(s => !Picture.Drifts(s)).OrderBy(s => Where((s.Motion.Xmm, s.Motion.Ymm)).Aside).ThenBy(s => s.Id).ToList();
        for (int i = 0; i < line.Count; i++)
            Send(line[i], Spot(line[i].Class, Off(along, aside + (2 * i - line.Count + 1) * BesideMm / 2)), line[i].Class.SideOn ? null : _axis);
    }

    /// <summary>The small ones: two look round the corners in front, the others stay with the big ones. rule: m7-space-battle §30.5</summary>
    private void Screen(long along)
    {
        int nth = 0, scouts = _p.Small.Count > 1 ? Math.Min(Scouts, (_p.Small.Count + 1) / 2) : 0;
        foreach (var s in _p.Small)
        {
            if (_flank.Contains(s.Id)) continue;
            if (nth < scouts) Send(s, Spot(s.Class, Off(Math.Min(_way, along + ScoutAheadMm), (2 * nth - scouts + 1) * ScoutBesideMm)), null);
            else if (_p.Big.Count > 0) Beside(s, _p.Big[nth % _p.Big.Count]);
            nth++;
        }
    }

    private void Beside(ShipView s, ShipView friend)
    {
        if (Picture.Drifts(s) || s.Id == friend.Id || s.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == friend.Id) return;
        Give(SpaceOrder.Escort(s.Id, friend.Id, Place(s, friend)));
    }

    /// <summary>Sends a ship there, unless it is on its way already.</summary>
    private void Send(ShipView s, (long X, long Y) to, int? facing, params (long X, long Y)[] by)
    {
        if (Picture.Drifts(s)) return;
        if (_sentTo.TryGetValue(s.Id, out var had) && SpaceMath.Length(had.X - to.X, had.Y - to.Y) < NewPlaceMm && s.Order?.Kind == SpaceOrderKind.Move) return;
        if (Picture.Far(s.Motion, to) < DoneMm && s.Order == null) return;
        _sentTo[s.Id] = to;
        Give(SpaceOrder.Move(s.Id, by.Append(to).ToArray()) with { Facing = facing });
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

    /// <summary>The nearest place to this one where the ship has room.</summary>
    private (long X, long Y) Spot(SpaceClass c, (long X, long Y) p)
    {
        long most = _p.View.Scene.RadiusMm - 2 * EdgeSpareMm, far = SpaceMath.Length(p.X, p.Y);
        if (far > most) p = (p.X * most / far, p.Y * most / far);
        if (Free(c, p)) return p;
        for (long r = SpotStepMm; r <= SpotToMm; r += SpotStepMm)
            for (int k = 0; k < 16; k++)
            {
                int h = SpaceMath.Turn / 16 * k;
                (long X, long Y) q = (p.X + SpaceMath.Scale(r, SpaceMath.Sin(h)), p.Y + SpaceMath.Scale(r, SpaceMath.Cos(h)));
                if (Free(c, q)) return q;
            }
        return p;
    }
}
