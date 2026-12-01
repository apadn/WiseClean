using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace WiseClean.Core
{
    /// <summary>通用工具方法。</summary>
    internal static class Util
    {
        private static readonly string[] SizeUnits = new string[] { "B", "KB", "MB", "GB", "TB" };

        public static string Size(long bytes)
        {
            if (bytes <= 0) return "0 B";
            double v = bytes;
            int i = 0;
            while (v >= 1024.0 && i < SizeUnits.Length - 1) { v /= 1024.0; i++; }
            if (i == 0) return ((long)v).ToString(CultureInfo.InvariantCulture) + " B";
            string fmt = v < 10 ? "0.00" : (v < 100 ? "0.0" : "0");
            return v.ToString(fmt, CultureInfo.InvariantCulture) + " " + SizeUnits[i];
        }

        /// <summary>紧凑显示，用于空间紧张的场景。</summary>
        public static string SizeCompact(long bytes)
        {
            if (bytes <= 0) return "0";
            double v = bytes;
            int i = 0;
            while (v >= 1024.0 && i < SizeUnits.Length - 1) { v /= 1024.0; i++; }
            if (i == 0) return ((long)v).ToString(CultureInfo.InvariantCulture) + "B";
            return v.ToString(v < 10 ? "0.0" : "0", CultureInfo.InvariantCulture) + SizeUnits[i];
        }

        public static string Time(DateTime t)
        {
            return t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }

        public static string TimeAgo(DateTime t)
        {
            TimeSpan d = DateTime.Now - t;
            if (d.TotalMinutes < 1) return "刚刚";
            if (d.TotalHours < 1) return ((int)d.TotalMinutes) + " 分钟前";
            if (d.TotalDays < 1) return ((int)d.TotalHours) + " 小时前";
            if (d.TotalDays < 30) return ((int)d.TotalDays) + " 天前";
            if (d.TotalDays < 365) return ((int)(d.TotalDays / 30)) + " 个月前";
            return ((int)(d.TotalDays / 365)) + " 年前";
        }

        public static string Env(string path)
        {
            return Environment.ExpandEnvironmentVariables(path ?? string.Empty);
        }

        /// <summary>规范化路径：展开环境变量、转绝对路径、去掉尾部斜杠。</summary>
        public static string Normalize(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            string p = Env(path).Trim().Trim('"');
            try { p = Path.GetFullPath(p); } catch { return string.Empty; }
            if (p.Length > 3 && (p.EndsWith("\\") || p.EndsWith("/"))) p = p.Substring(0, p.Length - 1);
            return p;
        }

        public static bool PathStartsWith(string path, string root)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root)) return false;
            string a = path.TrimEnd('\\');
            string b = root.TrimEnd('\\');
            if (a.Length < b.Length) return false;
            if (string.Compare(a, 0, b, 0, b.Length, StringComparison.OrdinalIgnoreCase) != 0) return false;
            if (a.Length == b.Length) return true;
            char c = a[b.Length];
            return c == '\\' || c == '/';
        }

        public static bool IsAdmin()
        {
            try
            {
                WindowsIdentity id = WindowsIdentity.GetCurrent();
                WindowsPrincipal p = new WindowsPrincipal(id);
                return p.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        /// <summary>以管理员身份重新启动自身。</summary>
        public static void RestartAsAdmin(string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = Process.GetCurrentProcess().MainModule.FileName;
            psi.Arguments = args ?? string.Empty;
            psi.UseShellExecute = true;
            psi.Verb = "runas";
            try { Process.Start(psi); } catch { }
        }

        public static Microsoft.Win32.RegistryView RegView()
        {
            return Environment.Is64BitOperatingSystem
                ? Microsoft.Win32.RegistryView.Registry64
                : Microsoft.Win32.RegistryView.Registry32;
        }

        public static void OpenInExplorer(string path, bool select)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                if (select && (File.Exists(path) || Directory.Exists(path)))
                    Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else if (Directory.Exists(path))
                    Process.Start("explorer.exe", "\"" + path + "\"");
                else if (File.Exists(path))
                    Process.Start("explorer.exe", "/select,\"" + path + "\"");
            }
            catch { }
        }

        /// <summary>把命令行拆成 exe 路径（尽力而为，支持未加引号且含空格的路径）。</summary>
        public static string ExeFromCommand(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return string.Empty;
            string c = cmd.Trim();
            if (c.StartsWith("\""))
            {
                int end = c.IndexOf('"', 1);
                if (end > 1) return c.Substring(1, end - 1);
                return c.Trim('"');
            }

            string expanded = Env(c);
            if (File.Exists(expanded)) return expanded;

            // 未加引号但路径含空格：从右往左找真实存在的文件
            int idx = expanded.Length;
            while ((idx = expanded.LastIndexOf(' ', idx - 1)) > 0)
            {
                string cand = expanded.Substring(0, idx).Trim();
                try
                {
                    if (File.Exists(cand)) return cand;
                }
                catch { }
            }

            int sp = c.IndexOf(' ');
            if (sp > 0) c = c.Substring(0, sp);
            return c;
        }

        public static string SafeFileName(string path)
        {
            try { return Path.GetFileName(path); } catch { return path; }
        }

        public static string SafeDirName(string path)
        {
            try
            {
                string d = Path.GetDirectoryName(path);
                return string.IsNullOrEmpty(d) ? string.Empty : d;
            }
            catch { return string.Empty; }
        }

        public static long DirSizeQuiet(string dir)
        {
            long total = 0;
            try
            {
                Stack<string> stack = new Stack<string>();
                stack.Push(dir);
                while (stack.Count > 0)
                {
                    string cur = stack.Pop();
                    try
                    {
                        foreach (string f in Directory.GetFiles(cur))
                        {
                            try { total += new FileInfo(f).Length; } catch { }
                        }
                    }
                    catch { }
                    try
                    {
                        foreach (string d in Directory.GetDirectories(cur))
                        {
                            try
                            {
                                FileAttributes at = File.GetAttributes(d);
                                if ((at & FileAttributes.ReparsePoint) != 0) continue;
                                stack.Push(d);
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return total;
        }

        public static string HumanRisk(string s) { return s; }

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);
        private const int ATTACH_PARENT_PROCESS = -1;

        public static void AttachParentConsole()
        {
            try { AttachConsole(ATTACH_PARENT_PROCESS); } catch { }
        }

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        public static void EnableDpi()
        {
            try { SetProcessDPIAware(); } catch { }
        }
    }
}
