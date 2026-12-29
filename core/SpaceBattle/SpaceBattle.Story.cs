namespace Praedra.Core.SpaceBattle;

/// <summary>
/// What a side paid most for, or what brought it most. Mistakes: Ignored = nobody fired at an enemy that did damage all the time; Alone = a ship died with no friend near enough to help; FewGuns =
/// an enemy stood where a big ship has few guns; IntoGuns = squadrons shot down while the shield of their target was up; Engines = small ones shot at the engines of a big ship from behind; NoEscort = the same in a fleet that had no
/// small ship to keep them off; CameBack = a shield was
/// broken, the ship that was told to attack was told to leave it, and it mended; Swarmed = several enemies on one ship, and it was gone; Bombed = squadrons
/// at a ship whose shield was down; Swept = the closing
/// edge took ships that waited. Good
/// moves: Together = several ships on one enemy, and it was gone; Kept = a small ship kept small enemies off a big friend; Struck = squadrons at a ship without a shield; WhereFewGuns = a big
/// ship stood where the enemy has few guns. rule: m7-space-battle §15.7
/// </summary>
public enum StoryKind { Ignored, Alone, FewGuns, IntoGuns, Engines, NoEscort, CameBack, Swarmed, Bombed, Swept, Together, Kept, Struck, WhereFewGuns }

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
    /// <summary>Alone: the nearest big friend, and how far away it was. Kept: the big friend. NoEscort: the big enemy that shot most off its hull, when it is gone, -1 = none. Struck and Bombed: who broke the shield, -1 = nobody of theirs. Ignored: the other enemy that all of this side's guns were on meanwhile, -1 = no such one.</summary>
    public int Friend { get; init; } = -1;
    /// <summary>What the player did himself, so that no advice tells him to do it. IntoGuns: most of them were told to go in, shield or not. CameBack: more than one ship let go.</summary>
    public bool Told { get; init; }
    public long ApartMm { get; init; }
    /// <summary>FewGuns and WhereFewGuns: behind, or in front, else beside; for so many ticks; so many guns there, and so many on the best side.</summary>
    public bool Behind { get; init; }
    public bool Ahead { get; init; }
    public int Ticks { get; init; }
    public int Guns { get; init; }
    public int Of { get; init; }
    /// <summary>CameBack: times, <see cref="From"/> the first time it was let go. IntoGuns, Struck and Bombed: squadrons. Engines: hits. NoEscort: so many of that class. Together, Swarmed and Swept: ships. Kept: 1 = most of them were squadrons, 0 = small ships.</summary>
    public int Count { get; init; }
}

public sealed partial record SpaceScene
{
    /// <summary>The fleets belong to the fight and nobody chose them: the card names no ship that somebody should have brought. rule: m7-space-battle §15.7 (No escort)</summary>
    public bool FleetsGiven { get; init; }
}

// What decided a battle, for the card. Everything here is written down and read by nobody in the battle. rule: m7-space-battle §15.7
public sealed partial class SpaceBattle
{
    // DEFAULT. rule: m7-space-battle §15.7
    private const int TellsPercent = 8;             // of all that the side lost: less than this is not what the battle was about
    private const int IgnoredLeastTicks = 300;      // a shorter pause is the turrets swinging
    private const long AloneLeastMm = 2_500_000;    // a friend nearer than this was there
    private const int EngineHitPercent = 8;         // of what the ship is worth: four hits, and a third of it is gone
    private const int TogetherTicks = 1200;         // from the first hit to the end, or it was no single blow; 900 while the guns did 60 of 100 (order 192: 45)
    private const int TheirsPercent = 50;           // their good work more than this side's mistake (Swarmed, Bombed): one of its own that cost as much comes first
    private const int NextTicks = 50;               // a player needs so long to say who is next (order 179)
    private const int KeptPercent = 200;            // small ships do little damage: what they keep away counts double

