using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WiseClean.Core;

namespace WiseClean.UI
{
    internal abstract class PageBase : Panel
    {
        protected MainForm Host;
        public abstract string PageTitle { get; }
        public virtual string PageSub { get { return string.Empty; } }
        public virtual Control[] HeaderActions { get { return null; } }

        public PageBase(MainForm host)
        {
            Host = host;
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Padding = new Padding(0);
        }

        public virtual void OnPageShown() { }
        public virtual void OnReportUpdated() { }

        /// <summary>重新执行一次自身布局（DPI 变化后调用）。</summary>
        public void RefreshLayout()
        {
            OnResize(EventArgs.Empty);
        }
    }

    internal sealed class MainForm : Form
    {
        public static MainForm Instance;
        public static bool SmokeMode;

        public Settings S = Settings.Current;
        public ScanReport Report;
        public bool Busy;

        private Panel _root;
        private Panel _sidebar;
        private Panel _content;
        private Panel _header;
        private Panel _pageHost;
        private Panel _overlay;

        private Label _lblTitle;
        private Label _lblSub;
        private FlowLayoutPanel _actions;

        private readonly List<NavButton> _navs = new List<NavButton>();
        private readonly List<PageBase> _pages = new List<PageBase>();
        private readonly Dictionary<string, PageBase> _pageMap = new Dictionary<string, PageBase>();
        private string _current = "overview";

        public event EventHandler ReportChanged;

        public MainForm()
        {
            Instance = this;
            Text = "WiseClean · C 盘智能清理";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            MinimumSize = new Size(Theme.Sx(1060), Theme.Sx(700));
            ClientSize = new Size(Theme.Sx(1220), Theme.Sx(780));
            KeyPreview = true;

            BuildSidebar();
            BuildContent();
            BuildPages();

            GoTo("overview");
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Theme.S 已在 Program.Main 里按系统 DPI 算好，这里只做窗口级校正。
            // 若 WISE_DPI 指定了模拟缩放，则以它为准，不用真实 DPI 覆盖。
            if (Environment.GetEnvironmentVariable("WISE_DPI") == null)
            {
                uint dpi = GetDpiForWindow(Handle);
                float f = Math.Max(0.8f, (float)dpi / 96f);
                if (Math.Abs(f - Theme.S) > 0.02f)
                {
                    Theme.S = f;
                    ApplyScale();
                }
            }

            ClientSize = new Size(Theme.Sx(1220), Theme.Sx(780));
            MinimumSize = new Size(Theme.Sx(1060), Theme.Sx(700));
            ApplyScale();

            try
            {
                int dark = 1;
                DwmSetWindowAttribute(Handle, 20, ref dark, 4);
                DwmSetWindowAttribute(Handle, 19, ref dark, 4);
            }
            catch { }
        }

