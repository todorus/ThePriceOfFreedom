using System.Globalization;
using System.Text.RegularExpressions;

namespace InteractiveFiction.Chapters.Models;

/// <summary>A line of the story that is shown as a screen of its own rather than as a line of the dialog.</summary>
public interface IStoryScreen;

/// <summary>
/// The screen that opens a chapter, written <c>CHAPTER &lt;NUMBER&gt;: &lt;TITLE&gt;</c>: it reads <c>CHAPTER
/// &lt;NUMBER&gt;</c> with the title on the line under it.
/// </summary>
/// <param name="Number">The chapter's number, as written.</param>
/// <param name="Title">The chapter's title, trimmed.</param>
public sealed record ChapterHeading(int Number, string Title) : IStoryScreen
{
    /// <summary>The chapter's line, as the screen shows it: <c>CHAPTER 1</c>.</summary>
    public string Heading => $"CHAPTER {Number.ToString(CultureInfo.InvariantCulture)}";
}

/// <summary>The screen that closes a chapter, written <c>POWERSHIFT</c>: how the characters' power has moved.</summary>
public sealed record PowerShift : IStoryScreen
{
    public static PowerShift Instance { get; } = new();
}

/// <summary>A line that starts like a screen but cannot be read as one, for <paramref name="Reason"/>.</summary>
public sealed record MalformedScreen(string Reason) : IStoryScreen;

/// <summary>
/// Reads the story's lines that are screens: <c>CHAPTER &lt;NUMBER&gt;: &lt;TITLE&gt;</c> and <c>POWERSHIFT</c>.
/// </summary>
/// <remarks>
/// The line is trimmed first. <c>CHAPTER</c> and <c>POWERSHIFT</c> are in capitals; the space after the colon is
/// optional and the title is required. <c>POWERSHIFT</c> stands alone on its line. A line that starts with
/// <c>CHAPTER</c> and a space, or with <c>POWERSHIFT</c>, but does not follow the format is a
/// <see cref="MalformedScreen"/>, so a typo shows up rather than being read as narration silently.
/// </remarks>
public static partial class StoryScreens
{
    public const string ChapterKeyword = "CHAPTER";
    public const string PowerShiftKeyword = "POWERSHIFT";

    [GeneratedRegex(@"^CHAPTER\s+(?<number>\d+)\s*:\s*(?<title>.*)$", RegexOptions.Singleline)]
    private static partial Regex Chapter();

    /// <summary>The screen the line is; <c>null</c> when it is an ordinary line.</summary>
    public static IStoryScreen? Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var line = text.Trim();
        if (line.StartsWith(PowerShiftKeyword, StringComparison.Ordinal))
            return line.Length == PowerShiftKeyword.Length
                ? PowerShift.Instance
                : new MalformedScreen($"{PowerShiftKeyword} stands alone on its line, but \"{line}\" has more on it.");

        if (!line.StartsWith(ChapterKeyword + " ", StringComparison.Ordinal) &&
            !line.StartsWith(ChapterKeyword + "\t", StringComparison.Ordinal))
            return null;

        var match = Chapter().Match(line);
        if (!match.Success)
            return new MalformedScreen(
                $"\"{line}\" is not {ChapterKeyword} <NUMBER>: <TITLE>, with a whole number and a colon.");

        if (!int.TryParse(match.Groups["number"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            return new MalformedScreen($"\"{line}\" has a chapter number too large to read.");

        var title = match.Groups["title"].Value.Trim();
        return title.Length == 0
            ? new MalformedScreen($"\"{line}\" has no title after the colon.")
            : new ChapterHeading(number, title);
    }
}
