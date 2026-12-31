# ULA Timing Validation

ULA timing is checked against the published diagnostic programs in the
[ZX-M8XXX test collection](https://github.com/Bedazzle/ZX-M8XXX):

- Patrik Rak's Timing Test 0.3, based on Jan Bobrowski's zxtests
- Mark Woodmass's Float48K and Float128K floating-bus tests

Those programs and their reference images are GPL-licensed and are not
redistributed by this MIT-licensed repository. Obtain them from the upstream
project and keep the extracted files outside this working tree.

## Timing Test

Build the Release harness before running the examples:

```text
dotnet build Derby.ManualHarness -c Release
```

Run `timing.tap` through the real-ROM path in each machine model. The harness key
script selects a numbered test after BASIC has loaded the program; replace `N`
with `0` through `7`, or use `8` for the additional 128K test. Replace the
example filenames with paths to the downloaded diagnostic tapes.

```text
dotnet run --project Derby.ManualHarness -c Release --no-build -- <timing.tap> frames=6000 strategy=rom model=48 quiet=1 "140:N:down,142:N:up,150:enter:down,152:enter:up"
dotnet run --project Derby.ManualHarness -c Release --no-build -- <timing.tap> frames=6000 strategy=rom model=128 quiet=1 "140:N:down,142:N:up,150:enter:down,152:enter:up"
```

The opening screen must report frame durations of `69888` and `70908`. Tests 0
through 7 must match the corresponding upstream 48K/128K reference captures for
contended NOP, snow-effect NOP, and ports `00FE`, `00FF`, `7FFE`, `7FFF`, `FFFE`,
and `FFFF`. Test 8 additionally exercises 128K paged-memory return timing.

## Floating Bus

Run each floating-bus TAP in its matching model:

```text
dotnet run --project Derby.ManualHarness -c Release --no-build -- <float48k.tap> frames=600 strategy=rom model=48 quiet=1
dotnet run --project Derby.ManualHarness -c Release --no-build -- <float128k.tap> frames=600 strategy=rom model=128 quiet=1
```

Compare the generated BMP with the upstream reference image. The tested address
and value sequences must match exactly; differences in an outer capture margin
are not emulator output.

## Recorded Baseline

The 2026-10-18 baseline matched both floating-bus references and all
published Timing Test 0.3 reference captures pixel-for-pixel after excluding
only their outer capture margins. Test 8 completed with a zero-delay matrix on
the default uncontended 128K page.

## HALT2INT

Obtain [Mark Woodmass's HALT2INT v3](https://github.com/redcode/Z80/wiki/HALT2INT)
and extract it outside the working tree. The tested ZIP has SHA-256
`C76C1FEF02315017B8AE9D64C6C339F49B20DAEC7931412416C5556C681ECEDF`.

```text
dotnet run --project Derby.ManualHarness -c Release --no-build -- <halt2int.tap> model=48 strategy=rom frames=2200 quiet=1 dumpmem=0xC61B:30
dotnet run --project Derby.ManualHarness -c Release --no-build -- <halt2int128.tap> model=128 strategy=rom frames=2200 quiet=1 dumpmem=0x83E0:24
```

Compare the final memory dumps with `results_early` and `results_late` in
the corresponding assembly source. The 48K references include the author's
real-hardware photos. For original 128K, the reference is the distributed
program's table, not a local hardware measurement. Its 24 bytes cover RAM
banks 0 and 7 paged at `C000`.

Before the CPU fix, halted cycles advanced time and R without issuing the
repeated M1 bus read, so contended addresses could return the wrong R count.
The repeated read now uses the address after HALT without incrementing PC or
executing the byte read. Both execution budgets use this same bus path.

Stock 48K matched 30/30 early bytes and original 128K matched 24/24. In a
separate diagnostic build, advancing `ContentionStartTState` and
`DisplayFetchStartTState` by one T-state for the 48K and original 128K profiles
matched 30/30 and 24/24 late bytes respectively. The 48K screen identified
both floating-bus and HALT timing correctly in each run. The diagnostic offset
was not retained for these models. The separate grey +2 profile below
also covers the raw raster and border output.

## +2A and +3 Floating Bus

Use the 2017-09-15 v1.2 TAP from [Hikaru's test page](https://github.com/redcode/ZXSpectrum/wiki/2A-3-Floating-Bus-Test).
The tested TAP has SHA-256 `48DD8EB1EB7B92E2FC7EE99B0065D7DD7DA7FE87D188447795DF0072E111A6B9`.
Use the native Loader menu path selected automatically by the harness. Send
Enter after loading, not Space, which can interrupt BASIC as BREAK. Repeat
with `model=+3` for the second ASIC model.

```text
dotnet run --project Derby.ManualHarness -c Release --no-build -- <hikaru.tap> model=+2a frames=2965 quiet=1 debugcapture=1 "1700:enter:down,1704:enter:up"
```

The original Derby +2A run exposed the original 128K fetch pattern, including
even bytes and `FF` between fetches. The ASIC path instead exposes its retained
display or contended-RAM byte via the Centronics decode, with bit 0 set. Other
unattached ports and reads with paging locked return `FF`. The original 48K and
128K control tapes, Float48K and Float128K, still show the two fetch pairs and
`FF` in the gaps.

In the trace, compare `IN 0FFD` at `PC=C07B` modulo the 70,908 T-state frame.
Hikaru's 2017-09-13 revision uses `PC=C08F` and matches the header in the
published hardware photo. It can be run with the same harness arguments.
Its TAP has SHA-256 `F4BBED4328E124548448D0362A7E22D1B67A982468E6C6B518864455F055BF6B`.

Hikaru's hardware table uses the following tick as the row label; for example,
the first bitmap byte is available at phase 14367 and appears in the row marked
14368. The [published +3 capture](https://foro.speccy.org/viewtopic.php?p=56338)
agrees with the +2A photo, and the [timing discussion](https://foro.speccy.org/viewtopic.php?p=56343)
explains the label convention. The Derby +2A and +3 traces matched all 155
captured positions in the photo's window with the older revision and all 156
with the newer revision when compared by sample time rather than photo labels.
Woodmass's [Float+3 test](https://github.com/redcode/ZXSpectrum/wiki/Float-3)
also identifies 14367 as the first fetch. No fetch or port timing offset is needed.

Derby's `INTP_SET` and `INT_ACCEPT` events occurred at phase 3 in the traced
HALT frames; `INTP_SET` logs when execution reaches an instruction boundary
and sets the pending flag, not a separate physical `/INT` edge. This comparison
validates the sampled bus sequence, not interrupt phase, ASIC contention, or
the full memory-operation scan. The +3 comparison uses a published capture,
not locally connected hardware.

## +2A and +3 Contention and Interrupt Timing

Run [Patrik Rak's Timing Test 0.3](https://github.com/redcode/ZXSpectrum/wiki/Timing-Test#results-on-real-hardware)
through the native tape path with `model=+2a` and `model=+3`. Select case 0
(`contended NOP`) or case 4 (`IN #7FFE IO`), then press Enter. For example:

```text
dotnet run --project Derby.ManualHarness -c Release --no-build -- <timing.tap> model=+2a frames=8500 quiet=1 "3000:0:down,3008:0:up,3030:enter:down,3038:enter:up"
```

Both models matched all 160 values in each case against the published hardware
captures, and the diagnostic reported 70,908 T-states per frame. The first
contended NOP is labelled 14362 in the diagnostic: the access begins at phase
14361. The core uses the [ASIC wait pattern and bank decoding](https://sinclair.wiki.zxnet.co.uk/wiki/Contended_memory#Spectrum_+2A,_+3,_+2B,_and_+3B),
not the earlier ULA pattern. The automated sweep also covers the final display
line, physical bank selection in normal and all-RAM paging, data reads/writes,
and the absence of waits on internal cycles and port I/O. Stock 48K and
original 128K still match the early HALT2INT reference tables.

On these models the nominal 32-T-state interrupt pulse ends relative to its
scheduled frame edge, not when the first CPU instruction boundary is reached.
The regression crosses that edge with a NOP and checks acceptance at phase 31
and expiry at phase 32; a HALT regression checks wake-up and the return PC.
Acknowledging an interrupt does not end the frame pulse. The IM 2 regression
re-enables interrupts inside the handler and verifies that the same pulse can
be accepted again at phase 31 but not at phase 32.

Woodmass's [INT Tester](https://github.com/redcode/ZXSpectrum/wiki/INT-Tester)
now displays 32 on both +2A and +3, matching the [published real-machine
reports](https://worldofspectrum.org/forums/discussion/comment/67163/).
The earlier result of 31 was caused by clearing the request on first acceptance.
The nominal pulse width is unchanged. This is a software result, not a physical
pulse measurement. Reproduce with the 2005-03-05 TZX (SHA-256
`57ab4e022ceb6a6df20fd8fa282258fdb778ada3fa9a222e2d6415cbadd73b37`)
in the manual harness with `model=+2a frames=2200` and `model=+3 frames=2200`,
using the default native Loader without acceleration.

## Overscan Machine Detection

Busy's unmodified Overscan TAP identifies the ULA by counting a loop in
contended RAM between IM 2 interrupts. Both stock 48K and 48K with a
Melodik-compatible AY produced an out-of-range `BC=0x0DB3` before the fix.
Applying contention to each of the five internal taken-`JR` cycles at the
displacement address gives `BC=0x0C33` in the tested 48K runs. Both select the
48K raster path. Original 128K also reaches the stripe effect. These are
emulator traces, not hardware counter measurements.

After the change, Float48K, Float128K, and Timing Test cases 0, 2, and 4
(contended NOP, `IN $00FE`, and `IN $7FFE`) for both models still matched
their reference output pixel for pixel, excluding the outer capture margins.
Busy's Border Demo also produced the same frame before and after the change.

## 128K Cold Boot and Block Transfers

The original 128K ROM clears each paged RAM bank with `LDIR` before entering
the menu. The [Spectrum contention reference](https://www.worldofspectrum.net/faq/reference/48kreference.htm)
documents two internal cycles at the destination address after each block
transfer, plus five on a repeating iteration. These cycles must see contention
when the destination is in a contended bank.

`Cold128kBoot_MatchesRamClearAndFirstInterruptTiming` checks two points from
CPU reset: `$00EA` at 3,798,915 T-states and the first `$0038` at 3,829,045
T-states. Both match the
[SkoolKit contention-aware trace](https://skoolkit.ca/docs/skoolkit/commands.html#trace-py).
The SkoolKit checkpoints can be reproduced with the bundled ROM:

```text
trace.py 128 -c --rom ROMs/128-0.rom -S 0x00EA --stats
trace.py 128 -c --rom ROMs/128-0.rom -S 0x0038 --stats
```

These checkpoints precede tape input. The ULA timing suite also checks
`LDI`, `LDD`, `LDIR`, and `LDDR` with contended and uncontended destinations,
including the last iteration of each repeating instruction.

## CB Memory Contention

For unindexed CB operations on `(HL)`, the internal cycle after the operand
read contends at the address in HL. Read-modify-write operations perform the
write after that cycle. For indexed `BIT`, the two internal cycles before the
operand read contend at the final opcode address, and the cycle after the read
contends at the effective operand address. The ULA timing suite checks these
cycles on original 128K, including cases that retain the uncontended timing.

With the same EAR waveform and traps disabled, Derby and Fuse agree at the
measured ROM print, next-read and interrupt-entry checkpoints in Thrust II.
That comparison isolates CPU timing; it does not verify the usual tape
startup. The native 128K load remains partial. Aligning the pilot in a
diagnostic reached tape end but did not produce playable flight.

## Raw Raster Diagnostics

Use the Manual Harness frame image, which renders the completed ULA frame
without host scaling, CRT filters, or compositor timing. The coordinates
below are zero-based in the 320 by 240 image. The first paper pixel is
`(32, 24)`.

- **Stock 48K:** Run Jan Bobrowski's 2011
  [Border Time](https://github.com/redcode/ZXSpectrum/wiki/Border-Time) and
  [Screen Time](https://github.com/redcode/ZXSpectrum/wiki/Screen-Time)
  with `model=48 strategy=rom frames=2200`. Use Q/A to step the displayed
  timing. Border Time's red stripe starts at `(32, 23)` at the default setting
  and moves in eight-pixel groups. In Screen Time, the first paper cell
  catches the red write at displayed 14335 and misses it at 14336. These
  agree with the [published 48K timing reference](https://worldofspectrum.org/faq/reference/48kreference.htm)
  using the [diagnostics' timing convention](https://kliveide.net/en/under-the-hood/emulator-internals/spectrum-accuracy/#border-time-screen-time-and-timing-test).
  This is not a direct photo comparison for stock 48K or late ULAs; the
  archived Border Time recording is from a grey +2.
- **Original 128K:** Run Weiv's
  [2017-11-17 screen switching test](https://github.com/redcode/ZXSpectrum/wiki/Test-of-Screen-Switching-Timings)
  (`ptime-128m.tap`, `model=128 strategy=rom`). On a Q sweep, the trace
  shows `OUT $00FD,$18` switching to bank 7 at frame T-state 14373 and
  `OUT $00FD,$10` returning to bank 5 at 14385. Both move one T-state
  later per step in the sampled range. The focused raster test confirms
  that a switch between bitmap and attribute fetches appears in the
  rendered pixels. This does not establish the switch boundary on an
  original 128K board; the labelled grey +2 recording is a different
  machine and an earlier release of the test.
- **+2A/+3:** Both editions of Weiv's
  [screen switch test](https://github.com/redcode/ZXSpectrum/wiki/2A-3-Screen-Switch-Test)
  draw diagonal stripes on both Derby models. The archived BASIC hardware
  runs also show diagonal stripes; the +2A binary run loaded via DivMMC
  is not a like-for-like comparison. The visible screen contents depend
  on the startup state of the two banks.
- **+2A/+3 border:** Use the October 7 edition of
  [ULA 128E/+3 Test](https://github.com/redcode/ZXSpectrum/wiki/ULA-128E-3-Test),
  run each model through frame 7000, then capture the next two frames as
  well. The raw frames reproduce the major pattern features in the +2A and
  +3 hardware photos: the coloured title, rainbow band, and stepped
  divider. The +3 frames were identical; the +2A frames alternated in
  the border only. The +2A photo cannot settle whether this alternation
  is correct. A [real +3 run of the October 7 edition](https://turbo80.com/fidelidad.html)
  was reported stable. The archived +3 photo is from the October 10
  edition and is useful for pattern comparison, not pixel parity.

The 48K border-cell boundary and the 128K paging-to-raster check run in
`UlaRasterCaptureTests`. No timing adjustment is inferred from the
unmatched ASIC captures.

### ASIC Border Write and Latch Trace

With the October 7 ULA 128E/+3 Test, run the Manual Harness with
`model=+2a frames=7010 quiet=1 debugcapture=1`, then repeat with `model=+3`.
Use frame-relative T-states for the `INT_ACCEPT` events and export the port
writes from each completed ULA frame's border timeline. Frames 6995 to 7010
show the following stable pattern (pairs are even frame, then odd frame):

| Model | IM 2 accept phase | First border OUT completion | Distinct raw frames |
| --- | --- | --- | --- |
| +2A | 2, 0 | 8874, 8872 | 2 |
| +3 | 3, 1 | 8875, 8873 | 1 |

All 4,697 writes in each frame carry the same colours in the same order.
The interrupt acceptance phase accounts for the shift: the first write
completes 8,872 T-states after interrupt acceptance in both models, and
every corresponding +3 write is one T-state later than the +2A write.
Neither frame's latch schedule changes. For example, the cell at `(8, 0)`
latches at T-state 8884 in both models. The +2A black write lands at
8886/8884 and straddles that boundary; the +3 writes at 8887/8885 do not.
The 4,328 changed pixels on +2A are all in the border.

An offline replay of the unchanged write traces moved the latch two
T-states later. That made the +2A pair identical but made the +3 pair
alternate, so a shared phase offset is not sufficient. The
[real +3 report](https://foro.speccy.org/viewtopic.php?p=56329)
confirms a stable picture, not CPU-to-latch timestamps. The
[same-edition +2A photo](https://github.com/redcode/ZXSpectrum/wiki/ULA-128E-3-Test#2012-10-07-zx-spectrum-2a-es)
cannot resolve frame-to-frame behaviour. No hardware latch edge or
model-specific timing adjustment is inferred from these runs.

### Original 128K Shadow-Screen Probe

```text
dotnet test Derby.Tests -c Release --filter FullyQualifiedName~ShadowScreenTimingTests --logger "console;verbosity=detailed"
```

The probe runs `DI; LD BC,port; LD A,value; OUT (C),A; HALT` from fixed
RAM at `$8000`. It switches both ways using values `$10` and `$18`, leaving
the CPU's paged RAM bank at 0. It checks the timestamped OUT, the
captured bitmap/attribute bytes, and the first 40 rendered paper pixels.
Bank 5 uses bitmap `$F0` and red ink; bank 7 uses `$0F` and cyan ink.
Both use black paper. The output uses `R`, `C` and `.` for those pixels.

For a switch from bank 5 to bank 7 via the uncontended `$00FD` alias:

| OUT completion | First cell | Second cell |
| --- | --- | --- |
| 14363 | `....CCCC` | `....CCCC` |
| 14364 | `CCCC....` | `....CCCC` |
| 14365 | `RRRR....` | `....CCCC` |
| 14366 | `RRRR....` | `CCCC....` |
| 14367 or 14368 | `RRRR....` | `RRRR....` |

With the contended `$7FFD` address, moving the I/O cycle start from
14357 to 14358 changes the observed completion from 14361 to 14368,
skipping the split-cell window. The probe records Derby's existing
order at a coincident fetch; it does not prescribe the hardware latch edge.

The [128K service manual](https://spectrumforeveryone.com/wp-content/uploads/2017/11/ZX-Spectrum-128-Service-Manual.pdf#page=6)
confirms the role of paging bit 3. The
[published grey +2 comparison](https://turbo80.com/fidelidad.html)
reports mixed bitmap/colour cells in Weiv's diagnostic, which agrees
qualitatively with the probe. It is not a like-for-like capture of these
phases on an original 128K. For a direct comparison, use the same bank
patterns and instruction sequence on an identified early original 128K
with paging unlocked, repeat at the specified frame phases, and capture
the first paper scanline along with the interrupt and paging-write strobe.
The emulator presets the entry phase; a physical run needs a
frame-synchronised delay and a measured I/O phase.

### Per-Scanline Attribute Writes

```text
dotnet test Derby.Tests -c Release --filter FullyQualifiedName~ScanlineAttributeTimingTests --logger "console;verbosity=detailed"
```

On stock 48K and original 128K, run `LD (HL),A` from uncontended RAM at
`$8000` with `HL=$5800` and `A=$05`. The first displayed cell starts red
(`$02`) and changes to cyan; the bitmap is held constant. Target the
attribute fetch for paper scanlines 1 and 7, counting from zero.

| Model | Scanline 1 fetch | Last store before fetch | First store after fetch |
| --- | --- | --- | --- |
| Stock 48K | 14563 | 14561 | 14568 |
| Original 128K | 14593 | 14591 | 14598 |

For both models, a store scheduled to finish from one T-state before the
fetch through four after it actually ends five T-states after it. The
[contended memory schedule](https://sinclair.wiki.zxnet.co.uk/wiki/Contended_memory)
explains this: the store waits before its final three-T-state memory
cycle. No guest store in this sweep completes exactly at the fetch. The
test records instruction completion separately from the nominal schedule.

The raw frame takes the new attribute on the targeted scanline if the
store wins, and on the following scanline if it misses. Missing scanline
7 leaves the entire first character row red even though RAM now holds
cyan. The adjacent cell and next character row stay red throughout.
These are emulator measurements checked against the documented wait
pattern, not a physical measurement of the write or latch edge.

### Hardware Raster Tapes

These standalone diagnostics use the same display patterns and guest
writes as the focused probes. They contain no ROMs or third-party code.

| Tape | Machine | Cases |
| --- | --- | --- |
| [scanline-48.tap](raster-tapes/scanline-48.tap) | Stock 48K | Attribute writes across seven character rows |
| [scanline-128.tap](raster-tapes/scanline-128.tap) | Original 128K | Same attribute probe with 228 T-states per scanline |
| [shadow-128.tap](raster-tapes/shadow-128.tap) | Original 128K | Both bank-switch directions, at six `$00FD` and two `$7FFD` phases |

Regenerate the TAPs from the repository root:

```text
python test-assets/ula/build_raster_tapes.py test-assets/ula/raster-tapes
```

On hardware, play the matching TAP as an audio signal. Use `LOAD ""`
on 48K or Tape Loader on original 128K, with paging unlocked and no
expansion interface. The BASIC loader loads and starts the machine code.
The guest synchronises via IM 2 and a contended read on the first paper
scanline. This absorbs the four possible HALT wake-up phases before the
mid-frame writes, without using a snapshot or host timing. The result
repeats every frame. Reset the Spectrum to exit.

- **Scanline:** Compare the first paper cell in character rows 1 to 7
  (zero-based). From top to bottom within each eight-scanline cell,
  Derby renders `RCCCCCCC` on row 1, `RRCCCCCC` on rows 2 to 5,
  `RRRRRRRC` on row 6 and `RRRRRRRR` on row 7. The second cell is
  solid red for alignment. `R` is red; `C` is cyan.
- **Shadow:** Compare the first 40 paper pixels on scanlines 8, 16,
  and so on through 128 (zero-based). Scanlines 8 to 64 switch from
  bank 5 to bank 7; scanlines 72 to 128 reverse the direction.
  Within each direction, there are six consecutive `$00FD` phases
  followed by the two `$7FFD` cases. See the shadow-screen table above
  for the first two cells of the six forward `$00FD` cases. For the
  two `$7FFD` cases, Derby renders respectively zero and two cells
  from the old bank before showing the new bank.

Capture the full picture and border for several consecutive frames,
preferably over RGB. Record the machine model, board/ULA revision (or
early/late classification), load method, and any capture processing.
On an analyser, capture `/INT`, `/WR` and the paging-write strobe for the
shadow test, or the attribute store and video output for the scanline test.
Do not infer a physical write-edge timestamp from the analogue image alone.

Derby verification uses the following command with the matching model:

```text
dotnet run --project Derby.ManualHarness -c Release -- test-assets/ula/raster-tapes/scanline-48.tap model=48 strategy=rom frames=2200 quiet=1
```

All three tapes also reached the same raw raster from a cold boot using
native EAR playback with ROM tape traps disabled. Three consecutive
completed frames and the `exec=slice8` run matched the raw output from
the command above. Physical hardware verification is still open.

## Grey +2 Late ULA

The Manual Harness accepts `model=+2-late` for the experimental grey +2
profile. Use `model=128` for the early control; `model=+2` and the desktop
machine selections are unchanged. The late profile moves memory contention,
display fetches and border latches one T-state later in a 70,908 T-state
frame. It does not change the interrupt pulse.

- In [Border Time](https://github.com/redcode/ZXSpectrum/wiki/Border-Time),
  load the 2011 TAP with `strategy=rom` and step Q from 14112 through 14160.
  All 12 stripe transitions agree with the grey +2 recording: 14115, 14119,
  and every four T-states through 14159. The original 128K transitions
  remain one T-state earlier.
- In [HALT2INT v3](https://github.com/redcode/Z80/wiki/HALT2INT), run
  `halt2int128.tap` as above with `model=+2-late`. Both HALT and Float
  report Late, and all 24 HALT bytes match the late table and the published
  grey +2 photos. The original 128K still matches the early table.
- In [Float128K](https://github.com/redcode/ZXSpectrum/wiki/Float128K), the
  first bitmap and attribute appear at the displayed times 14365 and
  14366 instead of 14364 and 14365. Both bitmap/attribute pairs and the
  idle slots move together.
- In [Timing Test 0.3](https://github.com/redcode/ZXSpectrum/wiki/Timing-Test#results-on-real-hardware),
  cases 0 (contended NOP) and 4 (`IN #7FFE IO`) each match all 160 entries
  of the Spanish grey +2 captures. The original 128K tables are unchanged.

The hardware captures identify the tester and machine variant, not a
serial number or board revision. These checks establish timing relative
to the interrupt, not the width or electrical edge of `/INT`.

## 128K EAR Sync Probe

```text
dotnet test Derby.Tests -c Release --filter FullyQualifiedName~EarSyncTimingTests
```

The probe runs an original Z80 polling loop at `$C000` and counts polls between
six synthetic EAR transitions. It checks the counts written by the guest as well
as the first and edge-detecting `$7FFE` input sample times. The same program runs
in banks 0 and 3, before and during display contention. It uses no game image,
ROM loader traps, or altered contention rules.

The expected values are calculated from the
[original 128K timing reference](https://www.worldofspectrum.net/faq/reference/128kreference.htm)
and the probe's instruction cycles. The published original 128K Timing Test 0.3
captures for test 0 (contended NOP) and test 4 (`IN $7FFE`) match Derby's result
areas. These are hardware comparisons for access timing, not for the full EAR
probe: they do not supply edge timings or measure the returned EAR bit.

For a direct original 128K comparison, run the poller bytes from the test at
`$C000`, with `HL=$8000`, `D=6`, and interrupts disabled during polling. Page
bank 0 or 3 via `$7FFD` from fixed RAM. Synchronise entry to the video interrupt
and feed an initially low EAR signal with edges at 244, 731, 974, 1460, 1703, and
2189 nominal 128K T-states after entry. Replace the final `HALT` with a jump to
a fixed-RAM result routine if needed to report the six bytes at `$8000`. If a
bus capture is available, also compare the `$7FFE` reads that first observe
each edge. Record the machine revision and interrupt-to-entry phase.

### Protected TZX Waveform Comparison

For the unmodified Virgin Speedlock 7 side A of The Ninja Warriors, compare the
first pure tone, pulse sequence, six-bit marker, and 171-byte payload. Use the
[independent TZX pulse renderer](https://github.com/gasman/jsspeccy3/blob/cf886f3/runtime/tape.js)
as a reference in the [TZX 3.5 MHz timebase](https://worldofspectrum.net/TZXformat.html).
Align at the start of the tone and use the same initial signal level. Compare
the 4,339 pulse-ending edges before the following pause.

All edges matched at 3.5 MHz. In the original comparison at 3.5469 MHz, there
were no missing or extra edges; rounding each pulse separately put the end of
the marker about 13 CPU T-states early and the end of the payload about 405 T-states late versus
converting cumulative edge times. Substituting the independent edge schedule
for that group in a diagnostic run, with normal contention and I/O timing,
still produced sync byte `$02` instead of `$3A`. The rounding drift does not
explain the first sync rejection in this run. This is a renderer comparison,
not a measurement of the original 128K hardware.
The [subsequent cumulative rounding change](../tape/README.md#original-128k-pulse-rounding)
corrected this class of renderer drift without reopening the protected-loader investigation.

### Exact Sync Loop Replay

Replaying the live Speedlock 7 code from bank 3 with the independent waveform
reproduced the `$02` result at the recorded failure phase. The first sync
returned `$3A` at 16 of 57 sampled frame phases. This is a phase-sensitivity
probe, not a load success rate. Applying the documented
[internal contention cycles for taken branches and calls](https://www.worldofspectrum.net/faq/reference/48kreference.htm)
in isolation did not change those pass phases or complete the cold load.

Pausing and resuming the unmodified tape during the first pilot also moved both
sync checks to passing phases in a live cold boot, but the game still did not
reach the controls menu. No tape offset or CPU timing change was retained as a
workaround. A direct original 128K capture is still needed to distinguish
hardware behavior from an emulation discrepancy in the complete load.
