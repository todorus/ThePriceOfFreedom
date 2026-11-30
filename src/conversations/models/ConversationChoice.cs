using System.Collections.Immutable;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Conversations.Models;

/// <summary>
/// A choice the player makes on the map: a conversation at <paramref name="Location"/>, which the player goes to
/// before the story goes on. <paramref name="Description"/> says what it is, such as <c>Talk to the Heiress</c>.
/// </summary>
public sealed record ConversationChoice(LocationId Location, string Description) : IChoice;

/// <summary>
/// Reads a conversation choice: text that, trimmed, reads <c>CONVERSATION: &lt;location_id&gt; &lt;description&gt;</c>
/// (see <see cref="ChoiceText"/>). The space after the colon is optional, and the description may not be empty. It
/// takes no arguments. It only reads the text: whether the world holds the location is for whoever offers the choice
/// to check.
/// </summary>
public sealed class ConversationChoiceParser : IChoiceParser
{
    public const string Prefix = "CONVERSATION:";

    /// <summary>The format of a conversation: a location, then the description.</summary>
    public static ChoiceTextFormat Format { get; } =
        new(Prefix, "conversation", ["location"], ImmutableHashSet<string>.Empty);

    public IChoice? Parse(string text) => ChoiceText.Read(text, Format) switch
    {
        null => null,
        ChoiceTextRead.Failed failed => new MalformedChoice(text, failed.Reason),
        ChoiceTextRead.Read read => new ConversationChoice(new LocationId(read.Ids[0]), read.Description),
        _ => throw new InvalidOperationException("ChoiceText.Read gave neither a reading nor a reason."),
    };
}
