// Collects byte-for-byte copies of the authored bark sheets; the per-character files remain authoritative.
const string usage = "Usage: dotnet run --project tools/CollectBarkSheets";
if (args.Length == 1 && args[0] is "--help" or "-h")
{
    Console.WriteLine(usage);
    Console.WriteLine("Copies character CSVs into content/characters/bark_sheets/ (ignored by Git).");
    return 0;
}
if (args.Length != 0)
{
    Console.Error.WriteLine(usage);
    return 2;
}

var root = FindProjectRoot(Directory.GetCurrentDirectory()) ?? FindProjectRoot(AppContext.BaseDirectory);
if (root is null)
{
    Console.Error.WriteLine("Could not find the project (it looks for project.godot).");
    return 1;
}

try
{
    var characters = Path.Combine(root, "content", "characters");
    var destination = Path.Combine(characters, "bark_sheets");
    var sources = new List<(string Source, string Name)>();
    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    // Search only the authored role folders, never the generated collection.
    foreach (var role in Directory.GetDirectories(characters).Order(StringComparer.Ordinal))
    {
        if (string.Equals(Path.GetFileName(role), "bark_sheets", StringComparison.OrdinalIgnoreCase))
            continue;
        var sheets = Path.Combine(role, "bark_sheets");
        if (!Directory.Exists(sheets))
            continue;
        foreach (var source in CsvFiles(sheets).Order(StringComparer.Ordinal))
        {
            var name = $"{Path.GetFileName(role)}_{Path.GetFileName(source)}";
            if (!names.Add(name))
                throw new IOException($"Multiple source sheets would produce the same filename: {name}");
            sources.Add((source, name));
        }
    }

    if (sources.Count == 0)
    {
        Console.Error.WriteLine("No character bark sheet CSVs found; the existing collection was left untouched.");
        return 1;
    }

    Directory.CreateDirectory(destination);
    File.WriteAllText(Path.Combine(destination, ".gdignore"), "");
    foreach (var (source, name) in sources)
    {
        File.Copy(source, Path.Combine(destination, name), overwrite: true);
        Console.WriteLine(Path.GetRelativePath(root, Path.Combine(destination, name)));
    }

    // Prune only after every source was copied successfully. Non-CSV files are preserved.
    var expected = sources.Select(source => source.Name).ToHashSet(StringComparer.Ordinal);
    foreach (var stale in CsvFiles(destination))
    {
        if (expected.Contains(Path.GetFileName(stale)))
            continue;
        File.Delete(stale);
        Console.WriteLine($"Removed stale copy: {Path.GetRelativePath(root, stale)}");
    }
    Console.WriteLine($"Collected {sources.Count} CSV files.");
    return 0;
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Could not collect bark sheets: {error.Message}");
    return 1;
}

static IEnumerable<string> CsvFiles(string directory) =>
    Directory.EnumerateFiles(directory).Where(path =>
        string.Equals(Path.GetExtension(path), ".csv", StringComparison.OrdinalIgnoreCase));

static string? FindProjectRoot(string from)
{
    for (var folder = new DirectoryInfo(from); folder is not null; folder = folder.Parent)
        if (File.Exists(Path.Combine(folder.FullName, "project.godot")))
            return folder.FullName;
    return null;
}
