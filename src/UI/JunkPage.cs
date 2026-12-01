using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using WiseClean.Core;

namespace WiseClean.UI
{
    internal sealed class JunkPage : PageBase
    {
        private Card _leftCard, _rightCard;
        private Panel _bottom;
        private SimpleVList _list;
        private DataGridView _grid;
        private Label _detailTitle, _detailSub;
        private FlatButton _cleanBtn, _allBtn, _invBtn, _rescanBtn;
        private Label _sumLabel;
        private CategoryResult _current;
        private bool _suppress;

        public override string PageTitle { get { return "系统垃圾"; } }
        public override string PageSub { get { return "按类别查看扫描结果，勾选后一键清理"; } }

        public override Control[] HeaderActions
        {
            get
            {
                List<Control> l = new List<Control>();
                _rescanBtn = new FlatButton();
                _rescanBtn.Text = "重新扫描";
                _rescanBtn.Glyph = "\uE72C";
                _rescanBtn.Variant = BtnVariant.Ghost;
                _rescanBtn.Size = new Size(126, 40);
                _rescanBtn.Click += delegate { Host.StartScan(false); };
                l.Add(_rescanBtn);
                return l.ToArray();
            }
        }

        public JunkPage(MainForm host) : base(host)
        {
            _leftCard = new Card();
            Controls.Add(_leftCard);

            _list = new SimpleVList();
            _list.MeasureRow = delegate(int i) { return 80; };
            _list.PaintRow = PaintCategoryRow;
            _list.RowClick = CategoryRowClick;
            _leftCard.Controls.Add(_list);

            _rightCard = new Card();
            Controls.Add(_rightCard);

            _detailTitle = new Label();
            _detailTitle.Font = Theme.FontH3;
            _detailTitle.ForeColor = Theme.Text;
            _detailTitle.BackColor = Color.Transparent;
            _detailTitle.Text = "文件明细";
            _rightCard.Controls.Add(_detailTitle);

            _detailSub = new Label();
            _detailSub.Font = Theme.FontSmall;
            _detailSub.ForeColor = Theme.TextDim;
            _detailSub.BackColor = Color.Transparent;
            _rightCard.Controls.Add(_detailSub);

            _grid = new DataGridView();
            GridHelper.Apply(_grid);
            DataGridViewCheckBoxColumn chk = GridHelper.CheckCol("", 42);
            chk.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            _grid.Columns.Add(chk);
            _grid.Columns.Add(GridHelper.TextCol("文件", "name", 240, true));
            _grid.Columns.Add(GridHelper.SizeCol("大小", 100));
            _grid.Columns.Add(GridHelper.TextCol("修改时间", "time", 140, false));
            _grid.CellValueChanged += GridCellChanged;
            _grid.CurrentCellDirtyStateChanged += delegate
            {
                if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            _rightCard.Controls.Add(_grid);

            BuildBottom();

            Host.ReportChanged += delegate { Rebuild(); };
            Resize += delegate { LayoutAll(); };
        }

        private void BuildBottom()
        {
            _bottom = new Panel();
            _bottom.BackColor = Theme.Bg;
            Controls.Add(_bottom);

            _sumLabel = new Label();
            _sumLabel.AutoSize = false;
            _sumLabel.Font = Theme.FontBase;
            _sumLabel.ForeColor = Theme.TextDim;
            _sumLabel.BackColor = Color.Transparent;
            _sumLabel.Text = "尚未扫描";
            _bottom.Controls.Add(_sumLabel);

            _allBtn = new FlatButton();
            _allBtn.Text = "全选";
            _allBtn.Variant = BtnVariant.Ghost;
            _allBtn.Size = new Size(78, 38);
            _allBtn.Click += delegate { SetAll(true); };
            _bottom.Controls.Add(_allBtn);

            _invBtn = new FlatButton();
            _invBtn.Text = "反选";
            _invBtn.Variant = BtnVariant.Ghost;
            _invBtn.Size = new Size(78, 38);
            _invBtn.Click += delegate { InvertAll(); };
            _bottom.Controls.Add(_invBtn);

            _cleanBtn = new FlatButton();
            _cleanBtn.Text = "立即清理";
            _cleanBtn.Glyph = "\uE74D";
            _cleanBtn.Variant = BtnVariant.Primary;
            _cleanBtn.Size = new Size(148, 42);
            _cleanBtn.Click += delegate { Host.StartClean(); };
            _bottom.Controls.Add(_cleanBtn);
        }

        private void LayoutAll()
        {
            int pad = 28;
            int bottomH = 74;
            int w = Width - pad * 2;
            if (w < 200) return;

            _leftCard.SetBounds(pad, 6, Math.Max(340, (int)(w * 0.38)), Height - bottomH - 12);
            _list.SetBounds(10, 10, _leftCard.Width - 20, _leftCard.Height - 20);

            int rx = pad + _leftCard.Width + 16;
            _rightCard.SetBounds(rx, 6, Width - rx - pad, Height - bottomH - 12);
            _detailTitle.SetBounds(24, 16, _rightCard.Width - 200, 24);
            _detailSub.SetBounds(24, 42, _rightCard.Width - 48, 20);
            _grid.SetBounds(14, 72, _rightCard.Width - 28, _rightCard.Height - 82);

            _bottom.SetBounds(pad, Height - bottomH + 6, w, bottomH - 10);
            _sumLabel.SetBounds(4, 10, 420, 40);
            _cleanBtn.SetBounds(w - 148, 6, 148, 42);
            _invBtn.SetBounds(w - 148 - 78 - 10, 8, 78, 38);
            _allBtn.SetBounds(w - 148 - 78 - 10 - 78 - 10, 8, 78, 38);
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutAll();
        }

        public override void OnPageShown()
        {
            Rebuild();
        }

        public override void OnReportUpdated()
        {
            Rebuild();
        }

        // ---------------- 左侧分类列表 ----------------
        private void Rebuild()
        {
            ScanReport rep = Host.Report;
            if (rep == null)
            {
                _list.SetItems(new ArrayList());
                _detailSub.Text = "尚未扫描";
                _grid.Rows.Clear();
                _sumLabel.Text = "尚未扫描，正在准备…";
                _cleanBtn.Enabled = false;
                return;
            }

            _list.SetItems(rep.Categories);

            if (_current == null || !rep.Categories.Contains(_current))
            {
                CategoryResult first = null;
                foreach (CategoryResult r in rep.Categories)
                    if (r.TotalSize > 0) { first = r; break; }
                if (first == null && rep.Categories.Count > 0) first = rep.Categories[0];
                SelectCategory(first, false);
            }
            else
            {
                RebuildGrid();
            }

            RefreshSummary();
            _list.Invalidate();
        }

        private void PaintCategoryRow(Graphics g, int index, Rectangle r)
        {
            ScanReport rep = Host.Report;
            if (rep == null) return;
            CategoryResult cr = rep.Categories[index];
            g.SmoothingMode = SmoothingMode.AntiAlias;

            bool selectedCat = _current == cr;
            Rectangle box = new Rectangle(r.X + 2, r.Y + 4, r.Width - 8, r.Height - 8);
            if (selectedCat) Theme.FillRound(g, box, 10, Theme.CardActive);

            // checkbox
            Rectangle cb = new Rectangle(r.X + 20, r.Y + r.Height / 2 - 9, 18, 18);
            bool on = cr.IsSpecial ? cr.Selected : AllSelected(cr);
            bool partial = !on && AnySel(cr);
            Color cbBorder = on || partial ? Theme.Accent : Color.FromArgb(70, 78, 92);
            Theme.FillRound(g, cb, 5, on ? Theme.Accent : Color.Transparent);
            Theme.StrokeRound(g, cb, 5, cbBorder, 1.6f);
            if (on)
                Theme.DrawIcon(g, "\uE73E", new Font("Segoe MDL2 Assets", 8f), Color.FromArgb(9, 24, 16),
                    new Rectangle(cb.X, cb.Y, cb.Width, cb.Height));
            else if (partial)
            {
                using (SolidBrush b = new SolidBrush(Theme.Accent))
                    g.FillRectangle(b, new Rectangle(cb.X + 4, cb.Y + 7, 10, 4));
            }

            // icon
            Rectangle ib = new Rectangle(r.X + 52, r.Y + r.Height / 2 - 20, 40, 40);
            Color accent = Theme.FromHex(cr.Def.Accent);
            Theme.FillRound(g, ib, 11, Theme.Alpha(accent, 30));
            Theme.DrawIcon(g, cr.Def.Glyph, Theme.FontIconBig, accent, ib);

            // text
            int tx = r.X + 104;
            int tw = r.Width - 104 - 110;
            TextRenderer.DrawText(g, cr.Def.Name, Theme.FontBold, Theme.Text,
                new Rectangle(tx, r.Y + 12, tw, 20), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, cr.Def.Desc, Theme.FontSmall, Theme.TextFaint,
                new Rectangle(tx, r.Y + 34, tw, 18), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            // 风险标记
            Color rc = Theme.RiskColor(cr.Def.Risk);
            string rt = cr.IsSpecial ? "需确认" : RiskText.Name(cr.Def.Risk);
            Size rs = TextRenderer.MeasureText(rt, Theme.FontSmall);
            Rectangle chip = new Rectangle(tx, r.Y + 54, rs.Width + 14, 18);
            Theme.FillRound(g, chip, 9, Theme.Alpha(rc, 28));
            TextRenderer.DrawText(g, rt, Theme.FontSmall, rc, chip,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            // size
            string size = cr.IsSpecial
                ? (cr.SpecialCount > 0 ? Util.Size(cr.TotalSize) : "空")
                : Util.Size(cr.TotalSize);
            Color sizeColor = cr.TotalSize > 0 ? Theme.Text : Theme.TextFaint;
            TextRenderer.DrawText(g, size, Theme.FontBold, sizeColor,
                new Rectangle(r.Right - 108, r.Y + 14, 92, 20), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            string cnt = cr.IsSpecial ? (cr.SpecialCount + " 项") : (cr.Count + " 个文件");
            TextRenderer.DrawText(g, cnt, Theme.FontSmall, Theme.TextFaint,
                new Rectangle(r.Right - 108, r.Y + 36, 92, 18), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private bool AllSelected(CategoryResult cr)
        {
            if (cr.Items.Count == 0) return false;
            foreach (ScanItem i in cr.Items) if (!i.Selected) return false;
            return true;
        }

        private bool AnySel(CategoryResult cr)
        {
            foreach (ScanItem i in cr.Items) if (i.Selected) return true;
            return false;
        }

        private void CategoryRowClick(int index, MouseEventArgs e)
        {
            ScanReport rep = Host.Report;
            if (rep == null) return;
            CategoryResult cr = rep.Categories[index];

            if (e.X >= 14 && e.X <= 46)
            {
                bool on = cr.IsSpecial ? cr.Selected : AllSelected(cr);
                if (cr.IsSpecial)
                {
                    cr.Selected = !on;
                }
                else
                {
                    foreach (ScanItem i in cr.Items) i.Selected = !on;
                    cr.Selected = !on;
                }
                SelectCategory(cr, true);
                RefreshSummary();
                _list.Invalidate();
                return;
            }

            SelectCategory(cr, true);
        }

        // ---------------- 右侧明细 ----------------
        private void SelectCategory(CategoryResult cr, bool rebuild)
        {
            _current = cr;
            if (rebuild) RebuildGrid();
            else RebuildGrid();

            if (cr == null)
            {
                _detailTitle.Text = "文件明细";
                _detailSub.Text = "";
                return;
            }
            _detailTitle.Text = cr.Def.Name;
            string sub = cr.Def.Notice;
            if (string.IsNullOrEmpty(sub)) sub = cr.Def.Desc;
            if (cr.IsSpecial) sub = cr.Note;
            else if (!string.IsNullOrEmpty(cr.Note)) sub += "  " + cr.Note;
            _detailSub.Text = sub;
        }

        private void RebuildGrid()
        {
            _suppress = true;
            _grid.Rows.Clear();
            if (_current == null || _current.IsSpecial)
            {
                _suppress = false;
                if (_current != null && _current.IsSpecial)
                    _detailTitle.Text = _current.Def.Name;
                return;
            }

            int max = 1500;
            int n = 0;
            foreach (ScanItem it in _current.Items)
            {
                int idx = _grid.Rows.Add();
                DataGridViewRow row = _grid.Rows[idx];
                row.Cells[0].Value = it.Selected ? "1" : "0";
                row.Cells[1].Value = it.FileName;
                row.Cells[2].Value = Util.Size(it.Size);
                row.Cells[3].Value = Util.Time(it.LastWrite);
                row.Tag = it;
                n++;
                if (n >= max) break;
            }
            _suppress = false;
        }

        private void GridCellChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_suppress || e.RowIndex < 0 || e.ColumnIndex != 0) return;
            DataGridViewRow row = _grid.Rows[e.RowIndex];
            ScanItem it = row.Tag as ScanItem;
            if (it == null) return;
            object v = row.Cells[0].Value;
            it.Selected = v != null && v.ToString() == "1";
            if (_current != null) _current.Selected = AllSelected(_current);
            RefreshSummary();
            _list.Invalidate();
        }

        // ---------------- 汇总 ----------------
        private void SetAll(bool v)
        {
            ScanReport rep = Host.Report;
            if (rep == null) return;
            foreach (CategoryResult cr in rep.Categories)
            {
                if (cr.IsSpecial) continue;
                foreach (ScanItem i in cr.Items) i.Selected = v;
                cr.Selected = v;
            }
            RebuildGrid();
            RefreshSummary();
            _list.Invalidate();
        }

        private void InvertAll()
        {
            ScanReport rep = Host.Report;
            if (rep == null) return;
            foreach (CategoryResult cr in rep.Categories)
            {
                if (cr.IsSpecial) continue;
                foreach (ScanItem i in cr.Items) i.Selected = !i.Selected;
                cr.Selected = AllSelected(cr);
            }
            RebuildGrid();
            RefreshSummary();
            _list.Invalidate();
        }

        private void RefreshSummary()
        {
            ScanReport rep = Host.Report;
            if (rep == null) { _sumLabel.Text = "尚未扫描"; _cleanBtn.Enabled = false; return; }
            int files = 0;
            foreach (CategoryResult cr in rep.Categories)
            {
                if (cr.IsSpecial) { if (cr.Selected) files += cr.SpecialCount; continue; }
                files += cr.SelectedCount();
            }
            long size = rep.SelectedSize();
            _sumLabel.Text = "已选 " + files + " 个文件  ·  预计释放 " + Util.Size(size);
            _cleanBtn.Enabled = files > 0;
        }
    }
}
