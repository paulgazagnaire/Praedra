using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>How the field generator of a ship is set. Self: on as soon as an enemy it sees is about to leave, off again some time after the last one. rule: m7-space-battle §21.2</summary>
public enum FieldSwitch { Self, On, Off }

/// <summary>What keeps a ship at the edge from leaving: its count does not start, or stands still. rule: m7-space-battle §21.1, §22.4</summary>
public enum JumpHold { None, Field, Beam }

/// <summary>A field generator that runs, or could. Power: 0 to 1000 while it builds up, at 1000 the field is there. Switch: only for a ship of one's own. rule: m7-space-battle §21.2</summary>
public sealed record FieldView(FieldSwitch? Switch, int Power)
{
    public bool Holds => Power >= SpaceBattle.FullPower;
}

/// <summary>
/// An enemy field keeps this side here. All it learns of the ship that does it is the direction, one of eight, from the middle of its own ships at (X, Y): 0 = north, 1 = north-east and so on
/// clockwise. Ship: its number while this side sees it, else -1. rule: m7-space-battle §21.3
/// </summary>
public sealed record Trap(int Eighth, int Ship, long X, long Y, int Since);

/// <summary>What switching a field on would do: from when it holds, who of the enemies in sight wants to leave now, and from how much further off the ship itself is seen. rule: m7-space-battle §21.4</summary>
public sealed record FieldPreview(int HoldsAt, ImmutableArray<int> Leaving, int SeenPercent);

public sealed partial class SpaceShip
{
    public FieldSwitch FieldSwitch { get; internal set; }
    internal int FieldTicks;        // so long its field has been building up, no more than it takes; 0 = off
    internal int FieldFor = -1;     // by itself it stays on up to this tick
    /// <summary>It is at the edge, wants to leave, and this holds its count.</summary>
    public JumpHold JumpHeld { get; internal set; }
}

// Interdiction: a ship that keeps everybody of the other side in the battle, from wherever it is. rule: m7-space-battle §21
public sealed partial class SpaceBattle
{
    public const int FullPower = 1000;
    private const int Eighths = 8;

    private sealed class Trapped_ { public int By = -1, Since, Told; public int Eighth; public long X, Y; }
    private readonly Trapped_[] _trapped = { new(), new() }; // by side: the enemy ship whose field holds it, -1 = none
    private readonly int[] _helplessHeld = new int[2];       // so long a side that could hurt nobody was kept here. rule: m7-space-battle §21.5

    private readonly int[] _outruns = new int[2];            // so long everybody who is left of a side runs along the edge and nobody has hit one of them. rule: m7-space-battle §21.8

    private static bool FieldWorks(SpaceShip s) => !s.Gone && s.Class.HasField && s.Hits(SpaceSystem.HoldBeam) < SpaceDamage.Broken;

