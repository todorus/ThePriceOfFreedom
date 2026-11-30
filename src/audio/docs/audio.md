# Audio

The game's sound plays on four audio buses, so the player can set how loud each part is in the options screen
([options.md](../../options/docs/options.md)).

## The buses

The layout is `content/audio/bus_layout.tres`, the project's default bus layout (*Project Settings → Audio → Buses*).

| Bus | Plays | Sent to |
| --- | --- | --- |
| `Master` | everything | the speakers |
| `Music` | the music: every channel of the `Music` autoload ([music.md](../../music/docs/music.md)), so the start menu's, the city map's, a drive's and the credits' themes, and the location music ([location-music.md](../../music/docs/location-music.md)) | `Master` |
| `Voice` | the characters' voices: the city map's `Bark` (`DialogBarkNode`), and the credits' audio (the credits screen's `Voice`, [credits.md](../../credits/docs/credits.md)) | `Master` |
| `EngineTone` | the bike's engine | `Master` |

The engine is named `EngineTone` because the bungee engine (`addons/bungee/bungee_engine_audio.gd`) makes a bus of
its own for every vehicle, and sends it to a bus named `EngineTone` when the layout has one (else to `Master`). So the
engine needs no setting in the driving scene.

A new player picks its bus in the Inspector (**Bus**). A player left on `Master` is not affected by any volume.

The `Music` autoload has **Process Mode** `Always`, so the music keeps playing while the game is paused and the
player hears the music volume change in the options screen; only a drive's theme pauses with the game. Every other
player pauses with the game.

## Driving music

`DrivingMusic` in `scenes/driving/driving.tscn` is a `MusicCueNode` ([music.md](../../music/docs/music.md#a-scenes-music)):
as the drive comes in, it asks for `content/music/driving/BGM02_Driving Theme v01.ogg` on the `background` channel, so
the map's theme crossfades into it. The stream's import settings enable looping. It pauses with the game, and plays on
through the result display until the next scene's theme takes over. A drive entered from the map starts the theme
from the beginning; a drive restarted from the drive lets it play on.

## Engine mix

The `Audio` node in `scenes/driving/engine_sound.tscn` sets both `output_headroom_db` and `hard_limiter_pre_gain_db`
to `0.0` dB, overriding the bungee addon's defaults of −6 dB each. Removing the output attenuation before the
filters adds another 6 dB to the earlier limiter gain adjustment, for a total boost of 12 dB before limiting.
The hard limiter keeps its −2 dB peak ceiling and 80 ms release. Peaks reaching the ceiling gain less. The **Engine**
slider adjusts and mutes the engine through the `EngineTone` bus.

## Volumes

`AudioVolumesNode` (`nodes/`) is the `AudioVolumes` autoload (`scenes/audio_volumes.tscn`), so it outlives every
scene and the bus finds it like any other participant.

Music defaults to 70% linear gain; voice and engine default to 100%. The options sliders cover 0–100%, so players
can raise music to its full mixed level or lower it. Saved player preferences override the defaults.

- Once the bus is set up it asks the options' owner for the options (`GameOptionsRequestedEvent`).
- With every `GameOptionsChangedEvent` it sets the volume of its **Music Bus**, **Voice Bus** and **Engine Bus** to
  the options' `Audio` volumes, as linear gains (`AudioServer.SetBusVolumeLinear`). A volume of 0 mutes the bus.
- A bus the layout does not hold is warned about once and left alone.

## Verification

`tests/godot/options-verification.tscn` checks that the layout has the three buses, that the autoload is in the tree,
and that the volumes are set and a muted bus is unmuted again (see [options.md](../../options/docs/options.md#verification)).
