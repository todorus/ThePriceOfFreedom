#if TOOLS
#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Voice.Dto;
using InteractiveFiction.Voice.Models;

namespace InteractiveFiction.Voice.Nodes;

/// <summary>
/// The Voice Lines main screen. Two tabs: <b>VA Lines</b>, every barked line with its role, bark id, line and context,
/// which exports a sheet per role for the voice actors; and <b>Integration</b>, every character's barks with their
/// status, which exports a report for whoever puts the recordings in. Above the tabs, which story and character
/// registry are read. Fed by the <see cref="VoiceLinesEditorPlugin"/> through <see cref="OnVoiceLinesRead"/>,
/// <see cref="OnSettingsRead"/> and <see cref="OnMessage"/>; it asks the plugin to read, save settings and export
/// through its signals, and does no file work itself.
/// </summary>
[Tool]
public partial class VoiceLinesScreen : VBoxContainer
{
    /// <summary>The story and the characters should be read again.</summary>
    [Signal] public delegate void RefreshRequestedEventHandler();

    /// <summary>The settings were edited on the screen.</summary>
    [Signal] public delegate void SettingsEditedEventHandler(string storyRoot, string registry, string[] excluded);

    /// <summary>The voice actors' sheets should be written to <paramref name="folder"/>.</summary>
    [Signal] public delegate void SheetsExportRequestedEventHandler(string folder);

    /// <summary>Every line of each principal should be written to <paramref name="folder"/>.</summary>
    [Signal] public delegate void DialogueExportRequestedEventHandler(string folder);

    /// <summary>The integration report should be written to <paramref name="folder"/>.</summary>
    [Signal] public delegate void ReportExportRequestedEventHandler(string folder, bool includeUnused);

    private enum Export
    {
        Sheets,
        Dialogue,
        Report,
    }

    private static readonly string[] LineColumns = ["Role", "Bark Id", "Line", "Context", "Source"];
    private static readonly string[] ReportColumns =
        ["Character", "Bark Id", "Status", "Used", "Requested", "Variations", "Source", "Details"];

