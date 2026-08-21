import CoreAudio
import Foundation

/// A device as CoreAudio currently reports it. `uid` is the stable identity;
/// `id` is ephemeral and must never be persisted.
struct AudioDeviceInfo: Identifiable, Hashable, Sendable {
    var id: AudioDeviceID
    var uid: String
    var name: String
    var hasInput: Bool
    var hasOutput: Bool
}

enum Direction: String, CaseIterable, Sendable {
    case output
    case input

    var scope: AudioObjectPropertyScope {
        self == .output ? kAudioObjectPropertyScopeOutput : kAudioObjectPropertyScopeInput
    }

    var defaultSelector: AudioObjectPropertySelector {
        self == .output ? kAudioHardwarePropertyDefaultOutputDevice : kAudioHardwarePropertyDefaultInputDevice
    }

    var title: String { self == .output ? "Output" : "Input" }
}

/// Thin wrapper over the CoreAudio HAL property API. Every call is synchronous
/// and cheap enough to make from the main thread.
enum HAL {
    static let system = AudioObjectID(kAudioObjectSystemObject)

    // Volume/mute live on the master element on most devices, but plenty of
    // them only expose per-channel elements. Always try both.
    static let levelElements: [AudioObjectPropertyElement] = [kAudioObjectPropertyElementMain, 1, 2]

    static func addr(_ selector: AudioObjectPropertySelector,
                     scope: AudioObjectPropertyScope = kAudioObjectPropertyScopeGlobal,
                     element: AudioObjectPropertyElement = kAudioObjectPropertyElementMain) -> AudioObjectPropertyAddress {
        AudioObjectPropertyAddress(mSelector: selector, mScope: scope, mElement: element)
    }

    // MARK: - Generic property access

    static func read<T>(_ object: AudioObjectID, _ address: AudioObjectPropertyAddress, _ zero: T) -> T? {
        var address = address
        var size = UInt32(MemoryLayout<T>.size)
        var out = zero
        let status = withUnsafeMutablePointer(to: &out) {
            AudioObjectGetPropertyData(object, &address, 0, nil, &size, $0)
        }
        return status == noErr ? out : nil
    }

    @discardableResult
    static func write<T>(_ object: AudioObjectID, _ address: AudioObjectPropertyAddress, _ value: T) -> Bool {
        var address = address
        var value = value
        let status = withUnsafeMutablePointer(to: &value) {
            AudioObjectSetPropertyData(object, &address, 0, nil, UInt32(MemoryLayout<T>.size), $0)
        }
        return status == noErr
    }

    static func readString(_ object: AudioObjectID, _ address: AudioObjectPropertyAddress) -> String? {
        var address = address
        var size = UInt32(MemoryLayout<CFString?>.size)
        var value: CFString?
        let status = withUnsafeMutablePointer(to: &value) {
            AudioObjectGetPropertyData(object, &address, 0, nil, &size, $0)
        }
        guard status == noErr, let value else { return nil }
        return value as String
    }

    static func has(_ object: AudioObjectID, _ address: AudioObjectPropertyAddress) -> Bool {
        var address = address
        return AudioObjectHasProperty(object, &address)
    }

    static func isSettable(_ object: AudioObjectID, _ address: AudioObjectPropertyAddress) -> Bool {
        var address = address
        var settable: DarwinBoolean = false
        guard AudioObjectIsPropertySettable(object, &address, &settable) == noErr else { return false }
        return settable.boolValue
    }

    // MARK: - Enumeration

    static func deviceIDs() -> [AudioDeviceID] {
        var address = addr(kAudioHardwarePropertyDevices)
        var size: UInt32 = 0
        guard AudioObjectGetPropertyDataSize(system, &address, 0, nil, &size) == noErr, size > 0 else { return [] }
        var ids = [AudioDeviceID](repeating: 0, count: Int(size) / MemoryLayout<AudioDeviceID>.size)
        let status = ids.withUnsafeMutableBytes {
            AudioObjectGetPropertyData(system, &address, 0, nil, &size, $0.baseAddress!)
        }
        return status == noErr ? ids : []
    }

