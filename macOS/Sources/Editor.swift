import SwiftUI
import AVKit
import CoreImage
import UniformTypeIdentifiers

struct Mark: Identifiable {
    let id = UUID()
    var points: [CGPoint]
    let tool: String
    let color: NSColor
    var width: CGFloat
    let text: String
    var start: Double
    var end: Double
    var sticker: NSImage?
    var page: CGSize = .zero
    var order = 0
    var placed: CGRect?
    var angle: CGFloat = 0
    var resizedFont: CGFloat?
    var fontPixels: CGFloat { resizedFont ?? (width * 5 + 12) }
    var stickerRect: CGRect? {
        if let placed { return placed }
        guard let sticker, let first = points.first, let last = points.last else { return nil }
        return Stickers.placement(sticker.size, page, first, last)
    }

    func draw() {
        if let sticker, let rect = stickerRect {
            NSGraphicsContext.saveGraphicsState()
            defer { NSGraphicsContext.restoreGraphicsState() }
            NSGraphicsContext.current?.cgContext.concatenate(stickerTransform)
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
            (text as NSString).draw(at: first, withAttributes: [.foregroundColor: color, .font: NSFont.boldSystemFont(ofSize: fontPixels)])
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
            if points.allSatisfy({ $0 == first }) {
                (tool == "Highlight" ? color.withAlphaComponent(0.38) : color).setFill()
                let r = path.lineWidth/2
                NSBezierPath(ovalIn: CGRect(x:first.x-r,y:first.y-r,width:r*2,height:r*2)).fill()
                return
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
            area = rect.applying(stickerTransform)
        } else if tool == "Text" {
            area.size = (text as NSString).size(withAttributes: [.font: NSFont.boldSystemFont(ofSize: fontPixels)])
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
    let selected: UUID?
    let deleteSelection: (() -> Void)?
    let pointer: (CGPoint, NSEvent.ModifierFlags, Int, CGFloat) -> Void
    final class Surface: NSView {
        var selected: UUID? {
            didSet { if selected != oldValue { firstD = nil } }
        }
        var deleteSelection: (() -> Void)?
        private var monitor: Any?
        private var firstD: TimeInterval?
        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            if let monitor { NSEvent.removeMonitor(monitor); self.monitor = nil }
            NotificationCenter.default.removeObserver(self, name: NSWindow.didResignKeyNotification, object: nil)
            firstD = nil
            guard let window else { return }
            NotificationCenter.default.addObserver(self, selector: #selector(cancelPair(_:)),
                name: NSWindow.didResignKeyNotification, object: window)
            monitor = NSEvent.addLocalMonitorForEvents(matching: [.keyDown, .flagsChanged, .leftMouseDown, .rightMouseDown]) { [weak self] event in
                guard let self else { return event }
                return self.handleKey(event)
            }
        }
        @objc private func cancelPair(_ notification: Notification) { firstD = nil }
        private func handleKey(_ event: NSEvent) -> NSEvent? {
            let previous = firstD
            firstD = nil
            guard event.type == .keyDown, let window, window.isKeyWindow, event.window === window,
                  !(window.firstResponder is NSTextView), let deleteSelection,
                  event.modifierFlags.intersection([.control, .command, .option, .shift]).isEmpty else { return event }
            if event.keyCode == 51 || event.keyCode == 117 {
                if !event.isARepeat { deleteSelection() }
                return nil
            }
            guard event.charactersIgnoringModifiers?.lowercased() == "d" else { return event }
            if !event.isARepeat {
                if let previous, event.timestamp - previous <= 0.6 { deleteSelection() }
                else { firstD = event.timestamp }
            }
            return nil
        }
        var pointer: ((CGPoint, NSEvent.ModifierFlags, Int, CGFloat) -> Void)?
        private func send(_ event: NSEvent, _ phase: Int) {
            guard bounds.width > 0, pixels.width > 0 else { return }
            let p = convert(event.locationInWindow, from: nil)
            let scale = bounds.width/pixels.width
            let pt = CGPoint(x: min(pixels.width,max(0,p.x/scale)), y: min(pixels.height,max(0,p.y/scale)))
            let raw = CGPoint(x: p.x/scale, y: p.y/scale)
            pointer?(phase == 0 ? pt : raw,event.modifierFlags,phase,scale)
        }
        override func mouseDown(with event: NSEvent) {
            if window?.firstResponder is NSTextView { window?.makeFirstResponder(nil) }
            send(event,0)
        }
        override func mouseDragged(with event: NSEvent) { send(event,1) }
        override func mouseUp(with event: NSEvent) { send(event,2) }
        override func rightMouseDown(with event: NSEvent) {
            if event.modifierFlags.contains(.control) { send(event,0) }
        }
        override func rightMouseDragged(with event: NSEvent) { send(event,1) }
        override func rightMouseUp(with event: NSEvent) { send(event,2) }
        override var isFlipped: Bool { true }
        var marks = [Mark]()
        var pixels = CGSize.zero
        override func draw(_ dirtyRect: NSRect) {
            guard pixels.width > 0 else { return }
            NSGraphicsContext.current?.cgContext.scaleBy(x: bounds.width / pixels.width, y: bounds.height / pixels.height)
            for mark in marks { mark.draw() }
            marks.first { $0.id == selected }?.outline(scale: bounds.width/pixels.width)
        }
    }
    func makeNSView(context: Context) -> Surface { Surface() }
    func updateNSView(_ view: Surface, context: Context) {
        view.pointer = pointer
        view.selected = selected
        view.deleteSelection = deleteSelection
        view.marks = marks
        view.pixels = pixels
        view.needsDisplay = true
    }
}

private struct ClipEdit {
    var start = 0.0
    var end: Double
    var gaps = [Range<Double>]()
    var crop: CGRect?
    var kept: [Range<Double>] {
        var spans = [Range<Double>]()
        var cursor = start
        for gap in gaps.sorted(by: { $0.lowerBound < $1.lowerBound }) {
            if gap.lowerBound >= end { break }
            if cursor < gap.lowerBound { spans.append(cursor..<gap.lowerBound) }
            cursor = max(cursor, gap.upperBound)
        }
        if cursor < end { spans.append(cursor..<end) }
        return spans
    }
    var length: Double { kept.reduce(0) { $0 + ($1.upperBound - $1.lowerBound) } }
    func next(_ time: Double) -> Double? {
        guard let span = kept.first(where: { $0.upperBound > time }) else { return nil }
        return max(span.lowerBound, time)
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
    private struct Snapshot { let marks: [Mark]; let clip: ClipEdit }
    private var snapshot: Snapshot { Snapshot(marks: marks, clip: clip) }
    @State private var history = [Snapshot]()
    @State private var undone = [Snapshot]()
    @State private var clip: ClipEdit
    @State private var rangeToCut: Range<Double>?
    @State private var trimDrag: Int?
    @State private var cropping = false
    @State private var cropStart: CGPoint?
    @State private var cropBox: CGRect?
    private var visibleFrame: CGRect {
        if !cropping, let crop = clip.crop { return crop }
        return CGRect(origin: .zero, size: pixels)
    }
    private func restore(_ state: Snapshot) {
        player?.pause()
        marks = state.marks
        clip = state.clip
        selected = nil
        trackAnchor = nil
        rangeToCut = nil
        cropping = false
        cropBox = nil
        notice = ""
    }
    @State private var manipulation: Manipulation?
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
    @State private var trackAnchor: UUID?
    @State private var trackDrag: TrackDrag?
    @State private var pendingSeek: UUID?
    private struct TrackDrag {
        let original: [Mark]
        let range: ClosedRange<Int>
        let grabbed: Double
        let extend: Bool
        var moved = false
    }

    @AppStorage("overlayAppearance") private var appearance = "System"
    @State private var pinned = false
    private var theme: OverlayTheme { OverlayTheme(appearance) }
    private let preferences: () -> Void
    private let openFile: () -> Void
    init(url: URL, preferences: @escaping () -> Void, openFile: @escaping () -> Void) throws {
        self.preferences = preferences
        self.openFile = openFile
        if UTType(filenameExtension: url.pathExtension)?.conforms(to: .image) == true, let image = NSImage(contentsOf: url), let rep = image.representations.first {
            photo = image
            pixels = CGSize(width: rep.pixelsWide, height: rep.pixelsHigh)
            player = nil
            duration = 1
            _clip = State(initialValue: ClipEdit(end: 1))
        } else {
            let asset = AVURLAsset(url: url)
            guard let track = asset.tracks(withMediaType: .video).first, asset.duration.seconds.isFinite,
                  asset.duration.seconds > 0 else { throw CocoaError(.fileReadCorruptFile) }
            photo = nil
            pixels = CGRect(origin: .zero, size: track.naturalSize).applying(track.preferredTransform).standardized.size
            _clip = State(initialValue: ClipEdit(end: asset.duration.seconds))
            player = AVPlayer(playerItem: AVPlayerItem(asset: asset))
            duration = asset.duration.seconds
        }
    }
    private var toolRow: some View {
        ScrollView(.horizontal) {
            HStack(spacing: 3) {
                ForEach(tools.indices, id: \.self) { index in
                    Button { cropping = false; sticker = nil; tool = index } label: { Label(tools[index], systemImage: icons[index]) }
                        .buttonStyle(StudioButton(theme: theme, selected: !cropping && sticker == nil && tool == index))
                }
                Button("Stickers", systemImage: "face.smiling") { player?.pause(); cropping = false; pickerOpen = true }
                    .buttonStyle(StudioButton(theme: theme, selected: sticker != nil))
                    .popover(isPresented: $pickerOpen) {
                        StickerPicker { image in
                            sticker = image
                            pickerOpen = false
                            notice = "Click to place · Shift-drag a sticker to rotate and scale"
                        }
                    }
                if player != nil {
                    Button("Crop", systemImage: "crop") {
                        player?.pause()
                        cropping.toggle()
                        selected = nil
                        sticker = nil
                        cropBox = nil
                        notice = cropping ? "Drag a rectangle to keep. Release to crop the whole clip." : ""
                    }.buttonStyle(StudioButton(theme: theme, selected: cropping))
                }
                ColorPicker("Color", selection: $color, supportsOpacity: false).labelsHidden().disabled(sticker != nil)
                HStack(spacing: 2) {
                    ForEach([Color.red, .yellow, .mint, .blue, .purple, .white, .black], id: \.self) { swatch in
                        Button { color = swatch } label: {
                            swatch.frame(width: 17, height: 19)
                                .overlay { if color == swatch { Image(systemName: "checkmark").font(.caption).foregroundStyle(swatch == .white || swatch == .yellow ? Color.black : .white) } }
                        }.buttonStyle(.plain).accessibilityLabel(Text(swatch.description))
                    }
                }.disabled(sticker != nil)
                Picker("Width", selection: $width) {
                    ForEach([1,2,3,4,5,6,8,10,12,16,20,24,32,48], id: \.self) { n in Text("\(n) px").tag(Double(n)) }
                }.labelsHidden().frame(width: 82).disabled(sticker != nil)
            }
        }.fixedSize(horizontal: false, vertical: true)
    }
    private var commands: some View {
            HStack {
                Button("Open…", systemImage: "folder") {
                    player?.pause()
                    openFile()
                }.keyboardShortcut("o").disabled(busy)
                Button("Undo", systemImage: "arrow.uturn.backward") {
                    if let state = history.popLast() { undone.append(snapshot); restore(state) }
                }.disabled(history.isEmpty).keyboardShortcut("z")
                Button("Redo", systemImage: "arrow.uturn.forward") {
                    if let state = undone.popLast() { history.append(snapshot); restore(state) }
                }.disabled(undone.isEmpty).keyboardShortcut("z", modifiers: [.command,.shift])
                Button("Delete", systemImage: "trash", action: removeSelection)
                    .disabled(!canDelete).help("Delete selection · Delete or D twice")
                Spacer()
                if clip.crop != nil {
                    Button("Reset crop", systemImage: "arrow.counterclockwise") {
                        remember(); clip.crop = nil; cropping = false; notice = ""
                    }
                }
                Text(notice).lineLimit(2).font(.caption)
                Button("Copy", systemImage: "doc.on.doc") { save(copyOnly: true) }
                    .keyboardShortcut("c").disabled(busy)
                    .help("Copy the current edit without saving to Captures")
                Button(player == nil ? "Done" : "Export MP4", systemImage: "square.and.arrow.down") { save() }
                    .buttonStyle(.borderedProminent).disabled(busy)
            }
            .buttonStyle(StudioButton(theme: theme))
    }
    var body: some View {
        VStack(spacing: 6) {
            toolRow
            commands
            if sticker == nil && tool == 5 { TextField("Annotation", text: $text) }
            GeometryReader { geo in
                let scale = max(0.001, min(geo.size.width / visibleFrame.width, geo.size.height / visibleFrame.height))
                ZStack {
                    if let photo { Image(nsImage: photo).resizable() }
                    if let player { VideoPlayer(player: player).allowsHitTesting(false) }
                    Ink(marks: visible, pixels: pixels,
                        selected: playing ? nil : (manipulation?.source.id ?? selected),
                        deleteSelection: canDelete ? removeSelection : nil, pointer: pointer)
                    if cropping, let box = cropBox ?? clip.crop {
                        Path { path in
                            path.addRect(CGRect(origin: .zero, size: CGSize(width: pixels.width*scale, height: pixels.height*scale)))
                            path.addRect(box.applying(CGAffineTransform(scaleX: scale, y: scale)))
                        }.fill(Color.black.opacity(0.65), style: FillStyle(eoFill: true)).allowsHitTesting(false)
                        Rectangle().stroke(.white, lineWidth: 1)
                            .frame(width: box.width*scale, height: box.height*scale)
                            .position(x: box.midX*scale, y: box.midY*scale).allowsHitTesting(false)
                    }
                }.frame(width: pixels.width * scale, height: pixels.height * scale)
                    .offset(x: -visibleFrame.minX * scale, y: -visibleFrame.minY * scale)
                    .frame(width: visibleFrame.width * scale, height: visibleFrame.height * scale, alignment: .topLeading)
                    .clipped().contentShape(Rectangle())
                    .dropDestination(for: URL.self) { urls, point in
                        player?.pause()
                        do {
                            let image = try Stickers.store(urls)
                            sticker = image
                            let location = CGPoint(x: visibleFrame.minX + point.x/scale, y: visibleFrame.minY + point.y/scale)
                            let mark = Mark(points: [location], tool: "Sticker", color: .clear, width: 0, text: "",
                                            start: min(time, max(0,duration-0.1)), end: duration, sticker: image, page: pixels)
                            insert(mark)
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
        }.padding(8).frame(minWidth: 950, minHeight: 480)
        .background(theme.surface)
        .background(StudioChrome(theme: theme, pinned: pinned))
        .preferredColorScheme(theme.studioScheme)
        .tint(theme.accent)
        .toolbar {
            ToolbarItemGroup(placement: .primaryAction) {
                Button { pinned.toggle() } label: {
                    Image(systemName: pinned ? "pin.fill" : "pin")
                }.help("Always on top")
                Button(action: preferences) { Image(systemName: "gearshape") }.help("Settings")
            }
        }
        .onAppear {
            if let player, observer == nil {
                observer = player.addPeriodicTimeObserver(forInterval: CMTime(value: 1,timescale: 30), queue: .main) { value in
                    guard pendingSeek == nil, trackDrag == nil else { return }
                    time = min(duration, max(0, value.seconds))
                    playing = player.rate != 0
                    if playing {
                        if let next = clip.next(time) {
                            if next > time { resume(player, at: next) }
                        } else { player.pause(); playing = false; time = clip.end }
                    }
                }
            }
        }.onDisappear {
            pendingSeek = nil
            player?.pause()
            if let observer { player?.removeTimeObserver(observer); self.observer = nil }
        }
    }
    private var ordered: [Mark] { marks.sorted { $0.order < $1.order } }
    private var visible: [Mark] {
        var result = ordered.filter { time >= $0.start && time <= $0.end && $0.id != manipulation?.source.id }
        if let draft { result.append(draft) }
        return result
    }
    private var nextOrder: Int { (marks.map { $0.order }.max() ?? 0) + 1 }
    private func remember() {
        history.append(snapshot)
        undone.removeAll()
    }
    private func insert(_ item: Mark) {
        remember()
        var mark = item
        mark.order = nextOrder
        marks.append(mark)
        trackAnchor = nil
        selected = mark.id
        if mark.sticker != nil { notice = "Shift-drag to rotate and scale" }
    }
    private func focus(_ item: Mark, changed: Bool) {
        guard let i = marks.firstIndex(where: { $0.id == item.id }) else { return }
        if changed || ordered.last?.id != item.id {
            remember()
            var mark = item
            mark.order = nextOrder
            marks[i] = mark
        }
        trackAnchor = nil
        selected = item.id
        notice = item.sticker == nil ? "Drag to move · Control-drag to resize · Option-click behind" :
            "Drag to move · Shift-drag to rotate and scale · Control-drag to resize"
    }
    private func newMark(at point: CGPoint) -> Mark {
        Mark(points: [point], tool: sticker == nil ? tools[tool] : "Sticker", color: NSColor(color), width: width, text: text,
             start: min(time, max(0,duration-0.1)), end: duration, sticker: sticker, page: pixels)
    }
    private func pointer(_ raw: CGPoint, flags: NSEvent.ModifierFlags, phase: Int, scale: CGFloat) {
        let point = manipulation?.twist == true ? raw : CGPoint(x: min(pixels.width,max(0,raw.x)), y: min(pixels.height,max(0,raw.y)))
        if cropping {
            if phase == 0 { player?.pause(); cropStart = point }
            guard let start = cropStart else { return }
            let rect = CGRect(x: start.x, y: start.y, width: point.x-start.x, height: point.y-start.y).standardized.integral
            cropBox = rect
            if phase == 2 {
                cropStart = nil
                cropBox = nil
                if rect.width >= 4 && rect.height >= 4 {
                    remember()
                    clip.crop = rect
                    cropping = false
                    tool = 0
                    notice = ""
                }
            }
            return
        }
        if phase == 0 {
            player?.pause()
            playing = false
            let behind = flags.contains(.option)
            var candidates = ordered.filter { time >= $0.start && time <= $0.end }
            if !behind { candidates.reverse() }
            let resize = flags.contains(.control) || flags.contains(.command)
            let move = flags.contains(.shift)
            let pad = 5/scale
            var target: Mark?
            if resize || move, let current = candidates.first(where: { $0.id == selected }) {
                let d = current.margin + pad*2
                if current.frame.insetBy(dx: -d,dy: -d).contains(point.applying(current.stickerTransform.inverted())) { target = current }
            }
            if target == nil { target = candidates.first { $0.hit(point, tolerance: pad) } }
            if target == nil { target = candidates.first { ($0.tool == "Box" || $0.tool == "Oval") && $0.frame.contains(point) } }
            if let target {
                let twist = move && !resize && target.sticker != nil
                let threshold: CGFloat = twist ? 2/scale : (move || resize) ? 1 : 4/scale
                manipulation = Manipulation(source: target, start: point, threshold: threshold, resize: resize, twist: twist)
                draft = target
            } else {
                selected = nil
                trackAnchor = nil
                manipulation = nil
                draft = (move || resize || behind) ? nil : newMark(at: point)
            }
            return
        }
        if var drag = manipulation {
            let next = drag.changed(to: point)
            draft = next
            if drag.twist {
                notice = "\(Int((next.angle * 180 / .pi).rounded()))° · \(Int(next.frame.width.rounded())) × \(Int(next.frame.height.rounded())) px"
            }
            manipulation = drag
        } else { draft?.points.append(point) }
        if phase == 2 {
            if let draft {
                if let drag = manipulation {
                    focus(draft, changed: drag.moved(to: point))
                } else { insert(draft) }
            }
            draft = nil
            manipulation = nil
        }
    }
    private var canDelete: Bool {
        selected != nil && !busy && !pickerOpen && draft == nil && manipulation == nil && trackDrag == nil
    }
    private func removeSelection() {
        guard canDelete, let range = trackRange else { return }
        remember()
        marks.removeSubrange(range)
        selected = nil
        trackAnchor = nil
        notice = ""
    }
    private var trackRange: ClosedRange<Int>? {
        guard let i = marks.firstIndex(where: { $0.id == selected }) else { return nil }
        let anchor = marks.firstIndex(where: { $0.id == trackAnchor }) ?? i
        return min(anchor,i)...max(anchor,i)
    }
    private func selectTrack(_ index: Int, extend: Bool) {
        if !extend || trackAnchor == nil { trackAnchor = extend ? selected : nil }
        selected = marks[index].id
        if trackAnchor == nil { trackAnchor = selected }
    }
    // Let one seek complete, then jump straight to the most recent drag position.
    private func scrub(_ p: AVPlayer, to target: Double) {
        p.pause()
        playing = false
        time = min(duration, max(0, target))
        guard pendingSeek == nil else { return }
        let token = UUID()
        pendingSeek = token
        let requested = time
        p.seek(to: CMTime(seconds: requested, preferredTimescale: 600),
               toleranceBefore: .zero, toleranceAfter: .zero) { _ in
            Task { @MainActor in
                guard pendingSeek == token else { return }
                pendingSeek = nil
                if time != requested { scrub(p, to: time) }
            }
        }
    }
    private func moveTrack(_ p: AVPlayer, index: Int, width: CGFloat, value: DragGesture.Value) {
        guard width > 0, marks.indices.contains(index) else { return }
        if trackDrag == nil {
            let extend = NSEvent.modifierFlags.contains(.shift)
            if trackRange?.contains(index) != true { selectTrack(index, extend: extend) }
            guard let range = trackRange else { return }
            p.pause()
            playing = false
            let mark = marks[index]
            let grabbed = min(mark.end, max(mark.start, Double(value.startLocation.x / width) * duration))
            trackDrag = TrackDrag(original: marks, range: range, grabbed: grabbed, extend: extend)
        }
        guard var drag = trackDrag else { return }
        if !drag.moved {
            guard abs(value.translation.width) >= 3 else { return }
            remember()
            drag.moved = true
            trackDrag = drag
        }
        let group = drag.original[drag.range]
        let movement = Double(value.translation.width / width) * duration
        let shift = max(-(group.map(\.start).min() ?? 0), min(movement, duration - (group.map(\.end).max() ?? duration)))
        var updated = drag.original
        for j in drag.range {
            updated[j].start += shift
            updated[j].end += shift
        }
        marks = updated
        scrub(p, to: drag.grabbed + shift)
    }
    private func trackRow(_ p: AVPlayer, _ index: Int) -> some View {
        let mark = marks[index]
        let active = trackRange?.contains(index) == true
        return HStack {
            Button("\(index+1) · \(mark.tool)") {
                let extend = NSEvent.modifierFlags.contains(.shift)
                selectTrack(index, extend: extend)
                if !extend { scrub(p, to: mark.start) }
            }.buttonStyle(.plain).frame(width: 125, alignment: .leading)
            GeometryReader { geo in
                let w = geo.size.width
                let x = w * CGFloat(mark.start / duration)
                let length = w * CGFloat((mark.end - mark.start) / duration)
                ZStack(alignment: .leading) {
                    Rectangle().fill(Color.secondary.opacity(0.15))
                    RoundedRectangle(cornerRadius: 3).fill(active ? Color.accentColor : Color.secondary)
                        .frame(width: max(3, length)).offset(x: x)
                    Rectangle().fill(Color.primary).frame(width: 2).offset(x: w * CGFloat(time / duration) - 1)
                }
                .contentShape(Rectangle())
                .gesture(DragGesture(minimumDistance: 0).onChanged { event in
                    guard trackDrag != nil || (event.startLocation.x >= x && event.startLocation.x <= x + max(3,length)) else { return }
                    moveTrack(p, index: index, width: w, value: event)
                }.onEnded { event in
                    if let drag = trackDrag {
                        moveTrack(p, index: index, width: w, value: event)
                        if trackDrag?.moved == false { selectTrack(index, extend: drag.extend) }
                    } else if NSEvent.modifierFlags.contains(.shift) {
                        selectTrack(index, extend: true)
                    } else if w > 0 { scrub(p, to: Double(event.location.x / w) * duration) }
                    trackDrag = nil
                })
            }.frame(height: 18)
        }
    }
    private func resume(_ player: AVPlayer, at target: Double) {
        pendingSeek = nil
        time = target
        player.seek(to: CMTime(seconds: target, preferredTimescale: 600), toleranceBefore: .zero, toleranceAfter: .zero)
        player.play()
    }
    private var minimumClip: Double { min(0.08, duration/2) }
    private func changeTrim(_ p: AVPlayer, _ next: ClipEdit, record: Bool = true) {
        guard next.length >= minimumClip else { notice = "Keep a little more of the clip."; return }
        p.pause()
        if record { remember() }
        clip = next
        rangeToCut = nil
        notice = ""
    }
    private func trimGesture(_ p: AVPlayer, _ width: CGFloat, _ value: DragGesture.Value) {
        guard width > 0 else { return }
        let x = value.startLocation.x
        let anchor = min(duration, max(0, Double(x/width)*duration))
        let t = min(duration, max(0, Double(value.location.x/width)*duration))
        if trimDrag == nil {
            let l = abs(x - width * CGFloat(clip.start/duration))
            let r = abs(x - width * CGFloat(clip.end/duration))
            trimDrag = min(l,r) <= 9 ? (l < r ? 1 : 2) : 0
            if trimDrag != 0 { remember() }
            selected = nil
            rangeToCut = nil
        }
        var next = clip
        if trimDrag == 1 {
            next.start = min(t, next.end - minimumClip)
            changeTrim(p, next, record: false)
        } else if trimDrag == 2 {
            next.end = max(t, next.start + minimumClip)
            changeTrim(p, next, record: false)
        } else {
            let a = max(clip.start, min(anchor,t))
            let b = min(clip.end, max(anchor,t))
            rangeToCut = b-a >= minimumClip ? a..<b : nil
        }
        scrub(p, to: t)
    }
    private func trimBar(_ p: AVPlayer) -> some View {
        VStack(spacing: 4) {
            HStack {
                Button("Trim start", systemImage: "arrow.right.to.line") {
                    var next = clip
                    next.start = min(time, next.end - minimumClip)
                    changeTrim(p, next)
                }
                Button("Trim end", systemImage: "arrow.left.to.line") {
                    var next = clip
                    next.end = max(time, next.start + minimumClip)
                    changeTrim(p, next)
                }
                Button("Cut selection", systemImage: "scissors") {
                    guard let rangeToCut else { return }
                    var next = clip
                    next.gaps.append(rangeToCut)
                    guard next.length < clip.length && next.length >= minimumClip else {
                        notice = "Select part of the remaining clip."
                        return
                    }
                    changeTrim(p, next)
                    scrub(p, to: next.next(rangeToCut.lowerBound) ?? max(0,(next.kept.last?.upperBound ?? 0)-0.04))
                }.disabled(rangeToCut == nil)
                Button("Reset trim", systemImage: "arrow.counterclockwise") {
                    changeTrim(p, ClipEdit(end: duration, crop: clip.crop))
                }
                Spacer()
                Text(String(format: "Output %.2f s", clip.length)).monospacedDigit()
            }.buttonStyle(StudioButton(theme: theme))
            HStack {
                Text("Trim").frame(width: 125, alignment: .leading)
                GeometryReader { geo in
                    let factor = geo.size.width / CGFloat(duration)
                    ZStack(alignment: .leading) {
                        Rectangle().fill(Color.secondary.opacity(0.20))
                        ForEach(clip.kept, id: \.lowerBound) { span in
                            Rectangle().fill(theme.accent)
                                .frame(width: CGFloat(span.upperBound-span.lowerBound)*factor)
                                .offset(x: CGFloat(span.lowerBound)*factor)
                        }
                        if let rangeToCut {
                            Rectangle().fill(.red).frame(width: CGFloat(rangeToCut.upperBound-rangeToCut.lowerBound)*factor)
                                .offset(x: CGFloat(rangeToCut.lowerBound)*factor)
                        }
                        Rectangle().fill(Color.primary).frame(width: 4).offset(x: CGFloat(clip.start)*factor)
                        Rectangle().fill(Color.primary).frame(width: 4).offset(x: CGFloat(clip.end)*factor-4)
                        Rectangle().fill(Color.primary).frame(width: 2).offset(x: CGFloat(time)*factor-1)
                    }.contentShape(Rectangle())
                    .gesture(DragGesture(minimumDistance: 0).onChanged { value in
                        trimGesture(p, geo.size.width, value)
                    }.onEnded { _ in trimDrag = nil })
                }.frame(height: 22)
            }
            Text(rangeToCut == nil ? "Drag the ends to shorten. Drag across the middle, then Cut selection." : "Cut selection removes the red section. Click the trim row to cancel.").font(.caption)
        }
    }
    private func timing(_ p: AVPlayer) -> some View {
        VStack {
            HStack {
                Button(playing ? "Pause" : "Play", systemImage: playing ? "pause.fill" : "play.fill") {
                    if playing { p.pause() } else {
                        resume(p, at: clip.next(time) ?? clip.kept.first?.lowerBound ?? 0)
                    }
                }
                Slider(value: SwiftUI.Binding(get: { time }, set: { value in
                    scrub(p, to: value)
                }), in: 0...duration)
                Text(String(format: "%.2f / %.2f s", time, duration)).monospacedDigit()
            }
            trimBar(p)
            if !marks.isEmpty {
                ScrollView(.vertical) {
                    VStack(spacing: 4) {
                        ForEach(marks.indices, id: \.self) { index in trackRow(p, index) }
                    }
                }.frame(height: CGFloat(min(4, marks.count)) * 24)
                .help("Shift-click to select a range. Drag a bar to move the group and scrub the video.")
            }
            if let range = trackRange, range.count > 1 {
                Text("\(range.count) selected · Drag a bar to move the group").font(.caption)
            } else if let i = marks.firstIndex(where: { $0.id == selected }) {
                HStack {
                    Menu("Annotation \(i+1) · \(marks[i].tool)") {
                        ForEach(marks.indices, id: \.self) { j in Button("\(j+1) · \(marks[j].tool)") { focus(marks[j], changed: false) } }
                    }.frame(width: 190)
                    Text(String(format: "%.2f – %.2f s", marks[i].start, marks[i].end)).monospacedDigit()
                    Button("Set in", systemImage: "arrow.right.to.line") { remember(); marks[i].start = time }.disabled(time >= marks[i].end)
                    Button("Set out", systemImage: "arrow.left.to.line") { remember(); marks[i].end = time }.disabled(time <= marks[i].start)
                }
            }
        }
    }
    private func save(copyOnly: Bool = false) {
        guard !busy, draft == nil, manipulation == nil, trackDrag == nil else { return }
        if copyOnly, let field = NSApp.keyWindow?.firstResponder as? NSTextView, field.isFieldEditor {
            field.copy(nil)
            return
        }
        player?.pause()
        do {
            if let photo {
                guard let image = Mark.render(ordered, size: pixels, base: photo) else { throw CocoaError(.fileWriteUnknown) }
                if copyOnly {
                    let board = NSPasteboard.general
                    let bitmap = NSImage(cgImage: image, size: pixels)
                    board.clearContents()
                    notice = board.writeObjects([bitmap]) ? "Edited image copied" : "Couldn’t copy image"
                    return
                }
                let file = try Files.next("png", edited: true)
                try Files.png(image, to: file)
                done(file)
                return
            }
            guard let source = player?.currentItem?.asset else { throw CocoaError(.fileReadUnknown) }
            let asset = AVMutableComposition()
            var offsets = [(Double, Double)]()
            for span in clip.kept {
                let from = CMTime(seconds: span.lowerBound, preferredTimescale: 60000)
                let to = CMTimeMinimum(source.duration, CMTime(seconds: span.upperBound, preferredTimescale: 60000))
                let destination = asset.duration
                try asset.insertTimeRange(CMTimeRange(start: from, end: to), of: source, at: destination)
                offsets.append((destination.seconds, from.seconds - destination.seconds))
            }
            if let original = source.tracks(withMediaType: .video).first {
                asset.tracks(withMediaType: .video).first?.preferredTransform = original.preferredTransform
            }
            let mapping = offsets
            let crop = clip.crop.map { CGRect(x: $0.minX, y: pixels.height-$0.maxY, width: $0.width, height: $0.height) }
            guard let export = AVAssetExportSession(asset: asset, presetName: AVAssetExportPresetHighestQuality)
            else { throw CocoaError(.fileWriteUnknown) }
            let overlays = try ordered.map { mark -> (Double,Double,CIImage) in
                return (mark.start, mark.end, try mark.layer(in: pixels))
            }
            let composition = AVMutableVideoComposition(asset: asset, applyingCIFiltersWithHandler: { request in
                var frame = request.sourceImage
                let outputTime = request.compositionTime.seconds
                let t = outputTime + (mapping.last(where: { $0.0 <= outputTime })?.1 ?? 0)
                for (start,end,ink) in overlays where t >= start && t < end { frame = ink.composited(over: frame) }
                if let crop {
                    frame = frame.cropped(to: crop).transformed(by: CGAffineTransform(translationX: -crop.minX, y: -crop.minY))
                }
                request.finish(with: frame, context: nil)
            })
            if let crop {
                composition.renderSize = CGSize(width: ceil(crop.width/2)*2, height: ceil(crop.height/2)*2)
            }
            export.videoComposition = composition
            let file = try copyOnly ? Files.temporaryMovie() : Files.next("mp4", edited: true)
            export.outputURL = file
            export.outputFileType = .mp4
            busy = true
            notice = copyOnly ? "Preparing MP4 for the clipboard…" : "Exporting…"
            export.exportAsynchronously {
                DispatchQueue.main.async {
                    busy = false
                    if export.status != .completed {
                        if copyOnly { try? FileManager.default.removeItem(at: file) }
                        notice = export.error?.localizedDescription ?? "Export cancelled"
                    } else if !copyOnly {
                        done(file)
                    } else if Files.copy(file) {
                        notice = "Edited MP4 copied"
                        Files.pruneClipboardMovies(keeping: file)
                    } else {
                        try? FileManager.default.removeItem(at: file)
                        notice = "Couldn’t copy video"
                    }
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
