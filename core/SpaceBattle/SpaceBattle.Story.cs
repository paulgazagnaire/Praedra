namespace Praedra.Core.SpaceBattle;

/// <summary>
/// What a side paid most for, or what brought it most. Mistakes: Ignored = nobody fired at an enemy that did damage all the time; Alone = a ship died with no friend near enough to help; FewGuns =
/// an enemy stood where a big ship has few guns; IntoGuns = squadrons shot down while the shield of their target was up; Engines = the engines of a big ship were shot at from behind. Good
/// moves: Together = several ships on one enemy, and it was gone; Kept = a small ship kept small enemies off a big friend; Struck = squadrons at a ship without a shield; WhereFewGuns = a big
/// ship stood where the enemy has few guns. rule: m7-space-battle §15.7
/// </summary>
public enum StoryKind { Ignored, Alone, FewGuns, IntoGuns, Engines, Together, Kept, Struck, WhereFewGuns }

/// <summary>One sentence of the card at the end, in numbers. rule: m7-space-battle §15.7</summary>
/// <param name="Own">The ship of the side that is told: who paid for it, or who did it. For squadrons their carrier, -1 when they have none.</param>
/// <param name="Enemy">The enemy ship it is about.</param>
/// <param name="Worth">What it cost or brought, in thousandths of a point of cost.</param>
/// <param name="Percent">Of all that the side it cost lost in the battle.</param>
public sealed record SpaceStory(StoryKind Kind, int Own, int Enemy, long Worth, int Percent)
{
    /// <summary>Ignored: the first and the last hit in the time in which nobody fired at it. Together: from the first hit to the end.</summary>
    public int From { get; init; }
    public int To { get; init; }
    /// <summary>Ignored: how much of the damage to <see cref="Own"/> was the work of this enemy, in the whole battle.</summary>
    public int Share { get; init; }
    /// <summary>Alone: the nearest big friend, or the nearest of all, and how far away it was. Kept: the big friend. Struck: who broke the shield, -1 = nobody of this side.</summary>
    public int Friend { get; init; } = -1;
    public long ApartMm { get; init; }
    /// <summary>FewGuns and WhereFewGuns: behind, not beside; for so many ticks; so many guns there, and so many on the best side.</summary>
    public bool Behind { get; init; }
    public int Ticks { get; init; }
    public int Guns { get; init; }
    public int Of { get; init; }
    /// <summary>IntoGuns and Struck: squadrons. Engines: hits. Together: ships.</summary>
    public int Count { get; init; }
}

// What decided a battle, for the card. Everything here is written down and read by nobody in the battle. rule: m7-space-battle §15.7
public sealed partial class SpaceBattle
{
    // DEFAULT. rule: m7-space-battle §15.7
    private const int TellsPercent = 15;            // of all that the side lost: less than this is not what the battle was about
    private const int IgnoredLeastTicks = 300;      // a shorter pause is the turrets swinging
    private const long AloneLeastMm = 2_500_000;    // a friend nearer than this was there
    private const int EngineHitPercent = 8;         // of what the ship is worth: four hits, and a third of it is gone
    private const int TogetherTicks = 900;          // from the first hit to the end, or it was no single blow
    private const int KeptPercent = 200;            // small ships do little damage: what they keep away counts double

    /// <summary>A turn of shells that took hull. Arc: where the shooter stood, from the ship that was hit; Helped: a friend of that ship had the shooter in reach; Answered: one that could hurt it was
    /// still there; Near: the friend that counts, and how far off; Prey: at whom the ship that was hit fired last; Shield: of a squadron that was hit, the shield of its target was up.</summary>
    private readonly record struct Blow(int Tick, int By, int At, long Hull, GunArc Arc, bool Helped, bool Answered, int Near, long Apart, int Prey, int Target, bool Shield);
    private readonly List<Blow> _blows = new();
    private readonly List<(int Tick, int By, int At)> _engineHits = new();
    private readonly SortedDictionary<int, List<int>> _shotAt = new();          // by ship: the ticks in which somebody fired at it
    private readonly SortedDictionary<int, int> _prey = new(), _shieldBy = new(); // by unit: at whom it fired last; by ship: who broke its shield last

    private void NoteShot(SpaceShip by, SpaceShip t)
    {
        _prey[by.Id] = t.Id;
        if (t.Squadron != null) return;
        if (!_shotAt.TryGetValue(t.Id, out var at)) _shotAt[t.Id] = at = new();
        if (at.Count == 0 || at[^1] != Tick) at.Add(Tick);
    }

