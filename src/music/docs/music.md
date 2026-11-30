# Music

The game's music plays on named **channels**, through one player that outlives every scene: the `Music` autoload
(`scenes/music.tscn`). A channel plays one clip at a time. A new clip on a channel crossfades with the one before it,
and channels play over each other. So music keeps going across a change of scene, and the themes of scenes that follow
each other crossfade instead of cutting.

| Channel | Plays | Asked for by |
| --- | --- | --- |
| `background` | the start menu's theme (`menu`), the city map's (`map`), a drive's (`driving`) and the credits' (`credits`). They exclude each other. | each scene's `MusicCueNode`, and the credits screen ([credits.md](../../credits/docs/credits.md)) |
| `location` | the location tracks, over the background ([location-music.md](location-music.md)) | the city map's `LocationMusic`, from the story's `#bgm_` tags |

A channel is made the first time something names it, so a new kind of music needs no change here: pick a channel name
and ask for clips on it.

## How a clip is asked for

Anything on the bus asks with an event (`events/`):

| Event | Does |
| --- | --- |
| `MusicPlayRequestedEvent(Channel, Clip, Stream, PausesWithGame)` | Fades `Stream` in on `Channel` and fades out what played there. `Clip` is its id: a clip asked for while it already plays on its channel plays on, without starting over. |
| `MusicStopRequestedEvent(Channel)` | Fades out what plays on `Channel`. A silent channel, or one never named, changes nothing. |

The player answers every change with a `MusicChangedEvent(Channel, Clip, Previous)`, so telemetry shows what played
where and when. Channels are matched in any capitalisation, clips exactly. A request without a channel or an id is
skipped with a warning; one without a stream stops the channel, with a warning.

These are commands: nothing waits for an answer, so they work the same with deferred connections.

## A scene's music

A scene that has a theme carries a `MusicCueNode` (`nodes/`). Once the scene is wired to the bus, it asks for its
**Stream** on its **Channel**. It is a bus publisher, so it needs no connections.

| Field | Default | |
| --- | --- | --- |
| **Channel** | `background` | The channel to play on. |
| **Id** | | The clip's id, such as `menu`. Empty uses the stream's path. |
| **Stream** | | The music; import it with **Loop** on. Empty fades the channel out. |
| **Pauses With Game** | off | Whether the music pauses while the game is paused, as a drive's does. |
| **Cue On Setup** | on | Whether it cues by itself once the scene is wired. `Cue()` cues it from a signal. |

| Scene | Node | Channel | Id | Stream | Pauses With Game |
| --- | --- | --- | --- | --- | --- |
| `scenes/start_menu.tscn` | `Music` | `background` | `menu` | `content/music/BGM04_Map 2 01.01.ogg` | off |
| `scenes/city_map.tscn` | `Music` | `background` | `map` | `content/music/BGM03_Map 1 01.01.ogg` | off |
| `scenes/driving/driving.tscn` | `DrivingMusic` | `background` | `driving` | `content/music/driving/BGM02_Driving Theme v01.ogg` | on |

For a new scene with a theme: add a `Node` with `MusicCueNode.cs` attached, and set its fields.

Because the themes share a channel, the start menu's theme crossfades into the city map's, the map's into a drive's
and back, and the credits' into the start menu's. A drive entered from the map starts its theme from the beginning;
a drive restarted from the drive asks for the theme that already plays, so it plays on.

## The player

`MusicNode` (`nodes/`) is the autoload. Its scene's root has **Process Mode** `Always`, so the music plays and fades
on in the pause menu, and the player hears the music volume change in the options.

- **What it decides.** `MusicChannels` (`models/`) holds the clip playing on each channel and decides the change:
  fade one out, fade one in, both at once (a crossfade), or nothing.
- **The players.** Each clip plays on an `AudioStreamPlayer` of its own, which the node makes as a child, named
  `<channel>_<clip>`. Its bus is the node's **Bus** (`Music`), so the music volume sets how loud it is
  ([audio.md](../../audio/docs/audio.md)). A clip that fades out fades from wherever its fade-in had got to, and its
  player is freed once it is silent. So several clips can be fading out at once, and any run of changes stays smooth.
  A stream that does not loop starts over when it ends, with a short gap.
- **Pausing.** A clip asked for with `PausesWithGame` plays on a `Pausable` player, so it pauses with the game. Every
  other clip plays through a pause.
- **Fades.** **Fade In Seconds** and **Fade Out Seconds**, 2 by default. 0 starts or stops a clip at once.

## Verification

- `tests/InteractiveFiction.Domain.Tests/music/models/MusicChannelsTests.cs` tests the decisions.
- `tests/godot/music-verification.tscn` checks the autoload, the scenes' cues, the player and the location music, and
  plays a story through the game ([tests/godot/README.md](../../../tests/godot/README.md#music-verification)).
