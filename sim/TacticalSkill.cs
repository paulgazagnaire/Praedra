using Praedra.Core.Clock;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

// `sim tactical skill`: the Admiral's skill rounds (reports 19, 20). A scripted "player policy" sits on top of the computer admiral (or replaces
// it, for the floor rows) for one side; the other side is the plain computer admiral. Wins and the cost trade, per policy, against the same
// row with no policy. Reads views only; gives only orders a player could give. Not game code: a measuring tool.
// Usage: sim tactical skill --row main|fair|cover|pin|<coll>/<hand> --policy none|scripted|nearest|rotate|pin|cover|wings-big|wings-squad|wings-hold|focus|refuse
//        [--battles N] [--hand X --coll Y --owner hand|collective|neutral --debris N]
internal static class TacticalSkill
{
    private sealed record RowDef(string Coll, string Hand, int Debris, Side? Owner);

    private static readonly Dictionary<string, RowDef> Rows = new()
    {
        ["main"] = new("Ark:2,Rake:2,Grudge:2,Wasp:2", "Mandate:2,Decree:3,Writ:4", 0, null),                        // 1.17x, Hand base about 43
        ["fair"] = new("Barricade,Rake:2,Shiv,Homeward,Wasp,Dodger,Fang:3,Swift:3,Breaker:2",
                       "Mandate:3,Decree:3,Injunction:2,Statute:2,Warrant:2,Sickle:6,Gleaner:4,Thresher:2", 8, null),  // the fair preset, 1.36x
        ["cover"] = new("Ark:2,Rake:2,Grudge:2,Wasp:2", "Mandate:2,Decree:3,Writ:4", 8, Side.Collective),           // the Hand attacks 8% debris
    };

    public static int Run(string[] a)
    {
        string row = "main", policy = "none", hand = "", coll = ""; int n = 200, debris = -1; Side? owner = null; bool ownerSet = false;
        for (int i = 0; i < a.Length; i++)
            switch (a[i])
            {
                case "--row": row = a[++i]; break;
                case "--policy": policy = a[++i]; break;
                case "--battles": n = int.Parse(a[++i]); break;
                case "--hand": hand = a[++i]; break;
                case "--coll": coll = a[++i]; break;
                case "--debris": debris = int.Parse(a[++i]); break;
                case "--owner": ownerSet = true; owner = a[++i] switch { "hand" => Side.Hand, "collective" => Side.Collective, _ => null }; break;
                default: throw new ArgumentException($"unknown option {a[i]}");
            }
        var r = Rows.TryGetValue(row, out var rd) ? rd : new RowDef("", "", 0, null);
        if (hand != "") r = r with { Hand = hand };
        if (coll != "") r = r with { Coll = coll };
        if (debris >= 0) r = r with { Debris = debris };
        if (ownerSet) r = r with { Owner = owner };
        Side ps = policy == "refuse" ? Side.Collective : Side.Hand;
        int pw = 0, ow = 0, nw = 0; double lostP = 0, lostO = 0; var trade = new List<double>(); int caps = 0, pLeft = 0, oLeft = 0;
        for (int s = 1; s <= n; s++)
        {
            var (res, pl, ol) = One(r, policy, ps, (ulong)s);
            Side os = ps == Side.Hand ? Side.Collective : Side.Hand;
            bool pWin = (ps == Side.Hand ? res.Summary.HandOutcome : res.Summary.CollectiveOutcome) == BattleOutcome.Victorious;
            bool oWin = (os == Side.Hand ? res.Summary.HandOutcome : res.Summary.CollectiveOutcome) == BattleOutcome.Victorious;
            if (pWin) pw++; else if (oWin) ow++; else nw++;
            double lp = TacticalPace.CostLost(res, ps), lo = TacticalPace.CostLost(res, os);
            lostP += lp; lostO += lo; trade.Add(lo - lp);
            if (res.EndedByCap) caps++;
            if (pl) pLeft++; if (ol) oLeft++;
        }
        trade.Sort();
        Console.WriteLine($"| {row} | {policy} ({ps}) | {n} | {pw} | {ow} | {nw} | {lostO / n:F0} / {lostP / n:F0} | {trade.Average():F0} ({trade[n / 4]:F0} / {trade[n / 2]:F0} / {trade[3 * n / 4]:F0}) | {trade.Count(x => x > 0)} | {pLeft} / {oLeft} | {caps} | {Refused} {string.Join(",", Why.Select(kv => kv.Key + ":" + kv.Value))} | {Beams} | {Acts / Math.Max(1, n)} |");
        return 0;
    }

