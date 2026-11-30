namespace InteractiveFiction.Story.Models;

/// <summary>What <see cref="StoryImporter.Import"/> made of a file: a story to play, or why there is none.</summary>
public abstract record StoryImportResult;

/// <summary>The JSON is a story the game can play.</summary>
public sealed record StoryImportSucceeded(ImportedStory Story) : StoryImportResult;

/// <summary>The JSON is not a story the game can play; <paramref name="Reason"/> says why, for the writer.</summary>
public sealed record StoryImportFailed(string Reason) : StoryImportResult;

/// <summary>
/// Checks a story a writer exported from inky before the game plays it. Pure and safe to run off the main thread:
/// it loads the JSON into a throw-away <see cref="StoryRuntime"/>, which parses it the same way the game will.
/// </summary>
public static class StoryImporter
{
    /// <summary>Starts the id of every imported story, so telemetry tells it apart from the game's own stories.</summary>
    public const string IdPrefix = "import:";

    /// <summary>The id of the story imported from <paramref name="path"/>: its file name, without the folders.</summary>
    public static string IdFor(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        var normalized = path.Replace('\\', '/').TrimEnd('/');
        var name = normalized[(normalized.LastIndexOf('/') + 1)..];
        return IdPrefix + (name.Length > 0 ? name : path);
    }

    /// <summary>Checks that <paramref name="json"/> is a story the game can play. Never throws for bad JSON.</summary>
    /// <exception cref="ArgumentException"><paramref name="id"/> is empty.</exception>
    public static StoryImportResult Import(string id, string json)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);

        if (string.IsNullOrWhiteSpace(json?.TrimStart('﻿')))
            return new StoryImportFailed($"Story \"{id}\" is empty.");

        try
        {
            _ = new StoryRuntime(id, json);
        }
        catch (StoryLoadException exception)
        {
            return new StoryImportFailed(exception.Message);
        }

        return new StoryImportSucceeded(new ImportedStory(id, json));
    }
}
