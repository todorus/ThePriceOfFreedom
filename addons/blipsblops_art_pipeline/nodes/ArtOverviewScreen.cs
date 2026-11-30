#if TOOLS
#nullable enable
using System.Collections.Generic;
using System.Linq;
using BlipsAndBlops.ArtPipeline.Models;
using Godot;

namespace BlipsAndBlops.ArtPipeline.Nodes;

/// <summary>
/// The Art Pipeline main screen: a table of every art asset in the project with its preview, file and
/// <see cref="ArtStatus"/>. Rows are picked with click, Ctrl+click and Shift+click, and a status picked from the
/// toolbar is saved to all of them at once. Fed through <see cref="OnInventoryChanged"/> and
/// <see cref="OnStatusesChanged"/>.
/// </summary>
[Tool]
public partial class ArtOverviewScreen : VBoxContainer
{
    /// <summary>Statuses were saved from this screen, so other views showing them should read them again.</summary>
    [Signal] public delegate void StatusesSavedEventHandler();

    private const int PreviewColumn = 0;
    private const int FileColumn = 1;
    private const int StatusColumn = 2;
    private const int PreviewSize = 64;

    private static readonly ArtStatus[] Statuses = System.Enum.GetValues<ArtStatus>();

    private readonly Label _summary = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Label _selection = new();
    private readonly OptionButton _status = new();
    private readonly Label _message = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
    private readonly Tree _table = new()
    {
        Columns = 3,
        ColumnTitlesVisible = true,
        HideRoot = true,
        SelectMode = Tree.SelectModeEnum.Multi,
        SizeFlagsVertical = SizeFlags.ExpandFill,
    };
    private readonly Dictionary<string, TreeItem> _rows = new();
    private bool _syncQueued;

