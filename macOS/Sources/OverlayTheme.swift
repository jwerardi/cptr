import SwiftUI

// Keep the native material until a named overlay appearance is chosen.
struct OverlayTheme {
    static let names = ["System", "cptr", "Classic 95", "Midnight 95", "Terminal 95", "Amethyst 95",
                        "Reel", "Vesper", "Porcelain", "Windows XP", "Windows 95 Dark",
                        "Windows XP Dark", "Blackrock", "Moonwell", "War Chief"]
    // Surface, text, accent, accent text and title bar.
    private static let palettes: [[Int]] = [
        [0x181E2A,0xFFFFFF,0x6AEFCD,0x102820,0x181E2A],
        [0xC0C0C0,0x101010,0x000080,0xFFFFFF,0x000080],
        [0x232C3C,0xF2F6FF,0x94BEFF,0x071531,0x123C87],
        [0x14241E,0xDFF9DC,0x9BF698,0x0D291B,0x165639],
        [0x2C243F,0xF8F2FF,0xE1B9FF,0x2D143B,0x61308D],
        [0x202023,0xF6F5F4,0xFF913F,0x261609,0x242425],
        [0x30212F,0xFBEFF9,0xFFA9BF,0x3B112A,0x3C2639],
        [0xFFFFFF,0x14233C,0x2459E7,0xFFFFFF,0xEAF0F9],
        [0xECE9D8,0x142342,0x105ACB,0xFFFFFF,0x0955DC],
        [0x36383E,0xF5F5F5,0x395ECE,0xFFFFFF,0x141064],
        [0x242C38,0xF2F5FC,0x396CB7,0xFFFFFF,0x154692],
        [0x28211D,0xFFDA58,0x781312,0xFFDA58,0x332921],
        [0x201E28,0xFFDA58,0x781312,0xFFDA58,0x33294A],
        [0x251E1A,0xFFDA58,0x781312,0xFFDA58,0x611812]
    ]
    let index: Int
    init(_ name: String) { index = Self.names.firstIndex(of: name) ?? 0 }
    var retro: Bool { (2...5).contains(index) || index == 10 }
    var xp: Bool { index == 9 || index == 11 }
    var surface: Color { color(0, Color(nsColor: .windowBackgroundColor)) }
    var ink: Color { color(1, .primary) }
    var title: Color { color(4, Color(nsColor: .windowBackgroundColor)) }
    var studioScheme: ColorScheme? { index == 0 ? nil : [2,8,9].contains(index) ? .light : .dark }
    var radius: CGFloat { retro ? 0 : (xp ? 6 : 14) }
    private func color(_ slot: Int, _ fallback: Color) -> Color {
        guard index > 0 else { return fallback }
        let n = Self.palettes[index-1][slot]
        return Color(red: Double(n >> 16)/255, green: Double((n >> 8) & 255)/255, blue: Double(n & 255)/255)
    }
    var text: Color { xp ? .white : color(1,.primary) }
    var accent: Color { color(2,.accentColor) }
    var onAccent: Color { color(3,.white) }
    var badge: Color { retro ? color(4,.blue) : accent.opacity(0.14) }
    var badgeText: Color { index >= 12 ? ink : retro || xp ? .white : index == 0 ? .primary : accent }
    var stop: Color { xp ? color(0,.white) : index == 0 ? .red : accent }
    var stopText: Color { xp ? color(1,.black) : onAccent }
    @ViewBuilder var background: some View {
        if index == 0 {
            RoundedRectangle(cornerRadius: radius).fill(.regularMaterial)
        } else if xp {
            RoundedRectangle(cornerRadius: radius).fill(color(4,.blue).gradient)
                .overlay(RoundedRectangle(cornerRadius: radius).strokeBorder(.white.opacity(0.4)))
        } else {
            RoundedRectangle(cornerRadius: radius).fill(color(0,.black))
                .overlay(RoundedRectangle(cornerRadius: radius).strokeBorder(text.opacity(0.22)))
                .overlay { if retro { Bevel() } }
        }
    }
}

struct Bevel: View {
    var inset = false
    var body: some View {
        Rectangle().strokeBorder(inset ? Color.black.opacity(0.85) : Color.white.opacity(0.7))
            .overlay(alignment: .bottom) { Rectangle().fill(inset ? Color.white : Color.black).frame(height: 1) }
            .overlay(alignment: .trailing) { Rectangle().fill(inset ? Color.white : Color.black).frame(width: 1) }
            .allowsHitTesting(false)
    }
}

struct DelayBar: View {
    @AppStorage("overlayAppearance") private var appearance = "System"
    let title: String
    let remaining: Int
    var body: some View {
        let theme = OverlayTheme(appearance)
        HStack {
            Label("\(title) in \(remaining)s", systemImage: "clock")
                .foregroundStyle(theme.badgeText).frame(maxWidth: .infinity, maxHeight: .infinity)
                .background(theme.badge, in: RoundedRectangle(cornerRadius: theme.radius/2))
            Text("Esc to cancel").foregroundStyle(theme.text).padding(.horizontal, 10)
        }.font(.headline).padding(5).frame(width: 312, height: 44).background(theme.background)
    }
}

// Keep the standard traffic lights and window gestures. Tint the transparent title area
// behind them using the same preference as the capture overlays.
struct StudioChrome: NSViewRepresentable {
    let theme: OverlayTheme
    var pinned: Bool? = nil
    final class Host: NSView {
        var tint = NSColor.windowBackgroundColor
        var pinned: Bool?
        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            apply()
        }
        func apply() {
            guard let window else { return }
            window.titlebarAppearsTransparent = true
            window.backgroundColor = tint
            if let pinned { window.level = pinned ? .floating : .normal }
        }
    }
    func makeNSView(context: Context) -> Host { Host() }
    func updateNSView(_ view: Host, context: Context) {
        view.tint = NSColor(theme.title)
        view.pinned = pinned
        view.apply()
    }
}

struct StudioButton: ButtonStyle {
    let theme: OverlayTheme
    var selected = false
    @Environment(\.isEnabled) private var enabled
    func makeBody(configuration: Configuration) -> some View {
        let down = selected || configuration.isPressed
        let shape = RoundedRectangle(cornerRadius: theme.retro ? 0 : 4)
        return configuration.label.padding(.horizontal, 6).frame(height: 26)
            .foregroundStyle(down ? theme.onAccent : theme.ink)
            .background((down ? theme.accent : theme.surface).gradient, in: shape)
            .overlay(shape.strokeBorder(down && theme.xp ? Color.orange : theme.ink.opacity(0.24)))
            .overlay { if theme.retro { Bevel(inset: down) } }
            .opacity(enabled ? 1 : 0.45)
    }
}
