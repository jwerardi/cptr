import AppKit
import ScreenCaptureKit
import AVFoundation

enum Files {
    static var folder: URL {
        UserDefaults.standard.url(forKey: "folder") ??
        FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0].appendingPathComponent("cptr")
    }
    static func next(_ ext: String, edited: Bool = false) throws -> URL {
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        let date = DateFormatter()
        date.dateFormat = "yyyy-MM-dd HH.mm.ss"
        let tag = edited ? " edited" : ""
        return folder.appendingPathComponent("cptr \(date.string(from: Date()))\(tag) \(UUID().uuidString.prefix(6)).\(ext)")
    }
    static func png(_ image: CGImage, to url: URL) throws {
        guard let data = NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:]) else {
            throw CocoaError(.fileWriteUnknown)
        }
        try data.write(to: url, options: .atomic)
    }
    static func temporaryMovie() throws -> URL {
        let folder = FileManager.default.temporaryDirectory.appendingPathComponent("cptr-clipboard", isDirectory: true)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        return folder.appendingPathComponent(UUID().uuidString + ".mp4")
    }
    static func pruneClipboardMovies(keeping current: URL) {
        let manager = FileManager.default
        let folder = current.deletingLastPathComponent()
        guard let files = try? manager.contentsOfDirectory(at: folder, includingPropertiesForKeys: [.contentModificationDateKey, .isRegularFileKey]) else { return }
        for file in files where file != current && file.pathExtension == "mp4" {
            guard UUID(uuidString: file.deletingPathExtension().lastPathComponent) != nil,
                  let info = try? file.resourceValues(forKeys: [.contentModificationDateKey, .isRegularFileKey]),
                  info.isRegularFile == true, let date = info.contentModificationDate,
                  date.timeIntervalSinceNow < -86400 else { continue }
            try? manager.removeItem(at: file)
        }
    }
    @discardableResult static func copy(_ url: URL) -> Bool {
        let board = NSPasteboard.general
        board.clearContents()
        if url.pathExtension == "png", let image = NSImage(contentsOf: url) {
            return board.writeObjects([image])
        } else { return board.writeObjects([url as NSURL]) }
    }
}

final class Session: NSObject, SCRecordingOutputDelegate, SCStreamDelegate {
    private var stream: SCStream?
    private var output: SCRecordingOutput?
    private var url: URL?
    private var finished = false
    var started: () -> Void = {}
    var result: (Result<URL, Error>) -> Void = { _ in }

    @MainActor func begin(screen: NSScreen, rect: CGRect, movie: Bool, omit: Int?) async {
        do {
            let content = try await SCShareableContent.excludingDesktopWindows(false, onScreenWindowsOnly: true)
            let number = screen.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber
            guard let display = content.displays.first(where: { $0.displayID == number?.uint32Value }) else {
                throw NSError(domain: "cptr", code: 1, userInfo: [NSLocalizedDescriptionKey:"The selected display disconnected."])
            }
            let hidden = content.windows.filter { Int($0.windowID) == omit }
            let filter = SCContentFilter(display: display, excludingWindows: hidden)
            let cfg = SCStreamConfiguration()
            cfg.sourceRect = rect
            let native = CGFloat(filter.pointPixelScale)
            let scale = movie ? min(native, 3840 / max(rect.width, rect.height)) : native
            cfg.width = max(2, Int(rect.width * scale))
            cfg.height = max(2, Int(rect.height * scale))
            cfg.showsCursor = movie
            if !movie {
                let image = try await SCScreenshotManager.captureImage(contentFilter: filter, configuration: cfg)
                let file = try Files.next("png")
                try await Task.detached { try Files.png(image, to: file) }.value
                complete(.success(file))
                return
            }
            cfg.width -= cfg.width % 2
            cfg.height -= cfg.height % 2
            cfg.minimumFrameInterval = CMTime(value: 1, timescale: 30)
            cfg.queueDepth = 4
            let recording = SCRecordingOutputConfiguration()
            let file = try Files.next("mp4")
            url = file
            recording.outputURL = file
            recording.outputFileType = .mp4
            recording.videoCodecType = .h264
            let sink = SCRecordingOutput(configuration: recording, delegate: self)
            let capture = SCStream(filter: filter, configuration: cfg, delegate: self)
            output = sink
            stream = capture
            try capture.addRecordingOutput(sink)
            try await capture.startCapture()
        } catch { complete(.failure(error)) }
    }
    func stop() {
        guard let stream else { return }
        stream.stopCapture { [weak self] error in
            if let error { DispatchQueue.main.async { self?.complete(.failure(error)) } }
        }
    }
    private func complete(_ value: Result<URL, Error>) {
        guard !finished else { return }
        finished = true
        stream = nil
        output = nil
        result(value)
    }
    func recordingOutputDidStartRecording(_ recordingOutput: SCRecordingOutput) {
        DispatchQueue.main.async { if !self.finished { self.started() } }
    }
    func recordingOutputDidFinishRecording(_ recordingOutput: SCRecordingOutput) {
        DispatchQueue.main.async { if let url = self.url { self.complete(.success(url)) } }
    }
    func recordingOutput(_ recordingOutput: SCRecordingOutput, didFailWithError error: Error) {
        DispatchQueue.main.async { self.stop(); self.complete(.failure(error)) }
    }
    func stream(_ stream: SCStream, didStopWithError error: Error) {
        DispatchQueue.main.async { self.complete(.failure(error)) }
    }
}
