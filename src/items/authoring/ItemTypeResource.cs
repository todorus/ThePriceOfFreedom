#nullable enable

using System;
using Godot;
using InteractiveFiction.Items.Models;

namespace InteractiveFiction.Items.Authoring;

/// <summary>A kind of item, authored as a <c>.tres</c>.</summary>
[Tool]
[GlobalClass]
public partial class ItemTypeResource : Resource
{
    private string _id;
    private string _name = "";

    public ItemTypeResource()
    {
        _id = Guid.NewGuid().ToString();
    }

    /// <summary>The id writers reference in scripts, e.g. <c>gold</c>.</summary>
    [ExportCategory("Identity")]
    [Export]
    public string Id
    {
        get => _id;
        set
        {
            if (_id == value)
                return;
            _id = value;
            EmitChanged();
        }
    }

    /// <summary>The name the game displays, e.g. <c>Gold Coin</c>.</summary>
    [Export]
    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
                return;
            _name = value;
            EmitChanged();
        }
    }

    public ItemType ToItemType() => new(new ItemTypeId(Id ?? ""), Name ?? "");
}
