using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using WiseClean.Core;

namespace WiseClean.UI
{
    internal sealed class OverviewPage : PageBase
    {
        private Card _ringCard, _actionCard, _tipCard;
        private Card _stat1, _stat2, _stat3;
        private RingChart _ring;
        private FlatButton _cleanBtn, _scanBtn;
        private string _tipText = string.Empty;

        public override string PageTitle { get { return "概览"; } }
        public override string PageSub { get { return "一键扫描并释放 C 盘空间，所有操作都在本机完成"; } }

        public OverviewPage(MainForm host) : base(host)
        {
            _ringCard = new Card();
            _ringCard.Fill = Theme.Card;
            Controls.Add(_ringCard);

            _ring = new RingChart();
            _ring.BackColor = Color.Transparent;
            _ring.SetBounds(Theme.Sx(30), Theme.Sx(46), Theme.Sx(180), Theme.Sx(180));
            _ringCard.Controls.Add(_ring);

            _actionCard = new Card();
            Controls.Add(_actionCard);
            _actionCard.Paint += ActionCardPaint;

            _cleanBtn = new FlatButton();
            _cleanBtn.Text = "立即智能清理";
            _cleanBtn.Glyph = "\uE74D";
            _cleanBtn.Variant = BtnVariant.Primary;
            _cleanBtn.Font = Theme.FontH3;
            _cleanBtn.Size = new Size(Theme.Sx(168), Theme.Sx(44));
            _cleanBtn.Click += delegate { Host.StartClean(); };
            _actionCard.Controls.Add(_cleanBtn);

            _scanBtn = new FlatButton();
            _scanBtn.Text = "重新扫描";
            _scanBtn.Glyph = "\uE72C";
            _scanBtn.Variant = BtnVariant.Ghost;
            _scanBtn.Size = new Size(Theme.Sx(132), Theme.Sx(44));
            _scanBtn.Click += delegate { Host.StartScan(false); };
            _actionCard.Controls.Add(_scanBtn);

            _stat1 = MakeStat("可清理分类", "0", "\uE74D", Theme.Accent);
            _stat2 = MakeStat("已发现文件", "0", "\uE8A5", Theme.Info);
            _stat3 = MakeStat("上次清理释放", "—", "\uE81C", Theme.Purple);

            _tipCard = new Card();
            _tipCard.Fill = Theme.Card;
            _tipCard.Paint += TipPaint;
            Controls.Add(_tipCard);

            Host.ReportChanged += delegate { RefreshUI(); };
            Resize += delegate { LayoutAll(); };
        }

        private Card MakeStat(string title, string value, string glyph, Color accent)
        {
            Card c = new Card();
            c.Tag = new object[] { title, value, glyph, accent };
            c.Paint += StatPaint;
            Controls.Add(c);
            return c;
        }

