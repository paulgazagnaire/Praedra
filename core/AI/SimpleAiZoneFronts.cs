using Praedra.Core.Clock;
using Praedra.Core.Map;

namespace Praedra.Core.AI;

/// <summary>
/// Fronts without sectors (Rooster 2026-12-04; Paul 2026-12-04 took sectors out of the game for influence zones, his answer 8B: every rule that
/// walked a sector walks the area within 60 map units of a world when InfluenceZones is on). With the switch on, a front is the area around an
/// anchor world: its key is "@" and the anchor's name, and a world is in it when it lies within FrontAreaRadius map units of the anchor
/// (WithinArea, the rules' exact test). Off: a front is a sector, as before. rule: ai tuning; m6-influence-zones.
/// </summary>
public sealed partial class SimpleAi
{
    private const string AreaKeyPrefix = "@";

    /// <summary>Fronts are areas around an anchor world (InfluenceZones on) instead of sectors; FrontAreaRadius 0 keeps the sectors (to measure).</summary>
    private bool AreaFronts => _h.Influence.On && _p.FrontAreaRadius > 0;

    /// <summary>Is the system in the front keyed <paramref name="key"/> (a sector name, or "@" and an anchor world)?</summary>
    private bool InFront(StarSystem sys, string key)
    {
        if (!key.StartsWith(AreaKeyPrefix, StringComparison.Ordinal)) return sys.Sector == key;
        return _h.Data.Galaxy.TryFindSystem(key.Substring(AreaKeyPrefix.Length), out int a) && WithinArea(sys, _h.Data.Galaxy.Systems[a]);
    }

    /// <summary>The two worlds lie within FrontAreaRadius map units of each other, exactly as the rules' areas test it (dx * dx + dy * dy <= r * r,
    /// Galaxy.Within). rule: m6-influence-zones (areas).</summary>
    private bool WithinArea(StarSystem a, StarSystem b)
    {
        long dx = a.MapX - b.MapX, dy = a.MapY - b.MapY, r = _p.FrontAreaRadius;
        return dx * dx + dy * dy <= r * r;
    }

    /// <summary>The front's name for logs and the commander's plans: the sector, or "around" and the anchor world.</summary>
    internal static string FrontLabel(string key) => key.StartsWith(AreaKeyPrefix, StringComparison.Ordinal) ? "around " + key.Substring(AreaKeyPrefix.Length) : key;

    /// <summary>The running campaign whose front holds the system; null with none.</summary>
    private AiCampaign? CampaignOf(StarSystem sys) => Campaigns().FirstOrDefault(c => InFront(sys, c.Sector));

    /// <summary>
    /// The key of the system's patch for the game plan's likings (PlanSectorSpreadPercent): its sector, or with area fronts the square of the map
    /// grid of side FrontAreaRadius it lies in (a hidden grid, never shown: nearby worlds share a liking as a sector's did).
    /// </summary>
    private string LikeKey(StarSystem sys)
    {
        if (!AreaFronts) return sys.Sector;
        int r = Math.Max(1, _p.FrontAreaRadius);
        return $"cell {Math.DivRem(sys.MapX, r, out _) - (sys.MapX < 0 ? 1 : 0)},{Math.DivRem(sys.MapY, r, out _) - (sys.MapY < 0 ? 1 : 0)}";
    }

