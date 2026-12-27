namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Which way the nose of a big ship swung last, and until when: a turn the other way counts only from <see cref="CountsDegrees"/> on, so that following a target by a few degrees to and fro is none.
/// With it a ship knows that a new flight would turn it back again. rule: m7-space-battle §10.11
/// </summary>
internal struct NoseSwing
{
    private const int CountsDegrees = 25;  // a swing
    private const int BackTicks = 450;     // back within 45 s of the last one is to and fro
    private const int LooksTicks = 300;    // so far ahead a new flight is asked which way it turns the nose
    private const long Play = CountsDegrees * (long)SpaceMath.Degree;

    private long _in;                      // where the nose stands in the play, from its middle: at an end of it the swing counts
    private int _to, _at;                  // 1 = to starboard, -1 = to port, 0 = not yet

    /// <summary>One tick in which the nose went from there to here.</summary>
    public void Turned(int from, int to, int tick)
    {
        int by = SpaceMath.Delta(from, to);
        if (by == 0) return;
        _in += by;
        if (_in > Play / 2) (_in, _to, _at) = (Play / 2, 1, tick); else if (_in < -Play / 2) (_in, _to, _at) = (-Play / 2, -1, tick);
    }

    /// <summary>This new flight begins with a swing against the last one, and that is not long ago.</summary>
    public readonly bool Back(int heading, Plan plan)
    {
        if (_to == 0 || plan.Start - _at > BackTicks) return false;
        long sum = 0;
        for (int k = 0; k < Math.Min(LooksTicks, plan.Frames.Length); k++)
        {
            int h = plan.Frames[k].M.H;
            sum += SpaceMath.Delta(heading, h);
            heading = h;
            if (Math.Abs(sum) > Play) return Math.Sign(sum) != _to;
        }
        return false;
    }

    public readonly void AddTo(ref StateMark h) { h.Add(_in); h.Add(_to); h.Add(_at); }
}
