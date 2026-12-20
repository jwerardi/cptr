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
    @State var mode: Action
    let quick: Bool
    let size: CGSize
    let cancel: () -> Void
    let settings: () -> Void
    let submit: (Action, CGRect) -> Void
    @State private var selection = CGRect.zero
    @State private var original: CGRect?
    @State private var moving = false

    var body: some View {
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
            if quick {
                if original == nil {
                    Text("Drag to \(mode.movie ? "record" : "capture") a region    ·    Esc to cancel")
                        .padding(12).background(.regularMaterial, in: Capsule()).padding(.bottom, 60).allowsHitTesting(false)
                }
            } else {
                HStack(spacing: 9) {
                    Button(action: cancel) { Image(systemName: "xmark.circle.fill") }.help("Cancel")
                    Divider()
                    ForEach(Action.modes) { item in
                        Button { mode = item } label: {
                            Image(systemName: item.symbol).frame(width: 44, height: 38)
                                .background(mode == item ? Color.accentColor : Color.clear, in: RoundedRectangle(cornerRadius: 8))
                                .foregroundStyle(mode == item ? Color.white : Color.primary)
                        }.help(item.name)
                    }
                    Divider()
                    Button(action: settings) { Image(systemName: "gearshape") }.help("Settings")
                    Button(action: commit) {
                        Label(mode.movie ? "Record" : "Capture", systemImage: mode.movie ? "record.circle" : "camera")
                            .font(.headline).padding(11).background(.tint, in: Capsule()).foregroundColor(.white)
                    }.disabled(!valid).keyboardShortcut(.defaultAction)
                }
                .buttonStyle(.plain).font(.title2).padding(12).frame(height: 66)
                .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 18))
                .shadow(radius: 12).padding(.bottom, 42)
            }
        }.frame(width: size.width, height: size.height)
    }
    var valid: Bool { !mode.region || (selection.width >= 4 && selection.height >= 4) }
    func commit() {
        if valid { submit(mode, mode.region ? selection : CGRect(origin: .zero, size: size)) }
    }
}

struct StopBar: View {
    let start = Date()
    let stop: () -> Void
    var body: some View {
        HStack(spacing: 14) {
            Image(systemName: "record.circle.fill").foregroundStyle(.red)
            Text(start, style: .timer).monospacedDigit().frame(width: 76)
            Button(action: stop) { Label("Stop", systemImage: "stop.fill") }
                .buttonStyle(.borderedProminent).tint(.red)
        }.padding(12).background(.regularMaterial, in: RoundedRectangle(cornerRadius: 14))
    }
}