    public static void Header() =>
        Console.WriteLine("| row | policy (side) | n | policy side wins | other wins | none | cost lost other / policy side | trade mean (quartiles) | policy side ahead in cost | left policy/other | caps |");

    private static int Refused, Beams;
    /// <summary>Env SKILL_ASET: ComputerAdmiralParams for the policy side's admiral only (e.g. HandLeaveRatio=0: it never leaves).</summary>
    private static readonly ComputerAdmiralParams? Aset = Environment.GetEnvironmentVariable("SKILL_ASET") is { Length: > 0 } x ? TacticalPace.With(new ComputerAdmiralParams(), x) : null;
    private static readonly SortedDictionary<string, int> Why = new(StringComparer.Ordinal);

    private static (TacticalResult R, bool PLeft, bool OLeft) One(RowDef r, string policy, Side ps, ulong seed)
    {
        var data = TacticalData.Default; var p = new TacticalParams();
        var setup = new TacticalSetup
        {
            Collective = TacticalPace.SideOf(r.Coll, Commander.Computer), Hand = TacticalPace.SideOf(r.Hand, Commander.Computer), Owner = r.Owner,
            FieldSeed = seed, BattleSeed = seed, DebrisPercent = r.Debris, KeepEvents = true,
        };
        Side os = ps == Side.Hand ? Side.Collective : Side.Hand;
        var other = new ComputerAdmiral(data, p, os);
        ComputerAdmiral? inner = null;
        ITacticalAdmiral pa;
        switch (policy)
        {
            case "none": pa = inner = new ComputerAdmiral(data, p, ps, Aset); break;
            case "scripted": pa = new ScriptedAdmiral(data, p); break;
            case "nearest": pa = new Nearest(); break;
            default:
                inner = new ComputerAdmiral(data, p, ps, Aset);
                Policy pol = policy switch
                {
                    "rotate" => new Rotate(), "aggressive" => new Aggro(), "pin" => new Pin(), "cover" => new Cover(), "focus" => new Focus(), "refuse" => new Refuse(),
                    "wings-big" => new Wings(0), "wings-squad" => new Wings(1), "wings-hold" => new Wings(2),
                    _ => throw new ArgumentException($"unknown policy {policy}"),
                };
                pol.Init(inner, data, p, ps);
                pa = new PolicyAdmiral(pol);
                break;
        }
        var b = ps == Side.Hand ? TacticalBattle.Create(setup, data, p, pa, other) : TacticalBattle.Create(setup, data, p, other, pa);
        var res = b.Run();
        var ev = b.DrainEvents(ps);
        Refused += ev.OfType<Praedra.Core.TacticalBattle.OrderRejected>().Count();
        foreach (var g in ev.OfType<Praedra.Core.TacticalBattle.OrderRejected>().GroupBy(x => x.Reason)) Why[g.Key] = Why.GetValueOrDefault(g.Key) + g.Count();
        Beams += b.DrainEvents(os).OfType<HoldBeamOn>().Count();
        return (res, inner != null && inner.Left > LeaveCase.None, other.Left > LeaveCase.None);
    }

    // ------------------------------------------------------------------ helpers

