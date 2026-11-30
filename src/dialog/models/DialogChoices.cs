using System.Collections.Immutable;
using InteractiveFiction.Conversations.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Missions.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Dialog.Models;

/// <summary>A choice the dialog shows as a button: the story's index of it, and its text.</summary>
public sealed record TextOption(int Index, string Text);

/// <summary>
/// A choice the map offers: how the map shows it (<see cref="Option"/>, with the story's index of the choice), and what
/// the story wrote (<see cref="Choice"/>): a <see cref="ConversationChoice"/> or a <see cref="MissionChoice"/>, with
/// everything its text set, such as a mission's time limit.
/// </summary>
public sealed record MapChoiceOption(MapOption Option, IChoice Choice)
{
    /// <summary>The story's index of the choice.</summary>
    public int Index => Option.Index;

    /// <summary>A conversation, as choice <paramref name="index"/>.</summary>
    public static MapChoiceOption Of(int index, ConversationChoice conversation) =>
        new(MapOption.Conversation(index, conversation.Location, conversation.Description), conversation);

    /// <summary>A mission, as choice <paramref name="index"/>.</summary>
    public static MapChoiceOption Of(int index, MissionChoice mission) =>
        new(MapOption.Mission(index, mission.Start, mission.Destination, mission.Description), mission);
}

/// <summary>
/// How the dialog offers one list of the story's choices: as buttons (<see cref="Texts"/>), or, once any choice is a
/// conversation or a mission (or a malformed one), on the map (<see cref="MapOptions"/>). It is one or the other, never
/// both. Every choice that does not fit is in <see cref="Rejections"/>, with the reason, and is not offered at all.
/// </summary>
public sealed record ChoiceOffer(
    ImmutableList<TextOption> Texts,
    ImmutableList<MapChoiceOption> MapOptions,
    ImmutableList<string> Rejections)
{
    /// <summary>Whether the choices are picked on the map rather than in the dialog.</summary>
    public bool IsMap { get; init; }
}

/// <summary>
/// Reads the story's choices the way the dialog offers them. Each choice's text goes through <see cref="Parser"/>:
/// conversations and missions first, then plain text as the fallback.
/// </summary>
/// <remarks>
/// Conversations and missions are both picked on the map, and may be mixed in one list. When any choice is one of
/// them, all of them are taken to be. A choice that is not, or that names a location the world does not hold, is
/// rejected, so the player is never offered something the map cannot show.
/// </remarks>
public static class DialogChoices
{
    /// <summary>The parsers the dialog understands, most specific first; plain text is always last.</summary>
    public static IChoiceParser Parser { get; } =
        new MasterChoiceParser([new ConversationChoiceParser(), new MissionChoiceParser(), new TextChoiceParser()]);

    /// <summary>Sorts the choices into those to offer and those to reject.</summary>
    /// <param name="choices">The choices the story offers, in order.</param>
    /// <param name="world">The world, to check that every location named is one it holds.</param>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold locations.</exception>
    public static ChoiceOffer Sort(IEnumerable<StoryChoice> choices, GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(world);

        var parsed = choices.Select(choice => (Choice: choice, Parsed: Parser.Parse(choice.Text))).ToList();

        if (!parsed.Any(entry => OnMap(entry.Parsed)))
            return new ChoiceOffer(
                parsed.Select(entry => new TextOption(entry.Choice.Index, entry.Choice.Text)).ToImmutableList(),
                [],
                []);

        var options = ImmutableList.CreateBuilder<MapChoiceOption>();
        var rejections = ImmutableList.CreateBuilder<string>();
        foreach (var (choice, meaning) in parsed)
        {
            var option = meaning switch
            {
                ConversationChoice conversation => MapChoiceOption.Of(choice.Index, conversation),
                MissionChoice mission => MapChoiceOption.Of(choice.Index, mission),
                _ => null,
            };

            if (meaning is MalformedChoice malformed)
                rejections.Add($"Choice {choice.Index} \"{choice.Text}\" cannot be read: {malformed.Reason}");
            else if (option is null)
                rejections.Add(
                    $"Choice {choice.Index} \"{choice.Text}\" is not a conversation or a mission, but other choices " +
                    "are; every choice must then be one.");
            else if (Unknown(option.Option, world) is { } unknown)
                rejections.Add(
                    $"Choice {choice.Index} \"{choice.Text}\" names the location \"{unknown}\", which the world does not hold.");
            else
                options.Add(option);
        }

        return new ChoiceOffer([], options.ToImmutable(), rejections.ToImmutable()) { IsMap = true };
    }

    private static bool OnMap(IChoice? choice) => choice is ConversationChoice or MissionChoice or MalformedChoice;

    /// <summary>The first location the option names that the world does not hold; <c>null</c> if it holds them all.</summary>
    private static LocationId? Unknown(MapOption option, GameWorld world)
    {
        if (!world.Contains<Location>(option.Location.Value))
            return option.Location;
        if (option.Destination is { } destination && !world.Contains<Location>(destination.Value))
            return destination;
        return null;
    }
}
