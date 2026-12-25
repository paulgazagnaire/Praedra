using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Setup;
using Xunit;

namespace Praedra.Core.Tests.Setup;

// The screens' save header (godot GameBoot.ReadSave): a save from before the side rename still opens.
public class PlayerSaveHeaderTests
{
    private static readonly NameMigrations Names = GameData.Default.Names;

    [Theory]
    [InlineData("PRAEDRA-SAVE 1 Hand Hard", Side.Hand, AiLevel.Hard)]
    [InlineData("PRAEDRA-SAVE 1 Collective Easy", Side.Collective, AiLevel.Easy)]
    [InlineData("PRAEDRA-SAVE 1 Empire Hard", Side.Hand, AiLevel.Hard)]          // written before stage 3a
    [InlineData("REBELLION-SAVE 1 Alliance", Side.Collective, AiLevel.Medium)]   // before the Praedra names, no level
    public void HeadersRead(string line, Side player, AiLevel level) =>
        Assert.Equal((player, level), PlayerSaveHeader.Read(line, Names));

    [Theory]
    [InlineData("PRAEDRA-SAVE 1 Nobody Hard")]
    [InlineData("SOMETHING 1 Hand")]
    [InlineData("PRAEDRA-SAVE 1")]
    public void OtherLinesAreNotHeaders(string line) => Assert.Null(PlayerSaveHeader.Read(line, Names));

    [Fact]
    public void WriteThenRead() =>
        Assert.Equal((Side.Collective, AiLevel.Hard), PlayerSaveHeader.Read(PlayerSaveHeader.Write(Side.Collective, AiLevel.Hard), Names));

    [Fact] // the core save inside a screen save (sim hunt, OldSavesPlayOnTests); a file with no header is already a core save
    public void CoreSaveDropsOnlyTheHeaderLine()
    {
        Assert.Equal("PRAEDRA-CORE 1\nSETTINGS {}", PlayerSaveHeader.CoreSave("PRAEDRA-SAVE 1 Hand Medium\nPRAEDRA-CORE 1\nSETTINGS {}"));
        Assert.Equal("PRAEDRA-CORE 1\nSETTINGS {}", PlayerSaveHeader.CoreSave("PRAEDRA-CORE 1\nSETTINGS {}"));
    }
}
