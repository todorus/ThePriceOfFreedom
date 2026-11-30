using InteractiveFiction.World.Models;

namespace InteractiveFiction.Characters.Models;

/// <summary>The world names no player character, so the game does not know where the player is.</summary>
public sealed record NoPlayerCharacter : WorldWarning
{
    public override string Message => "The world has no player character, so the game does not know where the player is.";
}

/// <summary>The player character is not one of the world's characters.</summary>
public sealed record UnknownPlayerCharacter(CharacterId Character) : WorldWarning
{
    public override string Message =>
        $"The player character \"{Character}\" is not one of the world's characters; add it to the characters.";
}
