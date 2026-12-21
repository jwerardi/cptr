import AppKit
import Combine
import ApplicationServices

enum Action: Int, CaseIterable, Identifiable {
    case toolbar, photoArea, photoScreen, movieArea, movieScreen, stop, editLast, delayedPhoto, delayedMovie
    var id: Int { rawValue }
    var name: String { ["Capture bar", "Capture region", "Capture display", "Record region", "Record display", "Stop recording", "Edit last (double-tap)", "Delayed screenshot", "Delayed recording"][id] }
    var symbol: String { ["rectangle.3.group", "viewfinder", "display", "video", "video.fill", "stop.fill", "pencil", "timer", "timer"][id] }
    var movie: Bool { self == .movieArea || self == .movieScreen }
    var region: Bool { self == .movieArea || self == .photoArea }
    static let modes: [Action] = [.photoArea, .photoScreen, .movieArea, .movieScreen]
}

struct ShortcutBinding: Codable, Equatable {
    let key: Int
    let mods: UInt64
    let label: String
    static let mask: CGEventFlags = [.maskCommand, .maskAlternate, .maskShift, .maskControl]
    static let shiftOption = CGEventFlags.maskShift.union(.maskAlternate).rawValue
    static let delayedMods = shiftOption | CGEventFlags.maskControl.rawValue
    static let defaults: [ShortcutBinding?] = [ShortcutBinding(key: -1, mods: shiftOption, label: "⇧⌥"),
                           ShortcutBinding(key: 21, mods: shiftOption, label: "⇧⌥4"), nil,
                           ShortcutBinding(key: 23, mods: shiftOption, label: "⇧⌥5"), nil,
                           ShortcutBinding(key: 1, mods: shiftOption, label: "⇧⌥S"),
                           ShortcutBinding(key: 14, mods: shiftOption, label: "⇧⌥E"),
                           ShortcutBinding(key: 21, mods: delayedMods, label: "⌃⇧⌥4"),
                           ShortcutBinding(key: 23, mods: delayedMods, label: "⌃⇧⌥5")]
    static func native(_ key: Int, _ mods: UInt64) -> Action? {
        let normal: CGEventFlags = [.maskShift, .maskCommand]
        guard mods == normal.rawValue || mods == normal.union(.maskControl).rawValue else { return nil }
        switch key {
        case 20: return .photoScreen
        case 21: return .photoArea
        case 23: return mods == normal.rawValue ? .toolbar : nil
        default: return nil
        }
    }
}

final class Shortcuts: ObservableObject {
    @Published var bindings: [ShortcutBinding?] = ShortcutBinding.defaults {
        didSet {
            firstEdit = nil
            UserDefaults.standard.set(try? JSONEncoder().encode(bindings), forKey: "bindings")
            UserDefaults.standard.set(2, forKey: "editBindingVersion")
        }
    }
    @Published var takeover = UserDefaults.standard.object(forKey: "redirect") as? Bool ?? true {
        didSet { UserDefaults.standard.set(takeover, forKey: "redirect") }
    }
    @Published var connected = false
    @Published var listening: Action?
    @Published var message = ""
    private var port: CFMachPort?
    private var source: CFRunLoopSource?
    private var held: Timer?
    private var previous: UInt64 = 0
    private var consumed = Set<Int>()
    private var editUntil = 0.0, firstP = 0.0
    private var recentUntil = -1.0
    private var firstEdit: Double?
    var canEdit: () -> Bool = { false }
    var run: (Action, Bool) -> Void = { _,_ in }
    var edit: () -> Void = {}
    var cancelDelay: (() -> Void)?
    var ready: () -> Bool = { false }

