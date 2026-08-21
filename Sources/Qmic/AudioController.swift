import CoreAudio
import Foundation
import SwiftUI

struct DeviceRow: Identifiable, Hashable {
    var uid: String
    var name: String
    var isPresent: Bool
    var isDefault: Bool
    var id: String { uid }
}

/// The loop: watch the device list, resolve the highest-priority present device
/// per direction, make it the default. Enforcement is *only* triggered by
/// device-list changes, so a manual pick in Control Center survives until the
/// next connect/disconnect.
@MainActor
final class AudioController: ObservableObject {
    let prefs: Preferences

    @Published private(set) var devices: [AudioDeviceInfo] = []
    @Published private(set) var defaultOutput: AudioDeviceID?
    @Published private(set) var defaultInput: AudioDeviceID?
    @Published private(set) var outputVolume: Float?
    @Published private(set) var inputVolume: Float?
    @Published private(set) var outputMuted = false

    private var enforceTask: Task<Void, Never>?
    private var listeners: [AudioObjectPropertyListenerBlock] = []

    init(prefs: Preferences) {
        self.prefs = prefs
    }

    func start() {
        refresh()
        seedIfNeeded()
        // Apply once at launch: devices may well have changed while we weren't
        // running. Goes through the same settle/re-verify path as a device
        // change, because macOS reasserts its own choice right after a
        // Bluetooth device becomes the default output.
        enforce()
        scheduleEnforcement()

        listeners.append(HAL.observe(HAL.system, HAL.addr(kAudioHardwarePropertyDevices)) { [weak self] in
            Task { @MainActor in self?.scheduleEnforcement() }
        })
        // Purely for the checkmark in the menu — never used to enforce.
        for selector in [kAudioHardwarePropertyDefaultOutputDevice,
                         kAudioHardwarePropertyDefaultInputDevice,
                         kAudioHardwarePropertyDefaultSystemOutputDevice] {
            listeners.append(HAL.observe(HAL.system, HAL.addr(selector)) { [weak self] in
                Task { @MainActor in self?.refreshDefaults() }
            })
        }
    }

    // MARK: - Reading the world

    func refresh() {
        devices = HAL.devices()
        for device in devices { prefs.names[device.uid] = device.name }
        refreshDefaults()
        adoptNewDevices()
    }

    private func refreshDefaults() {
        defaultOutput = HAL.defaultDevice(kAudioHardwarePropertyDefaultOutputDevice)
        defaultInput = HAL.defaultDevice(kAudioHardwarePropertyDefaultInputDevice)
        refreshLevels()
    }

    private func refreshLevels() {
        outputVolume = defaultOutput.flatMap { HAL.volume($0, scope: kAudioObjectPropertyScopeOutput) }
        inputVolume = defaultInput.flatMap { HAL.volume($0, scope: kAudioObjectPropertyScopeInput) }
        outputMuted = defaultOutput.map { HAL.isMuted($0, scope: kAudioObjectPropertyScopeOutput) } ?? false
    }

    func device(uid: String) -> AudioDeviceInfo? {
        devices.first { $0.uid == uid }
    }

    private func present(_ direction: Direction) -> [AudioDeviceInfo] {
        devices.filter { direction == .output ? $0.hasOutput : $0.hasInput }
    }

    /// First run: seed each list with the devices currently present, current
    /// default first, so the menu is never empty.
    private func seedIfNeeded() {
        guard !prefs.seeded else { return }
        for direction in Direction.allCases {
            let current = direction == .output ? defaultOutput : defaultInput
            let uids = present(direction).map(\.uid)
            let head = current.flatMap { id in devices.first { $0.id == id }?.uid }
            prefs.setPriority(direction, ([head].compactMap { $0 } + uids.filter { $0 != head }))
        }
        prefs.seeded = true
    }

    /// Devices we have never seen go to the bottom of the list — new hardware
    /// never outranks something you deliberately ordered.
    private func adoptNewDevices() {
        for direction in Direction.allCases {
            var list = prefs.priority(direction)
            let known = Set(list)
            let added = present(direction).map(\.uid).filter { !known.contains($0) }
            guard !added.isEmpty else { continue }
            list.append(contentsOf: added)
            prefs.setPriority(direction, list)
        }
    }

    // MARK: - The loop

