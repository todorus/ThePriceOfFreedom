#if TOOLS
#nullable enable
using System;
using System.Linq;
using BlipsAndBlops.ArtPipeline.Models;
using Godot;

namespace BlipsAndBlops.ArtPipeline.Nodes;

/// <summary>
/// The Art Pipeline dock: shows the <see cref="ArtStatus"/> of the art assets selected in the FileSystem dock and
/// saves a status picked from its dropdown to every one of them at once. Fed through <see cref="OnSelectionChanged"/>
/// and <see cref="OnStatusesChanged"/>.
/// </summary>
[Tool]
public partial class ArtPipelineDock : EditorDock
{
    /// <summary>Statuses were saved from this dock, so other views showing them should read them again.</summary>
    [Signal] public delegate void StatusesSavedEventHandler();

    private static readonly ArtStatus[] Statuses = Enum.GetValues<ArtStatus>();

    private readonly Label _selection = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private readonly OptionButton _status = new();
    private readonly Label _message = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private string[] _assets = [];

    public ArtPipelineDock()
    {
        Title = "Art Pipeline";
        LayoutKey = "ArtPipeline";
        DefaultSlot = DockSlot.RightUl;
        var content = new VBoxContainer();
        content.AddChild(_selection);
        content.AddChild(_status);
        content.AddChild(_message);
        AddChild(content);
        foreach (var status in Statuses)
            _status.AddItem(ArtStatusNames.DisplayName(status));
        _status.ItemSelected += OnStatusSelected;
        Refresh();
    }

    /// <summary>Takes the FileSystem dock's selection, as <c>res://</c> paths, and shows the art assets among it.</summary>
    public void OnSelectionChanged(string[] paths)
    {
        _assets = paths.Where(ArtAssets.IsArtAsset).ToArray();
        _message.Text = "";
        Refresh();
    }

    private void OnStatusSelected(long index)
    {
        if (index >= Statuses.Length)
            return;
        var failures = ArtMetaStore.SaveAll(_assets.Select(ProjectSettings.GlobalizePath), Statuses[index]);
        _message.Text = failures.Count == 0
            ? ""
            : "Could not save:\n" + string.Join("\n", failures.Select(failure => $"{ProjectSettings.LocalizePath(failure.AssetPath)}: {failure.Message}"));
        Refresh();
        EmitSignal(SignalName.StatusesSaved);
    }

    /// <summary>Reads the shown status again, after another view saved some.</summary>
    public void OnStatusesChanged() => Refresh();

    /// <summary>Reads the shown statuses back from disk, so the dock never claims one that was not saved.</summary>
    private void Refresh()
    {
        if (_status.ItemCount > Statuses.Length)
            _status.RemoveItem(Statuses.Length);
        _status.Disabled = _assets.Length == 0;
        if (_assets.Length == 0)
        {
            _selection.Text = "Select a texture, model or audio file in the FileSystem dock.";
            _status.Select(-1);
            return;
        }
        _selection.Text = _assets.Length == 1 ? _assets[0] : $"{_assets.Length} art assets";
        if (ArtStatusSummary.Shared(_assets.Select(asset => ArtMetaStore.Load(ProjectSettings.GlobalizePath(asset)))) is { } shared)
        {
            _status.Select(Array.IndexOf(Statuses, shared));
            return;
        }
        _status.AddItem("Mixed");
        _status.SetItemDisabled(Statuses.Length, true);
        _status.Select(Statuses.Length);
    }
}
#endif
