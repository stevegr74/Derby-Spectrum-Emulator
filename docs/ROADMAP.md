# Planned Milestones

Milestones 39 and 40 are in progress; milestones 41 and 42 have not started.
Physical hardware verification is parked.
[Milestone 37](../README.md#roadmap) remains in progress.
Milestone 43 is in progress; milestone 44 has not started.
[Milestone 38](MILESTONE_HISTORY.md#completed-milestones)
closed the documentation audit. Milestones 7, 16, and 17 stay closed: they
delivered the audio, ULA timing, and beam-aware video baselines. The work below
extends the evidence for those implementations rather than reopening them.

Start with the ULA diagnostics. Set up the
tape waveform checks independently of arranging a real 128K capture; audio and
disk work need not wait if hardware access delays the EAR comparison.

## Milestone 39 - ULA, ASIC, and Raster Validation

- Extend the [existing 48K and original 128K baseline](../test-assets/ula/README.md)
  rather than replacing Timing Test 0.3 or Float48K/Float128K. Start with
  [Hikaru's +2A/+3 floating-bus test](https://github.com/redcode/ZXSpectrum/wiki/2A-3-Floating-Bus-Test).
  Check ordinary unused ports separately from ASIC-decoded ports. Check contention
  and interrupt phase by model, including the grey +2 where reference results exist.
- Run [HALT2INT, Border Time, and Screen Time](https://kliveide.net/en/under-the-hood/emulator-internals/spectrum-accuracy/)
  on the applicable models. Record early and late timing variants separately.
  Compare border writes, display fetches and per-line attributes, and timed 128K
  shadow-screen switches. Use a focused probe where a published test does not
  cover the behaviour.
- Done when the headless checks report the tested model and timing variant and
  compare guest result bytes or raw raster positions against the applicable
  reference. Keep filters, palette tuning, and host presentation out of the comparison.

## Milestone 40 - Tape Waveform and EAR Validation

- The [TAP/TZX waveform comparison](../test-assets/tape/README.md) separates
  reference-tool limitations from the original 128K pilot drift. Native playback
  now uses cumulative rounding within a signal run; stock 48K and accelerated
  pulse timing are unchanged. Seeking and Quick States preserve the rounding phase.
- Extend native TAP/TZX pulse comparisons against an independent
  [tzxplay WAV render](https://github.com/shred/tzxtools/blob/master/docs/tzxplay.md)
  for supported blocks. Check edge order and duration within WAV sample resolution;
  use exact T-state expectations for focused block tests.
- Once hardware verification resumes, extend the
  [128K EAR poller](../test-assets/ula/README.md#128k-ear-sync-probe):
  feed the same known edge schedule to Derby and an original 128K with traps off,
  and compare poll counts and, where captured, the first input read to see each
  edge. Record the board revision, interrupt phase, and contention case.
- Use an existing suitable hardware trace or ask a preservation group to run
  the probe. If no capture is available, record the waveform checks separately
  and leave hardware EAR timing unverified. Keep Ninja Warriors and Thrust II
  parked unless the diagnostics expose a reproducible discrepancy; no tape-specific fixes.

## Milestone 41 - AY and Beeper Validation

- Run identical timestamped AY register sequences through Derby and
  [Ayumi](https://github.com/true-grue/ayumi) to compare tone periods, noise, and
  envelope timing and retrigger. Record clock and initial state. Use the comparison
  to find differences, not as proof of real-hardware behaviour.
- Run repeatable probes for 48K beeper transitions and original 128K AY/beeper
  mixing. Compare timing and measured relative levels with hardware recordings
  where available. Keep hardware model and recording setup with the results and
  separate guest audio from host resampling or buffering.
- Done when the probe inputs and expected results can be rerun and any unmeasured
  analogue behaviour is explicitly identified.

## Milestone 42 - Read-Only Disk Controller Validation

- Adapt applicable read-only cases from the independent
  [CPC FDC tests](https://oldwiki.cpcwiki.eu/index.php/Emulator_evaluation_tools) to the
  +3's uPD765 interface. Check sector IDs and reads, missing sectors, no-media
  handling, and result/status bytes. Verify +3-specific port and drive behaviour
  separately; a CPC result only covers shared controller behaviour.
- Keep +D separate. Define independent read-only controller checks for G+DOS,
  MGT reads, and swaps using documented behaviour or hardware traces where
  available. Do not treat the +3 results as evidence for +D, add write support,
  or reopen parked Monkey Island gameplay handoffs as part of this milestone.
- Done when each supported read-only path has reproducible expected results and
  the remaining controller or hardware gaps are documented.

## Milestone 43 - Quick States for Read-Only Disk Machines

- Windows F10 supports +3 Quick States with an empty drive or a mounted
  read-only DSK. Slots preserve the controller state across restart, including
  pending reads. Restore checks the image contents before changing the machine
  and can locate an identical image at a new path. Independent controller
  validation remains in milestone 42.
- Add +D Quick States separately. Disk writes are out of scope.

## Milestone 44 - SZX Support for More Models

- Add import for grey +2 and +2A first, then +3, using snapshots with known
  paging, ROM selection and timing state.
- Verify against real snapshot files and keep rejecting timing variants and
  peripheral state that cannot yet be restored accurately.

## Evidence and Regression Tests

Record the diagnostic version, provenance, machine, ROM and timing variant, and
how to reproduce each result. Distinguish real-machine measurements, published
timing expectations, independent software comparisons, and internal regression
results. Link external assets rather than bundling them unless redistribution is
permitted. Preserve fast, deterministic checks in the shared core test suite;
keep capture-based runs in the validation runbook. If a difference warrants a
fix, add a model-appropriate regression before changing behaviour. Keep the
existing CPU-code-only ZEXDOC/ZEXALL gate.
