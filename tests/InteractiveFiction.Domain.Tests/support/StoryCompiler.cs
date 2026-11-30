using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Domain.Tests.support;

/// <summary>Compiles ink source into a <see cref="StoryRuntime"/>, as inky's JSON export would.</summary>
internal static class StoryCompiler
{
    // Ink also initializes its native-operation table lazily. Warm it before xUnit starts parallel
    // tests, including tests that load an export without going through this compiler helper.
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void InitializeInkRuntime() => Ink.Runtime.NativeFunctionCall.CallWithName("<");

    // Ink's compiler lazily fills static parser tables without locking, so tests running in parallel must not
    // compile at the same time. The game never compiles.
    private static readonly object CompileLock = new();

    /// <summary>The compiled JSON of the source. Compiler errors fail the test with their message.</summary>
    /// <param name="source">The ink.</param>
    /// <param name="includes">Where the files the source <c>INCLUDE</c>s are; without it, a source cannot include any.</param>
    public static string Json(string source, string? includes = null)
    {
        var errors = new List<string>();
        var compiler = new Ink.Compiler(source, new Ink.Compiler.Options
        {
            errorHandler = (message, type) =>
            {
                if (type == Ink.ErrorType.Error)
                    errors.Add(message);
            },
            fileHandler = includes is null ? null : new IncludeHandler(includes),
        });
        Ink.Runtime.Story story;
        lock (CompileLock)
            story = compiler.Compile();
        if (errors.Count > 0 || story is null)
            throw new InvalidOperationException("The test story does not compile: " + string.Join("; ", errors));

        return story.ToJson();
    }

    public static StoryRuntime Runtime(string source, string id = "test") => new(id, Json(source));

    /// <summary>Reads every line until the story waits for a choice or ends, threading the world through.</summary>
    public static IReadOnlyList<StoryRead> ReadAll(
        this StoryRuntime runtime, InteractiveFiction.World.Models.GameWorld world, long revision = 0)
    {
        var reads = new List<StoryRead>();
        while (runtime.CanContinue)
        {
            var read = runtime.Read(world, revision);
            world = read.Transaction.World;
            reads.Add(read);
        }
        return reads;
    }

    /// <summary>The non-empty lines of the reads, joined by a newline.</summary>
    public static string Text(this IEnumerable<StoryRead> reads) =>
        string.Join("\n", reads.Select(read => read.Text).Where(text => text.Length > 0));

    /// <summary>Finds included files in one directory, as inky does next to the story it exports.</summary>
    private sealed class IncludeHandler(string directory) : Ink.IFileHandler
    {
        public string ResolveInkFilename(string includeName) => Path.Combine(directory, includeName);

        public string LoadInkFileContents(string fullFilename) => File.ReadAllText(fullFilename);
    }
}
