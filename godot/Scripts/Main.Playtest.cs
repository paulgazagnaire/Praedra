using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// Headless playtest (<c>--playtest</c>): plays whole games through the real screens. Every action is a click on the real button (the same
/// Pressed signal a mouse raises) or a call of the handler the map calls; the core is only read to decide where to click.
/// </summary>
public partial class Main
{
    int _fails;
    int _checks;

    void Expect(bool ok, string what)
    {
        _checks++;
        if (ok) GD.Print("  ok: " + what);
        else { _fails++; GD.PrintErr("  PLAYTEST FAIL: " + what); }
    }

    static void Forget(string userPath)
    {
        string abs = ProjectSettings.GlobalizePath(userPath);
        if (System.IO.File.Exists(abs)) System.IO.File.Delete(abs);
    }

    void Playtest()
    {
        GameBoot.SaveSlot = "user://playtest_save1.json";
        GameBoot.AutoSaveSlot = "user://playtest_autosave.json";
        GameBoot.HowToFlag = "user://playtest_howto.txt";
        UiSettings.Path = "user://playtest_settings.cfg"; // the defaults, whatever the player chose
        UiSettings.Load();
        // The side, traps and screens sections were written for the sector map and check the sector window, strikes and menu.
        // Sectors stay a live mode (every save made before #515 plays on them), so those sections pin zones off;
        // PlaytestZones covers the zones map and the start screen's default (on since #515, QA-145).
        bool all = !_args.Contains("--battles"); // --playtest --battles: only the battles of the campaign
        GameBoot.InfluenceZonesOn = all ? false : null;
        if (all) foreach (var side in new[] { Side.Collective, Side.Hand })
        {
            ForgetSaves();
            try { PlaytestSide(side); }
            catch (Exception e) { _fails++; GD.PrintErr($"PLAYTEST CRASH ({side}): {e}"); }
        }
        ForgetSaves();
        try { if (all) PlaytestTrapsAndWaypoints(); }
        catch (Exception e) { _fails++; GD.PrintErr($"PLAYTEST CRASH (traps): {e}"); }
        ForgetSaves();
        try { if (all) PlaytestScreens(); }
        catch (Exception e) { _fails++; GD.PrintErr($"PLAYTEST CRASH (screens): {e}"); }
        ForgetSaves();
        try { if (all) PlaytestZones(); }
        catch (Exception e) { _fails++; GD.PrintErr($"PLAYTEST CRASH (zones): {e}"); }
        finally { GameBoot.InfluenceZonesOn = null; }
        ForgetSaves();
        try { PlaytestBattles(); }
        catch (Exception e) { _fails++; GD.PrintErr($"PLAYTEST CRASH (battles): {e}"); }
        ForgetSaves();
        GD.Print(_fails == 0 ? $"PLAYTEST PASSED ({_checks} checks)" : $"PLAYTEST FAILED: {_fails} of {_checks} checks");
        GetTree().Quit(_fails == 0 ? 0 : 1);
    }

    static void ForgetSaves()
    {
        for (int n = 1; n <= GameBoot.Slots; n++) { Forget(GameBoot.SlotPath(n)); Forget(GameBoot.SlotPath(n) + ".meta"); }
        Forget(GameBoot.AutoSaveSlot); Forget(GameBoot.AutoSaveSlot + ".meta"); Forget(GameBoot.HowToFlag);
        Forget("user://playtest_settings.cfg");
    }

    GameScreen Gs => _screen as GameScreen;

    /// <summary>Runs days (as the Play button would) until the condition holds; false if it never did.</summary>
    bool RunUntil(GameScreen gs, Func<bool> done, int maxDays)
    {
        for (int i = 0; i < maxDays && !done(); i++)
        {
            if (gs.S.Winner != null) break;
            gs.PlayDay();
        }
        return done();
    }

    void SelectFleetByList(GameScreen gs, Fleet f)
    {
        gs.OpenTab("Fleets");
        Expect(gs.Click(f.Name), $"click '{f.Name}' in the Your fleets list");
        gs.PlayRefresh();
    }

    /// <summary>Select the fleet in the list, open its window from the side panel's button, and show one of its tabs.</summary>
    void OpenFleetTab(GameScreen gs, Fleet f, string tab)
    {
        SelectFleetByList(gs, f);
        string key = $"Fleet {f.Id}";
        Expect(gs.Click("Fleet orders") && gs.MgmtKeys.Contains(key), $"the side panel's Open fleet window opens {f.Name}'s window");
        Expect(tab == "Command" || gs.Click($"Tab {key} {tab}"), $"show the {tab} tab of {f.Name}'s window");
        gs.MgText(key);   // as the next frame would
    }

    /// <summary>From the home screen into a new game, as a player clicks it: New game, the side, how good the enemy is, Start.</summary>
    bool ClickNewGame(Side side, string enemy = "Medium") => UiTest.Click(_screen, "New game") && UiTest.Click(_screen, "The " + side) && UiTest.Click(_screen, enemy) && UiTest.Click(_screen, "Start");

