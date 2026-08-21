import CoreAudio
import Foundation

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

QmicApp.main()
