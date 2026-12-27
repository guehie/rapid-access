import SwiftUI
import UniformTypeIdentifiers

@main
struct RapidAccess: App {
    @StateObject private var settings = Settings()
    @Environment(\.openWindow) private var openWindow
    private let homepage = URL(string: "https://github.com/guehie")!
    private let email = "shenlaoshi@vip.163.com"
    private var feedback: URL { URL(string: "mailto:" + email)! }

    private func showAbout() {
        let paragraph = NSMutableParagraphStyle()
        paragraph.alignment = .center
        paragraph.paragraphSpacing = 3
        let credits = NSMutableAttributedString()
        func line(_ text: String, link: URL? = nil) {
            var attributes: [NSAttributedString.Key: Any] = [
                .font: NSFont.systemFont(ofSize: NSFont.systemFontSize),
                .foregroundColor: NSColor.labelColor, .paragraphStyle: paragraph
            ]
            if let link {
                attributes[.link] = link
                attributes[.foregroundColor] = NSColor.linkColor
                attributes[.underlineStyle] = NSUnderlineStyle.single.rawValue
            }
            credits.append(NSAttributedString(string: text + "\n", attributes: attributes))
        }
        line("IBM Rapid Access Keyboard III / IIIe")
        line("仅匹配 USB 04B3:300A")
        line("macOS 实验版，实物键盘待验证")
        line(homepage.absoluteString, link: homepage)
        line(email, link: feedback)
        line("独立制作，与 IBM 无隶属关系。")
        NSApp.orderFrontStandardAboutPanel(options: [.credits: credits])
    }

    var body: some Scene {
        Window("Rapid Access", id: "keyboard") {
            Editor(settings: settings, keyboard: settings.keyboard, about: showAbout)
        }
        .defaultSize(width: 1000, height: 700)
        .windowToolbarStyle(.unified(showsTitle: false))
        .windowResizability(.contentMinSize)
        .commands {
            CommandGroup(replacing: .appInfo) {
                Button("关于 Rapid Access", action: showAbout)
            }
            CommandGroup(replacing: .saveItem) {
                Button("应用设置") { settings.save() }.keyboardShortcut("s").disabled(!settings.dirty)
                Button("还原此键") { settings.edits[settings.selected] = settings.saved[settings.selected] }
                    .disabled(settings.edits[settings.selected] == settings.saved[settings.selected])
            }
            CommandGroup(replacing: .printItem) {
                Button("导出 A4 卷标…") { settings.export() }.keyboardShortcut("p")
            }
            CommandMenu("按键") {
                ForEach(0..<8, id: \.self) { i in
                    Button(Mapping.names[i]) { settings.selected = i }
                        .keyboardShortcut(KeyEquivalent(Character(String(i+1))))
                }
                Divider()
                Button("试运行") { settings.run(settings.edits[settings.selected]) }
                    .keyboardShortcut("r").disabled(settings.edits[settings.selected].destination == nil)
                Button("重新连接键盘") { settings.keyboard.start() }
            }
            CommandGroup(replacing: .help) {
                Button("兼容键盘与项目信息", action: showAbout)
                Divider()
                Link("制作者主页 · guehie", destination: homepage)
                Link("发送反馈邮件…", destination: feedback)
            }
        }
        MenuBarExtra("Rapid Access", systemImage: "keyboard") {
            Button("打开快捷键设置") {
                openWindow(id: "keyboard")
                NSApp.activate(ignoringOtherApps: true)
            }
            Button("导出 A4 卷标…") { settings.export() }
            Divider()
            Button("退出 Rapid Access") { NSApp.terminate(nil) }
        }
    }
}

extension Mapping.Kind {
    var title: String {
        switch self {
        case .off: return "不分配动作"
        case .app: return "启动应用"
        case .item: return "文件或文件夹"
        case .web: return "打开网站"
        }
    }
    var symbol: String {
        switch self {
        case .off: return "nosign"
        case .app: return "square.grid.2x2"
        case .item: return "folder"
        case .web: return "globe"
        }
    }
    var tint: Color {
        switch self {
        case .off: return .gray
        case .app: return .indigo
        case .item: return .blue
        case .web: return .teal
        }
    }
}

