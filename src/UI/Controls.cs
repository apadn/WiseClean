using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WiseClean.UI
{
    internal enum BtnVariant { Primary, Ghost, Danger, Subtle, Link }

    /// <summary>扁平圆角按钮。</summary>
    internal sealed class FlatButton : Control
    {
        public BtnVariant Variant = BtnVariant.Primary;
        public string Glyph = string.Empty;
        public int Radius = 8;
        public int GlyphGap = 7;
        private bool _hover;
        private bool _down;

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Bg;
            ForeColor = Color.White;
            Font = Theme.FontBold;
            Cursor = Cursors.Hand;
            Height = Theme.Sx(38);
            Width = Theme.Sx(120);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        private Color BgColor(bool hover, bool down)
        {
            if (!Enabled) return Theme.Blend(Theme.Card, Theme.Bg, 0.35);
            switch (Variant)
            {
                case BtnVariant.Primary:
                    return down ? Theme.Blend(Theme.Accent, Color.Black, 0.18) : (hover ? Theme.AccentHover : Theme.Accent);
                case BtnVariant.Danger:
                    return down ? Theme.Blend(Theme.Danger, Color.Black, 0.18) : (hover ? Theme.Blend(Theme.Danger, Color.White, 0.1) : Theme.Danger);
                case BtnVariant.Ghost:
                    return down ? Theme.CardActive : (hover ? Theme.CardHover : Color.Transparent);
                case BtnVariant.Subtle:
                    return down ? Theme.Blend(Theme.CardHover, Color.White, 0.06) : (hover ? Theme.CardHover : Theme.CardActive);
                default:
                    return Color.Transparent;
            }
        }

        private Color TextColor(bool hover)
        {
            if (!Enabled) return Theme.TextFaint;
            switch (Variant)
            {
                case BtnVariant.Primary:
                case BtnVariant.Danger:
                    return Color.FromArgb(9, 22, 15);
                case BtnVariant.Link:
                    return hover ? Theme.AccentHover : Theme.Accent;
                default:
                    return Theme.Text;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            bool hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width, Height);
            int rad = (int)Math.Min(Radius * Theme.S, Math.Min(r.Width, r.Height) / 2.0);
            Color bg = BgColor(hover, _down);
            if (bg != Color.Transparent) Theme.FillRound(g, r, rad, bg);
            else if (Variant == BtnVariant.Ghost)
                Theme.StrokeRound(g, r, rad, hover ? Theme.Line : Theme.LineSoft, 1f);

            string t = Text ?? string.Empty;
            Color fc = TextColor(hover);
            if (!string.IsNullOrEmpty(Glyph))
            {
                Size ts = TextRenderer.MeasureText(t, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix);
                Size gs = TextRenderer.MeasureText(Glyph, Theme.FontIcon, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix);
                int total = gs.Width + (t.Length > 0 ? GlyphGap : 0) + ts.Width;
                int x = (Width - total) / 2;
                TextRenderer.DrawText(g, Glyph, Theme.FontIcon, new Rectangle(x, 0, gs.Width + 4, Height), fc,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                if (t.Length > 0)
                    TextRenderer.DrawText(g, t, Font, new Rectangle(x + gs.Width + GlyphGap, 0, Width - x - gs.Width, Height), fc,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            else
            {
                TextRenderer.DrawText(g, t, Font, r, fc,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    /// <summary>纯图标按钮。</summary>
    internal sealed class IconButton : Control
    {
        public string Glyph = "\uE711";
        public int Radius = 8;
        public bool DangerHover;
        private bool _hover;

        public IconButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            Font = Theme.FontIcon;
            Cursor = Cursors.Hand;
            Size = new Size(Theme.Sx(34), Theme.Sx(34));
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            bool hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
            int rad2 = (int)Math.Min(Radius * Theme.S, Math.Min(Width, Height) / 2.0);
            using (SolidBrush bg = new SolidBrush(BackColor))
                g.FillRectangle(bg, ClientRectangle);
            if (hover)
                Theme.FillRound(g, new Rectangle(0, 0, Width, Height), rad2,
                    DangerHover ? Theme.DangerDim : Theme.CardHover);
            Theme.DrawIcon(g, Glyph, Theme.FontIcon, hover ? (DangerHover ? Theme.Danger : Theme.Text) : Theme.TextDim,
                new Rectangle(0, 0, Width, Height));
        }
    }

    /// <summary>左侧导航项。</summary>
    internal sealed class NavButton : Control
    {
        public string Glyph = string.Empty;
        public string Label = string.Empty;
        private bool _active;
        private bool _hover;

        public bool Active
        {
            get { return _active; }
            set { if (_active == value) return; _active = value; Invalidate(); }
        }

        public NavButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            Height = Theme.Sx(44);
            Width = Theme.Sx(196);
            Cursor = Cursors.Hand;
            BackColor = Theme.Sidebar;
            Font = Theme.FontBase;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(Theme.Sx(8), Theme.Sx(3), Width - Theme.Sx(16), Height - Theme.Sx(6));
            bool hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
            using (SolidBrush bg = new SolidBrush(BackColor))
                g.FillRectangle(bg, ClientRectangle);
            int r9 = (int)Math.Min(9 * Theme.S, Math.Min(r.Width, r.Height) / 2.0);
            if (Active) Theme.FillRound(g, r, r9, Theme.CardActive);
            else if (hover) Theme.FillRound(g, r, r9, Theme.CardHover);

            Color fc = Active ? Theme.Text : (hover ? Theme.Text : Theme.TextDim);
            Color ic = Active ? Theme.Accent : Theme.TextFaint;
            Theme.DrawIcon(g, Glyph, Theme.FontIcon, ic, new Rectangle(Theme.Sx(20), r.Y, Theme.Sx(26), r.Height));
            TextRenderer.DrawText(g, Label, Active ? Theme.FontBold : Theme.FontBase,
                new Rectangle(Theme.Sx(52), r.Y, Width - Theme.Sx(60), r.Height), fc,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            if (Active)
            {
                using (SolidBrush b = new SolidBrush(Theme.Accent))
                    g.FillRectangle(b, new Rectangle(0, r.Y + Theme.Sx(12), Theme.Sx(3), r.Height - Theme.Sx(24)));
            }
        }
    }

    /// <summary>开关。</summary>
    internal sealed class Toggle : Control
    {
        private bool _checked;
        private double _pos;
        private readonly Timer _timer;

        public event EventHandler CheckedChanged;

        public Toggle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(Theme.Sx(44), Theme.Sx(24));
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            _timer = new Timer();
            _timer.Interval = 16;
            _timer.Tick += delegate
            {
                double target = _checked ? 1 : 0;
                _pos += (target - _pos) * 0.35;
                if (Math.Abs(target - _pos) < 0.02) { _pos = target; _timer.Stop(); }
                Invalidate();
            };
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                _timer.Start();
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color c = Theme.Blend(Color.FromArgb(52, 58, 70), Theme.Accent, _pos);
            Theme.FillRound(g, new Rectangle(0, Theme.Sx(2), Width, Height - Theme.Sx(4)), (Height - Theme.Sx(4)) / 2, c);
            int d = Height - Theme.Sx(8);
            int x = (int)(2 + _pos * (Width - d - 4));
            using (SolidBrush b = new SolidBrush(Color.White))
                g.FillEllipse(b, new Rectangle(x, Theme.Sx(4), d, d));
        }
    }

    /// <summary>平滑进度条。</summary>
    internal sealed class SmoothBar : Control
    {
        private double _disp;
        private double _target;
        private readonly Timer _timer;

        public Color BarColor = Theme.Accent;
        public Color TrackColor = Color.FromArgb(32, 37, 45);
        public int Radius = 5;
        public bool Indeterminate;

        public SmoothBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            Height = Theme.Sx(8);
            BackColor = Color.Transparent;
            _timer = new Timer();
            _timer.Interval = 16;
            _timer.Tick += delegate
            {
                _disp += (_target - _disp) * 0.25;
                if (Math.Abs(_target - _disp) < 0.005) { _disp = _target; _timer.Stop(); }
                Invalidate();
            };
        }

        public double Value
        {
            get { return _target; }
            set
            {
                _target = Math.Max(0, Math.Min(1, value));
                if (!_timer.Enabled) _timer.Start();
            }
        }

        public void SetImmediate(double v)
        {
            _target = Math.Max(0, Math.Min(1, v));
            _disp = _target;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, (Height - Theme.Sx(8)) / 2, Width, Theme.Sx(8));
            Theme.FillRound(g, r, Radius < r.Height / 2 ? Radius : r.Height / 2, TrackColor);
            int w = (int)(r.Width * _disp);
            if (w > 0)
            {
                if (w < Theme.Sx(8)) w = Theme.Sx(8);
                Rectangle fr = new Rectangle(r.X, r.Y, w, r.Height);
                using (LinearGradientBrush lb = new LinearGradientBrush(fr,
                    Theme.Blend(BarColor, Color.White, 0.15), BarColor, LinearGradientMode.Horizontal))
                {
                    using (GraphicsPath p = Theme.Round(fr, r.Height / 2))
                        g.FillPath(lb, p);
                }
            }
        }
    }

    internal sealed class RingSeg
    {
        public string Label;
        public long Value;
        public Color Color;
    }

    /// <summary>环形图。</summary>
    internal sealed class RingChart : Control
    {
        public readonly List<RingSeg> Segs = new List<RingSeg>();
        public string Center = string.Empty;
        public string CenterSub = string.Empty;
        public int Thickness = 18;

        public RingChart()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(Theme.Sx(200), Theme.Sx(200));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int size = Math.Min(Width, Height) - Theme.Sx(8);
            Rectangle r = new Rectangle((Width - size) / 2, (Height - size) / 2, size, size);

            using (Pen track = new Pen(Color.FromArgb(24, 28, 34), Theme.Sx(18)))
            {
                track.StartCap = LineCap.Round;
                track.EndCap = LineCap.Round;
                g.DrawEllipse(track, r);
            }

            long total = 0;
            foreach (RingSeg s in Segs) total += s.Value;
            if (total <= 0) total = 1;

            Rectangle rr = new Rectangle(r.X + Theme.Sx(18) / 2, r.Y + Theme.Sx(18) / 2,
                r.Width - Theme.Sx(18), r.Height - Theme.Sx(18));
            float start = -90f;
            foreach (RingSeg s in Segs)
            {
                if (s.Value <= 0) continue;
                float sweep = (float)(360.0 * s.Value / total);
                if (sweep > 359.5f) sweep = 359.5f;
                using (Pen p = new Pen(s.Color, Theme.Sx(18)))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    g.DrawArc(p, rr, start, sweep - 1.2f);
                }
                start += sweep;
            }

            if (!string.IsNullOrEmpty(Center))
            {
                Rectangle c1 = new Rectangle(0, Height / 2 - Theme.Sx(30), Width, Theme.Sx(36));
                TextRenderer.DrawText(g, Center, Theme.FontRing, Theme.Text, c1,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom | TextFormatFlags.NoPrefix);
                if (!string.IsNullOrEmpty(CenterSub))
                {
                    Rectangle c2 = new Rectangle(0, Height / 2 + Theme.Sx(6), Width, Theme.Sx(22));
                    TextRenderer.DrawText(g, CenterSub, Theme.FontRingSub, Theme.TextDim, c2,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
                }
            }
        }
    }

    /// <summary>圆角卡片容器。</summary>
    internal sealed class Card : Panel
    {
        public int Radius = 12;
        public Color Fill = Theme.Card;
        public Color BorderColor = Theme.LineSoft;
        public bool DrawBorder = true;
        public Color AccentTop;

        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Theme.Bg;
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width, Height);
            Theme.FillRound(g, r, (int)Math.Min(Radius * Theme.S, Math.Min(r.Width, r.Height) / 2.0), Fill);
            if (DrawBorder) Theme.StrokeRound(g, r, (int)Math.Min(Radius * Theme.S, Math.Min(r.Width, r.Height) / 2.0), BorderColor, 1f);
            base.OnPaint(e);
        }
    }

    /// <summary>分隔线。</summary>
    internal sealed class Divider : Control
    {
        public Divider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Height = 1;
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Theme.LineSoft))
                e.Graphics.FillRectangle(b, new Rectangle(0, 0, Width, 1));
        }
    }

    /// <summary>支持自绘的虚拟滚动列表。</summary>
    internal sealed class SimpleVList : Control
    {
        private IList _items = new ArrayList();
        private int[] _offsets = new int[1];
        private int _scroll;
        private int _hover = -1;
        private bool _dragging;
        private int _dragStartY;
        private int _dragStartScroll;

        public Func<int, int> MeasureRow;
        public Action<Graphics, int, Rectangle> PaintRow;
        public Action<int, MouseEventArgs> RowClick;
        public Action<int, MouseEventArgs> RowMouseMove;
        public int RowGap = 0;

        public SimpleVList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Bg;
            DoubleBuffered = true;
        }

        public void SetItems(IList items)
        {
            _items = items ?? new ArrayList();
            Rebuild();
        }

        public void Rebuild()
        {
            int n = _items.Count;
            _offsets = new int[n + 1];
            int y = 0;
            for (int i = 0; i < n; i++)
            {
                _offsets[i] = y;
                int h = MeasureRow != null ? MeasureRow(i) : 40;
                y += h + RowGap;
            }
            _offsets[n] = y;
            ClampScroll();
            Invalidate();
        }

        public int ScrollOffset { get { return _scroll; } }

        private int ContentHeight { get { return _offsets[_offsets.Length - 1]; } }

        private void ClampScroll()
        {
            int max = Math.Max(0, ContentHeight - Height);
            if (_scroll > max) _scroll = max;
            if (_scroll < 0) _scroll = 0;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ClampScroll();
        }

        private int IndexAt(int y)
        {
            int n = _items.Count;
            if (n == 0) return -1;
            int ay = y + _scroll;
            for (int i = 0; i < n; i++)
            {
                int top = _offsets[i];
                int h = _offsets[i + 1] - _offsets[i] - RowGap;
                if (ay >= top && ay < top + h) return i;
            }
            return -1;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (ContentHeight > Height)
            {
                _scroll -= e.Delta / 120 * 64;
                ClampScroll();
                Invalidate();
            }
            base.OnMouseWheel(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = IndexAt(e.Y);
            if (idx != _hover)
            {
                _hover = idx;
                Invalidate();
            }
            if (RowMouseMove != null && idx >= 0) RowMouseMove(idx, e);
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int idx = IndexAt(e.Y);
            if (idx >= 0)
            {
                int top = _offsets[idx] - _scroll;
                int h = _offsets[idx + 1] - _offsets[idx] - RowGap;
                MouseEventArgs rel = new MouseEventArgs(e.Button, e.Clicks, e.X, e.Y - top, e.Delta);
                if (RowClick != null) RowClick(idx, rel);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bg = new SolidBrush(BackColor))
                g.FillRectangle(bg, ClientRectangle);

            int n = _items.Count;
            for (int i = 0; i < n; i++)
            {
                int top = _offsets[i] - _scroll;
                int h = _offsets[i + 1] - _offsets[i] - RowGap;
                if (top + h < 0) continue;
                if (top > Height) break;
                if (PaintRow != null)
                {
                    GraphicsState st = g.Save();
                    g.SetClip(new Rectangle(0, 0, Width - (ContentHeight > Height ? 8 : 0), Height));
                    PaintRow(g, i, new Rectangle(0, top, Width, h));
                    g.Restore(st);
                }
            }

            // 滚动条
            if (ContentHeight > Height && Height > 0)
            {
                int trackH = Height;
                int thumbH = Math.Max(Theme.Sx(28), (int)((double)trackH * trackH / ContentHeight));
                int maxScroll = Math.Max(1, ContentHeight - Height);
                int thumbY = (int)((double)_scroll / maxScroll * (trackH - thumbH));
                Theme.FillRound(g, new Rectangle(Width - Theme.Sx(7), thumbY, Theme.Sx(5), thumbH), Theme.Sx(3), Color.FromArgb(58, 64, 76));
            }
        }
    }

    /// <summary>带说明文字的小标签。</summary>
    internal sealed class Muted : Label
    {
        public Muted()
        {
            AutoSize = false;
            ForeColor = Theme.TextDim;
            Font = Theme.FontSmall;
            BackColor = Color.Transparent;
            TextAlign = ContentAlignment.MiddleLeft;
        }
    }

    /// <summary>深色下拉选择框。</summary>
    internal sealed class SelectBox : Control
    {
        public readonly List<string> Items = new List<string>();
        private int _index;
        public event EventHandler SelectedIndexChanged;

        public SelectBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
            Font = Theme.FontBase;
            Cursor = Cursors.Hand;
            Height = Theme.Sx(30);
            Width = Theme.Sx(110);
        }

        public int SelectedIndex
        {
            get { return _index; }
            set
            {
                if (_index == value) return;
                _index = value;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public string SelectedText
        {
            get { return (_index >= 0 && _index < Items.Count) ? Items[_index] : string.Empty; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
            using (SolidBrush bg = new SolidBrush(BackColor))
                g.FillRectangle(bg, ClientRectangle);
            Rectangle r = new Rectangle(0, 0, Width, Height);
            int rad3 = (int)Math.Min(Theme.Sx(8), Math.Min(r.Width, r.Height) / 2.0);
            Theme.FillRound(g, r, rad3, hover ? Theme.CardHover : Theme.CardActive);
            Theme.StrokeRound(g, r, rad3, Theme.LineSoft, 1f);
            TextRenderer.DrawText(g, SelectedText, Font, Theme.Text,
                new Rectangle(Theme.Sx(12), 0, Width - Theme.Sx(34), Height),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            Theme.DrawIcon(g, "\uE70D", Theme.FontIconSm, Theme.TextFaint,
                new Rectangle(Width - Theme.Sx(26), 0, Theme.Sx(20), Height));
        }

        protected override void OnClick(EventArgs e)
        {
            ShowMenu();
            base.OnClick(e);
        }

        private void ShowMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Renderer = new DarkMenuRenderer();
            m.BackColor = Theme.Card;
            m.ForeColor = Theme.Text;
            m.Font = Font;
            m.ShowImageMargin = false;
            m.Padding = new Padding(Theme.Sx(4), Theme.Sx(6), Theme.Sx(4), Theme.Sx(6));
            for (int i = 0; i < Items.Count; i++)
            {
                int idx = i;
                ToolStripMenuItem mi = new ToolStripMenuItem(Items[i]);
                mi.BackColor = Theme.Card;
                mi.ForeColor = (i == _index) ? Theme.Accent : Theme.Text;
                mi.Padding = new Padding(Theme.Sx(8), Theme.Sx(3), Theme.Sx(20), Theme.Sx(3));
                mi.Click += delegate { SelectedIndex = idx; };
                m.Items.Add(mi);
            }
            m.Show(this, new Point(0, Height + 4));
        }
    }

    internal sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
        public override Color MenuBorder { get { return Theme.Line; } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return Theme.CardHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.CardHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.CardHover; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
        public override Color SeparatorDark { get { return Theme.LineSoft; } }
        public override Color SeparatorLight { get { return Theme.LineSoft; } }
    }

    internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColorTable()) { RoundedEdges = false; }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected) return;
            Rectangle r = new Rectangle(Theme.Sx(3), Theme.Sx(1), e.Item.Width - Theme.Sx(6), e.Item.Height - Theme.Sx(2));
            Theme.FillRound(e.Graphics, r, Theme.Sx(6), Theme.CardHover);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Selected ? Theme.Text : Theme.Blend(Theme.Text, Theme.TextDim, 0.35);
            base.OnRenderItemText(e);
        }
    }

    /// <summary>自定义滚动容器：内容放在 Content 面板中，滚动条自绘为深色。</summary>
    internal sealed class ScrollView : Panel
    {
        public readonly Panel Content;
        private int _offset;
        private bool _dragging;
        private int _dragY;
        private int _dragOffset;

        public ScrollView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Content = new Panel();
            Content.BackColor = Theme.Bg;
            Content.Location = new Point(0, 0);
            Controls.Add(Content);
        }

        private void HandleWheel(object s, MouseEventArgs e)
        {
            ScrollBy(-e.Delta / 120 * 84);
        }

        public void HookWheel(Control c)
        {
            c.MouseWheel += HandleWheel;
            foreach (Control child in c.Controls) HookWheel(child);
        }

        public void ScrollBy(int dy)
        {
            int max = Math.Max(0, Content.Height - Height);
            _offset += dy;
            if (_offset < 0) _offset = 0;
            if (_offset > max) _offset = max;
            Content.Top = -_offset;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Content.Width = ClientSize.Width;
            int max = Math.Max(0, Content.Height - Height);
            if (_offset > max) _offset = max;
            Content.Top = -_offset;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            ScrollBy(-e.Delta / 120 * 84);
            base.OnMouseWheel(e);
        }

        private int ThumbHeight()
        {
            if (Content.Height <= Height) return Height;
            return Math.Max(40, (int)((double)Height * Height / Content.Height));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.X >= Width - 12 && Content.Height > Height)
            {
                _dragging = true;
                _dragY = e.Y;
                _dragOffset = _offset;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging)
            {
                int max = Math.Max(0, Content.Height - Height);
                int track = Math.Max(1, Height - ThumbHeight());
                double ratio = (double)max / track;
                int target = _dragOffset + (int)((e.Y - _dragY) * ratio);
                ScrollBy(target - _offset);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragging = false;
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(BackColor))
                e.Graphics.FillRectangle(b, ClientRectangle);
            int max = Content.Height - Height;
            if (max <= 0) return;
            int th = ThumbHeight();
            int ty = (int)((double)_offset / max * (Height - th));
            Theme.FillRound(e.Graphics, new Rectangle(Width - Theme.Sx(9), ty, Theme.Sx(5), th), Theme.Sx(3), Color.FromArgb(62, 70, 84));
        }
    }
}