    /// <summary>A turn of shells that took hull. Arc: where the shooter stood, from the ship that was hit; Helped: a friend of that ship had the shooter in reach; Answered: one that could hurt it, and was neither flying off with its shield down nor adrift out of its reach, was
    /// still there, saw it, and nobody had the order to attack it; Near: the friend that counts, and how far off; Prey: at whom the ship that was hit fired last; Shield: of a squadron that was hit, it was
    /// at a target whose shield was up; Told: a squadron that was told to go in, shield or not, or a ship that was told to fly away from the shooter; Stuck: its engines are out; Faces: it attacks this enemy; Kept: see <see cref="IsKept"/>; All: the one enemy
    /// that all who could have answered had the order to attack, -1 = no such one.</summary>
    private readonly record struct Blow(int Tick, int By, int At, long Hull, GunArc Arc, bool Helped, bool Answered, int Near, long Apart, int Prey, int Target, bool Shield, bool Told, bool Stuck, bool Faces, bool Kept, int All)
    {
        /// <summary>See <see cref="TurnsAsItMust"/>.</summary>
        public bool Must => Told || Stuck || Faces;
    }
    private readonly List<Blow> _blows = new();
    private readonly List<(int By, int At, bool Kept, bool Small)> _engineHits = new(); // Small: by a small ship or a squadron, from behind
    private readonly List<(int Tick, int At, long Hull)> _swept = new();
    private readonly SortedDictionary<int, List<int>> _shotAt = new();          // by ship: the ticks in which somebody fired at it
    private readonly SortedDictionary<int, List<int>> _aimedAt = new();         // the same, only what a big ship meant to hit
    private readonly SortedDictionary<int, int> _prey = new(), _shieldBy = new(); // by unit: at whom it fired last; by ship: who broke its shield last
    private readonly SortedDictionary<int, int> _freeAt = new();                // by ship: when it was done with its last order
    private readonly SortedDictionary<int, bool> _placed = new();               // by ship: the last thing its player told it was a place, not an enemy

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
    /// nor whom it shoots at by itself in the moment after its order is done, before it is told who is next; and small ships break
    /// no shield. Nor whom a ship takes by itself when its enemy is gone: six ships sent at one Writ went on to two Decrees of their own will, and the card told the player off for shooting at two (order 223).
    /// Nor whom a ship fires at that was told to be at a place, to stop, to stay beside a friend or to go home: it shoots at whoever comes before its guns (the Admiral, 29 December, 04:00). One that was
    /// never told anything still counts: to leave it so is his doing. rule: m7-space-battle §15.7 (Swarmed)
    /// </summary>
    private bool Aims(SpaceShip by, SpaceShip t, GunKind gun) =>
        by.Squadron == null && !by.Class.Small && !by.OwnWill && !Unasked(by) && (by.Order is { Kind: SpaceOrderKind.Attack } o ? o.Target == t.Id : gun != GunKind.Ciws && !_placed.GetValueOrDefault(by.Id));

    /// <summary>What its player told it last, for the card. How it shall behave, or its field and its craft, says nothing about it. rule: m7-space-battle §15.7 (Swarmed)</summary>
    private void NoteTold(SpaceShip s, SpaceOrder order)
    {
        if (order.Kind is SpaceOrderKind.Attack or SpaceOrderKind.Move or SpaceOrderKind.Back or SpaceOrderKind.Stop or SpaceOrderKind.Escort or SpaceOrderKind.Retreat) _placed[s.Id] = order.Kind != SpaceOrderKind.Attack;
    }

    /// <summary>It has no order, for it is done with its last one or has just come out of the Deep, and nobody can have told it yet who is next: what it does in these seconds, and what it leaves undone, is no choice of its player's.
    /// rule: m7-space-battle §15.7 (order 179)</summary>
    private bool Unasked(SpaceShip s) => s.Order == null && Tick - _freeAt.GetValueOrDefault(s.Id, -NextTicks) < NextTicks;

    /// <summary>It does what it was told, and flies away from this enemy: home, or to a place that is further from it. A ship that was sent at it is not being saved: whether it goes there alone, or with
    /// its weak side to the guns, is its player's doing. rule: m7-space-battle §15.7 (order 179)</summary>
    private bool FliesOff(SpaceShip s, int from) => !s.OwnWill && (s.Order is { Kind: SpaceOrderKind.Retreat }
        || s.Order is { Kind: SpaceOrderKind.Move or SpaceOrderKind.Back, Points: { IsDefaultOrEmpty: false } way } && _units[from].M is var m && SpaceMath.Length(way[^1].X - m.Xmm, way[^1].Y - m.Ymm) > Apart(s.M, m));

