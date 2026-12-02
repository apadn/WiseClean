using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using WiseClean.Core;

namespace WiseClean.UI
{
    internal sealed class DupPage : PageBase
    {
        private sealed class Row
        {
            public bool Header;
            public DupGroup Group;
            public string File;
            public int Index;
        }

        private Card _toolCard;
        private SimpleVList _list;
        private Panel _bottom;
        private TextBox _rootBox;
        private FlatButton _browse, _scan, _delete;
        private SelectBox _minBox;
        private Label _sum, _empty, _minLabel, _rootLabel;

        private List<DupGroup> _groups = new List<DupGroup>();
        private List<Row> _rows = new List<Row>();

        public override string PageTitle { get { return "重复文件"; } }
        public override string PageSub { get { return "找出内容完全相同的文件，保留一份，释放多余空间"; } }

        public DupPage(MainForm host) : base(host)
        {
            _toolCard = new Card();
            Controls.Add(_toolCard);

            Label l1 = new Label();
            l1.Text = "扫描范围";
            l1.ForeColor = Theme.TextDim;
            l1.Font = Theme.FontSmall;
            l1.BackColor = Color.Transparent;
            _toolCard.Controls.Add(l1);
            l1.SetBounds(Theme.Sx(24), Theme.Sx(14), Theme.Sx(120), Theme.Sx(18));
            _rootLabel = l1;

            _rootBox = new TextBox();
            _rootBox.BorderStyle = BorderStyle.FixedSingle;
            _rootBox.BackColor = Theme.CardActive;
            _rootBox.ForeColor = Theme.Text;
            _rootBox.Font = Theme.FontBase;
            _rootBox.Text = string.IsNullOrEmpty(Host.S.DupRoot) ? Util.Normalize("%USERPROFILE%") : Host.S.DupRoot;
            _toolCard.Controls.Add(_rootBox);

            _browse = new FlatButton();
            _browse.Text = "浏览";
            _browse.Variant = BtnVariant.Ghost;
            _browse.Size = new Size(Theme.Sx(72), Theme.Sx(30));
            _browse.Click += delegate { BrowseRoot(); };
            _toolCard.Controls.Add(_browse);

            Label l2 = new Label();
            l2.Text = "最小体积";
            l2.ForeColor = Theme.TextDim;
            l2.Font = Theme.FontSmall;
            l2.BackColor = Color.Transparent;
            _toolCard.Controls.Add(l2);
            l2.SetBounds(Theme.Sx(24), Theme.Sx(14), Theme.Sx(120), Theme.Sx(18));
            _minLabel = l2;

            _minBox = new SelectBox();
            _minBox.Items.Add("1 KB");
            _minBox.Items.Add("100 KB");
            _minBox.Items.Add("1 MB");
            _minBox.Items.Add("10 MB");
            _minBox.SelectedIndex = 2;
            _toolCard.Controls.Add(_minBox);

            _scan = new FlatButton();
            _scan.Text = "开始扫描";
            _scan.Glyph = "\uE721";
            _scan.Variant = BtnVariant.Primary;
            _scan.Size = new Size(Theme.Sx(130), Theme.Sx(38));
            _scan.Click += delegate { Scan(); };
            _toolCard.Controls.Add(_scan);

            _list = new SimpleVList();
            _list.MeasureRow = MeasureRow;
            _list.PaintRow = PaintRow;
            _list.RowClick = RowClick;
            Controls.Add(_list);

            _empty = new Label();
            _empty.Text = "选择一个范围后点击「开始扫描」，\n程序会按体积分组并逐一比对哈希值找出重复文件。";
            _empty.ForeColor = Theme.TextFaint;
            _empty.Font = Theme.FontBase;
            _empty.BackColor = Color.Transparent;
            _empty.TextAlign = ContentAlignment.MiddleCenter;
            Controls.Add(_empty);
            _empty.BringToFront();

            _bottom = new Panel();
            _bottom.BackColor = Theme.Bg;
            Controls.Add(_bottom);

            _sum = new Label();
            _sum.Font = Theme.FontBase;
            _sum.ForeColor = Theme.TextDim;
            _sum.BackColor = Color.Transparent;
            _sum.Text = "尚未扫描";
            _bottom.Controls.Add(_sum);

            _delete = new FlatButton();
            _delete.Text = "删除选中副本";
            _delete.Glyph = "\uE74D";
            _delete.Variant = BtnVariant.Primary;
            _delete.Size = new Size(Theme.Sx(160), Theme.Sx(42));
            _delete.Enabled = false;
            _delete.Click += delegate { DeleteSelected(); };
            _bottom.Controls.Add(_delete);

            Resize += delegate { LayoutAll(); };
        }

