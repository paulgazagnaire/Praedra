namespace Praedra.Core.SpaceBattle;

/// <summary>This part: the CIWS of an escort shoots at torpedoes that fly at the ship it escorts or at itself, before anything else. Whoever escorts nobody lets them by. A ship without CIWS lives by whom was told to stay beside it. rule: m7-space-battle §14.19</summary>
public sealed partial class SpaceBattle
{
    /// <summary>A pair of torpedoes in the air, and where it is in this tick.</summary>
    private readonly record struct Pair(Salvo Of, long X, long Y);

    private readonly List<Pair>[] _coming = { new(), new() }; // by the side they fly at: the pairs that it sees, the one that lands first first

    /// <summary>A battery books a pair under a number behind those of all ships and squadrons.</summary>
    private bool IsPair(int target) => target >= _units.Length;

    /// <summary>The pairs in the air, once a tick before anybody fires. rule: m7-space-battle §14.19 (2, 4)</summary>
    private void SeeTorpedoes()
    {
        _coming[0].Clear(); _coming[1].Clear();
        if (!Data.Params.CiwsAtTorpedoes) return;
        foreach (var v in _inAir)
        {
            if (v.Gun != GunKind.Torpedo) continue;
            int at = 1 - _units[v.Shooter].Side, all = Math.Max(1, v.Land - v.Fired), gone = Tick - v.Fired;
            long x = v.FromX + (v.ToX - v.FromX) * gone / all, y = v.FromY + (v.ToY - v.FromY) * gone / all;
            if (_units.Any(s => s.Out && s.Side == at && Sight.Sees(Sight.From(s.Class, s.M.Xmm, s.M.Ymm), x, y))) _coming[at].Add(new Pair(v, x, y));
        }
        foreach (var pairs in _coming) pairs.Sort((a, b) => (a.Of.Land, a.Of.N).CompareTo((b.Of.Land, b.Of.N)));
    }

    /// <summary>
    /// The pair that this turret takes: the one that lands first of those on its side, in its reach and in the clear. Each turret of a ship takes one of its own as long as there are enough of them, or all of them would
    /// swing to the same one and to the next one together. -1 = none. rule: m7-space-battle §14.19 (2)
    /// </summary>
    private int Incoming(SpaceShip s, SpaceBattery b, int mount)
    {
        int any = -1;
        if (s.Order is not { Kind: SpaceOrderKind.Escort } o) return any; // a ship that escorts nobody lets them by, also those that fly at itself. rule: m7-space-battle §14.19 (1)
        foreach (var pair in _coming[s.Side])
        {
            if (pair.Of.Target != o.Target && pair.Of.Target != s.Id) continue;
            int number = _units.Length + pair.Of.N;
            bool taken = Array.Exists(s.Guns, g => g.Booked.Exists(q => q.Target == number));
            if (taken && any >= 0 || !Reaches(s, b, mount, pair)) continue;
            if (!taken) return number;
            any = number;
        }
        return any;
    }

    private bool Reaches(SpaceShip s, SpaceBattery b, int mount, in Pair pair)
    {
        if (SideTo(s.M, pair.X, pair.Y) != b.Arc) return false;
        var (ax, ay) = Sight.OnHull(s.Class, s.M, 500); var (bx, by) = Sight.OnHull(s.Class, s.M, -500);
        if (Routes.Near(ax, ay, bx, by, pair.X, pair.Y) > Math.Min(b.ReachMm, Data.Params.CiwsAtTorpedoM * 1000L)) return false;
        var (x, y) = Mount(s.Class.Turrets[mount], s.M);
        return Scene.Open(x, y, s.Class.OverStoneMm, pair.X, pair.Y, s.Class.OverStoneMm);
    }

    /// <summary>The side of the ship on which this place lies; exactly on the line between two, the flank.</summary>
    private static GunArc SideTo(in Motion m, long x, long y)
    {
        int off = SpaceMath.Delta(m.H, SpaceMath.Direction(x - m.Xmm, y - m.Ymm)), size = Math.Abs(off);
        return size < SpaceMath.QuarterTurn / 2 ? GunArc.Bow : size > SpaceMath.HalfTurn - SpaceMath.QuarterTurn / 2 ? GunArc.Stern : off < 0 ? GunArc.Port : GunArc.Starboard;
    }

    /// <summary>What a turret is booked for is still there to be shot at.</summary>
    private bool StillThere(SpaceShip s, SpaceBattery b, int mount, int target) =>
        !IsPair(target) ? CanShoot(s, b, mount, _units[target]) : _coming[s.Side].Exists(p => p.Of.N == target - _units.Length && Reaches(s, b, mount, p));

    /// <summary>One turn at a pair: it falls whole or flies on whole, in the tick of the shot. rule: m7-space-battle §14.19 (3, 5), §Random draws</summary>
    private void ShootDown(SpaceShip s, int mount, int target)
    {
        int i = _coming[s.Side].FindIndex(p => p.Of.N == target - _units.Length);
        var pair = _coming[s.Side][i];
        bool down = _rng.NextInt(0, 99) < Data.Params.CiwsAtTorpedoPercent;
        var (x, y) = Mount(s.Class.Turrets[mount], s.M);
        _fired = true; s.FiredUntil = Tick + Data.Params.RevealTicks; // rule: m7-space-battle §13.5
        if (FirstShot[s.Side] < 0) FirstShot[s.Side] = Tick;
        if (down) { s.Tally.Torpedoes += 2; _coming[s.Side].RemoveAt(i); _inAir.Remove(pair.Of); }
        var e = new TorpedoesShotAt(Tick, pair.Of.N, s.Id, s.Class.Turrets[mount].Id, x, y, pair.X, pair.Y, down);
        int seers = Seers(s), other = Bit(1 - s.Side);
        Tell(e, seers);
        if ((seers & other) == 0) Tell(e with { Ship = -1, Mount = "", FromX = pair.X, FromY = pair.Y }, other); // it sees its torpedoes go, and not who did it. rule: m7-space-battle §16.7
    }
}
