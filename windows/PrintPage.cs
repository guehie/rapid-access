// PrintPage.cs - measurement-calibrated label sheet, A4 PORTRAIT.
// The latest photo comparison shows the physical strip's parallel edges are
// about 200 mm, 13 mm height, 13 mm bevel offset, 213 mm outside projection,
// and 45/135 degree bevel angles. Keep the already-confirmed height and angle.
// The latest photo's 0-150 mm page scale is 1.0407x the physical IBM ruler;
// removing the old 1.0428x artwork enlargement implies a near-1:1 print path
// (about 0.998x).  Do not reuse the older 187/195 and 11.5/12 shrink estimate.
// Resulting printed target dimensions:
//   - printed outside tip-to-tip length = 213 mm; height = 13 mm
//   - printed bevel offsets = 13 mm, giving 45/135 degree end angles
//   - printed parallel edges = 200 mm; the 8 cells are exactly 25 mm each
//     (E-Mail | Internet | Aux2 | Aux3 | Aux4 | Aux5 | Access | Standby;
//      the two cells at EACH end are the dark caption zones), both ends bevel-cut.
// The strip is placed VERTICALLY on the A4 sheet to keep it well inside every
// printer's printable area.  The cut-out is rotated clockwise before being
// inserted in the keyboard, making its text read normally.  The calibration
// ruler and the illustrated installation guide are grouped to its right.
// Print must be "Actual size / 100%".

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace RAK3
{
    static class LabelPage
    {
        public const float PageW = 210f, PageH = 297f;   // A4 portrait

        // ---- strip geometry in mm, corrected target ----
        const float PrintLongScale = 0.998f;
        const float PrintHeightScale = 0.998f;
        const float EdgeLen = 200f / PrintLongScale;      // prints as 200 mm
        const float SH = 13f / PrintHeightScale;          // prints as 13 mm
        const float Bevel = 13f / PrintLongScale;         // prints as 13 mm
        const float Span = EdgeLen + Bevel;                // prints as 213 mm outside
        const int NCELL = 8;
        const float Cell = EdgeLen / NCELL;               // prints as 25 mm per cell
        const float TextPt = 8f, MinTextPt = 5f;
        const string LabelFont = "Microsoft YaHei UI";
        internal static readonly Color[] ColorSections = {
            Color.FromArgb(25, 29, 36),
            Color.FromArgb(17, 112, 71),
            Color.FromArgb(255, 212, 69),
            Color.FromArgb(29, 64, 146),
            Color.FromArgb(187, 44, 52),
            Color.FromArgb(119, 61, 163),
            Color.FromArgb(139, 210, 241),
            Color.FromArgb(255, 255, 255),
        };
        static readonly Color[] ColorSectionText = {
            Color.White, Color.White, Color.FromArgb(25, 25, 25), Color.White,
            Color.White, Color.White, Color.FromArgb(25, 25, 25), Color.FromArgb(25, 25, 25)
        };

        // Top and bottom edge positions are offset by the bevel.  This makes
        // all 8 visible cells equal rather than shortening the first/last one.
        static float DivTop(int i) { return Bevel + i * Cell; }
        static float DivBottom(int i) { return i * Cell; }

        public static void Draw(Graphics g, string[] labels, bool withInstr, float pageWpt)
        {
            Draw(g, labels, withInstr, false, pageWpt);
        }

        public static void Draw(Graphics g, string[] labels, bool withInstr, bool colorVariant, float pageWpt)
        {
            g.PageUnit = GraphicsUnit.Millimeter;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Color.White);
            if (withInstr) DrawFullPage(g, labels, colorVariant);
            else DrawBarePage(g, labels, colorVariant);
        }

        // ================= page variants =================

        static void DrawFullPage(Graphics g, string[] labels, bool colorVariant)
        {
            string edition = colorVariant ? "彩色 8 区版" : "黑白标准版";
            Centered(g, "IBM 快速存取键盘 III · 按键卷标（" + edition + " · 实际尺寸）", 13f, true, 10f);
            using (var b = new SolidBrush(Color.FromArgb(178, 34, 34)))
                Centered(g, "打印时务必选择「实际大小 / 100%」，关闭「适应页面 / 缩放以适合」", 7.5f, false, 18f, b);
            using (var b = new SolidBrush(Color.FromArgb(45, 75, 115)))
            {
                Centered(g, "成品尺寸(mm)：平行长边 200.0 × 2；高度 13.0；每端斜切偏移 13.0；角度 45°/135°", 5.8f, false, 25f, b);
                Centered(g, "外接总长 = 200.0 + 13.0 = 213.0 mm；8 区均分 = 200.0 ÷ 8 = 25.0 mm/区", 5.8f, false, 31f, b);
            }

            const float stripX = 15f, stripY = 41f;
            DrawVerticalStrip(g, labels, stripX, stripY, colorVariant);
            using (var b = new SolidBrush(Color.FromArgb(100, 100, 100)))
                Centered(g, colorVariant
                    ? "彩色顺序（从电子邮件起）：黑、绿、黄、深蓝、红、紫、浅蓝、白；沿黑框裁剪"
                    : "实测修正版：平行长边 200.0 mm × 高 13.0 mm；外接 213.0 mm；端角 45°/135°；沿黑框裁剪",
                    6.5f, false, 283f, b);

            DrawOriginalSheet(g, 53f, 37f, 140f, 195f);
            DrawRuler(g, 65f, 260f);
        }

        static void DrawBarePage(Graphics g, string[] labels, bool colorVariant)
        {
            string edition = colorVariant ? "彩色 8 区版" : "黑白标准版";
            Centered(g, "按键卷标（" + edition + "；外接 213 mm × 高 13 mm）", 12f, true, 14f);
            using (var b = new SolidBrush(Color.FromArgb(178, 34, 34)))
                Centered(g, "打印选「实际大小 / 100%」，沿黑框裁剪后顺时针旋转并水平插入键盘", 7.5f, false, 24f, b);
            using (var b = new SolidBrush(Color.FromArgb(45, 75, 115)))
            {
                Centered(g, "平行长边 200.0 mm × 2；高度 13.0 mm；斜切偏移 13.0 mm/端；角度 45°/135°", 5.8f, false, 30f, b);
                Centered(g, "外接总长 213.0 mm；8 区均分 25.0 mm/区", 5.8f, false, 36f, b);
            }
            DrawVerticalStrip(g, labels, 15f, 43f, colorVariant);
            DrawRuler(g, 65f, 260f);
        }

        // ================= the strip (true size, vertical on the sheet) =================
        // It is drawn in its normal horizontal orientation, then rotated for
        // the paper layout. The calibrated source prints at the target dimensions and
        // keeps the text upright after the cut-out is rotated clockwise.

        static void DrawVerticalStrip(Graphics g, string[] labels, float x, float y, bool colorVariant)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(x, y + Span);
            g.RotateTransform(-90f);
            DrawStrip(g, labels, 0f, 0f, colorVariant);
            g.Restore(state);
        }

        // Screen only. Reuse the calibrated drawing, never the other way around.
        internal static void Preview(Graphics g, string[] labels, bool color, Size bounds)
        {
            var state = g.Save();
            g.PageUnit = GraphicsUnit.Millimeter;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float zoom = (bounds.Width - 36f) * 25.4f / (Span * g.DpiX);
            g.ScaleTransform(zoom,zoom);
            DrawStrip(g, labels, 18f * 25.4f / (zoom * g.DpiX),
                (bounds.Height * 25.4f / (zoom * g.DpiY) - SH) / 2f, color);
            g.Restore(state);
        }

        // strip-local: x = outside projection (0..Span), y = down height.
        // Both parallel long edges are EdgeLen; top-left & bottom-right are bevel-cut.

        static void DrawStrip(Graphics g, string[] labels, float ox, float oy, bool colorVariant)
        {
            PointF[] body = {
                new PointF(ox + Bevel, oy),
                new PointF(ox + Span,  oy),
                new PointF(ox + EdgeLen, oy + SH),
                new PointF(ox,         oy + SH),
            };
            PointF[] leftDark = {
                new PointF(ox + Bevel, oy),
                new PointF(ox + DivTop(2),    oy),
                new PointF(ox + DivBottom(2), oy + SH),
                new PointF(ox,                oy + SH),
            };
            PointF[] rightDark = {
                new PointF(ox + DivTop(6),    oy),
                new PointF(ox + Span,         oy),
                new PointF(ox + EdgeLen,      oy + SH),
                new PointF(ox + DivBottom(6), oy + SH),
            };

            using (var p = new GraphicsPath()) { p.AddPolygon(body); using (var b = new SolidBrush(Color.White)) g.FillPath(b, p); }
            if (colorVariant)
            {
                for (int i = 0; i < NCELL; i++)
                {
                    PointF[] section = {
                        new PointF(ox + DivTop(i), oy),
                        new PointF(ox + DivTop(i + 1), oy),
                        new PointF(ox + DivBottom(i + 1), oy + SH),
                        new PointF(ox + DivBottom(i), oy + SH)
                    };
                    using (var p = new GraphicsPath())
                    {
                        p.AddPolygon(section);
                        using (var b = new SolidBrush(ColorSections[i])) g.FillPath(b, p);
                    }
                }
            }
            else
            {
                using (var p = new GraphicsPath()) { p.AddPolygon(leftDark); using (var b = new SolidBrush(Color.FromArgb(64, 64, 64))) g.FillPath(b, p); }
                using (var p = new GraphicsPath()) { p.AddPolygon(rightDark); using (var b = new SolidBrush(Color.FromArgb(64, 64, 64))) g.FillPath(b, p); }
            }

            // 7 parallel dividers; every printed original cell is exactly 25 mm wide.
            using (var pen = new Pen(Color.FromArgb(102, 102, 102), 0.15f))
                for (int i = 1; i < NCELL; i++)
                {
                    float xTop = ox + DivTop(i);
                    float xBot = ox + DivBottom(i);
                    g.DrawLine(pen, xTop, oy, xBot, oy + SH);
                }
            // outline (cutting line)
            using (var p = new GraphicsPath()) { p.AddPolygon(body); using (var pen = new Pen(Color.Black, 0.25f)) g.DrawPath(pen, p); }

            // labels, upright, centered in the visible middle band (y 4..14)
            for (int i = 0; i < NCELL; i++)
            {
                string text = string.IsNullOrEmpty(labels[i]) ? " " : labels[i];
                bool dark = (i < 2 || i >= NCELL - 2);
                float cxc = Bevel / 2f + (i + 0.5f) * Cell;
                float cw = Cell - 2.5f;
                const float textH = 9f;
                var rect = new RectangleF(ox + cxc - cw / 2f, oy + (SH - textH) / 2f, cw, textH);
                Color ink = colorVariant ? ColorSectionText[i] : (dark ? Color.White : Color.Black);
                DrawCellText(g, text, rect, ink, ink == Color.White);
            }
        }

        static void DrawCellText(Graphics g, string text, RectangleF rect, Color color, bool bold)
        {
            float fs = TextPt;
            while (true)
            {
                using (var f = new Font(LabelFont, fs, bold ? FontStyle.Bold : FontStyle.Regular))
                    if (g.MeasureString(text, f).Width <= rect.Width || fs <= MinTextPt) break;
                fs -= 0.25f;
            }
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var f = new Font(LabelFont, fs, bold ? FontStyle.Bold : FontStyle.Regular))
            using (var b = new SolidBrush(color))
                g.DrawString(text, f, b, rect, sf);
        }

        // ================= installation guide (right of strip) =================
        static void DrawOriginalSheet(Graphics g, float x, float y, float maxW, float maxH)
        {
            var img = PrintRes.InstructionImage();
            if (img == null) return;
            float s = Math.Min(maxW / img.Width, maxH / img.Height);
            float w = img.Width * s, h = img.Height * s;
            g.DrawImage(img, new RectangleF(x + (maxW - w) / 2f, y + (maxH - h) / 2f, w, h));
        }

        // ================= 100 mm calibration ruler =================
        static void DrawRuler(Graphics g, float x0, float y)
        {
            float len = 100f / PrintHeightScale;
            using (var b = new SolidBrush(Color.FromArgb(70, 90, 130)))
                Centered(g, "校准检查：下方刻度总长应为 100 mm（用直尺量）", 7.5f, true, y - 5f, b);
            using (var pen = new Pen(Color.FromArgb(60, 60, 60), 0.25f))
            {
                g.DrawLine(pen, x0, y, x0 + len, y);
                for (int mm = 0; mm <= 100; mm += 5)
                {
                    float h = mm % 10 == 0 ? 3f : 1.6f;
                    g.DrawLine(pen, x0 + mm / PrintHeightScale, y, x0 + mm / PrintHeightScale, y + h);
                }
            }
            using (var f = new Font(LabelFont, 5.5f))
            using (var b = new SolidBrush(Color.FromArgb(90, 90, 90)))
            {
                g.DrawString("0", f, b, x0 - 1f, y + 3.5f);
                var sz = g.MeasureString("100", f);
                g.DrawString("100", f, b, x0 + len - sz.Width + 1f, y + 3.5f);
            }
            using (var b = new SolidBrush(Color.FromArgb(150, 40, 40)))
                Centered(g, "若实测不符 → 打印设置选「实际大小 / 100%」，不要选「适应页面 / 缩放以适合」", 7f, false, y + 9f, b);
        }

        // ================= helpers =================
        static void Centered(Graphics g, string text, float pt, bool bold, float y)
        {
            using (var f = new Font(LabelFont, pt, bold ? FontStyle.Bold : FontStyle.Regular))
            {
                var sz = g.MeasureString(text, f);
                g.DrawString(text, f, Brushes.Black, new PointF((PageW - sz.Width) / 2f, y));
            }
        }
        static void Centered(Graphics g, string text, float pt, bool bold, float y, Brush brush)
        {
            using (var f = new Font(LabelFont, pt, bold ? FontStyle.Bold : FontStyle.Regular))
            {
                var sz = g.MeasureString(text, f);
                g.DrawString(text, f, brush, new PointF((PageW - sz.Width) / 2f, y));
            }
        }
    }

    static class PrintHard
    {
        [DllImport("gdi32.dll")]
        static extern int GetDeviceCaps(IntPtr hdc, int index);

        public static void MoveToPaperOrigin(Graphics g)
        {
            try
            {
                IntPtr hdc = g.GetHdc();
                int ox, oy, dpi;
                try
                {
                    ox = GetDeviceCaps(hdc, 112);   // PHYSICALOFFSETX
                    oy = GetDeviceCaps(hdc, 113);   // PHYSICALOFFSETY
                    dpi = GetDeviceCaps(hdc, 88);   // LOGPIXELX
                }
                finally { g.ReleaseHdc(hdc); }
                if (dpi <= 0 || (ox == 0 && oy == 0)) return;
                float dx = ox * 25.4f / dpi, dy = oy * 25.4f / dpi;
                if (Math.Abs(dx) > 20f || Math.Abs(dy) > 20f) return;
                g.PageUnit = GraphicsUnit.Millimeter;
                g.TranslateTransform(-dx, -dy);
            }
            catch { }
        }
    }
}