    public ArtOverviewScreen()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        var toolbar = new HBoxContainer();
        toolbar.AddChild(_summary);
        toolbar.AddChild(_selection);
        toolbar.AddChild(_status);
        AddChild(toolbar);
        AddChild(_message);
        AddChild(_table);
        foreach (var status in Statuses)
            _status.AddItem(ArtStatusNames.DisplayName(status));
        _status.ItemSelected += OnStatusSelected;
        _table.SetColumnTitle(PreviewColumn, "Preview");
        _table.SetColumnTitle(FileColumn, "File");
        _table.SetColumnTitle(StatusColumn, "Status");
        _table.SetColumnExpand(PreviewColumn, false);
        _table.SetColumnCustomMinimumWidth(PreviewColumn, PreviewSize + 16);
        _table.SetColumnExpand(StatusColumn, false);
        _table.SetColumnCustomMinimumWidth(StatusColumn, 160);
        _table.MultiSelected += OnCellSelected;
        _table.CreateItem();
        RefreshSelection();
    }

    /// <summary>Takes every art asset in the project, as <c>res://</c> paths, and shows one row for each.</summary>
    /// <remarks>Rows of assets still listed keep their selection.</remarks>
    public void OnInventoryChanged(string[] paths)
    {
        var selected = SelectedPaths().ToHashSet();
        _table.Clear();
        _rows.Clear();
        var root = _table.CreateItem();
        var previewer = EditorInterface.Singleton.GetResourcePreviewer();
        var placeholder = EditorInterface.Singleton.GetEditorTheme().GetIcon("File", "EditorIcons");
        foreach (var path in paths.Order(System.StringComparer.OrdinalIgnoreCase))
        {
            var row = _table.CreateItem(root);
            row.SetIcon(PreviewColumn, placeholder);
            row.SetIconMaxWidth(PreviewColumn, PreviewSize);
            row.SetText(FileColumn, path);
            row.SetMetadata(FileColumn, path);
            row.SetTooltipText(FileColumn, path);
            _rows[path] = row;
            if (selected.Contains(path))
                for (var column = 0; column < _table.Columns; column++)
                    row.Select(column);
            previewer.QueueResourcePreview(path, this, MethodName.OnPreviewReady, path);
        }
        OnStatusesChanged();
    }

    /// <summary>Reads every shown status back from disk, after this screen or another view saved some.</summary>
    public void OnStatusesChanged()
    {
        var statuses = new List<ArtStatus>(_rows.Count);
        foreach (var (path, row) in _rows)
        {
            var status = Load(path);
            statuses.Add(status);
            row.SetText(StatusColumn, ArtStatusNames.DisplayName(status));
        }
        _summary.Text = $"{_rows.Count} art assets: " + string.Join(" · ",
            ArtStatusSummary.Count(statuses).Select(count => $"{count.Value} {ArtStatusNames.DisplayName(count.Key)}"));
        RefreshSelection();
    }

    // The previewer answers later and in any order; a row gone since it was asked simply gets no preview.
    private void OnPreviewReady(string path, Texture2D? preview, Texture2D? thumbnail, Variant userdata)
    {
        if (preview is not null && _rows.TryGetValue(path, out var row))
            row.SetIcon(PreviewColumn, preview);
    }

    // The Tree selects cells, not rows, and reports each cell while it is still changing the rest. Once it is done,
    // every row takes the selection of its cell in the column that was clicked, so whole rows are selected.
    private void OnCellSelected(TreeItem item, long column, bool selected)
    {
        if (_syncQueued)
            return;
        _syncQueued = true;
        Callable.From(SyncRowSelection).CallDeferred();
    }

    private void SyncRowSelection()
    {
        _syncQueued = false;
        var cursor = _table.GetSelected();
        var clicked = _table.GetSelectedColumn();
        if (cursor is not null && clicked >= 0)
        {
            foreach (var row in _rows.Values)
                SelectRow(row, row.IsSelected(clicked));
            // Selecting a cell moves the Tree's cursor, which Shift+click ranges from, so put it back.
            if (cursor.IsSelected(clicked))
                cursor.Select(clicked);
            else
                cursor.Deselect(clicked);
        }
        RefreshSelection();
    }

    private void SelectRow(TreeItem row, bool selected)
    {
        for (var column = 0; column < _table.Columns; column++)
        {
            if (selected)
                row.Select(column);
            else
                row.Deselect(column);
        }
    }

    private void OnStatusSelected(long index)
    {
        if (index >= Statuses.Length)
            return;
        var failures = ArtMetaStore.SaveAll(SelectedPaths().Select(ProjectSettings.GlobalizePath), Statuses[index]);
        _message.Text = failures.Count == 0
            ? ""
            : "Could not save:\n" + string.Join("\n", failures.Select(failure => $"{ProjectSettings.LocalizePath(failure.AssetPath)}: {failure.Message}"));
        _message.Visible = failures.Count > 0;
        OnStatusesChanged();
        EmitSignal(SignalName.StatusesSaved);
    }

    /// <summary>Shows the selection's status in the dropdown, read from disk, or Mixed when it differs.</summary>
    private void RefreshSelection()
    {
        if (_status.ItemCount > Statuses.Length)
            _status.RemoveItem(Statuses.Length);
        var selected = SelectedPaths().ToList();
        _status.Disabled = selected.Count == 0;
        _selection.Text = selected.Count switch
        {
            0 => "Select assets to set their status",
            1 => "1 selected:",
            _ => $"{selected.Count} selected:",
        };
        if (selected.Count == 0)
        {
            _status.Select(-1);
            return;
        }
        if (ArtStatusSummary.Shared(selected.Select(Load)) is { } shared)
        {
            _status.Select(System.Array.IndexOf(Statuses, shared));
            return;
        }
        _status.AddItem("Mixed");
        _status.SetItemDisabled(Statuses.Length, true);
        _status.Select(Statuses.Length);
    }

    private IEnumerable<string> SelectedPaths()
    {
        for (var row = _table.GetNextSelected(null); row is not null; row = _table.GetNextSelected(row))
            yield return row.GetMetadata(FileColumn).AsString();
    }

    private static ArtStatus Load(string path) => ArtMetaStore.Load(ProjectSettings.GlobalizePath(path));
}
#endif