    private static bool Armed(UnitView u, TacticalData d) => d.Class(u.ClassName).HasWeapon && !(u.Hits is { Count: > 1 } h && h[1] >= 4);
    private static bool Moves(UnitView u, TacticalData d) =>
        u.HeldBy == -1 && (u.Hits is not { Count: > 3 } h || d.Class(u.ClassName).Sublight * (4 - Math.Min(h[3], 4)) / 4 > 0);
    private static int Dist(UnitView a, IReadOnlyList<Tile> b) => a.Tiles.Min(t => b.Min(x => Field.Steps(t, x)));
    private static Tile Mean(IEnumerable<UnitView> us)
    {
        var l = us.ToList();
        if (l.Count == 0) return new Tile(0, 0);
        return new Tile((int)Math.Round(l.Average(u => (double)u.Anchor.X)), (int)Math.Round(l.Average(u => (double)u.Anchor.Y)));
    }

    /// <summary>A sink that drops the inner admiral's orders for units the policy controls this beat (orders for other units pass).</summary>
    private sealed class FilterSink : IOrderSink
    {
        private readonly IOrderSink _s; private readonly Policy _p;
        public FilterSink(IOrderSink s, Policy p) { _s = s; _p = p; }
        public void Submit(TacticalOrder o)
        {
            var o2 = _p.Filter(o);
            if (o2 == null) return;
            if (o2.Units.Count == 0 && o2 is not BreakOffOrder) return;
            _s.Submit(o2);
        }
    }

    private sealed class CountSink : IOrderSink
    {
        private readonly IOrderSink _s; public CountSink(IOrderSink s) { _s = s; }
        public void Submit(TacticalOrder o) { Acts++; _s.Submit(o); }
    }
    private static int Acts;

    private sealed class PolicyAdmiral : ITacticalAdmiral
    {
        private readonly Policy _p;
        public PolicyAdmiral(Policy p) { _p = p; }
        public void Think(SideView view, IOrderSink orders)
        {
            _p.V = view;
            bool on = _p.Inner.Left == LeaveCase.None;
            if (on) _p.Before(view); else _p.Held.Clear();
            _p.Inner.Think(view, new FilterSink(orders, _p));
            if (on) _p.After(view, new CountSink(orders));
        }
        void ITacticalAdmiral.Attach(IAdmiralContext context) => ((ITacticalAdmiral)_p.Inner).Attach(context);
        void ITacticalAdmiral.Deploy(SideView view, IOrderSink orders) => ((ITacticalAdmiral)_p.Inner).Deploy(view, orders);
    }

    private abstract class Policy
    {
        public ComputerAdmiral Inner = null!; public TacticalData D = null!; public TacticalMath M = null!; public TacticalParams P = null!; public Side S;
        public SideView V = null!;
        /// <summary>Units the policy controls now: the inner admiral's orders for them are dropped.</summary>
        public readonly HashSet<int> Held = new();
        public void Init(ComputerAdmiral inner, TacticalData d, TacticalParams p, Side s) { Inner = inner; D = d; P = p; M = new TacticalMath(d, p); S = s; }
        public virtual void Before(SideView v) { }
        public virtual void After(SideView v, IOrderSink sink) { }
        public virtual TacticalOrder? Filter(TacticalOrder o)
        {
            if (Held.Count == 0 || o.Units.Count == 0) return o;
            var keep = o.Units.Where(id => !Held.Contains(id)).ToList();
            if (keep.Count == o.Units.Count) return o;
            if (keep.Count == 0) return null;
            return o switch
            {
                MoveOrder m => m with { Units = keep }, AttackOrder at => at with { Units = keep }, StopOrder st => st with { Units = keep },
                RetreatOrder => o, DefendOrder df => df with { Units = keep }, SetBehaviourOrder sb => sb with { Units = keep }, _ => o,
            };
        }
        protected bool CanHurt(UnitView u, UnitView e) => M.PerBattery(D.Class(u.ClassName), D.Class(e.ClassName), e.Shield > 0).Any(x => x > 0);
        protected static void Attack(IOrderSink sink, UnitView u, int target)
        {
            if (u.Order == OrderKind.Attack && u.OrderTarget == target) return;
            sink.Submit(new AttackOrder(new[] { u.Id }, target));
        }
        protected static void MoveTo(IOrderSink sink, UnitView u, Tile t)
        {
            if (u.Order == OrderKind.Move && u.Waypoints is { Count: > 0 } w && w[^1] == t) return;
            if (u.Anchor == t) return;
            sink.Submit(new MoveOrder(new[] { u.Id }, new[] { t }));
        }
        protected List<UnitView> Caps(SideView v) => v.Own.Where(u => !u.IsSquadron && u.Order != OrderKind.Retreat).ToList();
        protected List<UnitView> SeenCaps(SideView v) => v.Enemies.Where(e => !e.IsSquadron).ToList();
        /// <summary>The open tile nearest `want` outside every seen enemy's longest reach (plus margin); null if none.</summary>
        protected Tile? SafeTile(SideView v, UnitView u, Tile want, int margin)
        {
            var seen = SeenCaps(v);
            var debris = new HashSet<Tile>(v.KnownDebris);
            var taken = new HashSet<Tile>(v.Own.Where(o => !o.IsSquadron && o.Id != u.Id).SelectMany(o => o.Tiles));
            int R = v.D / 2 - 1;
            Tile? best = null; long bd = long.MaxValue;
            foreach (var t in Field.DiscTiles(R))
            {
                if (debris.Contains(t) || taken.Contains(t)) continue;
                if (seen.Any(e => e.Tiles.Min(x => Field.Steps(x, t)) <= Math.Max(1, D.Class(e.ClassName).LongestReach) + margin)) continue;
                long dd = Field.Dist2(t, want);
                if (dd < bd) { bd = dd; best = t; }
            }
            return best;
        }
    }

