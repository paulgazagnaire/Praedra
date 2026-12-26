using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

// The hunt: an attack on an enemy that is out of sight, at the mark of where it was seen last. rule: m7-space-battle §35
public sealed partial class SpaceBattle
{
    /// <summary>
    /// The orders with which these ships and squadrons hunt an enemy that their side does not see: the ships fly at the pace of the slowest of them, so that they are together when they find it; the
    /// squadrons fly ahead and look. Submit them as they are, or show them first with <see cref="Preview(IReadOnlyList{SpaceOrder}, IReadOnlyList{SpacePreview})"/>. rule: m7-space-battle §35
    /// </summary>
    public ImmutableArray<SpaceOrder> Hunt(IEnumerable<int> units, int target, AttackManner manner = AttackManner.Close)
    {
        var all = units.Distinct().ToList();
        var ships = all.Where(i => i >= 0 && i < _ships.Length && !_ships[i].Gone && !_ships[i].EnginesOut && _ships[i].Armed).ToList();
        int pace = ships.Count < 2 ? 0 : (int)(ships.Min(i => Flight.TopSpeed(_ships[i].Class, _ships[i].EngineHits)) / 1000);
        return all.Select(i => SpaceOrder.Attack(i, target, manner) with { Hunts = true, Pace = ships.Contains(i) ? pace : 0 }).ToImmutableArray();
    }

    /// <summary>The same from what one side sees, for a screen that has no battle at hand, only its view. Each ship with its own manner. rule: m7-space-battle §35</summary>
    public static ImmutableArray<SpaceOrder> Hunt(SpaceView view, IEnumerable<int> units, int target, Func<int, AttackManner> manner)
    {
        var all = units.Distinct().ToList();
        var ships = all.Select(view.Ship).OfType<ShipView>().Where(s => s.Systems[(int)SpaceSystem.Engines] < Flight.EnginesOut && s.Class.Batteries.Any(b => SpaceDamage.ShellsLeft(b.Shells, s.Systems[(int)SpaceSystem.Weapons]) > 0)).ToList();
        int pace = ships.Count < 2 ? 0 : (int)(ships.Min(s => Flight.TopSpeed(s.Class, s.Systems[(int)SpaceSystem.Engines])) / 1000);
        return all.Select(i => SpaceOrder.Attack(i, target, manner(i)) with { Hunts = true, Pace = ships.Any(s => s.Id == i) ? pace : 0 }).ToImmutableArray();
    }

    /// <summary>Its side has a mark of where it saw this ship last, and nobody has seen since that it is not there any more. rule: m7-space-battle §13.6</summary>
    private bool Marked(int side, int ship) => ship < _ships.Length && _marks[side].Length > 0 && _marks[side][ship].Shown;

    /// <summary>The hunted one is in sight: from here on it is an attack like every other, each as fast as it can.</summary>
    private SpaceOrder Sighted(SpaceOrder o) => o.Ship >= 0 && o.Ship < _units.Length && o.Target >= 0 && o.Target < _units.Length && Seen(_units[o.Ship].Side, _units[o.Target]) ? o with { Hunts = false, Pace = 0 } : o;

    private void GoesAtIt(SpaceShip s, SpaceOrder o)
    {
        s.Order = Sighted(o);
        if (s.PlanFor == o) s.PlanFor = s.Order;
        s.Helm = HelmOf(s, s.Order);
        s.RoundSince = _done;
    }

    private static SpaceClass? WithTheSlowest(SpaceShip s, SpaceOrder o)
    {
        long top = Flight.TopSpeed(s.Class, s.EngineHits), pace = o.Pace * 1000L;
        return pace <= 0 || pace >= top ? null : s.Class with { TopSpeed = s.Class.TopSpeed * pace / top };
    }

    /// <summary>A squadron that hunts has not come to the mark yet.</summary>
    private bool StillToLook(SpaceShip f, int target)
        => Marked(f.Side, target) && _marks[f.Side][target].M is var last && SpaceMath.Length(last.Xmm - f.M.Xmm, last.Ymm - f.M.Ymm) > 2 * Data.Params.FighterRingM * 1000L;
}
