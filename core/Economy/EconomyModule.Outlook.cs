using Praedra.Core.Clock;
namespace Praedra.Core.Economy;

/// <summary>A side's mines and refineries at one pace, per 30 days in hundredths: raw its mines keep, refinery cycles started, refined the side
/// keeps of them (smuggling taken off), before any shortage of raw. Read by the forecast (<see cref="EconomyForecast"/>).</summary>
public readonly record struct FacilityPace(long RawKept, long Cycles, long Kept);

/// <summary>
/// What a side's refineries could make and what each cause takes off it, per 30 days, for the Refined card's NOT MADE rows (Paul 2026-11-30:
/// "show them"). The rows telescope: Ideal - Load - Support - Smuggled - Suspended - Raw = Made, exactly. Ideal: every completed refinery of
/// the side at support 100, carrying no load, nothing smuggled, none stopped, all fed. LowSupport: the worlds where low support costs most
/// first. rule: m2-mines-refineries-pools §Cycle length, §Diversion (smuggling), §Blockade and uprising.
/// </summary>
public sealed record RefinedBreakdown(int Ideal, int Load, int Support, int Smuggled, int Suspended, int Raw, int Made,
    IReadOnlyList<string> LowSupport, int Refineries, int SlowestCycle, int FreeCycle);

public sealed partial class EconomyModule
{
    /// <summary>The completed mines and refineries that count for the side's capacity. rule: m2-maintenance §Capacity.</summary>
    public (int Mines, int Refineries) CapacityCounts(Side side)
    {
        int mines = 0, refs = 0;
        var memo = new Dictionary<string, bool>(StringComparer.Ordinal); // lookup only
        foreach (var o in E.Objects.Values)
        {
            if (!o.Completed || OwnerOf(o) != side) continue;
            bool mine = IsClass(o, FacilityKind.Mine);
            if (!mine && !IsClass(o, FacilityKind.Refinery)) continue;
            if (SuspendedLeaveCapacity && SuspendedAt(o.System!, side, memo)) continue;
            if (mine) mines++; else refs++;
        }
        return (mines, refs);
    }

    /// <summary>The side's upkeep load by kind, for the Upkeep card: regiments and special forces, capital ships and squadrons, buildings,
    /// and what is ordered but not finished (any kind). They add up to <see cref="Load"/>. rule: m2-maintenance §Load.</summary>
    public (int Troops, int Ships, int Buildings, int Ordered) LoadBreakdown(Side side)
    {
        int troops = 0, ships = 0, buildings = 0, ordered = 0;
        foreach (var o in E.Objects.Values)
        {
            if (OwnerOf(o) != side) continue;
            int m = Costs.Get(o.Class).Maintenance;
            if (!o.Completed) ordered += m;
            else if (o.Category is ObjectCategory.Regiment or ObjectCategory.SpecialForce) troops += m;
            else if (o.Category is ObjectCategory.CapitalShip or ObjectCategory.Fighter) ships += m;
            else buildings += m;
        }
        return (troops, ships, buildings, ordered);
    }

