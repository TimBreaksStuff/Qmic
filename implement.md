# Qmic — macOS audio device priority manager

Clone of [SoundAnchor](https://apps.apple.com/de/app/soundanchor/id6741025554?mt=12): a menu bar app that
keeps the system default audio input/output on the device *you* prefer, instead of whatever macOS
last plugged in.

## The actual problem

macOS picks the default device by "most recently connected". Connect AirPods → the mic silently
becomes the AirPods' 16 kHz SCO mic, and your good USB mic is dropped. Same for output.

So the whole app is one loop:

1. Watch the CoreAudio device list for changes.
2. Compute the highest-priority device that is currently present, per direction (input/output).
3. If it isn't the system default, make it the default.

Everything else (volume slider, mic gain, aggregates, AirPlay) is garnish on top of that loop.

## Stack

| Choice | Why |
|---|---|
| Swift 6, SwiftUI `MenuBarExtra` | Menu bar app in ~20 lines, no `NSStatusItem` boilerplate. Costs macOS 13+ as the floor (SoundAnchor says 12). Accept it. |
| CoreAudio HAL (`AudioObjectGetPropertyData`) directly | No wrapper dependency. It's ~5 property calls total. |
| `UserDefaults` | Persisted state is one ordered array of device UID strings per direction. A database for that would be a joke. |
| `SMAppService.mainApp` | Launch at login, one line, macOS 13+. |
| SwiftPM, no Xcode project | Only Command Line Tools are installed on this machine. `swift build` + a hand-rolled `.app` bundle gets a runnable app today. **Xcode is required later** for signing, notarization and App Store submission. |

## Core mechanics (the parts that are actually hard)

**Identify devices by UID, not by `AudioDeviceID`.** `AudioDeviceID` is ephemeral — it changes when a
device reconnects, so a priority list keyed on it silently breaks after the first unplug.
`kAudioDevicePropertyDeviceUID` is stable. The priority list is a `[String]` of UIDs; names are only
for display, and are re-read live.

**Direction is derived, not declared.** A device is an output if
`kAudioDevicePropertyStreamConfiguration` on the output scope reports > 0 channels; likewise for
input. Bluetooth headsets appear in *both* lists, which is exactly the case that causes the mic
problem.

**Three defaults, not one.**
`kAudioHardwarePropertyDefaultOutputDevice`, `…DefaultInputDevice`, and `…DefaultSystemOutputDevice`
(alert sounds / UI beeps) are separate properties. Set system-output alongside output, or beeps come
out of the wrong speaker.

**Only enforce on device-list change — never on default-device change.** This is the one design
decision that decides whether the app is pleasant or infuriating. If you listen for
`kAudioHardwarePropertyDefaultOutputDevice` and snap it back whenever it differs from your
top-priority device, the user can never temporarily pick a different device from Control Center:
the app fights them, and a bad case fights macOS in a loop. Listen to
`kAudioHardwarePropertyDevices` (device appeared/disappeared) and enforce only then. A manual
override survives until the next connect/disconnect event.

**Debounce and re-apply.** Bluetooth connects fire several device-list events in a burst, and macOS
itself sets the default a moment *after* the device appears — so a single immediate write loses the
race. Coalesce events, act after a short delay, then verify once more.

```swift
// ponytail: 400 ms settle + one 1.5 s re-check. Real Bluetooth stacks vary by
// device and by Mac; expose both as tunable settings if a device slips through.
let settleDelay: Duration = .milliseconds(400)
let reverifyDelay: Duration = .milliseconds(1500)
```

Both values are calibration knobs, not constants to be inlined. AirPods Pro on an M1 and a cheap
USB-C dongle do not settle on the same timeline.

**Volume is not always on the master element.** `kAudioDevicePropertyVolumeScalar` on
`kAudioObjectPropertyElementMain` fails on plenty of devices; fall back to writing channels 1 and 2
individually. Mic gain is the same property on the input scope. Reading the *current* value needs the
same fallback, or the slider shows 0 on devices that work fine.

## Phases

Each phase ends with something runnable. Ship phase 2 and the app is already worth using.

### Phase 0 — skeleton (~1h)
SwiftPM executable, `MenuBarExtra` with a static menu, a `make bundle` step that assembles
`Qmic.app` (Info.plist with `LSUIElement = true` so no Dock icon) and ad-hoc-signs it.
*Check:* it launches, shows an icon, quits.

### Phase 1 — read the world (~2h)
`AudioDevices.swift`: enumerate devices → `[(id, uid, name, hasInput, hasOutput)]`, read the three
defaults, install the device-list listener.
*Check:* `swift run` prints the device list, and re-prints it when you plug something in.

### Phase 2 — the loop (~3h) ← the actual product
Ordered UID list per direction in `UserDefaults`. On a debounced device-list change, pick the first
present UID and set it default. Menu shows both lists with drag-to-reorder and a checkmark on the
active device.
*Check:* set the built-in mic above AirPods, connect AirPods, confirm output switches to AirPods and
input stays on the built-in mic.

#### Drag reordering inside a MenuBarExtra

`List` with `.onMove` is the obvious way to do this and it does not work here. Its reorder is an
AppKit drag session, and the non-activating `NSPanel` that `MenuBarExtra(.window)` puts the content
in never delivers one — the panel dismisses instead of tracking the drag. A row-level
`.onTapGesture` (click-to-switch) also wins the mouse-down before the List's recognizer starts.

So the rows are a plain `VStack` driven by a SwiftUI `DragGesture`, which never leaves SwiftUI.
Each time the pointer crosses one row height the move is committed and the drag offset is rebased,
so the dragged row keeps tracking the cursor. `minimumDistance: 3` leaves click-to-switch working.

Two consequences: the row height is a constant the drag maths measures in (so it cannot be left to
`List`'s per-release default), and without a `List` there is no scrolling — every device is shown
and the menu grows with the list.

### Phase 3 — controls (~2h)
Output volume slider, input gain slider, mute toggle, per-device "ignore" flag to hide clutter from
the menu and from priority resolution.

### Phase 4 — polish (~2h)
Launch at login, a settings window, and a first-run state that is not an empty menu — seed the
priority list with the devices currently present, in their current default order.

### Phase 5 — aggregates (optional, ~3h)
`AudioHardwareCreateAggregateDevice` with `kAudioAggregateDeviceSubDeviceListKey` for
two-headphones-at-once, drift compensation on the non-master subdevice. Genuinely fiddly, and it is
the feature fewest people use — don't build it before someone asks.

### Phase 6 — distribution (only if shipping)
Needs full Xcode: App Store sandbox entitlement, signing, notarization, screenshots. Localization
too — SoundAnchor ships 15 languages; strings extraction is cheap, translation is not.

## Deliberately skipped

- **AirPlay speakers.** They only appear as CoreAudio devices while selected, so priority ordering
  over them needs a different mechanism than the main loop. Add if it turns out to matter to you.
- **Per-app audio routing.** Different product, needs an audio driver.
- **Profiles / rules ("at work use X").** Speculative until you feel the pain.
- **Preference syncing, telemetry, updater.** No.
