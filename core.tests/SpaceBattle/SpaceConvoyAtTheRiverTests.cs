using Praedra.Core.SpaceBattle;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>River of Stone: the one named fight in which a ship that is sent home brings a stronger one in. rule: m7-space-battle §31.1, §32.2</summary>
public class SpaceConvoyAtTheRiverTests
{
    private static readonly string Data = Path.Combine(TestData.RepoRoot, "data"), Design = Path.Combine(Data, "design");
    private static readonly SpaceData Real = SpaceData.Load(Data);
    private static readonly SpaceFight Fight = SpaceFight.Load(Design, "river-of-stone");

    /// <summary>The player's side does nothing but this once at the start; Normal leads the other side as in the game.</summary>
    private static SB Begun(ulong n, bool home, int ticks)
    {
        var b = SB.Create(Fight.Scene(Design, Real, n), Real, n); var they = SpaceFight.Enemy(b.Scene, 1 - Fight.Side, AdmiralGrade.Normal, n);
        if (home) foreach (var s in b.Ships.Where(s => !s.InDeep && s.Side == Fight.Side && s.Class.Batteries.IsEmpty).ToList()) b.Submit(SpaceOrder.Retreat(s.Id));
        while (b.Result == null && b.Tick < ticks) { foreach (var o in they.Think(b.View(1 - Fight.Side))) b.Submit(o); b.Step(); }
        return b;
    }

    // m7-space-battle T755: the player's ships without a gun hold the places of those that wait. Sent home at once they are all away, none lost, and everybody who waited is on the field within 65 s, before the big guns speak at the
    // earliest a little later; twelve starts. Whoever keeps them has nobody more by then
    [Theory, InlineData(true), InlineData(false)]
    public void WhoeverIsSentHomeMakesRoom(bool home)
    {
        var later = Fight.Later[Fight.Side]; var start = Fight.Fleets[Fight.Side].Ships; int unarmed = start.Count(s => Real[s.Class].Batteries.IsEmpty);
        Assert.Equal(SpaceFleet.MostShips, start.Length); Assert.InRange(later.Length, 1, unarmed); // there is a place for each of them without losing a warship
        Assert.True(later.Min(s => Real[s.Class].Cost) > start.Where(s => Real[s.Class].Batteries.IsEmpty).Max(s => Real[s.Class].Cost)); // and it pays
        Parallel.For(1, 13, n =>
        {
            var b = Begun((ulong)n, home, 650); var own = b.Ships.Where(s => s.Side == Fight.Side).ToList();
            Assert.Equal(home ? 0 : later.Length, b.Reserve(Fight.Side).Count());
            Assert.Equal(home ? unarmed : 0, own.Count(s => s.Left)); Assert.Equal(home ? start.Length - unarmed + later.Length : start.Length, own.Count(s => !s.Gone && !s.InDeep));
        });
    }
}
