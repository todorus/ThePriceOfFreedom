using System.Collections.Immutable;
using System.Text.Json.Nodes;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Time.Models;

/// <summary>
/// Keeps the world's time in a save game: the section <c>time</c> holds <see cref="GameWorld.Now"/>, such as
/// <c>{"now": 4}</c>. Loading moves time from the world as it starts to the saved time.
/// </summary>
public sealed class TimeSaveIntegration : IWorldSaveIntegration
{
    public string Name => "time";

    public JsonObject Save(GameWorld world) => new() { ["now"] = world.Now };

    public WorldSaveLoaded Load(WorldTransaction transaction, JsonObject section)
    {
        if (section["now"] is not JsonValue value || !value.TryGetValue<uint>(out var now))
            return new WorldSaveLoaded(transaction, ["The saved time is not a whole number of 0 or more; time starts as it does in a new game."]);

        var advance = (long)now - transaction.World.Now;
        if (advance is > int.MaxValue or < int.MinValue)
            return new WorldSaveLoaded(transaction, [$"The saved time {now} is too far from the start; time starts as it does in a new game."]);

        return WorldSaveLoaded.Clean(transaction.AdvanceTime((int)advance));
    }
}
