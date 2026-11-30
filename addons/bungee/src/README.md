# BungeeEngineNode

The addon's engine audio script (`../bungee_engine_audio.gd`) needs the native class
`BungeeEngineNode`. This folder builds that class on top of the open-source
[Bungee](https://github.com/bungee-audio-stretch/bungee) library and
[godot-cpp](https://github.com/godotengine/godot-cpp) 10.0.0 (Godot 4.7 API), for Linux and
Windows.

The addon originally shipped the class only for Windows, as closed-source prebuilt DLLs
(`bungee_granular_v2.windows.x86_64.dll` and `bungee.dll`). Those corrupted the heap when Godot
unloaded them while the game quit: the game crashed on exit with `0xC0000374`. They have been
replaced by the library built from this source, so both platforms run the same code.

`../bin/bungee.gdextension` loads `../bin/bungee_engine.windows.x86_64.dll` on Windows and
`../bin/libbungee_engine.linux.x86_64.so` on Linux. The built libraries are committed (through Git
LFS), so you only need to rebuild them after changing this source.

## Building

Requires CMake 3.30 or newer. CMake downloads godot-cpp and Bungee at the commits pinned in
`CMakeLists.txt` and writes the library straight to `../bin/`. The build directories live under
`.godot/`, which git and Godot both ignore. Restart the editor afterwards so it reloads the
extension.

### Linux

Requires a C++20 compiler. From the repository root:

```bash
cmake -S addons/bungee/src -B .godot/bungee-build -DCMAKE_BUILD_TYPE=Release
cmake --build .godot/bungee-build -j
```

The library links the C++ runtime statically and only needs glibc. Built on Ubuntu 24.04, it
requires glibc 2.38 or newer (Ubuntu 24.04, Debian 13, Fedora 39 and later); build on an older
distribution to support older systems.

### Windows

Cross-compiled from Linux with MinGW-w64 (posix thread model; on Ubuntu,
`apt install g++-mingw-w64-x86-64-posix`). From the repository root:

```bash
cmake -S addons/bungee/src -B .godot/bungee-build-windows -DCMAKE_BUILD_TYPE=Release \
    -DCMAKE_TOOLCHAIN_FILE="$PWD/addons/bungee/src/mingw-w64-x86_64.cmake"
cmake --build .godot/bungee-build-windows -j
```

The DLL links libstdc++, libgcc and winpthreads statically, so it only imports `KERNEL32.dll` and
`msvcrt.dll`, which every Windows install has. Check with
`x86_64-w64-mingw32-objdump -p addons/bungee/bin/bungee_engine.windows.x86_64.dll | grep "DLL Name"`.

## Behaviour

The class mirrors the interface of the addon's original Windows library, which is all the script
uses:

| Member | Meaning |
| --- | --- |
| `load_sound(stream: AudioStreamWAV, output_sample_rate: int)` | Load an uncompressed 8/16-bit PCM WAV and output at the given rate. |
| `render_audio_frames(frame_count: int) -> PackedVector2Array` | Synthesise the next stereo frames. |
| `set_playback_position(seconds)`, `get_playback_position()` | The cursor in the recording, in seconds. It stops at either end. |
| `speed` | Seconds of recording per second of output; negative plays backwards, 0 holds the cursor. |
| `pitch` | Frequency multiplier, clamped to 0.25..4. |

The cursor moves at `speed * pitch`, as it did in the original Windows library: the script was
tuned against that and compensates for it.
