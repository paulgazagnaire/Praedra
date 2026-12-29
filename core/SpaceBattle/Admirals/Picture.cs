using Praedra.Core.Battle;

namespace Praedra.Core.SpaceBattle;

/// <summary>An enemy as this side knows it: as it is when it is in sight, else as it was when it was seen last. Millimetres and thousandths. rule: m7-space-battle §30.1</summary>
internal sealed class Known
{
    public required int Id { get; init; }
    public required SpaceClass Class { get; init; }
    public Motion M;
    public long Hull, Shield;
    public int WeaponHits, EngineHits;
    /// <summary>The tick in which its shield is warm, as far as this side knows; 0: it is; -1: it is cold until it fights. rule: m7-space-battle §12.12</summary>
    public int WarmAt;
    /// <summary>The tick in which it was in sight last; 0: only the place where it came out of the Deep is known.</summary>
    public int SeenAt;
    public bool Seen, Leaving;
    /// <summary>The own ship it seems to go for, read off how it flies; -1 when nothing speaks for one.</summary>
    public int After = -1;
    public readonly SortedDictionary<int, int> Signs = new(); // by own ship: how much speaks for that one
    /// <summary>Since when it has not moved, as far as this side saw; -1 = it moves. rule: m7-space-battle §30.1</summary>
    public int StillFrom = -1;
    public bool Drifts => EngineHits >= Flight.EnginesOut;
    public Fighting Fighting => new(Class, Hull, Shield, WeaponHits);
}

/// <summary>
/// What one side knows, put in order each time its admiral thinks. It is made from the view of that side and from nothing else, so the admiral can know no more than a player in its place.
/// rule: m7-space-battle §30.1
/// </summary>
internal sealed class Picture
{
    // whom an enemy goes for. rule: m7-space-battle §30.1
    private const int SignFull = 180, SignPerDegree = 4, SignLeast = 60; // points for a nose that is right on a ship, what each degree beside it costs, and what it takes to believe it
    private const int SignKeep = 3, SignOf = 4;                          // what was seen before counts three quarters
    private const long FlankSpareMm = 300_000;                           // the hulls reach out from their middles: so much further than its longest gun a side-on ship has its flank on its target
    private const long SignNearMm = 4_000_000, SignHalfMm = 2_000_000;
    private const int StillPercent = 5, StillTicks = 150;                // slower than this for so long: it lies there and waits
    private const int DriftTicks = 100;                                  // out of sight it is taken to fly on as it did for so long

    private readonly int _side;
    private readonly SortedDictionary<int, Known> _known = new();
    private readonly SortedSet<int> _met = new(); // every enemy it has ever known of

    public Picture(int side) => _side = side;

    public SpaceView View { get; private set; } = null!;
    public int Tick => View.Tick;
    /// <summary>Own ships that still have a gun: all, those with guns that hurt a shield, the small ones.</summary>
    public readonly List<ShipView> Own = new(), Big = new(), Small = new();
    /// <summary>Own ships that do not fight: without a gun, or there to carry squadrons.</summary>
    public readonly List<ShipView> Spent = new();
    /// <summary>The enemies it knows of, and those it has in sight, by id.</summary>
    public readonly List<Known> Foes = new(), Seen = new();
    /// <summary>
    /// More of them may wait in the Deep, and one of those that were here is gone, so the next one is on its way. Nobody is told how many wait: it has counted eight in the campaign, which alone has bigger fleets
    /// (its scenes alone have a limit for squadrons), or seen a ninth one come. rule: m7-space-battle §30.6, §32.2
    /// </summary>
    public bool MoreCome => Foes.Count < _met.Count && _met.Count >= SpaceFleet.MostShips + (View.Scene.MostSquadrons > 0 ? 0 : 1);