    /// <summary>
    /// The side's mines and refineries at a given load, with extra ones on the listed systems as if finished (the forecast's new facilities,
    /// a build preview's), each share as the next dealing would leave it. Reads only. rule: m2-mines-refineries-pools §Cycle length, §Load share dealing,
    /// §Diversion (smuggling).
    /// </summary>
    public FacilityPace PaceAt(Side side, int load, IReadOnlyList<string>? extraMines = null, IReadOnlyList<string>? extraRefineries = null)
    {
        const int Days = 30;
        var memo = new Dictionary<string, bool>(StringComparer.Ordinal); // lookup only, never iterated
        long raw = 0, cycles = 0, kept = 0;
        foreach (var kind in new[] { FacilityKind.Mine, FacilityKind.Refinery })
        {
            var working = Cyclers(kind).Where(f => f.Completed && OwnerOf(f) == side && !IsSuspended(f, memo)).ToList(); // id order
            var extra = (kind == FacilityKind.Mine ? extraMines : extraRefineries) ?? Array.Empty<string>();
            // rule: m2-mines-refineries-pools §Load share dealing (incremental, B5b §3): the shares dealt today are kept and only the difference to
            // min(load, 50 x facilities) is dealt, one unit at a time to the lowest share (ties: first in id order), or taken back from the highest
            // (ties: last); the new ones come after today's in that order and start at 0, so at an unchanged load they carry nothing.
            var places = working.Select(f => (System: f.System!, Share: f.WorkSide == side ? f.Share : 0)).ToList();
            places.AddRange(extra.Select(s => (System: s, Share: 0)));
            int cap = Params.CapacityPerFacility, target = Math.Min(load, cap * places.Count), dealt = places.Sum(x => x.Share);
            while (dealt < target)
            {
                int pick = -1;
                for (int i = 0; i < places.Count; i++) if (places[i].Share < cap && (pick < 0 || places[i].Share < places[pick].Share)) pick = i;
                places[pick] = (places[pick].System, places[pick].Share + 1); dealt++;
            }
            while (dealt > target)
            {
                int pick = -1;
                for (int i = 0; i < places.Count; i++) if (places[i].Share > 0 && (pick < 0 || places[i].Share >= places[pick].Share)) pick = i;
                places[pick] = (places[pick].System, places[pick].Share - 1); dealt--;
            }
            foreach (var (system, share) in places)
            {
                int support = Math.Clamp(SupportOf(system, side), Params.SupportFloor, Params.SupportCeiling);
                int d = Math.Max(1, CycleDays(Params, support, share));
                long n = Days * 100L / d, keep = n * (100 - DiversionPercent(system, side)) / 100;
                if (kind == FacilityKind.Mine) raw += keep;
                else { cycles += n; kept += keep; }
            }
        }
        return new FacilityPace(raw, cycles, kept);
    }

    /// <summary>
    /// What the side's refineries could make and what each cause takes off it, per 30 days (<see cref="RefinedBreakdown"/>). Made is exactly
    /// <see cref="RefinedPacePer30Days"/>. Stopped refineries (blockade, uprising) count at an even slice of the load. Reads only.
    /// rule: m2-mines-refineries-pools §Cycle length, §Diversion (smuggling), §Blockade and uprising.
    /// </summary>
    public RefinedBreakdown RefinedBreakdownPer30Days(Side side)
    {
        const int Days = 30;
        var memo = new Dictionary<string, bool>(StringComparer.Ordinal); // lookup only, never iterated
        int load = Load(side);
        var all = Cyclers(FacilityKind.Refinery).Where(f => f.Completed && OwnerOf(f) == side).ToList(); // id order
        int workingCount = all.Count(f => !IsSuspended(f, memo));
        int even = Math.Min(Params.CapacityPerFacility, load / Math.Max(1, workingCount));
        int free = Math.Max(1, CycleDays(Params, 100, 0));
        long ideal = 0, afterLoad = 0, afterSupport = 0, afterSmuggling = 0, afterSuspended = 0;
        int slowest = 0;
        var supportLoss = new SortedDictionary<string, long>(StringComparer.Ordinal); // iterated in name order, then sorted by loss
        foreach (var f in all)
        {
            bool stopped = IsSuspended(f, memo);
            int share = !stopped && f.WorkSide == side ? f.Share : even;
            int support = Math.Clamp(SupportOf(f.System!, side), Params.SupportFloor, Params.SupportCeiling);
            long n0 = Days * 100L / free;
            long n1 = Days * 100L / Math.Max(1, CycleDays(Params, 100, share));
            int d = Math.Max(1, CycleDays(Params, support, share));
            long n2 = Days * 100L / d;
            long n3 = n2 * (100 - DiversionPercent(f.System!, side)) / 100;
            ideal += n0; afterLoad += n1; afterSupport += n2; afterSmuggling += n3;
            if (!stopped) { afterSuspended += n3; slowest = Math.Max(slowest, d); }
            if (n1 > n2) supportLoss[f.System!] = (supportLoss.TryGetValue(f.System!, out var l) ? l : 0) + n1 - n2;
        }
        int made = RefinedPacePer30Days(side).Refined;
        // each row is the drop between two running totals, both rounded down the same way, so the rows add up exactly
        int I(long hundredths) => (int)(hundredths / 100);
        int idealN = I(ideal), loadN = I(afterLoad), supportN = I(afterSupport), smugN = I(afterSmuggling), suspN = I(afterSuspended);
        var low = supportLoss.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key).ToList();
        return new RefinedBreakdown(idealN, idealN - loadN, loadN - supportN, supportN - smugN, smugN - suspN, Math.Max(0, suspN - made), made,
            low, all.Count, slowest, free);
    }
}
