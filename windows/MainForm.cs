// MainForm.cs - RAK3Config v2.1 main window: five action panels (program with
// sortable icon list, inline file browser, web + bookmarks, on-screen keyboard,
// system function tile grid), theme cycling, window position persistence.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Rapid Access")]
[assembly: System.Reflection.AssemblyProduct("Rapid Access · IBM Keyboard III / IIIe")]
[assembly: System.Reflection.AssemblyCompany("老忘 · guehie")]
[assembly: System.Reflection.AssemblyVersion("0.2.0.0")]

namespace RAK3
{
    class MainForm : Form
    {
        ColorBar bar;
        TextBox nameBox;
        RadioButton rbDefault, rbNone, rbProgram, rbFile, rbWeb, rbKeys, rbSpecial;
        Panel actionContainer;
        Motion panelMotion;
        Panel activeEditor;
        Label status;
        Label selectedKey;
        Label emptyAction, headerHint, results;
        WinButton undo;
        string[] baseline;
        string uwpId;
        FlowLayoutPanel categories;
        Button applyBtn, testBtn, themeBtn;

        // program panel
        TextBox searchBox;
        ListView progList;
        ImageList progIcons;
        TextBox pathBox, argsBox;
        Button browseBtn;
        Label argsLbl;
        List<ProgEntry> programs = new List<ProgEntry>();
        int sortCol = 0;
        bool sortAsc = true;
        bool programsResolved;

        // file panel
        FileBrowserPanel fileBrowser;
        TextBox filePickedBox;
        Label filePickedLbl;

        // web panel
        TextBox urlBox;
        BookmarkPanel bookmarks;

        // keys panel
        OskControl osk;
        TextBox comboBox;
        Button clearKeysBtn;
        Label keysHint;

        // special panel
        FlowLayoutPanel tileFlow;
        Panel tileScrollHost;
        List<FunctionTile> tiles = new List<FunctionTile>();
        string specialCode;
        string specialCat = "全部";

        // system tray
        NotifyIcon trayIcon;
        ContextMenuStrip trayMenu;

        bool loading;

        public MainForm(string[] args)
        {
            Text = "Rapid Access · IBM III / IIIe 快捷键设置";
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { Icon = SystemIcons.Application; }
            DoubleBuffered = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(1110, 774);
            MinimumSize = new Size(898, 674);
            Font = Typefaces.UI(15);

            // test/automation args: -key N -action prog|file|web|keys|special -theme light|dark -pos X,Y,W,H
            int testKey = 1; string testAction = null, testTheme = null, testPos = null;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "-key") { int.TryParse(args[i + 1], out testKey); i++; }
                else if (a == "-action") { testAction = args[i + 1].ToLowerInvariant(); i++; }
                else if (a == "-theme") { testTheme = args[i + 1].ToLowerInvariant(); i++; }
                else if (a == "-pos") { testPos = args[i + 1]; i++; }
            }

            Theme.Apply();

            // theme mode from registry
            try
            {
                using (var k = Model.UIKey())
                {
                    object t = k.GetValue("ThemeMode");
                    if (t is int) Theme.Mode = (int)t;
                }
            }
            catch { }
            if (testTheme == "light") Theme.Mode = 1;
            else if (testTheme == "dark") Theme.Mode = 2;
            Theme.Apply();

            // window position
            string pos = testPos;
            if (pos == null)
            {
                try { using (var k = Model.UIKey()) pos = k.GetValue("WindowPos") as string; }
                catch { }
            }
            if (pos != null)
            {
                var p = pos.Split(',');
                int x, y, w, h;
                if (p.Length == 4 && int.TryParse(p[0], out x) && int.TryParse(p[1], out y) && int.TryParse(p[2], out w) && int.TryParse(p[3], out h))
                {
                    Location = new Point(x, y);
                    ClientSize = new Size(w, h);
                }
            }
            else StartPosition = FormStartPosition.CenterScreen;
            EnsureOnScreen();

            BuildUi();
            ApplyTheme();

            bar.SelectKey(Math.Max(0, Math.Min(7, testKey)));
            if (testAction != null) SelectAction(testAction);

