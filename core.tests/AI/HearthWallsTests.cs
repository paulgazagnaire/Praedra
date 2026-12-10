using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Missions;
using Praedra.Core.Research;
using Praedra.Core.Setup;
using Xunit;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// ai tuning FacilityResearchValue, SpareDesigners, HearthCovenants (Rooster 2026-12-10). The Hard Collective lost its Hearth on a bare world
/// shelled in a day or two: its facility research level was 1-2 at day 1000 (the Hand's 6), so it had no Escrow II and no Covenant II to build.
/// Its facility designer went on Diplomacy at the plain research value, sat as the Hearth's General, or waited at the rally for a fleet.
/// </summary>
public class HearthWallsTests
{
    private readonly ITestOutputHelper _out;
    public HearthWallsTests(ITestOutputHelper output) => _out = output;

    // HW1: on at Hard only, Collective-side knobs.
    [Fact]
    public void HW1_OnAtHardOnly()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.Equal(600, hard.FacilityResearchValue);
        Assert.Equal(20, hard.SpareDesigners);
        Assert.Equal(2, hard.HearthCovenants);
        var med = AiLevels.For(AiLevel.Medium);
        Assert.Equal(0, med.FacilityResearchValue);
        Assert.Equal(0, med.SpareDesigners);
        Assert.Equal(0, med.HearthCovenants);
    }

    // HW2: seed 5030 (MedE, Hard mirror): the Collective's only facility designer (Foreman, leadership 96) is the best leader for the Hearth's
    // General. Off, he takes that post and never researches; on, a near-equal leader takes it and Foreman runs facility research by day 250.
    [Fact]
    public void HW2_TheDesignerResearchesInsteadOfGuardingTheHearth()
    {
        foreach (var on in new[] { false, true })
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 5030, Preset = StartPreset.MedE });
            var coll = AiLevels.For(AiLevel.Hard);
            if (!on) coll = coll with { FacilityResearchValue = 0, SpareDesigners = 0 };
            var m = new AiMatch(host, AiLevels.For(AiLevel.Hard), coll);
            m.RunTo(250);
            var foreman = host.Characters.InPlay.Single(c => c.Side == Side.Collective && host.Characters.ClassOf(c).Name == "Foreman");
            string? hearth = host.Game.State.Scenario.Hq.System;
            bool general = hearth != null && host.Characters.SystemGeneralOf(hearth)?.Id == foreman.Id;
            bool researching = host.Missions.Missions.Any(x => x.Kind == MissionKind.FacilityResearch && x.Characters.Contains(foreman.Id));
            _out.WriteLine($"on {on}: hearth {hearth}, Foreman general {general}, facility research {researching}, level {host.Research.Level(Side.Collective, ResearchKind.Facility)}");
            Assert.True(m.Collective.IsDesigner(foreman));
            Assert.Equal(!on, general);
            Assert.Equal(on, researching);
        }
    }

    // HW3: the Hearth's wall pieces follow research: with the facility ladder done (Escrow II, Covenant II) the next piece is the best shield
    // class, never the old Escrow I; without research no Covenant II is ever asked for.
    [Fact]
    public void HW3_TheHearthsWallsFollowResearch()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var m = new AiMatch(host, AiLevels.For(AiLevel.Hard), AiLevels.For(AiLevel.Hard));
        m.RunTo(3);
        string hearth = host.Game.State.Scenario.Hq.System!;
        var low = m.Collective.HearthWallPieceAt(hearth);
        _out.WriteLine($"{hearth}: level 0 piece {low}");
        Assert.NotEqual(FacilityKind.CovenantII, low);
        Assert.NotEqual(FacilityKind.EscrowII, low);
        host.Research.SetLevel(Side.Collective, ResearchKind.Facility, 6);
        var high = m.Collective.HearthWallPieceAt(hearth);
        _out.WriteLine($"{hearth}: level 6 piece {high}");
        Assert.NotNull(high);
        Assert.NotEqual(FacilityKind.EscrowI, high);
    }

    // HW4 (Ponytail on #546): the Hearth's world makes room for a wall piece only when the side can pay for the piece. A broke Collective
    // keeps its Hearth mine or refinery (else it scraps it, PickSite puts one back on the free slot, and it scraps again, day after day); a paying
    // one scraps one. And while a piece is wanted, the Hearth's free slot is no site for a mine or refinery.
    [Fact]
    public void HW4_ABrokeCollectiveKeepsItsHearthMine()
    {
        foreach (var broke in new[] { true, false })
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
            var hard = AiLevels.For(AiLevel.Hard);
            var coll = broke ? hard with { MaintenanceMargin = 1_000_000 } : hard;
            var m = new AiMatch(host, hard, coll);
            m.RunTo(3);
            string hearth = host.Game.State.Scenario.Hq.System!;
            for (int i = 0; i < 20 && host.Economy.FreeEnergy(hearth) > 0; i++) host.Economy.AddFacility(hearth, FacilityKind.Refinery);
            Assert.Equal(0, host.Economy.FreeEnergy(hearth));
            Assert.NotNull(m.Collective.HearthWallPieceAt(hearth));
            int before = m.Collective.Submitted.Count;
            m.Collective.PlanHearthWallsNow();
            var scraps = m.Collective.Submitted.Skip(before).Where(o => o.Kind == "Scrap").ToList();
            _out.WriteLine($"broke {broke}: {hearth} piece {m.Collective.HearthWallPieceAt(hearth)}, scraps {string.Join("; ", scraps.Select(o => o.Detail))}");
            Assert.Equal(broke ? 0 : 1, scraps.Count);
        }
        // the free slot is kept for the walls: with every other Collective world full, the Hearth's world is the only refinery site, and with
        // the walls on it is none
        foreach (var on in new[] { false, true })
        {
            var h2 = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
            var m2 = new AiMatch(h2, AiLevels.For(AiLevel.Hard), AiLevels.For(AiLevel.Hard) with { HearthCovenants = on ? 2 : 0 });
            m2.RunTo(3);
            string w = h2.Game.State.Scenario.Hq.System!;
            foreach (var s in h2.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective && kv.Key != w).Select(kv => kv.Key).OrderBy(x => x, StringComparer.Ordinal).ToList())
                for (int i = 0; i < 20 && h2.Economy.FreeEnergy(s) > 0; i++) h2.Economy.AddFacility(s, FacilityKind.Refinery);
            Assert.True(h2.Economy.FreeEnergy(w) > 0);
            string? site = m2.Collective.PickSite(w, FacilityKind.Refinery);
            _out.WriteLine($"walls {on}: refinery site {site ?? "none"}");
            Assert.Equal(on ? null : w, site);
        }
    }

    // HW5 (QA-148, seed 452: Escrow I x2 + Escrow II x1 + Covenant II x2 + Lien x1, no free slot, unchanged from day 1500 to 2000+): with
    // no mine or refinery left on the Hearth's world, an Escrow I makes room for the next Escrow II, but only while at least ShieldsWanted
    // finished shields stay (two forbid a landing).
    [Fact]
    public void HW5_AnOldShieldMakesRoomWhenNoMineIsLeft()
    {
        foreach (var spare in new[] { true, false })
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
            var hard = AiLevels.For(AiLevel.Hard);
            var m = new AiMatch(host, hard, hard);
            m.RunTo(3);
            var eco = host.Economy;
            string w = host.Game.State.Scenario.Hq.System!;
            host.Research.SetLevel(Side.Collective, ResearchKind.Facility, 6);
            foreach (var o in eco.ObjectsAt(w).Where(o => o.Category == ObjectCategory.Facility && o.Class is "Mine" or "Refinery"
                         || FacilityKinds.TryParse(o.Class, out var k) && k is FacilityKind.EscrowI or FacilityKind.EscrowII).Select(o => o.Id).ToList())
                eco.RemoveObject(o);
            eco.AddFacility(w, FacilityKind.EscrowI);
            if (spare) eco.AddFacility(w, FacilityKind.EscrowI);
            eco.AddFacility(w, FacilityKind.EscrowII);
            for (int i = 0; i < 30 && eco.FreeEnergy(w) > 0; i++) eco.AddFacility(w, FacilityKind.Lien150);
            Assert.Equal(0, eco.FreeEnergy(w));
            Assert.Equal(FacilityKind.EscrowII, m.Collective.HearthWallPieceAt(w));
            int before = m.Collective.Submitted.Count;
            m.Collective.PlanHearthWallsNow();
            var scraps = m.Collective.Submitted.Skip(before).Where(o => o.Kind == "Scrap").ToList();
            _out.WriteLine($"spare Escrow I {spare}: {w} scraps {string.Join("; ", scraps.Select(o => o.Detail))}");
            Assert.Equal(spare ? 1 : 0, scraps.Count);
            if (spare) Assert.Contains(FacilityKinds.ClassName(FacilityKind.EscrowI), scraps[0].Detail);
        }
    }
}
