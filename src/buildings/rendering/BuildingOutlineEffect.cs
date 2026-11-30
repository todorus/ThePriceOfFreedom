#nullable enable
using System;
using Godot;

namespace InteractiveFiction.Buildings.Rendering;

/// <summary>Runs only on the capture camera. All RenderingDevice resources are owned by the render thread.</summary>
[Tool]
public partial class BuildingOutlineEffect : CompositorEffect
{
    private readonly object _gate = new();
    private byte[] _styles = new byte[32];
    private bool _dirty = true;
    private float _depth = 0.01f;
    private float _cosine = Mathf.Cos(Mathf.Pi / 6);
    private readonly RDShaderFile _shaderFile = GD.Load<RDShaderFile>("res://src/buildings/rendering/building_lines.glsl");
    private RenderingDevice? _rd;
    private Rid _shader, _pipeline, _sampler, _palette, _lines, _depthTexture;
    private Vector2I _size;
    private bool _released;
    public bool IsReadyFor(Vector2I size) { lock (_gate) return _size == size && !_released; }
    public Texture2Drd Lines { get; } = new();
    public Texture2Drd SurfaceDepth { get; } = new();

    public BuildingOutlineEffect()
    {
        EffectCallbackType = EffectCallbackTypeEnum.PostOpaque;
        NeedsNormalRoughness = true;
        AccessResolvedColor = true;
        AccessResolvedDepth = true;
    }

    public void Configure(byte[] styles, float depth, float angle)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(_styles, styles) && !_styles.AsSpan().SequenceEqual(styles)) { _styles = styles; _dirty = true; }
            _depth = depth;
            _cosine = Mathf.Cos(Mathf.DegToRad(angle));
        }
    }

    private Rid Texture(RenderingDevice.DataFormat format, Vector2I size) => _rd!.TextureCreate(new RDTextureFormat
    {
        Width = (uint)size.X, Height = (uint)size.Y, Format = format,
        UsageBits = RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.SamplingBit |
            RenderingDevice.TextureUsageBits.CanCopyFromBit,
    }, new RDTextureView());

    private static RDUniform Uniform(RenderingDevice.UniformType type, int binding, params Rid[] ids)
    {
        var uniform = new RDUniform { UniformType = type, Binding = binding };
        foreach (var id in ids) uniform.AddId(id);
        return uniform;
    }

    public override void _RenderCallback(int effectCallbackType, RenderData renderData)
    {
        if (_released || effectCallbackType != (int)EffectCallbackTypeEnum.PostOpaque ||
            renderData.GetRenderSceneBuffers() is not RenderSceneBuffersRD buffers) return;
        _rd ??= RenderingServer.GetRenderingDevice();
        if (_rd is null) return;
        if (!_shader.IsValid)
        {
            using var spirv = _shaderFile.GetSpirV();
            if (!string.IsNullOrEmpty(spirv.CompileErrorCompute)) { GD.PushError(spirv.CompileErrorCompute); return; }
            _shader = _rd.ShaderCreateFromSpirV(spirv);
            _pipeline = _rd.ComputePipelineCreate(_shader);
            _sampler = _rd.SamplerCreate(new RDSamplerState
            {
                MinFilter = RenderingDevice.SamplerFilter.Nearest, MagFilter = RenderingDevice.SamplerFilter.Nearest,
                RepeatU = RenderingDevice.SamplerRepeatMode.ClampToEdge, RepeatV = RenderingDevice.SamplerRepeatMode.ClampToEdge,
            });
        }
        var size = buffers.GetInternalSize();
        if (size.X < 1 || size.Y < 1) return;
        if (_size != size)
        {
            var oldLines = _lines;
            var oldDepth = _depthTexture;
            _lines = Texture(RenderingDevice.DataFormat.R16G16B16A16Sfloat, size);
            _depthTexture = Texture(RenderingDevice.DataFormat.R32Sfloat, size);
            Lines.TextureRdRid = _lines;
            SurfaceDepth.TextureRdRid = _depthTexture;
            Free(ref oldLines); Free(ref oldDepth);
            lock (_gate) _size = size;
        }
        float depth, cosine;
        int styleCount;
        lock (_gate)
        {
            if (_dirty)
            {
                Free(ref _palette);
                _palette = _rd.StorageBufferCreate((uint)_styles.Length, _styles);
                _dirty = false;
            }
            depth = _depth; cosine = _cosine; styleCount = _styles.Length / 32;
        }
        var uniforms = new Godot.Collections.Array<RDUniform>
        {
            Uniform(RenderingDevice.UniformType.SamplerWithTexture, 0, _sampler, buffers.GetColorLayer(0)),
            Uniform(RenderingDevice.UniformType.SamplerWithTexture, 1, _sampler, buffers.GetDepthLayer(0)),
            Uniform(RenderingDevice.UniformType.SamplerWithTexture, 2, _sampler, buffers.GetTexture("forward_clustered", "normal_roughness")),
            Uniform(RenderingDevice.UniformType.Image, 3, _lines),
            Uniform(RenderingDevice.UniformType.Image, 4, _depthTexture),
            Uniform(RenderingDevice.UniformType.StorageBuffer, 5, _palette),
        };
        var set = UniformSetCacheRD.GetCache(_shader, 0, uniforms);
        var inverse = renderData.GetRenderSceneData().GetCamProjection().Inverse();
        float[] values = [inverse.X.X, inverse.X.Y, inverse.X.Z, inverse.X.W,
            inverse.Y.X, inverse.Y.Y, inverse.Y.Z, inverse.Y.W,
            inverse.Z.X, inverse.Z.Y, inverse.Z.Z, inverse.Z.W,
            inverse.W.X, inverse.W.Y, inverse.W.Z, inverse.W.W,
            size.X, size.Y, depth, cosine, styleCount, 0, 0, 0];
        var bytes = new byte[values.Length * sizeof(float)];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        var list = _rd.ComputeListBegin();
        _rd.ComputeListBindComputePipeline(list, _pipeline);
        _rd.ComputeListBindUniformSet(list, set, 0);
        _rd.ComputeListSetPushConstant(list, bytes, (uint)bytes.Length);
        _rd.ComputeListDispatch(list, (uint)(size.X + 7) / 8, (uint)(size.Y + 7) / 8, 1);
        _rd.ComputeListEnd();
    }

    private void Free(ref Rid rid)
    {
        if (rid.IsValid) _rd?.FreeRid(rid);
        rid = default;
    }

    // Queued after outstanding render callbacks, before the owning viewport is destroyed.
    public void Release() => RenderingServer.CallOnRenderThread(Callable.From(() =>
    {
        lock (_gate) _released = true;
        Lines.TextureRdRid = default;
        SurfaceDepth.TextureRdRid = default;
        Free(ref _lines); Free(ref _depthTexture); Free(ref _palette); Free(ref _sampler); Free(ref _shader);
        _pipeline = default;
    }));
}
