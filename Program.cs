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

            // Always ensure application registration in HKCU Uninstall key is updated
            UninstallRegistrationService.RegisterOrUpdate();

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
            if (isQuiet)
            {
                try { ConfigService.Uninstall(); } catch { }
                return;
            }

            var res = MessageBox.Show(
                "Are you sure you want to uninstall Kerkenez News?\n\nThis will remove Desktop and Start Menu shortcuts, Windows Add/Remove Programs registration, and delete all configuration and cached data from %APPDATA%\\Kerkenez\\news.",
                "Uninstall Kerkenez News",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (res == DialogResult.Yes)
            {
                bool success = ConfigService.Uninstall();
                if (success)
                {
                    MessageBox.Show(
                        "Kerkenez News shortcuts, Windows Add/Remove registration, configuration, and cached data have been successfully removed.",
                        "Uninstall Complete",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(
                        "Failed to completely remove all configuration files or shortcuts.",
                        "Uninstall Warning",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
        }
    }
}
