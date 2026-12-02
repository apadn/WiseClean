using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WiseClean.UI
{
    /// <summary>统一样式的弹窗。</summary>
    internal sealed class SimpleDialog : Form
    {
        private readonly string _title;
        private readonly string _message;
        private readonly string _detail;
        private readonly string _okText;
        private readonly string _cancelText;
        private readonly bool _danger;
        public bool Result;

        private Rectangle _okRect;
        private Rectangle _cancelRect;
        private bool _okHover, _cancelHover, _okDown;

        public SimpleDialog(string title, string message, string detail, string okText, string cancelText, bool danger)
        {
            _title = title; _message = message; _detail = detail;
            _okText = okText; _cancelText = cancelText; _danger = danger;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Theme.Bg;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Theme.FontBase;

            int width = Theme.Sx(460);
            Size msgSize = System.Windows.Forms.TextRenderer.MeasureText(message, Theme.FontBase,
                new Size(width - Theme.Sx(64), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int detailH = 0;
            if (!string.IsNullOrEmpty(detail))
            {
                Size ds = System.Windows.Forms.TextRenderer.MeasureText(detail, Theme.FontSmall,
                    new Size(width - Theme.Sx(64), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                detailH = ds.Height + 8;
            }
            int height = Theme.Sx(88) + Math.Max(Theme.Sx(28), msgSize.Height) + detailH + Theme.Sx(70);
            ClientSize = new Size(width, height);

            Result = false;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                using (GraphicsPath p = Theme.Round(new Rectangle(0, 0, Width, Height), 14))
                    Region = new Region(p);
            }
            catch { }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            if (keyData == Keys.Enter && string.IsNullOrEmpty(_cancelText)) { Result = true; Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush b = new SolidBrush(Theme.Bg))
                g.FillRectangle(b, ClientRectangle);

            Color accent = _danger ? Theme.Danger : Theme.Accent;
            using (SolidBrush b = new SolidBrush(Theme.Alpha(accent, 26)))
                g.FillRectangle(b, new Rectangle(0, 0, Width, Theme.Sx(3)));

            TextRenderer.DrawText(g, _title, Theme.FontH2, Theme.Text,
                new Rectangle(Theme.Sx(28), Theme.Sx(26), Width - Theme.Sx(56), Theme.Sx(30)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            int y = Theme.Sx(66);
            Size msgSize = System.Windows.Forms.TextRenderer.MeasureText(_message, Theme.FontBase,
                new Size(Width - Theme.Sx(56), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, _message, Theme.FontBase, Theme.Blend(Theme.Text, Theme.TextDim, 0.25),
                new Rectangle(Theme.Sx(28), y, Width - Theme.Sx(56), msgSize.Height),
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            y += msgSize.Height + Theme.Sx(6);

            if (!string.IsNullOrEmpty(_detail))
            {
                Size ds = System.Windows.Forms.TextRenderer.MeasureText(_detail, Theme.FontSmall,
                    new Size(Width - Theme.Sx(56), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, _detail, Theme.FontSmall, Theme.TextFaint,
                    new Rectangle(Theme.Sx(28), y, Width - Theme.Sx(56), ds.Height),
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }

            int bh = Theme.Sx(38), bw = Theme.Sx(104);
            int by = Height - Theme.Sx(58);
            int bx = Width - Theme.Sx(28) - bw;
            _okRect = new Rectangle(bx, by, bw, bh);
            Color okBg = _danger ? Theme.Danger : Theme.Accent;
            if (_okDown) okBg = Theme.Blend(okBg, Color.Black, 0.15);
            else if (_okHover) okBg = Theme.Blend(okBg, Color.White, 0.1);
            Theme.FillRound(g, _okRect, Theme.Sx(8), okBg);
            TextRenderer.DrawText(g, _okText, Theme.FontBold, Color.FromArgb(8, 20, 14), _okRect,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            if (!string.IsNullOrEmpty(_cancelText))
            {
                bx -= bw + Theme.Sx(10);
                _cancelRect = new Rectangle(bx, by, bw, bh);
                if (_cancelHover) Theme.FillRound(g, _cancelRect, Theme.Sx(8), Theme.CardHover);
                else Theme.StrokeRound(g, _cancelRect, Theme.Sx(8), Theme.Line, 1f);
                TextRenderer.DrawText(g, _cancelText, Theme.FontBase, Theme.Text, _cancelRect,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            else _cancelRect = Rectangle.Empty;

            using (Pen p = new Pen(Theme.Line, 1))
                g.DrawLine(p, 0, Height - 1, Width, Height - 1);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool oh = _okRect.Contains(e.X, e.Y);
            bool ch = _cancelRect.Contains(e.X, e.Y);
            if (oh != _okHover || ch != _cancelHover) { _okHover = oh; _cancelHover = ch; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (_okRect.Contains(e.X, e.Y)) { _okDown = true; Invalidate(); }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _okDown = false;
            if (_okRect.Contains(e.X, e.Y)) { Result = true; Close(); return; }
            if (!_cancelRect.IsEmpty && _cancelRect.Contains(e.X, e.Y)) { Result = false; Close(); return; }
            Invalidate();
            base.OnMouseUp(e);
        }
    }

    internal static class Dlg
    {
        public static void Info(IWin32Window owner, string title, string message, string detail)
        {
            using (SimpleDialog d = new SimpleDialog(title, message, detail, "知道了", null, false))
                d.ShowDialog(owner);
        }

        public static void Error(IWin32Window owner, string title, string message, string detail)
        {
            using (SimpleDialog d = new SimpleDialog(title, message, detail, "关闭", null, true))
                d.ShowDialog(owner);
        }

        public static bool Confirm(IWin32Window owner, string title, string message, string detail, string okText, bool danger)
        {
            using (SimpleDialog d = new SimpleDialog(title, message, detail, okText, "取消", danger))
            {
                d.ShowDialog(owner);
                return d.Result;
            }
        }
    }
}
