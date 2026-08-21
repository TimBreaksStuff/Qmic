// swift-tools-version:6.0
import PackageDescription

let package = Package(
    name: "Qmic",
    platforms: [.macOS(.v13)],
    targets: [
        .executableTarget(name: "Qmic", path: "Sources/Qmic")
    ]
)
