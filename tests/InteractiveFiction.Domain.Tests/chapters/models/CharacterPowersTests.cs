using InteractiveFiction.Chapters.Models;
using InteractiveFiction.Characters.Models;

namespace InteractiveFiction.Domain.Tests.chapters.models;

public sealed class CharacterPowersTests
{
    private static readonly CharacterId Heiress = new("heiress");
    private static readonly CharacterId Shepard = new("shepard");

    [Fact]
    public void Variables_AreNamedAfterTheCharacter()
    {
        Assert.Equal("heiress_power", PowerVariables.Current(Heiress));
        Assert.Equal("heiress_power_at_chapter_start", PowerVariables.AtChapterStart(Heiress));
        Assert.Equal(
            ["heiress_power", "heiress_power_at_chapter_start", "shepard_power", "shepard_power_at_chapter_start"],
            CharacterPowers.Variables([Heiress, Shepard]));
    }

    [Fact]
    public void Read_GivesEachCharacter_TheirPowerAtTheChapterStart_AndNow_InOrder()
    {
        var reading = CharacterPowers.Read([Shepard, Heiress], new Dictionary<string, object?>
        {
            ["heiress_power"] = 43,
            ["heiress_power_at_chapter_start"] = 33,
            ["shepard_power"] = 28,
            ["shepard_power_at_chapter_start"] = 33,
        });

        Assert.Equal([new CharacterPower(Shepard, 33, 28), new CharacterPower(Heiress, 33, 43)], reading.Powers);
        Assert.Empty(reading.Warnings);
    }

    [Fact]
    public void Read_ClampsPower_ToAFullBar()
    {
        var reading = CharacterPowers.Read([Heiress], new Dictionary<string, object?>
        {
            ["heiress_power"] = 140,
            ["heiress_power_at_chapter_start"] = -8,
        });

        Assert.Equal([new CharacterPower(Heiress, 0, PowerVariables.Max)], reading.Powers);
    }

    [Fact]
    public void Read_TakesAWholeFloat_AsANumber()
    {
        var reading = CharacterPowers.Read([Heiress], new Dictionary<string, object?>
        {
            ["heiress_power"] = 40f,
            ["heiress_power_at_chapter_start"] = 33.0,
        });

        Assert.Equal([new CharacterPower(Heiress, 33, 40)], reading.Powers);
        Assert.Empty(reading.Warnings);
    }

    [Fact]
    public void Read_AMissingOrNonNumericValue_AsZero_WithAWarningNamingIt()
    {
        var reading = CharacterPowers.Read([Heiress], new Dictionary<string, object?>
        {
            ["heiress_power"] = "lots",
            ["heiress_power_at_chapter_start"] = null,
        });

        Assert.Equal([new CharacterPower(Heiress, 0, 0)], reading.Powers);
        Assert.Collection(
            reading.Warnings,
            warning => Assert.Contains("VAR heiress_power_at_chapter_start", warning),
            warning => Assert.Contains("heiress_power holds lots", warning));
    }

    [Fact]
    public void ChapterRecord_WritesEachPowerNow_AsThePowerAtTheChapterStart()
    {
        var (writes, warnings) = ChapterRecord.Writes([Heiress, Shepard], new Dictionary<string, object?>
        {
            ["heiress_power"] = 43,
            ["shepard_power"] = 28,
            ["heiress_power_at_chapter_start"] = 33,
        });

        Assert.Equal(
            new Dictionary<string, object>
            {
                ["heiress_power_at_chapter_start"] = 43,
                ["shepard_power_at_chapter_start"] = 28,
            },
            writes);
        Assert.Empty(warnings);
    }

    [Fact]
    public void ChapterRecord_LeavesOut_APowerItCannotRead_WithAWarning()
    {
        var (writes, warnings) = ChapterRecord.Writes([Heiress, Shepard], new Dictionary<string, object?>
        {
            ["heiress_power"] = 43,
        });

        Assert.Equal(new Dictionary<string, object> { ["heiress_power_at_chapter_start"] = 43 }, writes);
        Assert.Contains("VAR shepard_power = 33", Assert.Single(warnings));
    }
}
