using System;
using System.Linq;
using Godot;
using Praedra.Core.Construction;
using Praedra.Core.Economy;

namespace PraedraViewer;

/// <summary>
/// Playtest of your planet's Infrastructure window, built from Paul's Paper design (2026-11-18) and his answers (2026-11-19): two columns
/// wide; the yard cells are the Build tabs (ships and fighters under the shipyards); the arrows show the mines, refineries and defences;
/// a card orders, its yard says so, and the yard's right-click menu cancels; "Building:" with the name on hover; the links to the Ground
/// and Fleet windows; folding. Every click is a real button's Pressed signal; menus run the line a right-click would show.
/// </summary>
public partial class Main
{
    void PlaytestInfra(GameScreen gs, string near)
    {
        var s = gs.S;
        var eco = s.Host.Economy;
        bool HasAt(string at, YardFamily f) => eco.Objects.Any(o => o.Category == ObjectCategory.Facility && o.Completed && o.System == at
            && FacilityKinds.TryParse(o.Class, out var k) && FacilityKinds.IsYard(k) && Yards.FamilyOf(k) == f);
        // the system you hold with a construction yard, a yard at work and the most kinds of yard, so that the cards, the orders
        // and "Building:" get checked; the windows test's own system wins a tie
        var yardFamilies = new[] { YardFamily.Construction, YardFamily.Shipyard, YardFamily.Training };
        bool AtWork(string at) => yardFamilies.Any(f => s.Host.Construction.ProjectAt(at, f) is { Units.Count: > 0 });
        string sys = s.Data.Galaxy.Systems.Select(x => x.Name).Where(n => s.OwnerOf(n) == s.Player && !s.IsDestroyed(n))
            .OrderByDescending(n => (HasAt(n, YardFamily.Construction) ? 10 : 0) + (AtWork(n) ? 5 : 0) + yardFamilies.Count(f => HasAt(n, f)))
            .ThenBy(n => n == near ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal).FirstOrDefault();
        Expect(sys != null, "you hold a system");
        if (sys == null) return;
        string key = $"Infra {sys}";
        gs.OpenMgmt(GameScreen.MgKind.Infra, sys); gs.PlayRefresh();
        ObjectCategory? Cat(string cls) => eco.Costs.TryGet(cls, out var r) ? r.Category : null;
        string Cards() => gs.InfraState(sys) is { } st ? string.Join(", ", st.Cards.Select(c => c.Name)) : "(no window)";
        bool Has(YardFamily f) => HasAt(sys, f);
        string CellOf(YardFamily f) => f == YardFamily.Construction ? "Construction" : f == YardFamily.Shipyard ? "Shipyard" : "Training";
        // with no yard of the kind, no card and a line that says so; with one, cards of the right kind only
        void Tab(string cell, YardFamily fam, string words, Func<ObjectCategory?, bool> right, string none)
        {
            bool clicked = gs.Click($"Yard {sys} {cell}");
            var st = gs.InfraState(sys);
            if (Has(fam)) Expect(clicked && st?.Cell == cell && st.Value.Cards.Count > 0 && st.Value.Cards.All(c => right(Cat(c.Name))), $"{words}: " + Cards());
            // a construction yard builds itself where there is none (Paul 2026-11-20): then that card, and with no yard of yours in reach, only it
            else if (fam == YardFamily.Construction && s.Host.Construction.CanFoundYardAt(sys))
                Expect(clicked && st?.Cell == cell && st.Value.Cards.Any(c => c.Name == "Construction Yard") && st.Value.Cards.All(c => right(Cat(c.Name))),
                    $"{words}: with none here, a Construction Yard that builds itself: " + Cards());
            else Expect(clicked && st?.Cell == cell && st.Value.Cards.Count == 0 && gs.MgText(key).Contains(none), $"{words}: none, and the window says why ({sys} has no such yard)");
        }

        // two columns (Paul's frame of 2026-12-15) with Sibyl's panel shut
        if (gs.DrawerShown) { gs.PlayCloseDrawer(); gs.PlayRefresh(); }
        var st0 = gs.InfraState(sys);
        Expect(st0 is { Width: 934 } && st0.Value.Want <= st0.Value.Width + 0.5f,
            $"your planet's Infrastructure window ({sys}) is 934 wide (two columns) and nothing in it asks for more ({st0?.Want:0} wanted in {st0?.Width:0})");
        // beside Sibyl's open panel: since the panel is one column wide (Paul 2026-12-20) two columns fit left of it, so a window there keeps its
        // width and its place; one that stood over the panel's column narrows to what is left, clear of the panel, on both pages of the strip,
        // and takes its two columns and its place again when the panel shuts (Ponytail on #627 and #628)
        var home = gs.MgRect(key).Value.Position;
        bool fitsBeside = home.X + 934 <= gs.DrawerLeft + 4;
        gs.ShotOpenSection("Needs"); gs.PlayRefresh();
        for (int page = 0; page < 2; page++)
        {
            if (page == 1) { gs.Click($"Strip next {sys}"); gs.PlayRefresh(); }
            var r = gs.MgRect(key).Value;
            var sb = gs.InfraState(sys);
            Expect(gs.DrawerShown && r.Position.X >= 16 && r.End.X <= gs.DrawerLeft + 4 && sb is { } sw && sw.Page == page && sw.Want <= sw.Width + 0.5f
                    && (fitsBeside ? sw.Width == 934 && r.Position == home : sw.Width < 934),
                $"beside Sibyl's open panel, page {page}: the Infrastructure window stands {r.Position.X:0} to {r.End.X:0} (the panel from {gs.DrawerLeft:0}), {sb?.Want:0} wanted in {sb?.Width:0}");
        }
        gs.Click($"Strip back {sys}");
        gs.PlayCloseDrawer(); gs.PlayRefresh();
        Expect(gs.InfraState(sys) is { Width: 934 } && gs.MgRect(key).Value.Position == home,
            $"the panel shut, it is two columns again where it stood ({gs.InfraState(sys)?.Width:0} at {gs.MgRect(key)?.Position.X:0}, was {home.X:0})");
        string text = gs.MgText(key);
        Expect(text.Contains($"{sys.ToUpperInvariant()}: INFRASTRUCTURE") && new[] { "System energy", "Raw material", "Construction yards", "Orbital shipyards", "Training facilities", "Buildings", "Build", "How many" }.All(x => text.Contains(x, StringComparison.OrdinalIgnoreCase)),
            "it has the design's parts: " + text.Replace("\n", " / "));

        // the yard cells are the Build tabs
        Tab("Construction", YardFamily.Construction, "Construction yards: the facilities to build", c => c == ObjectCategory.Facility, "This planet has no construction yard");
        Tab("Shipyard", YardFamily.Shipyard, "Orbital shipyards: ships and fighters", c => c is ObjectCategory.CapitalShip or ObjectCategory.Fighter, "This planet has no shipyard");
        if (Has(YardFamily.Shipyard)) Expect(gs.InfraState(sys)?.Cards.Any(c => Cat(c.Name) == ObjectCategory.Fighter) == true, "the shipyards' cards include the fighters: " + Cards());
        Tab("Training", YardFamily.Training, "Training facilities: troops", c => c is ObjectCategory.Regiment or ObjectCategory.SpecialForce, "This planet has no training facility");

        // the arrows (Paul 2026-11-19, 4B): the mines, refineries and defences, then back to the yard last opened
        Expect(gs.Click($"Strip next {sys}"), "› shows the other cells");
        text = gs.MgText(key);
        Expect(gs.InfraState(sys) is { Page: 1, Cell: "Mines" } m && (Has(YardFamily.Construction) ? m.Cards.Count > 0 : m.Cards.Count == 0) && m.Cards.All(c => c.Name == "Mine")
            && text.Contains("Refineries") && text.Contains("Defences") && !text.Contains("Orbital shipyards"),
            $"the mines, refineries and defences, Mines open, with only the Mine to build{(Has(YardFamily.Construction) ? "" : " (none: no construction yard)")}: " + Cards());
        Expect(!gs.Enabled($"Strip next {sys}") && gs.Click($"Strip back {sys}") && gs.InfraState(sys) is { Page: 0, Cell: "Training" }, "‹ goes back to the yards, on the one last opened");

        // a card orders "How many"; the yard says so; its right-click menu takes the order back (the first yard with a card you can order)
        string usable = null, yardCell = null;
        YardFamily usableFam = YardFamily.Construction;
        foreach (var fam in yardFamilies.Where(Has))
        {
            gs.Click($"Yard {sys} {CellOf(fam)}");
            usable = gs.InfraState(sys)?.Cards.FirstOrDefault(c => c.Usable).Name;
            if (usable != null) { usableFam = fam; yardCell = $"Yard {sys} {CellOf(fam)}"; break; }
        }
        if (usable != null)
        {
            int q = s.QueuedOrders;
            Expect(gs.Click($"Build {usable}") && s.QueuedOrders == q + 1, $"a click on {usable}'s card orders it");
            gs.MgText(key);
            bool busy = s.Host.Construction.ProjectAt(sys, usableFam) is { Units.Count: > 0 };
            var words = gs.CellWords(yardCell);
            Expect(busy ? words.Normal == "Building:" && words.Hover != null : words.Normal == "Ordered:" && words.Hover == usable, $"the {CellOf(usableFam)} cell says so: {words}");
            if (!busy)
            {
                // a second order of the same class reads "X x2", never "X, X" (Paul 2026-11-29: "Gleaner xN instead of repeating the unit name")
                Expect(gs.Click($"Build {usable}") && s.QueuedOrders == q + 2, $"a second click orders another {usable}");
                gs.MgText(key);
                var twice = gs.CellWords(yardCell);
                Expect(twice.Hover == $"{usable} x2", $"two orders of {usable} read \"{usable} x2\": {twice}");
                Expect(gs.RunMenu(yardCell, "Cancel: ") && s.QueuedOrders == q + 1, "Cancel takes one back");
                gs.MgText(key);
            }
            var menu = gs.MenuOf(yardCell);
            Expect(menu.Any(x => x.StartsWith("Cancel: ", StringComparison.Ordinal)), "its right-click menu can cancel the order: " + string.Join(" | ", menu));
            Expect(gs.RunMenu(yardCell, "Cancel: ") && s.QueuedOrders == q, "and Cancel takes it back");
        }
        else GD.Print($"  (no card can be ordered at {sys} now: the order from a card is not checked)");

        // Destination (Paul 2026-12-20): as a mission's target, pick on the map the system of yours a yard builds for; a card then orders
        // with that destination, and "Here" keeps the builds at home again
        if (usable != null)
        {
            string fam = usableFam.ToString();
            string to = s.Data.Galaxy.Systems.Select(x => x.Name).Where(n => n != sys && s.OwnerOf(n) == s.Player && !s.IsDestroyed(n))
                .OrderBy(n => n, StringComparer.Ordinal)
                .FirstOrDefault(n => s.Host.Construction.CheckBuildDestination(s.Player, sys, usable, n, out _) == null);
            gs.Click(yardCell);
            Expect(gs.MgText(key).Contains($"Built here, kept at {sys}."), $"the {CellOf(usableFam)} tab says its builds stay at {sys}");
            Expect(gs.Click($"Destination {sys} {fam}") && gs.PickingDestination, "Destination starts a pick on the map");
            Expect(gs.OrderBarOverWindows && gs.OrderBarText.StartsWith("Destination for", StringComparison.Ordinal),
                "the pick's order bar shows over the windows (Paul 2026-12-20: it hid under the Infrastructure window): " + gs.OrderBarText);
            if (to == null) { gs.Click($"Destination {sys} {fam}"); GD.Print($"  (no other system of yours takes {usable} from {sys}: a sent order is not checked)"); }
            else
            {
                gs.PlayPickDestination(to);
                gs.MgText(key);
                Expect(!gs.PickingDestination && gs.MgText(key).Contains($"Sent to {to}"), $"a click on {to} sets it: " + gs.MgText(key).Replace("\n", " / "));
                // a save keeps it, inside the save file (Paul 2026-12-20): written, read back and loaded as a game
                string tmp = GameBoot.SaveSlot.Replace(".json", "-dest.json");
                GameBoot.WriteSave(tmp, gs.SaveText(), s.Player, s.Level, s.Game.Day);
                var read = GameBoot.ReadSave(tmp);
                string notes = read == null ? "" : Praedra.Core.Setup.GameHost.Load(read.Value.json, null, s.Data).ScreenNotes;
                gs.RestoreScreen(""); gs.PlayRefresh();
                Expect(gs.MgText(key).Contains($"Built here, kept at {sys}."), "with nothing read back, the builds stay here");
                gs.RestoreScreen(notes); gs.PlayRefresh();
                Expect(gs.MgText(key).Contains($"Sent to {to}"), $"a game loaded from the save keeps the destination {to}: " + notes.Replace("\t", " "));
                Forget(tmp); Forget(tmp + ".meta");
                int q = s.QueuedOrders;
                Expect(gs.Click($"Build {usable}") && s.QueuedOrders == q + 1
                    && s.Game.Queue.OfType<Praedra.Core.Clock.BuildOrder>().Any(o => o.Side == s.Player && o.System == sys && o.Class == usable && o.Destination == to),
                    $"a click on {usable}'s card orders it for {to}");
                gs.MgText(key);
                Expect(gs.RunMenu(yardCell, "Cancel: ") && s.QueuedOrders == q, "Cancel takes it back");
                gs.MgText(key);
                Expect(gs.Click($"Destination here {sys} {fam}") && gs.MgText(key).Contains($"Built here, kept at {sys}."), "Here keeps the builds at home again");
            }
            Expect(!gs.PickingDestination, "no pick is left running");
        }

        // a yard at work says "Building:" and, on hover, what (Paul 2026-11-19); right-click offers to stop it
        gs.MgText(key);
        if (!AtWork(sys)) GD.Print($"  (no yard at work at {sys} now: \"Building:\" is not checked)");
        foreach (var fam in yardFamilies)
        {
            if (s.Host.Construction.ProjectAt(sys, fam) is not { Units.Count: > 0 } p) continue;
            string cell = $"Yard {sys} {CellOf(fam)}";
            var words = gs.CellWords(cell);
            Expect(words.Normal == "Building:" && words.Hover == eco.Find(p.Units[0])?.Class, $"the {fam} cell says \"Building:\", and {eco.Find(p.Units[0])?.Class} on hover: {words}");
            Expect(gs.MenuOf(cell).Contains("Stop building..."), $"the {fam} cell's right-click menu can stop its work");
        }

        // a building: right-click to scrap
        var b = eco.Objects.Where(o => o.Category == ObjectCategory.Facility && o.System == sys && o.Completed).OrderBy(o => o.Id).FirstOrDefault();
        if (b != null)
        {
            var tab = FacilityKinds.TryParse(b.Class, out var k) ? k switch
            {
                FacilityKind.Mine => "Mines", FacilityKind.Refinery => "Refineries",
                _ when FacilityKinds.IsYard(k) => Yards.FamilyOf(k) switch { YardFamily.Shipyard => "Shipyard", YardFamily.Training => "Training", _ => "Construction" },
                _ => "Defences",
            } : "Defences";
            gs.ShotWindow("infra", $"{sys}:{tab}"); gs.MgText(key);
            Expect(gs.MenuOf($"Building {b.Class} {b.Id}").Contains("Scrap this one..."), $"under {tab}, the {b.Class} tile offers to scrap it");
            gs.Click($"Yard {sys} Construction");
            if (gs.InfraState(sys) is { Page: 1 }) gs.Click($"Strip back {sys}");
        }

        // the way to the Ground window and the fleet
        Expect(gs.Click($"Ground and military at {sys}") && gs.MgmtKeys.Contains($"Ground {sys}"), "Ground and military opens the Ground window");
        var fleets = s.Game.State.Fleets.Values.Where(f => f.Side == s.Player && f.At == sys && f.Transit == null).OrderBy(f => f.Id).ToList();
        if (fleets.Count == 0) Expect(!gs.Enabled($"Fleet at {sys}"), "Fleet is greyed out with no fleet of yours in orbit");
        else Expect(gs.Click($"Fleet at {sys}") && (fleets.Count == 1 ? gs.MgmtKeys.Contains($"Fleet {fleets[0].Id}") : gs.MgmtKeys.Contains($"Ground {sys}")),
            $"Fleet opens {(fleets.Count == 1 ? fleets[0].Name + "'s window" : "the list of the " + fleets.Count + " fleets")}");

        // – folds it to its name
        Expect(gs.Click($"Fold {key}") && !gs.MgText(key).Contains("System energy") && gs.MgText(key).Contains("INFRASTRUCTURE"), "– folds it to its name");
        Expect(gs.Click($"Fold {key}") && gs.MgText(key).Contains("System energy"), "+ unfolds it");
        while (gs.MgmtCount > 0) gs.PressKey(Key.Escape);

        // a planet with no construction yard (Paul 2026-11-19: "we're missing a way to build infrastructure for other systems"): its window
        // offers the facilities anyway, built by your nearest construction yard and sent there
        var cons = s.Host.Construction;
        string bare = s.Data.Galaxy.Systems.Select(x => x.Name).Where(n => s.OwnerOf(n) == s.Player && !s.IsDestroyed(n) && !HasAt(n, YardFamily.Construction) && eco.FreeEnergy(n) > 0)
            .OrderBy(n => n, StringComparer.Ordinal).FirstOrDefault();
        Expect(bare != null, "you hold a planet with no construction yard and a free slot");
        if (bare == null) return;
        // a construction yard to build for it: the Hand starts with one, at Charter, and 400 AI days may have bombed it away (seen with the
        // big Hand start, day 80): then plant one on another planet of yours with room (test only, as the windows test plants a Training facility)
        if (!s.Data.Galaxy.Systems.Any(x => s.OwnerOf(x.Name) == s.Player && HasAt(x.Name, YardFamily.Construction))
            && s.Data.Galaxy.Systems.Select(x => x.Name).Where(n => n != bare && s.OwnerOf(n) == s.Player && !s.IsDestroyed(n) && eco.FreeEnergy(n) > 0)
                   .OrderBy(n => n, StringComparer.Ordinal).FirstOrDefault() is string yardAt)
        {
            GD.Print($"  no construction yard of yours is left: planted one at {yardAt} (test only)");
            // the screens read yards once a day; a played day can scrap the new yard again (a side over upkeep scraps construction yards first,
            // seen 2026-11-25 when the trainer pairs moved this game), so the screen forgets its yard list instead
            eco.AddFacility(yardAt, FacilityKind.ConstructionYard); gs.ForgetYards();
        }
        string bkey = $"Infra {bare}";
        gs.OpenMgmt(GameScreen.MgKind.Infra, bare); gs.PlayRefresh();
        gs.Click($"Yard {bare} Construction");
        string bt = gs.MgText(bkey);
        var bst = gs.InfraState(bare);
        string card = bst?.Cards.FirstOrDefault(c => c.Usable && c.Name != "Construction Yard").Name;   // the yard itself builds itself here (checked below)
        Expect(bt.Contains("No construction yard here. Built at") && card != null, $"{bare} has no construction yard, yet its window offers facilities built elsewhere and sent there: {string.Join(", ", bst?.Cards.Select(c => c.Name) ?? Enumerable.Empty<string>())}");
        if (card == null) { while (gs.MgmtCount > 0) gs.PressKey(Key.Escape); return; }
        // the yards that can build for it, soonest first; the soonest is picked, and a click picks another (Paul 2026-11-19: "Let me pick")
        if (gs.InfraSuppliers(bare).Yards.Count < 2)
        {
            // a second yard to pick from (test only, as the windows test plants a Training facility)
            string other = s.Data.Galaxy.Systems.Select(x => x.Name).Where(n => n != bare && s.OwnerOf(n) == s.Player && !s.IsDestroyed(n) && !HasAt(n, YardFamily.Construction) && eco.FreeEnergy(n) > 0)
                .OrderBy(n => n, StringComparer.Ordinal).FirstOrDefault();
            GD.Print($"  a second construction yard for the pick: {other ?? "(no room)"}");
            if (other != null) { eco.AddFacility(other, FacilityKind.ConstructionYard); gs.PlayDay(); gs.MgText(bkey); }   // the screens read yards once a day
        }
        var (supply, picked) = gs.InfraSuppliers(bare);
        Expect(supply.Count > 0 && picked == supply[0] && gs.Has($"Built at {picked} for {bare}"), $"the window lists the yards that can build for {bare}, the soonest picked: {string.Join(", ", supply)}");
        string want = supply.Count > 1 ? supply[1] : picked;
        if (supply.Count > 1)
        {
            Expect(gs.Click($"Built at {want} for {bare}"), $"click {want} to build there instead");
            gs.MgText(bkey);
            Expect(gs.InfraSuppliers(bare).Picked == want, $"{want} is now the yard that builds for {bare}");
        }
        int q0 = s.QueuedOrders;
        Expect(gs.Click($"Build {card}") && s.QueuedOrders == q0 + 1, $"a click on {card} orders it for {bare}");
        gs.PlayDay();
        bool Bound(Praedra.Core.Construction.Project p) => p != null && (p.Destination == bare || (p.Next?.Any(x => x.Destination == bare) ?? false));
        var yards = s.Data.Galaxy.Systems.Select(x => x.Name).Where(n => HasAt(n, YardFamily.Construction)).ToList();
        string by = yards.FirstOrDefault(n => Bound(cons.ProjectAt(n, YardFamily.Construction)));
        Expect(by == want, $"the core took it: the construction yard at {by ?? "(none)"} builds {card} for {bare} (picked: {want})");

        // a construction yard needs no construction yard (Paul 2026-11-20): its card on the bare planet orders one that builds itself there
        gs.MgText(bkey);
        var yc = gs.InfraState(bare)?.Cards.FirstOrDefault(c => c.Name == "Construction Yard");
        // after the AI days the Hand may be over its upkeep room: the card is then shown but greyed out ("no upkeep room"), and not ordered
        bool room = eco.Free(s.Player) >= (eco.Costs.TryGet("Construction Yard", out var cyRow) ? cyRow.Maintenance : 0);
        Expect(yc != null && yc.Value.Usable == room && cons.CanFoundYardAt(bare), $"{bare}'s window offers a Construction Yard that builds itself there{(room ? "" : ", greyed out with no upkeep room")}: "
            + string.Join(", ", gs.InfraState(bare)?.Cards.Select(c => $"{c.Name}{(c.Usable ? "" : " (no)")}") ?? Enumerable.Empty<string>()) + $"; free {eco.Free(s.Player)}, refined {eco.Refined(s.Player)}");
        if (yc is { Usable: true })
        {
            int q1 = s.QueuedOrders;
            Expect(gs.Click("Build Construction Yard") && s.QueuedOrders == q1 + 1, $"a click on the Construction Yard card orders it at {bare}");
            gs.PlayDay();
            Expect(cons.ProjectAt(bare, YardFamily.Construction) is { Founding: true } && !cons.CanFoundYardAt(bare),
                $"the core took it: a construction yard is building itself at {bare}");
        }
        while (gs.MgmtCount > 0) gs.PressKey(Key.Escape);
        PlaytestWindowWidths(gs);
    }

    /// <summary>
    /// Rule W4: every window is one column (459) or, for Infrastructure, two columns (934) wide, at the widest it gets: the Infrastructure and Ground windows of your
    /// planet with the most energy slots and of the planet you don't hold with the most, both pages of the strip. A font change resizes
    /// every label, and only a measure catches a window grown by a few pixels (review 39: 708 at Charter's 15 slots).
    /// </summary>
    void PlaytestWindowWidths(GameScreen gs)
    {
        var s = gs.S;
        var eco = s.Host.Economy;
        string Biggest(bool mine) => s.Data.Galaxy.Systems.Select(x => x.Name).Where(n => (s.OwnerOf(n) == s.Player) == mine && !s.IsDestroyed(n))
            .OrderByDescending(n => eco.SlotsOf(n).Energy).ThenByDescending(n => eco.SlotsOf(n).Raw).ThenBy(n => n, StringComparer.Ordinal).FirstOrDefault();
        foreach (var at in new[] { Biggest(true), Biggest(false) }.Where(n => n != null))
        {
            gs.OpenMgmt(GameScreen.MgKind.Infra, at); gs.OpenMgmt(GameScreen.MgKind.Ground, at); gs.PlayRefresh();
            var page0 = gs.WidthProblems();
            gs.Click($"Strip next {at}");
            var page1 = gs.WidthProblems();
            Expect(page0.Count == 0 && page1.Count == 0, $"{at}'s Infrastructure ({eco.SlotsOf(at).Energy} energy slots, both pages) and Ground windows are 934 and 459 wide, nothing asks for more: "
                + string.Join("; ", page0.Concat(page1).DefaultIfEmpty("all fit")));
            while (gs.MgmtCount > 0) gs.PressKey(Key.Escape);
        }
    }
}
