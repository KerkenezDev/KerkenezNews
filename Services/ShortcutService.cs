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

        public static string SuiteStartMenuShortcutPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            "Kerkenez",
            "Kerkenez News.lnk");

        public static bool ShortcutsExist => File.Exists(DesktopShortcutPath) ||
                                             File.Exists(StartMenuShortcutPath) ||
                                             File.Exists(SuiteStartMenuShortcutPath);

        /// <summary>
        /// Auto-heals existing Desktop and Start Menu shortcuts if they already exist on disk.
        /// Does NOT recreate shortcuts if the user intentionally deleted them.
        /// </summary>
        public static void HealExistingShortcuts()
        {
            try
            {
                Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;

                dynamic shell = Activator.CreateInstance(shellType)!;
                string exePath = Application.ExecutablePath;
                string appDir = AppDomain.CurrentDomain.BaseDirectory;

                HealShortcutIfPresent(shell, DesktopShortcutPath, exePath, appDir);
                HealShortcutIfPresent(shell, StartMenuShortcutPath, exePath, appDir);
                HealShortcutIfPresent(shell, SuiteStartMenuShortcutPath, exePath, appDir);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ShortcutService] Error auto-healing shortcuts: {ex.Message}");
            }
        }

        private static void HealShortcutIfPresent(dynamic shell, string shortcutPath, string currentExePath, string currentAppDir)
        {
            try
            {
                if (!File.Exists(shortcutPath)) return;

                dynamic shortcut = shell.CreateShortcut(shortcutPath);
                string existingTarget = shortcut.TargetPath ?? "";
                string existingWorkingDir = shortcut.WorkingDirectory ?? "";
                string existingIcon = shortcut.IconLocation ?? "";

                bool needsHeal = !string.Equals(existingTarget, currentExePath, StringComparison.OrdinalIgnoreCase) ||
                                 !string.Equals(existingWorkingDir, currentAppDir, StringComparison.OrdinalIgnoreCase) ||
                                 !existingIcon.StartsWith(currentExePath, StringComparison.OrdinalIgnoreCase);

                if (needsHeal)
                {
                    shortcut.TargetPath = currentExePath;
                    shortcut.WorkingDirectory = currentAppDir;
                    shortcut.Description = "Kerkenez News - Local-first news feed reader with optional AI briefing";
                    shortcut.IconLocation = $"{currentExePath},0";
                    shortcut.Save();
                    System.Diagnostics.Debug.WriteLine($"[ShortcutService] Healed shortcut: {shortcutPath} -> {currentExePath}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ShortcutService] Error healing {shortcutPath}: {ex.Message}");
            }
        }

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
                    string? desktopDir = Path.GetDirectoryName(DesktopShortcutPath);
                    if (!string.IsNullOrWhiteSpace(desktopDir))
                    {
                        Directory.CreateDirectory(desktopDir);
                    }

                    dynamic shortcut = shell.CreateShortcut(DesktopShortcutPath);
                    shortcut.TargetPath = exePath;
                    shortcut.WorkingDirectory = appDir;
                    shortcut.Description = "Kerkenez News - Local-first news feed reader with optional AI briefing";
                    shortcut.IconLocation = $"{exePath},0";
                    shortcut.Save();
                }

                if (createStartMenu)
                {
                    string? suiteDir = Path.GetDirectoryName(SuiteStartMenuShortcutPath);
                    if (!string.IsNullOrWhiteSpace(suiteDir))
                    {
                        Directory.CreateDirectory(suiteDir);
                    }

                    dynamic shortcut = shell.CreateShortcut(SuiteStartMenuShortcutPath);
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
                if (File.Exists(SuiteStartMenuShortcutPath)) File.Delete(SuiteStartMenuShortcutPath);

                string suiteFolder = Path.GetDirectoryName(SuiteStartMenuShortcutPath)!;
                if (Directory.Exists(suiteFolder) &&
                    Directory.GetFiles(suiteFolder).Length == 0 &&
                    Directory.GetDirectories(suiteFolder).Length == 0)
                {
                    Directory.Delete(suiteFolder, false);
                }
            }
            catch { }
        }
    }
}
