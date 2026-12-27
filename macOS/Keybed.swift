import SwiftUI

enum KeyArt {
    static let palette = [0x191D24,0x117047,0xFFD445,0x1D4092,0xBB2C34,0x773DA3,0x8BD2F1,0xFFFFFF].map { rgb in
        Color(red: Double(rgb >> 16) / 255, green: Double((rgb >> 8) & 255) / 255, blue: Double(rgb & 255) / 255)
    }
    static let colors = ["黑色", "绿色", "黄色", "深蓝", "红色", "紫色", "浅蓝", "白色"]
}

struct KeyStripe: Shape {
    func path(in rect: CGRect) -> Path {
        var path = Path()
        path.move(to: CGPoint(x: 0, y: rect.height))
        path.addLine(to: CGPoint(x: rect.width * 0.55, y: 0))
        path.addLine(to: CGPoint(x: rect.width, y: 0))
        path.addLine(to: CGPoint(x: rect.width * 0.45, y: rect.height))
        path.closeSubpath()
        return path
    }
}

struct Keybed: View {
    @ObservedObject var settings: Settings
    @Environment(\.accessibilityReduceMotion) private var reduce
    @Environment(\.colorScheme) private var scheme
    @Environment(\.colorSchemeContrast) private var contrast
    @State private var hover: Int?

    // Source coordinates are shared with Windows. The public app has no factory bitmap.
    private static let left: [CGFloat] = [33,106,180,253,327,400,475,549]
    private static let widths: [CGFloat] = [71,72,72,73,72,74,73,74]
    private static let original: NSImage? = {
        guard let url = Bundle.main.url(forResource: "BITMAP_101", withExtension: "png"),
              let image = NSImage(contentsOf: url), image.size.width > 0 else { return nil }
        return image
    }()
    private var dark: Bool { scheme == .dark }
    private var selectedFill: Color {
        dark ? Color(red: 0.91, green: 0.94, blue: 1) : Color(red: 0.13, green: 0.20, blue: 0.32)
    }

    private func polygon(_ points: [(CGFloat,CGFloat)]) -> Path {
        var path = Path()
        path.addLines(points.map { CGPoint(x: $0.0, y: $0.1) })
        path.closeSubpath()
        return path
    }

    private func draw(_ context: inout GraphicsContext, size: CGSize) {
        let scale = size.width / 659
        context.scaleBy(x: scale, y: scale)
        context.translateBy(x: 0, y: -29)
        let paper = polygon([(48,30),(654,30),(621,63),(15,63)])
        let edge = Color.primary.opacity(contrast == .increased ? 0.55 : 0.20)
        let panel = dark ? Color(red: 0.14, green: 0.15, blue: 0.17) : Color.white
        if let original = Self.original {
            // Clip the slanted label, coloured caps and indicator separately.
            var clip = paper
            clip.addPath(polygon([(4,76),(13,67),(30,67),(30,79),(4,79)]))
            for i in 0..<7 {
                clip.addRect(CGRect(x: Self.left[i], y: 67, width: Self.widths[i], height: 12))
            }
            clip.addPath(polygon([(550,67),(619,67),(622,65),(627,65),(632,70),(632,76),
                                  (627,81),(622,81),(619,79),(550,79)]))
            var layer = context
            layer.clip(to: clip)
            layer.draw(Image(nsImage: original), in: CGRect(x: 0, y: 0, width: 659, height: 309))
            layer.fill(paper, with: .color(panel.opacity(0.60)))
        } else {
            context.fill(paper, with: .color(Color.primary.opacity(0.04)))
            context.stroke(paper, with: .color(edge), lineWidth: 0.7)
            for x in Self.left.dropFirst() {
                var line = Path()
                line.move(to: CGPoint(x: x+5, y: 30))
                line.addLine(to: CGPoint(x: x-5, y: 63))
                context.stroke(line, with: .color(edge), lineWidth: 0.7)
            }
        }
        for i in 0..<8 {
            let x = Self.left[i], w = Self.widths[i]
            let face = Path(roundedRect: CGRect(x: x+1, y: 67, width: w-2, height: 12), cornerRadius: 2)
            let cell: Path
            if Self.original == nil {
                let end = i == 7 ? 0 : Self.left[i+1]
                cell = polygon([(i == 0 ? 48 : x+6,32),(i == 7 ? 650 : end+3,32),
                                (i == 7 ? 621 : end-6,61),(i == 0 ? 19 : x-3,61)])
                let color = KeyArt.palette[i]
                context.fill(face, with: .color(color))
                context.fill(face, with: .linearGradient(Gradient(colors: [.white.opacity(0.14), .clear, .black.opacity(0.10)]),
                             startPoint: CGPoint(x:x,y:67), endPoint: CGPoint(x:x,y:79)))
                context.stroke(face, with: .color(.black.opacity(i == 7 ? 0.33 : 0.15)), lineWidth: 0.8)
            } else {
                cell = i == 0 ? polygon([(47,32),(103,32),(103,61),(34,61),(34,45)]) :
                    Path(CGRect(x: x+1, y: 32, width: w-2, height: 29))
                context.fill(cell, with: .color(panel.opacity(i == 0 ? 0.86 : 0.60)))
            }
            if settings.selected == i {
                context.fill(cell, with: .color(selectedFill))
            } else if hover == i {
                context.fill(cell, with: .color(Color.accentColor.opacity(0.13)))
            }
            if settings.pressed == i {
                context.stroke(face, with: .color(Color.accentColor), lineWidth: 2.5)
            }
        }
    }

    var body: some View {
        Canvas(renderer: draw)
            .aspectRatio(659.0 / 53, contentMode: .fit)
            .overlay {
                GeometryReader { geo in
                    let scale = geo.size.width / 659
                    let active = settings.selected
                    ForEach(0..<8, id: \.self) { i in
                        let label = Mapping.label(settings.edits[i].name, index: i)
                        let center = (Self.left[i] + Self.widths[i]/2) * scale
                        Button {
                            settings.selected = i
                            settings.preview(i)
                        } label: {
                            Text(label)
                                .font(.system(size: min(16, 10.8*scale), weight: active == i ? .semibold : .regular))
                                .foregroundStyle(active == i ? (dark ? Color.black : Color.white) : .primary)
                                .lineLimit(1).minimumScaleFactor(0.58)
                                .frame(width: (Self.widths[i]-7)*scale, height: 35*scale)
                                .frame(width: (Self.widths[i]+1)*scale, height: geo.size.height, alignment: .top)
                                .contentShape(Rectangle())
                        }
                        .buttonStyle(.plain)
                        .onHover { inside in
                            if inside { hover = i } else if hover == i { hover = nil }
                        }
                        .accessibilityLabel("\(Mapping.names[i])，\(KeyArt.colors[i])，\(label)")
                        .accessibilityAddTraits(active == i ? .isSelected : [])
                        .help("\(Mapping.names[i]) · \(label)    ⌘\(i + 1)")
                        .position(x: center, y: geo.size.height / 2)
                        if settings.edits[i] != settings.saved[i] {
                            Circle().fill(.secondary).frame(width: 5, height: 5)
                                .position(x: center, y: -6).accessibilityLabel("未应用")
                        }
                    }
                    Capsule().fill(Color.accentColor).frame(width: 30, height: 3)
                        .position(x: (Self.left[active] + Self.widths[active]/2)*scale, y: geo.size.height+6)
                        .animation(reduce ? nil : .easeOut(duration: 0.18), value: active)
                }
            }
    }
}