    /// <summary>
    /// Area fronts: the next front's anchor. Each enemy world the side sees within reach is scored as PickCampaignSector scores a world; an anchor
    /// scores the worlds within FrontAreaRadius of it. Anchors in another running front's area are left out, as are anchors fewer than
    /// CampaignApartHops lanes from another front; anchors in the previous front's area only while another is left (the sector path's rule). The ranked list keeps anchors at least FrontAreaRadius apart, so the
    /// CampaignChoices to draw from are different places, not one cluster seen from its neighbours.
    /// </summary>
    private string? PickFrontArea(string? previous, IReadOnlyList<string> others, int[]? apart, int reach, int choices)
    {
        var g = _h.Data.Galaxy; var hops = Hops();
        var cand = new List<(StarSystem Sys, long Worth)>();
        foreach (var sys in g.Systems)
        {
            string s = sys.Name;
            if (hops[sys.Index] == 0 || hops[sys.Index] > reach || Destroyed(s) || !IsEnemyHeld(s)) continue;
            var slots = SlotsSeen(s);
            if (!slots.Populated) continue;
            long worth = (10 + slots.Energy + 2L * slots.Raw + 2L * FacilitiesAt(s)) * PlanLike(sys) / 100;
            cand.Add((sys, worth * 1000 / (20 + 10 * hops[sys.Index])));
        }
        var scored = new List<(StarSystem Sys, long Score)>();
        var again = new List<(StarSystem Sys, long Score)>(); // anchors in the previous front's area: used only when nothing else is left
        foreach (var (a, _) in cand)
        {
            string key = AreaKeyPrefix + a.Name;
            bool inPrevious = previous != null && InFront(a, previous);
            if (others.Any(o => InFront(a, o))) continue;
            if (apart != null && FrontLanes(apart, key) < _p.CampaignApartHops) continue; // CampaignsAtOnce: another angle
            if (_p.CampaignSkipWon) { var (_, held, pop, _, _) = SectorCounts(key); if (pop > 0 && held * 100 >= pop * _p.CampaignHoldPercent) continue; }
            long sum = 0;
            foreach (var (w, v) in cand) if (WithinArea(a, w)) sum += v;
            (inPrevious ? again : scored).Add((a, sum));
        }
        // the enemy's last pocket lies in the previous front's area: go on there, as a sector front keeps its sector when it is the only one
        // (Ponytail #513: else the Collective went front-less exactly when the Hand was down to one pocket)
        if (scored.Count == 0) scored = again;
        var ranked = new List<StarSystem>();
        foreach (var (a, _) in scored.OrderByDescending(t => t.Score).ThenBy(t => t.Sys.Name, StringComparer.Ordinal))
        {
            if (ranked.Any(r => WithinArea(r, a))) continue;
            ranked.Add(a);
            if (ranked.Count >= choices) break;
        }
        if (ranked.Count == 0) return null;
        return AreaKeyPrefix + ranked[_rng.NextInt(0, ranked.Count - 1)].Name;
    }

    // ================================================================== zone play (Rooster 2026-12-04)

    private bool ZonePlayOn => _p.ZoneNeutralPercent > 0 && _h.Influence.On && _side == Side.Collective;
    private Praedra.Core.Influence.InfluenceMap? _zoneMap; // per day pass

    /// <summary>
    /// The influence map as the side sees it (m6-influence-zones §Z8 Fog): its own worlds with their true support, the worlds its picture shows
    /// enemy-held with the support the picture shows (100 less the side's own support seen; 75 when unknown), no others.
    /// </summary>
    private Praedra.Core.Influence.InfluenceMap ZoneMapSeen()
    {
        if (_zoneMap != null) return _zoneMap;
        var g = _h.Data.Galaxy;
        if (_view == null) return _zoneMap = _h.Influence.Map();
        return _zoneMap = _h.Influence.Compute(_h.Influence.Params, i =>
        {
            string n = g.Systems[i].Name;
            if (Destroyed(n)) return null;
            if (Held(n)) return _h.Economy.SlotsOf(n).Populated ? _side : null;
            return IsEnemyHeld(n) && SlotsSeen(n).Populated ? Enemy : null;
        }, (i, side) =>
        {
            string n = g.Systems[i].Name;
            if (side == _side) return _h.Economy.SupportOf(n, _side);
            return SupportSeen(n) is int own ? 100 - own : 75;
        });
    }

    /// <summary>
    /// ZoneNeutralPercent: a neutral world the side sees inside the enemy's zone drifts to the enemy (§Z5), so taking it or winning its people
    /// first is worth this much more. 0 = off.
    /// </summary>
    private long ZoneNeutralValue(StarSystem sys, long value)
    {
        if (!ZonePlayOn || IsEnemyHeld(sys.Name) || Held(sys.Name)) return value;
        return ZoneMapSeen().Zone[sys.Index] == Enemy ? value * (100 + _p.ZoneNeutralPercent) / 100 : value;
    }

    /// <summary>
    /// ZonePushValue: the extra Incite worth of an enemy world, by the neutral worlds the side sees in the enemy's zone inside that world's own
    /// circle (radius from the seen map, distance as the rules measure it, m6-influence-zones §Z4). 0 when off.
    /// </summary>
    private int ZonePushBonus(StarSystem sys)
    {
        if (_p.ZonePushValue <= 0 || !_h.Influence.On || _side != Side.Collective) return 0;
        var map = ZoneMapSeen(); int r = map.Radius[sys.Index];
        if (r <= 0) return 0;
        int n = 0;
        foreach (var w in _h.Data.Galaxy.Systems)
        {
            if (n >= _p.ZonePushCap) break;
            if (map.Zone[w.Index] != Enemy || Held(w.Name) || IsEnemyHeld(w.Name) || Destroyed(w.Name) || !SlotsSeen(w.Name).Populated) continue;
            if (_h.Influence.Distance(sys.Index, w.Index) <= r) n++;
        }
        return _p.ZonePushValue * n;
    }
}
