using Praedra.Core.Construction;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;

namespace Praedra.Core.AI;

public sealed partial class SimpleAi
{
    // ================================================================== Sibyl moves spare regiments (rule: m6-advisor-sibyl §Manage Garrisons 7)

    /// <summary>Sibyl may send spare regiments that stand on one held world to another short of its garrison. rule: m6-advisor-sibyl §Manage Garrisons 7.</summary>
    private bool AdvisorMovesOn => _advisor && _p.AdvisorMoveRegiments && _p.AdvisorMoveMaxDays > 0;

    /// <summary>One spare regiment she may send today: where it stands, its id, its weight in G (tenths).</summary>
    private readonly record struct SpareRegiment(string From, int Id, int W10);

    /// <summary>Today's spare regiments she may send (built on first use in the pass, emptied as she sends them); null until asked.</summary>
    private List<SpareRegiment>? _advisorSpares;
    /// <summary>Systems on which her side sees an enemy fleet today (a lone regiment is never sent through one); null until asked.</summary>
    private HashSet<string>? _advisorDanger;

    /// <summary>
    /// The spare regiments of the side, ascending source name then id: on every held world, the regiments standing above its own garrison
    /// (SpareRegimentIds with the advisor's target and buffer), never on the side's critical world (the Hand's capital, the Collective's HQ), and
    /// never on a world where a fleet of the side with a troop ship with free room stands or is bound, nor one a troop ship is queued or on its way for (the
    /// player's loading point). rule: m6-advisor-sibyl
    /// §Manage Garrisons 7a.
    /// </summary>
    private List<SpareRegiment> AdvisorSpares()
    {
        if (_advisorSpares != null) return _advisorSpares;
        var loading = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in S.Fleets.Values.Where(f => f.Side == _side && f.Ships.Count > 0).OrderBy(f => f.Id))
        {
            string? at = f.Transit != null && f.Transit.Path.Count > 0 ? f.Transit.Path[^1] : f.At;
            if (at != null && _h.Fleets.FreeTroopSlotsByShip(f).Any(kv => kv.Value > 0 && IsTroopShip(kv.Key))) loading.Add(at);
        }
        // a troop ship still in a shipyard's queue for the world, or on its way there from the yard, marks it too (Ponytail on #654: a stack
        // massed while its Bonds are being built is not scattered)
        foreach (var pr in S.Construction.AllProjects().Where(pr => pr.Side == _side && pr.Family == YardFamily.Shipyard))
        {
            if (pr.Units.Any(IsTroopShip)) loading.Add(pr.Destination);
            foreach (var q in pr.Next ?? new List<QueuedOrder>()) if (q.Units.Any(IsTroopShip)) loading.Add(q.Destination);
        }
        foreach (var d in S.Construction.Deliveries.Values.Where(d => d.Side == _side && IsTroopShip(d.Object))) loading.Add(d.To);
        string? critical = CriticalSystem();
        var list = new List<SpareRegiment>();
        foreach (var s in HeldSystems())
        {
            if (s == critical || loading.Contains(s)) continue;
            foreach (int id in SpareRegimentIds(s))
                if (_h.Economy.Find(id) is { } o) list.Add(new SpareRegiment(s, id, RegimentWeight10(o)));
        }
        return _advisorSpares = list;
    }

    /// <summary>
    /// The object is a capital ship of a troop ship class (<see cref="SimpleAiParams.AdvisorTroopShips"/>): warships that carry a few regiments
    /// (Decree, Mandate, Edict...) do not mark a loading point (Ponytail on #655). rule: m6-advisor-sibyl §Manage Garrisons 7a.
    /// </summary>
    private bool IsTroopShip(int id) =>
        _h.Economy.Find(id) is { Category: ObjectCategory.CapitalShip } o && _p.AdvisorTroopShips.Contains(o.Class, StringComparer.Ordinal);

    /// <summary>Systems where the side sees an enemy fleet today (its own picture). rule: m6-advisor-sibyl §Manage Garrisons 7b.</summary>
    private HashSet<string> AdvisorDanger() =>
        _advisorDanger ??= _h.Fog.VisibleFleets(_side).Where(x => x.Fleet.Side != _side).Select(x => x.System).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Sends spare regiments standing elsewhere to <paramref name="world"/>, nearest first, until its garrison holds (regiments on the way count, as
    /// those in training do) or none is near enough. Each is one ordinary SendRegiment order (alone, through the supply network), as the player
    /// gives. Returns how many she sent. rule: m6-advisor-sibyl §Manage Garrisons 7.
    /// </summary>
    private int MoveSparesTo(string world, Dictionary<string, InTraining> pending)
    {
        var spares = AdvisorSpares();
        if (spares.Count == 0 || RegimentsToOrder(world, pending.GetValueOrDefault(world)) <= 0) return 0;
        int max = _p.AdvisorMoveMaxDays;
        // the sources near enough by the plain path first (cheap), then each regiment's own way through the network (the order's check)
        var near = spares.Select(x => x.From).Distinct(StringComparer.Ordinal).Where(f => f != world)
            .Select(f => (From: f, T: TicksCached(f, world, UnratedSpeed))).Where(x => x.T <= max)
            .OrderBy(x => x.T).ThenBy(x => x.From, StringComparer.Ordinal).ToList();
        var danger = AdvisorDanger();
        int sent = 0;
        foreach (var (from, _) in near)
        {
            foreach (var sp in spares.Where(x => x.From == from).ToList())
            {
                if (RegimentsToOrder(world, pending.GetValueOrDefault(world)) <= 0) return sent;
                var probe = new SendRegimentOrder(0, _side, sp.Id, world);
                if (_h.Construction.CheckSendRegiment(probe) != null) continue; // rule: m6-supply-network §N-2 (1): needs a ship, or unreachable
                int days = _h.Construction.SendRegimentDays(probe); // its class's speed, through the network
                if (days <= 0 || days > max || _h.Construction.SendRegimentRoute(probe).Any(danger.Contains)) continue; // too far, or through an enemy fleet her side sees
                long seq = _h.Game.Submit(q => new SendRegimentOrder(q, _side, sp.Id, world));
                string cls = _h.Economy.Find(sp.Id)?.Class ?? "regiment";
                Note(seq, "Send", $"1 x {cls} moved from {from} to {world}");
                spares.Remove(sp);
                var p = pending.GetValueOrDefault(world); pending[world] = new InTraining(p.N + 1, p.W10 + sp.W10);
                sent++;
            }
        }
        return sent;
    }

    /// <summary>
    /// Regiments of the side travelling alone (a delivery: sent, or trained and on the way from the yard) to each world, added to those in
    /// training, so a regiment on its way is not ordered twice. Advisor only (the AI's counts are unchanged), whether or not she moves spares
    /// (before #654 she never counted them, and a 65-day lane trip from the yard got a new regiment ordered every idle day: Paul's Lignite,
    /// 2026-12-20). rule: m6-advisor-sibyl §Manage Garrisons 3.
    /// </summary>
    private void AddRegimentsOnTheWay(Dictionary<string, InTraining> pending)
    {
        foreach (var d in S.Construction.Deliveries.Values.Where(d => d.Side == _side).OrderBy(d => d.Id))
        {
            if (_h.Economy.Find(d.Object) is not { Category: ObjectCategory.Regiment } o) continue;
            var p = pending.GetValueOrDefault(d.To); pending[d.To] = new InTraining(p.N + 1, p.W10 + RegimentWeight10(o));
        }
    }
}
