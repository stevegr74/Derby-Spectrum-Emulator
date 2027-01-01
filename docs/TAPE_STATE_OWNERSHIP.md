# Tape State Ownership

This document records the current tape-state ownership boundaries and invariants.
Future structural changes must preserve these
invariants unless a compatibility fix explicitly changes one.

## Owners

| Component | Owns | Does not own |
| --- | --- | --- |
| `SpectrumMachine` | Machine-level coordination and aggregate Quick State capture/restore | Tape parsing, pulse decoding, mounted-media identity, or loader-strategy selection |
| `TapeTransportController` | Mounted-media identity, public transport state, mount/eject/manual-control transitions, completion, and transport Quick State | Pulse generation, automatic handoff policy, or loader continuation |
| `TapeActivityTracker` | EAR/keyboard read counters, loader-activity and handoff observations, automatic stop/resume safety policy, and their Quick State | Pulse generation, public transport state, or continuation policy |
| `MountedTape` | Block position, exact pulse/EAR cursor, pause and stop-marker state, ROM-trap stream position, header/data sequencing, and transport Quick State | Machine-wide reset policy or BASIC/machine-code continuation |
| `MountedLoadContinuationController` | Pending BASIC/USR continuation, workspace restoration, resume gates, and continuation Quick State | Physical tape position or the visible transport state |
| `TapeLoadPlanner` | Capability-gated selection of full fake load, safe-prefix loading, ROM bootstrap, hybrid bootstrap, or real-time mounting, with a stable reason code and readable explanation | Parsing, plan execution, transport state, or continuation state |
| `TapFileParser` and `TzxLoader` | Decoding the TAP and TZX file formats into shared `TapeBlock` sequences | Strategy selection, shared execution policy, or long-lived transport state |
| `TapeExecutionEngine` | Format-neutral execution of a selected load plan, including timing policy and construction of the remaining mounted tape | File-format parsing, strategy selection, or transport ownership after handoff |
| `TapLoader` | TAP entry points and coordination of planned tape execution | TZX parsing, BASIC interpretation, strategy selection, or long-lived transport ownership |
| `BasicBootstrapExecutor` | Spectrum BASIC bootstrap interpretation, ROM workspace preparation, and mounted BASIC/USR continuation evaluation | Tape format parsing, strategy selection, or transport ownership |
| `SpectrumRomWorkspace` | Named Spectrum ROM system-variable and workspace addresses shared by bootstrap paths | Runtime interpreter state or loader policy |
| Windows frontend | User commands and presentation of copied state | Mutation of tape internals or loader continuation state |

The background emulation loop owns mutable machine and tape state. UI code may
request operations through the runner and display copied state, but must not
retain mutable tape objects for direct cross-thread control.

## Invariants

1. `NoTape` means no tape is mounted for active playback. A fully fast-loaded
   image may still be retained in the deck and presented there as ended.
2. `Playing` means a tape is mounted and the public transport remains engaged.
   Pulse decoding may briefly hold an exact synchronization preamble internally;
   this does not publish a stop/resume transition or change the user's transport
   intent.
3. `Stopped` retains the mounted tape and its exact cursor. The stop may be
   manual, automatic, or caused by a tape stop marker.
4. `Ended` means playback completed. The machine detaches the tape from active
   playback but keeps it in the deck for rewind or seeking.
5. A stop marker pauses before the following block and remains distinguishable
   from an automatic loader handoff.
6. A manual stop resets automatic-handoff tracking and must not be automatically
   resumed.
7. Automatic resume is restricted to an automatic handoff followed by a
   recognised ROM tape-read state, or an internal protected-stream
   synchronization hold followed by sustained EAR-sensitive reads; it must not
   override a stop marker.
   Keyboard-wait evidence may span frames with no port reads, but any
   EAR-sensitive read cancels the pending automatic stop.
8. Mounting media replaces the previous tape, configures it for the current
   model clock, resets its cursor, and resets machine-level activity tracking.
   Insert Tape and Change Tape mount stopped before the machine can consume any pulses.
9. Physical tape ownership and loader continuation are separate. Loader policy
   decides when a continuation is created or cleared; a full machine reset
   clears both.
10. A same-session Quick State captures the deck media, exact tape cursor, public
    transport state, automatic-handoff counters, and loader continuation as one
    aggregate. Restore keeps completed media in the deck without reattaching it
    to active playback. After restarting DERBY, the persisted slot restores
    machine state, not the tape cursor, continuation, or RZX replay state.
11. Load strategy and continuation decisions are independent of media names and
    game hashes. A preloaded custom-loader handoff is accepted only when BASIC
    execution changed one unique loader wait loop in live RAM; unchanged or
    ambiguous byte patterns cannot redirect execution.
12. A recorded stop between BASIC stages still stops playback for manual
    resume. It does not prevent the planner from recognising that the next
    BASIC stage needs the native ROM loader.

## Public Transitions

