using System.Text;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The log of a battle: one JSON object per line, whole numbers only, a header, then a step line and the events of every tick. The film page and the
/// screen play it. rule: m7-space-battle §16
/// </summary>
public sealed class SpaceLog
{
    private const int WayEvery = 5; // rule: m7-space-battle §16.5 (plan)

    private readonly List<string> _lines = new();

    public IReadOnlyList<string> Lines => _lines;

    internal void Header(SpaceBattle b)
    {
        var s = new StringBuilder();
        s.Append("{\"log\":\"praedra-space\",\"v\":1,\"source\":\"Praedra.Core\",\"tickMs\":100,\"seed\":").Append(b.Seed);
        s.Append(",\"field\":{\"radius\":").Append(b.Scene.RadiusMm).Append('}');
        if (b.Scene.Ground is { } g) s.Append(",\"ground\":{\"id\":\"").Append(g.Id).Append("\",\"wide\":").Append(g.IsWide ? 1 : 0).Append(",\"attacker\":\"").Append(Side(b.Scene.Attacker)).Append('"').Append(g.Turn != 0 || g.Mirrored ? $",\"turn\":{g.Turn},\"mirrored\":{(g.Mirrored ? 1 : 0)}" : "").Append('}'); // rule: m7-space-battle §20.5
        s.Append(",\"flagships\":[").Append(b.Flagship(0)).Append(',').Append(b.Flagship(1)).Append(']'); // rule: m7-space-battle §28.4
        if (b.Scene.Admirals != default) s.Append(",\"admirals\":[").Append(b.Scene.Admirals.Hand).Append(',').Append(b.Scene.Admirals.Collective).Append(']');
        Shapes("rocks", b.Scene.Rocks, true);
        Shapes("gas", b.Scene.Gas, false);
        s.Append(",\"cols\":[\"id\",\"x\",\"y\",\"h\",\"vx\",\"vy\",\"main\",\"jetDir\",\"jet\",\"turn\",\"hull\",\"shield\",\"seenBy\",\"state\"],\"ships\":[");
        foreach (var x in b.Ships.Concat(b.Fighters))
        {
            var c = x.Class;
            if (x.Id > 0) s.Append(',');
            s.Append("{\"id\":").Append(x.Id).Append(",\"cls\":\"").Append(c.Name).Append("\",\"side\":\"").Append(c.Side == 0 ? "Hand" : "Collective")
                .Append(x.Squadron is { } w ? $"\",\"kind\":\"squadron\",\"carrier\":{w.Carrier},\"torpedoes\":{w.Torpedoes},\"length\":" : "\",\"kind\":\"ship\",\"length\":").Append(c.LengthMm).Append(",\"width\":").Append(c.WidthMm).Append(",\"topSpeed\":").Append(Speed(c.TopSpeed))
                .Append(x.InDeep ? ",\"waits\":1" : "").Append(",\"burnTicks\":").Append(c.BurnTicks).Append(",\"sight\":").Append(c.SightMm).Append(",\"hull\":").Append(c.HullMilli)
                .Append(",\"shield\":").Append(c.ShieldMilli).Append(",\"turrets\":[").AppendJoin(',', c.Turrets.Select(t => $"{{\"id\":\"{t.Id}\",\"at\":[{t.AlongMm},{t.AcrossMm}],\"on\":\"{t.On}\"}}"))
                .Append("],\"batteries\":[").AppendJoin(',', c.Batteries.Select(g => $"{{\"gun\":\"{Low(g.Gun)}\",\"arc\":\"{Low(g.Arc)}\",\"reach\":{g.ReachMm},\"reload\":{g.ReloadTicks},"
                    + $"\"turns\":[{string.Join(',', g.Turns)}],\"mounts\":[{string.Join(',', g.Mounts.Select(m => $"\"{c.Turrets[m].Id}\""))}]}}")).Append("]}");
        }
        _lines.Add(s.Append("]}").ToString());

        void Shapes(string name, IReadOnlyList<SpaceShape> shapes, bool size)
        {
            s.Append(",\"").Append(name).Append("\":[");
            for (int i = 0; i < shapes.Count; i++)
            {
                if (i > 0) s.Append(',');
                s.Append("{\"id\":").Append(shapes[i].Id);
                if (size) s.Append(",\"size\":\"").Append(shapes[i].Size).Append('"');
                if (shapes[i].Look is { } look) s.Append(",\"look\":").Append(look);
                s.Append(",\"circles\":[").AppendJoin(',', shapes[i].Circles.Select(c => $"[{c.X},{c.Y},{c.R}]")).Append("]}");
            }
            s.Append(']');
        }
    }

    /// <summary>Micrometres a tick to millimetres a second.</summary>
    private static long Speed(long v) => v / 100;
    private static int Angle(int a) => a / 1000;

    private static string Low<T>(T name) where T : struct, Enum => name.ToString().ToLowerInvariant();

    /// <summary>One row for each unit that is still there, then the events of this tick in the order they happened. rule: m7-space-battle §16.4</summary>
    internal void StepLine(SpaceBattle b, IEnumerable<SpaceEvent> events)
    {
        var s = new StringBuilder();
        s.Append("{\"t\":").Append(b.Tick).Append(",\"s\":[");
        bool first = true;
        foreach (var x in b.Ships.Concat(b.Fighters))
        {
            if (!x.Out) continue;
            var m = x.Motion;
            long jet = x.Thrust.Jet;
            if (!first) s.Append(',');
            first = false;
            s.Append('[').Append(x.Id).Append(',').Append(m.Xmm).Append(',').Append(m.Ymm).Append(',').Append(Angle(m.H)).Append(',').Append(Speed(m.VX)).Append(',')
                .Append(Speed(m.VY)).Append(',').Append(x.Squadron == null ? x.Thrust.Main * 1000 / x.Class.Push : x.Motion.Speed * 1000 / x.Class.TopSpeed).Append(',')
                .Append(jet == 0 ? 0 : Angle(SpaceMath.Direction(x.Thrust.JetX, x.Thrust.JetY))).Append(',').Append(Math.Min(1000, jet * 1000 / x.Class.Push)).Append(',')
                .Append(m.W / 100).Append(',').Append(x.Hull).Append(',').Append(x.Shield).Append(',').Append(x.SeenBy).Append(',').Append(x.State).Append(']');
        }
        _lines.Add(s.Append("]}").ToString());
        foreach (var e in events) _lines.Add(Line(e));
    }

    private static string Places(IEnumerable<(long X, long Y)> p) => "[" + string.Join(",", p.Select(q => $"[{q.X},{q.Y}]")) + "]";
    private static string Side(int side) => side switch { 0 => "Hand", 1 => "Collective", _ => "none" };

    /// <summary>One event as a line. rule: m7-space-battle §16.5</summary>
    private static string Line(SpaceEvent x) => $"{{\"t\":{x.Tick},\"e\":" + x switch
    {
        OrderTaken e => $"\"order\",\"id\":{e.Order.Ship},\"order\":\"{Low(e.Order.Kind)}\"{Details(e.Order)}{(e.CannotHurt ? ",\"note\":\"shield\"" : "")}{(e.OwnWill ? ",\"own\":1" : "")}{(e.Leaves >= 0 ? $",\"leaves\":{e.Leaves}" : "")}}}",
        OrderRefused e => $"\"refused\",\"id\":{e.Order.Ship},\"order\":\"{Low(e.Order.Kind)}\",\"why\":\"{e.Why}\"}}",
        OrderEnded e => $"\"orderend\",\"id\":{e.Order.Ship},\"order\":\"{Low(e.Order.Kind)}\",\"why\":\"{e.Why}\"}}",
        PlanMade e => $"\"plan\",\"id\":{e.Ship},\"why\":\"{Low(e.Why)}\",\"back\":{(e.Plan.Astern ? "true" : "false")},\"rest\":[{e.Plan.Rest.Xmm},{e.Plan.Rest.Ymm},{Angle(e.Plan.Rest.H)}],\"arrive\":{e.Plan.Arrive},\"way\":[{Way(e.Plan)}]}}",
        ShipWaits e => $"\"waits\",\"id\":{e.Ship},\"for\":{e.For}}}",
        PlanDone e => $"\"plan\",\"id\":{e.Ship},\"why\":\"done\",\"back\":false,\"rest\":[{e.At.Xmm},{e.At.Ymm},{Angle(e.At.H)}],\"arrive\":{e.Tick},\"way\":[]}}",
        TurretAims e => $"\"aim\",\"id\":{e.Ship},\"mount\":\"{e.Mount}\",\"target\":{e.Target}}}",
        TurnFired e => $"\"fire\",\"n\":{e.N},\"id\":{e.Ship},\"gun\":\"{Low(e.Gun)}\",\"arc\":\"{Low(e.Arc)}\",\"mount\":\"{e.Mount}\",\"target\":{e.Target},\"land\":{e.Land},\"to\":[{e.ToX},{e.ToY}],"
            + $"\"shots\":[{string.Join(',', e.Shots.Select(q => $"[{(q.Hit ? 1 : 0)},{q.Along},{q.MissM}{(q.Glances ? ",1" : "")}]"))}]{(e.Ways.IsEmpty ? "" : $",\"from\":{e.FromTick},\"ways\":[{string.Join(',', e.Ways.Select(w => $"[{w.X},{w.Y},{w.VX},{w.VY},{w.Last}]"))}]")}}}",
        TurnLanded e => $"\"land\",\"n\":{e.N},\"target\":{e.Target},\"end\":\"{Low(e.End)}\",\"hits\":{e.Hits},\"shield\":{e.Shield},\"hull\":{e.Hull},\"bounced\":{e.Bounced}{(e.Glanced > 0 ? $",\"glanced\":{e.Glanced}" : "")}{(e.Rock >= 0 ? $",\"at\":[{e.AtX},{e.AtY}],\"rock\":{e.Rock}" : "")}{(e.Strikes.IsEmpty ? "" : $",\"strikes\":[{string.Join(',', e.Strikes.Select(k => $"[{k.Shell},{k.X},{k.Y},{k.Part},{k.Along},{k.Across}]"))}]")}}}",
        TorpedoesShotAt e => $"\"shotat\",\"n\":{e.N},\"id\":{e.Ship},\"mount\":\"{e.Mount}\",\"from\":[{e.FromX},{e.FromY}],\"at\":[{e.X},{e.Y}],\"down\":{(e.Down ? 1 : 0)}}}",
        ShieldChanged e => $"\"shield\",\"id\":{e.Ship},\"up\":{(e.Up ? 1 : 0)}}}",
        SystemHit e => $"\"system\",\"id\":{e.Ship},\"what\":\"{Low(e.What)}\",\"hits\":{e.Hits},\"by\":{e.By}}}",
        SightChanged e => $"\"{(e.Seen ? "seen" : "lost")}\",\"side\":\"{Side(e.Side)}\",\"id\":{e.Ship}}}",
        GasChanged e => $"\"gas\",\"id\":{e.Ship},\"in\":{(e.In ? 1 : 0)}}}",
        WingChanged e => $"\"wing\",\"id\":{e.Unit},\"state\":\"{Low(e.State)}\",\"ready\":{e.ReadyAt},\"torpedoes\":{e.Torpedoes}}}",
        ShipDestroyed e => $"\"destroyed\",\"id\":{e.Ship},\"by\":{e.By},\"break\":{e.BreakM}}}",
        DockGivesUp e => $"\"alone\",\"id\":{e.Ship},\"by\":{e.By},\"done\":{(e.Done ? 1 : 0)}}}",
        SideHelpless e => $"\"helpless\",\"side\":\"{Side(e.Side)}\",\"on\":{(e.On ? 1 : 0)}}}",
        ShipLeaving e => $"\"leaving\",\"id\":{e.Ship},\"on\":{(e.On ? 1 : 0)}}}",
        ShipJumps e => $"\"jump\",\"id\":{e.Ship},\"at\":{e.At}}}",
        FieldChanged e => $"\"field\",\"id\":{e.Ship},\"on\":{(e.On ? 1 : 0)}}}",
        SideTrapped e => $"\"trapped\",\"side\":\"{Side(e.Side)}\",\"on\":{(e.On ? 1 : 0)},\"from\":{e.Eighth}{(e.Outrun ? ",\"outrun\":1" : "")}}}",
        JumpStopped e => $"\"jumpheld\",\"id\":{e.Ship},\"by\":\"{Low(e.Why)}\"}}",
        BeamChanged e => $"\"beam\",\"id\":{e.Ship},\"target\":{e.Target},\"what\":\"{Low(e.What)}\"{(e.Why == BeamBlock.None ? "" : $",\"why\":\"{Low(e.Why)}\"")}}}",
        ContactChanged e => $"\"contact\",\"side\":\"{Side(e.Side)}\",\"n\":{e.Number},\"on\":{(e.On ? 1 : 0)}{(e.Ship < 0 ? "" : $",\"id\":{e.Ship}")}}}",
        FrontMoves e => $"\"front\",\"side\":\"{Side(e.Side)}\",\"m\":{e.Metres}{(e.Idle ? ",\"idle\":1" : "")}}}",
        HidingEnded => "\"hiding\"}",
        FrontGone e => $"\"frontgone\"{(e.First ? "" : ",\"hit\":1")}}}",
        FlagshipMoved e => $"\"flagship\",\"side\":\"{Side(e.Side)}\",\"from\":{e.From},\"to\":{e.To}}}",
        ShipArrived e => $"\"arrived\",\"id\":{e.Ship},\"for\":{e.For},\"at\":[{e.X},{e.Y}],\"h\":{Angle(e.Heading)}}}",
        ShipLeft e => $"\"left\",\"id\":{e.Ship}}}",
        ShipGotAway e => $"\"away\",\"id\":{e.Ship}}}",
        BattleEnded e => $"\"end\",\"winner\":\"{Side(e.Winner)}\",\"reason\":\"{Low(e.Reason)}\"}}",
        _ => throw new ArgumentException($"No line for {x.GetType().Name}."),
    };

    private static string Details(SpaceOrder o)
    {
        string more = (o.Points.IsDefaultOrEmpty ? "" : ",\"to\":" + Places(o.Points)) + (o.Contact > 0 ? $",\"contact\":{o.Contact}" : "");
        if (o.Target >= 0) more += $",\"target\":{o.Target}";
        if (o.Facing is int f) more += $",\"face\":{Angle(f)}";
        if (o.Kind == SpaceOrderKind.Behaviour) more += $",\"behaviour\":\"{Low(o.Behaviour)}\"";
        if (o.Kind == SpaceOrderKind.Field) more += $",\"switch\":\"{Low(o.Switch)}\"";
        if (o.Manner != default) more += $",\"manner\":\"{Low(o.Manner)}\"";
        return more;
    }

    private static string Way(Plan p)
    {
        var way = new List<string>();
        for (int k = 0; k < p.Frames.Length; k++)
            if (k % WayEvery == 0 || k == p.Frames.Length - 1) way.Add($"[{p.Start + k + 1},{p.Frames[k].M.Xmm},{p.Frames[k].M.Ymm},{Angle(p.Frames[k].M.H)}]");
        return string.Join(",", way);
    }

    /// <summary>The last line of a log that is cut before the battle is over. rule: m7-space-battle §16.1</summary>
    public void End(SpaceBattle b) { if (b.Result == null) _lines.Add(Line(new BattleEnded(b.Tick, -1, SpaceEndReason.Cap))); }
}
