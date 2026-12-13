using System;
using System.Linq;
using Godot;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

// Influence zones on the map (Paul 2026-12-04, look B Pixel; rule: m6-influence-zones §Z8): with the switch on, sectors leave the map and
// the UI, worlds sit at their real positions, and the enemy's zone comes only from the player's pictures.
public partial class Main
{
    void PlaytestZones()
    {
        GD.Print("=== PLAYTEST zones (Hand) ===");
        // QA-145: a game started from the screens with no --zones flag takes the core default (on since #515), not a screen-side false
        GameBoot.InfluenceZonesOn = null;
        var plain = GameBoot.SettingsFor(Praedra.Core.Battle.BattleRuleset.New);
        Expect(plain.InfluenceZones == new Praedra.Core.Setup.GameSettings().InfluenceZones && plain.InfluenceZones,
            "a new game from the start screen has influence zones on, the core default");
        GameBoot.InfluenceZonesOn = true;
        ShowMenu();
        Expect(UiTest.Click(_screen, "Hand") && UiTest.Click(_screen, "New Game"), "a new Hand game with influence zones");
        var gs = Gs;
        if (gs == null) return;
        var s = gs.S; var me = s.Player; var foe = me == Side.Hand ? Side.Collective : Side.Hand;
        if (gs.HowToVisible) gs.Click("Got it");
        Expect(s.Host.Settings.InfluenceZones, "the switch reached the core");
        gs.PlayRefresh();
        var view = gs.View;
        var g = gs.G;

        // fog: the zones are worked out from what your side knows; an enemy world you never explored projects nothing
        var known = gs.KnownZoneMap;
        var sources = gs.KnownZoneSources;
        Expect(sources.Count > 0 && sources.Any(z => z.Side == me), $"your loyal worlds project zones ({sources.Count(z => z.Side == me)})");
        var foeSources = sources.Where(z => z.Side == foe).Select(z => g.Systems[z.System].Name).ToList();
        Expect(foeSources.All(n => s.Explored(n) && s.Picture(n)?.Owner?.Value.Owner == foe),
            "every enemy zone comes from a world your picture shows the enemy holding: " + string.Join(", ", foeSources));
        var hidden = g.Systems.Select(x => x.Name).Where(n => s.OwnerOf(n) == foe && !s.Explored(n)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        var truth = s.Host.Influence.Map();
        var hiddenProjecting = hidden.Where(n => g.TryFindSystem(n, out int i) && truth.Radius[i] > 0).ToList();
        Expect(hiddenProjecting.Count > 0, $"the start has enemy worlds that project but that you never explored ({hiddenProjecting.Count})");
        Expect(hiddenProjecting.All(n => g.TryFindSystem(n, out int i) && known.Radius[i] == 0 && !sources.Any(z => z.System == i)),
            "none of them gives the enemy a zone on your map: " + string.Join(", ", hiddenProjecting.Take(5)));
        view.RefreshZones();
        Expect(view.ZoneSourcesDrawn == sources.Count, $"the map draws the zones of those worlds ({view.ZoneSourcesDrawn} of {sources.Count})");

        // worlds at their real map positions (the sector pull is off), so a zone's circle means what the rule means
        var off = g.Systems.Where(x => view.ScreenToWorld(view.SystemScreen(x.Index)).DistanceTo(new Vector2(x.MapX, x.MapY)) > 0.01f).Select(x => x.Name).ToList();
        Expect(off.Count == 0, "every world is drawn at its own map_x / map_y: " + string.Join(", ", off.Take(5)));

        // no sectors on the map or in the UI; they stay in the data and the lore
        var home = s.MyHqSystem ?? GameBoot.HandCapital;
        Expect(g.TryFindSystem(home, out int hi) && view.SectorAt(view.SystemScreen(hi)) == -1, "pointing at the map finds no sector");
        gs.PressKey(Key.S);
        Expect(!gs.SectorViewOpen, "S opens no sector window");
        Expect(gs.Click("Menu") && gs.MenuVisible && !gs.Has("Sector") && gs.Has("Fleets"), "the menu has no Sector line");
        gs.PressKey(Key.Escape);
        gs.SelectSystem(home); gs.PlayRefresh();
        string panel = gs.PanelText();
        string sector = g.Systems[hi].Sector;
        // the small capitals over the name are upper case; the name keeps its own case
        Expect(panel.Contains("YOUR ZONE", StringComparison.Ordinal) && (string.IsNullOrEmpty(sector) || !panel.Contains(sector.ToUpperInvariant(), StringComparison.Ordinal)),
            $"the head over {home} says your zone, not its sector ({sector}): " + panel.Replace("\n", " / "));
        gs.View.Select(-1);

        // pointing at a world names that world only: its old sector mates stay unnamed (Paul 2026-12-13, they peeked out behind the hover card)
        view.FocusOn(hi, 2.4f);
        var mates = g.Systems.Where(x => !string.IsNullOrEmpty(sector) && !x.IsOutsideSectors && x.Sector == sector && x.Index != hi)
            .Select(x => x.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
        gs.HoverTextFor(home);
        Expect(gs.NameWanted(home), $"pointing at {home} names it");
        Expect(mates.Count > 0 && mates.All(n => !gs.NameWanted(n)),
            $"but none of its old sector mates ({string.Join(", ", mates)}): " + string.Join(", ", mates.Where(gs.NameWanted)));
        gs.ShotSectorHover("-");
        GameBoot.InfluenceZonesOn = null;
    }
}
