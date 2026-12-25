using Praedra.Core.SpaceBattle;

// `--orders` of `sim space run`, `fights` and `battle`: orders by hand for some ships, to show what they do; everybody else is led as always. rule: m7-space-battle §17.5
internal static partial class SpaceCmd
{
    /// <summary>One order: from this tick on, until the ship has it.</summary>
    private sealed record ByHand(int Tick, int Ship, SpaceOrder Order)
    {
        /// <summary>One click for several ships. rule: m7-space-battle §25</summary>
        public (int[] Ships, FormationKind Kind, long X, long Y)? Form { get; init; }
        public bool Leads(int ship) => Form is { } f ? f.Ships.Contains(ship) : ship == Ship && Order.Kind is not (SpaceOrderKind.Field or SpaceOrderKind.Behaviour);
    }

    /// <summary>`<second>:<ship>:<what>[:<target, or on and off>]`, several with commas; for a formation `<second>:<ship>+<ship>+...:<line, column or wedge>:<x>;<y>` in metres.</summary>
    private static List<ByHand> ByHands(string text) => text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(one =>
    {
        string[] w = one.Split(':');
        ArgumentException Wrong(string why) => new($"--orders '{one}': {why}. It is <second>:<ship>:<what>[:<target>], for example 30:0:hold:2.");
        if (w.Length == 4 && Enum.TryParse(w[2], true, out FormationKind kind) && Enum.IsDefined(kind))
        {
            var ships = w[1].Split('+').Select(x => int.TryParse(x, out int id) ? id : throw Wrong("the ships are numbers with +")).ToArray();
            var at = w[3].Split(';').Select(x => long.TryParse(x, out long m) ? m * 1000 : throw Wrong("the place is <x>;<y> in metres")).ToArray();
            if (at.Length != 2 || !int.TryParse(w[0], out int from)) throw Wrong("a formation is <second>:<ship>+<ship>:line:<x>;<y>");
            return new ByHand(from * 10, ships[0], SpaceOrder.Stop(ships[0])) { Form = (ships, kind, at[0], at[1]) };
        }
        if (w.Length < 3 || !int.TryParse(w[0], out int second) || !int.TryParse(w[1], out int ship)) throw Wrong("a second, a ship and what it is to do");
        int Target() => w.Length > 3 && int.TryParse(w[3], out int t) ? t : throw Wrong("the number of a ship is missing");
        return new ByHand(second * 10, ship, w[2] switch
        {
            "attack" => SpaceOrder.Attack(ship, Target()),
            "keepaway" => SpaceOrder.Attack(ship, Target(), AttackManner.KeepAway),
            "frombehind" => SpaceOrder.Attack(ship, Target(), AttackManner.FromBehind),
            "hold" => SpaceOrder.Hold(ship, Target()),
            "escort" => SpaceOrder.Escort(ship, Target(), SpaceMath.HalfTurn),
            "retreat" => SpaceOrder.Retreat(ship),
            "stop" => SpaceOrder.Stop(ship),
            "contact" => SpaceOrder.Towards(ship, Target()),
            "passive" => SpaceOrder.Behave(ship, SpaceBehaviour.Passive),
            "field" => SpaceOrder.Field(ship, w.Length > 3 && Enum.TryParse(w[3], true, out FieldSwitch to) ? to : throw Wrong("on, off or self")),
            var no => throw Wrong($"'{no}' is none of attack, keepaway, frombehind, hold, escort, retreat, stop, field, contact, passive, line, column, wedge"),
        });
    }).ToList();

    /// <summary>Gives the orders by hand, and passes on those of the leader for all ships that have none. An attack waits until its target is in sight; until then the leader leads the ship.</summary>
    private sealed class WithOrders(ISpaceCommander? leader, List<ByHand> orders) : ISpaceCommander
    {
        private readonly HashSet<ByHand> _done = new();

        public IReadOnlyList<SpaceOrder> Think(SpaceView v) => All(v).ToList();

        private IEnumerable<SpaceOrder> All(SpaceView v)
        {
            foreach (var o in leader?.Think(v) ?? Array.Empty<SpaceOrder>())
                if (!_done.Any(h => h.Leads(o.Ship))) yield return o;
            if (v.Tick % 10 != 0) yield break;
            foreach (var h in orders)
            {
                if (h.Tick > v.Tick || _done.Contains(h) || v.Ship(h.Ship) is not { } s || s.Side != v.Side) continue;
                if (h.Order.Kind == SpaceOrderKind.Attack && v.Ship(h.Order.Target) == null || h.Order.Contact > 0 && v.Contacts.All(c => c.Number != h.Order.Contact)) continue; // not in sight yet
                _done.Add(h);
                if (h.Form is not { } f) { yield return h.Order; continue; }
                foreach (var o in Formation.Orders(v, f.Ships, f.Kind, f.X, f.Y)) yield return o;
            }
        }
    }
}
