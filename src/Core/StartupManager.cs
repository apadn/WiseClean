using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Xml;
using Microsoft.Win32;

namespace WiseClean.Core
{
    internal sealed class StartupItem
    {
        public string Name = string.Empty;
        public string Command = string.Empty;
        public string Location = string.Empty;
        public string SourceType = string.Empty;
        public bool Enabled = true;
        public bool CanToggle = true;
        public bool Missing;
        public string FilePath = string.Empty;
        public string Publisher = string.Empty;
        public string Hive = string.Empty;
        public string KeyPath = string.Empty;
        public string ValueName = string.Empty;
        public string BackupId = string.Empty;
    }

    /// <summary>开机启动项管理：注册表 Run / 启动文件夹 / 自定义计划任务。</summary>
    internal static class StartupManager
    {
        private const string BackupRoot = @"Software\WiseClean\StartupBackup";

        public static List<StartupItem> Load()
        {
            List<StartupItem> list = new List<StartupItem>();

            ReadRunKey(list, RegistryHive.CurrentUser, RegistryView.Default,
                @"Software\Microsoft\Windows\CurrentVersion\Run", "当前用户");
            ReadRunKey(list, RegistryHive.CurrentUser, RegistryView.Default,
                @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "当前用户(仅一次)");
            ReadRunKey(list, RegistryHive.LocalMachine, RegistryView.Registry64,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "所有用户");
            ReadRunKey(list, RegistryHive.LocalMachine, RegistryView.Registry32,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "所有用户(32位)");
            ReadRunKey(list, RegistryHive.LocalMachine, RegistryView.Registry64,
                @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Run", "所有用户(32位)");

            ReadStartupFolder(list, Util.Normalize("%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\Startup"), "启动文件夹(当前用户)");
            ReadStartupFolder(list, Util.Normalize("%ProgramData%\\Microsoft\\Windows\\Start Menu\\Programs\\Startup"), "启动文件夹(所有用户)");

            ReadDisabled(list);
            ReadScheduledTasks(list);

            for (int i = 0; i < list.Count; i++)
            {
                StartupItem it = list[i];
                it.FilePath = Util.ExeFromCommand(it.Command);
                if (!string.IsNullOrEmpty(it.FilePath))
                {
                    try
                    {
                        if (!File.Exists(it.FilePath)) it.Missing = true;
                        else
                        {
                            FileVersionInfo vi = FileVersionInfo.GetVersionInfo(it.FilePath);
                            it.Publisher = vi.CompanyName;
                        }
                    }
                    catch { }
                }
            }
            return list;
        }

        private static RegistryKey Open(RegistryHive hive, RegistryView view, string path, bool writable)
        {
            try
            {
                RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view);
                return baseKey.OpenSubKey(path, writable);
            }
            catch { return null; }
        }

        private static void ReadRunKey(List<StartupItem> list, RegistryHive hive, RegistryView view, string path, string label)
        {
            try
            {
                using (RegistryKey k = Open(hive, view, path, false))
                {
                    if (k == null) return;
                    string[] names = k.GetValueNames();
                    foreach (string n in names)
                    {
                        if (string.IsNullOrEmpty(n)) continue;
                        object v = k.GetValue(n);
                        if (v == null) continue;
                        StartupItem it = new StartupItem();
                        it.Name = n;
                        it.Command = v.ToString();
                        it.Location = label + " · Run";
                        it.SourceType = "注册表";
                        it.Enabled = true;
                        it.Hive = hive == RegistryHive.LocalMachine ? "HKLM" : "HKCU";
                        it.KeyPath = path;
                        it.ValueName = n;
                        it.BackupId = MakeId(it.Hive, path, n);
                        list.Add(it);
                    }
                }
            }
            catch { }
        }

