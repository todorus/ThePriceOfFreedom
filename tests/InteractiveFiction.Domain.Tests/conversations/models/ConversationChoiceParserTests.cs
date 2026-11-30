using InteractiveFiction.Conversations.Models;
using InteractiveFiction.Story.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.conversations.models;

public sealed class ConversationChoiceParserTests
{
    private static readonly ConversationChoiceParser Parser = new();

    [Theory]
    [InlineData("CONVERSATION: kinashi_tower Talk to the Heiress")]
    [InlineData("CONVERSATION:kinashi_tower Talk to the Heiress")]
    [InlineData("  CONVERSATION:   kinashi_tower   Talk to the Heiress  ")]
    [InlineData("\tCONVERSATION: kinashi_tower Talk to the Heiress\n")]
    public void Parse_ReadsTheLocation_AndTheDescription(string text)
    {
        Assert.Equal(Conversation("kinashi_tower", "Talk to the Heiress"), Parser.Parse(text));
    }

    [Theory]
    [InlineData("Talk to the Heiress")]
    [InlineData("")]
    [InlineData("conversation: kinashi_tower Talk")]
    [InlineData("Have a CONVERSATION: kinashi_tower Talk")]
    [InlineData("CONVERSATION kinashi_tower Talk")]
    [InlineData("MISSION: garage kinashi_tower Talk")]
    [InlineData("DESTINATION: kinashi_tower")]
    public void Parse_GivesNull_ForTextInAnotherFormat(string text)
    {
        Assert.Null(Parser.Parse(text));
    }

    [Theory]
    [InlineData("CONVERSATION:", "no location")]
    [InlineData("CONVERSATION: kinashi_tower", "no description")]
    [InlineData("CONVERSATION: kinashi_tower time:90", "no description")]
    [InlineData("CONVERSATION: kinashi_tower Talk time:90", "\"time\"")]
    [InlineData("CONVERSATION: time:90 Talk", "is an argument")]
    public void Parse_GivesAMalformedChoice_WithTheReason(string text, string reason)
    {
        var malformed = Assert.IsType<MalformedChoice>(Parser.Parse(text));

        Assert.Equal(text, malformed.Text);
        Assert.Contains(reason, malformed.Reason);
    }
}
