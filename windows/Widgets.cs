// Widgets.cs - RAK3Config v2.1 custom controls:
// animated ColorBar, on-screen keyboard (OskControl), FunctionTile,
// inline FileBrowserPanel and BookmarkPanel.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RAK3
{
    // Resolve real, installed families once. A missing family passed as a string
    // to new Font silently falls back to Microsoft Sans Serif.
    static class Typefaces
    {
        static readonly FontFamily Chinese, Display, Latin;
        static Typefaces()
        {
            var installed = FontFamily.Families;
            Chinese = Find(installed,"Microsoft YaHei UI","Microsoft YaHei","Noto Sans CJK SC","PingFang SC","Hiragino Sans GB W3");
            Display = Find(installed,"Microsoft YaHei UI","Microsoft YaHei","Noto Sans CJK SC","Hiragino Sans GB W3","PingFang SC");
            Latin = Find(installed,"Segoe UI Variable Text","Segoe UI","Helvetica Neue","Arial");
        }
        static FontFamily Find(FontFamily[] installed, params string[] priority)
        {
            foreach(var name in priority)
                foreach(var family in installed)
                    if ((family.Name==name || family.GetName(1033)==name) && family.IsStyleAvailable(FontStyle.Regular)) return family;
            return SystemFonts.MessageBoxFont.FontFamily;
        }
        public static Font UI(float px, bool strong=false, bool latin=false)
        {
            var family=latin ? Latin : strong ? Display : Chinese;
            return new Font(family,px,strong ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
        }
    }

    // Shared Windows 11-like surfaces.  These controls use the application's
    // existing .NET 4.0 WinForms baseline, so no third-party UI runtime is added.
    class SurfacePanel : Panel
    {
        public SurfacePanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Padding = new Padding(12);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Bg);
            using (var p = Gfx.Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 8f))
            using (var b = new SolidBrush(Theme.Panel))
                e.Graphics.FillPath(b, p);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Gfx.Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 8f))
            using (var pen = new Pen(Theme.Border, 1f))
                e.Graphics.DrawPath(pen, p);
        }
    }

    // One short, interruptible transition per interactive control; idle controls have no running timer.
    sealed class Motion : IDisposable
    {
        [DllImport("user32.dll")]
        static extern bool SystemParametersInfo(uint action, uint parameter, out int enabled, uint flags);
        readonly Control owner;
        readonly Timer timer = new Timer { Interval = 16 };
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        float start, target;
        public event EventHandler Changed;
        public float Value { get; private set; }

        public Motion(Control owner)
        {
            this.owner = owner;
            timer.Tick += delegate {
                float t = Math.Min(1f, clock.ElapsedMilliseconds / 150f);
                float rest = 1f - t;
                Value = target + (start - target) * rest * rest * rest;
                if (t >= 1f) timer.Stop();
                Notify();
            };
        }

        public void Move(float value, bool animate)
        {
            int enabled;
            timer.Stop();
            start = Value;
            target = value;
            if (animate && owner.Visible && owner.IsHandleCreated && start != target &&
                !SystemInformation.HighContrast && SystemParametersInfo(0x1042, 0, out enabled, 0) && enabled != 0)
            {
                clock.Restart();
                timer.Start();
            }
            else Value = value;
            Notify();
        }

        void Notify()
        {
            if (Changed != null) Changed(this, EventArgs.Empty);
            owner.Invalidate();
        }

        public void Dispose() { timer.Dispose(); }
    }

    // Draw line symbols at the control's scale so the same actions remain
    // readable on machines without the Segoe Fluent Icons font.
    static class Symbols
    {
        // Rasterise each small, fixed-palette symbol once, including the edge
        // coverage. GDI+ on some compatibility layers ignores SmoothingMode.
        static readonly Dictionary<string,Bitmap> glyphs = new Dictionary<string,Bitmap>();
        public static void Draw(Graphics g, string name, Color ink, float x, float y, float size)
        {
            int n=(int)size;
            string id=name+"-"+n+"-"+ink.ToArgb();
            Bitmap glyph;
            if (!glyphs.TryGetValue(id,out glyph))
            {
                glyph=new Bitmap(n,n);
                using(var mask=new Bitmap(4*n,4*n))
                {
                    using(var vector=Graphics.FromImage(mask)) DrawPaths(vector,name,Color.White,4*n);
                    for(int row=0;row<n;row++)
                        for(int col=0;col<n;col++)
                        {
                            int sum=0;
                            for(int i=0;i<16;i++) sum+=mask.GetPixel(4*col+i%4,4*row+i/4).A;
                            if (sum!=0) glyph.SetPixel(col,row,Color.FromArgb(sum/16,ink));
                        }
                }
                glyphs.Add(id,glyph);
            }
            g.DrawImageUnscaled(glyph,(int)x,(int)y);
        }

        static void DrawPaths(Graphics g,string name,Color ink,float size)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(size / 24f, size / 24f);
            using (var pen = new Pen(ink, 1.85f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                switch (name)
                {
                    case "program":
                        for (int i = 0; i < 4; i++)
                            using (var p = Gfx.Round(new RectangleF(i % 2 * 11 + 3, i / 2 * 11 + 3, 7, 7), 3)) g.DrawPath(pen,p);
                        break;
                    case "file":
                        g.DrawLines(pen, new [] {new Point(2,9),new Point(2,5),new Point(9,5),new Point(12,8),new Point(22,8),new Point(22,19),new Point(2,19),new Point(2,9),new Point(10,9)});
                        break;
                    case "web":
                        g.DrawEllipse(pen, 2, 2, 20, 20); g.DrawEllipse(pen, 8, 2, 8, 20); g.DrawLine(pen,2,12,22,12); break;
                    case "keys":
                        using (var p = Gfx.Round(new RectangleF(1,5,22,14),4)) g.DrawPath(pen,p);
                        for(int i=0;i<5;i++) {g.DrawLine(pen,5+i*3.5f,9,5.3f+i*3.5f,9); g.DrawLine(pen,5+i*3.5f,12,5.3f+i*3.5f,12);}
                        g.DrawLine(pen,8,15,16,15); break;
                    case "special":
                        g.DrawLine(pen,3,7,8,7); g.DrawEllipse(pen,8,4,6,6);g.DrawLine(pen,14,7,21,7);
                        g.DrawLine(pen,3,17,13,17);g.DrawEllipse(pen,13,14,6,6);g.DrawLine(pen,19,17,21,17); break;
                    case "none": g.DrawEllipse(pen,3,3,18,18);g.DrawLine(pen,6,18,18,6); break;
                    case "default":
                        g.DrawArc(pen,3,3,18,18,202,296); g.DrawLines(pen,new[]{new Point(3,3),new Point(3,10),new Point(10,10)});break;
                    case "help":
                        g.DrawEllipse(pen,2,2,20,20);g.DrawArc(pen,9,6,6,6,180,265);g.DrawLine(pen,12,12,12,14);g.DrawLine(pen,12,17,12,17.5f);break;
                    case "tray":
                        g.DrawLines(pen,new[]{new Point(2,14),new Point(2,20),new Point(22,20),new Point(22,14)});
                        g.DrawLine(pen,12,3,12,15);g.DrawLines(pen,new[]{new Point(7,10),new Point(12,15),new Point(17,10)});break;
                    case "print":
                        g.DrawLines(pen,new[]{new Point(6,8),new Point(6,3),new Point(18,3),new Point(18,8)});
                        g.DrawLines(pen,new[]{new Point(6,17),new Point(2,17),new Point(2,8),new Point(22,8),new Point(22,17),new Point(18,17)});
                        g.DrawRectangle(pen,6,13,12,8);g.DrawLine(pen,18,10.5f,18.3f,10.5f);break;
                    case "theme":
                        g.DrawEllipse(pen,3,3,18,18);
                        using(var b=new SolidBrush(ink))g.FillPie(b,3,3,18,18,90,180);break;
                    case "mail":
                        using(var p = Gfx.Round(new RectangleF(2,5,20,14),4))g.DrawPath(pen,p);
                        g.DrawLines(pen,new[]{new Point(3,7),new Point(12,13),new Point(21,7)});break;
                    case "wait":
                        g.DrawArc(pen,3,3,18,18,14,245);g.DrawBezier(pen,10,3,7,11,15,17,21,14);break;
                    case "play": g.DrawPolygon(pen,new[]{new Point(6,3),new Point(20,12),new Point(6,21)});break;
                    case "save": g.DrawLines(pen,new[]{new Point(3,13),new Point(9,19),new Point(21,5)});break;
                    case "power": g.DrawArc(pen,3,4,18,18,300,300);g.DrawLine(pen,12,2,12,12);break;
                    case "monitor":
                        using(var p=Gfx.Round(new RectangleF(2,4,20,13),3))g.DrawPath(pen,p);
                        g.DrawLine(pen,12,17,12,20); g.DrawLine(pen,8,20,16,20);break;
                    case "lock":
                        g.DrawArc(pen,7,3,10,14,180,180);g.DrawRectangle(pen,4,10,16,11);g.DrawLine(pen,12,14,12,17);break;
                    case "resmon":
                        for (int i=0;i<3;i++) g.DrawRectangle(pen,3+i*7,12-i*4,4,8+i*4);
                        break;
                    case "devices":
                        g.DrawLines(pen,new []{new Point(14,16),new Point(2,16),new Point(2,4),new Point(17,4),new Point(17,9)});g.DrawLine(pen,4,20,12,20);g.DrawLine(pen,8,16,8,20);
                        g.DrawRectangle(pen,14,9,8,12);g.DrawLine(pen,17,18,19,18);break;
                    case "info":
                        g.DrawEllipse(pen,2,2,20,20);g.DrawLine(pen,12,7,12,7.5f);g.DrawLine(pen,12,11,12,17);
                        g.DrawLine(pen,10,11,12,11);g.DrawLine(pen,10,17,14,17);break;
                    case "shield":
                        g.DrawLine(pen,12,2,3,6); g.DrawLine(pen,12,2,21,6);
                        g.DrawBezier(pen,3,6,3,16,6,19,12,22);g.DrawBezier(pen,21,6,21,16,18,19,12,22);
                        g.DrawLine(pen,12,2,12,22);g.DrawLine(pen,4,12,20,12);break;
                    case "note":
                        g.DrawRectangle(pen,4,3,16,18); for(int j=7;j<=16;j+=4) g.DrawLine(pen,8,j,16,j);break;
                    case "calculator":
                        g.DrawRectangle(pen,4,2,16,20);g.DrawRectangle(pen,7,5,10,4);
                        for(int j=13;j<20;j+=5)for(int k=8;k<=16;k+=4)g.DrawLine(pen,k,j,k+.2f,j);
                        break;
                    case "taskmgr":
                        g.DrawRectangle(pen,2,3,20,18);g.DrawLines(pen,new[]{new Point(3,13),new Point(7,13),new Point(10,8),new Point(14,17),new Point(17,12),new Point(21,12)});break;
                    case "terminal":
                        g.DrawRectangle(pen,2,4,20,16);g.DrawLines(pen,new[]{new Point(6,8),new Point(10,12),new Point(6,16)});g.DrawLine(pen,12,16,17,16);break;
                    case "disk":
                        g.DrawEllipse(pen,4,3,16,5);g.DrawLine(pen,4,6,4,18);g.DrawLine(pen,20,6,20,18);
                        g.DrawArc(pen,4,9,16,5,0,180);g.DrawArc(pen,4,15,16,5,0,180);break;
                    default:
                        g.DrawEllipse(pen,8,8,8,8);g.DrawEllipse(pen,4,4,16,16);
                        for(int i=0;i<8;i++){g.DrawLine(pen,12,2,12,4);g.TranslateTransform(12,12);g.RotateTransform(45);g.TranslateTransform(-12,-12);}break;
                }
            }
        }
        public static void Text(Graphics g,string text,Font font,Rectangle rect,Color ink,bool center)
        {
            if(rect.Width<=0 || rect.Height<=0) return;
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            if (center) flags |= TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(g,text,font,rect,ink,flags);
        }
    }

    sealed class Caption : Label
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            Symbols.Text(e.Graphics,Text,Font,ClientRectangle,ForeColor,false);
        }
    }

    sealed class TextField : Panel
    {
        readonly TextBox editor;
        public TextField(TextBox input)
        {
            editor=input;
            editor.BorderStyle=BorderStyle.None;
            Height=34;
            Controls.Add(editor);
            editor.GotFocus+=delegate { Invalidate(); };
            editor.LostFocus+=delegate { Invalidate(); };
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer,true);
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (editor!=null) editor.SetBounds(10,(Height-editor.PreferredHeight)/2,Width-20,editor.PreferredHeight);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(Parent==null ? Theme.Panel : Parent.BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=Gfx.Round(new RectangleF(1,1,Width-2,Height-2),12))
            using(var b=new SolidBrush(Theme.Input))
            using(var pen=new Pen(Theme.KeyBorder))
            {g.FillPath(b,p);g.DrawPath(pen,p);}
            using(var p=new Pen(editor.Focused?Theme.Accent:Theme.KeyBorder,editor.Focused?2:1))g.DrawLine(p,5,Height-2,Width-6,Height-2);
        }
    }

    sealed class ActionTab : RadioButton
    {
        readonly Motion line;
        bool hover;
        public ActionTab()
        {
            line = new Motion(this);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnCheckedChanged(EventArgs e) {
            base.OnCheckedChanged(e);
            line.Move(Checked ? 1 : 0, true);
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Rail);
            if (hover || Checked)
                using (var path = Gfx.Round(new RectangleF(0, 0, Width, Height), 14f))
                using (var ink = new SolidBrush(Checked?Theme.Selection:Theme.TileHover)) g.FillPath(ink, path);
            Color color=Checked ? SystemInformation.HighContrast ? Theme.OnAccent : Theme.Accent : Theme.Text;
            Symbols.Draw(g,(string)Tag,color,15,(Height-21)/2f,21);
            Symbols.Text(g,Text,Font,new Rectangle(44,0,Width-48,Height),color,false);
            float length=line.Value*18;
            if(length>=3)
                using (var accent = new SolidBrush(Theme.Accent))
                using (var p=Gfx.Round(new RectangleF(0,(Height-length)/2,3,length),3)) g.FillPath(accent,p);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4), Theme.Text, Theme.Panel);
        }
        protected override void Dispose(bool disposing) { if (disposing) line.Dispose(); base.Dispose(disposing); }
    }

    class WinButton : Button
    {
        public bool Primary, Side, Filter, Starter, Quiet;
        public string Symbol;
        readonly Motion hover;
        bool pressed;

        public WinButton()
        {
            hover = new Motion(this);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 32;
        }

        protected override void OnMouseEnter(EventArgs e) { hover.Move(1, true); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { pressed = false; hover.Move(0, true); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) { pressed = true; Invalidate(); } base.OnKeyDown(e); }
        protected override void OnKeyUp(KeyEventArgs e) { pressed = false; Invalidate(); base.OnKeyUp(e); }
        protected override void OnLostFocus(EventArgs e) { pressed = false; Invalidate(); base.OnLostFocus(e); }
        protected override void Dispose(bool disposing) { if (disposing) hover.Dispose(); base.Dispose(disposing); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Color canvas = Side ? Theme.Rail : Filter || Parent == null ? Theme.Panel : Parent.BackColor;
            bool filled=Primary && Enabled && !Filter;
            Color normal = Quiet || Filter || Side ? canvas : !Enabled && Primary ? Theme.Border : filled ? Theme.Accent : Theme.Input;
            if (Filter && Primary && SystemInformation.HighContrast) normal=Theme.Selection;
            if (Starter) normal = Theme.Rail;
            Color over = filled ? (Theme.Dark ? ControlPaint.Light(Theme.Accent,.15f):ControlPaint.Dark(Theme.Accent,.08f)) : Side ? Theme.Selection : Theme.TileHover;
            Color fill = Enabled ? Color.FromArgb(normal.R+(int)((over.R-normal.R)*hover.Value),
                        normal.G+(int)((over.G-normal.G)*hover.Value),normal.B+(int)((over.B-normal.B)*hover.Value)) : normal;
            if(pressed && Enabled)fill=filled?ControlPaint.Dark(Theme.Accent,.12f):Theme.Border;
            g.Clear(canvas);
            using(var p=Gfx.Round(new RectangleF(1,1,Width-2,Height-2),Starter ? 24 : 12))
            using(var b=new SolidBrush(fill))
            using(var pen=new Pen(Theme.KeyBorder))
            {
                g.FillPath(b,p);
                if(!filled&&!Side&&!Filter&&!Quiet&&!Starter)g.DrawPath(pen,p);
            }
            Color ink=!Enabled ? (Primary && SystemInformation.HighContrast ? Theme.OnAccent : Theme.Sub) : filled ? Theme.OnAccent : (Quiet || Side) && hover.Value==0 ? Theme.Sub : Theme.Text;
            if(Filter&&Primary)
            {
                ink=SystemInformation.HighContrast?Theme.OnAccent:Theme.Accent;
                using(var b=new SolidBrush(Theme.Accent))
                using(var mark=Gfx.Round(new RectangleF(Width/2-12,Height-3,24,3),3)) g.FillPath(b,mark);
            }
            var rect=ClientRectangle;
            if(pressed)rect.Offset(0,1);
            if (Starter)
            {
                Color key = SystemInformation.HighContrast ? Theme.Text :
                    Symbol=="program" ? Theme.Accent : Symbol=="web" ? (Theme.Dark ? Color.Aquamarine : Color.FromArgb(0,126,106)) :
                    Theme.Dark ? Color.Plum : Color.FromArgb(103,72,174);
                using(var circle=new SolidBrush(Color.FromArgb(Theme.Dark ? 32 : 20,key)))
                    g.FillEllipse(circle,Width/2-26,20,52,52);
                Symbols.Draw(g,Symbol,key,Width/2f-13,33,26);
                rect.Y += 82; rect.Height=26;
            }
            else if(Symbol!=null)
            {
                int left=Side?15:Math.Max(5,(Width-TextRenderer.MeasureText(g,Text,Font,Size.Empty,TextFormatFlags.NoPadding).Width-26)/2);
                Symbols.Draw(g,Symbol,ink,left,rect.Top+(Height-18)/2f,18);
                rect.X=Side?44:left+26; rect.Width=Width-rect.X;
            }
            Symbols.Text(g,Text,Font,rect,ink,Symbol==null||Starter);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4),ink,fill);
        }
    }

    // The public build draws the eight keys. A private build may optionally
    // provide its own embedded key map with the same hit regions.
    class ColorBar : Control
    {
        public int Selected = -1;
        readonly Motion selection;
        public string[] Labels = new string[8];
        public event Func<bool> CanSwitch;
        public event EventHandler SelectionChanged;

        int hoverIdx = -1;
        readonly Bitmap originalMap;
        float scale;
        PointF origin;

        // Preserve the measured key centres in the original 659-unit coordinate system.
        static readonly Rectangle[] OriginalKeyRects = new Rectangle[]
        {
            new Rectangle(33, 29, 71, 53), new Rectangle(106, 29, 72, 53),
            new Rectangle(180, 29, 72, 53), new Rectangle(253, 29, 73, 53),
            new Rectangle(327, 29, 72, 53), new Rectangle(400, 29, 74, 53),
            new Rectangle(475, 29, 73, 53), new Rectangle(549, 29, 74, 53)
        };

        public ColorBar()
        {
            selection = new Motion(this);
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
            AccessibleDescription = "左右方向键切换，Home 和 End 跳到两端。";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 112;
            originalMap = LoadOriginalMap();
        }

        static Bitmap LoadOriginalMap()
        {
            try
            {
                var asm = typeof(ColorBar).Assembly;
                using (Stream s = asm.GetManifestResourceStream("RAK3.OriginalKeyMap.png"))
                {
                    if (s != null)
                    {
                        using (var temp = new Bitmap(s)) return new Bitmap(temp);
                    }
                }
            }
            catch { }

            // A locally supplied factory strip is optional. Never distribute it
            // with the public package or look outside the application directory.
            try
            {
                var file=new FileInfo(Path.Combine(Application.StartupPath,"origres","BITMAP_101.png"));
                if(file.Exists && file.Length<1024*1024)
                    using(var src=new Bitmap(file.FullName))
                        if(src.Width==659 && src.Height==309) return new Bitmap(src);
            }
            catch(IOException) { }
            catch(UnauthorizedAccessException) { }
            catch(ArgumentException) { }
            catch(OutOfMemoryException) { /* GDI+ reports invalid image data this way. */ }
            catch(ExternalException) { }
            return null;
        }

        // Use the source coordinates of the legend, keys and indicator for both
        // rendering and hit testing. Never stretch the original in one axis.
        RectangleF Map(float x, float y, float w, float h)
        {
            return new RectangleF(origin.X + x * scale, origin.Y + y * scale, w * scale, h * scale);
        }

        RectangleF MapRect(int i)
        {
            var r = OriginalKeyRects[i];
            return Map(r.X, r.Y, r.Width, r.Height);
        }

        void DrawHardware(Graphics g)
        {
            // The two rows are clipped separately from the wallpaper. Do not
            // colour-key the blue pixels: the fourth key uses the same hues.
            var state = g.Save();
            g.TranslateTransform(origin.X, origin.Y);
            g.ScaleTransform(scale, scale);
            using (var cut = new GraphicsPath())
            {
                cut.AddPolygon(new [] { new Point(48,30), new Point(654,30), new Point(621,63), new Point(15,63) });
                cut.AddPolygon(new [] { new Point(4,76), new Point(13,67), new Point(30,67), new Point(30,79), new Point(4,79) });
                for (int i=0;i<7;i++)
                {
                    var r=OriginalKeyRects[i];
                    cut.AddRectangle(new Rectangle(r.X,67,r.Width,12));
                }
                cut.AddPolygon(new [] { new Point(550,67), new Point(619,67), new Point(622,65), new Point(627,65),
                    new Point(632,70), new Point(632,76), new Point(627,81), new Point(622,81), new Point(619,79), new Point(550,79) });
                g.SetClip(cut, CombineMode.Intersect);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(originalMap, new Rectangle(0,0,659,90), 0,0,659,90,GraphicsUnit.Pixel);
                // Light passes through the paper, leaving the moulded edges visible.
                using (var paper = new SolidBrush(Color.FromArgb(Theme.Dark ? 154 : 152, Theme.Panel)))
                    g.FillRectangle(paper, 14,29,641,35);
            }
            g.Restore(state);
        }

        void DrawSchematic(Graphics g)
        {
            var state=g.Save();
            g.TranslateTransform(origin.X,origin.Y);
            g.ScaleTransform(scale,scale);
            var sheet=new []{new Point(48,30),new Point(654,30),new Point(621,63),new Point(15,63)};
            using(var fill=new SolidBrush(Theme.Rail))
            using(var line=new Pen(Theme.KeyBorder,.8f))
            {
                g.FillPolygon(fill,sheet);
                g.DrawPolygon(line,sheet);
                for(int i=1;i<8;i++)
                {
                    int x=OriginalKeyRects[i].Left;
                    g.DrawLine(line,x+5,30,x-5,63);
                }
            }
            for(int i=0;i<8;i++)
            {
                var r=OriginalKeyRects[i];
                var face=new RectangleF(r.Left+1,67,r.Width-2,12);
                var color=LabelPage.ColorSections[i];
                using(var shape=Gfx.Round(face,4))
                using(var brush=new LinearGradientBrush(face,ControlPaint.Light(color,.2f),color,90f))
                using(var edge=new Pen(i==7?Color.FromArgb(175,184,199):ControlPaint.Dark(color,.25f),.8f))
                { g.FillPath(brush,shape); g.DrawPath(edge,shape); }
            }
            g.Restore(state);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Theme.Panel);
            scale=Math.Min((Width-8f)/659f,(Height-20f)/53f);
            if (scale<=0) return;
            origin=new PointF((Width-659f*scale)/2f,(Height-53f*scale)/2f-29f*scale-4);
            if (originalMap!=null) DrawHardware(g); else DrawSchematic(g);
            for (int i=0; i<Labels.Length; i++)
            {
                bool active = i==Selected;
                var cell=Map(OriginalKeyRects[i].X+1,32,OriginalKeyRects[i].Width-2,29);
                Color activePaper = SystemInformation.HighContrast ? Theme.Accent :
                    Theme.Dark ? Color.FromArgb(233,239,251) : Color.FromArgb(34,51,82);
                var ink=active || (i==hoverIdx && SystemInformation.HighContrast) ? Theme.OnAccent : Theme.Text;
                var face=active ? activePaper : i==hoverIdx ? Theme.Selection : Theme.Panel;
                if (!active && i!=hoverIdx && originalMap!=null && !SystemInformation.HighContrast)
                    face=Color.FromArgb(i==0?214:151,face);
                if (active || i==hoverIdx || originalMap!=null || SystemInformation.HighContrast)
                {
                    using (var fill=new SolidBrush(face))
                    {
                        if (originalMap==null)
                        {
                            // Follow the drawn dividers, including both angled ends.
                            float left=OriginalKeyRects[i].Left;
                            float right=i==7 ? 0 : OriginalKeyRects[i+1].Left;
                            g.FillPolygon(fill,new[]{
                                Map(i==0 ? 48 : left+6,32,0,0).Location, Map(i==7 ? 650 : right+3,32,0,0).Location,
                                Map(i==7 ? 621 : right-6,61,0,0).Location, Map(i==0 ? 19 : left-3,61,0,0).Location});
                        }
                        else if (i==0)
                        {
                            // The factory mail tab has a shortened recess. Fit the
                            // full-height caption inside the diagonal end of the strip.
                            float corner=13*scale;
                            g.FillPolygon(fill,new[]{new PointF(cell.Left+corner,cell.Top),new PointF(cell.Right,cell.Top),
                                new PointF(cell.Right,cell.Bottom),new PointF(cell.Left,cell.Bottom),new PointF(cell.Left,cell.Top+corner)});
                        }
                        else g.FillRectangle(fill,cell);
                    }
                }
                var text=Model.ClampLabel(Labels[i]??"");
                if (text.Length==0) continue;
                var slot=Rectangle.Round(cell);
                slot.Inflate(-3,0);
                const TextFormatFlags flags=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
                for(int px=16; px>=10; px--)
                {
                    using(var f=Typefaces.UI(px,active))
                    {
                        if (px>10 && TextRenderer.MeasureText(g,text,f,Size.Empty,flags).Width+3>slot.Width) continue;
                        Symbols.Text(g,text,f,slot,ink,true);
                        break;
                    }
                }
            }
            if (Selected>=0)
            {
                int i=Math.Max(0,Math.Min(6,(int)selection.Value));
                var from=MapRect(i); var to=MapRect(i+1);
                float center=from.X+from.Width/2f + (selection.Value-i)*(to.X+to.Width/2f-from.X-from.Width/2f);
                float width=Focused && ShowFocusCues ? from.Width*.82f : 30;
                using(var marker=Gfx.Round(new RectangleF(center-width/2,from.Bottom+4,width,Focused && ShowFocusCues ? 4 : 3),3))
                using(var fill=new SolidBrush(Theme.Accent)) g.FillPath(fill,marker);
            }
        }

        public void SelectKey(int i)
        {
            if (i < 0 || i >= Labels.Length || i == Selected) return;
            if (Selected >= 0 && CanSwitch != null && !CanSwitch()) return;
            selection.Move(i, Selected >= 0);
            Selected = i;
            AccessibleName = "按键选择，" + Model.Keys[i].Caption + "，" + Labels[i];
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { Focus(); SelectKey(HitIndex(e.X, e.Y)); }
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys key)
        {
            return key == Keys.Left || key == Keys.Right || key == Keys.Home || key == Keys.End || base.IsInputKey(key);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyData == Keys.Left) SelectKey(Selected - 1);
            else if (e.KeyData == Keys.Right) SelectKey(Selected + 1);
            else if (e.KeyData == Keys.Home) SelectKey(0);
            else if (e.KeyData == Keys.End) SelectKey(7);
            else { base.OnKeyDown(e); return; }
            e.Handled = true;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { selection.Dispose(); if (originalMap != null) originalMap.Dispose(); }
            base.Dispose(disposing);
        }

        int HitIndex(int x, int y)
        {
            if (scale<=0) return -1;
            float u=(x-origin.X)/scale, v=(y-origin.Y)/scale;
            if (v>=30 && v<=63 && u>=78-v && u<=684-v)
            {
                if (originalMap==null) u+=(v-46.5f)*10/33;
                for(int i=7;i>0;i--)
                    if (u>=OriginalKeyRects[i].Left) return i;
                return 0;
            }
            if (v<29 || v>85 || u<32 || u>632) return -1;
            for(int i=7;i>0;i--)
                if (u>=OriginalKeyRects[i].Left-1) return i;
            return 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int nh = HitIndex(e.X, e.Y);
            if (nh != hoverIdx) { hoverIdx = nh; Invalidate(); }
            Cursor = nh >= 0 ? NativeCursor.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hoverIdx != -1) { hoverIdx = -1; Invalidate(); }
            base.OnMouseLeave(e);
        }
    }

    // ---------------- on-screen keyboard ----------------
    class OskControl : Control
    {
        public class K
        {
            public string Label, Out;
            public ushort Vk;
            public float W = 1;
            public bool Mod;
            public K(string label, string outName, ushort vk, float w, bool mod)
            { Label = label; Out = outName; Vk = vk; W = w; Mod = mod; }
        }

        readonly List<List<K>> rows = new List<List<K>>();
        public bool Ctrl, Shift, Alt, Win;
        K main;
        int hoverR = -1, hoverK = -1;
        public event EventHandler ComboChanged;

        public OskControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            var r0 = new List<K>();
            r0.Add(new K("Esc", "Escape", 27, 1, false));
            for (int i = 1; i <= 12; i++) r0.Add(new K("F" + i, "F" + i, (ushort)(111 + i), 1, false));
            r0.Add(new K("Ins", "Insert", 45, 1, false));
            r0.Add(new K("Del", "Delete", 46, 1, false));
            rows.Add(r0);
            var r1 = new List<K>();
            r1.Add(new K("`", "Oemtilde", 192, 1, false));
            for (int i = 1; i <= 10; i++) r1.Add(new K((i % 10).ToString(), "D" + (i % 10), (ushort)(48 + i % 10), 1, false));
            r1.Add(new K("-", "OemMinus", 189, 1, false));
            r1.Add(new K("=", "Oemplus", 187, 1, false));
            r1.Add(new K("Backspace", "Back", 8, 2, false));
            rows.Add(r1);
            var r2 = new List<K>();
            r2.Add(new K("Tab", "Tab", 9, 1.5f, false));
            foreach (char c in "QWERTYUIOP") r2.Add(new K(c.ToString(), c.ToString(), (ushort)c, 1, false));
            r2.Add(new K("[", "OemOpenBrackets", 219, 1, false));
            r2.Add(new K("]", "OemCloseBrackets", 221, 1, false));
            r2.Add(new K("\\", "OemPipe", 220, 1.5f, false));
            rows.Add(r2);
            var r3 = new List<K>();
            r3.Add(new K("Caps", "CapsLock", 20, 1.75f, false));
            foreach (char c in "ASDFGHJKL") r3.Add(new K(c.ToString(), c.ToString(), (ushort)c, 1, false));
            r3.Add(new K(";", "OemSemicolon", 186, 1, false));
            r3.Add(new K("'", "OemQuotes", 222, 1, false));
            r3.Add(new K("Enter", "Enter", 13, 2.25f, false));
            rows.Add(r3);
            var r4 = new List<K>();
            r4.Add(new K("Shift", "ShiftKey", 160, 2.25f, true));
            foreach (char c in "ZXCVBNM") r4.Add(new K(c.ToString(), c.ToString(), (ushort)c, 1, false));
            r4.Add(new K(",", "Oemcomma", 188, 1, false));
            r4.Add(new K(".", "OemPeriod", 190, 1, false));
            r4.Add(new K("/", "OemQuestion", 191, 1, false));
            r4.Add(new K("Shift", "ShiftKey", 161, 2.75f, true));
            rows.Add(r4);
            var r5 = new List<K>();
            r5.Add(new K("Ctrl", "ControlKey", 162, 1.25f, true));
            r5.Add(new K("Win", "LWin", 91, 1.25f, true));
            r5.Add(new K("Alt", "Menu", 164, 1.25f, true));
            r5.Add(new K("Space", "Space", 32, 6.25f, false));
            r5.Add(new K("Alt", "Menu", 165, 1.25f, true));
            r5.Add(new K("Win", "RWin", 92, 1.25f, true));
            r5.Add(new K("Menu", "Apps", 93, 1.25f, false));
            r5.Add(new K("Ctrl", "ControlKey", 163, 1.25f, true));
            rows.Add(r5);
            Cursor = NativeCursor.Hand;
        }

        float RowUnit(int ri)
        {
            const float units = 15f;
            int pad = 10, gap = 4;
            int n = rows[ri].Count;
            return (Width - 2 * pad - (n - 1) * gap) / units;
        }

        float RowH()
        {
            int pad = 6, gap = 5;
            return (Height - 2 * pad - 5 * gap) / 6f;
        }

        RectangleF KeyRect(int ri, int ki)
        {
            int pad = 10, gap = 4;
            float u = RowUnit(ri);
            float x = pad;
            var row = rows[ri];
            for (int i = 0; i < ki; i++) x += row[i].W * u + gap;
            float w = row[ki].W * u;
            float y = 6 + ri * (RowH() + gap);
            return new RectangleF(x, y, w, RowH());
        }

        public string Combo
        {
            get
            {
                var parts = new List<string>();
                if (Ctrl) parts.Add("Ctrl");
                if (Alt) parts.Add("Alt");
                if (Shift) parts.Add("Shift");
                if (Win) parts.Add("Win");
                if (main != null) parts.Add(main.Label);
                return string.Join("+", parts.ToArray());
            }
        }

        public bool HasMain { get { return main != null || Ctrl || Alt || Shift || Win; } }

        public void Clear() { Ctrl = Shift = Alt = Win = false; main = null; Invalidate(); Fire(); }

        void Fire() { if (ComboChanged != null) ComboChanged(this, EventArgs.Empty); }

        public void SetCombo(string combo)
        {
            Ctrl = Shift = Alt = Win = false; main = null;
            if (!string.IsNullOrEmpty(combo))
            {
                foreach (var part in combo.Split('+'))
                {
                    string p = part.Trim();
                    if (p.Length == 0) continue;
                    string up = p.ToUpperInvariant();
                    if (up == "CTRL" || up == "CONTROL") { Ctrl = true; continue; }
                    if (up == "SHIFT") { Shift = true; continue; }
                    if (up == "ALT") { Alt = true; continue; }
                    if (up == "WIN" || up == "WINDOWS") { Win = true; continue; }
                    foreach (var row in rows)
                        foreach (var k in row)
                            if (string.Equals(k.Out, p, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(k.Label, p, StringComparison.OrdinalIgnoreCase))
                            { if (!k.Mod) main = k; goto nextPart; }
                nextPart: ;
                }
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Panel2);
            for (int ri = 0; ri < rows.Count; ri++)
            {
                for (int ki = 0; ki < rows[ri].Count; ki++)
                {
                    var k = rows[ri][ki];
                    var r = KeyRect(ri, ki);
                    bool hov = (ri == hoverR && ki == hoverK);
                    bool on = k.Mod && (
                        (k.Out == "ControlKey" && Ctrl) || (k.Out == "ShiftKey" && Shift) ||
                        (k.Out == "Menu" && Alt) || ((k.Vk == 91 || k.Vk == 92) && Win));
                    bool isMain = main != null && !k.Mod && main.Vk == k.Vk && main.Label == k.Label;
                    Color bg = Theme.Key, border = Theme.KeyBorder, txt = Theme.KeyText;
                    if (on) { bg = Theme.Accent; border = Theme.Accent; txt = Theme.OnAccent; }
                    else if (isMain) { bg = Theme.Accent; border = Theme.Accent; txt = Theme.OnAccent; }
                    else if (hov) bg = Theme.TileHover;
                    if (hov && !on && !isMain) border = Theme.Accent;
                    using (var p = Gfx.Round(r, 6))
                    {
                        using (var b = new SolidBrush(bg)) g.FillPath(b, p);
                        using (var pen = new Pen(border, hov ? 1.8f : 1f)) g.DrawPath(pen, p);
                    }
                    using (var font = Typefaces.UI(k.Label.Length>3 ? 11 : 13, on || isMain, true))
                        Symbols.Text(g,k.Label,font,Rectangle.Round(r),txt,true);
                }
            }
        }

        void HitTest(int x, int y, out int ri, out int ki)
        {
            ri = -1; ki = -1;
            for (int r = 0; r < rows.Count; r++)
                for (int k = 0; k < rows[r].Count; k++)
                    if (KeyRect(r, k).Contains(x, y)) { ri = r; ki = k; return; }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int r, k;
            HitTest(e.X, e.Y, out r, out k);
            if (r != hoverR || k != hoverK) { hoverR = r; hoverK = k; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hoverR = -1; hoverK = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int r, k;
            HitTest(e.X, e.Y, out r, out k);
            if (r < 0) { base.OnMouseDown(e); return; }
            var key = rows[r][k];
            if (key.Mod)
            {
                if (key.Out == "ControlKey") Ctrl = !Ctrl;
                else if (key.Out == "ShiftKey") Shift = !Shift;
                else if (key.Out == "Menu") Alt = !Alt;
                else if (key.Vk == 91 || key.Vk == 92) Win = !Win;
            }
            else main = key;
            Invalidate();
            Fire();
            base.OnMouseDown(e);
        }
    }

    // ---------------- function tile ----------------
    class FunctionTile : Control
    {
        public readonly Actions.SpecialItem Item;
        public bool Selected, Hover;
        static readonly Dictionary<string, Color> CatColor = new Dictionary<string, Color>
        {
            { "电源", Color.FromArgb(229, 72, 77) }, { "系统工具", Color.FromArgb(70, 167, 88) },
            { "设置", Color.FromArgb(62, 123, 250) }, { "文件夹", Color.FromArgb(217, 164, 0) },
            { "媒体", Color.FromArgb(142, 78, 198) },
        };

        public FunctionTile(Actions.SpecialItem item)
        {
            Item = item;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = item.Name;
            AccessibleDescription = item.Desc;
            Size = new Size(272, 66);
            Margin = new Padding(2,1,4,1);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Cursor = NativeCursor.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg=Selected ? Theme.Selection : Hover ? Theme.TileHover : Theme.Panel;
            Color ink=Selected && SystemInformation.HighContrast ? Theme.OnAccent : Theme.Text;
            g.Clear(Theme.Panel);
            if (Selected || Hover)
                using(var path=Gfx.Round(new RectangleF(0,0,Width,Height),14))
                using(var fill=new SolidBrush(bg)) g.FillPath(fill,path);
            Color cat;
            if (!CatColor.TryGetValue(Item.Cat, out cat)) cat = Theme.Accent;
            string icon;
            switch(Item.Code)
            {
                case "taskmgr": case "resmon": case "lock": icon=Item.Code;break;
                case "msinfo32":case "winver":icon="info";break;
                case "devmgmt":icon="devices";break;
                case "firewall":icon="shield";break;
                case "eventvwr":case "notepad":icon="note";break;
                case "calc":icon="calculator";break;
                case "regedit":icon="special";break;
                case "shutdown": case "signout": icon="power";break;
                case "sleep": case "hibernate": icon="wait";break;
                case "restart": icon="default";break;
                case "compmgmt":case "thispc":case "showdesktop": icon="monitor";break;
                case "diskmgmt":icon="disk";break;
                case "cmd":case "powershell":case "run":icon="terminal";break;
                case "appwiz":case "taskview":case "newvdesktop": icon="program";break;
                default:icon=Item.Cat=="文件夹"?"file":Item.Cat=="媒体"?"play":Item.Cat=="设置"?"special":"gear";break;
            }
            Color iconInk=Selected ? Theme.Accent : Theme.Dark ? ControlPaint.Light(cat,.52f) : ControlPaint.Dark(cat,.14f);
            if (SystemInformation.HighContrast) iconInk=ink;
            using(var tint=new SolidBrush(Color.FromArgb(Theme.Dark?35:19,iconInk)))
            using(var badge=Gfx.Round(new RectangleF(11,(Height-36)/2,36,36),18))g.FillPath(tint,badge);
            Symbols.Draw(g,icon,iconInk,19,(Height-20)/2f,20);
            using(var caption=Typefaces.UI(15,true))
                Symbols.Text(g,Item.Name,caption,new Rectangle(56,Height/2-22,Width-81,23),ink,false);
            using(var note=Typefaces.UI(13))
                Symbols.Text(g,Item.Desc,note,new Rectangle(56,Height/2+2,Width-66,20),
                    SystemInformation.HighContrast ? ink : Theme.Sub,false);
            if (Selected) Symbols.Draw(g,"save",iconInk,Width-24,Height/2f-8,16);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4), ink, bg);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyData == Keys.Space || e.KeyData == Keys.Enter) { OnClick(EventArgs.Empty); e.SuppressKeyPress = true; }
            else base.OnKeyDown(e);
        }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Invalidate(); base.OnMouseLeave(e); }
    }

    // ---------------- inline file browser ----------------
    class FileBrowserPanel : UserControl
    {
        readonly TextBox pathBox;
        readonly Button upBtn, pickDirBtn;
        readonly ListView list;
        readonly ImageList icons;
        readonly Label pickedLabel;
        public string CurrentDir;
        public string PickedPath;
        public event EventHandler PathPicked;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
        [DllImport("ole32.dll")]
        static extern void CoTaskMemFree(IntPtr p);

        static string Known(string guidStr)
        {
            Guid g = new Guid(guidStr);
            IntPtr p;
            if (SHGetKnownFolderPath(ref g, 0, IntPtr.Zero, out p) == 0)
            {
                string s = Marshal.PtrToStringUni(p);
                CoTaskMemFree(p);
                return s;
            }
            return null;
        }

        public FileBrowserPanel()
        {
            BackColor = Theme.Panel2;
            icons = new ImageList { ImageSize = new Size(24, 24), ColorDepth = ColorDepth.Depth32Bit };
            icons.Images.Add(Gfx.FolderTile(Color.FromArgb(240, 190, 50)));          // 0 folder
            icons.Images.Add(Gfx.LetterTile("", Color.FromArgb(120, 136, 160)));     // 1 generic file

            pathBox = new TextBox { AccessibleName = "文件夹路径", AccessibleDescription = "输入文件夹路径后按回车打开" };
            pathBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Navigate(pathBox.Text); }
            };
            upBtn = new WinButton { Text = "上一级", Size = new Size(84, 34) };
            upBtn.Click += delegate { GoUp(); };
            pickDirBtn = new WinButton { Text = "选择当前文件夹", Size = new Size(138, 34) };
            pickDirBtn.Click += delegate { PickedPath = CurrentDir; UpdatePicked(); };

            int qx = 0;
            var quicks = new object[][]
            {
                new object[]{"桌面", Environment.GetFolderPath(Environment.SpecialFolder.Desktop)},
                new object[]{"文档", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)},
                new object[]{"下载", Known("{374DE290-123F-4565-9164-39C4925E467B}")},
                new object[]{"图片", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)},
                new object[]{"音乐", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)},
                new object[]{"视频", Known("{18989B1D-99B5-455B-841C-AB7C74E4DDFC}")},
                new object[]{"此电脑", null},
            };
            foreach (var q in quicks)
            {
                var qb = new WinButton { Filter = true, Text = (string)q[0], Location = new Point(qx, 42), Tag = q[1],
                    Size = new Size(74, 32) };
                qb.Click += delegate(object s, EventArgs e)
                {
                    var btn = (Button)s;
                    string t = btn.Tag as string;
                    if (string.IsNullOrEmpty(t)) ShowDrives();
                    else Navigate(t);
                };
                Controls.Add(qb);
                qx += 76;
            }
            list = new ListView
            {
                AccessibleName = "文件和文件夹",
                BorderStyle = BorderStyle.None,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                ShowItemToolTips = true,
                SmallImageList = icons,
            };
            list.Columns.Add("名称", 380);
            list.Columns.Add("类型", 80);
            list.Columns.Add("大小", 100);
            list.Columns.Add("修改时间", 158);
            list.SelectedIndexChanged += delegate
            {
                if (list.SelectedItems.Count == 0) return;
                PickedPath = list.SelectedItems[0].Tag as string;
                UpdatePicked();
            };
            list.DoubleClick += delegate
            {
                if (list.SelectedItems.Count == 0) return;
                var it = list.SelectedItems[0];
                string full = it.Tag as string;
                if (it.SubItems[1].Text == "文件夹" || it.SubItems[1].Text == "驱动器") Navigate(full);
                else { PickedPath = full; UpdatePicked(); }
            };

            pickedLabel = new Caption { ForeColor = Theme.Sub };

            Controls.Add(new TextField(pathBox));
            Controls.Add(upBtn);
            Controls.Add(pickDirBtn);
            Controls.Add(list);
            Controls.Add(pickedLabel);
        }

        public void Fit(int w, int h)
        {
            pathBox.Parent.SetBounds(0, 0, w - upBtn.Width - pickDirBtn.Width - 16, 34);
            upBtn.Location = new Point(pathBox.Parent.Right + 8, 0);
            pickDirBtn.Location = new Point(upBtn.Right + 8, 0);
            list.SetBounds(0, 82, w, h - 110);
            list.Columns[0].Width = Math.Max(120, w - SystemInformation.VerticalScrollBarWidth - 340);
            pickedLabel.SetBounds(0, list.Bottom + 4, w, 24);
        }

        void UpdatePicked()
        {

            if (PathPicked != null) PathPicked(this, EventArgs.Empty);
        }

        public void Navigate(string dir)
        {
            if (string.IsNullOrEmpty(dir)) { ShowDrives(); return; }
            list.BeginUpdate();
            try
            {
                var di = new DirectoryInfo(dir);
                if (!di.Exists) { ShowDrives(); return; }
                pickedLabel.Text = "双击打开文件夹，或输入路径后按回车。";
                CurrentDir = di.FullName;
                pathBox.Text = CurrentDir;
                list.Items.Clear();
                foreach (var d in di.GetDirectories())
                {
                    if ((d.Attributes & FileAttributes.Hidden) != 0) continue;
                    var it = new ListViewItem(d.Name, 0) { Tag = d.FullName };
                    it.SubItems.Add("文件夹");
                    it.SubItems.Add("");
                    it.SubItems.Add(d.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                    list.Items.Add(it);
                }
                foreach (var f in di.GetFiles())
                {
                    if ((f.Attributes & FileAttributes.Hidden) != 0) continue;
                    var it = new ListViewItem(f.Name, 1) { Tag = f.FullName };
                    it.SubItems.Add("文件");
                    it.SubItems.Add(f.Length >= 1024 ? (f.Length / 1024).ToString("N0") + " KB" : f.Length.ToString("N0") + " B");
                    it.SubItems.Add(f.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                    list.Items.Add(it);
                }
            }
            catch (Exception) { pickedLabel.Text = "无法读取内容，请确认路径和访问权限。"; }
            finally { list.EndUpdate(); }
        }

        public void ShowDrives()
        {
            CurrentDir = null;
            pickedLabel.Text = "双击打开驱动器，或输入路径后按回车。";
            pathBox.Text = "此电脑";
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    string label = d.RootDirectory.FullName;
                    if (d.IsReady && !string.IsNullOrEmpty(d.VolumeLabel)) label = d.VolumeLabel + " (" + d.Name.TrimEnd('\\') + ")";
                    var it = new ListViewItem(label, 0) { Tag = d.RootDirectory.FullName };
                    it.SubItems.Add("驱动器");
                    it.SubItems.Add(d.IsReady ? (d.TotalSize / 1024 / 1024 / 1024).ToString("N0") + " GB" : "");
                    it.SubItems.Add("");
                    list.Items.Add(it);
                }
                catch { }
            }
            list.EndUpdate();
        }

        void GoUp()
        {
            if (string.IsNullOrEmpty(CurrentDir)) return;
            try
            {
                var di = new DirectoryInfo(CurrentDir);
                if (di.Parent != null) Navigate(di.Parent.FullName);
                else ShowDrives();
            }
            catch { ShowDrives(); }
        }
    }

    // ---------------- bookmark picker ----------------
    class BookmarkPanel : UserControl
    {
        readonly ComboBox browserCombo;
        readonly TreeView tree;
        readonly Label hint;
        readonly WinButton load;
        public class UrlPickedEventArgs : EventArgs { public string Url; }
        public event EventHandler UrlPicked;

        public BookmarkPanel()
        {
            BackColor = Theme.Panel2;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
            browserCombo = new ComboBox { AccessibleName = "选择浏览器", Location = new Point(0, 16), Width = 204,
                FlatStyle = FlatStyle.Flat, DropDownStyle = ComboBoxStyle.DropDownList };
            browserCombo.SelectedIndexChanged += delegate { RebuildTree(); };
            hint = new Label
            {
                Text = "在上方输入网址，或从浏览器书签中选择。",
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.Sub,
            };
            tree = new TreeView
            {
                AccessibleName = "浏览器书签",
                BorderStyle = BorderStyle.None,
                ShowLines = false,
                FullRowSelect = true,
                HideSelection = false,
                ItemHeight = 30,
            };
            tree.NodeMouseClick += delegate(object s, TreeNodeMouseClickEventArgs e)
            {
                var b = e.Node.Tag as BM;
                if (b == null || b.Folder || string.IsNullOrEmpty(b.Url)) return;
                if (UrlPicked != null) UrlPicked(this, new UrlPickedEventArgs { Url = b.Url });
            };
            load = new WinButton { Text = "读取本机书签", Size = new Size(146, 34) };
            browserCombo.Visible = tree.Visible = false;
            load.Click += delegate
            {
                load.Enabled = false;
                load.Text = "正在读取…";
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    try { Bookmarks.Load(); }
                    catch { Bookmarks.Browsers.Clear(); }
                    try { BeginInvoke((MethodInvoker)delegate
                    {
                        load.Enabled = true;
                        load.Text = "重新读取";
                        if (Bookmarks.Browsers.Count == 0)
                        {
                            hint.Text = "没有找到书签，请在上方输入网址。";
                            return;
                        }
                        load.Visible = false;
                        browserCombo.Visible = tree.Visible = true;
                        hint.Text = "选择书签即可填入网址";
                        hint.TextAlign = ContentAlignment.MiddleLeft;
                        LoadBookmarks();
                        Fit(Width, Height);
                        Invalidate();
                    }); }
                    catch (InvalidOperationException) { /* Window closed while reading. */ }
                });
            };
            Controls.Add(load);
            Controls.Add(browserCombo);
            Controls.Add(hint);
            Controls.Add(tree);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, 0, Width, 0);
            if (load.Visible)
                Symbols.Draw(e.Graphics, "web", Theme.Accent, Width / 2f - 16, Height / 2f - 58, 32);
        }

        public void Fit(int w, int h)
        {
            if (browserCombo.Items.Count == 0)
            {
                hint.SetBounds(0, h / 2 - 16, w, 28);
                load.Location = new Point((w - load.Width) / 2, h / 2 + 26);
            }
            else
            {
                int x = browserCombo.Right + 16;
                hint.SetBounds(x, browserCombo.Top, w - x, browserCombo.Height);
                tree.SetBounds(0, browserCombo.Bottom + 10, w, h - browserCombo.Bottom - 10);
            }
        }

        public void LoadBookmarks()
        {
            browserCombo.Items.Clear();
            string def = Bookmarks.DefaultBrowserName();
            var ordered = new List<Bookmarks.Browser>();
            foreach (var b in Bookmarks.Browsers)
                if (b.Name == def) ordered.Add(b);
            foreach (var b in Bookmarks.Browsers)
                if (b.Name != def) ordered.Add(b);
            foreach (var b in ordered) browserCombo.Items.Add(b.Name);
            if (browserCombo.Items.Count > 0) browserCombo.SelectedIndex = 0;
        }

        void RebuildTree()
        {
            tree.BeginUpdate();
            tree.Nodes.Clear();
            foreach (var b in Bookmarks.Browsers)
            {
                if (b.Name != (string)browserCombo.SelectedItem) continue;
                AddNodes(tree.Nodes, b.Root.Kids);
                break;
            }
            tree.ExpandAll();
            tree.EndUpdate();
        }

        static void AddNodes(TreeNodeCollection parent, List<BM> kids)
        {
            foreach (var b in kids)
            {
                var n = new TreeNode(b.Name) { Tag = b };
                if (b.Folder && b.Kids != null) AddNodes(n.Nodes, b.Kids);
                else if (!b.Folder) n.ForeColor = Theme.Accent;
                parent.Add(n);
            }
        }

        public void RefreshTheme()
        {
            BackColor = Theme.Panel2;
            hint.ForeColor = Theme.Sub;
            tree.BackColor = Theme.ListBg;
            tree.ForeColor = Theme.ListText;
            RebuildTree();
        }
    }
}
