using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// "Watch it again" from the door: only=film: the first fight to its card, then watched three times (out at once, in the middle, at its end) and what the whole program holds after each; only=film:FILE: the battle of a record, for one with a player's orders in it;
// only=film:campaign: a battle of the campaign, watched, and only then settled, once, then watched from its report; only=film:report: one that his Admiral fought, from its report. 69-the-big-night board, order 133
public partial class SpaceDoorCheck
{
    void PressCard(string name) { if (Battle?.Card?.At(name) is { } at) Press(at); }
    /// <summary>The field is drawn only for the pictures that are kept: a machine without a graphics chip needs a second and more for each.</summary>
    IEnumerable<bool> Field(string what) { GetViewport().Disable3D = false; for (int i = 0; i < 4; i++) yield return true; foreach (bool b in Shot(what)) yield return b; GetViewport().Disable3D = true; if (Battle?.Film != null) foreach (bool b in Memory("while he watches, " + what)) yield return b; }
    /// <summary>What the whole program holds: the battle behind the film stays in memory while he watches.</summary>
    IEnumerable<bool> Memory(string when)
    {
        for (int k = 0; k < 3; k++) { GC.Collect(); GC.WaitForPendingFinalizers(); _until = 0.3; yield return true; }
        GD.Print($"HOLDS {when}: whole program {System.Environment.WorkingSet >> 20} MB, C# {GC.GetTotalMemory(true) >> 20}, pictures {(long)Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) >> 20}, points {(long)Performance.GetMonitor(Performance.Monitor.RenderBufferMemUsed) >> 20}, objects {Performance.GetMonitor(Performance.Monitor.ObjectCount)}, nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)}, threads {System.Diagnostics.Process.GetCurrentProcess().Threads.Count}");
    }
    IEnumerable<bool> Seen(SpaceFilmCheck.Out leaves, bool pictures) { GetViewport().Disable3D = true; foreach (bool b in SpaceFilmCheck.Once(() => Battle, PressCard, Check, leaves, pictures ? Field : null)) yield return b; GetViewport().Disable3D = false; }

    IEnumerable<bool> Films(string of)
    {
        if (of == "campaign") { foreach (bool b in CampaignFilm()) yield return b; yield break; }
        if (of == "report") { foreach (bool b in ReportFilm()) yield return b; yield break; }
        if (of != "") { var record = Rules.SpaceRecord.Read(of); SpaceCommand.Before = c => { c.Resumes = record; c.FoughtWith = null; }; }
        foreach (bool b in First()) yield return b; _until = 0.5; yield return true; if (of == "") foreach (bool b in ToTheEnd()) yield return b; else
        {
            GetViewport().Disable3D = true; double from = Time.GetTicksMsec(); for (int n = 0; Battle?.Ended != true && Time.GetTicksMsec() - from < 600_000; n++) { _until = 1; yield return true; if (n % 20 == 0) GD.Print($"     {(Time.GetTicksMsec() - from) / 1000:0} s: {(Battle?.Raised == true ? $"tick {Battle.View.Tick}, clock {Battle.Clock:0.0}, way in {Battle.Opening}, result {Battle.View.Result != null}, stopped {Battle.Paused}" : Battle?.Stage)}"); } GetViewport().Disable3D = false;
        } SpaceCommand.Before = null; Check("the card is there", Battle?.Ended == true); if (Battle?.Ended != true) yield break;
        _until = 1.5; yield return true; GD.Print($"     {Battle.CardSays}"); int i = 0; foreach (bool b in Memory("before the first film")) yield return b; foreach (var leaves in new[] { SpaceFilmCheck.Out.AtTheEnd, SpaceFilmCheck.Out.AtOnce, SpaceFilmCheck.Out.InTheMiddle, SpaceFilmCheck.Out.AtTheEnd })
        {
            foreach (bool b in Seen(leaves, i == 0)) yield return b; if (Battle?.Ended != true) yield break;
            foreach (bool b in Memory($"after film {++i} ({leaves})")) yield return b;
        }
        foreach (bool b in Card("new")) yield return b; _until = 0.5; yield return true; Check("New battle leads to the page", Battle == null && Page != null);
    }

