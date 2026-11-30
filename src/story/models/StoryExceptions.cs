namespace InteractiveFiction.Story.Models;

/// <summary>The story JSON could not be loaded, for example because it is not ink's compiled format.</summary>
public sealed class StoryLoadException : Exception
{
    public StoryLoadException(string storyId, Exception inner)
        : base($"Story \"{storyId}\" could not be loaded: {inner.Message}", inner)
    {
        StoryId = storyId;
    }

    public string StoryId { get; }
}

/// <summary>
/// Reading the story failed: the ink itself reported an error, or one of the functions it called threw, such as
/// for an id that is not part of the world. The read's changes are discarded.
/// </summary>
public sealed class StoryReadException : Exception
{
    public StoryReadException(string storyId, Exception inner)
        : base($"Reading story \"{storyId}\" failed: {inner.Message}", inner)
    {
        StoryId = storyId;
    }

    public string StoryId { get; }
}

/// <summary>A variable could not be set, because the story does not declare it, or the value is not one ink holds.</summary>
public sealed class StoryVariableException : Exception
{
    public StoryVariableException(string storyId, string name, Exception inner)
        : base($"Story \"{storyId}\" could not set the variable \"{name}\": {inner.Message}", inner)
    {
        StoryId = storyId;
        Name = name;
    }

    public string StoryId { get; }

    public string Name { get; }
}