    /// <summary>It was told to fly somewhere with its shield down, or not yet half back: whom it shoots at on the way, or does not, is nobody's choice. rule: m7-space-battle §15.7 (order 179)</summary>
    private static bool Saved(SpaceShip s) => s.Shield * 2 < s.Class.ShieldMilli && !s.OwnWill && s.Order is { Kind: SpaceOrderKind.Move or SpaceOrderKind.Back or SpaceOrderKind.Retreat };

    /// <summary>Which side it shows to this enemy is its own affair: it was told to fly away from it, it cannot turn, or it attacks that very enemy and picks its heading itself. rule: m7-space-battle §15.7 (Few guns)</summary>
    private bool TurnsAsItMust(SpaceShip s, int enemy) => s.EnginesOut || FliesOff(s, enemy) || Attacks(s, enemy);
    private static bool Attacks(SpaceShip s, int enemy) => s.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == enemy;

    private void NoteBlow(SpaceShip by, SpaceShip t, long hull)
    {
        bool helped = false, answered = false, chased = false, one = true; int near = -1, all = -1; long apart = 0;
        foreach (var f in _ships)
        {
            if (f.Side != t.Side || f.Gone) continue;
            int on = f.Order is { Kind: SpaceOrderKind.Attack } a ? a.Target : -1;
            chased |= on == by.Id; // it cannot get at it, but it was not forgotten
            if (by.Squadron == null && CanHurt(f, by) && !Saved(f) && !Unasked(f) && !(f.EnginesOut && Apart(f.M, by.M) > f.Class.LongReachMm)) /* one that drifts cannot go for it */ { answered = true; one &= on >= 0 && (all < 0 || all == on); all = on; }
            if (f == t || f.Class.LongReachMm == 0) continue;
            helped |= Apart(f.M, by.M) <= f.Class.LongReachMm;
            if (f.Class.Small) continue; // "7 km from your Wasp" is no lesson: only a big friend could have saved it. rule: m7-space-battle §15.7 (Alone); QA-228
            long d = Apart(f.M, t.M);
            if (near < 0 || d < apart) (near, apart) = (f.Id, Math.Max(d, 0));
        }
        int target = t.Squadron != null && t.Order is { Kind: SpaceOrderKind.Attack } o && o.Target < _ships.Length ? o.Target : -1;
        bool shield = target >= 0 && !t.Squadron!.Holds && _ships[target] is var e && e.Shield * 100 > e.Class.ShieldMilli * Data.Params.WingGoInPercent; // those that wait for it, or went in when it was as good as down, did it right
        bool told = t.Squadron?.Now ?? FliesOff(t, by.Id);
        _blows.Add(new Blow(Tick, by.Id, t.Id, hull, ArcTo(t.Fighting, t.M, by.Fighting, by.M), helped, answered && !chased && Seen(t.Side, by), near, apart, _prey.GetValueOrDefault(t.Id, -1), target, shield, told, t.EnginesOut, Attacks(t, by.Id), IsKept(t), one ? all : -1));
    }

    /// <summary>How much of a unit's hull another one has shot away, in thousandths of a point: for the account of a battle that is over.</summary>
    public long HullShot(int by, int at) => _blows.Where(b => b.By == by && b.At == at).Sum(b => b.Hull);

    /// <summary>A small ship escorts it already, or its side has none left that could: then nobody has to be told to give it one. rule: m7-space-battle §15.7 (Engines, Bombed)</summary>
    private bool IsKept(SpaceShip t)
    {
        bool any = false;
        foreach (var f in _ships)
        {
            if (f == t || f.Side != t.Side || f.Gone || f.EnginesOut || !f.Class.Small || !f.Armed) continue;
            if (f.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == t.Id) return true;
            any = true;
        }
        return !any;
    }

