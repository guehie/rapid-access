import AppKit
import PDFKit

struct Mapping: Codable, Equatable {
    enum Kind: String, Codable, CaseIterable {
        case off = "未分配", app = "应用", item = "文件或文件夹", web = "网站"
    }
    var name: String
    var kind = Kind.off
    var target = ""
    static let names = ["电子邮件", "快捷键 1", "快捷键 2", "快捷键 3", "快捷键 4", "快捷键 5", "快捷键 6", "等待"]
    static let defaults = names.map { Mapping(name: $0) }

    var destination: URL? {
        let text = target.trimmingCharacters(in: .whitespacesAndNewlines)
        switch kind {
        case .off: return nil
        case .app, .item:
            guard text.hasPrefix("/"), FileManager.default.fileExists(atPath: text) else { return nil }
            let url = URL(fileURLWithPath: text)
            guard kind != .app || url.pathExtension.lowercased() == "app" else { return nil }
            return url
        case .web:
            let address = text.contains("://") ? text : "https://" + text
            guard let url = URL(string: address), let scheme = url.scheme?.lowercased(),
                  ["http", "https"].contains(scheme), let host = url.host, !host.isEmpty,
                  url.user == nil, url.password == nil else { return nil }
            return url
        }
    }

    static func label(_ name: String, index: Int) -> String {
        let text = name.trimmingCharacters(in: .whitespacesAndNewlines)
        var units = 0
        return String((text.isEmpty ? names[index] : text).prefix { ch in
            units += ch.isASCII ? 1 : 2
            return units <= 14 && !ch.isNewline
        })
    }
}

final class Settings: ObservableObject {
    @Published var selected = 1 {
        didSet { if oldValue != selected { message = "" } }
    }
    @Published var edits: [Mapping]
    @Published private(set) var saved: [Mapping]
    @Published var message = ""
    @Published var pressed: Int?
    private var flash: DispatchWorkItem?
    let keyboard = Keyboard()
    init() {
        var items = Mapping.defaults
        if let data = UserDefaults.standard.data(forKey: "assignments"),
           let decoded = try? JSONDecoder().decode([Mapping].self, from: data),
           decoded.count == items.count { items = decoded }
        edits = items
        saved = items
        keyboard.pressed = { [weak self] index in
            guard let self else { return }
            self.preview(index)
            self.run(self.saved[index])
        }
        keyboard.start()
    }
    func preview(_ index: Int) {
        flash?.cancel()
        pressed = index
        let reset = DispatchWorkItem { [weak self] in self?.pressed = nil }
        flash = reset
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.38, execute: reset)
    }
    var dirty: Bool { edits != saved }
    func export() {
        do { try Labels.export(edits) }
        catch { message = error.localizedDescription }
    }
    func save() {
        for i in edits.indices where edits[i] != saved[i] {
            if edits[i].kind != .off && edits[i].destination == nil {
                selected = i
                message = "请检查「\(Mapping.names[i])」的目标地址"
                return
            }
        }
        guard let data = try? JSONEncoder().encode(edits) else { message = "无法编码设置"; return }
        UserDefaults.standard.set(data, forKey: "assignments")
        saved = edits
        message = "已应用到本机"
    }
    func run(_ item: Mapping) {
        if item.kind == .off { message = "此键未分配动作"; return }
        guard let url = item.destination else { message = "请检查网址或重新选择目标"; return }
        message = NSWorkspace.shared.open(url) ? "已打开 \(item.name)" : "无法打开目标，请检查文件或网址"
    }
}

// Draw only names over the approved blank master. A4 portrait, 300 dpi, 0.998 print factor.
enum Labels {
    static func make(_ items: [Mapping], from source: URL) throws -> Data {
        guard let master = CGPDFDocument(source as CFURL), master.numberOfPages == 3,
              let data = CFDataCreateMutable(nil, 0), let output = CGDataConsumer(data: data) else { throw CocoaError(.fileReadCorruptFile) }
        var paper = master.page(at: 1)!.getBoxRect(.mediaBox)
        guard let cg = CGContext(consumer: output, mediaBox: &paper, nil) else { throw CocoaError(.fileWriteUnknown) }
        let mm = 72.0 / 25.4
        let step = mm / 0.998
        for number in 1...3 {
            guard let page = master.page(at: number) else { throw CocoaError(.fileReadCorruptFile) }
            cg.beginPDFPage(nil)
            cg.drawPDFPage(page)
            if number <= 2 {
                cg.saveGState()
                cg.translateBy(x: 15 * mm, y: paper.height - 41 * mm - 213 * step)
                cg.rotate(by: .pi / 2)
                NSGraphicsContext.saveGraphicsState()
                NSGraphicsContext.current = NSGraphicsContext(cgContext: cg, flipped: false)
                for (i, item) in items.enumerated() {
                    let text = Mapping.label(item.name, index: i) as NSString
                    let lightInk = number == 1 ? (i < 2 || i >= 6) : [0,1,3,4,5].contains(i)
                    let font = NSFont.systemFont(ofSize: 8, weight: .medium)
                    let size = min(8, 8 * 20 * step / max(1, text.size(withAttributes: [.font: font]).width))
                    let style: [NSAttributedString.Key: Any] = [
                        .font: NSFont.systemFont(ofSize: size, weight: .medium),
                        .foregroundColor: lightInk ? NSColor.white : NSColor.black
                    ]
                    let box = text.size(withAttributes: style)
                    text.draw(at: CGPoint(x: (19 + 25 * CGFloat(i)) * step - box.width / 2,
                                          y: -6.5 * step - box.height / 2), withAttributes: style)
                }
                NSGraphicsContext.restoreGraphicsState()
                cg.restoreGState()
            }
            cg.endPDFPage()
        }
        cg.closePDF()
        return data as Data
    }
    static func export(_ items: [Mapping]) throws {
        guard let source = Bundle.main.url(forResource: "A4", withExtension: "pdf") else { throw CocoaError(.fileNoSuchFile) }
        let panel = NSSavePanel()
        panel.allowedContentTypes = [.pdf]
        panel.nameFieldStringValue = "Rapid Access 卷标.pdf"
        if panel.runModal() == .OK, let target = panel.url {
            try make(items, from: source).write(to: target, options: .atomic)
            NSWorkspace.shared.open(target)
        }
    }
}
