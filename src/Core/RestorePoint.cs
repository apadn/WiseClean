using System;
using System.Management;
using Microsoft.Win32;

namespace WiseClean.Core
{
    internal sealed class RestorePointResult
    {
        public bool Success;
        public string Message = string.Empty;
    }

    /// <summary>系统还原点：清理前的最后一道保险。</summary>
    internal static class RestorePoint
    {
        private const uint BEGIN_SYSTEM_CHANGE = 100;
        private const uint APPLICATION_INSTALL = 0;

        public static bool IsProtectionEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore"))
                {
                    if (k == null) return false;
                    object v = k.GetValue("DisableSR");
                    if (v != null && Convert.ToInt32(v) == 1) return false;
                    object rpi = k.GetValue("RPSessionInterval");
                    if (rpi != null && Convert.ToInt32(rpi) == 0) return false;
                }
                return true;
            }
            catch { return false; }
        }

        public static RestorePointResult Enable(string drive)
        {
            RestorePointResult r = new RestorePointResult();
            if (!Util.IsAdmin())
            {
                r.Message = "开启系统保护需要管理员权限";
                return r;
            }
            try
            {
                ManagementScope scope = new ManagementScope("\\\\localhost\\root\\default");
                scope.Connect();
                using (ManagementClass mc = new ManagementClass(scope, new ManagementPath("SystemRestore"), null))
                {
                    mc.InvokeMethod("Enable", new object[] { drive });
                }
                r.Success = true;
                r.Message = "已为 " + drive + " 开启系统保护";
            }
            catch (Exception ex)
            {
                r.Message = "开启失败：" + ex.Message;
            }
            return r;
        }

        public static RestorePointResult TryCreate(string description)
        {
            RestorePointResult r = new RestorePointResult();
            if (!Util.IsAdmin())
            {
                r.Message = "未以管理员身份运行，跳过创建还原点";
                return r;
            }
            if (!IsProtectionEnabled())
            {
                r.Message = "系统保护未开启，跳过创建还原点（建议在设置中开启）";
                return r;
            }
            try
            {
                ManagementScope scope = new ManagementScope("\\\\localhost\\root\\default");
                scope.Connect();
                using (ManagementClass mc = new ManagementClass(scope, new ManagementPath("SystemRestore"), null))
                {
                    ManagementBaseObject inParams = mc.GetMethodParameters("CreateRestorePoint");
                    inParams["Description"] = description;
                    inParams["RestorePointType"] = APPLICATION_INSTALL;
                    inParams["EventType"] = BEGIN_SYSTEM_CHANGE;
                    ManagementBaseObject outParams = mc.InvokeMethod("CreateRestorePoint", inParams, null);
                    uint ret = 0;
                    if (outParams != null && outParams.Properties["ReturnValue"] != null)
                        ret = Convert.ToUInt32(outParams.Properties["ReturnValue"].Value);
                    if (ret == 0)
                    {
                        r.Success = true;
                        r.Message = "已创建系统还原点";
                    }
                    else
                    {
                        r.Message = "创建还原点失败（返回码 " + ret + "），可能是系统保护未开启或过于频繁";
                    }
                }
            }
            catch (Exception ex)
            {
                r.Message = "创建还原点失败：" + ex.Message;
            }
            return r;
        }

        public static int CountPoints()
        {
            int n = 0;
            try
            {
                ManagementScope scope = new ManagementScope("\\\\localhost\\root\\default");
                scope.Connect();
                ObjectQuery q = new ObjectQuery("SELECT * FROM SystemRestore");
                ManagementObjectSearcher s = new ManagementObjectSearcher(scope, q);
                foreach (ManagementObject o in s.Get()) { n++; }
                s.Dispose();
            }
            catch { }
            return n;
        }
    }
}
