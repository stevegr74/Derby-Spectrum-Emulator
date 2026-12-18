# SZX Desktop Fixtures

`SzxDesktopFixture.cs` generates small deterministic programs inside full
128K snapshots. The core, Windows, and Linux tests use the same fixture to
check model selection, paging and continued Z80 execution. No games or ROM
images are stored here.

The fixture uses the [zx-state header](https://www.spectaculator.com/docs/zx-state/header.html)
and [SPCR paging fields](https://www.spectaculator.com/docs/zx-state/specregs.html).
The optional [+3 drive block](https://www.spectaculator.com/docs/zx-state/plus3disk.html)
describes an empty, single-drive configuration; mounted disk blocks are
tested as unsupported.

Run the Linux model-selection tests without an SDL display or audio device:

```sh
dotnet run --project Derby.Linux.Smoke -c Release -- --szx-headless
```

The normal Linux smoke run uses SDL drop events for grey +2 and +2A and the
F9 snapshot picker for +3. On Windows and Linux, the disk checks verify that
a rejected SZX leaves a live +3 disk mounted and that a successful import
starts the replacement machine with an empty drive.
