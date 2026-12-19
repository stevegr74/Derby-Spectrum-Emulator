# AY Reference Trace

Both runners consume [the same register writes](ay-writes.txt). Each row is
`CPU T-state, register, value`, written as three space-separated decimal
numbers. Writes on the same timestamp are applied in file order, before
clocking the chip. Each CSV row is the state after eight AY clocks. The
synthetic clocks (3,584,000 Hz CPU, 1,792,000 Hz AY) give exactly 16 CPU
T-states per row; they are not a hardware clock measurement.

Derby starts from zeroed guest registers and uses one sample per trace row
through its public `AudioFrame` path. The trace reads internal state without
changing it. [Ayumi at `07c08b4`](https://github.com/true-grue/ayumi/tree/07c08b4874c359169e4a028edf73f046d8b763e2)
runs in AY mode with its native reset state and unmodified mixer tick, before
output interpolation. Ayumi's AY DAC uses paired entries, so the trace
reports its envelope as the equivalent 0-15 level. These are chip-domain
results, not a comparison of host PCM gain, resampling or latency.

## Initial Comparison

Tick numbers are zero-based; the timestamp column is the start of that tick.

| Probe | Derby | Ayumi |
| --- | --- | --- |
| Tone A, periods 13 then 7 | Half-periods 13 then 7 ticks; edges at 104, 117, 124 around the write at tick 105 | Same steady half-periods; edges at 103, 110, 117, 124. The running counter uses the new period immediately instead of waiting for the old count to expire. |
| Noise, periods 3 then 7 | LFSR advances every 3 then 7 ticks | Every 6 then 14 ticks |
| Envelope `$0A`, period 3 | Six ticks per visible step; 192 ticks per full triangle | Same on initial write |
| Same `$0A` written again at tick 267 | Restarts immediately at level 15; first drop at tick 271 | Restarts immediately at level 15; first drop at tick 272 |
| Envelope `$0D` at tick 400 | Rises and holds at 15 | Same |
| Envelope `$0B` at tick 525 | Falls and holds at 0 | Falls, then jumps to 15 at tick 620 and holds there |

The LFSRs use the same feedback taps but start at different seeds (Derby
`0x1FFFF`, Ayumi `0x00001`). Compare shift cadence rather than matching raw
noise bits from reset. The envelope write at tick 267 also shows a phase
difference: Derby reloads the period counter but leaves the divide-by-16
prescaler running, giving a one-tick lead for the subsequent visible steps.
That lead also occurs after the `$0B` write at tick 525. This comparison
does not establish which reset seeds or live-write phases real hardware uses.

## Hardware Evidence and Corrections

The [General Instrument data manual, section 3.2](https://pub.intvprime.com/ba4ef/ie/Programming/AY-3-8910-8912-Programmable-Sound-Generator-Data-Manual.pdf#page=21)
specifies a rate of one noise shift per `16 * R6` AY input clocks for
nonzero periods. The [AY-3-8910 die-derived circuit](https://github.com/lvd2/ay-3-8910_reverse_engineered/blob/cf8d14db0aec5ae86ed4f4e6e67bf14c40a42d77/rtl/ay_model.v#L599)
shows how: a flip-flop divides the period counter output by two before
clocking the LFSR. Derby now shifts on alternate expiries instead of each
expiry. Replaying the writes gives 6 and 14 trace ticks between shifts at
periods 3 and 7, matching Ayumi. The seed and live-write phase policy were
not retuned to match Ayumi.

[Section 3.5.2 of the manual](https://pub.intvprime.com/ba4ef/ie/Programming/AY-3-8910-8912-Programmable-Sound-Generator-Data-Manual.pdf#page=26)
specifies that Hold plus Alternate returns the envelope to its initial level.
With Continue clear, the held level is always zero. The
[die-derived envelope circuit](https://github.com/lvd2/ay-3-8910_reverse_engineered/blob/cf8d14db0aec5ae86ed4f4e6e67bf14c40a42d77/rtl/ay_model.v#L765)
shows separate direction and hold latches. Derby now applies the alternate
bit before freezing the step: `$0B` decays and holds at 15, `$0F` rises and
holds at 0, and one-shot attack `$04` returns to 0. In the trace, `$0B`
returns to 15 on Derby tick 619 versus Ayumi tick 620. The existing one-tick
phase difference after that write remains unchanged.

The hardware evidence is the manufacturer's specification and a circuit
reconstructed from a physical AY-3-8910 die. It is not a new capture from a
Spectrum. Regression tests check noise periods 1, 3, 7 and 31 and hold shapes
`$04`, `$09`, `$0B`, `$0D` and `$0F` through Derby's audio output.

## Run

From the repository root, with .NET 10 and a C compiler:

```sh
out=.tmp/ay-reference
ref=https://raw.githubusercontent.com/true-grue/ayumi/07c08b4874c359169e4a028edf73f046d8b763e2
mkdir -p "$out"
curl -fsSL "$ref/ayumi.c" -o "$out/ayumi.c"
curl -fsSL "$ref/ayumi.h" -o "$out/ayumi.h"
cc -std=c99 -I "$out" test-assets/audio/ayumi-trace.c -lm -o "$out/ayumi-trace"
dotnet run --project test-assets/audio/AyTrace.csproj -c Release -- test-assets/audio/ay-writes.txt > "$out/derby.csv"
"$out/ayumi-trace" test-assets/audio/ay-writes.txt > "$out/ayumi.csv"
```

The C runner can also be built with Emscripten
(`-sSINGLE_FILE -sENVIRONMENT=node`); pass `ay-writes.txt` on standard input
when running the generated JavaScript with Node. Both traces contain 800 data
rows.

## Beeper Timing and Original 128K Mix

The stock 48K probe executes `LD A,n : OUT ($FE),A` in uncontended RAM,
starting at T-state 69,860. Its six writes use values `$10, $00, $08, $18,
$10, $00`, 18 T-states apart. Only four change the speaker bit. The expected
and captured absolute edge times were 69,878, 69,896, 69,932 and 69,968,
including a pulse spanning the nominal frame boundary. The diagnostic
one-sample-per-T-state PCM changed sign at those same offsets. Full-frame
execution and eight-T-state slices gave identical events and PCM. This
checks digital edge placement, not 48K speaker voltage or MIC coupling.

The original 128K probe uses real port writes: tone periods of 64, noise
disabled, selected AY channels at volume 15, and a repeating beeper square
wave (123 NOPs between each `OUT` and the next `LD A,n`). It renders the
captured guest frames at 48 kHz, before host processing.

| Sources | PCM range |
| --- | --- |
| AY channel A | 0 to 7,680 |
| Beeper alone | -6,000 to 6,000 |
| AY A plus beeper | -6,000 to 13,680 |
| All three AY channels | 0 to 23,040 |
| All three AY channels plus beeper | -6,000 to 29,040 |

The combined output equalled the sample-wise sum of the separated sources,
with no clipping over 6,717 samples per run. A separate isolated-pulse probe
with continuous AY exposed a framing artefact: the beeper contribution
was zero in idle frames but -6,000 after the falling edge for the remainder
of the active frame. It jumped to zero at the next frame boundary without
a corresponding speaker-port write.

Derby now holds the beeper's existing low level across edge-free frames.
The stock 48K edge timestamps were unchanged, and the original 128K
isolated-pulse probe showed no extra step on entry to or exit from the
pulse frame. The sustained mix still peaked at 29,040 without clipping,
and the standalone AY trace was byte-for-byte unchanged. The AY-only
rows in the table show the AY component before the constant beeper
baseline is included; the baseline is not a change in AY gain.

The [Sinclair service manual](https://spectrumforeveryone.com/wp-content/uploads/2017/11/ZX-Spectrum-128-Service-Manual.pdf#page=11)
documents the original audio path. Hardware repair notes also document that
[changing R115 changes the beeper to AY balance](https://www.spectrumforeveryone.com/features/refurbishing-128k-toastrack/).
No matched, calibrated recording of this probe on an unmodified original
128K was available. The PCM ranges above describe Derby, not hardware gain
targets. Analogue gain and the audibility of the frame-boundary step on
particular hosts remain unmeasured.

## Hardware TAPs

These standalone tapes contain a BASIC launcher and original diagnostic
code, with no ROMs or game data. Use `LOAD ""` on stock 48K or Tape Loader
on original 128K. Run with no peripheral that alters the audio or paging.
Reset the machine to exit; all sequences repeat until reset.

| Tape | Model | What to capture |
| --- | --- | --- |
| [Beeper timing](hardware-tapes/beeper-48.tap) | Stock 48K | Two pulses of 18 and 36 CPU T-states. The first straddles the nominal frame boundary. The handler synchronises using a contended read, then issues six `OUT ($FE),A` writes. |
| [AY and beeper mix](hardware-tapes/mix-128.tap) | Original 128K | Border colours 0 to 5 mark silence, beeper only, AY A only, AY A + beeper, AY ABC only, and AY ABC + beeper. Measure the centres of the bursts, not the switching transients. |
| [AY live writes](hardware-tapes/live-ay-128.tap) | Original 128K | In each of four numbered border sections, use the write to R0 that changes the tone period from 13 to 7 as the reference for the next tone edge. In the second half of each section, use the second R13=`$0A` write as the reference for the first envelope step. |

The AY live-write sequence varies the spacing by 0, 4, 8 and 12 CPU
T-states. In Derby, the two R0 writes are 376, 380, 384 or 388 T-states
apart; the two R13 writes are 480, 484, 488 or 492 T-states apart. There
is a speaker marker at the start of each envelope section. Use the AY
data-port write itself, not that marker, as the time reference. The
envelope uses a slow tone gate so its steps are visible while the gate
is high. Capture multiple repeats: relative AY oscillator phase can vary.

For a hardware timing comparison, record the relevant I/O write and the
audio waveform on the same clock. The 48 kHz WAV is for listening and mix
levels, not resolving individual CPU T-states. For a gain comparison,
record all mix stages at one fixed capture gain with automatic level
adjustment off. Record the model, board revision, output used, any audio
modifications, and the capture settings. Keep an original level reference;
separately normalising the stages discards the balance being tested.

Build and verify from the repository root:

```text
python test-assets/audio/build_audio_tapes.py test-assets/audio/hardware-tapes
dotnet run --project test-assets/audio/AyTrace.csproj -c Release -- hardware test-assets/audio/hardware-tapes/beeper-48.tap ROMs .tmp/audio-hardware-probes
dotnet run --project test-assets/audio/AyTrace.csproj -c Release -- hardware test-assets/audio/hardware-tapes/mix-128.tap ROMs .tmp/audio-hardware-probes
dotnet run --project test-assets/audio/AyTrace.csproj -c Release -- hardware test-assets/audio/hardware-tapes/live-ay-128.tap ROMs .tmp/audio-hardware-probes
```

The runner checks 16 completed guest frames per tape and writes a raw
mono WAV and a CSV of AY and speaker events relative to the start of that
capture. It checks both beeper pulse widths, the mix stages and peak,
and all four spacings for both AY write sequences. The original
`ay-writes.txt` replay remains the chip-resolution reference for the
Derby/Ayumi disagreement. The hardware TAPs do not assume either
emulator's live-write phase is correct.

Cybernoid 128 sounded the same to the listener in the informal comparison.
That check is parked; it does not establish the original machine's mix
levels or settle the live-write timing differences.
