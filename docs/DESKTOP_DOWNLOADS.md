# DERBY Desktop Downloads

DERBY emulates the ZX Spectrum 48K, original 128K, grey +2, +2A, and +3.
The desktop archives bundle the .NET runtime; you do not need the .NET SDK
or a separate .NET installation. Extract the entire archive before running
the emulator so its ROMs and other bundled files stay alongside it.

## Windows x64

Extract the ZIP and open `Derby.exe`. Windows is the primary desktop
frontend. The ZIP is portable and does not install anything. For controls,
press `F1` or see the [Windows User Guide on GitHub](https://github.com/stevegr74/Derby-Spectrum-Emulator/blob/master/docs/USER_GUIDE.md).

## Linux x64 Preview

The Linux preview is not at feature parity with Windows. It needs an x64 Linux
desktop with SDL2 and Zenity (for file pickers and dialogs). On Debian 12:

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
source commit, package version, and bundled .NET version.
