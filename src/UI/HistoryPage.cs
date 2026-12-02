using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using WiseClean.Core;

namespace WiseClean.UI
{
    internal sealed class HistoryPage : PageBase
    {
        private DataGridView _grid;
        private FlatButton _export, _clear;
        private Label _stat;
        private List<HistoryRecord> _list = new List<HistoryRecord>();

        public override string PageTitle { get { return "清理记录"; } }
        public override string PageSub { get { return "每一次清理都会留下记录，方便回看与对比"; } }

        public HistoryPage(MainForm host) : base(host)
        {
            _grid = new DataGridView();
            GridHelper.Apply(_grid);
            _grid.Columns.Add(GridHelper.TextCol("时间", "time", 160, false));
            _grid.Columns.Add(GridHelper.SizeCol("释放空间", 110));
            _grid.Columns.Add(GridHelper.SizeCol("清理前可用", 120));
            _grid.Columns.Add(GridHelper.SizeCol("清理后可用", 120));
            _grid.Columns.Add(GridHelper.TextCol("文件数", "n", 80, false));
            _grid.Columns.Add(GridHelper.TextCol("失败", "f", 70, false));
            _grid.Columns.Add(GridHelper.TextCol("耗时", "s", 90, false));
            _grid.Columns.Add(GridHelper.TextCol("模式", "mode", 100, false));
            _grid.Columns.Add(GridHelper.TextCol("还原点", "rp", 80, false));
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e) { ShowDetail(e.RowIndex); };
            Controls.Add(_grid);

            Panel bottom = new Panel();
            bottom.BackColor = Theme.Bg;
            Controls.Add(bottom);
            _bottom = bottom;

            _stat = new Label();
            _stat.Font = Theme.FontBase;
            _stat.ForeColor = Theme.TextDim;
            _stat.BackColor = Color.Transparent;
            bottom.Controls.Add(_stat);

            _export = new FlatButton();
            _export.Text = "导出 CSV";
            _export.Variant = BtnVariant.Ghost;
            _export.Size = new Size(Theme.Sx(116), Theme.Sx(40));
            _export.Click += delegate { Export(); };
            bottom.Controls.Add(_export);

            _clear = new FlatButton();
            _clear.Text = "清空记录";
            _clear.Variant = BtnVariant.Ghost;
            _clear.Size = new Size(Theme.Sx(116), Theme.Sx(40));
            _clear.Click += delegate
            {
                if (!Dlg.Confirm(this, "清空记录", "确定要清空全部清理记录吗？", "该操作只删除记录，不影响任何文件。", "清空", true)) return;
                HistoryStore.Clear();
                Reload();
            };
            bottom.Controls.Add(_clear);

            Resize += delegate { LayoutAll(); };
        }

        private Panel _bottom;

        private void LayoutAll()
        {
            int pad = Theme.Sx(28);
            int w = Width - pad * 2;
            if (w < 300) return;
            _grid.SetBounds(pad, Theme.Sx(6), w, Height - Theme.Sx(6) - Theme.Sx(70));
            _bottom.SetBounds(pad, Height - Theme.Sx(64), w, Theme.Sx(56));
            _stat.SetBounds(Theme.Sx(4), Theme.Sx(10), Theme.Sx(460), Theme.Sx(38));
            _clear.SetBounds(w - Theme.Sx(116), Theme.Sx(6), Theme.Sx(116), Theme.Sx(40));
            _export.SetBounds(w - Theme.Sx(116) - Theme.Sx(116) - Theme.Sx(10), Theme.Sx(6), Theme.Sx(116), Theme.Sx(40));
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutAll();
        }

        public override void OnPageShown()
        {
            Reload();
        }

        private void Reload()
        {
            _list = HistoryStore.Load();
            _grid.Rows.Clear();
            long total = 0;
            foreach (HistoryRecord r in _list)
            {
                total += r.Freed;
                int i = _grid.Rows.Add();
                DataGridViewRow row = _grid.Rows[i];
                row.Cells[0].Value = Util.Time(r.Time);
                row.Cells[1].Value = Util.Size(r.Freed);
                row.Cells[2].Value = r.FreeBefore > 0 ? Util.Size(r.FreeBefore) : "—";
                row.Cells[3].Value = r.FreeAfter > 0 ? Util.Size(r.FreeAfter) : "—";
                row.Cells[4].Value = r.Deleted.ToString();
                row.Cells[5].Value = r.Failed.ToString();
                row.Cells[6].Value = r.Seconds > 0 ? (r.Seconds.ToString("0.0") + " 秒") : "—";
                row.Cells[7].Value = r.Mode;
                row.Cells[8].Value = r.RestorePoint ? "有" : "无";
                row.Tag = r;
            }
            _stat.Text = _list.Count == 0
                ? "还没有清理记录，完成一次清理后就会出现在这里。"
                : "共 " + _list.Count + " 条记录  ·  累计释放 " + Util.Size(total);
        }

        private void ShowDetail(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _grid.Rows.Count) return;
            HistoryRecord r = _grid.Rows[rowIndex].Tag as HistoryRecord;
            if (r == null) return;

            StringBuilder sb = new StringBuilder();
            sb.Append("时间：").Append(Util.Time(r.Time)).Append('\n');
            sb.Append("模式：").Append(r.Mode).Append('\n');
            sb.Append("释放：").Append(Util.Size(r.Freed)).Append('\n');
            sb.Append("删除文件：").Append(r.Deleted).Append(" 个\n");
            if (r.Failed > 0) sb.Append("跳过：").Append(r.Failed).Append(" 个\n");
            if (r.Categories.Count > 0)
                sb.Append("涉及分类：").Append(string.Join("、", r.Categories.ToArray())).Append('\n');
            if (r.Failures.Count > 0)
            {
                sb.Append("\n未能删除的部分文件：\n");
                for (int i = 0; i < r.Failures.Count && i < 10; i++)
                    sb.Append("· ").Append(r.Failures[i]).Append('\n');
            }
            Dlg.Info(this, "清理详情", sb.ToString(), null);
        }

        private void Export()
        {
            if (_list.Count == 0)
            {
                Dlg.Info(this, "没有记录", "暂无可导出的清理记录。", null);
                return;
            }
            using (SaveFileDialog f = new SaveFileDialog())
            {
                f.Filter = "CSV 文件|*.csv";
                f.FileName = "WiseClean清理记录_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv";
                if (f.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    HistoryStore.ExportCsv(f.FileName, _list);
                    Dlg.Info(this, "导出成功", "记录已保存到：", f.FileName);
                }
                catch (Exception ex)
                {
                    Dlg.Error(this, "导出失败", "无法写入文件。", ex.Message);
                }
            }
        }
    }
}
