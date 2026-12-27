"""Rapid Access for Linux · run as a regular desktop user."""
import os
import sys
from dataclasses import replace
from pathlib import Path

from PySide6.QtCore import Qt, QSize, Signal, QTimer, QUrl
from PySide6.QtGui import QColor, QDesktopServices, QIcon, QShortcut
from PySide6.QtWidgets import (
    QApplication, QFileDialog, QFrame, QHBoxLayout, QLabel, QLineEdit, QMainWindow,
    QMenu, QMessageBox, QPushButton, QScrollArea, QSizePolicy, QSystemTrayIcon,
    QVBoxLayout, QWidget,
)

import actions
from controls import ART, KINDS, TINTS, Keybed, dark_mode, mark, symbol
from keyboard_hid import Keyboard


def box(parent, vertical=False, gap=0, padding=(0, 0, 0, 0)):
    layout = QVBoxLayout(parent) if vertical else QHBoxLayout(parent)
    layout.setContentsMargins(*padding)
    layout.setSpacing(gap)
    return layout


def text(value, role=""):
    label = QLabel(value)
    label.setTextFormat(Qt.PlainText)
    label.setObjectName(role)
    return label


def button(title, handler, role="", tip=""):
    control = QPushButton(title)
    control.setObjectName(role)
    control.setCursor(Qt.PointingHandCursor)
    control.clicked.connect(handler)
    if tip:
        control.setToolTip(tip)
    return control


def panel(role):
    frame = QFrame()
    frame.setObjectName(role)
    return frame


