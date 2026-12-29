namespace Praedra.Core.SpaceBattle;

/// <summary>This part: whoever is left alone in its dock gives up. rule: m7-space-battle §31.8 (the Admiral, order 242)</summary>
public sealed partial class SpaceBattle
{
    private bool _dockAlone; // only ships in their dock are left of a side

    /// <summary>
    /// The ships that a raid came for are all that is left of their side, no squadron that can still hurt anybody and nobody in the Deep either: they can neither leave nor be helped. Each of them gives up when an armed enemy has had it in reach for
    /// <see cref="SpaceParams.DockGivesUpTicks"/>, all told: its crew leaves it and blows it up, and it is destroyed. The time stands still while nobody is there. A Snare alone, one shell every 20 s, fired at a Tender for ten minutes until the
    /// time of the battle was over (Night Shift, start 406). Dead engines alone are no dock: that ship fights on. rule: m7-space-battle §31.8
    /// </summary>
    private void DocksGiveUp()
    {
        _dockAlone = false;
        if (!Data.Params.Guns || Data.Params.DockGivesUpTicks <= 0 || Scene.Task is not { Kind: SpaceTaskKind.Raid } task) return;
        bool strikes = Strikes(task.Side); // a squadron that can hurt nobody helps nobody
        foreach (var s in _units) if (s.Side == task.Side && (!s.Gone || s.InDeep) && !Docked(s) && (s.Squadron == null || strikes)) return;
        _dockAlone = true;
        foreach (int id in task.Ships)
        {
            var s = _ships[id]; s.Pressed = false;
            if (s.Gone || Presses(s) is not { } by) continue;
            s.Pressed = true;
            if (s.AloneTicks++ == 0) TellOfDock(id, by, false);
            if (s.AloneTicks < Data.Params.DockGivesUpTicks) continue;
            s.LastBy = by.Id; s.GaveUp = true; Die(s);
            TellOfDock(id, by, true); // after its end: the news of a destroyed ship takes away every line about it
        }
    }

    /// <summary>Both sides are told, but whom it gives up to only the side that sees that ship. rule: m7-space-battle §31.8, §12.2</summary>
    private void TellOfDock(int ship, SpaceShip by, bool done)
    {
        for (int side = 0; side < 2; side++) Tell(new DockGivesUp(Tick, ship, by.Side == side || Seen(side, by) ? by.Id : -1, done), Bit(side));
        Tell(new DockGivesUp(Tick, ship, by.Id, done), TruthOnly);
    }

    /// <summary>The nearest enemy ship that has it in reach of guns that can hurt it, in sight or not: its place is known; null = none. rule: m7-space-battle §31.8, §15.3</summary>
    private SpaceShip? Presses(SpaceShip s) => _ships.Where(x => x.Side != s.Side && !x.Gone && Gap(x.Class, x.M, s.Class, s.M) <= HurtsFrom(x, s, false)).MinBy(x => (Gap(x.Class, x.M, s.Class, s.M), x.Id));

    /// <summary>What both sides are told of the one that gives up next: which, in how many ticks, and whether its time runs. Nothing when no enemy is left that could hurt it: then it does not come to that. rule: m7-space-battle §31.8</summary>
    private DockAlone? NextToGiveUp() => Result != null || !_dockAlone || Scene.Task is not { } task || IsHelpless(1 - task.Side) ? null
        : task.Ships.Select(i => _ships[i]).Where(s => !s.Gone).MinBy(s => (-s.AloneTicks, s.Id)) is { } next ? new(next.Id, Data.Params.DockGivesUpTicks - next.AloneTicks, next.Pressed) : null;
}

/// <summary>A ship in its dock, alone, that gives up. <paramref name="In"/>: after so many ticks more with an armed enemy in reach. <paramref name="Runs"/>: one is there now. rule: m7-space-battle §31.8</summary>
public sealed record DockAlone(int Ship, int In, bool Runs);