    // ------------------------------------------------------------------ floor: select all, attack the enemy nearest the fleet

    private sealed class Nearest : ITacticalAdmiral
    {
        public void Think(SideView v, IOrderSink sink)
        {
            var own = v.Own.Where(u => u.Order != OrderKind.Retreat && !(u.IsSquadron && u.Docked)).ToList();
            if (own.Count == 0) return;
            var c = Mean(own.Where(u => !u.IsSquadron));
            var targets = v.Enemies.Where(e => !e.IsSquadron).Select(e => (e.Id, T: e.Anchor)).Concat(v.Markers.Where(m => !D_.Class(m.ClassName).IsSquadron).Select(m => (m.Id, T: m.Anchor))).ToList();
            if (targets.Count == 0)
            {
                // nobody known: all move on the field's centre (the attacker's plain search)
                var go = own.Where(u => !u.IsSquadron && !(u.Order == OrderKind.Move) && u.Anchor != new Tile(0, 0)).ToList();
                if (go.Count > 0) sink.Submit(new MoveOrder(go.Select(u => u.Id).ToList(), new[] { new Tile(0, 0) }));
                return;
            }
            int t = targets.OrderBy(x => Field.Dist2(x.T, c)).ThenBy(x => x.Id).First().Id;
            var ids = own.Where(u => D_.Class(u.ClassName).HasWeapon && !(u.Order == OrderKind.Attack && u.OrderTarget == t)).Select(u => u.Id).ToList();
            if (ids.Count > 0) sink.Submit(new AttackOrder(ids, t));
        }
        private static readonly TacticalData D_ = TacticalData.Default;
    }

    // ------------------------------------------------------------------ the scripted admiral's behaviour on the computer admiral: Aggressive, not Defensive

    private sealed class Aggro : Policy
    {
        private bool _set;
        public override TacticalOrder? Filter(TacticalOrder o) => o is SetBehaviourOrder ? null : base.Filter(o);
        public override void After(SideView v, IOrderSink sink)
        {
            if (_set || v.Own.Count == 0) return;
            _set = true;
            sink.Submit(new SetBehaviourOrder(v.Own.Select(u => u.Id).ToList(), Behaviour.Aggressive));
        }
    }

    // ------------------------------------------------------------------ 1. rotate: shields down and hull under half, pull back until shields are back

