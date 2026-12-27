// IBM Rapid Access III / IIIe · user-mode HID reader for the portable app.
// Email uses VK_LAUNCH_MAIL. Wait is handled only with --manage-sleep,
// which also sets the active power plan's sleep-button action to "do nothing".
// The six middle keys are rising edges from report ID 3 of the consumer collection.
// Config source (unchanged, IBM original):
//   HKCU\Software\Silitek\RAK III\users\<user>\Buttons\AuxN|Email|Wait
// Fallback: %LOCALAPPDATA%\RAKDaemon\buttons.ini

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

class RAKDaemon
{
    const string Version = "1.3.1";
    const ushort IBM_VID = 0x04B3, IBM_PID = 0x300A;
    static readonly Guid GUID_DEVINTERFACE_HID = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");
    const int CM_GET_DEVICE_INTERFACE_LIST_PRESENT = 0;
    const uint GENERIC_READ = 0x80000000;
    const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3;

    static bool DebugMode;
    static string BaseDir;
    static string LogPath;

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List_Size(out uint size, ref Guid ifaceClass, string devInst, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List(ref Guid ifaceClass, string devInst, char[] buffer, uint size, int flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr sa, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool ReadFile(IntPtr handle, byte[] buffer, uint toRead, out uint read, IntPtr overlapped);

    [StructLayout(LayoutKind.Sequential)]
    struct HIDD_ATTRIBUTES { public int Size; public ushort VendorID; public ushort ProductID; public ushort VersionNumber; }
    [DllImport("hid.dll")] static extern bool HidD_GetAttributes(IntPtr handle, out HIDD_ATTRIBUTES attr);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(IntPtr handle, out IntPtr ppd);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr ppd);
    [StructLayout(LayoutKind.Sequential)]
    struct HIDP_CAPS
    {
        public ushort Usage, UsagePage;
        public ushort InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps,
                      NumberOutputButtonCaps, NumberOutputValueCaps, NumberFeatureButtonCaps, NumberFeatureValueCaps;
    }
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr ppd, out HIDP_CAPS caps);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern bool SHGetPathFromIDListW(IntPtr pidl, StringBuilder path);

