# Linux 键盘连接

设备层使用 Python 标准库和 Linux 的 [hidraw 接口](https://docs.kernel.org/hid/hidraw.html)。适配目标为 **USB 04B3:300A**。即使型号名称相近，[04B3:3003](https://usb-ids.gowdy.us/read/UD/04b3) 也未纳入本版支持范围。先以普通用户运行，程序会自动查找已连接的键盘，断开后每秒重试。

## 需要读取权限时

如果界面已显示连接，无需安装规则。若提示「需要快捷键接口的读取权限」，可在使用 systemd-logind 的 Linux 桌面中从本文件所在目录执行下列命令。已有同名本地规则时先核对其内容，保留原有定制。

```sh
sudo install -m 0644 70-rapid-access.rules /etc/udev/rules.d/70-rapid-access.rules
sudo udevadm control --reload-rules
```

重新插拔键盘。管理员权限只用于安装和重新加载规则。请以普通用户启动应用，无需加入 `input` 组或开放所有输入设备。

这条 [udev 规则](https://www.freedesktop.org/software/systemd/man/latest/udev.html) 通过 [USB 接口的 modalias](https://github.com/torvalds/linux/blob/master/drivers/usb/core/sysfs.c) 限定厂商、产品、接口号 `01`、HID 类 `03` 和协议 `00`。系统的 `uaccess` 机制可能给当前本地会话该节点的读写权限，应用只以只读方式打开。非 logind 环境请让管理员仅为对应的 hidraw 节点授予读取权限。

撤销时只移除本次安装的规则，若此前有同名文件则恢复原件，再执行 `sudo udevadm control --reload-rules` 并重新插拔。

## 核对键位

- 先用无副作用的目标测试中间六键。对应报告 ID 为 3，共 4 字节，含报告号。第 3 字节的低 6 位对应快捷键 1 至 6，第 4 字节的 `0x04` 对应等待键。长按只触发一次。
- 邮件键从同一接口的 [HID 描述符](https://docs.kernel.org/hid/hidintro.html) 查找消费控制用途 `0x018A`。若界面显示「未识别邮件键」，仍可使用其余键。软件不访问通用输入事件节点，也不会抢占设备或更改桌面电源设置。
- 邮件和等待可能同时触发桌面默认行为。**测试等待键前请保存工作，电脑可能睡眠。**
- 若一直未连接，先检查 USB 标识，再确认系统中有对应的 `/sys/bus/hid/devices/0003:04B3:300A.*/hidraw/` 节点。软件会跳过含普通打字键的接口。反馈时附发行版、内核版本、USB 标识和界面状态即可，无需提交打字记录。

本版为实验性适配。已用模拟数据检查按下、释放、长按、多键、邮件用途识别及监听线程重启。设备接口号、报告格式、热插拔、会话权限和桌面行为仍需在 Linux 实机核对。
