using System.Collections.Immutable;
using System.Globalization;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Missions.Models;

/// <summary>
/// A choice the player makes on the map that is a mission: the journey from <paramref name="Start"/> to
/// <paramref name="Destination"/> is driven before the story goes on, and the player ends up at the destination.
/// <paramref name="Description"/> says what it is, such as <c>Deliver the datastick</c>.
/// </summary>
public sealed record MissionChoice(LocationId Start, LocationId Destination, string Description) : IChoice
{
    /// <summary>How long the journey may take; none for a mission without a deadline.</summary>
    public TimeSpan? TimeLimit { get; init; }

    /// <summary>Which way the journey runs across the screen: to the right unless the mission says otherwise.</summary>
    public TravelDirection Direction { get; init; } = TravelDirection.Right;
}

/// <summary>
/// Reads a mission choice: text that, trimmed, reads
/// <c>MISSION: &lt;start_location_id&gt; &lt;destination_location_id&gt; &lt;description&gt;</c>, optionally followed
/// by arguments written as <c>name:value</c>, in any order (see <see cref="ChoiceText"/>). The space after the colon
/// is optional, and the description may not be empty. It only reads the text: whether the world holds the locations is
/// for whoever offers the choice to check.
/// </summary>
/// <remarks>
/// The arguments it takes:
/// <list type="bullet">
/// <item><c>time:&lt;seconds&gt;</c>: the <see cref="MissionChoice.TimeLimit"/>, a number above 0, such as <c>90</c> or <c>90.5</c>.</item>
/// <item><c>right:&lt;true|false&gt;</c>: whether the journey runs to the right (<see cref="MissionChoice.Direction"/>);
/// <c>right:false</c> drives it to the left. Without it, it runs to the right.</item>
/// </list>
/// Text with the prefix that it cannot read, such as a mission without a description, one that starts where it ends, or
/// one with an argument it does not take, is a <see cref="MalformedChoice"/> that says why.
/// </remarks>
public sealed class MissionChoiceParser : IChoiceParser
{
    public const string Prefix = "MISSION:";

    /// <summary>The argument that sets the time limit, in seconds.</summary>
    public const string TimeArgument = "time";

    /// <summary>The argument that says whether the journey runs to the right: <c>true</c> or <c>false</c>.</summary>
    public const string RightArgument = "right";

    /// <summary>The format of a mission: where it starts, where it goes, the description and its arguments.</summary>
    public static ChoiceTextFormat Format { get; } = new(
        Prefix,
        "mission",
        ["start location", "destination"],
        ImmutableHashSet.Create(StringComparer.Ordinal, TimeArgument, RightArgument));

    public IChoice? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        ChoiceTextRead.Read read;
        switch (ChoiceText.Read(text, Format))
        {
            case null:
                return null;
            case ChoiceTextRead.Failed failed:
                return new MalformedChoice(text, failed.Reason);
            case ChoiceTextRead.Read ok:
                read = ok;
                break;
            default:
                throw new InvalidOperationException("ChoiceText.Read gave neither a reading nor a reason.");
        }

        var start = new LocationId(read.Ids[0]);
        var destination = new LocationId(read.Ids[1]);
        if (start == destination)
            return new MalformedChoice(text, $"The mission starts where it ends, at \"{start}\": it needs a journey.");

        var mission = new MissionChoice(start, destination, read.Description);
        if (read.Arguments.TryGet(TimeArgument, out var time))
        {
            if (!double.TryParse(time, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) ||
                !double.IsFinite(seconds) || seconds <= 0 || seconds > TimeSpan.MaxValue.TotalSeconds)
                return new MalformedChoice(text, $"The time limit \"{time}\" is not a number of seconds above 0, such as {TimeArgument}:90.");
            mission = mission with { TimeLimit = TimeSpan.FromSeconds(seconds) };
        }

        if (read.Arguments.TryGet(RightArgument, out var right))
        {
            if (!bool.TryParse(right, out var toTheRight))
                return new MalformedChoice(text, $"The direction \"{right}\" is not true or false, such as {RightArgument}:false.");
            mission = mission with { Direction = toTheRight ? TravelDirection.Right : TravelDirection.Left };
        }

        return mission;
    }
}
