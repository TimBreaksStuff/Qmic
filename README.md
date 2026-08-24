# Qmic

Keep the default audio input and output on the device *you* prefer — not whatever was plugged
in most recently.

Qmic is a menu bar app for macOS with a tray-app port for Windows. You give each direction
(input and output) an ordered priority list; the topmost device that is currently connected
becomes the default whenever devices come or go.

- **macOS** — Swift 6, SwiftUI `MenuBarExtra`, CoreAudio HAL. macOS 13+. No dependencies.
- **Windows** — C#/.NET 9, WinForms tray icon, WASAPI. See [windows/README.md](windows/README.md).

Design notes and the reasoning behind the behaviour live in [implement.md](implement.md).

p>


## Installp align="center">
  <img src="docs/menu.png" alt="The Qmic menu bar panel: one priority list per direction, with volume and gain sliders" width="480">
</p>

## Install (macOS)

No release binaries yet — build it yourself. Only the Command Line Tools are required; Xcode is
not.

```sh
git clone https://github.com/TimBreaksStuff/Qmic.git
cd Qmic
make install     # builds Qmic.app, copies it to /Applications and launches it
```

Other targets:

```sh
make bundle      # builds Qmic.app (ad-hoc signed) in the repo root
make run         # bundle + open
make clean       # remove .build and Qmic.app
```

`swift build -c release` alone produces a bare binary. It runs, but without the app bundle there
is no `LSUIElement` (so a Dock icon appears) and "Launch at login" cannot register.

The app is **ad-hoc signed, not notarized**. On first launch macOS may need a right-click →
*Open*, or an approval in *System Settings → Privacy & Security*.

## Install (Windows)

Needs the .NET 9 SDK. No NuGet packages — every API is called through direct COM interop.

```sh
dotnet build -c Release windows/Qmic.Windows
# bin/Release/net9.0-windows/win-x64/Qmic.exe
```

## Use

The menu shows one priority list per direction. Drag a device up or down to reorder — the
topmost connected device becomes the default. Click a device to switch to it right now.
Right-click a row for *Make Top Priority*, *Use Now*, and *Ignore This Device*.

Priorities are applied when a device appears or disappears (and once at launch), **not** when
the default device changes. That is deliberate: picking a different device in Control Center
sticks until the next connect or disconnect, so the app never fights you. *Apply Now*
re-asserts the priority order on demand — short of replugging something, it is the only way
back after a manual pick.

*Settings* has launch-at-login, the ignore list, and two timing knobs: the settle delay before
applying, and the re-check afterwards. Raise them if a Bluetooth device occasionally slips
through — macOS asserts its own choice a moment after a device connects, and these decide how
long Qmic waits it out.

## Debugging

```sh
.build/debug/Qmic --devices                                       # dump devices and the three defaults
/Applications/Qmic.app/Contents/MacOS/Qmic --login-item status    # enable | disable | status
QMIC_DEBUG=1 ./Qmic.app/Contents/MacOS/Qmic                       # log every enforcement decision
defaults read com.qmic.Qmic                                       # inspect persisted priority lists
```

There are no automated tests. `--devices` plus a `QMIC_DEBUG=1` run is the smoke check.

## Status

Phases 0–4 of the plan are implemented: the device layer, the enforcement loop, the priority
menu, volume/gain/mute, per-device ignore, launch at login and settings. Signing, notarization
and App Store distribution (phase 5, which needs full Xcode) are not.

The menu and settings follow the visual redesign. Reordering does **not** use `List`/`.onMove` —
that combination does not work inside a `MenuBarExtra`; see the note in
[implement.md](implement.md#drag-reordering-inside-a-menubarextra).

## Repo layout

```
Sources/Qmic/          the macOS app — one flat module
windows/Qmic.Windows/  the Windows port
Resources/Info.plist   bundle metadata, LSUIElement
docs/                  screenshots used by this README
Makefile               build, bundle, install
implement.md           design and reasoning
```

Qmic is a clone of SoundAnchor, rebuilt from scratch.
