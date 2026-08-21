import ServiceManagement
import SwiftUI

struct SettingsView: View {
    @ObservedObject var controller: AudioController
    @ObservedObject var prefs: Preferences
    @State private var loginError: String?

    var body: some View {
        Form {
            Section {
                Toggle("Launch at login", isOn: Binding(get: { launchAtLogin },
                                                        set: { setLaunchAtLogin($0) }))
                if let loginError {
                    Text(loginError).font(.caption).foregroundStyle(.red)
                }
            } header: {
                header("General")
            }

            Section {
                // Bluetooth stacks settle at different speeds; these are the knobs
                // to turn when a device slips through.
                LabeledContent("Settle delay") {
                    Stepper("\(String(prefs.settleDelayMs)) ms",
                            value: $prefs.settleDelayMs, in: 100...3000, step: 50)
                }
                LabeledContent("Re-check after") {
                    Stepper("\(String(prefs.reverifyDelayMs)) ms",
                            value: $prefs.reverifyDelayMs, in: 500...6000, step: 100)
                }
                Text("After a device connects or disconnects, Qmic waits the settle delay, applies your priorities, then checks once more.")
                    .font(.caption).foregroundStyle(.secondary)
            } header: {
                header("Timing")
            }

            Section {
                if controller.ignoredRows.isEmpty {
                    Text("None").foregroundStyle(.secondary)
                } else {
                    ForEach(controller.ignoredRows) { row in
                        HStack {
                            Text(row.name).foregroundStyle(row.isPresent ? .primary : .secondary)
                            Spacer()
                            Button("Show") { controller.setIgnored(row.uid, false) }
                        }
                    }
                }
            } header: {
                header("Ignored devices")
            }

            Section {
                Button("Reset priority lists") {
                    prefs.outputPriority = []
                    prefs.inputPriority = []
                    prefs.ignored = []
                    prefs.seeded = false
                    controller.refresh()
                }
            }
        }
        .formStyle(.grouped)
        .frame(width: 440, height: 470)
    }

    private func header(_ title: String) -> some View {
        Text(title.uppercased())
            .font(.system(size: 11, weight: .semibold))
            .tracking(0.66)
            .foregroundStyle(.secondary)
    }

    private var launchAtLogin: Bool {
        SMAppService.mainApp.status == .enabled
    }

    private func setLaunchAtLogin(_ enabled: Bool) {
        do {
            if enabled {
                try SMAppService.mainApp.register()
            } else {
                try SMAppService.mainApp.unregister()
            }
            loginError = nil
        } catch {
            // Fails when running the bare binary instead of Qmic.app.
            loginError = error.localizedDescription
        }
    }
}
