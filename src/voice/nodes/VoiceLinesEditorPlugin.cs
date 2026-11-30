#if TOOLS
#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Characters.Authoring;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Voice.Dto;
using InteractiveFiction.Voice.Models;

namespace InteractiveFiction.Voice.Nodes;

/// <summary>
/// The Voice Lines main screen's plugin. It reads the story's ink source (<see cref="InkSourceScanner"/>) and the
/// characters' barks from the character registry, builds the voice actors' <see cref="VoiceScript"/>, the
/// <see cref="BarkIntegrationReport"/> and the principals' <see cref="DialogueScript"/>, and hands them to the
/// <see cref="VoiceLinesScreen"/> through
/// <see cref="VoiceLinesRead"/>. It reads them again whenever files change or a resource is saved, and writes the
/// exports the screen asks for. Which story and registry it reads are project settings under <c>voice_lines/</c>.
/// </summary>
[Tool]
public partial class VoiceLinesEditorPlugin : EditorPlugin
{
    /// <summary>The story whose ink source is read, with the files it includes.</summary>
    public const string StoryRootSetting = "voice_lines/story_root";

    /// <summary>The <see cref="CharacterRegistryResource"/> whose characters' barks are checked.</summary>
    public const string RegistrySetting = "voice_lines/character_registry";

    /// <summary>Files the story includes that are left out, relative to the story's folder.</summary>
    public const string ExcludedSetting = "voice_lines/excluded";

    /// <summary>Where the last export went, so the next one starts there.</summary>
    public const string ExportFolderSetting = "voice_lines/export_folder";

    private const string DefaultStoryRoot = "res://content/stories/story/story.ink";
    private const string LegacyStoryRoot = "res://content/stories/the_cover_up/story.ink";
    private const string DefaultRegistry = "res://content/characters/character_registry.tres";
    private static readonly string[] DefaultExcluded = ["barks.ink"];
    private const string DefaultExportFolder = "res://voice_lines";

    /// <summary>The folder under an export folder that holds the voice actors' sheets, one per role.</summary>
    public const string SheetsFolder = "va";

    /// <summary>The folder under an export folder that holds every line of each principal, one sheet per role.</summary>
    public const string DialogueFolder = DialogueScript.FolderName;

    /// <summary>The file name of the exported integration report.</summary>
    public const string ReportFileName = "bark_integration.csv";

    /// <summary>The story and the characters were read again.</summary>
    [Signal] public delegate void VoiceLinesReadEventHandler(VoiceLinesDto lines);

    /// <summary>The settings, when the plugin starts and whenever they change.</summary>
    [Signal] public delegate void SettingsReadEventHandler(
        string storyRoot, string registry, string[] excluded, string exportFolder);

    /// <summary>What an export or a read wrote or ran into, for people.</summary>
    [Signal] public delegate void MessageEventHandler(string text, bool isError);

    private VoiceLinesScreen? _screen;
    private EditorFileSystem? _fileSystem;
    private VoiceLinesDto _lines = new();
    private bool _readQueued;

    public override void _EnterTree()
    {
        Define(StoryRootSetting, DefaultStoryRoot, Variant.Type.String, PropertyHint.File, "*.ink");
        Define(RegistrySetting, DefaultRegistry, Variant.Type.String, PropertyHint.File, "*.tres,*.res");
        Define(ExcludedSetting, DefaultExcluded, Variant.Type.PackedStringArray, PropertyHint.None, "");
        Define(ExportFolderSetting, DefaultExportFolder, Variant.Type.String, PropertyHint.Dir, "");

        _screen = new VoiceLinesScreen { Visible = false };
        VoiceLinesRead += _screen.OnVoiceLinesRead;
        SettingsRead += _screen.OnSettingsRead;
        Message += _screen.OnMessage;
        _screen.RefreshRequested += QueueRead;
        _screen.SettingsEdited += OnSettingsEdited;
        _screen.SheetsExportRequested += OnSheetsExportRequested;
        _screen.DialogueExportRequested += OnDialogueExportRequested;
        _screen.ReportExportRequested += OnReportExportRequested;
        EditorInterface.Singleton.GetEditorMainScreen().AddChild(_screen);

        _fileSystem = EditorInterface.Singleton.GetResourceFilesystem();
        _fileSystem.FilesystemChanged += QueueRead;
        ResourceSaved += OnResourceSaved;

        // A project may have saved the previous default. Migrate only that exact path;
        // writers' custom story roots remain their choice.
        if (StoryRoot == LegacyStoryRoot)
        {
            ProjectSettings.SetSetting(StoryRootSetting, DefaultStoryRoot);
            SaveSettings();
        }
        EmitSettings();
        QueueRead();
    }