    private sealed class Rotate : Policy
    {
        public override void Before(SideView v)
        {
            foreach (var u in Caps(v))
            {
                if (!Armed(u, D) || !Moves(u, D) || u.ShieldMax <= 0) { Held.Remove(u.Id); continue; }
                if (Held.Contains(u.Id)) { if (u.Shield * 10 >= u.ShieldMax * 9) Held.Remove(u.Id); continue; }
                if (u.Shield * 10 <= u.ShieldMax && u.Hull * 2 < u.HullMax && SeenCaps(v).Count > 0) Held.Add(u.Id);
            }
            Held.RemoveWhere(id => !v.Own.Any(u => u.Id == id && u.Order != OrderKind.Retreat));
        }
        public override void After(SideView v, IOrderSink sink)
        {
            var seen = SeenCaps(v);
            if (seen.Count == 0) return;
            var line = Caps(v).Where(u => !Held.Contains(u.Id)).ToList();
            var lm = Mean(line.Count > 0 ? line : Caps(v)); var em = Mean(seen);
            int d = Dirs.Toward(em, lm); // away from the enemy
            var dv = Dirs.Vec(d);
            var want = new Tile(lm.X + 3 * dv.X, lm.Y + 3 * dv.Y);
            foreach (var id in Held.ToList())
            {
                var u = v.Own.First(x => x.Id == id);
                if (seen.All(e => Dist(u, e.Tiles) > Math.Max(1, D.Class(e.ClassName).LongestReach) + 1))
                {
                    if (u.Order == OrderKind.Attack) sink.Submit(new StopOrder(new[] { u.Id }));
                    continue;
                }
                if (SafeTile(v, u, want, 1) is Tile t) MoveTo(sink, u, t);
            }
        }
    }

    // ------------------------------------------------------------------ 2. pin the out-ranger: the Edict holds a seen Rake, the line kills it

    private sealed class Pin : Policy
    {
        private int _pinned = -1;
        public override void After(SideView v, IOrderSink sink)
        {
            var holders = Caps(v).Where(u => D.Class(u.ClassName).HoldBeamPower >= P.HoldBeamMinPower && !(u.Hits is { Count: > 2 } h && h[2] > 0)).ToList();
            if (_pinned >= 0 && !v.Enemies.Any(e => e.Id == _pinned)) _pinned = -1;
            if (_pinned < 0)
                foreach (var hd in holders)
                {
                    var rake = v.Enemies.Where(e => e.ClassName == "Rake" && D.Class(e.ClassName).HullMilli < D.Class(hd.ClassName).HullMilli
                        && Dist(hd, e.Tiles) <= D.Class(hd.ClassName).HoldBeamReach).OrderBy(e => Dist(hd, e.Tiles)).ThenBy(e => e.Id).FirstOrDefault();
                    if (rake == null) continue;
                    if (hd.Holding != rake.Id) sink.Submit(new HoldBeamOrder(hd.Id, rake.Id));
                    _pinned = rake.Id;
                    break;
                }
            if (_pinned < 0) return;
            var t = v.Enemies.First(e => e.Id == _pinned);
            foreach (var u in Caps(v).Where(u => Armed(u, D) && u.Order != OrderKind.HoldBeam && CanHurt(u, t))) Attack(sink, u, _pinned);
        }
    }

    // ------------------------------------------------------------------ 3. cover approach: the attacker keeps known debris between it and the seen enemy