    private void NoteEngineHit(SpaceShip by, SpaceShip t) => _engineHits.Add((by.Id, t.Id, IsKept(t), (by.Squadron != null || by.Class.Small) && ArcTo(t.Fighting, t.M, by.Fighting, by.M) == GunArc.Stern));

    /// <summary>Whose guns broke the engines of this ship, hit by hit as they came, a carrier for its squadrons. For the card. rule: m7-space-battle §31.7</summary>
    public IReadOnlyList<int> EnginesShotBy(int ship) => _engineHits.Where(h => h.At == ship).Select(h => Ship(h.By)).Where(by => by >= 0).ToList();

    /// <summary>A ship was told to leave the enemy it had been told to attack. Next: whom it was told to attack instead, -1 = nobody. Open: a big ship, that enemy in its reach and without a shield.</summary>
    private readonly record struct LetGo(int Tick, int Ship, int Enemy, int Next, bool Open);
    private readonly List<LetGo> _letGo = new();
    private const int SlipTicks = 30; // an attack that is taken back within 3 s was never begun

    /// <summary>A broken shield came back. Since: when it had come back the time before. Held: a big ship still had the order to attack it. Milli: what it gained before anything hit it again.</summary>
    private readonly record struct Return(int Enemy, int Since, int Tick, bool Held, long Milli);
    private readonly List<Return> _returns = new();

    /// <summary>Before a ship takes an order from its side. Whoever is sent home has not changed its mind about the target: a beaten ship is to be saved. rule: m7-space-battle §15.7 (CameBack)</summary>
    private void NoteLetGo(SpaceShip s, SpaceOrder next)
    {
        // back at an enemy it had left: nobody has let go of that one, if its shield is still down. rule: m7-space-battle §15.7 (order 179)
        if (next.Kind == SpaceOrderKind.Attack) _letGo.RemoveAll(l => l.Ship == s.Id && l.Enemy == next.Target && !_returns.Any(r => r.Enemy == l.Enemy && r.Tick >= l.Tick));
        if (s.OwnWill || s.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target >= _ships.Length || _ships[o.Target] is not { Gone: false } t) return;
        if (next.Kind is SpaceOrderKind.Behaviour or SpaceOrderKind.Field or SpaceOrderKind.Retreat || next.Kind == SpaceOrderKind.Attack && next.Target == o.Target) return;
        // a ship whose own shield is down and that is told to fly off is to be saved; and an order of a second or two was a slip of the hand
        bool saved = s.Shield == 0 && next.Kind is (SpaceOrderKind.Move or SpaceOrderKind.Back), slip = Tick - s.ToldAt < SlipTicks;
        _letGo.Add(new LetGo(Tick, s.Id, t.Id, next.Kind == SpaceOrderKind.Attack ? next.Target : -1, !saved && !slip && !s.Class.Small && t.Shield == 0 && Seen(s.Side, t) && Apart(s.M, t.M) <= s.Class.LongReachMm));
    }

    private void NoteMended(SpaceShip s, long milli, bool again)
    {
        if (s.Squadron != null) return;
        int k = _returns.FindLastIndex(r => r.Enemy == s.Id);
        if (again) _returns.Add(new Return(s.Id, k < 0 ? -1 : _returns[k].Tick, Tick, _ships.Any(f => f.Side != s.Side && !f.Gone && !f.Class.Small && f.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == s.Id), milli));
        else if (k >= 0 && s.LastHit <= _returns[k].Tick) _returns[k] = _returns[k] with { Milli = _returns[k].Milli + milli };
    }

    /// <summary>It went for another enemy, stayed on that one, and that one is gone: well done.</summary>
    private bool PaidOff(LetGo l) => l.Next >= 0 && l.Next < _ships.Length && _ships[l.Next].Fate == ShipFate.Destroyed && !_letGo.Any(q => q.Ship == l.Ship && q.Enemy == l.Next && q.Tick >= l.Tick);