    private void NoteBlow(SpaceShip by, SpaceShip t, long hull)
    {
        bool helped = false, answered = false; int near = -1, big = -1; long apart = 0, bigApart = 0;
        foreach (var f in _ships)
        {
            if (f.Side != t.Side || f.Gone) continue;
            answered |= by.Squadron == null && CanHurt(f, by);
            if (f == t || f.Class.LongReachMm == 0) continue;
            helped |= Apart(f.M, by.M) <= f.Class.LongReachMm;
            long d = Apart(f.M, t.M);
            if (near < 0 || d < apart) (near, apart) = (f.Id, d);
            if (!f.Class.Small && (big < 0 || d < bigApart)) (big, bigApart) = (f.Id, d);
        }
        if (big >= 0) (near, apart) = (big, Math.Max(bigApart, 0));
        int target = t.Squadron != null && t.Order is { Kind: SpaceOrderKind.Attack } o && o.Target < _ships.Length ? o.Target : -1;
        _blows.Add(new Blow(Tick, by.Id, t.Id, hull, ArcTo(t.Fighting, t.M, by.Fighting, by.M), helped, answered, near, apart, _prey.GetValueOrDefault(t.Id, -1), target, target >= 0 && _ships[target].Shield > 0));
    }

    private long Worth(in Blow b) => b.Hull * 1000 * _units[b.At].Class.Cost / Math.Max(1, _units[b.At].Class.HullMilli);
    private int Ship(int unit) => _units[unit].Squadron is { } q ? q.Carrier : unit;
    private int MostGuns(int ship) => Enum.GetValues<GunArc>().Max(a => GunsOn(_ships[ship].Class, a));
    private long Lost(int side) => _blows.Where(b => _units[b.At].Side == side).Sum(b => Worth(b));

    /// <summary>The mistake this side paid most for; null when none of them is worth a sentence. rule: m7-space-battle §15.7</summary>
    public SpaceStory? MistakeOf(int side)
    {
        long lost = Lost(side);
        return Best(Ignored(side).Concat(Lonely(side)).Concat(Outgunned(side, false)).Concat(Wasted(side)).Concat(Lamed(side)), lost);
    }

    /// <summary>The good move that cost the other side most; null when none of them is worth a sentence. rule: m7-space-battle §15.7</summary>
    public SpaceStory? GoodMoveOf(int side)
    {
        long lost = Lost(1 - side);
        return Best(Together(side).Concat(Kept(side)).Concat(Struck(side)).Concat(Outgunned(1 - side, true)), lost);
    }

    /// <summary>The dearest one; of two that cost the same the one that comes first.</summary>
    private static SpaceStory? Best(IEnumerable<SpaceStory> all, long lost) =>
        lost <= 0 ? null : all.Select(s => s with { Percent = (int)Math.Min(100, 100 * s.Worth / lost) }).Where(s => s.Percent >= TellsPercent).MaxBy(s => s.Worth);

    private IEnumerable<SpaceStory> Ignored(int side)
    {
        foreach (var e in _ships.Where(e => e.Side != side))
        {
            var hits = _blows.Where(b => b.By == e.Id && _units[b.At].Squadron == null).ToList();
            if (hits.Count == 0) continue;
            var shots = _shotAt.GetValueOrDefault(e.Id) ?? new();
            for (int k = 0; k <= shots.Count; k++)
            {
                int from = k == 0 ? -1 : shots[k - 1], to = k == shots.Count ? int.MaxValue : shots[k];
                if (to - (long)from < IgnoredLeastTicks) continue;
                var quiet = hits.Where(b => b.Tick > from && b.Tick < to && b.Answered).ToList();
                if (quiet.Count == 0 || quiet[^1].Tick - quiet[0].Tick < IgnoredLeastTicks) continue;
                int at = hits.GroupBy(b => b.At).OrderByDescending(g => g.Sum(b => b.Hull)).ThenBy(g => g.Key).First().Key;
                yield return new SpaceStory(StoryKind.Ignored, at, e.Id, quiet.Sum(b => Worth(b)), 0)
                {
                    From = quiet[0].Tick, To = quiet[^1].Tick,
                    Share = (int)(100 * hits.Where(b => b.At == at).Sum(b => b.Hull) / Math.Max(1, _blows.Where(b => b.At == at).Sum(b => b.Hull))),
                };
            }
        }
    }

    private IEnumerable<SpaceStory> Lonely(int side)
    {
        foreach (var s in _ships.Where(s => s.Side == side && s.Fate == ShipFate.Destroyed))
        {
            var alone = _blows.Where(b => b.At == s.Id && !b.Helped && b.Near >= 0).ToList();
            if (alone.Count == 0 || alone[^1].Apart < AloneLeastMm || _blows.FindLast(b => b.At == s.Id) != alone[^1]) continue;
            yield return new SpaceStory(StoryKind.Alone, s.Id, Ship(alone[^1].By), alone.Sum(b => Worth(b)), 0) { Friend = alone[^1].Near, ApartMm = alone[^1].Apart };
        }
    }

