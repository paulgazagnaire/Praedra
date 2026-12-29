using System;
using System.IO;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.Characters;
using Praedra.Core.Setup;
using Praedra.Core.SpaceBattle;
using PraedraViewer.Battle.Space;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// Playtest of the card before a battle (78-the-campaign-fights, part F), in a game whose battles are fought in free flight: the day stops, the card says who meets whom, Your Admiral and Leave answer it, a battle that
/// was left in the middle is there again after Continue, and the setting is kept. The battle itself is drawn, so it is not played here (SpaceDoorCheck does that).
/// </summary>
public partial class Main
{
    /// <summary>The enemy stands at a system, and a fleet of the player's comes there from the world next to it.</summary>
    static (int Ours, int Theirs) SendTo(GameSession s, string ours, string theirs, string at)
    {
        int raid = s.Host.Fleets.AddFleet(s.Enemy, "Raid", theirs.Split(','), at); s.Data.Galaxy.TryFindSystem(at, out int to); var goal = s.Data.Galaxy.Systems[to];
        string from = s.Data.Galaxy.Systems.Where(x => x.Name != at && !s.Game.State.Fleets.Values.Any(f => f.At == x.Name)).OrderBy(x => (x.MapX - goal.MapX) * (long)(x.MapX - goal.MapX) + (x.MapY - goal.MapY) * (long)(x.MapY - goal.MapY)).ThenBy(x => x.Name, StringComparer.Ordinal).First().Name;
        var fleet = s.Host.Fleets.AddFleet(s.Player, "Watch", ours.Split(','), from); s.Game.Submit(n => new Praedra.Core.Clock.MoveFleetOrder(n, s.Player, fleet, at)); return (fleet, raid);
    }

    /// <summary>Puts the best leader of this side who is free and can be an Admiral aboard that fleet, and says who; null: there is none.</summary>
    static string LedBy(GameSession s, int fleet)
    {
        var side = s.Game.State.Fleets[fleet].Side; var who = s.Game.State.Characters.Characters.Values.Where(c => c.Side == side && c.Placed && c.Status == CharacterStatus.Free && c.AttachedFleet == 0 && c.Post == CharacterPost.None && s.Host.Characters.Data.All.Any(k => k.Id == c.Id && k.CanAdmiral)).OrderByDescending(s.Host.Characters.EffectiveLeadership).ThenBy(c => c.Id).FirstOrDefault();
        if (who == null) return null; who.AttachedFleet = fleet; who.Post = CharacterPost.Admiral; return s.CharName(who.Id);
    }