    void PlaytestSide(Side side)
    {
        GD.Print($"=== PLAYTEST as {side} ===");
        // ---------------------------------------------------------------- start screen -> new game
        ShowMenu();
        var menu = _screen as StartMenu;
        Expect(menu != null, "start screen shows");
        Expect(UiTest.Click(menu, "New game"), "New game leads to the two sides");
        Expect(UiTest.Click(menu, "The " + side), $"pick {side}");
        Expect(UiTest.Click(menu, "Medium"), "pick Medium");
        // Space battle rules: New is the default (Paul 2026-10-18); the Collective run picks Classic (m4-battle-new ruleset switch).
        var wantRules = side == Side.Hand ? Praedra.Core.Battle.BattleRuleset.New : Praedra.Core.Battle.BattleRuleset.Classic;
        if (wantRules == Praedra.Core.Battle.BattleRuleset.Classic) Expect(UiTest.Click(menu, "Classic"), "pick the Classic battle rules");
        Expect(UiTest.Click(menu, "Start"), "click Start");
        var gs = Gs;
        Expect(gs != null, "the game screen opened");
        if (gs == null) return;
        var s = gs.S;
        var me = s.Player;
        Expect(me == side, "you play " + side);
        Expect(s.Rules == wantRules && s.Host.Battles.Params.Ruleset == wantRules, "the chosen battle rules reached the core: " + s.Rules);

        // ---------------------------------------------------------------- how to play, speed, play button
        Expect(gs.HowToVisible, "How to play shows at the first new game");
        Expect(gs.Click("Got it"), "close the How to play overlay");
        Expect(!gs.HowToVisible && !GameBoot.HowToUnseen(), "How to play closed and remembered");
        Expect(gs.Click("Menu") && gs.Click("How to play"), "Menu, How to play opens it again");
        Expect(gs.HowToVisible, "overlay visible");
        gs.Click("Got it");
        Expect(gs.SpeedValue == 5, "default speed is 5x");
        Expect(gs.TopTips.All(t => !string.IsNullOrEmpty(t)), "top bar numbers have tooltips");
        Expect(gs.TopTips[2].Replace("\n", " ").Contains("the slower your mines and refineries work: at this upkeep a cycle takes about"), "Upkeep's tooltip says a full upkeep slows the mines and refineries (QA playthrough 2026-11-27, item 2): " + gs.TopTips[2]);
        Expect(gs.Banner.Contains("Play"), "banner tells a new player to press Play");
        Expect(gs.Click("Play"), "press Play");
        for (int i = 0; i < 8; i++) gs.Frame(1.0);
        Expect(s.Game.Day == 5, $"eight seconds at 5x = 5 days, a day lasts 8 seconds at 1x (day {s.Game.Day})");
        Expect(!gs.Has("Play"), "while the clock runs, the one clock button is Pause");
        Expect(gs.Click("Pause"), "press Pause");
        Expect(!gs.Playing && gs.Has("Play") && !gs.Has("Pause"), "paused, and the same button says Play again");
        // the economy cards (Paul 2026-11-30, "All A"): hover cards on Refined and Upkeep, a click keeps one open, a second closes it
        string refinedCard = gs.EcoCardText("Refined"), upkeepCard = gs.EcoCardText("Upkeep");
        Expect(refinedCard.Contains("REFINED") && refinedCard.Contains("MADE") && refinedCard.Contains("USED") && refinedCard.Contains("at full pace"),
            "the Refined card has its parts: " + refinedCard.Replace("\n", " / "));
        Expect(upkeepCard.Contains("UPKEEP") && upkeepCard.Contains("USED") && upkeepCard.Contains("LIMIT") && upkeepCard.Contains("cycle"), "the Upkeep card has its parts: " + upkeepCard.Replace("\n", " / "));
        Expect(s.Host.History.Of(me).Count == 5, $"the economy history kept the five days played ({s.Host.History.Of(me).Count})");
        Expect(gs.ClickEcoCell("Refined") && !gs.ClickEcoCell("Refined"), "a click on Refined keeps its card open, a second click closes it");
        Expect(gs.Click("1x") && gs.SpeedValue == 1 && gs.Click("2x") && gs.SpeedValue == 2 && gs.Click("5x") && gs.SpeedValue == 5 && !gs.Has("10x"),
            "the speed buttons set 1x, 2x and 5x; there is no 10x (Paul's top bar, 2026-11-15)");

        PlaytestFog(gs);
        if (side == Side.Hand) PlaytestHandHqUnknown(gs);
        else PlaytestMoveHq(gs);
        PlaytestCharacters(gs);
        PlaytestMissions(gs);

        // ---------------------------------------------------------------- select the troop fleet, move it to where the regiments are
        var eco = s.Host.Economy; var fm = s.Host.Fleets;
        var troopFleet = s.Game.State.Fleets.Values.Where(f => f.Side == me && f.At != null && fm.FreeTroopSlots(f) > 0).OrderByDescending(f => fm.FreeTroopSlots(f)).First();
        GD.Print($"troop fleet: {troopFleet.Name} at {troopFleet.At}, room {fm.FreeTroopSlots(troopFleet)}");
        SelectFleetByList(gs, troopFleet);
        Expect(gs.Has("Move..."), "fleet panel has Move...");

        string regSys = eco.Objects.Where(o => o.Category == ObjectCategory.Regiment && o.Completed && o.Side == me && o.AboardShip == 0 && o.System != null)
            .GroupBy(o => o.System).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key).Where(sys => sys == troopFleet.At || fm.FindPath(troopFleet.At!, sys, fm.SpeedOf(troopFleet)).Ok)
            .OrderBy(sys => sys == troopFleet.At ? 0 : fm.FindPath(troopFleet.At!, sys, fm.SpeedOf(troopFleet)).TotalTicks).First();
        GD.Print($"regiments at {regSys}");
        if (regSys != troopFleet.At)
        {
            Expect(gs.Click("Move..."), "click Move...");
            gs.PickSystem(regSys);
            Expect(s.QueuedOrders == 1 && gs.TopText.Contains("1 order given"), "top bar shows the order given: " + gs.TopText);
            gs.PlayRefresh();
            // Paul 2026-11-08 ("Fix the screen"): an order looks done at once and can be taken back until the clock moves
            string moveWords = $"Move {troopFleet.Name} to {regSys}";
            Expect(gs.Click($"Cancel: {moveWords}"), "the fleet panel has a Cancel button on the order just given");
            gs.PlayRefresh();
            Expect(s.QueuedOrders == 0 && !s.PlannedMoves.Any() && !gs.PanelText().Contains("Ordered: "), "Cancel takes the order back and drops its route: " + gs.PanelText().Replace("\n", " / "));
            Expect(s.Messages.Any(m => m.Text == $"Order cancelled: {moveWords}."), "the log says the order was cancelled");
            Expect(gs.Click("Move..."), "click Move... again");
            gs.PickSystem(regSys);
            Expect(s.QueuedOrders == 1, "the move is given again");
            gs.PlayRefresh();
            Expect(gs.FleetListTexts().Any(t => t.Contains(troopFleet.Name) && t.Contains("to " + regSys + ", day ")), "fleet list says 'to " + regSys + ", day N'");
            Expect(gs.PanelText().Contains($"Ordered: Move {troopFleet.Name} to {regSys}") && gs.PanelText().Contains($"Leaving for {regSys}, arrives day"), "fleet panel shows the move as given: leaving, with its arrival day");
            Expect(s.PlannedMoves.Any(), "planned route recorded for drawing");
            gs.PlayDay();
            Expect(troopFleet.Transit != null || troopFleet.At == regSys, "fleet is under way after the day starts");
            Expect(!s.PlannedMoves.Any(), "plan cleared once the move started");
            gs.PlayRefresh();
            Expect(gs.FleetListTexts().Any(t => t.Contains("to " + regSys + ", day ")), "fleet list still shows the trip while under way");
            Expect(RunUntil(gs, () => troopFleet.At == regSys, 400), $"fleet reached {regSys} (day {s.Game.Day})");
        }

        // ---------------------------------------------------------------- load regiments (the fleet window's Troops tab, 2026-11-22)
        gs.MgCloseAll();
        OpenFleetTab(gs, troopFleet, "Troops");
        Expect(gs.Enabled("Load troops:") || gs.Enabled("Load every"), "a Load button is available at " + regSys);
        if (!gs.Click("Load troops:")) gs.Click("Load every");
        Expect(s.QueuedOrders >= 1, "load order queued");
        gs.PlayDay();
        var aboard = s.Host.Troops.RegimentsAboard(troopFleet);
        Expect(aboard.Count > 0, $"regiments are aboard ({aboard.Count})");
        SelectFleetByList(gs, troopFleet);
        Expect(gs.PanelText().Contains("Troops") && gs.PanelText().Contains($"{aboard.Count}/"), "the side panel's summary counts the regiments aboard");

        // unload and load again (the Unload button)
        gs.MgCloseAll();
        OpenFleetTab(gs, troopFleet, "Troops");
        Expect(gs.Click("Unload all troops"), "click Unload all troops");
        gs.PlayDay();
        Expect(s.Host.Troops.RegimentsAboard(troopFleet).Count == 0, "regiments are back on the planet");
        gs.MgCloseAll();
        OpenFleetTab(gs, troopFleet, "Troops");
        if (!gs.Click("Load troops:")) gs.Click("Load every");
        gs.PlayDay();
        // The opponent may strike in those two days (doubled starting refined, 2026-12-20: on seed 1 a Hand fleet reaches the Collective's
        // regiment world on day 225, the fleet retreats and the unloaded regiment dies in the bombardment). That is the game, not a screen
        // bug: the fleet then fetches regiments from the nearest world with some and no enemy fleet, through the same Move and Load buttons.
        if (s.Host.Troops.RegimentsAboard(troopFleet).Count == 0 && (troopFleet.At != regSys || !eco.Objects.Any(o => o.Category == ObjectCategory.Regiment
                && o.Completed && o.Side == me && o.AboardShip == 0 && o.System == regSys)))
        {
            // up to three tries: the opponent can catch the fleet on its way too (it then stops somewhere else and picks again)
            for (int attempt = 0; attempt < 3 && s.Host.Troops.RegimentsAboard(troopFleet).Count == 0; attempt++)
            {
                gs.MgCloseAll();
                if (troopFleet.At == null) RunUntil(gs, () => troopFleet.At != null, 60);
                if (troopFleet.At == null) break;
                string? again = eco.Objects.Where(o => o.Category == ObjectCategory.Regiment && o.Completed && o.Side == me && o.AboardShip == 0 && o.System != null)
                    .Select(o => o.System!).Distinct().OrderBy(n => n, StringComparer.Ordinal)
                    .Where(n => !s.Game.State.Fleets.Values.Any(f => f.Side != me && f.At == n) && (n == troopFleet.At || fm.FindPath(troopFleet.At!, n, fm.SpeedOf(troopFleet)).Ok))
                    .OrderBy(n => n == troopFleet.At ? 0 : fm.FindPath(troopFleet.At!, n, fm.SpeedOf(troopFleet)).TotalTicks).FirstOrDefault();
                GD.Print($"  note: the reload was cut off by the enemy (fleet at {troopFleet.At}, day {s.Game.Day}); loading at {again ?? "nowhere"} instead");
                if (again == null) break;
                if (again != troopFleet.At)
                {
                    SelectFleetByList(gs, troopFleet);
                    Expect(gs.Click("Move..."), "click Move... to fetch regiments");
                    gs.PickSystem(again);
                    gs.PlayDay();
                    RunUntil(gs, () => troopFleet.At != null && troopFleet.Transit == null, 400);
                    gs.MgCloseAll();
                    if (troopFleet.At != again) continue; // stopped elsewhere (a battle on the way): pick again
                }
                regSys = again;
                OpenFleetTab(gs, troopFleet, "Troops");
                if (!gs.Click("Load troops:")) gs.Click("Load every");
                gs.PlayDay();
            }
        }
        Expect(s.Host.Troops.RegimentsAboard(troopFleet).Count > 0, "loaded again");
        gs.MgCloseAll();

