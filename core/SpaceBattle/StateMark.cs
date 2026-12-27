namespace Praedra.Core.SpaceBattle;

/// <summary>Adds up one number for a state, value by value (FNV-1a). rule: m7-space-battle §17.1</summary>
internal struct StateMark
{
    private ulong _h = 14695981039346656037UL;
    public StateMark() { }
    public readonly ulong Value => _h;

    public void Add(long v)
    {
        for (int i = 0; i < 8; i++) { _h ^= (byte)(v >> (8 * i)); _h = unchecked(_h * 1099511628211UL); }
    }

    public void Add(in Motion m) { Add(m.X); Add(m.Y); Add(m.VX); Add(m.VY); Add(m.H); Add(m.W); }

    public void Add(in Burners b) { Add((b.Main ? 1 : 0) + (b.Jets ? 2 : 0) + (b.Back ? 4 : 0)); Add(b.MainTicks); Add(b.JetTicks); }

    public void Add(SpaceOrder? o)
    {
        if (o == null) { Add(-1); return; }
        Add(o.Ship); Add((int)o.Kind); Add(o.Target); Add(o.Facing ?? -1);
        if (o.Shown is { } p) { Add(p.Plan?.Mark ?? 0); Add(p.Ship.Search?.Trials ?? -1); }
        if (o.Kind == SpaceOrderKind.Escort) Add(o.Bearing); else if (o.Kind == SpaceOrderKind.Behaviour) Add((int)o.Behaviour); else if (o.Kind == SpaceOrderKind.Field) Add((int)o.Switch);
        if (o.Manner != default) Add((int)o.Manner);
        if (o.Contact > 0) Add(o.Contact);
        if (o.Hunts) { Add(-2); Add(o.Pace); }
        if (o.Until >= 0) { Add(-3); Add(o.Until); }
        if (o.Covers) Add(-4);
        if (o.Leader >= 0) { Add(o.Leader); Add(o.Pace); Add(o.JoinPace); }
        else if (o.Kind == SpaceOrderKind.Move && o.Pace > 0) { Add(-5); Add(o.Pace); }
        if (o.Turn > 0) Add(o.Turn);
        if (o.Points.IsDefault) return;
        Add(o.Points.Length);
        foreach (var (x, y) in o.Points) { Add(x); Add(y); }
    }
}
