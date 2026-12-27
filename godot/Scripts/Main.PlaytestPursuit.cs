using System;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.Fleets;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// Playtest of the pursuit card (rule: m7-pursuit): a weak enemy fleet attacks one of your worlds and runs. The card opens at the world, the clock waits, Let them go closes it, Pursue
/// sends the fleet that fought, Cancel opens the choice again; on the way the fleet says so, and the report of the second battle says how the chase ended.
/// The fleets are put there by the core's setup helper (test only); the computer side sits out these days.
/// </summary>
public partial class Main
{
    void PlaytestPursuit(GameScreen gs)
    {
        var s = gs.S; var me = s.Player; var fm = s.Host.Fleets; var at = s.Game.State.Fleets;
        GD.Print("--- pursuit");
        gs.MgCloseAll(); gs.View.Select(-1); gs.PlayRefresh();
        bool Empty(string n) => !at.Values.Any(f => f.At == n || f.Transit != null && f.Transit.Path.Contains(n)) && !s.IsDestroyed(n);
        string critical = s.MyHqSystem;
        int Days(string a, string b) => fm.FindPath(a, b, 80) is { Ok: true } p && p.Systems.Count == 2 ? p.TotalTicks : int.MaxValue;
        // a world of yours and a neutral one next to it, two to six days apart, nobody at either
        var pair = gs.G.Systems.Select(x => x.Name).Where(n => s.OwnerOf(n) == me && n != critical && n != GameBoot.HandCapital && Empty(n))
            .SelectMany(home => gs.G.Systems.Select(x => x.Name).Where(n => s.OwnerOf(n) == null && Empty(n)).Select(near => (Home: home, Near: near, Days: Days(near, home))))
            .Where(x => x.Days is >= 2 and <= 6).OrderBy(x => x.Days).ThenBy(x => x.Home, StringComparer.Ordinal).ThenBy(x => x.Near, StringComparer.Ordinal).FirstOrDefault();
        Expect(pair.Home != null, "a world of yours with a free neutral neighbour for the pursuit test");
        if (pair.Home == null) return;
        var foe = me == Side.Hand ? Side.Collective : Side.Hand;
        int guard = fm.AddFleet(me, "Watch", Enumerable.Repeat(me == Side.Hand ? "Mandate" : "Rake", 3).ToArray(), pair.Home);
        int raid;
        s.OpponentIdle = true;

        // the enemy comes and runs: true when the card is open
        bool Raid()
        {
            raid = fm.AddFleet(foe, "Raid", Enumerable.Repeat(foe == Side.Collective ? "Dodger" : "Writ", 3).ToArray(), pair.Near);
            fm.SubmitMove(foe, raid, pair.Home);
            for (int i = 0; i < pair.Days + 4 && !gs.ChaseOpen; i++) { gs.PlayDay(); if (gs.ReportVisible) gs.Click("Close"); }
            return gs.ChaseOpen;
        }
        if (!s.Host.Pursuits.On)
        {
            Raid();
            Expect(!gs.ChaseOpen && s.Game.Events.OfType<BattleEnded>().Any(b => b.Result.System == pair.Home), "Classic battles: the enemy runs, and there is no pursuit");
            s.OpponentIdle = false; gs.PlayRefresh();
            return;
        }
        if (!Raid()) { Expect(false, $"the raid on {pair.Home} from {pair.Near} ran, and the card opened: " + string.Join(" | ", s.Messages.TakeLast(6).Select(m => m.Text))); s.OpponentIdle = false; return; }
        string card = gs.PlayChaseText();
        GD.Print("  card: " + card.Replace("\n", " / "));
        Expect(card.Contains("They ran.") && card.Contains($"The enemy fled to {pair.Near} with ") && card.Contains("Your Watch gets there") && card.Contains($"{pair.Home} is left with"), "the card says where they went, when you get there and what stays behind");
        Expect(gs.Banner.Contains("the enemy ran") && !gs.ReportVisible, "the clock stopped with a note, and no report lies over the card: " + gs.Banner);
        Expect(gs.View.PathPreview is { Count: > 1 } way && gs.G.Systems[way[^1]].Name == pair.Near, "the way to them is drawn while the card is open");
        int day = s.Game.Day;
        gs.StepOne();
        Expect(s.Game.Day == day && gs.ChaseOpen, "one day (N) waits for the answer");
        Expect(gs.Click("Let them go") && !gs.ChaseOpen && gs.View.PathPreview == null && s.QueuedOrders == 0, "Let them go closes the card and orders nothing");
        gs.PlayDay();
        Expect(at.TryGetValue(guard, out var g0) && g0.At == pair.Home && s.Host.Pursuits.Running.Count == 0, "your fleet stayed");

        // they come again; now after them
        Expect(Raid(), "they come and run a second time");
        if (!gs.ChaseOpen) { s.OpponentIdle = false; return; }
        Expect(gs.Click("Pursue") && !gs.ChaseOpen, "click Pursue");
        Expect(s.PendingOf(guard).Any(p => p == $"Pursue the enemy to {pair.Near}") && s.PlannedMoveOf(guard)?.To == pair.Near, "the order waits for the clock, on the fleet");
        gs.OpenMgmt(GameScreen.MgKind.Fleet, fleet: guard); gs.PlayRefresh();
        Expect(gs.Click($"Cancel: Pursue the enemy to {pair.Near}") && gs.ChaseOpen && !s.PendingOf(guard).Any(), "Cancel in the fleet's window takes it back, and the choice is open again");
        gs.MgCloseAll();
        Expect(gs.Click("Pursue") && !gs.ChaseOpen, "Pursue after all");
        int said = s.Messages.Count;
        gs.PlayDay();
        var p0 = s.PursuitOf(at[guard]);
        Expect(p0 != null && p0.To == pair.Near && at[guard].At == null, "the fleet is on its way after them");
        Expect(s.Messages.Skip(said).Any(m => m.Text.Contains("goes after the enemy") && m.Text.Contains(pair.Near)), "the log says so");
        Expect(gs.FleetListTexts().Any(t => t.StartsWith("Watch\nChasing them to " + pair.Near, StringComparison.Ordinal)), "so does its row in the Fleets list");
        gs.SelectFleet(guard, true); gs.PlayRefresh();
        Expect(gs.MapWords.Any(w => w.Contains($"chasing them to {pair.Near}")), "and its marker on the map: " + string.Join(" | ", gs.MapWords.Where(w => w.Contains("Watch"))));
        Expect(gs.Has("Turn back"), "it can be called off on the way");
        for (int i = 0; i < pair.Days + 3 && s.Host.Pursuits.Running.Count > 0; i++) gs.PlayDay();
        Expect(s.Game.Events.OfType<PursuitEnded>().LastOrDefault() is { How: PursuitEnd.Caught }, "they were still there: caught");
        Expect(gs.ReportVisible && gs.ReportText.Contains("The chase is over: you caught"), "the battle's report opens with how the chase ended: " + gs.ReportText.Replace("\n", " / "));
        Expect(gs.ReportText.Contains("jump drives were still hot") && !gs.ReportText.Contains("could not retreat"), "and says once why they did not all get away");
        gs.Click("Close");
        AboardALostFleet();
        gs.View.SelectedFleet = -1; gs.View.Select(-1);
        s.OpponentIdle = false;
        gs.PlayRefresh();

        // QA-257: one ship of theirs with a leader aboard flies into Hold beams, cannot jump and is destroyed: the report and the log say who was aboard and that they got away. rule: m5-characters-and-talent §Riding
        void AboardALostFleet()
        {
            var rider = s.Game.State.Characters.Characters.Values.Where(c => c.Side == foe && c.Placed && c.Status == Praedra.Core.Characters.CharacterStatus.Free && c.AttachedFleet == 0 && c.Transit == null).OrderBy(c => c.Id).FirstOrDefault();
            Expect(rider != null, "a free enemy leader for the courier"); if (rider == null) return;
            fm.AddFleet(me, "Net", Enumerable.Repeat(me == Side.Hand ? "Edict" : "Barricade", 2).ToArray(), pair.Home); int courier = fm.AddFleet(foe, "Courier", [foe == Side.Collective ? "Dodger" : "Writ"], pair.Near), from = s.Messages.Count;
            s.Host.Characters.PlaceInFleet(rider.Id, courier); fm.SubmitMove(foe, courier, pair.Home);
            for (int i = 0; i < pair.Days + 4 && at.ContainsKey(courier); i++) { gs.PlayDay(); if (gs.ReportVisible) gs.Click("Close"); }
            string name = s.CharName(rider.Id), report = s.Messages.Skip(from).LastOrDefault(m => m.Detail?.StartsWith($"Battle of {pair.Home}", StringComparison.Ordinal) == true)?.Detail ?? "no report";
            Expect(!at.ContainsKey(courier), $"the courier with {name} aboard was destroyed at {pair.Home}");
            Expect(report.Contains($"{name} was aboard and got away, free at {pair.Home}."), "the report says who was aboard: " + report.Replace("\n", " / "));
            Expect(s.Messages.Skip(from).Any(m => m.Text == $"Enemy leader {name} was aboard a fleet destroyed at {pair.Home}, and got away."), "and so does the log");
        }
    }
}