    /// <summary>What a battle has decided in the campaign is decided once, however often it is watched, and only when he goes back to the map. rule: m7-campaign-battles §How the day waits</summary>
    IEnumerable<bool> CampaignFilm()
    {
        var map = ((PraedraViewer.Main)Main).FilmCampaign(); _until = 1; yield return true; int day = map.S.Game.Day, settled = 0; Rules.CampaignOutcome given = null; Check($"the day stops before a battle: {map.PlayBattleText()?.Replace("\n", " / ")}", map.BattleOpen); if (!map.BattleOpen) yield break;
        foreach (bool b in Click("Fight")) yield return b; foreach (bool b in Until(() => Battle != null, 20)) yield return b; foreach (bool b in There()) yield return b; if (Battle?.Raised != true) yield break; var battle = Battle; battle.Settled += (o, _) => { settled++; given = o; }; battle.Host.Mine = new Rules.ComputerAdmiral(battle.Side, Rules.AdmiralGrade.Normal, 7); foreach (bool b in Rush()) yield return b; GetViewport().Disable3D = false; if (!battle.Ended) yield break; _until = 1.5; yield return true;
        var due = battle.Campaign.Outcome(battle.Host.Ended); string file = battle.Written, wrote = System.IO.File.ReadAllText(file); foreach (var leaves in new[] { SpaceFilmCheck.Out.AtTheEnd, SpaceFilmCheck.Out.InTheMiddle, SpaceFilmCheck.Out.AtOnce }) foreach (bool b in Seen(leaves, leaves == SpaceFilmCheck.Out.AtTheEnd)) yield return b;
        Check($"nothing is settled while he watches: day {map.S.Game.Day}, {map.S.Battles.Count} battle waits", settled == 0 && map.S.Game.Day == day && map.S.Battles.Count == 1 && map.BattleOpen); Check("the file of the battle is as it was", System.IO.File.ReadAllText(file) == wrote); if (Battle != battle) yield break;
        PressCard("leave"); foreach (bool b in Until(() => Battle == null, 60)) yield return b; _until = 1; yield return true; Check($"back on the map it is settled, {settled} time", settled == 1 && Battle == null && map.Visible); foreach (bool b in Until(() => map.S.Game.Day == day + 1, 20)) yield return b; Check($"and the day goes on, from {day} to {map.S.Game.Day}", map.S.Game.Day == day + 1); Check("its file is gone", !System.IO.File.Exists(file));
        Check($"what the day took is what the battle decided that was fought: {due.Units.Items.Count(u => u.Loss != null)} of {due.Units.Items.Count} lost", due.Equals(given)); foreach (bool b in Shot("the map after it")) yield return b;
        // a battle he fought himself opens no report: he finds it in the log
        Check("the battle stands in the log", map.ClickLog(m => m.Watch != null)); foreach (bool b in FromTheReport(map, battle.View.Result)) yield return b; Check("and nothing was settled again", settled == 1);
    }

    /// <summary>only=film:report: his Admiral fights the battle, its report opens by itself, and he watches it from there.</summary>
    IEnumerable<bool> ReportFilm()
    {
        var map = ((PraedraViewer.Main)Main).FilmCampaign(); _until = 1; yield return true; int day = map.S.Game.Day; Check("the day stops before a battle", map.BattleOpen); if (!map.BattleOpen) yield break;
        foreach (bool b in Click("Your Admiral")) yield return b; foreach (bool b in Until(() => map.ReportVisible || map.ChaseOpen, 90)) yield return b; Check($"his Admiral has fought it, day {day} to {map.S.Game.Day}", map.S.Game.Day == day + 1); if (map.ChaseOpen) foreach (bool b in Click("Battle report")) yield return b;
        foreach (bool b in FromTheReport(map, null)) yield return b; Check("and the day has not moved", map.S.Game.Day == day + 1);
    }

    /// <summary>From the report it is the same film, only that nothing stands behind it: it ends on a card with one way on. rule: 78-the-campaign-fights 2</summary>
    IEnumerable<bool> FromTheReport(GameScreen map, Rules.SpaceResult result)
    {
        Check("its report is open", map.ReportVisible); foreach (bool b in Shot("the report")) yield return b;
        foreach (bool b in Click("Watch")) yield return b; foreach (bool b in Until(() => Battle?.Raised == true, 240)) yield return b; var film = Battle; Check("the report leads into the same film", film?.Raised == true && film.Filmed != null && film.Watching && film.Campaign == null && film.Host.Keeps == null); if (film?.Raised != true) yield break;
        foreach (bool b in Shot("the battle from its report")) yield return b; GetViewport().Disable3D = true; double until = Time.GetTicksMsec() + 240000; while (!film.Ended && Time.GetTicksMsec() < until) { Key(Godot.Key.Right); _until = 1; yield return true; } GetViewport().Disable3D = false; _until = 1.5; yield return true; if (!film.Ended) { Check("it comes to its end", false); yield break; }
        Check($"it ends the same way, and its card has one way on: {string.Join(", ", film.Card.Buttons)}", (result == null || film.View.Result == result) && film.Card.At("watch") == null && film.Card.Buttons.SequenceEqual(["Back to the map"])); foreach (bool b in Shot("the card of a battle watched from its report")) yield return b;
        PressCard("leave"); foreach (bool b in Until(() => Battle == null, 20)) yield return b; Check("and leads back to the map", Battle == null && map.Visible);
    }
}