    private long Worth(in Blow b) => Worth(b.At, b.Hull);
    private long Worth(int unit, long hull) => hull * 1000 * _units[unit].Class.Cost / Math.Max(1, _units[unit].Class.HullMilli);
    private int Ship(int unit) => _units[unit].Squadron is { } q ? q.Carrier : unit;
    internal long Lost(int side) => _blows.Where(b => _units[b.At].Side == side).Sum(b => Worth(b)) + _swept.Where(s => _units[s.At].Side == side).Sum(s => Worth(s.At, s.Hull));

    /// <summary>The mistake this side paid most for, a missing escort before all others; null when none of them is worth a sentence. rule: m7-space-battle §15.7</summary>
    public SpaceStory? MistakeOf(int side) => StoppedAt(side) ?? Best(Unguarded(side), Lost(side)) ?? Best(MistakesOf(side), Lost(side));

    /// <summary>The ship this side had to get away lies there with dead engines: then it is about these, whatever else cost more hull. Null: no such end, or no small ship shot them out. rule: m7-space-battle §31.7 (order 224)</summary>
    private SpaceStory? StoppedAt(int side) => Result is { Reason: SpaceEndReason.Task } r && r.Winner == 1 - side && Scene.Task is { Kind: SpaceTaskKind.Escort } t && t.Side == side
        ? Lamed(side).FirstOrDefault(s => t.Ships.Contains(s.Own) && _ships[s.Own] is { EnginesOut: true, Fate: ShipFate.OnField }) is { } told ? told with { Percent = (int)Math.Min(100, 100 * told.Worth / Math.Max(1, Lost(side))) } : null : null;

    /// <summary>All of them, dear or not. Each one is something that side did or left undone, and that its ships could have done: the card blames nobody for what was not in their hands. rule: m7-space-battle §15.7 (order 179)</summary>
    internal IEnumerable<SpaceStory> MistakesOf(int side) =>
        Ignored(side).Concat(Lonely(side)).Concat(Outgunned(side, false)).Concat(Wasted(side)).Concat(Lamed(side)).Concat(CameBack(side)).Concat(Swarmed(side)).Concat(Bombed(side)).Concat(Swept(side));

    /// <summary>The good move that cost the other side most; null when none of them is worth a sentence. rule: m7-space-battle §15.7</summary>
    public SpaceStory? GoodMoveOf(int side)
    {
        long lost = Lost(1 - side);
        // whoever came for certain ships is praised for what he did to these, and not for the guards he shot on the way: they are what kept him from it. rule: m7-space-battle §15.7, §31.7 (order 224)
        var prey = Scene.Task is { Kind: SpaceTaskKind.Escort } t && t.Side != side ? t : null;
        return Best(Together(side).Concat(Kept(side)).Concat(Struck(side)).Concat(Outgunned(1 - side, true)).Where(s => s is not { Kind: StoryKind.WhereFewGuns, Behind: true } /* nobody is praised for standing behind: whoever goes there wins less (order 220: 46 of 96 and not 59), and behind one that flees stands everybody */ && (prey == null || s.Kind == StoryKind.Kept || prey.Ships.Contains(s.Enemy))), lost);
    }

    /// <summary>The dearest one; of two that cost the same the one that comes first.</summary>
    private static SpaceStory? Best(IEnumerable<SpaceStory> all, long lost) => WorthTelling(all, lost).MaxBy(s => s.Worth);
    internal static IEnumerable<SpaceStory> WorthTelling(IEnumerable<SpaceStory> all, long lost) =>
        lost <= 0 ? [] : all.Select(s => s with { Percent = (int)Math.Min(100, 100 * s.Worth / lost) }).Where(s => s.Percent >= TellsPercent);