    public override void _ExitTree()
    {
        ResourceSaved -= OnResourceSaved;
        if (_fileSystem is not null)
        {
            _fileSystem.FilesystemChanged -= QueueRead;
            _fileSystem = null;
        }
        if (_screen is not null)
        {
            VoiceLinesRead -= _screen.OnVoiceLinesRead;
            SettingsRead -= _screen.OnSettingsRead;
            Message -= _screen.OnMessage;
            _screen.RefreshRequested -= QueueRead;
            _screen.SettingsEdited -= OnSettingsEdited;
            _screen.SheetsExportRequested -= OnSheetsExportRequested;
            _screen.DialogueExportRequested -= OnDialogueExportRequested;
            _screen.ReportExportRequested -= OnReportExportRequested;
            _screen.QueueFree();
            _screen = null;
        }
    }

    public override bool _HasMainScreen() => true;

    public override string _GetPluginName() => "Voice Lines";

    public override Texture2D _GetPluginIcon() =>
        EditorInterface.Singleton.GetEditorTheme().GetIcon("AudioStreamPlayer", "EditorIcons");

    public override void _MakeVisible(bool visible)
    {
        if (_screen is null)
            return;
        _screen.Visible = visible;
        if (visible)
            QueueRead();
    }

    /// <summary>Gives a setting its default and its hint, so it shows in Project Settings with a file picker.</summary>
    private static void Define(string name, Variant value, Variant.Type type, PropertyHint hint, string hintText)
    {
        if (!ProjectSettings.HasSetting(name))
            ProjectSettings.SetSetting(name, value);
        ProjectSettings.SetInitialValue(name, value);
        ProjectSettings.AddPropertyInfo(new Godot.Collections.Dictionary
        {
            ["name"] = name,
            ["type"] = (int)type,
            ["hint"] = (int)hint,
            ["hint_string"] = hintText,
        });
    }

    private static string StoryRoot => (string)ProjectSettings.GetSetting(StoryRootSetting, DefaultStoryRoot);
    private static string Registry => (string)ProjectSettings.GetSetting(RegistrySetting, DefaultRegistry);
    private static string[] Excluded => (string[])ProjectSettings.GetSetting(ExcludedSetting, DefaultExcluded);
    private static string ExportFolder => (string)ProjectSettings.GetSetting(ExportFolderSetting, DefaultExportFolder);

    private void EmitSettings() => EmitSignal(SignalName.SettingsRead, StoryRoot, Registry, Excluded, ExportFolder);

    private void OnSettingsEdited(string storyRoot, string registry, string[] excluded)
    {
        ProjectSettings.SetSetting(StoryRootSetting, storyRoot.Trim());
        ProjectSettings.SetSetting(RegistrySetting, registry.Trim());
        ProjectSettings.SetSetting(ExcludedSetting,
            excluded.Select(file => file.Trim()).Where(file => file.Length > 0).ToArray());
        SaveSettings();
        EmitSettings();
        QueueRead();
    }

    private void SaveSettings()
    {
        var error = ProjectSettings.Save();
        if (error != Error.Ok)
            EmitSignal(SignalName.Message, $"Could not save the project settings: {error}.", true);
    }

    private void OnResourceSaved(Resource resource) => QueueRead();

    // Files change in bursts (an import, a save of several resources), so they are read once the burst is over.
    private void QueueRead()
    {
        if (_readQueued)
            return;
        _readQueued = true;
        Callable.From(Read).CallDeferred();
    }

    private void Read()
    {
        _readQueued = false;

        var catalog = ReadCatalog(Registry, out var registryProblem);
        var scan = InkSourceScanner.Scan(StoryRoot, ReadText, Excluded);
        var script = VoiceScript.Read(scan, catalog.Ids);
        if (registryProblem is not null)
            script = script with { Warnings = script.Warnings.Insert(0, registryProblem) };

        _lines = new VoiceLinesDto
        {
            Script = script,
            Report = BarkIntegrationReport.Build(script, catalog),
            Dialogue = DialogueScript.Read(scan),
        };
        EmitSignal(SignalName.VoiceLinesRead, _lines);
    }

    private static string? ReadText(string path) =>
        FileAccess.FileExists(path) ? FileAccess.GetFileAsString(path) : null;

    /// <summary>
    /// The barks of every character in the registry. A bark lists its recordings in <c>Clips</c>; one whose file is
    /// gone loads as an empty slot, so the bark's own file is asked which recordings it names.
    /// </summary>
    private static BarkCatalog ReadCatalog(string path, out string? problem)
    {
        problem = null;
        if (!ResourceLoader.Exists(path))
        {
            problem = $"The character registry \"{path}\" does not exist; set it above.";
            return new BarkCatalog([]);
        }
        if (ResourceLoader.Load(path) is not CharacterRegistryResource registry)
        {
            problem = $"\"{path}\" is not a character registry.";
            return new BarkCatalog([]);
        }

        var characters = ImmutableList.CreateBuilder<CharacterBarks>();
        foreach (var character in registry.Characters)
        {
            if (character is null || string.IsNullOrWhiteSpace(character.Id))
                continue;
            var barks = character.Barks.Where(bark => bark is not null).Select(ReadBark).ToImmutableList();
            characters.Add(new CharacterBarks(new CharacterId(character.Id), character.Name, barks));
        }
        return new BarkCatalog(characters.ToImmutable());
    }

