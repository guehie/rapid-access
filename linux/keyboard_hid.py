"""Read the IBM 04B3:300A consumer interface with Linux hidraw."""

import errno
import os
from pathlib import Path
import selectors
import stat
import threading


HID = Path("/sys/bus/hid/devices")
MAIL = 0x000C018A  # Consumer / AL Email Reader


def _layout(descriptor):
    """Check the input collections and locate Mail without assuming a bit number."""
    fields, saved, usages, collections = {}, [], [], []
    bits = {}
    mail = None
    consumer_aux = False
    pos = 0
    while pos < len(descriptor):
        prefix = descriptor[pos]
        size = (0, 1, 2, 4)[prefix & 3]
        pos += 1
        if prefix == 0xFE or pos + size > len(descriptor):
            raise ValueError("不支持的 HID 描述符")
        tag = prefix & 0xFC
        value = int.from_bytes(descriptor[pos:pos + size], "little")
        pos += size
        if tag == 0xA4:  # Push / Pop global state
            saved.append(fields.copy())
        elif tag == 0xB4:
            if not saved:
                raise ValueError("无效的 HID 描述符")
            fields = saved.pop()
        elif tag & 0x0C == 4:  # Global item
            fields[tag] = value
        elif tag in (0x08, 0x18, 0x28):  # Usage, minimum, maximum
            usage = value if size == 4 else (fields.get(0x04, 0) << 16) | value
            if usage >> 16 == 7 or usage in (0x10006, 0x10007):
                raise ValueError("已跳过含普通键盘的接口")
            if tag == 0x28:
                if not usages or usage < usages[-1][0]:
                    raise ValueError("无效的 HID 用途范围")
                usages[-1] = (usages[-1][0], usage)
            else:
                usages.append((usage, usage))
        elif tag & 0x0C == 0:  # Main item consumes the local usages
            if tag == 0xA0:
                collections.append(usages[0][0] if usages else 0)
            elif tag == 0xC0:
                if not collections:
                    raise ValueError("无效的 HID 集合")
                collections.pop()
            elif tag == 0x80:  # Input
                report = fields.get(0x84, 0)
                width, count = fields.get(0x74, 0), fields.get(0x94, 0)
                offset = bits.get(report, 0)
                bits[report] = offset + width * count
                if width == 0 or count == 0 or bits[report] > 32768:
                    raise ValueError("无效的 HID 输入长度")
                if collections and collections[0] >> 16 == 0x0C and not value & 1:
                    consumer_aux |= report == 3
                    index = 0
                    for low, high in usages:
                        if low <= MAIL <= high:
                            index += MAIL - low
                            if value & 2 and index < count and width == 1:
                                mail = (report, offset + index, 1, 1, 1)
                            elif not value & 2:  # Array selectors start at Logical Minimum.
                                code = fields.get(0x14, 0) + index
                                if 0 < code < (1 << width):
                                    mail = (report, offset, width, count, code)
                            break
                        index += high - low + 1
            usages.clear()

    lengths = {rid: 1 + (length + 7) // 8 for rid, length in bits.items()}
    if collections or saved or not consumer_aux or lengths.get(3) != 4:
        raise ValueError("未识别到兼容的快捷键报告")
    return lengths, mail


class _Edges:
    def __init__(self, descriptor):
        self.lengths, self.mail = _layout(descriptor)
        self.held = 0

    def press(self, data):
        if not data or len(data) != self.lengths.get(data[0]):
            return []
        now = self.held
        if data[0] == 3:
            now = (now & 1) | ((data[2] & 0x3F) << 1) | ((data[3] & 4) << 5)
        if self.mail and data[0] == self.mail[0]:
            _, start, width, count, code = self.mail
            payload = int.from_bytes(data[1:], "little")
            mask = (1 << width) - 1
            down = any((payload >> (start + i * width)) & mask == code for i in range(count))
            now = (now & ~1) | int(down)
        pressed = now & ~self.held
        self.held = now
        return [index for index in range(8) if pressed & (1 << index)]


class Keyboard:
    """Both callbacks run on the worker thread. Call start/stop on the UI thread."""

    def __init__(self, on_press, on_status):
        self.on_press = on_press
        self.on_status = on_status
        self._thread = None
        self._stop = threading.Event()
        self._last = None

    def start(self):
        if self._thread and self._thread.is_alive():
            return
        self._last = None
        self._stop.clear()
        self._thread = threading.Thread(target=self._run, name="IBM HID", daemon=True)
        self._thread.start()

    def stop(self):
        self._stop.set()
        if self._thread and self._thread is not threading.current_thread():
            self._thread.join()

    def _status(self, state, message):
        if not self._stop.is_set() and self._last != (state, message):
            self._last = state, message
            self.on_status(state, message)

    def _run(self):
        while not self._stop.is_set():
            try:
                self._connect()
                self._status("waiting", "等待连接键盘")
            except ValueError as error:
                self._status("error", str(error))
            except PermissionError:
                self._status("denied", "需要快捷键接口的读取权限")
            except OSError as error:
                if error.errno in (errno.ENOENT, errno.ENODEV, errno.ENXIO, errno.EIO):
                    self._status("waiting", "等待连接键盘")
                else:
                    self._status("error", f"无法读取键盘（{error.errno}）")
            self._stop.wait(1)

    def _connect(self):
        for entry in HID.glob("0003:04B3:300A.*"):
            device = entry.resolve(strict=True)
            interface = device.parent
            if (interface / "bInterfaceNumber").read_text().strip() != "01":
                continue
            if (interface / "bInterfaceClass").read_text().strip() != "03":
                continue
            if (interface / "bInterfaceProtocol").read_text().strip() != "00":
                continue
            decoder = _Edges((device / "report_descriptor").read_bytes())
            for node in (device / "hidraw").glob("hidraw[0-9]*"):
                fd = os.open(Path("/dev") / node.name, os.O_RDONLY | os.O_NONBLOCK | os.O_NOFOLLOW)
                try:
                    # Hotplug can reuse /dev/hidrawN between discovery and open.
                    info = os.fstat(fd)
                    number = f"{os.major(info.st_rdev)}:{os.minor(info.st_rdev)}"
                    if stat.S_ISCHR(info.st_mode) and (Path("/sys/dev/char") / number).resolve() == node:
                        self._listen(fd, decoder)
                        return
                finally:
                    os.close(fd)

    def _listen(self, fd, decoder):
        with selectors.DefaultSelector() as events:
            events.register(fd, selectors.EVENT_READ)
            self._status("connected", "键盘已连接" if decoder.mail else "已连接 · 未识别邮件键")
            while not self._stop.is_set():
                if not events.select(timeout=0.15):
                    continue
                try:
                    data = os.read(fd, 4096)
                except BlockingIOError:
                    continue
                if not data:
                    return
                for index in decoder.press(data):
                    if not self._stop.is_set():
                        self.on_press(index)