    init() {
        if let data = UserDefaults.standard.data(forKey: "bindings"),
           let saved = try? JSONDecoder().decode([ShortcutBinding?].self, from: data),
           (Action.editLast.id...Action.allCases.count).contains(saved.count) {
            let i = Action.editLast.id
            let used = saved.prefix(i).contains { $0?.key == 14 && $0?.mods == ShortcutBinding.shiftOption }
            var updated = saved
            if saved.count == i {
                updated.append(used ? nil : ShortcutBinding.defaults[i])
            } else {
                if !used && UserDefaults.standard.integer(forKey: "editBindingVersion") < 2 &&
                    saved[i]?.key == 35 && saved[i]?.mods == ShortcutBinding.shiftOption {
                    updated[i] = ShortcutBinding.defaults[i]
                }
            }
            for candidate in ShortcutBinding.defaults.dropFirst(updated.count) {
                let taken = updated.contains { $0?.key == candidate?.key && $0?.mods == candidate?.mods }
                updated.append(taken ? nil : candidate)
            }
            bindings = updated
        }
    }
    func enable(prompt: Bool = false) {
        if port != nil { return }
        if prompt {
            let opts = ["AXTrustedCheckOptionPrompt": true] as CFDictionary
            _ = AXIsProcessTrustedWithOptions(opts)
            if !CGPreflightScreenCaptureAccess() { _ = CGRequestScreenCaptureAccess() }
        }
        guard AXIsProcessTrusted(), CGPreflightScreenCaptureAccess() else { return }
        let mask = [CGEventType.keyDown, .keyUp, .flagsChanged].reduce(CGEventMask(0)) { $0 | (1 << $1.rawValue) }
        guard let tap = CGEvent.tapCreate(tap: .cgSessionEventTap, place: .headInsertEventTap,
            options: .defaultTap, eventsOfInterest: mask, callback: { _, kind, event, data in
                let keys = Unmanaged<Shortcuts>.fromOpaque(data!).takeUnretainedValue()
                if kind == .tapDisabledByTimeout || kind == .tapDisabledByUserInput {
                    keys.cancelHold()
                    keys.consumed.removeAll()
                    if let tap = keys.port { CGEvent.tapEnable(tap: tap, enable: true) }
                } else if keys.handle(kind, event) { return nil }
                return Unmanaged.passUnretained(event)
            }, userInfo: Unmanaged.passUnretained(self).toOpaque()) else { return }
        port = tap
        source = CFMachPortCreateRunLoopSource(nil, tap, 0)
        CFRunLoopAddSource(CFRunLoopGetMain(), source, .commonModes)
        CGEvent.tapEnable(tap: tap, enable: true)
        connected = true
    }
    func disable() {
        cancelHold()
        if let port { CFMachPortInvalidate(port) }
        if let source { CFRunLoopRemoveSource(CFRunLoopGetMain(), source, .commonModes) }
        listening = nil
        port = nil
        source = nil
        consumed.removeAll()
        connected = false
    }
    func armEdit() {
        let now = ProcessInfo.processInfo.systemUptime
        editUntil = now + 5
        recentUntil = now + 60
        firstP = 0
        firstEdit = nil
    }
    func cancelHold() { held?.invalidate(); held = nil }
    private func handle(_ kind: CGEventType, _ event: CGEvent) -> Bool {
        let key = Int(event.getIntegerValueField(.keyboardEventKeycode))
        let mods = event.flags.intersection(ShortcutBinding.mask).rawValue
        if kind == .keyUp { return consumed.remove(key) != nil }
        if kind == .flagsChanged {
            if previous == mods { return false }
            previous = mods
            cancelHold()
            if listening == .toolbar, mods.nonzeroBitCount >= 2 {
                assign(.toolbar, -1, mods, event)
            } else if listening == nil, let b = bindings[0], b.mods == mods {
                let seconds = UserDefaults.standard.integer(forKey: "seconds")
                held = Timer.scheduledTimer(withTimeInterval: Double(seconds > 0 ? seconds : 3), repeats: false) { [weak self] _ in
                    guard let self, self.ready(), self.listening == nil else { return }
                    self.run(.toolbar, false)
                }
            }
            return false
        }
        cancelHold()
        if consumed.contains(key) { return true }
        if event.getIntegerValueField(.keyboardEventAutorepeat) != 0 { return false }
        if key == 53, let cancelDelay {
            cancelDelay()
            consumed.insert(key)
            return true
        }
        if let action = listening {
            if key == 53 { listening = nil }
            else if key == 51 { bindings[action.id] = nil; listening = nil }
            else if action != .toolbar { assign(action, key, mods, event) }
            consumed.insert(key)
            return true
        }
        guard ready() else { firstEdit = nil; return false }
        let now = ProcessInfo.processInfo.systemUptime
        if let b = bindings[Action.editLast.id], key == b.key, mods == b.mods,
           now <= recentUntil, canEdit() {
            editUntil = 0
            if let first = firstEdit, now - first <= 0.6 {
                firstEdit = nil
                DispatchQueue.main.async { self.edit() }
            } else { firstEdit = now }
            consumed.insert(key)
            return true
        }
        firstEdit = nil
        if key == 35 && mods == 0 && now <= editUntil {
            if now - firstP <= 0.6 && firstP > 0 {
                editUntil = 0
                DispatchQueue.main.async { self.edit() }
            } else { firstP = now }
            consumed.insert(key)
            return true
        }
        editUntil = 0
        let native = takeover ? ShortcutBinding.native(key, mods) : nil
        let custom = Action.allCases.first { $0 != .editLast && bindings[$0.id]?.key == key && bindings[$0.id]?.mods == mods }
        guard let action = native ?? custom else { return false }
        guard CGPreflightScreenCaptureAccess() else { return false }
        consumed.insert(key)
        let copy = native != nil && event.flags.contains(.maskControl)
        DispatchQueue.main.async { self.run(action, copy) }
        return true
    }
    private func assign(_ action: Action, _ key: Int, _ mods: UInt64, _ event: CGEvent) {
        guard mods != 0, ShortcutBinding.native(key, mods) == nil,
              !Action.allCases.contains(where: { $0 != action && bindings[$0.id]?.key == key && bindings[$0.id]?.mods == mods })
        else { message = "Use a unique shortcut with a modifier. Apple screenshot keys are reserved."; return }
        let flags = CGEventFlags(rawValue: mods)
        var label = ""
        for (flag, glyph) in [(CGEventFlags.maskControl,"⌃"),(.maskShift,"⇧"),(.maskAlternate,"⌥"),(.maskCommand,"⌘")] {
            if flags.contains(flag) { label += glyph }
        }
        if key >= 0 {
            let chars = NSEvent(cgEvent: event)?.charactersIgnoringModifiers?.uppercased() ?? ""
            label += chars.isEmpty ? "Key \(key)" : chars
        }
        bindings[action.id] = ShortcutBinding(key: key, mods: mods, label: label)
        message = ""
        listening = nil
    }
}
