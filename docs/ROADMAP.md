# Planned Milestones

Milestone 38 is in progress. Milestones 39 to 42 have not started. [Milestone 37](../README.md#roadmap)
remains in progress. Milestones 7, 16, and 17 stay closed: they delivered the
audio, ULA timing, and beam-aware video baselines. The work below extends the
evidence for those implementations rather than reopening them.

Start with the documentation corrections, then the ULA diagnostics. Set up the
tape waveform checks independently of arranging a real 128K capture; audio and
disk work need not wait if hardware access delays the EAR comparison.

## Milestone 38 - Documentation Corrections

- Correct [Tape State Ownership](TAPE_STATE_OWNERSHIP.md) and clarify the
  [User Guide](USER_GUIDE.md): distinguish same-session tape continuation from
  restart recovery, which restores machine state without reopening an active
  tape or RZX stream. Label the former universal compliance gates as historical;
  ZEXDOC/ZEXALL now run only when CPU code changes.
- Name the covered models and checks in the [Milestone History](MILESTONE_HISTORY.md)
  and link to the evidence. Do not equate the implemented timing model with
  measured accuracy across all five desktop profiles.
- Clarify which features are in the 0.1.0 Linux preview and which are in current
  source, including Game Library. Keep the release checkpoint historical. In the
  [Web guide](WEB_PLAYER.md), point to Windows and Linux for read-only disks;
  include the browser player in the [security policy](../SECURITY.md) scope.
- Update the [Developer Guide](DEVELOPMENT.md) tree for CI, workflow scripts, and
  release automation. Rename the User Guide chapter covering both media types to
  **Tapes and Disks** and update its contents links.
- Done when the corrected claims agree with code and release scope, and changed
  links and anchors resolve. No application behaviour changes.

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

- Compare native TAP/TZX pulse rendering against an independent
  [tzxplay WAV render](https://github.com/shred/tzxtools/blob/master/docs/tzxplay.md)
  for supported blocks. Check edge order and duration within WAV sample resolution;
  use exact T-state expectations for focused block tests.
- Extend the [128K EAR poller](../test-assets/ula/README.md#128k-ear-sync-probe):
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

## Evidence and Regression Tests

Record the diagnostic version, provenance, machine, ROM and timing variant, and
how to reproduce each result. Distinguish real-machine measurements, published
timing expectations, independent software comparisons, and internal regression
results. Link external assets rather than bundling them unless redistribution is
permitted. Preserve fast, deterministic checks in the shared core test suite;
keep capture-based runs in the validation runbook. If a difference warrants a
fix, add a model-appropriate regression before changing behaviour. Keep the
existing CPU-code-only ZEXDOC/ZEXALL gate.
