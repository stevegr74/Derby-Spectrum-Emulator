# DERBY Web Player

The browser player runs the original 48K and 128K models with the same
emulation core as the desktop apps. It runs locally in the tab; selected games
are not sent to a server and are not kept when you close the tab.

[Open DERBY Web on GitHub Pages](https://stevegr74.github.io/Derby-Spectrum-Emulator/).
The hosted build is published from `gh-pages`; it does not update on every
merge to `master`.
The [0.1.0 desktop pre-release](DESKTOP_DOWNLOADS.md) did not update the
hosted Web player.

## Run Locally

From the repository root, with the .NET 10 SDK and Node.js:

```sh
dotnet workload restore Derby.Web/Derby.Web.csproj
dotnet publish Derby.Web -c Release
node Derby.Web/preview.mjs
```

Open [the local player](http://127.0.0.1:8767/) in a WebAssembly-capable
browser. Serve the published `wwwroot` directory over HTTP(S); opening
`index.html` directly is not supported. Use a static host that serves
`.wasm` as `application/wasm`. No backend is required.

## Controls

| Control | What it does |
| --- | --- |
| Model, Reset | Start a fresh 48K or 128K machine. Changing the model clears the current media. |
| Pause / Resume | Freeze or resume the whole emulator. Switching tabs also suspends execution while the tab is hidden. |
| Sound | Enable or mute beeper and AY audio. Sound starts off and must be enabled in the page. |
| Load file | Start a TAP or TZX tape using Derby's standard tape loader, or load an SNA, Z80, or SZX snapshot. |
| Insert tape | Mount a TAP or TZX without resetting the machine or playing it. Use this to change sides. |
| Play / Pause tape, Rewind | Control the inserted tape without resetting. Stop playback before rewinding. |

Select the display to send physical keyboard input to the Spectrum. Shift is
Caps Shift, Ctrl is Symbol Shift, Esc is Break, and Backspace is Delete.
Tab leaves the display so browser controls stay keyboard-accessible. Open
**On-screen keyboard** directly below the display. On phones and tablets
in landscape the open keyboard sits beside the display. Tap a shift key to
apply it to the next key, or hold an ordinary key to repeat.

## Limitations

| Area | Web player v1 |
| --- | --- |
| Models and disks | Original 48K and 128K only. No grey +2, +2A, +3, +3 DSK drive, or +D MGT drive. Use Windows for those models and read-only disk support. |
| Media | Local TAP, TZX, SNA, Z80, and SZX, up to 16 MiB per file. Snapshots are limited to supported 48K/128K state. No RZX replay. |
| Tape | Insert/change sides, play/pause, and rewind. No bookmarks, saved side pairing, or scrubbing and audio preview. |
| Input and display | Physical and on-screen keyboard; no USB gamepad mapping or emulated mouse. Digital display only. |
| Tools and storage | No debugger, Poke Manager, Quick States, or Game Library. Closing the tab discards the session. |

Web v1 was verified in Microsoft Edge. The keyboard layout was checked at
emulated phone and tablet sizes in portrait and landscape, not on physical
devices.

## Planned Touch Controller

Add one on-screen Kempston joystick and one Fire button for phones and
tablets. Direction and Fire can be held together with two fingers. The
controls should fit in portrait and landscape without covering the Spectrum
display. Keep the on-screen keyboard for menus and typing; desktop controls
stay unchanged. Games must offer Kempston input to use the touch joystick.

Before release, test diagonal movement, direction plus Fire, and releasing
all inputs when a touch is canceled or the tab loses focus. Check both
orientations on a phone and a tablet.

## Browser Smoke Test

With the published player running on port 8767, install the dev-only
Playwright dependency and its Chromium browser:

```sh
npm ci --prefix Derby.Web/tests
npx --prefix Derby.Web/tests playwright install chromium
npm --prefix Derby.Web/tests test
```

The test generates its own media and exercises BASIC input, tape controls,
snapshot execution, audio output, and touch input with the keyboard and
display visible together at phone and tablet sizes. Pass local media
paths after `--` to check additional files. Set `DERBY_BROWSER_CHANNEL` to
`msedge` to use an installed Edge browser instead, or `DERBY_WEB_URL` if
serving from another address.
