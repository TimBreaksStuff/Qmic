import Foundation

/// `QMIC_DEBUG=1 Qmic.app/Contents/MacOS/Qmic` prints what the loop decides.
enum Log {
    static let enabled = ProcessInfo.processInfo.environment["QMIC_DEBUG"] != nil

    static func debug(_ message: @autoclosure () -> String) {
        guard enabled else { return }
        FileHandle.standardError.write(Data(("[qmic] " + message() + "\n").utf8))
    }
}
