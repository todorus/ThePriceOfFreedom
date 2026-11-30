using InteractiveFiction.Characters.Models;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Dialog.Models;

/// <summary>
/// What stories can do with the stage, the characters shown beside the dialog: bring one character on, have one leave,
/// or clear it. Characters also come on stage by speaking (<see cref="DialogCast"/>). No function changes the world;
/// each gives a direction (<see cref="EnterStage"/>, <see cref="ExitStage"/>, <see cref="ClearStage"/>) that takes
/// effect with the next line, choices or end the story shows. An unknown character fails the read.
/// </summary>
/// <remarks>
/// <code>
/// EXTERNAL enter_stage(character)
/// EXTERNAL exit_stage(character)
/// EXTERNAL clear_stage()
/// </code>
/// </remarks>
public sealed class StageStoryIntegration : IStoryIntegration
{
    public string Name => "stage";

    public void Register(StoryRuntime runtime)
    {
        runtime.Direct<string>("enter_stage", (world, character) => new EnterStage(world.Get<Character>(character).Id));
        runtime.Direct<string>("exit_stage", (world, character) => new ExitStage(world.Get<Character>(character).Id));
        runtime.Direct("clear_stage", _ => new ClearStage());
    }
}
