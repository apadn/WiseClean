using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using WiseClean.Core;

namespace WiseClean
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length > 0 && string.Equals(args[0], "--selftest", StringComparison.OrdinalIgnoreCase))
            {
                Util.AttachParentConsole();
                int code = SelfTest.Run();
                Environment.ExitCode = code;
                return;
            }

            if (args.Length > 0 && string.Equals(args[0], "--duptest", StringComparison.OrdinalIgnoreCase))
            {
                Util.AttachParentConsole();
                string root = args.Length > 1 ? args[1] : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine("duplicate scan root: " + root);
                DateTime t0 = DateTime.Now;
                try
                {
                    var task = WiseClean.Core.DuplicateFinder.FindAsync(
                        new System.Collections.Generic.List<string> { root },
                        1024 * 1024, null, System.Threading.CancellationToken.None);
                    bool done = task.Wait(TimeSpan.FromMinutes(10));
                    if (!done)
                    {
                        sb.AppendLine("TIMEOUT after 10 minutes");
                        Environment.ExitCode = 3;
                    }
                    else
                    {
                        var list = task.Result;
                        sb.AppendLine("groups=" + list.Count + " elapsed=" + (DateTime.Now - t0).TotalSeconds.ToString("0.0") + "s");
                        for (int i = 0; i < list.Count && i < 8; i++)
                            sb.AppendLine("  " + Util.Size(list[i].Size) + " x" + list[i].Files.Count + " wasted=" + Util.Size(list[i].Wasted));
                        Environment.ExitCode = 0;
                    }
                }
                catch (Exception ex)
                {
                    sb.AppendLine("EXCEPTION: " + ex);
                    Environment.ExitCode = 2;
                }
                Console.WriteLine(sb.ToString());
                try { System.IO.File.WriteAllText(System.IO.Path.Combine(AppPaths.LogDir, "duptest.log"), sb.ToString()); } catch { }
                return;
            }

            if (args.Length > 0 && string.Equals(args[0], "--smoke", StringComparison.OrdinalIgnoreCase))
            {
                Util.AttachParentConsole();
                string diag = Path.Combine(AppPaths.LogDir, "smoke.log");
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Util.EnableDpi();
                    UI.Theme.InitScale();
                    UI.MainForm.SmokeMode = true;
                    UI.MainForm f = new UI.MainForm();
                    f.Show();
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(800);
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(800);
                    Application.DoEvents();
                    File.WriteAllText(diag, "OK bounds=" + f.Bounds.ToString() + " visible=" + f.Visible);

                    // 真实扫描一次（只读），用于验证扫描引擎与页面渲染
                    try
                    {
                        var rep = WiseClean.Core.ScanEngine.ScanAsync(
                            WiseClean.Core.RuleBook.Build(null), null,
                            System.Threading.CancellationToken.None).Result;
                        f.Report = rep;
                        f.RefreshReport();
                        Application.DoEvents();
                        File.AppendAllText(diag, "\r\nscan: " + rep.TotalFiles + " files, " + WiseClean.Core.Util.Size(rep.TotalSize));
                    }
                    catch (Exception ex2)
                    {
                        File.AppendAllText(diag, "\r\nscan failed: " + ex2.Message);
                    }

                    // 渲染遮罩层（带取消按钮）
                    f.BeginTask("正在查找重复文件…", "按体积分组 → 快速指纹 → 完整哈希（已排除 AppData 等缓存目录）");
                    f.BusyUpdate("正在统计文件…", "已扫描 12,438 个文件", 12438, 0, -1);
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(300);
                    Application.DoEvents();
                    using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(System.IO.Path.Combine(AppPaths.LogDir, "overlay.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Control ov = f.OverlayControl;
                    if (ov != null)
                    {
                        using (System.Drawing.Bitmap bmp2 = new System.Drawing.Bitmap(ov.Width, ov.Height))
                        {
                            ov.DrawToBitmap(bmp2, new System.Drawing.Rectangle(0, 0, ov.Width, ov.Height));
                            bmp2.Save(System.IO.Path.Combine(AppPaths.LogDir, "overlay-only.png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                    f.EndTask();
                    Application.DoEvents();
                    string[] pages = new string[] { "overview", "junk", "dup", "big", "residue", "startup", "history", "settings" };
                    foreach (string pg in pages)
                    {
                        f.GoTo(pg);
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(400);
                        Application.DoEvents();
                        using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(f.Width, f.Height))
                        {
                            f.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, f.Width, f.Height));
                            bmp.Save(System.IO.Path.Combine(AppPaths.LogDir, "page-" + pg + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                    // 顺便渲染一个对话框到图片，验证弹窗绘制
                    UI.SimpleDialog d = new UI.SimpleDialog("确认清理",
                        "预计释放 8.14 GB 空间，是否继续？",
                        "将清理 2464 个文件，涉及：系统临时文件、Windows 更新残留、日志与崩溃转储。清理前会尝试创建系统还原点作为保护。",
                        "开始清理", "取消", false);
                    d.StartPosition = FormStartPosition.Manual;
                    d.Location = new System.Drawing.Point(10, 10);
                    d.Show();
                    Application.DoEvents();
                    using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(d.Width, d.Height))
                    {
                        d.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, d.Width, d.Height));
                        bmp.Save(System.IO.Path.Combine(AppPaths.LogDir, "dialog-preview.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    d.Close();

                    f.Close();
                    Console.WriteLine("SMOKE OK");
                    Environment.ExitCode = 0;
                }
                catch (Exception ex)
                {
                    try { File.WriteAllText(diag, ex.ToString()); } catch { }
                    Console.WriteLine("SMOKE FAILED: " + ex);
                    Environment.ExitCode = 2;
                }
                return;
            }

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Util.EnableDpi();
                UI.Theme.InitScale();

                Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
                {
                    MessageBox.Show(e.Exception.ToString(), "WiseClean 出错了");
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
                {
                    try
                    {
                        File.AppendAllText(Path.Combine(AppPaths.LogDir, "crash.log"),
                            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + e.ExceptionObject + Environment.NewLine);
                    }
                    catch { }
                };

                Application.Run(new UI.MainForm());
            }
            catch (Exception ex)
            {
                Util.AttachParentConsole();
                Console.WriteLine("启动失败：" + ex);
                MessageBox.Show(ex.Message, "WiseClean 启动失败");
            }
        }
    }
}
