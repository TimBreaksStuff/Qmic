# Qmic for Windows

The Windows port of Qmic: a tray app that keeps the default audio input and output on the
device *you* prefer, instead of whatever connected most recently. Same model as the macOS
app — one ordered priority list per direction, applied when devices appear or disappear.

## Build

Needs the .NET 9 SDK. No NuGet packages; every API is called through direct COM interop.

```sh
dotnet build -c Release Qmic.Windows      # bin/Release/net9.0-windows/win-x64/Qmic.exe
dotnet publish -c Release Qmic.Windows    # same, plus the runtime dependency files
```

## Use

Left-click the tray icon for the panel: one priority list per direction, drag a device up or
down to reorder, click a device to switch to it right now, right-click a row for *Make Top
Priority*, *Use Now*, and *Ignore This Device*. The footer has *Apply Now*, *Settings* and
*Quit*; the icon's right-click menu has the same three.

Priorities are applied when a device appears or disappears (and once at launch), **not** when
the default device changes — picking a different device in the volume flyout sticks until the
next connect or disconnect. *Apply Now* re-asserts the order on demand.

Settings has launch-at-login, the ignore list, and the settle/re-check delays.

## How it maps to the macOS app

| macOS | Windows |
|---|---|
| CoreAudio HAL, `AudioDeviceID` + device UID | WASAPI `IMMDeviceEnumerator`, endpoint id string |
| `kAudioHardwarePropertyDefault*Device` writes | `IPolicyConfig::SetDefaultEndpoint` |
| output + system output defaults | Console, Multimedia **and** Communications roles |
| device-list property listener | `IMMNotificationClient` |
| `AudioObjectPropertyVolumeScalar` | `IAudioEndpointVolume` master scalar |
| `UserDefaults` | `%APPDATA%\Qmic\settings.json` |
| `SMAppService` login item | `HKCU\...\CurrentVersion\Run` value |
| SwiftUI `MenuBarExtra` | WinForms `NotifyIcon` + a borderless panel |

Two differences worth knowing:

- Windows exposes render and capture as separate endpoints, so a headset that is one device on
  macOS is two ids here, one per priority list.
- Setting a default writes all three roles, so system sounds and calls follow the same device.
  Windows lets those diverge; Qmic deliberately does not.

## Files

```
Program.cs             entry point, --devices / --login-item, single-instance guard
AudioController.cs     the enforcement loop and all UI-facing state
Preferences.cs         the JSON settings file
LoginItem.cs           the Run-key registration
Audio/Wasapi.cs        COM interface declarations (IMMDevice*, IAudioEndpointVolume, IPolicyConfig)
Audio/AudioDevices.cs  enumerate, read/set defaults, volume, mute, change notifications
UI/TrayApp.cs          tray icon, generated at runtime, and the app lifetime
UI/MenuPanel.cs        the panel
UI/DeviceListControl.cs owner-drawn priority list with drag reordering
UI/SettingsForm.cs     settings window
UI/Widgets.cs          flat button, flat slider
UI/Theme.cs            colours, fonts, glyphs
```

## Test

```sh
bin/Release/net9.0-windows/win-x64/Qmic.exe --devices              # dump endpoints and both defaults
bin/Release/net9.0-windows/win-x64/Qmic.exe --login-item status    # enable | disable | status
set QMIC_DEBUG=1 && Qmic.exe                                       # log every enforcement decision
type %APPDATA%\Qmic\settings.json                                  # inspect persisted priority lists
```

There are no automated tests. `--devices` plus a `QMIC_DEBUG=1` run is the smoke check: the log
shows the target and current default per direction on launch, after the settle delay, and after
the re-check.

## Gotchas

- `IPolicyConfig` is undocumented. The vtable order in `Wasapi.cs` matters: every method above
  `SetDefaultEndpoint` has to stay declared even though none of them is called.
- `PropVariant` must stay 24 bytes on x64 — a shorter struct lets `IPropertyStore::GetValue`
  write past it.
- Devices are keyed by endpoint id, never by index — the index changes on reconnect.
- `IMMNotificationClient` callbacks arrive on WASAPI threads; `Hal.Watch` posts them back to the
  UI `SynchronizationContext`.
