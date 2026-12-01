using System;
using System.Collections.Generic;
using System.IO;

namespace WiseClean.Core
{
    /// <summary>
    /// 安全护栏：所有删除动作都必须先通过这里。
    /// 采用「白名单根目录 + 系统关键目录黑名单 + 关键文件名黑名单」三重校验，
    /// 任何一项不满足都会拒绝删除，从机制上避免误删。
    /// </summary>
    internal static class Guard
    {
        private static readonly object Sync = new object();
        private static readonly List<string> AllowedRoots = new List<string>();
        private static readonly HashSet<string> DeniedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> ProtectedRoots = new List<string>();

        static Guard()
        {
            // ------- 系统关键目录：永远不允许清理（即使规则写错） -------
            string win = Util.Normalize("%SystemRoot%");
            string pf = Util.Normalize("%ProgramFiles%");
            string pf86 = Util.Normalize("%ProgramFiles(x86)%");
            string pd = Util.Normalize("%ProgramData%");
            string up = Util.Normalize("%USERPROFILE%");
            string ad = Util.Normalize("%APPDATA%");
            string lad = Util.Normalize("%LOCALAPPDATA%");

            AddProtected(win + "\\System32");
            AddProtected(win + "\\SysWOW64");
            AddProtected(win + "\\WinSxS");
            AddProtected(win + "\\assembly");
            AddProtected(win + "\\servicing");
            AddProtected(win + "\\Boot");
            AddProtected(win + "\\Fonts");
            AddProtected(win + "\\INF");
            AddProtected(win + "\\security");
            AddProtected(win + "\\SystemApps");
            AddProtected(win + "\\SystemResources");
            AddProtected(win + "\\Globalization");
            AddProtected(win + "\\Microsoft.NET");
            AddProtected(win + "\\System32\\config");
            AddProtected(win + "\\System32\\drivers");
            AddProtected(win + "\\System32\\DriverStore");
            AddProtected(win + "\\System32\\spool");
            AddProtected(win + "\\servicing\\TrustedInstaller");
            AddProtected(win + "\\ime");
            AddProtected(win + "\\apppatch");

            AddProtected(pf);
            AddProtected(pf86);
            AddProtected(pd + "\\Microsoft\\Windows\\Start Menu");
            AddProtected(pd + "\\Microsoft\\Windows\\SystemData");
            AddProtected(pd + "\\Microsoft\\Windows Defender");

            // 用户个人目录：绝不触碰
            AddProtected(up + "\\Documents");
            AddProtected(up + "\\Desktop");
            AddProtected(up + "\\Pictures");
            AddProtected(up + "\\Music");
            AddProtected(up + "\\Videos");
            AddProtected(up + "\\Favorites");
            AddProtected(up + "\\Contacts");
            AddProtected(up + "\\Links");
            AddProtected(up + "\\Searches");
            AddProtected(up + "\\Saved Games");
            AddProtected(up + "\\OneDrive");
            AddProtected(up + "\\3D Objects");
            AddProtected(up + "\\AppData\\Local\\Programs");
            AddProtected(up + "\\AppData\\Local\\Microsoft\\Windows\\User Data");
            AddProtected(up + "\\AppData\\Local\\Microsoft\\Windows\\UsrClass.dat");
            AddProtected(up + "\\NTUSER.DAT");
            AddProtected(up + "\\ntuser.ini");

            // Roaming 整体是用户配置与账号资料，需要整目录保护；
            // 但允许规则的根目录（如 %APPDATA%\Slack\Cache）作为例外放行。
            AddProtected(ad);
            AddProtected(lad + "\\Microsoft\\Windows\\User Data");
            AddProtected(lad + "\\Packages");

            // ------- 关键文件名：任何位置都不删 -------
            string[] names = new string[]
            {
                "pagefile.sys", "hiberfil.sys", "swapfile.sys", "bootmgr", "bootnxt",
                "ntldr", "boot.ini", "autoexec.bat", "ntuser.dat", "ntuser.ini",
                "usrclass.dat", "system.ini", "win.ini", "desktop.ini", "bootsect.bak",
                "bcd", "bcd.log", "bcd.backup", "bcd.old", "bootstat.dat",
                "sam", "security", "software", "system", "default"
            };
            foreach (string n in names) DeniedNames.Add(n);
        }

        private static void AddProtected(string p)
        {
            string n = NormalizeSafe(p);
            if (!string.IsNullOrEmpty(n)) ProtectedRoots.Add(n);
        }

        private static string NormalizeSafe(string p)
        {
            try { return Util.Normalize(p); } catch { return string.Empty; }
        }

        /// <summary>注册一个允许清理的根目录（扫描规则根 / 用户自定义范围）。</summary>
        public static void RegisterAllowedRoot(string root)
        {
            string n = NormalizeSafe(root);
            if (string.IsNullOrEmpty(n)) return;
            if (n.Length < 4) return;                    // 不允许盘符根
            if (n.EndsWith(":")) return;                 // 不允许整盘
            lock (Sync)
            {
                foreach (string r in AllowedRoots)
                    if (string.Equals(r, n, StringComparison.OrdinalIgnoreCase)) return;
                AllowedRoots.Add(n);
            }
        }