        // ---------------------------------------------------------------- go to the nearest enemy/neutral system with no enemy fleet; bombard; invade
        string target = s.Game.State.SystemOwners.Where(kv => kv.Value != me).Select(kv => kv.Key)
            .Concat(gs.G.Systems.Select(x => x.Name).Where(n => s.OwnerOf(n) == null))
            .Distinct().OrderBy(n => n, StringComparer.Ordinal)
            .Where(n => n != troopFleet.At && !s.Game.State.Fleets.Values.Any(f => f.Side != me && f.At == n) && fm.FindPath(troopFleet.At!, n, fm.SpeedOf(troopFleet)).Ok)
            .OrderBy(n => fm.FindPath(troopFleet.At!, n, fm.SpeedOf(troopFleet)).TotalTicks).First();
        var tprev = s.OwnerOf(target);
        GD.Print($"invasion target {target} (owner {(tprev?.ToString() ?? "neutral")})");
        SelectFleetByList(gs, troopFleet);
        Expect(gs.Click("Move..."), "click Move... for the target");
        gs.PickSystem(target);
        gs.PlayDay();
        Expect(RunUntil(gs, () => troopFleet.At == target, 400), $"fleet reached {target} (day {s.Game.Day})");
        // the attack orders live in the fleet window's order bar only (Paul 2026-11-14, pick 5; 2026-11-21); the panel's fleet card opens it
        gs.MgCloseAll();
        SelectFleetByList(gs, troopFleet);
        Expect(!gs.Has("Bombard") && !gs.Has("Invade"), "the panel's fleet card has no attack orders of its own");
        Expect(gs.Click("Fleet orders") && gs.MgmtKeys.Contains($"Fleet {troopFleet.Id}"), "the fleet card's button opens the fleet's window");
        Expect(gs.Enabled("Fleet Bombard") && gs.MenuOf("Fleet Bombard").Any(l => l.StartsWith("Military", StringComparison.Ordinal)), "Bombard offers military targets at an enemy/neutral system");
        Expect(gs.RunMenu("Fleet Bombard", "Military"), "bombard military targets");
        gs.PlayRefresh();
        Expect(gs.PanelText().Contains("Ordered: Bombard"), "the bombard order shows on the fleet");
        Expect(gs.MgText($"Fleet {troopFleet.Id}").Contains("Ordered: Bombard") && !gs.Enabled("Fleet Invade") && !gs.Enabled("Fleet Bombard"),
            "Bombard and Invade are greyed out while a bombard order is waiting (the core allows one attack order per fleet)");
        gs.PlayDay();
        Expect(s.Messages.Any(m => m.Text.Contains("ombard") && m.Text.Contains(target)), "bombardment happened or was explained");
        SelectFleetByList(gs, troopFleet);
        gs.Click("Fleet orders");
        Expect(gs.Enabled("Fleet Invade"), "Invade is enabled with regiments aboard");
        gs.Click("Fleet Invade");
        gs.MgCloseAll();
        int msgBefore = s.Messages.Count;
        for (int i = 0; i < 8; i++) { gs.PlayDay(); if (s.Messages.Skip(msgBefore).Any(m => m.Text.StartsWith("Invasion of", StringComparison.Ordinal))) break; }
        GD.Print("  messages since the invade click: " + string.Join(" | ", s.Messages.Skip(msgBefore).Select(m => $"d{m.Day} {m.Text}")));
        Expect(s.Messages.Skip(msgBefore).Any(m => m.Text.Contains("nvasion of " + target) || m.Text.Contains("nvade") || m.Text.Contains("Order refused")), "invasion produced a result or a refusal message");
        var inv = s.Messages.Skip(msgBefore).FirstOrDefault(m => m.Title == "Invasion report");
        if (inv != null)
        {
            Expect(gs.ClickLog(m => m.Title == "Invasion report"), "click the invasion line in the log");
            Expect(gs.ReportVisible && gs.ReportText.Contains("Invasion"), "invasion report popup opens");
            gs.Click("Close");
            Expect(!gs.ReportVisible, "report closes");
        }
        else GD.Print("  note: no invasion report (invasion refused or not yet resolved): " + string.Join(" | ", s.Messages.Skip(msgBefore).Select(m => m.Text)));

        // ---------------------------------------------------------------- retreat switch, split and merge
        var splitFleet = s.Game.State.Fleets.Values.Where(f => f.Side == me && f.At != null && f.Ships.Count > 1).OrderBy(f => f.Id).FirstOrDefault();
        if (splitFleet != null)
        {
            SelectFleetByList(gs, splitFleet);
            Expect(gs.Click("Fleet orders") && gs.Click("Behavior Elusive"), "Elusive (retreat) from the fleet window's Command tab");
            gs.MgCloseAll();
            gs.OpenTab("Fleets"); gs.PlayRefresh();
            Expect(gs.PanelText().Contains("Elusive"), "the Fleets list marks the fleet Elusive at once (backlog F4)");
            int n0 = s.Game.State.Fleets.Values.Count(f => f.Side == me); int sid = splitFleet.Id;
            OpenFleetTab(gs, splitFleet, "Ships");
            Expect(!gs.Enabled("Fleet Split") && gs.Has("Fleet Split"), "Split off is shown, greyed, until a ship is picked");
            gs.PlayPick($"S:{splitFleet.Ships[0]}", false); gs.PlayRefresh(); gs.MgText($"Fleet {sid}");
            Expect(gs.Click("Fleet Split"), "pick a ship, then Split 1 ship off");
            gs.MgCloseAll();
            int refusedBefore = s.Messages.Count;
            gs.PlayDay();
            Expect(s.Game.State.Fleets.Values.Count(f => f.Side == me) == n0 + 1, "split made a new fleet");
            Expect(!s.Messages.Skip(refusedBefore).Any(m => m.Text.StartsWith("Order refused: Change the battle", StringComparison.Ordinal)), "retreat switch accepted");
            {   // rule: m4-battle-classic §1.3, m3-fleets (per fleet): the fleet is Elusive, and the fleet split off it copies that
                var made = s.Game.State.Fleets.Values.Where(f => f.Side == me).OrderByDescending(f => f.Id).First();
                Expect(s.Host.Battles.OnContactOfFleet(sid) == Praedra.Core.Battle.OnContactMode.Retreat && s.Host.Battles.OnContactOfFleet(made.Id) == Praedra.Core.Battle.OnContactMode.Retreat,
                    $"{splitFleet.Name} is Elusive and {made.Name}, split off it, is Elusive too");
            }
            SelectFleetByList(gs, splitFleet);
            Expect(gs.Click("Fleet orders") && gs.Click("Behavior Defensive"), "back to Defensive (fight) from the fleet window's Command tab");
            gs.MgCloseAll();
            var newest = s.Game.State.Fleets.Values.Where(f => f.Side == me).OrderByDescending(f => f.Id).First();
            OpenFleetTab(gs, splitFleet, "Command");
            if (gs.RunMenu("Fleet Merge", $"{newest.Name} joins now (here)"))
            {
                gs.MgCloseAll();
                gs.PlayDay();
                Expect(s.Game.State.Fleets.Values.Count(f => f.Side == me) == n0, "merge folded it back");
            }
            else Expect(false, $"Merge in {splitFleet.Name}'s window offers {newest.Name}: {string.Join(" | ", gs.MenuOf("Fleet Merge"))}");
            gs.MgCloseAll();
        }