    public void Look(SpaceView v)
    {
        View = v;
        Own.Clear(); Big.Clear(); Small.Clear(); Spent.Clear(); Foes.Clear(); Seen.Clear();
        foreach (var s in v.Ships)
        {
            if (s.Side != _side) continue;
            if (!Armed(s) || s.Class.Small && s.Class.Hangar > 0) { Spent.Add(s); continue; }
            Own.Add(s); (s.Class.Small ? Small : Big).Add(s);
        }
        // a carrier stays behind the others as long as there are others. rule: m7-space-battle §30.5
        if (Big.Exists(s => !Carrier(s.Class))) foreach (var s in Big.FindAll(s => Carrier(s.Class))) { Big.Remove(s); Own.Remove(s); Spent.Add(s); }
        foreach (var k in _known.Values) k.Seen = false;
        foreach (var e in v.Ships)
        {
            if (e.Side == _side) continue;
            if (!_known.TryGetValue(e.Id, out var k)) _known[e.Id] = k = new Known { Id = e.Id, Class = e.Class };
            k.M = e.Motion; k.Hull = e.Hull; k.Shield = e.Shield; k.WarmAt = e.WarmAt; k.WeaponHits = e.Systems[(int)SpaceSystem.Weapons]; k.EngineHits = e.Systems[(int)SpaceSystem.Engines];
            k.SeenAt = v.Tick; k.Seen = true; k.Leaving = e.Leaving;
            k.StillFrom = e.Motion.Speed * 100 > e.Class.TopSpeed * StillPercent ? -1 : k.StillFrom < 0 ? v.Tick : k.StillFrom;
        }
        var gone = new List<int>();
        foreach (var k in _known.Values)
        {
            if (k.Seen) continue;
            if (v.Marks.FirstOrDefault(m => m.Id == k.Id) is not { } m) { gone.Add(k.Id); continue; } // destroyed, left, or not where it was
            Remember(k, m, v.Tick);
        }
        foreach (int id in gone) _known.Remove(id);
        foreach (var m in v.Marks)
        {
            if (_known.ContainsKey(m.Id)) continue;
            var k = _known[m.Id] = new Known { Id = m.Id, Class = m.Class, Hull = m.Class.HullMilli, Shield = m.Class.ShieldMilli };
            if (v.Scene.ComesCold(1 - _side, v.Data.Params)) { k.WarmAt = -1; k.Shield = k.Shield * v.Data.Params.ColdShieldPercent / 100; } // out of the Deep, and it has not fought yet. rule: m7-space-battle §12.12
            Remember(k, m, v.Tick);
        }
        _met.UnionWith(_known.Keys);
        foreach (var k in _known.Values)
        {
            if (k.Seen) { Read(k); Seen.Add(k); }
            Foes.Add(k);
        }
    }

    private static void Remember(Known k, MarkView m, int tick)
    {
        k.M = m.Motion; k.SeenAt = m.Tick;
        int away = m.Tick > 0 ? Math.Min(tick - m.Tick, DriftTicks) : 0;
        k.M.X += m.Motion.VX * away; k.M.Y += m.Motion.VY * away;
        // its shield comes back while nobody looks
        if (tick - m.Tick > DriftTicks && k.WarmAt >= 0 && tick >= k.WarmAt) k.Shield = Math.Max(k.Shield, SpaceDamage.ShieldCap(k.Class, k.Hull));
    }

    /// <summary>Whom it goes for: a bow-on ship has its nose on its target, a side-on one too while it is far off, and its flank when it is near. rule: m7-space-battle §30.1</summary>
    private void Read(Known k)
    {
        int best = -1, most = SignLeast;
        foreach (var s in Own)
        {
            long d = Far(k.M, s.Motion);
            int off = Math.Abs(SpaceMath.Delta(k.M.H, Way(k.M, s.Motion))) / SpaceMath.Degree;
            if (k.Class.SideOn && d < k.Class.LongReachMm + FlankSpareMm) off = Math.Abs(off - 90);
            int now = (int)(Math.Max(0, SignFull - SignPerDegree * off) * SignNearMm / (d + SignHalfMm));
            int points = k.Signs.TryGetValue(s.Id, out int had) ? (had * SignKeep + now) / SignOf : now;
            k.Signs[s.Id] = points;
            if (points > most) (best, most) = (s.Id, points);
        }
        k.After = best;
    }

    /// <summary>There to carry squadrons, not to stand in the line. rule: m7-space-battle §20.3, §30.5</summary>
    public static bool Carrier(SpaceClass c) => c.Size is SizeClass.Small or SizeClass.Medium && c.Hangar >= CarrierFrom;
    private const int CarrierFrom = 4;

    public Known? Foe(int id) => _known.GetValueOrDefault(id);
    /// <summary>It lies still and lets them come. rule: m7-space-battle §30.1</summary>
    public bool Waits(Known k) => k.StillFrom >= 0 && Tick - k.StillFrom >= StillTicks;
    public ShipView? Mine(int id) { foreach (var s in Own) if (s.Id == id) return s; return null; }

    public static bool Armed(ShipView s) { foreach (var g in s.Guns) if (g.ShellsLeft > 0) return true; return false; }
    public static bool Drifts(ShipView s) => SimpleEnemy.Drifts(s);
    public static long Far(in Motion a, in Motion b) => SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm);
    public static long Far(in Motion a, (long X, long Y) b) => SpaceMath.Length(a.Xmm - b.X, a.Ymm - b.Y);
    public static int Way(in Motion a, in Motion b) => SpaceMath.Direction(b.Xmm - a.Xmm, b.Ymm - a.Ymm);

    /// <summary>The middle of these places.</summary>
    public static (long X, long Y) Middle(IEnumerable<Motion> all)
    {
        long x = 0, y = 0; int n = 0;
        foreach (var m in all) { x += m.Xmm; y += m.Ymm; n++; }
        return n == 0 ? (0, 0) : (x / n, y / n);
    }
}
