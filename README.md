# DERBY

![DERBY wordmark](assets/branding/derby-wordmark.svg)

[![CI](https://github.com/stevegr74/Derby-Spectrum-Emulator/actions/workflows/ci.yml/badge.svg)](https://github.com/stevegr74/Derby-Spectrum-Emulator/actions/workflows/ci.yml)

DERBY is a ZX Spectrum emulator written from scratch in C#. Windows is the
primary frontend. Windows and Linux run the original 48K and 128K, grey +2,
+2A, and +3. The Web frontend supports the original 48K and 128K. The name comes
from Sinclair's development codename for the Spectrum 128.

## Getting Started

### Desktop Downloads

[DERBY 0.1.0](https://github.com/stevegr74/Derby-Spectrum-Emulator/releases/tag/v0.1.0)
is the first public desktop pre-release, for people to try and give feedback.
It is a tested checkpoint, not a 1.0 release or completion of the roadmap.
Choose the portable Windows x64 ZIP or the Linux x64 preview tarball in the
[desktop download guide](docs/DESKTOP_DOWNLOADS.md). Both bundle .NET; Linux
still needs SDL2 and Zenity for its dialogs.

The 0.1.0 desktop packages support the five listed Spectrum models, tapes,
snapshots, recordings, read-only disk images and eight Quick State slots.
The Windows package includes Game Library, debugger and Poke Manager; the Linux
0.1.0 package does not. Game Library is available in current Linux source builds.
See the [Linux guide](docs/LINUX_DESKTOP.md#game-library) for details.

### Build From Source

On Windows with the .NET 10 SDK, run:

```powershell
dotnet run --project Derby.Windows
```

The project copies the bundled ROMs beside the executable. DERBY starts at the
original 128K menu. Right-click the display for the menu, select a different
machine under **F3 - Machine**, or press **F1** for Help.

| To | Press |
| --- | --- |
| Load a TAP or TZX tape as a new game | `F6` |
| Insert or change tapes without resetting | `F7`, then `F5` when the game asks you to play the tape |
| Open the disk drive for DSK or MGT images | `F8` |
| Load a SNA, Z80, or SZX snapshot, or play an RZX recording | `F9` |

See the [Windows User Guide](docs/USER_GUIDE.md) or the
[Linux guide](docs/LINUX_DESKTOP.md) for controls and media workflows.
[Play DERBY in your browser](https://stevegr74.github.io/Derby-Spectrum-Emulator/)
or see the [Web Player guide](docs/WEB_PLAYER.md). The Web player is separate
from the desktop downloads.

## Features

These features and shortcuts describe the Windows frontend.

- Beam-aware video, including timed border and screen-bank changes; Digital,
  Soft CRT, and PAL TV display filters; an optional Soft Colour palette; and
  [Windows frame pacing](docs/USER_GUIDE.md#windows-frame-pacing).
- Clock-driven beeper and AY audio.
- Searchable local Game Library with persistent recents. Tape Transport adds
  named sections, bookmarks, saved side pairing, stopped scrubbing with audio
  preview, and [optional instant loading](docs/USER_GUIDE.md#instant-tape-loading)
  for eligible standard tapes.
- On-screen 48K and 128K keyboards, up to two USB joysticks on Windows
  (Kempston, Cursor, Sinclair 1, Sinclair 2 or Fuller), and optional
  Kempston or AMX mouse emulation.
- Quick State Manager (`F10`) with eight numbered slots, Windows Quick Save (`Ctrl+F10`) and Quick Load (`Ctrl+Shift+F10`), a bank-aware debugger with stepping
  and breakpoints (`F11`), and a [Poke Manager](docs/USER_GUIDE.md#chapter-9---poke-manager)
  with `.pok` import, per-cheat verification, and one-off writes.

[Verified Games and Media](docs/VERIFIED_GAMES.md) records the checkpoints
reached on tested releases, including games, raster demos, and audio demos.

## Screenshots

![DERBY showing the Spectrum 128K ROM menu](docs/images/emulator-128k-basic.png)

![Paused Z80 debugger showing the paging map, CPU state, and disassembly](docs/images/debugger-bank-aware.jpg)

![Windows Quick State Manager with Move to slot… and eight numbered slots](docs/images/quick-state-slots.png)

## Current Limitations

- The +3 supports one read-only DSK drive (A:). The separate +D interface
  supports one read-only MGT drive on 48K, 128K, and grey +2.
  Windows Quick States support both drives, empty or mounted. Restore requires
  the matching disk image if one was mounted and the matching G+DOS ROM for +D.
- Desktop SZX import supports 48K, original 128K, grey +2, +2A, and +3 with
  an empty drive. See [supported snapshot state](docs/USER_GUIDE.md#szx-snapshots).
- Some protected tapes and timing-sensitive titles have only partial coverage.
  The [compatibility list](docs/VERIFIED_GAMES.md) records known gaps.
- The browser player has no +2, +2A, +3, or disk support. See the
  [Web Player limitations](docs/WEB_PLAYER.md#limitations).

## Implementation Notes

- Fast tape bootstrap is capability-gated. Unsupported BASIC loader control
  flow falls back to the real ROM autorun path with the remaining tape mounted.
- Protected playback preserves exact tape pulse and EAR state. Quick State
  also preserves that state, loader continuation, and replay position within
  the same DERBY session. Persisted slots do not reopen active media streams
  after restart.
- The background emulation loop owns mutable machine state. The UI consumes
  copied snapshots and uses nested pause leases for safe inspection.

## Architecture and Tests

| Project | Purpose |
| --- | --- |
| [Derby.Core](Derby.Core/) | Platform-neutral CPU, ULA, audio, input, and media |
| [Derby.Windows](Derby.Windows/) | WinForms frontend and Windows input, audio, and display adapters |
| [Derby.Linux](Derby.Linux/) | SDL2 desktop frontend for Linux; [setup and controls](docs/LINUX_DESKTOP.md) |
| [Derby.Web](Derby.Web/) | Standalone 48K and 128K WebAssembly player; [setup and controls](docs/WEB_PLAYER.md) |
| [Derby.Tests](Derby.Tests/) and [Derby.Windows.Tests](Derby.Windows.Tests/) | Core regressions and Windows host and UI tests |
| [Derby.ManualHarness](Derby.ManualHarness/) and [Derby.Z80Compliance](Derby.Z80Compliance/) | Headless diagnostics and CPU compliance |

Run `dotnet test` on Windows. CI builds the solution, runs both test projects,
and runs ZEXDOC and ZEXALL when the CPU core changes. Those suites test CPU behaviour, not full
machine timing. See the [solution tree](docs/DEVELOPMENT.md#solution-tree)
and [developer workflow](docs/DEVELOPMENT.md#build-and-run) for build commands,
diagnostic examples, and timing validation.

## Roadmap

**Milestone 37: Linux desktop feature parity (in progress).** Keep Windows as the primary
frontend and bring features to Linux in stages, using the shared core and Linux
input and UI adapters rather than porting WinForms.

- **Machines and media:** Grey +2, +2A, and +3; read-only +3 DSK and +D MGT
  drives; and RZX playback are available. Tape Transport has a timeline,
  named sections, stopped-only seeking, persistent bookmarks, and saved side
  pairing. Tape audio preview is still planned.
- **Player tools:** Linux has the eight-slot F10 Quick State Manager and a
  right-click Game Library with folder search and persistent recent games.
  Poke Manager, on-screen keyboard, and display filters remain planned.
- **Input and diagnostics:** Controller mapping, Kempston and AMX mouse,
  and the debugger and diagnostic tools.

**Web touch controls.** The Web Player has an on-screen keyboard and a
single touch joystick with Fire. Select Kempston, Cursor or one of the two
Sinclair mappings. See the [Web Player guide](docs/WEB_PLAYER.md#touch-joystick).

| Milestone | Planned work |
| --- | --- |
| 39 | [Independent ULA, ASIC, and raster diagnostics](docs/ROADMAP.md#milestone-39---ula-asic-and-raster-validation) |
| 40 | [Tape waveform and EAR timing validation](docs/ROADMAP.md#milestone-40---tape-waveform-and-ear-validation) |
| 41 | [AY and beeper validation](docs/ROADMAP.md#milestone-41---ay-and-beeper-validation) |
| 42 | [Read-only disk controller validation](docs/ROADMAP.md#milestone-42---read-only-disk-controller-validation) |
| 48 | [Export a Quick State as a snapshot image](docs/ROADMAP.md#milestone-48---quick-state-snapshot-export) |

Other planned work includes broader +D compatibility, more game and demo
validation, PAL TV calibration across the full colour range, and an optional
artwork grid alongside the searchable Game Library.

See [Milestone History](docs/MILESTONE_HISTORY.md) for completed milestones
and their validation evidence.

## Contributing and License

See [Contributing](CONTRIBUTING.md), the [UI Design Language](docs/DESIGN_LANGUAGE.md),
and the [Tape State Ownership](docs/TAPE_STATE_OWNERSHIP.md) notes. The code is
[MIT licensed](LICENSE); the bundled system and +D ROMs retain their respective
copyrights. See the [ROM notes](ROMs/README.md) for the system ROMs.
