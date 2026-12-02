using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using WiseClean.Core;

namespace WiseClean.UI
{
    internal sealed class ResiduePage : PageBase
    {
        private Card _headCard;
        private DataGridView _grid;
        private FlatButton _analyze, _open, _clean;
        private Label _stat;
        private List<ResidueItem> _items = new List<ResidueItem>();

        public override string PageTitle { get { return "软件残留"; } }
        public override string PageSub { get { return "识别已卸载软件的注册表项与遗留目录"; } }

        public ResiduePage(MainForm host) : base(host)
        {
            _headCard = new Card();
            Controls.Add(_headCard);
            _headCard.Paint += HeadPaint;

            _analyze = new FlatButton();
            _analyze.Text = "开始分析";
            _analyze.Glyph = "\uE721";
            _analyze.Variant = BtnVariant.Primary;
            _analyze.Size = new Size(Theme.Sx(140), Theme.Sx(42));
            _analyze.Click += delegate { Analyze(); };
            _headCard.Controls.Add(_analyze);

            _stat = new Label();
            _stat.Font = Theme.FontSmall;
            _stat.ForeColor = Theme.TextFaint;
            _stat.BackColor = Color.Transparent;
            _stat.Text = "尚未分析";
            _headCard.Controls.Add(_stat);

            _grid = new DataGridView();
            GridHelper.Apply(_grid);
            DataGridViewCheckBoxColumn chk = GridHelper.CheckCol("", 42);
            chk.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            _grid.Columns.Add(chk);
            _grid.Columns.Add(GridHelper.TextCol("类型", "kind", 90, false));
            _grid.Columns.Add(GridHelper.TextCol("名称", "name", 190, false));
            _grid.Columns.Add(GridHelper.TextCol("说明", "desc", 300, true));
            _grid.Columns.Add(GridHelper.SizeCol("大小", 90));
            _grid.CellValueChanged += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
                DataGridViewRow row = _grid.Rows[e.RowIndex];
                ResidueItem it = row.Tag as ResidueItem;
                if (it == null) return;
                object v = row.Cells[0].Value;
                it.Selected = v != null && v.ToString() == "1";
                UpdateStat();
            };
            _grid.CurrentCellDirtyStateChanged += delegate
            {
                if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0) return;
                ResidueItem it = _grid.Rows[e.RowIndex].Tag as ResidueItem;
                if (it != null && it.Kind != "注册表") Util.OpenInExplorer(it.Path, false);
            };
            Controls.Add(_grid);

            Panel bottom = new Panel();
            bottom.BackColor = Theme.Bg;
            Controls.Add(bottom);
            _bottom = bottom;

            _open = new FlatButton();
            _open.Text = "打开位置";
            _open.Variant = BtnVariant.Ghost;
            _open.Size = new Size(Theme.Sx(118), Theme.Sx(40));
            _open.Click += delegate
            {
                if (_grid.SelectedRows.Count == 0) return;
                ResidueItem it = _grid.SelectedRows[0].Tag as ResidueItem;
                if (it != null && it.Kind != "注册表") Util.OpenInExplorer(it.Path, false);
            };
            bottom.Controls.Add(_open);

            _clean = new FlatButton();
            _clean.Text = "清理选中";
            _clean.Glyph = "\uE74D";
            _clean.Variant = BtnVariant.Danger;
            _clean.Size = new Size(Theme.Sx(130), Theme.Sx(40));
            _clean.Click += delegate { CleanSelected(); };
            bottom.Controls.Add(_clean);

