# Adding expansion interfaces

Start with what the Spectrum program reads or writes. A second USB controller
that produces the same directions and fire button needs a host mapping, not a
second emulated Kempston interface. A joystick with a different address or bit
layout needs a core implementation even if the physical controller is unchanged.

## Exercise the existing interface

Given a running `SpectrumMachine machine`, supply logical input rather than
Windows button numbers:

```csharp
using Derby.Input;

var device = SpectrumJoystickInterface.Kempston;
machine.SetJoystickState(device, SpectrumJoystickState.Right | SpectrumJoystickState.Fire);
byte sample = machine.DebugReadPort(0xAB1F); // 0x11 with AMX off
machine.SetJoystickState(device, SpectrumJoystickState.None); // release, still assigned
```

Use the host's normal input synchronisation when delivering events. Set the
whole state each time, not just the changed bit. `ClearJoystick()` drops **all**
assignments, so don't call it to release one player. A neutral Kempston port
still answers with zero, even without an assigned controller.

## Trace a read

1. [JoystickInputs](../Derby.Core/Input/JoystickInputs.cs) holds live input per
   machine and masks unsupported bits. The public machine methods remain the
   entry points for the desktop hosts. There is no USB identity in the core.
2. [SpectrumMachine](../Derby.Core/SpectrumMachine.cs) routes both direct reads
   and timed Z80 reads through `TryReadExpansionInput`. Playback, +D, even
   keyboard/EAR ports and disk decoding are handled before this point.
   Mouse ports are checked first because AMX can claim the joystick address.
   Unclaimed reads continue to AY or the floating bus. The machine owns
   contention, sampling time, replay and diagnostic logging.
3. [KempstonJoystick](../Derby.Core/Input/KempstonJoystick.cs) accepts any high
   byte with low byte `1F`. Bits 0–4 are right, left, down, up and fire,
   active high. This describes Derby's existing decoding, not a rule for all
   joystick hardware. A handler returning **true with zero** has answered.
   Returning **false** passes the read to the next handler.

## Add another port-based joystick

The [Fuller joystick](../Derby.Core/Input/FullerJoystick.cs) is a worked
example. It implements the joystick, not the Audio Box sound chip.
Windows exposes Fuller in both Spectrum interface dropdowns. Existing profile
values and defaults are unchanged. To exercise it in a harness:

```csharp
machine.SetJoystickState(SpectrumJoystickInterface.Fuller,
    SpectrumJoystickState.Up | SpectrumJoystickState.Fire);
byte sample = machine.DebugReadPort(0x007F); // 0x7E
machine.SetJoystickState(SpectrumJoystickInterface.Fuller, SpectrumJoystickState.None);
// Still connected: reading 0x007F now returns 0xFF.
```

