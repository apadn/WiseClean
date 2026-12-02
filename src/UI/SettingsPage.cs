using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using WiseClean.Core;

namespace WiseClean.UI
{
    internal sealed class SettingsPage : PageBase
    {
        private ScrollView _scroll;
        private Card _protectCard, _behaviorCard, _rootCard, _aboutCard;
        private Toggle _togRestore, _togConfirm, _togAdmin;
        private ListBox _rootList;
        private FlatButton _addRoot, _removeRoot, _openData, _enableSR;
        private Label _srState, _adminState, _about;
        private FlatButton _clearHist;

        public override string PageTitle { get { return "设置"; } }
        public override string PageSub { get { return "安全保护、权限与个性化选项"; } }

        public SettingsPage(MainForm host) : base(host)
        {
            _scroll = new ScrollView();
            _scroll.Dock = DockStyle.Fill;
            Controls.Add(_scroll);
            _scroll.Resize += delegate { LayoutAll(); };

            BuildProtect();
            BuildBehavior();
            BuildRoots();
            BuildAbout();

            _scroll.HookWheel(_scroll.Content);
            LoadValues();
        }

        private Label MakeLabel(Card parent, string text, Font font, Color color, int x, int y, int w, int h)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = font;
            l.ForeColor = color;
            l.BackColor = parent.Fill;
            l.AutoSize = false;
            l.SetBounds(x, y, w, h);
            l.TextAlign = ContentAlignment.MiddleLeft;
            parent.Controls.Add(l);
            return l;
        }

        private void BuildProtect()
        {
            _protectCard = new Card();
            _protectCard.Height = Theme.Sx(232);
            _scroll.Content.Controls.Add(_protectCard);

            MakeLabel(_protectCard, "清理保护", Theme.FontH3, Theme.Text, Theme.Sx(24), Theme.Sx(16), Theme.Sx(300), Theme.Sx(26));
            MakeLabel(_protectCard, "清理前创建系统还原点", Theme.FontBase, Theme.Text, Theme.Sx(24), Theme.Sx(58), Theme.Sx(340), Theme.Sx(24));
            MakeLabel(_protectCard, "开启后，每次清理前会尝试创建还原点，出问题可回滚（需管理员权限与系统保护已开启）",
                Theme.FontSmall, Theme.TextFaint, Theme.Sx(24), Theme.Sx(82), Theme.Sx(620), Theme.Sx(20));

            _togRestore = new Toggle();
            _togRestore.BackColor = _protectCard.Fill;
            _protectCard.Controls.Add(_togRestore);
            _togRestore.SetBounds(Theme.Sx(800), Theme.Sx(60), Theme.Sx(44), Theme.Sx(24));
            _togRestore.CheckedChanged += delegate
            {
                Host.S.CreateRestorePoint = _togRestore.Checked;
                Host.S.Save();
            };

            _srState = MakeLabel(_protectCard, "", Theme.FontSmall, Theme.TextDim, Theme.Sx(24), Theme.Sx(120), Theme.Sx(620), Theme.Sx(22));

            _enableSR = new FlatButton();
            _enableSR.Text = "开启系统保护";
            _enableSR.Variant = BtnVariant.Ghost;
            _enableSR.Size = new Size(Theme.Sx(140), Theme.Sx(36));
            _enableSR.Click += delegate
            {
                RestorePointResult r = RestorePoint.Enable("C:\\");
                Dlg.Info(this, r.Success ? "已开启" : "未能开启", r.Message,
                    r.Success ? null : "也可以在「此电脑 → 属性 → 系统保护」中手动开启。");
                RefreshStates();
            };
            _protectCard.Controls.Add(_enableSR);

            MakeLabel(_protectCard, "清理完成后会自动刷新扫描结果，已删除的文件不会再次出现。",
                Theme.FontSmall, Theme.TextFaint, Theme.Sx(24), Theme.Sx(176), Theme.Sx(700), Theme.Sx(22));
        }

