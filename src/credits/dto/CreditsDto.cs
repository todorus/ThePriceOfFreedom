#nullable enable

using System.Collections.Immutable;
using Godot;

namespace InteractiveFiction.Credits.Dto;

/// <summary>Carries the people in the credits, a page each, in order, from the credits screen to its list, roll and voice.</summary>
public partial class CreditsDto : RefCounted
{
    public ImmutableList<CreditDto> Value { get; set; } = [];
}
