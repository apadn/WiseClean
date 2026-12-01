using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace WiseClean.Core
{
    internal sealed class DupProgress
    {
        public string Stage = string.Empty;
        public int Done;
        public int Total;
        public int Groups;
        public long Wasted;
    }

    internal sealed class DupGroup
    {
        public long Size;
        public string Hash;
        public List<string> Files = new List<string>();
        public string Keep;
        public bool Selected = true;

        public long Wasted { get { return Size * Math.Max(0, Files.Count - 1); } }
    }

    /// <summary>重复文件识别：体积分组 → 快速指纹 → 完整哈希。</summary>
    internal static class DuplicateFinder
    {
        private const int MaxFilesToScan = 500000;
        private const int MaxPerGroup = 2000;

        /// <summary>始终排除的目录名（缓存、依赖、系统目录里的重复文件没有清理价值，且会拖慢扫描）。</summary>
        private static readonly string[] JunkDirs = new string[]
        {
            "AppData", "Application Data", "Local Settings", "node_modules", ".git", ".hg", ".svn", ".vs",
            "$Recycle.Bin", "System Volume Information", "Windows", "Program Files", "Program Files (x86)",
            "ProgramData", "Temp", "temp", "Cache", "cache", ".cache", ".nuget", "site-packages", "packages",
            "obj", "bin", "__pycache__", "Library", "LibraryCache"
        };

        public static Task<List<DupGroup>> FindAsync(List<string> roots, long minSize,
            IProgress<DupProgress> progress, CancellationToken ct)
        {
            return Task.Run<List<DupGroup>>(delegate { return Find(roots, minSize, progress, ct); }, ct);
        }

        private static List<DupGroup> Find(List<string> roots, long minSize, IProgress<DupProgress> progress, CancellationToken ct)
        {
            if (minSize < 1024) minSize = 1024;

            // ---------- 阶段一：遍历并按大小分组 ----------
            Dictionary<long, List<string>> bySize = new Dictionary<long, List<string>>();
            FileWalker.Options opt = new FileWalker.Options();
            opt.MinSize = minSize;
            opt.SkipSystem = true;
            opt.MaxFiles = MaxFilesToScan;
            opt.ExcludeDirNames = JunkDirs;

            int scanned = 0;
            DateTime lastReport = DateTime.MinValue;
            FileWalker.Stats st = new FileWalker.Stats();

            foreach (string root in roots)
            {
                if (ct.IsCancellationRequested) return new List<DupGroup>();
                FileWalker.Walk(root, opt, delegate(FileInfo fi)
                {
                    scanned++;
                    List<string> lst;
                    if (!bySize.TryGetValue(fi.Length, out lst))
                    {
                        lst = new List<string>();
                        bySize[fi.Length] = lst;
                    }
                    lst.Add(fi.FullName);

                    DateTime now = DateTime.Now;
                    if ((now - lastReport).TotalMilliseconds > 150)
                    {
                        lastReport = now;
                        Report(progress, "正在统计文件…", scanned, 0, 0, 0);
                    }
                }, st, ct);
            }
            Report(progress, "正在统计文件…", scanned, 0, 0, 0);

            // ---------- 阶段二：快速指纹 ----------
            List<List<string>> candidates = new List<List<string>>();
            foreach (KeyValuePair<long, List<string>> kv in bySize)
            {
                if (kv.Value.Count < 2) continue;
                if (kv.Value.Count > MaxPerGroup)
                    candidates.Add(kv.Value.GetRange(0, MaxPerGroup));
                else
                    candidates.Add(kv.Value);
            }

            int totalCand = 0;
            foreach (List<string> g in candidates) totalCand += g.Count;

            Dictionary<string, List<string>> byQuick = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            int done = 0;
            foreach (List<string> g in candidates)
            {
                foreach (string f in g)
                {
                    if (ct.IsCancellationRequested) return new List<DupGroup>();
                    done++;
                    string q = QuickHash(f);
                    if (q == null) continue;
                    List<string> lst;
                    if (!byQuick.TryGetValue(q, out lst))
                    {
                        lst = new List<string>();
                        byQuick[q] = lst;
                    }
                    lst.Add(f);

                    if ((done & 63) == 0)
                        Report(progress, "正在比对文件指纹…", done, totalCand, 0, 0);
                }
            }
            Report(progress, "正在比对文件指纹…", totalCand, totalCand, 0, 0);

            // ---------- 阶段三：完整哈希 ----------
            List<List<string>> finalCand = new List<List<string>>();
            foreach (KeyValuePair<string, List<string>> kv in byQuick)
                if (kv.Value.Count > 1) finalCand.Add(kv.Value);

            int totalFinal = 0;
            foreach (List<string> g in finalCand) totalFinal += g.Count;
            done = 0;

            Dictionary<string, DupGroup> groups = new Dictionary<string, DupGroup>(StringComparer.Ordinal);
            foreach (List<string> g in finalCand)
            {
                foreach (string f in g)
                {
                    if (ct.IsCancellationRequested) return new List<DupGroup>();
                    done++;
                    string h = FullHash(f);
                    if (h == null) continue;
                    DupGroup grp;
                    if (!groups.TryGetValue(h, out grp))
                    {
                        grp = new DupGroup();
                        grp.Hash = h;
                        groups[h] = grp;
                    }
                    if (grp.Size == 0)
                    {
                        try { grp.Size = new FileInfo(f).Length; } catch { }
                    }
                    grp.Files.Add(f);

                    if ((done & 31) == 0)
                        Report(progress, "正在计算完整哈希…", done, totalFinal, groups.Count, 0);
                }
            }

            List<DupGroup> result = new List<DupGroup>();
            foreach (KeyValuePair<string, DupGroup> kv in groups)
            {
                DupGroup g = kv.Value;
                if (g.Files.Count < 2) continue;
                g.Files.Sort(delegate(string a, string b)
                {
                    DateTime ta = DateTime.MaxValue, tb = DateTime.MaxValue;
                    try { ta = File.GetCreationTime(a); } catch { }
                    try { tb = File.GetCreationTime(b); } catch { }
                    return ta.CompareTo(tb);
                });
                g.Keep = g.Files[0];
                result.Add(g);
            }

            result.Sort(delegate(DupGroup a, DupGroup b) { return b.Wasted.CompareTo(a.Wasted); });

            long wasted = 0;
            foreach (DupGroup g in result) wasted += g.Wasted;
            Report(progress, "重复文件识别完成", 1, 1, result.Count, wasted);
            return result;
        }

        private static void Report(IProgress<DupProgress> p, string stage, int done, int total, int groups, long wasted)
        {
            if (p == null) return;
            DupProgress dp = new DupProgress();
            dp.Stage = stage; dp.Done = done; dp.Total = total; dp.Groups = groups; dp.Wasted = wasted;
            p.Report(dp);
        }

        private static string QuickHash(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 8192))
                {
                    long len = fs.Length;
                    int take = (int)Math.Min(8192, len);
                    byte[] buf = new byte[take];
                    int got = fs.Read(buf, 0, take);
                    if (len > 8192)
                    {
                        byte[] buf2 = new byte[8192];
                        fs.Seek(Math.Max(0, len - 8192), SeekOrigin.Begin);
                        int r = fs.Read(buf2, 0, 8192);
                        byte[] merged = new byte[got + r];
                        Buffer.BlockCopy(buf, 0, merged, 0, got);
                        Buffer.BlockCopy(buf2, 0, merged, got, r);
                        return ToHex(SHA1.Create().ComputeHash(merged)) + ":" + len;
                    }
                    return ToHex(SHA1.Create().ComputeHash(buf, 0, got)) + ":" + len;
                }
            }
            catch { return null; }
        }

        private static string FullHash(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20))
                using (SHA1 sha = SHA1.Create())
                {
                    byte[] buf = new byte[1 << 20];
                    int r;
                    while ((r = fs.Read(buf, 0, buf.Length)) > 0)
                        sha.TransformBlock(buf, 0, r, null, 0);
                    sha.TransformFinalBlock(new byte[0], 0, 0);
                    return ToHex(sha.Hash);
                }
            }
            catch { return null; }
        }

        private static string ToHex(byte[] data)
        {
            if (data == null) return string.Empty;
            char[] c = new char[data.Length * 2];
            const string hex = "0123456789abcdef";
            for (int i = 0; i < data.Length; i++)
            {
                c[i * 2] = hex[data[i] >> 4];
                c[i * 2 + 1] = hex[data[i] & 0xF];
            }
            return new string(c);
        }

        public static Task<DupDeleteResult> DeleteFilesAsync(List<string> files, IProgress<CleanProgress> progress, CancellationToken ct)
        {
            return Task.Run<DupDeleteResult>(delegate
            {
                DupDeleteResult r = new DupDeleteResult();
                int done = 0;
                foreach (string f in files)
                {
                    if (ct.IsCancellationRequested) break;
                    done++;
                    string reason = Guard.CheckExplicit(f);
                    if (reason != null) { r.Skipped++; continue; }
                    long sz = 0;
                    try { sz = new FileInfo(f).Length; } catch { }
                    try
                    {
                        File.SetAttributes(f, FileAttributes.Normal);
                        File.Delete(f);
                        r.Freed += sz;
                        r.Deleted++;
                    }
                    catch { r.Skipped++; }
                    if (progress != null && (done & 7) == 0)
                    {
                        CleanProgress cp = new CleanProgress();
                        cp.Done = done; cp.Total = files.Count; cp.Freed = r.Freed;
                        cp.Current = Path.GetFileName(f);
                        progress.Report(cp);
                    }
                }
                return r;
            });
        }
    }

    internal sealed class DupDeleteResult
    {
        public long Freed;
        public int Deleted;
        public int Skipped;
    }
}
