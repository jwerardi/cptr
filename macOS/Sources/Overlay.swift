import SwiftUI
import AppKit

final class CapturePanel: NSPanel {
    override var canBecomeKey: Bool { true }
    var cancel: () -> Void = {}
    override func cancelOperation(_ sender: Any?) { cancel() }
    override func keyDown(with event: NSEvent) {
        if event.keyCode == 53 { cancel() } else { super.keyDown(with: event) }
    }
}

struct CaptureBar: View {
    @AppStorage("overlayAppearance") private var appearance = "System"
    @State var mode: Action
    let quick: Bool
    let size: CGSize
    let cancel: () -> Void
    let settings: () -> Void
    @AppStorage("microphoneID") private var inputID = ""
    @AppStorage("microphoneName") private var inputName = ""
    @State var microphone: Bool
    let submit: (Action, CGRect, Bool) -> Void
    @State private var selection = CGRect.zero
    @State private var original: CGRect?
    @State private var moving = false

    private var micButton: some View {
        Button {
            if inputID.isEmpty { settings() } else { microphone.toggle() }
        } label: {
            Label(inputID.isEmpty ? "Set mic · M" : microphone ? "Mic on · M" : "Mic off · M", systemImage: microphone ? "mic.fill" : "mic.slash")
                .font(.headline).padding(9)
                .foregroundStyle(microphone ? OverlayTheme(appearance).onAccent : OverlayTheme(appearance).text)
                .background(microphone ? OverlayTheme(appearance).accent : Color.clear, in: RoundedRectangle(cornerRadius: 4))
        }.buttonStyle(.plain).keyboardShortcut("m", modifiers: [])
    }

    var body: some View {
        let theme = OverlayTheme(appearance)
        ZStack(alignment: .bottom) {
            Canvas { ctx, bounds in
                let full = CGRect(origin: .zero, size: bounds)
                var path = Path(full)
                if mode.region && !selection.isEmpty { path.addRect(selection) }
                ctx.fill(path, with: .color(.black.opacity(mode.region ? 0.34 : 0.07)), style: FillStyle(eoFill: true))
                if mode.region && !selection.isEmpty {
                    ctx.stroke(Path(selection), with: .color(.white), lineWidth: 2)
                    let text = "\(Int(selection.width)) × \(Int(selection.height))"
                    ctx.draw(Text(text).font(.body.monospacedDigit()).foregroundColor(.white),
                             at: CGPoint(x: selection.midX, y: max(16, selection.minY - 16)))
                }
            }
            .contentShape(Rectangle())
            .gesture(DragGesture(minimumDistance: 0).onChanged { drag in
                guard mode.region else { return }
                if original == nil {
                    original = selection
                    moving = !quick && selection.contains(drag.startLocation)
                }
                if moving, let start = original {
                    selection.origin = CGPoint(x: min(size.width - start.width, max(0, start.minX + drag.translation.width)),
                                               y: min(size.height - start.height, max(0, start.minY + drag.translation.height)))
                } else {
                    selection = CGRect(x: drag.startLocation.x, y: drag.startLocation.y,
                                       width: drag.translation.width, height: drag.translation.height)
                        .standardized.intersection(CGRect(origin: .zero, size: size)).integral
                }
            }.onEnded { _ in
                original = nil
                if quick && valid { commit() }
            })
            if mode.movie && microphone && original == nil {
                Text(inputName).lineLimit(1).foregroundStyle(theme.text).padding(8)
                    .background(theme.background).padding(.bottom, quick ? 110 : 94).allowsHitTesting(false)
            }
            if quick {
                if original == nil {
                    HStack {
                        Text("Drag to \(mode.movie ? "record" : "capture") a region    ·    Esc to cancel")
                            .foregroundStyle(theme.text).padding(12).allowsHitTesting(false)
                        if mode.movie { micButton }
                    }.padding(.trailing, 4).background(theme.background).padding(.bottom, 60)
                }
            } else {
                HStack(spacing: 9) {
                    Button(action: cancel) { Image(systemName: "xmark.circle.fill") }.help("Cancel")
                    Divider()
                    ForEach(Action.modes) { item in
                        Button { mode = item } label: {
                            Image(systemName: item.symbol).frame(width: 44, height: 38)
                                .background(mode == item ? theme.accent : Color.clear, in: RoundedRectangle(cornerRadius: theme.radius/2))
                                .overlay { if theme.retro { Bevel(inset: mode == item) } }
                                .foregroundStyle(mode == item ? theme.onAccent : theme.text)
                        }.help(item.name)
                    }
                    Divider()
                    if mode.movie { micButton }
                    Button(action: settings) { Image(systemName: "gearshape") }.help("Settings")
                    Button(action: commit) {
                        Label(mode.movie ? "Record" : "Capture", systemImage: mode.movie ? "record.circle" : "camera")
                            .font(.headline).padding(11).background(theme.xp ? theme.stop : theme.accent, in: RoundedRectangle(cornerRadius: theme.radius/2))
                            .foregroundStyle(theme.stopText)
                            .overlay { if theme.retro { Bevel() } }
                    }.disabled(!valid).keyboardShortcut(.defaultAction)
                }
                .buttonStyle(.plain).font(.title2).padding(12).frame(height: 66)
                .foregroundStyle(theme.text).background(theme.background)
                .shadow(radius: 12).padding(.bottom, 42)
            }
        }.frame(width: size.width, height: size.height)
    }
    var valid: Bool { !mode.region || (selection.width >= 4 && selection.height >= 4) }
    func commit() {
        if valid { submit(mode, mode.region ? selection : CGRect(origin: .zero, size: size), mode.movie && microphone) }
    }
}

final class RecordingStatus: ObservableObject {
    @Published var start: Date?
    @Published var ended: Date?
}

struct StopBar: View {
    @AppStorage("overlayAppearance") private var appearance = "System"
    @ObservedObject var status: RecordingStatus
    let microphone: Bool
    let stop: () -> Void
    var body: some View {
        let theme = OverlayTheme(appearance)
        let saving = status.ended != nil
        HStack(spacing: 8) {
            Label(saving ? "END" : "REC", systemImage: saving ? "checkmark" : "record.circle.fill")
                .foregroundStyle(theme.badgeText).frame(width: 76, height: 40)
                .background(theme.badge, in: RoundedRectangle(cornerRadius: theme.radius/2))
            TimelineView(.periodic(from: status.start ?? Date(), by: 1)) { tick in
                let seconds = max(0, Int((status.ended ?? tick.date).timeIntervalSince(status.start ?? tick.date)))
                Text(status.start == nil ? "Starting…" : String(format: "%02d:%02d:%02d", seconds/3600, seconds/60%60, seconds%60))
                    .monospacedDigit().frame(width: 96, height: 40).foregroundStyle(theme.text)
                    .overlay { if theme.retro { Bevel(inset: true) } }
            }
            if microphone {
                Image(systemName: saving ? "mic.slash" : "mic.fill")
                    .foregroundStyle(theme.text).accessibilityLabel(saving ? "Microphone off" : "Microphone on")
            }
            Button(action: stop) {
                Label(saving ? "Saving…" : "Stop", systemImage: saving ? "hourglass" : "stop.fill")
                    .frame(width: 110, height: 40).foregroundStyle(theme.stopText)
                    .background(theme.stop, in: RoundedRectangle(cornerRadius: theme.radius/2))
                    .overlay { if theme.retro { Bevel() } }
            }.buttonStyle(.plain).disabled(saving)
        }.font(.headline).padding(9).background(theme.background)
    }
}
