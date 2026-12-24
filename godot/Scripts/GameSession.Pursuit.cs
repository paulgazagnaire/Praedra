using System;
using System.Collections.Generic;
using System.Linq;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Fleets;

namespace PraedraViewer;

/// <summary>
/// The words of a pursuit (Paul 2026-12-24: "When the enemy fleet flees, as the defender, you have the ability to pursuit"): the choice, the way there, and how it ended.
/// rule: m7-pursuit
/// </summary>
public sealed partial class GameSession
{
    /// <summary>What the player may go after today, or none. rule: m7-pursuit §1.</summary>
    public IReadOnlyList<PursuitChance> Chases => Host.Pursuits.ChancesOf(Player);

    /// <summary>"The enemy fled to Kessik with 3 ships, 2 of them hurt." What the ships saw as they jumped. rule: m7-pursuit §3.</summary>
    public string FledWords(PursuitRefuge r)
    {
        int hurt = r.Ships.Count(ShipHurt);
        string ships = r.Ships.Count == 1 ? "1 ship" : $"{r.Ships.Count} ships";
        string how = hurt == 0 ? "" : r.Ships.Count == 1 ? ", and it is hurt" : hurt == r.Ships.Count ? ", all of them hurt" : hurt == 1 ? ", 1 of them hurt" : $", {hurt} of them hurt";
        return $"The enemy fled to {r.To} with {ships}{how}.";
    }

    bool ShipHurt(int id) => Host.Economy.Objects.FirstOrDefault(o => o.Id == id) is { } o && Host.Fleets.ClassOf(o) is { } c && (o.Hull < c.Hull || o.Hits is { } h && h.Any(x => x > 0));

    /// <summary>"Your First Fleet gets there on day 214, 4 days from now. Until then they are stuck." rule: m7-pursuit §2, §4.</summary>
    public string GoingWords(PursuitPlan p)
    {
        string who = NamesOf(p.Going);
        return $"{who} {(p.Going.Count == 1 ? "gets" : "get")} there {(p.Days <= 1 ? "tomorrow" : $"on day {p.ArrivalDay}, {Days(p.Days)} from now")}. Until then they are stuck.";
    }

    /// <summary>"Ashfall is left with 2 regiments and no ships." rule: m7-pursuit §6 of the order (it costs).</summary>
    public string LeftWords(PursuitPlan p)
    {
        int ships = Game.State.Fleets.Values.Where(f => f.Side == Player && f.At == p.From && f.Transit == null && !p.Going.Contains(f.Id)).Sum(f => f.Ships.Count);
        int troops = Host.Support.RegimentCount(p.From);
        if (Host.Fleets.OwnerOf(p.From) != Player) return ships == 0 ? $"Nothing of yours stays at {p.From}." : $"{Count(ships, "ship")} of yours stay{(ships == 1 ? "s" : "")} at {p.From}.";
        return $"{p.From} is left with {Count(troops, "regiment")} and {Count(ships, "ship")}.";
    }

    static string Count(int n, string one) => n == 0 ? $"no {one}s" : n == 1 ? $"1 {one}" : $"{n} {one}s";
    static string Days(int n) => n == 1 ? "1 day" : $"{n} days";

