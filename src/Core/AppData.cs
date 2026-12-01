using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace WiseClean.Core
{
    internal static class AppPaths
    {
        public static string BaseDir
        {
            get
            {
                string p = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "WiseClean");
                try { Directory.CreateDirectory(p); } catch { }
                return p;
            }
        }

        public static string SettingsFile { get { return Path.Combine(BaseDir, "settings.json"); } }
        public static string HistoryFile { get { return Path.Combine(BaseDir, "history.json"); } }
        public static string LogDir
        {
            get
            {
                string p = Path.Combine(BaseDir, "logs");
                try { Directory.CreateDirectory(p); } catch { }
                return p;
            }
        }
    }

    internal sealed class Settings
    {
        public bool CreateRestorePoint = true;
        public bool AutoElevate = true;
        public bool ConfirmBeforeClean = true;
        public List<string> ExtraScanRoots = new List<string>();
        public string BigFileRoot = string.Empty;
        public int BigFileMinMb = 500;
        public string DupRoot = string.Empty;

        private static Settings _current;

        public static Settings Current
        {
            get
            {
                if (_current == null) _current = Load();
                return _current;
            }
        }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (File.Exists(AppPaths.SettingsFile))
                {
                    string txt = File.ReadAllText(AppPaths.SettingsFile, Encoding.UTF8);
                    Dictionary<string, object> d = Json.ParseObject(txt);
                    s.CreateRestorePoint = Json.BoolVal(d, "createRestorePoint", true);
                    s.AutoElevate = Json.BoolVal(d, "autoElevate", true);
                    s.ConfirmBeforeClean = Json.BoolVal(d, "confirmBeforeClean", true);
                    s.ExtraScanRoots = Json.StrList(d, "extraScanRoots");
                    s.BigFileRoot = Json.Str(d, "bigFileRoot", string.Empty);
                    s.BigFileMinMb = (int)Json.Long(d, "bigFileMinMb", 500);
                    s.DupRoot = Json.Str(d, "dupRoot", string.Empty);
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("{\n");
                sb.Append("  \"createRestorePoint\": ").Append(Json.Bool(CreateRestorePoint)).Append(",\n");
                sb.Append("  \"autoElevate\": ").Append(Json.Bool(AutoElevate)).Append(",\n");
                sb.Append("  \"confirmBeforeClean\": ").Append(Json.Bool(ConfirmBeforeClean)).Append(",\n");
                sb.Append("  \"extraScanRoots\": ").Append(Json.Arr(ExtraScanRoots)).Append(",\n");
                sb.Append("  \"bigFileRoot\": ").Append(Json.Escape(BigFileRoot)).Append(",\n");
                sb.Append("  \"bigFileMinMb\": ").Append(Json.Num(BigFileMinMb)).Append(",\n");
                sb.Append("  \"dupRoot\": ").Append(Json.Escape(DupRoot)).Append("\n");
                sb.Append("}");
                File.WriteAllText(AppPaths.SettingsFile, sb.ToString(), new UTF8Encoding(true));
            }
            catch { }
        }
    }

    internal static class HistoryStore
    {
        public static List<HistoryRecord> Load()
        {
            List<HistoryRecord> list = new List<HistoryRecord>();
            try
            {
                if (!File.Exists(AppPaths.HistoryFile)) return list;
                string txt = File.ReadAllText(AppPaths.HistoryFile, Encoding.UTF8);
                List<object> arr = Json.ParseArray(txt);
                foreach (object o in arr)
                {
                    Dictionary<string, object> d = o as Dictionary<string, object>;
                    if (d == null) continue;
                    HistoryRecord r = new HistoryRecord();
                    r.Id = Json.Str(d, "id", Guid.NewGuid().ToString("N"));
                    DateTime t;
                    if (DateTime.TryParse(Json.Str(d, "time", ""), out t)) r.Time = t;
                    r.Freed = Json.Long(d, "freed", 0);
                    r.FreeBefore = Json.Long(d, "freeBefore", 0);
                    r.FreeAfter = Json.Long(d, "freeAfter", 0);
                    r.Deleted = (int)Json.Long(d, "deleted", 0);
                    r.Failed = (int)Json.Long(d, "failed", 0);
                    r.Seconds = Json.Long(d, "seconds", 0);
                    r.Mode = Json.Str(d, "mode", "智能清理");
                    r.RestorePoint = Json.BoolVal(d, "restorePoint", false);
                    r.Categories = Json.StrList(d, "categories");
                    r.Failures = Json.StrList(d, "failures");
                    list.Add(r);
                }
            }
            catch { }
            return list;
        }

        public static void Append(HistoryRecord r)
        {
            try
            {
                List<HistoryRecord> list = Load();
                list.Insert(0, r);
                if (list.Count > 100) list.RemoveRange(100, list.Count - 100);
                Save(list);
            }
            catch { }
        }

        public static void Save(List<HistoryRecord> list)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("[");
                for (int i = 0; i < list.Count; i++)
                {
                    HistoryRecord r = list[i];
                    if (i > 0) sb.Append(",");
                    sb.Append("\n{");
                    sb.Append("\"id\":").Append(Json.Escape(r.Id));
                    sb.Append(",\"time\":").Append(Json.Escape(r.Time.ToString("yyyy-MM-dd HH:mm:ss")));
                    sb.Append(",\"freed\":").Append(Json.Num(r.Freed));
                    sb.Append(",\"freeBefore\":").Append(Json.Num(r.FreeBefore));
                    sb.Append(",\"freeAfter\":").Append(Json.Num(r.FreeAfter));
                    sb.Append(",\"deleted\":").Append(Json.Num(r.Deleted));
                    sb.Append(",\"failed\":").Append(Json.Num(r.Failed));
                    sb.Append(",\"seconds\":").Append(Json.Num(r.Seconds));
                    sb.Append(",\"mode\":").Append(Json.Escape(r.Mode));
                    sb.Append(",\"restorePoint\":").Append(Json.Bool(r.RestorePoint));
                    sb.Append(",\"categories\":").Append(Json.Arr(r.Categories));
                    sb.Append(",\"failures\":").Append(Json.Arr(r.Failures));
                    sb.Append("}");
                }
                sb.Append("\n]");
                File.WriteAllText(AppPaths.HistoryFile, sb.ToString(), new UTF8Encoding(true));
            }
            catch { }
        }

        public static void Clear()
        {
            try { if (File.Exists(AppPaths.HistoryFile)) File.Delete(AppPaths.HistoryFile); } catch { }
        }

        public static void ExportCsv(string path, List<HistoryRecord> list)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("时间,释放空间(字节),清理前可用,清理后可用,删除文件数,失败数,耗时(秒),模式,还原点");
            foreach (HistoryRecord r in list)
            {
                sb.Append(r.Time.ToString("yyyy-MM-dd HH:mm:ss")).Append(',');
                sb.Append(r.Freed).Append(',');
                sb.Append(r.FreeBefore).Append(',');
                sb.Append(r.FreeAfter).Append(',');
                sb.Append(r.Deleted).Append(',');
                sb.Append(r.Failed).Append(',');
                sb.Append(Json.Num(r.Seconds)).Append(',');
                sb.Append('"').Append(r.Mode).Append("\",");
                sb.Append(r.RestorePoint ? "是" : "否");
                sb.AppendLine();
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }
    }
}
