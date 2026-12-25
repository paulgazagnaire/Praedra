using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Fleets;

namespace Praedra.Core.AI;

/// <summary>
/// The computer pursues too: the enemy attacked, lost heart and jumped, and the fleets that beat it off go after it (Paul 2026-12-24; order 76 part A). It reads what every player
/// reads: the choice the rules offer its own side, the ships its fleets saw jump, and its own picture of the refuge and of the worlds round the one it would leave.
/// rule: m7-pursuit §7
/// </summary>
public sealed partial class SimpleAi
{
    /// <summary>Fleets that were sent after the enemy today: nothing else is ordered for them.</summary>
    private readonly HashSet<int> _pursuing = new(); // membership only

    private void PlanPursuit()
    {
        _pursuing.Clear();
        if (!_p.Pursue) return;
        foreach (var c in _h.Pursuits.ChancesOf(_side))
        {
            var best = c.Refuges.Select(r => _h.Pursuits.Plan(_side, c.From, r.To)).Where(p => p != null && MayPursue(p)).Select(p => (Plan: p!, Odds: PursuitOdds(p!)))
                .Where(x => x.Odds >= PursueOdds).OrderByDescending(x => x.Plan.Ships.Count).ThenBy(x => x.Plan.Days).ThenBy(x => x.Plan.To, StringComparer.Ordinal).FirstOrDefault().Plan;
            if (best == null) continue;
            Note(_h.Pursuits.SubmitPursue(_side, best.From, best.To), "Pursue", $"{string.Join(", ", best.Going.Select(id => $"fleet {id}"))} {best.From} -> {best.To}, day {best.ArrivalDay}");
            _pursuing.UnionWith(best.Going);
        }
    }

    private int PursueOdds => _side == Side.Hand ? _p.HandPursueOddsPercent : _p.CollectivePursueOddsPercent;

    /// <summary>
    /// Its fleets as they are now against the ships it saw jump, as they were then, together with every armed fleet it knows of at the refuge. A look at the refuge from after the jump
    /// has the runners in it already. rule: m7-pursuit §7
    /// </summary>
    private double PursuitOdds(PursuitPlan plan)
    {
        var there = EnemyFleetsAt(plan.To);
        bool seen = _view == null || _view.Level(plan.To) == Praedra.Core.Fog.KnowledgeLevel.Held;
        if (!seen || there.Sum(x => x.Units.Count) < plan.Ships.Count) there = there.Append(new ArmedForce(null, plan.To, UnitsOf(plan.Ships))).ToList();
        return Duel(plan.Going.Select(id => S.Fleets[id]), there);
    }

    /// <summary>
    /// The world it leaves stays safe: no enemy fleet that it knows of stands there or one lane away (the refuge does not count: that is where it goes), and the world whose loss ends
    /// the game keeps a guard. A world that is not its own needs neither. rule: m7-pursuit §7
    /// </summary>
    private bool MayPursue(PursuitPlan plan)
    {
        if (!Held(plan.From)) return true;
        if (plan.From == CriticalSystem() && _h.Fleets.FleetsAt(plan.From).Where(f => f.Side == _side && f.Transit == null && !plan.Going.Contains(f.Id)).Sum(Str) < _p.HomeDefenceStrength) return false;
        var g = _h.Data.Galaxy;
        return !Threats().ContainsKey(plan.From)
            && (!g.TryFindSystem(plan.From, out int at) || !g.NeighboursOf(at).Select(n => g.Systems[n.System].Name).Any(n => n != plan.To && EnemyFleetsAt(n).Any(x => Str(x) > 0)));
    }
}
