using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace WiseClean.Core
{
    internal sealed class InstalledApp
    {
        public string Name = string.Empty;
        public string Publisher = string.Empty;
        public string Version = string.Empty;
        public string InstallLocation = string.Empty;
        public string Uninstall = string.Empty;
        public string DisplayIcon = string.Empty;
        public string Hive = string.Empty;
        public string KeyPath = string.Empty;
        public bool LocationValid;
    }

    internal sealed class ResidueItem
    {
        public string Kind = "注册表";
        public string Title = string.Empty;
        public string Detail = string.Empty;
        public string Path = string.Empty;
        public long Size;
        public RiskLevel Risk = RiskLevel.High;
        public bool Selected;
        public string Hive = string.Empty;
        public string KeyPath = string.Empty;
        public bool CanDelete = true;
    }

    internal static class ResidueManager
    {
        private static readonly string[] UninstallKeys = new string[]
        {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
        };

        public static List<InstalledApp> LoadApps()
        {
            List<InstalledApp> list = new List<InstalledApp>();
            Collect(list, RegistryHive.LocalMachine, RegistryView.Registry64, "HKLM");
            Collect(list, RegistryHive.LocalMachine, RegistryView.Registry32, "HKLM");
            Collect(list, RegistryHive.CurrentUser, RegistryView.Default, "HKCU");
            return list;
        }

        private static void Collect(List<InstalledApp> list, RegistryHive hive, RegistryView view, string hiveName)
        {
            foreach (string basePath in UninstallKeys)
            {
                try
                {
                    using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                    using (RegistryKey root = baseKey.OpenSubKey(basePath, false))
                    {
                        if (root == null) continue;
                        foreach (string sub in root.GetSubKeyNames())
                        {
                            try
                            {
                                using (RegistryKey k = root.OpenSubKey(sub, false))
                                {
                                    if (k == null) continue;
                                    object sc = k.GetValue("SystemComponent");
                                    if (sc != null && Convert.ToInt32(sc) == 1) continue;
                                    string name = k.GetValue("DisplayName") as string;
                                    if (string.IsNullOrWhiteSpace(name)) continue;
                                    if (name.StartsWith("KB", StringComparison.OrdinalIgnoreCase) && name.Length < 10) continue;

                                    InstalledApp app = new InstalledApp();
                                    app.Name = name.Trim();
                                    app.Publisher = (k.GetValue("Publisher") as string ?? string.Empty).Trim();
                                    app.Version = (k.GetValue("DisplayVersion") as string ?? string.Empty).Trim();
                                    app.InstallLocation = Normalize((k.GetValue("InstallLocation") as string ?? string.Empty).Trim());
                                    app.Uninstall = (k.GetValue("UninstallString") as string ?? string.Empty);
                                    app.DisplayIcon = (k.GetValue("DisplayIcon") as string ?? string.Empty).Trim();
                                    app.Hive = hiveName;
                                    app.KeyPath = basePath + "\\" + sub;

                                    bool ok = false;
                                    if (!string.IsNullOrEmpty(app.InstallLocation) && Directory.Exists(app.InstallLocation)) ok = true;
                                    string icon = IconPath(app.DisplayIcon);
                                    if (!ok && !string.IsNullOrEmpty(icon) && File.Exists(icon)) ok = true;
                                    string exe = Util.ExeFromCommand(app.Uninstall);
                                    if (!ok && !string.IsNullOrEmpty(exe) && File.Exists(Util.Env(exe))) ok = true;
                                    app.LocationValid = ok;

                                    list.Add(app);
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }
        }

        private static string IconPath(string displayIcon)
        {
            if (string.IsNullOrEmpty(displayIcon)) return string.Empty;
            string p = displayIcon;
            int comma = p.LastIndexOf(',');
            if (comma > 2) p = p.Substring(0, comma);
            p = p.Trim().Trim('"');
            return Util.Env(p);
        }

        private static string Normalize(string p)
        {
            if (string.IsNullOrEmpty(p)) return string.Empty;
            p = Util.Env(p.Trim().Trim('"'));
            try { return Path.GetFullPath(p); } catch { return p; }
        }

        private static readonly string[] KnownVendors = new string[]
        {
            "microsoft", "windows", "google", "mozilla", "tencent", "adobe", "oracle", "intel",
            "nvidia", "amd", "realtek", "apple", "dropbox", "steam", "valve",
            "common files", "temp", "packages", "connecteddevicesplatform", "comms",
            "programs", "d3dscache", "publisher"
        };

        private static bool IsKnownVendor(string folder)
        {
            string f = folder.ToLowerInvariant();
            foreach (string v in KnownVendors) if (f == v || f.StartsWith(v)) return true;
            return false;
        }

        public static Task<List<ResidueItem>> AnalyzeAsync(IProgress<string> progress, CancellationToken ct)
        {
            return Task.Run<List<ResidueItem>>(delegate
            {
                List<ResidueItem> result = new List<ResidueItem>();
                if (progress != null) progress.Report("正在读取已安装软件列表...");
                List<InstalledApp> apps = LoadApps();

                HashSet<string> installedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<InstalledApp> orphans = new List<InstalledApp>();
                foreach (InstalledApp a in apps)
                {
                    installedNames.Add(a.Name);
                    if (!a.LocationValid && !string.IsNullOrEmpty(a.InstallLocation))
                        orphans.Add(a);
                }

                if (progress != null) progress.Report("正在检查注册表残留项...");
                foreach (InstalledApp a in orphans)
                {
                    ResidueItem it = new ResidueItem();
                    it.Kind = "注册表";
                    it.Title = a.Name;
                    it.Detail = "安装目录已不存在：" + a.InstallLocation;
                    it.Path = a.Hive + "\\" + a.KeyPath;
                    it.Hive = a.Hive;
                    it.KeyPath = a.KeyPath;
                    it.Risk = RiskLevel.Medium;
                    it.CanDelete = true;
                    result.Add(it);
                }

                if (progress != null) progress.Report("正在扫描 AppData 中的残留目录...");
                string[] dirs = new string[]
                {
                    Util.Normalize("%LOCALAPPDATA%"),
                    Util.Normalize("%APPDATA%"),
                    Util.Normalize("%ProgramData%")
                };

                HashSet<string> seenFolder = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (InstalledApp a in orphans)
                {
                    if (ct.IsCancellationRequested) break;
                    string token = FirstToken(a.Name);
                    string pub = (a.Publisher ?? string.Empty).ToLowerInvariant();
                    foreach (string root in dirs)
                    {
                        if (!Directory.Exists(root)) continue;
                        string[] subs;
                        try { subs = Directory.GetDirectories(root); } catch { continue; }
                        foreach (string sub in subs)
                        {
                            if (ct.IsCancellationRequested) break;
                            string fn = Path.GetFileName(sub);
                            if (IsKnownVendor(fn)) continue;
                            string fl = fn.ToLowerInvariant();
                            bool match = false;
                            if (!string.IsNullOrEmpty(token) && token.Length >= 4 && fl.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0) match = true;
                            if (!match && pub.Length >= 5 && fl.IndexOf(pub, StringComparison.OrdinalIgnoreCase) >= 0) match = true;
                            if (!match) continue;
                            if (!seenFolder.Add(sub)) continue;

                            ResidueItem it = new ResidueItem();
                            it.Kind = "残留目录";
                            it.Title = fn;
                            it.Detail = "疑似「" + a.Name + "」卸载后遗留的配置/缓存目录";
                            it.Path = sub;
                            it.Size = Util.DirSizeQuiet(sub);
                            it.Risk = RiskLevel.High;
                            it.CanDelete = true;
                            result.Add(it);
                        }
                    }
                }

                if (progress != null) progress.Report("正在分析其他疑似残留...");
                foreach (string root in dirs)
                {
                    if (!Directory.Exists(root)) continue;
                    string[] subs;
                    try { subs = Directory.GetDirectories(root); } catch { continue; }
                    foreach (string sub in subs)
                    {
                        if (ct.IsCancellationRequested) break;
                        string fn = Path.GetFileName(sub);
                        if (IsKnownVendor(fn)) continue;
                        if (seenFolder.Contains(sub)) continue;
                        bool known = false;
                        foreach (string n in installedNames)
                        {
                            if (fn.Length >= 4 && n.IndexOf(fn, StringComparison.OrdinalIgnoreCase) >= 0) { known = true; break; }
                        }
                        if (known) continue;
                        DateTime lw;
                        try { lw = Directory.GetLastWriteTime(sub); } catch { continue; }
                        if ((DateTime.Now - lw).TotalDays < 120) continue;
                        long size = Util.DirSizeQuiet(sub);
                        if (size < 100L * 1024 * 1024) continue;
                        if (!seenFolder.Add(sub)) continue;

                        ResidueItem it = new ResidueItem();
                        it.Kind = "疑似残留";
                        it.Title = fn;
                        it.Detail = "超过 120 天未更新且体积较大，未匹配到已安装软件（请自行判断）";
                        it.Path = sub;
                        it.Size = size;
                        it.Risk = RiskLevel.High;
                        it.CanDelete = true;
                        result.Add(it);
                    }
                }

                result.Sort(delegate(ResidueItem a, ResidueItem b) { return b.Size.CompareTo(a.Size); });
                if (progress != null) progress.Report("分析完成，共发现 " + result.Count + " 项");
                return result;
            });
        }

        private static string FirstToken(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            StringBuilder sb = new StringBuilder();
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (sb.Length >= 4) break;
            }
            return sb.ToString();
        }

        public static bool DeleteRegistryResidue(ResidueItem it, out string error)
        {
            error = null;
            try
            {
                RegistryHive hive = it.Hive == "HKLM" ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
                RegistryView view = it.Hive == "HKLM" ? RegistryView.Registry64 : RegistryView.Default;
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                {
                    baseKey.DeleteSubKeyTree(it.KeyPath, false);
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static long DeleteFolder(ResidueItem it, out string error)
        {
            error = null;
            long freed = 0;
            try
            {
                string full = Path.GetFullPath(it.Path);
                string check = Guard.CheckDirectoryContents(full);
                if (check != null) { error = check; return 0; }

                Guard.RegisterAllowedRoot(full);
                Stack<string> stack = new Stack<string>();
                stack.Push(full);
                List<string> dirs = new List<string>();
                while (stack.Count > 0)
                {
                    string cur = stack.Pop();
                    dirs.Add(cur);
                    string[] files;
                    try { files = Directory.GetFiles(cur); } catch { continue; }
                    foreach (string f in files)
                    {
                        string reason = Guard.Check(f);
                        if (reason != null) continue;
                        long sz = 0;
                        try { sz = new FileInfo(f).Length; } catch { }
                        try
                        {
                            File.SetAttributes(f, FileAttributes.Normal);
                            File.Delete(f);
                            freed += sz;
                        }
                        catch { }
                    }
                    string[] subs;
                    try { subs = Directory.GetDirectories(cur); } catch { continue; }
                    foreach (string s in subs)
                    {
                        try
                        {
                            if ((File.GetAttributes(s) & FileAttributes.ReparsePoint) != 0) continue;
                        }
                        catch { continue; }
                        stack.Push(s);
                    }
                }
                dirs.Sort(delegate(string a, string b) { return b.Length.CompareTo(a.Length); });
                foreach (string d in dirs)
                {
                    try { Directory.Delete(d, false); } catch { }
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            return freed;
        }
    }
}
