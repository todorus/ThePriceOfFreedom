namespace InteractiveFiction.Story.Models;

/// <summary>
/// Something a read tells whoever shows the story, without changing the world, such as a character leaving the
/// stage. A feature defines its own directions in its <c>models/</c> folder and binds the ink functions that give them
/// with <see cref="StoryRuntime.Direct"/>; the story feature
/// only carries them, in the order they were given, to the next thing the story shows.
/// </summary>
public interface IStoryDirection;
