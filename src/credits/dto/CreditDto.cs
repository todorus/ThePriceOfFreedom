#nullable enable

using System.Collections.Immutable;
using Godot;
using InteractiveFiction.Credits.Models;

namespace InteractiveFiction.Credits.Dto;

/// <summary>
/// Carries one person's page of the credits: who they are, the pairs of an image and a sound it shows in turn, and
/// which side the images are on.
/// </summary>
public partial class CreditDto : RefCounted
{
    public Credit Value { get; set; } = new("", "");

    public ImmutableList<CreditPairDto> Pairs { get; set; } = [];

    /// <summary>Whether the page shows mirrored: its images on the left and its text on the right.</summary>
    public bool Mirrored { get; set; }
}
