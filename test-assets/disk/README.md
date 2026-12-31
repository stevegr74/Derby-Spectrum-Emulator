# +3 Read-Only Controller Validation

## Evidence

The Derby regression tests use the guest-visible motor, status, and data ports
on the +3 profile. The disk is generated in the test: physical cylinder 0,
head 0 has two 512-byte sectors in the order `C3`, `C1`; head 1 is blank.
The payloads are deterministic and sector `C2` is deliberately absent.

The separate C runner drives the
[chips uPD765 implementation at aba4878](https://github.com/floooh/chips/blob/aba48780f2362d0909cefcd821d96cd263ddf33d/chips/upd765.h)
with matching media callbacks and command bytes. It compares the shared
controller protocol, not CPC or +3 wiring, physical rotation, or timing.
The [NEC data sheet](https://www.bitsavers.org/components/nec/_dataSheets/uPD765_Data_Sheet_Dec78.pdf)
defines the phases and status fields. These are software reference results,
not measurements from a physical Spectrum +3.

| Case | Independent result | Derby result |
| --- | --- | --- |
| Read ID with recorded IDs C3 and C1 | `00 00 00 00 00 C3 02`, then `00 00 00 00 00 C1 02` | Matches |
| Read Data for C3 | 512 bytes, FNV-1a `B9455DC5`; result `00 00 00 00 00 C3 02` | All 512 bytes match; result `40 80 00 00 00 C3 02` |
| Read Data for missing C2 | No data; `40 04 00 00 00 C2 02` | Matches |
| Read Data with wrong C | No data; `40 04 00 01 00 C3 02` | Matches this reference; the NEC defines a separate Wrong Cylinder flag, so the match isn't hardware validation |
| Read ID on blank head 1 | `04 04 00 00 00 00 00` | `44 01 00 00 01 00 00` |
| Read Data with drive not ready | `48 00 00 00 00 C3 02` | `48 04 00 00 00 C3 02` |

The tested Main Status Register phases agree: idle `80`, command input
`90`, data transfer `F0`, and result `D0` until the seventh byte.
The tests also exercise a missing ID **after** a successful sector, motor
off, no disk, and selecting an unavailable drive. These are Derby
regressions rather than independent hardware measurements.

## Published Hardware Evidence And +3DOS Cross-Check

No published seven-byte trace from a physical +3 was found for these exact
commands and media conditions. The evidence below distinguishes documented
controller behaviour and original ROM behaviour from measurements.

- **End of track:** The [CPC wiring and status notes](https://cpcwiki.eu/index.php/FDC#Unconnected_Pins)
  describe `ST0` bit 6 and `ST1` bit 7 being set when software cannot assert
  Terminal Count. The stock
  [+3DOS ROM 4.0 result decoder at `$204A`](https://github.com/ZXSpectrumVault/rom-disassemblies/blob/3b60215d44b31ea3f438a196ff05a061fa344031/Spectrum%20128K%20%2B3/Spectrum%2B3_V4-0_ROM2.asm)
  explicitly accepts `ST1=80` as success after rejecting Not Ready. This
  supports keeping Derby's `40 80`; the simple C reference ends at a media
  callback and does not model that terminal condition. The exact returned
  CHRN at end of track has not been independently measured on a +3.
- **Blank head:** The [NEC uPD765A/B status definitions](https://hxc2001.com/download/datasheet/floppy/thirdparty/FDC/NEC/UPD765_Datasheet_OCRed.pdf#page=10)
  document Missing Address Mark after two index pulses without an ID mark.
  Derby's `44 01` reaches +3DOS error 5. The simple reference's `04 04`
  is treated as success because `ST0` matches the selected head and unit.
  Keep Derby's missing-mark handling. A present blank surface is not the
  same hardware condition as selecting a nonexistent head on a single-sided
  drive; exact error bits and CHRN remain unverified for those separate cases.
- **Not Ready:** NEC documents `ST0` bit 3 for this condition, and the
  [+3 owner's manual](https://worldofspectrum.org/ZXSpectrum128%2B3Manual/chapter5.html)
  describes the not-ready result reported to the user when no disk is
  inserted. Neither establishes the accompanying raw `ST1` byte on a +3.
  The original ROM checks `ST0` first: Derby's `48 04` and the reference's
  `48 00` both produce DOS error 0. Keep the current byte until an applicable
  raw hardware trace distinguishes them.

The regression suite runs the bundled ROM's result decoder on both sets of
bytes. This checks the visible DOS outcome, not what a physical FDC emits.
To resolve remaining differences, record `ST0 ST1 ST2 C H R N` from a physical
+3 after a read ending at EOT, Read ID on a rotating blank surface, and Read
Data with the drive not ready. Keep no disk, motor off, and nonexistent head
or unit separate in the capture. Wrong Cylinder remains open separately.
No controller behaviour changed for those cases. +D and the parked handoffs
were left alone.

## Extended DSK weak sectors

The +3 cycles through recorded samples of a data CRC error sector. Quick
States preserve the current transfer and the next sample. A CRC error
by itself does not imply that successive reads should differ.

Some earlier Speedlock +3 dumps contain only one sample. On a nine-sector
boot track with the Speedlock +3 disk signature and a single 512-byte
sector 2 marked with a data CRC error in both status bytes, Derby varies
one bit on alternate reads. This models the loader's observable difference,
not the original pattern of unstable bits. The disk bytes and CRC status
stay intact. Images with multiple recorded samples use those bytes instead.

## Legacy Extended DSK Oversized Sectors

The [original Extended DSK specification](https://oldwiki.cpcwiki.eu/index.php/Format%3ADSK_disk_image_file_format)
stores 6,144 bytes for an 8,192-byte (`N=6`) sector. For a single-sector MFM
track with a recorded data CRC error, Derby reconstructs a canonical
[MFM](https://www.cpcwiki.eu/index.php/IBM_System_34_double_density_format)
revolution from the stored data and ID. The read continues through the CRC,
gaps and address marks, then wraps into the payload. The original gap and
bad CRC bytes are not recoverable from the image; the reconstruction does
not claim physical byte or timing verification. Other short sectors are
not treated as this layout.

The unmodified Golden Axe Disk 1 issues
`4C 00 01 00 C1 06 C1 2A FF` (Read Deleted Data). Derby and an independent
software trace agree on all 8,192 returned bytes and the result
`40 20 20 01 00 C1 06`. The data error remains visible; the command no longer
reports a missing sector without transferring data. Generated fixtures
check both data marks, the wrap and result phases, and Quick State restore
partway through the wrapped read.

## Drive Selection and Read Track

On the +3, units 0 and 2 select the internal drive. Units 1 and 3 select
the external drive, which is not mounted in Derby. The controller still
reports the requested unit in ST0. For Read Data, EOT is an ID to match:
a request starting at C3 with EOT C1 reads C3 before reporting missing C4.
Read Track instead begins at index and counts physical sectors. On the
two-sector fixture, a count of two transfers C3 then C1, even though the
second ID does not match the expected C4.

For a software comparison, boot the same Batman: The Movie disk in Derby
and Fuse 1.10.1 with matching +3 ROMs. The first custom Read Data command
selects unit 2 and transfers 4,096 bytes. The loader then reads deleted
sectors starting above EOT. After seeking physical cylinder 20, the first
Read Track command (`42 00 08 00 01 02 09 2A FF`) transfers 4,608 bytes
and returns `00 00 00 08 00 0A 02` in both emulators. This checks the
transfer size and result bytes, not rotational timing or physical hardware.

## Reproduce

Run Derby's port-level vectors:

```sh
dotnet test Derby.Tests -c Release --filter FullyQualifiedName~Plus3ControllerReferenceTests --logger "console;verbosity=detailed"
```

For the independent run, download the pinned header above into a scratch
directory and compile the runner. No external code is vendored or needed
by the normal test suite.

```sh
cc -std=c99 -I /path/to/header test-assets/disk/plus3-reference.c -o /tmp/plus3-reference
/tmp/plus3-reference
```

The recorded run used the same C source compiled to WebAssembly with
Emscripten and run under Node on Windows.
