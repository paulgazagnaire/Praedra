namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The simple head for the squadrons of a side, whoever leads its ships: bombers go for a big enemy whose shield is down or nearly, the dogfighters go with them and keep
/// enemy squadrons off, and a bomber without torpedoes goes home for new ones. In between they defend their ships by themselves. It knows only what its side sees, and it
/// gives no order twice. rule: m7-space-battle §14.10, §18.7
/// </summary>
public sealed class WingHead
{
    private const int ThinkTicks = 10;              // no order more often than once a second. rule: m7-space-battle §18
    private const long StrikeMm = 6_000_000;        // a target for the bombers lies so near to one of their ships at most. rule: m7-space-battle §14.10
    private const int OpenPercent = 25, ShutPercent = 50; // of its shield: they go below this, and turn back above that. rule: m7-space-battle §14.10
    private const int BegunPercent = 75;            // of its shield: squadrons that wait for it by themselves are sent below this. DEFAULT. rule: m7-space-battle §14.10
    private const int MendedPercent = 80;           // of its hull: aboard it stays until then. rule: m7-space-battle §14.6
    private const long FarStrikeMm = 10_000_000;    // for a target that lies still for StillTicks they go this far. DEFAULT. rule: m7-space-battle §14.10
    private const int StillTicks = 200, StillPercent = 5; // slower than this share of its top speed for so long: it lies there. rule: m7-space-battle §14.10
    private const long AlarmMm = 10_000_000;       // an enemy so near to the biggest ship: the dogfighters are out and round it. rule: m7-space-battle §14.10
    private const long GuardMm = 2_500_000;         // an enemy squadron so near to a bomber is taken by the dogfighters. rule: m7-space-battle §14.10

    private readonly int _side;
    private readonly Dictionary<int, int> _still = new(); // enemy ship -> since when it lies still. Only looked up, never gone through
    public WingHead(int side) => _side = side;

