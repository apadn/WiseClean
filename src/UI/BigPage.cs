using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using WiseClean.Core;

namespace WiseClean.UI
{
    internal sealed class BigPage : PageBase
    {
        private Card _toolCard;
        private DataGridView _grid;
        private TextBox _rootBox;
        private SelectBox _sizeBox;
        private FlatButton _browse, _scan, _open, _del;
        private List<BigFile> _files = new List<BigFile>();
        private Label _hint, _sizeLabel, _rootLabel;

        public override string PageTitle { get { return "大文件"; } }
        public override string PageSub { get { return "快速定位占用空间最多的文件，决定保留还是清理"; } }

        public BigPage(MainForm host) : base(host)
        {
            _toolCard = new Card();
            Controls.Add(_toolCard);

            Label l1 = new Label();
            l1.Text = "扫描范围";
            l1.ForeColor = Theme.TextDim;
            l1.Font = Theme.FontSmall;
            l1.BackColor = Color.Transparent;
            _toolCard.Controls.Add(l1);
            _rootLabel = l1;

            _rootBox = new TextBox();
            _rootBox.BorderStyle = BorderStyle.FixedSingle;
            _rootBox.BackColor = Theme.CardActive;
            _rootBox.ForeColor = Theme.Text;
            _rootBox.Font = Theme.FontBase;
            _rootBox.Text = string.IsNullOrEmpty(Host.S.BigFileRoot) ? "C:\\" : Host.S.BigFileRoot;
            _toolCard.Controls.Add(_rootBox);

            _browse = new FlatButton();
            _browse.Text = "浏览";
            _browse.Variant = BtnVariant.Ghost;
            _browse.Size = new Size(Theme.Sx(72), Theme.Sx(30));
            _browse.Click += delegate
            {
                using (FolderBrowserDialog f = new FolderBrowserDialog())
                {
                    if (Directory.Exists(_rootBox.Text)) f.SelectedPath = _rootBox.Text;
                    if (f.ShowDialog(this) == DialogResult.OK) _rootBox.Text = f.SelectedPath;
                }
            };
            _toolCard.Controls.Add(_browse);

            Label l2 = new Label();
            l2.Text = "大于";
            l2.ForeColor = Theme.TextDim;
            l2.Font = Theme.FontSmall;
            l2.BackColor = Color.Transparent;
            _toolCard.Controls.Add(l2);
            _sizeLabel = l2;

            _sizeBox = new SelectBox();
            _sizeBox.Items.Add("100 MB");
            _sizeBox.Items.Add("500 MB");
            _sizeBox.Items.Add("1 GB");
            _sizeBox.Items.Add("2 GB");
            _sizeBox.SelectedIndex = 1;
            _toolCard.Controls.Add(_sizeBox);

            _scan = new FlatButton();
            _scan.Text = "开始扫描";
            _scan.Glyph = "\uE721";
            _scan.Variant = BtnVariant.Primary;
            _scan.Size = new Size(Theme.Sx(130), Theme.Sx(38));
            _scan.Click += delegate { Scan(); };
            _toolCard.Controls.Add(_scan);

            _grid = new DataGridView();
            GridHelper.Apply(_grid);
            _grid.Columns.Add(GridHelper.TextCol("文件", "name", 260, true));
            _grid.Columns.Add(GridHelper.SizeCol("大小", 110));
            _grid.Columns.Add(GridHelper.TextCol("修改时间", "time", 150, false));
            _grid.Columns.Add(GridHelper.TextCol("所在位置", "dir", 340, false));
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0) return;
                BigFile bf = _grid.Rows[e.RowIndex].Tag as BigFile;
                if (bf != null) Util.OpenInExplorer(bf.Path, true);
            };
            Controls.Add(_grid);

            _hint = new Label();
            _hint.Text = "选择范围后点击「开始扫描」。双击任意文件可在资源管理器中定位。";
            _hint.ForeColor = Theme.TextFaint;
            _hint.Font = Theme.FontBase;
            _hint.BackColor = Color.Transparent;
            _hint.TextAlign = ContentAlignment.MiddleCenter;
            Controls.Add(_hint);
            _hint.BringToFront();

            Panel bottom = new Panel();
            bottom.BackColor = Theme.Bg;
            Controls.Add(bottom);
            _bottom = bottom;

            _open = new FlatButton();
            _open.Text = "打开位置";
            _open.Variant = BtnVariant.Ghost;
            _open.Size = new Size(Theme.Sx(118), Theme.Sx(40));
            _open.Click += delegate { OpenSelected(); };
            bottom.Controls.Add(_open);

            _del = new FlatButton();
            _del.Text = "删除选中";
            _del.Glyph = "\uE74D";
            _del.Variant = BtnVariant.Danger;
            _del.Size = new Size(Theme.Sx(126), Theme.Sx(40));
            _del.Click += delegate { DeleteSelected(); };
            bottom.Controls.Add(_del);

