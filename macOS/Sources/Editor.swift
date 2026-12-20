import SwiftUI
import AVKit
import CoreImage

private struct Mark: Identifiable {
    let id = UUID()
    var points: [CGPoint]
    let tool: String
    let color: NSColor
    let width: CGFloat
    let text: String
    var start: Double
    var end: Double
    var sticker: NSImage?
    var page: CGSize = .zero
    var stickerRect: CGRect? {
        guard let sticker, let first = points.first, let last = points.last else { return nil }
        return Stickers.placement(sticker.size, page, first, last)
    }

    func draw() {
        if let sticker, let rect = stickerRect {
            sticker.draw(in: rect, from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
            return
        }
        guard let first = points.first, let last = points.last else { return }
        let box = CGRect(x: first.x, y: first.y, width: last.x-first.x, height: last.y-first.y).standardized
        let path = NSBezierPath()
        path.lineWidth = width
        path.lineCapStyle = .round
        path.lineJoinStyle = .round
        color.setStroke()
        switch tool {
        case "Text":
            (text as NSString).draw(at: first, withAttributes: [.foregroundColor: color, .font: NSFont.boldSystemFont(ofSize: width * 5 + 12)])
            return
        case "Box": path.append(NSBezierPath(rect: box))
        case "Oval": path.append(NSBezierPath(ovalIn: box))
        case "Arrow":
            path.move(to: first)
            path.line(to: last)
            let a = atan2(last.y-first.y, last.x-first.x)
            for angle in [a-0.52, a+0.52] {
                path.move(to: last)
                path.line(to: CGPoint(x: last.x-cos(angle)*(width*3+10), y: last.y-sin(angle)*(width*3+10)))
            }
        default:
            if tool == "Highlight" {
                color.withAlphaComponent(0.38).setStroke()
                path.lineWidth = width * 4
            }
            path.move(to: first)
            for point in points.dropFirst() { path.line(to: point) }
        }
        path.stroke()
    }

    // Rasterize only the area touched by a mark, even for 4K captures.
    func layer(in pixels: CGSize) throws -> CIImage {
        guard let first = points.first else { throw CocoaError(.fileWriteUnknown) }
        var area = CGRect(origin: first, size: CGSize(width: 1, height: 1))
        if let rect = stickerRect {
            area = rect
        } else if tool == "Text" {
            area.size = (text as NSString).size(withAttributes: [.font: NSFont.boldSystemFont(ofSize: width * 5 + 12)])
        } else {
            for point in points { area = area.union(CGRect(origin: point, size: CGSize(width: 1, height: 1))) }
        }
        let pad = width * 4 + 12
        area = area.insetBy(dx: -pad, dy: -pad).integral.intersection(CGRect(origin: .zero, size: pixels))
        guard !area.isEmpty, let cg = Mark.render([self], size: area.size, offset: area.origin) else {
            throw CocoaError(.fileWriteUnknown)
        }
        return CIImage(cgImage: cg).transformed(by: CGAffineTransform(translationX: area.minX, y: pixels.height - area.maxY))
    }

    static func render(_ marks: [Mark], size: CGSize, base: NSImage? = nil, offset: CGPoint = .zero) -> CGImage? {
        guard let bitmap = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: Int(size.width), pixelsHigh: Int(size.height),
            bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB,
            bytesPerRow: 0, bitsPerPixel: 32), let ctx = NSGraphicsContext(bitmapImageRep: bitmap) else { return nil }
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }
        ctx.cgContext.clear(CGRect(origin: .zero, size: size))
        ctx.cgContext.translateBy(x: -offset.x, y: size.height + offset.y)
        ctx.cgContext.scaleBy(x: 1, y: -1)
        NSGraphicsContext.current = NSGraphicsContext(cgContext: ctx.cgContext, flipped: true)
        base?.draw(in: CGRect(origin: .zero, size: size), from: .zero, operation: .copy, fraction: 1, respectFlipped: true, hints: nil)
        for mark in marks { mark.draw() }
        return bitmap.cgImage
    }
}

private struct Ink: NSViewRepresentable {
    let marks: [Mark]
    let pixels: CGSize
    final class Surface: NSView {
        override var isFlipped: Bool { true }
        var marks = [Mark]()
        var pixels = CGSize.zero
        override func draw(_ dirtyRect: NSRect) {
            guard pixels.width > 0 else { return }
            NSGraphicsContext.current?.cgContext.scaleBy(x: bounds.width / pixels.width, y: bounds.height / pixels.height)
            for mark in marks { mark.draw() }
        }
    }
    func makeNSView(context: Context) -> Surface { Surface() }
    func updateNSView(_ view: Surface, context: Context) {
        view.marks = marks
        view.pixels = pixels
        view.needsDisplay = true
    }
}

