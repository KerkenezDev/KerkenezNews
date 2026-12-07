using System;
using System.IO;
using System.Text.Json;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    public class ConfigService
    {
        public static readonly string SuiteFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Kerkenez");

        public static readonly string AppDataFolder = Path.Combine(SuiteFolder, "news");

        public static readonly string TempFolder = Path.Combine(
            Path.GetTempPath(),
            "Kerkenez", "news");

        public static readonly string ConfigFilePath = Path.Combine(AppDataFolder, "config.json");
        public static readonly string FeedsFilePath = Path.Combine(AppDataFolder, "feeds.json");
        public static readonly string ArticlesFilePath = Path.Combine(AppDataFolder, "articles.dat");
        public static readonly string TelemetryKeyFilePath = Path.Combine(AppDataFolder, "telemetry.key");
        public static readonly string TelemetryDirectoryPath = Path.Combine(AppDataFolder, "telemetry");

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static bool IsFirstInstallation { get; } = !File.Exists(ConfigFilePath);

        public AppSettings Settings { get; private set; }

        public event Action? SettingsChanged;

        public ConfigService()
        {
            EnsureAppDataDirectory();
            Settings = LoadConfig();
        }

        private static void EnsureAppDataDirectory()
        {
            try
            {
                if (!Directory.Exists(SuiteFolder))
                {
                    Directory.CreateDirectory(SuiteFolder);
                }

                if (!Directory.Exists(AppDataFolder))
                {
                    Directory.CreateDirectory(AppDataFolder);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ConfigService] Directory init error: {ex.Message}");
            }
        }

        public AppSettings LoadConfig()
        {
            try
            {
                EnsureAppDataDirectory();

                if (File.Exists(ConfigFilePath))
                {
                    string json = File.ReadAllText(ConfigFilePath);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                    if (loaded != null)
                    {
                        Settings = HealAndNormalizeSettings(loaded);
                        return Settings;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ConfigService] Error loading config: {ex.Message}");
            }

            var defaults = AppSettings.CreateDefault();
            SaveConfig(defaults);
            return defaults;
        }

        private static AppSettings HealAndNormalizeSettings(AppSettings s)
        {
            if (s == null) return AppSettings.CreateDefault();

            if (string.IsNullOrWhiteSpace(s.AiBackend)) s.AiBackend = "LlamaCpp";

            if (s.LlamaServerPort <= 0) s.LlamaServerPort = 8080;
            if (string.IsNullOrWhiteSpace(s.LlamaServerUrl)) s.LlamaServerUrl = $"http://127.0.0.1:{s.LlamaServerPort}/v1/chat/completions";
            if (s.LlamaGpuLayers < 0) s.LlamaGpuLayers = 99;
            if (s.LlamaContextSize <= 0) s.LlamaContextSize = 8192;

            if (string.IsNullOrWhiteSpace(s.OllamaServerUrl)) s.OllamaServerUrl = "http://127.0.0.1:11434/v1/chat/completions";
            if (string.IsNullOrWhiteSpace(s.OllamaModelName)) s.OllamaModelName = "llama3.2";

            if (string.IsNullOrWhiteSpace(s.CloudApiUrl)) s.CloudApiUrl = "https://api.openai.com/v1/chat/completions";
            if (string.IsNullOrWhiteSpace(s.CloudModelName)) s.CloudModelName = "gpt-4o-mini";
            if (s.CloudApiKey == null) s.CloudApiKey = "";

            if (s.MaxTokens <= 0) s.MaxTokens = 350;
            if (s.Temperature < 0.0 || s.Temperature > 2.0) s.Temperature = 0.2;
            if (s.MaxSummaryArticleChars < 0) s.MaxSummaryArticleChars = 0;
            else if (s.MaxSummaryArticleChars > 0 && s.MaxSummaryArticleChars < 500) s.MaxSummaryArticleChars = 500;

            if (s.BatchSummarizeSize < 1) s.BatchSummarizeSize = 1;
            else if (s.BatchSummarizeSize > 10) s.BatchSummarizeSize = 10;

            if (s.FeedRefreshIntervalMinutes <= 0) s.FeedRefreshIntervalMinutes = 15;
            if (s.MaxArticlesPerFeed <= 0) s.MaxArticlesPerFeed = 50;
            if (s.ArticleRetentionDays <= 0) s.ArticleRetentionDays = 3;
            if (s.TelemetryRetentionDays < 7 || s.TelemetryRetentionDays > 3650) s.TelemetryRetentionDays = 365;

            if (string.IsNullOrWhiteSpace(s.SystemPrompt) || s.SystemPrompt.Contains("Priority", StringComparison.OrdinalIgnoreCase))
            {
                s.SystemPrompt = AppSettings.CreateDefault().SystemPrompt;
            }
            if (string.IsNullOrWhiteSpace(s.AskMoreSystemPrompt))
            {
                s.AskMoreSystemPrompt = AppSettings.CreateDefault().AskMoreSystemPrompt;
            }

            if (s.ColumnWidthTitle < 40) s.ColumnWidthTitle = 195;
            if (s.ColumnWidthSource < 30) s.ColumnWidthSource = 70;
            if (s.ColumnWidthDate < 30) s.ColumnWidthDate = 55;
            if (s.AiSummaryPaneHeight < 80 || s.AiSummaryPaneHeight > 1200) s.AiSummaryPaneHeight = 200;

            s.RecommendationBalance = RecommendationBalanceModes.Normalize(s.RecommendationBalance);
            var parsedOrder = HeadlineSortModeHelper.ParseOrDefault(s.HeadlineSortOrder);
            if (!s.EnableRecommendations && parsedOrder == HeadlineSortMode.Recommended)
            {
                parsedOrder = HeadlineSortMode.DateDesc;
            }
            s.HeadlineSortOrder = parsedOrder.ToString();

            return s;
        }

        public void SaveConfig(AppSettings? settings = null, bool notify = true)
        {
            try
            {
                EnsureAppDataDirectory();
                if (settings != null) Settings = settings;

                string json = JsonSerializer.Serialize(Settings, JsonOptions);
                File.WriteAllText(ConfigFilePath, json);
                if (notify) SettingsChanged?.Invoke();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ConfigService] Error saving config: {ex.Message}");
            }
        }

        public static void CleanTempFolder()
        {
            try
            {
                if (Directory.Exists(TempFolder))
                {
                    Directory.Delete(TempFolder, true);
                }
            }
            catch { }
        }

        public static bool Uninstall()
        {
            bool success = true;
            try
            {
                ShortcutService.RemoveShortcuts();
                UninstallRegistrationService.Unregister();

                // Clean only KerkenezNews app data folder (%APPDATA%\Kerkenez\news)
                if (Directory.Exists(AppDataFolder))
                {
                    Directory.Delete(AppDataFolder, true);
                }

                // Clean empty parent suite directory ONLY if no other Kerkenez apps/files exist
                try
                {
                    if (Directory.Exists(SuiteFolder) &&
                        Directory.GetDirectories(SuiteFolder).Length == 0 &&
                        Directory.GetFiles(SuiteFolder).Length == 0)
                    {
                        Directory.Delete(SuiteFolder, false);
                    }
                }
                catch { }

                // Clean Temp folder (%TEMP%\Kerkenez\news)
                CleanTempFolder();
            }
            catch
            {
                success = false;
            }
            return success;
        }
    }
}
