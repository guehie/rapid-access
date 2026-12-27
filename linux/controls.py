"""The eight hardware keys and their editable labels share one coordinate space."""
from pathlib import Path

from PySide6.QtCore import Qt, QRectF, QPointF, QSize, QVariantAnimation, QEasingCurve
from PySide6.QtGui import (
    QColor, QPainter, QPen, QFont, QPixmap, QLinearGradient, QPalette,
    QImageReader, QPolygonF, QPainterPath, QRegion,
)
from PySide6.QtWidgets import QApplication, QPushButton, QWidget

from actions import NAMES, label

ROOT = Path(__file__).resolve().parent
ART = ROOT / "artwork" if (ROOT / "artwork").is_dir() else ROOT.parent / "artwork"
COLORS = ("#191d24", "#117047", "#ffd445", "#1d4092", "#bb2c34", "#773da3", "#8bd2f1", "#ffffff")
KINDS = {"app": "启动应用", "item": "文件或文件夹", "web": "打开网站", "off": "不分配动作"}
TINTS = {"app": "#115eca", "item": "#754fb7", "web": "#008472"}
# Factory legend coordinates align with the Windows and Mac controls.
KEYS = ((33, 71), (106, 72), (180, 72), (253, 73), (327, 72), (400, 74), (475, 73), (549, 74))


def dark_mode():
    return QApplication.palette().color(QPalette.Window).lightness() < 128


def polygon(*points):
    return QPolygonF([QPointF(x, y) for x, y in points])


def mark(index=None):
    """Product stripes, or a single stripe in the selected hardware colour."""
    pix = QPixmap((50 if index is None else 17) * 3, 72)
    pix.fill(Qt.transparent)
    pix.setDevicePixelRatio(3)
    p = QPainter(pix)
    p.setRenderHint(QPainter.Antialiasing)
    for i, color in enumerate(COLORS[1:7] if index is None else [COLORS[index]]):
        p.setPen(QPen(QColor("#8993a1"), .7) if index in (0, 7) else Qt.NoPen)
        p.setBrush(QColor(color))
        w = 5.7 if index is None else 9
        p.drawPolygon(polygon((1, 22), (7, 2), (7+w, 2), (1+w, 22)))
        p.translate(7.4, 0)
    p.end()
    return pix


def symbol(name, color, size=20, tinted=False):
    pix = QPixmap(size * 3, size * 3)
    pix.fill(Qt.transparent)
    pix.setDevicePixelRatio(3)
    p = QPainter(pix)
    p.setRenderHint(QPainter.Antialiasing)
    p.scale(size / 24, size / 24)
    ink = QColor(color)
    if tinted:
        p.setPen(Qt.NoPen)
        p.setBrush(QColor(ink.red(), ink.green(), ink.blue(), 32))
        p.drawEllipse(QRectF(0, 0, 24, 24))
        p.translate(6, 6)
        p.scale(.5, .5)
    p.setPen(QPen(ink, 1.8, Qt.SolidLine, Qt.RoundCap, Qt.RoundJoin))
    p.setBrush(Qt.NoBrush)
    if name == "app":
        for x in (3, 14):
            for y in (3, 14):
                p.drawRoundedRect(QRectF(x, y, 7, 7), 1.5, 1.5)
    elif name == "item":
        p.drawPolygon(polygon((2, 5), (9, 5), (12, 8), (22, 8), (22, 19), (2, 19)))
        p.drawLine(2, 9, 13, 9)
    elif name == "web":
        p.drawEllipse(QRectF(2, 2, 20, 20))
        p.drawEllipse(QRectF(8, 2, 8, 20))
        p.drawLine(2, 12, 22, 12)
    elif name == "off":
        p.drawEllipse(QRectF(3, 3, 18, 18))
        p.drawLine(6, 18, 18, 6)
    elif name == "about":
        p.drawEllipse(QRectF(2, 2, 20, 20))
        p.drawPoint(12, 7)
        p.drawLine(12, 11, 12, 17)
    elif name == "keyboard":
        p.drawRoundedRect(QRectF(2, 5, 20, 14), 2, 2)
        for y in (9, 12):
            for x in range(6, 19, 4):
                p.drawPoint(x, y)
        p.drawLine(8, 15, 16, 15)
    elif name == "print":
        p.drawPolyline(polygon((6, 8), (6, 3), (18, 3), (18, 8)))
        p.drawPolyline(polygon((6, 17), (2, 17), (2, 8), (22, 8), (22, 17), (18, 17)))
        p.drawRect(QRectF(6, 13, 12, 8))
        p.drawPoint(18, 11)
    elif name == "restore":
        p.drawArc(QRectF(3, 3, 18, 18), 140*16, -281*16)
        p.drawPolyline(polygon((3, 3), (3, 10), (10, 10)))
    elif name == "play":
        p.drawPolygon(polygon((6, 3), (20, 12), (6, 21)))
    elif name == "save":
        p.drawPolyline(polygon((3, 13), (9, 19), (21, 5)))
    p.end()
    return pix


