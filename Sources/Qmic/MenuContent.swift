import AppKit
import SwiftUI

// ponytail: row geometry is pinned here rather than inherited, both because a
// List's default row height differs per macOS release and because the drag
// maths below measures in these units. 24 = 13pt text + the design's 5pt padding.
private let rowHeight: CGFloat = 24
private let panelWidth: CGFloat = 312
// ponytail: device names render heavier than a native macOS menu because the
// translucent panel thickens text, so the weight is one knob here rather than
// per-row. Drop to .light if it still reads bold on your display.
private let deviceFont = Font.system(size: 13, weight: .regular)

struct MenuContent: View {
    @ObservedObject var controller: AudioController
    @ObservedObject var prefs: Preferences

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            DirectionSection(controller: controller, direction: .output)
            hairline
            DirectionSection(controller: controller, direction: .input)
            hairline
            footer
        }
        .padding(10)
        .frame(width: panelWidth)
    }

    private var hairline: some View {
        Divider().padding(.horizontal, 6).padding(.vertical, 8)
    }

    private var footer: some View {
        HStack(spacing: 2) {
            MenuButton(title: "Apply Now", tint: .accentColor) {
                controller.refresh()
                controller.enforce()
            }
            Spacer()
            MenuButton(title: "Settings") {
                SettingsWindow.shared.show(controller: controller, prefs: prefs)
            }
            MenuButton(title: "Quit") { NSApp.terminate(nil) }
        }
        .padding(.horizontal, 4)
    }
}

/// A menu-style text button: no chrome until hovered, then a rounded highlight.
private struct MenuButton: View {
    let title: String
    var tint: Color = .primary
    let action: () -> Void
    @State private var hovering = false

    var body: some View {
        Text(title)
            .font(.system(size: 13, weight: tint == .primary ? .regular : .medium))
            .foregroundStyle(tint)
            .padding(.horizontal, 8)
            .padding(.vertical, 4)
            .background(hovering ? Color.primary.opacity(0.07) : .clear,
                        in: RoundedRectangle(cornerRadius: 6))
            .contentShape(Rectangle())
            .onHover { hovering = $0 }
            .onTapGesture(perform: action)
    }
}

private struct DirectionSection: View {
    @ObservedObject var controller: AudioController
    let direction: Direction

    // The row being dragged, and how far it has been pulled from its slot.
    @State private var dragging: String?
    @State private var dragOffset: CGFloat = 0

    private var rows: [DeviceRow] { controller.rows(direction) }

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(alignment: .firstTextBaseline) {
                Text(direction.title.uppercased())
                    .font(.system(size: 11, weight: .semibold))
                    .tracking(0.66)
                    .foregroundStyle(.secondary)
                Spacer()
                Text("drag to reorder")
                    .font(.system(size: 11))
                    .foregroundStyle(.tertiary)
            }
            .padding(.horizontal, 10)
            .padding(.top, 4)
            .padding(.bottom, 6)

            if rows.isEmpty {
                Text("No devices")
                    .font(.system(size: 13))
                    .foregroundStyle(.secondary)
                    .padding(.horizontal, 10)
            } else {
                // A plain stack, not a List. List's reorder relies on an AppKit
                // drag session, which the non-activating panel a MenuBarExtra
                // lives in does not deliver — the panel dismisses instead. A
                // SwiftUI DragGesture stays inside SwiftUI and works here.
                VStack(spacing: 0) {
                    ForEach(Array(rows.enumerated()), id: \.element.id) { index, row in
                        DeviceRowView(controller: controller, direction: direction,
                                      row: row, isDragging: dragging == row.uid)
                            .offset(y: dragging == row.uid ? dragOffset : 0)
                            .zIndex(dragging == row.uid ? 1 : 0)
                            .gesture(reorder(index: index, uid: row.uid))
                    }
                }
            }

            levels
        }
    }

    /// Live reorder: each time the pointer crosses a full row height the move is
    /// committed and the offset is rebased, so the dragged row keeps tracking the
    /// cursor instead of drifting away from it.
    private func reorder(index: Int, uid: String) -> some Gesture {
        DragGesture(minimumDistance: 3)
            .onChanged { value in
                if dragging == nil { dragging = uid }
                guard dragging == uid else { return }
                dragOffset = value.translation.height
                let steps = Int((dragOffset / rowHeight).rounded())
                guard steps != 0 else { return }
                let target = min(max(index + steps, 0), rows.count - 1)
                guard target != index else { return }
                // SwiftUI's move destination is an index in the pre-removal
                // list, so moving down one place inserts two positions along.
                controller.move(direction, from: IndexSet(integer: index),
                                to: target > index ? target + 1 : target)
                dragOffset -= CGFloat(target - index) * rowHeight
            }
            .onEnded { _ in
                dragging = nil
                dragOffset = 0
            }
    }

    @ViewBuilder
    private var levels: some View {
        if direction == .output {
            if controller.canControlOutputVolume || controller.canMuteOutput {
                LevelRow(icon: controller.outputMuted ? "speaker.slash.fill" : "speaker.wave.2.fill",
                         iconAction: controller.canMuteOutput
                             ? { controller.setOutputMuted(!controller.outputMuted) } : nil,
                         value: Binding(get: { controller.outputVolume ?? 0 },
                                        set: { controller.setOutputVolume($0) }),
                         enabled: controller.canControlOutputVolume)
            }
        } else if controller.canControlInputVolume {
            LevelRow(icon: "mic.fill",
                     iconAction: nil,
                     value: Binding(get: { controller.inputVolume ?? 0 },
                                    set: { controller.setInputVolume($0) }),
                     enabled: true)
        }
    }
}

private struct LevelRow: View {
    let icon: String
    let iconAction: (() -> Void)?
    @Binding var value: Float
    let enabled: Bool

    var body: some View {
        HStack(spacing: 10) {
            Group {
                if let iconAction {
                    Button(action: iconAction) { glyph }.buttonStyle(.borderless)
                } else {
                    glyph
                }
            }
            .frame(width: 14)
            Slider(value: $value, in: 0...1)
                .controlSize(.small)
                .disabled(!enabled)
        }
        .padding(.horizontal, 10)
        .padding(.top, 10)
        .padding(.bottom, 6)
    }

    private var glyph: some View {
        Image(systemName: icon)
            .font(.system(size: 12))
            .foregroundStyle(.secondary)
    }
}

private struct DeviceRowView: View {
    @ObservedObject var controller: AudioController
    let direction: Direction
    let row: DeviceRow
    let isDragging: Bool
    @State private var hovering = false

    var body: some View {
        HStack(spacing: 8) {
            Image(systemName: "checkmark")
                .font(.system(size: 11, weight: .semibold))
                .foregroundStyle(Color.accentColor)
                .opacity(row.isDefault ? 1 : 0)
                .frame(width: 14)
            Text(row.name)
                .font(deviceFont)
                .lineLimit(1)
                .foregroundStyle(row.isPresent ? .primary : .tertiary)
            Spacer(minLength: 4)
            if !row.isPresent {
                Text("not connected")
                    .font(.system(size: 11))
                    .foregroundStyle(.tertiary)
            }
        }
        .padding(.horizontal, 10)
        .frame(height: rowHeight)
        .background(background, in: RoundedRectangle(cornerRadius: 7))
        .contentShape(Rectangle())
        .onHover { hovering = $0 }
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

    private var background: Color {
        if isDragging { return .primary.opacity(0.12) }
        return hovering ? .primary.opacity(0.07) : .clear
    }
}
