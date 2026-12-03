using Praedra.Core.Clock;
using Praedra.Core.Economy;

namespace Praedra.Core.Construction;

/// <summary>One unfinished unit of a yard set, as the forecast reads it: its object, class, category, refined cost, where it goes, whose order it is,
/// and the days its trip takes after it is finished (0 when it stays). rule: m2-construction §Build time, §Completion and delivery.</summary>
public sealed record OutlookUnit(int Id, string Class, ObjectCategory Category, int Cost, string Destination, bool ByAdvisor, int TripDays);

/// <summary>
/// One yard set of a side for the forecast (<see cref="ConstructionModule.Outlook"/>): the yards of one family on one world (standard and advanced
/// counts; a founding is its own one standard yard), whether a blockade or an uprising stops it, the refined already paid toward the current unit
/// (its points plus the cycles running), and its unfinished units in build order. Reads only. rule: m2-construction §Build time.
/// </summary>
public sealed record YardSetOutlook(string System, YardFamily Family, int Standard, int Advanced, bool Founding, bool Suspended, int Paid,
    IReadOnlyList<OutlookUnit> Units);

/// <summary>A mine or refinery already finished and travelling to its world: the kind, where it goes, the days left. rule: m2-construction §Completion and delivery.</summary>
public readonly record struct FacilityOnTheWay(FacilityKind Kind, string To, int DaysLeft);

public sealed partial class ConstructionModule
{
    /// <summary>
    /// Every yard set of the side, busy or idle, plus its foundings, by world (ordinal) then family: what the forecast walks. Reads only.
    /// rule: m2-construction §Build time, §Founding a construction yard, §Suspension.
    /// </summary>
    public IReadOnlyList<YardSetOutlook> Outlook(Side side)
    {
        var yards = YardObjects().Where(y => y.System != null && _eco.OwnerOf(y) == side)
            .ToLookup(y => (System: y.System!, Family: Yards.FamilyOf(KindOf(y))));
        var projects = C.AllProjects().Where(p => p.Side == side).ToList();
        var list = new List<YardSetOutlook>();
        foreach (var (system, family) in yards.Select(g => g.Key).Concat(projects.Select(p => (p.System, p.Family))).Distinct()
                     .OrderBy(k => k.Item1, StringComparer.Ordinal).ThenBy(k => k.Item2))
        {
            var p = projects.FirstOrDefault(x => x.System == system && x.Family == family);
            var here = yards[(system, family)].ToList();
            bool founding = p != null && p.Founding;
            int std = founding ? 1 : here.Count(y => RateOf(y) == Params.StandardCycleDays), adv = founding ? 0 : here.Count - std;
            int running = founding ? (p!.FoundDue != 0 ? 1 : 0) : here.Count(y => y.Due != 0);
            var units = new List<OutlookUnit>();
            if (p != null)
            {
                foreach (var (id, dest) in p.Units.Select(id => (id, p.Destination))
                             .Concat((p.Next ?? new List<QueuedOrder>()).SelectMany(q => q.Units.Select(id => (id, q.Destination)))))
                {
                    if (!E.Objects.TryGetValue(id, out var o)) continue;
                    var row = _eco.Costs.Get(o.Class);
                    units.Add(new OutlookUnit(id, o.Class, row.Category, row.Cost, dest, o.ByAdvisor, TripDays(system, dest, o.Class)));
                }
            }
            list.Add(new YardSetOutlook(system, family, std, adv, founding, IsSuspendedAt(system), (p?.Progress ?? 0) + running * Params.PointsPerCycle, units));
        }
        return list;
    }

    /// <summary>Days a unit of the class finished at <paramref name="from"/> takes to reach <paramref name="to"/> (0 when it stays or no path).
    /// rule: m2-construction §Completion and delivery.</summary>
    public int TripDays(string from, string to, string className)
    {
        if (from == to) return 0;
        var path = _fleets.FindPath(from, to, DeliverySpeed(_eco.Costs.Get(className)));
        return path.Ok ? path.TotalTicks : 0;
    }

    /// <summary>The side's mines and refineries already finished and on their way, with the days left (one held on the way counts as not coming).
    /// rule: m2-construction §Completion and delivery.</summary>
    public IReadOnlyList<FacilityOnTheWay> FacilitiesOnTheWay(Side side, int today)
    {
        var list = new List<FacilityOnTheWay>();
        foreach (var d in C.Deliveries.Values) // delivery id order
        {
            if (d.Side != side || d.Held || !E.Objects.TryGetValue(d.Object, out var o) || !FacilityKinds.TryParse(o.Class, out var k)) continue;
            if (k != FacilityKind.Mine && k != FacilityKind.Refinery) continue;
            int left = d.InFlight ? Math.Max(0, d.DueDay - today) : 0;
            for (int i = d.Index + 1; i < d.HopTicks.Count; i++) left += d.HopTicks[i];
            list.Add(new FacilityOnTheWay(k, d.To, Math.Max(1, left)));
        }
        return list;
    }

    // ---- refined taken by yards per day, for the economy history (a tally of the Step being run, never saved or hashed; it drives no rule)
    private int _takenDay = -1, _takenHand, _takenCollective;

    private void NoteTaken(int t, Side side, int amount)
    {
        if (_takenDay != t) { _takenDay = t; _takenHand = 0; _takenCollective = 0; }
        if (side == Side.Hand) _takenHand += amount; else _takenCollective += amount;
    }

    /// <summary>Refined the side's yards (and foundings) took on hook day <paramref name="t"/>, as far as this Step has run. Read by the economy history.</summary>
    public int RefinedTakenOn(int t, Side side) => _takenDay != t ? 0 : side == Side.Hand ? _takenHand : _takenCollective;
}
