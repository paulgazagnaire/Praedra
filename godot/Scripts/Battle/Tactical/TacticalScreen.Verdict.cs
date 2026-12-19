using System;
using System.Collections.Generic;
using System.Linq;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// The end report's headline and two-line verdict (Admiral, after the first-five film, #607). Built only from what the engine reported: the
// outcome, each kill and its shooter, each unit's end, hits and shots, and your own orders. The headline word comes from what ended the
// battle, never from the outcome alone: "Victory" only when the enemy was destroyed or driven off after losing more than you.
public partial class TacticalScreen
{
    /// <summary>Every kill as the engine reported it (tick, unit, by whom; -1 = no shooter, e.g. the closing field).</summary>
    readonly List<(int Tick, int Unit, int By)> _killLog = new();

    /// <summary>Every salvo this side was told of (shooter, target, guns, hits). Every salvo between the two fleets has one of yours at one end,
    /// so the ship-on-ship hit rates of both sides are complete.</summary>
    readonly List<(int Shooter, int Target, int Guns, int Hits)> _salvoLog = new();

    static int CostOf(string cls) => TacticalBoot.Data.TryClass(cls, out var c) ? c.Cost : 0;
    static bool SquadronClass(string cls) => TacticalBoot.Data.TryClass(cls, out var c) && c.IsSquadron;
    static bool Lost(UnitEnd e) => e is UnitEnd.Destroyed or UnitEnd.LostNoBerth or UnitEnd.LostWithCarrier;