            Resize += delegate { LayoutAll(); };
        }

        private Panel _bottom;

        private void LayoutAll()
        {
            int pad = Theme.Sx(28);
            int w = Width - pad * 2;
            if (w < 300) return;

            _toolCard.SetBounds(pad, Theme.Sx(6), w, Theme.Sx(88));
            int scanX = w - Theme.Sx(130) - Theme.Sx(20);
            int comboW = Theme.Sx(106);
            int comboX = scanX - comboW - Theme.Sx(22);
            int browseX = Math.Max(Theme.Sx(180), comboX - Theme.Sx(72) - Theme.Sx(80));
            int rootW = Math.Max(Theme.Sx(140), browseX - Theme.Sx(24) - Theme.Sx(8));

            _rootLabel.SetBounds(Theme.Sx(24), Theme.Sx(16), Theme.Sx(120), Theme.Sx(18));
            _rootBox.SetBounds(Theme.Sx(24), Theme.Sx(42), rootW, Theme.Sx(24));
            _browse.SetBounds(Theme.Sx(24) + rootW + Theme.Sx(8), Theme.Sx(38), Theme.Sx(72), Theme.Sx(30));
            _sizeLabel.SetBounds(browseX + Theme.Sx(80), Theme.Sx(16), Theme.Sx(60), Theme.Sx(18));
            _sizeBox.SetBounds(comboX, Theme.Sx(38), comboW, Theme.Sx(30));
            _scan.SetBounds(scanX, Theme.Sx(36), Theme.Sx(130), Theme.Sx(38));

            _grid.SetBounds(pad, Theme.Sx(104), w, Height - Theme.Sx(104) - Theme.Sx(74));
            _hint.SetBounds(pad, Theme.Sx(104), w, Height - Theme.Sx(104) - Theme.Sx(74));
            _bottom.SetBounds(pad, Height - Theme.Sx(68), w, Theme.Sx(60));
            _open.SetBounds(w - Theme.Sx(118) - Theme.Sx(136), Theme.Sx(6), Theme.Sx(118), Theme.Sx(40));
            _del.SetBounds(w - Theme.Sx(126), Theme.Sx(6), Theme.Sx(126), Theme.Sx(40));
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutAll();
        }

        private long MinSize()
        {
            switch (_sizeBox.SelectedIndex)
            {
                case 0: return 100L * 1024 * 1024;
                case 1: return 500L * 1024 * 1024;
                case 2: return 1024L * 1024 * 1024;
                default: return 2048L * 1024 * 1024;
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
            Host.S.BigFileRoot = root;
            Host.S.Save();

            CancellationToken token = Host.BeginTask("正在查找大文件…", root + "  ·  已排除系统目录");
            Progress<BigProgress> prog = new Progress<BigProgress>(delegate(BigProgress bp)
            {
                Host.BusyUpdate(bp.Stage, "已扫描 " + bp.Scanned + " 个文件，找到 " + bp.Found + " 个大文件", bp.Scanned, bp.Bytes, -1);
            });

            try
            {
                List<BigFile> list = await BigFileFinder.FindAsync(
                    new List<string> { root }, MinSize(), prog, token);
                Host.EndTask();
                if (token.IsCancellationRequested)
                {
                    Dlg.Info(this, "已取消", "大文件扫描已取消。", null);
                    return;
                }
                _files = list;
                FillGrid();
                _hint.Visible = list.Count == 0;
                if (list.Count == 0) _hint.Text = "没有找到超过 " + _sizeBox.SelectedText + " 的文件。";
            }
            catch (Exception ex)
            {
                Host.EndTask();
                Host.LogError("bigfile", ex);
                Dlg.Error(this, "扫描失败", "查找大文件时出错。", ex.GetType().Name + "：" + ex.Message);
            }
        }

        private void FillGrid()
        {
            _grid.Rows.Clear();
            foreach (BigFile bf in _files)
            {
                int i = _grid.Rows.Add();
                DataGridViewRow r = _grid.Rows[i];
                r.Cells[0].Value = bf.Name;
                r.Cells[1].Value = Util.Size(bf.Size);
                r.Cells[2].Value = Util.Time(bf.LastWrite);
                r.Cells[3].Value = bf.Dir;
                r.Tag = bf;
            }
        }

        private void OpenSelected()
        {
            if (_grid.SelectedRows.Count == 0) return;
            BigFile bf = _grid.SelectedRows[0].Tag as BigFile;
            if (bf != null) Util.OpenInExplorer(bf.Path, true);
        }

        private void DeleteSelected()
        {
            if (_grid.SelectedRows.Count == 0)
            {
                Dlg.Info(this, "未选中文件", "请先在列表中选择要删除的文件。", null);
                return;
            }
            List<BigFile> sel = new List<BigFile>();
            long total = 0;
            foreach (DataGridViewRow r in _grid.SelectedRows)
            {
                BigFile bf = r.Tag as BigFile;
                if (bf != null) { sel.Add(bf); total += bf.Size; }
            }
            bool ok = Dlg.Confirm(this, "删除大文件",
                "将永久删除 " + sel.Count + " 个文件，共 " + Util.Size(total) + "。",
                "这些文件删除后无法通过回收站恢复，请确认不是重要资料。", "删除", true);
            if (!ok) return;

            int deleted = 0;
            int skipped = 0;
            long freed = 0;
            foreach (BigFile bf in sel)
            {
                string reason = Guard.CheckExplicit(bf.Path);
                if (reason != null) { skipped++; continue; }
                try
                {
                    File.SetAttributes(bf.Path, FileAttributes.Normal);
                    File.Delete(bf.Path);
                    freed += bf.Size;
                    deleted++;
                }
                catch { skipped++; }
            }

            HistoryRecord hr = new HistoryRecord();
            hr.Id = Guid.NewGuid().ToString("N");
            hr.Time = DateTime.Now;
            hr.Freed = freed;
            hr.Deleted = deleted;
            hr.Mode = "大文件";
            hr.Categories = new List<string> { "大文件" };
            HistoryStore.Append(hr);

            Dlg.Info(this, "删除完成", "已删除 " + deleted + " 个文件，释放 " + Util.Size(freed) + "。",
                skipped > 0 ? (skipped + " 个文件位于受保护的系统目录或正被占用，已跳过。") : null);

            List<BigFile> rest = new List<BigFile>();
            foreach (BigFile bf in _files) if (File.Exists(bf.Path)) rest.Add(bf);
            _files = rest;
            FillGrid();
        }
    }
}
