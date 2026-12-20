using Praedra.Core.Clock;
using Praedra.Core.Construction;
using Praedra.Core.Setup;

namespace Praedra.Core.Economy;

/// <summary>One forecast day: refined in stock at its end, refined made and used that day (hundredths), the upkeep load and the limit.</summary>
public sealed record ForecastDay(int Day, int Refined, int MadeHundredths, int UsedHundredths, int Load, int Capacity);

/// <summary>A unit the forecast sees finished: the day its yard finishes it and the day it would with refined to spare (both before any trip).</summary>
public sealed record ForecastUnit(int Id, string Class, string System, YardFamily Family, int Day, int DayIfPlenty);

/// <summary>A yard set the forecast walks: its use per 30 days while busy, the day its known queue ends (0 = beyond the forecast) and that day
/// with refined to spare, and whether it is taken to stay busy after (the advisor keeps it busy, Paul's pick 4 A).</summary>
public sealed record ForecastSet(string System, YardFamily Family, int UsePer30, int DoneDay, int DoneDayIfPlenty, bool KeptBusy);

/// <summary>A mine or refinery the forecast sees standing on its world from a day on.</summary>
public sealed record ForecastArrival(int Day, FacilityKind Kind, string System);

/// <summary>What the forecast says (<see cref="EconomyForecast.Run"/>).</summary>
public sealed record EconomyOutlook(int Today, IReadOnlyList<ForecastDay> Days, int? YardsWaitFrom, IReadOnlyList<ForecastUnit> Units,
    IReadOnlyList<ForecastSet> Sets, IReadOnlyList<ForecastArrival> Arrivals, int CapacityNow, int CapacityLater, int MadeLaterPer30);

/// <summary>A build order the forecast adds as if given now (the build card's preview, Paul's pick 7 A).</summary>
public sealed record BuildPreview(string System, YardFamily Family, string Class, int Count, string? Destination = null);

/// <summary>
/// The economy forecast behind the Refined and Upkeep cards and the build previews (Paul 2026-11-30, "All A"): if the side orders nothing more,
/// day by day for <see cref="Horizon"/> days, what its refined stock does, when its yards start to wait, when each queue ends, and when the
/// mines and refineries being built start to work and add room. It reads the side's own state only (no fog leak) and changes nothing.
///
/// The walk, per day: mines add raw and refineries turn it into refined at their present pace (<see cref="EconomyModule.PaceAt"/>: support,
/// load share, smuggling on average; a startup cycle averages a normal one); the busy yard sets ask for refined at one per cycle per yard; when the
/// stock cannot cover every set, each gets the same share of what there is (the game serves a first-in first-out line: the total is the same,
/// who waits first may differ); a unit is finished once its cost is paid; a mine or refinery stands on its world after its trip and then counts for
/// the pace and the limit. Left out: battles, bombardment, support moving, random draws, and orders not yet given, except that a yard set the
/// advisor keeps busy keeps asking for refined at its pace (pick 4 A). rule: m2-mines-refineries-pools §Pools, §Cycle length, §Asking for raw;
/// m2-construction §Build time, §Completion and delivery; m2-maintenance §Capacity, §Load.
/// </summary>
public static class EconomyForecast
{
    /// <summary>Days ahead (Paul's pick 2 A: 90 back, 90 ahead). DEFAULT, screen only.</summary>
    public const int Horizon = 90;

    // one refined = Scale units: a standard yard asks 1/4 a day (750), an advanced one 1/2 (1500), and a pace in hundredths per 30 days
    // is exactly that many units per day (h / 100 / 30 * 3000 = h)
    private const long Scale = 3000;

    private sealed class SimSet
    {
        public required YardSetOutlook Set;
        public long Demand;          // units per day while busy, at the current unit's pace (see Pace)
        public long Paid;            // build points paid toward the current unit, in Scale units (a point = Scale)
        public int Next;             // index of the current unit in Set.Units
        public bool KeptBusy;
        public int DoneDay;
        public List<OutlookUnit> Units = new();
    }

