"""Local key assignments and label export for Linux Rapid Access."""
import json
import os
import re
import shutil
import stat
from dataclasses import asdict, dataclass
from pathlib import Path

from PySide6.QtCore import QFileDevice, QIODevice, QMarginsF, QProcess, QSaveFile, Qt, QUrl
from PySide6.QtGui import QDesktopServices, QFont, QImage, QPageSize, QPainter, QPainterPath, QPdfWriter


NAMES = ["电子邮件", *(f"快捷键 {i}" for i in range(1, 7)), "等待"]
KINDS = ("off", "app", "item", "web")


@dataclass
class Mapping:
    name: str
    kind: str = "off"
    target: str = ""


def label(item: Mapping, index: int) -> str:
    text = item.name.strip() or NAMES[index]
    remaining = 14
    for i, char in enumerate(text):
        remaining -= 1 if char.isascii() else 2
        if remaining < 0 or not char.isprintable():
            return text[:i]
    return text


def _config() -> Path:
    base = Path(os.getenv("XDG_CONFIG_HOME", ""))
    if not base.is_absolute():
        base = Path.home() / ".config"
    return base / "rapid-access" / "mappings.json"


def load() -> list[Mapping]:
    path = _config()
    try:
        info = path.lstat()
        if not stat.S_ISREG(info.st_mode) or info.st_uid != os.getuid() or info.st_mode & 0o022:
            raise PermissionError("设置文件须归当前用户所有，且不能允许其他人写入。")
        records = json.loads(path.read_text(encoding="utf-8"))
        if not isinstance(records, list) or len(records) != len(NAMES):
            raise ValueError
        items = [Mapping(**r) for r in records]
        for item in items:
            if item.kind not in KINDS or not isinstance(item.name, str) or not isinstance(item.target, str):
                raise ValueError
        return items
    except FileNotFoundError:
        return [Mapping(name) for name in NAMES]
    except (OSError, ValueError, TypeError) as exc:
        raise ValueError(f"无法读取设置，请检查格式、所有者和权限。文件位于 {path}") from exc


def save(items: list[Mapping]) -> None:
    if len(items) != len(NAMES):
        raise ValueError("需要完整的八个键位。")
    path = _config()
    saved = load()
    for index, item in enumerate(items):
        if item != saved[index]:
            try:
                validate(item)
            except ValueError as exc:
                raise ValueError(f"「{NAMES[index]}」{exc}") from exc
    try:
        path.parent.mkdir(mode=0o700, parents=True, exist_ok=True)
        data = json.dumps([asdict(x) for x in items], ensure_ascii=False, indent=2).encode("utf-8")
        output = QSaveFile(str(path))
        if not output.open(QIODevice.OpenModeFlag.WriteOnly):
            raise OSError
        if not output.setPermissions(QFileDevice.Permission.ReadOwner | QFileDevice.Permission.WriteOwner):
            raise OSError
        if output.write(data) != len(data) or not output.commit():
            raise OSError
    except (OSError, UnicodeError) as exc:
        raise OSError(f"无法保存设置，请检查 {path.parent} 的写入权限和磁盘空间。") from exc


def _url(text: str) -> QUrl:
    text = text.strip()
    url = QUrl(text if "://" in text else "https://" + text, QUrl.ParsingMode.StrictMode)
    if (not url.isValid() or url.scheme() not in ("http", "https") or not url.host()
            or "@" in url.authority() or "\\" in text):
        raise ValueError("请输入 HTTP 或 HTTPS 网址，且不要包含用户名和密码。")
    return url


def validate(item: Mapping) -> None:
    if item.kind == "off":
        return
    if item.kind == "web":
        _url(item.target)
        return
    path = Path(item.target)
    if not path.is_absolute() or "\x00" in item.target:
        raise ValueError("请重新选择目标。")
    try:
        mode = path.stat().st_mode
    except OSError as exc:
        raise ValueError("无法访问目标，请检查路径和权限。") from exc
    if item.kind == "app":
        if not stat.S_ISREG(mode) or not (path.suffix == ".desktop" or os.access(path, os.X_OK)):
            raise ValueError("请选择可执行的应用或 .desktop 启动器。")
        if path.suffix == ".desktop" and not shutil.which("gio"):
            raise ValueError("打开 .desktop 需要 gio，也可直接选择应用的可执行文件。")
    elif item.kind != "item" or not (stat.S_ISREG(mode) or stat.S_ISDIR(mode)):
        raise ValueError("找不到文件或文件夹，请重新选择。")


