using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace WiseClean.Core
{
    internal sealed class CleanOptions
    {
        public bool CreateRestorePoint = true;
        public bool EmptyRecycleBin = true;
    }

    /// <summary>清理引擎：逐项安全校验后删除，实时汇报进度。</summary>
    internal static class CleanEngine
    {
        public static long FreeSpaceC()
        {
            try
            {
                DriveInfo d = new DriveInfo("C");
                return d.AvailableFreeSpace;
            }
            catch { return 0; }
        }

        public static Task<CleanResult> CleanAsync(
            List<ScanItem> items,
            List<CategoryResult> specials,
            CleanOptions options,
            IProgress<CleanProgress> progress,
            CancellationToken ct)
        {
            return Task.Run<CleanResult>(delegate
            {
                return Clean(items, specials, options, progress, ct);
            });
        }

        private static CleanResult Clean(List<ScanItem> items, List<CategoryResult> specials,
            CleanOptions options, IProgress<CleanProgress> progress, CancellationToken ct)
        {
            CleanResult result = new CleanResult();
            result.Started = DateTime.Now;
            result.FreeBefore = FreeSpaceC();

            if (options == null) options = new CleanOptions();

            // ---- 1. 系统还原点 ----
            if (options.CreateRestorePoint)
            {
                RestorePointResult rp = RestorePoint.TryCreate("WiseClean 清理前自动还原点");
                result.RestorePointCreated = rp.Success;
                result.RestorePointMessage = rp.Message;
            }

            int total = items.Count + (specials != null ? specials.Count : 0);
            int done = 0;
            long freed = 0;
            int failed = 0;
            DateTime lastReport = DateTime.MinValue;

            // ---- 2. 逐个删除文件 ----
            foreach (ScanItem item in items)
            {
                if (ct.IsCancellationRequested) break;
                done++;

                string reason = Guard.Check(item.Path);
                if (reason != null)
                {
                    failed++;
                    if (result.Failures.Count < 200) result.Failures.Add(item.Path + " —— " + reason);
                }
                else
                {
                    long actual = 0;
                    try { actual = new FileInfo(item.Path).Length; } catch { actual = item.Size; }
                    try
                    {
                        File.SetAttributes(item.Path, FileAttributes.Normal);
                    }
                    catch { }
                    try
                    {
                        File.Delete(item.Path);
                        freed += actual;
                        result.Deleted++;
                        TryRemoveEmptyParent(item.Path, item.Root);
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        if (result.Failures.Count < 200)
                            result.Failures.Add(item.Path + " —— " + ShortError(ex));
                    }
                }

                DateTime now = DateTime.Now;
                if (progress != null && (now - lastReport).TotalMilliseconds > 80)
                {
                    lastReport = now;
                    CleanProgress cp = new CleanProgress();
                    cp.Done = done; cp.Total = total;
                    cp.Freed = freed; cp.Failed = failed;
                    cp.Current = item.FileName;
                    progress.Report(cp);
                }
            }

            // ---- 3. 回收站 ----
            if (specials != null && options.EmptyRecycleBin)
            {
                foreach (CategoryResult sp in specials)
                {
                    if (ct.IsCancellationRequested) break;
                    done++;
                    long before; int cnt;
                    ScanEngine.GetRecycleBin(out before, out cnt);
                    if (cnt > 0)
                    {
                        bool ok = EmptyRecycleBin();
                        long after; int cnt2;
                        ScanEngine.GetRecycleBin(out after, out cnt2);
                        long delta = before - after;
                        if (delta > 0) freed += delta;
                        if (ok) result.Recycled += Math.Max(0, cnt - cnt2);
                        else failed++;
                    }
                    if (progress != null)
                    {
                        CleanProgress cp = new CleanProgress();
                        cp.Done = done; cp.Total = total;
                        cp.Freed = freed; cp.Failed = failed;
                        cp.Current = "清空回收站";
                        progress.Report(cp);
                    }
                }
            }

            // ---- 4. 收尾 ----
            result.Freed = freed;
            result.Failed = failed;
            result.Finished = DateTime.Now;
            try { System.Threading.Thread.Sleep(300); } catch { }
            result.FreeAfter = FreeSpaceC();

            if (progress != null)
            {
                CleanProgress cp = new CleanProgress();
                cp.Done = total; cp.Total = total;
                cp.Freed = freed; cp.Failed = failed;
                cp.Current = "完成";
                progress.Report(cp);
            }
            return result;
        }

        private static void TryRemoveEmptyParent(string filePath, string root)
        {
            try
            {
                string dir = Path.GetDirectoryName(filePath);
                if (string.IsNullOrEmpty(dir)) return;
                dir = dir.TrimEnd('\\');
                if (!string.IsNullOrEmpty(root))
                {
                    string r = root.TrimEnd('\\');
                    if (string.Equals(dir, r, StringComparison.OrdinalIgnoreCase)) return;
                    if (!Util.PathStartsWith(dir, r)) return;
                }
                if (dir.Length <= 3) return;
                if (Directory.GetFileSystemEntries(dir).Length == 0)
                    Directory.Delete(dir, false);
            }
            catch { }
        }

        private static string ShortError(Exception ex)
        {
            if (ex is UnauthorizedAccessException) return "无访问权限（可能文件正被占用）";
            if (ex is IOException) return "文件被占用或正在使用";
            if (ex is DirectoryNotFoundException) return "路径已不存在";
            string m = ex.Message;
            if (m != null && m.Length > 60) m = m.Substring(0, 60);
            return m;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHEmptyRecycleBin(IntPtr hwnd, string pszRootPath, uint dwFlags);

        private const uint SHERB_NOCONFIRMATION = 0x00000001;
        private const uint SHERB_NOPROGRESSUI = 0x00000002;
        private const uint SHERB_NOSOUND = 0x00000004;

        public static bool EmptyRecycleBin()
        {
            try
            {
                int hr = SHEmptyRecycleBin(IntPtr.Zero, null,
                    SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);
                return hr == 0;
            }
            catch { return false; }
        }
    }
}
