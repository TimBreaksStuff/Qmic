import AppKit
import SwiftUI

// ponytail: row geometry is pinned here instead of inherited from List's
// default, which differs per macOS release — guessing it clipped the last row
// into the volume slider. Bump if rows ever look cramped.
private let rowHeight: CGFloat = 28
private let maxVisibleRows = 6

struct MenuContent: View {
    @ObservedObject var controller: AudioController
    @ObservedObject var prefs: Preferences
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            DirectionSection(controller: controller, direction: .output)
            Divider()
            DirectionSection(controller: controller, direction: .input)
            Divider()
            footer
        }
        .padding(12)
        .frame(width: 320)
    }

    private var footer: some View {
        HStack(spacing: 8) {
            Button("Apply Now") { controller.refresh(); controller.enforce() }
            Spacer()
            Button("Settings…") { SettingsWindow.shared.show(controller: controller, prefs: prefs) }
            Button("Quit") { NSApp.terminate(nil) }
        }
        .buttonStyle(.borderless)
        .font(.callout)
    }
}

private struct DirectionSection: View {
    @ObservedObject var controller: AudioController
    let direction: Direction

    private var rows: [DeviceRow] { controller.rows(direction) }

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack {
                Text(direction.title).font(.headline)
                Spacer()
                Text("drag to reorder").font(.caption).foregroundStyle(.tertiary)
            }

            if rows.isEmpty {
                Text("No devices").font(.callout).foregroundStyle(.secondary)
            } else {
                List {
                    ForEach(rows) { row in
                        DeviceRowView(controller: controller, direction: direction, row: row)
                            .listRowInsets(EdgeInsets())
                    }
                    .onMove { controller.move(direction, from: $0, to: $1) }
                }
                .listStyle(.plain)
                .scrollContentBackground(.hidden)
                .scrollDisabled(rows.count <= maxVisibleRows)
                .frame(height: CGFloat(min(rows.count, maxVisibleRows)) * rowHeight)
            }

            levels
        }
    }

    @ViewBuilder
    private var levels: some View {
        if direction == .output {
            if controller.canControlOutputVolume || controller.canMuteOutput {
                HStack(spacing: 8) {
                    if controller.canMuteOutput {
                        Button {
                            controller.setOutputMuted(!controller.outputMuted)
                        } label: {
                            Image(systemName: controller.outputMuted ? "speaker.slash.fill" : "speaker.wave.2.fill")
                        }
                        .buttonStyle(.borderless)
                    } else {
                        Image(systemName: "speaker.wave.2.fill").foregroundStyle(.secondary)
                    }
                    Slider(value: Binding(get: { controller.outputVolume ?? 0 },
                                          set: { controller.setOutputVolume($0) }),
                           in: 0...1)
                    .disabled(!controller.canControlOutputVolume)
                }
            }
        } else if controller.canControlInputVolume {
            HStack(spacing: 8) {
                Image(systemName: "mic.fill").foregroundStyle(.secondary)
                Slider(value: Binding(get: { controller.inputVolume ?? 0 },
                                      set: { controller.setInputVolume($0) }),
                       in: 0...1)
            }
        }
    }
}

private struct DeviceRowView: View {
    @ObservedObject var controller: AudioController
    let direction: Direction
    let row: DeviceRow

    var body: some View {
        HStack(spacing: 6) {
            Image(systemName: "checkmark")
                .opacity(row.isDefault ? 1 : 0)
                .font(.caption.bold())
            Text(row.name)
                .lineLimit(1)
                .foregroundStyle(row.isPresent ? .primary : .tertiary)
            Spacer()
            if !row.isPresent {
                Text("not connected").font(.caption2).foregroundStyle(.tertiary)
            }
        }
        .frame(height: rowHeight)
        .contentShape(Rectangle())
        .onTapGesture { if row.isPresent { controller.select(direction, uid: row.uid) } }
        .contextMenu {
            Button("Make Top Priority") { controller.promote(direction, uid: row.uid) }
            if row.isPresent {
                Button("Use Now") { controller.select(direction, uid: row.uid) }
            }
            Divider()
            Button("Ignore This Device") { controller.setIgnored(row.uid, true) }
        }
    }
}
