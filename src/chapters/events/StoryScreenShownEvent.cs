using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Chapters.Models;

namespace InteractiveFiction.Chapters.Events;

/// <summary>
/// The line of <paramref name="Turn"/> of the story <paramref name="StoryId"/> is a screen of its own, such as a
/// <see cref="ChapterHeading"/> or a <see cref="PowerShift"/>, and the dialog waits for it. The node that shows that
/// kind of screen answers with exactly one <see cref="StoryScreenFinishedEvent"/> for the same story and turn once it
/// is done; the story goes on only then.
/// </summary>
public sealed record StoryScreenShownEvent(string StoryId, int Turn, IStoryScreen Screen) : IDomainEvent;