        // ---------------------------------------------------------------- a battle: send the strongest other fleet onto the nearest enemy fleet
        // The deal differs per seed, so the opponent's fleets may all be on the move right now: let days pass until one stands at a system.
        RunUntil(gs, () => s.Game.State.Fleets.Values.Any(f => f.Side != me && f.At != null), 400);
        var enemyFleets = s.Game.State.Fleets.Values.Where(f => f.Side != me && f.At != null).ToList();
        var warFleet = s.Game.State.Fleets.Values.Where(f => f.Side == me && f.At != null && f.Id != troopFleet.Id && f.Ships.Count > 0 && fm.SpeedOf(f) > 0).OrderByDescending(f => fm.StrengthOf(f)).First();
        int battlesBefore = s.Messages.Count(m => m.Kind == MsgKind.Battle);
        bool gotBattle = false;
        for (int attempt = 0; attempt < 4 && !gotBattle; attempt++)
        {
            var foe = s.Game.State.Fleets.Values.Where(f => f.Side != me && f.At != null && fm.FindPath(warFleet.At ?? troopFleet.At!, f.At!, fm.SpeedOf(warFleet)).Ok)
                .OrderBy(f => fm.FindPath(warFleet.At!, f.At!, fm.SpeedOf(warFleet)).TotalTicks).FirstOrDefault();
            if (foe == null) break;
            if (warFleet.At == null) RunUntil(gs, () => warFleet.At != null, 400);
            if (warFleet.At == foe.At) { gotBattle = s.Messages.Count(m => m.Kind == MsgKind.Battle) > battlesBefore; break; }
            GD.Print($"battle attempt {attempt + 1}: {warFleet.Name} ({warFleet.At}) -> enemy '{foe.Name}' at {foe.At}");
            SelectFleetByList(gs, warFleet);
            Expect(gs.Click("Move..."), "click Move... onto the enemy fleet");
            gs.PickSystem(foe.At!);
            int guard = 0;
            while (guard++ < 500 && s.Winner == null)
            {
                bool cont = gs.PlayDay();
                if (!cont && s.Messages.Count(m => m.Kind == MsgKind.Battle) > battlesBefore) { gotBattle = true; break; }
                if (warFleet.At != null && warFleet.At == foe.At) break;
            }
        }
        if (gotBattle)
        {
            Expect(gs.ReportVisible && gs.ReportText.Contains("Battle of"), "the battle report popup opened by itself");
            Expect(gs.Banner.Contains("battle"), "game paused with a battle note: " + gs.Banner);
            gs.Click("Close");
            Expect(!gs.ReportVisible, "report closed");
            Expect(gs.ClickLog(m => m.Kind == MsgKind.Battle), "click a battle line in Messages");
            Expect(gs.ReportVisible && gs.ReportText.Contains("Battle of"), "log click reopens the battle report");
            GD.Print(gs.ReportText);
            gs.Click("Close");
            gs.SetFilter("Battles");
            Expect(gs.LogRows > 0 && gs.LogRows <= s.Messages.Count, $"Battles filter shows {gs.LogRows} rows");
            gs.SetFilter("My systems");
            Expect(gs.LogRows > 0, $"My systems filter shows {gs.LogRows} rows");
            gs.SetFilter("All");
            Expect(gs.LogRows >= 1, "All filter back");
        }
        else Expect(false, "got a battle by sending a fleet onto an enemy fleet");

        FinishMissions();

