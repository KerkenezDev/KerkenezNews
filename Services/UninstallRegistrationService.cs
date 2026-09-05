using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KerkenezNews.Services
{
    public static class UninstallRegistrationService
    {
        private const string RegistryKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\KerkenezNews";
        public const string CurrentVersion = "1.0.0";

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