struct Editor: View {
    private let photo: NSImage?
    private let player: AVPlayer?
    private let pixels: CGSize
    private let duration: Double
    private let tools = ["Pen","Highlight","Arrow","Box","Oval","Text"]
    private let icons = ["pencil","highlighter","arrow.up.right","rectangle","oval","textformat"]
    @State private var marks = [Mark]()
    @State private var undone = [Mark]()
    @State private var draft: Mark?
    @State private var tool = 0
    @State private var pickerOpen = false
    @State private var sticker: NSImage?
    @State private var color = Color.red
    @State private var width = 6.0
    @State private var text = "Text"
    @State private var time = 0.0
    @State private var playing = false
    @State private var busy = false
    @State private var notice = ""
    @State private var selected: UUID?
    @State private var observer: Any?

    init(url: URL) throws {
        if url.pathExtension == "png", let image = NSImage(contentsOf: url), let rep = image.representations.first {
            photo = image
            pixels = CGSize(width: rep.pixelsWide, height: rep.pixelsHigh)
            player = nil
            duration = 1
        } else {
            let asset = AVURLAsset(url: url)
            guard let track = asset.tracks(withMediaType: .video).first, asset.duration.seconds.isFinite,
                  asset.duration.seconds > 0 else { throw CocoaError(.fileReadCorruptFile) }
            photo = nil
            pixels = track.naturalSize
            player = AVPlayer(playerItem: AVPlayerItem(asset: asset))
            duration = asset.duration.seconds
        }
    }
    var body: some View {
        VStack(spacing: 12) {
            HStack {
                ForEach(tools.indices, id: \.self) { index in
                    Button { sticker = nil; tool = index } label: { Label(tools[index], systemImage: icons[index]) }
                        .foregroundStyle(sticker == nil && tool == index ? Color.accentColor : Color.primary)
                }
                Button("Stickers", systemImage: "face.smiling") { player?.pause(); pickerOpen = true }
                    .foregroundStyle(sticker != nil ? Color.accentColor : Color.primary)
                    .popover(isPresented: $pickerOpen) {
                        StickerPicker { image in
                            sticker = image
                            pickerOpen = false
                            notice = "Click to place or drag from the center to size."
                        }
                    }
                ColorPicker("Color", selection: $color, supportsOpacity: false).labelsHidden().disabled(sticker != nil)
                Picker("Width", selection: $width) {
                    ForEach([2,4,6,8,12,16,24], id: \.self) { n in Text("\(n) px").tag(Double(n)) }
                }.labelsHidden().frame(width: 82).disabled(sticker != nil)
            }
            if sticker == nil && tool == 5 { TextField("Annotation", text: $text) }
            GeometryReader { geo in
                let scale = max(0.001, min(geo.size.width / pixels.width, geo.size.height / pixels.height))
                ZStack {
                    if let photo { Image(nsImage: photo).resizable() }
                    if let player { VideoPlayer(player: player).allowsHitTesting(false) }
                    Ink(marks: marks.filter { time >= $0.start && time <= $0.end } + (draft.map { [$0] } ?? []), pixels: pixels)
                        .contentShape(Rectangle())
                        .gesture(stroke(scale))
                }.frame(width: pixels.width * scale, height: pixels.height * scale)
                    .dropDestination(for: URL.self) { urls, point in
                        player?.pause()
                        do {
                            let image = try Stickers.store(urls)
                            sticker = image
                            let location = CGPoint(x: point.x/scale, y: point.y/scale)
                            let mark = Mark(points: [location], tool: "Sticker", color: .clear, width: 0, text: "",
                                            start: min(time, max(0,duration-0.1)), end: duration, sticker: image, page: pixels)
                            marks.append(mark)
                            selected = mark.id
                            undone.removeAll()
                            notice = "Added to My stickers."
                            return true
                        } catch {
                            notice = "Couldn’t import that picture."
                            return false
                        }
                    }
                    .clipped().frame(maxWidth: .infinity, maxHeight: .infinity)
            }.background(Color.black)
            if let player { timing(player) }
            HStack {
                Button("Undo", systemImage: "arrow.uturn.backward") {
                    if let m = marks.popLast() { undone.append(m); selected = marks.last?.id }
                }.disabled(marks.isEmpty).keyboardShortcut("z")
                Button("Redo", systemImage: "arrow.uturn.forward") {
                    if let m = undone.popLast() { marks.append(m); selected = m.id }
                }.disabled(undone.isEmpty).keyboardShortcut("z", modifiers: [.command,.shift])
                Spacer()
                Text(notice).lineLimit(2).font(.caption)
                Button("Save a copy", systemImage: "square.and.arrow.down") { save() }
                    .buttonStyle(.borderedProminent).disabled(busy)
            }
        }.padding().frame(minWidth: 950, minHeight: 480)
        .onAppear {
            if let player, observer == nil {
                observer = player.addPeriodicTimeObserver(forInterval: CMTime(value: 1,timescale: 30), queue: .main) { value in
                    time = min(duration, max(0, value.seconds))
                    playing = player.rate != 0
                }
            }
        }.onDisappear {
            player?.pause()
            if let observer { player?.removeTimeObserver(observer); self.observer = nil }
        }
    }
    private func stroke(_ scale: CGFloat) -> some Gesture {
        DragGesture(minimumDistance: 0).onChanged { drag in
            let pt = CGPoint(x: drag.location.x / scale, y: drag.location.y / scale)
            if draft == nil {
                player?.pause()
                draft = Mark(points: [pt], tool: sticker == nil ? tools[tool] : "Sticker", color: NSColor(color), width: width, text: text,
                             start: min(time, max(0,duration-0.1)), end: duration, sticker: sticker, page: pixels)
            } else { draft?.points.append(pt) }
        }.onEnded { _ in
            if let draft { marks.append(draft); selected = draft.id; undone.removeAll() }
            draft = nil
        }
    }
    private func timing(_ p: AVPlayer) -> some View {
        VStack {
            HStack {
                Button(playing ? "Pause" : "Play", systemImage: playing ? "pause.fill" : "play.fill") {
                    if playing { p.pause() } else {
                        if time >= duration - 0.03 { p.seek(to: .zero) }
                        p.play()
                    }
                }
                Slider(value: SwiftUI.Binding(get: { time }, set: { value in
                    p.pause()
                    time = value
                    p.seek(to: CMTime(seconds: value, preferredTimescale: 600), toleranceBefore: .zero, toleranceAfter: .zero)
                }), in: 0...duration)
                Text(String(format: "%.2f / %.2f s", time, duration)).monospacedDigit()
            }
            if let i = marks.firstIndex(where: { $0.id == selected }) {
                HStack {
                    Menu("Annotation \(i+1) · \(marks[i].tool)") {
                        ForEach(marks.indices, id: \.self) { j in Button("\(j+1) · \(marks[j].tool)") { selected = marks[j].id } }
                    }.frame(width: 190)
                    Text(String(format: "%.2f – %.2f s", marks[i].start, marks[i].end)).monospacedDigit()
                    Button("Set in", systemImage: "arrow.right.to.line") { marks[i].start = time }.disabled(time >= marks[i].end)
                    Button("Set out", systemImage: "arrow.left.to.line") { marks[i].end = time }.disabled(time <= marks[i].start)
                }
            }
        }
    }
    private func save() {
        player?.pause()
        do {
            let file = try Files.next(photo == nil ? "mp4" : "png", edited: true)
            if let photo {
                guard let image = Mark.render(marks, size: pixels, base: photo) else { throw CocoaError(.fileWriteUnknown) }
                try Files.png(image, to: file)
                done(file)
                return
            }
            guard let asset = player?.currentItem?.asset,
                  let export = AVAssetExportSession(asset: asset, presetName: AVAssetExportPresetHighestQuality)
            else { throw CocoaError(.fileWriteUnknown) }
            let overlays = try marks.map { mark -> (Double,Double,CIImage) in
                return (mark.start, mark.end, try mark.layer(in: pixels))
            }
            export.videoComposition = AVVideoComposition(asset: asset, applyingCIFiltersWithHandler: { request in
                var frame = request.sourceImage
                let t = request.compositionTime.seconds
                for (start,end,ink) in overlays where t >= start && t <= end { frame = ink.composited(over: frame) }
                request.finish(with: frame, context: nil)
            })
            export.outputURL = file
            export.outputFileType = .mp4
            busy = true
            notice = "Exporting…"
            export.exportAsynchronously {
                DispatchQueue.main.async {
                    busy = false
                    if export.status == .completed { done(file) }
                    else { notice = export.error?.localizedDescription ?? "Export cancelled" }
                }
            }
        } catch { notice = error.localizedDescription }
    }
    private func done(_ url: URL) {
        if UserDefaults.standard.bool(forKey: "copyEdits") { Files.copy(url) }
        SaveNotifications.shared.post(url, edited: true)
        notice = "Saved " + url.lastPathComponent
    }
}
