using Praedra.Core.Characters;

namespace Praedra.Core.Tests.Characters;

/// <summary>Praedra's own skill numbers over a Classic record: data/design/character-changes.csv. rule: m5-characters-and-talent §Rolling the stats.</summary>
public class CharacterChangeTests
{
    // Nine (920): combat 10 + 20, espionage 110 + 10 (Paul 2026-12-18); every other number stays as the Classic copy has it
    [Fact]
    public void NineIsTheBestSpyAndNoFighter()
    {
        var nine = CharacterData.Load(TestData.ClassicDir, TestData.DesignDir).Get(920);
        Assert.Equal("Nine", nine.Name);
        Assert.Equal(110, nine.SkillBase[(int)Skill.Espionage]);
        Assert.Equal(10, nine.SkillVariance[(int)Skill.Espionage]);
        Assert.Equal(10, nine.SkillBase[(int)Skill.Combat]);
        Assert.Equal(20, nine.SkillVariance[(int)Skill.Combat]);
        Assert.Equal(0, nine.SkillBase[(int)Skill.Diplomacy]);
        Assert.Equal(30, nine.SkillVariance[(int)Skill.Diplomacy]);
        Assert.Equal(30, nine.SkillVariance[(int)Skill.Leadership]);
    }

    // a row whose name is not the record's name fails the load, so a wrong id can't change the wrong leader; so does one skill set twice
    [Theory]
    [InlineData("id,name,skill,base,variance\n920,Midwife,esp,110,10\n")]
    [InlineData("id,name,skill,base,variance\n920,Nine,esp,110,10\n920,Nine,esp,100,0\n")]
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
