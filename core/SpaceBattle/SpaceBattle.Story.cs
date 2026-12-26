namespace Praedra.Core.SpaceBattle;

/// <summary>
/// What a side paid most for, or what brought it most. Mistakes: Ignored = nobody fired at an enemy that did damage all the time; Alone = a ship died with no friend near enough to help; FewGuns =
/// an enemy stood where a big ship has few guns; IntoGuns = squadrons shot down while the shield of their target was up; Engines = the engines of a big ship were shot at from behind; CameBack = a shield was
/// broken, everybody let go, and it mended; Swarmed = several enemies on one ship, and it was gone; Bombed = squadrons
/// at a ship whose shield was down; Swept = the closing
/// edge took ships that waited. Good
/// moves: Together = several ships on one enemy, and it was gone; Kept = a small ship kept small enemies off a big friend; Struck = squadrons at a ship without a shield; WhereFewGuns = a big
/// ship stood where the enemy has few guns. rule: m7-space-battle §15.7
/// </summary>
public enum StoryKind { Ignored, Alone, FewGuns, IntoGuns, Engines, CameBack, Swarmed, Bombed, Swept, Together, Kept, Struck, WhereFewGuns }

/// <summary>One sentence of the card at the end, in numbers. rule: m7-space-battle §15.7</summary>
/// <param name="Own">The ship of the side that is told: who paid for it, or who did it. For squadrons their carrier, -1 when they have none.</param>
/// <param name="Enemy">The enemy ship it is about.</param>
/// <param name="Worth">What it cost or brought, in thousandths of a point of cost.</param>
/// <param name="Percent">Of all that the side it cost lost in the battle.</param>
public sealed record SpaceStory(StoryKind Kind, int Own, int Enemy, long Worth, int Percent)
{
    /// <summary>Ignored: the first and the last hit in the time in which nobody fired at it. Together and Swarmed: from the first hit to the end. Swept: when the first one was gone.</summary>
    public int From { get; init; }
    public int To { get; init; }
    /// <summary>Ignored: how much of the damage to <see cref="Own"/> was the work of this enemy, in the whole battle. Swarmed: at how many enemies the big ships of this side aimed meanwhile. Swept: 1 = shots had fallen before.</summary>
    public int Share { get; init; }
    /// <summary>Alone: the nearest big friend, and how far away it was. Kept: the big friend. Struck and Bombed: who broke the shield, -1 = nobody of theirs.</summary>
    public int Friend { get; init; } = -1;
    public long ApartMm { get; init; }
    /// <summary>FewGuns and WhereFewGuns: behind, or in front, else beside; for so many ticks; so many guns there, and so many on the best side.</summary>
    public bool Behind { get; init; }
    public bool Ahead { get; init; }
    public int Ticks { get; init; }
    public int Guns { get; init; }
    public int Of { get; init; }
    /// <summary>CameBack: times. IntoGuns, Struck and Bombed: squadrons. Engines: hits. Together, Swarmed and Swept: ships. Kept: 1 = most of them were squadrons, 0 = small ships.</summary>
    public int Count { get; init; }
}

// What decided a battle, for the card. Everything here is written down and read by nobody in the battle. rule: m7-space-battle §15.7
public sealed partial class SpaceBattle
{
    // DEFAULT. rule: m7-space-battle §15.7
    private const int TellsPercent = 8;             // of all that the side lost: less than this is not what the battle was about
    private const int IgnoredLeastTicks = 300;      // a shorter pause is the turrets swinging
    private const long AloneLeastMm = 2_500_000;    // a friend nearer than this was there
    private const int EngineHitPercent = 8;         // of what the ship is worth: four hits, and a third of it is gone
    private const int TogetherTicks = 900;          // from the first hit to the end, or it was no single blow
    private const int TheirsPercent = 50;           // their good work more than this side's mistake (Swarmed, Bombed): one of its own that cost as much comes first
    private const int KeptPercent = 200;            // small ships do little damage: what they keep away counts double

    /// <summary>A turn of shells that took hull. Arc: where the shooter stood, from the ship that was hit; Helped: a friend of that ship had the shooter in reach; Answered: one that could hurt it was
    /// still there; Near: the friend that counts, and how far off; Prey: at whom the ship that was hit fired last; Shield: of a squadron that was hit, the shield of its target was up.</summary>
    private readonly record struct Blow(int Tick, int By, int At, long Hull, GunArc Arc, bool Helped, bool Answered, int Near, long Apart, int Prey, int Target, bool Shield);
    private readonly List<Blow> _blows = new();
    private readonly List<(int Tick, int By, int At)> _engineHits = new();
    private readonly List<(int Tick, int At, long Hull)> _swept = new();
    private readonly SortedDictionary<int, List<int>> _shotAt = new();          // by ship: the ticks in which somebody fired at it
    private readonly SortedDictionary<int, List<int>> _aimedAt = new();         // the same, only what a big ship meant to hit
    private readonly SortedDictionary<int, int> _prey = new(), _shieldBy = new(); // by unit: at whom it fired last; by ship: who broke its shield last

