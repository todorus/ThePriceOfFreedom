#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Chapters.Dto;
using InteractiveFiction.Chapters.Events;
using InteractiveFiction.Chapters.Models;
using InteractiveFiction.Characters.Authoring;

namespace InteractiveFiction.Chapters.Nodes;

/// <summary>
/// The screen that closes a chapter, written <c>POWERSHIFT</c>: the root of
/// <c>scenes/chapters/power_shift_screen.tscn</c>. It reads each of <see cref="StoryScreenNode.Characters"/>' power
/// at the chapter's start and now (<see cref="CharacterPowers"/>), hands them to its list with each character's head
/// as their image, and plays its animation, while every entry fills its bar from the one to the other. The story goes
/// on once the animation has finished.
/// </summary>
/// <remarks>
/// In its scene: <see cref="PowerShiftedEventHandler"/> → the list's <see cref="CharacterPowersNode.ShowPowers"/>,
/// <c>Opened</c> → <c>AnimationPlayer.play</c> with the extra argument <c>"shift"</c>, and
/// <c>AnimationPlayer.animation_finished</c> → <see cref="StoryScreenNode.OnAnimationFinished"/>.
/// </remarks>
[GlobalClass]
public partial class PowerShiftScreenNode : StoryScreenNode
{
    /// <summary>Every character's power over the chapter, in order, with the image to show them by.</summary>
    [Signal] public delegate void PowerShiftedEventHandler(CharacterPowersDto powers);

    protected override bool Shows(IStoryScreen screen) => screen is PowerShift;

    protected override void Begin(StoryScreenShownEvent shown) =>
        RequestVariables(CharacterPowers.Variables(CharacterIds()));

    protected override void OnRead(ImmutableDictionary<string, object?> values)
    {
        var reading = CharacterPowers.Read(CharacterIds(), values);
        Warn(reading.Warnings);

        var images = new Dictionary<string, Texture2D?>();
        foreach (var character in Characters.Where(character => character is not null))
        {
            images[character.Id] = character.Representation?.Head;
            if (character.Representation?.Head is null)
                GD.PushWarning($"{Name}: the character '{character.Id}' has no head sprite, so their power is shown without an image.");
        }

        var powers = reading.Powers
            .Select(power => new CharacterPowerDto
            {
                Image = images.GetValueOrDefault(power.Character.Value),
                Value = power,
            })
            .ToImmutableList();
        EmitSignal(SignalName.PowerShifted, new CharacterPowersDto { Value = powers });
        Open();
    }
}