    public void Think(SpaceView v, List<SpaceOrder> orders)
    {
        if (v.Tick % ThinkTicks != 0 || v.Fighters.IsEmpty) return;
        var own = v.Fighters.Where(f => f.Side == _side).ToList();
        if (own.Count == 0) return;
        var ships = v.Ships.Where(s => s.Side == _side).ToList();
        var enemies = v.Ships.Where(s => s.Side != _side).ToList();
        var foes = v.Fighters.Where(f => f.Side != _side && f.Motion != null).ToList();
        foreach (var e in enemies)
            if (e.Motion.Speed * 100 > e.Class.TopSpeed * StillPercent) _still.Remove(e.Id); else _still.TryAdd(e.Id, v.Tick);
        bool Lies(ShipView e) => _still.TryGetValue(e.Id, out int since) && v.Tick - since >= StillTicks;
        // the dogfighters wait for nobody's shield: as soon as an enemy is near they are out and round the biggest ship. rule: m7-space-battle §14.10
        var big = ships.OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault();
        bool alarm = big != null && (enemies.Any(e => Far(big.Motion, e.Motion) <= AlarmMm) || foes.Any(e => Far(big.Motion, e.Motion!.Value) <= AlarmMm));
        foreach (var wing in own.GroupBy(f => f.Carrier).OrderBy(g => g.Key).Select(g => g.ToList()))
        {
            var bombers = wing.Where(f => f.Class.Fighter!.Bomber).ToList();
            int home = v.Data.Params.WingHomePercent;
            // one that has just come home badly hurt mends first. rule: m7-space-battle §14.6
            bool Fit(FighterView f) => home == 0 || f.Hull * 100 >= f.Class.HullMilli * (long)(f.Motion == null ? Math.Max(home, MendedPercent) : home);
            var armed = bombers.Where(f => f.Torpedoes > 0 && f.State != FighterState.Rearming && Fit(f)).ToList();
            // from where they start: their ship, or the first of them that is out
            var at = ships.FirstOrDefault(s => s.Id == wing[0].Carrier)?.Motion ?? wing.Select(f => f.Motion).FirstOrDefault(m => m != null) ?? default;
            int now = armed.Select(f => f.Order).FirstOrDefault(o => o is { Kind: SpaceOrderKind.Attack } && enemies.Any(e => e.Id == o.Target))?.Target ?? -1;
            // small ships are for the guns of the big ones: their CIWS shoots a bomber down before it is through. Only when there is nothing else
            bool any = enemies.Any(e => !e.Class.Small);
            // squadrons that wait for the shield by themselves are told as soon as our guns have begun on it, and are never called back from it. rule: m7-space-battle §14.7, §14.10
            bool wait = v.Data.Params.WingGoInPercent < 100;
            int open = wait ? BegunPercent : OpenPercent, shut = wait ? 100 : ShutPercent;
            // whoever nobody covers comes first, wherever it is: their shield does not count and nobody shoots at them there. rule: m7-space-battle §14.10, §14.16
            var bare = enemies.Where(e => e.Uncovered).OrderByDescending(e => e.Id == now).ThenByDescending(e => e.Class.Cost).ThenBy(e => e.Id).FirstOrDefault();
            var prey = bare ?? (armed.Count == 0 ? null : enemies.Where(e => (!e.Class.Small || !any) && (e.Shield * 100 <= (long)(e.Id == now ? shut : open) * e.Class.ShieldMilli) && (e.Id == now || Far(at, e.Motion) <= (Lies(e) ? FarStrikeMm : StrikeMm)))
                .OrderByDescending(e => e.Id == now).ThenByDescending(e => e.Class.Cost).ThenBy(e => e.Id).FirstOrDefault());
            // they start from their deck by themselves; the head sends them only at a ship that nobody covers, and none that is on its way. rule: m7-space-battle §14.17
            bool decks = v.Data.Params.BombersStartPercent < 100 && bombers.Count > 0 && bombers.All(f => Haven(f, ships, own));
            if (decks && bare == null) prey = bombers.Where(f => f.Motion != null && f.Torpedoes > 0).Select(f => f.Order).FirstOrDefault(o => o is { Kind: SpaceOrderKind.Attack } && enemies.Any(e => e.Id == o.Target)) is { } strike ? enemies.First(e => e.Id == strike.Target) : null;
            foreach (var f in bombers)
            {
                if (decks && (bare == null || f.Torpedoes == 0 || f.Order != null)) continue;
                if (f.Torpedoes == 0 && f.Motion != null) { if (v.Data.Params.DockRearms && f.Order?.Kind != SpaceOrderKind.Recall && Haven(f, ships, own)) orders.Add(SpaceOrder.Recall(f.Id)); continue; }
                if (!armed.Contains(f)) continue;
                if (prey != null) { if (f.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != prey.Id) orders.Add(SpaceOrder.Attack(f.Id, prey.Id)); }
                else if (f.Motion != null && f.Order is { Kind: SpaceOrderKind.Attack } and { } on && enemies.Any(e => e.Id == on.Target)) Home(f);
            }
            var strikers = bombers.Where(f => f.Motion != null).ToList();
            foreach (var f in wing.Where(f => !f.Class.Fighter!.Bomber && Fit(f)))
            {
                bool hunts = f.Order is { Kind: SpaceOrderKind.Attack } o && foes.Any(e => e.Id == o.Target);
                if (hunts) continue;
                var near = f.Motion is not { } m ? null : foes.Where(e => strikers.Any(b => Far(b.Motion!.Value, e.Motion!.Value) <= GuardMm)).OrderByDescending(e => e.Class.Fighter!.Bomber)
                    .ThenBy(e => Far(m, e.Motion!.Value)).ThenBy(e => e.Id).FirstOrDefault();
                if (near != null) orders.Add(SpaceOrder.Attack(f.Id, near.Id));
                else if (prey != null) { if (f.Order is not { Kind: SpaceOrderKind.Attack } p || p.Target != prey.Id) orders.Add(SpaceOrder.Attack(f.Id, prey.Id)); }
                else if (alarm) { if (f.Order is not { Kind: SpaceOrderKind.Escort } g || g.Target != big!.Id) orders.Add(SpaceOrder.Escort(f.Id, big!.Id)); }
                else if (f.Motion != null && f.Order is { Kind: SpaceOrderKind.Attack } and { } on && enemies.Any(e => e.Id == on.Target)) Home(f);
            }

            // squadrons of a planet without a ship of theirs see nobody: they fly to where the nearest enemy was seen last. rule: m7-campaign-battles §Who stands where
            if (ships.Count == 0 && wing[0].Carrier < 0 && enemies.Count == 0 && v.Marks.MinBy(m => (Far(at, m.Motion), m.Id)) is { } last)
                foreach (var f in wing.Where(f => f.Motion != null && (f.Order is not { Kind: SpaceOrderKind.Move, Points: [var to] } || to != (last.Motion.Xmm, last.Motion.Ymm)))) orders.Add(SpaceOrder.Move(f.Id, (last.Motion.Xmm, last.Motion.Ymm)));

            // back to the ship it belongs to, or to the biggest one
            void Home(FighterView f)
            {
                var ward = ships.FirstOrDefault(s => s.Id == f.Carrier) ?? big;
                if (ward != null) orders.Add(SpaceOrder.Escort(f.Id, ward.Id));
            }
        }
    }

    /// <summary>Its own ship is there, or another one has a free place.</summary>
    private static bool Haven(FighterView f, List<ShipView> ships, List<FighterView> own) =>
        ships.Any(s => s.Id == f.Carrier || s.Class.Hangar > own.Count(x => x != f && (x.Carrier == s.Id || x.LandsOn == s.Id)));

    private static long Far(in Motion a, in Motion b) => SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm);
}
