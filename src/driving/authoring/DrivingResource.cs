#nullable enable

using System.Collections.Generic;
using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Authoring;

/// <summary>
/// How a drive is set up, authored as a <c>.tres</c>: the highway, how it splits and joins up again, the bike,
/// the camera and the arrival. Lengths are
/// in metres, speeds in metres per second, angles in degrees, times in seconds. A <c>DrivingNode</c> starts its drive
/// from it with <see cref="ToDrivingSettings"/>, the distance and the number of forks it is asked for. Everything else
/// that varies from drive to drive is laid out from a seed of its own (<c>Drive.Seed</c>), so the same settings,
/// distance, forks and seed always give the same highway.
/// </summary>
[Tool]
[GlobalClass]
public partial class DrivingResource : Resource
{
    private static readonly DrivingSettings Defaults = DrivingSettings.Default;

    private float _controlSpacing = Defaults.Spine.ControlSpacing;
    private float _maxBend = Mathf.RadToDeg(Defaults.Spine.MaxBend);
    private float _maxDrift = Mathf.RadToDeg(Defaults.Spine.MaxDrift);
    private float _sampleSpacing = Defaults.Spine.SampleSpacing;
    private int _laneCount = Defaults.Layout.LaneCount;
    private float _laneWidth = Defaults.Layout.LaneWidth;
    private float _shoulderWidth = Defaults.Layout.ShoulderWidth;
    private float _wallHeight = Defaults.Layout.WallHeight;
    private float _wallThickness = Defaults.Layout.WallThickness;
    private float _deckDepth = Defaults.Layout.DeckDepth;
    private float _trimHeight = Defaults.Layout.TrimHeight;

    private float _maxSpeed = Defaults.Bike.MaxSpeed;
    private float _startSpeed = Defaults.Bike.StartSpeed;
    private float _acceleration = Defaults.Bike.Acceleration;
    private float _braking = Defaults.Bike.Braking;
    private float _drag = Defaults.Bike.Drag;
    private float _maxSteerAngle = Mathf.RadToDeg(Defaults.Bike.MaxSteerAngle);
    private float _steerRate = Mathf.RadToDeg(Defaults.Bike.SteerRate);
    private int _startLane = Defaults.Bike.StartLane;
    private float _startDistance = Defaults.Bike.StartDistance;

    private float _cameraHeight = Defaults.Camera.Height;
    private float _cameraBack = Defaults.Camera.Back;
    private float _fieldOfView = Defaults.Camera.FieldOfView;
    private float _edgeMargin = Defaults.Camera.EdgeMargin;
    private float _smoothing = Defaults.Camera.Smoothing;
    private float _forkRelease = Defaults.Camera.ForkRelease;

    private float _runOut = Defaults.Arrival.RunOut;
    private float _slowDownTime = Defaults.Arrival.SlowDownTime;
    private float _holdTime = Defaults.Arrival.HoldTime;
    private float _fadeTime = Defaults.Arrival.FadeTime;

    private float _detourLength = Defaults.Splits.DetourLength;

    private float _branchLength = Defaults.Junction.BranchLength;
    private float _branchSpread = Defaults.Junction.Spread;
    private float _feederLength = Defaults.Junction.FeederLength;
    private float _widenLength = Defaults.Junction.WidenLength;
    private float _mergeChance = Defaults.Junction.MergeChance;
    private float _splitApproach = Defaults.Junction.Approach;

    /// <summary>The distance between two of the points the road's curve passes through; longer gives gentler bends.</summary>
    [ExportCategory("Highway")]
    [Export(PropertyHint.Range, "10,500,1,or_greater,suffix:m")]
    public float ControlSpacing { get => _controlSpacing; set => Set(ref _controlSpacing, value); }

    /// <summary>How far the road may turn from one control point to the next.</summary>
    [Export(PropertyHint.Range, "0,45,0.5,suffix:°")]
    public float MaxBend { get => _maxBend; set => Set(ref _maxBend, value); }

    /// <summary>How far the road may turn away from screen right, overall.</summary>
    [Export(PropertyHint.Range, "0,60,0.5,suffix:°")]
    public float MaxDrift { get => _maxDrift; set => Set(ref _maxDrift, value); }

    /// <summary>The distance between two samples of the road's curve; shorter is smoother and heavier.</summary>
    [Export(PropertyHint.Range, "0.5,20,0.5,suffix:m")]
    public float SampleSpacing { get => _sampleSpacing; set => Set(ref _sampleSpacing, value); }

    /// <summary>How many lanes the highway has, all running the same way.</summary>
    [Export(PropertyHint.Range, "1,8,1")]
    public int LaneCount { get => _laneCount; set => Set(ref _laneCount, value); }

    /// <summary>How wide one lane is.</summary>
    [Export(PropertyHint.Range, "1,8,0.1,suffix:m")]
    public float LaneWidth { get => _laneWidth; set => Set(ref _laneWidth, value); }

