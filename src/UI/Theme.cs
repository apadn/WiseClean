using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using WiseClean.Core;

    namespace WiseClean.UI
    {
        /// <summary>
        /// 全局显示缩放。设备 DPI / 96，运行时由主窗口在句柄创建后写入。
        /// 布局尺寸统一用 Sx() 换算；字体保持点数，由 GDI+ 按物理 DPI 自动放大，
        /// 这样在高分屏上文字与控件都不会被挤压或溢出。
        /// </summary>
        internal static class Theme
        {
            public static float S = 1f;

            public static float Sx(double v) { return (float)(v * S); }
            public static int Sx(int v) { return (int)(v * S + 0.5); }

            public static Color Bg = Color.FromArgb(14, 16, 20);
        public static Color BgAlt = Color.FromArgb(18, 21, 26);
        public static Color Sidebar = Color.FromArgb(17, 20, 25);
        public static Color Card = Color.FromArgb(23, 27, 33);
        public static Color CardHover = Color.FromArgb(30, 35, 43);
        public static Color CardActive = Color.FromArgb(34, 40, 49);
        public static Color Line = Color.FromArgb(37, 42, 51);
        public static Color LineSoft = Color.FromArgb(29, 33, 41);
        public static Color Text = Color.FromArgb(235, 238, 243);
        public static Color TextDim = Color.FromArgb(150, 158, 172);
        public static Color TextFaint = Color.FromArgb(103, 111, 125);
        public static Color Accent = Color.FromArgb(38, 208, 124);
        public static Color AccentHover = Color.FromArgb(52, 226, 141);
        public static Color AccentDim = Color.FromArgb(30, 74, 54);
        public static Color Warn = Color.FromArgb(246, 166, 46);
        public static Color Danger = Color.FromArgb(240, 82, 82);
        public static Color DangerDim = Color.FromArgb(74, 34, 36);
        public static Color Info = Color.FromArgb(72, 178, 245);
        public static Color Purple = Color.FromArgb(160, 137, 250);

        public static readonly Font FontBase = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontSmall = new Font("Microsoft YaHei UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontBold = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontTitle = new Font("Microsoft YaHei UI", 19f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontH2 = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontH3 = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontNum = new Font("Segoe UI Semibold", 26f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontNumBig = new Font("Segoe UI Semibold", 42f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontRing = new Font("Segoe UI Semibold", 20f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontRingSub = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontIcon = new Font("Segoe MDL2 Assets", 12f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontIconSm = new Font("Segoe MDL2 Assets", 7f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontIconBig = new Font("Segoe MDL2 Assets", 17f, FontStyle.Regular, GraphicsUnit.Point);

        public static Color FromHex(string hex)
        {
            try
            {
                hex = hex.TrimStart('#');
                if (hex.Length == 6)
                {
                    int r = Convert.ToInt32(hex.Substring(0, 2), 16);
                    int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                    int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                    return Color.FromArgb(r, g, b);
                }
            }
            catch { }
            return Accent;
        }

        public static Color Alpha(Color c, int a)
        {
            return Color.FromArgb(a, c.R, c.G, c.B);
        }

        public static Color CardAlt()
        {
            return Color.FromArgb(28, 33, 40);
        }

        public static Color Blend(Color a, Color b, double t)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            if (radius <= 0) { p.AddRectangle(r); return p; }
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Rectangle r, int radius, Color color)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Round(r, radius))
            using (SolidBrush b = new SolidBrush(color))
                g.FillPath(b, p);
            g.SmoothingMode = old;
        }

        public static void StrokeRound(Graphics g, Rectangle r, int radius, Color color, float width)
        {
            if (r.Width <= 1 || r.Height <= 1) return;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rr = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
            using (GraphicsPath p = Round(rr, radius))
            using (Pen pen = new Pen(color, width))
                g.DrawPath(pen, p);
            g.SmoothingMode = old;
        }

        public static void TextLeft(Graphics g, string text, Font font, Color color, Rectangle rect)
        {
            TextRenderer.DrawText(g, text, font, rect, color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        public static void TextLeftTop(Graphics g, string text, Font font, Color color, Rectangle rect)
        {
            TextRenderer.DrawText(g, text, font, rect, color,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        public static void TextRight(Graphics g, string text, Font font, Color color, Rectangle rect)
        {
            TextRenderer.DrawText(g, text, font, rect, color,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        public static void TextCenter(Graphics g, string text, Font font, Color color, Rectangle rect)
        {
            TextRenderer.DrawText(g, text, font, rect, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        public static void DrawIcon(Graphics g, string glyph, Font font, Color color, Rectangle rect)
        {
            System.Windows.Forms.TextRenderer.DrawText(g, glyph, font, rect, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        public static void DrawStar(Graphics g, Rectangle r, Color color)
        {
            GraphicsPath p = new GraphicsPath();
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            float outer = r.Width * 0.5f;
            float inner = r.Width * 0.145f;
            PointF[] pts = new PointF[8];
            for (int i = 0; i < 8; i++)
            {
                double a = (-90 + i * 45) * Math.PI / 180.0;
                float rr = (i % 2 == 0) ? outer : inner;
                pts[i] = new PointF(cx + (float)Math.Cos(a) * rr, cy + (float)Math.Sin(a) * rr);
            }
            p.AddPolygon(pts);
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(color))
                g.FillPath(b, p);
            g.SmoothingMode = old;
            p.Dispose();
        }

        public static Color RiskColor(RiskLevel r)
        {
            switch (r)
            {
                case RiskLevel.Safe: return Accent;
                case RiskLevel.Low: return Info;
                case RiskLevel.Medium: return Warn;
                default: return Danger;
            }
        }
    }
}
