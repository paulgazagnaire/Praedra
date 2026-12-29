using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Whoever waits with his lamps on is seen from the Deep: `hand/lamps` in the column <c>attacker</c> of space-fights.csv. Rule sheet: m7-space-battle §13.6, §31.1.</summary>
public class SpaceLampsTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    // m7-space-battle T766: Nowhere to Hide, where the player comes, and the same with the lamps on, four starts. Without them he knows of nobody in the first second. With them he has a mark on every ship of theirs where it stands,
    // on no squadron, and sees none of them: nobody's eyes get better. Whoever waits knows as much as before. The mark goes as every mark does. The record of the battle and another start of it keep the lamps, and the print is another
    [Fact]
    public void WhoWaitsWithHisLampsOnIsKnown()
    {
        var dark = SpaceFight.All(Design).Single(f => f.Id == "no-cover") with { LampsOn = false }; var lit = dark with { LampsOn = true }; int me = dark.Side, foe = 1 - me;
        Assert.Equal(me, dark.Attacker); Assert.NotEqual(dark.Print, lit.Print);
        for (ulong n = 1; n <= 4; n++)
        {
            SB At(SpaceFight f) => SB.Create(f.Scene(Design, Real, n), Real, n, false, false);
            var (without, with) = (At(dark), At(lit)); var stand = with.Ships.Where(s => s.Side == foe && s.Squadron == null).Select(s => (s.Id, s.Motion.Xmm, s.Motion.Ymm)).ToList();
            for (int k = 0; k < 10; k++) { without.Step(); with.Step(); }
            Assert.Empty(without.View(me).Marks);
            Assert.Equal(stand, with.View(me).Marks.Select(m => (m.Id, m.Motion.Xmm, m.Motion.Ymm)).Order());
            Assert.DoesNotContain(with.View(me).Ships, s => s.Side == foe);
            Assert.Equal(without.View(foe).Marks.Select(m => m.Id), with.View(foe).Marks.Select(m => m.Id));
            Assert.True(with.Scene.LampsOn && with.Scene.Start(n + 1, Real).LampsOn && !without.Scene.LampsOn);
            var lines = with.Record.Lines(); Assert.Contains("lamps", lines); Assert.DoesNotContain("lamps", without.Record.Lines());
            Assert.Equal(lines, SpaceRecord.Of(lines).Lines()); Assert.Equal(with.StateHash(), SpaceRecord.Of(lines).Again(Design, Real).StateHash());
        }
    }

    // m7-space-battle T766: the fight that has them, as it stands in the file, four starts: who waits behind the ash of The Black Morning is on the player's map in the first second, all of him, and without the lamps nobody is
    [Fact]
    public void BehindTheAshOfTheBlackMorning()
    {
        var fight = SpaceFight.Load(Design, "black-morning"); Assert.True(fight.LampsOn); Assert.Equal(fight.Side, fight.Attacker); int foe = 1 - fight.Side;
        for (ulong n = 1; n <= 4; n++)
        {
            int Known(SpaceFight f) { var b = SB.Create(f.Scene(Design, Real, n), Real, n, false, false); for (int k = 0; k < 10; k++) b.Step(); return b.View(f.Side).Marks.Length; }
            Assert.Equal(fight.Fleets[foe].Ships.Length, Known(fight)); Assert.Equal(0, Known(fight with { LampsOn = false }));
        }
    }

    // m7-space-battle T766: the cell in the file: a side that comes, and nothing or `/lamps` behind it; nobody waits where nobody comes
    [Theory, InlineData("hand", 0, false), InlineData("hand/lamps", 0, true), InlineData("collective/lamps", 1, true), InlineData("", -1, false), InlineData("/lamps", 9, false), InlineData("hand/lamp", 9, false)]
    public void TheCellInTheFile(string cell, int attacker, bool lamps)
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string[] rows = File.ReadAllLines(Path.Combine(Design, SpaceFight.File)); const string Row = "one,One,A line,moon,hand,{0},Decree,Rake,1,,,,,50,50,50,2026-12-29,00000000,test";
            File.WriteAllLines(Path.Combine(dir, SpaceFight.File), [rows[0], string.Format(Row, cell)]);
            if (attacker > 1) { Assert.Throws<DataLoadException>(() => SpaceFight.All(dir)); return; }
            var fight = Assert.Single(SpaceFight.All(dir)); Assert.Equal((attacker, lamps), (fight.Attacker, fight.LampsOn));
        }
        finally { Directory.Delete(dir, true); }
    }
}
