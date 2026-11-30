namespace InteractiveFiction.Characters.Models;

/// <summary>The id of the <see cref="Player"/> in the game world. The world holds one, under <see cref="Player.TheId"/>.</summary>
public readonly record struct PlayerId(string Value)
{
    public override string ToString() => Value;
}
