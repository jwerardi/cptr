import SwiftUI
import ImageIO
import UniformTypeIdentifiers

enum Stickers {
    static let folder = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        .appendingPathComponent("cptr/Stickers", isDirectory: true)
    static let base = Bundle.main.resourceURL!.appendingPathComponent("Stickers", isDirectory: true)
    private static func files(_ dir: URL) -> [URL] {
        (try? FileManager.default.contentsOfDirectory(at: dir, includingPropertiesForKeys: nil)) ?? []
    }
    private static func pictures(_ dir: URL) -> [URL] {
        files(dir).filter { $0.pathExtension == "png" }.sorted { $0.lastPathComponent < $1.lastPathComponent }
    }
    static let builtins = pictures(base)
    static let packs = base.appendingPathComponent("Packs", isDirectory: true)
    static let names = ["Mixed"] + files(packs).filter { $0.hasDirectoryPath }.map(\.lastPathComponent).sorted() + ["Classic"]
    @MainActor static var active = "Mixed"
    static func reactions(_ name: String) -> [URL] {
        if name == "Classic" { return Array(builtins.prefix(20)) }
        if name == "Mixed" {
            guard let list = try? String(contentsOf: packs.appendingPathComponent("Mixed.txt"), encoding: .utf8)
            else { return Array(builtins.prefix(20)) }
            return list.split(whereSeparator: { $0.isNewline }).map { packs.appendingPathComponent(String($0)) }
        }
        return pictures(packs.appendingPathComponent(name, isDirectory: true))
    }
    static var personal: [URL] {
        let urls = (try? FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: [.creationDateKey])) ?? []
        return urls.filter { $0.pathExtension.lowercased() == "png" }.sorted {
            ((try? $0.resourceValues(forKeys: [.creationDateKey]).creationDate) ?? .distantPast) >
            ((try? $1.resourceValues(forKeys: [.creationDateKey]).creationDate) ?? .distantPast)
        }
    }
    static func load(_ url: URL, size: Int = 1024) -> NSImage? {
        let options: [CFString: Any] = [kCGImageSourceCreateThumbnailFromImageAlways: true,
                                       kCGImageSourceCreateThumbnailWithTransform: true,
                                       kCGImageSourceThumbnailMaxPixelSize: size]
        guard let source = CGImageSourceCreateWithURL(url as CFURL, nil),
              let cg = CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary) else { return nil }
        return NSImage(cgImage: cg, size: NSSize(width: cg.width, height: cg.height))
    }
    static func store(_ urls: [URL]) throws -> NSImage {
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        var first: NSImage?
        for url in urls where url.isFileURL {
            let scoped = url.startAccessingSecurityScopedResource()
            defer { if scoped { url.stopAccessingSecurityScopedResource() } }
            guard let image = load(url), let cg = image.cgImage(forProposedRect: nil, context: nil, hints: nil) else { continue }
            let path = folder.appendingPathComponent(UUID().uuidString + ".png")
            try Files.png(cg, to: path)
            if first == nil { first = image }
        }
        guard let first else { throw CocoaError(.fileReadCorruptFile) }
        return first
    }
    static func placement(_ size: CGSize, _ page: CGSize, _ center: CGPoint, _ end: CGPoint) -> CGRect {
        let extent = 2 * max(abs(center.x-end.x), abs(center.y-end.y))
        let span = extent < 10 ? min(page.width, page.height) / 4 : extent
        let scale = min(span / max(size.width, size.height), min(page.width/size.width, page.height/size.height))
        let w = max(1, (size.width * scale).rounded()), h = max(1, (size.height * scale).rounded())
        return CGRect(x: max(0,min(page.width-w, center.x-w/2)), y: max(0,min(page.height-h, center.y-h/2)), width: w, height: h)
    }
}

struct StickerPicker: View {
    let choose: (NSImage) -> Void
    @State private var problem = ""
    private let personal = Stickers.personal
    @State private var selected = Stickers.active

    private func add(_ urls: [URL]) {
        do { choose(try Stickers.store(urls)) } catch { problem = "Couldn’t import that picture. Try a PNG or JPEG." }
    }
    @ViewBuilder private func section(_ label: String, _ files: [URL]) -> some View {
        if !files.isEmpty {
            Text(label).font(.headline).foregroundStyle(.secondary)
            LazyVGrid(columns: Array(repeating: GridItem(.fixed(76)), count: 5)) {
                ForEach(files, id: \.self) { url in
                    if let preview = Stickers.load(url, size: 160) {
                        Button {
                            if let image = Stickers.load(url) { choose(image) }
                        } label: {
                            Image(nsImage: preview).resizable().scaledToFit().padding(4)
                                .frame(width: 76, height: label == "Words" ? 48 : 76)
                                .background(.quaternary, in: RoundedRectangle(cornerRadius: 8))
                        }.buttonStyle(.plain).help(url.deletingPathExtension().lastPathComponent)
                    }
                }
            }
        }
    }
    var body: some View {
        VStack(alignment: .leading) {
            HStack {
                Button("Import…", systemImage: "plus") {
                    let panel = NSOpenPanel()
                    panel.allowedContentTypes = [.image]
                    panel.allowsMultipleSelection = true
                    if panel.runModal() == .OK { add(panel.urls) }
                }
                .help("Drop pictures here or on the canvas")
                Picker("Reaction pack", selection: $selected) {
                    ForEach(Stickers.names, id: \.self) { name in Text(name).tag(name) }
                }.labelsHidden().onChange(of: selected) { _, name in Stickers.active = name }
            }
            if !problem.isEmpty { Text(problem).foregroundStyle(.red) }
            ScrollView {
                VStack(alignment: .leading, spacing: 10) {
                    section("Reactions", Stickers.reactions(selected))
                    section("My stickers", personal)
                    section("Words", Array(Stickers.builtins.dropFirst(20)))
                }
            }.id(selected)
        }.padding().frame(width: 464, height: 620)
            .dropDestination(for: URL.self) { urls, _ in add(urls); return true }
    }
}
