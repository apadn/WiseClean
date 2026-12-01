using System;
using System.Collections.Generic;

namespace WiseClean.Core
{
    internal enum RiskLevel { Safe = 0, Low = 1, Medium = 2, High = 3 }

    internal static class RiskText
    {
        public static string Name(RiskLevel r)
        {
            switch (r)
            {
                case RiskLevel.Safe: return "安全";
                case RiskLevel.Low: return "低风险";
                case RiskLevel.Medium: return "需确认";
                default: return "高风险";
            }
        }

        public static string Tip(RiskLevel r)
        {
            switch (r)
            {
                case RiskLevel.Safe: return "纯缓存类文件，删除后系统或软件会自动重新生成，可放心清理。";
                case RiskLevel.Low: return "删除后自动重建，期间个别操作可能稍慢，通常无感知。";
                case RiskLevel.Medium: return "可能是你的个人文件或软件数据，请逐项确认后再清理。";
                default: return "涉及系统或软件重要数据，默认不勾选，请谨慎操作。";
            }
        }
    }

    /// <summary>一条扫描规则。</summary>
    internal sealed class CleanRule
    {
        public string Root = string.Empty;        // 已展开的绝对路径
        public string[] Patterns;                 // 文件名通配；null 表示全部
        public string[] IncludeDirNames;          // 仅收集位于这些名字目录下的文件（空表示不限）
        public int MaxDepth = -1;                 // -1 无限
        public long MinSize = 0;                  // 最小文件体积
        public int MinAgeDays = -1;               // 仅收集 N 天以前的文件
        public string Note = string.Empty;
        public bool ExpandSubdirsOnly = false;    // 只处理根目录下的直接子项（保留一级目录）
    }

    /// <summary>一个清理分类。</summary>
    internal sealed class CategoryDef
    {
        public string Id = string.Empty;
        public string Name = string.Empty;
        public string Desc = string.Empty;
        public string Glyph = string.Empty;
        public string Accent = "#22C55E";
        public RiskLevel Risk = RiskLevel.Safe;
        public bool DefaultSelected = true;
        public string Notice = string.Empty;
        public bool RequiresAdmin = false;
        public bool IsSpecial = false;            // 回收站等特殊项
        public List<CleanRule> Rules = new List<CleanRule>();
    }

    /// <summary>一个可清理的文件。</summary>
    internal sealed class ScanItem
    {
        public string Path;
        public string Root;
        public long Size;
        public DateTime LastWrite;
        public bool Selected = true;
        public string Note;
        public bool IsLink;

        public string Dir
        {
            get { return Util.SafeDirName(Path); }
        }

        public string FileName
        {
            get { return Util.SafeFileName(Path); }
        }
    }

    /// <summary>扫描结果中的一个分类。</summary>
    internal sealed class CategoryResult
    {
        public CategoryDef Def;
        public readonly List<ScanItem> Items = new List<ScanItem>();
        public long TotalSize;
        public int Skipped;
        public bool Selected;
        public bool IsSpecial;
        public int SpecialCount;
        public string Note;

        public int Count { get { return Items.Count; } }

        public void Recompute()
        {
            long t = 0;
            foreach (ScanItem i in Items) t += i.Size;
            TotalSize = t;
        }

        public long SelectedSize()
        {
            long t = 0;
            foreach (ScanItem i in Items) if (i.Selected) t += i.Size;
            return t;
        }

        public int SelectedCount()
        {
            int c = 0;
            foreach (ScanItem i in Items) if (i.Selected) c++;
            return c;
        }

        public bool AnySelected
        {
            get
            {
                if (IsSpecial) return Selected && SpecialCount > 0;
                if (Items.Count == 0) return false;
                foreach (ScanItem i in Items) if (i.Selected) return true;
                return false;
            }
        }
    }

    internal sealed class ScanReport
    {
        public readonly List<CategoryResult> Categories = new List<CategoryResult>();
        public DateTime Started;
        public DateTime Finished;
        public long TotalSize;
        public int TotalFiles;
        public int Skipped;

        public void Recompute()
        {
            long t = 0; int c = 0; int s = 0;
            foreach (CategoryResult r in Categories)
            {
                t += r.TotalSize;
                c += r.IsSpecial ? r.SpecialCount : r.Items.Count;
                s += r.Skipped;
            }
            TotalSize = t; TotalFiles = c; Skipped = s;
        }

        public long SelectedSize()
        {
            long t = 0;
            foreach (CategoryResult r in Categories)
            {
                if (r.IsSpecial) { if (r.Selected) t += r.TotalSize; }
                else
                {
                    foreach (ScanItem i in r.Items) if (i.Selected) t += i.Size;
                }
            }
            return t;
        }

        public List<ScanItem> CollectSelected()
        {
            List<ScanItem> list = new List<ScanItem>();
            foreach (CategoryResult r in Categories)
            {
                if (r.IsSpecial) continue;
                foreach (ScanItem i in r.Items) if (i.Selected) list.Add(i);
            }
            return list;
        }

        public List<CategoryResult> CollectSpecialSelected()
        {
            List<CategoryResult> list = new List<CategoryResult>();
            foreach (CategoryResult r in Categories)
                if (r.IsSpecial && r.Selected) list.Add(r);
            return list;
        }
    }

    internal sealed class ScanProgress
    {
        public string Stage = string.Empty;
        public string Detail = string.Empty;
        public int Done;
        public int Total;
        public long FoundBytes;
        public int FoundFiles;
    }

    internal sealed class CleanProgress
    {
        public int Done;
        public int Total;
        public long Freed;
        public int Failed;
        public string Current = string.Empty;
    }

    internal sealed class CleanResult
    {
        public long Freed;
        public int Deleted;
        public int Failed;
        public int Recycled;
        public long FreeBefore;
        public long FreeAfter;
        public DateTime Started;
        public DateTime Finished;
        public readonly List<string> Failures = new List<string>();
        public bool RestorePointCreated;
        public string RestorePointMessage;
        public readonly List<string> Warnings = new List<string>();

        public long FreeDelta { get { return FreeAfter - FreeBefore; } }
        public TimeSpan Duration { get { return Finished - Started; } }
    }

    internal sealed class HistoryRecord
    {
        public string Id;
        public DateTime Time;
        public long Freed;
        public long FreeBefore;
        public long FreeAfter;
        public int Deleted;
        public int Failed;
        public double Seconds;
        public string Mode;
        public bool RestorePoint;
        public List<string> Categories = new List<string>();
        public List<string> Failures = new List<string>();
    }
}
