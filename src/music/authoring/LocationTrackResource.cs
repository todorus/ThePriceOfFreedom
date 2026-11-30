#nullable enable

using Godot;
using InteractiveFiction.Music.Models;

namespace InteractiveFiction.Music.Authoring;

/// <summary>
/// A location's background track: a looping piece of music a story starts by writing <c>#bgm_&lt;id&gt;</c> on a line,
/// such as <c>#bgm_garage</c>. Registered in a <c>LocationMusicNode</c>'s <c>Tracks</c>, which fades it in over the map
/// music and out again. Presentation data only; never copied into the domain.
/// </summary>
[Tool]
[GlobalClass]
public partial class LocationTrackResource : Resource
{
    private string _id = "";
    private AudioStream? _stream;

    /// <summary>
    /// The bgm id writers give the track in a story's <c>#bgm_&lt;id&gt;</c> tag, e.g. <c>garage</c>. Matched without
    /// regard to capitalisation. It may not be <c>stop</c>: <c>#bgm_stop</c> stops the music
    /// (<see cref="LocationMusicTags.StopId"/>).
    /// </summary>
    [ExportCategory("Track")]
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

    /// <summary>
    /// The music, e.g. <c>content/music/location/SFX05_Atmos_The Garage.ogg</c>. It plays until it is stopped, so import
    /// it with <b>Loop</b> on; the player starts it over when it ends, should it not loop.
    /// </summary>
    [Export]
    public AudioStream? Stream
    {
        get => _stream;
        set
        {
            if (ReferenceEquals(_stream, value))
                return;
            _stream = value;
            EmitChanged();
        }
    }
}
