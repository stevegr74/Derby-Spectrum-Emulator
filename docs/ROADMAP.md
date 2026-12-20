# Planned Milestones

Milestones 39, 40, 41, and 42 are in progress.
Physical hardware verification remains open and is parked.
[Milestone 37](../README.md#roadmap) remains in progress.
[Milestone 43](MILESTONE_HISTORY.md#milestone-43---quick-states-for-read-only-disk-machines)
and [milestone 44](MILESTONE_HISTORY.md#milestone-44---szx-support-for-more-models)
are complete.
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
- The [multi-block TZX comparison](../test-assets/tape/README.md#multi-block-boundaries-and-resume)
  matches tzxplay through two timed pauses on stock 48K and original 128K.
  Exact T-state tests also cover manual pause/resume and stop-marker resume.
- The [consecutive turbo-record checks](../test-assets/tape/README.md#consecutive-turbo-records)
  cover sync, payload boundaries, and both timed resumes in 48K and original
  128K. The reference comparison separates tzxplay's doubled turbo pilot
  count from the waveform timing checks. No playback change was required.
  Extend coverage to other waveform blocks where the reference supports them.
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

- The [AY reference trace](../test-assets/audio/README.md) compares identical
  writes against Ayumi. The noise divider and envelope hold now follow the
  manufacturer manual and die-derived circuit, with output regressions.
  Tone and envelope phase differences on live writes remain open.
- The [audio TAPs](../test-assets/audio/README.md#hardware-taps) run in Derby
  and cover stock 48K beeper transitions, original 128K mixing, and both
  live AY writes. Compare timing and relative levels with matched hardware
  captures when available, separately from host resampling or buffering.
- Done when the probe inputs and expected results can be rerun and any unmeasured
  analogue behaviour is explicitly identified.

## Milestone 42 - Read-Only Disk Controller Validation

- The first [+3 controller comparison](../test-assets/disk/README.md)
  covers IDs, sector data, no-data results, and command/result phases.
  Published status definitions and the original +3DOS ROM support retaining
  end-of-track and missing-mark handling. Exact disputed result bytes still
  need a raw +3 capture before changing controller behaviour.
- Adapt applicable read-only cases from the independent
  [CPC FDC tests](https://oldwiki.cpcwiki.eu/index.php/Emulator_evaluation_tools) to the
  +3's uPD765 interface. Check sector IDs and reads, missing sectors, no-media
  handling, and result/status bytes. Verify +3-specific port and drive behaviour
  separately; a CPC result only covers shared controller behaviour.
- The separate [+D comparison](../test-assets/disk/PLUS_D_VALIDATION.md)
  covers WD1772 byte cadence, MGT reads, G+DOS boot, live swaps, and Quick
  State continuation. Rotational search, missed-byte overrun, and drive
  index timing still need physical +D evidence. No disk writes or parked
  Monkey Island handoffs are in scope.
- Done when each supported read-only path has reproducible expected results and
  the remaining controller or hardware gaps are documented.

## Milestone 45 - Poke Manager Import and Verification

Windows first, with shared parsing and storage so Linux can reuse them later.
Keep the existing Poke Manager menu entry and shortcuts unchanged.

1. Add **Import .POK...** to the Library tab. Suggest the loaded game or a
   filename match, but let the user confirm the destination or create a game
   entry. Preview each cheat and its writes, show duplicates and conflicts,
   and explain malformed or unsupported entries before saving. Importing
   never writes to Spectrum memory or deletes the source file.
2. Preserve grouped writes and mapped or banked addresses. For cheats that
   require a value, ask for a byte when applying and include the chosen
   value in the existing write preview. Keep imported cheats unverified.
   Save them in a per-user library merged with the bundled catalogue, without
   editing the installed `pokes.json` or retaining source paths.
3. After applying a cheat and confirming its effect in gameplay, let the
   user mark that individual cheat **Verified** or clear the mark. Scope
   verification to the exact media checksum, Spectrum model, and cheat
   definition, including the value tested for a parameterized cheat. A
   filename suggestion is not verification. Another release, model, or
   changed write does not inherit the mark. Verification never auto-applies
   a cheat.
4. Test fixed, banked, grouped, and parameterized imports; duplicate and
   malformed files; cancellation; apply and restore; and persistence after
   restart. Check that verification does not carry over to another release.
   Verify the import and review flow in Windows and update Help and the User
   Guide.

## Evidence and Regression Tests

Record the diagnostic version, provenance, machine, ROM and timing variant, and
how to reproduce each result. Distinguish real-machine measurements, published
timing expectations, independent software comparisons, and internal regression
results. Link external assets rather than bundling them unless redistribution is
permitted. Preserve fast, deterministic checks in the shared core test suite;
keep capture-based runs in the validation runbook. If a difference warrants a
fix, add a model-appropriate regression before changing behaviour. Keep the
existing CPU-code-only ZEXDOC/ZEXALL gate.