    /// <summary>Every field generator does what its switch says; then who is held by one. rule: m7-space-battle §21.2, §21.3, §Tick order</summary>
    private void Fields()
    {
        foreach (var s in _ships)
        {
            if (!s.Class.HasField) continue;
            // by itself: an enemy that it sees wants to leave, or one that the enemy must bring home may jump as soon as the field holds
            if (_ships.Any(x => x.Side != s.Side && x.Leaving && Seen(s.Side, x)) || MayJumpHome(1 - s.Side)) s.FieldFor = Tick + Data.Params.FieldStaysTicks;
            bool on = FieldWorks(s) && (s.FieldSwitch == FieldSwitch.On || s.FieldSwitch == FieldSwitch.Self && Tick <= s.FieldFor);
            if (on != s.FieldTicks > 0) Tell(new FieldChanged(Tick, s.Id, on), Seers(s));
            s.FieldTicks = !on ? 0 : Math.Min(Data.Params.FieldBuildTicks, s.FieldTicks + 1);
        }
        for (int side = 0; side < 2; side++)
        {
            var t = _trapped[side];
            var own = _ships.Where(x => x.Side == side && !x.Gone).ToList();
            long x = own.Count == 0 ? 0 : own.Sum(s => s.M.Xmm) / own.Count, y = own.Count == 0 ? 0 : own.Sum(s => s.M.Ymm) / own.Count;
            bool shut = own.Count > 0 && _ships.Any(s => s.Side != side && FieldHolds(s)), let = Outrun(side);
            var free = own.Where(s => !Docked(s)).ToList(); // who lies in its dock cannot leave and keeps nobody here. rule: m7-space-battle §21.8, §31.8
            _outruns[side] = shut && free.Count > 0 && free.All(s => s.LastHit < Tick - 1 && (s.JumpHeld == JumpHold.Field || let && s.Leaving && s.JumpAt >= 0)) ? _outruns[side] + 1 : 0;
            var by = !shut || Outrun(side) ? null : _ships.Where(s => s.Side != side && FieldHolds(s)).MinBy(s => SpaceMath.Length(s.M.Xmm - x, s.M.Ymm - y));
            // the direction is told anew every ten seconds, so that nobody can take a bearing on the ship from the tick in which it changes
            if (by?.Id == t.By && (by == null || Tick - t.Told < Data.Params.FieldHintTicks)) continue;
            if (by != null) (t.Eighth, t.X, t.Y, t.Told) = (SpaceMath.Wrap(SpaceMath.Direction(by.M.Xmm - x, by.M.Ymm - y) + SpaceMath.Turn / Eighths / 2) / (SpaceMath.Turn / Eighths), x, y, Tick);
            bool was = t.By >= 0;
            t.By = by?.Id ?? -1;
            if (!was) t.Since = Tick;
            if (was != t.By >= 0) Tell(new SideTrapped(Tick, side, t.By >= 0, t.Eighth, Outrun(side)), Outrun(side) ? AllSides : Bit(side) | TruthOnly); // whose field it is learns that it holds nobody any more
        }
    }

    /// <summary>The task of this side is to bring ships home, one of them is still there, and in the time a field needs to build up their drives are ready. Both sides know that clock. rule: m7-space-battle §21.2, §31</summary>
    private bool MayJumpHome(int side) => Scene.Task is { Kind: SpaceTaskKind.Escort } task && task.Side == side && Tick + Data.Params.FieldBuildTicks >= task.Ready && task.Ships.Any(i => !_ships[i].Gone);

    /// <summary>Nobody has caught them: a field does not hold a whole side for ever that runs and is not hit. rule: m7-space-battle §21.8</summary>
    private bool Outrun(int side) => Data.Params.FieldOutrunTicks > 0 && _outruns[side] >= Data.Params.FieldOutrunTicks;

    private const int OutrunWarnTicks = 300; // so long before that both sides are told: who hunts can still send his fast ones (the Admiral, 2026-12-26). rule: m7-space-battle §21.8
    private int LetsGoAt(int side) => Data.Params.FieldOutrunTicks - _outruns[side] is > 0 and <= OutrunWarnTicks and var left ? Tick + left : -1;

    private bool FieldHolds(SpaceShip s) => FieldWorks(s) && s.FieldTicks >= Data.Params.FieldBuildTicks;

    private Trap? TrapOf(int side) => _trapped[side] is { By: >= 0 } t ? new Trap(t.Eighth, Seen(side, _ships[t.By]) ? t.By : -1, t.X, t.Y, t.Since) : null;

    /// <summary>Its generator as this side may know it: its own always, that of an enemy while it runs. rule: m7-space-battle §21.2</summary>
    private FieldView? FieldOf(SpaceShip s, bool own) => !s.Class.HasField || !own && s.FieldTicks == 0 ? null : new FieldView(own ? s.FieldSwitch : null, s.FieldTicks * FullPower / Data.Params.FieldBuildTicks);