    /// <summary>Big enemies beside or behind a big ship of this side; only the part of the damage counts for which guns were missing there.</summary>
    private IEnumerable<SpaceStory> Outgunned(int side, bool good)
    {
        foreach (var ((ship, enemy, behind), ticks) in _weak.Where(w => _ships[w.Key.Ship].Side == side))
        {
            int most = MostGuns(ship); long worth = 0; int guns = 0;
            foreach (var b in _blows.Where(b => b.At == ship && b.By == enemy && b.Arc == GunArc.Stern == behind))
                if (GunsOn(_ships[ship].Class, b.Arc) is var there && there < most) { worth += Worth(b) * (most - there) / most; guns = there; }
            if (worth > 0) yield return new SpaceStory(good ? StoryKind.WhereFewGuns : StoryKind.FewGuns, good ? enemy : ship, good ? ship : enemy, worth, 0) { Behind = behind, Ticks = ticks, Guns = guns, Of = most };
        }
    }

    private IEnumerable<SpaceStory> Wasted(int side) => _blows.Where(b => b.Shield && _units[b.At].Side == side && _units[b.At].Fate == ShipFate.Destroyed).GroupBy(b => b.Target).OrderBy(g => g.Key)
        .Select(g => new SpaceStory(StoryKind.IntoGuns, Ship(g.First().At), g.Key, g.Sum(b => Worth(b)), 0) { Count = g.Select(b => b.At).Distinct().Count() });

    private IEnumerable<SpaceStory> Lamed(int side) => _engineHits.Where(h => _units[h.At].Side == side && !_units[h.At].Class.Small).GroupBy(h => h.At).OrderBy(g => g.Key).Where(g => g.Count() > 1)
        .Select(g => new SpaceStory(StoryKind.Engines, g.Key, Ship(g.GroupBy(h => h.By).OrderByDescending(q => q.Count()).ThenBy(q => q.Key).First().Key), g.Count() * 1000L * _units[g.Key].Class.Cost * EngineHitPercent / 100, 0) { Count = g.Count() });

    private IEnumerable<SpaceStory> Together(int side)
    {
        foreach (var e in _ships.Where(e => e.Side != side && e.Fate == ShipFate.Destroyed))
        {
            var hits = _blows.Where(b => b.At == e.Id).ToList();
            var by = hits.GroupBy(b => Ship(b.By)).Where(g => g.Key >= 0).OrderByDescending(g => g.Sum(b => b.Hull)).ThenBy(g => g.Key).ToList();
            if (by.Count < 2 || hits[^1].Tick - hits[0].Tick > TogetherTicks || by[0].Sum(b => b.Hull) * 100 > hits.Sum(b => b.Hull) * 80) continue; // one of them did it alone
            yield return new SpaceStory(StoryKind.Together, by[0].Key, e.Id, hits.Sum(b => Worth(b)), 0) { From = hits[0].Tick, To = hits[^1].Tick, Count = by.Count, Friend = by[1].Key };
        }
    }

    private IEnumerable<SpaceStory> Kept(int side) => _blows.Where(b => _units[b.By] is { Squadron: null } s && s.Side == side && s.Class.Small && _units[b.At] is var e && (e.Squadron != null || e.Class.Small) && b.Prey >= 0 && b.Prey < _ships.Length && !_ships[b.Prey].Class.Small)
        .GroupBy(b => (b.By, b.Prey)).OrderBy(g => g.Key).Select(g => new SpaceStory(StoryKind.Kept, g.Key.By, g.GroupBy(b => Ship(b.At)).Where(q => q.Key >= 0).OrderByDescending(q => q.Sum(b => Worth(b))).ThenBy(q => q.Key).Select(q => q.Key).FirstOrDefault(-1), g.Sum(b => Worth(b)) * KeptPercent / 100, 0) { Friend = g.Key.Prey, Count = g.Count(b => _units[b.At].Squadron != null) * 2 > g.Count() ? 1 : 0 });

    private IEnumerable<SpaceStory> Struck(int side) => _blows.Where(b => _units[b.By] is { Squadron: not null } f && f.Side == side && _units[b.At].Squadron == null).GroupBy(b => b.At).OrderBy(g => g.Key)
        .Select(g => new SpaceStory(StoryKind.Struck, Ship(g.First().By), g.Key, g.Sum(b => Worth(b)), 0)
        {
            Friend = _shieldBy.TryGetValue(g.Key, out int who) && _units[who].Side == side ? Ship(who) : -1, Count = g.Select(b => b.By).Distinct().Count(),
            Share = (int)(100 * g.Sum(b => b.Hull) / Math.Max(1, _units[g.Key].Class.HullMilli)),
        });
}