    private sealed class Cover : Policy
    {
        private bool _done;
        private bool Hidden(Tile t, SideView v, List<UnitView> seen, HashSet<Tile> debris) =>
            seen.All(e => e.Tiles.All(x => HexLine.Of(x - t).Inside.Any(o => debris.Contains(t + o))));
        public override void Before(SideView v)
        {
            Held.Clear();
            if (_done) return;
            var seen = SeenCaps(v); var caps = Caps(v).Where(u => Armed(u, D) && Moves(u, D)).ToList();
            if (seen.Count == 0 || caps.Count == 0) return;
            // inside own reach (any armed ship has a seen enemy within its reach) or shot at: the approach is over, the admiral fights
            if (caps.Any(u => seen.Any(e => Dist(u, e.Tiles) <= Math.Max(1, D.Class(u.ClassName).LongestReach)))) { _done = true; return; }
            foreach (var u in caps) Held.Add(u.Id);
        }
        public override void After(SideView v, IOrderSink sink)
        {
            if (_done || Held.Count == 0) return;
            var seen = SeenCaps(v); var caps = v.Own.Where(u => Held.Contains(u.Id)).ToList();
            var debris = new HashSet<Tile>(v.KnownDebris);
            var em = Mean(seen);
            int now = caps.Min(u => Dist(u, seen.SelectMany(e => e.Tiles).ToList()));
            // the hidden open tile nearest the enemy that is at least 2 steps nearer than the body is now; the body goes there together
            int R = v.D / 2 - 1; Tile? best = null; long bd = long.MaxValue;
            var taken = new HashSet<Tile>(v.Own.Where(o => !o.IsSquadron && !Held.Contains(o.Id)).SelectMany(o => o.Tiles));
            foreach (var t in Field.DiscTiles(R))
            {
                if (debris.Contains(t) || taken.Contains(t)) continue;
                int de = seen.Min(e => e.Tiles.Min(x => Field.Steps(x, t)));
                if (de > now - 2 || de < 3) continue;
                if (!Hidden(t, v, seen, debris)) continue;
                long dd = Field.Dist2(t, em) * 4 + Field.Dist2(t, Mean(caps));
                if (dd < bd) { bd = dd; best = t; }
            }
            if (best is not Tile g) { _done = true; Held.Clear(); return; } // no cover left: plain approach
            var go = caps.Where(u => !(u.Order == OrderKind.Move && u.Waypoints is { Count: > 0 } w && w[^1] == g)).ToList();
            if (go.Count > 0) sink.Submit(new MoveOrder(go.Select(u => u.Id).ToList(), new[] { g }));
        }
    }

    // ------------------------------------------------------------------ 4. fighters: (0) all on the biggest ship, (1) all on enemy squadrons first, (2) held aboard until the lines meet

    private sealed class Wings : Policy
    {
        private readonly int _k; private bool _met;
        public Wings(int k) { _k = k; }
        public override void Before(SideView v)
        {
            Held.Clear();
            var seen = SeenCaps(v);
            if (!_met && Caps(v).Any(u => seen.Any(e => Dist(u, e.Tiles) <= Math.Max(1, D.Class(u.ClassName).LongestReach)))) _met = true;
            bool take = _k switch { 0 => seen.Count > 0, 1 => v.Enemies.Any(e => e.IsSquadron), _ => !_met };
            if (!take) return;
            foreach (var q in v.Own.Where(q => q.IsSquadron)) Held.Add(q.Id);
        }
        public override TacticalOrder? Filter(TacticalOrder o)
        {
            if (_k == 2 && !_met && o is LaunchOrder) return null; // held aboard
            return base.Filter(o);
        }
        public override void After(SideView v, IOrderSink sink)
        {
            if (Held.Count == 0) return;
            var out_ = v.Own.Where(q => q.IsSquadron && !q.Docked && q.Order != OrderKind.Retreat).ToList();
            if (_k == 2)
            {
                // recall every carrier with squadrons out (once), until the lines meet
                foreach (var c in v.Own.Where(c => !c.IsSquadron && out_.Any(q => q.Carrier == c.Id) && !out_.Where(q => q.Carrier == c.Id).All(q => q.Order == OrderKind.Recall)))
                    sink.Submit(new RecallOrder(c.Id));
                return;
            }
            // launch everything docked
            foreach (var c in v.Own.Where(c => !c.IsSquadron && c.DockedSquadrons is { Count: > 0 } && c.LaunchTicksLeft < 0)) sink.Submit(new LaunchOrder(c.Id));
            int target;
            if (_k == 0)
            {
                var big = SeenCaps(v).OrderByDescending(e => D.Class(e.ClassName).Cost).ThenBy(e => e.Id).FirstOrDefault();
                if (big == null) return;
                target = big.Id;
                foreach (var q in out_) Attack(sink, q, target);
            }
            else
            {
                foreach (var q in out_)
                {
                    var es = v.Enemies.Where(e => e.IsSquadron).OrderBy(e => Field.Dist2(e.Anchor, q.Anchor)).ThenBy(e => e.Id).FirstOrDefault();
                    if (es != null) Attack(sink, q, es.Id);
                }
            }
        }
    }

