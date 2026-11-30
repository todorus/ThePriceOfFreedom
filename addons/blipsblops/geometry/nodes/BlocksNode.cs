#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using BlipsAndBlops.Geometry.Dto;

namespace BlipsAndBlops.Geometry.Nodes;

/// <summary>
/// Draws the blocks it is handed (<see cref="OnBlocks"/>) as instances of one unit box, turned, scaled and stood on
/// their footprints, all in <see cref="Material"/>. Whatever decided where the blocks go and how big they are, it only
/// draws them. With a <see cref="ChunkSize"/>, the blocks are drawn a square of the ground at a time, each one draw
/// call that is culled off screen; without one, all of them are one draw call and one object, which is how see-through
/// blocks are sorted as one.
/// </summary>
/// <remarks>Keep it at the origin of the space the blocks are laid out in. It draws in the editor too.</remarks>
[Tool]
[GlobalClass]
public partial class BlocksNode : Node3D
{
    private readonly List<MultiMeshInstance3D> _chunks = [];
    private readonly BoxMesh _box = new() { Size = Vector3.One };
    private ImmutableList<Block> _blocks = ImmutableList<Block>.Empty;
    private Material? _material;
    private uint _layers = 1;
    private GeometryInstance3D.ShadowCastingSetting _castShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    private float _chunkSize;

    /// <summary>What the blocks are drawn in: a shader material for a look of their own, or any other material.</summary>
    [Export]
    public Material? Material
    {
        get => _material;
        set
        {
            _material = value;
            ApplyLook();
            UpdateConfigurationWarnings();
        }
    }

    /// <summary>The render layers the blocks are on, so lights and cameras can pick them out.</summary>
    [Export(PropertyHint.Layers3DRender)]
    public uint Layers
    {
        get => _layers;
        set
        {
            _layers = value;
            ApplyLook();
        }
    }

    /// <summary>Whether the blocks cast shadows.</summary>
    [Export]
    public GeometryInstance3D.ShadowCastingSetting CastShadow
    {
        get => _castShadow;
        set
        {
            _castShadow = value;
            ApplyLook();
        }
    }

    /// <summary>
    /// How wide a square of the ground is drawn in one go: smaller culls more finely, at more draw calls. 0 draws every
    /// block in one go.
    /// </summary>
    [Export(PropertyHint.Range, "0,4000,1,or_greater")]
    public float ChunkSize
    {
        get => _chunkSize;
        set
        {
            if (Mathf.IsEqualApprox(_chunkSize, value))
                return;
            _chunkSize = value;
            Draw();
        }
    }

    /// <summary>The blocks to draw, in place of any drawn before. Connect the layout's blocks signal here.</summary>
    public void OnBlocks(BlocksDto dto)
    {
        _blocks = dto.Value;
        Draw();
    }

    public override string[] _GetConfigurationWarnings() =>
        _material is null ? ["Assign a Material to draw the blocks in."] : [];

    private void Draw()
    {
        var chunks = _chunkSize > 0
            ? _blocks.GroupBy(block => Chunk(block.Footprint.Center)).OrderBy(group => group.Key).Select(group => group.ToList()).ToList()
            : [_blocks.ToList()];

        while (_chunks.Count < chunks.Count)
        {
            var instance = new MultiMeshInstance3D
            {
                Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = _box },
                GIMode = GeometryInstance3D.GIModeEnum.Disabled,
            };
            AddChild(instance, false, InternalMode.Front);
            _chunks.Add(instance);
        }
        while (_chunks.Count > chunks.Count)
        {
            _chunks[^1].QueueFree();
            _chunks.RemoveAt(_chunks.Count - 1);
        }

        for (var chunk = 0; chunk < chunks.Count; chunk++)
        {
            var multimesh = _chunks[chunk].Multimesh;
            multimesh.InstanceCount = chunks[chunk].Count;
            for (var index = 0; index < chunks[chunk].Count; index++)
                multimesh.SetInstanceTransform(index, Placement(chunks[chunk][index]));
        }
        ApplyLook();
    }

    private (int, int) Chunk(System.Numerics.Vector2 point) =>
        (Mathf.FloorToInt(point.X / _chunkSize), Mathf.FloorToInt(point.Y / _chunkSize));

    private void ApplyLook()
    {
        foreach (var chunk in _chunks)
        {
            chunk.MaterialOverride = _material;
            chunk.Layers = _layers;
            chunk.CastShadow = _castShadow;
        }
    }

    /// <summary>
    /// The unit box turned, scaled and stood on the footprint as the block. The footprint's angle runs from X towards
    /// Z, which is a turn about Y the other way.
    /// </summary>
    private static Transform3D Placement(Block block)
    {
        var footprint = block.Footprint;
        var basis = new Basis(Vector3.Up, -footprint.Angle)
            * Basis.FromScale(new Vector3(footprint.Size.X, block.Height, footprint.Size.Y));
        return new Transform3D(basis, new Vector3(footprint.Center.X, (block.Bottom + block.Top) / 2, footprint.Center.Y));
    }
}