    /// <summary>The headline and its colour mood (+1 good, 0 warning, 2 plain, -1 bad), and the two verdict lines.</summary>
    (string Head, int Mood, string Line1, string Line2) Verdict(TacticalResult r, Side me)
    {
        var them = me == Side.Hand ? Side.Collective : Side.Hand;
        var mine = me == Side.Hand ? r.Summary.HandOutcome : r.Summary.CollectiveOutcome;
        var theirs = me == Side.Hand ? r.Summary.CollectiveOutcome : r.Summary.HandOutcome;
        var my = r.Units.Where(u => u.Side == me).ToList();
        var their = r.Units.Where(u => u.Side == them).ToList();
        int myLostCost = my.Where(u => Lost(u.End)).Sum(u => CostOf(u.ClassName));
        int theirLostCost = their.Where(u => Lost(u.End)).Sum(u => CostOf(u.ClassName));
        int jumpedOnOrder = JumpedOnYourOrder(r, me);
        bool iOrderedRetreat = jumpedOnOrder > 0;
        int myPushed = my.Count(u => u.End == UnitEnd.ForcedOut && !SquadronClass(u.ClassName));
        int myNoBerth = my.Count(u => u.End is UnitEnd.LostNoBerth or UnitEnd.LostWithCarrier);
        string Them = TacticalLook.SideName(them); // "the Collective"
        string ThemCap = char.ToUpperInvariant(Them[0]) + Them[1..]; // at the start of a sentence
        string theyLostWords = LostWords(r, their);

        var theirReason = r.BreakOff[(int)them];
        var hit = BreakOffHit(r, me);
        // what the enemy did as it left (shared by every "enemy gone" headline)
        string TheyLeft() => theirReason == BreakOffReason.Refused ? "They refused battle: they left before any contact."
            : theirReason == BreakOffReason.FiredAndLeft ? $"They broke off {FiredWords(them)}{(theirLostCost > 0 ? $", losing {theyLostWords}" : "")}."
            : hit is { } h && theirReason is BreakOffReason.AfterHit or BreakOffReason.Late ? $"They left after {(h.Sunk ? "destroying" : "crippling")} {h.Words}{(theirLostCost > 0 ? $", losing {theyLostWords}" : "")}."
            : theirLostCost == 0 && theirReason == BreakOffReason.Beaten ? $"{ThemCap} broke off without losing a ship: it was badly outmatched."
            : theirLostCost == 0 ? $"{ThemCap} jumped out without losing a ship."
            : $"{ThemCap} jumped out after losing {theyLostWords}.";
        string YouLeft() => iOrderedRetreat ? $"You ordered the retreat: {Ships(jumpedOnOrder)} jumped out" + (myLostCost > 0 ? $", after losing {LostWords(r, my)}." : ".")
            : $"Your fleet left the field" + (myLostCost > 0 ? $" after losing {LostWords(r, my)}." : ".");

        // THE HEADLINE comes from the engine's outcome class (rules lead #609 dd4fea8, sheet m7-battle-tactical §17.4: costs of destroyed
        // units and hulks, half of the starting cost, the exchange). The cards' "wins" are the same classes: TacticalOutcomes.IsWin().
        var o = r.Outcome[(int)me];
        bool losing = o is TacticalOutcome.Defeat or TacticalOutcome.DefeatWinningExchange or TacticalOutcome.DrivenOff or TacticalOutcome.Withdrew or TacticalOutcome.WithdrewWinningExchange;
        string head; int mood; string line1;
        if (mine == BattleOutcome.Annihilated)
        {
            head = "Defeat: your fleet is destroyed"; mood = -1;
            line1 = r.EndedHulks ? "Your last ships could neither fight nor leave: they count as destroyed." : "Your fleet was destroyed.";
        }
        else if (losing && myPushed > 0 && !iOrderedRetreat)
        {
            head = "Pushed out by the closing field"; mood = -1;
            line1 = $"Your edge of the field closed on you: {Ships(myPushed)} pushed out" + (myNoBerth > 0 ? $", and {myNoBerth} squadron{(myNoBerth == 1 ? "" : "s")} lost with no carrier to land on." : ".");
        }
        else
        {
            (head, mood) = o switch
            {
                TacticalOutcome.Victory => ("Victory", 1),
                TacticalOutcome.CostlyVictory => ("Costly victory", 1),
                TacticalOutcome.EnemyDrivenOff => ("Enemy driven off", 1),
                TacticalOutcome.EnemyWithdrew => ("Enemy withdrew", 2),
                TacticalOutcome.EnemyWithdrewWinningExchange => ("Enemy withdrew after winning the exchange", 0),
                TacticalOutcome.EnemyRefused => ("Enemy withdrew", 2),
                TacticalOutcome.Defeat => ("Defeat", -1),
                TacticalOutcome.DefeatWinningExchange => ("Defeat, after winning the exchange", -1),
                TacticalOutcome.DrivenOff => ("Driven off", -1),
                TacticalOutcome.Withdrew => ("You withdrew", 0),
                TacticalOutcome.WithdrewWinningExchange => ("You withdrew after winning the exchange", 2),
                TacticalOutcome.RefusedBattle => ("You refused battle", 2),
                _ => ("Indecisive", 0),
            };
            line1 = o switch
            {
                TacticalOutcome.Victory or TacticalOutcome.CostlyVictory when theirs == BattleOutcome.Annihilated =>
                    r.EndedHulks ? $"{ThemCap}'s last ships could neither fight nor leave: they count as destroyed." : $"{ThemCap}'s fleet was destroyed.",
                TacticalOutcome.Victory or TacticalOutcome.CostlyVictory or TacticalOutcome.EnemyDrivenOff or TacticalOutcome.EnemyWithdrew
                    or TacticalOutcome.EnemyWithdrewWinningExchange or TacticalOutcome.EnemyRefused => TheyLeft(),
                TacticalOutcome.Indecisive => r.EndedByCap ? "Nobody won before the 20-minute limit." : r.EndedNoFight ? "Nobody could hurt anybody any more: the battle ended." : "Neither side won the field.",
                _ => YouLeft(),
            };
        }

        // line 2: the trade, and its main cause
        string trade = my.Any(u => Lost(u.End)) || their.Any(u => Lost(u.End))
            ? $"You lost {LostWords(r, my)}; {Them} lost {theyLostWords}"
            : "Nobody lost a ship";
        // capital ships' guns against capital ships only (Admiral, #607 review: anti-squadron lasers lifted the rate)
        var shipOf = r.Units.Where(u => !SquadronClass(u.ClassName)).ToDictionary(u => u.Id, u => u.Side);
        (int Guns, int Hits) Rate(Side s) => _salvoLog.Where(x => shipOf.TryGetValue(x.Shooter, out var a) && a == s && shipOf.TryGetValue(x.Target, out var t) && t != s)
            .Aggregate((0, 0), (acc, x) => (acc.Item1 + x.Guns, acc.Item2 + x.Hits));
        var (myShots, myHits) = Rate(me); var (theirShots, theirHits) = Rate(them);
        int myPct = myShots == 0 ? -1 : 100 * myHits / myShots, theirPct = theirShots == 0 ? -1 : 100 * theirHits / theirShots;
        string cause = "";
        if (myPct >= 0 && theirPct >= 0 && Math.Abs(myPct - theirPct) >= 20)
            cause = $": their ships' guns hit your ships {theirPct}% of the time, yours {myPct}%";
        else
        {
            // the class that made most of the kills on your side, when it made at least half of them
            var killsOnMe = _killLog.Where(k => my.Any(u => u.Id == k.Unit) && k.By >= 0).Select(k => r.Units.FirstOrDefault(u => u.Id == k.By)?.ClassName).Where(c => c != null).ToList();
            var top = killsOnMe.GroupBy(c => c).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).FirstOrDefault();
            if (top != null && killsOnMe.Count >= 2 && top.Count() * 2 >= killsOnMe.Count)
                cause = $": {Them}'s {top.Key}{(their.Count(u => u.ClassName == top.Key) > 1 ? "s" : "")} made {top.Count()} of the {killsOnMe.Count} kills";
        }
        return (head, mood, line1, trade + cause + ".");
    }

    static string Ships(int n) => n == 1 ? "1 ship" : $"{n} ships";

    /// <summary>"the Warrant 2 and the Statute 2, and 3 squadrons", "nothing", or "5 ships and 2 squadrons" when long.</summary>
    string LostWords(TacticalResult r, List<UnitRecord> side)
    {
        var ships = side.Where(u => Lost(u.End) && !SquadronClass(u.ClassName)).Select(u => "the " + NameOfRecord(u, r)).ToList();
        int sq = side.Count(u => Lost(u.End) && SquadronClass(u.ClassName));
        string sqWords = sq == 0 ? "" : $"{sq} squadron{(sq == 1 ? "" : "s")}";
        if (ships.Count == 0) return sq == 0 ? "nothing" : sqWords;
        string shipWords = ships.Count > 3 ? Ships(ships.Count) : ships.Count == 1 ? ships[0] : string.Join(", ", ships.Take(ships.Count - 1)) + " and " + ships[^1];
        return sq == 0 ? shipWords : $"{shipWords}, and {sqWords}";
    }

    /// <summary>The report table's rows: ships one by one, then squadrons folded to one row per class and side (Admiral: ships first).</summary>
    IEnumerable<(string Name, Side Side, string End, long Hull, long Dealt, long Taken, int Hit, int Shots, int Kills)> ReportRows(TacticalResult r, Side me)
    {
        foreach (var u in r.Units.Where(x => !SquadronClass(x.ClassName)).OrderBy(x => x.Side != me).ThenBy(x => x.Id))
            yield return (NameOfRecord(u, r), u.Side, u.End == UnitEnd.Destroyed && u.Hull > 0 ? HulkWords(u) : EndWords(u.End), u.Hull, u.DealtHull + u.DealtShield, u.TakenHull + u.TakenShield, u.ShotsHit, u.Shots, u.Kills);
        foreach (var g in r.Units.Where(x => SquadronClass(x.ClassName)).GroupBy(x => (x.Side, x.ClassName)).OrderBy(g => g.Key.Side != me).ThenBy(g => g.Min(x => x.Id)))
        {
            int n = g.Count(), lost = g.Count(x => Lost(x.End));
            var ends = g.Select(x => x.End).Distinct().ToList();
            string end = ends.Count == 1 ? EndWords(ends[0]) : lost > 0 ? $"{lost} of {n} lost" : "mixed";
            yield return ($"{g.Key.ClassName} x{n} squadrons", g.Key.Side, end, g.Sum(x => x.Hull), g.Sum(x => x.DealtHull + x.DealtShield), g.Sum(x => x.TakenHull + x.TakenShield),
                g.Sum(x => x.ShotsHit), g.Sum(x => x.Shots), g.Sum(x => x.Kills));
        }
    }

    /// <summary>The strategic result, labelled so it cannot be read as a win: the side whose Summary is Victorious holds the field (Admiral on
    /// #609: after a refusal the side left alone holds the field, yet its report says "Enemy withdrew").</summary>
    static string FieldHeld(TacticalResult r) =>
        r.Summary.HandOutcome == BattleOutcome.Victorious ? $"Field held by: {TacticalLook.SideName(Side.Hand)}."
        : r.Summary.CollectiveOutcome == BattleOutcome.Victorious ? $"Field held by: {TacticalLook.SideName(Side.Collective)}."
        : "Field held by: nobody.";
}