    private readonly LineEdit _storyRoot = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = "res://…/story.ink" };
    private readonly LineEdit _registry = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = "res://…/character_registry.tres" };
    private readonly LineEdit _excluded = new()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
        PlaceholderText = "barks.ink, other.ink",
        TooltipText = "Files the story includes that are left out, relative to the story's folder, separated by commas.",
    };
    private readonly Label _message = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };

    private readonly OptionButton _role = new() { TooltipText = "Show one role's lines" };
    private readonly Label _linesSummary = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Tree _lines = NewTable(LineColumns.Length);
    private readonly RichTextLabel _context = new()
    {
        BbcodeEnabled = true,
        SelectionEnabled = true,
        FitContent = true,
        CustomMinimumSize = new Vector2(0, 80),
        Text = "Select a line to read its context.",
    };
    private readonly Label _warningsTitle = new();
    private readonly ItemList _warnings = new() { CustomMinimumSize = new Vector2(0, 90), SizeFlagsVertical = SizeFlags.Fill };

    private readonly Label _reportSummary = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly CheckBox _showUnused = new() { Text = "Show unused", TooltipText = "Also list barks no line uses" };
    private readonly Tree _report = NewTable(ReportColumns.Length);

    private readonly EditorFileDialog _exportDialog = new()
    {
        FileMode = EditorFileDialog.FileModeEnum.OpenDir,
        Access = EditorFileDialog.AccessEnum.Filesystem,
    };
    private readonly EditorFileDialog _storyDialog = new()
    {
        FileMode = EditorFileDialog.FileModeEnum.OpenFile,
        Access = EditorFileDialog.AccessEnum.Resources,
        Filters = ["*.ink ; Ink story"],
        Title = "Pick the root story",
    };
    private readonly EditorFileDialog _registryDialog = new()
    {
        FileMode = EditorFileDialog.FileModeEnum.OpenFile,
        Access = EditorFileDialog.AccessEnum.Resources,
        Filters = ["*.tres, *.res ; Character registry"],
        Title = "Pick the character registry",
    };

    private VoiceLinesDto _data = new();
    private ImmutableList<BarkLine> _shown = [];
    private string _exportFolder = "res://";
    private Export _pendingExport;

    public VoiceLinesScreen()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var settings = new GridContainer { Columns = 3 };
        AddSetting(settings, "Story", _storyRoot, Browse(_storyDialog));
        AddSetting(settings, "Characters", _registry, Browse(_registryDialog));
        var refresh = new Button { Text = "Refresh", TooltipText = "Read the story and the characters again" };
        refresh.Pressed += () => EmitSignal(SignalName.RefreshRequested);
        AddSetting(settings, "Excluded", _excluded, refresh);
        AddChild(settings);
        AddChild(_message);
        foreach (var field in new[] { _storyRoot, _registry, _excluded })
        {
            field.TextSubmitted += _ => OnSettingsEdited();
            field.FocusExited += OnSettingsEdited;
        }
        _storyDialog.FileSelected += path =>
        {
            _storyRoot.Text = path;
            OnSettingsEdited();
        };
        _registryDialog.FileSelected += path =>
        {
            _registry.Text = path;
            OnSettingsEdited();
        };

        var tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        tabs.AddChild(LinesTab());
        tabs.AddChild(ReportTab());
        AddChild(tabs);

        _exportDialog.DirSelected += OnExportFolderPicked;
        AddChild(_exportDialog);
        AddChild(_storyDialog);
        AddChild(_registryDialog);
    }

    /// <summary>Shows what the plugin read: the barked lines and the integration report.</summary>
    public void OnVoiceLinesRead(VoiceLinesDto lines)
    {
        _data = lines;
        FillRoles();
        FillLines();
        FillWarnings();
        FillReport();
    }

    /// <summary>Shows the settings, as saved.</summary>
    public void OnSettingsRead(string storyRoot, string registry, string[] excluded, string exportFolder)
    {
        _storyRoot.Text = storyRoot;
        _registry.Text = registry;
        _excluded.Text = string.Join(", ", excluded);
        _exportFolder = exportFolder;
    }

    /// <summary>Shows what an export wrote, or what went wrong.</summary>
    public void OnMessage(string text, bool isError)
    {
        _message.Text = text;
        _message.Visible = text.Length > 0;
        var theme = EditorInterface.Singleton.GetEditorTheme();
        _message.AddThemeColorOverride("font_color",
            theme.GetColor(isError ? "error_color" : "success_color", "Editor"));
    }

    private static Tree NewTable(int columns) => new()
    {
        Columns = columns,
        ColumnTitlesVisible = true,
        HideRoot = true,
        SelectMode = Tree.SelectModeEnum.Row,
        SizeFlagsVertical = SizeFlags.ExpandFill,
    };

    private static void AddSetting(GridContainer grid, string label, LineEdit field, Button button)
    {
        grid.AddChild(new Label { Text = label });
        grid.AddChild(field);
        grid.AddChild(button);
    }

    private static Button Browse(EditorFileDialog dialog)
    {
        var button = new Button { Text = "…", TooltipText = dialog.Title };
        button.Pressed += () => dialog.PopupCenteredRatio(0.6f);
        return button;
    }

    private Control LinesTab()
    {
        var tab = new VBoxContainer { Name = "VA Lines" };
        var toolbar = new HBoxContainer();
        toolbar.AddChild(new Label { Text = "Role" });
        toolbar.AddChild(_role);
        toolbar.AddChild(_linesSummary);
        var export = new Button { Text = "Export VA sheets…", TooltipText = "Write a CSV per role: bark id, line, context" };
        export.Pressed += () => PickExportFolder(Export.Sheets);
        toolbar.AddChild(export);
        var dialogue = new Button
        {
            Text = "Export all lines…",
            TooltipText = "Write a CSV per principal with every line they say, barked or not: location, source, line, paragraph",
        };
        dialogue.Pressed += () => PickExportFolder(Export.Dialogue);
        toolbar.AddChild(dialogue);
        tab.AddChild(toolbar);
        _role.ItemSelected += _ => FillLines();
        _lines.ItemSelected += ShowContext;

        Titles(_lines, LineColumns);
        Fixed(_lines, 0, 110);
        Fixed(_lines, 1, 150);
        Expand(_lines, 2, 2);
        Expand(_lines, 3, 4);
        Fixed(_lines, 4, 220);

        var split = new VSplitContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        split.AddChild(_lines);
        var details = new VBoxContainer();
        details.AddChild(new Label { Text = "Context" });
        details.AddChild(_context);
        details.AddChild(_warningsTitle);
        details.AddChild(_warnings);
        split.AddChild(details);
        tab.AddChild(split);
        return tab;
    }

    private Control ReportTab()
    {
        var tab = new VBoxContainer { Name = "Integration" };
        var toolbar = new HBoxContainer();
        toolbar.AddChild(_reportSummary);
        toolbar.AddChild(_showUnused);
        var export = new Button { Text = "Export report…", TooltipText = $"Write {VoiceLinesEditorPlugin.ReportFileName}" };
        export.Pressed += () => PickExportFolder(Export.Report);
        toolbar.AddChild(export);
        tab.AddChild(toolbar);
        _showUnused.Toggled += _ => FillReport();

        Titles(_report, ReportColumns);
        Fixed(_report, 0, 150);
        Fixed(_report, 1, 150);
        Fixed(_report, 2, 140);
        Fixed(_report, 3, 60);
        Fixed(_report, 4, 100);
        Fixed(_report, 5, 90);
        Expand(_report, 6, 2);
        Expand(_report, 7, 3);
        tab.AddChild(_report);
        return tab;
    }

    private static void Titles(Tree tree, string[] titles)
    {
        for (var column = 0; column < titles.Length; column++)
        {
            tree.SetColumnTitle(column, titles[column]);
            tree.SetColumnTitleAlignment(column, HorizontalAlignment.Left);
            tree.SetColumnClipContent(column, true);
        }
        tree.CreateItem();
    }

    private static void Fixed(Tree tree, int column, int width)
    {
        tree.SetColumnExpand(column, false);
        tree.SetColumnCustomMinimumWidth(column, width);
    }

    private static void Expand(Tree tree, int column, int ratio)
    {
        tree.SetColumnExpand(column, true);
        tree.SetColumnExpandRatio(column, ratio);
    }

    private void OnSettingsEdited()
    {
        var excluded = _excluded.Text.Split(',').Select(file => file.Trim()).Where(file => file.Length > 0).ToArray();
        EmitSignal(SignalName.SettingsEdited, _storyRoot.Text, _registry.Text, excluded);
    }

    private void PickExportFolder(Export export)
    {
        _pendingExport = export;
        _exportDialog.Title = export switch
        {
            Export.Sheets => $"Export the VA sheets (into a \"{VoiceLinesEditorPlugin.SheetsFolder}\" folder)",
            Export.Dialogue => $"Export all lines (into a \"{VoiceLinesEditorPlugin.DialogueFolder}\" folder)",
            _ => $"Export {VoiceLinesEditorPlugin.ReportFileName}",
        };
        var folder = ProjectSettings.GlobalizePath(_exportFolder);
        DirAccess.MakeDirRecursiveAbsolute(folder);
        _exportDialog.CurrentDir = folder;
        _exportDialog.PopupCenteredRatio(0.6f);
    }

    private void OnExportFolderPicked(string folder)
    {
        var local = ProjectSettings.LocalizePath(folder);
        switch (_pendingExport)
        {
            case Export.Sheets:
                EmitSignal(SignalName.SheetsExportRequested, local);
                break;
            case Export.Dialogue:
                EmitSignal(SignalName.DialogueExportRequested, local);
                break;
            default:
                EmitSignal(SignalName.ReportExportRequested, local, _showUnused.ButtonPressed);
                break;
        }
    }

    private void FillRoles()
    {
        var selected = _role.Selected > 0 ? (string)_role.GetItemMetadata(_role.Selected) : "";
        _role.Clear();
        _role.AddItem($"All ({_data.Script.Lines.Count})");
        _role.SetItemMetadata(0, "");
        foreach (var role in _data.Script.Roles)
        {
            _role.AddItem($"{role.Value} ({_data.Script.LinesOf(role).Count})");
            _role.SetItemMetadata(_role.ItemCount - 1, role.Value);
            if (role.Value == selected)
                _role.Select(_role.ItemCount - 1);
        }
        if (_role.Selected < 0)
            _role.Select(0);
    }

    private void FillLines()
    {
        var role = _role.Selected > 0 ? (string)_role.GetItemMetadata(_role.Selected) : "";
        var lines = role.Length == 0 ? _data.Script.Lines : _data.Script.LinesOf(new CharacterId(role));

        var selected = SelectedLine();
        _shown = lines;
        _lines.Clear();
        var root = _lines.CreateItem();
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var row = _lines.CreateItem(root);
            row.SetMetadata(0, index);
            Cell(row, 0, line.Role.Value, wrap: false);
            Cell(row, 1, line.Tag, wrap: false);
            Cell(row, 2, line.Line);
            // One line per row; the whole context shows below the table for the selected line.
            Cell(row, 3, line.Context.Replace("\n\n", "  ·  ").Replace('\n', ' '), wrap: false);
            row.SetTooltipText(3, line.Context);
            Cell(row, 4, line.Source, wrap: false);
            if (line.IsDynamic)
                row.SetTooltipText(1, "The tag holds ink logic, so the bark is only known while playing.");
            if (selected is not null && line.Source == selected.Source && line.Tag == selected.Tag)
                row.Select(0);
        }
        if (_lines.GetSelected() is null)
            _context.Text = "Select a line to read its context.";

        _linesSummary.Text = $"{_data.Script.Lines.Count} barked lines for {_data.Script.Roles.Count} roles";
    }

    private static void Cell(TreeItem row, int column, string text, bool wrap = true)
    {
        row.SetText(column, text);
        row.SetTooltipText(column, text);
        if (wrap)
            row.SetAutowrapMode(column, TextServer.AutowrapMode.WordSmart);
    }

    /// <summary>Shows the selected line's context: the paragraph before, its own in bold, and the one after.</summary>
    private BarkLine? SelectedLine() =>
        _lines.GetSelected() is { } row && (int)row.GetMetadata(0) is var index && index < _shown.Count
            ? _shown[index]
            : null;

    private void ShowContext()
    {
        if (SelectedLine() is not { } line)
            return;
        var paragraphs = line.Context.Split("\n\n").Select(paragraph =>
            paragraph.StartsWith(BarkLines.LinePrefix, StringComparison.Ordinal)
                ? $"[b]{Escape(paragraph[BarkLines.LinePrefix.Length..])}[/b]"
                : Escape(paragraph));
        _context.Text = $"[i]{Escape(line.Source)} · {Escape(line.Role.Value)} · #bark: {Escape(line.Tag)}[/i]\n" +
                        string.Join("\n", paragraphs);
    }

    private static string Escape(string text) => text.Replace("[", "[lb]");

    private void FillWarnings()
    {
        _warnings.Clear();
        foreach (var warning in _data.Script.Warnings)
            _warnings.AddItem(warning);
        _warningsTitle.Text = _data.Script.Warnings.Count == 0
            ? "No warnings"
            : $"Warnings ({_data.Script.Warnings.Count}): bark tags that are not used, and files that could not be read";
    }

    private void FillReport()
    {
        var theme = EditorInterface.Singleton.GetEditorTheme();
        _report.Clear();
        var root = _report.CreateItem();
        foreach (var entry in _data.Report.Rows.Where(row => _showUnused.ButtonPressed || row.Status != BarkStatus.Unused))
        {
            var row = _report.CreateItem(root);
            Cell(row, 0, entry.CharacterName.Length > 0 ? entry.CharacterName : entry.Character.Value);
            row.SetTooltipText(0, entry.Character.Value);
            Cell(row, 1, entry.BarkId);
            Cell(row, 2, BarkIntegrationReport.NameOf(entry.Status));
            row.SetCustomColor(2, StatusColor(theme, entry.Status));
            Cell(row, 3, entry.UsedOn.Count.ToString());
            row.SetTooltipText(3, entry.UsedOn.IsEmpty ? "No line barks it" : string.Join("\n", entry.UsedOn));
            Cell(row, 4, entry.RequestedText);
            Cell(row, 5, entry.Bark is null ? "" : entry.Variations.ToString());
            Cell(row, 6, entry.Bark is null
                ? ""
                : entry.SharedWith.IsEmpty
                    ? entry.Bark.ResourcePath.GetFile()
                    : $"{entry.Bark.ResourcePath.GetFile()} (shared with {entry.SharedWith.Count})");
            row.SetTooltipText(6, entry.SharedWith.IsEmpty
                ? entry.SourceText
                : $"{entry.SourceText}\nAlso on: {string.Join(", ", entry.SharedWith.Select(id => id.Value))}");
            Cell(row, 7, entry.Details);
        }

        _reportSummary.Text = string.Join(" · ", _data.Report.Summary
            .Where(count => count.Count > 0)
            .Select(count => $"{count.Count} {BarkIntegrationReport.NameOf(count.Status)}"));
        if (_reportSummary.Text.Length == 0)
            _reportSummary.Text = "No barks";
    }

    private static Color StatusColor(Theme theme, BarkStatus status) => status switch
    {
        BarkStatus.MissingBark or BarkStatus.MissingFile => theme.GetColor("error_color", "Editor"),
        BarkStatus.MissingVariation or BarkStatus.Dynamic => theme.GetColor("warning_color", "Editor"),
        BarkStatus.Ok => theme.GetColor("success_color", "Editor"),
        BarkStatus.Unused => theme.GetColor("font_readonly_color", "Editor"),
        _ => theme.GetColor("font_color", "Editor"),
    };
}
#endif