        private void BuildBehavior()
        {
            _behaviorCard = new Card();
            _behaviorCard.Height = Theme.Sx(196);
            _scroll.Content.Controls.Add(_behaviorCard);

            MakeLabel(_behaviorCard, "清理行为", Theme.FontH3, Theme.Text, Theme.Sx(24), Theme.Sx(16), Theme.Sx(300), Theme.Sx(26));

            MakeLabel(_behaviorCard, "清理前二次确认", Theme.FontBase, Theme.Text, Theme.Sx(24), Theme.Sx(58), Theme.Sx(340), Theme.Sx(24));
            MakeLabel(_behaviorCard, "执行清理前弹出确认窗口，展示将释放的空间与涉及分类",
                Theme.FontSmall, Theme.TextFaint, Theme.Sx(24), Theme.Sx(82), Theme.Sx(620), Theme.Sx(20));
            _togConfirm = new Toggle();
            _togConfirm.BackColor = _behaviorCard.Fill;
            _behaviorCard.Controls.Add(_togConfirm);
            _togConfirm.SetBounds(Theme.Sx(800), Theme.Sx(60), Theme.Sx(44), Theme.Sx(24));
            _togConfirm.CheckedChanged += delegate
            {
                Host.S.ConfirmBeforeClean = _togConfirm.Checked;
                Host.S.Save();
            };

            MakeLabel(_behaviorCard, "启动时自动申请管理员权限", Theme.FontBase, Theme.Text, Theme.Sx(24), Theme.Sx(124), Theme.Sx(340), Theme.Sx(24));
            MakeLabel(_behaviorCard, "未提权时部分系统级清理将被跳过，修改后下次启动生效",
                Theme.FontSmall, Theme.TextFaint, Theme.Sx(24), Theme.Sx(148), Theme.Sx(620), Theme.Sx(20));
            _togAdmin = new Toggle();
            _togAdmin.BackColor = _behaviorCard.Fill;
            _behaviorCard.Controls.Add(_togAdmin);
            _togAdmin.SetBounds(Theme.Sx(800), Theme.Sx(126), Theme.Sx(44), Theme.Sx(24));
            _togAdmin.CheckedChanged += delegate
            {
                Host.S.AutoElevate = _togAdmin.Checked;
                Host.S.Save();
            };
        }

        private void BuildRoots()
        {
            _rootCard = new Card();
            _rootCard.Height = Theme.Sx(268);
            _scroll.Content.Controls.Add(_rootCard);

            MakeLabel(_rootCard, "自定义扫描目录", Theme.FontH3, Theme.Text, Theme.Sx(24), Theme.Sx(16), Theme.Sx(300), Theme.Sx(26));
            MakeLabel(_rootCard, "添加你希望额外扫描的目录，程序只会清理其中的临时文件、日志与备份文件",
                Theme.FontSmall, Theme.TextFaint, Theme.Sx(24), Theme.Sx(44), Theme.Sx(640), Theme.Sx(20));

            _rootList = new ListBox();
            _rootList.BorderStyle = BorderStyle.None;
            _rootList.BackColor = Color.FromArgb(18, 21, 26);
            _rootList.ForeColor = Theme.Text;
            _rootList.Font = Theme.FontBase;
            _rootList.ItemHeight = Theme.Sx(24);
            _rootCard.Controls.Add(_rootList);

            _addRoot = new FlatButton();
            _addRoot.Text = "添加目录";
            _addRoot.Variant = BtnVariant.Ghost;
            _addRoot.Size = new Size(Theme.Sx(112), Theme.Sx(36));
            _addRoot.Click += delegate
            {
                using (FolderBrowserDialog f = new FolderBrowserDialog())
                {
                    f.Description = "选择要额外扫描的目录";
                    if (f.ShowDialog(this) != DialogResult.OK) return;
                    string p = f.SelectedPath;
                    if (Host.S.ExtraScanRoots.Contains(p)) return;
                    if (Guard.IsProtectedRoot(p))
                    {
                        Dlg.Info(this, "不能添加", "该目录属于受保护的系统目录，无法加入扫描范围。", p);
                        return;
                    }
                    Host.S.ExtraScanRoots.Add(p);
                    Host.S.Save();
                    LoadValues();
                }
            };
            _rootCard.Controls.Add(_addRoot);

            _removeRoot = new FlatButton();
            _removeRoot.Text = "移除选中";
            _removeRoot.Variant = BtnVariant.Ghost;
            _removeRoot.Size = new Size(Theme.Sx(112), Theme.Sx(36));
            _removeRoot.Click += delegate
            {
                if (_rootList.SelectedIndex < 0) return;
                Host.S.ExtraScanRoots.RemoveAt(_rootList.SelectedIndex);
                Host.S.Save();
                LoadValues();
            };
            _rootCard.Controls.Add(_removeRoot);
        }

