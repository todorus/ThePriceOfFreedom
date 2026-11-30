using InteractiveFiction.Characters.Models;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Dialog.Models;

/// <summary>
/// <paramref name="Character"/> comes on stage without speaking: they join the dialogue's cast, at the end, unless they
/// are in it already.
/// </summary>
public sealed record EnterStage(CharacterId Character) : IStoryDirection
{
    public override string ToString() => $"enter_stage(\"{Character.Value}\")";
}

/// <summary>Everyone on stage leaves it: the dialogue's cast is empty until someone speaks again.</summary>
public sealed record ClearStage : IStoryDirection
{
    public override string ToString() => "clear_stage()";
}

/// <summary>
/// <paramref name="Character"/> leaves the stage: they are no longer in the dialogue's cast, until they speak again.
/// </summary>
public sealed record ExitStage(CharacterId Character) : IStoryDirection
{
    public override string ToString() => $"exit_stage(\"{Character.Value}\")";
}
