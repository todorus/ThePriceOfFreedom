# Location music

Every location the story visits can have a background track of its own, which plays on top of the map music while a
scene is set there. The tracks loop until they are stopped, and they fade in and out: when the story moves from one
location to the next, the two tracks crossfade. They play on the `location` channel of the game's music
([music.md](music.md)), over the `background` channel's map music.

## For writers

Tag the first line of a scene with `#bgm_` and the location's bgm id, on a line of its own **above** the line:

```ink
#bgm_garage
#bark: red_you_there
MECHANIC: "Red? You there?"
```

| Tag | Does |
| --- | --- |
| `#bgm_<id>` | Fades in the track registered as `<id>`. The track playing, if any, fades out at the same time. |
| `#bgm_stop` | Fades out the track playing, and starts none. Use it for a scene set somewhere with no track, such as the news. |

- **The track plays until something stops it.** That is another `#bgm_` tag, the dialog handing over to the map (a
  list of `CONVERSATION:` and `MISSION:` choices), the story's end or failure, or a change of scene, such as a drive
  or the start menu. You only tag where the music changes.
- **The track playing, asked for again, plays on.** It does not start over, so a second `#bgm_garage` in the same
  scene is harmless.
- **An id no track has plays nothing.** The track playing still fades out, and the log warns once per id.
- **After the map, the music is silent.** It fades out as the map comes up, so tag the first line of the scene the
  player arrives at, after a conversation or a mission, even if it is the same place as before.
- **Above the line, or at its end.** Ink gives a tag to the line it ends or the line under it, the same as
  [barks](../../story/docs/ink-integration.md#barks). Tags at the top of a knot or stitch belong to its first line.
- **One per line.** With several, the first is used and the log warns about the others. `#bgm_` without an id is
  skipped with a warning.
- The prefix and the id match in any capitalisation: `#BGM_Garage` is `#bgm_garage`. `stop` is a keyword, so no track
  can be called that.
- Not on a `CHAPTER` line: put it on the first line after the screen.
- In Inky, the tags show under the text and nothing plays.

### The tracks

| bgm id | Location | Track |
| --- | --- | --- |
| `garage` | The Garage | `content/music/location/SFX05_Atmos_The Garage.ogg` |
| `high_garden` | High Garden | `content/music/location/SFX03_Atmos_High Garden.ogg` |
| `kinashi_tower` | Kinashi Tower | `content/music/location/SFX04_Atmos_Kinashi Tower.ogg` |
| `bravo_labs` | Bravo Labs | `content/music/location/SFX02_Atmos_Bravo Labs.ogg` |

The ids are the locations' ids. Yamamoto Memorial Hospital, the Power Substation and the Civic Registrar have no track
yet: the campaign tags their scenes `#bgm_stop`.

The campaign (`content/stories/story/`) tags every scene set at one of these locations, the boardroom cutaways at
Kinashi Tower included. The news reports and the scenes at the hospital, the substation and the registrar have
`#bgm_stop`. A scene the story reaches without the map, such as chapter four's garage morning after the boardroom,
still has its tag: the track playing is the previous scene's, not its own.

## Adding a track

1. Put the music in `content/music/location/` and import it with **Loop** on (the Import dock; `loop=true` in its
   `.import`). Should a stream not loop, the player starts it over when it ends, with a short gap.
2. Create a `LocationTrackResource` there, named after its id (`content/music/location/garage.tres`). Set **Id** to the
   bgm id writers will use, and **Stream** to the music.
3. In `scenes/location_music.tscn`, add it to the `LocationMusic` node's **Tracks**.

| Field | Holds |
| --- | --- |
| **Id** | The bgm id of `#bgm_<id>`, e.g. `garage`. Matched in any capitalisation. It may not be `stop`. |
| **Stream** | The looping music. |

The node warns, in the log and in the editor's scene tree, about a track it leaves out. That is a track with no id,
no stream, the id `stop`, or an id an earlier track already has (the first one wins).

## How it works

`LocationMusicNode` (`nodes/`) is `scenes/location_music.tscn`, which the city map instances as `LocationMusic`. It is
a bus participant, so the bus wires it with the rest of the city map, and it needs no connections. It plays nothing
itself: it asks the `Music` autoload ([music.md](music.md)) for the tracks, on the `location` channel.

- **What it hears.** On a `StoryLineEvent`, it reads the line's tags with `LocationMusicTags` (`models/`). A
  `#bgm_<id>` asks for the track (`MusicPlayRequestedEvent`), under its registered id, and `#bgm_stop` asks for a stop
  (`MusicStopRequestedEvent`). An id no track has asks for a stop too. A `MapOptionsOfferedEvent`,
  `StoryEndedEvent`, `StoryFailedEvent` or `SceneChangeRequestedEvent` stops it. The dialog publishes
  `MapOptionsOfferedEvent` as it steps aside for the map.
- **What plays.** The autoload decides and plays: the track playing, asked for again, plays on, and a new one
  crossfades with it. Each track fades in on a player of its own, on the `Music` bus, and fades through the pause
  menu.
- **Changing scene.** The music player outlives the city map, so the node stops the location channel when a change of
  scene is asked for, before the map goes. The city map after a drive starts silent, and the scene the player arrives
  at starts its track. The map music, on the `background` channel, crossfades into the next scene's theme.

### Telemetry

Every change is published by the music player as a `MusicChangedEvent(Channel, Clip, Previous)`, with `Channel`
`location`, so the session's telemetry shows what played and when. `Clip` is the id that now plays (empty for none),
and `Previous` the one before it. What a line asked for is in its `StoryLineEvent`'s tags, and in the
`MusicPlayRequestedEvent` or `MusicStopRequestedEvent` that followed it.

## Scene hookup

`scenes/city_map.tscn` carries this already:

1. Under the `Map` root, instance `scenes/location_music.tscn`, named `LocationMusic`.
2. Nothing to connect: the bus finds it.

## Verification

- `tests/InteractiveFiction.Domain.Tests/music/models/` tests the tag reading and the channels' decisions.
- `CampaignLocationMusicTests` checks that every `#bgm_` id in the campaign is `stop` or a registered track, that no
  track is called `stop`, and that `story.json` matches its source.
- `tests/godot/music-verification.tscn` checks the hookup and the playback, in the scene and through the game
  ([tests/godot/README.md](../../../tests/godot/README.md#music-verification)).
