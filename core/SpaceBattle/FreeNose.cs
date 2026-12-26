namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Where the nose of a ship turns when nothing burns that needs it, and how: the battle turns the ship with this, and the picture, which runs a moment ahead of the battle, foretells it with the
/// same lines (<see cref="ShipView.FliesOn"/>). Before that the picture took the plan's heading, and a hull whose bow followed an enemy jumped to and fro ten times a second (order 170).
/// rule: m7-space-battle §5.2, §5.3
/// </summary>
/// <param name="To">The heading; null = nobody asks for one.</param>
/// <param name="AsPlanned">The plan of the ship turns it there by itself: nothing is to be done as long as the ship lies on its plan.</param>
public readonly record struct FreeNose(int? To, bool AsPlanned)
{
    /// <summary>One tick of a nose without a plan: the swing to its heading, or the end of the swing.</summary>
    public void Turn(SpaceClass c, ref Motion m)
    {
        if (To is int f) Flight.Swing(c, ref m, f); else Flight.StopSwing(c, ref m);
    }

    /// <summary>
    /// One tick of a nose with a plan: <paramref name="step"/> comes in as frame <paramref name="k"/> of it has it. Until the last burn is over the plan owns the nose, then whoever asks for it; the
    /// way stays as planned, turning never changes it. A nose that has left its plan and is to go back there swings back: the turn rate never jumps.
    /// </summary>
    public void Turn(SpaceClass c, Plan p, int k, in Motion was, ref Motion step)
    {
        bool lies = k == 0 || was.H == p.Frames[k - 1].M.H && was.W == p.Frames[k - 1].M.W;
        if (lies && (k <= p.LastBurn || AsPlanned || To == null)) return;
        int want = k <= p.LastBurn ? step.H : To ?? step.H;
        step.H = was.H; step.W = was.W;
        Flight.Swing(c, ref step, want);
    }
}
