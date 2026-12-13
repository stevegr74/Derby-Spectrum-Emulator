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
samples are silence, not an EAR level. The comparison stops at the first silence;
it does not claim agreement on a pause or the terminal edge. Rows can report a
difference without failing the command; use the .NET tests for exact assertions.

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
