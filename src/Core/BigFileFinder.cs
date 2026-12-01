using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace WiseClean.Core
{
    internal sealed class BigFile
    {
        public string Path;
        public long Size;
        public DateTime LastWrite;
        public string Type;
        public bool Selected;
        public string Name { get { return Util.SafeFileName(Path); } }
        public string Dir { get { return Util.SafeDirName(Path); } }
    }

    internal sealed class BigProgress
    {
        public string Stage = string.Empty;
        public int Scanned;
        public long Bytes;
        public int Found;
    }

    internal static class BigFileFinder
    {
        public static Task<List<BigFile>> FindAsync(List<string> roots, long minSize,
            IProgress<BigProgress> progress, CancellationToken ct)
        {
            return Task.Run<List<BigFile>>(delegate
            {
                List<BigFile> list = new List<BigFile>();
                FileWalker.Options opt = new FileWalker.Options();
                opt.MinSize = minSize;
                opt.SkipSystem = true;

                FileWalker.Stats st = new FileWalker.Stats();
                DateTime last = DateTime.MinValue;
                foreach (string root in roots)
                {
                    if (ct.IsCancellationRequested) break;
                    FileWalker.Walk(root, opt, delegate(FileInfo fi)
                    {
                        BigFile bf = new BigFile();
                        bf.Path = fi.FullName;
                        bf.Size = fi.Length;
                        try { bf.LastWrite = fi.LastWriteTime; } catch { }
                        bf.Type = fi.Extension;
                        lock (list) list.Add(bf);

                        DateTime now = DateTime.Now;
                        if ((now - last).TotalMilliseconds > 150 && progress != null)
                        {
                            last = now;
                            BigProgress bp0 = new BigProgress();
                            bp0.Stage = "正在扫描文件…";
                            bp0.Scanned = st.Files;
                            bp0.Bytes = st.Bytes;
                            bp0.Found = list.Count;
                            progress.Report(bp0);
                        }
                    }, st, ct);

                    if (progress != null)
                    {
                        BigProgress bp = new BigProgress();
                        bp.Stage = "正在查找大文件…";
                        bp.Scanned = st.Files;
                        bp.Bytes = st.Bytes;
                        bp.Found = list.Count;
                        progress.Report(bp);
                    }
                }

                List<BigFile> sorted;
                lock (list)
                {
                    list.Sort(delegate(BigFile a, BigFile b) { return b.Size.CompareTo(a.Size); });
                    sorted = list.Count > 500 ? list.GetRange(0, 500) : list;
                }

                if (progress != null)
                {
                    BigProgress bp = new BigProgress();
                    bp.Stage = "查找完成";
                    bp.Scanned = st.Files;
                    bp.Bytes = st.Bytes;
                    bp.Found = sorted.Count;
                    progress.Report(bp);
                }
                return sorted;
            }, ct);
        }
    }
}
