#nullable enable

using Godot;

namespace InteractiveFiction.Credits.Dto;

/// <summary>Carries one pair of a person's page: its image and sound, the least time it shows and the pause after it.</summary>
public partial class CreditPairDto : RefCounted
{
    public Texture2D? Image { get; set; }

    public AudioStream? Sound { get; set; }

    public float MinimumSeconds { get; set; }

    public float Delay { get; set; }
}
