import AppKit

extension Mark {
    var frame: CGRect {
        if let rect = stickerRect { return rect }
        let first = points[0]
        if tool == "Text" {
            let size = (text as NSString).size(withAttributes: [.font: NSFont.boldSystemFont(ofSize: fontPixels)])
            return CGRect(origin: first, size: size)
        }
        var rect = CGRect(origin: first, size: .zero)
        for point in points { rect = rect.union(CGRect(origin: point, size: .zero)) }
        rect.size.width = max(rect.width, 1)
        rect.size.height = max(rect.height, 1)
        return rect
    }
    var stickerTransform: CGAffineTransform {
        guard angle != 0 else { return .identity }
        let r = frame
        return CGAffineTransform(translationX: r.midX, y: r.midY)
            .rotated(by: angle).translatedBy(x: -r.midX, y: -r.midY)
    }
    var margin: CGFloat {
        switch tool {
        case "Highlight": return width * 2
        case "Arrow": return width * 2 + 4
        case "Sticker", "Text": return 0
        default: return width / 2
        }
    }
    func hit(_ location: CGPoint, tolerance: CGFloat) -> Bool {
        let point = location.applying(stickerTransform.inverted())
        let r = frame
        let pad = margin + tolerance
        guard r.insetBy(dx: -pad, dy: -pad).contains(point) else { return false }
        if tool == "Box" { return !r.insetBy(dx: pad, dy: pad).contains(point) }
        if tool == "Oval" {
            let distance = hypot((point.x-r.midX)/(r.width/2), (point.y-r.midY)/(r.height/2))
            return abs(distance-1) * min(r.width, r.height) / 2 <= pad
        }
        if let sticker {
            guard r.contains(point) else { return false }
            let x = (point.x-r.minX) / r.width * sticker.size.width
            let y = (r.maxY-point.y) / r.height * sticker.size.height
            return sticker.hitTest(NSRect(x: x, y: y, width: 1, height: 1), withDestinationRect: NSRect(origin: .zero, size: sticker.size), context: nil, hints: nil, flipped: false)
        }
        if tool == "Text" { return true }
        var before = points[0]
        for p in points {
            let dx = p.x-before.x, dy = p.y-before.y
            let x = point.x-before.x, y = point.y-before.y
            let f = min(1, max(0, (x*dx+y*dy)/max(1,dx*dx+dy*dy)))
            if hypot(x-f*dx,y-f*dy) <= pad { return true }
            before = p
        }
        return false
    }
    func outline(scale: CGFloat) {
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }
        NSGraphicsContext.current?.cgContext.concatenate(stickerTransform)
        let pad = margin + 4/scale
        let r = frame.insetBy(dx: -pad, dy: -pad)
        let path = NSBezierPath(rect: r)
        NSColor.black.setStroke()
        path.lineWidth = 3/scale
        path.stroke()
        NSColor.systemMint.setStroke()
        path.lineWidth = 1.6/scale
        path.stroke()
        for x in [r.minX,r.maxX] {
            for y in [r.minY,r.maxY] {
                let knob = NSBezierPath(ovalIn: CGRect(x:x-4/scale,y:y-4/scale,width:8/scale,height:8/scale))
                NSColor.white.setFill()
                knob.fill()
                knob.lineWidth = 1/scale
                knob.stroke()
            }
        }
    }
}

struct Manipulation {
    let source: Mark
    let start: CGPoint
    let threshold: CGFloat
    let resize: Bool
    let twist: Bool
    var centerBearing: CGFloat?
    mutating func changed(to point: CGPoint) -> Mark {
        guard moved(to: point) else { return source }
        var next = source
        let local = source.frame, page = source.page
        if twist {
            let x = start.x-local.midX, y = start.y-local.midY
            let u = point.x-local.midX, v = point.y-local.midY
            let from = hypot(x,y), to = hypot(u,v)
            let longest = max(local.width, local.height)
            let bearing = atan2(v,u)
            if centerBearing == nil { centerBearing = bearing }
            let initial = from < max(2,longest*0.09) ? (centerBearing ?? bearing) : atan2(y,x)
            let ratio = 1 + (to-from)/max(from,longest*0.35)
            let limit = max(1, min(page.width/local.width, page.height/local.height))
            let factor = min(limit, max(min(1,6/longest), ratio))
            next.angle = (source.angle + (to < 1 ? 0 : bearing-initial)).remainder(dividingBy: 2 * .pi)
            next.placed = local.insetBy(dx: local.width*(1-factor)/2, dy: local.height*(1-factor)/2)
            return next
        }
        let r = local.applying(source.stickerTransform)
        var dx = point.x-start.x, dy = point.y-start.y
        var sx: CGFloat = 1, sy: CGFloat = 1
        if resize {
            let signX: CGFloat = start.x < r.midX-0.5 ? -1 : 1
            let signY: CGFloat = start.y < r.midY-0.5 ? -1 : 1
            let ax = signX > 0 ? r.minX : r.maxX, ay = signY > 0 ? r.minY : r.maxY
            let w = max(1,r.width), h = max(1,r.height)
            let maxX = max(1, (signX > 0 ? page.width-ax : ax)/w)
            let maxY = max(1, (signY > 0 ? page.height-ay : ay)/h)
            if source.tool == "Box" || source.tool == "Oval" {
                sx = min(maxX, max(1/w, 1+dx*signX/w))
                sy = min(maxY, max(1/h, 1+dy*signY/h))
            } else {
                let delta = abs(dx) >= abs(dy) ? dx*signX : dy*signY
                let longest = max(w,h)
                sx = min(min(maxX,maxY),max(min(1,6/longest),1+delta/max(4,longest)))
                sy = sx
            }
            dx = ax*(1-sx)
            dy = ay*(1-sy)
            if source.tool == "Text" { next.resizedFont = max(4,min(4096,source.fontPixels*sx)) }
            if w == 1 && h == 1 { next.width = max(1,min(1024,source.width*sx)) }
        } else {
            dx = max(min(0,-r.minX),min(max(0,page.width-r.maxX),dx))
            dy = max(min(0,-r.minY),min(max(0,page.height-r.maxY),dy))
        }
        let affine = CGAffineTransform(a: sx,b: 0,c: 0,d: sy,tx: dx,ty: dy)
        next.points = source.points.map { $0.applying(affine) }
        if source.sticker != nil { next.placed = local.applying(affine) }
        return next
    }
    func moved(to point: CGPoint) -> Bool {
        max(abs(point.x-start.x), abs(point.y-start.y)) >= threshold
    }
}
