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
    private readonly List<string> _events = new(); // of the tick that is running

    public IReadOnlyList<string> Lines => _lines;

    internal void Header(SpaceBattle b)
    {
        var s = new StringBuilder();
        s.Append("{\"log\":\"praedra-space\",\"v\":1,\"source\":\"Praedra.Core\",\"tickMs\":100,\"seed\":").Append(b.Seed);
        s.Append(",\"field\":{\"radius\":").Append(b.Scene.RadiusMm).Append('}');
        Shapes("rocks", b.Scene.Rocks, true);
        Shapes("gas", b.Scene.Gas, false);
        s.Append(",\"cols\":[\"id\",\"x\",\"y\",\"h\",\"vx\",\"vy\",\"main\",\"jetDir\",\"jet\",\"turn\",\"hull\",\"shield\",\"seenBy\",\"state\"],\"ships\":[");
        foreach (var x in b.Ships)
        {
            var c = x.Class;
            if (x.Id > 0) s.Append(',');
            s.Append("{\"id\":").Append(x.Id).Append(",\"cls\":\"").Append(c.Name).Append("\",\"side\":\"").Append(c.Side == 0 ? "Hand" : "Collective")
                .Append("\",\"kind\":\"ship\",\"length\":").Append(c.LengthMm).Append(",\"width\":").Append(c.WidthMm).Append(",\"topSpeed\":").Append(Speed(c.TopSpeed))
                .Append(",\"burnTicks\":").Append(c.BurnTicks).Append(",\"sight\":").Append(c.SightMm).Append(",\"hull\":").Append(c.HullMilli)
                .Append(",\"shield\":").Append(c.ShieldMilli).Append(",\"turrets\":[],\"batteries\":[]}"); // guns come in step 3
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
                s.Append(",\"circles\":[").AppendJoin(',', shapes[i].Circles.Select(c => $"[{c.X},{c.Y},{c.R}]")).Append("]}");
            }
            s.Append(']');
        }
    }

    /// <summary>Micrometres a tick to millimetres a second.</summary>
    private static long Speed(long v) => v / 100;
    private static int Angle(int a) => a / 1000;

    internal void StepLine(SpaceBattle b)
    {
        var s = new StringBuilder();
        s.Append("{\"t\":").Append(b.Tick).Append(",\"s\":[");
        foreach (var x in b.Ships)
        {
            var m = x.Motion;
            long jet = x.Thrust.Jet;
            if (x.Id > 0) s.Append(',');
            s.Append('[').Append(x.Id).Append(',').Append(m.Xmm).Append(',').Append(m.Ymm).Append(',').Append(Angle(m.H)).Append(',').Append(Speed(m.VX)).Append(',')
                .Append(Speed(m.VY)).Append(',').Append(x.Thrust.Main * 1000 / x.Class.Push).Append(',')
                .Append(jet == 0 ? 0 : Angle(SpaceMath.Direction(x.Thrust.JetX, x.Thrust.JetY))).Append(',').Append(Math.Min(1000, jet * 1000 / x.Class.Push)).Append(',')
                .Append(m.W / 100).Append(',').Append(x.Class.HullMilli).Append(',').Append(x.Class.ShieldMilli).Append(",3,").Append(x.EnginesOut ? 4 : 0).Append(']');
        }
        _lines.Add(s.Append("]}").ToString());
        _lines.AddRange(_events);
        _events.Clear();
    }

    private static string Places(IEnumerable<(long X, long Y)> p) => "[" + string.Join(",", p.Select(q => $"[{q.X},{q.Y}]")) + "]";

    internal void Ordered(SpaceBattle b, SpaceOrder o)
    {
        string more = o.Points.IsDefaultOrEmpty ? "" : ",\"to\":" + Places(o.Points);
        if (o.Target >= 0) more += $",\"target\":{o.Target}";
        if (o.Facing is int f) more += $",\"face\":{Angle(f)}";
        _events.Add($"{{\"t\":{b.Tick},\"e\":\"order\",\"id\":{o.Ship},\"order\":\"{o.Kind.ToString().ToLowerInvariant()}\"{more}}}");
    }

    internal void Refused(SpaceBattle b, SpaceOrder o, string why) =>
        _events.Add($"{{\"t\":{b.Tick},\"e\":\"refused\",\"id\":{o.Ship},\"order\":\"{o.Kind.ToString().ToLowerInvariant()}\",\"why\":\"{why}\"}}");

    internal void Planned(SpaceBattle b, SpaceShip x, Plan p, PlanReason why)
    {
        var way = new List<string>();
        for (int k = 0; k < p.Frames.Length; k++)
            if (k % WayEvery == 0 || k == p.Frames.Length - 1) way.Add($"[{p.Start + k + 1},{p.Frames[k].M.Xmm},{p.Frames[k].M.Ymm},{Angle(p.Frames[k].M.H)}]");
        var r = p.Rest;
        _events.Add($"{{\"t\":{b.Tick},\"e\":\"plan\",\"id\":{x.Id},\"why\":\"{why.ToString().ToLowerInvariant()}\",\"back\":{(p.Astern ? "true" : "false")},\"rest\":[{r.Xmm},{r.Ymm},{Angle(r.H)}],\"arrive\":{p.Arrive},\"way\":[{string.Join(",", way)}]}}");
    }

    internal void PlanDone(SpaceBattle b, SpaceShip x) =>
        _events.Add($"{{\"t\":{b.Tick},\"e\":\"plan\",\"id\":{x.Id},\"why\":\"done\",\"back\":false,\"rest\":[{x.Motion.Xmm},{x.Motion.Ymm},{Angle(x.Motion.H)}],\"arrive\":{b.Tick},\"way\":[]}}");

    /// <summary>The last line. rule: m7-space-battle §16.1</summary>
    public void End(SpaceBattle b, string winner, string reason) => _lines.Add($"{{\"t\":{b.Tick},\"e\":\"end\",\"winner\":\"{winner}\",\"reason\":\"{reason}\"}}");
}