    private static RegisteredBark ReadBark(AudioBarkResource bark)
    {
        var clips = ImmutableList.CreateBuilder<BarkClip>();
        var empty = 0;
        foreach (var clip in bark.Clips)
        {
            if (clip is null)
                empty++;
            else
                clips.Add(new BarkClip(clip.ResourcePath, clip.ResourcePath.Length == 0 ||
                                                          ResourceLoader.Exists(clip.ResourcePath)));
        }

        // A bark saved in its own file names its recordings as dependencies, even those that failed to load.
        var file = bark.ResourcePath.Split("::")[0];
        if (file.Length > 0 && file == bark.ResourcePath)
        {
            var loaded = clips.Select(clip => clip.Path).ToHashSet(StringComparer.Ordinal);
            foreach (var dependency in ResourceLoader.GetDependencies(file))
            {
                var dependencyPath = dependency.Split("::")[^1];
                if (dependencyPath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                    loaded.Contains(dependencyPath) || ResourceLoader.Exists(dependencyPath))
                    continue;
                clips.Add(new BarkClip(dependencyPath, false));
                empty = Math.Max(0, empty - 1);
            }
        }

        return new RegisteredBark(bark.Id, bark.ResourcePath, clips.ToImmutable(), empty);
    }

    private void OnSheetsExportRequested(string folder)
    {
        var script = _lines.Script;
        var sheets = folder.TrimEnd('/') + "/" + SheetsFolder;
        var written = new List<string>();
        try
        {
            Prepare(folder);
            Prepare(sheets, ignore: false);
            foreach (var role in script.Roles)
            {
                var path = sheets + "/" + VoiceScript.FileNameFor(role);
                Write(path, script.CsvFor(role));
                written.Add(path);
            }
        }
        catch (InvalidOperationException exception)
        {
            EmitSignal(SignalName.Message, exception.Message, true);
            return;
        }

        Remember(folder);
        EmitSignal(SignalName.Message, written.Count == 0
            ? "No line barks, so no sheets were written."
            : $"Wrote {written.Count} voice actor {(written.Count == 1 ? "sheet" : "sheets")} to {sheets}: " +
              string.Join(", ", script.Roles.Select(VoiceScript.FileNameFor)) + ".", false);
    }

    private void OnDialogueExportRequested(string folder)
    {
        var dialogue = _lines.Dialogue;
        var sheets = folder.TrimEnd('/') + "/" + DialogueFolder;
        try
        {
            Prepare(folder);
            Prepare(sheets, ignore: false);
            foreach (var role in dialogue.Roles)
                Write(sheets + "/" + DialogueScript.FileNameFor(role), dialogue.CsvFor(role));
        }
        catch (InvalidOperationException exception)
        {
            EmitSignal(SignalName.Message, exception.Message, true);
            return;
        }

        Remember(folder);
        EmitSignal(SignalName.Message, $"Wrote every line of {dialogue.Roles.Count} principals to {sheets}: " +
            string.Join(", ", dialogue.Roles.Select(role =>
                $"{DialogueScript.FileNameFor(role)} ({dialogue.LinesOf(role).Count})")) + ".", false);
    }

    private void OnReportExportRequested(string folder, bool includeUnused)
    {
        var path = folder.TrimEnd('/') + "/" + ReportFileName;
        try
        {
            Prepare(folder);
            Write(path, _lines.Report.ToCsv(includeUnused));
        }
        catch (InvalidOperationException exception)
        {
            EmitSignal(SignalName.Message, exception.Message, true);
            return;
        }

        Remember(folder);
        EmitSignal(SignalName.Message, $"Wrote the integration report to {path}.", false);
    }

    private void Remember(string folder)
    {
        if (folder == ExportFolder)
            return;
        ProjectSettings.SetSetting(ExportFolderSetting, folder);
        SaveSettings();
        EmitSettings();
    }

    /// <summary>
    /// Makes the folder. One inside the project gets a <c>.gdignore</c>, or Godot would import the sheets as
    /// translations, which they are not.
    /// </summary>
    private static void Prepare(string folder, bool ignore = true)
    {
        var global = ProjectSettings.GlobalizePath(folder);
        var error = DirAccess.MakeDirRecursiveAbsolute(global);
        if (error != Error.Ok && error != Error.AlreadyExists)
            throw new InvalidOperationException($"Could not make the folder {folder}: {error}.");

        var project = ProjectSettings.GlobalizePath("res://").TrimEnd('/');
        var inProject = folder.StartsWith("res://", StringComparison.Ordinal) ||
                        global.Replace('\\', '/').StartsWith(project + "/", StringComparison.Ordinal);
        var marker = global.TrimEnd('/') + "/.gdignore";
        if (ignore && inProject && !FileAccess.FileExists(marker))
            Write(marker, "");
    }

    private static void Write(string path, string text)
    {
        using var file = FileAccess.Open(ProjectSettings.GlobalizePath(path), FileAccess.ModeFlags.Write);
        if (file is null)
            throw new InvalidOperationException($"Could not write {path}: {FileAccess.GetOpenError()}.");
        file.StoreString(text.Length == 0 ? text : Csv.ByteOrderMark + text);
    }
}
#endif
