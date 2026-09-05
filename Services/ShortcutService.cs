using System;
using System.IO;
using System.Windows.Forms;

namespace KerkenezNews.Services
{
    public static class ShortcutService
    {
        public static string DesktopShortcutPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "Kerkenez News.lnk");

        public static string StartMenuShortcutPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            "Kerkenez News.lnk");

        public static bool ShortcutsExist => File.Exists(DesktopShortcutPath) || File.Exists(StartMenuShortcutPath);

        public static bool CreateShortcuts(bool createDesktop = true, bool createStartMenu = true)
        {
            try
            {
                Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return false;

                dynamic shell = Activator.CreateInstance(shellType)!;
                string exePath = Application.ExecutablePath;
                string appDir = AppDomain.CurrentDomain.BaseDirectory;

                if (createDesktop)
                {
                    dynamic shortcut = shell.CreateShortcut(DesktopShortcutPath);
                    shortcut.TargetPath = exePath;
                    shortcut.WorkingDirectory = appDir;
                    shortcut.Description = "Kerkenez News - Local-first news feed reader with optional AI briefing";
                    shortcut.IconLocation = $"{exePath},0";
                    shortcut.Save();
                }

                if (createStartMenu)
                {
                    dynamic shortcut = shell.CreateShortcut(StartMenuShortcutPath);
                    shortcut.TargetPath = exePath;
                    shortcut.WorkingDirectory = appDir;
                    shortcut.Description = "Kerkenez News - Local-first news feed reader with optional AI briefing";
                    shortcut.IconLocation = $"{exePath},0";
                    shortcut.Save();
                }

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ShortcutService] Error creating shortcuts: {ex.Message}");
                return false;
            }
        }

        public static void RemoveShortcuts()
        {
            try
            {
                if (File.Exists(DesktopShortcutPath)) File.Delete(DesktopShortcutPath);
                if (File.Exists(StartMenuShortcutPath)) File.Delete(StartMenuShortcutPath);
            }
            catch { }
        }
    }
}