        private void BuildAbout()
        {
            _aboutCard = new Card();
            _aboutCard.Height = Theme.Sx(236);
            _scroll.Content.Controls.Add(_aboutCard);

            MakeLabel(_aboutCard, "数据与关于", Theme.FontH3, Theme.Text, Theme.Sx(24), Theme.Sx(16), Theme.Sx(300), Theme.Sx(26));
            _about = MakeLabel(_aboutCard, "", Theme.FontSmall, Theme.TextDim, Theme.Sx(24), Theme.Sx(52), Theme.Sx(860), Theme.Sx(110));
            _about.TextAlign = ContentAlignment.TopLeft;

            _openData = new FlatButton();
            _openData.Text = "打开数据目录";
            _openData.Variant = BtnVariant.Ghost;
            _openData.Size = new Size(Theme.Sx(140), Theme.Sx(36));
            _openData.Click += delegate { Util.OpenInExplorer(AppPaths.BaseDir, false); };
            _aboutCard.Controls.Add(_openData);

            FlatButton clr = new FlatButton();
            clr.Text = "清空全部记录";
            clr.Variant = BtnVariant.Ghost;
            clr.Size = new Size(Theme.Sx(140), Theme.Sx(36));
            clr.Click += delegate
            {
                if (!Dlg.Confirm(this, "清空记录", "确定清空全部清理记录吗？", null, "清空", true)) return;
                HistoryStore.Clear();
            };
            _aboutCard.Controls.Add(clr);
            _clearHist = clr;
        }

        private void LoadValues()
        {
            _togRestore.Checked = Host.S.CreateRestorePoint;
            _togConfirm.Checked = Host.S.ConfirmBeforeClean;
            _togAdmin.Checked = Host.S.AutoElevate;

            _rootList.Items.Clear();
            foreach (string p in Host.S.ExtraScanRoots) _rootList.Items.Add(p);
            if (_rootList.Items.Count == 0) _rootList.Items.Add("（尚未添加自定义目录）");

            RefreshStates();

            string text =
                "WiseClean v1.0  ·  本工具完全在本地运行，不联网、不上传任何数据。\n" +
                "数据目录：" + AppPaths.BaseDir + "\n" +
                "安全机制：白名单根目录 + 系统关键目录黑名单 + 关键文件名黑名单 + 符号链接跳过 + 删除前逐项校验。\n" +
                "个人文档（文档 / 桌面 / 图片 / 视频 / 音乐 / OneDrive）与系统目录永远不会被自动清理。";
            _about.Text = text;
        }

        private void RefreshStates()
        {
            bool sr = RestorePoint.IsProtectionEnabled();
            _srState.Text = "当前系统保护状态：" + (sr ? "已开启" : "未开启（清理前将无法创建还原点）");
            _srState.ForeColor = sr ? Theme.Accent : Theme.Warn;
            if (_enableSR != null) _enableSR.Visible = !sr;
        }

        private void LayoutAll()
        {
            int pad = Theme.Sx(28);
            int w = _scroll.ClientSize.Width - pad * 2;
            if (w < 500) w = 500;
            int y = Theme.Sx(4);
            int gap = Theme.Sx(16);

            _protectCard.SetBounds(pad, y, w, Theme.Sx(232)); y += Theme.Sx(232) + gap;
            _behaviorCard.SetBounds(pad, y, w, Theme.Sx(196)); y += Theme.Sx(196) + gap;
            _rootCard.SetBounds(pad, y, w, Theme.Sx(268)); y += Theme.Sx(268) + gap;
            _aboutCard.SetBounds(pad, y, w, Theme.Sx(236)); y += Theme.Sx(236) + Theme.Sx(24);

            _scroll.Content.Width = _scroll.ClientSize.Width;
            _scroll.Content.Height = y;

            _togRestore.Left = _protectCard.Width - Theme.Sx(70);
            _enableSR.Location = new Point(Theme.Sx(24), Theme.Sx(146));
            _enableSR.Visible = !RestorePoint.IsProtectionEnabled();

            _rootList.SetBounds(Theme.Sx(24), Theme.Sx(74), _rootCard.Width - Theme.Sx(48) - Theme.Sx(128), Theme.Sx(160));
            _addRoot.Location = new Point(_rootCard.Width - Theme.Sx(128), Theme.Sx(74));
            _removeRoot.Location = new Point(_rootCard.Width - Theme.Sx(128), Theme.Sx(118));

            _openData.Location = new Point(Theme.Sx(24), Theme.Sx(170));
            if (_clearHist != null) _clearHist.Location = new Point(Theme.Sx(24) + Theme.Sx(152), Theme.Sx(170));
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutAll();
        }
    }
}