The [Spectrum peripherals reference](https://worldofspectrum.org/faq/reference/peripherals.htm)
gives the low byte as `7F` and the active-low layout as `F---RLDU`.
Derby leaves bits 4–6 high. Without a Fuller assignment the reader declines
the port rather than forcing an idle byte over the normal bus response.
AMX uses the same address for **writes** to its Y channel. A Fuller read must
not consume mouse motion or prevent a control write. The
[port tests](../Derby.Tests/SpectrumJoystickTests.cs) exercise both together.

For another joystick:

1. Establish the address mask, bit order, polarity, idle value and aliases from
   the interface specification or a hardware trace. Write expected bytes as
   literals in tests, not by calling the decoder being tested.
2. Append a distinct value to [SpectrumJoystickInterface](../Derby.Core/Input/SpectrumJoystick.cs).
   Preserve existing numeric values. The input array expects contiguous values
   starting at zero. Keep the existing direction flags; translate them into
   the device's wire format inside its reader.
3. Add an internal reader in `Derby.Core/Input` with the same signature as
   `KempstonJoystick.TryRead`. Reject unmatched addresses without side effects.
   Decide explicitly whether an unassigned device should answer. Don't assume
   that an idle electrical value means the interface is absent.
4. Register it once in `TryReadExpansionInput`. For a non-overlapping port the
   current chain is:

   ```csharp
   mouseInterfaces.TryRead(port, out value) ||
   KempstonJoystick.TryRead(port, joysticks, out value) ||
   FullerJoystick.TryRead(port, joysticks, out value);
   ```

   Order means first responder wins. For overlaps, verify actual hardware
   behaviour before choosing priority, mutually exclusive selection or combined
   signals. Do not add separate routes in the debugger and CPU.
5. Only expose a new choice once the core passes its tests. Check host selection,
   profile migration, simultaneous assignments, snapshot identifiers and Help.
   Keep saved device IDs, mappings and defaults stable. A different USB model
   alone should not require changes to machine port decoding.

## Add a keyboard-mapped interface

Use [KeyboardJoysticks.ReadRow](../Derby.Core/Input/KeyboardJoysticks.cs)
instead of claiming a joystick port. The machine selects rows from the high
address byte and ANDs the physical keyboard and joystick contributions for
each selected row. A zero bit means pressed. Return `0xFF` for rows the
interface does not affect. Leave row selection, scan counts and EAR in the machine.

| Interface | Left | Right | Down | Up | Fire |
| --- | --- | --- | --- | --- | --- |
| Sinclair 1–5 | 1 | 2 | 3 | 4 | 5 |
| Sinclair 6–0 | 6 | 7 | 8 | 9 | 0 |
| Cursor | 5 | 8 | 6 | 7 | 0 |

Row 3 (`F7FE`) reads **1 2 3 4 5** from bit 0 to bit 4. Row 4 (`EFFE`)
reads **0 9 8 7 6** in that order. For example, Cursor left and Sinclair
1–5 fire both clear bit 4 of row 3. Releasing either must leave 5 pressed
while the other is held. Compute the mask from live input on each scan;
do not write synthetic presses into the physical keyboard matrix.

For a new mapping, add its logical input as described above, extend the row
guard if needed and clear only the bits it drives. Test each affected row,
both rows together (`E7FE` for rows 3 and 4), an unrelated row, and release
with a physical key held. A keyboard mapping needs no port registration.

## Add a mouse with readable counters

[KempstonMouseState](../Derby.Core/Input/KempstonMouseState.cs) is an example
of a stateful device that does not need interrupts. The machine selects the
mouse type and routes movement through [UpdateMouse](../Derby.Core/SpectrumMachineKempstonMouse.cs).
Use relative movement, not desktop coordinates. For example, starting at reset:

```csharp
machine.SetMouseType(SpectrumMouseType.Kempston);
machine.UpdateMouse(-1, 2, SpectrumMouseButtons.Left);
// FBDF = FF, FFDF = 02, FADF = FD
machine.ReleaseMouseInput(); // FADF = FF; X and Y are unchanged
```

| Full port | Value read |
| --- | --- |
| `FBDF` | X counter, modulo 256 |
| `FFDF` | Y counter, modulo 256 |
| `FADF` | Active-low buttons: right on bit 0, left on bit 1. Middle is ignored. |

Unlike the joystick, the mouse checks all 16 address bits. It does not claim
any `xx1F` joystick port. Reads do not consume motion. Reset zeros the counters
and releases buttons without changing the selected type. Switching types
clears the old input; restoring a save must not perform that reset.

The register value is immutable: assign the result of `SetInput`, `ReleaseInput`
or `Reset` back to the owning field. [Quick States](../Derby.Core/SpectrumMachineQuickState.cs)
copy it by value, including buttons. [Persistent states](../Derby.Core/SpectrumMachinePersistentState.cs)
store the legacy enable flag and counters but release buttons on reload.
When adding registers, keep the old byte order, version new fields and test
older payloads. Do not serialise host pointer capture or USB device identity.

## Connect an interrupt-driven mouse

[MouseInterfaces](../Derby.Core/Input/MouseInterfaces.cs) routes movement,
buttons and port access to the selected mouse. [AMX](../Derby.Core/Input/AmxMouse.cs)
models two Z80 PIO channels. The machine still handles bus timing and checks
the disk interface before forwarding control writes. Selecting AMX connects
the CPU's interrupt request, acknowledge and return callbacks. Switching to
Off or Kempston disconnects all three. These callbacks currently have one
owner; do not overwrite them to add a second interrupt source.

AMX decodes the low byte regardless of the upper address lines:

| Low byte | Access | Meaning |
| --- | --- | --- |
| `1F` | Read | X direction, **instead of** Kempston joystick while AMX is selected |
| `3F` | Read | Y direction |
| `DF` | Read | Active-low left, middle and right buttons on bits 7, 6 and 5 |
| `5F`, `7F` | Write | X and Y channel control words and vectors respectively |

For example, with AMX selected, write `40` then `87` to port `5F` after
reset to set the X vector and enable interrupts. Supply a delta of -2 on X.
The first acknowledge returns `40` and sets bit 0 of port `1F` to 1.
Reading the port does not advance the pointer. The second step waits for
the interrupt return. Positive motion sets the direction bit to zero.
X has priority over Y; servicing a mouse interrupt must not lose a pending
ULA interrupt.

Use `Select` to change hardware, `Reset` for a machine reset and `Restore`
to reconnect a saved device **without resetting its channels**. Save vectors,
mode, pending control words, direction, queued displacement and in-service
flags. In-memory Quick States also keep held buttons; archived states release
them. Test a restore between acknowledge and RETI, not just before motion.
Releasing host capture drops queued movement and buttons without resetting
the programmed vectors.

## When a read handler is not enough

- Sinclair and Cursor pull keyboard lines low. Use the keyboard row path and
  combine contributions with physical keys; never release another source's key.
- A device with counters, writable registers or interrupts needs per-machine
  state. Follow [AMX](../Derby.Core/Input/AmxMouse.cs) for an example. Define reset,
  control writes, interrupt acknowledgement and restore semantics explicitly.
  The current helper only dispatches reads; it is not a general expansion bus.
- Live joystick input survives a core reset until the host changes it. It is
  not a historical recording of held controls. Preserve emulated device state
  separately in both Quick State paths and specify defaults for older archives.

## Verify the change

Run from the repository root:

```powershell
dotnet test Derby.Tests --filter "FullyQualifiedName~SpectrumJoystickTests|FullyQualifiedName~KempstonMouseTests|FullyQualifiedName~AmxMouseTests"
dotnet test Derby.Windows.Tests --filter "FullyQualifiedName~HostJoystickInputTests"
```

Use [joystick tests](../Derby.Tests/SpectrumJoystickTests.cs) for port aliases,
unclaimed addresses, host release, keyboard overlap, reset and restore. Exercise
both a direct read and a CPU executing `IN A,(C)`. Check recorded input takes
priority over live input. For stateful devices also test interrupted transfers,
old archives and reset with input pending. See the [mouse tests](../Derby.Tests/KempstonMouseTests.cs)
and [AMX interrupt tests](../Derby.Tests/AmxMouseTests.cs).