    void PlaytestBattles()
    {
        GD.Print("=== PLAYTEST battles of the campaign (Hand) ===");
        StartGame(GameSession.New(GameBoot.LoadData(), Side.Hand, Preset.Medium, BattleRuleset.Space, 7));
        (int Ours, int Theirs) Meet(string at, string ours, string theirs) { var f = Gs.S.Host.Fleets; return (f.AddFleet(Side.Hand, "Watch", ours.Split(','), at), f.AddFleet(Side.Collective, "Raid", theirs.Split(','), at)); }
        string Card() => Gs.PlayBattleText() ?? "";
        void Continue() { LoadSave(GameBoot.AutoSaveSlot); Gs.S.OpponentIdle = true; Gs.PlayDay(); } // the card of that morning comes by itself, one frame later
        string[] free = Gs.G.Systems.Select(x => x.Name).Where(n => Gs.S.OwnerOf(n) == Side.Hand && n != Gs.S.MyHqSystem && n != GameBoot.HandCapital && Gs.S.LeadersAt(n).Count == 0 && !Gs.S.Game.State.Fleets.Values.Any(f => f.At == n)).Order(StringComparer.Ordinal).Take(8).ToArray();
        Expect(free.Length == 8, "eight worlds of yours with nobody there"); if (free.Length < 8) return;
        Gs.S.OpponentIdle = true; int day = Gs.S.Game.Day;

        // two battles on one day, the bigger one first
        Meet(free[0], "Mandate,Writ", "Rake,Wasp"); Meet(free[1], "Mandate,Warrant,Writ", "Rake,Wasp");
        // an earlier battle left its wrecks at the first one. rule: m7-campaign-battles §The field remembers
        Gs.S.Game.State.Battle.Wrecks = new(StringComparer.Ordinal) { [free[1]] = new[] { "Mandate:80:-190:240:-144", "Ark:-60:220:100:80", "Rake:300:150:30:47", "Warrant:-300:-100:300:-89" }.Select(w => new LeftWreck(day, w)).ToList() };
        Gs.PlayDay();
        GD.Print("  card: " + Card().Replace("\n", " / "));
        Expect(Gs.BattleOpen && Gs.S.Game.Day == day && !Gs.ReportVisible, "the day stops before its battles");
        Expect(Card().Contains($"Battle at {free[1]}") && Card().Contains("Enemy: 2 ships") && Card().Contains("You: 3 ships") && Card().Contains("1 more today."), "the card says where, who, and that there is one more");
        Expect(Gs.Has("Fight") && Gs.Has("Your Admiral") && Gs.Has("Leave"), "Fight, Your Admiral, Leave");
        var met = Gs.S.Battles[0].SeenBy((int)Side.Hand); int lie = met.Scene.Ground!.Wrecks.Length;
        Expect(lie > 0 && Card().Contains(SpaceChart.Lying(lie)) && Card().Contains("of an earlier battle"), "the card says that old wrecks lie there: " + SpaceChart.Lying(lie));
        var pieces = SpaceChart.Hulks(met.Scene, met.Data); bool In(Circle c) => pieces.Any(p => { var d = new Vector2(c.X, c.Y) / 1000 - p.At; float turn = Mathf.DegToRad(p.Nose); var bow = new Vector2(MathF.Sin(turn), MathF.Cos(turn)); return Math.Abs(d.Dot(bow)) <= p.Length / 2 && Math.Abs(d.Cross(bow)) < 2; });
        Expect(pieces.Length == lie * 2 && met.Scene.Rocks.Where(r => r.Size == "wreck").All(r => r.Circles.All(In)), "and the chart shows them where the rules have them");
        Gs.StepOne();
        Expect(Gs.BattleOpen && Gs.S.Game.Day == day, "one day (N) waits for the answer");

        // stopped now, the same card comes again
        Continue();
        Expect(Gs.BattleOpen && Gs.S.Game.Day == day && Card().Contains($"Battle at {free[1]}"), "Continue opens the same card again");

        // begun, and left in the middle
        var fight = Gs.S.Battles[0].SeenBy((int)Side.Hand); string file = Gs.S.RecordOf(fight); var half = fight.Battle(); for (int i = 0; i < 750; i++) half.Step();
        SpaceRecords.Write(half, null, file);
        Continue();
        Expect(Gs.S.RecordOf(Gs.S.Battles[0]) == file && Card().Contains($"The battle at {free[1]} goes on") && Card().Contains("You left it after 1:15."), "a battle that was begun goes on: " + Card().Replace("\n", " / "));
        Expect(Gs.Has("Go on") && !Gs.Has("Fight") && !Gs.Has("Leave"), "there is no second start and no leaving it from the map");
        File.WriteAllLines(file, File.ReadAllLines(file).Select(l => l.StartsWith("version ", StringComparison.Ordinal) ? "version another" : l));
        Continue();
        Expect(Card().Contains("This battle was fought with an older version. Your Admiral finishes it.") && !Gs.Has("Go on") && !Gs.Has("Fight"), "with another version only the Admiral can finish it");
        SpaceRecords.Write(half, null, file); Continue();
        Expect(Gs.Click("Your Admiral"), "Your Admiral finishes it"); Gs.PlayAdmiral();
        Expect(!File.Exists(file), "its file is gone when it is decided");

        // the second one
        GD.Print("  card: " + Card().Replace("\n", " / ")); Expect(!Card().Contains("earlier battle"), "no word of wrecks where there are none");
        Expect(Gs.BattleOpen && Card().Contains($"Battle at {free[0]}") && (Card().Contains($"{free[1]}: you won.") || Card().Contains($"{free[1]}: they won.") || Card().Contains($"{free[1]}: neither side won.")), "the next card says what came of the one before");
        Continue();
        Expect(Gs.BattleOpen && Gs.S.Battles.Count == 1 && Card().Contains($"Battle at {free[0]}"), "after Continue only the second one is left");
        Expect(Gs.Click("Leave"), "Leave"); Gs.PlayAdmiral();
        Expect(!Gs.BattleOpen && Gs.S.Game.Day == day + 1, "the day goes on when both are answered");
        Expect(Gs.ReportVisible || Gs.ChaseOpen, $"and the report says what came of it: {Gs.Banner}"); if (Gs.ReportVisible) Gs.Click("Close");
        Continue();
        Expect(!Gs.BattleOpen && Gs.S.Game.Day == day + 2, $"whoever stops after the battles does not get them a second time (day {day}, now {Gs.S.Game.Day}): {Card().Replace("\n", " / ")}");
        while (Gs.ReportVisible && Gs.Click("Close")) { }

        // which battles he is asked about
        string led = "";
        // the battles of the campaign have a folder and a number of their own: they push out none he fought in "Space battle"
        string[] Lies(string folder) => System.IO.Directory.Exists(folder) ? System.IO.Directory.GetFiles(folder, "*.txt") : [];
        var his = Lies(SpaceRecords.Folder); System.IO.Directory.CreateDirectory(SpaceRecords.Campaign); var old = Enumerable.Range(0, 70).Select(n => System.IO.Path.Combine(SpaceRecords.Campaign, $"2000-01-01 00-00-{n:00} old.txt")).ToArray(); foreach (string f in old) System.IO.File.WriteAllText(f, "");
        void Asked(BattleAsk ask, string ours, string theirs, bool card, string what)
        {
            UiSettings.AskBattles = ask; UiSettings.Save(); UiSettings.AskBattles = BattleAsk.WhenItMatters; UiSettings.Load();
            Expect(UiSettings.AskBattles == ask, $"the setting {ask} is kept");
            Meet(free[2 + (int)ask], ours, theirs); int today = Gs.S.Game.Day; Gs.PlayDay();
            Expect(Gs.BattleOpen == card && Gs.S.Game.Day == (card ? today : today + 1), $"{what} (day {today}, now {Gs.S.Game.Day}): {Card().Replace("\n", " / ")}");
            led = Card().Replace("\n", " / "); if (Gs.BattleOpen && Gs.Click("Your Admiral")) Gs.PlayAdmiral();
            // he can look at it again: the button is in the report, and the file behind it ends as the report says
            if (Gs.ChaseOpen) Gs.Click("Battle report"); bool flown = ask != BattleAsk.WhenItMatters; // two Wasps that only run from four Mandates: worked out on the sand table, there is nothing to look at. rule: m7-campaign-battles §Who computes
            Expect(Gs.ReportVisible && Gs.Has("Watch") == flown, $"{ask}: the report has {(flown ? "the" : "no")} button Watch");
            string kept = Gs.S.Messages.LastOrDefault(m => m.Watch != null)?.Watch; var seen = SpaceRecords.Left(kept, Gs.S.Host.Battles.SpaceRules);
            Expect(seen is { Ours: true } && seen.Value.Of.Again(SpaceRecords.Design, Gs.S.Host.Battles.SpaceRules) is { Result: not null } && seen.Value.Of.PartsAt == null, $"{ask}: and its battle can be fought again to its end");
            while (Gs.ReportVisible && Gs.Click("Close")) { } if (Gs.ChaseOpen) Gs.Click("Let them go"); while (Gs.ReportVisible && Gs.Click("Close")) { }
        }
        Asked(BattleAsk.Never, "Mandate,Warrant", "Rake,Wasp", false, "Never: his Admiral fights a fair fight without asking");
        Expect(Lies(SpaceRecords.Campaign).Length == 60 && Gs.S.Messages.Last(m => m.Watch != null).Watch.StartsWith(SpaceRecords.Campaign), $"the battles of the campaign lie in their own folder, sixty of them at most: {Lies(SpaceRecords.Campaign).Length}"); Expect(Lies(SpaceRecords.Folder).SequenceEqual(his), "and none of his others has gone or come"); foreach (string f in old) System.IO.File.Delete(f);
        Asked(BattleAsk.WhenItMatters, "Mandate,Mandate,Mandate,Mandate", "Wasp,Wasp", false, "When it matters: four Mandates against two Wasps are not asked about");
        Gs.S.Host.Battles.AdmiralLeadership = f => f.Side == Side.Collective ? 60 : 0;
        Asked(BattleAsk.Always, "Mandate,Mandate,Mandate,Mandate,Writ,Writ,Writ,Writ,Writ,Writ", "Wasp,Wasp", true, "Always: they are");
        Expect(led.Contains("You: 10 ships") && led.Contains("Two more wait: Writ, Writ. The first one comes when a ship is gone"), "more than eight: the card says that the others come later: " + led);
        Expect(led.Contains("They have an Admiral aboard: their guns hit ") && led.Contains("You have none aboard."), "the card says who has an Admiral: " + led);
        Gs.S.Host.Battles.AdmiralLeadership = Gs.S.Host.Characters.AdmiralLeadership;

        // what the card says, and only what he can know: whoever comes to others knows what he has seen there before. rule: m7-campaign-battles §What the card says
        void Leave() { if (Gs.BattleOpen && Gs.Click("Your Admiral")) Gs.PlayAdmiral(); if (Gs.ChaseOpen) Gs.Click("Let them go"); while (Gs.ReportVisible && Gs.Click("Close")) { } }
        // with an Admiral aboard on both sides. The page while the battle is made ready tells no more than the card
        string mine = "", foe = ""; void Lead(int ours, int theirs) => (mine, foe) = (LedBy(Gs.S, ours), LedBy(Gs.S, theirs));
        (string Theirs, string Mine, string Foe) Ready() { var b = CampaignBattle(Gs.S, Gs.S.Battles[0], null); var page = b.Loading(); var got = (string.Join(" ", page.Shows(1)), page.Heads.Hand.Name ?? "", page.Heads.Collective.Name ?? ""); page.Free(); b.Free(); GD.Print($"  page: {got}"); return got; }
        void Come(string at, string ours, string theirs) { var (a, b) = SendTo(Gs.S, ours, theirs, at); Lead(a, b); bool There() => Gs.BattleOpen && Gs.S.Battles[0].Force.System == at; /* a ship that got away from the battle before may be caught at another world on the way: that one is fought first */ for (int k = 0; k < 60 && !There(); k++) { Leave(); if (There()) break; Gs.PlayDay(); if (!Gs.BattleOpen) Leave(); } led = Card().Replace("\n", " / "); GD.Print("  card: " + led); }
        var held = Gs.G.Systems.Where(x => Gs.S.OwnerOf(x.Name) == Side.Hand).ToArray(); long Far(Praedra.Core.Map.StarSystem x) => held.Min(h => (h.MapX - x.MapX) * (long)(h.MapX - x.MapX) + (h.MapY - x.MapY) * (long)(h.MapY - x.MapY));
        string dark = Gs.G.Systems.Where(x => Gs.S.OwnerOf(x.Name) == null && Gs.S.Picture(x.Name)?.Fleets == null && !Gs.S.Game.State.Fleets.Values.Any(f => f.At == x.Name) && !Gs.S.IsDestroyed(x.Name)).OrderByDescending(Far).ThenBy(x => x.Name, StringComparer.Ordinal).FirstOrDefault()?.Name;
        Expect(dark != null, "a world nobody of yours has looked at"); if (dark == null) return;
        Come(dark, "Mandate,Warrant", "Rake,Wasp"); Expect(Gs.BattleOpen && led.Contains("Enemy: unknown") && led.Contains("You have not seen who is here.") && !led.Contains("Rake") && Gs.PlayForecast() == null, "who comes where he has never looked is told nothing of them: " + led); Expect(!Gs.S.VisibleEnemyFleetsAt(dark).Any(), "nor does the map tell it while the card is open");
        Expect(Gs.BattleOpen && mine != null && foe != null && Gs.S.AdmiralsOf(Gs.S.Battles[0]) == (mine, foe) && Ready() == ("", mine, ""), $"{mine} and {foe} lead them, and the page before the battle shows neither their ships nor {foe}"); Leave();
        Come(free[5], "Mandate,Warrant", "Rake,Wasp"); Expect(Gs.BattleOpen && led.Contains("Enemy: 2 ships, seen day "), "over your own world you have seen them, and it says when: " + led); Expect(Gs.BattleOpen && Ready() == ("Rake Wasp", mine, ""), $"the page shows the ships that he has seen there, not {foe}");
        string told = Gs.PlayForecast(); GD.Print("  Your Admiral: " + told); Expect(told != null && told.StartsWith("wins ", StringComparison.Ordinal) && told.EndsWith(" of 10", StringComparison.Ordinal), "Your Admiral says how often it wins: " + told); Leave();

        // ten ships: two wait, and he says who comes first
        var (ten, four) = Meet(free[6], "Mandate,Mandate,Warrant,Warrant,Warrant,Warrant,Warrant,Warrant,Writ,Bond", "Rake,Rake,Wasp,Wasp"); Lead(ten, four); Gs.PlayDay(); led = Card().Replace("\n", " / "); GD.Print("  card: " + led);
        Expect(Gs.BattleOpen && led.Contains("You: 10 ships") && led.Contains("Two more wait: Writ, Bond."), "two of ten wait, by name: " + led); if (!Gs.BattleOpen) return; Expect(Ready() == ("Rake Rake Wasp Wasp", mine, foe), $"they come to him: he sees them all, and {foe} at their head");
        var first = Gs.PlayOrder.ToArray(); Gs.PlayDrag(1, 0); Expect(Gs.PlayOrder.SequenceEqual(first.Reverse()) && Card().Contains("Two more wait: Bond, Writ."), "dragged past the other one it comes first: " + Card().Replace("\n", " / "));
        Leave();

        // whoever got away from a battle before may be caught at another world on the same day, today or tomorrow: those battles are fought first, as in Come
        void Others(string but) { for (int k = 0; k < 9 && Gs.BattleOpen && Gs.BattleAt != but; k++) Leave(); }
        Others("");

        // nothing to hurt them with: it is about who gets away
        Meet(free[7], "Bond,Writ", "Rake,Snare"); Gs.PlayDay(); Others(free[7]); led = Card().Replace("\n", " / "); told = Gs.PlayForecast(); GD.Print("  card: " + led + " / " + told);
        Expect(Gs.BattleOpen && led.Contains("can only run.") && told != null && (told.StartsWith("You are likely to lose ", StringComparison.Ordinal) || told == "They are likely to get away."), "ships without a gun: how many get away: " + told);
        // and with an enemy there whose field lets nobody go, the card and the report say so. rule: m7-space-battle §21
        Expect(led.Contains("Their Snare lets no ship jump away until it is destroyed."), "the card says who keeps them there: " + led); int then = Gs.S.Messages.Count; if (Gs.Click("Leave")) Gs.PlayAdmiral();
        string report = Gs.S.Messages.Skip(then).LastOrDefault(m => m.Title == $"Battle at {free[7]}")?.Detail ?? ""; Expect(report.Contains("Your ships tried to leave. Their Snare let none of them jump away while it lived."), "and the report why they are lost: " + report.Replace("\n", " / ")); Leave();
        UiSettings.AskBattles = BattleAsk.WhenItMatters;
    }
}