    /// <summary>What would hold the count of this ship at the edge now. rule: m7-space-battle §21.1</summary>
    private JumpHold Holder(SpaceShip s) => _ships[s.Id].Caught ? JumpHold.Beam : _trapped[s.Side].By >= 0 ? JumpHold.Field : JumpHold.None;

    private bool IsKept(int side) => _trapped[side].By >= 0 || _ships.Any(s => s.Side == side && !s.Gone && s.Caught);

    /// <summary>A count that is held stands still, and goes on where it was when nothing holds it any more. rule: m7-space-battle §21.1</summary>
    private void HoldCount(SpaceShip s)
    {
        var by = Retreats(s) && (s.JumpAt >= 0 || s.JumpHeld == JumpHold.Field /* on its run along the edge a long one swings out of the strip now and then: held all the same */ || AtEdge(s.M) && s.Leg == s.Order!.Points.Length - 1) ? Holder(s) : JumpHold.None;
        if (by != JumpHold.None && s.JumpAt >= 0) s.JumpAt++;
        if (by == s.JumpHeld) return;
        bool ran = s.JumpHeld == JumpHold.Field;
        s.JumpHeld = by;
        if (!Retreats(s)) return;
        if (ran && s.JumpAt < 0 && CountsDown(s)) s.JumpAt = Tick + Data.Params.JumpTicks; // it had come to the edge: it begins at once, wherever its run along it has brought it. rule: m7-space-battle §21.7
        Tell(new JumpStopped(Tick, s.Id, by), Seers(s));
        if (by == JumpHold.None && s.JumpAt >= 0) Tell(new ShipJumps(Tick, s.Id, s.JumpAt), Seers(s));
    }

    private FieldPreview FieldShown(SpaceShip s, FieldSwitch to) => new(to == FieldSwitch.Off ? -1 : _done + Math.Max(1, Data.Params.FieldBuildTicks - s.FieldTicks),
        _ships.Where(x => x.Side != s.Side && x.Leaving && Seen(s.Side, x)).Select(x => x.Id).ToImmutableArray(), Data.Params.FieldSightPercent);

    /// <summary>What this file decides of the future; ships without such gear add nothing. rule: m7-space-battle §17.1</summary>
    private void AddSpecials(ref StateMark h)
    {
        foreach (var s in _ships) if (s.Class.HasField) { h.Add((int)s.FieldSwitch); h.Add(s.FieldTicks); h.Add(s.FieldFor); }
        foreach (var s in _ships) if (s.BeamTicks > 0) { h.Add(s.BeamTarget); h.Add(s.BeamTicks); }
        foreach (var s in _ships) if (s.Habit != default) { h.Add((int)s.Habit); h.Add(s.RoundOff); h.Add(s.RoundSince); }
        foreach (var s in _ships) if (s.Order is { Leader: >= 0 }) { h.Add(s.Catches); h.Add(s.Together ? 1 : 0); h.Add(s.Beside?.Mark ?? 0); }
        foreach (var t in _trapped) if (t.By >= 0) { h.Add(t.By); h.Add(t.Told); }
        for (int side = 0; side < 2; side++) if (_helplessHeld[side] > 0) h.Add(_helplessHeld[side]);
        for (int side = 0; side < 2; side++) if (_outruns[side] > 0) h.Add(_outruns[side]);
        foreach (var s in _ships) if (s.Holds > 0) { h.Add(s.Id); h.Add(s.Holds); }
        foreach (var s in _ships) if (s.AloneTicks > 0) { h.Add(s.Id); h.Add(s.AloneTicks); } // it gives up by this count. rule: m7-space-battle §31.8
        if (AdmiralPercent(0) + AdmiralPercent(1) > 0) { h.Add(_flag[0]); h.Add(_flag[1]); }
        if (_frontFrom >= 0 || _allSeen) { h.Add(_frontFrom); h.Add(_frontIn); h.Add(_allSeen ? 1 : 0); }
    }
}