    // --- low-level keyboard hook (Email / Wait keys) ---
    delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr GetModuleHandleW(string lpModuleName);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG msg, IntPtr hWnd, uint min, uint max);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG msg);
    [StructLayout(LayoutKind.Sequential)]
    struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int ptx, pty; }
    [StructLayout(LayoutKind.Sequential)]
    struct KBDLLHOOKSTRUCT { public uint vk, scan, flags, time; public UIntPtr extra; }
    const int WH_KEYBOARD_LL = 13;
    const uint WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
    const uint VK_LAUNCH_MAIL = 0xB4, VK_SLEEP = 0x5F;

    static HookProc hookProcRef;   // keep delegate alive
    static Mutex singleInstance;  // keep the named mutex alive for the process lifetime

    [DllImport("powrprof.dll")] static extern uint SetSuspendState(int hibernate, int force, int wakeup);

    static void Log(string msg)
    {
        string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + msg;
        try
        {
            if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 1024 * 1024) File.Delete(LogPath);
            File.AppendAllText(LogPath, line + Environment.NewLine);
        }
        catch { }
        if (DebugMode) Console.WriteLine(line);
    }

    static List<string> EnumHidPaths()
    {
        var list = new List<string>();
        uint size = 0;
        Guid g = GUID_DEVINTERFACE_HID;
        if (CM_Get_Device_Interface_List_Size(out size, ref g, null, CM_GET_DEVICE_INTERFACE_LIST_PRESENT) != 0 || size <= 1) return list;
        char[] buf = new char[size];
        if (CM_Get_Device_Interface_List(ref g, null, buf, size, CM_GET_DEVICE_INTERFACE_LIST_PRESENT) != 0) return list;
        int start = 0;
        for (int i = 0; i < buf.Length; i++)
        {
            if (buf[i] == 0) { if (i > start) list.Add(new string(buf, start, i - start)); start = i + 1; }
        }
        return list;
    }

    static SafeFileHandle OpenAuxCollection()
    {
        foreach (var p in EnumHidPaths())
        {
            if (p.IndexOf("VID_04B3&PID_300A", StringComparison.OrdinalIgnoreCase) < 0) continue;
            var h = CreateFile(p, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
            if (h.IsInvalid) continue;
            IntPtr raw = h.DangerousGetHandle();
            HIDD_ATTRIBUTES attr; attr.Size = Marshal.SizeOf(typeof(HIDD_ATTRIBUTES));
            if (!HidD_GetAttributes(raw, out attr) || attr.VendorID != IBM_VID || attr.ProductID != IBM_PID) { h.Close(); continue; }
            IntPtr ppd;
            if (!HidD_GetPreparsedData(raw, out ppd)) { h.Close(); continue; }
            HIDP_CAPS caps;
            bool ok = HidP_GetCaps(ppd, out caps) == 0x00110000;
            HidD_FreePreparsedData(ppd);
            if (ok && caps.UsagePage == 0x0C && caps.InputReportByteLength == 4 && caps.NumberInputButtonCaps > 3)
            {
                Log("Opened IBM aux collection");
                return h;
            }
            h.Close();
        }
        return null;
    }

    static RegistryKey ButtonsKey()
    {
        try
        {
            return Registry.CurrentUser.OpenSubKey(RAK3.Model.ButtonsRoot(), false);
        }
        catch { return null; }
    }

    // ---------- unified action execution ----------
    static void ExecuteButton(string name)
    {
        try
        {
            var buttons = ButtonsKey();
            if (buttons == null) { Log(name + ": no RAK III config"); return; }
            using (buttons)
            using (var k = buttons.OpenSubKey(name, false))
            {
                if (k == null) { Log(name + ": not configured"); return; }
                if (k.GetValue("Enabled") is int && (int)k.GetValue("Enabled") == 0) { Log(name + ": disabled"); return; }
                int actionType = k.GetValue("ActionType") as int? ?? 0;
                object cmdObj = k.GetValue("ActionCommand");
                string cmd = cmdObj as string;
                Log(name + " triggered, action " + actionType);
                if (actionType == 6 && cmdObj is byte[]) OpenPidl(name, (byte[])cmdObj);
                else if (!string.IsNullOrEmpty(cmd))
                    RAK3.Actions.Execute(actionType, cmd, k.GetValue("ActionParam1") as string);
                else if (actionType != 0) Log(name + ": unsupported ActionType " + actionType);
            }
        }
        catch (Exception ex) { Log(name + ": error " + ex.Message); }
    }

    static void TriggerAux(int auxNumber)
    {
        string name = "Aux" + auxNumber;
        try
        {
            using (var buttons = ButtonsKey())
            using (var key = buttons == null ? null : buttons.OpenSubKey(name, false))
            {
                if (key == null) TriggerAuxFromIni(auxNumber);
                else ThreadPool.QueueUserWorkItem(delegate { ExecuteButton(name); });
            }
        }
        catch (Exception ex) { Log(name + ": error " + ex.Message); }
    }

    static Dictionary<string, string> LoadIni(string path)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
        }
        catch { }
        return map;
    }

    static void TriggerAuxFromIni(int auxNumber)
    {
        string name = "Aux" + auxNumber;
        var map = LoadIni(Path.Combine(BaseDir, "buttons.ini"));
        string cmd;
        if (!map.TryGetValue(name, out cmd) || cmd.Length == 0)
        {
            Log(name + ": not configured (RAK III config absent, buttons.ini empty)");
            return;
        }
        string args;
        map.TryGetValue(name + ".Args", out args);
        cmd = Environment.ExpandEnvironmentVariables(cmd);
        Log(name + " pressed (buttons.ini)");
        string c = cmd, a = args;
        ThreadPool.QueueUserWorkItem(delegate { Launch(name, c, a); });
    }

    static void Launch(string name, string cmd, string args)
    {
        try
        {
            var psi = new ProcessStartInfo();
            psi.FileName = cmd;
            if (!string.IsNullOrEmpty(args)) psi.Arguments = args;
            psi.UseShellExecute = true;
            Process.Start(psi);
            Log(name + ": launched");
        }
        catch (Exception ex) { Log(name + ": launch failed: " + ex.Message); }
    }

    static void OpenPidl(string name, byte[] pidlBytes)
    {
        IntPtr pidl = Marshal.AllocHGlobal(pidlBytes.Length);
        try
        {
            Marshal.Copy(pidlBytes, 0, pidl, pidlBytes.Length);
            var sb = new StringBuilder(2048);
            if (SHGetPathFromIDListW(pidl, sb) && sb.Length > 0)
            {
                string path = sb.ToString();
                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
                Log(name + ": opened shell item");
            }
            else Log(name + ": PIDL could not be resolved to a path");
        }
        catch (Exception ex) { Log(name + ": PIDL open failed: " + ex.Message); }
        finally { Marshal.FreeHGlobal(pidl); }
    }

    // ---------- Email / Wait key hook ----------
    static bool HookKeyHasCustomAction(string button)
    {
        try
        {
            var buttons = ButtonsKey();
            if (buttons == null) return false;
            using (buttons)
            using (var k = buttons.OpenSubKey(button, false))
            {
                if (k == null) return false;
                if (k.GetValue("Enabled") is int && (int)k.GetValue("Enabled") == 0) return false;
                int t = k.GetValue("ActionType") as int? ?? 0;
                string cmd = k.GetValue("ActionCommand") as string;
                return t > 0 && t != 6 && !string.IsNullOrEmpty(cmd);
            }
        }
        catch { return false; }
    }

    // ---------- Wait key handling (v1.3) ----------
    // The Wait key arrives through three channels at once: the keyboard
    // VK_SLEEP (LL hook), the aux collection report (bit 0x04 of byte 3)
    // and the HID System Sleep collection (MI_01 Col02) which the OS turns
    // into an ACPI sleep. The daemon swallows the first two and runs one
    // action; the third is neutralized by the SBUTTONACTION power policy.
    static readonly object waitGateLock = new object();
    static DateTime lastWaitPress = DateTime.MinValue;
    static bool waitKeyDown;
    static bool manageSleep;
    static volatile bool connected;

    static void WaitPressed()
    {
        DateTime now = DateTime.UtcNow;
        lock (waitGateLock)
        {
            if ((now - lastWaitPress).TotalMilliseconds < 500) return;
            lastWaitPress = now;
        }
        if (HookKeyHasCustomAction("Wait"))
        {
            ThreadPool.QueueUserWorkItem(delegate { ExecuteButton("Wait"); });
        }
        else
        {
            // no custom action: preserve the key's original meaning, but as
            // a clean S3 sleep instead of the policy-driven ACPI path
            Log("Wait pressed -> no custom action, entering S3 sleep");
            ThreadPool.QueueUserWorkItem(delegate { try { SetSuspendState(0, 0, 0); } catch { } });
        }
    }

    // "sleep button action" = do nothing: stops the OS from translating the
    // HID System Sleep report into an ACPI sleep. Re-applied periodically
    // because the setting lives in the active power scheme.
    static void ApplySleepButtonPolicy()
    {
        try
        {
            var psi = new ProcessStartInfo("powercfg.exe", "/setacvalueindex SCHEME_CURRENT SUB_BUTTONS SBUTTONACTION 0")
            { CreateNoWindow = true, UseShellExecute = false };
            Process.Start(psi).WaitForExit(3000);
            psi.Arguments = "/setdcvalueindex SCHEME_CURRENT SUB_BUTTONS SBUTTONACTION 0";
            Process.Start(psi).WaitForExit(3000);
            psi.Arguments = "/setactive SCHEME_CURRENT";
            Process.Start(psi).WaitForExit(3000);
        }
        catch (Exception ex) { Log("powercfg SBUTTONACTION failed: " + ex.Message); }
    }

    static void PolicyLoop()
    {
        while (true)
        {
            ApplySleepButtonPolicy();
            Thread.Sleep(60000);
        }
    }

    static IntPtr LLHook(int code, IntPtr wParam, IntPtr lParam)
    {
        if (connected && code >= 0)
        {
            uint msg = (uint)wParam.ToInt64();
            if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN || msg == WM_KEYUP || msg == WM_SYSKEYUP)
            {
                var info = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                bool up = (info.flags & 0x80) != 0;   // LLKHF_UP
                if (info.vk == VK_LAUNCH_MAIL && HookKeyHasCustomAction("Email"))
                {
                    if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                    {
                        ThreadPool.QueueUserWorkItem(delegate { ExecuteButton("Email"); });
                        return (IntPtr)1;
                    }
                }
                else if (manageSleep && info.vk == VK_SLEEP)
                {
                    // own the Wait key entirely: custom action or daemon sleep
                    if (!up)
                    {
                        if (!waitKeyDown) { waitKeyDown = true; WaitPressed(); }
                    }
                    else waitKeyDown = false;
                    return (IntPtr)1;
                }
            }
        }
        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    static void HookThread()
    {
        hookProcRef = new HookProc(LLHook);
        IntPtr hHook = SetWindowsHookEx(WH_KEYBOARD_LL, hookProcRef, GetModuleHandleW(null), 0);
        if (hHook == IntPtr.Zero) { Log("LL keyboard hook install failed err=" + Marshal.GetLastWin32Error()); return; }
        Log("LL keyboard hook installed (Email/Wait keys configurable)");
        MSG msg;
        while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
        UnhookWindowsHookEx(hHook);
    }

    static void RunLoop(Action<string> status)
    {
        byte[] buf = new byte[16];
        while (true)
        {
            var h = OpenAuxCollection();
            if (h == null)
            {
                // No periodic log entries while editing without a keyboard.
                Thread.Sleep(3000);
                continue;
            }
            connected = true;
            status(manageSleep ? "已连接 · 已接管等待键" : "已连接 · 等待键由系统处理");
            int prevBits = 0;
            bool waitBitPrev = false;
            IntPtr raw = h.DangerousGetHandle();
            bool alive = true;
            while (alive)
            {
                uint got;
                if (!ReadFile(raw, buf, (uint)buf.Length, out got, IntPtr.Zero))
                {
                    Log("ReadFile failed err=" + Marshal.GetLastWin32Error() + " (device removed?), re-opening...");
                    alive = false;
                    break;
                }
                if (got >= 4 && buf[0] == 3)
                {
                    int bits = buf[2] & 0x3F; // Aux1..Aux6
                    int pressed = bits & ~prevBits;
                    if (pressed != 0)
                        for (int i = 0; i < 6; i++)
                            if ((pressed & (1 << i)) != 0) TriggerAux(i + 1);
                    prevBits = bits;

                    // Wait key: bit 0x04 of byte 3, edge-detected (report
                    // auto-repeats while the key is held down)
                    bool waitBit = (buf[3] & 0x04) != 0;
                    if (manageSleep && waitBit && !waitBitPrev) WaitPressed();
                    waitBitPrev = waitBit;
                }
            }
            connected = false;
            h.Close();
            status("键盘已断开 · 等待重连");
            Thread.Sleep(1000);
        }
    }

    public static void Start(string[] args, Action<string> status)
    {
        var reader = new Thread(new ThreadStart(delegate
        {
            try { Run(args, status); }
            catch (Exception ex)
            {
                connected = false;
                Log("Keyboard reader stopped: " + ex.Message);
                status("无法连接键盘 · 请检查设备后重启应用");
            }
        }));
        reader.IsBackground = true;
        reader.Start();
    }

    static void Run(string[] args, Action<string> status)
    {
        DebugMode = Array.IndexOf(args, "-debug") >= 0;
        BaseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RAKDaemon");
        Directory.CreateDirectory(BaseDir);
        LogPath = Path.Combine(BaseDir, "daemon.log");

        bool createdNew;
        // static reference: a local would be GC-collected, silently releasing
        // the mutex and allowing a second instance to start
        singleInstance = new Mutex(true, "RAKDaemon_Silitek_RAK3", out createdNew);
        if (!createdNew) { singleInstance.Dispose(); status("已有独立后台运行 · 由原后台处理按键"); return; }

        Log("RAKDaemon v" + Version + " starting");
        // The portable build changes the Windows sleep-button policy only by explicit request.
        manageSleep = Array.IndexOf(args, "--manage-sleep") >= 0;
        if (manageSleep)
        {
            var policy = new Thread(PolicyLoop);
            policy.IsBackground = true;
            policy.Start();
        }
        var hook = new Thread(HookThread);
        hook.IsBackground = true;
        hook.Start();
        try { RunLoop(status); }
        finally { singleInstance.Dispose(); }
    }
}