            Resize += delegate { LayoutAll(); };
        }

        private Panel _bottom;

        private void HeadPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Card c = (Card)sender;
            TextRenderer.DrawText(g, "软件残留分析", Theme.FontH3, Theme.Text,
                new Rectangle(Theme.Sx(24), Theme.Sx(16), Theme.Sx(300), Theme.Sx(24)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g,
                "读取已安装程序的卸载信息，找出安装目录已消失的注册表项，以及卸载后遗留的配置目录。\n结果仅供判断，勾选后才会清理。",
                Theme.FontSmall, Theme.TextDim, new Rectangle(Theme.Sx(24), Theme.Sx(44), c.Width - Theme.Sx(200), Theme.Sx(44)),
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        private void LayoutAll()
        {
            int pad = Theme.Sx(28);
            int w = Width - pad * 2;
            if (w < 300) return;

            _headCard.SetBounds(pad, Theme.Sx(6), w, Theme.Sx(114));
            _analyze.SetBounds(w - Theme.Sx(140) - Theme.Sx(20), Theme.Sx(26), Theme.Sx(140), Theme.Sx(42));
            _stat.SetBounds(Theme.Sx(24), Theme.Sx(84), w - Theme.Sx(200), Theme.Sx(20));

            _grid.SetBounds(pad, Theme.Sx(130), w, Height - Theme.Sx(130) - Theme.Sx(70));
            _bottom.SetBounds(pad, Height - Theme.Sx(64), w, Theme.Sx(56));
            _open.SetBounds(w - Theme.Sx(118) - Theme.Sx(140), Theme.Sx(4), Theme.Sx(118), Theme.Sx(40));
            _clean.SetBounds(w - Theme.Sx(130), Theme.Sx(4), Theme.Sx(130), Theme.Sx(40));
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutAll();
        }

        private async void Analyze()
        {
            if (Host.Busy) return;
            CancellationToken token = Host.BeginTask("正在分析软件残留…", "读取注册表与 AppData 目录");
            Progress<string> prog = new Progress<string>(delegate(string s) { Host.BusyUpdate("正在分析软件残留…", s, 0, 0, -1); });
            try
            {
                List<ResidueItem> list = await ResidueManager.AnalyzeAsync(prog, token);
                Host.EndTask();
                if (token.IsCancellationRequested) return;
                _items = list;
                FillGrid();
                _stat.Text = "共发现 " + list.Count + " 项疑似残留，默认未勾选，请逐项确认。";
            }
            catch (Exception ex)
            {
                Host.EndTask();
                Host.LogError("residue", ex);
                Dlg.Error(this, "分析失败", "分析软件残留时出错。", ex.GetType().Name + "：" + ex.Message);
            }
        }

        private void FillGrid()
        {
            _grid.Rows.Clear();
            foreach (ResidueItem it in _items)
            {
                int i = _grid.Rows.Add();
                DataGridViewRow r = _grid.Rows[i];
                r.Cells[0].Value = it.Selected ? "1" : "0";
                r.Cells[1].Value = it.Kind;
                r.Cells[2].Value = it.Title;
                r.Cells[3].Value = it.Detail;
                r.Cells[4].Value = it.Kind == "注册表" ? "—" : Util.Size(it.Size);
                r.Tag = it;
            }
            UpdateStat();
        }

        private void UpdateStat()
        {
            int n = 0;
            long size = 0;
            foreach (ResidueItem it in _items)
                if (it.Selected) { n++; size += it.Size; }
            if (_items.Count == 0) return;
            _stat.Text = "已选 " + n + " 项  ·  可释放约 " + Util.Size(size);
        }

        private void CleanSelected()
        {
            List<ResidueItem> sel = new List<ResidueItem>();
            long size = 0;
            foreach (ResidueItem it in _items) if (it.Selected) { sel.Add(it); size += it.Size; }
            if (sel.Count == 0)
            {
                Dlg.Info(this, "未选中项", "请先勾选需要清理的残留项。", null);
                return;
            }
            bool ok = Dlg.Confirm(this, "清理软件残留",
                "将清理 " + sel.Count + " 项残留（约 " + Util.Size(size) + "）。",
                "其中包含注册表项与目录，删除后无法撤销。请确认这些软件确实已经卸载。", "确认清理", true);
            if (!ok) return;

            int doneOk = 0, fail = 0;
            long freed = 0;
            List<string> errs = new List<string>();
            foreach (ResidueItem it in sel)
            {
                string err;
                if (it.Kind == "注册表")
                {
                    if (ResidueManager.DeleteRegistryResidue(it, out err)) doneOk++;
                    else { fail++; if (errs.Count < 5) errs.Add(it.Title + "：" + err); }
                }
                else
                {
                    long f = ResidueManager.DeleteFolder(it, out err);
                    if (err == null) { doneOk++; freed += f; }
                    else { fail++; if (errs.Count < 5) errs.Add(it.Title + "：" + err); }
                }
            }

            HistoryRecord hr = new HistoryRecord();
            hr.Id = Guid.NewGuid().ToString("N");
            hr.Time = DateTime.Now;
            hr.Freed = freed;
            hr.Deleted = doneOk;
            hr.Failed = fail;
            hr.Mode = "软件残留";
            hr.Categories = new List<string> { "软件残留" };
            HistoryStore.Append(hr);

            string detail = "成功处理 " + doneOk + " 项";
            if (fail > 0) detail += "，" + fail + " 项失败";
            if (errs.Count > 0) detail += "\n" + string.Join("\n", errs.ToArray());
            Dlg.Info(this, "清理完成", "释放约 " + Util.Size(freed) + "。", detail);
            Analyze();
        }
    }
}