class Window(QMainWindow):
    connection = Signal(str, str)
    pressed = Signal(int)

    def __init__(self):
        super().__init__()
        self.setWindowTitle("Rapid Access")
        self.setWindowIcon(QIcon(str(ART / "rapid-access.png")))
        self.setAcceptDrops(True)
        self.setMinimumSize(752, 540)
        self.resize(1000, 700)
        self.current = 1
        self.error = ""
        try:
            self.saved = actions.load()
        except ValueError as exc:
            self.error = str(exc)
            self.saved = [actions.Mapping(name) for name in actions.NAMES]
        self.edits = [replace(x) for x in self.saved]
        self.watcher = Keyboard(self.pressed.emit, self.connection.emit)
        self.connection.connect(self.set_status)
        self.pressed.connect(self.on_press)
        self.flash = QTimer(self, singleShot=True)
        self.flash.timeout.connect(lambda: self.highlight(None))
        self.body = QWidget()
        self.setCentralWidget(self.body)
        self.detail_icons = {}
        shell = box(self.body, True)
        shell.addWidget(self.header())
        shell.addWidget(panel("line"))
        lower = box(None)
        lower.addWidget(self.sidebar())
        lower.addWidget(self.editor(), 1)
        shell.addLayout(lower, 1)
        self.style_app()
        QApplication.instance().paletteChanged.connect(self.style_app)
        self.select(1)
        self.deck.keys[1].setFocus()
        self.tray = None
        if QSystemTrayIcon.isSystemTrayAvailable():
            self.tray = QSystemTrayIcon(self.windowIcon(), self)
            self.tray.setToolTip("Rapid Access")
            menu = QMenu(self)
            menu.addAction("打开快捷键设置", self.reveal)
            menu.addAction("导出 A4 卷标…", self.export)
            menu.addAction("退出", self.quit_app)
            self.tray.setContextMenu(menu)
            self.tray.activated.connect(self.tray_clicked)
            self.tray.show()
        self.quitting = False
        for shortcut, callback in (("Ctrl+S", self.apply), ("Ctrl+P", self.export),
                                   ("Ctrl+R", self.test), ("Ctrl+Q", self.quit_app)):
            QShortcut(shortcut, self, activated=callback)
        QApplication.instance().aboutToQuit.connect(self.watcher.stop)
        self.watcher.start()

    def header(self):
        pane = QWidget()
        layout = box(pane, True, padding=(28, 0, 28, 0))
        toolbar = box(None, gap=10, padding=(0, 10, 0, 6))
        logo = QLabel()
        logo.setPixmap(mark())
        toolbar.addWidget(logo)
        toolbar.addWidget(text("Rapid Access", "brand"))
        toolbar.addWidget(text("IBM Rapid Access Keyboard III / IIIe", "model"))
        toolbar.addStretch()
        self.about_btn = button("  关于", self.about, "quiet", "关于 Rapid Access")
        self.about_btn.setAccessibleName("关于 Rapid Access")
        self.export_btn = button("  导出卷标", self.export, tip="生成三页 A4 PDF   Ctrl+P")
        toolbar.addWidget(self.about_btn)
        toolbar.addWidget(self.export_btn)
        layout.addLayout(toolbar)
        self.deck = Keybed(pane)
        for i, key in enumerate(self.deck.keys):
            key.clicked.connect(lambda checked, n=i: self.select(n, True))
        layout.addWidget(self.deck)
        return pane

    def sidebar(self):
        pane = panel("sidebar")
        pane.setFixedWidth(202)
        col = box(pane, True, gap=4, padding=(14, 16, 14, 10))
        col.addWidget(text("按键动作", "section"))
        self.choices = {}
        for kind, title in KINDS.items():
            row = button("  " + title, lambda checked, k=kind: self.pick(k), "option")
            row.setCheckable(True)
            row.setAutoExclusive(True)
            row.setIconSize(QSize(20, 20))
            indicator = QFrame(row)
            indicator.setObjectName("indicator")
            indicator.setGeometry(0, 12, 3, 18)
            indicator.setAttribute(Qt.WA_TransparentForMouseEvents)
            indicator.hide()
            row.toggled.connect(indicator.setVisible)
            self.choices[kind] = row
            col.addWidget(row)
        col.addStretch()
        col.addWidget(panel("line"))
        connection = box(None, gap=10, padding=(12, 9, 8, 1))
        self.device = QLabel()
        connection.addWidget(self.device)
        labels = box(None, True)
        self.status = text("查找键盘…", "status")
        self.status.setWordWrap(True)
        self.status.setSizePolicy(QSizePolicy.Ignored, QSizePolicy.Preferred)
        labels.addWidget(self.status)
        self.connect_button = button("重新连接", self.reconnect, "link")
        labels.addWidget(self.connect_button, 0, Qt.AlignLeft)
        connection.addLayout(labels, 1)
        col.addLayout(connection)
        return pane

    def editor(self):
        pane = QWidget()
        outer = box(pane, True)
        heading = box(None, gap=10, padding=(28, 18, 28, 18))
        self.stripe = QLabel()
        self.title = text("", "title")
        self.subtitle = text("", "sub")
        heading.addWidget(self.stripe)
        heading.addWidget(self.title)
        heading.addWidget(self.subtitle)
        heading.addStretch()
        heading.addWidget(text("卷标名称", "sub"))
        self.name = QLineEdit()
        self.name.setAccessibleName("卷标名称")
        self.name.setFixedWidth(195)
        self.name.textEdited.connect(self.rename)
        heading.addWidget(self.name)
        outer.addLayout(heading)
        outer.addWidget(panel("line"))

        area = QScrollArea()
        area.setWidgetResizable(True)
        area.setFrameShape(QFrame.NoFrame)
        area.setHorizontalScrollBarPolicy(Qt.ScrollBarAlwaysOff)
        outer.addWidget(area, 1)
        content = QWidget()
        area.setWidget(content)
        col = box(content, True, gap=10, padding=(24, 20, 24, 18))
        col.addStretch()
        self.fields = {}
        self.starters = {}
        centered = box(None)
        centered.addStretch()
        for kind in KINDS:
            detail = QWidget()
            detail.setMaximumWidth(570)
            self.fields[kind] = detail
            fields = box(detail, True, gap=18)
            if kind == "off":
                self.prompt = text("", "prompt")
                fields.addWidget(self.prompt, 0, Qt.AlignHCenter)
                cards = box(None, gap=12)
                for action in ("app", "item", "web"):
                    start = button("", lambda checked, k=action: self.pick(k), "starter")
                    start.setAccessibleName(KINDS[action])
                    start.setSizePolicy(QSizePolicy.Expanding, QSizePolicy.Preferred)
                    contents = box(start, True, gap=10, padding=(3, 17, 3, 17))
                    image = QLabel()
                    self.starters[action] = image
                    contents.addWidget(image, 0, Qt.AlignCenter)
                    contents.addWidget(text(KINDS[action]), 0, Qt.AlignCenter)
                    for child in start.findChildren(QLabel):
                        child.setAttribute(Qt.WA_TransparentForMouseEvents)
                    cards.addWidget(start, 1)
                fields.addLayout(cards)
            else:
                icon = QLabel()
                self.detail_icons[kind] = icon
                fields.addWidget(icon, 0, Qt.AlignHCenter)
                if kind == "web":
                    fields.addWidget(text("目标网址", "prompt"), 0, Qt.AlignHCenter)
                    self.url = QLineEdit()
                    self.url.setAccessibleName("网站地址")
                    self.url.setPlaceholderText("https://")
                    self.url.textEdited.connect(self.address)
                    fields.addWidget(self.url)
                else:
                    path = text("", "prompt")
                    path.setAlignment(Qt.AlignCenter)
                    path.setSizePolicy(QSizePolicy.Ignored, QSizePolicy.Preferred)
                    fields.addWidget(path)
                    buttons = box(None, gap=10)
                    buttons.addStretch()
                    if kind == "item":
                        self.file_path = path
                        buttons.addWidget(button("选择文件夹…", lambda: self.browse(True)))
                        buttons.addWidget(button("选择文件…", self.browse))
                    else:
                        self.app_path = path
                        buttons.addWidget(button("选择应用…", self.browse))
                    buttons.addStretch()
                    fields.addLayout(buttons)
            centered.addWidget(detail, 10)
        centered.addStretch()
        col.addLayout(centered)
        self.message = text("", "sub")
        self.message.setWordWrap(True)
        self.message.setAlignment(Qt.AlignCenter)
        self.message.setSizePolicy(QSizePolicy.Ignored, QSizePolicy.Preferred)
        self.message.setTextInteractionFlags(Qt.TextSelectableByMouse)
        col.addWidget(self.message)
        col.addStretch()

        outer.addWidget(panel("line"))
        foot = box(None, gap=10, padding=(28, 15, 28, 15))
        self.state = text("", "sub")
        self.state.setWordWrap(True)
        self.state.setSizePolicy(QSizePolicy.Ignored, QSizePolicy.Preferred)
        foot.addWidget(self.state, 1)
        self.undo = button("  还原此键", self.restore, "quiet")
        self.try_button = button("  试运行", self.test, tip="执行当前编辑的动作   Ctrl+R")
        self.commit = button("  应用设置", self.apply, "primary", "保存全部更改   Ctrl+S")
        for action in (self.undo, self.try_button, self.commit):
            foot.addWidget(action)
        outer.addLayout(foot)
        return pane

    def style_app(self, *_):
        dark = dark_mode()
        if dark:
            bg, rail, group, fg, sub, line, border, hover, active, accent, on = (
                "#24262c", "#1d1f24", "#2f3239", "#f4f6fa", "#b3bbcb", "#3e424d",
                "#4e535c", "#333740", "#273d5c", "#87bcff", "#001c2b")
        else:
            bg, rail, group, fg, sub, line, border, hover, active, accent, on = (
                "#ffffff", "#f6f8fb", "#ffffff", "#1a2231", "#5b677a", "#e1e6ee",
                "#cdd5e0", "#f1f5fb", "#e3edfd", "#0e5cc9", "#ffffff")
        self.setStyleSheet(f"""
            QMainWindow, QScrollArea, QScrollArea > QWidget > QWidget {{background:{bg}}}
            QLabel, QPushButton, QLineEdit {{color:{fg};font-size:15px}}
            QFrame#sidebar {{background:{rail};border-right:1px solid {line}}}
            QFrame#line {{background:{line};min-height:1px;max-height:1px}}
            QLabel#title {{font-size:21px;font-weight:600}}
            QLabel#brand {{font-size:22px;font-weight:700;padding-right:7px}}
            QLabel#model {{font-size:13px;color:{sub};padding-left:16px;border-left:1px solid {line}}}
            QLabel#section {{font-size:13px;padding:5px 12px 9px;color:{sub};font-weight:600}}
            QLabel#prompt {{font-size:18px;font-weight:600}}
            QLabel#sub {{font-size:14px;color:{sub}}}
            QLabel#status {{font-size:13px}}
            QFrame#indicator {{background:{accent};border-radius:1px}}
            QPushButton {{border:1px solid {border};background:{group};border-radius:7px;
                          padding:6px 14px;min-height:23px}}
            QPushButton:hover {{background:{hover}}}
            QPushButton:pressed {{background:{line}}}
            QPushButton#primary {{background:{accent};color:{on};border-color:{accent}}}
            QPushButton#primary:hover {{background:{"#acceff" if dark else "#084cae"}}}
            QPushButton#primary:disabled {{background:{line};border-color:{line};color:{sub}}}
            QPushButton#starter {{background:{rail};border-color:transparent;border-radius:13px;padding:0;min-height:126px}}
            QPushButton#starter:hover {{background:{active}}}
            QPushButton#option {{text-align:left;background:transparent;border-color:transparent;padding:0 12px;min-height:40px}}
            QPushButton#option:hover, QPushButton#quiet:hover {{background:{hover}}}
            QPushButton#option:checked {{color:{accent};background:{active};font-weight:600}}
            QPushButton#quiet {{background:transparent;color:{sub};border-color:transparent}}
            QPushButton#link {{color:{accent};background:transparent;border-color:transparent;padding:2px 0px;font-size:13px}}
            QPushButton#link:hover {{text-decoration:underline}}
            QPushButton:disabled,QPushButton#quiet:disabled {{color:{sub};background:transparent;border-color:transparent}}
            QLineEdit {{background:{group};border:1px solid {border};border-radius:6px;padding:6px 10px;min-height:22px}}
            QPushButton:focus,QLineEdit:focus,QPushButton#option:focus,QPushButton#quiet:focus,
            QPushButton#link:focus,QPushButton#starter:focus {{border:1px solid {accent}}}
        """)
        self.device.setPixmap(symbol("keyboard", sub, 20))
        for control, name, tint in ((self.about_btn, "about", sub), (self.export_btn, "print", fg),
                                    (self.undo, "restore", sub), (self.try_button, "play", fg),
                                    (self.commit, "save", on)):
            control.setIcon(QIcon(symbol(name, tint, 18)))
            control.setIconSize(QSize(18, 18))
        for kind, control in self.choices.items():
            icon = QIcon(symbol(kind, fg))
            icon.addPixmap(symbol(kind, accent), QIcon.Normal, QIcon.On)
            control.setIcon(icon)
            if kind != "off":
                tint = TINTS[kind]
                if dark:
                    tint = QColor(tint).lighter(158).name()
                tile = symbol(kind, tint, 52, True)
                self.starters[kind].setPixmap(tile)
                self.detail_icons[kind].setPixmap(tile)
        self.deck.update()


    @property
    def item(self):
        return self.edits[self.current]

    def select(self, i, flash=False):
        self.current = i
        self.stripe.setPixmap(mark(i))
        self.deck.select(i)
        self.title.setText(actions.NAMES[i])
        self.name.setPlaceholderText(actions.NAMES[i])
        self.name.setText(self.item.name)
        self.choices["off"].setText("  系统默认" if i in (0, 7) else "  不分配动作")
        self.prompt.setText("当前由系统处理" if i in (0, 7) else "按下这个键时，你想做什么？")
        self.url.setText(self.item.target if self.item.kind == "web" else "")
        self.refresh()
        if flash:
            self.highlight(i)

    def refresh(self):
        for i, item in enumerate(self.edits):
            self.deck.keys[i].display(item, item != self.saved[i])
        self.deck.update()
        for kind, row in self.choices.items():
            checked = kind == self.item.kind
            row.setChecked(checked)
            self.fields[kind].setVisible(checked)
        inactive = "系统默认" if self.current in (0, 7) else "未分配"
        self.subtitle.setText(inactive if self.item.kind == "off" else KINDS[self.item.kind])
        for path, title in ((self.file_path, "选择文件或文件夹"), (self.app_path, "选择要启动的应用")):
            filename = Path(self.item.target).name or self.item.target or title
            path.setText(path.fontMetrics().elidedText(filename, Qt.ElideMiddle, 392))
            path.setToolTip(self.item.target)
        self.commit.setEnabled(not self.error and self.edits != self.saved)
        self.undo.setEnabled(self.item != self.saved[self.current])
        self.try_button.setEnabled(self.item.kind != "off")
        self.state.setText("设置读取失败" if self.error else
                           "未保存 · Ctrl + S" if self.saved != self.edits else "已保存")
        note = {"off": "也可以把应用、文件夹或网址拖到窗口。",
                "web": "支持 HTTP 和 HTTPS，也可以直接拖入网页地址。",
                "app": "可以拖入应用启动器或可信的可执行文件。",
                "item": "也可以直接把文件或文件夹拖到窗口。"}[self.item.kind]
        if self.current in (0, 7):
            note = "邮件键可能同时触发系统邮件动作。" if self.current == 0 else "等待键也可能触发系统睡眠。"
        short = actions.label(self.item, self.current)
        if self.item.name.strip() and self.item.name.strip() != short:
            note = "纸条上会显示「" + short + "」"
        try:
            actions.validate(self.item)
        except ValueError as exc:
            self.try_button.setEnabled(False)
            if self.item.target:
                note = str(exc)
        self.message.setText(self.error or note)

    def rename(self, value):
        self.item.name = value
        self.refresh()

    def address(self, value):
        self.item.target = value
        self.refresh()

    def pick(self, kind):
        if self.item.kind != kind:
            self.item.kind = kind
            self.item.target = ""
            self.url.clear()
        self.refresh()
        if kind == "web":
            self.url.setFocus()

    def browse(self, directory=False):
        if directory:
            path = QFileDialog.getExistingDirectory(self, "选择文件夹")
        elif self.item.kind == "app":
            path, _ = QFileDialog.getOpenFileName(self, "选择应用或可执行文件", "/usr/share/applications",
                                                  "应用 (*.desktop);;所有文件 (*)")
        else:
            path, _ = QFileDialog.getOpenFileName(self, "选择文件")
        if path:
            self.set_file(path, self.item.kind)

    def set_file(self, path, kind):
        self.item.target = path
        self.item.kind = kind
        if self.item.name in ("", actions.NAMES[self.current]):
            self.item.name = Path(path).stem or path
        self.select(self.current)

    def dragEnterEvent(self, event):
        if len(event.mimeData().urls()) == 1:
            url = event.mimeData().urls()[0]
            if url.isLocalFile() or url.scheme() in ("http", "https"):
                event.acceptProposedAction()

    def dropEvent(self, event):
        url = event.mimeData().urls()[0]
        if url.isLocalFile():
            path = url.toLocalFile()
            self.set_file(path, "app" if path.endswith(".desktop") or (self.item.kind == "app" and os.path.isfile(path) and os.access(path, os.X_OK)) else "item")
        else:
            self.item.kind = "web"
            self.item.target = url.toString()
            self.select(self.current)
        event.acceptProposedAction()

    def restore(self):
        self.edits[self.current] = replace(self.saved[self.current])
        self.select(self.current)

    def apply(self):
        if not self.commit.isEnabled():
            return
        try:
            for i, item in enumerate(self.edits):
                if item != self.saved[i]:
                    try:
                        actions.validate(item)
                    except ValueError:
                        self.select(i)
                        raise
            actions.save(self.edits)
            self.saved = [replace(item) for item in self.edits]
            self.refresh()
            self.message.setText("已应用到本机")
        except (OSError, ValueError) as exc:
            self.message.setText(str(exc))

    def highlight(self, index):
        self.deck.pressed = index
        self.deck.update()
        if index is not None:
            self.flash.start(350)

    def execute(self, index, item):
        self.highlight(index)
        try:
            actions.run(item)
            self.message.setText(f"已请求打开「{actions.label(item, index)}」")
        except (OSError, ValueError) as exc:
            self.message.setText(str(exc))

    def test(self):
        if self.try_button.isEnabled():
            self.execute(self.current, self.item)

    def on_press(self, index):
        self.execute(index, self.saved[index])

    def set_status(self, state, message):
        self.status.setText(message)
        self.connect_button.setText("查看授权说明" if state == "denied" else "重新连接")
        self.denied = state == "denied"

    def reconnect(self):
        if getattr(self, "denied", False):
            QDesktopServices.openUrl(QUrl.fromLocalFile(str(Path(__file__).with_name("HID.md").resolve())))
        else:
            self.watcher.stop()
            self.watcher.start()

    def export(self):
        path, _ = QFileDialog.getSaveFileName(self, "导出 A4 卷标", "Rapid Access 卷标.pdf", "PDF (*.pdf)")
        if not path:
            return
        try:
            actions.export_pdf(self.edits, path)
            self.message.setText("已导出黑白、八色和校准三页 PDF")
        except (ValueError, OSError) as exc:
            QMessageBox.warning(self, "导出失败", str(exc))

    def reveal(self):
        self.showNormal()
        self.raise_()
        self.activateWindow()

    def tray_clicked(self, reason):
        if reason in (QSystemTrayIcon.Trigger, QSystemTrayIcon.DoubleClick):
            self.reveal()

    def quit_app(self):
        self.quitting = True
        self.close()

    def closeEvent(self, event):
        if self.tray and not self.quitting:
            event.ignore()
            self.hide()
            return
        if self.edits != self.saved:
            answer = QMessageBox.question(self, "退出 Rapid Access", "有尚未应用的修改。要保存吗？",
                                          QMessageBox.Save | QMessageBox.Discard | QMessageBox.Cancel,
                                          QMessageBox.Cancel)
            if answer == QMessageBox.Save:
                self.apply()
            if answer != QMessageBox.Discard and self.edits != self.saved:
                self.quitting = False
                event.ignore()
                self.reveal()
                return
        self.watcher.stop()
        if self.tray:
            self.tray.hide()
        event.accept()
        QApplication.instance().quit()

    def about(self):
        QMessageBox.about(self, "关于 Rapid Access",
            '<b>Rapid Access 0.2.0</b> · Linux 实验版<br><br>'
            '适配目标为 IBM Rapid Access Keyboard III / IIIe<br>'
            '仅识别 USB 04B3:300A，Linux 实机待验证。<br><br>'
            '项目制作者　guehie<br>'
            '个人主页　<a href="https://github.com/guehie">github.com/guehie</a><br>'
            '电子邮箱　<a href="mailto:shenlaoshi@vip.163.com">shenlaoshi@vip.163.com</a><br><br>'
            '独立社区制作，非 IBM 官方软件。')


def main():
    from PySide6.QtCore import QLockFile, QStandardPaths
    if os.geteuid() == 0:
        sys.exit("请用普通桌面用户启动 Rapid Access。")
    app = QApplication(sys.argv)
    app.setApplicationName("Rapid Access")
    app.setApplicationVersion("0.2.0")
    font = app.font()
    if font.pixelSize() < 0 and font.pointSizeF() < 10.5:
        font.setPointSizeF(10.5)
        app.setFont(font)
    folder = Path(QStandardPaths.writableLocation(QStandardPaths.RuntimeLocation))
    lock = QLockFile(str(folder / "rapid-access.lock"))
    if not lock.tryLock(0):
        QMessageBox.information(None, "Rapid Access", "无法取得运行锁。请检查托盘中是否已运行，或确认运行目录权限。")
        return
    window = Window()
    window.show()
    sys.exit(app.exec())


if __name__ == "__main__":
    main()
