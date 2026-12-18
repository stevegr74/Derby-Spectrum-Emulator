# DERBY for Linux

The SDL2 frontend shares the emulator core with Windows. It supports stock
48K, original 128K, grey +2, +2A, and +3, with keyboard input and beeper and
AY audio. It opens tapes, snapshots, RZX recordings, and read-only disks.
The debugger and joystick and mouse adapters
are not included. The remaining work is tracked in the
[Linux feature parity roadmap](../README.md#roadmap).

## Run

The [0.1.0 Linux x64 preview](DESKTOP_DOWNLOADS.md#linux-x64-preview) bundles
.NET. Extract the tarball and run `./Derby.Linux`. Running from source instead
requires the .NET 10 SDK specified by [global.json](../global.json).

Either way, install SDL2 (for example, `libsdl2-2.0-0` on Debian 12).
Install Zenity for the file pickers, Disk Drive, Tape
Transport, Quick State and Game Library dialogs. Without Zenity, you can still drop files
onto the window or open them from the command line. Dropping a disk that
needs different hardware still requires a reset confirmation.

From the repository:

```sh
dotnet run --project Derby.Linux
dotnet run --project Derby.Linux -- --48 "/path/to/game.tap"
dotnet run --project Derby.Linux -- --plus3 "/path/to/game.dsk"
```

The model options are `--48`, `--128`, `--plus2`, `--plus2a`, and
`--plus3`. The frontend copies the bundled ROMs alongside the executable.
Media is opened locally.

## Controls

| Key | Action |
| --- | --- |
| F1 | Help |
| F3 | Cycle 128K, 48K, grey +2, +2A, and +3, resetting when switching |
| F5 | Play, stop, or resume tape |
| Shift+F5 | Open Tape Transport for the timeline, named sections, bookmarks, side pairing, and rewind |
| F6 | Load a TAP or TZX tape |
| F7 | Insert or replace a tape without starting playback |
| F8 | Open Disk Drive to insert, replace, or eject a disk |
| F9 | Load an SNA, Z80, or SZX snapshot, or play an RZX recording |
| F10 | Open the paused eight-slot Quick State Manager (unavailable on +3 or with +D attached) |
| Right-click the display | Open Game Library (source builds after 0.1.0) |
| Shift | Caps Shift |
| Ctrl or Alt | Symbol Shift |
| Esc | Break |

The window title shows the current model and media. The Spectrum display scales
with the window and retains its aspect ratio.

## Game Library

In source builds after 0.1.0, right-click the display and choose
**Change folder...** to point DERBY at your games. The library lists
supported tapes, snapshots, RZX recordings and disks in that folder, but
does not scan subfolders. Use **All games** to browse or **Search...** to
match words in filenames regardless of case or order.

Select a tape, snapshot or recording to open it. Selecting a disk opens
Disk Drive with that image selected, so you can confirm the insertion
and any required machine reset. The existing file pickers and hotkeys
remain available. **Recent games** lists the last 12 distinct files
successfully opened, most recent first, including those opened outside
the library. Inserting a stopped tape or swapping a side does not add a
recent entry. The folder and recents are saved in
`$XDG_DATA_HOME/derby/game-library.json` (normally
`~/.local/share/derby/game-library.json`).

## SZX Snapshots

In current source builds, F9 and drag-and-drop select the machine profile
declared by a supported SZX snapshot: 48K, original 128K, grey +2, +2A, or +3.
The +3 starts with an empty drive. Snapshots containing mounted disks,
custom ROMs or unsupported hardware state are rejected without replacing
the current session. See [SZX Snapshots](USER_GUIDE.md#szx-snapshots).

## Tape Transport

Press `Shift+F5` to see the mounted filename, playback state, and position.
When the tape is stopped or paused, choose a named section or select
**Seek on timeline...** to move the slider and confirm the new position.
The percentage follows the tape structure, not elapsed minutes. The
position can snap to the next playable signal if it falls on metadata.

Seeking leaves the tape stopped. Use **Play or resume tape** or `F5` when
the game asks for tape input. Stop or pause playback before seeking.

While stopped, open **Bookmarks...** and choose **Add bookmark...** to name
the current position, or select a saved bookmark to jump to it without
playing. **Delete bookmark...** removes a bookmark after confirmation.
Bookmarks survive restarting DERBY and are tied to the tape contents, not
the filename. They are stored under `$XDG_DATA_HOME/derby/tape-bookmarks/`
(by default, `~/.local/share/derby/tape-bookmarks/`).

For a two-sided tape, open **Tape sides...** while stopped or at tape end
and choose **Pair another side...**. Pick the other TAP or TZX; this saves
the pair without changing tapes. Use **Switch to [filename]** when the game
needs the other side. The game is not reset, and the new side stays stopped.
Seek to the requested section if needed, then press `F5` to play. If the
file moved, locate it when prompted; a different image will not be accepted.
Pairs are saved in `$XDG_DATA_HOME/derby/tape-side-pairs.json` (normally
`~/.local/share/derby/tape-side-pairs.json`). **Remove pairing** leaves
bookmarks on both sides intact.

Verified on Debian 12 with Impossamole in original 128K: after restarting
DERBY, the saved pair switched to Side 2 at `START TAPE` without playing.
Selecting Orient and pressing `F5` loaded the level, stopped before the
next record, and reached gameplay after Fire.

## Disks

- **+3 DSK:** Open Disk Drive with F8 and choose a DSK. If needed, confirm
  switching to +3 and resetting. Choose **Loader** on the Spectrum menu to
  boot it. The +2A shares ROMs with the +3 but does not have a drive.
- **+D MGT:** F8 attaches the +D interface on 48K, 128K, or grey +2 after
  reset confirmation. On +2A or +3, it offers to switch to original 128K first.
  The frontend uses `ROMs/plusd.rom` or asks you to browse for an 8 KB G+DOS ROM.
  At the 48K BASIC prompt, press **R** for **RUN** and then Enter. In 128
  BASIC, type `RUN`.
- **Replacing or ejecting** on the currently attached drive keeps the machine
  running without resetting it. Ejecting a +D disk leaves the interface
  attached. Images are read-only. Canceling a switch or ROM browse leaves
  the current machine and disk in place.

## Quick States

Press `F10` to pause and open eight slots. Choose a slot to **Save**, **Load**,
or **Delete** it. Replacing or deleting an occupied slot requires
confirmation. Quick States are unavailable on the +3 and while +D is
attached, even with no disk inserted.

Like Windows, restoring within the same DERBY session restores the mounted
tape, its exact pulse position, loader continuation, and RZX replay position.
After closing and reopening DERBY, a slot restores the machine profile,
CPU, RAM, paging, AY registers, and interrupt timing, but does not reopen tape or RZX
streams. The Linux dialog lists the media, model, and saved time for each
occupied slot. All slots are kept in `$XDG_DATA_HOME/derby/quick-states.dat`
(normally `~/.local/share/derby/quick-states.dat`).

## Smoke Check

```sh
dotnet run --project Derby.Linux.Smoke
```

The smoke project exercises SDL events, BASIC input, the five ROM profiles,
queued audio, F6-F10 routing, and read-only disks. Its scripted dialog responses
test named sections, stopped-only seeking and cancellation, file selection,
reset cancellation, firmware browsing, and disk swap. Separate smoke
processes check bookmarks, side pairing, Game Library folder and recents,
and Quick State slot persistence
across restarts. The Quick State smoke test also resumes a native ROM tape
load in the same session after switching models. These checks run
without requiring Zenity in CI. Supply a snapshot and tape path after `--`
to check real files. To additionally exercise the ROM boot and disk swap
paths, append a bootable DSK, a bootable G+DOS MGT, and a replacement MGT.

In a headless environment, `SDL_VIDEODRIVER=dummy SDL_AUDIODRIVER=dummy`
checks software paths only; it
does not verify a visible window, physical keyboard, or audible output.

CI runs `bash .github/scripts/run-linux-smoke.sh` on Ubuntu with Xvfb and an
ALSA null device. This uses the generated fixtures, not local game files.

The v1 smoke pass on Debian 12 x86-64 used Xvfb for display and an ALSA null
device for queued beeper playback. It covered BASIC keyboard entry, modifier
release, tape transport and rewind, and real media (`Chuckie Egg.sna` and
`Rotozlow.tap`).

The models and disks pass on Debian 12 also exercised the real Zenity
pickers and drive dialog, including canceling a +3 reset and mounting and
ejecting a DSK. Captain Blood booted through the +3 Loader. Monkey Island
Disc 1 booted through G+DOS and accepted a live replacement without a reset.
That check did not reach the gameplay-triggered disk prompt, which remains
parked. Physical speaker output and Wayland were not tested.
