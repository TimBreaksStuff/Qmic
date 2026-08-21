# CLAUDE.md

## How to work

1. **Don't guess.** If anything is unclear or ambiguous, ask before proceeding.
2. **Ask before you start.** Present your approach first. If you see a better design or improvement to the existing code, propose it and wait for approval. Never implement unrequested ideas silently.
3. **Plans.** Make plans extremely concise. Sacrifice grammar for concision. End every plan with a list of unresolved questions, if any.
4. **Verify before claiming done.** Run the build and tests, show the output. If you can't verify it, say so. Never declare a task complete on assumption.
5. **Stay in scope.** Fix only what was asked. No drive-by refactoring, no "while I was here" changes. Propose them separately instead.
6. **Be honest.** No silent fallbacks, no mock or placeholder data to make something look like it works, no swallowed errors. If something fails, stop and report it.
7. **Git discipline.** Small commits per completed slice. Ask before committing or pushing. Never force-push. Never rewrite history.
8. **Secrets never leave the machine.** No API keys, tokens, passwords, or credentials in source code, config files, logs, comments, commit messages, or anything tracked by git. Ever. Secrets live only in `.env` (git-ignored) or the environment. Reference them via environment variables. Before every commit, check the diff for leaked secrets. If `.gitignore` doesn't cover `.env` and similar files, fix that before writing any code. If a secret was ever committed, stop and tell me immediately; treat it as compromised.

## How to structure code

- **Standalone modules.** Build code in dedicated folders and files so a future agent can work on one module without reading the rest of the codebase. This is the key architectural principle of this project.
- **Module READMEs.** Every module folder gets a short README.md: purpose, public interface, how to test it. This file is the map; details live in the module READMEs.
- **Minimal.** No speculative abstraction, no unused configs, no dead code, no dependencies that aren't needed right now.
- **Slim.** Compress where possible. Keep the code as clean and lean as it can be while staying readable.
- **Self-maintenance.** When folder structure, commands, or conventions change, update this file and affected module READMEs in the same commit.

## Project facts

**What:** Qmic — a macOS menu bar app (and a Windows tray port under `windows/`) that keeps the
default audio input and output on the device you prefer, instead of whatever connected most
recently. Clone of SoundAnchor. Design and
reasoning live in `implement.md`; usage in `README.md`.

**Stack:** Swift 6, SwiftUI (`MenuBarExtra`), CoreAudio HAL directly, SwiftPM. macOS 13+. No
dependencies, and none wanted.

**Commands:**
```
build:  swift build -c release
bundle: make bundle          # assembles ad-hoc-signed Qmic.app
run:    make run             # bundle + open
dev:    make install         # copy to /Applications and relaunch
win:    dotnet build -c Release windows/Qmic.Windows   # the Windows port, .NET 9 SDK
test:   none yet             # `./Qmic.app/Contents/MacOS/Qmic --devices` is the smoke check
lint:   none
```

**Folder map:**
```
Sources/Qmic/AudioDevices.swift    CoreAudio HAL wrapper: enumerate, read/set defaults, volume
Sources/Qmic/AudioController.swift the enforcement loop and all UI-facing state
Sources/Qmic/Preferences.swift     UserDefaults: priority lists, ignore set, timing knobs
Sources/Qmic/MenuContent.swift     the menu bar panel
Sources/Qmic/SettingsView.swift    settings form   SettingsWindow.swift  hand-managed NSWindow
Sources/Qmic/QmicApp.swift         App/scene       main.swift  entry + --devices/--login-item
windows/Qmic.Windows/             the Windows port (C#/.NET 9, WinForms + WASAPI) — see windows/README.md
```
One flat module per platform — small enough that per-module folders and READMEs would be overhead.

**Off-limits:** `.build/`, `Qmic.app/`, `windows/**/bin/`, `windows/**/obj/`, `Package.resolved` (unless adding a dependency).

**Gotchas:**
- The repo path contains spaces (`05 - Qmic`). Quote every shell path in the Makefile.
- Devices are keyed by **UID**, never `AudioDeviceID` — the ID changes on reconnect.
- Enforcement runs **only** on device-list change, never on default-device change, so a manual
  pick in Control Center survives. Don't "fix" this into a default-device listener.
- Set `kAudioHardwarePropertyDefaultSystemOutputDevice` alongside output, or alert sounds stray.
- `List`/`.onMove` reordering does not work inside a `MenuBarExtra` panel — see `implement.md`.
  Rows are a `VStack` + `DragGesture`, and `rowHeight` is the unit the drag maths measures in.
- Volume is not always on the master element; fall back to per-channel reads and writes.
- No Xcode on this machine, only Command Line Tools. Ad-hoc signing only; no notarization.
