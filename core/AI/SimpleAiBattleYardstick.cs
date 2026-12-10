using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Economy;

namespace Praedra.Core.AI;

/// <summary>
/// BattleYardstick (Paul 2026-12-09, "All A": the AI scores ships against the enemy ships it has actually seen, drones and carrier fighters
/// included). The strength formula (m4-battle-new §12) gave fighter bays no worth and judged against a fixed line, while real New battles are
/// decided by gunned ships with full bays. With the switch on, a warship (and the fighter for its bays) is chosen by short New battles,
/// fought to the end, of a package of that class (bays full of the fighter) against the enemy line the side has sighted, scaled to the same
/// price. Each trial battle has its own GameRng with a fixed seed and never draws from the game's (m4-battle-new §Random draws, AI trial
/// battles). rule: ai tuning, SimpleAiParams.BattleYardstick; m4-battle-new (the battle itself).
/// </summary>
public sealed partial class SimpleAi
{
    /// <summary>
    /// The Hand's only (Maverick 2026-12-09, 256 Hard games 1813-2068: on the Collective alone wins 96 -> 66 and Hearths lost 81 -> 95, since its
    /// job is shelling and escape, not trades; on the Hand alone Hearths killed 81 -> 107, wins flat). Never the advisor's.
    /// </summary>
    private bool BattleYardstickOn => _p.BattleYardstick && _side == Side.Hand && !_advisor;

    /// <summary>Battle results by line, class and fighter: lookup only (a battle of fixed units and seeds always ends the same way).</summary>
    private readonly Dictionary<string, double> _battleScore = new(StringComparer.Ordinal);
    /// <summary>Trial battles fought so far by this AI (tests).</summary>
    internal int TrialBattles { get; private set; }
    private string? _lineDayKey;
    private List<(string Class, int Count)>? _line;
    private string _lineSig = "";

    private int PriceOf(string cls) => _h.Economy.Costs.TryGet(cls, out var r) ? r.Cost + _p.UpkeepWeight * r.Maintenance : 0;

    /// <summary>
    /// The enemy line the side measures against: every enemy ship and squadron in its pictures no older than YardstickSightedDays (fog) or
    /// every enemy ship and squadron (no fog), class counts scaled so the line costs about YardstickLinePrice. Nothing seen: ReferenceEnemy.
    /// Rebuilt once a day; it depends only on what the side knows that day, so a loaded game measures the same line.
    /// </summary>
    private (List<(string Class, int Count)> Line, string Sig) SightedLine()
    {
        string key = _h.Game.Day.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (_line != null && _lineDayKey == key) return (_line, _lineSig);
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var ships = _h.Fleets.ShipClasses;
        if (_view != null)
        {
            foreach (var sys in _h.Data.Galaxy.Systems)
            {
                if (_view.Picture(sys.Name)?.Fleets is not { } e || AgeOf(e) > _p.YardstickSightedDays) continue;
                foreach (var fp in e.Value)
                {
                    if (fp.Side == _side) continue;
                    foreach (var (cls, n) in fp.Ships.Concat(fp.Squadrons))
                        if (ships.ContainsKey(cls) && cls != EconomyModule.HarvesterClass) counts[cls] = counts.GetValueOrDefault(cls) + n;
                }
            }
        }
        else
        {
            foreach (var o in _h.Economy.Objects)
                if (o.Completed && (o.Category == ObjectCategory.CapitalShip || o.Category == ObjectCategory.Fighter) && _h.Economy.OwnerOf(o) == Enemy
                    && ships.ContainsKey(o.Class) && o.Class != EconomyModule.HarvesterClass)
                    counts[o.Class] = counts.GetValueOrDefault(o.Class) + 1;
        }
        // only armed classes fight: transports and scouts seen in the pictures would only pad the line
        foreach (var cls in counts.Keys.ToList()) if (!Praedra.Core.Fleets.CombatStrength.IsArmed(ships[cls]) && ships[cls].FighterCapacity == 0) counts.Remove(cls);
        if (counts.Count == 0) foreach (var cls in _p.ReferenceEnemy(_side).Where(ships.ContainsKey)) counts[cls] = counts.GetValueOrDefault(cls) + 1;
        long total = counts.Sum(kv => (long)kv.Value * Math.Max(1, PriceOf(kv.Key)));
        var line = new List<(string, int)>();
        foreach (var (cls, n) in counts)
        {
            int k = (int)Math.Round((double)n * _p.YardstickLinePrice / Math.Max(1, total), MidpointRounding.AwayFromZero);
            if (k > 0) line.Add((cls, k));
        }
        if (line.Count == 0) line.Add((counts.OrderByDescending(kv => (long)kv.Value * PriceOf(kv.Key)).ThenBy(kv => kv.Key, StringComparer.Ordinal).First().Key, 1));
        _line = line; _lineDayKey = key;
        _lineSig = string.Join(",", line.Select(x => x.Item1 + ":" + x.Item2));
        return (_line, _lineSig);
    }