        /// <summary>缩放变化后重排全部区域，包括侧边栏与顶栏（此前遗漏了这两处）。</summary>
        private void ApplyScale()
        {
            if (_sidebar != null)
            {
                _sidebar.Width = Theme.Sx(216);
                int y = Theme.Sx(92);
                foreach (NavButton nb in _navs)
                {
                    nb.SetBounds(Theme.Sx(8), y, Theme.Sx(200), Theme.Sx(42));
                    y += Theme.Sx(46);
                }
                foreach (Control c in _sidebar.Controls)
                    if (c.Dock == DockStyle.Bottom) c.Height = Theme.Sx(96);
                _sidebar.Invalidate();
            }
            if (_header != null)
            {
                _header.Height = Theme.Sx(92);
                if (_lblTitle != null) _lblTitle.SetBounds(Theme.Sx(32), Theme.Sx(18), Theme.Sx(460), Theme.Sx(40));
                if (_lblSub != null) _lblSub.SetBounds(Theme.Sx(34), Theme.Sx(56), Theme.Sx(520), Theme.Sx(24));
            }
            LayoutWindowButtons();
            LayoutOverlay();
            foreach (PageBase p in _pages) p.RefreshLayout();
            Invalidate();
        }

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000; // CS_DROPSHADOW
                return cp;
            }
        }

        // ---------------- 侧边栏 ----------------
        private void BuildSidebar()
        {
            _sidebar = new Panel();
            _sidebar.Dock = DockStyle.Left;
            _sidebar.Width = Theme.Sx(216);
            _sidebar.BackColor = Theme.Sidebar;
            _sidebar.Paint += SidebarPaint;
            Controls.Add(_sidebar);

            Panel logo = new Panel();
            logo.SetBounds(Theme.Sx(20), Theme.Sx(18), Theme.Sx(180), Theme.Sx(56));
            logo.BackColor = Color.Transparent;
            logo.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, Theme.Sx(6), Theme.Sx(44), Theme.Sx(44));
                using (LinearGradientBrush lb = new LinearGradientBrush(r, Theme.Accent, Color.FromArgb(24, 160, 120), 45f))
                {
                    using (GraphicsPath p = Theme.Round(r, 12))
                        g.FillPath(lb, p);
                }
                Theme.DrawStar(g, new Rectangle(Theme.Sx(12), Theme.Sx(16), Theme.Sx(20), Theme.Sx(20)), Color.FromArgb(10, 34, 22));
                TextRenderer.DrawText(g, "WiseClean", Theme.FontH2, Theme.Text,
                    new Rectangle(Theme.Sx(54), Theme.Sx(4), Theme.Sx(126), Theme.Sx(26)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, "C 盘智能清理", Theme.FontSmall, Theme.TextFaint,
                    new Rectangle(Theme.Sx(55), Theme.Sx(28), Theme.Sx(126), Theme.Sx(20)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            };
            logo.MouseDown += DragWindow;
            _sidebar.Controls.Add(logo);

            string[,] items = new string[,]
            {
                { "overview", "\uE80F", "概览" },
                { "junk", "\uE74D", "系统垃圾" },
                { "dup", "\uE8C8", "重复文件" },
                { "big", "\uE8A5", "大文件" },
                { "residue", "\uE7B8", "软件残留" },
                { "startup", "\uE768", "启动项" },
                { "history", "\uE81C", "清理记录" },
                { "settings", "\uE713", "设置" }
            };

            int y = Theme.Sx(92);
            for (int i = 0; i < items.GetLength(0); i++)
            {
                NavButton nb = new NavButton();
                nb.Glyph = items[i, 1];
                nb.Label = items[i, 2];
                nb.Tag = items[i, 0];
                nb.SetBounds(Theme.Sx(8), y, Theme.Sx(200), Theme.Sx(42));
                nb.Click += delegate(object s, EventArgs e)
                {
                    NavButton b = (NavButton)s;
                    GoTo((string)b.Tag);
                };
                _navs.Add(nb);
                _sidebar.Controls.Add(nb);
                y += Theme.Sx(46);
            }

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = Theme.Sx(96);
            footer.BackColor = Theme.Sidebar;
            footer.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(Theme.Sx(16), Theme.Sx(8), Theme.Sx(184), Theme.Sx(44));
                Theme.FillRound(g, r, 9, Theme.Card);
                bool adm = Util.IsAdmin();
                string glyph = adm ? "\uE73E" : "\uE7BA";
                Theme.DrawIcon(g, glyph, Theme.FontIcon, adm ? Theme.Accent : Theme.Warn,
                    new Rectangle(Theme.Sx(26), Theme.Sx(14), Theme.Sx(22), Theme.Sx(32)));
                TextRenderer.DrawText(g, adm ? "管理员权限" : "标准权限", Theme.FontSmall,
                    adm ? Theme.Accent : Theme.Warn, new Rectangle(Theme.Sx(50), Theme.Sx(12), Theme.Sx(140), Theme.Sx(18)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, adm ? "可清理系统文件" : "部分系统项目将跳过", Theme.FontSmall, Theme.TextFaint,
                    new Rectangle(Theme.Sx(50), Theme.Sx(28), Theme.Sx(144), Theme.Sx(18)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                TextRenderer.DrawText(g, "WiseClean v1.0  ·  纯本地运行", Theme.FontSmall, Theme.TextFaint,
                    new Rectangle(Theme.Sx(16), Theme.Sx(62), Theme.Sx(190), Theme.Sx(20)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            };
            footer.MouseDown += DragWindow;
            _sidebar.Controls.Add(footer);
        }

        private void SidebarPaint(object sender, PaintEventArgs e)
        {
            using (Pen p = new Pen(Theme.LineSoft, 1))
                e.Graphics.DrawLine(p, _sidebar.Width - 1, 0, _sidebar.Width - 1, _sidebar.Height);
        }

        // ---------------- 内容区 ----------------
        private void BuildContent()
        {
            _content = new Panel();
            _content.Dock = DockStyle.Fill;
            _content.BackColor = Theme.Bg;
            Controls.Add(_content);
            _content.BringToFront();
            _content.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.LineSoft, 1))
                    e.Graphics.DrawLine(p, 0, _header.Height - 1, _content.Width, _header.Height - 1);
            };

            _header = new Panel();
            _header.Dock = DockStyle.Top;
            _header.Height = Theme.Sx(92);
            _header.BackColor = Theme.Bg;
            _header.MouseDown += DragWindow;
            _header.Paint += HeaderPaint;
            _content.Controls.Add(_header);

            _lblTitle = new Label();
            _lblTitle.AutoSize = false;
            _lblTitle.Font = Theme.FontTitle;
            _lblTitle.ForeColor = Theme.Text;
            _lblTitle.BackColor = Color.Transparent;
            _lblTitle.SetBounds(Theme.Sx(32), Theme.Sx(18), Theme.Sx(460), Theme.Sx(40));
            _lblTitle.MouseDown += DragWindow;
            _header.Controls.Add(_lblTitle);

            _lblSub = new Label();
            _lblSub.AutoSize = false;
            _lblSub.Font = Theme.FontBase;
            _lblSub.ForeColor = Theme.TextDim;
            _lblSub.BackColor = Color.Transparent;
            _lblSub.SetBounds(Theme.Sx(34), Theme.Sx(56), Theme.Sx(520), Theme.Sx(24));
            _lblSub.MouseDown += DragWindow;
            _header.Controls.Add(_lblSub);

            _actions = new FlowLayoutPanel();
            _actions.FlowDirection = FlowDirection.RightToLeft;
            _actions.WrapContents = false;
            _actions.BackColor = Color.Transparent;
            _actions.AutoSize = false;
            _header.Controls.Add(_actions);

            BuildWindowButtons();

            _pageHost = new Panel();
            _pageHost.Dock = DockStyle.Fill;
            _pageHost.BackColor = Theme.Bg;
            _content.Controls.Add(_pageHost);
            _pageHost.BringToFront();
        }

        private void BuildWindowButtons()
        {
            IconButton min = new IconButton();
            min.Glyph = "\uE921";
            min.Size = new Size(Theme.Sx(38), Theme.Sx(30));
            min.Click += delegate { WindowState = FormWindowState.Minimized; };

            IconButton max = new IconButton();
            max.Glyph = "\uE922";
            max.Size = new Size(Theme.Sx(38), Theme.Sx(30));
            max.Click += delegate
            {
                WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            };

            IconButton close = new IconButton();
            close.Glyph = "\uE711";
            close.Size = new Size(Theme.Sx(38), Theme.Sx(30));
            close.DangerHover = true;
            close.Click += delegate { Close(); };

            min.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            max.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _header.Controls.Add(min);
            _header.Controls.Add(max);
            _header.Controls.Add(close);
            _windowButtons = new Control[] { min, max, close };

            _header.Resize += delegate { LayoutWindowButtons(); };
            LayoutWindowButtons();
        }

        private Control[] _windowButtons;

        private void LayoutWindowButtons()
        {
            if (_windowButtons == null) return;
            int x = _header.Width - 20 - 38 * 3;
            for (int i = 0; i < _windowButtons.Length; i++)
                _windowButtons[i].SetBounds(x + i * Theme.Sx(38), Theme.Sx(8), Theme.Sx(38), Theme.Sx(30));
            if (_actions != null)
            {
                _actions.SetBounds(Math.Max(Theme.Sx(200), _header.Width - Theme.Sx(20) - Theme.Sx(38) * 3 - Theme.Sx(520)), Theme.Sx(28), Theme.Sx(500), Theme.Sx(44));
                _actions.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            }
        }

        private void HeaderPaint(object sender, PaintEventArgs e)
        {
        }

        // ---------------- 页面 ----------------
        private void BuildPages()
        {
            AddPage(new OverviewPage(this));
            AddPage(new JunkPage(this));
            AddPage(new DupPage(this));
            AddPage(new BigPage(this));
            AddPage(new ResiduePage(this));
            AddPage(new StartupPage(this));
            AddPage(new HistoryPage(this));
            AddPage(new SettingsPage(this));
        }

        private void AddPage(PageBase p)
        {
            p.Visible = false;
            _pageHost.Controls.Add(p);
            _pages.Add(p);
            _pageMap[NavIdOf(p)] = p;
        }

        private string NavIdOf(PageBase p)
        {
            if (p is OverviewPage) return "overview";
            if (p is JunkPage) return "junk";
            if (p is DupPage) return "dup";
            if (p is BigPage) return "big";
            if (p is ResiduePage) return "residue";
            if (p is StartupPage) return "startup";
            if (p is HistoryPage) return "history";
            if (p is SettingsPage) return "settings";
            return p.GetType().Name;
        }

        public void GoTo(string id)
        {
            PageBase page;
            if (!_pageMap.TryGetValue(id, out page)) return;

            foreach (PageBase p in _pages) if (p != page) p.Visible = false;
            page.Visible = true;
            page.BringToFront();
            _current = id;

            foreach (NavButton nb in _navs) nb.Active = (string)nb.Tag == id;

            _lblTitle.Text = page.PageTitle;
            _lblSub.Text = page.PageSub;

            _actions.Controls.Clear();
            Control[] hs = page.HeaderActions;
            if (hs != null)
                for (int i = hs.Length - 1; i >= 0; i--)
                {
                    hs[i].Margin = new Padding(8, 0, 0, 0);
                    _actions.Controls.Add(hs[i]);
                }

            page.OnPageShown();
            Invalidate();
        }

        public void RefreshReport()
        {
            ReportChanged(this, EventArgs.Empty);
            foreach (PageBase p in _pages) p.OnReportUpdated();
        }

        // ---------------- 扫描 / 清理 ----------------
        public async void StartScan(bool silent)
        {
            if (Busy) return;
            CancellationToken token = BeginTask("正在智能扫描…", "正在分析系统缓存、临时文件与浏览器缓存");

            Progress<ScanProgress> prog = new Progress<ScanProgress>(delegate(ScanProgress sp)
            {
                UpdateOverlay(sp.Stage, sp.Detail, sp.FoundFiles, sp.FoundBytes, -1);
            });

            try
            {
                List<CategoryDef> defs = RuleBook.Build(S.ExtraScanRoots);
                ScanReport rep = await ScanEngine.ScanAsync(defs, prog, token);
                Report = rep;
                EndTask();
                RefreshReport();
                if (!silent && !token.IsCancellationRequested)
                {
                    if (rep.TotalSize > 0)
                        Dlg.Info(this, "扫描完成",
                            "共发现 " + rep.TotalFiles + " 个可清理文件，约 " + Util.Size(rep.TotalSize) + "。",
                            "已按安全等级分类，红色/橙色项目需要你确认后再清理。");
                    else
                        Dlg.Info(this, "扫描完成", "没有发现需要清理的垃圾文件，C 盘很干净。", null);
                }
            }
            catch (Exception ex)
            {
                EndTask();
                LogError("scan", ex);
                Dlg.Error(this, "扫描失败", "扫描过程中出现错误。", ex.GetType().Name + "：" + ex.Message);
            }
        }

        private CancellationTokenSource _cancelToken;

        public async void StartClean()
        {
            if (Busy) return;
            if (Report == null)
            {
                Dlg.Info(this, "还没有扫描", "请先执行一次扫描，再选择需要清理的项目。", null);
                return;
            }
            List<ScanItem> items = Report.CollectSelected();
            List<CategoryResult> specials = Report.CollectSpecialSelected();
            if (items.Count == 0 && specials.Count == 0)
            {
                Dlg.Info(this, "没有选中项目", "请至少勾选一个需要清理的分类或文件。", null);
                return;
            }

            long willFree = Report.SelectedSize();
            List<string> cats = new List<string>();
            foreach (CategoryResult r in Report.Categories)
                if (r.AnySelected) cats.Add(r.Def.Name);

            if (S.ConfirmBeforeClean)
            {
                string detail =
                    "将清理 " + items.Count + " 个文件，涉及：" + string.Join("、", cats.ToArray()) + "。\n" +
                    (S.CreateRestorePoint ? "清理前会尝试创建系统还原点作为保护。" : "当前未开启还原点保护。") +
                    "\n所有校验通过后才会删除，系统关键文件与个人文档不会被触碰。";
                bool ok = Dlg.Confirm(this, "确认清理",
                    "预计释放 " + Util.Size(willFree) + " 空间，是否继续？",
                    detail, "开始清理", false);
                if (!ok) return;
            }

            CancellationToken token = BeginTask("正在清理…", "安全校验中");
            bool cleaned = false;

            Progress<CleanProgress> prog = new Progress<CleanProgress>(delegate(CleanProgress cp)
            {
                string cur = cp.Current;
                if (cur != null && cur.Length > 46) cur = cur.Substring(0, 46) + "…";
                UpdateOverlay("正在清理…", cur, cp.Done, cp.Freed, cp.Total > 0 ? (double)cp.Done / cp.Total : -1);
            });

            CleanOptions opt = new CleanOptions();
            opt.CreateRestorePoint = S.CreateRestorePoint;
            opt.EmptyRecycleBin = true;

            try
            {
                CleanResult res = await CleanEngine.CleanAsync(items, specials, opt, prog, token);
                EndTask();

                HistoryRecord hr = new HistoryRecord();
                hr.Id = Guid.NewGuid().ToString("N");
                hr.Time = res.Started;
                hr.Freed = res.Freed;
                hr.FreeBefore = res.FreeBefore;
                hr.FreeAfter = res.FreeAfter;
                hr.Deleted = res.Deleted;
                hr.Failed = res.Failed;
                hr.Seconds = res.Duration.TotalSeconds;
                hr.Mode = "智能清理";
                hr.RestorePoint = res.RestorePointCreated;
                hr.Categories = cats;
                hr.Failures = new List<string>();
                for (int i = 0; i < res.Failures.Count && i < 40; i++) hr.Failures.Add(res.Failures[i]);
                HistoryStore.Append(hr);

                string detail = "本次释放 " + Util.Size(res.Freed) + "，删除 " + res.Deleted + " 个文件";
                if (res.Failed > 0) detail += "，" + res.Failed + " 个文件被占用或权限不足已跳过";
                detail += "。\n" + (string.IsNullOrEmpty(res.RestorePointMessage) ? "" : res.RestorePointMessage);

                Dlg.Info(this, "清理完成",
                    "C 盘可用空间：" + Util.Size(res.FreeBefore) + "  →  " + Util.Size(res.FreeAfter),
                    detail);

                cleaned = !token.IsCancellationRequested;
            }
            catch (Exception ex)
            {
                EndTask();
                LogError("clean", ex);
                Dlg.Error(this, "清理失败", "清理过程中出现错误。", ex.GetType().Name + "：" + ex.Message);
            }

            if (cleaned)
                BeginInvoke(new Action(delegate { StartScan(true); }));
        }

        // ---------------- 遮罩层 ----------------
        private Label _ovStage, _ovDetail, _ovStat;
        private SmoothBar _ovBar;
        private FlatButton _ovCancel;

        private void ShowOverlay(string title, string sub, bool cancellable)
        {
            if (_overlay == null)
            {
                _overlay = new Panel();
                _overlay.Dock = DockStyle.Fill;
                _overlay.BackColor = Color.FromArgb(14, 16, 20);
                _overlay.Paint += OverlayPaint;
                _content.Controls.Add(_overlay);
                _overlay.BringToFront();

                _ovStage = new Label();
                _ovStage.Font = Theme.FontH2;
                _ovStage.ForeColor = Theme.Text;
                _ovStage.BackColor = Color.Transparent;
                _overlay.Controls.Add(_ovStage);

                _ovDetail = new Label();
                _ovDetail.Font = Theme.FontSmall;
                _ovDetail.ForeColor = Theme.TextDim;
                _ovDetail.BackColor = Color.Transparent;
                _overlay.Controls.Add(_ovDetail);

                _ovBar = new SmoothBar();
                _ovBar.BackColor = Color.Transparent;
                _overlay.Controls.Add(_ovBar);

                _ovStat = new Label();
                _ovStat.Font = Theme.FontSmall;
                _ovStat.ForeColor = Theme.TextFaint;
                _ovStat.BackColor = Color.Transparent;
                _overlay.Controls.Add(_ovStat);

                _ovCancel = new FlatButton();
                _ovCancel.Text = "取消";
                _ovCancel.Variant = BtnVariant.Ghost;
                _ovCancel.Size = new Size(Theme.Sx(92), Theme.Sx(34));
                _ovCancel.Click += delegate { CancelCurrent(); };
                _overlay.Controls.Add(_ovCancel);

                _overlay.Resize += delegate { LayoutOverlay(); };
            }

            _ovStage.Text = title;
            _ovDetail.Text = sub;
            _ovBar.SetImmediate(0);
            _ovStat.Text = "";
            _ovCancel.Text = "取消";
            _ovCancel.Enabled = true;
            _ovCancel.Visible = cancellable;
            _overlay.Visible = true;
            _overlay.BringToFront();
            LayoutOverlay();
        }

        /// <summary>请求取消当前后台任务。</summary>
        public void CancelCurrent()        {
            if (_cancelToken != null)
            {
                try { _cancelToken.Cancel(); } catch { }
            }
            if (_ovCancel != null && _ovCancel.Visible)
            {
                _ovCancel.Enabled = false;
                _ovCancel.Text = "正在取消…";
                if (_ovStage != null) _ovStage.Text = "正在取消…";
            }
        }

        private void OverlayPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = Theme.Sx(560), h = Theme.Sx(200);
            Rectangle card = new Rectangle((_overlay.Width - w) / 2, (_overlay.Height - h) / 2, w, h);
            Theme.FillRound(g, card, 16, Theme.Card);
            Theme.StrokeRound(g, card, 16, Theme.Line, 1f);
        }

        private void LayoutOverlay()
        {
            if (_overlay == null || _ovStage == null) return;
            int w = Theme.Sx(560), h = Theme.Sx(200);
            int x = (_overlay.Width - w) / 2 + 32;
            int y = (_overlay.Height - h) / 2 + 26;
            _ovStage.SetBounds(x, y, w - Theme.Sx(64), Theme.Sx(30));
            _ovDetail.SetBounds(x, y + Theme.Sx(34), w - Theme.Sx(64), Theme.Sx(22));
            _ovBar.SetBounds(x, y + Theme.Sx(70), w - Theme.Sx(64), Theme.Sx(8));
            _ovStat.SetBounds(x, y + Theme.Sx(88), w - Theme.Sx(64), Theme.Sx(22));
            if (_ovCancel != null)
                _ovCancel.SetBounds(x + w - Theme.Sx(64) - Theme.Sx(92), y + Theme.Sx(122), Theme.Sx(92), Theme.Sx(34));
        }

        private void UpdateOverlay(string stage, string detail, int done, long bytes, double ratio)
        {
            if (_overlay == null || !_overlay.Visible) return;
            if (!string.IsNullOrEmpty(stage)) _ovStage.Text = stage;
            _ovDetail.Text = detail ?? string.Empty;
            if (ratio >= 0) _ovBar.Value = ratio;
            string s = "";
            if (done > 0) s += "已处理 " + done + " 项";
            if (bytes > 0) s += (s.Length > 0 ? "  ·  " : "") + Util.Size(bytes);
            _ovStat.Text = s;
            if (ratio < 0) _ovBar.Value = (Math.Abs(Environment.TickCount / 12 % 200 - 100) / 300.0 + 0.33);
        }

        private void HideOverlay()
        {
            if (_overlay != null) _overlay.Visible = false;
        }

        public void BusyStart(string title, string sub)
        {
            BeginTask(title, sub);
        }

        /// <summary>开始一个可取消的后台任务，返回取消令牌。</summary>
        public CancellationToken BeginTask(string title, string sub)
        {
            Busy = true;
            if (_cancelToken != null) { try { _cancelToken.Dispose(); } catch { } }
            _cancelToken = new CancellationTokenSource();
            ShowOverlay(title, sub, true);
            return _cancelToken.Token;
        }

        public void BusyUpdate(string stage, string detail, int done, long bytes, double ratio)
        {
            UpdateOverlay(stage, detail, done, bytes, ratio);
        }

        public void BusyEnd()
        {
            EndTask();
        }

        public Control OverlayControl { get { return _overlay; } }

        public PageBase Page(string id)
        {
            PageBase p;
            return _pageMap.TryGetValue(id, out p) ? p : null;
        }

        public void EndTask()
        {
            Busy = false;
            if (_cancelToken != null)
            {
                try { _cancelToken.Dispose(); } catch { }
                _cancelToken = null;
            }
            HideOverlay();
        }

        public void LogError(string tag, Exception ex)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppPaths.LogDir, "error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + tag + "] " + ex + "\r\n\r\n");
            }
            catch { }
        }

        // ---------------- 窗口交互 ----------------
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (WindowState == FormWindowState.Maximized) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }

        private void ResizeWindow(object sender, MouseEventArgs e) { }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Maximized)
            {
                Region = null;
            }
            else
            {
                try
                {
                    using (GraphicsPath p = Theme.Round(new Rectangle(0, 0, Width, Height), 14))
                        Region = new Region(p);
                }
                catch { }
            }
        }

        protected override void WndProc(ref Message m)
        {
            // 窗口被移动到另一块不同缩放比例的显示器时，重新按新 DPI 适配
            if (m.Msg == 0x02E0 && !SmokeMode)
            {
                uint dpi = GetDpiForWindow(Handle);
                float f = Math.Max(0.8f, (float)dpi / 96f);
                if (Math.Abs(f - Theme.S) > 0.02f)
                {
                    Theme.S = f;
                    ClientSize = new Size(Theme.Sx(1220), Theme.Sx(780));
                    MinimumSize = new Size(Theme.Sx(1060), Theme.Sx(700));
                    ApplyScale();
                }
                base.WndProc(ref m);
                return;
            }

            if (m.Msg == 0x84 && WindowState == FormWindowState.Normal)
            {
                base.WndProc(ref m);
                Point p = new Point((short)(m.LParam.ToInt32() & 0xFFFF), (short)((m.LParam.ToInt32() >> 16) & 0xFFFF));
                Point cp = PointToClient(p);
                const int G = 6;
                bool left = cp.X <= G, right = cp.X >= ClientSize.Width - G;
                bool top = cp.Y <= G, bottom = cp.Y >= ClientSize.Height - G;
                if (left && top) m.Result = (IntPtr)13;
                else if (right && top) m.Result = (IntPtr)14;
                else if (left && bottom) m.Result = (IntPtr)16;
                else if (right && bottom) m.Result = (IntPtr)17;
                else if (left) m.Result = (IntPtr)10;
                else if (right) m.Result = (IntPtr)11;
                else if (top) m.Result = (IntPtr)12;
                else if (bottom) m.Result = (IntPtr)15;
                return;
            }
            base.WndProc(ref m);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            LayoutWindowButtons();

            if (!Util.IsAdmin() && S.AutoElevate && !SmokeMode)
            {
                bool go = Dlg.Confirm(this, "需要管理员权限",
                    "清理 Windows 更新残留、系统日志等系统级文件需要管理员权限。",
                    "你可以继续以标准权限使用（部分系统项目会被自动跳过），也可以立即以管理员身份重新启动。",
                    "以管理员重启", false);
                if (go)
                {
                    Util.RestartAsAdmin("--elevated");
                    Application.Exit();
                    return;
                }
            }

            // 启动即静默扫描
            if (!SmokeMode)
                BeginInvoke(new Action(delegate { StartScan(true); }));
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (SmokeMode) { base.OnFormClosing(e); return; }
            if (Busy)
            {
                bool ok = Dlg.Confirm(this, "正在处理中", "当前仍有任务在进行，确定要退出吗？", null, "仍然退出", true);
                if (!ok) { e.Cancel = true; return; }
            }
            S.Save();
            base.OnFormClosing(e);
        }
    }
}