        private void LayoutAll()
        {
            int pad = Theme.Sx(28);
            int w = Width - pad * 2;
            if (w < 300) return;

            _toolCard.SetBounds(pad, Theme.Sx(6), w, Theme.Sx(88));
            int scanX = w - Theme.Sx(130) - Theme.Sx(20);
            int comboW = Theme.Sx(110);
            int comboX = scanX - comboW - Theme.Sx(22);
            int browseX = Math.Max(Theme.Sx(180), comboX - Theme.Sx(72) - Theme.Sx(80));
            int rootW = Math.Max(Theme.Sx(140), browseX - Theme.Sx(24) - Theme.Sx(8));

            _rootLabel.SetBounds(Theme.Sx(24), Theme.Sx(16), Theme.Sx(120), Theme.Sx(18));
            _rootBox.SetBounds(Theme.Sx(24), Theme.Sx(42), rootW, Theme.Sx(24));
            _browse.SetBounds(Theme.Sx(24) + rootW + Theme.Sx(8), Theme.Sx(38), Theme.Sx(72), Theme.Sx(30));
            _minLabel.SetBounds(browseX + Theme.Sx(80), Theme.Sx(16), Theme.Sx(110), Theme.Sx(18));
            _minBox.SetBounds(comboX, Theme.Sx(38), comboW, Theme.Sx(30));
            _scan.SetBounds(scanX, Theme.Sx(36), Theme.Sx(130), Theme.Sx(38));

            _list.SetBounds(pad, Theme.Sx(104), w, Height - Theme.Sx(104) - Theme.Sx(78));
            _empty.SetBounds(pad, Theme.Sx(104), w, Height - Theme.Sx(104) - Theme.Sx(78));
            _bottom.SetBounds(pad, Height - Theme.Sx(70), w, Theme.Sx(62));
            _sum.SetBounds(Theme.Sx(4), Theme.Sx(12), Theme.Sx(460), Theme.Sx(38));
            _delete.SetBounds(w - Theme.Sx(160), Theme.Sx(8), Theme.Sx(160), Theme.Sx(42));
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutAll();
        }

        private void BrowseRoot()
        {
            using (FolderBrowserDialog f = new FolderBrowserDialog())
            {
                f.Description = "选择要查找重复文件的目录";
                if (Directory.Exists(_rootBox.Text)) f.SelectedPath = _rootBox.Text;
                if (f.ShowDialog(this) == DialogResult.OK) _rootBox.Text = f.SelectedPath;
            }
        }

        private long MinBytes()
        {
            switch (_minBox.SelectedIndex)
            {
                case 0: return 1024;
                case 1: return 100 * 1024;
                case 2: return 1024 * 1024;
                default: return 10 * 1024 * 1024;
            }
        }

        private async void Scan()
        {
            if (Host.Busy) return;
            string root = _rootBox.Text.Trim();
            if (!Directory.Exists(root))
            {
                Dlg.Info(this, "目录不存在", "请选择一个有效的扫描目录。", root);
                return;
            }
            Host.S.DupRoot = root;
            Host.S.Save();

            CancellationToken token = Host.BeginTask("正在查找重复文件…", "按体积分组 → 快速指纹 → 完整哈希（已排除 AppData 等缓存目录）");
            Progress<DupProgress> prog = new Progress<DupProgress>(delegate(DupProgress dp)
            {
                string detail = dp.Total > 0
                    ? "已比对 " + dp.Done + " / " + dp.Total + " 个文件"
                    : "已扫描 " + dp.Done + " 个文件";
                double ratio = dp.Total > 0 ? (double)dp.Done / dp.Total : -1;
                Host.BusyUpdate(dp.Stage, detail, dp.Done, 0, ratio);
            });

            try
            {
                List<DupGroup> g = await DuplicateFinder.FindAsync(
                    new List<string> { root }, MinBytes(), prog, token);
                Host.EndTask();

                if (token.IsCancellationRequested)
                {
                    Dlg.Info(this, "已取消", "重复文件扫描已取消，未做任何改动。", null);
                    return;
                }

                // 默认只勾选“浪费空间”，保留每组第一个
                foreach (DupGroup grp in g) grp.Selected = true;

                _groups = g;
                BuildRows();
                RefreshSum();

                if (g.Count == 0)
                {
                    _empty.Text = "没有发现重复文件，空间很整洁。";
                    _empty.Visible = true;
                }
                else
                {
                    _empty.Visible = false;
                }
            }
            catch (Exception ex)
            {
                Host.EndTask();
                Host.LogError("dup", ex);
                Dlg.Error(this, "扫描失败", "查找重复文件时出错。", ex.GetType().Name + "：" + ex.Message);
            }
        }

