# Qmic

A macOS menu bar app that keeps the default audio input and output on the device *you*
prefer, instead of whatever was plugged in most recently.

See [implement.md](implement.md) for the design and the reasoning behind it.

## Build

Only the Command Line Tools are needed.

```sh
make bundle     # builds Qmic.app (ad-hoc signed) in the repo root
make run        # bundle + open
make install    # copy to /Applications and launch
```

There is a Windows port in [windows/](windows/README.md) — C#/.NET 9, same behaviour.

`swift build` alone produces a bare binary; it works, but without the bundle there is no
`LSUIElement` (so a Dock icon appears) and "Launch at login" cannot register.

## Use

The menu shows one priority list per direction. Drag a device up or down to reorder — the topmost
device that is currently connected becomes the default. Click a device to switch to it right now.
Right-click for *Make Top Priority*, *Use Now*, and *Ignore This Device*.

Priorities are applied when a device appears or disappears (and once at launch), **not** when the
default device changes. That is deliberate: picking a different device in Control Center sticks
until the next connect or disconnect, so the app never fights you. *Apply Now* re-asserts the
priority order on demand, which is the only way back after a manual pick short of replugging
something.

Settings (the *Settings* button in the menu) has launch-at-login, the ignore list, and the two timing
knobs — the settle delay before applying, and the re-check afterwards. Raise them if a Bluetooth
device occasionally slips through; macOS asserts its own choice a moment after a device connects,
and these decide how long Qmic waits it out.

## Debugging

```sh
.build/debug/Qmic --devices                          # dump devices and the three defaults
/Applications/Qmic.app/Contents/MacOS/Qmic --login-item status   # enable | disable | status
QMIC_DEBUG=1 ./Qmic.app/Contents/MacOS/Qmic          # log every enforcement decision
defaults read com.qmic.Qmic                          # inspect persisted priority lists
```

## Status

Phases 0–4 of the plan are implemented: the device layer, the enforcement loop, the priority
menu, volume/gain/mute, per-device ignore, launch at login and settings. Signing, notarization and
App Store distribution (phase 5, needs full Xcode) are not — it is ad-hoc signed, which is fine for
running it yourself.

The menu and settings follow the visual redesign. Reordering does **not** use `List`/`.onMove`:
see the note in [implement.md](implement.md#drag-reordering-inside-a-menubarextra).