def run(item: Mapping) -> None:
    validate(item)
    if item.kind == "off":
        raise ValueError("此键未分配动作。")
    if item.kind == "app":
        if Path(item.target).suffix == ".desktop":
            ok, _ = QProcess.startDetached("gio", ["launch", item.target])
        else:
            ok, _ = QProcess.startDetached(item.target, [])
    else:
        url = _url(item.target) if item.kind == "web" else QUrl.fromLocalFile(item.target)
        ok = QDesktopServices.openUrl(url)
    if not ok:
        raise OSError("无法打开目标，请检查文件权限或默认应用。")


def _draw_names(painter: QPainter, items: list[Mapping], page: int) -> None:
    # Follow macOS/Mapping.swift. All geometry except the name overlay is in A4.pdf.
    mm = 300 / 25.4
    step = mm / 0.998
    font = QFont()
    font.setPixelSize(round(8 * 300 / 72))
    font.setWeight(QFont.Weight.Medium)
    white = (0, 1, 6, 7) if page == 1 else (0, 1, 3, 4, 5)
    for index, item in enumerate(items):
        # Outlines keep Chinese labels independent of the printer's installed fonts.
        glyphs = QPainterPath()
        glyphs.addText(0, 0, font, label(item, index))
        box = glyphs.boundingRect()
        scale = min(1, 20 * step / max(1, box.width()), 7 * step / max(1, box.height()))
        painter.save()
        painter.translate(15 * mm + 6.5 * step, 41 * mm + (213 - 19 - index * 25) * step)
        painter.rotate(-90)
        painter.scale(scale, scale)
        painter.translate(-box.center())
        painter.fillPath(glyphs, Qt.GlobalColor.white if index in white else Qt.GlobalColor.black)
        painter.restore()


def _pages(master: Path):
    # Only the fixed, Pillow-generated master from templates/labels.py is supported.
    # Its three full-page JPEGs already have the calibrated 300 dpi dimensions.
    data = master.read_bytes()
    streams = list(re.finditer(
        rb"/Subtype /Image\s+/Width 2480\s+/Height 3508\s+/Filter /DCTDecode\s+"
        rb"/BitsPerComponent 8\s+/ColorSpace /DeviceRGB\s+/Length (\d+)\s+>>stream\r?\n",
        data,
    ))
    if len(streams) != 3:
        raise ValueError("A4 底稿格式不符，请恢复随软件提供的三页底稿。")
    for stream in streams:
        start = stream.end()
        image = QImage.fromData(data[start:start + int(stream[1])])
        if (image.width(), image.height()) != (2480, 3508):
            raise ValueError("A4 底稿图像无效，请恢复原始底稿。")
        yield image


def _write_pdf(items: list[Mapping], output: QSaveFile, master: Path) -> None:
    writer = QPdfWriter(output)
    writer.setTitle("Rapid Access · A4 卷标")
    writer.setPageSize(QPageSize(QPageSize.PageSizeId.A4))
    writer.setResolution(300)
    writer.setPageMargins(QMarginsF())
    painter = QPainter(writer)
    if not painter.isActive():
        raise OSError("无法创建 PDF。")
    try:
        painter.setRenderHint(QPainter.RenderHint.LosslessImageRendering)
        for page, image in enumerate(_pages(master), 1):
            if page > 1 and not writer.newPage():
                raise OSError("无法添加 PDF 页面。")
            painter.drawImage(0, 0, image)
            if page < 3:
                _draw_names(painter, items, page)
    finally:
        painter.end()


def export_pdf(items: list[Mapping], path: str) -> None:
    folder = Path(__file__).resolve().parent
    master = folder / "A4.pdf"
    if not master.is_file():
        master = folder.parent / "macOS" / "A4.pdf"
    target = Path(path)
    if not master.is_file() or len(items) != len(NAMES):
        raise ValueError("请检查 A4 底稿和八个键位。")
    if target.suffix.lower() != ".pdf" or target.is_symlink() or target.resolve() == master.resolve():
        raise ValueError("请选择新的 PDF 文件名，请勿覆盖打印底稿。")
    output = QSaveFile(str(target))
    if not output.open(QIODevice.OpenModeFlag.WriteOnly):
        raise OSError("无法创建 PDF 文件，请检查写入权限。")
    try:
        _write_pdf(items, output, master)
        if not output.commit():
            raise OSError("无法写入文件。")
    except OSError as exc:
        raise OSError("导出失败，请检查底稿、磁盘空间和目标文件夹权限。") from exc