    /// <summary>The paved strip between the outer lanes and the walls.</summary>
    [Export(PropertyHint.Range, "0,8,0.1,suffix:m")]
    public float ShoulderWidth { get => _shoulderWidth; set => Set(ref _shoulderWidth, value); }

    /// <summary>How tall the walls are.</summary>
    [Export(PropertyHint.Range, "0.1,10,0.1,suffix:m")]
    public float WallHeight { get => _wallHeight; set => Set(ref _wallHeight, value); }

    /// <summary>How thick the walls are.</summary>
    [Export(PropertyHint.Range, "0.05,4,0.05,suffix:m")]
    public float WallThickness { get => _wallThickness; set => Set(ref _wallThickness, value); }

    /// <summary>How deep the deck the road is built on hangs below the road.</summary>
    [Export(PropertyHint.Range, "0.05,20,0.05,suffix:m")]
    public float DeckDepth { get => _deckDepth; set => Set(ref _deckDepth, value); }

    /// <summary>How tall the glowing trim along the bottom of the deck's sides is; 0 for none.</summary>
    [Export(PropertyHint.Range, "0,2,0.01,suffix:m")]
    public float TrimHeight { get => _trimHeight; set => Set(ref _trimHeight, value); }

    /// <summary>The fastest the bike goes.</summary>
    [ExportCategory("Bike")]
    [Export(PropertyHint.Range, "1,200,0.5,or_greater,suffix:m/s")]
    public float MaxSpeed { get => _maxSpeed; set => Set(ref _maxSpeed, value); }

    /// <summary>How fast the bike is going when the journey starts.</summary>
    [Export(PropertyHint.Range, "0,200,0.5,suffix:m/s")]
    public float StartSpeed { get => _startSpeed; set => Set(ref _startSpeed, value); }

    /// <summary>How quickly the bike speeds up at full throttle.</summary>
    [Export(PropertyHint.Range, "0,100,0.5,suffix:m/s²")]
    public float Acceleration { get => _acceleration; set => Set(ref _acceleration, value); }

    /// <summary>How quickly the bike slows down at full brake.</summary>
    [Export(PropertyHint.Range, "0,100,0.5,suffix:m/s²")]
    public float Braking { get => _braking; set => Set(ref _braking, value); }

    /// <summary>How quickly the bike slows down with neither throttle nor brake.</summary>
    [Export(PropertyHint.Range, "0,20,0.1,suffix:m/s²")]
    public float Drag { get => _drag; set => Set(ref _drag, value); }

    /// <summary>How far the bike turns away from the road's direction when steering fully up or down.</summary>
    [Export(PropertyHint.Range, "0,80,0.5,suffix:°")]
    public float MaxSteerAngle { get => _maxSteerAngle; set => Set(ref _maxSteerAngle, value); }

    /// <summary>How quickly the bike turns, towards the steer or back in line with the road.</summary>
    [Export(PropertyHint.Range, "1,720,1,suffix:°/s")]
    public float SteerRate { get => _steerRate; set => Set(ref _steerRate, value); }

    /// <summary>The lane the bike starts in; 0 is nearest the camera.</summary>
    [Export(PropertyHint.Range, "0,7,1")]
    public int StartLane { get => _startLane; set => Set(ref _startLane, value); }

    /// <summary>How far in from the end of the highway it travels away from the bike starts.</summary>
    [Export(PropertyHint.Range, "0,500,1,suffix:m")]
    public float StartDistance { get => _startDistance; set => Set(ref _startDistance, value); }

    /// <summary>How high above the road the camera hangs.</summary>
    [ExportCategory("Camera")]
    [Export(PropertyHint.Range, "1,500,0.5,suffix:m")]
    public float CameraHeight { get => _cameraHeight; set => Set(ref _cameraHeight, value); }

    /// <summary>How far to the side of the road, towards screen down, the camera hangs.</summary>
    [Export(PropertyHint.Range, "0,500,0.5,suffix:m")]
    public float CameraBack { get => _cameraBack; set => Set(ref _cameraBack, value); }

    /// <summary>The camera's vertical field of view.</summary>
    [Export(PropertyHint.Range, "5,120,0.5,suffix:°")]
    public float FieldOfView { get => _fieldOfView; set => Set(ref _fieldOfView, value); }

    /// <summary>How far the bike stays from the screen edge behind it, as a share of the screen's width.</summary>
    [Export(PropertyHint.Range, "0,0.5,0.01")]
    public float EdgeMargin { get => _edgeMargin; set => Set(ref _edgeMargin, value); }

    /// <summary>How quickly the camera follows the road up and down the screen; higher is tighter.</summary>
    [Export(PropertyHint.Range, "0,30,0.1,suffix:/s")]
    public float Smoothing { get => _smoothing; set => Set(ref _smoothing, value); }

    /// <summary>
    /// How far past a split's nose the camera eases from between both branches onto the one the bike took.
    /// </summary>
    [Export(PropertyHint.Range, "0,300,1,suffix:m")]
    public float ForkRelease { get => _forkRelease; set => Set(ref _forkRelease, value); }