            Shown += delegate { StartLoading(); ActiveControl = bar; };
        }

        public void StartKeyboard(string[] args)
        {
            RAKDaemon.Start(args, delegate(string text) {
                if (!IsHandleCreated || IsDisposed) return;
                try { BeginInvoke((MethodInvoker)delegate { connection = text; UpdateHeader(); }); }
                catch (InvalidOperationException) { /* Closing the tray window. */ }
            });
        }

        string connection="等待连接键盘";
        void UpdateHeader()
        {
            string full="IBM Keyboard III / IIIe   ·   " + connection;
            headerHint.Text = TextRenderer.MeasureText(full,headerHint.Font).Width <= headerHint.Width ? full : connection;
        }

        void StartLoading()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                var list = ProgramList.Load();
                ProgramList.ResolveMetadata(list);
                try { BeginInvoke((MethodInvoker)delegate {
                    programs = list;
                    programsResolved = true;
                    FilterPrograms();
                }); }
                catch { }
            });
        }

        void EnsureOnScreen()
        {
            foreach (var s in Screen.AllScreens)
                if (s.WorkingArea.IntersectsWith(Bounds)) return;
            Location = Screen.PrimaryScreen.WorkingArea.Location;
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int name, ref int value, int size);
        Panel rail, modes;
        Label title, actionLabel, nameLbl, section;
        WinButton helpBtn, closeBtn, printBtn, creatorBtn;
        Panel editor;
        TextField nameField;
        WinButton[] starters;
        void BuildUi()
        {
            BackColor = Theme.Bg;
            SetStyle(ControlStyles.ResizeRedraw,true);
            title = new Caption { Text="Rapid Access", Font=Typefaces.UI(24,true,true) };
            headerHint = new Caption { Text=connection, Font=Typefaces.UI(14) };
            printBtn = new WinButton { Text="打印卷标", Symbol="print", AccessibleDescription="Ctrl + P" };
            printBtn.Click += delegate { PrintLabels(); };
            themeBtn = new WinButton { Text="跟随系统", Symbol="theme", Quiet=true, AccessibleName="切换界面主题" };
            themeBtn.Click += delegate { CycleTheme(); };
            helpBtn = new WinButton { Text="帮助与关于", Symbol="help", Quiet=true };
            helpBtn.Click += delegate { ShowAbout(); };
            bar = new ColorBar();
            bar.CanSwitch += ConfirmSwitch;
            bar.SelectionChanged += delegate { LoadKey(); };
            for (int i=0; i<8; i++) bar.Labels[i] = Model.GetDisplay(Model.Keys[i].RegName);
            Controls.AddRange(new Control[]{title,headerHint,printBtn,themeBtn,helpBtn,bar});

            rail = new Panel { BackColor = Theme.Rail };
            Controls.Add(rail);
            rail.Paint += delegate(object sender, PaintEventArgs e) {
                using(var p=new Pen(Theme.Border))
                    e.Graphics.DrawLine(p,rail.Width-1,0,rail.Width-1,rail.Height);
            };
            section = new Caption { Text="按键动作", Font=Typefaces.UI(15,true) };
            modes = new FlowLayoutPanel { AccessibleName = "按键动作", FlowDirection=FlowDirection.TopDown, WrapContents=false, BackColor=Color.Transparent };
            rail.Controls.AddRange(new Control[] { section, modes });
            rbProgram = MkRadio(modes, "启动应用", "program");
            rbFile = MkRadio(modes, "文件或文件夹", "file");
            rbWeb = MkRadio(modes, "打开网站", "web");
            rbKeys = MkRadio(modes, "组合键", "keys");
            rbSpecial = MkRadio(modes, "系统功能", "special");
            rbDefault = MkRadio(modes, "系统默认", "default");
            rbNone = MkRadio(modes, "不分配动作", "none");
            foreach (RadioButton rb in modes.Controls) WireActionRadio(rb);
            closeBtn = new WinButton { Text="收起到托盘", Symbol="tray", Side=true };
            closeBtn.Click += delegate { Hide(); ShowInTaskbar=false; };
            creatorBtn = new WinButton { Text="guehie", Symbol="info", Side=true, Font=Typefaces.UI(15,false,true),
                AccessibleName="制作者 guehie，打开关于软件" };
            creatorBtn.Click += delegate { ShowAbout(); };
            rail.Controls.AddRange(new Control[]{creatorBtn,closeBtn});

            editor = new Panel { BackColor=Theme.Panel };
            editor.Paint += delegate(object sender, PaintEventArgs e) {
                var g=e.Graphics;
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                int x=selectedKey.Left-21, y=selectedKey.Top+10;
                using(var b=new SolidBrush(LabelPage.ColorSections[Math.Max(0,bar.Selected)]))
                using(var p=new Pen(Theme.KeyBorder))
                {
                    var swatch=new[]{new Point(x+6,y),new Point(x+16,y),new Point(x+10,y+20),new Point(x,y+20)};
                    g.FillPolygon(b,swatch);
                    if (bar.Selected==7 || bar.Selected==0) g.DrawPolygon(p,swatch);
                }
                using(var line=new Pen(Theme.Border)) g.DrawLine(line,x,nameField.Bottom+16,editor.Width-x,nameField.Bottom+16);
            };
            selectedKey = new Caption { Font=Typefaces.UI(22,true) };
            actionLabel = new Caption { Font=Typefaces.UI(15) };
            nameLbl = new Caption { Text = "卷标名称" };
            nameBox = new TextBox { AccessibleName = "卷标名称" };
            nameField = new TextField(nameBox);
            editor.Controls.AddRange(new Control[]{selectedKey,actionLabel,nameLbl,nameField});
            Controls.Add(editor);
            applyBtn = new WinButton { Text="应用设置", Symbol="save", Primary=true, AccessibleDescription="Ctrl + S" };
            testBtn = new WinButton { Text="测试动作", Symbol="play" };
            applyBtn.Click += delegate { Apply(); };
            testBtn.Click += delegate { Test(); };
            actionContainer = new Panel { BackColor = Theme.Panel2, Size=new Size(780,300) };
            panelMotion = new Motion(actionContainer);
            panelMotion.Changed += delegate {
                if (activeEditor != null) activeEditor.Top = 2 + (int)Math.Round(panelMotion.Value);
            };
            actionContainer.Disposed += delegate { panelMotion.Dispose(); };
            editor.Controls.Add(actionContainer);

            emptyAction = new Label { Dock = DockStyle.Fill, TextAlign=ContentAlignment.MiddleCenter,
                Font=Typefaces.UI(18,true), Padding=new Padding(0,0,0,182) };
            starters = new WinButton[3];
            var shortcuts=new[]{rbProgram,rbWeb,rbKeys};
            for(int i=0;i<starters.Length;i++)
            {
                var tab=shortcuts[i];
                var b=new WinButton{ Text=tab.Text, Symbol=(string)tab.Tag, Font=Typefaces.UI(16), Tag=tab, Starter=true };
                b.Click+=delegate(object sender,EventArgs e){((RadioButton)((Button)sender).Tag).Checked=true;};
                emptyAction.Controls.Add(b);
                starters[i]=b;
            }
            actionContainer.Controls.Add(emptyAction);

            // ---- program panel ----
            var searchLabel = new Caption { Text = "搜索应用", Location = new Point(8, 2), Size = new Size(72, 34) };
            searchBox = new TextBox { AccessibleName = "搜索应用" };
            searchBox.TextChanged += delegate { FilterPrograms(); };
            progIcons = new ImageList { ImageSize = new Size(24, 24), ColorDepth = ColorDepth.Depth32Bit };
            progList = new ListView
            {
                AccessibleName = "本机应用",
                BorderStyle = BorderStyle.None,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                ShowItemToolTips = true,
                SmallImageList = progIcons,
            };
            progList.Columns.Add("程序名称", 230);
            progList.Columns.Add("类型", 70);
            progList.Columns.Add("大小", 80);
            progList.Columns.Add("修改时间", 120);
            progList.Columns.Add("位置", 280);
            progList.ColumnClick += delegate(object s, ColumnClickEventArgs e)
            {
                if (e.Column == sortCol) sortAsc = !sortAsc; else { sortCol = e.Column; sortAsc = true; }
                UpdateSortHeaders();
                FilterPrograms();
            };
            progList.SelectedIndexChanged += delegate
            {
                if (progList.SelectedItems.Count == 0) return;
                var p = progList.SelectedItems[0].Tag as ProgEntry;
                if (p != null) pathBox.Text = p.Path;
            };
            progList.DoubleClick += delegate
            {
                if (progList.SelectedItems.Count == 0) return;
                var p = progList.SelectedItems[0].Tag as ProgEntry;
                if (p == null) return;
                pathBox.Text = p.Path;
                if (string.IsNullOrEmpty(nameBox.Text) || nameBox.Text == Model.LegacyGenericName || nameBox.Text == Current.DefaultName)
                    nameBox.Text = p.Name;
            };
            browseBtn = new WinButton { Text = "浏览…", Symbol = "file", AccessibleName = "浏览应用文件" };
            browseBtn.Click += delegate
            {
                using (var d = new OpenFileDialog { Filter = "程序|*.exe;*.lnk;*.bat;*.cmd|所有文件|*.*" })
                    if (d.ShowDialog(this) == DialogResult.OK) pathBox.Text = d.FileName;
            };
            pathBox = new TextBox { AccessibleName = "应用路径" };
            argsLbl = new Caption { Text = "参数" };
            argsBox = new TextBox { AccessibleName = "启动参数" };
            var progPanel = new Panel();
            results = new Caption { Text = "正在读取本机应用…" };
            progPanel.Controls.Add(results);
            progPanel.Controls.Add(searchLabel);
            progPanel.Controls.Add(new TextField(searchBox));
            progPanel.Controls.Add(progList);
            progPanel.Controls.Add(new Caption { Text = "应用路径", Size = new Size(72,34), Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
                Location = new Point(8, progPanel.ClientSize.Height - 38) });
            progPanel.Controls.Add(new TextField(pathBox));
            progPanel.Controls.Add(browseBtn);
            progPanel.Controls.Add(argsLbl);
            progPanel.Controls.Add(new TextField(argsBox));
            RegisterPanel("prog", progPanel);

            // ---- file panel ----
            var filePanel = new Panel();
            fileBrowser = new FileBrowserPanel();
            fileBrowser.PathPicked += delegate { filePickedBox.Text = fileBrowser.PickedPath ?? ""; };
            filePickedBox = new TextBox { AccessibleName = "已选目标", ReadOnly = true };
            filePickedLbl = new Caption { Text = "已选目标" };
            filePanel.Controls.Add(fileBrowser);
            filePanel.Controls.Add(new TextField(filePickedBox));
            filePanel.Controls.Add(filePickedLbl);
            RegisterPanel("file", filePanel);
            fileBrowser.Navigate(Environment.GetFolderPath(Environment.SpecialFolder.Desktop));

            // ---- web panel ----
            var webPanel = new Panel();
            var urlLbl = new Caption { Text = "目标网址", Location = new Point(8, 2), Size = new Size(72, 34) };
            urlBox = new TextBox { AccessibleName = "目标网址" };
            bookmarks = new BookmarkPanel();
            bookmarks.UrlPicked += delegate(object s, EventArgs e) { urlBox.Text = ((BookmarkPanel.UrlPickedEventArgs)e).Url; };
            webPanel.Controls.Add(urlLbl);
            webPanel.Controls.Add(new TextField(urlBox));
            webPanel.Controls.Add(bookmarks);
            RegisterPanel("web", webPanel);

            // ---- keys panel ----
            var keysPanel = new Panel();
            comboBox = new TextBox { AccessibleName = "组合键", ReadOnly = true };
            clearKeysBtn = new WinButton { Text = "清空", AccessibleName = "清空组合键" };
            clearKeysBtn.Click += delegate { osk.Clear(); };
            keysHint = new Caption { Text = "可组合 Ctrl、Alt、Shift 和 Win", ForeColor = Theme.Sub };
            osk = new OskControl();
            osk.ComboChanged += delegate { comboBox.Text = osk.Combo; };
            keysPanel.Controls.Add(new TextField(comboBox));
            keysPanel.Controls.Add(clearKeysBtn);
            keysPanel.Controls.Add(keysHint);
            keysPanel.Controls.Add(osk);
            RegisterPanel("keys", keysPanel);

            // ---- special panel ----
            var specialPanel = new Panel();
            categories = new FlowLayoutPanel { Location = new Point(8, 6), Width = 558, Height = 40, WrapContents = false, BackColor = Color.Transparent };
            string[] cats = new string[] { "全部", "电源", "系统工具", "设置", "文件夹", "媒体" };
            foreach (var c in cats)
            {
                var cb = new WinButton { Text = c, Tag = c, Filter = true };
                cb.Size = new Size(c.Length>2?95:70,32);
                cb.Padding = new Padding(9, 2, 9, 2);
                cb.Click += delegate(object s, EventArgs e)
                {
                    specialCat = (string)((Button)s).Tag;
                    BuildTiles();
                };
                categories.Controls.Add(cb);
            }
            tileScrollHost = new Panel { AutoScroll = true, BackColor = Theme.Panel2 };
            tileFlow = new FlowLayoutPanel { Dock = DockStyle.None, AutoSize = false, WrapContents = true, BackColor = Color.Transparent };
            tileScrollHost.Controls.Add(tileFlow);
            specialPanel.Controls.Add(categories);
            specialPanel.Controls.Add(tileScrollHost);
            RegisterPanel("special", specialPanel);
            BuildTiles();

            status = new Caption { AccessibleName="当前编辑状态", Font=Typefaces.UI(14) };
            undo = new WinButton { Text="还原此键", Symbol="default", Quiet=true };
            undo.Click += delegate { LoadKey(); };
            Controls.AddRange(new Control[]{status,undo,testBtn,applyBtn});
            foreach (var field in new[] { nameBox, pathBox, argsBox, filePickedBox, comboBox, urlBox })
                field.TextChanged += delegate { UpdateDraft(); };

            Resize += delegate { if (WindowState != FormWindowState.Minimized) LayoutEditor(); };
            LayoutEditor();

            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!ForceClose && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    Hide();
                    ShowInTaskbar = false;
                    return;
                }
                try
                {
                    using (var k = Model.UIKey())
                    {
                        k.SetValue("WindowPos", Location.X + "," + Location.Y + "," + ClientSize.Width + "," + ClientSize.Height);
                        k.SetValue("ThemeMode", Theme.Mode, RegistryValueKind.DWord);
                    }
                }
                catch { }
                if (trayIcon != null) { trayIcon.Visible = false; trayIcon.Dispose(); }
            };
            Activated += delegate
            {
                if (Theme.Mode == 0)
                {
                    bool d = Theme.SystemDark();
                    if (d != Theme.Dark) { Theme.Apply(); ApplyTheme(); }
                }
            };

            // ---- system tray ----
            trayIcon = new NotifyIcon();
            trayIcon.Text = "Rapid Access · 双击打开设置";
            trayIcon.Visible = true;
            // use application icon if available, otherwise default
            try { trayIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { trayIcon.Icon = SystemIcons.Application; }
            trayIcon.DoubleClick += delegate { RestoreFromTray(); };

            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("打开设定(&O)", null, delegate { RestoreFromTray(); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("打印卷标(&P)", null, delegate { PrintLabels(); RestoreFromTray(); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出(&X)", null, delegate { if (ConfirmSwitch()) { ForceClose = true; Close(); } });
            trayIcon.ContextMenuStrip = trayMenu;

            Resize += delegate
            {
                if (WindowState == FormWindowState.Minimized)
                {
                    Hide();
                    ShowInTaskbar = false;
                }
            };
       }

        bool ForceClose;
        void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            ShowInTaskbar = true;
            Activate();
        }

        readonly Dictionary<string, Panel> panels = new Dictionary<string, Panel>();
        void RegisterPanel(string id, Panel p)
        {
            p.Dock = DockStyle.None;
            p.Visible = false;
            actionContainer.Controls.Add(p);
            panels[id] = p;
        }

        internal static void DrawMark(Graphics g,int left,int y)
        {
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            for(int i=0;i<6;i++)
            {
                int x=left+8*i;
                using(var b=new SolidBrush(LabelPage.ColorSections[i+1]))
                    g.FillPolygon(b,new[]{new Point(x,y+22),new Point(x+6,y+22),new Point(x+13,y),new Point(x+7,y)});
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (title==null || rail==null) return;
            var g=e.Graphics;
            int y=title.Top+11;
            DrawMark(g,title.Left-63,y);
            using(var p=new Pen(Theme.Border))
            {
                g.DrawLine(p,headerHint.Left-15,y+1,headerHint.Left-15,y+21);
                g.DrawLine(p,0,rail.Top-1,ClientSize.Width,rail.Top-1);
                g.DrawLine(p,rail.Width,editor.Bottom,ClientSize.Width,editor.Bottom);
            }
        }

        void LayoutEditor()
        {
            int width=ClientSize.Width, height=ClientSize.Height;
            if (width<640 || height<490) return;
            bool compact=height<710 || width<980;
            int side=width>=1030?218:190, pad=compact?24:32;
            int x=side+pad, w=width-side;
            int header=compact?58:70, keyH=compact?92:114, footer=compact?64:76;
            SuspendLayout();
            editor.SuspendLayout();
            title.SetBounds(pad+63,(header-44)/2,178,44);
            printBtn.SetBounds(width-pad-122,(header-36)/2,122,36);
            helpBtn.SetBounds(printBtn.Left-134,printBtn.Top,122,36);
            themeBtn.SetBounds(helpBtn.Left-116,printBtn.Top,114,36);
            headerHint.SetBounds(title.Right+17,header/2-15,themeBtn.Left-title.Right-22,30);
            UpdateHeader();
            bar.SetBounds(pad,header,width-2*pad,keyH);
            int top=bar.Bottom+(compact?9:14);
            rail.SetBounds(0,top,side,height-top);
            rail.Invalidate();
            section.SetBounds(pad,compact?12:23,side-pad-12,28);
            modes.SetBounds(pad-14,section.Bottom+10,side-2*(pad-14),7*(compact?42:48));
            foreach (Control r in modes.Controls)
                r.Size=new Size(modes.Width,compact?38:44);
            closeBtn.SetBounds(modes.Left,rail.Height-footer+(footer-42)/2,modes.Width,42);
            creatorBtn.SetBounds(modes.Left,closeBtn.Top-42,modes.Width,40);
            creatorBtn.Visible=creatorBtn.Top>=modes.Bottom;

            editor.SetBounds(side,top,w,height-top-footer);
            int baselineY=compact ? 14 : 21;
            selectedKey.SetBounds(pad+21,baselineY,104,40);
            nameField.SetBounds(w-pad-(compact?180:218),baselineY+2,compact?180:218,36);
            nameLbl.SetBounds(nameField.Left-80,nameField.Top,76,36);
            actionLabel.SetBounds(selectedKey.Right+4,baselineY+1,nameLbl.Left-selectedKey.Right-10,40);
            int panelY=nameField.Bottom+30;
            actionContainer.SetBounds(pad-14,panelY,w-2*pad+28,editor.Height-panelY-12);
            editor.Invalidate();
            int starterW=Math.Min(166,(actionContainer.Width-60)/3);
            for (int i=0;i<starters.Length;i++)
                starters[i].SetBounds((actionContainer.Width-starterW)/2 + (i-1)*(starterW+12),actionContainer.Height/2-44,starterW,128);
            int foot=height-footer+(footer-38)/2;
            applyBtn.SetBounds(width-pad-126,foot,126,38);
            testBtn.SetBounds(applyBtn.Left-126,foot,114,38);
            undo.SetBounds(testBtn.Left-126,foot,114,38);
            status.SetBounds(x,foot,undo.Left-x-8,38);
            editor.ResumeLayout();
            ResumeLayout();
            LayoutPanels();
            Invalidate();
        }

        void LayoutPanels()
        {
            int w = actionContainer.Width - 12, h = actionContainer.Height - 4;
            foreach (var p in panels.Values)
            {
                p.SetBounds(6, 2, w, h);
                if (p == panels["prog"])
                {
                    searchBox.Parent.SetBounds(84, 2, Math.Min(420, w - 312), 34);
                    int infoX = searchBox.Parent.Right + 16;
                    results.SetBounds(infoX, 2, w - infoX - 8, 34);
                    progList.SetBounds(8, 48, w - 16, h - 98);
                    int free = progList.Width - SystemInformation.VerticalScrollBarWidth - 272;
                    progList.Columns[0].Width = Math.Max(130, free / 2);
                    progList.Columns[4].Width = Math.Max(90, free - progList.Columns[0].Width);
                    int argWidth = Math.Max(120, w / 4);
                    argsBox.Parent.SetBounds(w - 8 - argWidth, h - 38, argWidth, 34);
                    argsLbl.SetBounds(argsBox.Parent.Left - 46, h - 38, 44, 34);
                    browseBtn.SetBounds(argsLbl.Left - 108, h - 38, 92, 34);
                    pathBox.Parent.SetBounds(84, h - 38, browseBtn.Left - 92, 34);
                }
                else if (p == panels["file"])
                {
                    fileBrowser.SetBounds(8, 2, w - 16, h - 48);
                    fileBrowser.Fit(fileBrowser.Width, fileBrowser.Height);
                    filePickedLbl.SetBounds(8, h - 38, 72, 34);
                    filePickedBox.Parent.SetBounds(84, h - 38, w - 92, 34);
                }
                else if (p == panels["web"])
                {
                    urlBox.Parent.SetBounds(84, 2, w - 92, 34);
                    bookmarks.SetBounds(8, 52, w - 16, h - 56);
                    bookmarks.Fit(bookmarks.Width, bookmarks.Height);
                }
                else if (p == panels["keys"])
                {
                    comboBox.Parent.SetBounds(8, 2, Math.Min(340, w - 342), 34);
                    clearKeysBtn.SetBounds(comboBox.Parent.Right + 8, 2, 74, 34);
                    int hintX = clearKeysBtn.Right + 16;
                    keysHint.SetBounds(hintX, 2, w - hintX - 8, 34);
                    osk.SetBounds(0, 44, w, h - 44);
                }
                else if (p == panels["special"])
                {
                    tileScrollHost.SetBounds(6, 52, w - 12, h - 56);
                    tileFlow.Width = Math.Max(1, tileScrollHost.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 6);
                    if (tiles.Count > 0)
                    {
                        int columns = Math.Max(1, tileFlow.Width / 221);
                        int width = Math.Max(1, tileFlow.Width / columns - tiles[0].Margin.Horizontal);
                        foreach (var tile in tiles) tile.Width = width;
                        tileFlow.Height = ((tiles.Count + columns - 1) / columns) * (tiles[0].Height + tiles[0].Margin.Vertical);
                    }
                    foreach (Control c in tileFlow.Controls) c.Visible = tileFlow.Height > 0;
                }
            }
        }

        void SelectAction(string a)
        {
            if (a == "prog" || a == "program") rbProgram.Checked = true;
            else if (a == "file") rbFile.Checked = true;
            else if (a == "web") rbWeb.Checked = true;
            else if (a == "keys") rbKeys.Checked = true;
            else if (a == "special") rbSpecial.Checked = true;
        }

        void BuildTiles()
        {
            tileFlow.SuspendLayout();
            foreach (var old in tiles) old.Dispose();
            tiles.Clear();
            tileScrollHost.AutoScrollPosition = Point.Empty;
            foreach (WinButton category in categories.Controls)
            {
                category.Primary = (string)category.Tag == specialCat;
                category.Invalidate();
            }
            foreach (var s in Actions.Specials)
            {
                if (specialCat != "全部" && s.Cat != specialCat) continue;
                var t = new FunctionTile(s);
                bool sel = (s.Code == specialCode);
                t.Selected = sel;
                t.Click += delegate(object sender, EventArgs e)
                {
                    foreach (var x in tiles) x.Selected = false;
                    var tile = (FunctionTile)sender;
                    tile.Selected = true;
                    specialCode = tile.Item.Code;
                    UpdateDraft();
                    foreach (var x in tiles) x.Invalidate();
                };
                tiles.Add(t);
                tileFlow.Controls.Add(t);
            }
            LayoutPanels();
            tileFlow.ResumeLayout();
            tileFlow.Invalidate(true);
        }

        RadioButton MkRadio(Control parent, string text, string symbol)
        {
            var rb = new ActionTab
            {
                Text = text,
                Tag = symbol,
                Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat,
                AutoSize = false,
                Size = new Size(170, 42),
                TextAlign = ContentAlignment.MiddleCenter,
                Margin = new Padding(0, 0, 0, 4),
                Font = Typefaces.UI(16)
            };
            rb.FlatAppearance.BorderSize = 0;
            rb.FlatAppearance.CheckedBackColor = Theme.Accent;
            rb.FlatAppearance.MouseOverBackColor = Theme.TileHover;
            parent.Controls.Add(rb);
            return rb;
        }

        // Kept as a method rather than a foreach closure: the supported
        // .NET 4 compiler captures a foreach variable by reference.
        void WireActionRadio(RadioButton radio)
        {
            radio.CheckedChanged += delegate { ThemeControl(radio); if (radio.Checked && !loading) { UpdatePanels(true); UpdateDraft(); } };
        }

        Model.KeyDef Current { get { return Model.Keys[bar.Selected < 0 ? 0 : bar.Selected]; } }

        // ---------------- program list ----------------
        class ProgComparer : System.Collections.IComparer
        {
            public int Col; public bool Asc;
            public int Compare(object a, object b)
            {
                var la = (ListViewItem)a; var lb = (ListViewItem)b;
                var ea = la.Tag as ProgEntry; var eb = lb.Tag as ProgEntry;
                if (ea == null || eb == null) return 0;
                int r = 0;
                switch (Col)
                {
                    case 0: r = string.Compare(ea.Name, eb.Name, StringComparison.CurrentCultureIgnoreCase); break;
                    case 1: r = string.Compare(la.SubItems[1].Text, lb.SubItems[1].Text, StringComparison.CurrentCultureIgnoreCase); break;
                    case 2: r = ea.Size.CompareTo(eb.Size); break;
                    case 3: r = ea.Date.CompareTo(eb.Date); break;
                    case 4: r = string.Compare(ea.Path, eb.Path, StringComparison.CurrentCultureIgnoreCase); break;
                }
                return Asc ? r : -r;
            }
        }

        void UpdateSortHeaders()
        {
            for (int i = 0; i < progList.Columns.Count; i++)
            {
                string t = new string[] { "程序名称", "类型", "大小", "修改时间", "位置" }[i];
                if (i == sortCol) t += sortAsc ? " ▲" : " ▼";
                progList.Columns[i].Text = t;
            }
        }

        void FilterPrograms()
        {
            if (progList == null) return;
            progList.BeginUpdate();
            progList.Items.Clear();
            progIcons.Images.Clear();
            progList.SmallImageList = progIcons;
            string q = searchBox.Text.Trim();
            var items = new List<ListViewItem>();
            foreach (var p in programs)
            {
                if (q.Length > 0 && p.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    p.Path.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var li = new ListViewItem(p.Name) { Tag = p };
                li.SubItems.Add(p.Uwp ? "应用商店" : "程序");
                li.SubItems.Add(p.Size >= 0 ? (p.Size >= 1048576 ? (p.Size / 1048576).ToString("N0") + " MB" : (p.Size / 1024).ToString("N0") + " KB") : "-");
                li.SubItems.Add(p.Date > DateTime.MinValue ? p.Date.ToString("yyyy-MM-dd") : "-");
                li.SubItems.Add(p.Path);
                if (p.Icon != null) { progIcons.Images.Add(p.Icon); li.ImageIndex = progIcons.Images.Count - 1; }
                else li.ImageIndex = -1;
                items.Add(li);
            }
            results.Text = !programsResolved ? "正在读取本机应用…" :
                items.Count == 0 ? "没有匹配项，可直接浏览文件" : "找到 " + items.Count + " 个程序";
            progList.Items.AddRange(items.ToArray());
            progList.ListViewItemSorter = new ProgComparer { Col = sortCol, Asc = sortAsc };
            progList.EndUpdate();
            UpdateSortHeaders();
        }

        // ---------------- theme ----------------
        void CycleTheme()
        {
            Theme.Mode = (Theme.Mode + 1) % 3;
            Theme.Apply();
            ApplyTheme();
        }

        internal static void SetTitleBar(IntPtr handle)
        {
            try { int dark=Theme.Dark?1:0; DwmSetWindowAttribute(handle,20,ref dark,sizeof(int)); }
            catch(DllNotFoundException) { }
            catch(EntryPointNotFoundException) { }
        }

        void ApplyTheme()
        {
            BackColor = Theme.Bg;
            themeBtn.Text = Theme.Mode == 0 ? "跟随系统" : (Theme.Mode == 1 ? "浅色模式" : "深色模式");
            themeBtn.AccessibleName = "切换界面主题，当前" + themeBtn.Text;
            SetTitleBar(Handle);
            foreach (Control c in Controls) ThemeControl(c);
            foreach (var kv in panels) { kv.Value.BackColor = Theme.Panel2; ThemeControl(kv.Value); }
            actionContainer.BackColor = Theme.Panel2;
            status.ForeColor = applyBtn.Enabled ? Theme.Accent : Theme.Sub;
            results.ForeColor = Theme.Sub;
            bar.Invalidate();
            foreach (var t in tiles) t.Invalidate();
            osk.Invalidate();
            bookmarks.RefreshTheme();
            fileBrowser.BackColor = Theme.Panel2;
            Invalidate(true);
        }

        void ThemeControl(Control c)
        {
            if(c == rail) c.BackColor=Theme.Rail;
            else if (c is SurfacePanel) { c.BackColor = Theme.Panel; }
            else if (c is Label) { c.ForeColor = c == headerHint || c == actionLabel || c == section || c == nameLbl || c == keysHint ? Theme.Sub : Theme.Text; }
            else if (c is TextBox) { c.BackColor = Theme.Input; c.ForeColor = Theme.Text; }
            else if (c is ListView)
            {
                c.BackColor = Theme.ListBg; c.ForeColor = Theme.ListText;
            }
            else if (c is TreeView) { c.BackColor = Theme.ListBg; c.ForeColor = Theme.ListText; }
            else if (c is WinButton)
            {
                var btn = (WinButton)c;
                btn.BackColor = btn.Primary ? Theme.Accent : Theme.Input;
                btn.ForeColor = btn.Primary ? Theme.OnAccent : Theme.Text;
                btn.Invalidate();
            }
            else if (c is Button)
            {
                var btn = (Button)c;
                btn.BackColor = Theme.Input; btn.ForeColor = Theme.Text;
                btn.FlatStyle = FlatStyle.Flat; btn.FlatAppearance.BorderColor = Theme.Border;
            }
            else if (c is ComboBox) { c.BackColor = Theme.Input; c.ForeColor = Theme.Text; }
            else if (c is RadioButton)
            {
                var rb = (RadioButton)c;
                rb.ForeColor = rb.Checked ? Theme.OnAccent : Theme.Text;
                rb.BackColor = rb.Checked ? Theme.Accent : Theme.Panel2;
                rb.FlatAppearance.CheckedBackColor = Theme.Accent;
                rb.FlatAppearance.MouseOverBackColor = rb.Checked ? Theme.Accent : Theme.TileHover;
            }
            else if (c is Panel || c is FlowLayoutPanel) { if (c != tileFlow && c.BackColor != Color.Transparent) c.BackColor = Theme.Panel2; }
            foreach (Control k in c.Controls) ThemeControl(k);
        }

        // ---------------- panel switching ----------------
        void UpdatePanels(bool animate)
        {
            emptyAction.Visible = rbDefault.Checked || rbNone.Checked;
            emptyAction.Text = rbDefault.Checked ? "当前由 Windows 处理" : "按下这个键时，你想做什么？";
            foreach(RadioButton tab in modes.Controls)
                if(tab.Checked)actionLabel.Text = rbNone.Checked ? "未分配" : tab.Text;
            if (Current.RegName=="Wait" && Array.IndexOf(Environment.GetCommandLineArgs(),"--manage-sleep")<0)
                actionLabel.Text="默认由系统处理，详见帮助";
            Panel next = null;
            if (rbProgram.Checked) next = panels["prog"];
            else if (rbFile.Checked) next = panels["file"];
            else if (rbWeb.Checked) next = panels["web"];
            else if (rbKeys.Checked) next = panels["keys"];
            else if (rbSpecial.Checked) next = panels["special"];
            if (activeEditor != null && activeEditor != next) activeEditor.Visible = false;
            activeEditor = next;
            LayoutPanels();
            if (next != null)
            {
                panelMotion.Move(animate ? 12f : 0f, false);
                panelMotion.Move(0f, animate);
                next.Visible = true;
            }
        }

        // ---------------- load / apply ----------------
        void LoadKey()
        {
            loading = true;
            var kd = Current;
            nameBox.Text = Model.GetDisplay(kd.RegName);
            selectedKey.Text = kd.Caption;
            editor.Invalidate();
            osk.Clear();
            progList.SelectedItems.Clear();
            specialCat = "全部";
            uwpId = null;
            rbDefault.Visible = kd.Special;
            rbDefault.Checked = rbNone.Checked = rbProgram.Checked = rbFile.Checked = rbWeb.Checked = rbKeys.Checked = rbSpecial.Checked = false;
            using (var k = Model.OpenKey(kd.RegName))
            {
                int type = k.GetValue("ActionType") as int? ?? 0;
                string cmd = k.GetValue("ActionCommand") as string ?? "";
                string args = k.GetValue("ActionParam1") as string ?? "";
                string kind = k.GetValue("Kind") as string;
                bool enabled = !(k.GetValue("Enabled") is int && (int)k.GetValue("Enabled") == 0);
                pathBox.Text = ""; argsBox.Text = ""; urlBox.Text = ""; filePickedBox.Text = "";
                specialCode = null;
                bool haveSel = false;
                if (kd.Special)
                {
                    if (!enabled || type == 0 || type == Actions.T_NONE) { rbDefault.Checked = true; haveSel = true; }
                }
                else if (!enabled || type == 0 || type == Actions.T_NONE)
                {
                    rbNone.Checked = true; haveSel = true;
                }
                if (!haveSel)
                {
                    if (type == Actions.T_PROGRAM)
                    {
                        if (kind == "file") { rbFile.Checked = true; filePickedBox.Text = cmd; fileBrowser.Navigate(Path.GetDirectoryName(cmd)); }
                        else { rbProgram.Checked = true; pathBox.Text = cmd; argsBox.Text = args; }
                        haveSel = true;
                    }
                    else if (type == Actions.T_URL) { rbWeb.Checked = true; urlBox.Text = cmd; haveSel = true; }
                    else if (type == Actions.T_KEYS) { rbKeys.Checked = true; osk.SetCombo(cmd); comboBox.Text = cmd; haveSel = true; }
                    else if (type == Actions.T_SPECIAL) { rbSpecial.Checked = true; specialCode = cmd; haveSel = true; }
                    else if (type == Actions.T_UWP) { rbProgram.Checked = true; pathBox.Text = uwpId = cmd; haveSel = true; }
                    else if (type == 6) { rbFile.Checked = true; filePickedBox.Text = "(旧版文件夹设定，请重新选择)"; haveSel = true; }
                }
                if (!haveSel) rbNone.Checked = true;
            }
            BuildTiles();
            loading = false;
            UpdatePanels(false);
            baseline = Snapshot();
            UpdateDraft();
        }

        string[] Snapshot()
        {
            string mode = rbDefault.Checked ? "default" : rbNone.Checked ? "none" : rbProgram.Checked ? "program" :
                rbFile.Checked ? "file" : rbWeb.Checked ? "web" : rbKeys.Checked ? "keys" : "special";
            string target = rbFile.Checked ? filePickedBox.Text : rbWeb.Checked ? urlBox.Text : rbKeys.Checked ? comboBox.Text :
                rbSpecial.Checked ? specialCode : rbProgram.Checked ? pathBox.Text : "";
            return new[] { nameBox.Text, mode, target, rbProgram.Checked ? argsBox.Text : "" };
        }

        void UpdateDraft()
        {
            if (loading || baseline == null) return;
            var draft = Snapshot();
            bool dirty = !System.Linq.Enumerable.SequenceEqual(baseline, draft);
            applyBtn.Enabled = undo.Enabled = dirty;
            testBtn.Enabled = !rbDefault.Checked && !rbNone.Checked && !string.IsNullOrWhiteSpace(draft[2]);
            status.ForeColor = dirty ? Theme.Accent : Theme.Sub;
            string label = nameBox.Text.Trim();
            if (label.Length == 0 || label == Model.LegacyGenericName) label = Current.DefaultName;
            bar.Labels[bar.Selected] = label;
            bar.AccessibleName = "按键选择，" + Current.Caption + "，" + label;
            bar.Invalidate();
            status.Text = dirty ? "未保存   ·   Ctrl + S 应用" : "已保存";
            if (Model.LabelUnits(label) > Model.MaxLabelUnits) status.Text = "印刷名称将截为「" + Model.ClampLabel(label) + "」";
        }

        bool ConfirmSwitch()
        {
            if (!applyBtn.Enabled) return true;
            var choice = MessageBox.Show(this, "要应用「" + Current.Caption + "」的修改吗？\n选“否”会放弃本次编辑。",
                "尚未应用的修改", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (choice == DialogResult.Cancel) return false;
            if (choice == DialogResult.Yes) { Apply(); return !applyBtn.Enabled; }
            LoadKey();
            return true;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == (Keys.Control | Keys.S)) { if (applyBtn.Enabled) Apply(); return true; }
            if (key == (Keys.Control | Keys.P)) { PrintLabels(); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }

        int ProgramType(string path)
        {
            if (!string.IsNullOrEmpty(path) && (path == uwpId || programs.Exists(p => p.Uwp && p.Path == path))) return Actions.T_UWP;
            return Actions.T_PROGRAM;
        }

        void Apply()
        {
            var kd = Current;
            int type; string cmd = "", args = "", kind = null;
            if (rbDefault.Checked) type = Actions.T_DEFAULT;
            else if (rbNone.Checked) type = Actions.T_NONE;
            else if (rbFile.Checked)
            {
                type = Actions.T_PROGRAM;
                cmd = filePickedBox.Text.Trim();
                kind = "file";
                if (cmd.Length == 0) { Warn("请先在文件浏览器中选择一个文件或文件夹。"); return; }
            }
            else if (rbWeb.Checked)
            {
                type = Actions.T_URL;
                cmd = urlBox.Text.Trim();
                if (cmd.Length == 0) { Warn("请输入网址或从书签中选择。"); return; }
            }
            else if (rbKeys.Checked)
            {
                type = Actions.T_KEYS;
                cmd = osk.Combo;
                if (!osk.HasMain || KeySim.Parse(cmd) == null) { Warn("请在屏幕键盘上选择至少一个按键（可叠加修饰键）。"); return; }
            }
            else if (rbSpecial.Checked)
            {
                type = Actions.T_SPECIAL;
                if (string.IsNullOrEmpty(specialCode)) { Warn("请点击选择一个系统功能。"); return; }
                cmd = specialCode;
            }
            else
            {
                type = Actions.T_PROGRAM;
                cmd = pathBox.Text.Trim();
                args = argsBox.Text.Trim();
                if (cmd.Length == 0) { Warn("请选择或输入程序路径。"); return; }
                type = ProgramType(cmd);
                if (type != Actions.T_UWP && !cmd.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && cmd.IndexOf('!') < 0 && !File.Exists(cmd))
                    if (MessageBox.Show(this, "程序路径不存在，仍要保存吗？", "快速存取键盘", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            }
            using (var k = Model.OpenKey(kd.RegName))
            {
                k.SetValue("DisplayName", string.IsNullOrEmpty(nameBox.Text.Trim()) ? kd.DefaultName : nameBox.Text.Trim());
                k.SetValue("ActionType", type == Actions.T_NONE ? 0 : type);
                k.SetValue("ActionCommand", cmd);
                k.SetValue("ActionParam1", args);
                k.SetValue("Enabled", type == Actions.T_NONE ? 0 : 1, RegistryValueKind.DWord);
                k.SetValue("Configurable", 1, RegistryValueKind.DWord);
                k.SetValue("Kind", kind ?? "");
            }
            nameBox.Text = Model.GetDisplay(kd.RegName);
            baseline = Snapshot();
            UpdateDraft();
            status.Text = "已应用「" + kd.Caption + "」";
        }

        void Warn(string msg) { MessageBox.Show(this, msg, "快速存取键盘", MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        void Test()
        {
            var kd = Current;
            int type; string cmd = "", args = "";
            if (rbDefault.Checked) { status.Text = "系统默认行为由 Windows 处理（无测试）"; return; }
            if (rbNone.Checked) { status.Text = "此键已设为无功能"; return; }
            if (rbFile.Checked) { type = Actions.T_PROGRAM; cmd = filePickedBox.Text.Trim(); }
            else if (rbWeb.Checked) { type = Actions.T_URL; cmd = urlBox.Text.Trim(); }
            else if (rbKeys.Checked) { type = Actions.T_KEYS; cmd = osk.Combo; }
            else if (rbSpecial.Checked)
            {
                type = Actions.T_SPECIAL;
                if (string.IsNullOrEmpty(specialCode)) { status.Text = "请先选择一个系统功能"; return; }
                cmd = specialCode;
                var selected = Array.Find(Actions.Specials, x => x.Code == cmd);
                if (selected != null && selected.Cat == "电源" &&
                    MessageBox.Show(this, "立即执行「" + selected.Name + "」？请先保存工作。", "测试系统动作",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            }
            else { cmd = pathBox.Text.Trim(); type = ProgramType(cmd); args = argsBox.Text.Trim(); }
            try
            {
                Actions.Execute(type, cmd, args);
                status.Text = "已触发测试动作";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "执行失败: " + ex.Message, "快速存取键盘", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void ShowAbout()
        {
            using (var dialog=new AboutForm()) dialog.ShowDialog(this);
        }

        void PrintLabels()
        {
            bool withInstr;
            bool colorVariant;
            string[] labels = new string[8];
            for (int i = 0; i < 8; i++)
            {
                labels[i] = Model.ClampLabel(i == bar.Selected ? bar.Labels[i] : Model.GetDisplay(Model.Keys[i].RegName));
                if (string.IsNullOrEmpty(labels[i])) labels[i] = " ";
            }
            using (var f = new LabelPrintForm(labels))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                withInstr = f.WithInstructions;
                colorVariant = f.ColorVariant;
            }
            using (var doc = new PrintDocument())
            {
            if (!doc.PrinterSettings.IsValid) { Warn("请先设置可用的默认打印机。"); return; }
            doc.DocumentName = colorVariant
                ? "IBM 快速存取键盘 III 卷标（彩色 8 区版）"
                : "IBM 快速存取键盘 III 卷标（黑白标准版）";
            // true physical size: force A4 portrait, no scaling anywhere
            doc.DefaultPageSettings.Landscape = false;
            try
            {
                foreach (System.Drawing.Printing.PaperSize ps in doc.PrinterSettings.PaperSizes)
                    if (ps.Kind == System.Drawing.Printing.PaperKind.A4) { doc.DefaultPageSettings.PaperSize = ps; break; }
            }
            catch { }
            doc.PrintPage += delegate(object s, PrintPageEventArgs ev)
            {
                // move origin from printable-area corner to paper corner, so the
                // millimeter coordinates in LabelPage are exact on any printer
                PrintHard.MoveToPaperOrigin(ev.Graphics);
                LabelPage.Draw(ev.Graphics, labels, withInstr, colorVariant, 0f);
                ev.HasMorePages = false;
            };
            using (var dlg = new PrintPreviewDialog { Document = doc, Width = 1000, Height = 760 })
                dlg.ShowDialog(this);
            }
        }
    }

    sealed class AboutForm : Form
    {
        readonly WinButton about = new WinButton { Text="关于软件", Symbol="info", Filter=true };
        readonly WinButton help = new WinButton { Text="使用帮助", Symbol="help", Filter=true };
        readonly Panel details = new Panel { AccessibleName="关于软件" };
        readonly Panel guide = new Panel { AccessibleName="使用帮助" };

        public AboutForm()
        {
            Text="帮助与关于";
            StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=ShowInTaskbar=ShowIcon=false;
            BackColor=Theme.Panel;
            ForeColor=Theme.Text;
            Font=Typefaces.UI(15);
            ClientSize=new Size(586,522);
            DoubleBuffered=true;

            var title=new Caption { Text="Rapid Access", Font=Typefaces.UI(24,true,true), Bounds=new Rectangle(91,15,192,44) };
            var version=typeof(AboutForm).Assembly.GetName().Version.ToString(3);
            var release=new Caption { Text="Windows · "+version+" 预览版", ForeColor=Theme.Sub, Font=Typefaces.UI(14) };
            var titleWidth=TextRenderer.MeasureText(release.Text,release.Font,Size.Empty,TextFormatFlags.NoPadding).Width+4;
            release.SetBounds(558-titleWidth,22,titleWidth,32);
            about.SetBounds(15,68,114,38);
            help.SetBounds(131,68,114,38);
            about.Click+=delegate { ShowGuide(false); };
            help.Click+=delegate { ShowGuide(true); };

            details.Bounds=guide.Bounds=new Rectangle(28,116,530,334);
            Row(10,"制作者","guehie",latin:true);
            Row(56,"GitHub","https://github.com/guehie","https://github.com/guehie");
            Row(102,"反馈邮箱","shenlaoshi@vip.163.com","mailto:shenlaoshi@vip.163.com");
            details.Controls.Add(new Panel { BackColor=Theme.Border, Bounds=new Rectangle(0,161,530,1) });
            Row(183,"兼容键盘","IBM Rapid Access Keyboard III / IIIe",latin:true);
            Row(229,"USB 标识","仅限 04B3:300A");
            Row(275,"验证状态","当前为预览版，仍需连接实体键盘验证。");

            HelpLine(6,"设置按键",true);
            HelpLine(35,"点选键名或键位图。键位图聚焦后，可用左右方向键切换。");
            HelpLine(58,"左侧选动作，右侧选目标。改名会同步卷标。按 Ctrl + S 应用。");
            HelpLine(81,"「测试动作」会立即执行。右上角可切换浅色、深色或跟随系统。");
            HelpLine(117,"打印卷标",true);
            HelpLine(146,"按 Ctrl + P 预览，选 A4 纵向、实际大小 100%，关闭适应页面。");
            HelpLine(169,"长边各 200 mm，高 13 mm，两个尖端外接 213 mm。");
            HelpLine(205,"按键与电源",true);
            HelpLine(234,"邮件键和等待键可选「系统默认」。关闭窗口后，右键托盘图标可退出。");
            HelpLine(257,"默认由 Windows 处理等待键。启用 --manage-sleep 会持续修改当前");
            HelpLine(280,"电源计划的睡眠按钮动作，退出后需手动恢复。测试前请保存工作。");
            HelpLine(303,@"设置保存在 HKCU\Software\Silitek\RAK III。");

            var footer=new Panel { BackColor=Theme.Rail, Bounds=new Rectangle(0,455,586,67) };
            var note=new Caption { Text="社区独立制作，非 IBM 官方软件。", ForeColor=Theme.Sub,
                Font=Typefaces.UI(14), Bounds=new Rectangle(28,19,420,28) };
            var close=new WinButton { Text="关闭", DialogResult=DialogResult.Cancel,
                Bounds=new Rectangle(462,15,96,37) };
            footer.Controls.AddRange(new Control[]{note,close});
            Controls.AddRange(new Control[]{title,release,about,help,details,guide,footer});
            CancelButton=close;
            ShowGuide(false);
            MainForm.SetTitleBar(Handle);
        }

        void ShowGuide(bool show)
        {
            details.Visible=about.Primary=!show;
            guide.Visible=help.Primary=show;
            about.AccessibleDescription=show?"":"当前页";
            help.AccessibleDescription=show?"当前页":"";
            about.Invalidate();
            help.Invalidate();
        }

        void Row(int y,string label,string value,string target=null,bool latin=false)
        {
            details.Controls.Add(new Caption { Text=label, ForeColor=Theme.Sub, Bounds=new Rectangle(0,y,100,34) });
            Label entry;
            if(target==null)
                entry=new Caption { Font=Typefaces.UI(16,false,latin) };
            else
            {
                var link=new LinkLabel { UseCompatibleTextRendering=false, LinkColor=Theme.Accent, ActiveLinkColor=Theme.Accent,
                    LinkBehavior=LinkBehavior.HoverUnderline, TextAlign=ContentAlignment.MiddleLeft,
                    Font=Typefaces.UI(16,false,true), TabStop=true, AccessibleName=label+" "+value };
                link.LinkClicked+=delegate {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute=true }); }
                    catch (Win32Exception) {
                        MessageBox.Show(this,"无法打开默认应用。请手动访问或联系\n"+value,Text,MessageBoxButtons.OK,MessageBoxIcon.Information);
                    }
                };
                entry=link;
            }
            entry.Text=value;
            entry.Bounds=new Rectangle(112,y,418,34);
            details.Controls.Add(entry);
        }

        void HelpLine(int y,string text,bool heading=false)
        {
            var line=new Caption { Text=text, Bounds=new Rectangle(0,y,530,25) };
            if(heading) line.Font=Typefaces.UI(16,true);
            guide.Controls.Add(line);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            MainForm.DrawMark(e.Graphics,28,26);
            using(var pen=new Pen(Theme.Border)) e.Graphics.DrawLine(pen,28,106,558,106);
        }
    }

    class LabelPrintForm : Form
    {
        public bool WithInstructions = true;
        public bool ColorVariant = false;
        readonly CheckBox cbInstr, cbColor;
        public LabelPrintForm(string[] labels)
        {
            Text = "Rapid Access";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Typefaces.UI(15);
            BackColor = Theme.Bg; ForeColor = Theme.Text;
            ClientSize = new Size(660, 374);
            var lbl = new Caption { Text = "打印卷标", Font=Typefaces.UI(21,true),
                Location=new Point(24,17), Size=new Size(200,36) };
            var strip = new SurfacePanel { Location=new Point(24,70), Size=new Size(612,78) };
            cbInstr = new CheckBox { Text = "在右侧附上安装说明", Checked = true, AutoSize = true, Location = new Point(342, 166) };
            cbColor = new CheckBox { Text = "使用八色卷标", AutoSize = true, Location = new Point(26, 166) };
            strip.Paint += delegate(object sender, PaintEventArgs e) { LabelPage.Preview(e.Graphics,labels,cbColor.Checked,strip.ClientSize); };
            cbColor.CheckedChanged += delegate { strip.Invalidate(); };
            var note = new Caption { Text = "A4 纵向   ·   实际大小 100%   ·   关闭适应页面", Size = new Size(600,26),
                Location = new Point(24,215) };
            var fitNote = new Caption { Text = "上方为装入方向。平行长边 200 mm，高 13 mm，尖端外接 213 mm。",
                Size = new Size(600,26), ForeColor = Theme.Sub, Location = new Point(24,244) };
            var ok = new WinButton { Text = "预览卷标", Symbol="print", Primary = true, DialogResult = DialogResult.OK,
                Location = new Point(502,312), Size = new Size(134,38) };
            var cancel = new WinButton { Text = "取消", DialogResult = DialogResult.Cancel, Location = new Point(382,312), Size = new Size(110,38) };
            ok.Click += delegate { WithInstructions = cbInstr.Checked; ColorVariant = cbColor.Checked; };
            Controls.AddRange(new Control[] {lbl,strip,cbColor,cbInstr,note,fitNote,ok,cancel});
            AcceptButton = ok; CancelButton = cancel;
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool createdNew;
            using (var mutex = new System.Threading.Mutex(true, "RAK3Config_Modern", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("Rapid Access 已在运行。双击系统托盘中的图标可重新打开设置。", "Rapid Access");
                    return;
                }
                var f = new MainForm(args);
                f.Shown += delegate { f.StartKeyboard(args); };
                Application.Run(f);
            }
        }
    }
}
