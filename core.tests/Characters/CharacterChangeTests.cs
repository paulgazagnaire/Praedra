using Praedra.Core.Characters;
using Praedra.Core.Setup;

namespace Praedra.Core.Tests.Characters;

/// <summary>Praedra's own skill numbers over a Classic record: data/design/character-changes.csv, applied when GameSettings.CharacterChanges is
/// on (DEFAULT; off = the Classic records, QA-157). rule: m5-characters-and-talent §Rolling the stats.</summary>
public class CharacterChangeTests
{
    // the data keeps the Classic record; the change list holds Nine's (920) new numbers: combat 10 + 20, espionage 110 + 10 (Paul 2026-12-18)
    [Fact]
    public void DataKeepsTheClassicNineAndListsTheChange()
    {
        var d = CharacterData.Load(TestData.ClassicDir, TestData.DesignDir);
        var classic = d.Get(920);
        Assert.Equal("Nine", classic.Name);
        Assert.Equal((80, 20), (classic.SkillBase[(int)Skill.Espionage], classic.SkillVariance[(int)Skill.Espionage]));
        Assert.Equal((80, 20), (classic.SkillBase[(int)Skill.Combat], classic.SkillVariance[(int)Skill.Combat]));
        var nine = d.WithChanges().Get(920);
        Assert.Equal((110, 10), (nine.SkillBase[(int)Skill.Espionage], nine.SkillVariance[(int)Skill.Espionage]));
        Assert.Equal((10, 20), (nine.SkillBase[(int)Skill.Combat], nine.SkillVariance[(int)Skill.Combat]));
        Assert.Equal((0, 30), (nine.SkillBase[(int)Skill.Diplomacy], nine.SkillVariance[(int)Skill.Diplomacy])); // the rest stays Classic
        Assert.Equal(30, nine.SkillVariance[(int)Skill.Leadership]);
        Assert.Empty(d.WithChanges().Changes);
    }

    // a game rolls Nine from the new numbers by default and from the Classic record with the switch off
    [Fact]
    public void GameRollsNineFromTheSwitch()
    {
        var on = NewGame.Create(new NewGameOptions { Seed = 1 }).Characters.Get(920)!;
        Assert.InRange(on.BaseSkill(Skill.Espionage), 110, 120);
        Assert.InRange(on.BaseSkill(Skill.Combat), 10, 30);
        var off = NewGame.Create(new NewGameOptions { Seed = 1, Settings = new GameSettings { CharacterChanges = false } }).Characters.Get(920)!;
        Assert.InRange(off.BaseSkill(Skill.Espionage), 80, 100);
        Assert.InRange(off.BaseSkill(Skill.Combat), 80, 100);
    }

    // a save from before the change (no CharacterChanges key) loads off, like the price changes; a new save keeps its switch
    [Fact]
    public void OldSaveWithoutTheKeyLoadsOff()
    {
        var h = NewGame.Create(new NewGameOptions { Seed = 1 });
        string text = h.SaveWithSettings();
        Assert.Contains("\"CharacterChanges\":true", text);
        Assert.True(GameHost.Load(text, null, h.Data).Settings.CharacterChanges);
        text = System.Text.RegularExpressions.Regex.Replace(text, "\"CharacterChanges\":true,?", "");
        var l = GameHost.Load(text, null, h.Data);
        Assert.False(l.Settings.CharacterChanges);
        Assert.Equal(h.Characters.Get(920)!.BaseSkill(Skill.Espionage), l.Characters.Get(920)!.BaseSkill(Skill.Espionage)); // the rolled leader stays
    }

    // a row whose name is not the record's name fails the load, so a wrong id can't change the wrong leader; so does one skill set twice
    [Theory]
    [InlineData("id,name,skill,base,variance\n920,Midwife,esp,110,10\n")]
    [InlineData("id,name,skill,base,variance\n920,Nine,esp,110,10\n920,Nine,esp,100,0\n")]
    [InlineData("id,name,skill,base,variance\n920,Nine,stealth,110,10\n")]
    public void BadChangeRowFailsTheLoad(string csv)
    {
        string dir = Path.Combine(Path.GetTempPath(), "praedra-changes-" + Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(TestData.DesignDir, "*.csv")) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
        File.WriteAllText(Path.Combine(dir, CharacterData.ChangesFile), csv);
        try { Assert.Throws<Praedra.Core.Data.DataLoadException>(() => CharacterData.Load(TestData.ClassicDir, dir)); }
        finally { Directory.Delete(dir, true); }
    }
}
