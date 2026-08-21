import AppKit
import SwiftUI

struct QmicApp: App {
    @StateObject private var prefs: Preferences
    @StateObject private var controller: AudioController

    init() {
        let prefs = Preferences()
        let controller = AudioController(prefs: prefs)
        _prefs = StateObject(wrappedValue: prefs)
        _controller = StateObject(wrappedValue: controller)
        // The menu bar window is only built when clicked, so the loop has to be
        // started here or it would not run until the user opened the menu.
        controller.start()
        // Needed when running the bare SwiftPM binary; the bundle sets LSUIElement.
        NSApplication.shared.setActivationPolicy(.accessory)
    }

    var body: some Scene {
        MenuBarExtra("Qmic", systemImage: "waveform") {
            MenuContent(controller: controller, prefs: prefs)
                .task { controller.refresh() }
        }
        .menuBarExtraStyle(.window)
    }
}
