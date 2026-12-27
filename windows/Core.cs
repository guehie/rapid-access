// Core.cs - RAK3Config v2.1 core: theme, registry model, key simulation,
// system actions, program enumeration, browser bookmarks, drawing helpers.
// C#5 / .NET 4.0 compatible (csc.exe with no SDK).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace RAK3
{
    // ---------------- theme ----------------
    static class Theme
    {
        public static int Mode = 0; // 0 follow system, 1 light, 2 dark
        public static bool Dark;
        public static Color Bg, Panel, Panel2, Input, Text, Sub, Accent, Border, ListBg, ListText, TileHover, Key, KeyBorder, KeyText;
        public static Color StripA, StripB, StripTab, StripTabText, StripBorder;
        public static Color Rail { get { return System.Windows.Forms.SystemInformation.HighContrast ? Bg : Dark ? Color.FromArgb(29,31,36) : Color.FromArgb(246,248,251); } }
        public static Color Selection { get { return System.Windows.Forms.SystemInformation.HighContrast ? SystemColors.Highlight : Dark ? Color.FromArgb(39,61,92) : Color.FromArgb(227,237,253); } }
        public static Color OnAccent { get { return System.Windows.Forms.SystemInformation.HighContrast ? SystemColors.HighlightText : Dark ? Color.FromArgb(0, 28, 43) : Color.White; } }

        public static bool SystemDark()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("AppsUseLightTheme");
                        if (v is int) return (int)v == 0;
                    }
                }
            }
            catch { }
            return false;
        }

        public static void Apply()
        {
            Dark = Mode == 2 || (Mode == 0 && SystemDark());
            if (System.Windows.Forms.SystemInformation.HighContrast)
            {
                Bg = Panel = Panel2 = Input = ListBg = Key = TileHover = SystemColors.Window;
                Sub = Text = KeyText = KeyBorder = ListText = Border = SystemColors.WindowText;
                Accent = SystemColors.Highlight;
                return;
            }
            if (Dark)
            {
                Bg = Panel = Panel2 = ListBg = Color.FromArgb(36, 38, 44);
                Text = ListText = KeyText = Color.FromArgb(244, 246, 250);
                Input = Key = Color.FromArgb(47, 50, 57);
                Sub = Color.FromArgb(179, 187, 203);
                Accent = Color.FromArgb(135, 188, 255);
                Border = Color.FromArgb(62, 66, 77);
                TileHover = Color.FromArgb(51, 55, 64);
                KeyBorder = Color.FromArgb(78, 83, 92);
                StripA = Color.FromArgb(43, 43, 43); StripB = Color.FromArgb(32, 32, 32);
                StripTab = Color.FromArgb(61, 61, 61); StripTabText = Color.FromArgb(245, 245, 245); StripBorder = Color.FromArgb(86, 86, 86);
            }
            else
            {
                Bg = Panel = Panel2 = ListBg = Input = Key = Color.White;
                Text = ListText = KeyText = Color.FromArgb(26, 34, 49);
                Sub = Color.FromArgb(91, 103, 122);
                Accent = Color.FromArgb(14, 92, 201);
                Border = Color.FromArgb(225, 230, 238);
                TileHover = Color.FromArgb(241, 245, 251);
                KeyBorder = Color.FromArgb(205, 213, 224);
                StripA = Color.FromArgb(255, 255, 255); StripB = Color.FromArgb(244, 244, 244);
                StripTab = Color.FromArgb(255, 255, 255); StripTabText = Color.FromArgb(29, 29, 29); StripBorder = Color.FromArgb(209, 209, 209);
            }
        }
    }

    // ---------------- key model / registry ----------------
    static class Model
    {
        public class KeyDef
        {
            public string RegName, Caption, DefaultName;
            public Color Color;
            public Color GradA, GradB;
            public bool Special;
        }
        public static readonly KeyDef[] Keys = new KeyDef[]
        {
            new KeyDef { RegName="Email", Caption="电子邮件", Color=Color.FromArgb(119,120,119), GradA=Color.FromArgb(72,72,72),    GradB=Color.FromArgb(119,120,119), Special=true,  DefaultName="电子邮件" },
            new KeyDef { RegName="Aux1",  Caption="快捷键 1", Color=Color.FromArgb(106,185,107), GradA=Color.FromArgb(50,129,46),   GradB=Color.FromArgb(112,190,107), Special=false, DefaultName="快捷键 1" },
            new KeyDef { RegName="Aux2",  Caption="快捷键 2", Color=Color.FromArgb(211,215,117), GradA=Color.FromArgb(156,160,62),  GradB=Color.FromArgb(211,215,117), Special=false, DefaultName="快捷键 2" },
            new KeyDef { RegName="Aux3",  Caption="快捷键 3", Color=Color.FromArgb(105,134,241), GradA=Color.FromArgb(42,70,178),   GradB=Color.FromArgb(105,134,241), Special=false, DefaultName="快捷键 3" },
            new KeyDef { RegName="Aux4",  Caption="快捷键 4", Color=Color.FromArgb(183,103,103), GradA=Color.FromArgb(135,56,55),   GradB=Color.FromArgb(183,103,103), Special=false, DefaultName="快捷键 4" },
            new KeyDef { RegName="Aux5",  Caption="快捷键 5", Color=Color.FromArgb(155,115,224), GradA=Color.FromArgb(100,60,168),  GradB=Color.FromArgb(155,115,224), Special=false, DefaultName="快捷键 5" },
            new KeyDef { RegName="Aux6",  Caption="快捷键 6", Color=Color.FromArgb(123,195,243), GradA=Color.FromArgb(60,133,180),  GradB=Color.FromArgb(133,205,252), Special=false, DefaultName="快捷键 6" },
            new KeyDef { RegName="Wait",  Caption="等待",      Color=Color.FromArgb(224,224,224), GradA=Color.FromArgb(192,192,192), GradB=Color.FromArgb(255,255,255), Special=true,  DefaultName="等待" },
        };

        static string UserRoot()
        {
            using (var root = Registry.CurrentUser.CreateSubKey(@"Software\Silitek\RAK III\users"))
            {
                string user = null;
                foreach (var u in root.GetSubKeyNames())
                    using (var buttons = root.OpenSubKey(u + @"\Buttons"))
                        if (buttons != null) { user = u; break; }
                if (user == null) user = Environment.UserName;
                return @"Software\Silitek\RAK III\users\" + user;
            }
        }

        public static string ButtonsRoot() { return UserRoot() + @"\Buttons"; }
        public static RegistryKey OpenKey(string button) { return Registry.CurrentUser.CreateSubKey(ButtonsRoot() + "\\" + button); }
        public static RegistryKey UIKey() { return Registry.CurrentUser.CreateSubKey(UserRoot() + @"\RAK3ConfigUI"); }

        // 旧版把所有快捷键项的 DisplayName 统一写成这个通用占位名，导致界面上
        // 6 个快捷键项无法区分。读取时视同"未自定义"，回退到各自的默认名。
        public const string LegacyGenericName = "快捷";

        public static string GetDisplay(string button)
        {
            using (var k = OpenKey(button))
            {
                string s = k.GetValue("DisplayName") as string;
                KeyDef d = null;
                foreach (var kd in Keys) if (kd.RegName == button) d = kd;
                if (!string.IsNullOrEmpty(s) && s == LegacyGenericName) s = null;
                if (string.IsNullOrEmpty(s) && d != null) s = d.DefaultName;
                return s ?? button;
            }
        }

        // 卷标宽度限制：全角字符计 2 单位，半角计 1 单位，上限 14 单位（约 7 个汉字）
        public const int MaxLabelUnits = 14;
        public static int LabelUnits(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int u = 0;
            foreach (char c in s) u += (c > 0x2E7F) ? 2 : 1;
            return u;
        }
        public static string ClampLabel(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            int u = 0;
            int cut = s.Length;
            for (int i = 0; i < s.Length; i++)
            {
                u += (s[i] > 0x2E7F) ? 2 : 1;
                if (u > MaxLabelUnits) { cut = i; break; }
            }
            return s.Substring(0, cut);
        }
    }

    // ---------------- key simulation ----------------
    static class KeySim
    {
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        const uint KEYEVENTF_KEYUP = 0x2;

        public static readonly Dictionary<string, string> KeyAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Esc", "Escape" }, { "Del", "Delete" }, { "PgUp", "PageUp" }, { "PgDn", "PageDown" },
            { "PrtSc", "PrintScreen" }, { "PrintScr", "PrintScreen" }, { "Backspace", "Back" },
            { "Return", "Enter" }, { "Spacebar", "Space" },
            { "LeftArrow", "Left" }, { "RightArrow", "Right" }, { "UpArrow", "Up" }, { "DownArrow", "Down" },
            { "0", "D0" }, { "1", "D1" }, { "2", "D2" }, { "3", "D3" }, { "4", "D4" },
            { "5", "D5" }, { "6", "D6" }, { "7", "D7" }, { "8", "D8" }, { "9", "D9" },
            { "`", "Oemtilde" }, { "-", "OemMinus" }, { "=", "Oemplus" }, { "[", "OemOpenBrackets" },
            { "]", "OemCloseBrackets" }, { "\\", "OemPipe" }, { ";", "OemSemicolon" }, { "'", "OemQuotes" },
            { ",", "Oemcomma" }, { ".", "OemPeriod" }, { "/", "OemQuestion" }, { "Plus", "Oemplus" },
        };

        public static void Send(string combo)
        {
            List<ushort> vks = Parse(combo);
            if (vks == null || vks.Count == 0) return;
            List<ushort> mods = vks.GetRange(0, vks.Count - 1);
            foreach (ushort m in mods) keybd_event((byte)m, 0, 0, UIntPtr.Zero);
            keybd_event((byte)vks[vks.Count - 1], 0, 0, UIntPtr.Zero);
            keybd_event((byte)vks[vks.Count - 1], 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            for (int i = mods.Count - 1; i >= 0; i--) keybd_event((byte)mods[i], 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        public static List<ushort> Parse(string combo)
        {
            var vks = new List<ushort>();
            if (combo == null) return vks;
            foreach (var part in combo.Split('+'))
            {
                string p = part.Trim();
                if (p.Length == 0) continue;
                ushort vk;
                string up = p.ToUpperInvariant();
                if (KeyAliases.ContainsKey(p)) p = KeyAliases[p];
                switch (up)
                {
                    case "CTRL": case "CONTROL": vk = 0x11; break;
                    case "SHIFT": vk = 0x10; break;
                    case "ALT": vk = 0x12; break;
                    case "WIN": case "WINDOWS": vk = 0x5B; break;
                    default:
                        try { vk = (ushort)(int)System.Windows.Forms.Keys.Parse(typeof(System.Windows.Forms.Keys), p, true); }
                        catch { return null; }
                        break;
                }
                vks.Add(vk);
            }
            return vks;
        }

        public static string Format(System.Windows.Forms.Keys keyData)
        {
            var parts = new List<string>();
            var k = keyData & System.Windows.Forms.Keys.KeyCode;
            if ((keyData & System.Windows.Forms.Keys.Control) == System.Windows.Forms.Keys.Control) parts.Add("Ctrl");
            if ((keyData & System.Windows.Forms.Keys.Alt) == System.Windows.Forms.Keys.Alt) parts.Add("Alt");
            if ((keyData & System.Windows.Forms.Keys.Shift) == System.Windows.Forms.Keys.Shift) parts.Add("Shift");
            string name = k.ToString();
            if (name == "ControlKey" || name == "Menu" || name == "ShiftKey") return null;
            foreach (var kv in KeyAliases)
                if (kv.Value == name) { name = kv.Key; break; }
            parts.Add(name);
            return string.Join("+", parts.ToArray());
        }
    }

    // ---------------- system actions ----------------
    static class Actions
    {
        public const int T_DEFAULT = 0, T_NONE = -1, T_PROGRAM = 1, T_URL = 2, T_KEYS = 10, T_SPECIAL = 11, T_UWP = 12;

        public class SpecialItem { public string Code, Name, Desc, Cat; }
        static SpecialItem S(string code, string name, string desc, string cat) { return new SpecialItem { Code = code, Name = name, Desc = desc, Cat = cat }; }

        public static readonly SpecialItem[] Specials = new SpecialItem[]
        {
            S("lock","锁定电脑","Win+L · 立即锁定","电源"),
            S("sleep","睡眠","立即进入睡眠","电源"),
            S("hibernate","休眠","保存状态后断电","电源"),
            S("restart","重启","shutdown /r","电源"),
            S("shutdown","关机","shutdown /s","电源"),
            S("signout","注销","注销当前用户","电源"),
            S("showdesktop","显示桌面","Win+D 最小化全部窗口","电源"),
            S("taskview","任务视图","Win+Tab 虚拟桌面概览","电源"),
            S("newvdesktop","新建虚拟桌面","Win+Ctrl+D","电源"),
            S("vdeskleft","切换上一桌面","Win+Ctrl+Left","电源"),
            S("vdeskright","切换下一桌面","Win+Ctrl+Right","电源"),

            S("taskmgr","任务管理器","查看进程与性能","系统工具"),
            S("resmon","资源监视器","查看资源占用","系统工具"),
            S("devmgmt","设备管理器","查看硬件和驱动","系统工具"),
            S("compmgmt","计算机管理","管理本地计算机","系统工具"),
            S("diskmgmt","磁盘管理","管理磁盘和分区","系统工具"),
            S("services","服务","查看和管理系统服务","系统工具"),
            S("regedit","注册表编辑器","浏览和编辑注册表","系统工具"),
            S("msinfo32","系统信息","查看系统配置","系统工具"),
            S("eventvwr","事件查看器","查看系统日志","系统工具"),
            S("appwiz","程序和功能","已安装应用列表","系统工具"),
            S("firewall","防火墙高级设置","管理连接规则","系统工具"),
            S("cmd","命令提示符","运行命令行工具","系统工具"),
            S("powershell","PowerShell","运行命令和脚本","系统工具"),
            S("calc","计算器","打开 Windows 计算器","系统工具"),
            S("notepad","记事本","编辑纯文本","系统工具"),
            S("paint","画图","绘制和编辑图片","系统工具"),
            S("charmap","字符映射表","复制特殊字符","系统工具"),
            S("winver","关于 Windows","查看系统版本","系统工具"),
            S("control","控制面板","管理系统选项","系统工具"),
            S("run","运行对话框","Win+R","系统工具"),
            S("search","搜索","Win+S","系统工具"),
            S("clipboard","剪贴板历史","Win+V","系统工具"),
            S("snipping","截图工具","Win+Shift+S 区域截图","系统工具"),
            S("emoji","表情面板","Win+. 表情/符号","系统工具"),
            S("dictation","语音听写","Win+H","系统工具"),
            S("gamebar","游戏栏","Win+G 录制/截图","系统工具"),
            S("project","投影设置","Win+P 外接屏","系统工具"),
            S("magnifier","打开放大镜","Win+Plus 放大","系统工具"),
            S("notify","通知中心","Win+N 日历/通知","系统工具"),
            S("quickset","快速设置","Win+A WiFi/音量/亮度","系统工具"),
            S("thispc","此电脑","文件资源管理器","系统工具"),
            S("recyclebin","回收站","打开回收站","系统工具"),

            S("settings","Windows 设置","设置主页","设置"),
            S("settings_display","显示设置","分辨率/缩放/亮度","设置"),
            S("settings_bluetooth","蓝牙设置","蓝牙设备","设置"),
            S("settings_network","网络设置","Wi-Fi/以太网","设置"),
            S("settings_sound","声音设置","输出/输入设备","设置"),
            S("settings_personalization","个性化","壁纸/颜色/锁屏","设置"),
            S("settings_apps","应用管理","安装的应用","设置"),
            S("settings_accounts","帐户设置","登录/帐户","设置"),
            S("settings_time","时间和语言","日期/区域/输入","设置"),
            S("settings_gaming","游戏设置","游戏模式/Xbox","设置"),
            S("settings_accessibility","辅助功能","放大镜/讲述人","设置"),
            S("settings_privacy","隐私设置","权限管理","设置"),
            S("settings_update","Windows 更新","检查更新","设置"),

            S("downloads","下载文件夹","shell:Downloads","文件夹"),
            S("documents","文档文件夹","shell:Personal","文件夹"),
            S("pictures","图片文件夹","shell:My Pictures","文件夹"),
            S("music","音乐文件夹","shell:My Music","文件夹"),
            S("videos","视频文件夹","shell:My Video","文件夹"),

            S("volmute","静音","音量开/关","媒体"),
            S("voldown","音量减","Volume Down","媒体"),
            S("volup","音量增","Volume Up","媒体"),
            S("mediaplay","播放/暂停","Play/Pause","媒体"),
            S("medianext","下一曲","Next Track","媒体"),
            S("mediaprev","上一曲","Previous Track","媒体"),
            S("mediastop","停止","Stop","媒体"),
            S("browserback","浏览器后退","Back","媒体"),
            S("browserforward","浏览器前进","Forward","媒体"),
            S("browserrefresh","浏览器刷新","Refresh","媒体"),
            S("browserhome","浏览器主页","Home","媒体"),
            S("browserfavorites","浏览器收藏夹","Favorites","媒体"),
        };

        public static void Execute(int type, string command, string args)
        {
            if (type == T_PROGRAM)
            {
                var psi = new ProcessStartInfo();
                psi.FileName = command;
                if (!string.IsNullOrEmpty(args)) psi.Arguments = args;
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            else if (type == T_URL)
            {
                string url = command;
                if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                    url = "https://" + url;
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
            else if (type == T_UWP)
            {
                Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "shell:AppsFolder\\" + command, UseShellExecute = true });
            }
            else if (type == T_KEYS) KeySim.Send(command);
            else if (type == T_SPECIAL) RunSpecial(command);
        }

        [DllImport("user32.dll")] static extern bool LockWorkStation();
        [DllImport("powrprof.dll")] static extern uint SetSuspendState(int hibernate, int force, int wakeup);

        public static void RunSpecial(string code)
        {
            if (code == null) return;
            if (code.StartsWith("keys:")) { KeySim.Send(code.Substring(5)); return; }
            if (code.StartsWith("ms-settings:") || code.StartsWith("shell:"))
            {
                Process.Start(new ProcessStartInfo { FileName = code, UseShellExecute = true });
                return;
            }
            switch (code)
            {
                case "lock": LockWorkStation(); break;
                case "sleep": SetSuspendState(0, 0, 0); break;
                case "hibernate": SetSuspendState(1, 0, 0); break;
                case "restart": Process.Start("shutdown.exe", "/r /t 0"); break;
                case "shutdown": Process.Start("shutdown.exe", "/s /t 0"); break;
                case "signout": Process.Start("shutdown.exe", "/l"); break;
                case "showdesktop": KeySim.Send("Win+D"); break;
                case "taskview": KeySim.Send("Win+Tab"); break;
                case "newvdesktop": KeySim.Send("Win+Ctrl+D"); break;
                case "vdeskleft": KeySim.Send("Win+Ctrl+Left"); break;
                case "vdeskright": KeySim.Send("Win+Ctrl+Right"); break;
                case "taskmgr": Process.Start("taskmgr.exe"); break;
                case "run": KeySim.Send("Win+R"); break;
                case "search": case "cortana": KeySim.Send("Win+S"); break;
                case "clipboard": KeySim.Send("Win+V"); break;
                case "snipping": KeySim.Send("Win+Shift+S"); break;
                case "emoji": KeySim.Send("Win+OemPeriod"); break;
                case "dictation": KeySim.Send("Win+H"); break;
                case "gamebar": KeySim.Send("Win+G"); break;
                case "project": KeySim.Send("Win+P"); break;
                case "magnifier": KeySim.Send("Win+Oemplus"); break;
                case "notify": KeySim.Send("Win+N"); break;
                case "quickset": KeySim.Send("Win+A"); break;
                case "resmon": Process.Start("resmon.exe"); break;
                case "devmgmt": Process.Start("devmgmt.msc"); break;
                case "compmgmt": Process.Start("compmgmt.msc"); break;
                case "diskmgmt": Process.Start("diskmgmt.msc"); break;
                case "services": Process.Start("services.msc"); break;
                case "regedit": Process.Start("regedit.exe"); break;
                case "msinfo32": Process.Start("msinfo32.exe"); break;
                case "eventvwr": Process.Start("eventvwr.msc"); break;
                case "appwiz": Process.Start("control.exe", "appwiz.cpl"); break;
                case "firewall": Process.Start("wf.msc"); break;
                case "cmd": Process.Start("cmd.exe"); break;
                case "powershell": Process.Start("powershell.exe"); break;
                case "calc": Process.Start("calc.exe"); break;
                case "notepad": Process.Start("notepad.exe"); break;
                case "paint": Process.Start("mspaint.exe"); break;
                case "charmap": Process.Start("charmap.exe"); break;
                case "winver": Process.Start("winver.exe"); break;
                case "control": Process.Start("control.exe"); break;
                case "downloads": case "pictures": case "documents": case "music": case "videos":
                    var folder = Array.Find(Specials, item => item.Code == code);
                    Process.Start("explorer.exe", folder.Desc);
                    break;
                case "settings": Process.Start(new ProcessStartInfo { FileName = "ms-settings:", UseShellExecute = true }); break;
                case "thispc": Process.Start("explorer.exe", ","); break;
                case "recyclebin": Process.Start("explorer.exe", "shell:RecycleBinFolder"); break;
                case "volmute": KeySim.Send("VolumeMute"); break;
                case "voldown": KeySim.Send("VolumeDown"); break;
                case "volup": KeySim.Send("VolumeUp"); break;
                case "mediaplay": KeySim.Send("MediaPlayPause"); break;
                case "medianext": KeySim.Send("MediaNextTrack"); break;
                case "mediaprev": KeySim.Send("MediaPreviousTrack"); break;
                case "mediastop": KeySim.Send("MediaStop"); break;
                case "browserback": KeySim.Send("BrowserBack"); break;
                case "browserforward": KeySim.Send("BrowserForward"); break;
                case "browserrefresh": KeySim.Send("BrowserRefresh"); break;
                case "browserhome": KeySim.Send("BrowserHome"); break;
                case "browserfavorites": KeySim.Send("BrowserFavorites"); break;
                default:
                    // settings_* codes map to ms-settings: URIs
                    if (code.StartsWith("settings_"))
                        Process.Start(new ProcessStartInfo { FileName = "ms-settings:" + code.Substring(9), UseShellExecute = true });
                    break;
            }
        }
    }

    // ---------------- program enumeration ----------------
    class ProgEntry
    {
        public string Name, Path, Target;
        public bool Uwp;
        public long Size = -1;
        public DateTime Date = DateTime.MinValue;
        public Bitmap Icon;
    }

    static class ProgramList
    {
        public static List<ProgEntry> Load()
        {
            var result = new List<ProgEntry>();
            string[] roots = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Start Menu\Programs"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Windows\Start Menu\Programs"),
            };
            foreach (var root in roots)
            {
                try
                {
                    foreach (var lnk in Directory.GetFiles(root, "*.lnk", SearchOption.AllDirectories))
                        result.Add(new ProgEntry { Name = Path.GetFileNameWithoutExtension(lnk), Path = lnk, Target = lnk });
                }
                catch { }
            }
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic apps = shell.Namespace("shell:AppsFolder");
                foreach (dynamic item in apps.Items())
                {
                    try
                    {
                        string name = item.Name;
                        string path = item.Path;
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(path)) continue;
                        if (path.IndexOf('!') < 0 && !path.StartsWith("@")) continue;
                        result.Add(new ProgEntry { Name = name, Path = path, Target = path, Uwp = true });
                    }
                    catch { }
                }
            }
            catch { }
            return result;
        }

        public static void ResolveMetadata(List<ProgEntry> entries)
        {
            object ws = null;
            try { ws = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); }
            catch { }
            foreach (var e in entries)
            {
                try
                {
                    if (e.Uwp) { e.Icon = Gfx.LetterTile(e.Name, Color.FromArgb(62, 123, 250)); continue; }
                    string target = null;
                    if (ws != null)
                    {
                        try { dynamic sc = ((dynamic)ws).CreateShortcut(e.Path); target = sc.TargetPath; }
                        catch { }
                    }
                    if (string.IsNullOrEmpty(target)) target = e.Path;
                    e.Target = target;
                    string probe = File.Exists(target) ? target : e.Path;
                    if (File.Exists(probe))
                    {
                        var fi = new FileInfo(probe);
                        e.Size = fi.Length;
                        e.Date = fi.LastWriteTime;
                    }
                    try { e.Icon = System.Drawing.Icon.ExtractAssociatedIcon(probe).ToBitmap(); } catch { e.Icon = Gfx.LetterTile(e.Name, Color.FromArgb(70, 167, 88)); }
                }
                catch { }
            }
        }
    }

    // ---------------- bookmarks ----------------
    class BM { public string Name, Url; public bool Folder; public List<BM> Kids; }

    static class Bookmarks
    {
        class BrowserDef { public string Name, Base; }
        static readonly BrowserDef[] Defs = new BrowserDef[]
        {
            new BrowserDef { Name = "Microsoft Edge", Base = @"Microsoft\Edge\User Data" },
            new BrowserDef { Name = "Google Chrome", Base = @"Google\Chrome\User Data" },
            new BrowserDef { Name = "Brave", Base = @"BraveSoftware\Brave-Browser\User Data" },
            new BrowserDef { Name = "Opera", Base = @"Opera Software" },
            new BrowserDef { Name = "Vivaldi", Base = @"Vivaldi\User Data" },
        };

        public class Browser { public string Name; public BM Root; }
        public static List<Browser> Browsers = new List<Browser>();

        public static string DefaultBrowserName()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice"))
                {
                    string prog = k == null ? null : k.GetValue("ProgId") as string;
                    if (!string.IsNullOrEmpty(prog))
                    {
                        if (prog.IndexOf("Edge", StringComparison.OrdinalIgnoreCase) >= 0) return "Microsoft Edge";
                        if (prog.IndexOf("Chrome", StringComparison.OrdinalIgnoreCase) >= 0) return "Google Chrome";
                        if (prog.IndexOf("Brave", StringComparison.OrdinalIgnoreCase) >= 0) return "Brave";
                        if (prog.IndexOf("Opera", StringComparison.OrdinalIgnoreCase) >= 0) return "Opera";
                        if (prog.IndexOf("Vivaldi", StringComparison.OrdinalIgnoreCase) >= 0) return "Vivaldi";
                    }
                }
            }
            catch { }
            return null;
        }

        public static void Load()
        {
            Browsers.Clear();
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            foreach (var def in Defs)
            {
                string baseDir = def.Base.StartsWith("Opera") ? Path.Combine(roaming, def.Base) : Path.Combine(local, def.Base);
                if (!Directory.Exists(baseDir)) continue;
                string bmFile = null;
                foreach (string cand in new string[] { "Default", "Profile 1", "Profile 2", "Profile 3" })
                {
                    string p = Path.Combine(baseDir, cand, "Bookmarks");
                    if (File.Exists(p)) { bmFile = p; break; }
                }
                if (bmFile == null)
                {
                    try { foreach (var f in Directory.GetFiles(baseDir, "Bookmarks", SearchOption.AllDirectories)) { bmFile = f; break; } }
                    catch { }
                }
                if (bmFile == null) continue;
                try
                {
                    string json = File.ReadAllText(bmFile);
                    var ser = new JavaScriptSerializer();
                    ser.MaxJsonLength = 64 * 1024 * 1024;
                    var root = ser.DeserializeObject(json) as Dictionary<string, object>;
                    if (root == null || !root.ContainsKey("roots")) continue;
                    var roots = root["roots"] as Dictionary<string, object>;
                    if (roots == null) continue;
                    var top = new BM { Name = def.Name, Folder = true, Kids = new List<BM>() };
                    foreach (string rk in new string[] { "bookmark_bar", "other", "synced" })
                    {
                        if (!roots.ContainsKey(rk)) continue;
                        var node = roots[rk] as Dictionary<string, object>;
                        if (node == null) continue;
                        string rname = rk == "bookmark_bar" ? "书签栏" : (rk == "other" ? "其他书签" : "移动设备书签");
                        BM kid = ParseNode(node, rname);
                        if (kid != null && kid.Kids != null && kid.Kids.Count > 0) top.Kids.Add(kid);
                    }
                    if (top.Kids.Count > 0) Browsers.Add(new Browser { Name = def.Name, Root = top });
                }
                catch { }
            }
        }

        static BM ParseNode(Dictionary<string, object> node, string name)
        {
            var bm = new BM { Name = name };
            object t;
            if (!node.TryGetValue("type", out t)) return bm;
            string type = t as string;
            if (type == "url")
            {
                bm.Folder = false;
                object u; if (node.TryGetValue("url", out u)) bm.Url = u as string;
                return bm;
            }
            bm.Folder = true;
            bm.Kids = new List<BM>();
            object kids;
            if (node.TryGetValue("children", out kids))
            {
                var arr = kids as object[];
                if (arr != null)
                    foreach (var k in arr)
                    {
                        var kd = k as Dictionary<string, object>;
                        if (kd == null) continue;
                        object kn;
                        string kname = kd.TryGetValue("name", out kn) ? kn as string : "";
                        BM child = ParseNode(kd, kname);
                        if (child != null && !string.IsNullOrEmpty(child.Name)) bm.Kids.Add(child);
                    }
            }
            return bm;
        }
    }

    // ---------------- drawing helpers ----------------
    static class Gfx
    {
        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, rad, rad, 180, 90);
            p.AddArc(r.Right - rad, r.Y, rad, rad, 270, 90);
            p.AddArc(r.Right - rad, r.Bottom - rad, rad, rad, 0, 90);
            p.AddArc(r.X, r.Bottom - rad, rad, rad, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Bitmap LetterTile(string s, Color bg)
        {
            var bmp = new Bitmap(24, 24);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var p = Round(new RectangleF(0.5f, 0.5f, 23, 23), 5))
                using (var b = new SolidBrush(bg)) g.FillPath(b, p);
                string ch = string.IsNullOrEmpty(s) ? "?" : s.Substring(0, 1).ToUpperInvariant();
                using (var f = new Font("Segoe UI", 10, FontStyle.Bold))
                using (var b = new SolidBrush(Color.White))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString(ch, f, b, new RectangleF(0, 0, 24, 24), sf);
                }
            }
            return bmp;
        }

        public static Bitmap FolderTile(Color c)
        {
            var bmp = new Bitmap(24, 24);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(c))
                {
                    g.FillRectangle(b, 3, 6, 8, 3);
                    g.FillPath(b, Round(new RectangleF(3, 8, 18, 12), 3));
                }
                using (var b2 = new SolidBrush(Color.FromArgb(60, Color.White)))
                    g.FillRectangle(b2, 4, 9, 16, 4);
            }
            return bmp;
        }
    }

    // ---------------- system smooth hand cursor ----------------
    // WinForms' built-in Cursors.Hand is loaded from a legacy embedded
    // resource (old blocky hand). LoadCursor(IDC_HAND) gives the smooth
    // modern system cursor that native apps use.
    static class NativeCursor
    {
        [DllImport("user32.dll")]
        static extern IntPtr LoadCursor(IntPtr hInstance, int cursorName);
        const int IDC_HAND = 32649;

        static System.Windows.Forms.Cursor _hand;
        public static System.Windows.Forms.Cursor Hand
        {
            get
            {
                if (_hand == null)
                {
                    try
                    {
                        IntPtr h = LoadCursor(IntPtr.Zero, IDC_HAND);
                        _hand = h != IntPtr.Zero ? new System.Windows.Forms.Cursor(h) : System.Windows.Forms.Cursors.Hand;
                    }
                    catch { _hand = System.Windows.Forms.Cursors.Hand; }
                }
                return _hand;
            }
        }
    }
}
