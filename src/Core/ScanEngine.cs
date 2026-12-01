using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace WiseClean.Core
{
    /// <summary>扫描引擎：按规则遍历文件系统，统计各类可清理文件。</summary>
    internal sealed class ScanEngine
    {
        private const int MaxItemsPerCategory = 400000;

        public static Task<ScanReport> ScanAsync(List<CategoryDef> defs, IProgress<ScanProgress> progress, CancellationToken ct)
        {
            return Task.Run<ScanReport>(delegate { return Scan(defs, progress, ct); });
        }

        private static ScanReport Scan(List<CategoryDef> defs, IProgress<ScanProgress> progress, CancellationToken ct)
        {
            ScanReport report = new ScanReport();
            report.Started = DateTime.Now;

            Guard.ClearAllowedRoots();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ScanContext ctx = new ScanContext();
            ctx.Progress = progress;
            ctx.Seen = seen;

            int total = defs.Count;
            int idx = 0;

            foreach (CategoryDef def in defs)
            {
                if (ct.IsCancellationRequested) break;
                idx++;

                CategoryResult res = new CategoryResult();
                res.Def = def;
                res.Selected = def.DefaultSelected;
                res.IsSpecial = def.IsSpecial;

                Report(progress, "正在扫描：" + def.Name, def.Desc, idx, total, ctx.Files, ctx.Bytes);

                if (def.IsSpecial)
                {
                    ScanRecycleBin(res);
                    report.Categories.Add(res);
                    continue;
                }

                foreach (CleanRule rule in def.Rules)
                {
                    if (ct.IsCancellationRequested) break;
                    if (string.IsNullOrEmpty(rule.Root)) continue;

                    // 根目录存在才加入白名单，避免把不存在的路径也放行
                    if (File.Exists(rule.Root) || Directory.Exists(rule.Root))
                        Guard.RegisterAllowedRoot(rule.Root);

                    try { CollectRule(rule, res, ctx, ct); }
                    catch (Exception) { res.Skipped++; }
                }

                res.Recompute();
                if (!def.DefaultSelected)
                    foreach (ScanItem it in res.Items) it.Selected = false;
                if (res.Items.Count >= MaxItemsPerCategory)
                    res.Note = "文件数量过多，仅保留前 " + MaxItemsPerCategory + " 项明细（清理时仍会处理该分类全部文件）。";

                report.Categories.Add(res);

                Report(progress, "正在扫描：" + def.Name, "已完成", idx, total, ctx.Files, ctx.Bytes);
            }

            report.Finished = DateTime.Now;
            report.Recompute();
            Report(progress, "扫描完成", "共发现 " + report.TotalFiles + " 个文件", total, total, report.TotalFiles, report.TotalSize);
            return report;
        }

        private static void Report(IProgress<ScanProgress> p, string stage, string detail, int done, int total, int files, long bytes)
        {
            if (p == null) return;
            ScanProgress sp = new ScanProgress();
            sp.Stage = stage; sp.Detail = detail;
            sp.Done = done; sp.Total = total;
            sp.FoundFiles = files; sp.FoundBytes = bytes;
            p.Report(sp);
        }

        internal sealed class ScanContext
        {
            public IProgress<ScanProgress> Progress;
            public HashSet<string> Seen;
            public int Files;
            public long Bytes;
            public DateTime LastReport;
            public int ReportedFiles;
        }

        private static void CollectRule(CleanRule rule, CategoryResult res, ScanContext ctx, CancellationToken ct)
        {
            if (File.Exists(rule.Root))
            {
                AddFile(rule.Root, rule, res, ctx, true);
                return;
            }
            if (!Directory.Exists(rule.Root)) return;

            bool filterDir = rule.IncludeDirNames != null && rule.IncludeDirNames.Length > 0;
            Walk(rule.Root, 0, rule.MaxDepth, rule, res, ctx, ct, !filterDir);
        }

        private static void Walk(string dir, int depth, int maxDepth, CleanRule rule, CategoryResult res,
            ScanContext ctx, CancellationToken ct, bool insideIncluded)
        {
            if (ct.IsCancellationRequested) return;
            if (maxDepth >= 0 && depth > maxDepth) return;
            if (res.Items.Count >= MaxItemsPerCategory) return;

            // ---- 收集文件 ----
            string[] files = null;
            try { files = Directory.GetFiles(dir); }
            catch { res.Skipped++; }

            if (files != null)
            {
                for (int i = 0; i < files.Length; i++)
                {
                    if (ct.IsCancellationRequested) return;
                    if (!insideIncluded) continue;
                    AddFile(files[i], rule, res, ctx, false);
                    if (res.Items.Count >= MaxItemsPerCategory) return;
                }
            }

            // ---- 递归子目录 ----
            string[] subs = null;
            try { subs = Directory.GetDirectories(dir); }
            catch { res.Skipped++; return; }

            foreach (string sub in subs)
            {
                if (ct.IsCancellationRequested) return;
                bool isLink = false;
                try
                {
                    FileAttributes at = File.GetAttributes(sub);
                    isLink = (at & FileAttributes.ReparsePoint) != 0;
                }
                catch { continue; }
                if (isLink) continue;   // 不跟随符号链接 / 联接点

                bool childIncluded = insideIncluded;
                if (rule.IncludeDirNames != null && rule.IncludeDirNames.Length > 0)
                {
                    string name = Path.GetFileName(sub);
                    if (!childIncluded)
                    {
                        foreach (string d in rule.IncludeDirNames)
                        {
                            if (string.Equals(d, name, StringComparison.OrdinalIgnoreCase)) { childIncluded = true; break; }
                        }
                    }
                }
                Walk(sub, depth + 1, maxDepth, rule, res, ctx, ct, childIncluded);
            }
        }

        private static void AddFile(string path, CleanRule rule, CategoryResult res, ScanContext ctx, bool isExplicitRoot)
        {
            FileInfo fi;
            try
            {
                fi = new FileInfo(path);
                if (!fi.Exists) return;
            }
            catch { return; }

            // 通配符过滤
            if (rule.Patterns != null && rule.Patterns.Length > 0)
            {
                string name = fi.Name;
                bool match = false;
                foreach (string pat in rule.Patterns)
                {
                    if (Wildcard(name, pat)) { match = true; break; }
                }
                if (!match) return;
            }

            if (fi.Length < rule.MinSize) return;

            if (rule.MinAgeDays > 0)
            {
                if ((DateTime.Now - fi.LastWriteTime).TotalDays < rule.MinAgeDays) return;
            }

            // 去重
            string full = fi.FullName;
            if (!ctx.Seen.Add(full)) return;

            ScanItem it = new ScanItem();
            it.Path = full;
            it.Root = rule.Root;
            it.Size = fi.Length;
            it.LastWrite = fi.LastWriteTime;
            it.Selected = true;
            try
            {
                if ((fi.Attributes & FileAttributes.ReparsePoint) != 0) it.IsLink = true;
            }
            catch { }
            res.Items.Add(it);

            ctx.Files++;
            ctx.Bytes += fi.Length;

            // 限流上报，避免 UI 卡顿
            DateTime now = DateTime.Now;
            if (ctx.Progress != null && (now - ctx.LastReport).TotalMilliseconds > 120)
            {
                ctx.LastReport = now;
                ScanProgress sp = new ScanProgress();
                sp.Stage = "正在扫描：" + res.Def.Name;
                sp.Detail = fi.Name;
                sp.Done = 0; sp.Total = 0;
                sp.FoundFiles = ctx.Files;
                sp.FoundBytes = ctx.Bytes;
                ctx.Progress.Report(sp);
            }
        }

        /// <summary>简单通配符匹配（支持 * 与 ?）。</summary>
        public static bool Wildcard(string text, string pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return true;
            int ti = 0, pi = 0, starT = -1, starP = -1;
            while (ti < text.Length)
            {
                if (pi < pattern.Length && (pattern[pi] == '?' ||
                    char.ToLowerInvariant(pattern[pi]) == char.ToLowerInvariant(text[ti])))
                {
                    ti++; pi++;
                }
                else if (pi < pattern.Length && pattern[pi] == '*')
                {
                    starP = pi; starT = ti; pi++;
                }
                else if (starP >= 0)
                {
                    pi = starP + 1; starT++; ti = starT;
                }
                else return false;
            }
            while (pi < pattern.Length && pattern[pi] == '*') pi++;
            return pi == pattern.Length;
        }

        // ---------------- 回收站 ----------------

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        private struct SHQUERYRBINFO
        {
            public uint cbSize;
            public uint padding;
            public long i64Size;
            public long i64NumItems;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHQueryRecycleBin(string pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

        public static void GetRecycleBin(out long size, out int count)
        {
            size = 0; count = 0;
            try
            {
                SHQUERYRBINFO info = new SHQUERYRBINFO();
                info.cbSize = (uint)Marshal.SizeOf(typeof(SHQUERYRBINFO));
                int hr = SHQueryRecycleBin(null, ref info);
                if (hr == 0)
                {
                    size = info.i64Size;
                    count = (int)info.i64NumItems;
                }
            }
            catch { }
        }

        private static void ScanRecycleBin(CategoryResult res)
        {
            long size; int count;
            GetRecycleBin(out size, out count);
            res.TotalSize = size;
            res.SpecialCount = count;
            res.Selected = false;
            res.Note = count > 0 ? (count + " 个项目") : "回收站是空的";
            Guard.RegisterAllowedRoot(Util.Normalize("%SystemDrive%") + "\\$Recycle.Bin");
        }
    }
}