    /// <summary>How far the highway goes on past the target, so its end never shows.</summary>
    [ExportCategory("Arrival")]
    [Export(PropertyHint.Range, "0,2000,10,or_greater,suffix:m")]
    public float RunOut { get => _runOut; set => Set(ref _runOut, value); }

    /// <summary>How long the simulation takes to slow to a standstill once the bike reaches the target.</summary>
    [Export(PropertyHint.Range, "0,10,0.05,suffix:s")]
    public float SlowDownTime { get => _slowDownTime; set => Set(ref _slowDownTime, value); }

    /// <summary>How long the paused picture holds before it fades to black.</summary>
    [Export(PropertyHint.Range, "0,5,0.05,suffix:s")]
    public float HoldTime { get => _holdTime; set => Set(ref _holdTime, value); }

    /// <summary>How long the fade to black takes.</summary>
    [Export(PropertyHint.Range, "0,5,0.05,suffix:s")]
    public float FadeTime { get => _fadeTime; set => Set(ref _fadeTime, value); }

    /// <summary>
    /// How far a wrong fork goes, along full-width road, before the road splits again: what every detour adds to the
    /// route. How long a drive is and how many times it splits, the drive is asked for.
    /// </summary>
    [ExportCategory("Splits")]
    [Export(PropertyHint.Range, "100,5000,10,or_greater,suffix:m")]
    public float DetourLength { get => _detourLength; set => Set(ref _detourLength, value); }

    /// <summary>How long a branch is, from the split to where it is a full highway again.</summary>
    [ExportCategory("Junctions")]
    [Export(PropertyHint.Range, "20,1000,5,or_greater,suffix:m")]
    public float BranchLength { get => _branchLength; set => Set(ref _branchLength, value); }

    /// <summary>How much further apart the two branches of a split end than they start; enough that the other is out of sight.</summary>
    [Export(PropertyHint.Range, "10,500,1,or_greater,suffix:m")]
    public float BranchSpread { get => _branchSpread; set => Set(ref _branchSpread, value); }

    /// <summary>How long the road that merges with a branch comes in alongside it; at most 90% of the branch.</summary>
    [Export(PropertyHint.Range, "10,1000,5,or_greater,suffix:m")]
    public float FeederLength { get => _feederLength; set => Set(ref _feederLength, value); }

    /// <summary>How long a branch takes to widen to a full highway.</summary>
    [Export(PropertyHint.Range, "1,500,1,or_greater,suffix:m")]
    public float WidenLength { get => _widenLength; set => Set(ref _widenLength, value); }

    /// <summary>How likely a branch is to merge with another road rather than widen; a detour's way back always merges.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float MergeChance { get => _mergeChance; set => Set(ref _mergeChance, value); }

    /// <summary>How long a straight full-width stretch comes before every split at least, so its lanes can pulse in time.</summary>
    [Export(PropertyHint.Range, "0,2000,10,or_greater,suffix:m")]
    public float SplitApproach { get => _splitApproach; set => Set(ref _splitApproach, value); }

    /// <summary>The runtime settings these describe.</summary>
    public DrivingSettings ToDrivingSettings() => new DrivingSettings(
        new SpineSettings
        {
            ControlSpacing = ControlSpacing,
            MaxBend = Mathf.DegToRad(MaxBend),
            MaxDrift = Mathf.DegToRad(MaxDrift),
            SampleSpacing = SampleSpacing,
        },
        new HighwayLayout
        {
            LaneCount = LaneCount,
            LaneWidth = LaneWidth,
            ShoulderWidth = ShoulderWidth,
            WallHeight = WallHeight,
            WallThickness = WallThickness,
            DeckDepth = DeckDepth,
            TrimHeight = TrimHeight,
        },
        new BikeSettings
        {
            MaxSpeed = MaxSpeed,
            StartSpeed = StartSpeed,
            Acceleration = Acceleration,
            Braking = Braking,
            Drag = Drag,
            MaxSteerAngle = Mathf.DegToRad(MaxSteerAngle),
            SteerRate = Mathf.DegToRad(SteerRate),
            StartLane = StartLane,
            StartDistance = StartDistance,
        },
        new CameraSettings
        {
            Height = CameraHeight,
            Back = CameraBack,
            FieldOfView = FieldOfView,
            EdgeMargin = EdgeMargin,
            Smoothing = Smoothing,
            ForkRelease = ForkRelease,
        },
        new ArrivalSettings
        {
            RunOut = RunOut,
            SlowDownTime = SlowDownTime,
            HoldTime = HoldTime,
            FadeTime = FadeTime,
        })
    {
        Splits = new SplitSettings
        {
            DetourLength = DetourLength,
        },
        Junction = new JunctionSettings
        {
            BranchLength = BranchLength,
            Spread = BranchSpread,
            FeederLength = FeederLength,
            WidenLength = WidenLength,
            MergeChance = MergeChance,
            Approach = SplitApproach,
        },
    };

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        EmitChanged();
    }
}
