# Tape Waveform Comparison

These fixtures compare the mounted TAP/TZX EAR signal with a square-wave WAV
render from [tzxplay 1.9.5](https://pypi.org/project/tzxtools/1.9.5/). No Z80
instructions, ROM traps, or accelerated loader run in the Derby waveform probe.
This checks the waveform generator, not when a guest IN samples the EAR line.

From the repository root, with .NET 10 and Python:

```sh
python -m pip install tzxtools==1.9.5
dotnet build Derby.ManualHarness -c Release
python test-assets/tape/compare_waveforms.py
python test-assets/tape/compare_waveforms.py --rate 44100
dotnet test Derby.Tests -c Release --filter FullyQualifiedName~TapeWaveformTests
```

The reporter generates its own fixtures and WAVs in a temporary directory.
TAP records are wrapped in standard-speed TZX blocks for the reference render.
The WAV uses a 3.5 MHz reference clock at both sample rates. Derby timestamps
are converted to seconds at the selected model's clock. The reporter compares
transitions with one polarity alignment per active segment, allowing WAV sample
rounding and the reference's integer nanosecond conversion. Zero-valued WAV
samples are silence, not an EAR level. The single-block reports stop at the
first silence and can report a difference without failing the command. The
multi-block and pilot-compensated turbo reports follow each active run across
both pauses and fail on a difference. Use the .NET tests for exact assertions.

## Results

| Fixture | Finding |
| --- | --- |
| Standard header and data, TAP and TZX | Derby emits the odd pilot counts (8,063 and 3,223) specified for the Spectrum; tzxplay 1.9.5 renders the pilot in whole pairs and drops one pulse. With sync aligned independently, both sampled 48K records agree through sync and active data at both WAV rates. |
| TZX pure tone and pulse sequence | Standalone edges agree on both clocks within the reference resolution. An odd tone followed by a pulse sequence exposes tzxplay's block-local polarity reset, which removes the boundary edge; Derby preserves it. |
| TZX turbo and pure data | The turbo fixture encodes five pilot pulses, but tzxplay treats the count as pairs and renders ten. The shared pure-data fixture agrees on both clocks at 192 kHz. |
| TZX direct recording and pause | tzxplay can encode held levels as PCM silence and is not an EAR-level oracle here. The exact tests check direct-recording runs, an explicit signal level change, the pause settling edge, and the first edge after resume. |

The pulse count, timing, and signal checks use the
[TZX format specification](https://www.alessandrogrussu.it/tapir/tzxform120.html).
The ROM pilot and sync are also described in the
[48K technical reference](https://worldofspectrum.net/faq/reference/48kreference.htm).

## Multi-Block Boundaries and Resume

The generated `multi-block.tzx` has three active runs: tone → pulse sequence,
tone → pure data, and pulse sequence → tone. The first run ends at a 5 ms
`$20` pause block; the second ends at a 7 ms pause encoded in `$14`.
Compare it alone with `python test-assets/tape/compare_waveforms.py --multi-block-only`.
Both clocks agree with tzxplay 1.9.5 at 192 kHz and 44.1 kHz, including all
three uninterrupted block transitions. The largest absolute edge offset
was 0.51 WAV samples at 192 kHz. Each run uses the original tape start as
its time origin, so a pause error cannot disappear when comparing the next run.

| Resume after | First Derby EAR edge, 48K | First Derby EAR edge, original 128K | tzxplay sample, 192 kHz / 44.1 kHz |
| --- | ---: | ---: | ---: |
| 5 ms pause | 24,549 T | 24,878 T | 1,347 / 309 |
| 7 ms pause | 59,871 T | 60,674 T | 3,284 / 754 |

Both resumes start low and change level only after the first pulse width.
The WAV locates the resumed signal and its first reversal but does not
specify the EAR level during silence. The exact tests check both low pauses,
the 1 ms settling edge when a pause starts high, manual pause/resume inside
a timed pause and inside a waveform pulse, and manual Play after a zero-length
stop marker. A WAV has no interactive transport clock: tzxplay either
continues past stop markers or ends the render with the
[`--stop` option](https://github.com/shred/tzxtools/blob/master/docs/tzxplay.md).
The stop-marker delay is therefore checked in Derby, not in the WAV.
Production transport timing is unchanged; physical EAR verification stays parked.

## Consecutive Turbo Records

Run `python test-assets/tape/compare_waveforms.py --consecutive-turbo-only`
to compare four consecutive `$11` records with different pulse widths and
payload bit counts. Records 1 and 2 meet without a pause; records 2 and 3
end in encoded 5 ms and 7 ms pauses, respectively.

The same unmodified TZX diverges at the first pilot-to-sync transition:
the fixture encodes six pilot pulses, while tzxplay 1.9.5 renders twelve.
The script also renders a reference-only copy with each even pilot count
halved to compensate. Derby always receives the unchanged TZX. This second
comparison tests timing and order, not whether the reference reads the
encoded count correctly.

With that compensation, all 84 waveform points agree in stock 48K and
original 128K at 44.1 and 192 kHz. The largest edge offset was 0.51 WAV
samples at 192 kHz. The comparison keeps the original time origin across
both pauses. Exact tests independently check the encoded counts, sync
widths, partial final bytes, the uninterrupted boundary, and tape end.

| Resume after | First Derby EAR edge, 48K | First Derby EAR edge, original 128K | Adjusted WAV sample, 192 kHz / 44.1 kHz |
| --- | ---: | ---: | ---: |
| 5 ms pause | 50,683 T | 51,363 T | 2,780 / 639 |
| 7 ms pause | 88,051 T | 89,231 T | 4,830 / 1,109 |

## Mixed Records Without Pauses

Run `python test-assets/tape/compare_waveforms.py --mixed-only` at the default
192 kHz and again with `--rate 44100`. Both fixtures play turbo data (six pilot
pulses, sync pair, 101), pure data (01), seven direct samples (0011100 or
1100011) and a three-pulse sequence with no intervening pause. Only the WAV
comparison input halves the encoded pilot count to account for tzxplay 1.9.5
rendering pairs. Derby always gets the original bytes.

With pilot compensation, the low-start fixture agrees through the first
active WAV segment (18/18 points on both machines at both rates). The high
start gives 18/19: the reference inserts silence at the change of block.
Neither result verifies the whole recording. Repeated sample levels can
also produce WAV silence, which is not an EAR level.

The exact test uses 3,500,000 Hz (stock 48K) and 3,546,900 Hz (original 128K).
It rounds cumulative source ticks, not individual widths. The three joins
are at 11,854, 14,410 and 16,167 source T-states. Low and high starts exercise
both a change and a held level. A direct recording leaves its last valid
sample on the line; ignore padding bits. The following pulse starts at that
level and changes it only after 419 more source T-states.

Before the fix, seeking straight to that pulse after a high sample incorrectly
started low. Seeking now reconstructs the level from preceding signal blocks
without replaying every sample. The tests compare all remaining ticks through
tape end after a boundary seek, a midpoint scrub, and a serialised Quick State
restored one tick before each join. This is software waveform evidence only;
original 128K CPU sampling of EAR on hardware remains unverified.

## Original 128K Pulse Rounding

At 3,546,900 Hz, rounding each 2,168-source-T-state pulse separately used to
make the pilot end early. Derby now rounds cumulative edge timestamps, rather
than rounding each pulse width. The exact T-state tests cover both pilots:

| Pilot | Previous sync start | Corrected sync start | Previous drift |
| --- | ---: | ---: | ---: |
| 8,063 pulses | 17,714,411 T | 17,714,824 T | 413 T |
| 3,223 pulses | 7,080,931 T | 7,081,096 T | 165 T |

The fractional phase carries across uninterrupted waveform blocks. Encoded
pauses and stop markers start a fresh run, without changing pause lengths or
edge polarity. The original 48K clock requires no conversion, and accelerated
pulses keep their existing timing. Seek reconstructs the phase, preview uses a
copy, and new Quick States and bookmarks retain it. Older saves still restore
their saved pulse length and elapsed position; the fractional phase is not
available in those saves.

The 192 kHz reference comparison still reports tzxplay's known pilot-count
mismatches. Aligned at the first sync pulse, the sampled ROM records agree in
both models. This does not establish that the old drift caused any specific game
failure. Physical EAR verification remains parked.
