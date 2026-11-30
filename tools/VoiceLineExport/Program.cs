using System.Text;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Voice.Models;

// Writes <out>/dialogue/<role>.csv: every line each principal says in the story, with its location, source and
// paragraph. See src/voice/docs/voice-lines.md.

const string usage = """
    Usage: dotnet run --project tools/VoiceLineExport [-- options]

      --story <path>     The root .ink file; the files it includes are read too.
                         Default: content/stories/story/story.ink
      --out <folder>     Where the dialogue/ folder of sheets is written. Default: voice_lines
      --exclude <file>   An included file to leave out, relative to the story's folder. Repeatable.
                         Default: barks.ink
      --role <id>        A character to write a sheet for. Repeatable.
                         Default: mechanic, courier, heiress, father, treasurer, shepard

    Relative paths are read from the repository root.
    """;

var root = FindProjectRoot(Directory.GetCurrentDirectory()) ?? FindProjectRoot(AppContext.BaseDirectory);
if (root is null)
{
    Console.Error.WriteLine("Could not find the project: run this inside the repository (it looks for project.godot).");
    return 1;
}

var story = "content/stories/story/story.ink";
var output = "voice_lines";
var excluded = new List<string>();
var roles = new List<CharacterId>();

for (var index = 0; index < args.Length; index++)
{
    var option = args[index];
    if (option is "-h" or "--help")
    {
        Console.WriteLine(usage);
        return 0;
    }
    var known = option is "--story" or "--out" or "--exclude" or "--role";
    if (!known || index + 1 >= args.Length)
    {
        Console.Error.WriteLine(known ? $"{option} needs a value." : $"Unknown option \"{option}\".");
        Console.Error.WriteLine(usage);
        return 2;
    }

    var value = args[++index];
    switch (option)
    {
        case "--story": story = value; break;
        case "--out": output = value; break;
        case "--exclude": excluded.Add(value); break;
        case "--role": roles.Add(new CharacterId(value.Trim().ToLowerInvariant())); break;
    }
}
if (excluded.Count == 0)
    excluded.Add("barks.ink");

var storyPath = Path.GetFullPath(story, root);
var outputPath = Path.GetFullPath(output, root);

var scan = InkSourceScanner.Scan(storyPath.Replace('\\', '/'), path => File.Exists(path) ? File.ReadAllText(path) : null,
    excluded);
foreach (var warning in scan.Warnings)
    Console.Error.WriteLine($"warning: {warning}");
if (scan.Paragraphs.IsEmpty)
{
    Console.Error.WriteLine($"No lines were read from \"{storyPath}\".");
    return 1;
}

var script = DialogueScript.Read(scan, roles.Count > 0 ? roles : null);
var sheets = Path.Combine(outputPath, DialogueScript.FolderName);
Directory.CreateDirectory(sheets);

// Godot imports a CSV inside the project as translations, and fails on these; .gdignore keeps it out.
if (IsInside(outputPath, root) && !string.Equals(Path.TrimEndingDirectorySeparator(outputPath),
        Path.TrimEndingDirectorySeparator(root), StringComparison.Ordinal))
    File.WriteAllText(Path.Combine(outputPath, ".gdignore"), "");

var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
foreach (var role in script.Roles)
{
    var path = Path.Combine(sheets, DialogueScript.FileNameFor(role));
    File.WriteAllText(path, script.CsvFor(role), utf8WithBom);
    var count = script.LinesOf(role).Count;
    var shown = IsInside(path, root) ? Path.GetRelativePath(root, path) : path;
    Console.WriteLine($"{shown}: {count} {(count == 1 ? "line" : "lines")}");
}
return 0;

static string? FindProjectRoot(string from)
{
    for (var folder = new DirectoryInfo(from); folder is not null; folder = folder.Parent)
        if (File.Exists(Path.Combine(folder.FullName, "project.godot")))
            return folder.FullName;
    return null;
}

static bool IsInside(string path, string folder)
{
    var relative = Path.GetRelativePath(folder, path);
    return relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
           !Path.IsPathRooted(relative);
}
