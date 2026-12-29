# DERBY Developer Guide

Work from the repository root or open [Derby.sln](../Derby.sln) in your IDE.
Use the .NET 10 SDK selected by [global.json](../global.json). All projects
target .NET 10; the WinForms app and its tests require Windows.
For Linux-only builds and smoke checks, see [DERBY for Linux](LINUX_DESKTOP.md).
The [Web player](WEB_PLAYER.md) builds separately so the desktop solution does
not require the WebAssembly workload.

## Architecture

### Solution Tree

Tracked folders and key files are shown below. Build outputs and local media
are not part of the solution layout.

```text
.
|-- Derby.Core/                 Platform-neutral emulator (net10.0)
|   |-- Audio/                  AY, beeper, and sample timing
|   |-- Debugging/              Instruction-boundary execution control
|   |-- Disk/                   +3 and +D controllers, DSK and MGT parsing
|   |-- Input/                  Emulated input state and interfaces
|   |-- Memory/                 Paging state and address mapping
|   |-- Pokes/                  Poke validation, matching, apply, and restore
|   |-- Properties/             Assembly metadata
|   |-- Tape/                   Transport, timing, planning, execution, and continuation
|   |   `-- Formats/
|   |       |-- Tap/            TAP parsing and BASIC bootstrap
|   |       `-- Tzx/            TZX parsing and playback data
|   |-- Ula/                    Timing profiles and beam-aware raster capture
|   `-- Z80/                    CPU execution and instruction decoding
|-- Derby.Windows/              WinForms frontend (net10.0-windows10.0.19041.0)
|   |-- Audio/                  Windows audio output and buffering
|   |-- Disassembly/            Debugger, listing analysis, and memory inspection
|   |-- Forms/                  Main window, dialogs, and shared styles
|   |-- Host/                   Emulation session, pause ownership, and UI snapshots
|   |-- Input/                  Windows keyboard, joystick, and mouse adapters
|   |-- Media/                  Game Library and recent files
|   |-- Properties/             Assembly metadata
|   `-- Video/                  Scaling, display filters, and overlays
|-- Derby.Desktop/              Source shared by the desktop frontends
|-- Derby.Linux/                SDL2 frontend for Linux
|-- Derby.Linux.Smoke/          Linux SDL integration smoke checks
|-- Derby.Web/                  WebAssembly frontend and browser smoke tests
|-- Derby.Tests/                Core unit and regression tests
|-- Derby.Windows.Tests/        Windows host and UI tests
|-- Derby.ManualHarness/        Headless diagnostics and captures
|-- Derby.Z80Compliance/        ZEXDOC and ZEXALL runner
|-- Pokes/                      Editable poke catalogue and format guide
|-- ROMs/                       Bundled Spectrum ROMs and +D firmware
|-- assets/
|   `-- branding/               Product artwork and icons
|-- docs/
|   `-- images/                 Screenshots and design assets
|-- test-assets/
|   |-- ula/                    Timing validation runbook
|   `-- z80/                    CPU compliance fixtures
|-- .github/
|   |-- ISSUE_TEMPLATE/          Issue forms
|   |-- scripts/                 CI selection, Linux smoke, and desktop packaging
|   `-- workflows/              Windows CI, conditional Linux smoke, and manual releases
|-- .vscode/                     Editor, build, and launch settings
|-- .editorconfig                Formatting conventions
|-- Derby.sln                    Solution entry point
|-- Directory.Build.props        Shared build settings
|-- global.json                  .NET SDK selection
`-- README.md                    Getting started and roadmap
```

### Project Boundaries

`Derby.Core` does not depend on WinForms, `System.Drawing`, or a Windows audio
device. The Windows frontend adapts emulated video, audio, and input to the
host. `EmulationSession` owns the machine, background loop, and audio pipeline;
`MainForm` coordinates host actions. The core test project, manual harness, and
Z80 compliance runner depend only on Core.

On Windows, the host has separate timing for emulation and presentation.
[EmulationCycleBudget](../Derby.Windows/Host/EmulationCycleBudget.cs) carries
instruction overruns forward as cycle debt; it caps catch-up work and resets
when the machine scheduler resets. The source cadence comes from the machine
clock and T-states per frame, not the monitor. The Windows frontend renders
the same bitmap for either presenter. [DxgiFramePresenter](../Derby.Windows/Video/DxgiFramePresenter.cs)
submits it to a flip-model swap chain with one frame in flight. The main form
retains at most one prepared bitmap while waiting for capacity and discards it
on an explicit redraw or machine reset. The fallback is WinForms painting
with its existing compositor timing.

Keep machine behaviour in Core and host devices, dialogs, and overlays in
their respective frontends. The Linux SDL2 loop owns its machine on the event
thread. For tape work, the TAP and TZX paths feed a common transport; loading
decisions use the media structure, ROM capability, and machine behaviour,
not game names or hashes.

See [Tape State Ownership](TAPE_STATE_OWNERSHIP.md) for the tape lifecycle and
[Design Language](DESIGN_LANGUAGE.md) for Windows UI work.

For a worked port decoder, input ownership and the checklist for adding devices,
see [Adding expansion interfaces](EXPANSION_INTERFACES.md).

## Build And Run

```powershell
dotnet restore Derby.sln
dotnet build Derby.sln -c Release --no-restore
dotnet run --project Derby.Windows -c Release --no-build
```

The Windows project copies the bundled ROMs and poke catalogue to its output
directory. VS Code launch settings are in [`.vscode/launch.json`](../.vscode/launch.json).
See [Contributing](../CONTRIBUTING.md) for the branch and review workflow.

## Desktop Release Packaging

Desktop releases are deliberate checkpoints, not a result of ordinary
pushes. Wait for CI to pass on the `master` commit you want to release.
Run **Package desktop release** from the Actions tab on `master` with a
version such as `0.1.0`. The workflow checks CI for the exact commit,
selects the latest serviced [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0),
and creates downloadable artifacts only. It does not create Git tags or
GitHub releases.

To build both packages locally, use a clean worktree, PowerShell 7.4+, and
the SDK matching the requested runtime patch (10.0.404 for this example):

```powershell
./.github/scripts/build-desktop-release.ps1 -Version 0.1.0 -Runtime win-x64 -RuntimeVersion 10.0.15
./.github/scripts/build-desktop-release.ps1 -Version 0.1.0 -Runtime linux-x64 -RuntimeVersion 10.0.15
```

From `artifacts/desktop-release/` or the Actions downloads, extract both
archives and test the packaged executables on their target platforms.
Verify the checksums and the commit in `BUILD.json`. When ready, create a
draft GitHub release with a version tag pointing to that exact commit,
attach the two archives and their checksums, and describe the tested
platforms and Linux preview limitations. Mark public preview builds as
pre-releases, review the draft, then publish. Download both archives and
both checksum files without authentication and verify them. The Web player
is released separately.

See [Desktop Downloads](DESKTOP_DOWNLOADS.md) for user instructions.

## Tests

```powershell
dotnet test Derby.sln
```

[CI](../.github/workflows/ci.yml) builds the Windows solution, runs both test
projects, and retains TRX test results. Core regressions
cover CPU instructions and bus cycles, paging, ULA timing and raster output,
audio, snapshots, and tape state transitions. Windows tests cover host
lifecycle, input, and dialog workflows.

The Windows job always runs for pushes to `master` and pull requests targeting
it. The `build-test-and-cpu-compliance` check is required on `master`.
ZEXDOC and ZEXALL run when the diff touches `Derby.Core/Z80/`, excluding the
disassembler and its instruction listing type. Manual runs check the selected
commit against its parent; if Git cannot establish the diff, compliance runs.
CI also runs the [Linux smoke checks](LINUX_DESKTOP.md#smoke-check) when the
Linux frontend, the shared core, bundled ROMs, or build/CI configuration
changes. Manual workflow runs include both platforms.

The [browser smoke test](WEB_PLAYER.md#browser-smoke-test) runs separately
against a static Web publish. It is not part of the desktop CI workflow.

Add emulation regressions to `Derby.Tests` and Windows behaviour or layout
regressions to `Derby.Windows.Tests`. For manual media checks, record the
release, machine mode, and checkpoint actually reached in
[Verified Games and Media](VERIFIED_GAMES.md).

### Test Index

Start with the closest regression file, then run the solution suite before
handing back a behaviour change.

| Area | Start Here |
| --- | --- |
| CPU instructions and bus timing | [CPU microtests](../Derby.Tests/CpuMicroTests.cs), [block I/O flags](../Derby.Tests/BlockIoFlagTests.cs), [Q latch](../Derby.Tests/Z80QLatchTests.cs), [WZ/MEMPTR](../Derby.Tests/Z80MemptrTests.cs), [indexed timing](../Derby.Tests/Z80IndexedTimingTests.cs) |
| ROM boot, paging, and disks | [ROM smoke tests](../Derby.Tests/RomSmokeTests.cs), [+2A all-RAM maps and paging lock](../Derby.Tests/Plus2APagingTests.cs), [+3 disks](../Derby.Tests/Plus3DiskTests.cs), [+D disks](../Derby.Tests/PlusDTests.cs) |
| Contention, floating bus, and video | [ULA timing and floating bus](../Derby.Tests/UlaTimingTests.cs), [raster and shadow-screen capture](../Derby.Tests/UlaRasterCaptureTests.cs) |
| Tape parsing, loading, and transport | [TAP](../Derby.Tests/TapLoaderTests.cs), [TZX](../Derby.Tests/TzxLoaderTests.cs), [ROM traps and EAR playback](../Derby.Tests/MountedTapePlaybackTests.cs), [transport integration](../Derby.Tests/TapeTransportIntegrationTests.cs) |
| Snapshots and replay | [SNA](../Derby.Tests/SnapshotLoaderTests.cs), [Z80](../Derby.Tests/Z80SnapshotLoaderTests.cs), [SZX](../Derby.Tests/SzxSnapshotLoaderTests.cs), [RZX](../Derby.Tests/RzxLoaderTests.cs) |
| Audio timing and transitions | [Sample clock](../Derby.Tests/TStateSampleClockTests.cs), [turbo handoff](../Derby.Tests/AudioTransitionTests.cs), [Windows audio pipeline](../Derby.Windows.Tests/AudioPipelineTests.cs) |
| Quick State and recovery | [Machine and media state](../Derby.Tests/QuickStateTests.cs), [archive persistence and corruption](../Derby.Windows.Tests/QuickStateArchiveStoreTests.cs), [slot manager](../Derby.Windows.Tests/QuickStateManagerFormTests.cs) |
| Windows host and controls | [Pause leases](../Derby.Windows.Tests/EmulationPauseLeaseManagerTests.cs), [keyboard pipeline](../Derby.Windows.Tests/SpectrumKeyboardPipelineTests.cs), [USB joysticks](../Derby.Windows.Tests/HostJoystickInputTests.cs), [menu and shortcuts](../Derby.Windows.Tests/MainFormMenuTests.cs) |
| Windows frame timing and presentation | [Cycle budget](../Derby.Windows.Tests/EmulationCycleBudgetTests.cs), [WinForms paint fallback](../Derby.Windows.Tests/PresentationPictureBoxTests.cs), [PAL TV pixel and stride regressions](../Derby.Windows.Tests/PalTvFilterTests.cs) |
| Debugger and pokes | [Execution control](../Derby.Tests/DebuggerExecutionControllerTests.cs), [debugger UI](../Derby.Windows.Tests/DisassemblerFormInteractionTests.cs), [poke matching and restore](../Derby.Tests/PokeManagerTests.cs), [import and verification](../Derby.Tests/PokeImportTests.cs), [Poke Manager UI](../Derby.Windows.Tests/PokeManagerFormInteractionTests.cs) |

## Manual Harness

Run the emulator without the UI to capture machine state:

```text
dotnet run --project Derby.ManualHarness
```

Its generic diagnostics accept `frames=`, `model=48|128`, `quiet=1`, `audioanalysis=1`, `dumpblocks=1`, `strategy=`,
scheduled key/register/memory/tape-replacement events, memory-write watches, instruction traces, and
execution breakpoints. It writes a machine dump and BMP frame image only for the run being
investigated; audio analysis reports generated frame/sample counts, nonzero samples,
peak, RMS, clipping, and maximum adjacent-sample delta. Game-specific probes are
deliberately kept out of the harness.

Schedule mouse input with repeatable `mouse=frame:dx:dy:buttons` arguments
(right/up are positive; button bits are 1=right, 2=left, 4=middle). These events
default to Kempston Mouse. Use `mouse=amx` to start with AMX, or schedule changes
with `mousetype=frame:off|amx|kempston`.

The [ULA timing validation runbook](../test-assets/ula/README.md) records how the
48K/128K Timing Test and floating-bus diagnostics are run without redistributing
their GPL-licensed media. It also records how Overscan checks machine timing
and which diagnostics were rerun after the taken-`JR` contention fix.

The headless harness also supports a read-only +D drive with the 8 KB
G+DOS ROM and 80-track double-sided `.mgt` images. On original 128K, choose
`128 BASIC` and type `RUN` to start a disk with `+SYS` and `AUTO`:

```text
dotnet run --project Derby.ManualHarness -c Release -- disk.mgt model=128 plusdrom=ROMs/plusd.rom quiet=1 frames=3600 "120:down:down,125:down:up,133:enter:down,138:enter:up,246:r:down,251:r:up,259:u:down,264:u:up,272:n:down,277:n:up,285:enter:down,290:enter:up"
```

This is a polled WD1772 subset for drive 1, not a full controller model.
See the [MGT filesystem reference](https://sinclair.wiki.zxnet.co.uk/wiki/MGT_filesystem)
for the disk layout.
Use `F8` on Windows or Linux for the same images and firmware. See the
[Windows User Guide](USER_GUIDE.md#d-disk-images) or the
[Linux disk guide](LINUX_DESKTOP.md#disks) for first use and disk swaps.

> Intended for debugging, not performance measurement.

## Z80 Compliance Runner

A dedicated headless runner is included for CPU validation:

```text
dotnet run -c Release --project Derby.Z80Compliance -- test-assets/z80/zexdoc.com 7000000000
dotnet run -c Release --project Derby.Z80Compliance -- test-assets/z80/zexall.com 7000000000
```

The runner executes the suites in a minimal CP/M-style environment without
real-time throttling. The final argument is an instruction-step limit, not a
clock rate. These suites complement the timed bus tests and do not establish
Spectrum-wide timing conformance.
