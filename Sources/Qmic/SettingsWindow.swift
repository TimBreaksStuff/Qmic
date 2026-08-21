import AppKit
import SwiftUI

/// A hand-managed window instead of SwiftUI's `Settings` scene: `SettingsLink`
/// does nothing from a `MenuBarExtra` in an accessory-policy app, and a plain
/// `Window` scene opens itself at launch. This does exactly what it is told.
@MainActor
final class SettingsWindow {
    static let shared = SettingsWindow()

    private var window: NSWindow?

    func show(controller: AudioController, prefs: Preferences) {
        if window == nil {
            let hosting = NSHostingController(rootView: SettingsView(controller: controller, prefs: prefs))
            let window = NSWindow(contentViewController: hosting)
            window.title = "Qmic Settings"
            window.styleMask = [.titled, .closable]
            window.isReleasedWhenClosed = false
            window.center()
            window.setFrameAutosaveName("QmicSettings")
            self.window = window
        }
        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
        window?.orderFrontRegardless()
        Log.debug("settings window visible: \(window?.isVisible ?? false)")
    }
}