    /// <summary>
    /// Walk the side's economy <paramref name="days"/> days ahead. <paramref name="advisorBuilds"/>: the advisor's production switch is on, so a set
    /// whose queue holds her units keeps asking after it ends; <paramref name="keptBusy"/>: idle sets she is between builds on (the screen's
    /// held sets). <paramref name="extra"/>: a build order as if given today, after the ones already given today and waiting for the next day (counted too).
    /// </summary>
    public static EconomyOutlook Run(GameHost host, Side side, int days = Horizon, bool advisorBuilds = false,
        IReadOnlyCollection<(string System, YardFamily Family)>? keptBusy = null, BuildPreview? extra = null)
    {
        var real = Walk(host, side, days, advisorBuilds, keptBusy, extra, plenty: false);
        var plenty = Walk(host, side, days, advisorBuilds, keptBusy, extra, plenty: true);
        var plentyDay = plenty.Units.ToDictionary(u => u.Id, u => u.Day);
        var units = real.Units.Select(u => u with { DayIfPlenty = plentyDay.TryGetValue(u.Id, out var d) ? d : u.Day }).ToList();
        var plentySet = plenty.Sets.ToDictionary(s => (s.System, s.Family), s => s.DoneDay);
        var sets = real.Sets.Select(s => s with { DoneDayIfPlenty = plentySet.TryGetValue((s.System, s.Family), out var d) ? d : s.DoneDay }).ToList();
        return real with { Units = units, Sets = sets };
    }