        // ---------------------------------------------------------------- build a ship and a facility
        string yardSys = eco.Objects.Where(o => o.Category == ObjectCategory.Facility && o.Completed && o.System != null && o.Class.Contains("Shipyard") && s.OwnerOf(o.System) == me)
            .Select(o => o.System).OrderBy(x => x, StringComparer.Ordinal).FirstOrDefault();
        Expect(yardSys != null, "I own a system with a shipyard");
        if (yardSys != null)
        {
            // the Selected tab sums the system up; its yard row opens the Infrastructure window, where work is chosen (Paul 2026-11-24)
            gs.SelectSystem(yardSys); gs.PlayRefresh();
            Expect(gs.Has($"Selected yard {yardSys} Shipyard"), $"the Selected tab of {yardSys} has a row for its shipyard");
            Expect(gs.Click($"Selected yard {yardSys} Shipyard") && gs.InfraState(yardSys)?.Cell == "Shipyard", $"the row opens the Infrastructure window of {yardSys} on its shipyard");
            gs.PlayRefresh();
            var cards = gs.InfraState(yardSys)?.Cards ?? new();
            if (me == Side.Hand) Expect(cards.Any(r => r.Name == "harvester"), "the harvester is among the Hand's shipyard cards");
            else Expect(cards.Count > 0 && !cards.Any(r => r.Name == "harvester"), "the Collective's shipyard cards have no harvester");
            // the checks the old Build tab had, now on the Infrastructure window's cards (QA round 221: they left with #376)
            Expect(gs.MgText($"Infra {yardSys}").Contains("Research (ship design): level"), "the shipyard cell says where ship research stands and what comes next");
            var greyed = cards.Where(r => !r.Usable).Select(r => r.Name).ToList();
            var silent = greyed.Where(n => gs.InfraWhy(yardSys, n) is not { } why || gs.EnabledExact($"Build {n}") || !gs.TipOfExact($"Build {n}").Contains(why, StringComparison.OrdinalIgnoreCase)).ToList();
            Expect(silent.Count == 0, $"every shipyard card that cannot be ordered is greyed out and its hover says why ({greyed.Count} greyed){(silent.Count > 0 ? ": not " + string.Join(", ", silent.Select(n => $"{n} (why '{gs.InfraWhy(yardSys, n)}', enabled {gs.EnabledExact($"Build {n}")}, hover '{gs.TipOfExact($"Build {n}")}')")) : "")}");
            var ship = cards.FirstOrDefault(r => r.Usable && r.Name != "harvester");
            // By day 192 the playtest's Hand can have no upkeep room left (seen: capacity 1400 for 1481 of upkeep). The Collective's campaigns add only a
            // little sabotage (16 AI-trainer games to day 200: 44 Hand mines and refineries lost with campaigns on, 37 off); the full cause is not traced yet
            // (QA log). The check is about ordering a ship, so the test plants mine and refinery pairs on held systems with free
            // slots until one fits (test only, like the planted construction yard below).
            for (int pair = 0; pair < 6 && ship.Name == null && cards.Any(r => gs.InfraWhy(yardSys, r.Name) == "no upkeep room"); pair++)
            {
                string spot = s.Game.State.SystemOwners.Where(kv => kv.Value == me && eco.FreeRaw(kv.Key) > 0 && eco.FreeEnergy(kv.Key) > 1).Select(kv => kv.Key)
                    .OrderByDescending(x => eco.FreeEnergy(x)).ThenBy(x => x, StringComparer.Ordinal).FirstOrDefault();
                if (spot == null) break;
                GD.Print($"  no upkeep room on day {s.Game.Day} (capacity {eco.Capacity(me)}, upkeep {eco.Load(me)}): planted a mine and a refinery at {spot} (test only)");
                eco.AddFacility(spot, FacilityKind.Mine); eco.AddFacility(spot, FacilityKind.Refinery);
                gs.PlayRefresh();
                cards = gs.InfraState(yardSys)?.Cards ?? new();
                ship = cards.FirstOrDefault(r => r.Usable && r.Name != "harvester");
            }
            Expect(ship.Name != null, $"a basic ship can be chosen at the shipyard ({yardSys}: {string.Join("; ", cards.Select(r => r.Name + (r.Usable ? "" : " - " + gs.InfraWhy(yardSys, r.Name))))})");
            if (ship.Name != null)
            {
                int before = s.Messages.Count;
                Expect(gs.Click($"Build {ship.Name}"), "click the ship's card to build it");
                gs.PlayDay();
                Expect(s.Messages.Skip(before).Any(m => m.Text.StartsWith("Construction started at " + yardSys, StringComparison.Ordinal)), "the shipyard started building it: " + string.Join(" | ", s.Messages.Skip(before).Select(m => m.Text)));
                if (gs.ReportVisible) gs.Click("Close");
                gs.SelectSystem(yardSys); gs.PlayRefresh();
                Expect(gs.PanelText().Contains("Building: "), "the Selected tab's shipyard row says what it builds: " + gs.PanelText().Replace("\n", " / "));
            }
            gs.MgCloseAll();
        }
        // facility: a system I own with a construction yard and a free energy slot. The Collective's drawn base (GameSettings.CollectiveBaseDraw)
        // can start with every energy slot of its yard systems in use (seed 1: Fallout, 0 free; the setup's refineries fill it): then the test
        // plants a construction yard on the held system with the most free energy (test only, like Charter's Training Facility, QA-98).
        // A yard in uprising or blockade builds nothing (it has no days left to show), so it does not count (cheaper Bonds, 2026-12-18: seed 1's
        // Thornveld).
        if (!eco.Objects.Any(o => o.Category == ObjectCategory.Facility && o.Completed && o.System != null && o.Class.Contains("Construction Yard") && s.OwnerOf(o.System) == me && eco.FreeEnergy(o.System) > 0 && !s.Host.Construction.IsSuspendedAt(o.System))
            && s.Game.State.SystemOwners.Where(kv => kv.Value == me && eco.FreeEnergy(kv.Key) > 1 && !s.Host.Construction.IsSuspendedAt(kv.Key)).Select(kv => kv.Key)
                   .OrderByDescending(x => eco.FreeEnergy(x)).ThenBy(x => x, StringComparer.Ordinal).FirstOrDefault() is string roomy)
        {
            eco.AddFacility(roomy, FacilityKind.ConstructionYard);
            GD.Print($"  no working yard system of mine has a free energy slot: planted a Construction Yard at {roomy} (test only)");
            gs.PlayDay(); if (gs.ReportVisible) gs.Click("Close");   // the screens read yards once a day
        }
        string facSys = eco.Objects.Where(o => o.Category == ObjectCategory.Facility && o.Completed && o.System != null && o.Class.Contains("Construction Yard") && s.OwnerOf(o.System) == me)
            .Select(o => o.System).Distinct().OrderBy(x => x, StringComparer.Ordinal)
            .FirstOrDefault(x => eco.FreeEnergy(x) > 0 && !s.Host.Construction.IsSuspendedAt(x)); // a yard in uprising or blockade builds nothing, so it has no time left to show
        Expect(facSys != null, "I own a system with a working construction yard and a free energy slot");
        if (facSys != null)
        {
            gs.SelectSystem(facSys); gs.PlayRefresh();
            Expect(gs.Click($"Selected yard {facSys} Construction yard") && gs.InfraState(facSys)?.Cell == "Construction", $"the Selected tab's construction yard row opens the Infrastructure window of {facSys}");
            gs.PlayRefresh();
            Expect(gs.InfraState(facSys)?.Cards.Any(r => r.Name == "Sensor Station") == true, "the Sensor Station is among the construction yard's cards (generated from the facility list)");
            Expect(gs.InfraState(facSys)?.Cards.Any(r => r.Name == "Refinery" && r.Usable) == true, "Refinery is offered at " + facSys);
            int before = s.Messages.Count;
            Expect(gs.Click("Build Refinery"), "click Refinery to build it");
            gs.PlayDay();
            Expect(s.Messages.Skip(before).Any(m => m.Text.Contains("Construction started at " + facSys) && m.Text.Contains("Refinery")), "construction of the Refinery started");
            if (gs.ReportVisible) gs.Click("Close");
            gs.MgCloseAll();
            gs.SelectSystem(facSys); gs.PlayRefresh();
            Expect(gs.PanelText().Contains("Building: ") || gs.PanelText().Contains("Under construction"), "the Selected tab shows it being built");
            // its tile says when it will be ready on hover, and the heading says how many are coming (Paul 2026-11-29: "I want an ETA displayed here")
            var refinery = eco.Objects.Where(o => o.Category == ObjectCategory.Facility && !o.Completed && o.Class == "Refinery" && s.Host.Construction.OwnsObject(o.Id))
                .OrderByDescending(o => o.Id).FirstOrDefault();
            Expect(refinery != null, "the ordered Refinery exists, unfinished");
            if (refinery != null)
            {
                gs.ShotWindow("infra", $"{refinery.System}:Refineries"); gs.PlayRefresh();
                string tip = gs.TipOf($"Building Refinery {refinery.Id}");
                Expect((tip.Contains("being built, about ") && tip.Contains(" left")) || tip.Contains("being built, short of refined, at least "), $"the Refinery tile says how many days are left on hover: {tip}");
                Expect(gs.MgText($"Infra {refinery.System}").Contains("being built"), "the Buildings heading says how many are being built");
                gs.MgCloseAll();
            }
        }

        // ---------------------------------------------------------------- save, then load with the confirm dialog
        int dayAtSave = s.Game.Day; string hashAtSave = s.Host.StateHash();
        Expect(gs.Click("Menu") && gs.MenuVisible, "open the Menu");
        Expect(gs.Click("Save game...") && gs.SavesVisible, "Menu, Save game... opens the save slots");
        Expect(gs.Click("Save here") && !gs.SavesVisible, "Save here in slot 1 (empty: no question)");
        Expect(GameBoot.SaveExists(GameBoot.SaveSlot), "save file written");
        Expect(GameBoot.SlotInfo(GameBoot.SaveSlot) is string si && si.Contains(me.ToString()) && si.Contains($"day {dayAtSave}"), "the slot says side and day: " + GameBoot.SlotInfo(GameBoot.SaveSlot));
        gs.Click("Menu"); gs.Click("Save game...");
        Expect(gs.Click("Save here") && gs.ConfirmVisible && gs.ConfirmTitle.Contains("Overwrite"), "saving over a used slot asks first");
        Expect(gs.Click("Yes, overwrite") && !gs.SavesVisible, "overwrite");
        for (int i = 0; i < 12; i++) { gs.PlayDay(); if (gs.ReportVisible) gs.Click("Close"); }
        Expect(gs.Click("Menu") && gs.Click("Load game...") && gs.SavesVisible, "Menu, Load game... opens the slots");
        Expect(gs.Click("Load slot 1"), "click Load slot 1");
        Expect(gs.ConfirmVisible, "Load asks for confirmation first");
        Expect(gs.Click("Cancel") && !gs.ConfirmVisible && gs.S == s && s.Game.Day == dayAtSave + 12, "Cancel keeps the running game");
        Expect(gs.Click("Load slot 1") && gs.ConfirmVisible, "Load again");
        Expect(gs.Click("Yes, load it"), "confirm");
        var gs2 = Gs;
        Expect(gs2 != null && gs2 != gs, "a fresh game screen replaced the old one");
        Expect(gs2.S.Game.Day == dayAtSave && gs2.S.Host.StateHash() == hashAtSave && gs2.S.Player == me, $"loaded game is the saved one (day {gs2.S.Game.Day})");
        gs = gs2; s = gs.S;
        Expect(s.Rules == wantRules, "the battle rules survive Save and Load: " + s.Rules);
        Expect(!gs.HowToVisible, "loading does not show How to play");
        // leaving asks first
        Expect(gs.Click("Menu") && gs.Click("Back to the start screen...") && gs.ConfirmVisible, "Back to the start screen asks first");
        Expect(gs.Click("Cancel") && !gs.AnyModal, "cancel leaving");

