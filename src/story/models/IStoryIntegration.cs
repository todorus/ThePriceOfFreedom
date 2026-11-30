namespace InteractiveFiction.Story.Models;

/// <summary>
/// What one feature lets stories do: the ink external functions it binds. Each feature that stories can read or
/// change implements one in its own <c>models/</c> folder, next to its world extensions, so the story feature
/// never knows a feature.
/// </summary>
public interface IStoryIntegration
{
    /// <summary>The feature's name, for telemetry, such as <c>items</c>.</summary>
    string Name { get; }

    /// <summary>Binds every function of the feature to the story.</summary>
    /// <exception cref="InvalidOperationException">One of the functions is already bound.</exception>
    void Register(StoryRuntime runtime);
}
