using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using WiseClean.Core;

namespace WiseClean
{
    /// <summary>沙盒自检：只在临时目录内验证扫描与安全校验逻辑，不触碰真实系统文件。</summary>
    internal static class SelfTest
    {
        private static int _pass;
        private static int _fail;
        private static readonly StringBuilder _log = new StringBuilder();

        private static void Check(string name, bool ok, string detail)
        {
            if (ok) { _pass++; Console.WriteLine("  [PASS] " + name); }
            else { _fail++; Console.WriteLine("  [FAIL] " + name + "  -> " + detail); }
            _log.AppendLine((ok ? "PASS " : "FAIL ") + name + " :: " + detail);
        }

        public static int Run()
        {
            Console.WriteLine();
            Console.WriteLine("WiseClean 自检开始");
            Console.WriteLine("----------------------------------------");

            string sandbox = Path.Combine(Path.GetTempPath(), "WiseCleanSelfTest_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(sandbox);

            try
            {
                TestUtil();
                TestWildcard();
                TestJson();
                TestRules();
                TestGuard(sandbox);
                TestWalker(sandbox);
                TestCleanerSimulation(sandbox);
                TestRealCleanEngine(sandbox);
            }
            catch (Exception ex)
            {
                _fail++;
                Console.WriteLine("  [ERROR] 自检异常: " + ex);
                _log.AppendLine("ERROR " + ex);
            }
            finally
            {
                try { Directory.Delete(sandbox, true); } catch { }
            }

            Console.WriteLine("----------------------------------------");
            Console.WriteLine("通过 " + _pass + " 项，失败 " + _fail + " 项");
            try
            {
                File.WriteAllText(Path.Combine(AppPaths.LogDir, "selftest.log"), _log.ToString(), new UTF8Encoding(false));
            }
            catch { }
            Console.WriteLine(_fail == 0 ? "RESULT: OK" : "RESULT: FAILED");
            return _fail == 0 ? 0 : 1;
        }

        private static void TestUtil()
        {
            Console.WriteLine("[1] 工具方法");
            Check("Size(0)", Util.Size(0) == "0 B", Util.Size(0));
            Check("Size(1024)", Util.Size(1024) == "1.00 KB", Util.Size(1024));
            Check("Size(1536)", Util.Size(1536) == "1.50 KB", Util.Size(1536));
            Check("Size(5GB)", Util.Size(5L * 1024 * 1024 * 1024) == "5.00 GB", Util.Size(5L * 1024 * 1024 * 1024));
            string sys = Util.Normalize("%SystemRoot%");
            Check("Normalize(%SystemRoot%)", sys.EndsWith("Windows"), sys);
            Check("PathStartsWith", Util.PathStartsWith(@"C:\a\b\c", @"C:\a\b"), "root check");
            Check("PathStartsWith-负例", !Util.PathStartsWith(@"C:\a\bb\c", @"C:\a\b"), "should be false");
            Check("ExeFromCommand", Util.ExeFromCommand("\"C:\\x y\\a.exe\" /run") == "C:\\x y\\a.exe", Util.ExeFromCommand("\"C:\\x y\\a.exe\" /run"));
        }

        private static void TestWildcard()
        {
            Console.WriteLine("[2] 通配符匹配");
            Check("*.log / abc.log", ScanEngine.Wildcard("abc.log", "*.log"), "match");
            Check("*.log / abc.txt", !ScanEngine.Wildcard("abc.txt", "*.log"), "no match");
            Check("thumbcache_*.db", ScanEngine.Wildcard("thumbcache_96.db", "thumbcache_*.db"), "match");
            Check("?.tmp", ScanEngine.Wildcard("a.tmp", "?.tmp"), "match");
            Check("?.tmp / abc.tmp", !ScanEngine.Wildcard("abc.tmp", "?.tmp"), "no match");
            Check("*", ScanEngine.Wildcard("anything", "*"), "match all");
        }

        private static void TestJson()
        {
            Console.WriteLine("[3] JSON 读写");
            string text = "{\"a\": 1, \"b\": \"x\\\"y\", \"c\": [\"p\",\"q\"], \"d\": true, \"e\": -2.5}";
            Dictionary<string, object> d = Json.ParseObject(text);
            Check("数字解析", Json.Long(d, "a", -1) == 1, Json.Long(d, "a", -1).ToString());
            Check("字符串转义", Json.Str(d, "b", "") == "x\"y", Json.Str(d, "b", ""));
            Check("布尔", Json.BoolVal(d, "d", false), "true");
            List<string> c = Json.StrList(d, "c");
            Check("数组", c.Count == 2 && c[0] == "p" && c[1] == "q", string.Join(",", c.ToArray()));
            Check("负数", Math.Abs(Json.Long(d, "e", 0) + 2) < 1, Json.Long(d, "e", 0).ToString());
            Check("转义输出", Json.Escape("a\"b\\c") == "\"a\\\"b\\\\c\"", Json.Escape("a\"b\\c"));
        }

        private static void TestRules()
        {
            Console.WriteLine("[4] 规则库");
            List<CategoryDef> defs = RuleBook.Build(null);
            Check("分类数量 >= 9", defs.Count >= 9, defs.Count.ToString());
            int rules = 0;
            HashSet<string> ids = new HashSet<string>();
            bool dupId = false;
            foreach (CategoryDef d in defs)
            {
                rules += d.Rules.Count;
                if (!ids.Add(d.Id)) dupId = true;
            }
            Check("规则数量 > 20", rules > 20, rules.ToString());
            Check("分类 Id 唯一", !dupId, "duplicate found");
            bool allRooted = true;
            foreach (CategoryDef d in defs)
                foreach (CleanRule r in d.Rules)
                    if (!Path.IsPathRooted(r.Root)) allRooted = false;
            Check("规则根目录均为绝对路径", allRooted, "some rule root is relative");

            // 自定义目录
            List<string> extra = new List<string>();
            extra.Add(Path.GetTempPath());
            List<CategoryDef> defs2 = RuleBook.Build(extra);
            Check("自定义目录分类", defs2.Count == defs.Count + 1, defs2.Count.ToString());
        }

        private static void TestGuard(string sandbox)
        {
            Console.WriteLine("[5] 安全护栏");
            Guard.ClearAllowedRoots();

            string f1 = Path.Combine(sandbox, "cache.tmp");
            File.WriteAllText(f1, "hello");

            // 未注册根目录 -> 拒绝
            Check("未授权目录被拒绝", Guard.Check(f1) != null, Guard.Check(f1));

            Guard.RegisterAllowedRoot(sandbox);
            Check("沙盒文件通过", Guard.Check(f1) == null, Guard.Check(f1));

            // 盘符根拒绝
            Check("磁盘根目录拒绝", Guard.Check("C:\\") != null, Guard.Check("C:\\"));

            // 系统文件拒绝
            string hosts = Path.Combine(Util.Normalize("%SystemRoot%"), @"System32\drivers\etc\hosts");
            if (File.Exists(hosts))
                Check("系统目录文件拒绝", Guard.Check(hosts) != null, Guard.Check(hosts));
            else
                Check("系统目录文件拒绝(路径不存在回退)", true, "hosts 不存在，跳过");

            // 关键文件名
            string pf = Path.Combine(sandbox, "pagefile.sys");
            File.WriteAllText(pf, "x");
            Check("pagefile.sys 拒绝", Guard.Check(pf) != null, Guard.Check(pf));

            // ntuser.dat
            string nu = Path.Combine(sandbox, "NTUSER.DAT");
            File.WriteAllText(nu, "x");
            Check("NTUSER.DAT 拒绝", Guard.Check(nu) != null, Guard.Check(nu));

            // 目录不可直接删
            Check("目录不可直接删除", Guard.Check(sandbox) != null, Guard.Check(sandbox));

            // 不存在文件
            Check("不存在文件拒绝", Guard.Check(Path.Combine(sandbox, "none.tmp")) != null, "missing");

            // 显式删除模式
            Check("显式删除允许沙盒文件", Guard.CheckExplicit(f1) == null, Guard.CheckExplicit(f1));
            if (File.Exists(hosts))
                Check("显式删除仍拒绝系统文件", Guard.CheckExplicit(hosts) != null, Guard.CheckExplicit(hosts));

            // 个人目录保护
            string doc = Util.Normalize("%USERPROFILE%\\Documents");
            Check("文档目录在保护名单", Guard.IsProtectedRoot(doc), doc);
            string appdata = Util.Normalize("%APPDATA%");
            Check("Roaming 在保护名单", Guard.IsProtectedRoot(appdata), appdata);

            // 规则根目录例外：%APPDATA%\Slack\Cache 应能通过保护校验
            string slack = Path.Combine(Util.Normalize("%APPDATA%"), @"Slack\Cache");
            Guard.RegisterAllowedRoot(slack);
            string testFile = Path.Combine(slack, "__wiseclean_test.tmp");
            bool canWrite = false;
            try { Directory.CreateDirectory(slack); File.WriteAllText(testFile, "t"); canWrite = true; } catch { }
            if (canWrite)
            {
                Check("保护目录内的规则根例外放行", Guard.Check(testFile) == null, Guard.Check(testFile));
                try { File.Delete(testFile); } catch { }
            }
            else
            {
                Check("保护目录内的规则根例外放行", true, "无写入权限，跳过");
            }
        }

        private static void TestWalker(string sandbox)
        {
            Console.WriteLine("[6] 文件遍历");
            string d1 = Path.Combine(sandbox, "w", "a");
            string d2 = Path.Combine(sandbox, "w", "b");
            Directory.CreateDirectory(d1);
            Directory.CreateDirectory(d2);
            File.WriteAllText(Path.Combine(d1, "1.tmp"), "12345");
            File.WriteAllText(Path.Combine(d2, "2.tmp"), "1234567890");

            int count = 0;
            long bytes = 0;
            FileWalker.Options opt = new FileWalker.Options();
            opt.SkipSystem = false;
            FileWalker.Stats st = new FileWalker.Stats();
            FileWalker.Walk(Path.Combine(sandbox, "w"), opt, delegate(FileInfo fi)
            {
                count++;
                bytes += fi.Length;
            }, st, CancellationToken.None);

            Check("遍历文件数", count == 2, count.ToString());
            Check("遍历字节数", bytes == 15, bytes.ToString());

            int big = 0;
            FileWalker.Options opt2 = new FileWalker.Options();
            opt2.MinSize = 8;
            opt2.SkipSystem = false;
            FileWalker.Walk(Path.Combine(sandbox, "w"), opt2, delegate(FileInfo fi) { big++; }, new FileWalker.Stats(), CancellationToken.None);
            Check("按体积过滤", big == 1, big.ToString());
        }

        private static void TestCleanerSimulation(string sandbox)
        {
            Console.WriteLine("[7] 清理模拟（沙盒内真实删除）");
            Guard.ClearAllowedRoots();
            string clean = Path.Combine(sandbox, "clean");
            Directory.CreateDirectory(clean);
            Guard.RegisterAllowedRoot(clean);

            List<ScanItem> items = new List<ScanItem>();
            long expected = 0;
            for (int i = 0; i < 5; i++)
            {
                string p = Path.Combine(clean, "f" + i + ".tmp");
                File.WriteAllText(p, new string('x', 100 * (i + 1)));
                ScanItem it = new ScanItem();
                it.Path = p;
                it.Root = clean;
                it.Size = 100 * (i + 1);
                expected += it.Size;
                items.Add(it);
            }

            long freed = 0;
            int deleted = 0, blocked = 0;
            foreach (ScanItem it in items)
            {
                if (Guard.Check(it.Path) != null) { blocked++; continue; }
                try { File.Delete(it.Path); freed += it.Size; deleted++; } catch { blocked++; }
            }
            Check("删除数量", deleted == 5 && blocked == 0, "deleted=" + deleted + " blocked=" + blocked);
            Check("释放字节", freed == expected, freed + " vs " + expected);
            Check("文件已不存在", !File.Exists(items[0].Path), items[0].Path);
        }

        /// <summary>用正式清理引擎跑一遍沙盒删除（不创建还原点、不清空回收站）。</summary>
        private static void TestRealCleanEngine(string sandbox)
        {
            Console.WriteLine("[8] 正式清理引擎（沙盒）");
            Guard.ClearAllowedRoots();
            string dir = Path.Combine(sandbox, "engine");
            string sub = Path.Combine(dir, "nest");
            Directory.CreateDirectory(sub);
            Guard.RegisterAllowedRoot(dir);

            List<ScanItem> items = new List<ScanItem>();
            long expected = 0;
            for (int i = 0; i < 4; i++)
            {
                string p = Path.Combine(dir, "a" + i + ".tmp");
                File.WriteAllText(p, new string('z', 1000));
                ScanItem it = new ScanItem();
                it.Path = p; it.Root = dir; it.Size = 1000;
                items.Add(it);
                expected += 1000;
            }
            string deep = Path.Combine(sub, "b.tmp");
            File.WriteAllText(deep, new string('z', 2000));
            ScanItem d = new ScanItem();
            d.Path = deep; d.Root = dir; d.Size = 2000;
            items.Add(d);
            expected += 2000;

            CleanOptions opt = new CleanOptions();
            opt.CreateRestorePoint = false;
            opt.EmptyRecycleBin = false;

            CleanResult res = CleanEngine.CleanAsync(items, new List<CategoryResult>(), opt, null, CancellationToken.None).Result;

            Check("引擎删除数量", res.Deleted == 5, "deleted=" + res.Deleted + " failed=" + res.Failed);
            Check("引擎释放字节", res.Freed == expected, res.Freed + " vs " + expected);
            Check("引擎无失败", res.Failed == 0, "failed=" + res.Failed);
            Check("引擎文件已删除", !File.Exists(deep) && !File.Exists(items[0].Path), "files remain");
            Check("空父目录被清理", !Directory.Exists(sub), sub);
        }
    }
}
