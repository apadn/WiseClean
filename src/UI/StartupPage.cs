using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using WiseClean.Core;

namespace WiseClean.UI
{
    internal sealed class StartupPage : PageBase
    {
        private Card _headCard;
        private DataGridView _grid;
        private FlatButton _toggle, _open, _refresh;
        private Label _stat;
        private List<StartupItem> _items = new List<StartupItem>();

        public override string PageTitle { get { return "启动项"; } }
        public override string PageSub { get { return "管理开机自动运行的程序，缩短开机时间"; } }

        public StartupPage(MainForm host) : base(host)
        {
            _headCard = new Card();
            Controls.Add(_headCard);
            _headCard.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Card c = (Card)s;
                TextRenderer.DrawText(g, "开机启动项", Theme.FontH3, Theme.Text,
                    new Rectangle(Theme.Sx(24), Theme.Sx(16), Theme.Sx(320), Theme.Sx(24)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g,
                    "禁用后不会删除程序，只是不再随开机启动，随时可以重新启用。计划任务请在系统「任务计划程序」中管理。",
                    Theme.FontSmall, Theme.TextDim, new Rectangle(Theme.Sx(24), Theme.Sx(44), c.Width - Theme.Sx(60), Theme.Sx(42)),
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            };

            _grid = new DataGridView();
            GridHelper.Apply(_grid);
            _grid.Columns.Add(GridHelper.TextCol("名称", "name", 200, false));
            _grid.Columns.Add(GridHelper.TextCol("发布者", "pub", 170, false));
            _grid.Columns.Add(GridHelper.TextCol("位置", "loc", 170, false));
            _grid.Columns.Add(GridHelper.TextCol("命令", "cmd", 340, true));
            _grid.Columns.Add(GridHelper.TextCol("状态", "state", 80, false));
            _grid.CellDoubleClick += delegate { ToggleSelected(); };
            Controls.Add(_grid);

            Panel bottom = new Panel();
            bottom.BackColor = Theme.Bg;
            Controls.Add(bottom);
            _bottom = bottom;

            _stat = new Label();
            _stat.Font = Theme.FontBase;
            _stat.ForeColor = Theme.TextDim;
            _stat.BackColor = Color.Transparent;
            _stat.Text = "正在读取…";
            bottom.Controls.Add(_stat);

            _refresh = new FlatButton();
            _refresh.Text = "刷新";
            _refresh.Glyph = "\uE72C";
            _refresh.Variant = BtnVariant.Ghost;
            _refresh.Size = new Size(Theme.Sx(92), Theme.Sx(40));
            _refresh.Click += delegate { LoadItems(); };
            bottom.Controls.Add(_refresh);

            _open = new FlatButton();
            _open.Text = "打开位置";
            _open.Variant = BtnVariant.Ghost;
            _open.Size = new Size(Theme.Sx(110), Theme.Sx(40));
            _open.Click += delegate
            {
                StartupItem it = Selected();
                if (it == null) return;
                string p = it.Hive == "FILE" ? it.KeyPath : it.FilePath;
                if (string.IsNullOrEmpty(p)) return;
                if (File.Exists(p)) Util.OpenInExplorer(p, true);
                else if (Directory.Exists(p)) Util.OpenInExplorer(p, false);
                else Dlg.Info(this, "找不到文件", "启动目标文件可能已被删除。", p);
            };
            bottom.Controls.Add(_open);

            _toggle = new FlatButton();
            _toggle.Text = "启用 / 禁用";
            _toggle.Glyph = "\uE8AB";
            _toggle.Variant = BtnVariant.Primary;
            _toggle.Size = new Size(Theme.Sx(148), Theme.Sx(42));
            _toggle.Click += delegate { ToggleSelected(); };
            bottom.Controls.Add(_toggle);

            Resize += delegate { LayoutAll(); };
        }

        private Panel _bottom;

        private void LayoutAll()
        {
            int pad = Theme.Sx(28);
            int w = Width - pad * 2;
            if (w < 300) return;
            _headCard.SetBounds(pad, Theme.Sx(6), w, Theme.Sx(100));
            _grid.SetBounds(pad, Theme.Sx(118), w, Height - Theme.Sx(118) - Theme.Sx(70));
            _bottom.SetBounds(pad, Height - Theme.Sx(64), w, Theme.Sx(56));
            _stat.SetBounds(Theme.Sx(4), Theme.Sx(10), Theme.Sx(420), Theme.Sx(38));
            _toggle.SetBounds(w - Theme.Sx(148), Theme.Sx(4), Theme.Sx(148), Theme.Sx(42));
            _open.SetBounds(w - Theme.Sx(148) - Theme.Sx(110) - Theme.Sx(10), Theme.Sx(6), Theme.Sx(110), Theme.Sx(40));
            _refresh.SetBounds(w - Theme.Sx(148) - Theme.Sx(110) - Theme.Sx(92) - Theme.Sx(20), Theme.Sx(6), Theme.Sx(92), Theme.Sx(40));
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutAll();
        }

        public override void OnPageShown()
        {
            if (_items.Count == 0) LoadItems();
        }

        private void LoadItems()
        {
            _stat.Text = "正在读取启动项…";
            try
            {
                _items = StartupManager.Load();
                FillGrid();
                int enabled = 0;
                foreach (StartupItem it in _items) if (it.Enabled) enabled++;
                _stat.Text = "共 " + _items.Count + " 个启动项  ·  " + enabled + " 个已启用";
            }
            catch (Exception ex)
            {
                _stat.Text = "读取失败：" + ex.Message;
            }
        }

        private void FillGrid()
        {
            _grid.Rows.Clear();
            foreach (StartupItem it in _items)
            {
                int i = _grid.Rows.Add();
                DataGridViewRow r = _grid.Rows[i];
                r.Cells[0].Value = it.Name;
                r.Cells[1].Value = string.IsNullOrEmpty(it.Publisher) ? "—" : it.Publisher;
                r.Cells[2].Value = it.Location;
                r.Cells[3].Value = it.Command;
                r.Cells[4].Value = !it.Enabled ? "已禁用" : (it.Missing ? "目标缺失" : "已启用");
                r.Tag = it;
                if (!it.Enabled) r.DefaultCellStyle.ForeColor = Theme.TextFaint;
                else if (it.Missing) r.DefaultCellStyle.ForeColor = Theme.Warn;
            }
        }

        private StartupItem Selected()
        {
            if (_grid.SelectedRows.Count == 0) return null;
            return _grid.SelectedRows[0].Tag as StartupItem;
        }

        private void ToggleSelected()
        {
            StartupItem it = Selected();
            if (it == null)
            {
                Dlg.Info(this, "未选中", "请先选择一个启动项。", null);
                return;
            }
            if (!it.CanToggle)
            {
                Dlg.Info(this, "无法在此修改", "计划任务类启动项请在系统「任务计划程序」中管理。", it.Name);
                return;
            }
            string err;
            bool ok;
            if (it.Enabled) ok = StartupManager.Disable(it, out err);
            else ok = StartupManager.Enable(it, out err);

            if (!ok)
            {
                Dlg.Error(this, "操作失败", err,
                    it.Hive == "HKLM" ? "修改所有用户的启动项需要以管理员身份运行。" : null);
                return;
            }
            LoadItems();
        }
    }
}
