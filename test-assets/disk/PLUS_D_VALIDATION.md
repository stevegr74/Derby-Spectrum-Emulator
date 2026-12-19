# +D Read-Only Controller Validation

## WD1772 Comparison

The [WD1772 read and status description](https://reversing.pl/literatura/tekst_h/WD1772.pdf#page=7)
describes per-byte DRQ and Lost Data when the host misses a byte. The
independent [Hatari WD1772 implementation](https://hatari.frama.io/hatari/doxygen/fdc_8c.html)
uses 250 kbit/s for standard double-density data, or 32 microseconds per byte,
and 300 RPM (200 ms per revolution). This was a comparison with the published
reference implementation, not a run of Hatari or a capture from physical +D hardware.

- At the +D guest ports, Derby returned all 512 expected bytes from a synthetic
  MGT sector on cylinder 2, side 1. For timely polling, DRQ rose after 112
  T-states on stock 48K and 113 on original 128K, and cleared on each data
  read. The 48K value is exact; the 128K value truncates a fractional T-state
  per byte.
- The Type I index pulse repeats every 700,000 T-states on stock 48K,
  matching a nominal 200 ms revolution. Derby's synthetic pulse is 4 ms;
  Hatari's configured pulse is 3.71 ms. Neither value is a measurement
  of the drive attached to a +D. On original 128K, Derby uses 706,250
  T-states per index period rather than the nominal 709,380 because it
  derives the interval from the truncated byte period.
- Missing sectors return Record Not Found without DRQ. Write commands still
  report Write Protect and do not transfer data. The current read-only model
  reports missing sectors immediately and holds available data until read;
  rotational search, missed-byte overrun, and exact index timing are not
  validated. No controller changes were made.

## G+DOS Boot, Swap And Restore

Used the one-drive G+DOS 2a system disk and the companion blank disk from the
[public +D system disk downloads](https://spectrumforeveryone.com/features/plus-d-disk-system-with-fuse-or-a-gotek/).
Both are supplied as standard DSK containers. Convert them to MGT by copying
the sector payloads in ID order, interleaving the two sides by cylinder:

```powershell
./test-assets/disk/Convert-PlusDSystemDisk.ps1 -Source plusd_system_1_drive.dsk -Destination system.mgt
./test-assets/disk/Convert-PlusDSystemDisk.ps1 -Source blank.dsk -Destination blank.mgt
```

The converted system and blank images have SHA-256 hashes
`4A7ED6121093CFB3A9FA575E5671E40B5ED6C7E5A8B5DC4BCED64E2EC6304991` and
`87A3C8AE4A7FF742EEE2D12E797F3A10C3A34E7CF2309ED4A77D51552CAE2F8D`,
respectively. The images are not bundled.

1. Start stock 48K, insert the system image in +D drive 1, and enter `RUN`
   (press R for the keyword). The system reached the G+DOS 2a prompt.
   The same system image also booted from 128 BASIC on original 128K.
2. Enter `CAT 1`. On stock 48K use Extended Mode, then Symbol Shift+9
   for the keyword. On original 128K, dismiss each full-screen result with
   Enter before typing the next command in 128 BASIC. The system catalogue
   lists `+SYS 2a` and CONFIG files.
   Replace the disk without resetting and repeat `CAT 1`. The replacement
   catalogue contains only `+SYS 2a`. Each catalogue read 20,480 bytes
   through the data register; the two byte streams differed.
3. In the instrumented boot run, save after 41 reads at PC `05F4`. In
   both stock 48K and original 128K, in-session and fresh-process restores
   matched the uninterrupted run's next 28,119 data-register reads, final
   PC, and final screen. Automated tests also verify exact next-byte timing
   after a synthetic mid-read save and after replacing a disk.

Run the deterministic controller and restore tests without external media:

```sh
dotnet test Derby.Tests -c Release --filter FullyQualifiedName~PlusD
```

Physical +D timing remains open. Monkey Island and the +3 validation cases
were not revisited.