        PlaytestPursuit(gs);
        PlaytestHarvester(gs);

        // ---------------------------------------------------------------- scrap one ship (story C9; rule: m2-maintenance §Scrapping and refunds)
        // after the scripted checks on purpose: it weakens a fleet, and they must not depend on it
        var scrapFleet = s.Game.State.Fleets.Values.Where(f => f.Side == me && f.At != null && f.Ships.Count > 0 && f.Transit == null).OrderBy(f => f.Id).FirstOrDefault();
        Expect(scrapFleet != null, "a fleet of mine at a system, to scrap a ship from");
        if (scrapFleet != null)
        {
            int sid = scrapFleet.Id;
            gs.MgCloseAll();
            OpenFleetTab(gs, scrapFleet, "Ships");
            int ships0 = s.Game.State.Fleets[sid].Ships.Count; int scrapped = s.Game.State.Fleets[sid].Ships.First();
            gs.PlayPick($"S:{scrapped}", false); gs.PlayRefresh(); gs.MgText($"Fleet {sid}");
            Expect(gs.Click("Fleet Scrap ships") && gs.ConfirmVisible && gs.ConfirmTitle.StartsWith("Scrap"), "pick a ship in the window: Scrap 1 ship... asks first");
            int scrapMsgs = s.Messages.Count;
            Expect(gs.Click("Scrap") && !gs.ConfirmVisible, "confirm the scrap");
            gs.PlayDay();
            gs.MgCloseAll();
            Expect(s.Host.Economy.Find(scrapped) == null && (!s.Game.State.Fleets.TryGetValue(sid, out var sf) || sf.Ships.Count == ships0 - 1), "the picked ship was scrapped");
            Expect(s.Messages.Skip(scrapMsgs).Any(m => m.Text.StartsWith("You scrapped a", StringComparison.Ordinal) && m.Text.Contains("refined back")), "the log says what was scrapped and the refund");
        }

