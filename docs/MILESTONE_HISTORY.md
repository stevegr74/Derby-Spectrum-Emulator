# Milestone History

This record lists release checkpoints, completed milestones, and their validation.
See the [README roadmap](../README.md#roadmap) for planned work and
[Verified Games and Media](VERIFIED_GAMES.md) for current compatibility.

## Release Checkpoints

### 0.1.0 - First Public Desktop Preview

[Published 3 December 2026](https://github.com/stevegr74/Derby-Spectrum-Emulator/releases/tag/v0.1.0)
from commit `46ee58b` as a GitHub pre-release. This is the first packaged
desktop build for people to try, not a 1.0 release or a new milestone closure.
Both self-contained x64 packages use the five desktop machine profiles and
include read-only +3 and +D disks and eight Quick State slots.

- **Windows:** Portable ZIP with the Game Library, debugger, Poke Manager,
  and full Tape Transport. The extracted package booted using its bundled
  runtime.
- **Linux preview:** SDL2 tarball with stopped tape seeking, persistent
  bookmarks, saved side pairing, and Quick States. The extracted package
  booted on Debian 12 with no system .NET, loaded a TAP, and opened Quick States.
- **At 0.1.0:** Milestone 37 (Linux desktop feature parity) was in progress,
  and the Linux package did not include Game Library. The Web player is separate
  from this release. See the [Linux guide](LINUX_DESKTOP.md#game-library) for
  current source builds.

The [desktop download guide](DESKTOP_DOWNLOADS.md) links to both archives
and their SHA-256 files.

## Completed Milestones

| Milestone | Outcome |
| --- | --- |
| 1 | Active-low keyboard matrix, scan-aware Windows input, shared chord ownership, 128K menu navigation, and BASIC entry |
| 2 | Attribute/FLASH rendering and renderer optimization |
| 3 | 50Hz pacing, frame execution, and interrupt cadence |
| 4 | ZEXDOC/ZEXALL CPU baseline, hardware-derived block-I/O flags, Q-latch and interrupt semantics, and general IM 0 bus-instruction execution |
| 5 | 48K/128K `.sna` plus `.z80` v1/v2/v3 support |
| 6 | Verified TAP/TZX loading baseline: structure-driven bootstrap, native ROM fallback, protected playback, and manual and automatic multi-load handoffs |
| 7 | Clock-driven beeper/AY synthesis, mixing, and clean turbo-to-real-time audio handoff |
| 8 | Headless core/UI split and clock-driven audio buffering |
| 9 | Initial ULA contention, floating-bus, and timestamped border baseline |
| 10 | Side-effect-free Z80 decoder foundation |
| 11 | Explicit resettable 48K/128K machine modes |
| 12 | Resumable tape transport and TZX 48K stop markers |
| 13 | Paused read-only mapped-64K disassembler window |
| 14 | Deterministic temporary in-memory Quick State |
| 15 | Disassembler history, search, navigation, persistence, copy, and export |
| 16 | Central ULA profiles, timed CPU bus and port events, and published timing and floating-bus checks for 48K and original 128K |
| 17 | Event-driven beam capture for bitmap, per-line attributes, border timing, and 128K shadow-screen changes, checked with deterministic raster tests and Arkanoid |
| 18 | Instruction-boundary Run/Pause, Step Into/Over/Out, run to cursor, CPU context, and persistent breakpoints |
| 19 | Bank-aware inspection, labels, conservative control/data cross-references, persistent code/data marking, and hexadecimal memory navigation |
| 20 | Tape state ownership, transition coverage, structured diagnostics, and behavior-preserving subsystem decomposition |
| 21 | Bank-aware Poke Manager with one-off writes, guarded restore, and a maintainable game catalogue |
| 22 | Two-channel USB joystick input with selectable Kempston, Cursor, and Interface II mappings, per-device profiles, stable hardware matching, and live identification through a Windows-only host adapter and platform-neutral core state |
| 23 | Bounded SZX loading for supported 48K and original 128K machine state, with explicit rejection of unsupported models and peripherals |
| 24 | Modeless 48K/128K on-screen keyboard with scan-aware holds, Shift chords, and keyboard-accessible layout selection |
| 25 | Kempston and AMX Mouse with Windows pointer capture, touchpad support, and software validation |
| 26 | 48K/128K/grey +2/+2A/+3 profiles and verified read-only +3 drive A: |
| 27 | Design-language Quick State Manager with eight persistent slots, metadata, thumbnails, and combined save/load access |
| 28 | Tape Transport v1: named sections, session bookmarks, rewind, and stopped side changes |
| 29 | Read-only +D drive 1: G+DOS boot and live `.mgt` swaps through F8, separate from the +3 drive |
| 30 | Persistent Tape Transport bookmarks keyed to the tape image |
| 31 | Saved tape side pairing and manual, stopped swaps without resetting the game |
| 32 | Stopped tape scrubbing and a host-only audio preview |
| 33 | Digital, Soft CRT, and PAL TV display filters with independent size and filter shortcuts |
| 34 | Searchable local Game Library with persistent recents and the existing tape, snapshot, recording, and disk workflows |
| 35 | Separate Linux desktop frontend with original 48K/128K, keyboard input, audio, snapshots, and tape controls |
| 36 | Standalone WebAssembly player with original 48K/128K, local tapes and snapshots, tape controls, and keyboard and audio support |
| 38 | Documentation audit corrections: Quick State restart behaviour, release versus source features, hardware validation scope, and guide navigation |
| 43 | Windows F10 Quick States for empty and mounted read-only +3 and +D drives, including in-flight reads after restart |
| 44 | Windows and Linux SZX import for grey +2, +2A, and +3, with model selection from the snapshot |
| 45 | Windows Poke Manager import review, prompted values, and personal verification per cheat and game image |
| 46 | Windows Quick Save, Quick Load and copies to numbered slots |
| 47 | Core joystick and mouse interfaces, with Fuller joystick selection on Windows |

## Implementation And Validation Notes

### Milestone 47 - Expansion Interfaces

The [input layer](EXPANSION_INTERFACES.md) handles Kempston and Fuller joystick
ports, Sinclair and Cursor keyboard mappings, Kempston mouse counters and AMX
interrupts. Windows offers Fuller in both [controller dropdowns](USER_GUIDE.md#spectrum-interface).
Existing mappings, default selections and Quick State formats are unchanged.

Tests cover simultaneous controllers and keys, button release, reset, restore
during an interrupt and the shared port where Fuller reads coexist with AMX
writes. The Windows dialog test saves and reopens a Fuller mapping and checks
the resulting Spectrum port with simulated input.

### Milestone 46 - Dedicated Quick Save Slot

On Windows, Ctrl+F10 saves and Ctrl+Shift+F10 restores a dedicated checkpoint.
F10 opens Quick State Manager. **Move to slot…** copies the checkpoint to a numbered
slot without rewinding play. The copy retains its timestamp and preview even
after the next Quick Save.

Windows tests cover cancelling destination selection, copying, a failed write,
overwriting Quick Save and restoring both saves after restarting. See the
[User Guide](USER_GUIDE.md) for controls and disk requirements.

### Milestone 45 - Windows Poke Manager Import and Verification

- The [Windows Poke Manager](USER_GUIDE.md#chapter-9---poke-manager) imports
  grouped mapped and banked writes, including cheats that request a byte.
  Review flags duplicates and conflicts. Import leaves memory and the source
  file untouched; personal entries are stored separately from the bundled catalogue.
- Verification marks apply to the game image, machine profile, and exact
  cheat definition, including any tested value. A file match alone does not
  verify a cheat. Menu placement, shortcuts, and guarded restore are unchanged.
- [Shared tests](../Derby.Tests/PokeImportTests.cs) cover parsing, duplicate
  checks, persistence, and verification scope. [Windows interaction tests](../Derby.Windows.Tests/PokeManagerFormInteractionTests.cs)
  cover review and cancellation, apply and restore, and reopening and clearing
  verification. Linux Poke Manager remains part of milestone 37.

### Milestone 44 - SZX Support for More Models

- Windows and Linux select the bundled model declared by the SZX header and
  restore CPU, timing, video, AY, and paging state, including +2A/+3 all-RAM
  mappings. Web and SZX embedded in RZX remain limited to 48K and original 128K.
- The +3 opens with an empty drive. A snapshot with a mounted disk, custom ROM,
  unsupported peripheral or alternate timing is rejected without replacing
  the running machine.
- [Shared fixtures](../test-assets/snapshots/README.md) checked continued
  execution, model selection and drive handling on Windows and Debian.
  An independently converted Dark Castle snapshot also resumed on +2A on both.

### Milestone 43 - Quick States for Read-Only Disk Machines

- The existing eight Windows F10 slots restore +3 and +D drives, even during
  a pending read. +D slots also restore interface RAM and ROM paging.
- Slots reference the original disk and, for +D, the G+DOS ROM. An identical
  file can be found at a new path. Missing or changed files and cancelled
  lookups leave the running session intact.
- Mid-read restores in-session and after restart matched uninterrupted runs
  with Firefly on +3 and Monkey Island Disc 1 on +D. Automated tests also
  cover empty drives and disk and firmware identity checks.
- Independent controller validation remains in [milestone 42](ROADMAP.md#milestone-42---read-only-disk-controller-validation).
  Disk writes and Monkey Island's unverified gameplay-triggered swap were not part of this work.

### Milestone 6 - Verified Tape-Loading Baseline

- Established structure-driven TAP/TZX loading with capability-gated
  acceleration, native ROM fallback, and exact protected pulse/EAR playback.
- Cold-loaded Pietro Bros. v1.91, Dan Dare II, and Target Renegade into
  gameplay in both 48K and 128K. Target Renegade stopped after Level 1 in 48K
  and reached tape end in 128K.
- Verified Target Renegade's manual Level 2 resume in 48K; the Level 3
  header stayed unread. On original 128K, The New Zealand Story moved from
  1-1 to 1-2 without moving the tape, then resumed automatically at its next
  tape request and stopped before the following record's pilot.
- The baseline does not imply support for every release or loader. The Ninja
  Warriors partial tape variants remain parked. Monkey Island's unresolved
  gameplay-triggered +D disk swap is separate and also remains parked.

### Milestone 26 - Machine Profiles And Read-Only +3 Disk Support
- Added an explicit ROM-set boundary rather than treating ROM replacement as a machine-model change
- Unified hardware and firmware selection under `F3 - Machine`; plain `F3` cycles the bundled profiles in menu order while the submenu selects one directly
- Added original 48K, original 128K, grey +2, +2A, and +3 profiles without exposing custom-ROM loading
- Keeps capability-gated tape acceleration disabled for unknown ROM internals while allowing them to run through exact ROM and EAR behavior
- Treats the Spectrum+ as 48K hardware and the original grey +2 as 128K hardware, so compatible ROMs reuse the established timing, paging, AY, and ULA paths
- Added the +2A four-ROM map, normal ROM selection, every documented `1FFD` all-RAM configuration, revised `7FFD`/`1FFD` partial decoding, shared paging lock, physical-bank contention, machine-profile-aware Quick State restoration, diagnostics, and debugger capture
- Fingerprints the complete bundled four-ROM set while deliberately keeping address-based tape traps disabled for +2A ROM internals
- Validated the production +2A ROM through automated boot/display smoke coverage and a live startup/debugger acceptance pass
- The distinct +3 profile provides a read-only, polled uPD765 controller subset and standard/Extended CPC DSK media. Drive A: is driven by the native +3 ROM and games, not the host tape transport.
- Use `F8 - Disk Drive` for Insert, Replace, and Eject. Disk swaps preserve the running machine; switching to +3 from another model requires confirmation.
- Use the ROM's **Loader** to boot after inserting a disk. A small transient `A:` badge shows disk activity without adding a title-bar status.
- Captain Blood (Exxos), Garfield, and Into the Eagle's Nest load through the native Loader and enter gameplay. Disk writes, formatting, additional drives, and full controller fidelity remain outside this read-only scope. +3 Quick State followed in milestone 43.

### Milestone 28 - Tape Transport v1
- Open the modeless Tape Transport window with `Shift+F5`. It has a single Choose tape action, playback controls, and a progress bar with sections and bookmarks.
- Persistent bookmarks followed in Milestone 30. Rewind, section jumps, and exact bookmark restores leave the tape stopped without rewinding the Spectrum.
- Insert Tape and Change Tape keep the running game and leave the selected tape stopped until Play. The title adds a short tape name only if it differs from the game source or there is no named game; Tape Transport shows the full filename.
- Verified with Impossamole (128K) for stopped side swaps, bookmark restoration, and the next tape marker; Target Renegade for the 48K level stop and 128K tape end; and Where Time Stood Still for rewinding an ended TAP without resetting the game. See [Verified Games And Media](VERIFIED_GAMES.md).

### Milestone 7 - Audio And Turbo Handoff

- Unified timestamped 48K beeper and 128K AY tone, noise, and envelope events in
  one clock-driven sample pipeline.
- Added fractional T-state sampling without cumulative drift, continuous AY
  state across frames and same-session Quick State restores, clipping
  diagnostics, and transition regressions.
- Suppressed host audio during turbo loading and resumed only from a complete
  captured frame, preserving that transition state in Quick State.
- Checked active, unclipped emulator output across representative 48K/128K
  snapshots and tapes, including Exolon, Target Renegade, Cybernoid, and Arkanoid.
  These checks did not measure the analogue output of real hardware.

### Milestone 16 - ULA Timing And Port Accuracy

- Centralised model-specific frame, scanline, contention, display-fetch, and
  raster timing profiles for 48K and original 128K.
- Added contention phase and I/O tests, timestamped CPU bus cycles,
  128K floating-bus and shadow-screen behaviour, AY reads, and timestamped
  border/beeper/AY event timing.
- Preserved interrupt phase across instruction-boundary overshoot and matched
  the documented 69,888-T-state 48K and 70,908-T-state 128K frames.
- Matched Patrik Rak's Timing Test 0.3 reference captures and Mark Woodmass's
  Float48K/Float128K sequences for those two models. See the
  [recorded ULA baseline](../test-assets/ula/README.md#recorded-baseline).

### Milestone 17 - Beam-Aware Video

- Added an event-driven ULA raster that latches bitmap and attribute bytes at
  their fetch times, including per-line attributes and timed 128K screen-bank
  changes.
- Bound completed raster frames to immutable border timelines across the
  emulation-loop/UI boundary and Quick State restoration.
- Preserved FLASH, palette, scaling, and the platform-neutral framebuffer while
  adding deterministic fetch, shadow-screen, border, and rendering tests.
- Removed the observed Arkanoid ship flicker without regressing representative
  snapshot and protected-tape playback.
- The raster regressions and the published timing and floating-bus checks above
  do not establish hardware accuracy for every raster effect or desktop model.
  See the [planned hardware diagnostics](ROADMAP.md#milestone-39---ula-asic-and-raster-validation).

### Milestone 18 - Debug Execution Controls

- Added instruction-boundary Run/Pause, Step Into, call-aware Step Over,
  stack-aware Step Out, Run to Cursor, and persistent breakpoints.
- Added grouped CPU, flag, interrupt, timing, stack, and current-instruction
  context with changed-value highlighting and address navigation.
- Kept execution policy platform-neutral and refreshed immutable captures only
  after a safe stop.

### Milestone 19 - Bank-Aware Debugging

- Added immutable mapped-64K, ROM-bank, and RAM-bank inspection with explicit
  logical and bank-qualified navigation, search, copy, and export semantics.
- Added paging context, persistent labels, symbol import/export, conservative
  control/data cross-references, and persistent code/data classification.
- Added an independent hexadecimal/ASCII memory inspector with navigation from
  registers, stack values, listings, and direct references.

### Milestone 20 - Tape Architecture Hardening

- Defined transport, activity, continuation, planning, loader, thread, and Quick
  State ownership in [Tape State Ownership](TAPE_STATE_OWNERSHIP.md).
- Isolated mounted-media lifecycle, loader activity and automatic handoff,
  capability-gated planning, continuation state, and structured transition
  reasons without introducing media-name or game-hash decisions.
- Preserved exact pulse/EAR position through manual control, stop markers,
  automatic stop/resume, media replacement, reset, tape end, and Quick State.
- Added capability gates for protected, noncanonical, mixed, and unsupported
  BASIC loaders so unsafe acceleration falls back to native ROM execution.
- Split TAP parsing, format-neutral plan execution, timing, ROM loading, BASIC
  expressions, mounted continuation, and regression tests by responsibility
  while retaining the complete suite.
- Re-ran the verified-media matrix and interactive multiload checkpoints,
  including Target Renegade, New Zealand Story, Indiana Jones, and Oracle's Cave.

### Milestone 21 - Poke Manager

- Added a paused, bank-aware manager with a validated `Pokes/pokes.json` library,
  exact SHA-256 matches, conservative filename suggestions, and model checks.
- Added previewed one-off mapped or physical-bank writes, atomic application,
  duplicate-target validation, and guarded session-local restoration.
- Kept the initial design to deliberate one-time writes; frozen and conditional
  trainers remain outside the completed scope.
- Added schema, matching, bank, restoration, layout, and frontend workflow tests
  and expanded the catalogue without admitting unresolved candidates.

### Milestone 22 - USB Joystick Input

- Kept the core platform-neutral while a Windows adapter discovers and polls up
  to two USB controllers through `Windows.Gaming.Input`.
- Added independently configurable Kempston, Cursor, Sinclair 1, and Sinclair 2
  mappings, including simultaneous Interface II input and correct socket labels.
- Added device pinning, automatic unclaimed-device selection, live previews,
  persistence, disconnect cleanup, RZX precedence, and duplicate-assignment
  protection.
- Covered port and matrix behaviour, two-device polling, mapping, persistence,
  menu state, and thread ownership with hardware-independent tests and live
  Windows acceptance.

### Milestone 23 - SZX Snapshot Support

- Added a bounded SZX 1.x chunk parser with complete pre-apply validation and
  support for representable original 48K and 128K state.
- Restored CPU execution state including WZ/MEMPTR, RAM, paging, frame phase,
  ULA, AY, compressed pages, arbitrary chunk order, and supported optional state.
- Rejected unsupported machines, timing variants, active peripherals, Fuller AY
  routing, and paged Multiface state rather than approximating them.
- Integrated SZX with the snapshot picker, media identity, lifecycle cleanup, the manual harness,
  and focused parsing, restoration, rejection, and execution tests.

### Milestone 24 - On-Screen Keyboard

- Added a modeless right-click keyboard with selectable 48K rubber-key and 128K layouts. Page Up and Page Down select the layout without taking over Spectrum typing or adding a function-key binding.
- Routed pointer holds, one-shot Shift chords, and the 128K editing keys through scan-aware matrix input, independently of physical key ownership. Extend Mode remains a momentary key handled by the emulated editor.
- Persisted window placement and layout, and cleared on-screen holds on pointer capture loss, focus loss, layout change, or close.
- Verified both layouts, dedicated 128K chords, hold/release, cancellation, placement, and shortcut routing. Checked minimum-size controls at desktop DPI and legend fit at 100%, 125%, 150%, and 200% scales.

### Milestone 25 - Kempston And AMX Mouse Support

- Added click-to-capture mouse input with `Esc` release, focus-loss cleanup, and an on-screen capture indicator. Mouse emulation is off by default.
- The Windows adapter uses raw movement or scaled Windows pointer movement for touchpads, without counting both. The core owns Kempston counters and active-low buttons, and AMX PIO state and movement interrupts.
- Kempston Mouse does not interfere with the Kempston joystick. AMX takes over port `0x1F` while selected without changing the joystick mapping.
- Quick State preserves emulated mouse state without recapturing the Windows pointer. SZX mouse state remains unsupported.
- Tests cover motion scaling, port reads, counter wrap, AMX reset and direction, interrupt ordering, state restore, and joystick conflicts. Kempston was checked with an editor snapshot; AMX movement and persistent drawing were verified on the +3 disk release.

### Milestone 27 - Eight-Slot Quick State Manager

- Replaced separate save/load shortcuts with one paused manager containing
  eight persistent, visible slots.
- Added thumbnails, media and machine metadata, capture times, confirmed replace
  and delete actions, and full live-session machine/media restoration.
- Stored all slots in one versioned, compressed, atomically replaced per-user
  archive while deliberately not reopening external tape or RZX streams after a
  process restart.
- Added layout, metadata, replacement, routing, archive, corruption, menu, and
  machine-profile restoration regressions.

### Milestone 29 - Read-Only +D Disk Support

- The separate +D interface uses an 8 KB G+DOS ROM and a polled
  WD1772 controller subset. It reads 80-track double-sided MGT images from
  drive 1 without exposing disk writes.
- F8 shares one disk picker with +3. Initial +D attachment requires reset
  confirmation; same-drive replacement and ejection keep the running machine.
- Verified the Monkey Island Disc 1 boot and live Disc 2-to-3 swap on original
  128K in Windows, and rechecked Captain Blood through the native +3 Loader.
  The disc swap was triggered from the boot prompt, not during gameplay.
  See [current Monkey Island coverage](VERIFIED_GAMES.md#disk-images).

### Milestone 32 - Tape Scrubbing And Audio Preview

- Added free seeking on the stopped tape's existing block-based progress bar,
  without changing the named sections, bookmarks, or shortcuts.
- Preview renders a short clip from a separate pulse cursor. The Windows
  audio output does not advance the tape or drive the Spectrum's EAR input.
- Verified on original 128K with Impossamole Side 2: preview at the Amazon
  leader left the tape stopped; manual Play loaded Amazon and stopped at the
  following marker before gameplay.

### Milestone 33 - Display Filters

- Kept Digital as the startup default and added Soft CRT, Soft CRT with Mask,
  and PAL TV. F4 changes size; Shift+F4 changes the filter.
- Filters run after the Spectrum frame is rendered and before host overlays are
  drawn. The phosphor mask is applied only at 3x.
- Compared the modes using the same Arkanoid loading frame and verified 128
  BASIC text at 2x and 3x.
- Tuned PAL TV's cyan highlight and horizontal colour spread against a
  documented original 128K composite ROM-menu photograph. Digital remained
  pixel-identical; calibration across the full colour range remains open.

### Milestone 34 - Game Library

- Added a searchable single-folder list and 12 persistent recent opens.
  Releases and sides remain separate files; unavailable recent files are marked
  missing rather than substituted.
- Reused tape, snapshot, recording, and read-only disk actions without changing
  the file pickers or function keys. Opening a disk from the library leaves it
  unmounted until the user confirms insertion.
- Checked search, missing files, restart persistence, cancellation, and disk
  replacement. Verified real tape, snapshot, recording, and +3 disk opens
  through the Windows menu.

### Milestone 35 - Linux Desktop v1

- The SDL2 frontend shares `Derby.Core` with Windows and has its own window,
  keyboard, audio, and file selection. See the [Linux guide](LINUX_DESKTOP.md).
- On Debian 12 x86-64, X11 testing covered BASIC keyboard entry, modifier and
  focus-loss handling, model switching, and window resizing. A virtual ALSA
  device accepted generated beeper PCM; physical speakers and Wayland were
  not tested.
- Loaded `Chuckie Egg.sna` and ran `Rotozlow.tap` to tape end. Verified stopped
  insertion, play/stop, and rewind. All 235 Windows tests and 744 core tests
  passed without changes to either the Windows frontend or the emulator core.

### Milestone 36 - Web Player v1

- The static browser frontend shares `Derby.Core` without changing the Windows
  or Linux frontend. It keeps selected files in the browser tab and exposes
  the original 48K and 128K, not the later +2 or +3 models.
- The Edge smoke test covered both ROMs, physical and on-screen BASIC input,
  tape insertion, play/pause and rewind, snapshot execution, beeper and AY
  audio, failed-load recovery, and layout at 360px. It checks for page errors
  and outbound media requests.
- Checked local TAP, TZX, SNA, Z80, and SZX files. Exolon TAP reached its title
  sequence and tape end; Exolon SZX reached gameplay. Setup, controls, and
  scope are documented in the [Web Player guide](WEB_PLAYER.md).
