using System;
using System.Collections.Generic;
using System.IO;

namespace WiseClean.Core
{
    /// <summary>清理规则库：定义每个分类要扫描哪些目录、匹配什么文件。</summary>
    internal static class RuleBook
    {
        private static CleanRule R(string root, string[] patterns, int depth)
        {
            return R(root, patterns, depth, null, 0, -1);
        }

        private static CleanRule R(string root, string[] patterns, int depth, string[] includeDirs, long minSize, int minAgeDays)
        {
            CleanRule r = new CleanRule();
            r.Root = Util.Normalize(root);
            r.Patterns = patterns;
            r.MaxDepth = depth;
            r.IncludeDirNames = includeDirs;
            r.MinSize = minSize;
            r.MinAgeDays = minAgeDays;
            return r;
        }

        private static readonly string[] ChromiumCacheDirs = new string[]
        {
            "Cache", "Cache_Data", "Code Cache", "GPUCache", "ShaderCache", "GrShaderCache",
            "DawnCache", "GraphiteDawnCache", "Media Cache", "CacheStorage", "ScriptCache",
            "Service Worker", "blob_storage"
        };

        public static List<CategoryDef> Build(List<string> extraCustomRoots)
        {
            List<CategoryDef> list = new List<CategoryDef>();

            // ---------------- 1. 系统临时文件 ----------------
            CategoryDef temp = new CategoryDef();
            temp.Id = "sys-temp";
            temp.Name = "系统临时文件";
            temp.Desc = "程序运行时产生的临时文件，绝大多数已无用";
            temp.Glyph = "\uE74D";
            temp.Accent = "#22C55E";
            temp.Risk = RiskLevel.Safe;
            temp.Notice = "临时目录中的文件由系统与各类程序使用，正在被占用的文件会自动跳过。";
            temp.Rules.Add(R("%TEMP%", null, -1));
            temp.Rules.Add(R("%SystemRoot%\\Temp", null, 4));
            temp.Rules.Add(R("%LOCALAPPDATA%\\Microsoft\\Windows\\INetCache", null, 4));
            temp.Rules.Add(R("%LOCALAPPDATA%\\Temp", null, -1));
            list.Add(temp);

            // ---------------- 2. 系统缓存与预读取 ----------------
            CategoryDef cache = new CategoryDef();
            cache.Id = "win-cache";
            cache.Name = "系统缓存";
            cache.Desc = "缩略图、图标、字体与预读取缓存";
            cache.Glyph = "\uE8B7";
            cache.Accent = "#38BDF8";
            cache.Risk = RiskLevel.Low;
            cache.Notice = "删除后系统会在使用过程中自动重建，首次打开资源管理器可能稍慢一点点。";
            cache.Rules.Add(R("%LOCALAPPDATA%\\Microsoft\\Windows\\Explorer", new string[] { "thumbcache_*.db", "iconcache_*.db" }, 0));
            cache.Rules.Add(R("%LOCALAPPDATA%\\Microsoft\\Windows\\Explorer\\ThumbCacheToDelete", null, 2));
            cache.Rules.Add(R("%LOCALAPPDATA%\\Microsoft\\Windows\\Caches", null, 2));
            cache.Rules.Add(R("%LOCALAPPDATA%\\FontCache", null, 3));
            cache.Rules.Add(R("%SystemRoot%\\Prefetch", new string[] { "*.pf" }, 0));
            cache.Rules.Add(R("%SystemRoot%\\ServiceProfiles\\LocalService\\AppData\\Local\\FontCache", null, 3));
            list.Add(cache);

            // ---------------- 3. Windows 更新与安装残留 ----------------
            CategoryDef upd = new CategoryDef();
            upd.Id = "win-update";
            upd.Name = "Windows 更新残留";
            upd.Desc = "已安装完的更新安装包、补丁日志与分发缓存";
            upd.Glyph = "\uE895";
            upd.Accent = "#A78BFA";
            upd.Risk = RiskLevel.Low;
            upd.RequiresAdmin = true;
            upd.Notice = "更新下载缓存在补丁安装完成后即可安全删除，系统更新会自动重新获取。";
            upd.Rules.Add(R("%SystemRoot%\\SoftwareDistribution\\Download", null, 8));
            upd.Rules.Add(R("%SystemRoot%\\Logs\\CBS", null, 2));
            upd.Rules.Add(R("%SystemRoot%\\Logs\\DISM", null, 2));
            upd.Rules.Add(R("%SystemRoot%\\Logs\\WindowsUpdate", null, 2));
            upd.Rules.Add(R("%SystemRoot%\\ServiceProfiles\\NetworkService\\AppData\\Local\\Microsoft\\Windows\\DeliveryOptimization\\Cache", null, 6));
            list.Add(upd);

            // ---------------- 4. 回收站 ----------------
            CategoryDef recycle = new CategoryDef();
            recycle.Id = "recycle";
            recycle.Name = "回收站";
            recycle.Desc = "你删除但仍占用磁盘空间的文件";
            recycle.Glyph = "\uE74D";
            recycle.Accent = "#F59E0B";
            recycle.Risk = RiskLevel.Medium;
            recycle.IsSpecial = true;
            recycle.DefaultSelected = false;
            recycle.Notice = "清空后无法通过回收站恢复，请确认其中没有你还需要的文件。";
            list.Add(recycle);

            // ---------------- 5. 浏览器缓存 ----------------
            CategoryDef br = new CategoryDef();
            br.Id = "browser";
            br.Name = "浏览器缓存";
            br.Desc = "网页图片、脚本缓存（不影响书签、密码与历史记录）";
            br.Glyph = "\uE774";
            br.Accent = "#34D399";
            br.Risk = RiskLevel.Safe;
            br.Notice = "只清理缓存文件，不会动你的书签、登录状态、密码与浏览历史。建议先关闭浏览器。";
            string[] chromiumRoots = new string[]
            {
                "%LOCALAPPDATA%\\Google\\Chrome\\User Data",
                "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data",
                "%LOCALAPPDATA%\\BraveSoftware\\Brave-Browser\\User Data",
                "%LOCALAPPDATA%\\Chromium\\User Data",
                "%LOCALAPPDATA%\\Vivaldi\\User Data",
                "%LOCALAPPDATA%\\Tencent\\QQBrowser\\User Data",
                "%LOCALAPPDATA%\\360Chrome\\Chrome\\User Data"
            };
            foreach (string root in chromiumRoots)
                br.Rules.Add(R(root, null, 6, ChromiumCacheDirs, 0, -1));

            string[] ffCacheDirs = new string[] { "cache2", "startupCache", "shader-cache", "thumbnails", "OfflineCache" };
            br.Rules.Add(R("%LOCALAPPDATA%\\Mozilla\\Firefox\\Profiles", null, 6, ffCacheDirs, 0, -1));
            br.Rules.Add(R("%APPDATA%\\Mozilla\\Firefox\\Profiles", null, 6, ffCacheDirs, 0, -1));
            br.Rules.Add(R("%APPDATA%\\Opera Software\\Opera Stable", null, 5, new string[] { "Cache", "Code Cache", "GPUCache" }, 0, -1));
            list.Add(br);

            // ---------------- 6. 日志与崩溃转储 ----------------
            CategoryDef logs = new CategoryDef();
            logs.Id = "logs";
            logs.Name = "日志与崩溃转储";
            logs.Desc = "系统日志、错误报告与内存转储文件";
            logs.Glyph = "\uE8A5";
            logs.Accent = "#F87171";
            logs.Risk = RiskLevel.Safe;
            logs.RequiresAdmin = true;
            logs.Notice = "日志与崩溃转储仅用于问题排查，清理后不影响系统运行。";
            logs.Rules.Add(R("%SystemRoot%\\Logs", new string[] { "*.log", "*.etl", "*.evtx.old", "*.cab" }, -1));
            logs.Rules.Add(R("%SystemRoot%\\Minidump", new string[] { "*.dmp" }, 1));
            logs.Rules.Add(R("%SystemRoot%\\MEMORY.DMP", null, 0));
            logs.Rules.Add(R("%LOCALAPPDATA%\\CrashDumps", new string[] { "*.dmp" }, 2));
            logs.Rules.Add(R("%ProgramData%\\Microsoft\\Windows\\WER\\ReportArchive", null, 4));
            logs.Rules.Add(R("%ProgramData%\\Microsoft\\Windows\\WER\\ReportQueue", null, 4));
            logs.Rules.Add(R("%ProgramData%\\Microsoft\\Windows\\WER\\Temp", null, 4));
            list.Add(logs);

            // ---------------- 7. 应用程序缓存 ----------------
            CategoryDef app = new CategoryDef();
            app.Id = "app-cache";
            app.Name = "应用程序缓存";
            app.Desc = "Teams / Slack / Discord / VS Code 等软件的缓存";
            app.Glyph = "\uE74C";
            app.Accent = "#FBBF24";
            app.Risk = RiskLevel.Safe;
            app.Notice = "清理前建议关闭对应软件，正在运行时相关文件会被自动跳过。";
            string[] appCacheDirs = new string[] { "Cache", "Code Cache", "GPUCache", "CachedData", "logs", "tmp", "Service Worker", "CacheStorage" };
            app.Rules.Add(R("%APPDATA%\\Microsoft\\Teams", null, 5, appCacheDirs, 0, -1));
            app.Rules.Add(R("%APPDATA%\\Microsoft\\Teams - Classic", null, 5, appCacheDirs, 0, -1));
            app.Rules.Add(R("%APPDATA%\\Slack", null, 5, appCacheDirs, 0, -1));
            app.Rules.Add(R("%APPDATA%\\discord", null, 5, appCacheDirs, 0, -1));
            app.Rules.Add(R("%APPDATA%\\Code", null, 5, appCacheDirs, 0, -1));
            app.Rules.Add(R("%APPDATA%\\Code - Insiders", null, 5, appCacheDirs, 0, -1));
            app.Rules.Add(R("%APPDATA%\\Postman", null, 5, appCacheDirs, 0, -1));
            app.Rules.Add(R("%APPDATA%\\Notion", null, 5, appCacheDirs, 0, -1));
            list.Add(app);

            // ---------------- 8. 开发缓存 ----------------
            CategoryDef dev = new CategoryDef();
            dev.Id = "dev-cache";
            dev.Name = "开发工具缓存";
            dev.Desc = "npm / pip / NuGet 等包管理器缓存";
            dev.Glyph = "\uE943";
            dev.Accent = "#818CF8";
            dev.Risk = RiskLevel.Low;
            dev.DefaultSelected = false;
            dev.Notice = "清理后下次构建需要重新下载依赖包，网络不佳时请谨慎。";
            dev.Rules.Add(R("%LOCALAPPDATA%\\npm-cache", null, -1));
            dev.Rules.Add(R("%LOCALAPPDATA%\\pip\\Cache", null, -1));
            dev.Rules.Add(R("%LOCALAPPDATA%\\Yarn\\Cache", null, -1));
            dev.Rules.Add(R("%LOCALAPPDATA%\\NuGet\\Cache", null, -1));
            dev.Rules.Add(R("%LOCALAPPDATA%\\Microsoft\\VisualStudio\\Packages", null, 4));
            list.Add(dev);

            // ---------------- 9. 安装包残留 ----------------
            CategoryDef ins = new CategoryDef();
            ins.Id = "installers";
            ins.Name = "下载的安装包";
            ins.Desc = "下载目录中体积较大的安装包（可能是你的个人文件）";
            ins.Glyph = "\uE7B8";
            ins.Accent = "#FB923C";
            ins.Risk = RiskLevel.Medium;
            ins.DefaultSelected = false;
            ins.Notice = "这里是你下载目录里的安装包，清理后无法找回，请逐项确认。";
            ins.Rules.Add(R("%USERPROFILE%\\Downloads",
                new string[] { "*.exe", "*.msi", "*.msix", "*.appx", "*.zip", "*.7z", "*.rar", "*.iso", "*.img", "*.gz" },
                -1, null, 20L * 1024 * 1024, 7));
            list.Add(ins);

            // ---------------- 10. 自定义目录 ----------------
            if (extraCustomRoots != null && extraCustomRoots.Count > 0)
            {
                CategoryDef cus = new CategoryDef();
                cus.Id = "custom";
                cus.Name = "自定义扫描目录";
                cus.Desc = "你在设置中添加的额外扫描目录";
                cus.Glyph = "\uE8B7";
                cus.Accent = "#60A5FA";
                cus.Risk = RiskLevel.Medium;
                cus.DefaultSelected = false;
                cus.Notice = "这些目录来自你的自定义设置，只匹配临时/日志类文件。";
                foreach (string p in extraCustomRoots)
                    cus.Rules.Add(R(p, new string[] { "*.tmp", "*.log", "*.bak", "*.old", "*.cache", "*.dmp", "~*" }, -1, null, 1024, 3));
                list.Add(cus);
            }

            return list;
        }
    }
}