    /// Channel count on a scope — this is what decides whether a device counts
    /// as an input, an output, or (Bluetooth headsets) both.
    static func channelCount(_ device: AudioDeviceID, scope: AudioObjectPropertyScope) -> Int {
        var address = addr(kAudioDevicePropertyStreamConfiguration, scope: scope)
        var size: UInt32 = 0
        guard AudioObjectGetPropertyDataSize(device, &address, 0, nil, &size) == noErr, size > 0 else { return 0 }
        let raw = UnsafeMutableRawPointer.allocate(byteCount: Int(size),
                                                   alignment: MemoryLayout<AudioBufferList>.alignment)
        defer { raw.deallocate() }
        guard AudioObjectGetPropertyData(device, &address, 0, nil, &size, raw) == noErr else { return 0 }
        let list = UnsafeMutableAudioBufferListPointer(raw.assumingMemoryBound(to: AudioBufferList.self))
        return list.reduce(0) { $0 + Int($1.mNumberChannels) }
    }

    static func devices() -> [AudioDeviceInfo] {
        deviceIDs().compactMap { id in
            guard let uid = readString(id, addr(kAudioDevicePropertyDeviceUID)) else { return nil }
            let inputs = channelCount(id, scope: kAudioObjectPropertyScopeInput)
            let outputs = channelCount(id, scope: kAudioObjectPropertyScopeOutput)
            guard inputs > 0 || outputs > 0 else { return nil }
            return AudioDeviceInfo(id: id,
                                   uid: uid,
                                   name: readString(id, addr(kAudioObjectPropertyName)) ?? uid,
                                   hasInput: inputs > 0,
                                   hasOutput: outputs > 0)
        }
    }

    // MARK: - Defaults

    static func defaultDevice(_ selector: AudioObjectPropertySelector) -> AudioDeviceID? {
        guard let id = read(system, addr(selector), AudioDeviceID(0)), id != 0 else { return nil }
        return id
    }

    @discardableResult
    static func setDefaultDevice(_ selector: AudioObjectPropertySelector, _ device: AudioDeviceID) -> Bool {
        write(system, addr(selector), device)
    }

    // MARK: - Volume / mute

    static func hasVolume(_ device: AudioDeviceID, scope: AudioObjectPropertyScope) -> Bool {
        levelElements.contains {
            has(device, addr(kAudioDevicePropertyVolumeScalar, scope: scope, element: $0))
        }
    }

    static func volume(_ device: AudioDeviceID, scope: AudioObjectPropertyScope) -> Float? {
        for element in levelElements {
            let address = addr(kAudioDevicePropertyVolumeScalar, scope: scope, element: element)
            guard has(device, address), let value = read(device, address, Float32(0)) else { continue }
            return Float(value)
        }
        return nil
    }

    static func setVolume(_ device: AudioDeviceID, scope: AudioObjectPropertyScope, _ value: Float) {
        let clamped = Float32(min(max(value, 0), 1))
        let main = addr(kAudioDevicePropertyVolumeScalar, scope: scope, element: kAudioObjectPropertyElementMain)
        if isSettable(device, main), write(device, main, clamped) { return }
        for element in [AudioObjectPropertyElement(1), AudioObjectPropertyElement(2)] {
            let address = addr(kAudioDevicePropertyVolumeScalar, scope: scope, element: element)
            if isSettable(device, address) { write(device, address, clamped) }
        }
    }

    static func hasMute(_ device: AudioDeviceID, scope: AudioObjectPropertyScope) -> Bool {
        levelElements.contains {
            has(device, addr(kAudioDevicePropertyMute, scope: scope, element: $0))
        }
    }

    static func isMuted(_ device: AudioDeviceID, scope: AudioObjectPropertyScope) -> Bool {
        for element in levelElements {
            let address = addr(kAudioDevicePropertyMute, scope: scope, element: element)
            guard has(device, address), let value = read(device, address, UInt32(0)) else { continue }
            return value != 0
        }
        return false
    }

    static func setMuted(_ device: AudioDeviceID, scope: AudioObjectPropertyScope, _ muted: Bool) {
        let value = UInt32(muted ? 1 : 0)
        let main = addr(kAudioDevicePropertyMute, scope: scope, element: kAudioObjectPropertyElementMain)
        if isSettable(device, main), write(device, main, value) { return }
        for element in [AudioObjectPropertyElement(1), AudioObjectPropertyElement(2)] {
            let address = addr(kAudioDevicePropertyMute, scope: scope, element: element)
            if isSettable(device, address) { write(device, address, value) }
        }
    }

    // MARK: - Listeners

    @discardableResult
    static func observe(_ object: AudioObjectID,
                        _ address: AudioObjectPropertyAddress,
                        handler: @escaping @Sendable () -> Void) -> AudioObjectPropertyListenerBlock {
        var address = address
        let block: AudioObjectPropertyListenerBlock = { _, _ in handler() }
        AudioObjectAddPropertyListenerBlock(object, &address, DispatchQueue.main, block)
        return block
    }
}