    /// <summary>
    /// Net price gained per price fielded when a package of <paramref name="cls"/> (its bays full of <paramref name="fighter"/>) as big as the
    /// line's price allows (at least one) fights the sighted line to the end: (enemy price destroyed minus own price destroyed) / own price fielded,
    /// averaged over YardstickSeeds fixed seeds.
    /// </summary>
    private double BattleScore(string cls, string? fighter)
    {
        var (line, sig) = SightedLine();
        var sc = _h.Fleets.ShipClasses[cls];
        int bays = fighter != null ? sc.FighterCapacity : 0;
        string key = sig + "|" + cls + "|" + (bays > 0 ? fighter : "");
        if (_battleScore.TryGetValue(key, out var v)) return v;
        if (_battleScore.Count >= 20000) _battleScore.Clear(); // bound the cache; results are recomputed the same way
        long pkg = PriceOf(cls) + (long)bays * PriceOf(fighter ?? cls);
        long linePrice = line.Sum(x => (long)x.Count * PriceOf(x.Class));
        int n = (int)Math.Max(1, Math.Min(_p.YardstickMaxShips, linePrice / Math.Max(1, pkg)));
        var own = new List<(string, int)> { (cls, n) };
        if (bays > 0) own.Add((fighter!, n * bays));
        long fielded = n * pkg;
        var bp = _h.Battles.Params with { Ruleset = BattleRuleset.New, New = _h.Battles.Params.New with { RetreatThreshold = 0 } }; // fought to the end
        double sum = 0;
        for (int s = 1; s <= _p.YardstickSeeds; s++)
        {
            TrialBattles++;
            var (_, units) = _side == Side.Collective
                ? QuickBattle.Run(bp, _h.Fleets.ShipClasses, own, line, (ulong)s, data: _h.Fleets.Strength.Data, carry: true)
                : QuickBattle.Run(bp, _h.Fleets.ShipClasses, line, own, (ulong)s, data: _h.Fleets.Strength.Data, carry: true);
            long ownLost = 0, enemyLost = 0;
            foreach (var u in units)
                if (u.Destroyed) { if (u.Side == _side) ownLost += PriceOf(u.Class.Name); else enemyLost += PriceOf(u.Class.Name); }
            sum += (double)(enemyLost - ownLost) / Math.Max(1, fielded);
        }
        return _battleScore[key] = sum / _p.YardstickSeeds;
    }

    /// <summary>
    /// The fighter that scores best against the sighted line: on its best carrier, or with YardstickOneCarrier in the bays of the side's
    /// buildable carrier with the most bays for its price (refined cost plus UpkeepWeight x upkeep). Null when none.
    /// </summary>
    private string? BattleBestFighter()
    {
        var carriers = ShipClassNames(ObjectCategory.CapitalShip).Where(n => n != EconomyModule.HarvesterClass && _h.Fleets.ShipClasses[n].FighterCapacity > 0).ToList();
        if (carriers.Count == 0) return null;
        // YardstickOneCarrier: on every carrier, a cheap fighter wins on a small carrier's few bays (Gleaners, Sickles); the side then buys
        // fighters that lose in the big bays it fields. One carrier, the most bays per price, measures them where the fleet's bays are.
        if (_p.YardstickOneCarrier)
            carriers = carriers.OrderByDescending(n => (double)_h.Fleets.ShipClasses[n].FighterCapacity / Math.Max(1, PriceOf(n))).ThenBy(n => n, StringComparer.Ordinal).Take(1).ToList();
        string? best = null; double bs = double.NegativeInfinity;
        foreach (var f in ShipClassNames(ObjectCategory.Fighter))
        {
            double s = carriers.Max(c => BattleScore(c, f));
            if (s > bs + 1e-9) { bs = s; best = f; }
        }
        return best;
    }
}