    /// <summary>"Your First Fleet", "Your First Fleet and Second Fleet".</summary>
    string NamesOf(IReadOnlyList<int> fleets)
    {
        var names = fleets.Select(id => Game.State.Fleets.TryGetValue(id, out var f) ? NameOf(f) : FleetName(id)).ToList();
        return "Your " + (names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1]);
    }

    /// <summary>Goes after them: the order, and the trip drawn on the map until the day runs it. rule: m7-pursuit §2.</summary>
    public long Pursue(PursuitPlan p)
    {
        long seq = Track(Host.Pursuits.SubmitPursue(Player, p.From, p.To), $"Pursue the enemy to {p.To}");
        foreach (int id in p.Going)
        {
            foreach (var (old, _) in PendingOrdersOf(id).Where(o => PlannedMoveOf(id)?.Seq == o.Seq).ToList()) Withdraw(old); // a move given before the choice (a loaded game)
            PlanMove(id, new PlannedMove(p.To, p.Path, p.Days, p.ArrivalDay, seq));
        }
        _pendingFleet[seq] = p.Going[0]; // shown on the first fleet, with Cancel
        return seq;
    }

    /// <summary>The pursuit one of the player's fleets flies in, or null.</summary>
    public Pursuit PursuitOf(Fleet f) => f.Side == Player ? Host.Pursuits.PursuitOf(f.Id) : null;
    /// <summary>The pursuit that keeps this fleet where it is, or null; for one of the enemy's as well, since the player's ships saw it flee.</summary>
    public Pursuit HuntOf(int fleet) => Game.State.Fleets.TryGetValue(fleet, out var f) ? Host.Pursuits.HuntOf(f) : null;

    /// <summary>"Pursuing to Kessik, 4 days". rule: m7-pursuit §2.</summary>
    public string PursuingWords(Pursuit p) => $"Pursuing to {p.To}, {Days(Math.Max(1, p.ArrivalDay - Game.Day))}";

    /// <summary>Calls the pursuit off: they turn round and fly back, and the enemy is free to leave. rule: m7-pursuit §4.</summary>
    public long TurnBack(Fleet f)
    {
        var p = PursuitOf(f);
        return TrackFleet(f.Id, Host.Pursuits.SubmitCallOff(Player, f.Id), $"Turn back to {p?.From}");
    }

    /// <summary>The order to turn back is given and waits for the clock.</summary>
    public bool TurningBack(Fleet f) => PendingOrdersOf(f.Id).Any(o => o.What.StartsWith("Turn back to ", StringComparison.Ordinal));

    IEnumerable<Message> PursuitMessages(GameEvent e, StepOutcome o)
    {
        int d = e.Day;
        switch (e)
        {
            case PursuitStarted s when s.Side == Player:
                yield return new Message(d, $"{NamesOf(s.Fleets.Items)} {(s.Fleets.Items.Count == 1 ? "goes" : "go")} after the enemy and {(s.Fleets.Items.Count == 1 ? "reaches" : "reach")} {s.To} on day {s.ArrivalDay}. It cannot leave before then.", s.To, MsgKind.Info);
                break;
            case PursuitStarted s:
                yield return new Message(d, $"The enemy is after {HuntedNames(s.Ships.Items)}: they reach {s.To} on day {s.ArrivalDay}. It cannot leave before then.", s.To, MsgKind.Bad);
                break;
            case PursuitEnded x:
                if (x.How == PursuitEnd.Caught) AddToReport(o, d, x.To, EndWords(x));
                yield return new Message(d, EndWords(x), x.To, x.Side == Player == (x.How == PursuitEnd.Caught && x.Destroyed > 0) ? MsgKind.Good : MsgKind.Info);
                break;
        }
    }

    /// <summary>Puts a line on top of today's battle report of a system: how the chase ended belongs with its battle.</summary>
    void AddToReport(StepOutcome o, int day, string system, string line)
    {
        int i = Messages.FindLastIndex(m => m.Kind == MsgKind.Battle && m.Day == day && m.System == system && m.Detail != null);
        if (i < 0) return;
        var old = Messages[i];
        var with = old with { Detail = line + "\n\n" + old.Detail };
        Messages[i] = with;
        int j = o.New.FindLastIndex(m => ReferenceEquals(m, old));
        if (j >= 0) o.New[j] = with;
        if (o.Popup is { Kind: MsgKind.Battle } p && p.System == system && p.Day == day) o.Popup = with;
    }

    string HuntedNames(IReadOnlyList<int> ships)
    {
        var fleets = Game.State.Fleets.Values.Where(f => f.Side == Player && f.Ships.Any(ships.Contains)).Select(f => f.Id).ToList();
        string s = fleets.Count == 0 ? "your ships" : NamesOf(fleets);
        return s.StartsWith("Your ", StringComparison.Ordinal) ? "your " + s[5..] : s;
    }

    /// <summary>One line on how the chase ended. rule: m7-pursuit §5, §6.</summary>
    string EndWords(PursuitEnded x)
    {
        bool mine = x.Side == Player;
        string ships = x.Hunted == 1 ? "the ship that ran" : $"the {x.Hunted} ships that ran";
        string caught = x.Destroyed == 0 ? (mine ? "but they got away." : "but it could not stop them.")
            : x.Destroyed == x.Hunted ? (x.Hunted == 1 ? "and destroyed it." : "and destroyed them all.") : $"and destroyed {x.Destroyed} of them.";
        string lost = x.OwnLost == 0 ? "" : mine ? $" It cost you {Count(x.OwnLost, "ship")}." : $" It cost them {Count(x.OwnLost, "ship")}.";
        return x.How switch
        {
            PursuitEnd.Caught when mine => $"The chase is over: you caught {ships} at {x.To} {caught}{lost}",
            PursuitEnd.Caught => $"The chase is over: the enemy caught {(x.Hunted == 1 ? "your ship" : $"your {x.Hunted} ships")} at {x.To} {(x.Destroyed == 0 ? "and you got away." : caught)}{lost}",
            PursuitEnd.NotThere when mine => $"The chase is over: nobody was left at {x.To} when you got there.",
            PursuitEnd.NotThere => $"The chase is over: the enemy came to {x.To} too late.",
            PursuitEnd.Stopped when mine => $"The chase is over: your ships did not get to {x.To}.",
            PursuitEnd.Stopped => $"The chase is over: the enemy did not get to {x.To}. Your ships are free to leave.",
            PursuitEnd.CalledOff when mine => $"You called off the chase to {x.To}. Your ships turn round and fly back to {x.From}.",
            _ => $"The enemy gave up the chase to {x.To}. Your ships are free to leave.",
        };
    }
}
