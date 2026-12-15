using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KerkenezNews.Languages;
using KerkenezNews.Services;
using KerkenezNews.UI;

namespace KerkenezNews
{
    static class Program
    {
        private const string MainUiMutexName = @"Global\KerkenezNews_MainUI_Mutex";

        [STAThread]
        static void Main(string[] args)
        {
            AppDomain.CurrentDomain.ProcessExit += (s, e) => ConfigService.CleanTempFolder();

            // 1. Handle --uninstall switch
            if (args != null && args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase) ||
                                              a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase) ||
                                              a.Equals("-uninstall", StringComparison.OrdinalIgnoreCase)))
            {
                bool isQuiet = args.Any(a => a.Equals("--quiet", StringComparison.OrdinalIgnoreCase) ||
                                             a.Equals("/quiet", StringComparison.OrdinalIgnoreCase) ||
                                             a.Equals("-quiet", StringComparison.OrdinalIgnoreCase) ||
                                             a.Equals("--silent", StringComparison.OrdinalIgnoreCase) ||
                                             a.Equals("/silent", StringComparison.OrdinalIgnoreCase) ||
                                             a.Equals("-silent", StringComparison.OrdinalIgnoreCase) ||
                                             a.Equals("-s", StringComparison.OrdinalIgnoreCase) ||
                                             a.Equals("-q", StringComparison.OrdinalIgnoreCase));

                if (!isQuiet)
                {
                    ApplicationConfiguration.Initialize();
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                }
                HandleUninstall(isQuiet);
                return;
            }

            // Always ensure application registration in HKCU Uninstall key is updated (auto-healed)
            UninstallRegistrationService.RegisterOrUpdate();

            // Auto-heal existing Desktop and Start Menu shortcuts if they exist (never recreate deleted ones)
            ShortcutService.HealExistingShortcuts();

            // 2. Normal Execution (Main GUI Application) with single instance mutex
            RunMainUiMode();
        }

        private static void RunMainUiMode()
        {
            bool createdNewMain;
            Mutex? mainMutex = null;
            try
            {
                mainMutex = new Mutex(true, MainUiMutexName, out createdNewMain);
            }
            catch (AbandonedMutexException)
            {
                createdNewMain = true;
            }
            catch
            {
                createdNewMain = true;
            }

            if (!createdNewMain)
            {
                FocusExistingMainWindow();
                return;
            }

            try
            {
                var configService = new ConfigService();

                // Initialize Language
                string langCode = configService.Settings.Language;
                if (string.IsNullOrWhiteSpace(langCode))
                {
                    var sysLang = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                    langCode = LanguageManager.Instance.AvailableLanguages.Any(l => l.Code.Equals(sysLang, StringComparison.OrdinalIgnoreCase))
                        ? sysLang
                        : "en";
                    configService.Settings.Language = langCode;
                }
                LanguageManager.Instance.SetLanguage(langCode);

                ApplicationConfiguration.Initialize();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                var mainForm = new MainForm(configService);
                Application.Run(mainForm);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Kerkenez News Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                ConfigService.CleanTempFolder();
                try { mainMutex?.ReleaseMutex(); } catch { }
                mainMutex?.Dispose();
            }
        }

        private static void FocusExistingMainWindow()
        {
            try
            {
                int currentPid = Process.GetCurrentProcess().Id;
                string currentExe = Application.ExecutablePath;
                string procName = Path.GetFileNameWithoutExtension(currentExe);

                var existingMain = Process.GetProcessesByName(procName)
                    .FirstOrDefault(p => p.Id != currentPid && p.MainWindowHandle != IntPtr.Zero);

                if (existingMain != null)
                {
                    NativeMethods.FocusMainWindow(existingMain);
                }
            }
            catch { }
        }

        private static void HandleUninstall(bool isQuiet)
        {
            if (!isQuiet)
            {
                var res = MessageBox.Show(
                    "Are you sure you want to uninstall Kerkenez News?\n\nThis will remove Desktop and Start Menu shortcuts, Windows Add/Remove Programs registration, and delete all configuration and cached data from %APPDATA%\\Kerkenez\\news.\n\nOther Kerkenez applications and data will not be affected.",
                    "Uninstall Kerkenez News",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (res != DialogResult.Yes) return;
            }

            try { ShortcutService.RemoveShortcuts(); } catch { }
            try { UninstallRegistrationService.Unregister(); } catch { }
            bool success = ConfigService.Uninstall();

            // Safely delete this application's installation folder if not running in development workspace
            string appDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            if (!IsDevelopmentDirectory(appDir))
            {
                ScheduleAppDirectoryCleanup(appDir);
            }

            if (!isQuiet)
            {
                if (success)
                {
                    MessageBox.Show(
                        "Kerkenez News has been successfully uninstalled from your computer.",
                        "Uninstall Complete",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(
                        "Kerkenez News was uninstalled, but some temporary files could not be removed.",
                        "Uninstall Warning",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
        }

        private static bool IsDevelopmentDirectory(string dir)
        {
            try
            {
                if (Directory.Exists(Path.Combine(dir, ".git")) ||
                    Directory.Exists(Path.Combine(dir, "..", ".git")) ||
                    Directory.Exists(Path.Combine(dir, "..", "..", ".git")) ||
                    Directory.GetFiles(dir, "*.csproj").Length > 0 ||
                    Directory.GetFiles(Path.Combine(dir, ".."), "*.csproj").Length > 0)
                {
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static void ScheduleAppDirectoryCleanup(string appDir)
        {
            try
            {
                // Only delete this application's specific folder, never parent folders where other Kerkenez apps might reside
                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c timeout /t 2 /nobreak > NUL & rmdir /s /q \"{appDir}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Uninstall] Error scheduling cleanup: {ex.Message}");
            }
        }
    }
}
