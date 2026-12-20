# DERBY Desktop Downloads

[DERBY 0.1.0](https://github.com/stevegr74/Derby-Spectrum-Emulator/releases/tag/v0.1.0)
is the first public desktop pre-release. It is intended for people to try,
not a 1.0 release or a claim that the roadmap is complete. The desktop
archives bundle .NET 10, so no separate .NET installation is needed. Extract
the entire archive so the ROMs and other bundled files stay alongside the app.

| Platform | Download | Checksum |
| --- | --- | --- |
| Windows x64 | [Portable ZIP](https://github.com/stevegr74/Derby-Spectrum-Emulator/releases/download/v0.1.0/DERBY-0.1.0-windows-x64.zip) | [SHA-256](https://github.com/stevegr74/Derby-Spectrum-Emulator/releases/download/v0.1.0/DERBY-0.1.0-windows-x64.zip.sha256) |
| Linux x64 Preview | [Tarball](https://github.com/stevegr74/Derby-Spectrum-Emulator/releases/download/v0.1.0/DERBY-0.1.0-linux-x64-preview.tar.gz) | [SHA-256](https://github.com/stevegr74/Derby-Spectrum-Emulator/releases/download/v0.1.0/DERBY-0.1.0-linux-x64-preview.tar.gz.sha256) |

Both packages emulate the 48K, original 128K, grey +2, +2A, and +3. They
support tapes, snapshots, RZX recordings, read-only +3 DSK and +D MGT
drives, and eight Quick State slots. Quick States are unavailable on +3 or
while +D is attached. After a restart, a saved slot restores machine state
without reopening an active tape or replay stream.

## Windows x64

Extract the ZIP and open `Derby.exe`. Windows is the primary desktop
frontend and includes the Game Library, debugger, Poke Manager, and full
Tape Transport. The ZIP is portable and does not install anything. For controls,
press `F1` or see the [Windows User Guide on GitHub](https://github.com/stevegr74/Derby-Spectrum-Emulator/blob/master/docs/USER_GUIDE.md).
The guide also covers `.pok` import and per-cheat verification in current
source builds. Those additions are not in the 0.1.0 ZIP.

## Linux x64 Preview

The Linux preview includes named tape sections, stopped seeking, persistent
bookmarks, saved side pairing, and Quick States. The Game Library, debugger,
Poke Manager, joystick and mouse adapters, and tape audio preview are not
included. It needs an x64 Linux desktop with SDL2 and Zenity for file
pickers and dialogs. The package was tested on Debian 12 with X11:

```sh
sudo apt install libsdl2-2.0-0 zenity
tar -xzf DERBY-0.1.0-linux-x64-preview.tar.gz
cd DERBY-0.1.0-linux-x64-preview
./Derby.Linux
```

Use the directory name matching the version you downloaded. See the
[Linux desktop guide on GitHub](https://github.com/stevegr74/Derby-Spectrum-Emulator/blob/master/docs/LINUX_DESKTOP.md)
for controls and current limitations. No ARM64 or musl package is provided.

## Files And Checksums

The downloads do not include games or user data. Keep the included notices
with the package. Each archive has a matching `.sha256` file; compare it
with `Get-FileHash <archive> -Algorithm SHA256` on Windows or run
`sha256sum -c <archive>.sha256` on Linux. `BUILD.json` records the exact
source commit, package version, and bundled .NET version. The
[Web player](https://stevegr74.github.io/Derby-Spectrum-Emulator/) is separate
and is not included in these archives.