    // ------------------------------------------------------------------ 5. focus by kill time now (shields as seen), re-ranked every beat

    private sealed class Focus : Policy
    {
        private int _t = -1; private long _tt = long.MaxValue;
        public override void After(SideView v, IOrderSink sink)
        {
            var line = Caps(v).Where(u => Armed(u, D) && u.Order != OrderKind.HoldBeam).ToList();
            var seen = SeenCaps(v);
            if (line.Count == 0 || seen.Count == 0) { _t = -1; return; }
            var mine = line.Select(u => new Fighting(D.Class(u.ClassName), u.Hull * 1000 / Math.Max(1, u.HullMax), u.Shield, u.Hits is { Count: > 1 } h ? h[1] : 0)).ToList();
            long Ttk(UnitView e)
            {
                // only guns that reach it now count: a ship out of everybody's reach is not a kill-time target
                var ef = new Fighting(D.Class(e.ClassName), e.Hull * 1000 / Math.Max(1, e.HullMax), e.Shield, 0);
                long dps = 0;
                for (int i = 0; i < line.Count; i++) if (Dist(line[i], e.Tiles) <= Math.Max(1, D.Class(line[i].ClassName).LongestReach)) dps += M.FacingDps(mine[i], ef);
                return dps <= 0 ? long.MaxValue : (e.Hull + e.Shield) * 1000 / dps;
            }
            var best = seen.Select(e => (E: e, T: Ttk(e))).Where(x => x.T < long.MaxValue).OrderBy(x => x.T).ThenBy(x => x.E.Id).FirstOrDefault();
            if (best.E == null) { _t = -1; return; } // nobody in reach: the admiral's own approach
            var cur = seen.FirstOrDefault(e => e.Id == _t);
            long curT = cur == null ? long.MaxValue : Ttk(cur);
            if (cur == null || best.T * 10 < curT * 7) { _t = best.E.Id; _tt = best.T; } // switch only for a clearly quicker kill
            var t = seen.First(e => e.Id == _t);
            foreach (var u in line.Where(u => CanHurt(u, t) && Dist(u, t.Tiles) <= Math.Max(1, D.Class(u.ClassName).LongestReach))) Attack(sink, u, _t);
        }
    }

    // ------------------------------------------------------------------ 6. refuse the brawl (Collective): Rakes hold at 7-8 hexes and step back, never inside 6

    private sealed class Refuse : Policy
    {
        public override void Before(SideView v)
        {
            Held.Clear();
            var seen = SeenCaps(v);
            if (seen.Count == 0) return;
            foreach (var u in Caps(v).Where(u => u.ClassName == "Rake" && Armed(u, D) && Moves(u, D)))
                if (seen.Min(e => Dist(u, e.Tiles)) <= 8) Held.Add(u.Id);
        }
        public override void After(SideView v, IOrderSink sink)
        {
            var seen = SeenCaps(v);
            foreach (var id in Held)
            {
                var u = v.Own.First(x => x.Id == id);
                int d = seen.Min(e => Dist(u, e.Tiles));
                if (d >= 7) { if (u.Order == OrderKind.Move || u.Order == OrderKind.Attack) sink.Submit(new StopOrder(new[] { u.Id })); continue; }
                // step back: the open tile 7-8 steps from every seen enemy nearest to it
                var debris = new HashSet<Tile>(v.KnownDebris);
                var taken = new HashSet<Tile>(v.Own.Where(o => !o.IsSquadron && o.Id != u.Id).SelectMany(o => o.Tiles));
                Tile? best = null; long bd = long.MaxValue;
                foreach (var t in Field.DiscTiles(v.D / 2 - 1))
                {
                    if (debris.Contains(t) || taken.Contains(t)) continue;
                    int de = seen.Min(e => e.Tiles.Min(x => Field.Steps(x, t)));
                    if (de < 7 || de > 8) continue;
                    long dd = Field.Dist2(t, u.Anchor);
                    if (dd < bd) { bd = dd; best = t; }
                }
                if (best is Tile g) MoveTo(sink, u, g);
            }
        }
    }
}
