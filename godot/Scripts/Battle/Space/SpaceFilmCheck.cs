using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// "Watch it again" with a real click and real keys, for whichever check has a card after a battle in front of it (69-the-big-night board, order 133): into the film, out of it in its first second, in the middle or at its end, and then the same card stands there,
/// nothing has been decided or written meanwhile, and the battle that was shown had the same end as the one that was fought.
/// </summary>
static class SpaceFilmCheck
{
    public enum Out { AtOnce, InTheMiddle, AtTheEnd }
    const double Loads = 240, Works = 240; // seconds: a machine without a graphics chip needs that long at the most

    static IEnumerable<bool> Until(Func<bool> there, double most) { double from = Time.GetTicksMsec(); while (!there() && Time.GetTicksMsec() - from < most * 1000) yield return true; }
    static IEnumerable<bool> For(double seconds) => Until(() => false, seconds);
    static void Key(Key key) { foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down }); }
    static string State(Rules.SpaceBattle b) => string.Join(" ", b.Ships.Select(s => $"{s.Class.Name}:{s.Fate}:{s.Hull}"));
    /// <summary>What every battle on this machine has written down.</summary>
    static string[] Files => new[] { SpaceRecords.Folder, SpaceRecords.Campaign }.Where(System.IO.Directory.Exists).SelectMany(f => System.IO.Directory.GetFiles(f)).ToArray();

    /// <summary>battle: the screen that is seen; press: a click on this button of its card; shot: keeps a picture, null: none.</summary>
    public static IEnumerable<bool> Once(Func<SpaceCommand> battle, Action<string> press, Action<string, bool> check, Out leaves, Func<string, IEnumerable<bool>> shot = null)
    {
        var first = battle(); if (first?.Ended != true) { check("a card stands there to watch it again from", false); yield break; }
        var card = first.Card; string says = card.Says, buttons = string.Join(", ", card.Buttons); var fought = first.Host.Ended; var ended = first.Watchable; var files = Files; check($"\"watch\" is on the card: {buttons}", card.At("watch") != null); if (card.At("watch") == null || ended == null) yield break;
        press("watch"); foreach (bool b in Until(() => battle() is { } now && now != first, 10)) yield return b; var film = battle(); check("the click leads into it", film != null && film != first && film.Filmed != null); if (film == null || film == first) yield break;
        if (leaves == Out.AtOnce) { foreach (bool b in For(0.3)) yield return b; check("it is still being made ready", !film.Raised); Key(Godot.Key.Escape); }
        else
        {
            foreach (bool b in Until(() => film.Raised, Loads)) yield return b; check("the film is there", film.Raised); if (!film.Raised) yield break; check("nobody can order anything, and both fleets are led by the past", film.Watching && film.Campaign == null && film.Host.Mine == null && film.Host.Keeps == null);
            var again = film.Film; var heard = film.Sounds.Heard = new(); check("everybody is in sight", film.View.Ships.Length == ended.Ships.Count); foreach (bool b in Until(() => film.View.Tick > 5, 60)) yield return b; int at = film.View.Tick; check($"it runs, tick {at}", at > 5); if (shot != null) foreach (bool b in shot("the film")) yield return b;
            Key(Godot.Key.Space); foreach (bool b in Until(() => film.Paused, 10)) yield return b; foreach (bool b in For(0.5)) yield return b; at = film.View.Tick; foreach (bool b in For(1)) yield return b; check($"Space stops it at tick {at}", film.Paused && film.View.Tick == at); Key(Godot.Key.Space); foreach (bool b in Until(() => film.View.Tick > at, 20)) yield return b; check("and goes on", film.View.Tick > at);
            at = film.View.Tick; Key(Godot.Key.Right); foreach (bool b in Until(() => film.View.Tick > at + 30 || battle() == first, 20)) yield return b; check($"the right arrow jumps from tick {at} to {film.View.Tick}", film.View.Tick > at + 20 || battle() == first); if (shot != null && battle() == film) { foreach (bool b in For(1)) yield return b; foreach (bool b in shot("the next big moment")) yield return b; }
            if (battle() == film) { Key(Godot.Key.N); foreach (bool b in For(1)) yield return b; check("N takes away the names, the rings, the edge and what is said", film.Nameless); if (shot != null) foreach (bool b in shot("the film without names")) yield return b; Key(Godot.Key.N); foreach (bool b in For(1)) yield return b; check("and brings them back", !film.Nameless); }
            if (leaves == Out.InTheMiddle) { for (int i = 0; i < 3; i++) Key(Godot.Key.Escape); /* whoever waits presses it again */ yield return true; yield return true; check("Escape makes it dark at once", battle() == first || film.Dark); Key(Godot.Key.Escape); }
            else
            {
                int jumps = 1; double until = Time.GetTicksMsec() + Works * 1000; while (battle() == film && film.View.Result == null && Time.GetTicksMsec() < until) { Key(Godot.Key.Right); jumps++; foreach (bool b in For(1)) yield return b; } check($"{jumps} jumps lead to its end, tick {film.View.Tick}", film.View.Result != null && film.View.Tick == ended.Tick);
                if (battle() == film) { var shown = film.View.Ships.Where(s => ended.Ships[s.Id].Fate == Rules.ShipFate.OnField).ToArray(); check("the picture ends with the same hulls too", shown.All(s => s.Hull == ended.Ships[s.Id].Hull)); }
                check($"it is heard, {heard.Count(h => h.How == "plays")} sounds, and none of what a jump leaves out", heard.Any(h => h.How == "plays") && heard.All(h => h.How == "dropped" || h.Now - h.At < 0.5f));
                check($"all of it was fought again: {again.Ticks} ticks", again.All); if (again.All) { check($"it is the same battle to the millimetre{(again.PartsAt is int p ? $", but for tick {p}" : "")}", again.PartsAt == null); check($"the same ships with the same hulls: {State(again.Fought)}", State(again.Fought) == State(ended) && again.Fought.Result == ended.Result); }
            }
        }
        double asked = Time.GetTicksMsec(); foreach (bool b in Until(() => battle() == first, 60)) { if (leaves == Out.AtTheEnd && film.Dark && battle() == film) asked = Time.GetTicksMsec(); yield return b; } Key(Godot.Key.Escape); yield return true; yield return true; Godot.GD.Print($"     the card stands there again after {(Time.GetTicksMsec() - asked) / 1000:0.0} s"); foreach (bool b in For(1.5)) yield return b; check("back at the card", battle() == first && first.Ended && first.Card == card && card.At("watch") != null); check("and no Escape too many has opened anything", !first.Reading); if (battle() != first) yield break;
        check("it says the same and offers the same", card.Says == says && string.Join(", ", card.Buttons) == buttons); check("the battle that was fought is the same one", first.Host.Ended == fought); var more = Files.Except(files).Where(f => f != first.Host.Keeps) /* a battle that came whole out of a record writes itself down when it is left */.ToArray(); check($"the film has written no file{string.Concat(more.Select(f => " but " + f))}", more.Length == 0); if (shot != null) foreach (bool b in shot("the card again")) yield return b;
    }
}
