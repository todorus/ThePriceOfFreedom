#nullable enable

using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Chapters.Events;
using InteractiveFiction.Chapters.Models;

namespace InteractiveFiction.Chapters.Nodes;

/// <summary>
/// The screen that opens a chapter, written <c>CHAPTER &lt;NUMBER&gt;: &lt;TITLE&gt;</c>: the root of
/// <c>scenes/chapters/chapter_screen.tscn</c>. It hands the chapter's line and title to its labels and plays the
/// opening animation. As the chapter opens it records each of <see cref="StoryScreenNode.Characters"/>' power, so the
/// power shift at the chapter's end shows how far it moved: <c>&lt;id&gt;_power</c> is copied into
/// <c>&lt;id&gt;_power_at_chapter_start</c>. The story goes on once the animation has finished and the record is
/// written. A power the story does not hold is not recorded, with a warning; the story goes on all the same.
/// </summary>
/// <remarks>
/// In its scene: <see cref="ChapterChangedEventHandler"/> → the chapter's <c>Label.set_text</c>,
/// <see cref="TitleChangedEventHandler"/> → the title's <c>Label.set_text</c>, <c>Opened</c> →
/// <c>AnimationPlayer.play</c> with the extra argument <c>"open"</c>, and <c>AnimationPlayer.animation_finished</c> →
/// <see cref="StoryScreenNode.OnAnimationFinished"/>.
/// </remarks>
[GlobalClass]
public partial class ChapterScreenNode : StoryScreenNode
{
    /// <summary>The chapter's line, such as <c>CHAPTER 1</c>.</summary>
    [Signal] public delegate void ChapterChangedEventHandler(string chapter);

    /// <summary>The chapter's title, shown on the line under it.</summary>
    [Signal] public delegate void TitleChangedEventHandler(string title);

    protected override bool Shows(IStoryScreen screen) => screen is ChapterHeading;

    protected override void Begin(StoryScreenShownEvent shown)
    {
        var heading = (ChapterHeading)shown.Screen;
        EmitSignal(SignalName.ChapterChanged, heading.Heading);
        EmitSignal(SignalName.TitleChanged, heading.Title);
        Open();

        var characters = CharacterIds();
        if (!characters.IsEmpty)
            RequestVariables(characters.Select(PowerVariables.Current).ToImmutableList());
    }

    protected override void OnRead(ImmutableDictionary<string, object?> values)
    {
        var (writes, warnings) = ChapterRecord.Writes(CharacterIds(), values);
        Warn(warnings);
        if (!writes.IsEmpty)
            WriteVariables(writes);
    }
}