def factory_image():
    path = ROOT / "origres" / "BITMAP_101.png"
    try:
        if not path.is_file() or path.stat().st_size >= 1024 * 1024:
            return None
    except OSError:
        return None
    reader = QImageReader(str(path), b"png")
    if reader.size() != QSize(659, 309):
        return None
    image = reader.read()
    return None if image.isNull() else image


class Keycap(QPushButton):
    """Keep each key independently focusable and clickable over the printed legend."""

    def __init__(self, number, parent):
        super().__init__(parent)
        self.number = number
        self.name = ""
        self.dirty = False
        self.setCursor(Qt.PointingHandCursor)
        self.setCheckable(True)
        self.setAutoExclusive(True)
        self.setShortcut("Ctrl+" + str(number+1))

    def display(self, item, dirty):
        self.name = label(item, self.number)
        self.dirty = dirty
        kind = "系统默认" if self.number in (0, 7) and item.kind == "off" else KINDS[item.kind]
        info = f"{NAMES[self.number]}，{self.name}，{kind}" + ("，未应用" if dirty else "")
        self.setAccessibleName(info)
        self.setToolTip(info + f"   Ctrl+{self.number + 1}")
        self.update()

    def paintEvent(self, event):
        # Each button is a shaped hit region. The parent draws a single continuous strip.
        pass


