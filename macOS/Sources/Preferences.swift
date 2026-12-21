import SwiftUI
import ServiceManagement
import AVFoundation

private struct MicrophoneSettings: View {
    @AppStorage("microphone") private var enabled = false
    @AppStorage("microphoneID") private var id = ""
    @AppStorage("microphoneName") private var name = ""
    @State private var devices: [AVCaptureDevice] = []
    private var available: Bool { devices.contains { $0.uniqueID == id } }
    private func refresh() {
        devices = Microphones.inputs
        if let device = devices.first(where: { $0.uniqueID == id }) { name = device.localizedName }
        if id.isEmpty { enabled = false }
    }
    var body: some View {
        HStack {
            Picker("Microphone", selection: $id) {
                Text(devices.isEmpty ? "No inputs found" : "Choose a microphone…").tag("")
                if !id.isEmpty && !available { Text("Unavailable — " + name).tag(id) }
                ForEach(devices, id: \.uniqueID) { device in
                    Text(device.localizedName).tag(device.uniqueID)
                }
            }.onChange(of: id) { _, value in
                name = devices.first(where: { $0.uniqueID == value })?.localizedName ?? ""
                if value.isEmpty { enabled = false }
            }
            Button("Refresh") { refresh() }
        }.onAppear { refresh() }
        Toggle("Use microphone by default", isOn: $enabled).disabled(!available && !enabled)
    }
}

struct Preferences: View {
    @ObservedObject var keys: Shortcuts
    @AppStorage("copy") var autoCopy = true
    @AppStorage("copyEdits") var copyEdits = true
    @AppStorage("delaySeconds") var delaySeconds = 3
    @AppStorage("seconds") var seconds = 3
    @AppStorage("overlayAppearance") private var appearance = "System"
    @State var folder = Files.folder
    @State var login = SMAppService.mainApp.status == .enabled
    @State var issue = ""
    var body: some View {
        let theme = OverlayTheme(appearance)
        Form {
            Section("Access") {
                HStack {
                    Label(keys.connected ? "Global shortcuts active" : "Permissions required", systemImage: keys.connected ? "checkmark.circle.fill" : "lock")
                    Spacer()
                    Button("Check access") { keys.disable(); keys.enable(prompt: true) }
                }
                if !keys.connected {
                    Text("Allow Screen & System Audio Recording and Accessibility in System Settings → Privacy & Security. Then quit and reopen cptr.").font(.callout)
                }
                Toggle("Use cptr for ⇧⌘3, ⇧⌘4 and ⇧⌘5 while running", isOn: $keys.takeover)
                Text("Also handles ⌃⇧⌘3 and ⌃⇧⌘4 for clipboard captures. Quit cptr to release the keys.").font(.caption)
            }
            Section("Captures") {
                Picker("Appearance", selection: $appearance) {
                    ForEach(OverlayTheme.names, id: \.self) { Text($0).tag($0) }
                }
                HStack {
                    Text(folder.path).lineLimit(1).truncationMode(.middle)
                    Spacer()
                    Button("Choose…", systemImage: "folder") {
                        let chooser = NSOpenPanel()
                        chooser.canChooseFiles = false
                        chooser.canChooseDirectories = true
                        chooser.canCreateDirectories = true
                        if chooser.runModal() == .OK, let url = chooser.url {
                            folder = url
                            UserDefaults.standard.set(url, forKey: "folder")
                        }
                    }
                }
                MicrophoneSettings()
                Toggle("Copy screenshots and recordings to the clipboard", isOn: $autoCopy)
                Toggle("Copy edited images and videos to the clipboard", isOn: $copyEdits)
                Toggle("Start at login", isOn: SwiftUI.Binding<Bool>(get: { login }, set: { value in
                    do {
                        if value { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
                        login = SMAppService.mainApp.status == .enabled
                        issue = login == value ? "" : "Review Login Items in System Settings."
                    } catch { issue = error.localizedDescription }
                }))
                if !issue.isEmpty { Text(issue) }
            }
            Section("Shortcuts") {
                Stepper("Hold modifiers for \(seconds) s", value: $seconds, in: 1...10)
                Stepper("Capture delay: \(delaySeconds) s", value: $delaySeconds, in: 1...60)
                ForEach(Action.allCases) { action in
                    HStack {
                        Label(action.name, systemImage: action.symbol)
                        Spacer()
                        Button(keys.listening == action ? "Press keys…" : keys.bindings[action.id]?.label ?? "Set shortcut") {
                            keys.message = ""
                            keys.listening = action
                        }.disabled(!keys.connected)
                    }
                }
                Text(keys.message.isEmpty ? "Double-tap the edit key within a minute of saving a capture. Click a shortcut to change it. Use two modifiers for the bar. Delete clears a binding and Esc cancels. Capture region also stops recording." : keys.message).font(.caption)
                Button("Restore shortcuts", systemImage: "arrow.counterclockwise") {
                    keys.listening = nil
                    keys.bindings = ShortcutBinding.defaults
                    seconds = 3
                    delaySeconds = 3
                }
            }
        }.formStyle(.grouped).frame(width: 530, height: 690)
            .background(StudioChrome(theme: theme))
            .preferredColorScheme(theme.studioScheme)
            .tint(theme.accent)
    }
}
