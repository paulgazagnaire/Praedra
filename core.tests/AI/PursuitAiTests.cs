using Praedra.Core.AI;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Fleets;
using Praedra.Core.Setup;

namespace Praedra.Core.Tests.AI;

/// <summary>The computer pursues too, with the choice every player gets and only with what its side knows. rule: m7-pursuit §7</summary>
public class PursuitAiTests
{
    private static readonly SimpleAiParams Hard = AiLevels.For(AiLevel.Hard);

    /// <summary>A new game in which three Dodgers from a neutral world attacked three Mandates at a world of the Hand, and ran back; it stands before the orders of the day after.</summary>
    private static (GameHost Host, string Home, string Near, int Guard, int Raid) Ran(bool atCharter = false)
    {
        var h = NewGame.Create(new NewGameOptions { Seed = 7, Preset = StartPreset.MedA });
        var fleets = h.Game.State.Fleets;
        const string charter = Praedra.Core.Control.ControlModule.CapitalSystem;
        if (atCharter) foreach (var id in fleets.Values.Where(f => f.At == charter).Select(f => f.Id).ToList()) fleets.Remove(id);
        bool Empty(string n) => !fleets.Values.Any(f => f.At == n);
        var names = h.Data.Galaxy.Systems.Select(s => s.Name).ToList();
        int Days(string a, string b) => h.Fleets.FindPath(a, b, 80) is { Ok: true } p && p.Systems.Count == 2 ? p.TotalTicks : int.MaxValue;
        var (home, near) = names.Where(n => atCharter ? n == charter : n != charter && h.Fleets.OwnerOf(n) == Side.Hand && Empty(n))
            .SelectMany(a => names.Where(n => h.Fleets.OwnerOf(n) == null && Empty(n)).Select(b => (a, b)))
            .Where(x => Days(x.b, x.a) <= 6).OrderBy(x => x.a, StringComparer.Ordinal).ThenBy(x => x.b, StringComparer.Ordinal).First();
        int guard = h.Fleets.AddFleet(Side.Hand, "Watch", new[] { "Mandate", "Mandate", "Mandate" }, home), raid = h.Fleets.AddFleet(Side.Collective, "Raid", new[] { "Dodger", "Dodger", "Dodger" }, near);
        h.Fleets.SubmitMove(Side.Collective, raid, home);
        for (int i = 0; i < 10 && h.Pursuits.ChancesOf(Side.Hand).Count == 0; i++) h.Game.Step();
        var c = h.Pursuits.ChancesOf(Side.Hand).Single();
        Assert.Equal(home, c.From);
        return (h, home, c.Refuges.Single().To, guard, raid); // mostly the world they came from; the retreat's own rules pick it
    }

    private static List<SubmittedOrder> Pursues(GameHost h, SimpleAiParams p)
    {
        var ai = new SimpleAi(h, Side.Hand, p);
        ai.PlanDay();
        return ai.Submitted.Where(o => o.Kind == "Pursue").ToList();
    }

    // m7-pursuit P18: clearly stronger, nothing near: it goes, its other orders leave that fleet alone, and it catches them
    [Fact]
    public void P18_TheComputerGoesAfterThem()
    {
        var (h, home, near, guard, raid) = Ran();
        var ai = new SimpleAi(h, Side.Hand, Hard);
        ai.PlanDay();
        Assert.Single(ai.Submitted, o => o.Kind == "Pursue");
        Assert.DoesNotContain(ai.Submitted, o => o.Kind == "Move" && o.Detail.StartsWith($"fleet {guard} ", StringComparison.Ordinal));
        h.Game.Step();
        Assert.Equal((home, near), (h.Pursuits.PursuitOf(guard)!.From, h.Pursuits.PursuitOf(guard)!.To));
        for (int i = 0; i < 12 && h.Pursuits.Running.Count > 0; i++) h.Game.Step();
        var end = h.Game.Events.OfType<PursuitEnded>().Single();
        Assert.Equal((PursuitEnd.Caught, 3), (end.How, end.Hunted));
    }

    // m7-pursuit P19: not when it is not clearly stronger, not when switched off, not while an enemy it knows of stands next to the world it would leave
    [Fact]
    public void P19_ItStaysWhenThatIsWiser()
    {
        var (h, home, near, _, _) = Ran();
        Assert.Empty(Pursues(h, Hard with { HandPursueOddsPercent = int.MaxValue }));
        Assert.Empty(Pursues(h, Hard with { Pursue = false }));
        var g = h.Data.Galaxy;
        string beside = g.NeighboursOf(g.Get(home).Index).Select(n => g.Systems[n.System].Name).First(n => n != near);
        h.Fleets.AddFleet(Side.Collective, "Lurker", new[] { "Rake" }, beside);
        Assert.Empty(Pursues(h, Hard with { UseFog = false }));   // it sees the lurker
    }

    // m7-pursuit P20: Charter is not left without a guard
    [Fact]
    public void P20_TheCapitalKeepsItsGuard()
    {
        var (h, home, _, _, _) = Ran(atCharter: true);
        Assert.Empty(Pursues(h, Hard));
        h.Fleets.AddFleet(Side.Hand, "Guard", new[] { "Mandate", "Mandate", "Mandate" }, home);
        Assert.Single(Pursues(h, Hard));
    }

    // m7-pursuit P21: the hunted computer knows that its drives are hot and orders no move that would be refused
    [Fact]
    public void P21_TheHuntedOrderNoMove()
    {
        var (h, home, near, _, raid) = Ran();
        h.Pursuits.SubmitPursue(Side.Hand, home, near);
        h.Game.Step();
        var ai = new SimpleAi(h, Side.Collective, Hard);
        while (h.Pursuits.HuntOf(h.Game.State.Fleets[raid]) != null)
        {
            ai.PlanDay();
            Assert.DoesNotContain(ai.Submitted, o => o.Kind == "Move" && o.Detail.StartsWith($"fleet {raid} ", StringComparison.Ordinal));
            h.Game.Step();
            if (!h.Game.State.Fleets.ContainsKey(raid)) break;
        }
        Assert.DoesNotContain(h.Game.Events.OfType<OrderRejected>(), r => r.Reason == RejectReason.DrivesHot);
    }
}
