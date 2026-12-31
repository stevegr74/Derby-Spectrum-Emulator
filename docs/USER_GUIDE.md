# DERBY User Guide

**Windows edition**  
**Covers:** 48K, 128K, grey +2, +2A, and +3 operation, Game Library, snapshots, tape and disk images, Quick State, controllers, pokes, and debugging

![DERBY at the 128K ROM menu](images/emulator-128k-basic.png)

This manual covers loading, play, controller setup, the Poke Manager, and the
debugger. See the [README](../README.md) for the project overview, the
[Developer Guide](DEVELOPMENT.md) for architecture and diagnostics, and
[Verified Games and Media](VERIFIED_GAMES.md) for tested releases.
For Linux-specific controls and setup, see [DERBY for Linux](LINUX_DESKTOP.md).

> **Documentation note:** Screens and controls shown here are captured from the current Windows build. Planned features are identified explicitly and are not presented as available commands.

## Contents

- [Chapter 1 - Getting Started](#chapter-1---getting-started)
- [Chapter 2 - Main Controls](#chapter-2---main-controls)
- [Game Library](#game-library)
- [Chapter 3 - Display And Status](#chapter-3---display-and-status)
- [Chapter 4 - Keyboard Input](#chapter-4---keyboard-input)
- [Chapter 5 - Snapshots And Recordings](#chapter-5---snapshots-and-recordings)
- [Chapter 6 - Tapes and Disks](#chapter-6---tapes-and-disks)
- [Chapter 7 - Quick State](#chapter-7---quick-state)
- [Chapter 8 - USB Joysticks](#chapter-8---usb-joysticks)
- [Chapter 9 - Poke Manager](#chapter-9---poke-manager)
- [Chapter 10 - Debugger And Disassembler](#chapter-10---debugger-and-disassembler)
- [Chapter 11 - Diagnostics](#chapter-11---diagnostics)
- [Chapter 12 - Troubleshooting](#chapter-12---troubleshooting)
- [Appendix A - Current Limitations](#appendix-a---current-limitations)

## Chapter 1 - Getting Started

The emulator models the original Spectrum 48K and 128K, grey +2, +2A, and +3.
Disk support is read-only: the +3 has a built-in drive, and the 48K, 128K, and
grey +2 can use the separate +D interface. The model affects ROM behaviour,
memory, timing, sound, and how some games divide their tape content. Select the
intended model before mounting a tape.

### Requirements

- For the [Windows x64 ZIP](DESKTOP_DOWNLOADS.md#windows-x64), extract the
  package and run `Derby.exe`. The desktop runtime is bundled.
- To build or run from source, use the .NET 10 SDK.
- The bundled production ROM files in the `ROMs` directory:
  - `48.rom`
  - `128-0.rom`
  - `128-1.rom`
  - `plus2-0.rom`
  - `plus2-1.rom`
  - `plus3-0.rom` through `plus3-3.rom`

From source, start the emulator with:

```text
dotnet run --project Derby.Windows
```

The emulator starts as a Spectrum 128K in `2x Enhanced` display mode and shows the 128K ROM menu.

### Machine Profiles

Right-click the display and open **F3 - Machine** to choose:

- **ZX Spectrum 128K:** original 128K hardware and ROM pair.
- **ZX Spectrum 48K:** original 48K hardware and 1982 ROM.
- **ZX Spectrum +2 (Grey):** original 128K-family hardware and grey +2 ROM pair.
- **ZX Spectrum +2A:** the four-ROM +2A profile with normal and special all-RAM paging.
- **ZX Spectrum +3:** shared four-ROM paging with a read-only disk drive A:.

Pressing `F3` resets and cycles through 128K, 48K, +2 Grey, +2A, and +3 in menu
order. The submenu selects any profile directly. Changing profile clears the
loaded media. System ROMs and the separate +D G+DOS ROM are bundled.

### First Use

1. Press `F1` to open the built-in control reference.
2. Press `F6` to load a tape, `F8` for disk images, or `F9` for snapshots or recordings.
3. Use the PC keyboard as the Spectrum keyboard, or configure a USB controller from the right-click menu.
4. Right-click the display whenever you prefer menus to function keys.

## Chapter 2 - Main Controls

The main window keeps permanent controls out of the Spectrum picture. Every command is available through a function key or the right-click menu.

### Built-in Help

Press `F1` to open Help. Emulation pauses while it is open. The first page lists every main-window shortcut; select a section on the left for Game Library, tape, disk, debugger, or input guidance. Use `F1`, `Escape`, or **Close** to return.

![Built-in Help window](images/help-controls.jpg)

*Figure 2.1. Built-in Help opens on the complete list of main shortcuts.*

| Key | Action |
| --- | --- |
| `F1` | Open or close Help; emulation pauses while Help is open |
| `F2` | Show or hide the status overlay |
| `F3` | Reset and cycle 128K, 48K, +2 Grey, +2A, and +3 machine profiles |
| `F4` | Cycle 1x Native, 2x Enhanced, and 3x Enhanced display sizes |
| `Shift+F4` | Cycle Digital, Soft CRT, Soft CRT with Mask, and PAL TV |
| `F5` | Play, stop, or resume the inserted tape |
| `Shift+F5` | Open Tape Transport |
| `F6` | Load a `.tap` or `.tzx` tape as a new game |
| `F7` | Insert or change tape without resetting; press Play or `F5` when ready |
| `F8` | Open Disk Drive for read-only +3 `.dsk` and +D `.mgt` images |
| `F9` | Load a `.sna`, `.z80`, or `.szx` snapshot, or play an `.rzx` recording |
| `F10` | Open Quick State Manager |
| `Ctrl+F10` | Quick Save (Windows) |
| `Ctrl+Shift+F10` | Quick Load (Windows) |
| `F11` | Open the paused debugger and disassembler |
| `F12` | Save a machine diagnostic dump and briefly show an on-screen badge |
| `Shift+F12` | Open Debug Dumps to open saved reports or locate them in File Explorer |
| Right-click, Menu key, or `Shift+F10` | Open the complete context menu |

The context menu keeps function keys in order and groups tape and disk, saved states and recordings, and debugging. Keyboard, Joystick, and Mouse share an input group. Poke Manager sits below it, separated by a divider.

![Complete right-click context menu](images/context-menu.png)

*Figure 2.2. Game Library sits above the tape and disk group. Unavailable actions remain visible but disabled.*

### Game Library

Right-click the emulator and choose **Game Library**, just above the tape controls. This pauses emulation. Choose your media folder with **Change folder...**; DERBY remembers it and lists supported files directly in that folder without copying or renaming them.

- **All games** searches titles and filenames as you type. Different releases, formats, and sides appear on separate rows. Select a row to see its filename.
- **Recent games** shows up to 12 successful opens, newest first, including opens from the existing file pickers. Tape-side changes and disk replacements are not added. A moved or deleted file is marked missing rather than matched to a different copy.
- Use the action button, double-click a row, or press **Enter** while the list has focus. A tape starts a new game like `F6`; snapshots and recordings use the same loaders as `F9`. **Open Disk Drive** shows the selected disk, but does not insert it until you confirm. Use Tape Transport or `F7` for a stopped tape side change.

![Game Library showing the searchable All games list, separate file formats, and the Load tape action](images/game-library.png)

![Recent games showing the last-opened time for each file](images/game-library-recents.png)

**Close** or **Esc** leaves the current game in place. The existing file pickers and function keys are unchanged.

## Chapter 3 - Display And Status

### Display Size

`F4` cycles these fixed output sizes:

- **1x Native:** `320x240`
- **2x Enhanced:** `640x480`
- **3x Enhanced:** `960x720`

With **Digital**, the enhanced modes use pixel-art scaling rather than smoothing the image as a photograph.

### Display Palette

On Windows, choose **F4 - Display > Palette > Soft Colour** for softer, less
saturated colours. The palette is separate from the display filter and works
with Digital or CRT filters. **Original** is the startup default.

### Display Filter

Press `Shift+F4` to cycle the filters, or choose one directly from
**F4 - Display > Display Filter** in the right-click menu. **Digital** is the
startup default. **Soft CRT** softens horizontal edges and gives scanlines a
gentle brightness falloff. **Soft CRT with Mask** adds a faint phosphor pattern
at 3x; at 1x and 2x it behaves like Soft CRT. **PAL TV** gives colour edges a
broader spread, with softer brightness edges and a small glow around bright
details. It does not add a phosphor mask. At 1x, there is no separate
scanline shading. These filters affect the Spectrum picture, including its border,
but not overlays, the machine state, or the F4 size cycle.

![The same Arkanoid loading frame at 3x in Digital and PAL TV](images/display-filters.png)

PAL TV's colour spread and cyan highlight were tuned using the composite photo
of the original 128K ROM menu in [Paul Farrow's video lead guide, page 11](https://mts.speccy.cz/doc/128_rgb.pdf#page=11).
The photograph is a reference for relative contrast and edge softness, not a
calibrated capture of every Spectrum colour. Digital does not use this tuning.
Windows reuses identical scanline colours at 2x and 3x to reduce PAL TV render
time without changing its pixels or appearance.

### Windows Frame Pacing

The Windows frontend redraws as emulated frames complete. When DirectX
presentation is available, DERBY submits the finished picture directly to a
display queue. If the queue is busy, DERBY holds that picture intact until
it can be submitted. No setting is needed. This does not change the Spectrum's
frame rate or blend successive frames.

The emulation clock is independent of the monitor refresh rate. At normal
speed, a stock PAL 48K Spectrum produces about 50.08 emulated frames per second
whether the monitor runs at 100 Hz, 144 Hz, or another rate. The host accounts
for instruction cycles that spill into the next scheduler tick rather than
letting them speed up the emulation.

If DirectX presentation is unavailable, DERBY uses WinForms painting. That
fallback can align redraws to the compositor at normal speed on the primary
monitor when suitable timing is available, typically at 72 Hz or above.
Turbo tape loading limits display updates on either path.
Windows refresh timing can still make individual frames stay visible for
different lengths of time. A steady FPS reading does not mean every frame was
visible for the same duration. This is more noticeable on Gigascreen images
that alternate two pictures, and a lower monitor refresh rate does not
necessarily reduce it.

### Status Overlay

Press `F2` to show or hide compact mint diagnostics at the top-right. FPS, machine profile, tape state, display size, and active filter each have their own line. The overlay moves down if needed to clear the tape message. An inserted tape is ready to play; an ended tape stays in the deck until you rewind, seek, or change it.

![F2 status overlay showing 128K, 2x Enhanced and Digital](images/status-overlay.jpg)

### Window Title

The main window title shows the game or program first. A short `Tape:` label appears for a different tape, such as the next side, or when you insert a tape without a named game. The original game tape is not listed twice, and playback state stays out of the title. Tape Transport always shows the current tape filename; hover over a shortened label to read the full filename.

### Tape Badge

Inserting or changing a stopped tape clears any previous badge without showing a pause indicator. The badge appears when playback starts.

Tape state changes appear at the top left of the emulated display:

- Full status text is shown for approximately three seconds.
- While tape is running, the display then reduces to a compact play icon.
- A pause or stop indication disappears after approximately five seconds; **Tape Ended** disappears after approximately three.
- Replacing tape media with a snapshot or recording clears the old tape indication immediately.

## Chapter 4 - Keyboard Input

The Windows frontend captures physical key messages before normal menu/control preprocessing and passes them to the emulated keyboard matrix on the emulation thread.

### Direct Keys

- Letters and numbers map to the corresponding Spectrum keys.
- `Enter` and `Space` map directly.
- PC `Shift` maps to Spectrum **CAPS SHIFT**.
- PC `Ctrl` or `Alt` maps to Spectrum **SYMBOL SHIFT**.
- Common punctuation is translated into the appropriate Spectrum SYMBOL SHIFT chord.
- Arrow keys generate the Spectrum cursor-key chords.

Shared Spectrum chords track each physical host key independently. Releasing one PC key will not incorrectly release a Spectrum modifier still owned by another held key.

### On-Screen Keyboard

Right-click the display and choose **Keyboard**. Use **48K rubber-key** or **128K** to change the key layout without changing the running machine. When the keyboard window has focus, **Page Up** selects 48K and **Page Down** selects 128K. The 128K layout has dedicated cursor, editing, and punctuation keys.

![On-screen keyboard in the 48K rubber-key layout](images/keyboard-48k.jpg)

![On-screen keyboard in the 128K layout](images/keyboard-128k.jpg)

- Click a key to tap it, or hold the mouse button to keep the key down. Releasing the button ends the press, even if the pointer has left the key.
- Click **CAPS SHIFT** or **SYMBOL SHIFT** to arm it for the next key; click it again to cancel. To enter extended mode on the 48K layout, click both Shift keys in succession. The 128K layout also has a dedicated **EXTEND MODE** key.
- The emulator keeps running while the keyboard is open. Physical Spectrum keys still work when the keyboard window has focus. Losing focus, closing the window, or switching layouts clears on-screen holds and armed modifiers.
- The keyboard opens beside the display when there is room. You can move or resize it; DERBY remembers the layout and window placement. There is no separate function-key shortcut.

### Mouse

The mouse starts **Off**. Right-click the display and choose **AMX Mouse** or **Kempston Mouse** from the **Mouse** submenu to match the software you are running. Click inside the display to capture the current Windows mouse; the capture click is not sent to the Spectrum. Press `Esc` to release the pointer. Losing focus or opening a dialog also releases it.

DERBY uses one movement source per capture so the same motion is not counted twice. For touchpads that move the Windows pointer, movement is scaled to Spectrum pixels and sent as it arrives rather than batched. Release and recapture when switching pointing devices.

AMX Mouse and the Kempston joystick share a hardware port. While AMX Mouse is selected, it takes over that port. Choose **Off** or **Kempston Mouse** to use the Kempston joystick again without reconfiguring it.

Selecting a mouse in DERBY makes that interface available to the emulated Spectrum. If the software starts in keyboard or joystick mode, select the matching mouse driver in the software before capturing the pointer.

### Focus

Click the emulator display if a game is not receiving input after another dialog was used. Help, file choosers, Poke Manager, and the debugger deliberately pause or redirect keyboard focus while open.

## Chapter 5 - Snapshots And Recordings

Snapshots resume a stored machine state immediately; RZX recordings add deterministic recorded input. Loading any of these replaces the active program and clears old tape transport and badge state.

### SNA Snapshots

Press `F9` and choose a `.sna` file.

Supported SNA state includes:

- Standard 48K snapshots.
- 128K snapshots with all RAM banks, paging state, and explicit program counter.
- The supported duplicate-current-page 128K layout.

The SNA header stores one interrupt-enable bit, `IFF2`. DERBY uses it to
restore both Z80 interrupt flip-flops (`IFF1` and `IFF2`) and reads the
interrupt mode from the header.

TR-DOS snapshots are rejected because the emulator does not provide a TR-DOS ROM. A 48K-format snapshot always retains the 48K memory map and timing. When 128K mode is selected, compatible external AY audio remains available without applying 128K CPU or ULA timing.

### Z80 Snapshots

Press `F9` and choose a `.z80` file.

The emulator supports Z80 v1, v2, and v3 snapshots, including applicable 128K
paging and RAM-bank state. The desktop versions also restore +2A and +3 `.z80`
snapshots, including both paging latches. If you already selected +2A or +3,
that profile stays active; otherwise the snapshot selects the profile. These
snapshots do not restore a mounted disk or its controller state. The Web player
still supports only 48K and 128K.

Z80 v3 snapshots marked 48K or 128K with an MGT interface (modes 3 and 6)
load as the base Spectrum when the interface ROM is paged out. DERBY does
not restore the interface or its disk state. If the interface ROM is paged
in, the snapshot is rejected before the machine resets.

A 48K-layout snapshot keeps 48K memory and timing.
Selecting 128K mode provides compatible AY audio, while model-less extended
snapshots follow their Melodik metadata. Fuller AY port routing is rejected.

DERBY restores `IFF1`, `IFF2`, and the interrupt mode from the Z80 header.
When an extended snapshot contains AY state and the machine has compatible AY
hardware, DERBY restores all 16 AY registers and which register was selected.

### SZX Snapshots

Press `F9` and choose an `.szx` file.

On Windows and Linux, SZX 1.x import selects the bundled profile declared by
the file: 48K, original 128K, grey +2, +2A, or +3. It restores supported CPU
execution state (including WZ/MEMPTR), RAM, frame phase, ULA state, paging,
and AY. This includes the +2A/+3 four-ROM selection and all-RAM paging.
RAM pages can be compressed or uncompressed, and chunks can appear in any
order. DERBY skips unrecognised optional chunks, but rejects chunks it
recognises as requiring unsupported hardware. The file is checked before
the running machine is replaced.

The debugger displays the restored latch as `WZ` in its CPU-state panel. The
latch is also preserved by Quick State so resumed execution retains its
undocumented flag and addressing behavior.

SZX can also describe hardware that this emulator does not provide. The
Melodik/128-compatible AY interface is supported for 48K snapshots, and dormant
unpaged Multiface metadata is harmless. Fuller AY routing, paged Multiface
memory, custom ROMs, other models, alternate timing, Issue 2 behavior, and
unsupported peripherals are rejected rather than loaded inaccurately. A +3
snapshot opens with an empty drive. SZX files that reference or embed a disk,
or specify a second drive, are not supported. Use Quick States on Windows
to preserve a mounted +3 disk and its controller state.

The Web player and SZX snapshots embedded in RZX recordings still accept
only supported 48K and original 128K state.

### RZX Recordings

Press `F9` and choose an `.rzx` recording. The same picker shows snapshots and recordings by default, with separate filters for each. Embedded SNA, Z80, and SZX start snapshots are supported; when a recording contains later checkpoint snapshots, the last snapshot before recorded input begins is used as the initial state. A 48K recording uses the stock 48K ROM, even when opened from a 128K machine. Recorded input has priority over live joystick port input so replay remains deterministic. Quick State also preserves the replay position.

## Chapter 6 - Tapes and Disks

Tape images reproduce a loading process rather than a finished machine state. The emulator accelerates only the loader paths it can represent safely and falls back to ROM/pulse loading for ambiguous or protected sequences.

Press `F6` (**Load Tape...**) and choose a `.tap` or `.tzx` image to reset the Spectrum and start loading.

Press `F7` to put a tape in the deck without resetting. The context menu
labels this **Insert Tape...** when the deck is empty and **Change Tape...** when
there is already a tape in it. The selected tape stays stopped. Go to the
required section if needed, then press Play or `F5`.

### Automatic Loading

The emulator selects a loading strategy from the tape structure:

- Safe, understood bootstrap programs may be accelerated.
- Unsupported or ambiguous loader control flow falls back to the real Spectrum ROM path.
- Protected and custom loaders can continue from exact pulse/EAR state.
- Multi-load games may pause and resume between sections.

This selection is generic. It does not depend on game filenames or title-specific hashes.

### 128K And 48K Behavior

Many games use different loading behavior by model:

- A 128K version may preload more content.
- A 48K version may stop after loading the current level and ask for the tape later.
- Some games marketed for both models still use a multi-load sequence on 128K.

Use `F3` before mounting the tape when you want to test the other machine model. Switching model resets the machine.

### Manual Tape Control

Use `F5` to **Play Tape** just after insertion, **Stop Tape** during playback, or **Resume Tape** after a stop. The menu item is disabled when it reads **No Tape Inserted** or **Tape at End**. An ended tape stays in the deck; rewind it or choose a position in Tape Transport before playing again.

The emulator also handles supported TZX pauses, stop markers, tape end, and detected loader handoffs automatically. A stopped tape remains mounted and can be resumed. Brief pulse-synchronization holds used by protected loaders remain internal, so they do not flash misleading stop/play feedback.

Press `Shift+F5` or choose **Tape Transport** from the right-click menu, then click **Choose tape...**. With an empty deck, this starts a new game. If there's already a tape in the deck, **Change tape** is the default and keeps the running game. The replacement stays stopped, so you can go to a section or bookmark before pressing Play. Choose **Start new game** to reset the Spectrum and load the tape from the start. Use `F7` to insert a stopped tape even when the deck is empty.

![Tape Transport showing a stopped tape, named sections, and the Preview button](images/tape-transport.png)

*Figure 6.1. Tape Transport shows the inserted filename, current position, named sections, and Preview.*

The progress bar shows named tape sections as dark ticks, your bookmarks as teal dots, and the last stop as an amber tick. When the tape is stopped, select a section or bookmark in the list or on the bar, then choose **Go to**. Only tapes with embedded names show sections. **Add bookmark...** names the current stopped position or a selected stop, and **Edit...** renames or deletes a bookmark. Rewinding and jumping leave the tape stopped and do not rewind the Spectrum.

Bookmarks are saved as you add, rename, or delete them in
`%LocalAppData%\Derby\tape-bookmarks`. After restarting DERBY, insert the same
tape image to see its bookmarks again. A renamed or moved copy with identical
contents also works; different releases and tape sides keep separate bookmarks.
Use the same machine timing mode when jumping to a saved position. A bookmark
sets the tape position, not the game state. The transport window itself does not
pause the Spectrum.

#### Instant Tape Loading

On Windows, **Instant tape loading** speeds up starting a game from a
supported tape. The checkbox is in **Load Tape** (`F6`) and the
**Choose tape...** picker in Tape Transport. Leave it off to use DERBY's
normal loading, which can already speed up some tapes.

The two pickers share the setting, and Game Library uses it for later tape loads.
Canceling a picker leaves the setting unchanged. Inserting or changing a tape
in a running game neither uses nor changes it. The setting resets to Off when
DERBY restarts.

If a tape remains mounted, rewind, named sections, and bookmarks still work
with the same stop and seek rules. They reposition the tape, not the game.
A load that leaves no tape in the deck has nothing to seek.

Eligible TAP and TZX tapes can read standard records directly at the ROM
loader's request instead of waiting for the tape signal. Custom pulses, recorded
stops, and loads that need a live handoff between stages still use their normal
loading path.

#### Scrubbing And Audio Preview

While the tape is stopped, click or drag the progress bar away from its markers
to seek within the tape. Release to set the position. With the bar focused, use
the arrow keys for small moves, or Home and End. The bar is spaced by tape block,
not by elapsed time. At end of tape, use **Rewind** or **Go to** before scrubbing.

Select **Preview** to hear up to a second from the current position. A gap can
sound silent. Preview goes to the PC speakers only: it does not move the tape,
feed the Spectrum's EAR input, or start a load. Press **Play tape** or `F5` to
resume. For a multi-load game, start at the named section or a known bookmark
if you are not sure where the next recording begins.

#### Saved Side Pairing

With one tape inserted, open the arrow next to **Choose tape...** and select
**Pair another side...**. Choose the other tape file. This saves the link
without changing the inserted tape. DERBY remembers the pair in both directions
after a restart. Use **Remove pairing** to unlink them without deleting images
or bookmarks.

![Tape Transport showing Pair another side in the side menu](images/tape-side-pairing.png)

When a game asks for the other side, stop playback if needed and select
**Switch to [side name]** from the same dropdown. DERBY inserts the other side
at the beginning and leaves it stopped without resetting the game. Select a
section or bookmark if needed, then press **Play tape** or `F5`. If DERBY cannot
find the saved file, locate a copy with identical contents; a different image
is rejected without changing the current tape.

Pairing is optional. Without it, select **Choose tape...**, pick the other
file, and choose **Change tape** rather than **Start new game**. Both ways
leave the new tape stopped and preserve the running game. A saved pairing
only skips the file picker; it does not decide when to switch or start playing.

### If A Multi-load Fails

1. Confirm the correct 48K/128K model was selected before mounting.
2. Wait for the game to request the next section.
3. If the game requests another tape side, press `F7` and select it.
4. After changing sides, choose the required position if needed, then press `F5` once to resume.
5. If the game immediately errors, do not repeatedly toggle transport; record the displayed error and media filename for diagnosis.

### +3 Disk Images

1. Press `F8` or choose **F8 - Disk Drive** just below the tape controls. The dialog is available on every model and opening it does not reset the machine.
2. Choose **Insert** and select a `.dsk` image. If another model is selected, DERBY asks before switching to +3 and resetting. Declining leaves the current model and session intact.
3. Close the dialog and press Enter on **Loader** in the Spectrum +3 menu.

![Read-only Disk Drive dialog with +3 Drive A empty](images/plus3-disk-drive.png)

*Figure 6.2. Disk Drive pauses emulation and shows the active drive and inserted image.*

Drive A: is read-only. **Replace** and **Eject** work without resetting the +3.
Use **Replace** if a running game asks for a different disk. The dialog pauses
the emulator while open. Disks have no Play, Stop, Pause, or Rewind controls;
the +3 reads them directly. A small on-screen `A:` badge indicates access.
`F5`, `Shift+F5`, `F6`, and `F7` control tapes only.

### +D Disk Images

1. Press `F8`, choose **Insert**, and select an `.mgt` image. DERBY uses the bundled 8 KB G+DOS ROM at `ROMs\plusd.rom` beside the executable. If it is unavailable, DERBY checks any previously selected ROM, then offers **Browse...** or **Cancel**. Cancelling leaves the current machine and media unchanged.
2. Confirm attachment and reset. Original 48K, original 128K, and grey +2 stay on their current model. A +2A or +3 switches to original 128K only if you confirm.
3. Close Disk Drive. For a bootable G+DOS disk, choose **128 BASIC**, type `RUN`, and press Enter. On original 48K, press `R` for the BASIC `RUN` keyword, then Enter.

![Disk Drive with a read-only image inserted in +D Drive 1](images/plusd-disk-drive.jpg)

The dialog shows **+D DRIVE 1** and the current filename. When software asks
for another disk, open `F8`, choose **Replace**, select the next `.mgt`, and
close the dialog before answering the game's prompt. Replacing or ejecting a
disk leaves the machine and +D running. To detach +D, select a machine profile
again from **F3 - Machine**; this resets the machine.

+D supports read-only, 80-track double-sided `.mgt` images in drive 1.
Disk writes and a second drive are not supported.

## Chapter 7 - Quick State

On Windows, press **Ctrl+F10** to save without opening a window. **Ctrl+Shift+F10**
immediately restores that save, discarding any progress since then. Both shortcuts
apply in the emulator window, not the debugger. Quick Save survives a restart,
but each successful Quick Save replaces the previous one.

Press **F10** and choose **Move to slot…**. Select **Move here** for an empty
slot or **Replace…** to confirm overwriting an occupied slot. **Esc** cancels.
The numbered slot keeps the original capture time. Quick Load still works,
and your next Quick Save won’t overwrite the numbered slot.

Press `F10` to open the paused Quick State Manager. It provides eight persistent
slots in a compact two-column window. It scrolls only when the full layout
does not fit the monitor's work area. On Windows, +3 and +D slots preserve the
drive and controller state whether the drive is empty or has a read-only
`.dsk` or `.mgt` mounted. A +D slot also preserves the interface's paging and RAM.

![Quick State Manager with Batman in Quick Save and Chuckie Egg in Slot 2](images/quick-state-slots.png)

*Figure 7.1. Batman is in Quick Save. Slot 2 holds Chuckie Egg.*

![Move here on empty slots and Replace… on Slot 2](images/quick-state-destination.png)

*Choose Move here for an empty slot or Replace… for an occupied one.*

Each slot shows a clean Spectrum-frame thumbnail, the loaded media name, the
captured machine profile, and the local capture date and time. Empty slots are
clearly labelled and cannot be loaded.

A slot with a mounted disk shows its filename and stores a reference to the file,
not a copy. On load, DERBY checks the image's contents before restoring. If the
file is missing or has changed, choose **Locate Quick State disk** and select
an identical copy, even if renamed. Selecting a different image or cancelling
leaves the current machine and disk untouched. A successful relocation updates
the slot's saved path.

A +D slot also needs the same 8 KB G+DOS ROM, even if the drive was empty.
DERBY checks the bundled or previously selected ROM and offers to locate a
matching copy if needed. A different ROM or a cancelled lookup leaves the
current session untouched. Neither the ROM nor the disk image is embedded.

1. Choose **Save** on an empty slot to capture the current machine.
2. Choose **Load** on an occupied slot to restore it and close the manager.
3. Choose **Replace** to overwrite an occupied slot after confirmation.
4. Choose the small **X** in an occupied card's top-right corner to delete that slot after confirmation.
5. Choose **Close** or press `Escape` to return without changing machine state.

The eight numbered slots and the Windows Quick Save are stored together in
`%LocalAppData%\Derby\quick-states.dat`. DERBY compresses the versioned archive
and replaces it atomically after a successful save, so application updates and
read-only installation folders do not endanger the slots.

Within the same session, a Quick State restores CPU state, all RAM banks,
paging, ULA/video state, audio generation state, current media name, exact tape
position and loader continuation, and RZX replay position. Loading different
media or switching profiles does not invalidate the slot: restoring it
reinstates the captured ROM set and paging family.

After DERBY is restarted, a persisted slot restores CPU registers, RAM, paging,
machine profile, border/video-visible state, AY registers, and interrupt timing.
A mounted +3 or +D slot also reopens the verified disk and resumes any pending read.
An active tape or RZX stream is not reopened after a restart. Its exact position
and continuation are only available from the live slot in the original session.
If the tape had ended when you saved, it remains in the deck after a same-session
restore and can be rewound without resetting the Spectrum.

Live host details such as a controller connection are not stored as emulated machine state. Audio and input adapters are cleaned up when a state is restored.

## Chapter 8 - USB Joysticks

Right-click the display and open **Joystick**. Controller 1 and Controller 2
have separate status and selection submenus. Choose **Configure both
controllers...** for the full mapping window.

### Device Selection

- **Off:** disconnect that controller channel from the emulated machine.
- **Automatic:** keep the controller already serving that channel when possible. After reconnection, prefer the same hardware profile; otherwise use the first unclaimed controller.
- **Named device:** use that selected controller. If it moves to another USB port, reconnect it by its hardware profile rather than treating it as a new mapping.

Automatic channels claim different devices, and the resolved controller name is
shown in both the menu and configuration dialog. A named device is not replaced
by unrelated hardware if it disappears; unavailable input becomes neutral so no
direction or Fire remains stuck.

Windows does not expose a permanent serial number for every USB game
controller. DERBY therefore combines the hardware vendor/product IDs and the
reported control layout into a portable device profile. This preserves mappings
when a controller changes USB port. If two truly identical, serial-less devices
are moved at the same time, Windows cannot prove which physical unit is which;
use **Identify** or move a control while watching the live preview before saving.

### Spectrum Interface

Choose **Joystick > Configure both controllers...** and select the interface
expected by the game for each enabled channel:

![Joystick Configuration window](images/joystick-configuration.png)

*Figure 8.1. Controller 1 shows Fuller with Right, Up and Fire held. Controller 2 uses Sinclair 2.*

- **Kempston:** active-high directions and Fire through port `1FH`.
- **Cursor:** directions and Fire through Spectrum keys `5`, `8`, `6`, `7`, and `0`.
- **Sinclair 1:** keys `1-5` (physical Interface II socket 2).
- **Sinclair 2:** keys `6-0` (physical Interface II socket 1).
- **Fuller:** active-low directions and Fire through port `7FH`. Choose this
  for games that offer Fuller joystick controls. This does not enable Fuller sound.

The socket numbers on the original Interface II hardware run opposite to the
Sinclair 1/2 labels commonly presented by games. The configuration dialog shows
both names so that the selected option matches the game menu without hiding the
historical wiring.

For two-player Interface II software, enable both channels and assign one to
Sinclair 1 and the other to Sinclair 2. Two enabled channels cannot claim the
same USB device or Spectrum interface; the dialog explains the conflict rather
than saving an ambiguous setup.

The game must be configured for the same interface. For example, choosing Sinclair in the emulator will not operate a game menu configured for Kempston.

### Mapping

The configuration dialog lets you choose:

- Horizontal axis.
- Vertical axis.
- Optional D-pad/hat.
- Fire button.
- Axis dead zone.

Generic Windows controller names are replaced with a known product name where
available, with `VID/PID` and control counts shown beneath the selector. Select
**Identify**, then move a stick or press a button to confirm the physical device.

Move each controller and press Fire while the dialog is open. Its live preview
shows the interface, direction, and Fire state. **Save mappings** stores the
controller slots and reusable device profiles in
`%LocalAppData%\Derby\joystick-settings.json`.
Axis, hat, Fire, and dead-zone settings follow the device; enabled state and the
chosen Spectrum interface remain specific to Controller 1 or Controller 2.
Existing single-controller settings are retained as Controller 1 and Controller
2 starts disabled.

The default mapping is axes 1/2 as displayed by the UI, hat 1 where available, button 1, and a 25% dead zone. Device hardware may expose different counts or ordering, so use the preview rather than relying on labels alone.

## Chapter 9 - Poke Manager

Right-click the display and choose **Poke Manager**. Emulation pauses while the manager is open.

![Poke Manager Library tab](images/poke-manager.png)

*Figure 9.1. The Library tab combines matching, selection, preview, guarded application, and restoration in one paused workflow.*

### Library Tab

The shipped library is loaded from `Pokes/pokes.json`.

1. Load the game or snapshot first.
2. Open Poke Manager.
3. Review the match status.
4. Tick one or more named pokes.
5. Review current and replacement bytes in **Preview**.
6. Select **Apply Checked**. If a cheat needs a byte value, enter it and review the resolved writes before confirming.

An exact SHA-256 match identifies the image, not whether a particular cheat works. A filename alias is only a suggestion. If nothing matches, the manager stays on **Choose a game...** rather than selecting an unrelated title.

### Import a Poke File

Select **Import .POK...**, choose the file, and confirm an existing game or enter a new game title. Select a cheat in the review to see its writes. Duplicates and conflicting names are skipped; an invalid file is rejected with its line number. Select **Import** to save the remaining cheats, or **Cancel** to leave the library unchanged.

The file is not deleted and no memory changes are made during import. Imports are stored in `%LOCALAPPDATA%\Derby\pokes-user.json`, separate from the installed catalogue.

### Verify a Cheat

Apply just one library cheat, close the manager, and check the effect in gameplay. Reopen the manager, select that cheat, and choose **Mark Verified**. The mark is personal to the exact file, machine profile, and cheat definition. For a cheat that asks for a value, the mark shows the byte you tested rather than implying that every value works. **Clear Verified** removes the mark without touching RAM.

### One-off Tab

Use this for a temporary manual write:

1. Choose **Mapped 64K** or **Physical RAM bank**.
2. For a physical write, choose the RAM bank.
3. Enter the address and byte value in hexadecimal or decimal.
4. Choose **Add Write**.
5. Review current and new values.
6. Choose **Apply Pending**.

Mapped addresses refer to the CPU-visible 64K address space. Physical-bank addresses refer to offsets in a selected 16K RAM bank. Do not substitute one for the other.

### Restore Last

The manager keeps a session-local restoration stack. **Restore Last** restores the previous bytes only if the running program has not changed an applied byte since the poke. Refusing restoration is intentional protection against overwriting newer game state.

The initial library provides one-time writes. Continuously frozen values and conditional trainers are not currently supported.

## Chapter 10 - Debugger And Disassembler

Press `F11` in the main window to open the debugger. The emulator pauses safely at an instruction boundary and presents an immutable capture. Inside the debugger, `F11` steps into an instruction and `Esc` closes the window.

![Bank-aware debugger and disassembler](images/debugger-bank-aware.jpg)

*Figure 10.1. The debugger combines execution controls, paging, grouped CPU state, disassembly, references, memory inspection, and breakpoints.*

### Workspace

The debugger includes:

- Mapped 64K, every ROM bank in the selected profile, and all eight physical RAM banks.
- Current paging map and active display bank.
- Main and alternate registers.
- Individual flags, interrupt state, HALT state, the `WZ` latch, and T-states.
- Four stack words and the instruction at `PC`.
- Disassembly listing, targets, breakpoints, cross-references, and memory inspection.

Values changed since the previous stopped capture are highlighted in yellow. Active flags use a soft teal highlight.

### Execution

| Control | Shortcut | Action |
| --- | --- | --- |
| Run / Pause | `F5` | Run or request a pause at the next instruction boundary |
| Step Over | `F10` | Execute a call as one operation; otherwise step one instruction |
| Step Into | `F11` | Execute one instruction and stop |
| Step Out | `Shift+F11` | Run to the return address currently on the stack |
| Run to Cursor | `Ctrl+F10` | Run to the selected mapped instruction without adding a breakpoint |
| Toggle Breakpoint | `F9` | Add or remove a breakpoint at the selected mapped instruction |

The listing remains frozen while execution runs. It refreshes only after execution stops safely.

### Navigation

- Arrow keys move through listing rows.
- `Enter` follows a direct branch or call target.
- `Alt+Left` and `Alt+Right` move through address history.
- `Ctrl+G` focuses address entry.
- `Ctrl+P` returns to the captured program counter.
- `Ctrl+R` refreshes the capture while paused.
- Clicking PC or a stack value navigates the mapped listing.
- Clicking other address-valued registers opens the Memory tab.

### Search

Use `Ctrl+F` to focus search and `F3` to find the next match. Search can locate an address, byte sequence, or mnemonic text in the current capture and selected memory view.

### Memory Views

The **Memory View** selector distinguishes:

- Mapped 64K logical addresses.
- Individual ROM banks.
- Individual 16K RAM banks.

The four paging blocks show which ROM/RAM occupies `0000-3FFF`, `4000-7FFF`,
`8000-BFFF`, and `C000-FFFF`. This includes +2A and +3 all-RAM configurations. The
display-bank label identifies the RAM bank currently scanned by the ULA. The
summary retains the selected 48K, 128K, grey +2, +2A, or +3 profile name. Selecting
a physical ROM or RAM view highlights a paging block only when that bank is
actually present in the captured logical map.

### Memory Inspector

Open the **Memory** tab to inspect hexadecimal and ASCII bytes without changing the disassembly view. Sources include mapped memory and physical banks. Register, stack, listing, and direct-reference navigation can take you to relevant bytes.

### Labels And Classification

Use `Ctrl+L` or right-click the listing to:

- Add or edit a bank-qualified label.
- Mark selected ranges as code, data, or unknown.
- Inspect memory.
- Manage symbols.

Labels and classifications are scoped by media/model and persist between sessions. Confirmed data is shown/exported as `DB`, excluded from mnemonic search, and not recursively interpreted as code. Following an unlabeled direct branch or call can create an automatic label.

### Cross-references

The **References** tab lists conservative incoming and outgoing references for direct calls/jumps and absolute data reads/writes. Indirect accesses and arbitrary bytes are deliberately not guessed as code.

### Copy And Export

- `Ctrl+C` copies selected rows with capture metadata.
- `Ctrl+Shift+C` copies every displayed row.
- `Ctrl+E` exports the selected view: 64K for mapped memory or 16K for a physical bank.

## Chapter 11 - Diagnostics

Press `F12` to write a machine diagnostic dump to the `debug` folder beside the executable. **Debug Dump Saved** appears at the bottom right for about 2.5 seconds. It does not take focus and there is nothing to dismiss.

Press `Shift+F12` or choose **Debug Dumps** in the context menu to see manual dumps and crash reports. Previously saved automatic dumps are still listed. The window opens without pausing emulation and lists the newest reports first. Select a report and choose **Open Dump** to view the text or **Show in Folder** to select the file in Explorer. Use **Refresh** to recheck the folder or press `Esc` to close the window.

![Debug Dumps showing a list of reports and the Open Dump and Show in Folder buttons](images/debug-dumps.png)

When reporting a reproducible problem, include the game or media filename, machine model, point reached, and visible error. Review the dump before posting it publicly.

The optional `F2` overlay is useful for checking FPS, model, display, and tape state before collecting a dump.

## Chapter 12 - Troubleshooting

### A Tape Mounts But Nothing Appears

- Some protected loaders remain black for a while during real-time pulse playback.
- Confirm the tape badge says it is playing.
- Confirm the correct machine model was selected before mounting.
- Avoid pressing keys unless the loader or game requests one.

### A Game Requests More Tape

Press `F5` once. If loading fails immediately, capture the exact error rather than repeatedly stopping and starting the tape.

### A Game Loads With The Wrong Controls

- Check the game’s own selected control scheme.
- Match the game's setting to Kempston, Fuller, Cursor or Sinclair (Interface II) in Joystick Configuration.
- Use the live preview to confirm directions and Fire.

### Keys Do Not Reach The Game

- Close or move focus away from Help, Poke Manager, debugger, or a file chooser.
- Click the emulator display.
- Confirm a joystick interface is not being mistaken for keyboard controls in the game menu.

### Sound Is Missing Or Distorted

- Verify whether the title is running in 48K or 128K mode; 128K AY music may not exist in a 48K version.
- Let accelerated tape loading finish before judging audio.
- Capture the media name, model, and exact point where sound differs.

### A Snapshot Is Rejected

- Confirm its extension matches the selected loader.
- Non-standard/truncated SNA files and unsupported TR-DOS state are rejected rather than guessed.
- SZX files for unsupported Spectrum models, timing variants, or peripheral hardware are rejected rather than approximated.

### Pokes Are Not Automatically Matched

- The loaded file may differ from the library’s exact checksum.
- A filename suggestion is not proof that addresses match.
- Use a validated library entry or enter a one-off poke only when you know the correct address space and value.

## Appendix A - Current Limitations

- Desktop SZX import supports the five bundled profiles, not mounted disk images or arbitrary peripheral states; see [SZX Snapshots](#szx-snapshots).
- +3 emulates one read-only drive. Disk writes and formatting are not supported.
- +D emulates one read-only drive for double-sided 80-track `.mgt` images. Windows Quick States require the matching G+DOS ROM and, if mounted, the matching disk image.
- SZX snapshots that carry mouse peripheral state are not supported. Quick State preserves emulated mouse state but does not recapture the Windows pointer.
- Broader protected/custom TZX compatibility remains ongoing.
- The Poke library uses one-time writes rather than frozen/conditional trainers.
- Soft CRT and PAL TV are visual approximations, not calibrated emulations of a specific television, composite encoder, or RF signal.

For media known to work, partially work, or fail, consult [`VERIFIED_GAMES.md`](VERIFIED_GAMES.md).