class Keybed(QWidget):
    def __init__(self, parent):
        super().__init__(parent)
        self.image = factory_image()
        self.keys = [Keycap(i, self) for i in range(8)]
        self.scale = 1
        self.position = 1.0
        self.pressed = None
        self.slide = QVariantAnimation(self)
        self.slide.setDuration(180)
        self.slide.setEasingCurve(QEasingCurve.OutCubic)
        self.slide.valueChanged.connect(self._position)
        self.setFixedHeight(108)

    def _position(self, value):
        self.position = value
        self.update()

    def select(self, index):
        self.keys[index].setChecked(True)
        self.slide.stop()
        if not QApplication.isEffectEnabled(Qt.UI_AnimateCombo):
            self._position(float(index))
            return
        self.slide.setStartValue(self.position)
        self.slide.setEndValue(float(index))
        self.slide.start()

    def resizeEvent(self, event):
        self.scale = min(self.width()/659, 1.92)
        s = self.scale
        self.setFixedHeight(round(53*s)+34)
        offset = (self.width()-s*659)/2
        for i, key in enumerate(self.keys):
            left = KEYS[i][0]
            right = KEYS[i+1][0] if i<7 else 632
            slope = 5 if self.image is None else 0
            hit = polygon((48 if i==0 else left+slope, 30), (654 if i==7 else right+slope, 30),
                          (621 if i==7 else right-slope, 63), (right, 65), (right, 85),
                          (left, 85), (left, 65), (15 if i==0 else left-slope, 63))
            mask = QRegion(QPolygonF([QPointF(offset+s*v.x(), 12+s*(v.y()-29)) for v in hit]).toPolygon())
            rect = mask.boundingRect()
            key.setGeometry(rect)
            key.setMask(mask.translated(-rect.x(), -rect.y()))

    def hardware(self, p, dark):
        # Clip out the old wallpaper geometrically so the blue key stays intact.
        clip = QPainterPath()
        clip.addPolygon(polygon((48,30), (654,30), (621,63), (15,63)))
        clip.addPolygon(polygon((4,76), (13,67), (30,67), (30,79), (4,79)))
        for x, width in KEYS[:7]:
            clip.addRect(QRectF(x, 67, width, 12))
        clip.addPolygon(polygon((550,67), (619,67), (622,65), (627,65), (632,70),
                                (632,76), (627,81), (622,81), (619,79), (550,79)))
        p.save()
        p.setClipPath(clip)
        p.setRenderHint(QPainter.SmoothPixmapTransform)
        p.drawImage(0, 0, self.image)
        p.fillRect(QRectF(14, 29, 641, 35), QColor(36,38,44,154) if dark else QColor(255,255,255,152))
        p.restore()

    def schematic(self, p, dark):
        p.setBrush(QColor("#1d1f24" if dark else "#f6f8fb"))
        p.setPen(QPen(QColor("#4e535c" if dark else "#cdd5e0"), .75))
        p.drawPolygon(polygon((48,30), (654,30), (621,63), (15,63)))
        for x, _ in KEYS[1:]:
            p.drawLine(x+5,30,x-5,63)
        for i, (x, width) in enumerate(KEYS):
            color = QColor(COLORS[i])
            shade = QLinearGradient(0,67,0,79)
            shade.setColorAt(0, color.lighter(118))
            shade.setColorAt(1, color)
            p.setBrush(shade)
            p.setPen(QPen(color.darker(120), .8))
            p.drawRoundedRect(QRectF(x+1,67,width-2,12), 2, 2)

    def paintEvent(self, event):
        dark = dark_mode()
        p = QPainter(self)
        p.setRenderHint(QPainter.Antialiasing)
        s = self.scale
        origin = (self.width()-659*s)/2
        p.translate(origin, 12-29*s)
        p.scale(s, s)
        if self.image is None:
            self.schematic(p,dark)
        else:
            self.hardware(p,dark)
        p.setPen(Qt.NoPen)
        for i, key in enumerate(self.keys):
            x, width = KEYS[i]
            if key.isChecked():
                color = QColor("#e9effb" if dark else "#223352")
            elif key.underMouse() or key.hasFocus():
                color = QColor("#273d5c" if dark else "#e3edfd")
            elif self.image is not None:
                color = QColor("#24262c" if dark else "white")
                color.setAlpha(214 if i==0 else 151)
            else:
                color = QColor(Qt.transparent)
            p.setBrush(color)
            if self.image is None:
                right = KEYS[i+1][0] if i<7 else 0
                p.drawPolygon(polygon((48 if i==0 else x+6,32),(650 if i==7 else right+3,32),
                                      (621 if i==7 else right-6,61),(19 if i==0 else x-3,61)))
            elif not i:
                p.drawPolygon(polygon((47,32), (103,32), (103,61), (34,61), (34,45)))
            else:
                p.drawRect(QRectF(x+1,32,width-2,29))
            if key.isDown() or self.pressed == i:
                p.fillRect(QRectF(x,67,width,12), QColor(0,0,0,130))
        p.resetTransform()
        p.translate(origin,12)
        for i, key in enumerate(self.keys):
            x, width = KEYS[i]
            slot = QRectF(s*x+4, 3*s, s*width-8, 29*s)
            font = self.font()
            font.setWeight(QFont.DemiBold if key.isChecked() else QFont.Normal)
            for px in range(16,9,-1):
                font.setPixelSize(px)
                p.setFont(font)
                if p.fontMetrics().horizontalAdvance(key.name) <= slot.width():
                    break
            p.setPen(QColor("#1a2231" if dark == key.isChecked() else "#f4f6fa"))
            p.drawText(slot, Qt.AlignCenter, p.fontMetrics().elidedText(key.name,Qt.ElideRight,int(slot.width())))
            if key.dirty:
                p.setPen(Qt.NoPen)
                p.setBrush(QColor("#87bcff" if dark else "#0e5cc9"))
                p.drawEllipse(QPointF((x+width-3)*s,53*s+6),2.5,2.5)
        p.setPen(Qt.NoPen)
        p.setBrush(QColor("#87bcff" if dark else "#0e5cc9"))
        i = min(int(self.position),6)
        a = KEYS[i][0] + KEYS[i][1]/2
        b = KEYS[i+1][0] + KEYS[i+1][1]/2
        center = (a + (self.position-i)*(b-a))*s
        length = 56 if any(k.hasFocus() for k in self.keys) else 30
        p.drawRoundedRect(QRectF(center-length/2,53*s+4,length,3),1.5,1.5)