    /// <summary>These hits in stretches in which somebody could have answered every one of them: a hit that nobody could answer ends one, for then it was not left alone all that time. rule: m7-space-battle §15.7 (Ignored)</summary>
    private List<List<Blow>> Unanswered(IEnumerable<Blow> hits)
    {
        var all = new List<List<Blow>> { new() };
        foreach (var b in hits)
            if (!b.Answered) all.Add(new());
            // all of them at one other enemy, until that one was gone, destroyed or driven off the field: that is how it is done, and no reproach. rule: m7-space-battle §15.7 (order 179, T748)
            else if (!(b.All >= 0 && b.All < _ships.Length && _ships[b.All].Fate != ShipFate.OnField)) all[^1].Add(b);
        return all.Where(l => l.Count > 0).ToList();
    }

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
                foreach (var quiet in Unanswered(hits.Where(b => b.Tick > from && b.Tick < to)))
                {
                    if (quiet[^1].Tick - quiet[0].Tick < IgnoredLeastTicks) continue;
                    int on = quiet[0].All >= 0 && quiet.All(b => b.All == quiet[0].All) ? quiet[0].All : -1;
                    // the one they were at did as much to them in that time: then they were at the right one. rule: m7-space-battle §15.7 (order 179)
                    if (on >= 0 && Done(on) >= Done(e.Id)) continue;
                    long Done(int by) => _blows.Where(b => Ship(b.By) == by && _units[b.At].Side == side && _units[b.At].Squadron == null && b.Tick >= quiet[0].Tick && b.Tick <= quiet[^1].Tick).Sum(b => Worth(b));
                    int at = hits.GroupBy(b => b.At).OrderByDescending(g => g.Sum(b => b.Hull)).ThenBy(g => g.Key).First().Key;
                    yield return new SpaceStory(StoryKind.Ignored, at, e.Id, quiet.Sum(b => Worth(b)), 0)
                    {
                        From = quiet[0].Tick, To = quiet[^1].Tick, Friend = on,
                        Share = (int)(100 * hits.Where(b => b.At == at).Sum(b => b.Hull) / Math.Max(1, _blows.Where(b => b.At == at).Sum(b => b.Hull))),
                    };
                }
            }
        }
    }

    private IEnumerable<SpaceStory> Lonely(int side)
    {
        foreach (var s in _ships.Where(s => s.Side == side && s.Fate == ShipFate.Destroyed))
        {
            var alone = _blows.Where(b => b.At == s.Id && !b.Helped && b.Near >= 0).ToList();
            if (alone.Count == 0 || alone[^1].Told || alone[^1].Apart < AloneLeastMm || _blows.FindLast(b => b.At == s.Id) != alone[^1] || alone.Sum(b => b.Hull) * 2 < _blows.Where(b => b.At == s.Id).Sum(b => b.Hull)) continue; // sent away on purpose, or others were there most of the time
            yield return new SpaceStory(StoryKind.Alone, s.Id, Ship(alone[^1].By), alone.Sum(b => Worth(b)), 0) { Friend = alone[^1].Near, ApartMm = alone[^1].Apart };
        }
    }

    /// <summary>
    /// Big enemies beside or behind a big ship of this side; only the part of the damage counts for which guns were missing there. A ship that shows its weak side to one enemy after the other
    /// makes one mistake: all of it counts, and the dearest enemy is named. As a mistake only while the ship was free to turn (<see cref="TurnsAsItMust"/>). Of the good moves each ship has its own.
    /// </summary>
    private IEnumerable<SpaceStory> Outgunned(int side, bool good) => WeakSidesOf(side).Where(w => good || w.Chosen > 0).Select(w => new SpaceStory(good ? StoryKind.WhereFewGuns : StoryKind.FewGuns, good ? w.Enemy : w.Ship, good ? w.Ship : w.Enemy,
            _blows.Where(b => b.At == w.Ship && b.By == w.Enemy && b.Arc == GunArc.Stern == w.Behind && (good || !b.Must)).Sum(b => Worth(b) * Math.Max(0, w.Of - GunsOn(_ships[w.Ship].Class, b.Arc)) / w.Of), 0) { Behind = w.Behind, Ahead = w.Ahead, Ticks = good ? w.Ticks : w.Chosen, Guns = w.Guns, Of = w.Of })
        .Where(s => s.Worth > 0).GroupBy(s => s.Own).Select(g => g.MaxBy(s => s.Worth)! with { Worth = g.Sum(s => s.Worth) });

    /// <summary>Only squadrons whose last blow fell while that shield was up.</summary>
    private IEnumerable<SpaceStory> Wasted(int side) => _blows.Where(b => b.Shield && _units[b.At].Side == side && _units[b.At].Fate == ShipFate.Destroyed && _blows.FindLast(q => q.At == b.At).Shield).GroupBy(b => b.Target).OrderBy(g => g.Key)
        .Select(g => new SpaceStory(StoryKind.IntoGuns, Ship(g.First().At), g.Key, g.Sum(b => Worth(b)), 0) { Count = g.Select(b => b.At).Distinct().Count(), Told = g.Where(b => b.Told).Sum(b => Worth(b)) * 2 >= g.Sum(b => Worth(b)) });

    /// <summary>Only what a small ship at its stern could have kept off. A hull that breaks open breaks engines too, whoever shot at it and from wherever (§12.8). rule: m7-space-battle §15.7 (Engines)</summary>
    private IEnumerable<SpaceStory> Lamed(int side) => _engineHits.Where(h => h.Small && !h.Kept && _units[h.At].Side == side && !_units[h.At].Class.Small).GroupBy(h => h.At).OrderBy(g => g.Key).Where(g => g.Count() > 1)
        .Select(g => new SpaceStory(StoryKind.Engines, g.Key, Ship(g.GroupBy(h => h.By).OrderByDescending(q => q.Count()).ThenBy(q => q.Key).First().Key), g.Count() * 1000L * _units[g.Key].Class.Cost * EngineHitPercent / 100, 0) { Count = g.Count() });

    /// <summary>
    /// The engines of a big ship were hit twice or more, most of it by small ships from behind, and its side never had an armed small ship to keep them off: that is the lesson, whatever else cost more (the
    /// Admiral, 26 December, 19:01). In 60 raids of five Wasps and a Rake the engines of a lone Mandate were out in 48, with one Writ beside it in 19. Nobody is told so who could not bring one, because the fight has its fleets. rule: m7-space-battle §15.7 (No escort)
    /// </summary>
    private IEnumerable<SpaceStory> Unguarded(int side)
    {
        if (Scene.FleetsGiven || _ships.Any(s => s.Side == side && Guards(s))) yield break;
        foreach (var g in _engineHits.Where(h => _units[h.At].Side == side && !_units[h.At].Class.Small).GroupBy(h => h.At).OrderBy(g => g.Key))
        {
            var small = g.Where(h => h.Small && _units[h.By].Squadron == null).GroupBy(h => _units[h.By].Class.Name).OrderByDescending(q => q.Count()).ThenBy(q => q.Key, StringComparer.Ordinal).ToList();
            if (g.Count() < 2 || small.Sum(q => q.Count()) * 2 <= g.Count()) continue;
            var hull = _blows.Where(b => b.At == g.Key).ToList();
            int most = _units[g.Key].Fate == ShipFate.Destroyed && hull.Count > 0 ? hull.GroupBy(b => Ship(b.By)).OrderByDescending(q => q.Sum(b => b.Hull)).ThenBy(q => q.Key).First().Key : -1;
            yield return new SpaceStory(StoryKind.NoEscort, g.Key, small[0].First().By, hull.Sum(b => Worth(b)), 0) { Friend = most >= 0 && !_units[most].Class.Small ? most : -1, Count = small[0].Select(h => h.By).Distinct().Count() };
        }

        static bool Guards(SpaceShip s) => s.Class.Small && s.Class.Troops == 0;
    }

    /// <summary>
    /// Work for nothing, measured by what it would have done to a ship that has only a hull and a shield. It counts when a big ship had been told to attack this enemy, was told to leave it while its shield
    /// was down, nobody big went on, and not when the one it went for instead was destroyed. That a shield mends by itself, behind a rock or out of reach, is nobody's mistake. (Order 179)
    /// </summary>
    private IEnumerable<SpaceStory> CameBack(int side) => _returns.Where(r => !r.Held && _units[r.Enemy].Side != side)
        .Select(r => (Back: r, By: _letGo.Where(l => l.Open && l.Enemy == r.Enemy && l.Tick > r.Since && l.Tick <= r.Tick && !PaidOff(l)).ToList())).Where(x => x.By.Count > 0).GroupBy(x => x.Back.Enemy).OrderBy(g => g.Key)
        .Select(g => new SpaceStory(StoryKind.CameBack, g.First().By[0].Ship, g.Key, g.Sum(x => x.Back.Milli) * 1000 * _units[g.Key].Class.Cost / (_units[g.Key].Class.HullMilli + _units[g.Key].Class.ShieldMilli), 0)
            { Count = g.Count(), From = g.First().By[0].Tick, Told = g.SelectMany(x => x.By).Select(l => l.Ship).Distinct().Count() > 1 });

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

    /// <summary>
    /// At how many enemies the big ships of this side aimed at the same time, between these ticks. One after the other is one at a time: whoever goes on to the next one when the first is gone has done
    /// what the card asks for, and is not told that his guns went at two. Back to an enemy that was left counts as both. rule: m7-space-battle §15.7 (Swarmed, order 179)
    /// </summary>
    private int AimedAtOnce(int side, int from, int to)
    {
        var spans = _aimedAt.Where(a => _ships[a.Key].Side != side).Select(a => a.Value.Where(t => t >= from && t <= to).ToList()).Where(t => t.Count > 0).Select(t => (First: t[0], Last: t[^1])).ToList();
        return spans.Select(s => spans.Count(o => o.First <= s.First && o.Last >= s.First)).DefaultIfEmpty(0).Max();
    }

    /// <summary>The same against this side, with the number of enemies its big ships aimed at at once in that time.</summary>
    private IEnumerable<SpaceStory> Swarmed(int side) => Together(1 - side).Select(s => s with
    {
        Kind = StoryKind.Swarmed, Own = s.Enemy, Enemy = s.Own, Worth = s.Worth * TheirsPercent / 100, Share = AimedAtOnce(side, s.From, s.To),
    });

    private IEnumerable<SpaceStory> Kept(int side) => _blows.Where(b => _units[b.By] is { Squadron: null } s && s.Side == side && s.Class.Small && _units[b.At] is var e && (e.Squadron != null || e.Class.Small) && b.Prey >= 0 && b.Prey < _ships.Length && !_ships[b.Prey].Class.Small)
        .GroupBy(b => (b.By, b.Prey)).OrderBy(g => g.Key).Select(g => new SpaceStory(StoryKind.Kept, g.Key.By, g.GroupBy(b => Ship(b.At)).Where(q => q.Key >= 0).OrderByDescending(q => q.Sum(b => Worth(b))).ThenBy(q => q.Key).Select(q => q.Key).FirstOrDefault(-1), g.Sum(b => Worth(b)) * KeptPercent / 100, 0) { Friend = g.Key.Prey, Count = g.Count(b => _units[b.At].Squadron != null) * 2 > g.Count() ? 1 : 0 });

    /// <summary>The same against a big ship of this side, while no small one kept them off it though there was one.</summary>
    private IEnumerable<SpaceStory> Bombed(int side) => Struck(1 - side, b => !b.Kept && !_units[b.At].Class.Small).Select(s => s with { Kind = StoryKind.Bombed, Own = s.Enemy, Enemy = s.Own, Worth = s.Worth * TheirsPercent / 100 });

    private IEnumerable<SpaceStory> Struck(int side, Func<Blow, bool>? fits = null) => _blows.Where(b => _units[b.By] is { Squadron: not null } f && f.Side == side && _units[b.At].Squadron == null && (fits == null || fits(b))).GroupBy(b => b.At).OrderBy(g => g.Key)
        .Select(g => new SpaceStory(StoryKind.Struck, Ship(g.First().By), g.Key, g.Sum(b => Worth(b)), 0)
        {
            Friend = _shieldBy.TryGetValue(g.Key, out int who) && _units[who].Side == side ? Ship(who) : -1, Count = g.Select(b => b.By).Distinct().Count(),
            Share = (int)Math.Min(100, 100 * g.Sum(b => b.Hull) / Math.Max(1, _units[g.Key].Class.HullMilli)), // the last torpedoes strike a hull that is as good as gone
        });
}
