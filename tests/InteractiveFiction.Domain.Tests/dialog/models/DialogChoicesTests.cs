using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Story.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.dialog.models;

public sealed class DialogChoicesTests
{
    private static readonly InteractiveFiction.World.Models.GameWorld World =
        WorldOf(Day("morning"), Places("garage", "high_garden"));

    private static StoryChoice Choice(int index, string text) => new(index, text, []);

    [Fact]
    public void Sort_OffersPlainChoicesAsButtons_WithTheStorysIndices()
    {
        var offer = DialogChoices.Sort([Choice(1, "Ask Kimi"), Choice(3, "Leave")], World);

        Assert.False(offer.IsMap);
        Assert.Equal([new TextOption(1, "Ask Kimi"), new TextOption(3, "Leave")], offer.Texts);
        Assert.Empty(offer.MapOptions);
        Assert.Empty(offer.Rejections);
    }

    [Fact]
    public void Sort_OffersConversationsOnTheMap_WithTheStorysIndices()
    {
        var offer = DialogChoices.Sort(
            [Choice(0, "CONVERSATION: garage Talk to Kimi"), Choice(2, " CONVERSATION:high_garden Meet the Treasurer ")],
            World);

        Assert.True(offer.IsMap);
        Assert.Equal(
            [
                MapChoiceOption.Of(0, Conversation("garage", "Talk to Kimi")),
                MapChoiceOption.Of(2, Conversation("high_garden", "Meet the Treasurer")),
            ],
            offer.MapOptions);
        Assert.Equal(
            MapOption.Conversation(2, At("high_garden"), "Meet the Treasurer"), offer.MapOptions[1].Option);
        Assert.Empty(offer.Texts);
        Assert.Empty(offer.Rejections);
    }

    [Fact]
    public void Sort_OffersMissionsOnTheMap_AtTheirStart()
    {
        var offer = DialogChoices.Sort([Choice(0, "MISSION: garage high_garden Deliver it")], World);

        Assert.True(offer.IsMap);
        var option = Assert.Single(offer.MapOptions);
        Assert.Equal(Mission("garage", "high_garden", "Deliver it"), option.Choice);
        Assert.Equal(MapOption.Mission(0, At("garage"), At("high_garden"), "Deliver it"), option.Option);
        Assert.Empty(offer.Rejections);
    }

    [Fact]
    public void Sort_OffersConversationsAndMissionsTogether()
    {
        var offer = DialogChoices.Sort(
            [Choice(0, "CONVERSATION: garage Talk"), Choice(1, "MISSION: garage high_garden Deliver it")], World);

        Assert.True(offer.IsMap);
        Assert.Equal(
            [MapChoiceOption.Of(0, Conversation("garage")), MapChoiceOption.Of(1, Mission("garage", "high_garden"))],
            offer.MapOptions);
        Assert.Empty(offer.Rejections);
    }

    [Fact]
    public void Sort_CarriesTheMissionsArguments_OnItsChoice()
    {
        var offer = DialogChoices.Sort([Choice(0, "MISSION: garage high_garden Deliver it time:90")], World);

        var option = Assert.Single(offer.MapOptions);
        Assert.Equal(Mission("garage", "high_garden") with { TimeLimit = TimeSpan.FromSeconds(90) }, option.Choice);
    }

    [Theory]
    [InlineData("CONVERSATION: garage Talk")]
    [InlineData("MISSION: garage high_garden Deliver it")]
    public void Sort_RejectsPlainChoices_WhenAnyChoiceIsOnTheMap(string onMap)
    {
        var offer = DialogChoices.Sort([Choice(0, "Ask Kimi"), Choice(1, onMap)], World);

        Assert.True(offer.IsMap);
        Assert.Equal(1, Assert.Single(offer.MapOptions).Index);
        Assert.Empty(offer.Texts);
        Assert.Contains("Ask Kimi", Assert.Single(offer.Rejections));
    }

    [Theory]
    [InlineData("CONVERSATION: moon Talk")]
    [InlineData("MISSION: moon garage Deliver it")]
    [InlineData("MISSION: garage moon Deliver it")]
    public void Sort_RejectsOptionsNamingALocationTheWorldDoesNotHold(string text)
    {
        var offer = DialogChoices.Sort([Choice(0, text), Choice(1, "CONVERSATION: garage Talk")], World);

        Assert.Equal([MapChoiceOption.Of(1, Conversation("garage"))], offer.MapOptions);
        Assert.Contains("\"moon\"", Assert.Single(offer.Rejections));
    }

    [Fact]
    public void Sort_OffersNothing_WhenNoOptionResolves()
    {
        var offer = DialogChoices.Sort([Choice(0, "CONVERSATION: moon Talk"), Choice(1, "Ask Kimi")], World);

        Assert.True(offer.IsMap);
        Assert.Empty(offer.MapOptions);
        Assert.Empty(offer.Texts);
        Assert.Equal(2, offer.Rejections.Count);
    }

    [Fact]
    public void Sort_RejectsAMalformedOption_WithTheReason_AndOffersTheRestOnTheMap()
    {
        var offer = DialogChoices.Sort(
            [Choice(0, "MISSION: garage high_garden Go tme:90"), Choice(1, "CONVERSATION: high_garden Talk")], World);

        Assert.True(offer.IsMap);
        Assert.Equal([MapChoiceOption.Of(1, Conversation("high_garden"))], offer.MapOptions);
        var rejection = Assert.Single(offer.Rejections);
        Assert.Contains("tme", rejection);
        Assert.Contains("\"time\"", rejection);
    }

    [Theory]
    [InlineData("MISSION: garage high_garden Go time:soon", "soon")]
    [InlineData("CONVERSATION: garage", "no description")]
    public void Sort_NeverOffersAMalformedOption_AsAButton(string text, string reason)
    {
        var offer = DialogChoices.Sort([Choice(0, text)], World);

        Assert.True(offer.IsMap);
        Assert.Empty(offer.Texts);
        Assert.Empty(offer.MapOptions);
        Assert.Contains(reason, Assert.Single(offer.Rejections));
    }

    [Fact]
    public void Sort_TakesADestination_ForAPlainChoice_AsItIsNoLongerAFormat()
    {
        var offer = DialogChoices.Sort([Choice(0, "DESTINATION: garage")], World);

        Assert.False(offer.IsMap);
        Assert.Equal([new TextOption(0, "DESTINATION: garage")], offer.Texts);
    }
}
