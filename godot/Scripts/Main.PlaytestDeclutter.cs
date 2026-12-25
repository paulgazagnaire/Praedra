using System;
using System.Linq;
using Godot;

namespace PraedraViewer;

/// <summary>
/// Playtest of the map declutter (Paul's "All A", 2026-11-18): only your systems are named, from zoom 3.4, and the others while you point
/// at their sector or a dot of it, or select them; no words on fleets and movers at the opening zoom, short names from 3.4, "Fleet 1 · day
/// 6" on the selected fleet or the glyph under the mouse; Alt names everything; parked fleets sit left of the system; the hover card is one
/// line and waits for the mouse to rest; H, Shift+H and the menu go to the HQs. A fresh Hand game, as Paul plays it.
/// </summary>
public partial class Main
{
    void PlaytestDeclutter(GameScreen gs, string home)
    {
        var s = gs.S; var me = s.Player; var g = gs.G;
        var view = gs.View;
        view.Select(-1); view.SelectedFleet = -1;
        gs.ShotSectorHover("-");   // the mouse on no sector and no dot
        if (!g.TryFindSystem(home, out int homeIdx)) { Expect(false, $"{home} is on the map"); return; }

        // ---- names (pick 1)
        // a nobody's world we have explored, in a sector of more than one system
        string neutral = g.Systems.Where(x => !x.IsOutsideSectors && s.Explored(x.Name) && s.OwnerOf(x.Name) == null
                && g.Systems.Count(y => !y.IsOutsideSectors && y.Sector == x.Sector) > 1)
            .Select(x => x.Name).OrderBy(n => n, StringComparer.Ordinal).FirstOrDefault();
        string unexplored = g.Systems.Select(x => x.Name).Where(n => !s.Explored(n) && s.OwnerOf(n) != me).OrderBy(n => n, StringComparer.Ordinal).FirstOrDefault();
        Expect(neutral != null, "some explored system belongs to nobody");
        if (neutral == null) return;
        var nSys = g.Systems.First(x => x.Name == neutral);
        string sibling = g.Systems.Where(x => !x.IsOutsideSectors && x.Sector == nSys.Sector && x.Name != neutral).Select(x => x.Name).OrderBy(n => n, StringComparer.Ordinal).First();

        view.FocusOn(homeIdx, 2.4f);
        Expect(!gs.NameWanted(home), "at the opening zoom (2.4) no system is named, not even yours");
        view.SetZoom(3.6f);
        Expect(gs.NameWanted(home), "from zoom 3.4 your systems are named");
        Expect(!gs.NameWanted(neutral) && (unexplored == null || !gs.NameWanted(unexplored)), $"but nobody else's ({neutral}, {unexplored})");
        gs.ShotSectorHover(nSys.Sector.Replace(' ', '_'));
        Expect(gs.NameWanted(neutral), $"pointing at {nSys.Sector} names its systems ({neutral})");
        gs.HoverTextFor(sibling);
        Expect(gs.NameWanted(neutral), $"pointing at one of its dots ({sibling}) keeps them named: they used to blink off");
        gs.ShotSectorHover("-");
        Expect(!gs.NameWanted(neutral), "the mouse gone, the name goes");
        if (g.TryFindSystem(neutral, out int nIdx)) view.Select(nIdx);
        Expect(gs.NameWanted(neutral), "a selected system is named");
        view.Select(-1);

        // ---- hold Alt (pick 9)
        view.SetZoom(2.4f);
        gs.HoldAlt(true);
        Expect(gs.AllNamesShown && gs.NameWanted(neutral) && gs.NameWanted(home) && (unexplored == null || gs.NameWanted(unexplored)), "holding Alt names every system");
        gs.HoldAlt(false);
        Expect(!gs.NameWanted(neutral) && !gs.NameWanted(home), "letting go of Alt hides them again");
        gs.HoldAlt(true); gs.LoseFocus();
        Expect(!gs.AllNamesShown, "switching away from the game while holding Alt lets go of it");

        // ---- words on fleets and movers (pick 2), parked fleets left of the system
        var parked = s.Game.State.Fleets.Values.Where(f => f.Side == me && f.At == home).OrderBy(f => f.Id).FirstOrDefault();
        view.FocusOn(homeIdx, 2.4f);
        gs.PlayRefresh();
        Expect(gs.MapWords.Count == 0, "at the opening zoom fleets and movers carry no words: " + string.Join(" | ", gs.MapWords));
        if (parked != null)
        {
            // several fleets in orbit share one marker (Paul 2026-11-22): selected, it names them all; otherwise it says how many
            int together = gs.PlayFleetGroup(parked.Id).Count;
            static bool Names(string w, string name) => w.Split(", ").Any(n => n == name || n.StartsWith(name + " +", StringComparison.Ordinal) || n.StartsWith(name + " ·", StringComparison.Ordinal));
            gs.SelectFleet(parked.Id, false);
            Expect(gs.MapWords.Any(w => Names(w, parked.Name)), $"the selected fleet is named ({parked.Name}): " + string.Join(" | ", gs.MapWords));
            view.SelectedFleet = -1;
            view.SetZoom(3.6f);
            var words = gs.MapWords;
            string shortWords = together > 1 ? $"{together} fleets" : parked.Name;
            Expect(words.Contains(shortWords), $"from zoom 3.4 each fleet marker has its short words ({shortWords}): " + string.Join(" | ", words));
            Expect(words.All(w => !w.Contains(" to ") && !w.Contains("arrives") && !w.Contains("ship(s)")), "short names, no sentences: " + string.Join(" | ", words));
            string overlap = gs.MapWordsProblem();
            Expect(overlap == null, "no word on the map prints over another or past the screen's edge" + (overlap != null ? ": " + overlap : ""));
            if (gs.FleetMarker(parked.Id) is { } p)
            {
                float sealLeft = gs.SystemOnScreen(home).X - gs.ReachLeft(home);
                Expect(p.X + 7f <= sealLeft && Mathf.Abs(p.Y - gs.SystemOnScreen(home).Y) < 1f,
                    $"{parked.Name} parked at {home} sits at 9 o'clock, left of its seal (mark's right side {p.X + 7f:0}, seal from {sealLeft:0}; Paul 2026-12-14)");
                // Paul 2026-12-16: "move the fleet icon and text 4 px to the left": outline edge (8 px right of the centre), margin, then 4 px more
                float air = sealLeft - (p.X + 8f);
                Expect(air >= GalaxyView.SphereMargin + FleetLayer.ParkedExtraGap - 0.5f,
                    $"{parked.Name}'s mark keeps {GalaxyView.SphereMargin + FleetLayer.ParkedExtraGap:0} px from its seal (margin + 4 px, Paul 2026-12-16): {air:0.0}");
            }
            else Expect(false, $"{parked.Name} has a marker on the map");
        }
        else Expect(false, $"a fleet of yours is parked at {home} at the start");

        // ---- the hover card (pick 8)
        view.SetZoom(2.4f);
        string line = gs.HoverTextFor(home);
        Expect(line.StartsWith(home, StringComparison.Ordinal) && !line.Contains('\n') && line.Contains("yours") && line.Contains("troops"),
            "the hover card is one line: " + line);
        Expect(!gs.HoverCardShown, "it waits for the mouse to rest on the dot");
        gs.RestHover(0.5);
        Expect(gs.HoverCardShown, "and shows after a short rest");
        gs.ShotSectorHover("-");
        Expect(!gs.HoverCardShown, "it goes when the mouse leaves the dot");
        // the map jumps to where the news is while the mouse stands still: the card of the system it pointed at does not stay beside another one (QA-211)
        view.Centre(view.Galaxy.TryFindSystem(home, out int hi) ? hi : 0);
        view._GuiInput(new InputEventMouseMotion { Position = gs.SystemOnScreen(home) }); gs.RestHover(0.5);
        Expect(gs.HoverCardShown && gs.HoverWords.StartsWith(home, StringComparison.Ordinal), "a real mouse on the dot shows it too: " + gs.HoverWords);
        view.Centre(Enumerable.Range(0, view.Galaxy.Systems.Count).MaxBy(i => gs.SystemOnScreen(view.Galaxy.Systems[i].Name).DistanceTo(gs.SystemOnScreen(home))));
        Expect(!gs.HoverWords.StartsWith(home, StringComparison.Ordinal), $"the map has jumped away under a still mouse, and the card of {home} is gone: \"{gs.HoverWords}\"");
        view.Notification((int)Control.NotificationMouseExit);

        // ---- the HQ buttons are gone (pick 10): H and the menu
        Expect(!gs.ButtonTexts().Any(b => b.Contains("HQ")), "no HQ button on the screen: " + string.Join(", ", gs.ButtonTexts().Where(b => b.Contains("HQ"))));
        // ---- the map is not an endless canvas (Paul 2026-11-19): the farthest zoomed-out view is all you can reach
        view.SetZoom(0.01f); view.PanPixels(new Vector2(99999, -99999));
        Expect(view.MaxView.GetCenter().DistanceTo(view.ViewCenter) < 0.01f, "fully zoomed out, the map cannot be dragged off the galaxy");
        view.SetZoom(4f); view.PanPixels(new Vector2(99999, 99999));
        var far = view.ScreenToWorld(view.Size); var max = view.MaxView;
        Expect(far.X <= max.End.X + 0.01f && far.Y <= max.End.Y + 0.01f, $"zoomed in, a long drag stops at the edge of the farthest view ({far} inside {max.End})");
        view.PanPixels(new Vector2(-99999, -99999));
        var near = view.ScreenToWorld(Vector2.Zero);
        Expect(near.X >= max.Position.X - 0.01f && near.Y >= max.Position.Y - 0.01f, $"and the same the other way ({near} inside {max.Position})");
        view.PanPixels(new Vector2(4000, 0)); view.Select(-1);
        gs.PressKey(Key.H);
        Expect(view.Selected == homeIdx, $"H centres the map on your HQ and selects it ({home})");
        gs.PressKey(Key.Escape); view.Select(-1);
        Expect(gs.ClickViaMenu("Go to your HQ") && view.Selected == homeIdx, "the menu's Go to your HQ does the same");
        gs.PressKey(Key.Escape); view.Select(-1);
        view.FocusOn(homeIdx, 2.4f);
        gs.PlayRefresh();
    }
}