struct Editor: View {
    @ObservedObject var settings: Settings
    @ObservedObject var keyboard: Keyboard
    let about: () -> Void
    @Environment(\.accessibilityReduceMotion) private var reduced
    @Environment(\.colorScheme) private var scheme
    @Environment(\.colorSchemeContrast) private var contrast
    @FocusState private var field: Field?
    enum Field { case name, url }
    @State private var dropTarget = false
    @State private var hovered: Mapping.Kind?
    private var current: Int { settings.selected }
    private var item: Mapping { settings.edits[current] }
    private var label: String { Mapping.label(item.name, index: current) }
    private var ease: Animation? { reduced ? nil : .easeInOut(duration: 0.18) }

    private var panel: Color { scheme == .dark ? Color(red: 0.14, green: 0.15, blue: 0.17) : .white }
    private var wash: Color { scheme == .dark ? Color(red: 0.11, green: 0.12, blue: 0.14) : Color(red: 0.96, green: 0.97, blue: 0.985) }
    private var systemKey: Bool { current == 0 || current == 7 }
    private var actions: [Mapping.Kind] { [.app, .item, .web] }

    var body: some View {
        VStack(spacing: 0) {
            Keybed(settings: settings)
                .frame(maxWidth: 1200)
                .padding(.horizontal, 28).padding(.top, 16).padding(.bottom, 24)
            Divider()
            HStack(spacing: 0) {
                sidebar.frame(width: 202).background(wash)
                Divider()
                VStack(spacing: 0) {
                    heading.padding(.horizontal, 28).frame(height: 72)
                    Divider().padding(.horizontal, 28)
                    if !item.name.isEmpty && label != item.name.trimmingCharacters(in: .whitespacesAndNewlines) {
                        Text("纸条上会显示「\(label)」").foregroundStyle(.secondary).font(.callout).padding(.top, 8)
                    }
                    actionEditor
                    Divider()
                    footer.padding(.horizontal, 28).frame(height: 68)
                }
            }
        }
        .background(panel)
        .frame(minWidth: 820, minHeight: 534)
        .toolbar {
            ToolbarItem(placement: .navigation) {
                HStack(spacing: 12) {
                    HStack(spacing: -4) {
                        ForEach(1...6, id: \.self) { i in
                            KeyStripe().fill(KeyArt.palette[i]).frame(width: 11, height: 19)
                        }
                    }.accessibilityHidden(true)
                    Text("Rapid Access").font(.system(size: 20, weight: .bold))
                    Divider().frame(height: 20)
                    Text("IBM Rapid Access Keyboard III / IIIe").foregroundStyle(.secondary)
                }.fixedSize()
            }
            ToolbarItem(placement: .automatic) { Spacer() }
            ToolbarItem(placement: .automatic) {
                Button(action: about) {
                    Label("关于", systemImage: "info.circle").labelStyle(.titleAndIcon)
                }.help("兼容键盘与项目信息")
            }
            ToolbarItem(placement: .primaryAction) {
                Button { settings.export() } label: {
                    Label("导出卷标", systemImage: "printer").labelStyle(.titleAndIcon)
                }.help("导出 A4 卷标 PDF（⌘P）")
            }
        }
        .onAppear { DispatchQueue.main.async { field = nil } }
        .onChange(of: settings.selected) { _ in field = nil }
        .onChange(of: settings.edits) { _ in settings.message = "" }
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)) { _ in
            if keyboard.needsAccess && CGPreflightListenEventAccess() { keyboard.start() }
        }
    }

    private var sidebar: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text("按键动作").font(.headline).foregroundStyle(.secondary)
                .padding(.leading, 14).frame(height: 44)
            ForEach(actions + [.off], id: \.self) { kind in
                let active = item.kind == kind
                Button { select(kind) } label: {
                    HStack(spacing: 11) {
                        Image(systemName: kind.symbol).font(.system(size: 16)).frame(width: 22)
                        Text(kind == .off && systemKey ? "系统默认" : kind.title)
                        Spacer()
                    }
                    .font(.system(size: 14, weight: active ? .medium : .regular))
                    .foregroundStyle(active ? Color.accentColor : Color.primary)
                    .padding(.horizontal, 12).frame(height: 42)
                    .background(active ? Color.accentColor.opacity(contrast == .increased ? 0.19 : 0.10) :
                                .primary.opacity(hovered == kind ? 0.055 : 0), in: RoundedRectangle(cornerRadius: 8))
                    .overlay(alignment: .leading) {
                        if active { Capsule().fill(Color.accentColor).frame(width: 3, height: 18) }
                    }.contentShape(Rectangle())
                }.buttonStyle(.plain)
                    .accessibilityAddTraits(active ? .isSelected : [])
                    .onHover { inside in
                        if inside { hovered = kind } else if hovered == kind { hovered = nil }
                    }
            }
            Spacer(minLength: 12)
            Divider().padding(.horizontal, 10)
            HStack(spacing: 10) {
                Image(systemName: keyboard.needsAccess ? "lock.shield" : "keyboard")
                    .font(.title3).foregroundStyle(keyboard.listening ? Color.green : .secondary)
                VStack(alignment: .leading, spacing: 4) {
                    Text(keyboard.status).font(.callout).lineLimit(2)
                    if keyboard.needsAccess {
                        Button("设置输入监控…") {
                            keyboard.start(request: true)
                            if keyboard.needsAccess {
                                NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_ListenEvent")!)
                            }
                        }.buttonStyle(.link).help("只在连接实体键盘时需要授权")
                    } else {
                        Button("重新连接") { keyboard.start() }.buttonStyle(.link)
                    }
                }
            }.padding(.horizontal, 12).frame(minHeight: 64)
        }.padding(.horizontal, 14).padding(.top, 12)
    }

    private var heading: some View {
        HStack(spacing: 11) {
            KeyStripe().fill(KeyArt.palette[current])
                .overlay(KeyStripe().stroke(Color.primary.opacity(0.2), lineWidth: 0.6))
                .frame(width: 14, height: 19)
            Text(Mapping.names[current]).font(.system(size: 20, weight: .semibold))
            Text(item.kind == .off ? (systemKey ? "系统默认" : "未分配") : item.kind.title)
                .foregroundStyle(.secondary).lineLimit(1)
            Spacer()
            Text("卷标名称").foregroundStyle(.secondary)
            TextField(Mapping.names[current], text: $settings.edits[current].name)
                .textFieldStyle(.roundedBorder).controlSize(.large)
                .focused($field, equals: .name).frame(width: 196)
                .accessibilityLabel("卷标名称")
                .overlay(alignment: .trailing) {
                    if field == .name && !item.name.isEmpty {
                        Button { settings.edits[current].name = "" } label: {
                            Image(systemName: "xmark.circle.fill").foregroundStyle(.secondary)
                        }.buttonStyle(.plain).padding(.trailing, 8).accessibilityLabel("清空卷标名称")
                    }
                }
        }
    }

    private var footer: some View {
        HStack(spacing: 14) {
            if !settings.message.isEmpty {
                Text(settings.message).textSelection(.enabled).lineLimit(2).help(settings.message)
            } else if settings.dirty {
                Text("未保存   ·   ⌘S 应用全部更改").foregroundStyle(Color.accentColor)
            } else {
                Label("已保存", systemImage: "checkmark.circle").foregroundStyle(.secondary)
            }
            Spacer()
            Button("还原此键") { settings.edits[current] = settings.saved[current] }
                .buttonStyle(.link).disabled(item == settings.saved[current])
            Button { settings.preview(current); settings.run(item) } label: {
                Label("试运行", systemImage: "play.fill")
            }.disabled(item.destination == nil).help("立即执行当前动作（⌘R）")
            Button("应用设置") { settings.save() }
                .buttonStyle(.borderedProminent).disabled(!settings.dirty)
                .help("保存八个键的修改（⌘S）")
        }.controlSize(.large)
    }

    private func select(_ kind: Mapping.Kind) {
        if item.kind != kind {
            settings.edits[current].kind = kind
            settings.edits[current].target = ""
        }
        field = kind == .web ? .url : nil
    }

    private var actionEditor: some View {
        VStack(spacing: 20) {
            Spacer(minLength: 6)
            if item.kind == .off {
                Text(systemKey ? "当前由 macOS 处理" : "按下这个键时，你想做什么？")
                    .font(.system(size: 17, weight: .semibold))
                HStack(spacing: 14) {
                    ForEach(actions, id: \.self) { kind in
                        Button { select(kind) } label: {
                            VStack(spacing: 12) {
                                actionIcon(kind)
                                Text(kind.title).font(.system(size: 14))
                            }
                            .frame(maxWidth: .infinity, minHeight: 118)
                            .background(wash, in: RoundedRectangle(cornerRadius: 12))
                            .contentShape(Rectangle())
                        }.buttonStyle(.plain)
                    }
                }.frame(maxWidth: 500)
            } else {
                actionIcon(item.kind)
                destination.frame(maxWidth: 460)
            }
            Text("可将应用、文件夹或网址直接拖到这里。")
                .foregroundStyle(.secondary).font(.callout)
            if systemKey {
                Text(current == 7 ? "等待键也可能触发 macOS 睡眠。" : "邮件键可能同时触发系统邮件动作。")
                    .foregroundStyle(.secondary).font(.callout)
            }
            Spacer(minLength: 6)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .padding(.horizontal, 22).contentShape(Rectangle())
        .animation(ease, value: item.kind)
        .overlay {
            if dropTarget { RoundedRectangle(cornerRadius: 12).stroke(Color.accentColor, lineWidth: 2).padding(8) }
        }
        .dropDestination(for: URL.self) { urls, _ in
            guard let url = urls.first, urls.count == 1 else { return false }
            if url.isFileURL { setFile(url) }
            else if ["http", "https"].contains(url.scheme?.lowercased() ?? "") {
                settings.edits[current].kind = .web
                settings.edits[current].target = url.absoluteString
            } else { return false }
            return true
        } isTargeted: { dropTarget = $0 }
    }

    private func actionIcon(_ kind: Mapping.Kind) -> some View {
        Image(systemName: kind.symbol).font(.system(size: 22, weight: .medium))
            .foregroundStyle(kind.tint).frame(width: 50, height: 50)
            .background(kind.tint.opacity(0.12), in: Circle())
    }

    @ViewBuilder private var destination: some View {
        if item.kind == .web {
            VStack(spacing: 12) {
                Text("目标网址").font(.headline)
                TextField("https://", text: $settings.edits[current].target)
                    .textFieldStyle(.roundedBorder).controlSize(.large)
                    .focused($field, equals: .url).accessibilityLabel("目标网址")
            }
        } else {
            VStack(spacing: 15) {
                Text(item.target.isEmpty ? (item.kind == .app ? "尚未选择应用" : "尚未选择文件或文件夹") : item.target)
                    .lineLimit(1).truncationMode(.middle).help(item.target).textSelection(.enabled)
                Button(item.kind == .app ? "选择应用…" : "选择文件或文件夹…", action: choose).controlSize(.large)
            }
        }
    }

    private func setFile(_ url: URL) {
        if item.name == Mapping.names[current] || item.name.isEmpty {
            settings.edits[current].name = url.deletingPathExtension().lastPathComponent
        }
        settings.edits[current].kind = url.pathExtension.lowercased() == "app" ? .app : .item
        settings.edits[current].target = url.path
    }

    private func choose() {
        let panel = NSOpenPanel()
        panel.allowsMultipleSelection = false
        panel.canChooseDirectories = item.kind == .item
        if item.kind == .app {
            panel.allowedContentTypes = [.applicationBundle]
            panel.directoryURL = URL(fileURLWithPath: "/Applications")
        }
        if panel.runModal() == .OK, let url = panel.url { setFile(url) }
    }
}
