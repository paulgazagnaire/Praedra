using System;
using System.IO;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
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
    void PlaytestBattles()
    {
        GD.Print("=== PLAYTEST battles of the campaign (Hand) ===");
        StartGame(GameSession.New(GameBoot.LoadData(), Side.Hand, Preset.Medium, BattleRuleset.Space, 7));
        void Meet(string at, string ours, string theirs) { var f = Gs.S.Host.Fleets; f.AddFleet(Side.Hand, "Watch", ours.Split(','), at); f.AddFleet(Side.Collective, "Raid", theirs.Split(','), at); }
        string Card() => Gs.PlayBattleText() ?? "";
        void Continue() { LoadSave(GameBoot.AutoSaveSlot); Gs.S.OpponentIdle = true; Gs.PlayDay(); } // the card of that morning comes by itself, one frame later
        string[] free = Gs.G.Systems.Select(x => x.Name).Where(n => Gs.S.OwnerOf(n) == Side.Hand && n != Gs.S.MyHqSystem && n != GameBoot.HandCapital && Gs.S.LeadersAt(n).Count == 0 && !Gs.S.Game.State.Fleets.Values.Any(f => f.At == n)).Order(StringComparer.Ordinal).Take(5).ToArray();
        Expect(free.Length == 5, "five worlds of yours with nobody there"); if (free.Length < 5) return;
        Gs.S.OpponentIdle = true; int day = Gs.S.Game.Day;

        // two battles on one day, the bigger one first
        Meet(free[0], "Writ,Writ", "Wasp,Wasp"); Meet(free[1], "Mandate,Warrant,Writ", "Rake,Wasp");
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
            if (Gs.ChaseOpen) Gs.Click("Battle report"); Expect(Gs.ReportVisible && Gs.Has("Watch"), $"{ask}: the report has the button Watch");
            string kept = Gs.S.Messages.LastOrDefault(m => m.Watch != null)?.Watch; var seen = SpaceRecords.Left(kept, Gs.S.Host.Battles.SpaceRules);
            Expect(seen is { Ours: true } && seen.Value.Of.Again(SpaceRecords.Design, Gs.S.Host.Battles.SpaceRules) is { Result: not null } && seen.Value.Of.PartsAt == null, $"{ask}: and its battle can be fought again to its end");
            while (Gs.ReportVisible && Gs.Click("Close")) { } if (Gs.ChaseOpen) Gs.Click("Let them go"); while (Gs.ReportVisible && Gs.Click("Close")) { }
        }
        Asked(BattleAsk.Never, "Mandate,Warrant", "Rake,Wasp", false, "Never: his Admiral fights a fair fight without asking");
        Expect(Lies(SpaceRecords.Campaign).Length == 60 && Gs.S.Messages.Last(m => m.Watch != null).Watch.StartsWith(SpaceRecords.Campaign), $"the battles of the campaign lie in their own folder, sixty of them at most: {Lies(SpaceRecords.Campaign).Length}"); Expect(Lies(SpaceRecords.Folder).SequenceEqual(his), "and none of his others has gone or come"); foreach (string f in old) System.IO.File.Delete(f);
        Asked(BattleAsk.WhenItMatters, "Mandate,Mandate,Mandate,Mandate", "Wasp,Wasp", false, "When it matters: four Mandates against two Wasps are not asked about");
        Gs.S.Host.Battles.AdmiralLeadership = f => f.Side == Side.Collective ? 60 : 0;
        Asked(BattleAsk.Always, "Mandate,Mandate,Mandate,Mandate,Writ,Writ,Writ,Writ,Writ,Writ", "Wasp,Wasp", true, "Always: they are");
        Expect(led.Contains("You: 10 ships") && led.Contains("The strongest eight start. 2 wait in the Deep and come when a ship is gone."), "more than eight: the card says that the others come later: " + led);
        Expect(led.Contains("They have an Admiral aboard: their guns hit ") && led.Contains("You have none aboard."), "the card says who has an Admiral: " + led);
        UiSettings.AskBattles = BattleAsk.WhenItMatters;
    }
}