        /// <summary>测试用：直接注入分组结果。</summary>
        public void LoadGroups(List<DupGroup> groups)
        {
            _groups = groups;
            foreach (DupGroup g in _groups) g.Selected = true;
            BuildRows();
            RefreshSum();
            _empty.Visible = _groups.Count == 0;
        }

        private void BuildRows()        {
            _rows.Clear();
            foreach (DupGroup g in _groups)
            {
                Row h = new Row();
                h.Header = true;
                h.Group = g;
                _rows.Add(h);
                for (int i = 0; i < g.Files.Count; i++)
                {
                    Row fr = new Row();
                    fr.Header = false;
                    fr.Group = g;
                    fr.File = g.Files[i];
                    fr.Index = i;
                    _rows.Add(fr);
                }
            }
            _list.SetItems(_rows);
            _empty.Visible = _rows.Count == 0;
        }

        private int MeasureRow(int i)
        {
            return _rows[i].Header ? Theme.Sx(52) : Theme.Sx(42);
        }

        private void PaintRow(Graphics g, int index, Rectangle r)
        {
            Row row = _rows[index];
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (row.Header)
            {
                Theme.FillRound(g, new Rectangle(r.X, r.Y + Theme.Sx(6), r.Width, Theme.Sx(40)), Theme.Sx(8), Theme.CardAlt());
                Rectangle cb = new Rectangle(r.X + Theme.Sx(18), r.Y + Theme.Sx(17), Theme.Sx(18), Theme.Sx(18));
                Theme.FillRound(g, cb, Theme.Sx(5), row.Group.Selected ? Theme.Accent : Color.Transparent);
                Theme.StrokeRound(g, cb, Theme.Sx(5), row.Group.Selected ? Theme.Accent : Color.FromArgb(70, 78, 92), 1.6f);
                if (row.Group.Selected)
                    Theme.DrawIcon(g, "\uE73E", Theme.MakeFont("Segoe MDL2 Assets", 8f, FontStyle.Regular), Color.FromArgb(9, 24, 16),
                        new Rectangle(cb.X, cb.Y, cb.Width, cb.Height));

                string t = "重复 " + row.Group.Files.Count + " 份  ·  每个 " + Util.Size(row.Group.Size) +
                           "  ·  可释放 " + Util.Size(row.Group.Wasted);
                TextRenderer.DrawText(g, t, Theme.FontBold, Theme.Text,
                    new Rectangle(r.X + Theme.Sx(48), r.Y + Theme.Sx(6), r.Width - Theme.Sx(80), Theme.Sx(40)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
            else
            {
                bool keep = row.Index == 0;
                Rectangle box = new Rectangle(r.X + Theme.Sx(48), r.Y + Theme.Sx(6), r.Width - Theme.Sx(60), Theme.Sx(32));
                if (!keep)
                {
                    Rectangle cb = new Rectangle(r.X + Theme.Sx(56), r.Y + Theme.Sx(13), Theme.Sx(16), Theme.Sx(16));
                    Theme.FillRound(g, cb, Theme.Sx(4), row.Group.Selected ? Theme.Accent : Color.Transparent);
                    Theme.StrokeRound(g, cb, Theme.Sx(4), row.Group.Selected ? Theme.Accent : Color.FromArgb(66, 74, 88), 1.4f);
                    if (row.Group.Selected)
                        Theme.DrawIcon(g, "\uE73E", Theme.MakeFont("Segoe MDL2 Assets", 7f, FontStyle.Regular), Color.FromArgb(9, 24, 16),
                            new Rectangle(cb.X, cb.Y, cb.Width, cb.Height));
                }
                int tx = r.X + Theme.Sx(84);
                if (keep)
                {
                    Rectangle chip = new Rectangle(r.X + Theme.Sx(56), r.Y + Theme.Sx(11), Theme.Sx(46), Theme.Sx(20));
                    Theme.FillRound(g, chip, Theme.Sx(10), Theme.Alpha(Theme.Accent, 30));
                    TextRenderer.DrawText(g, "保留", Theme.FontSmall, Theme.Accent, chip,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    tx = r.X + Theme.Sx(112);
                }

                string path = row.File;
                TextRenderer.DrawText(g, path, Theme.FontBase, keep ? Theme.Text : Theme.Blend(Theme.Text, Theme.TextDim, 0.35),
                    new Rectangle(tx, r.Y + Theme.Sx(6), r.Width - tx - Theme.Sx(160), Theme.Sx(18)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

                string time = string.Empty;
                try { time = Util.Time(File.GetLastWriteTime(row.File)); } catch { }
                TextRenderer.DrawText(g, time, Theme.FontSmall, Theme.TextFaint,
                    new Rectangle(tx, r.Y + Theme.Sx(22), r.Width - tx - Theme.Sx(160), Theme.Sx(16)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private void RowClick(int index, MouseEventArgs e)
        {
            Row row = _rows[index];
            if (row.Header)
            {
                if (e.X >= 14 && e.X <= 46)
                {
                    row.Group.Selected = !row.Group.Selected;
                    RefreshSum();
                    _list.Invalidate();
                }
            }
        }

        private void RefreshSum()
        {
            int groups = 0;
            long wasted = 0;
            int files = 0;
            foreach (DupGroup g in _groups)
            {
                if (!g.Selected) continue;
                groups++;
                wasted += g.Wasted;
                files += g.Files.Count - 1;
            }
            _sum.Text = groups == 0 ? "尚未选择任何重复组" :
                "已选 " + groups + " 组  ·  将删除 " + files + " 个副本  ·  可释放 " + Util.Size(wasted);
            _delete.Enabled = groups > 0;
        }

        private async void DeleteSelected()
        {
            if (Host.Busy) return;
            List<string> toDelete = new List<string>();
            long willFree = 0;
            foreach (DupGroup g in _groups)
            {
                if (!g.Selected) continue;
                for (int i = 1; i < g.Files.Count; i++)
                {
                    toDelete.Add(g.Files[i]);
                    willFree += g.Size;
                }
            }
            if (toDelete.Count == 0) return;

            bool ok = Dlg.Confirm(this, "删除重复副本",
                "将删除 " + toDelete.Count + " 个重复文件，预计释放 " + Util.Size(willFree) + "。",
                "每组保留最早创建的那一份，其余删除后不可恢复。", "确认删除", true);
            if (!ok) return;

            CancellationToken token = Host.BeginTask("正在删除重复文件…", "每组保留最早的一份");
            Progress<CleanProgress> prog = new Progress<CleanProgress>(delegate(CleanProgress cp)
            {
                Host.BusyUpdate("正在删除…", cp.Current,
                    cp.Done, cp.Freed, cp.Total > 0 ? (double)cp.Done / cp.Total : -1);
            });
            try
            {
                DupDeleteResult res = await DuplicateFinder.DeleteFilesAsync(toDelete, prog, token);
                Host.EndTask();

                HistoryRecord hr = new HistoryRecord();
                hr.Id = Guid.NewGuid().ToString("N");
                hr.Time = DateTime.Now;
                hr.Freed = res.Freed;
                hr.FreeBefore = 0;
                hr.FreeAfter = 0;
                hr.Deleted = res.Deleted;
                hr.Failed = res.Skipped;
                hr.Mode = "重复文件";
                hr.Categories = new List<string> { "重复文件" };
                HistoryStore.Append(hr);

                string detail = "共释放 " + Util.Size(res.Freed) + " 空间。";
                if (res.Skipped > 0)
                    detail += "\n有 " + res.Skipped + " 个文件位于受保护的个人目录或正被占用，已自动跳过。";
                Dlg.Info(this, "已删除", detail, null);

                // 本地刷新结果，避免再跑一次全量扫描
                List<DupGroup> keep = new List<DupGroup>();
                foreach (DupGroup g in _groups)
                {
                    List<string> remain = new List<string>();
                    foreach (string f in g.Files) if (File.Exists(f)) remain.Add(f);
                    if (remain.Count >= 2)
                    {
                        g.Files = remain;
                        g.Keep = remain[0];
                        keep.Add(g);
                    }
                }
                _groups = keep;
                BuildRows();
                RefreshSum();
                if (_groups.Count == 0)
                {
                    _empty.Text = "重复文件已清理完毕。";
                    _empty.Visible = true;
                }
            }
            catch (Exception ex)
            {
                Host.EndTask();
                Host.LogError("dup-del", ex);
                Dlg.Error(this, "删除失败", "删除过程中出错。", ex.GetType().Name + "：" + ex.Message);
            }
        }
    }
}
