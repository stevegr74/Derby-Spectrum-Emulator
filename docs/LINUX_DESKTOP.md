# DERBY for Linux

The Linux frontend uses the same emulator core as the Windows app. This first
version covers stock 48K and original 128K, keyboard input, beeper and AY audio,
SNA/Z80/SZX snapshots, and TAP/TZX playback. The Windows debugger, Game Library,
Quick States, disks, and host joystick and mouse configuration are not included.
Later Spectrum models and desktop tools are tracked in the
[Linux feature parity roadmap](../README.md#roadmap).

## Run

Install the SDK specified by [global.json](../global.json), the .NET 8 runtime,
and the SDL2 runtime for your distribution (for example, `libsdl2-2.0-0` on
Debian 12). Zenity is optional and provides the file picker.

From the repository:

```sh
dotnet run --project Derby.Linux
dotnet run --project Derby.Linux -- --48 "/path/to/game.tap"
```

You can also drop a supported file onto the window. The frontend includes the
bundled 48K and 128K ROMs; files are not uploaded or copied into the project.

## Controls

| Key | Action |
| --- | --- |
| F1 | Help |
| F3 | Switch between 48K and 128K and reset |
| F5 | Play, stop, or resume tape |
| F6 | Load tape or snapshot |
| F7 | Insert or replace a tape without starting playback |
| F8 | Rewind a stopped or finished tape without resetting |
| Shift | Caps Shift |
| Ctrl or Alt | Symbol Shift |
| Esc | Break |

The window title shows the current model and media. The Spectrum display scales
with the window and retains its aspect ratio.

## Smoke Check

```sh
dotnet run --project Derby.Linux.Smoke
```

The smoke project exercises SDL events, the BASIC ROM, rendered frames, queued
audio, a generated snapshot, and a generated tape. Supply a real snapshot and
tape path after `--` to check those files as well. In a headless environment
`SDL_VIDEODRIVER=dummy SDL_AUDIODRIVER=dummy` checks software paths only; it
does not verify a visible window, physical keyboard, or audible output.

CI runs `bash .github/scripts/run-linux-smoke.sh` on Ubuntu with Xvfb and an
ALSA null device. This uses the generated fixtures, not local game files.

The v1 smoke pass on Debian 12 x86-64 used Xvfb for display and an ALSA null
device for queued beeper playback. It covered BASIC keyboard entry, modifier
release, tape transport and rewind, and real media (`Chuckie Egg.sna` and
`Rotozlow.tap`). Physical speaker output and a Wayland session were not tested.
