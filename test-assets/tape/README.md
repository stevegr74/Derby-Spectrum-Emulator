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
| TZX turbo and pure data | The turbo fixture encodes five pilot pulses, but tzxplay treats the count as pairs and renders ten. The shared pure-data fixture agrees at 48K; at 192 kHz it exposes a small 128K rounding offset. |
| TZX direct recording and pause | tzxplay can encode held levels as PCM silence and is not an EAR-level oracle here. The exact tests check direct-recording runs, an explicit signal level change, the pause settling edge, and the first edge after resume. |

The pulse count, timing, and signal checks use the
[TZX format specification](https://www.alessandrogrussu.it/tapir/tzxform120.html).
The ROM pilot and sync are also described in the
[48K technical reference](https://worldofspectrum.net/faq/reference/48kreference.htm).

## Open: Original 128K Pulse Rounding

At 3,546,900 Hz Derby rounds each 2,168-source-T-state pilot pulse to 2,197
machine T-states. That rounding accumulates even when every individual pulse
is within one T-state of its ideal width:

| Pilot | Current Derby sync start | Rounded total at the 128K clock | Early by |
| --- | ---: | ---: | ---: |
| 8,063 pulses | 17,714,411 T | 17,714,824 T | 413 T |
| 3,223 pulses | 7,080,931 T | 7,081,096 T | 165 T |

The exact tests characterize the current drift, not a target. No timing
changes were made. A cumulative conversion would need to be shared by playback,
seek/preview and restore, then tested against the existing tape library before
adoption. This measurement does not establish that the drift causes any specific
game failure. Physical EAR verification remains parked.