        private void StatPaint(object sender, PaintEventArgs e)
        {
            Card c = (Card)sender;
            object[] tag = (object[])c.Tag;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color accent = (Color)tag[3];

            Rectangle iconBox = new Rectangle(Theme.Sx(20), Theme.Sx(22), Theme.Sx(40), Theme.Sx(40));
            Theme.FillRound(g, iconBox, Theme.Sx(11), Theme.Alpha(accent, 30));
            Theme.DrawIcon(g, (string)tag[2], Theme.FontIconBig, accent, iconBox);

            TextRenderer.DrawText(g, (string)tag[0], Theme.FontSmall, Theme.TextDim,
                new Rectangle(Theme.Sx(74), Theme.Sx(22), c.Width - Theme.Sx(90), Theme.Sx(20)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, (string)tag[1], new Font("Segoe UI Semibold", 17f), Theme.Text,
                new Rectangle(Theme.Sx(72), Theme.Sx(42), c.Width - Theme.Sx(90), Theme.Sx(34)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private void SetStat(Card c, string value)
        {
            object[] tag = (object[])c.Tag;
            if ((string)tag[1] == value) return;
            tag[1] = value;
            c.Invalidate();
        }

        private void ActionCardPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Card c = (Card)sender;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            TextRenderer.DrawText(g, "预计可释放", Theme.FontBase, Theme.TextDim,
                new Rectangle(Theme.Sx(30), Theme.Sx(26), Theme.Sx(240), Theme.Sx(22)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            ScanReport rep = Host.Report;
            long reclaim = rep != null ? rep.SelectedSize() : 0;
            long total = rep != null ? rep.TotalSize : 0;

            using (Font f = new Font("Segoe UI Semibold", 40f))
                TextRenderer.DrawText(g, Util.Size(reclaim), f, Theme.Text,
                    new Rectangle(Theme.Sx(26), Theme.Sx(48), c.Width - Theme.Sx(60), Theme.Sx(64)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            string sub;
            if (rep == null) sub = "正在准备扫描…";
            else if (total <= 0) sub = "暂无缓存垃圾，C 盘状态良好";
            else sub = "共发现 " + rep.TotalFiles + " 个文件，合计 " + Util.Size(total);
            TextRenderer.DrawText(g, sub, Theme.FontSmall, Theme.TextFaint,
                new Rectangle(Theme.Sx(30), Theme.Sx(112), c.Width - Theme.Sx(60), Theme.Sx(20)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            // 分类占比条
            int y = Theme.Sx(142);
            int barW = c.Width - Theme.Sx(60);
            if (rep != null && rep.Categories.Count > 0 && total > 0)
            {
                List<CategoryResult> sorted = new List<CategoryResult>(rep.Categories);
                sorted.Sort(delegate(CategoryResult a, CategoryResult b) { return b.TotalSize.CompareTo(a.TotalSize); });
                int shown = 0;
                foreach (CategoryResult r in sorted)
                {
                    if (r.TotalSize <= 0) continue;
                    if (shown >= 3) break;
                    double pct = (double)r.TotalSize / total;

                    TextRenderer.DrawText(g, r.Def.Name, Theme.FontSmall, Theme.TextDim,
                        new Rectangle(Theme.Sx(30), y - Theme.Sx(2), Theme.Sx(160), Theme.Sx(18)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, Util.Size(r.TotalSize), Theme.FontSmall, Theme.TextFaint,
                        new Rectangle(Theme.Sx(30), y - Theme.Sx(2), barW, Theme.Sx(18)), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                    Rectangle track = new Rectangle(Theme.Sx(30), y + Theme.Sx(16), barW, Theme.Sx(5));
                    Theme.FillRound(g, track, Theme.Sx(3), Color.FromArgb(32, 37, 45));
                    int w = (int)(barW * pct);
                    if (w < Theme.Sx(4)) w = Theme.Sx(4);
                    Theme.FillRound(g, new Rectangle(track.X, track.Y, w, Theme.Sx(5)), Theme.Sx(3), Theme.FromHex(r.Def.Accent));

                    y += Theme.Sx(31);
                    shown++;
                }
            }
        }

        private void TipPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Card c = (Card)sender;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            TextRenderer.DrawText(g, "安全提示", Theme.FontH3, Theme.Text,
                new Rectangle(Theme.Sx(24), Theme.Sx(18), c.Width - Theme.Sx(40), Theme.Sx(24)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            int y = Theme.Sx(54);
            string[] lines = _tipText.Split('\n');
            foreach (string raw in lines)
            {
                if (raw.Length == 0) continue;
                bool warn = raw.StartsWith("!");
                string text = warn ? raw.Substring(1) : raw;
                Color dot = warn ? Theme.Warn : Theme.Accent;
                using (SolidBrush b = new SolidBrush(dot))
                    g.FillEllipse(b, new Rectangle(Theme.Sx(26), y + Theme.Sx(8), Theme.Sx(6), Theme.Sx(6)));
                TextRenderer.DrawText(g, text, Theme.FontSmall, Theme.Blend(Theme.Text, Theme.TextDim, 0.3),
                    new Rectangle(Theme.Sx(40), y, c.Width - Theme.Sx(64), Theme.Sx(22)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                y += Theme.Sx(26);
            }
        }

        public override void OnPageShown()
        {
            RefreshUI();
        }

        public override void OnReportUpdated()
        {
            RefreshUI();
        }

        private void RefreshUI()
        {
            ScanReport rep = Host.Report;
            long reclaim = rep != null ? rep.SelectedSize() : 0;

            long total = 0, free = 0;
            try
            {
                DriveInfo d = new DriveInfo("C");
                total = d.TotalSize;
                free = d.AvailableFreeSpace;
            }
            catch { }
            long used = total - free;

            _ring.Segs.Clear();
            long sysUsed = used - Math.Min(reclaim, used);
            if (sysUsed > 0)
            {
                RingSeg s1 = new RingSeg();
                s1.Value = sysUsed;
                s1.Color = Color.FromArgb(72, 81, 98);
                _ring.Segs.Add(s1);
            }
            if (reclaim > 0)
            {
                RingSeg s2 = new RingSeg();
                s2.Value = reclaim;
                s2.Color = Theme.Accent;
                _ring.Segs.Add(s2);
            }
            if (free > 0)
            {
                RingSeg s3 = new RingSeg();
                s3.Value = free;
                s3.Color = Color.FromArgb(46, 53, 64);
                _ring.Segs.Add(s3);
            }
            _ring.Center = Util.Size(free);
            _ring.CenterSub = "C 盘可用 / 共 " + Util.Size(total);
            _ring.Invalidate();

            SetStat(_stat1, rep != null ? CountNonEmpty(rep).ToString() : "0");
            SetStat(_stat2, rep != null ? rep.TotalFiles.ToString() : "0");

            List<HistoryRecord> hist = HistoryStore.Load();
            if (hist.Count > 0)
                SetStat(_stat3, Util.Size(hist[0].Freed));
            else
                SetStat(_stat3, "—");

            // 提示
            List<string> tips = new List<string>();
            string winOld = Util.Normalize("%SystemDrive%\\Windows.old");
            if (Directory.Exists(winOld))
            {
                long sz = Util.DirSizeQuiet(winOld);
                tips.Add("!发现 Windows.old（约 " + Util.Size(sz) + "），可在系统「磁盘清理」中移除");
            }
            if (!RestorePoint.IsProtectionEnabled())
                tips.Add("!系统保护未开启，清理前无法创建还原点");
            else
                tips.Add("系统保护已开启，清理前可自动创建还原点");
            if (!Util.IsAdmin())
                tips.Add("!当前为标准权限，系统级项目（更新残留、系统日志）将被跳过");
            else
                tips.Add("已获得管理员权限，可安全清理系统级垃圾");
            tips.Add("删除前每一处路径都会做三重校验，个人文档与系统关键文件永不触碰");

            string t = string.Join("\n", tips.ToArray());
            if (t != _tipText) { _tipText = t; _tipCard.Invalidate(); }

            _actionCard.Invalidate();
        }

        private int CountNonEmpty(ScanReport rep)
        {
            int n = 0;
            foreach (CategoryResult r in rep.Categories) if (r.TotalSize > 0) n++;
            return n;
        }

        private void LayoutAll()
        {
            int pad = Theme.Sx(32);
            int w = Width - pad * 2;
            if (w < 100) return;

            int ringW = Math.Max(300, (int)(w * 0.34));
            _ringCard.SetBounds(pad, Theme.Sx(4), ringW, Theme.Sx(300));
            _ring.SetBounds((ringW - Theme.Sx(200)) / 2, Theme.Sx(34), Theme.Sx(200), Theme.Sx(200));

            _actionCard.SetBounds(pad + ringW + Theme.Sx(18), Theme.Sx(4), w - ringW - Theme.Sx(18), Theme.Sx(300));
            _cleanBtn.SetBounds(_actionCard.Width - Theme.Sx(168) - Theme.Sx(30), _actionCard.Height - Theme.Sx(54), Theme.Sx(168), Theme.Sx(42));
            _scanBtn.SetBounds(_actionCard.Width - Theme.Sx(168) - Theme.Sx(30) - Theme.Sx(132) - Theme.Sx(10), _actionCard.Height - Theme.Sx(54), Theme.Sx(132), Theme.Sx(42));

            int statY = Theme.Sx(320);
            int statH = Theme.Sx(96);
            int gap = Theme.Sx(16);
            int sw = (w - gap * 2) / 3;
            _stat1.SetBounds(pad, statY, sw, statH);
            _stat2.SetBounds(pad + sw + gap, statY, sw, statH);
            _stat3.SetBounds(pad + (sw + gap) * 2, statY, sw, statH);

            int tipY = statY + statH + Theme.Sx(16);
            _tipCard.SetBounds(pad, tipY, w, Math.Max(Theme.Sx(120), Height - tipY - Theme.Sx(24)));
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutAll();
        }
    }
}