| Event | Result |
| --- | --- |
| New machine or reset | Tape released, continuation cleared, `NoTape` |
| Mount tape | Existing media replaced, incoming tape reset, `Playing` unless the tape itself starts stopped |
| Insert or change tape | Running machine preserved, selected image mounted at the start, `Stopped` |
| Manual stop | Cursor preserved, automatic tracking reset, `Stopped` |
| Manual resume | Cursor preserved and resumed, `Playing` unless already complete |
| Rewind or seek to a section or bookmark | Cursor repositioned; tape stays stopped until Play |
| Stop marker | Cursor held before the next block, `Stopped` |
| Recognised loader handoff | May enter `Stopped` and cue the unread record. A record accepted by the native ROM's checksum return is not replayed; the last accepted record's silence runs to tape end |
| Recognised ROM tape read after automatic handoff | Playback may resume automatically |
| Protected synchronization preamble reached before its loader begins reading | Pulse cursor held internally until sustained EAR-sensitive reads; public state remains `Playing` |
| Playback completion | Active tape detached and retained in the deck, `Ended` |
| Eject | Tape released, `NoTape` |
| Quick State restore in the same session | Captured transport and continuation state restored |
| Persistent Quick State restore after restart | Machine state restored without reopening an active tape or RZX stream |

Scrub preview is host-only audio. Previewing does not move the live cursor or
feed EAR; committing a scrub uses the same stopped seek path as a section jump.

## Current Structure

1. Locked lifecycle and restoration invariants with focused and table-driven tests.
2. Isolated activity tracking and automatic handoff decisions in `TapeActivityTracker`, and media identity and lifecycle transitions in `TapeTransportController`.
3. Isolated strategy selection in `TapeLoadPlanner`, leaving plan execution and continuation as separate responsibilities.
4. Isolated TAP parsing, block timing, format-neutral plan execution, BASIC bootstrap execution, ROM workspace definitions, and mounted continuation without changing public loading contracts.
5. Added structured transport transitions plus stable load-plan reason codes, while preserving readable diagnostic explanations.
6. Split the tape regression suite by responsibility. The original acceptance
   pass included ZEXDOC and ZEXALL. Current CI only runs those suites for CPU
   changes under the [compliance gate](DEVELOPMENT.md#tests).

## Regression Guards

The automated suite uses synthetic tape blocks and BASIC programs rather than
copyrighted game media. It locks the transport and continuation behavior behind
focused checks for:

- automatic handoff stops only after three qualifying keyboard-wait frames;
- idle frames may separate positive evidence but cannot create it, while an
  EAR-sensitive read cancels accumulated evidence;
- keyboard loops that discard EAR with either `AND` or `OR` are recognized;
- during a gap between standard records, a menu must scan at least two
  keyboard rows repeatedly. During the next standard file's header pilot,
  one scan per row per frame is enough for an animated menu. Both checks
  require conditional tests of keyboard bits, with no other possible EAR
  reads. Neither applies during data or a data block's pilot;
- automatic ROM resume requires a genuine automatic handoff and preserves the
  exact pulse/EAR cursor;
- protected synchronization holds require a pure-tone/pulse-sequence/custom-data
  chain, do not trigger after EAR reads begin, and remain invisible to the
  public transport;
- manual stops, stop markers, completion, replacement, reset, and Quick State
  restoration remain distinct transitions;
- accelerated BASIC tokenization and execution preserve `INT`, division, and
  byte-extraction expressions used by protected loaders;
- mixed raw-stream structure permits hybrid loading only when the leading BASIC
  program independently passes the bootstrap executor's capability check;
- protected chained BASIC data that reads live ROM interpreter cursors is not
  byte-copy accelerated and remains available to the exact pulse/EAR path;
- 128K hybrid bootstrap keeps the ROM `BANK_M` mirror aligned with the active
  ROM-1 paging latch before paging-aware loaded code begins execution;
- on original 128K, a BASIC loader that returns from `RANDOMIZE USR VAL`
  to another `LOAD` starts in 48 BASIC with 128K paging still available.
  The returning routine can then use the 128 BASIC bank-switch workspace
  without breaking the return to the ROM;
- unsupported mixed BASIC that depends on native 128K workspace initialization
  starts through ROM 0 and the 128 Tape Loader instead of receiving fabricated
  ROM-1-only state;
- unsupported standard BASIC in 128K mode also starts through the native Tape
  Loader, with byte-copy ROM traps disabled by default so the ROM owns the
  complete multi-file load sequence and paging setup;
- optional instant loading enables existing ROM traps after native loader entry
  for eligible BASIC or CODE startup plans made up of standard, checksummed
  records. Live handoff plans, explicit stops, custom signal blocks and padded
  records retain their usual paths. This changes neither the loader plan nor
  waveform timing;
- mounted continuations classified as unrepresentable keep their safe leading
  BASIC preload but disable byte-copy traps for the remainder, leaving ROM call
  returns and loader state under exact pulse/EAR execution;
- application RAM is not classified as a ROM return path, and unchanged loader
  wait-loop lookalikes cannot redirect bootstrap execution;
- unsupported ROM acceleration, unsafe bootstrap control flow, and
  unrepresentable mounted continuation expose stable reason codes without
  requiring callers to parse diagnostic prose.

The separate verified-media matrix remains the end-to-end acceptance gate for
real loader behavior, including the distinct Target Renegade machine modes and
the New Zealand Story and Indiana Jones multiload resumes.