    private static EconomyOutlook Walk(GameHost host, Side side, int days, bool advisorBuilds,
        IReadOnlyCollection<(string System, YardFamily Family)>? keptBusy, BuildPreview? extra, bool plenty)
    {
        var eco = host.Economy; var cons = host.Construction; var p = cons.Params;
        int today = host.Game.Day;
        int load = eco.Load(side);
        var outlook = cons.Outlook(side).ToList();

        // the build orders given today and not yet carried out (they wait in the queue for the next Step), then the previewed one: each joins
        // the queue of its yard set, or founds a construction yard (rule: m2-construction §Projects and queues, §Founding a construction yard);
        // its upkeep counts at once (m2-maintenance §Load). A queued order the next Step refuses is still counted: the forecast does not validate.
        var orders = host.Game.Queue.OfType<BuildOrder>().Where(o => o.Side == side)   // queue order = sequence order
            .Select(o => new BuildPreview(o.System, o.Family, o.Class, o.Count, o.Destination)).ToList();
        if (extra != null) orders.Add(extra);
        int nextId = -1;   // made-up ids for units not yet ordered: negative, never an object's
        foreach (var o in orders)
        {
            if (!eco.Costs.TryGet(o.Class, out var row) || o.Count <= 0) continue;
            load += row.Maintenance * o.Count;
            string dest = o.Destination ?? o.System;
            int trip = cons.TripDays(o.System, dest, o.Class);
            var added = new List<OutlookUnit>();
            for (int k = 0; k < o.Count; k++) added.Add(new OutlookUnit(nextId--, o.Class, row.Category, row.Cost, dest, false, trip));
            int at = outlook.FindIndex(s => s.System == o.System && s.Family == o.Family);
            if (at >= 0) outlook[at] = outlook[at] with { Units = outlook[at].Units.Concat(added).ToList() };
            else if (o.Family == YardFamily.Construction && cons.CanFoundYardAt(o.System))
                outlook.Add(new YardSetOutlook(o.System, o.Family, 1, 0, true, cons.IsSuspendedAt(o.System), 0, added));
        }

        var held = new HashSet<(string, YardFamily)>(keptBusy ?? Array.Empty<(string, YardFamily)>()); // membership only
        var sims = outlook.Select(s => new SimSet
        {
            Set = s,
            Demand = Pace(cons, s, s.Units.Count > 0 ? s.Units[0].Class : null),
            Paid = Scale * s.Paid,
            Units = s.Units.ToList(),
            // she fills only construction yard sets (her production builds no ships, and trains only for garrisons): m6-advisor-sibyl
            KeptBusy = held.Contains((s.System, s.Family)) || (advisorBuilds && s.Family == YardFamily.Construction && s.Units.Any(u => u.ByAdvisor)),
        }).ToList();

        // mines and refineries arriving: the ones already on their way, then the ones the walk finishes
        var arrivals = cons.FacilitiesOnTheWay(side, today).Select(f => new ForecastArrival(today + f.DaysLeft, f.Kind, f.To)).ToList();
        var extraMines = new List<string>(); var extraRefineries = new List<string>();
        var (mines0, refineries0) = eco.CapacityCounts(side);
        int capNow = eco.Capacity(side), tolls = eco.TollRoom(side); // today's toll room, held flat over the forecast (rule: m6-lane-tolls §T-6)
        FacilityPace pace = eco.PaceAt(side, load);
        int capacity = capNow;

        long refined = Scale * eco.Refined(side), raw = Scale * eco.Raw(side);
        int? waitFrom = null;
        var dayList = new List<ForecastDay>(days);
        var finished = new List<ForecastUnit>();
        for (int d = 1; d <= days; d++)
        {
            int day = today + d;
            // facilities standing from today on: the pace and the limit move (rule: m2-maintenance §Capacity; m2-mines-refineries-pools §Load share dealing)
            bool changed = false;
            foreach (var a in arrivals.Where(a => a.Day == day))
            {
                (a.Kind == FacilityKind.Mine ? extraMines : extraRefineries).Add(a.System);
                changed = true;
            }
            if (changed)
            {
                pace = eco.PaceAt(side, load, extraMines, extraRefineries);
                capacity = eco.Params.CapacityPerFacility * Math.Min(mines0 + extraMines.Count, refineries0 + extraRefineries.Count) + tolls;
            }

            // mines, then refineries: one raw per cycle (rule: m2-mines-refineries-pools §Pools)
            raw += pace.RawKept;
            long cycles = Math.Min(pace.Cycles, raw);
            raw -= cycles;
            long made = pace.Cycles > 0 ? cycles * pace.Kept / pace.Cycles : 0;
            refined += made;

            // yards: each busy set asks one refined per cycle per yard (rule: m2-construction §Build time)
            // a mine, refinery or construction yard cycles faster than the rest (rule: m2-construction §Faster economy buildings)
            foreach (var s in sims) s.Demand = Pace(cons, s.Set, s.Next < s.Units.Count ? s.Units[s.Next].Class : null);
            var busy = sims.Where(s => !s.Set.Suspended && (s.Next < s.Units.Count || s.KeptBusy) && s.Demand > 0).ToList();
            long want = busy.Sum(s => s.Demand);
            long give = plenty ? want : Math.Min(want, refined);
            if (!plenty && give < want && waitFrom == null) waitFrom = day;
            long used = 0;
            foreach (var s in busy)
            {
                long got = want == 0 ? 0 : s.Demand * give / want;
                used += got;
                s.Paid += got * p.PointsPerCycle / Math.Max(1, p.RefinedPerCycle);   // refined given becomes build points
                while (s.Next < s.Units.Count && s.Paid >= Scale * s.Units[s.Next].Cost)
                {
                    var u = s.Units[s.Next++];
                    s.Paid -= Scale * u.Cost;
                    finished.Add(new ForecastUnit(u.Id, u.Class, s.Set.System, s.Set.Family, day, day));
                    if (s.Next == s.Units.Count) s.DoneDay = day;
                    if (u.Category == ObjectCategory.Facility && FacilityKinds.TryParse(u.Class, out var k) && (k == FacilityKind.Mine || k == FacilityKind.Refinery))
                        arrivals.Add(new ForecastArrival(day + Math.Max(1, u.TripDays), k, u.Destination));
                }
                if (s.Next >= s.Units.Count && !s.KeptBusy) s.Paid = 0;
            }
            if (!plenty) refined -= used;
            dayList.Add(new ForecastDay(day, (int)(refined / Scale), (int)(made * 100 / Scale), (int)(used * 100 / Scale), load, capacity));
        }

        // the steady pace once every facility seen coming stands, raw-limited (rule: m2-mines-refineries-pools §Asking for raw)
        var allMines = arrivals.Where(a => a.Kind == FacilityKind.Mine).Select(a => a.System).ToList();
        var allRefineries = arrivals.Where(a => a.Kind == FacilityKind.Refinery).Select(a => a.System).ToList();
        var later = eco.PaceAt(side, load, allMines, allRefineries);
        long laterKept = later.Cycles > later.RawKept && later.Cycles > 0 ? later.Kept * later.RawKept / later.Cycles : later.Kept;
        int capLater = eco.Params.CapacityPerFacility * Math.Min(mines0 + allMines.Count, refineries0 + allRefineries.Count) + tolls;

        var sets = sims.Where(s => s.Units.Count > 0 || s.KeptBusy)
            .Select(s => new ForecastSet(s.Set.System, s.Set.Family,
                (int)(30 * s.Set.Standard / cons.CycleDays(false, First(s)) + 30 * s.Set.Advanced / cons.CycleDays(true, First(s))), s.DoneDay, s.DoneDay, s.KeptBusy))
            .ToList();
        return new EconomyOutlook(today, dayList, waitFrom, finished, sets, arrivals.OrderBy(a => a.Day).ThenBy(a => a.System, StringComparer.Ordinal).ToList(),
            capNow, capLater, (int)(laterKept / 100));
    }

    /// <summary>Refined a yard set asks per day (Scale units) while it builds a unit of <paramref name="unitClass"/> (null: the yards' own rate).
    /// rule: m2-construction §Build time; §Faster economy buildings.</summary>
    private static long Pace(Construction.ConstructionModule cons, YardSetOutlook s, string? unitClass) =>
        Scale * cons.Params.RefinedPerCycle * s.Standard / cons.CycleDays(false, unitClass) + Scale * cons.Params.RefinedPerCycle * s.Advanced / cons.CycleDays(true, unitClass);

    private static string? First(SimSet s) => s.Set.Units.Count > 0 ? s.Set.Units[0].Class : null;
}