        private static void ReadStartupFolder(List<StartupItem> list, string dir, string label)
        {
            try
            {
                if (!Directory.Exists(dir)) return;
                string[] files = Directory.GetFiles(dir);
                foreach (string f in files)
                {
                    string name = Path.GetFileName(f);
                    if (name.StartsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    if (name.StartsWith("~$", StringComparison.Ordinal)) continue;
                    bool disabled = name.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
                    string baseName = disabled ? name.Substring(0, name.Length - 9) : name;
                    if (baseName.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) == false &&
                        baseName.EndsWith(".url", StringComparison.OrdinalIgnoreCase) == false &&
                        baseName.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) == false &&
                        baseName.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) == false &&
                        baseName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == false) continue;

                    StartupItem it = new StartupItem();
                    it.Name = Path.GetFileNameWithoutExtension(baseName);
                    it.Command = f;
                    it.Location = label;
                    it.SourceType = "启动文件夹";
                    it.Enabled = true;
                    it.Hive = "FILE";
                    it.KeyPath = f;
                    it.ValueName = name;
                    it.BackupId = MakeId("FILE", f, name);
                    it.Enabled = !disabled;
                    list.Add(it);
                }
            }
            catch { }
        }

        private static void ReadDisabled(List<StartupItem> list)
        {
            try
            {
                using (RegistryKey k = Open(RegistryHive.CurrentUser, RegistryView.Default, BackupRoot, false))
                {
                    if (k == null) return;
                    string[] names = k.GetValueNames();
                    foreach (string n in names)
                    {
                        object v = k.GetValue(n);
                        if (v == null) continue;
                        string[] parts = Encoding.UTF8.GetString(Convert.FromBase64String(DecodeName(n))).Split('|');
                        if (parts.Length < 3) continue;
                        StartupItem it = new StartupItem();
                        it.Name = parts[2];
                        it.Command = v.ToString();
                        it.Enabled = false;
                        it.CanToggle = true;
                        it.Hive = parts[0];
                        it.KeyPath = parts[1];
                        it.ValueName = parts[2];
                        it.BackupId = parts[0] + "|" + parts[1] + "|" + parts[2];
                        if (parts[0] == "FILE") { it.SourceType = "启动文件夹"; it.Location = "已禁用"; }
                        else { it.SourceType = "注册表"; it.Location = "已禁用 · Run"; }
                        list.Add(it);
                    }
                }
            }
            catch { }
        }

        private static string EncodeName(string id)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(id)).Replace("=", "_");
        }

        private static string DecodeName(string encoded)
        {
            return encoded.Replace("_", "=");
        }

        private static string MakeId(string hive, string path, string value)
        {
            return hive + "|" + path + "|" + value;
        }

        private static void ReadScheduledTasks(List<StartupItem> list)
        {
            try
            {
                string dir = Util.Normalize("%SystemRoot%\\System32\\Tasks");
                if (!Directory.Exists(dir)) return;
                string[] files = Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly);
                int added = 0;
                foreach (string f in files)
                {
                    if (added >= 40) break;
                    string name = Path.GetFileName(f);
                    if (name.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        XmlDocument doc = new XmlDocument();
                        doc.XmlResolver = null;
                        doc.Load(f);
                        XmlNode cmd = doc.SelectSingleNode("//*[local-name()='Command']");
                        if (cmd == null) continue;
                        StartupItem it = new StartupItem();
                        it.Name = name;
                        it.Command = cmd.InnerText;
                        it.Location = "计划任务";
                        it.SourceType = "计划任务";
                        it.Enabled = true;
                        it.CanToggle = false;
                        it.Hive = "TASK";
                        it.KeyPath = f;
                        list.Add(it);
                        added++;
                    }
                    catch { }
                }
            }
            catch { }
        }

        public static bool Disable(StartupItem it, out string error)
        {
            error = null;
            try
            {
                if (it.Hive == "FILE")
                {
                    string src = it.KeyPath;
                    if (!File.Exists(src)) { error = "文件不存在"; return false; }
                    File.Move(src, src + ".disabled");
                    return true;
                }
                if (it.Hive == "TASK") { error = "计划任务请在任务计划程序中禁用"; return false; }

                RegistryHive hive = it.Hive == "HKLM" ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
                RegistryView view = it.Hive == "HKLM" ? RegistryView.Registry64 : RegistryView.Default;
                if (it.KeyPath.IndexOf("Wow6432Node", StringComparison.OrdinalIgnoreCase) >= 0) view = RegistryView.Registry32;

                object value = null;
                using (RegistryKey k = Open(hive, view, it.KeyPath, false))
                {
                    if (k == null) { error = "无法打开注册表项"; return false; }
                    value = k.GetValue(it.ValueName);
                }
                if (value == null) { error = "启动项不存在"; return false; }

                // 备份到自己的键
                using (RegistryKey bk = Registry.CurrentUser.CreateSubKey(BackupRoot))
                {
                    bk.SetValue(EncodeName(it.BackupId), value.ToString());
                }

                // 从 Run 中删除
                using (RegistryKey k = Open(hive, view, it.KeyPath, true))
                {
                    if (k == null) { error = "无写入权限（需要管理员）"; return false; }
                    k.DeleteValue(it.ValueName, false);
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool Enable(StartupItem it, out string error)
        {
            error = null;
            try
            {
                if (it.Hive == "FILE")
                {
                    string p = it.KeyPath;
                    if (p.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))
                    {
                        string target = p.Substring(0, p.Length - 9);
                        if (File.Exists(target)) { error = "目标文件已存在"; return false; }
                        File.Move(p, target);
                        return true;
                    }
                    { error = "文件不存在"; return false; }
                }

                string[] parts = it.BackupId.Split('|');
                if (parts.Length < 3) { error = "备份信息无效"; return false; }

                RegistryHive hive = parts[0] == "HKLM" ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
                RegistryView view = parts[0] == "HKLM" ? RegistryView.Registry64 : RegistryView.Default;
                if (parts[1].IndexOf("Wow6432Node", StringComparison.OrdinalIgnoreCase) >= 0) view = RegistryView.Registry32;

                string value = null;
                using (RegistryKey bk = Open(RegistryHive.CurrentUser, RegistryView.Default, BackupRoot, false))
                {
                    if (bk != null)
                    {
                        object v = bk.GetValue(EncodeName(it.BackupId));
                        if (v != null) value = v.ToString();
                    }
                }
                if (value == null) { error = "找不到备份的命令"; return false; }

                using (RegistryKey k = Open(hive, view, parts[1], true))
                {
                    if (k == null) { error = "无写入权限（需要管理员）"; return false; }
                    k.SetValue(parts[2], value);
                }

                using (RegistryKey bk = Open(RegistryHive.CurrentUser, RegistryView.Default, BackupRoot, true))
                {
                    if (bk != null) bk.DeleteValue(EncodeName(it.BackupId), false);
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