    private void NoteShot(SpaceShip by, SpaceShip t, GunKind gun)
    {
        _prey[by.Id] = t.Id;
        if (t.Squadron != null) return;
        Note(_shotAt);
        if (Aims(by, t, gun)) Note(_aimedAt);

        void Note(SortedDictionary<int, List<int>> shots)
        {
            if (!shots.TryGetValue(t.Id, out var at)) shots[t.Id] = at = new();
            if (at.Count == 0 || at[^1] != Tick) at.Add(Tick);
        }
    }

    /// <summary>
    /// A big ship means to hit this one: the target of its attack, or without an attack whoever its main guns fire at. What the other guns and the CIWS take on the way is no choice of anybody's,
    /// and small ships break no shield. rule: m7-space-battle §15.7 (Swarmed)
    /// </summary>
    private static bool Aims(SpaceShip by, SpaceShip t, GunKind gun) =>
        by.Squadron == null && !by.Class.Small && (by.Order is { Kind: SpaceOrderKind.Attack } o ? o.Target == t.Id : gun != GunKind.Ciws);

    private void NoteBlow(SpaceShip by, SpaceShip t, long hull)
    {
        bool helped = false, answered = false; int near = -1; long apart = 0;
        foreach (var f in _ships)
        {
            if (f.Side != t.Side || f.Gone) continue;
            answered |= by.Squadron == null && CanHurt(f, by);
            if (f == t || f.Class.LongReachMm == 0) continue;
            helped |= Apart(f.M, by.M) <= f.Class.LongReachMm;
            if (f.Class.Small) continue; // "7 km from your Wasp" is no lesson: only a big friend could have saved it. rule: m7-space-battle §15.7 (Alone); QA-228
            long d = Apart(f.M, t.M);
            if (near < 0 || d < apart) (near, apart) = (f.Id, Math.Max(d, 0));
        }
        int target = t.Squadron != null && t.Order is { Kind: SpaceOrderKind.Attack } o && o.Target < _ships.Length ? o.Target : -1;
        _blows.Add(new Blow(Tick, by.Id, t.Id, hull, ArcTo(t.Fighting, t.M, by.Fighting, by.M), helped, answered, near, apart, _prey.GetValueOrDefault(t.Id, -1), target, target >= 0 && _ships[target].Shield > 0));
    }

    /// <summary>How much of a unit's hull another one has shot away, in thousandths of a point: for the account of a battle that is over.</summary>
    public long HullShot(int by, int at) => _blows.Where(b => b.By == by && b.At == at).Sum(b => b.Hull);

    private readonly SortedDictionary<int, (int Times, long Milli)> _mended = new(); // by ship: how often its shield came back after it was broken, and how much of it

    private void NoteMended(SpaceShip s, long milli, bool again) { var m = _mended.GetValueOrDefault(s.Id); _mended[s.Id] = (m.Times + (again ? 1 : 0), m.Milli + milli); }

    private long Worth(in Blow b) => Worth(b.At, b.Hull);
    private long Worth(int unit, long hull) => hull * 1000 * _units[unit].Class.Cost / Math.Max(1, _units[unit].Class.HullMilli);
    private int Ship(int unit) => _units[unit].Squadron is { } q ? q.Carrier : unit;
    private long Lost(int side) => _blows.Where(b => _units[b.At].Side == side).Sum(b => Worth(b)) + _swept.Where(s => _units[s.At].Side == side).Sum(s => Worth(s.At, s.Hull));

