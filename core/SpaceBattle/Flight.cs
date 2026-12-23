namespace Praedra.Core.SpaceBattle;

/// <summary>Where a ship is and how it moves: micrometres, micrometres a tick, millionths of a degree. rule: m7-space-battle §1.2, §1.3</summary>
public struct Motion
{
    public long X, Y, VX, VY;
    /// <summary>Heading, and how fast it changes a tick (plus = clockwise).</summary>
    public int H, W;

    public readonly long Speed => SpaceMath.Length(VX, VY);
    /// <summary>Millimetres.</summary>
    public readonly long Xmm => X / 1000;
    public readonly long Ymm => Y / 1000;
}

/// <summary>What pushes in one tick: the main engines along the nose (minus = the bow jets push the ship astern), and the brake jets as a vector. Micrometres a tick, each tick.</summary>
public readonly record struct Thrust(long Main, long JetX, long JetY)
{
    public static readonly Thrust None = default;
    public long Jet => SpaceMath.Length(JetX, JetY);
}

/// <summary>
/// The one step of flight, used by the planner and by the battle alike, so that the path shown is the path flown. rule: m7-space-battle §4, §5, §7.1
/// </summary>
public static class Flight
{
    /// <summary>Engine hits at which the engines are shot out. rule: m7-space-battle §4.8</summary>
    public const int EnginesOut = 4;

    /// <summary>Main push and top speed after engine hits; the jets lose nothing. rule: m7-space-battle §4.8</summary>
    public static long MainPush(SpaceClass c, int hits) => c.Push * (EnginesOut - hits) / EnginesOut;
    public static long TopSpeed(SpaceClass c, int hits) => c.TopSpeed * (EnginesOut - hits) / EnginesOut;

    /// <summary>
    /// One tick: the pushes change the velocity, then the ship moves by it. Pushing never takes a ship above <paramref name="top"/>, and a ship that is
    /// already faster keeps its speed. With no push the velocity stays the same to the last digit. rule: m7-space-battle §4.1, §4.2, §4.4, §4.7
    /// </summary>
    public static void Move(ref Motion m, Thrust t, long top)
    {
        if (t != Thrust.None)
        {
            long vx = m.VX + t.JetX, vy = m.VY + t.JetY;
            if (t.Main != 0)
            {
                long before = SpaceMath.Length(vx, vy);
                vx += SpaceMath.Scale(t.Main, SpaceMath.Sin(m.H));
                vy += SpaceMath.Scale(t.Main, SpaceMath.Cos(m.H));
                long now = SpaceMath.Length(vx, vy), limit = Math.Max(top, before);
                if (now > limit) { vx = vx * limit / now; vy = vy * limit / now; }
            }
            m.VX = vx; m.VY = vy;
        }
        m.X += m.VX; m.Y += m.VY;
    }

    /// <summary>
    /// One tick of the swing toward a heading: the rate changes by no more than the gain, never passes the class's fastest rate, and is the largest from
    /// which the nose still stops on the mark. rule: m7-space-battle §5.1, §5.2
    /// </summary>
    public static void Swing(SpaceClass c, ref Motion m, int want)
    {
        int e = SpaceMath.Delta(m.H, want);
        long rate = Math.Min(c.SwingRate, StopRate(Math.Abs((long)e), c.SwingGain));
        if (e < 0) rate = -rate;
        m.W += (int)Math.Clamp(rate - m.W, -c.SwingGain, c.SwingGain);
        m.H = SpaceMath.Wrap((long)m.H + m.W);
    }

    /// <summary>One tick of ending a swing: the nose stays where that leaves it. rule: m7-space-battle §8 (Stop)</summary>
    public static void StopSwing(SpaceClass c, ref Motion m)
    {
        m.W -= Math.Clamp(m.W, -c.SwingGain, c.SwingGain);
        m.H = SpaceMath.Wrap((long)m.H + m.W);
    }

    /// <summary>The largest rate r with r + (r - gain) + (r - 2 gain) + ... no more than <paramref name="e"/>.</summary>
    private static long StopRate(long e, long gain)
    {
        if (e <= gain) return e;
        // n ticks: gain n(n-1)/2 < e <= gain n(n+1)/2
        long n = (SpaceMath.Root(1 + 8 * e / gain) - 1) / 2;
        while (gain * n * (n + 1) / 2 < e) n++;
        return (e + gain * n * (n - 1) / 2) / n;
    }

    /// <summary>Full speed along the nose.</summary>
    public static void Start(SpaceClass c, ref Motion m) { m.VX = SpaceMath.Scale(c.TopSpeed, SpaceMath.Sin(m.H)); m.VY = SpaceMath.Scale(c.TopSpeed, SpaceMath.Cos(m.H)); }

    /// <summary>Straight back at full strength, to a full stop. rule: m7-space-battle §4.2, §6.3, §8 (Stop)</summary>
    public static Thrust Brake(SpaceClass c, in Motion m)
    {
        long v = m.Speed;
        if (v <= c.Push) return new Thrust(0, -m.VX, -m.VY);
        return new Thrust(0, -(m.VX * c.Push / v), -(m.VY * c.Push / v));
    }

    /// <summary>How far a ship slides, at most, when it brakes from now on (millimetres, rounded up). rule: m7-space-battle §6.3</summary>
    public static long Slide(SpaceClass c, long speed) => (long)((Int128)speed * speed / (2 * c.Push) / 1000) + 2;
}
