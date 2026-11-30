namespace InteractiveFiction.SaveGames.Models;

/// <summary>What the player asked of the save game from the start menu.</summary>
public enum SaveGameOperationKind
{
    /// <summary>Go on from the save game.</summary>
    Continue,
    /// <summary>Start the story from the top, with the world as it starts.</summary>
    NewGame,
}

/// <summary>The answer an operation waits for.</summary>
public enum SaveGameStep
{
    /// <summary>The world's owner is starting the world afresh.</summary>
    ResettingWorld,
    /// <summary>The world's owner is merging the saved world into it (continue only).</summary>
    LoadingWorld,
    /// <summary>The story service is taking the saved story, for the next story node to go on from (continue only).</summary>
    StoringStory,
    /// <summary>The story service is dropping any story it held suspended (new game only).</summary>
    DroppingStory,
    /// <summary>Nothing more: the game may go to the story's scene.</summary>
    Done,
}

/// <summary>
/// A continue or a new game under way: each step is a request to another owner, answered with the id
/// <see cref="AwaitedRequest"/>, and the operation moves on only on that answer. A late or foreign answer
/// (<see cref="Awaits"/> is false) is ignored, so the steps stay in order however the bus delivers them.
/// </summary>
/// <remarks>
/// Continue: reset the world, load the saved world onto it, hand the saved story to the story service. New game:
/// reset the world, drop any suspended story, such as a mission left in the middle of its drive.
/// </remarks>
public sealed record SaveGameOperation
{
    private SaveGameOperation(SaveGameOperationKind kind, string requestId, SaveGame? save)
    {
        ArgumentException.ThrowIfNullOrEmpty(requestId);

        Kind = kind;
        RequestId = requestId;
        Save = save;
    }

    /// <summary>Going on from <paramref name="save"/>, for the request <paramref name="requestId"/>.</summary>
    public static SaveGameOperation Continue(string requestId, SaveGame save)
    {
        ArgumentNullException.ThrowIfNull(save);

        return new SaveGameOperation(SaveGameOperationKind.Continue, requestId, save);
    }

    /// <summary>A new game, for the request <paramref name="requestId"/>.</summary>
    public static SaveGameOperation NewGame(string requestId) =>
        new(SaveGameOperationKind.NewGame, requestId, null);

    public SaveGameOperationKind Kind { get; }

    /// <summary>The id of the request that started the operation; its answer carries it.</summary>
    public string RequestId { get; }

    /// <summary>The save game going on from; <c>null</c> for a new game.</summary>
    public SaveGame? Save { get; }

    public SaveGameStep Step { get; private init; } = SaveGameStep.ResettingWorld;

    /// <summary>The id the answer to the current step carries; <c>null</c> once done.</summary>
    public string? AwaitedRequest => Step switch
    {
        SaveGameStep.ResettingWorld => $"{RequestId}#reset",
        SaveGameStep.LoadingWorld => $"{RequestId}#load",
        SaveGameStep.StoringStory => $"{RequestId}#story",
        SaveGameStep.DroppingStory => $"{RequestId}#drop",
        _ => null,
    };

    public bool IsDone => Step == SaveGameStep.Done;

    /// <summary>Whether <paramref name="answeredRequest"/> answers the current step.</summary>
    public bool Awaits(string? answeredRequest) => answeredRequest is not null && answeredRequest == AwaitedRequest;

    /// <summary>The operation once the current step is answered.</summary>
    /// <exception cref="InvalidOperationException">The operation is done.</exception>
    public SaveGameOperation Next() => this with
    {
        Step = (Step, Kind) switch
        {
            (SaveGameStep.ResettingWorld, SaveGameOperationKind.Continue) => SaveGameStep.LoadingWorld,
            (SaveGameStep.ResettingWorld, SaveGameOperationKind.NewGame) => SaveGameStep.DroppingStory,
            (SaveGameStep.LoadingWorld, _) => SaveGameStep.StoringStory,
            (SaveGameStep.StoringStory, _) or (SaveGameStep.DroppingStory, _) => SaveGameStep.Done,
            _ => throw new InvalidOperationException($"The {Kind} operation '{RequestId}' is done."),
        },
    };
}