        // Sensor Stations (m5-fog-and-hq N4): finished stations on up to eight frontier route systems of the player (setup, test only; four
        // gave the Hand none in 400 days once #443's guards' draw moved the game); over the run below
        // the player must get a plain-words "Sensors:" message for every SensorReport its side was given.
        var frontier = gs.G.Systems.Where(x => s.OwnerOf(x.Name) == me && s.Host.Economy.FreeEnergy(x.Name) > 0 && gs.G.OnRoute(x.Index) && gs.G.NearOf(x.Index).Any(nb => s.OwnerOf(gs.G.Systems[nb].Name) != me))
            .Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal).Take(8).ToList();
        foreach (var f in frontier) s.Host.Economy.AddFacility(f, Praedra.Core.Economy.FacilityKind.SensorStation);
        Expect(frontier.Count > 0, $"{frontier.Count} frontier systems got a Sensor Station for the run");

        // ---------------------------------------------------------------- run to day 400 against the AI
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int pauses = 0;
        int evStart = s.Game.Events.Count, msgStart = s.Messages.Count;
        while (s.Game.Day < 400 && s.Winner == null)
        {
            if (!gs.PlayDay()) pauses++;
            if (gs.ReportVisible) gs.Click("Close");
        }
        // The core's unfiltered event list is read here only to check the screens: the AI acted, and the player was told only what its
        // side may know (rule: m5-fog-and-hq §N8 event audience).
        var runEvents = Enumerable.Range(evStart, s.Game.Events.Count - evStart).Select(i => (Ev: s.Game.Events[i], Aud: s.Game.AudienceOf(i))).ToList();
        int enemyActs = runEvents.Count(x => x.Ev is Praedra.Core.Control.SystemCaptured c && c.To == s.Enemy
                                          || x.Ev is FleetDeparted fd && s.Game.State.Fleets.TryGetValue(fd.Fleet, out var ef) && ef.Side == s.Enemy);
        Expect(enemyActs > 0, $"the AI opponent did things ({enemyActs} enemy fleet departures and captures)");
        int myBit = Praedra.Core.Victory.ScenarioState.Bit(me);
        var hiddenCaptures = runEvents.Where(x => x.Ev is Praedra.Core.Control.SystemCaptured && (x.Aud & myBit) == 0).Select(x => (Praedra.Core.Control.SystemCaptured)x.Ev).ToList();
        var newMsgs = s.Messages.Skip(msgStart).ToList();
        // match the event's own line, not day and system: a world can change hands twice in a day, once out of sight (Collective to
        // neutral as its troops leave) and once in sight (the player's landing), and the visible capture's line names the same world
        Expect(!hiddenCaptures.Any(c => newMsgs.Any(m => m.Day == c.Day && m.Text == s.CaptureText(c))),
            $"no message about the {hiddenCaptures.Count} captures the player's side could not see");
        var sensorReports = runEvents.Where(x => x.Ev is Praedra.Core.Fog.SensorReport r && (x.Aud & myBit) != 0).Select(x => (Praedra.Core.Fog.SensorReport)x.Ev).ToList();
        Expect(sensorReports.All(r => r.Viewer == me), "the core gave Sensor reports only to the station owner");
        Expect(sensorReports.Count > 0, $"the Sensor Stations warned of enemy fleets during the run ({sensorReports.Count})");
        Expect(sensorReports.All(r => newMsgs.Any(m => m.Day == r.Day && m.Text.StartsWith("Sensors: ", StringComparison.Ordinal) && m.Text.Contains("fleet heading for " + r.System))),
            "every Sensor report has a plain-words message: " + newMsgs.FirstOrDefault(m => m.Text.StartsWith("Sensors: ", StringComparison.Ordinal))?.Text);
        GD.Print($"ran to day {s.Game.Day} in {sw.ElapsedMilliseconds} ms, {pauses} auto-pauses, {s.Messages.Count} messages, winner {(s.Winner?.ToString() ?? "none")}");
        Expect(s.Game.Day >= 400 || s.Winner != null, "reached day 400 (or someone won)");
        var owners = s.Game.State.SystemOwners.GroupBy(kv => kv.Value).ToDictionary(g => g.Key, g => g.Count());
        GD.Print("systems: " + string.Join(", ", owners.Select(kv => $"{kv.Key}={kv.Value}")));
        Expect(GameBoot.SaveExists(GameBoot.AutoSaveSlot), "autosave written during the run");
        Expect(gs.LogRows > 0 && gs.LogRows <= 400, "log stays capped");

        PlaytestWindows(gs); // late: its drops move leaders, troops and ships, and the days it runs would shift the checks above

        // ---------------------------------------------------------------- victory screen (core debug order, test only)
        PlaytestEnding(gs, true);
        // ---------------------------------------------------------------- defeat screen on a fresh game
        ShowMenu();
        ClickNewGame(side);
        PlaytestEnding(Gs, false);
        ShowMenu();
        Expect(GameBoot.SlotWorlds(GameBoot.AutoSaveSlot) > 0, "the autosave says how many worlds you held: " + GameBoot.SlotWorlds(GameBoot.AutoSaveSlot));
        Expect(UiTest.Click(_screen, "Continue"), "Continue is on the start screen");
        Expect(Gs != null && Gs.S.Game.Day > 0 && Gs.S.Player == side && !Gs.HowToVisible, $"Continue loads the save written last ({GameBoot.LastSave()}, day {Gs?.S.Game.Day})");
        ShowMenu();
        Expect(UiTest.Click(_screen, "Load game") && UiTest.Click(_screen, "Load slot 1") && Gs != null && Gs.S.Game.Day > 0, "Load game, then a slot, from the start screen");
        ShowMenu();
    }

    // ---------------------------------------------------------------- fog of war (rule: m5-fog-and-hq §F3, §N8)

    /// <summary>An enemy fleet the player's side does not see is neither drawn nor listed; what is drawn is only what the side sees.</summary>
    void PlaytestFog(GameScreen gs)
    {
        var s = gs.S; var me = s.Player;
        gs.PlayRefresh();
        var drawn = gs.DrawnFleetIds();
        Expect(drawn.Count > 0 && drawn.All(id => s.Game.State.Fleets[id].Side == me), $"only own fleets are drawn from the core's fleet list ({drawn.Count})");
        var markers = gs.EnemyMarkerSystems();
        Expect(markers.All(s.Sees), $"enemy fleet markers only at systems the side sees ({markers.Count})");
        // the core is read only to find a test case: an enemy fleet at a system the player's side cannot see
        var hidden = s.Game.State.Fleets.Values.Where(f => f.Side != me && f.At != null && !s.Sees(f.At)).OrderBy(f => f.Id).FirstOrDefault();
        Expect(hidden != null, "the start position has an enemy fleet the player cannot see");
        if (hidden != null)
        {
            GD.Print($"hidden enemy fleet: '{hidden.Name}' at {hidden.At}");
            Expect(!drawn.Contains(hidden.Id) && !markers.Contains(hidden.At), $"the unseen enemy fleet at {hidden.At} is not drawn");
            gs.SelectSystem(hidden.At); gs.PlayRefresh();
            string panel = gs.PanelText() + "\n" + string.Join("\n", gs.ButtonTexts());
            // QA-48: both sides name fleets "Fleet n", so the hidden fleet's name is often one of the player's own buttons: test the panel's enemy line instead
            // no live enemy entry; the panel says "unknown" or shows only an old picture (the Hand's day-0 copy of the Hearth area, m5-fog-and-hq §F4)
            string sysPanel = gs.PanelText();
            Expect(!panel.Contains("Enemy fleet here now") && (sysPanel.Contains("Enemy fleets: unknown") || sysPanel.Contains("Enemy fleet, seen day")), $"the system panel of {hidden.At} does not list the unseen fleet: " + sysPanel.Replace("\n", " / "));
            Expect(panel.Contains("Last seen day") || panel.Contains("Unexplored") || panel.Contains("Not seen since"), $"the panel says how old the picture of {hidden.At} is");
            gs.SelectFleet(hidden.Id, false); gs.PlayRefresh();
            Expect(gs.SelectedFleetId != hidden.Id, "an enemy fleet cannot be selected by id");
        }
        string unexplored = gs.G.Systems.Select(x => x.Name).Where(n => !s.Explored(n) && s.OwnerOf(n) != me).OrderBy(n => n, StringComparer.Ordinal).FirstOrDefault();
        Expect(unexplored != null, "some systems are unexplored at the start");
        if (unexplored != null)
        {
            Expect(gs.DrawnUnknown(unexplored), $"{unexplored} is drawn as unexplored");
            Expect(gs.HoverTextFor(unexplored).Contains("unexplored"), "hovering it says unexplored: " + gs.HoverTextFor(unexplored));
            gs.SelectSystem(unexplored); gs.PlayRefresh();
            Expect(gs.PanelText().Contains("Unexplored") && !gs.PanelText().Contains("Owner:"), "its panel shows no owner, only 'Unexplored'");
        }

        // sector colours (Paul 2026-12-03, GalaxyView.Territory.cs): counted from what your side knows, so an unexplored enemy world never
        // colours its sector (UI review 1's fog check; on the Hand's seed-3 day 0, Fallout's 5 hidden Collective worlds leave it neutral)
        {
            var view = gs.View;
            var foe = me == Side.Hand ? Side.Collective : Side.Hand;
            var overCounted = new List<string>();
            var leaked = new List<string>();
            int fogCases = 0, yours = 0;
            for (int k = 0; k < view.SectorCount; k++)
            {
                var h = view.HoldOf(k);
                var names = view.SectorWorlds(k).Select(i => gs.G.Systems[i].Name).ToList();
                if (h.Yours + h.Theirs > names.Count(n => !gs.DrawnUnknown(n))) overCounted.Add(view.SectorName(k));
                if (names.Any(n => s.OwnerOf(n) == foe && !s.Explored(n)) && names.All(n => s.OwnerOf(n) != foe || !s.Explored(n)))
                {
                    fogCases++;
                    if (h.Theirs > 0) leaked.Add(view.SectorName(k));
                }
                if (h.Side == me) yours++;
            }
            Expect(overCounted.Count == 0, "every sector's colour counts only worlds your side has seen: " + string.Join(", ", overCounted));
            Expect(leaked.Count == 0, $"no sector takes the enemy's colour from enemy worlds you have not explored ({fogCases} sectors hide enemy worlds): " + string.Join(", ", leaked));
            Expect(yours > 0, $"your side's colour is on the sectors you lead ({yours}): " + view.HoldSummary());
        }

        // lanes (Paul 2026-10-16, planets/15): shown by default, L hides them; hovering a system not yours names the routes (on
        // yours the one-line card gives support and troops instead, map declutter 2026-11-18); the move preview says how it travels
        Expect(gs.RoutesShown, "the lanes are drawn by default");
        string major = gs.G.Systems.Where(x => s.OwnerOf(x.Name) != me && gs.G.NeighboursOf(x.Index).Any(nb => nb.Lane.Tier == 1)).Select(x => x.Name).OrderBy(n => n, StringComparer.Ordinal).First();
        string open = gs.G.Systems.Where(x => s.OwnerOf(x.Name) != me && !gs.G.OnRoute(x.Index)).Select(x => x.Name).OrderBy(n => n, StringComparer.Ordinal).First();
        Expect(gs.HoverTextFor(major).Contains("major lane"), $"hovering {major} names its major lane: " + gs.HoverTextFor(major));
        Expect(gs.HoverTextFor(open).Contains("no lane here"), $"hovering {open} says it is off the lanes: " + gs.HoverTextFor(open));
        var mover = s.Game.State.Fleets.Values.Where(f => f.Side == me && f.At != null && s.Host.Fleets.SpeedOf(f) > 0).OrderBy(f => f.Id).FirstOrDefault();
        if (mover != null)
        {
            string far = gs.G.Systems.Select(x => x.Name).Where(n => n != mover.At && s.Host.Fleets.FindPath(mover.At!, n, s.Host.Fleets.SpeedOf(mover)).Ok)
                .OrderByDescending(n => s.Host.Fleets.FindPath(mover.At!, n, s.Host.Fleets.SpeedOf(mover)).TotalTicks).ThenBy(n => n, StringComparer.Ordinal).First();
            string b = gs.PreviewBannerFor(mover.Id, far);
            Expect(b.Contains("arrives day") && ((b.Contains("on a lane") || b.Contains("on lanes")) || b.Contains("free jump")) && !b.Contains("[no line drawn]"),
                $"the move preview to {far} draws the line and says how it travels: " + b);
        }
        gs.View.Select(-1);
    }

    /// <summary>Hand: the menu's Go to enemy HQ is greyed and says unknown while the Hand's picture has not shown the Hearth.</summary>
    void PlaytestHandHqUnknown(GameScreen gs)
    {
        var s = gs.S;
        Expect(s.Fog.KnownHq(Side.Hand) == null, "the Hand does not know the Hearth at the start");
        Expect(gs.EnemyHqEntry == "Go to enemy HQ: unknown", "the menu's Go to enemy HQ says unknown: " + gs.EnemyHqEntry);
        Expect(gs.ClickViaMenu("Go to enemy HQ") && gs.ToastText.Contains("unknown"), "choosing it says the HQ location is unknown: " + gs.ToastText);
        gs.PressKey(Key.H, shift: true);
        Expect(gs.ToastText.Contains("unknown"), "and so does Shift+H");
    }

    /// <summary>Collective: Move HQ... with a refused order (plain reason), then a real move that arrives.</summary>
    void PlaytestMoveHq(GameScreen gs)
    {
        var s = gs.S; var me = s.Player; var fm = s.Host.Fleets;
        string hq = s.MyHqSystem;
        Expect(hq != null, "the Collective has an HQ");
        Expect(gs.EnemyHqEntry == "Go to enemy HQ", "the Collective knows the enemy capital: " + gs.EnemyHqEntry);
        gs.PressKey(Key.H);
        gs.PlayRefresh();
        Expect(gs.Has("Move HQ..."), "the HQ system panel offers Move HQ...");
        int speed = s.Fog.HqRules.Speed;
        string notHeld = gs.G.Systems.Select(x => x.Name).Where(n => s.OwnerOf(n) != me && fm.FindPath(hq, n, speed).Ok)
            .OrderBy(n => fm.FindPath(hq, n, speed).TotalTicks).ThenBy(n => n, StringComparer.Ordinal).First();
        string dest = s.Game.State.SystemOwners.Where(kv => kv.Value == me && kv.Key != hq).Select(kv => kv.Key).Where(n => fm.FindPath(hq, n, speed).Ok)
            .OrderBy(n => fm.FindPath(hq, n, speed).TotalTicks).ThenBy(n => n, StringComparer.Ordinal).First();
        GD.Print($"HQ at {hq}: refused try {notHeld}, move to {dest}");

        // refused: a system the Collective does not hold
        Expect(gs.Click("Move HQ..."), "click Move HQ...");
        Expect(gs.Banner.Contains("Move HQ"), "banner asks for a destination: " + gs.Banner);
        gs.HoverTextFor(notHeld);
        Expect(gs.Banner.Contains("not yours"), "the preview warns the destination is not held: " + gs.Banner);
        int before = s.Messages.Count;
        gs.PickSystem(notHeld);
        Expect(s.PendingHqMove == notHeld && s.QueuedOrders == 1, "MoveHq order queued");
        gs.PlayDay();
        Expect(s.Messages.Skip(before).Any(m => m.Text.StartsWith("Order refused: Move the HQ to " + notHeld, StringComparison.Ordinal) && m.Text.Contains("only move to a system you hold")),
            "refusal shown with a plain reason: " + string.Join(" | ", s.Messages.Skip(before).Select(m => m.Text)));
        Expect(s.MyHqSystem == hq, "the HQ stayed");

        // accepted
        gs.PressKey(Key.H); gs.PlayRefresh();
        Expect(gs.Click("Move HQ..."), "click Move HQ... again");
        gs.HoverTextFor(dest);
        Expect(gs.Banner.Contains("HQ to " + dest) && gs.Banner.Contains("arrives day"), "preview shows route and arrival day: " + gs.Banner);
        before = s.Messages.Count;
        gs.PickSystem(dest);
        gs.PlayRefresh();
        Expect(gs.HqStatusText.Contains(dest), "HQ line says the move is waiting: " + gs.HqStatusText);
        gs.PlayDay();
        var h = s.OwnHq;
        Expect(h.Status == Praedra.Core.Fog.HqStatus.InTransit || s.MyHqSystem == dest, $"the HQ left {hq} (status {h.Status})");
        Expect(s.Messages.Skip(before).Any(m => m.Text.StartsWith("HQ moving to " + dest + ", arrives day", StringComparison.Ordinal)), "message 'HQ moving to X, arrives day N': " + string.Join(" | ", s.Messages.Skip(before).Select(m => m.Text)));
        if (h.Status == Praedra.Core.Fog.HqStatus.InTransit)
        {
            int arrive = GameSession.HqArrivalDay(h);
            Expect(gs.HqStatusText == $"HQ moving to {dest}, arrives day {arrive}.", "HQ line: " + gs.HqStatusText);
            Expect(gs.ClickViaMenu("Go to your HQ") && gs.ToastText.Contains("HQ moving to " + dest), "Go to your HQ while it moves says where it goes: " + gs.ToastText);
            Expect(RunUntil(gs, () => s.MyHqSystem == dest, 200), $"the HQ arrived at {dest} (day {s.Game.Day}, expected {arrive})");
            Expect(s.Game.Day == arrive, $"on the announced day {arrive}");
        }
        Expect(s.Messages.Any(m => m.Text == $"Your headquarters arrived at {dest}."), "arrival message");
        Expect(s.MyHqSystem == dest && gs.HqStatusText == "", "the HQ is at its new system and the HQ line cleared");
    }

    void PlaytestEnding(GameScreen gs, bool playerWins)
    {
        var s = gs.S; var me = s.Player;
        if (s.Winner != null)
        {
            Expect(gs.VictoryVisible, "game already ended and the end screen shows");
            if (!playerWins) return;
            Expect(gs.VictoryText.Contains(s.Winner == me ? "VICTORY" : "DEFEAT"), "end screen text: " + gs.VictoryText.Replace("\n", " "));
            if (s.Winner == me) return;
            // the AI won the long run first (after the 2026-11-16 renames, the Hand wins the Collective run on day 434):
            // the player's victory screen is checked on a fresh game, so it is never skipped
            ShowMenu();
            ClickNewGame(me);
            gs = Gs; s = gs.S;
        }
        s.Host.Control.DebugOrdersEnabled = true; // test-only path: the core's debug order, off in the real game
        Side winner = playerWins ? me : s.Enemy;
        string goal = winner == Side.Collective ? "Charter" : s.Host.HqSystem;
        // (B5a) under derived control a world is taken by regiments standing on it: six of the winner's Army regiments replace those there
        s.Host.Control.SubmitDebugSetTroops(winner, goal, winner, winner == Side.Collective ? "Militia" : "Tranches", 6);
        // Standard victory (the default since 2026-10-16) also needs the two enemy leaders captive: test-only, straight through the character module.
        // Held at the goal the winner now holds: held where he stood (Fallout, a world his own side held), a key leader was free again after the
        // day, so the ending failed once the AI no longer won the long run first (2026-12-25, extra starting pairs: Collective run, day 460).
        foreach (var k in s.Host.Victory.Keys.Where(k => k.Standard && k.Side == winner))
            if (s.Host.Characters.Get(k.Character) is { } c) s.Host.Characters.Capture(null, c, winner, goal, "Playtest");
        gs.PlayDay();
        Expect(s.Winner == winner, $"core declares {winner} the winner ({GameBoot.WinReason(s.Host)})");
        Expect(gs.VictoryVisible, "victory screen shows");
        Expect(gs.VictoryText.Contains(playerWins ? "VICTORY" : "DEFEAT"), "it says " + (playerWins ? "VICTORY" : "DEFEAT"));
        Expect(!gs.Playing, "the clock is stopped after the end");
        if (playerWins)
        {
            Expect(gs.Click("Back to the start screen"), "click Back to the start screen");
            Expect(_screen is StartMenu, "start screen is back");
        }
    }
}
