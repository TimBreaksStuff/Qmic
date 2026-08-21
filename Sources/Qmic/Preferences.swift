import Foundation
import SwiftUI

/// Everything persisted: one ordered array of device UIDs per direction, the
/// ignore set, a name cache so disconnected devices still have a label, and the
/// two timing knobs.
@MainActor
final class Preferences: ObservableObject {
    private enum Key {
        static let outputPriority = "priority.output"
        static let inputPriority = "priority.input"
        static let ignored = "ignored"
        static let names = "deviceNames"
        static let settle = "settleDelayMs"
        static let reverify = "reverifyDelayMs"
        static let seeded = "seeded"
    }

    private let store: UserDefaults

    @Published var outputPriority: [String] { didSet { store.set(outputPriority, forKey: Key.outputPriority) } }
    @Published var inputPriority: [String] { didSet { store.set(inputPriority, forKey: Key.inputPriority) } }
    @Published var ignored: Set<String> { didSet { store.set(Array(ignored), forKey: Key.ignored) } }
    @Published var names: [String: String] { didSet { store.set(names, forKey: Key.names) } }
    @Published var settleDelayMs: Int { didSet { store.set(settleDelayMs, forKey: Key.settle) } }
    @Published var reverifyDelayMs: Int { didSet { store.set(reverifyDelayMs, forKey: Key.reverify) } }
    @Published var seeded: Bool { didSet { store.set(seeded, forKey: Key.seeded) } }

    init(store: UserDefaults = .standard) {
        self.store = store
        outputPriority = store.stringArray(forKey: Key.outputPriority) ?? []
        inputPriority = store.stringArray(forKey: Key.inputPriority) ?? []
        ignored = Set(store.stringArray(forKey: Key.ignored) ?? [])
        names = store.dictionary(forKey: Key.names) as? [String: String] ?? [:]
        settleDelayMs = store.object(forKey: Key.settle) as? Int ?? 400
        reverifyDelayMs = store.object(forKey: Key.reverify) as? Int ?? 1500
        seeded = store.bool(forKey: Key.seeded)
    }

    func priority(_ direction: Direction) -> [String] {
        direction == .output ? outputPriority : inputPriority
    }

    func setPriority(_ direction: Direction, _ uids: [String]) {
        if direction == .output { outputPriority = uids } else { inputPriority = uids }
    }

    func name(for uid: String) -> String { names[uid] ?? uid }

    func isIgnored(_ uid: String) -> Bool { ignored.contains(uid) }

    func setIgnored(_ uid: String, _ value: Bool) {
        if value { ignored.insert(uid) } else { ignored.remove(uid) }
    }
}
