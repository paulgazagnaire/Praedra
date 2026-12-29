namespace Praedra.Core.SpaceBattle;

/// <summary>
/// This part: more than eight. A side has at most <see cref="SpaceFleet.MostShips"/> ships on the field; the others wait in the Deep, and when one is lost or gone the next comes out behind the place where its
/// fleet started. rule: m7-space-battle §32
/// </summary>
public sealed partial class SpaceBattle
{
    // where it comes out. DEFAULT. rule: m7-space-battle §32.3
    private const long BackStepMm = 500_000, AsideStepMm = 1_000_000; // it looks for room further back, then further aside
    private const int AsideSteps = 4;
    private const long AheadOfFrontMm = 2_000_000; // of the closing edge
    private const int NoRoomTicks = 10;

    private bool _allThere;                                    // nobody waits any more
    private readonly List<int>[] _due = { new(), new() };      // by side: when the next ones come out, in order
    private readonly List<int>[] _open = { new(), new() };     // by side: who went and has nobody in its place yet
    private readonly int[] _lastGone = { -1, -1 };             // by side: the ship that left the field last

    /// <summary>The ships of this side that wait, the next one first. rule: m7-space-battle §32.1</summary>
    public IEnumerable<SpaceShip> Reserve(int side) => _ships.Where(s => s.InDeep && s.Side == side);

    /// <summary>
    /// It has given the field up: none of its ships there means to stay, or there is none and the last one flew away. Then nobody comes after them, for he would only have to run too. rule: m7-space-battle §32.4
    /// </summary>
    private bool GaveUp(int side)
    {
        bool any = false;
        foreach (var s in _ships)
        {
            if (s.Gone || s.Side != side) continue;
            if (s.Order?.Kind != SpaceOrderKind.Retreat) return false;
            any = true;
        }
        return any || _lastGone[side] >= 0 && _ships[_lastGone[side]].Left;
    }

    /// <summary>A field shuts the way out of the Deep as well as the way in: while one is there nobody comes, on either side. rule: m7-space-battle §21.6</summary>
    private bool Shut => _ships.Any(FieldHolds);

    /// <summary>A ship is not on the field any more, however it went.</summary>
    private void MakesRoom(SpaceShip s)
    {
        if (s.Squadron != null) return;
        _lastGone[s.Side] = s.Id; _open[s.Side].Add(s.Id);
    }

    /// <summary>The squadrons of this side that are in the battle, flying or ready aboard.</summary>
    private int Wings(int side) => _fighters.Count(f => !f.Gone && f.Side == side);

    /// <summary>Its squadrons that wait are aboard like the others, when it goes.</summary>
    private void WithItsHangar(SpaceShip s)
    {
        foreach (var f in _fighters) if (f.InDeep && f.Squadron!.Carrier == s.Id) f.InDeep = f.Gone = false;
    }

    /// <summary>The next ones come out of the Deep, and where a side has squadrons to spare aboard its ships, they get ready for those that are lost. rule: m7-space-battle §32.2, §32.6, §Tick order</summary>
    private void Relieve()
    {
        if (_allThere) return;
        _allThere = !_units.Any(s => s.InDeep);
        bool shut = Shut;
        for (int side = 0; side < 2; side++)
        {
            int waiting = Reserve(side).Count();
            if (waiting == 0) continue;
            var due = _due[side];
            for (int there = _ships.Count(s => !s.Gone && s.Side == side); there + due.Count < SpaceFleet.MostShips && due.Count < waiting;) due.Add(Tick + Data.Params.ReliefTicks);
            if (shut) for (int i = 0; i < due.Count; i++) due[i]++; // the seconds stand still, as those of a ship at the edge do. rule: m7-space-battle §21.6
            if (due.Count == 0 || due[0] > Tick || GaveUp(side)) continue;
            var next = Reserve(side).First();
            if (RoomFor(next) is not { } at) { due[0] = Tick + NoRoomTicks; continue; }
            due.RemoveAt(0);
            int instead = _open[side].Count > 0 ? _open[side][0] : -1;
            if (instead >= 0) _open[side].RemoveAt(0);
            next.M = at; next.InDeep = next.Gone = false;
            if (_flag[side] >= 0 && _ships[_flag[side]].Gone || _flag[side] < 0) _flag[side] = MostPowerful(side);
            _freeAt[next.Id] = Tick; // for the card: whom it shoots at by itself before he can have told it anything is no choice of his (§15.7, T635)
            Tell(new ShipArrived(Tick, next.Id, instead, at.Xmm, at.Ymm, at.H), Own(next));
            // the light of its way out is seen across the whole field, as at the start. rule: m7-space-battle §32.2, §13.6
            _marks[1 - side][next.Id] = new LastSeen { M = at, Tick = Tick, Shown = true };
            Tell(new ShipArrived(Tick, next.Id, -1, at.Xmm, at.Ymm, at.H), Bit(1 - side));
        }
        foreach (var f in _fighters) if (f.InDeep && !_ships[f.Squadron!.Carrier].Gone && (Scene.MostSquadrons == 0 || Wings(f.Side) < Scene.MostSquadrons)) f.InDeep = f.Gone = false;
    }

    /// <summary>
    /// Behind the middle of the places where its fleet started, bow as that one had it: the first place with room among the rocks and the ships and no enemy within `ReliefFarM`, further and further back, then
    /// aside. Where an enemy is near all of them, the one that is furthest from him. Null: no room anywhere now. rule: m7-space-battle §32.3
    /// </summary>
    private Motion? RoomFor(SpaceShip s)
    {
        var from = Scene.Ships.Where((x, i) => !x.Waits && _ships[i].Side == s.Side).ToList();
        long mx = from.Sum(x => x.X) / from.Count, my = from.Sum(x => x.Y) / from.Count, far = -1;
        int heading = from[0].Heading;
        Motion? best = null;
        var front = _frontFrom >= 0 && s.Side == Scene.Attacker ? FrontAfter(0) : (Front?)null;
        for (int aside = 0; aside <= 2 * AsideSteps; aside++)
        {
            long right = (aside + 1) / 2 * AsideStepMm * (aside % 2 == 0 ? -1 : 1);
            for (long back = 0; back <= 2 * Scene.RadiusMm; back += BackStepMm)
            {
                var m = new Motion
                {
                    X = (mx + SpaceMath.Scale(right, SpaceMath.Cos(heading)) - SpaceMath.Scale(back, SpaceMath.Sin(heading))) * 1000,
                    Y = (my - SpaceMath.Scale(right, SpaceMath.Sin(heading)) - SpaceMath.Scale(back, SpaceMath.Cos(heading))) * 1000, H = heading,
                };
                if (!Clear(Scene, s.Class, m) || _ships.Any(x => !x.Gone && Apart(x.M, m) < Data.Params.ClearMm(x.Class, s.Class)) || front is { } f && f.Ahead(m.Xmm, m.Ymm) < AheadOfFrontMm) continue;
                long near = _ships.Where(x => !x.Gone && x.Side != s.Side).Select(x => Apart(x.M, m)).DefaultIfEmpty(long.MaxValue).Min();
                if (near >= Data.Params.ReliefFarM * 1000L) return m;
                if (near > far) (best, far) = (m, near);
            }
        }
        return best;
    }
}
