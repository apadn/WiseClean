using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace WiseClean.Core
{
    /// <summary>通用文件遍历器（跳过系统目录、符号链接、无权限目录）。</summary>
    internal static class FileWalker
    {
        private static readonly string[] SkipRoots = new string[]
        {
            "%SystemRoot%\\System32",
            "%SystemRoot%\\SysWOW64",
            "%SystemRoot%\\WinSxS",
            "%SystemRoot%\\servicing",
            "%SystemRoot%\\assembly",
            "%SystemRoot%\\Fonts",
            "%SystemRoot%\\Installer",
            "%SystemRoot%\\SoftwareDistribution",
            "%SystemRoot%\\Boot",
            "%SystemRoot%\\Prefetch",
            "%ProgramData%\\Microsoft\\Windows Defender",
            "%SystemRoot%\\System32\\DriverStore"
        };

        private static volatile List<string> _skips;

        private static List<string> Skips
        {
            get
            {
                if (_skips == null)
                {
                    List<string> l = new List<string>();
                    foreach (string s in SkipRoots)
                    {
                        string n = Util.Normalize(s);
                        if (!string.IsNullOrEmpty(n)) l.Add(n);
                    }
                    _skips = l;
                }
                return _skips;
            }
        }

        public static bool ShouldSkip(string dir)
        {
            foreach (string s in Skips)
                if (Util.PathStartsWith(dir, s)) return true;
            return false;
        }

        public sealed class Options
        {
            public long MinSize = 0;
            public long MaxSize = long.MaxValue;
            public int MaxFiles = 600000;
            public int MaxDepth = -1;
            public bool SkipSystem = true;
            public string[] ExcludeDirNames;
        }

        public sealed class Stats
        {
            public int Files;
            public long Bytes;
            public int Errors;
            public bool Truncated;
        }

        public static void Walk(string root, Options opt, Action<FileInfo> onFile, Stats stats, CancellationToken ct)
        {
            if (opt == null) opt = new Options();
            if (stats == null) stats = new Stats();
            if (onFile == null) return;

            Stack<KeyValuePair<string, int>> stack = new Stack<KeyValuePair<string, int>>();
            if (File.Exists(root))
            {
                TryFile(new FileInfo(root), opt, onFile, stats);
                return;
            }
            if (!Directory.Exists(root)) return;
            stack.Push(new KeyValuePair<string, int>(root, 0));

            while (stack.Count > 0)
            {
                if (ct.IsCancellationRequested) return;
                if (stats.Files >= opt.MaxFiles) { stats.Truncated = true; return; }

                KeyValuePair<string, int> cur = stack.Pop();
                string dir = cur.Key;
                int depth = cur.Value;

                if (opt.SkipSystem && ShouldSkip(dir) && depth > 0) continue;

                string[] files = null;
                try { files = Directory.GetFiles(dir); }
                catch { stats.Errors++; }

                if (files != null)
                {
                    foreach (string f in files)
                    {
                        if (ct.IsCancellationRequested) return;
                        if (stats.Files >= opt.MaxFiles) { stats.Truncated = true; return; }
                        TryFile(new FileInfo(f), opt, onFile, stats);
                    }
                }

                if (opt.MaxDepth >= 0 && depth >= opt.MaxDepth) continue;

                string[] subs = null;
                try { subs = Directory.GetDirectories(dir); }
                catch { stats.Errors++; continue; }

                foreach (string s in subs)
                {
                    if (ct.IsCancellationRequested) return;
                    string nm = Path.GetFileName(s);
                    if (opt.ExcludeDirNames != null && opt.ExcludeDirNames.Length > 0)
                    {
                        bool skip = false;
                        foreach (string ex in opt.ExcludeDirNames)
                        {
                            if (string.Equals(ex, nm, StringComparison.OrdinalIgnoreCase)) { skip = true; break; }
                        }
                        if (skip) continue;
                    }
                    try
                    {
                        FileAttributes at = File.GetAttributes(s);
                        if ((at & FileAttributes.ReparsePoint) != 0) continue;
                        if ((at & FileAttributes.System) != 0 && opt.SkipSystem) continue;
                    }
                    catch { continue; }
                    stack.Push(new KeyValuePair<string, int>(s, depth + 1));
                }
            }
        }

        private static void TryFile(FileInfo fi, Options opt, Action<FileInfo> onFile, Stats stats)
        {
            try
            {
                if (!fi.Exists) return;
                if ((fi.Attributes & FileAttributes.ReparsePoint) != 0) return;
                if (fi.Length < opt.MinSize || fi.Length > opt.MaxSize) return;
                stats.Files++;
                stats.Bytes += fi.Length;
                onFile(fi);
            }
            catch { stats.Errors++; }
        }
    }
}
