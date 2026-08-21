import CoreAudio
import Foundation
import ServiceManagement

// `swift run Qmic --devices` — the Phase 1 sanity check, without a bundle.
if CommandLine.arguments.contains("--devices") {
    for device in HAL.devices() {
        var directions: [String] = []
        if device.hasOutput { directions.append("out") }
        if device.hasInput { directions.append("in") }
        print("\(device.name)  [\(directions.joined(separator: "+"))]  \(device.uid)")
    }
    print("---")
    print("default output: \(HAL.defaultDevice(kAudioHardwarePropertyDefaultOutputDevice).map(String.init) ?? "none")")
    print("default input:  \(HAL.defaultDevice(kAudioHardwarePropertyDefaultInputDevice).map(String.init) ?? "none")")
    print("system output:  \(HAL.defaultDevice(kAudioHardwarePropertyDefaultSystemOutputDevice).map(String.init) ?? "none")")
    exit(0)
}

// `Qmic.app/Contents/MacOS/Qmic --login-item enable` — the same registration the
// Settings toggle performs. SMAppService always acts on the calling process's
// own bundle, so this has to run from the installed binary.
if let index = CommandLine.arguments.firstIndex(of: "--login-item") {
    let service = SMAppService.mainApp
    func describe() -> String {
        switch service.status {
        case .enabled: return "enabled"
        case .notRegistered: return "not registered"
        case .notFound: return "not found"
        case .requiresApproval: return "requires approval in System Settings > General > Login Items"
        @unknown default: return "unknown"
        }
    }
    do {
        switch CommandLine.arguments.dropFirst(index + 1).first {
        case "enable": try service.register()
        case "disable": try service.unregister()
        case "status", nil: break
        case let other?: print("unknown action: \(other)"); exit(2)
        }
    } catch {
        print("failed: \(error.localizedDescription)")
        exit(1)
    }
    print("launch at login: \(describe())")
    exit(0)
}

QmicApp.main()