    private func scheduleEnforcement() {
        enforceTask?.cancel()
        let settle = prefs.settleDelayMs
        let reverify = prefs.reverifyDelayMs
        enforceTask = Task { [weak self] in
            try? await Task.sleep(for: .milliseconds(settle))
            guard !Task.isCancelled, let self else { return }
            self.refresh()
            self.enforce()
            // macOS often sets its own default *after* the device appears, so a
            // single write loses the race on Bluetooth connects.
            try? await Task.sleep(for: .milliseconds(max(0, reverify - settle)))
            guard !Task.isCancelled else { return }
            self.refresh()
            self.enforce()
        }
    }

    func preferredDevice(_ direction: Direction) -> AudioDeviceInfo? {
        for uid in prefs.priority(direction) where !prefs.isIgnored(uid) {
            if let device = device(uid: uid), direction == .output ? device.hasOutput : device.hasInput {
                return device
            }
        }
        return nil
    }

    func enforce() {
        for direction in Direction.allCases {
            guard let target = preferredDevice(direction) else {
                Log.debug("\(direction.title): no preferred device in \(prefs.priority(direction))")
                continue
            }
            Log.debug("\(direction.title): target \(target.name) (#\(target.id)), current #\(HAL.defaultDevice(direction.defaultSelector) ?? 0)")
            var selectors = [direction.defaultSelector]
            // Alert sounds are a third, separate default.
            if direction == .output { selectors.append(kAudioHardwarePropertyDefaultSystemOutputDevice) }
            for selector in selectors where HAL.defaultDevice(selector) != target.id {
                let ok = HAL.setDefaultDevice(selector, target.id)
                Log.debug("  set selector \(selector) → #\(target.id): \(ok ? "ok" : "FAILED")")
            }
        }
        refreshDefaults()
    }

    // MARK: - Menu model

    func rows(_ direction: Direction) -> [DeviceRow] {
        let current = direction == .output ? defaultOutput : defaultInput
        return prefs.priority(direction)
            .filter { !prefs.isIgnored($0) }
            .map { uid in
                let device = self.device(uid: uid)
                return DeviceRow(uid: uid,
                                 name: device?.name ?? prefs.name(for: uid),
                                 isPresent: device != nil,
                                 isDefault: device != nil && device?.id == current)
            }
    }

    /// Reorder the visible rows while leaving ignored entries in their slots.
    func move(_ direction: Direction, from source: IndexSet, to destination: Int) {
        var visible = rows(direction).map(\.uid)
        visible.move(fromOffsets: source, toOffset: destination)
        var reordered = visible.makeIterator()
        let visibleSet = Set(visible)
        let merged = prefs.priority(direction).map { uid in
            visibleSet.contains(uid) ? (reordered.next() ?? uid) : uid
        }
        prefs.setPriority(direction, merged)
    }

    func select(_ direction: Direction, uid: String) {
        guard let device = device(uid: uid) else { return }
        HAL.setDefaultDevice(direction.defaultSelector, device.id)
        if direction == .output {
            HAL.setDefaultDevice(kAudioHardwarePropertyDefaultSystemOutputDevice, device.id)
        }
        refreshDefaults()
    }

    func promote(_ direction: Direction, uid: String) {
        var list = prefs.priority(direction).filter { $0 != uid }
        list.insert(uid, at: 0)
        prefs.setPriority(direction, list)
        enforce()
    }

    func setIgnored(_ uid: String, _ value: Bool) {
        prefs.setIgnored(uid, value)
        objectWillChange.send()
    }

    // MARK: - Levels

    var canControlOutputVolume: Bool { outputVolume != nil }
    var canControlInputVolume: Bool { inputVolume != nil }
    var canMuteOutput: Bool { defaultOutput.map { HAL.hasMute($0, scope: kAudioObjectPropertyScopeOutput) } ?? false }

    func setOutputVolume(_ value: Float) {
        guard let device = defaultOutput else { return }
        HAL.setVolume(device, scope: kAudioObjectPropertyScopeOutput, value)
        outputVolume = value
    }

    func setInputVolume(_ value: Float) {
        guard let device = defaultInput else { return }
        HAL.setVolume(device, scope: kAudioObjectPropertyScopeInput, value)
        inputVolume = value
    }

    func setOutputMuted(_ muted: Bool) {
        guard let device = defaultOutput else { return }
        HAL.setMuted(device, scope: kAudioObjectPropertyScopeOutput, muted)
        outputMuted = muted
    }

    var ignoredRows: [DeviceRow] {
        prefs.ignored.sorted().map { uid in
            let device = self.device(uid: uid)
            return DeviceRow(uid: uid,
                             name: device?.name ?? prefs.name(for: uid),
                             isPresent: device != nil,
                             isDefault: false)
        }
    }
}
