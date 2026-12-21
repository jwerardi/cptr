import SwiftUI
import AppKit
import UniformTypeIdentifiers

@MainActor final class App: NSObject, NSApplicationDelegate, NSWindowDelegate {
    let keys = Shortcuts()
    private var item: NSStatusItem!
    private var settings: NSWindow?
    private var panel: CapturePanel?
    private var session: Session?
    private var recording = false
    private var recordingStatus: RecordingStatus?
    private var streamStarted = false
    private var finishing = false
    private var quitting = false
    private var recent: URL?
    private var editors: [URL:NSWindow] = [:]

    func applicationDidFinishLaunching(_ notification: Notification) {
        let prefs = UserDefaults.standard
        prefs.register(defaults: ["copy":true,"seconds":3,"delaySeconds":3])
        if prefs.object(forKey: "copyEdits") == nil { prefs.set(prefs.bool(forKey: "copy"), forKey: "copyEdits") }
        SaveNotifications.shared.install()
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        keys.run = { [weak self] in self?.performAction($0, forceCopy: $1) }
        keys.edit = { [weak self] in self?.editRecent() }
        keys.canEdit = { [weak self] in
            guard let self else { return false }
            return self.recent != nil && self.session == nil && self.panel == nil
        }
        keys.ready = { [weak self] in
            guard let self else { return false }
            return self.session == nil || self.recording
        }
        keys.enable()
        menu()
        if !keys.connected { preferences() }
    }
    func applicationWillTerminate(_ notification: Notification) { keys.disable() }
    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        guard session != nil else { return .terminateNow }
        quitting = true
        stop()
        return .terminateLater
    }
    func menu() {
        let m = NSMenu()
        func entry(_ title: String, _ symbol: String, _ selector: Selector, _ tag: Int = 0) {
            let row = m.addItem(withTitle: title, action: selector, keyEquivalent: "")
            row.image = NSImage(systemSymbolName: symbol, accessibilityDescription: nil)
            row.target = self
            row.tag = tag
        }
        item.button?.image = NSImage(systemSymbolName: recording ? "stop.circle.fill" : "viewfinder.circle", accessibilityDescription: "cptr")
        item.button?.contentTintColor = recording ? .systemRed : nil
        if recording {
            entry(finishing ? "Saving…" : "Stop recording", "stop.fill", #selector(stop))
        } else {
            for mode in [Action.toolbar] + Action.modes { entry(mode.name, mode.symbol, #selector(selectMode(_:)), mode.id) }
        }
        m.addItem(.separator())
        if recent != nil { entry("Edit last capture", "pencil", #selector(editRecent)) }
        entry("Open captures", "folder", #selector(openFolder))
        entry("Settings…", "gearshape", #selector(preferences))
        entry("Quit cptr", "power", #selector(quit))
        item.menu = m
    }
    @objc func quit() { NSApp.terminate(nil) }
    @objc func openFolder() {
        do {
            try FileManager.default.createDirectory(at: Files.folder, withIntermediateDirectories: true)
            NSWorkspace.shared.open(Files.folder)
        } catch { alert(error) }
    }
    @objc func selectMode(_ sender: NSMenuItem) {
        if let mode = Action(rawValue: sender.tag) { performAction(mode) }
    }
    @objc func preferences() {
        if settings == nil {
            let view = Preferences(keys: keys)
            let window = NSWindow(contentViewController: NSHostingController(rootView: view))
            window.title = "cptr Settings"
            window.styleMask = [.titled,.closable]
            window.isReleasedWhenClosed = false
            window.delegate = self
            window.center()
            settings = window
        }
        keys.enable()
        settings?.level = editors.values.contains(where: { $0.level == .floating }) ? .floating : .normal
        settings?.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }
    func applicationDidResignActive(_ notification: Notification) { keys.listening = nil }
    func windowDidResignKey(_ notification: Notification) { keys.listening = nil }
    func windowWillClose(_ notification: Notification) {
        guard let window = notification.object as? NSWindow else { return }
        editors = editors.filter { $0.value !== window }
        if window === settings { keys.listening = nil }
    }
    func alert(_ error: Error) {
        NSApp.activate(ignoringOtherApps: true)
        NSAlert(error: error).runModal()
    }
    private func floating(_ frame: CGRect) -> CapturePanel {
        let p = CapturePanel(contentRect: frame, styleMask: [.borderless,.nonactivatingPanel], backing: .buffered, defer: false)
        p.isOpaque = false
        p.backgroundColor = .clear
        p.level = .screenSaver
        p.collectionBehavior = [.canJoinAllSpaces,.fullScreenAuxiliary]
        p.hidesOnDeactivate = false
        p.isReleasedWhenClosed = false
        p.hasShadow = false
        return p
    }
    private func dismiss() { panel?.orderOut(nil); panel = nil }
    private var countdown: Task<Void, Never>?
    private func cancelCountdown() {
        countdown?.cancel()
        countdown = nil
        keys.cancelDelay = nil
        dismiss()
    }
    private func schedule(_ mode: Action, _ screen: NSScreen, _ rect: CGRect, _ forceCopy: Bool, _ microphone: Bool) {
        dismiss()
        let seconds = min(60, max(1, UserDefaults.standard.integer(forKey: "delaySeconds")))
        let p = floating(CGRect(x: screen.visibleFrame.midX - 156, y: screen.visibleFrame.maxY - 58, width: 312, height: 44))
        p.ignoresMouseEvents = true
        panel = p
        keys.cancelDelay = { [weak self] in self?.cancelCountdown() }
        countdown = Task { @MainActor in
            for left in (1...seconds).reversed() {
                guard !Task.isCancelled else { return }
                let title = mode.movie ? (microphone ? "REC + Mic" : "Recording") : "Screenshot"
                p.contentView = NSHostingView(rootView: DelayBar(title: title, remaining: left))
                p.orderFrontRegardless()
                do { try await Task.sleep(for: .seconds(1)) } catch { return }
            }
            self.keys.cancelDelay = nil
            self.countdown = nil
            self.capture(mode, screen, rect, forceCopy, microphone)
        }
    }
    func performAction(_ requested: Action, forceCopy: Bool = false) {
        if countdown != nil { cancelCountdown() }
        let action: Action = requested == .delayedPhoto ? .photoArea : requested == .delayedMovie ? .movieArea : requested
        let delayed = action != requested
        if session != nil {
            if action == .stop || action == .photoArea { stop() }
            return
        }
        guard action != .stop else { return }
        if !CGPreflightScreenCaptureAccess() { keys.disable(); preferences(); return }
        guard let screen = NSScreen.screens.first(where: { $0.frame.contains(NSEvent.mouseLocation) }) ?? NSScreen.main else { return }
        dismiss()
        let micDefault = UserDefaults.standard.bool(forKey: "microphone") && !(UserDefaults.standard.string(forKey: "microphoneID") ?? "").isEmpty
        if action == .photoScreen || action == .movieScreen {
            capture(action, screen, CGRect(origin: .zero, size: screen.frame.size), forceCopy, action.movie && micDefault)
            return
        }
        let p = floating(screen.frame)
        p.cancel = { [weak self] in self?.dismiss() }
        let bar = CaptureBar(mode: action == .toolbar ? .photoArea : action,
            quick: action != .toolbar, size: screen.frame.size, cancel: p.cancel,
            settings: { [weak self] in self?.dismiss(); self?.preferences() },
            microphone: micDefault,
            submit: { [weak self] mode, rect, microphone in
                if delayed { self?.schedule(mode, screen, rect, forceCopy, microphone) }
                else { self?.capture(mode, screen, rect, forceCopy, microphone) }
            })
        p.contentView = NSHostingView(rootView: bar)
        panel = p
        p.makeKeyAndOrderFront(nil)
    }
    func capture(_ mode: Action, _ screen: NSScreen, _ rect: CGRect, _ forceCopy: Bool, _ microphone: Bool) {
        guard session == nil else { return }
        dismiss()
        let inputID = microphone ? UserDefaults.standard.string(forKey: "microphoneID") : nil
        if microphone && (inputID ?? "").isEmpty { preferences(); return }
        let job = Session()
        session = job
        recording = mode.movie
        streamStarted = false
        finishing = false
        var omit: Int?
        if mode.movie {
            let status = RecordingStatus()
            recordingStatus = status
            let view = NSHostingView(rootView: StopBar(status: status, microphone: microphone) { [weak self] in self?.stop() })
            let size = view.fittingSize
            let p = floating(CGRect(x: screen.visibleFrame.midX - size.width / 2,
                                    y: screen.visibleFrame.maxY - size.height - 14, width: size.width, height: size.height))
            p.contentView = view
            p.isMovableByWindowBackground = true
            p.orderFrontRegardless()
            panel = p
            omit = p.windowNumber
            menu()
        }
        job.started = { [weak self] in
            guard let self else { return }
            self.recordingStatus?.start = Date()
            self.streamStarted = true
            if self.finishing { self.session?.stop() }
        }
        job.result = { [weak self] result in
            guard let self else { return }
            self.session = nil
            self.recording = false
            self.recordingStatus = nil
            self.finishing = false
            self.dismiss()
            switch result {
            case .success(let url):
                self.recent = url
                if forceCopy || UserDefaults.standard.bool(forKey: "copy") { Files.copy(url) }
                SaveNotifications.shared.post(url, edited: false)
                self.keys.armEdit()
            case .failure(is CancellationError): break
            case .failure(let error): self.alert(error)
            }
            self.menu()
            if self.quitting { NSApp.reply(toApplicationShouldTerminate: true) }
        }
        Task {
            try? await Task.sleep(nanoseconds: 160_000_000)
            await job.begin(screen: screen, rect: rect, movie: mode.movie, omit: omit, inputID: inputID)
        }
    }
    @objc func stop() {
        guard recording && !finishing else { return }
        finishing = true
        recordingStatus?.ended = Date()
        menu()
        if streamStarted { session?.stop() } else { session?.cancelStart() }
    }
    @objc func editRecent() {
        guard let url = recent else { return }
        openEditor(url)
    }
    private func pickCapture() {
        let panel = NSOpenPanel()
        panel.title = "Open an image or video in cptr"
        panel.allowedContentTypes = [.image, .movie]
        panel.canChooseDirectories = false
        let folder = Files.folder
        do { try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true) }
        catch { alert(error); return }
        panel.directoryURL = folder
        if panel.runModal() == .OK, let url = panel.url { openEditor(url) }
    }
    private func openEditor(_ file: URL) {
        let url = file.standardizedFileURL
        if editors[url] == nil {
            do {
                let editor = try Editor(url: url, preferences: { [weak self] in self?.preferences() },
                                        openFile: { [weak self] in self?.pickCapture() })
                let window = NSWindow(contentViewController: NSHostingController(rootView: editor))
                window.title = "cptr Markup   ·   " + url.lastPathComponent
                window.isReleasedWhenClosed = false
                window.delegate = self
                window.setContentSize(NSSize(width: 960, height: 670))
                window.center()
                editors[url] = window
            } catch { alert(error); return }
        }
        editors[url]?.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }
}

// AppKit starts on the main thread. Keep its weak delegate alive throughout the run loop.
MainActor.assumeIsolated {
    let application = NSApplication.shared
    let delegate = App()
    application.setActivationPolicy(.accessory)
    application.delegate = delegate
    withExtendedLifetime(delegate) { application.run() }
}
