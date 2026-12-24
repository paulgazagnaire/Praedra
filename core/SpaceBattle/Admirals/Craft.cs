namespace Praedra.Core.SpaceBattle;

/// <summary>An enemy as this side knows it: seen now, or as it was when it was last seen. Millimetres and thousandths.</summary>
internal sealed class Foe_
{
    public required int Id { get; init; }
    public required SpaceClass Class { get; init; }
    public Motion M;
    public long Hull, Shield;
    public int WeaponHits, EngineHits;
    public int SeenAt;              // the tick in which it was seen last; 0 = only where it came out of the Deep
    public bool Seen, Leaving;
    public int LeavesAt = -1;
    public bool Known;              // it has been in sight once: hull and shield are more than a guess
    /// <summary>The own ship it seems to go for, read off how it flies: -1 when nothing speaks for one.</summary>
    public int After = -1;
    public readonly SortedDictionary<int, int> Points = new();
    public bool Drifts => EngineHits >= Flight.EnginesOut;
    public Fighting Fighting => new(Class, Hull, Shield, WeaponHits);
}

/// <summary>What one side knows, put in order once each time its admiral thinks. It reads the view of its side and nothing else. rule: m7-space-battle §20</summary>
internal sealed class Picture
{
    private const int KeepsTicks = 100;   // an enemy out of sight is taken to fly on as it did for so long

    private readonly int _side;
    private readonly SortedDictionary<int, Foe_> _foes = new();

    public Picture(int side) => _side = side;

    public SpaceView View = null!;
    public SpaceData Data => View.Data;
    public int Tick => View.Tick;
    public List<ShipView> Own = new(), Big = new(), Small = new();
    public List<Foe_> Foes = new();       // all it knows of
    public List<Foe_> Seen = new();

    public void Look(SpaceView v)
    {
        View = v;
        Own = v.Ships.Where(s => s.Side == _side).ToList();
        Big = Own.Where(s => !s.Class.Small && Armed(s)).ToList();
        Small = Own.Where(s => s.Class.Small && Armed(s)).ToList();
        foreach (var f in _foes.Values) f.Seen = false;
        foreach (var e in v.Ships)
        {
            if (e.Side == _side) continue;
            if (!_foes.TryGetValue(e.Id, out var f)) _foes[e.Id] = f = new Foe_ { Id = e.Id, Class = e.Class };
            f.M = e.Motion; f.Hull = e.Hull; f.Shield = e.Shield; f.WeaponHits = e.Systems[(int)SpaceSystem.Weapons]; f.EngineHits = e.Systems[(int)SpaceSystem.Engines];
            f.SeenAt = v.Tick; f.Seen = f.Known = true; f.Leaving = e.Leaving; f.LeavesAt = e.LeavesAt;
        }
        foreach (var m in v.Marks)
        {
            if (!_foes.TryGetValue(m.Id, out var f)) _foes[m.Id] = f = new Foe_ { Id = m.Id, Class = m.Class, Hull = m.Class.HullMilli, Shield = m.Class.ShieldMilli };
            if (f.Seen) continue;
            int away = Math.Min(v.Tick - m.Tick, KeepsTicks);
            f.M = m.Motion; f.SeenAt = m.Tick;
            if (m.Tick > 0) { f.M.X += m.Motion.VX * away; f.M.Y += m.Motion.VY * away; }
            f.Shield = Math.Min(SpaceDamage.ShieldCap(f.Class, f.Hull), f.Shield + f.Class.RegenMilli * Math.Max(0, v.Tick - m.Tick) / 10 / Math.Max(1, v.Tick - m.Tick)); // it comes back while nobody looks
        }
        var marks = v.Marks.Select(m => m.Id).ToHashSet();
        foreach (int id in _foes.Keys.ToList()) if (!_foes[id].Seen && !marks.Contains(id)) _foes.Remove(id); // destroyed, left, or gone from where it was
        Foes = _foes.Values.ToList();
        foreach (var f in Foes) if (f.Seen) Guess(f);
        Seen = Foes.Where(f => f.Seen).ToList();
    }

    /// <summary>Whom it goes for: a bow-on ship has its nose on its target, a side-on one too while it is far, and its flank when it is near. Each look counts a quarter, what was seen before the rest.</summary>
    private void Guess(Foe_ f)
    {
        const int all = 180, keep = 3, of = 4;
        int best = -1, most = all / 3;
        foreach (var s in Own)
        {
            long d = Far(f.M, s.Motion);
            int off = Math.Abs(SpaceMath.Delta(f.M.H, Way(f.M, s.Motion))) / SpaceMath.Degree;
            if (f.Class.SideOn && d * 100 < f.Class.GoodRangeMm * 135L) off = Math.Abs(off - 90);
            int now = Math.Max(0, all - 4 * off) * (int)(4_000_000 / Math.Max(4_000, d / 1000 + 2_000)) / 1000;
            int had = f.Points.TryGetValue(s.Id, out int h) ? h : now, points = (had * keep + now) / of;
            f.Points[s.Id] = points;
            if (points > most) (best, most) = (s.Id, points);
        }
        f.After = best;
    }