    /// <summary>The mistake this side paid most for; null when none of them is worth a sentence. rule: m7-space-battle §15.7</summary>
    public SpaceStory? MistakeOf(int side)
    {
        long lost = Lost(side);
        return Best(Ignored(side).Concat(Lonely(side)).Concat(Outgunned(side, false)).Concat(Wasted(side)).Concat(Lamed(side)).Concat(CameBack(side)).Concat(Swarmed(side)).Concat(Bombed(side)).Concat(Swept(side)), lost);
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
            if (alone.Count == 0 || alone[^1].Apart < AloneLeastMm || _blows.FindLast(b => b.At == s.Id) != alone[^1] || alone.Sum(b => b.Hull) * 2 < _blows.Where(b => b.At == s.Id).Sum(b => b.Hull)) continue; // others were there most of the time
            yield return new SpaceStory(StoryKind.Alone, s.Id, Ship(alone[^1].By), alone.Sum(b => Worth(b)), 0) { Friend = alone[^1].Near, ApartMm = alone[^1].Apart };
        }
    }

    /// <summary>
    /// Big enemies beside or behind a big ship of this side; only the part of the damage counts for which guns were missing there. A ship that shows its weak side to one enemy after the other
    /// makes one mistake: all of it counts, and the dearest enemy is named. Of the good moves each ship has its own.
    /// </summary>
    private IEnumerable<SpaceStory> Outgunned(int side, bool good) => WeakSidesOf(side).Select(w => new SpaceStory(good ? StoryKind.WhereFewGuns : StoryKind.FewGuns, good ? w.Enemy : w.Ship, good ? w.Ship : w.Enemy,
            _blows.Where(b => b.At == w.Ship && b.By == w.Enemy && b.Arc == GunArc.Stern == w.Behind).Sum(b => Worth(b) * Math.Max(0, w.Of - GunsOn(_ships[w.Ship].Class, b.Arc)) / w.Of), 0) { Behind = w.Behind, Ahead = w.Ahead, Ticks = w.Ticks, Guns = w.Guns, Of = w.Of })
        .Where(s => s.Worth > 0).GroupBy(s => s.Own).Select(g => g.MaxBy(s => s.Worth)! with { Worth = g.Sum(s => s.Worth) });

    private IEnumerable<SpaceStory> Wasted(int side) => _blows.Where(b => b.Shield && _units[b.At].Side == side && _units[b.At].Fate == ShipFate.Destroyed).GroupBy(b => b.Target).OrderBy(g => g.Key)
        .Select(g => new SpaceStory(StoryKind.IntoGuns, Ship(g.First().At), g.Key, g.Sum(b => Worth(b)), 0) { Count = g.Select(b => b.At).Distinct().Count() });

    private IEnumerable<SpaceStory> Lamed(int side) => _engineHits.Where(h => _units[h.At].Side == side && !_units[h.At].Class.Small).GroupBy(h => h.At).OrderBy(g => g.Key).Where(g => g.Count() > 1)
        .Select(g => new SpaceStory(StoryKind.Engines, g.Key, Ship(g.GroupBy(h => h.By).OrderByDescending(q => q.Count()).ThenBy(q => q.Key).First().Key), g.Count() * 1000L * _units[g.Key].Class.Cost * EngineHitPercent / 100, 0) { Count = g.Count() });

    /// <summary>Work for nothing, measured by what it would have done to a ship that has only a hull and a shield.</summary>
    private IEnumerable<SpaceStory> CameBack(int side) => _mended.Where(m => _units[m.Key] is { Squadron: null } e && e.Side != side)
        .Select(m => new SpaceStory(StoryKind.CameBack, Ship(_shieldBy[m.Key]), m.Key, m.Value.Milli * 1000 * _units[m.Key].Class.Cost / (_units[m.Key].Class.HullMilli + _units[m.Key].Class.ShieldMilli), 0) { Count = m.Value.Times });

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

    private IEnumerable<SpaceStory> Swept(int side) => _swept.Where(s => _units[s.At].Side == side).GroupBy(_ => side)
        .Select(g => new SpaceStory(StoryKind.Swept, g.MaxBy(s => _units[s.At].Class.Cost).At, -1, g.Sum(s => Worth(s.At, s.Hull)), 0) { From = g.Min(s => s.Tick), Share = FirstShot.Any(t => t >= 0 && t < g.Min(s => s.Tick)) ? 1 : 0, Count = g.Count() });

    /// <summary>The same against this side, with the number of enemies its big ships aimed at in that time.</summary>
    private IEnumerable<SpaceStory> Swarmed(int side) => Together(1 - side).Select(s => s with
    {
        Kind = StoryKind.Swarmed, Own = s.Enemy, Enemy = s.Own, Worth = s.Worth * TheirsPercent / 100, Share = _aimedAt.Count(a => _ships[a.Key].Side != side && a.Value.Any(t => t >= s.From && t <= s.To)),
    });

    private IEnumerable<SpaceStory> Kept(int side) => _blows.Where(b => _units[b.By] is { Squadron: null } s && s.Side == side && s.Class.Small && _units[b.At] is var e && (e.Squadron != null || e.Class.Small) && b.Prey >= 0 && b.Prey < _ships.Length && !_ships[b.Prey].Class.Small)
        .GroupBy(b => (b.By, b.Prey)).OrderBy(g => g.Key).Select(g => new SpaceStory(StoryKind.Kept, g.Key.By, g.GroupBy(b => Ship(b.At)).Where(q => q.Key >= 0).OrderByDescending(q => q.Sum(b => Worth(b))).ThenBy(q => q.Key).Select(q => q.Key).FirstOrDefault(-1), g.Sum(b => Worth(b)) * KeptPercent / 100, 0) { Friend = g.Key.Prey, Count = g.Count(b => _units[b.At].Squadron != null) * 2 > g.Count() ? 1 : 0 });

    /// <summary>The same against this side.</summary>
    private IEnumerable<SpaceStory> Bombed(int side) => Struck(1 - side).Select(s => s with { Kind = StoryKind.Bombed, Own = s.Enemy, Enemy = s.Own, Worth = s.Worth * TheirsPercent / 100 });

    private IEnumerable<SpaceStory> Struck(int side) => _blows.Where(b => _units[b.By] is { Squadron: not null } f && f.Side == side && _units[b.At].Squadron == null).GroupBy(b => b.At).OrderBy(g => g.Key)
        .Select(g => new SpaceStory(StoryKind.Struck, Ship(g.First().By), g.Key, g.Sum(b => Worth(b)), 0)
        {
            Friend = _shieldBy.TryGetValue(g.Key, out int who) && _units[who].Side == side ? Ship(who) : -1, Count = g.Select(b => b.By).Distinct().Count(),
            Share = (int)(100 * g.Sum(b => b.Hull) / Math.Max(1, _units[g.Key].Class.HullMilli)),
        });
}
