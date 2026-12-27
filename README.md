# Rapid Access

**给 IBM Rapid Access Keyboard IIIe（SK-8809）的八颗快捷键换一套用法。**

绿色键打开常用网站，黄色键查看日历，红色键启动音乐播放器。给每颗键取个名字，印成一条卷标，剪下后装回键盘。

[guehie](https://github.com/guehie) 制作　·　[联系作者](mailto:shenlaoshi@vip.163.com)　·　**v0.2.0 预览版**　·　仅匹配 USB `04B3:300A`

![IBM SK-8809 八键区实拍，黄色键已选中](docs/keyboard-demo.png)

[正面全图](https://blogger.googleusercontent.com/img/b/R29vZ2xl/AVvXsEhMt6E0MXjSIHJBQpoRptrwSNVteDWe5jBOiqlUeB6N-4PN-zYXa_TOo0NY4yoHEh3oSHN6iJvtXRiKChvaDIIDuZOMOWCILwRCJtqfiiZRH2r0a-8EhpbP5qG_aFnNycOaaC7XGF8_Nfc/s1600/ibm_sk8809_02.jpg) · [斜侧全图](https://blogger.googleusercontent.com/img/b/R29vZ2xl/AVvXsEjA4xsdUXb6eRVDrBqLjYfSnIolvxYsHgrZKVV9wCOsyJAwoF-_lIHhDKE7_YtKXplAPKTmlXSznJdGBEbgrzeoZ2YTS4JD_wK4cfGcfOlNjQ4S1mDF74NhGj8gpBiGItnwiYmsPPgncDs/s1600/ibm_sk8809_01.jpg) · 整机实拍来源于[甲虫工作室](https://bugworkshop.blogspot.com/2018/07/ibmsk-8809-usb.html?m=0)。上图是项目拍摄的局部特写。

## 下载与预览

| 系统 | 软件包 | 功能 | 窗口预览 |
| --- | --- | --- | --- |
| Windows 10 / 11 | [便携版 ZIP](docs/downloads/Rapid-Access-Windows.zip) | 应用、文件、文件夹、网址、组合键、系统功能 | [浅色](docs/windows.png) · [深色](docs/windows-dark.png) |
| macOS 13+ | [通用实验版 ZIP](docs/downloads/Rapid-Access-macOS.zip) | 支持 Apple 芯片和 Intel，可拖入应用、文件、目录和网址 | [浅色](docs/macOS.png) · [深色](docs/macOS-dark.png) |
| Linux 桌面 | [实验版 ZIP](docs/downloads/Rapid-Access-Linux.zip) | Python 3.10+ 与 Qt 6，可指定应用、文件、目录和网址 | [浅色](docs/linux.png) · [深色](docs/linux-dark.png) |

只想换纸条？直接下载 [A4 黑白版、八色版与校准页](docs/downloads/Rapid-Access-A4.pdf)。在本地打开 [`docs/index.html`](docs/index.html)，可以试按彩键、改名和观看装入卷标的演示。

## 第一次设置

以给绿色键分配网站为例。即使还没接键盘，也可以先编辑和预览。

1. 点窗口顶部的绿色键或对应卷标，在左侧选择「打开网站」。
2. 在右侧填入常用网址，把卷标名称改成「浏览器」。顶部会立即显示新名字。
3. 点「测试动作」或「试运行」会实际打开网址。确认后点「应用设置」。Windows 保存当前键，macOS 和 Linux 保存全部修改。

<details>
<summary>展开查看 macOS 设置示例</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/macOS-dark.png">
  <img src="docs/macOS.png" alt="Mac 设置窗口。顶部预览八个卷标，左侧选择按键动作，右侧编辑目标">
</picture>

</details>

## 我的键盘能用吗？

先看键盘背面的型号，再核对 USB 标识。Windows、macOS 和 Linux 当前均只匹配 **`04B3:300A`**。八颗彩键的位置相同，按键数据格式仍可能不同。

| 型号或系列 | USB 标识 | 本版状态 |
| --- | --- | --- |
| [IBM SK-8809](https://deskthority.net/wiki/IBM_part_numbers) · Rapid Access IIIe（USB RAK III Lite） | `04B3:300A` | 当前匹配目标。地区版和按键响应仍需实物验证 |
| [Rapid Access III](https://www.ibm.com/support/pages/keyboard-and-mouse-accessories-ibm-intellistation-m-pro-type-6231-6849) | `04B3:3003` | 原版驱动列出该编号，当前版未启用 |
| Media Access Pro | `04B3:3004` | 当前版未适配 |

[USB 设备表](https://usb-ids.gowdy.us/read/UD/04b3)区分以上三个编号。外观相近的 [SK-8805](https://thinkpad-museum.de/en/collection/sk8805/) 也请先查设备标识，尚未确认能与 SK-8809 通用。不同固件和转接器尚未验证。

**核对背标上的 FRU**　[IBM 维修手册第 188–189 页](https://ps-2.kev009.com/pccbbs/netvista/24p2928.pdf#page=188)列出 39 个 IIIe 备件编号，包括中文／美式 `19K1915`、美式 `19K1910`、英式 `19K1945`、日语 `19K1928` 和 `19K1908`、德语 `19K1922`、法语 `19K1919`。[另一份 IBM 手册](https://ps-2.kev009.com/pccbbs/netvista_pdf/24p2974.pdf#page=93)把前两个编号列在 USB RAK III Lite 名下。完整清单可在本地介绍页的「兼容性」中展开。备件编号用于辨认布局，无法代替实机验证。

**查询 USB 标识**

- **Windows**　在设备管理器打开设备属性，选「详细信息 → 硬件 ID」，查找 `VID_04B3&PID_300A`。
- **macOS**　在「系统信息 → USB」中核对厂商 ID `0x04b3` 和产品 ID `0x300a`。
- **Linux**　运行 `lsusb`，查找 `04b3:300a`。

中间六颗彩键通过消费控制接口发送报告 ID 3。两端的电子邮件键和等待键还会发送系统事件。**初次设置建议先试中间六键。测试等待键前请保存工作，电脑可能进入睡眠。**

Windows 使用 WinForms 和系统 HID 接口，macOS 使用 SwiftUI 和 IOKit，Linux 使用 Qt 6 和 hidraw。三端都在用户空间工作，无需另装内核驱动。

## Windows 10 / 11

1. 解压后双击 `RapidAccess.exe`。窗口上方显示键盘连接状态，后台会重试连接。设置和监听在同一个程序里。
2. 点选顶部的彩键或卷标，在左侧选择动作，在右侧设置目标。修改卷标名称时，顶部会同步预览。键位图获得焦点时，可按左右方向键、Home 和 End 切换。点击「测试动作」会实际执行目标。
3. 按 **Ctrl + S** 应用当前键，或点「还原此键」撤回未应用的编辑。**Ctrl + P** 打开卷标预览。收起窗口后双击托盘图标可返回，右键退出会停止监听。

沿用当前用户的 `HKCU\Software\Silitek\RAK III` 配置。如果装有旧版，请先备份这个注册表项、退出旧设置程序及后台，以免重复处理。程序会在本机枚举应用，点击「读取本机书签」后才读取支持的浏览器书签。兼容旧版的 `%LOCALAPPDATA%\RAKDaemon\buttons.ini`，本地诊断日志位于该目录的 `daemon.log`。反馈时请先删去路径、网址和个人信息。

**等待键与电源行为**　默认由 Windows 处理，即使已保存自定义动作也不会接管。高级选项 `RapidAccess.exe --manage-sleep` 会周期性将当前电源计划在交流和电池供电下的睡眠按钮动作改为「不采取任何操作」。它可能影响其他设备，退出后更改仍会保留。先记下两项原值，退出后在电源选项中恢复。接管后，未配置自定义动作的等待键仍会请求睡眠。邮件键和接管后的睡眠键使用系统级键盘钩子，无法区分其他键盘发出的同名系统键。

## macOS 13 或更高版本

支持 Apple 芯片及 Intel。将 `Rapid Access.app` 放入「应用程序」后打开。在菜单栏的键盘图标中可以重新打开设置或退出。

- 点顶部卷标或彩键，或按 **⌘1 至 ⌘8** 切换。可将应用、文件、文件夹或网址拖入右侧编辑区。按 **⌘R** 试运行，**⌘S** 应用全部更改，**⌘P** 导出卷标。实体按键使用已应用的设置，「试运行」和导出 PDF 使用当前编辑内容。
- 实物监听需要「系统设置 → 隐私与安全性 → 输入监控」权限。授权后点重新连接，必要时退出并重开应用。仅编辑或导出时可以不授权。
- 只匹配目标设备的消费控制集合。按下时短暂高亮对应键，持续按住不重复触发。邮件键可能与系统行为同时触发，等待键可能使电脑睡眠。先保存工作，再试这两颗键。
- 映射留在本机的 `io.github.guehie.rapidaccess` 偏好设置中。应用或文件搬家后请重新选择。

## Linux 桌面实验版

1. 解压 [Linux 软件包](docs/downloads/Rapid-Access-Linux.zip)。在含 `start.sh` 的文件夹中运行 `sh start.sh --setup`。需要 Python 3.10+、venv、图形桌面和一款中文字体。该命令在当前目录创建独立环境并安装 PySide6-Essentials。之后执行 `sh start.sh`。
2. 点顶部卷标或彩键，在左侧选动作，将文件、目录或网址拖入右侧。用 **Ctrl + 1 至 8** 切换按键，**Ctrl + R** 试运行，**Ctrl + S** 保存，**Ctrl + P** 导出三页 PDF。
3. 后台只读匹配的消费控制接口。请以普通账户使用，若系统拒绝访问可参阅 [硬件授权与撤销说明](linux/HID.md)。邮件键和等待键可能同时触发桌面默认行为。

详见 [启动指南](linux/README.md) 和 [动作与设置](linux/ACTIONS.md)。

## 打印新卷标

[下载三页 A4 示例和贴边标尺（PDF）](docs/downloads/Rapid-Access-A4.pdf)

示例 PDF 依次为黑白、八色和贴边标尺校准页。先打印第 3 页核对实物，再按需要打印第 1 或 2 页。选 **A4 纵向、实际大小 100%**，关闭适应页面。成品页的 100 mm 标尺用来复查打印缩放。

| 成品项目 | 数值 |
| --- | --- |
| 平行长边 | 各 200 mm，8 格各 25 mm |
| 高度和两端斜切偏移 | 各 13 mm |
| 两个尖端的外接总长 | 213 mm |
| 端部内角 | 45°、135° |
| 已校准的输出比例 | 两个方向均为 0.998，制图值为目标值除以 0.998 |

裁剪时只剪外框，顺时针转 90°。电子邮件键在左，等待键在右。彩色版从左到右为黑、绿、黄、深蓝、红、紫、浅蓝、白。网页可试改名称和查看安装动画，示例 PDF 保持固定内容。自定义卷标请在桌面软件中生成。

## 使用自己的原厂键位图

公开包附带自绘示意图。如有原版 659 × 309 像素的 `BITMAP_101.png`，可在本地使用。更换键位图只影响设置窗口，打印尺寸保持不变。

- **Windows**　在 `RapidAccess.exe` 旁新建 `origres` 文件夹，放入图片。请从托盘退出后重开。
- **Linux**　将图片放到 `rapid_access.py` 旁的 `origres` 文件夹，然后重启应用。
- **macOS**　请使用下方的本地构建方法。将图片复制到自用应用副本的 `Contents/Resources/` 后，再对该副本执行本地签名和校验。保留发布用的构建目录原样。

## 本地构建与网页

- **Windows**　双击 [windows/build.cmd](windows/build.cmd)，调用系统 .NET Framework 4.x C# 编译器，生成 `windows\out\RapidAccess.exe`。键位示意和安装指南随程序提供。
- **Mac**　安装包含 Swift 和 macOS SDK 的 Xcode 命令行工具，在项目根目录运行 `bash macOS/build.command`。产物为 `macOS/build/Rapid Access.app`，脚本执行本地签名检查。
- **Linux**　在仓库的 `linux/` 目录执行 `sh start.sh --setup`。发布独立包时，将 `artwork/` 和 `macOS/A4.pdf` 复制到 `linux/` 目录内，排除虚拟环境和缓存。直接从仓库运行时会自动查找这两个资源。
- **模板**　常规构建直接用仓库中的底稿。维护模板时在装有 Pillow 和系统中文字体的 macOS 上运行 `python3 templates/labels.py`，更新示例 PDF、Mac 空白底稿和 Windows 安装图。更新后重新构建两端程序并刷新 Linux 包的底稿。
- **网站**　直接打开 `docs/index.html` 即可预览，无构建步骤。作为 GitHub Pages 项目站时可选择主分支的 `/docs`。下载按钮指向同目录下的 `downloads/`，发布新版本时请同步替换安装包与截图。

## 验证情况与反馈

| 平台 | 已检查 | 仍待验证 |
| --- | --- | --- |
| Windows | CrossOver 编译、浅深色窗口、配置编辑、还原和 A4 绘图 | 原生 Windows 10 / 11 与实体键盘 |
| macOS | 本机启动、通用包签名、窗口、模拟按键和三页 PDF | 实物键盘、输入监控、插拔与系统键 |
| Linux | Qt 离屏窗口、配置读写和 PDF 导出，合成报告的八键解析和监听重启 | Linux 桌面、权限、托盘与实体键盘 |

Windows 包尚未做发布签名，Mac 包仅本地签名，未经开发者签名及公证。三端的实物按键顺序、插拔、两端系统键及不同打印机的成品尺寸都需要在目标环境复核。

欢迎发邮件到 [shenlaoshi@vip.163.com](mailto:shenlaoshi@vip.163.com)，附上系统版本、键盘 USB 标识、出问题的键和复现步骤。打印偏差请同时说明 100 mm 标尺实测长度及打印缩放选项。

本项目由 [guehie](https://github.com/guehie) 独立制作，与 IBM 无隶属关系。IBM 和相关产品名用于说明兼容性。此目录不包含原厂安装包或提取的原厂位图。