    public Foe_? Foe(int id) => _foes.GetValueOrDefault(id);

    public static bool Armed(ShipView s) => s.Guns.Any(g => g.ShellsLeft > 0);
    public static bool Drifts(ShipView s) => (s.State & 4) != 0;
    public static bool InGas(ShipView s) => (s.State & 1) != 0;
    public static long Far(in Motion a, in Motion b) => SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm);
    public static int Way(in Motion a, in Motion b) => SpaceMath.Direction(b.Xmm - a.Xmm, b.Ymm - a.Ymm);

    /// <summary>What its best side does to this target in a second: while the shield is up, and when it is down.</summary>
    public long Dps(in Fighting by, SpaceClass at, bool shield)
    {
        var t = new Fighting(at, at.HullMilli, shield ? at.ShieldMilli : 0, 0);
        long best = 0;
        foreach (var arc in Sides) best = Math.Max(best, SpaceDamage.PerSecond(Data, by, arc, t));
        return best;
    }

    private static readonly GunArc[] Sides = { GunArc.Bow, GunArc.Port };

    /// <summary>
    /// The damage a second that this ship can expect to do to that enemy over the next while when it turns its strong side to it: both fly on as they do, the nose comes round as fast as it
    /// can, and only the guns that bear and reach count. Shield up or down.
    /// </summary>
    public long Expects(ShipView s, Foe_ f, bool shield, int looks, int apart)
    {
        var t = new Fighting(f.Class, f.Hull, shield ? 1 : 0, 0);
        var by = s.Fighting;
        long sum = 0;
        int hull = (s.Class.LengthMm + f.Class.LengthMm) / 4;
        for (int i = 0; i < looks; i++)
        {
            long at = i * apart;
            long dx = f.M.Xmm + f.M.VX * at / 1000 - s.Motion.Xmm - s.Motion.VX * at / 1000, dy = f.M.Ymm + f.M.VY * at / 1000 - s.Motion.Ymm - s.Motion.VY * at / 1000;
            long gap = Math.Max(0, SpaceMath.Length(dx, dy) - hull);
            int way = SpaceMath.Direction(dx, dy), off = SpaceMath.Delta(s.Motion.H, way); // plus: to starboard
            long turns = at * SpaceMath.QuarterTurn / s.Class.QuarterTicks;
            if (s.Class.SideOn) { int want = off >= 0 ? SpaceMath.QuarterTurn : -SpaceMath.QuarterTurn; off = Comes(off, want, turns); }
            else off = Comes(off, 0, turns);
            var arc = Math.Abs(off) <= 45 * SpaceMath.Degree ? GunArc.Bow : Math.Abs(off) >= 135 * SpaceMath.Degree ? GunArc.Stern : off > 0 ? GunArc.Starboard : GunArc.Port;
            sum += SpaceDamage.PerSecond(Data, by, arc, t, gap);
        }
        return sum / looks;
        static int Comes(int off, int want, long turns) => off > want ? (int)Math.Max(want, off - turns) : (int)Math.Min(want, off + turns);
    }

    /// <summary>What a side can still do to the other: for each ship its damage a second against the mean enemy times what it can take, summed as Lanchester does for aimed fire.</summary>
    public static long Strength(Picture p, IEnumerable<Fighting> ships, IReadOnlyList<SpaceClass> against)
    {
        long fire = 0, life = 0;
        foreach (var s in ships)
        {
            long d = 0;
            foreach (var c in against) d += p.Dps(s, c, true) + p.Dps(s, c, false);
            if (against.Count > 0) d /= 2 * against.Count;
            fire += d; life += s.Hull + s.Shield;
        }
        return SpaceMath.Root(Math.Max(0, fire / 10)) * SpaceMath.Root(Math.Max(0, life / 10));
    }

    /// <summary>Can this place see that one: no rock in between.</summary>
    public bool Clear(long x1, long y1, long x2, long y2)
    {
        foreach (var c in View.Scene.RockCircles) if (Cuts(c, x1, y1, x2, y2)) return false;
        return true;
    }

    public static bool Cuts(in Circle c, long x1, long y1, long x2, long y2)
    {
        long dx = x2 - x1, dy = y2 - y1, len = Math.Max(1, SpaceMath.Length(dx, dy));
        long along = ((c.X - x1) * (dx / 1000) + (c.Y - y1) * (dy / 1000)) / (len / 1000 + 1);
        along = Math.Clamp(along, 0, len);
        long px = x1 + dx * (along / 100) / (len / 100 + 1), py = y1 + dy * (along / 100) / (len / 100 + 1);
        return SpaceMath.Length(c.X - px, c.Y - py) < c.R;
    }
}