        public static void ClearAllowedRoots()
        {
            lock (Sync) AllowedRoots.Clear();
        }

        public static IList<string> GetAllowedRoots()
        {
            lock (Sync) return AllowedRoots.ToArray();
        }

        private static bool IsUnderProtected(string fullPath, out string hit)
        {
            hit = null;
            foreach (string p in ProtectedRoots)
            {
                if (Util.PathStartsWith(fullPath, p)) { hit = p; return true; }
            }
            return false;
        }

        private static bool IsUnderAllowedRoot(string fullPath)
        {
            lock (Sync)
            {
                foreach (string r in AllowedRoots)
                {
                    if (Util.PathStartsWith(fullPath, r)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 校验某个文件是否可以被自动清理删除。返回 null 表示允许，否则返回拒绝原因。
        /// </summary>
        public static string Check(string path)
        {
            return CheckCore(path, true);
        }

        /// <summary>
        /// 用户显式勾选并二次确认后的删除：跳过「白名单根目录」限制，
        /// 但仍然完整保留系统目录、关键文件、符号链接等全部保护。
        /// </summary>
        public static string CheckExplicit(string path)
        {
            return CheckCore(path, false);
        }

        private static string CheckCore(string path, bool requireWhitelist)
        {
            if (string.IsNullOrWhiteSpace(path)) return "路径为空";

            string full;
            try { full = Path.GetFullPath(path); }
            catch { return "路径非法"; }

            if (full.IndexOf("..", StringComparison.Ordinal) >= 0 && !File.Exists(full))
                return "路径包含上级引用";

            // 1. 必须是文件
            if (Directory.Exists(full)) return "目标是目录，拒绝直接删除";
            if (!File.Exists(full)) return "文件不存在";

            // 2. 不得是盘符根 / 无父目录
            string parent = Util.SafeDirName(full);
            if (string.IsNullOrEmpty(parent) || parent.Length <= 3) return "位于磁盘根目录";

            // 3. 必须在允许根目录内（白名单）
            if (requireWhitelist && !IsUnderAllowedRoot(full)) return "不在允许清理的范围内";

            // 4. 系统关键目录黑名单（允许根例外）
            string hit;
            if (IsUnderProtected(full, out hit))
            {
                // 只有当「更深的规则根」落在该保护目录内部时才放行
                bool exception = false;
                lock (Sync)
                {
                    foreach (string r in AllowedRoots)
                    {
                        if (Util.PathStartsWith(r, hit) && Util.PathStartsWith(full, r) &&
                            string.Compare(r, hit, StringComparison.OrdinalIgnoreCase) != 0)
                        { exception = true; break; }
                    }
                }
                if (!exception) return "受保护的系统目录：" + hit;
            }

            // 5. 关键文件名黑名单
            string name = Util.SafeFileName(full);
            if (DeniedNames.Contains(name)) return "受保护的关键文件：" + name;

            // 6. 拒绝符号链接 / 重解析点（防止越界删除）
            try
            {
                FileAttributes at = File.GetAttributes(full);
                if ((at & FileAttributes.ReparsePoint) != 0) return "符号链接或重解析点，已跳过";
            }
            catch { return "无法读取文件属性"; }

            // 7. 系统目录内不删驱动 / 系统文件
            string win = Util.Normalize("%SystemRoot%");
            if (Util.PathStartsWith(full, win))
            {
                string ext = Path.GetExtension(full);
                if (string.Equals(ext, ".sys", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ext, ".drv", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ext, ".mui", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ext, ".dll", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase))
                {
                    // 仅当位于 Temp / 缓存类目录时才允许
                    if (full.IndexOf("\\Temp\\", StringComparison.OrdinalIgnoreCase) < 0 &&
                        full.IndexOf("\\Download", StringComparison.OrdinalIgnoreCase) < 0 &&
                        full.IndexOf("\\Cache", StringComparison.OrdinalIgnoreCase) < 0 &&
                        full.IndexOf("\\Logs", StringComparison.OrdinalIgnoreCase) < 0)
                        return "系统目录内的可执行/驱动文件，已跳过";
                }
            }
            return null;
        }

        /// <summary>校验一个目录是否可以被「清空内容」（仅删除目录内的文件，保留目录本身）。</summary>
        public static string CheckDirectoryContents(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return "路径为空";
            string full;
            try { full = Path.GetFullPath(dir); }
            catch { return "路径非法"; }
            if (!Directory.Exists(full)) return "目录不存在";
            if (full.Length <= 3) return "拒绝处理磁盘根目录";
            string hit;
            if (IsUnderProtected(full, out hit))
            {
                bool exception = false;
                lock (Sync)
                {
                    foreach (string r in AllowedRoots)
                    {
                        if (Util.PathStartsWith(r, hit) && Util.PathStartsWith(full, r) &&
                            string.Compare(r, hit, StringComparison.OrdinalIgnoreCase) != 0)
                        { exception = true; break; }
                    }
                }
                if (!exception) return "受保护的系统目录：" + hit;
            }
            return null;
        }

        public static bool IsProtectedRoot(string path)
        {
            string n = NormalizeSafe(path);
            if (string.IsNullOrEmpty(n)) return false;
            foreach (string p in ProtectedRoots)
                if (string.Equals(p, n, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
