using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KerkenezNews.Services
{
    public static class UninstallRegistrationService
    {
        private const string RegistryKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\KerkenezNews";
        public static string CurrentVersion => ConfigService.GetCurrentVersion();

        public static void RegisterOrUpdate()
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RegistryKeyPath);
                if (key == null) return;

                string exePath = Application.ExecutablePath;
                string appDir = AppDomain.CurrentDomain.BaseDirectory;

                key.SetValue("DisplayName", "Kerkenez News", RegistryValueKind.String);
                key.SetValue("DisplayVersion", CurrentVersion, RegistryValueKind.String);
                key.SetValue("Publisher", "Kerkenez", RegistryValueKind.String);
                key.SetValue("DisplayIcon", $"{exePath},0", RegistryValueKind.String);
                key.SetValue("InstallLocation", appDir, RegistryValueKind.String);
                key.SetValue("UninstallString", $"\"{exePath}\" --uninstall", RegistryValueKind.String);
                key.SetValue("QuietUninstallString", $"\"{exePath}\" --uninstall --quiet", RegistryValueKind.String);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("Comments", "Local-first news feed reader with optional AI briefing", RegistryValueKind.String);

                // InstallDate (only set if not already present)
                if (key.GetValue("InstallDate") == null)
                {
                    key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"), RegistryValueKind.String);
                }

                // Estimated size in KB for Windows Settings / Add & Remove Programs
                try
                {
                    if (Directory.Exists(appDir))
                    {
                        var dirInfo = new DirectoryInfo(appDir);
                        long totalBytes = 0;
                        foreach (var f in dirInfo.EnumerateFiles("*", SearchOption.TopDirectoryOnly))
                        {
                            totalBytes += f.Length;
                        }
                        key.SetValue("EstimatedSize", (int)(totalBytes / 1024), RegistryValueKind.DWord);
                    }
                }
                catch { }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[UninstallService] Registry error: {ex.Message}");
            }
        }

        public static void Unregister()
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(RegistryKeyPath, false);
            }
            catch { }
        }
    }
}
