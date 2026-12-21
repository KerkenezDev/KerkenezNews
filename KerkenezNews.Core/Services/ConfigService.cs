using System;
using System.IO;
using System.Reflection;
using System.Text.Json;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    public class ConfigService
    {
        private static string? _configuredDataDir;

        public static readonly string SuiteFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Kerkenez");

        public static readonly string SuiteCliBinFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "Kerkenez",
            "bin");

        public static readonly string SummarizationEngineFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "Kerkenez",
            "SummarizationEngine");

        public static string KnewsExePath => Path.Combine(SuiteCliBinFolder, "knews.exe");

        public static string AppDataFolder
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(_configuredDataDir))
                {
                    return _configuredDataDir;
                }

                string? envDir = Environment.GetEnvironmentVariable("KERKENEZ_NEWS_DATA_DIR");
                if (!string.IsNullOrWhiteSpace(envDir))
                {
                    return Path.GetFullPath(Environment.ExpandEnvironmentVariables(envDir.Trim()));
                }

                return Path.Combine(SuiteFolder, "news");
            }
        }

        public static readonly string TempFolder = Path.Combine(
            Path.GetTempPath(),
            "Kerkenez", "news");

        public static string ConfigFilePath => Path.Combine(AppDataFolder, "config.json");
        public static string FeedsFilePath => Path.Combine(AppDataFolder, "feeds.json");
        public static string ArticlesFilePath => Path.Combine(AppDataFolder, "articles.dat");
        public static string DatabaseFilePath => Path.Combine(AppDataFolder, "news.db");
        public static string TelemetryKeyFilePath => Path.Combine(AppDataFolder, "telemetry.key");
        public static string TelemetryDirectoryPath => Path.Combine(AppDataFolder, "telemetry");

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static bool IsFirstInstallation => !File.Exists(ConfigFilePath);

        public string DataDirectory { get; }
        public string InstanceConfigFilePath => Path.Combine(DataDirectory, "config.json");
        public string InstanceFeedsFilePath => Path.Combine(DataDirectory, "feeds.json");
        public string InstanceArticlesFilePath => Path.Combine(DataDirectory, "articles.dat");
        public string InstanceDatabaseFilePath => Path.Combine(DataDirectory, "news.db");
        public string InstanceTelemetryKeyFilePath => Path.Combine(DataDirectory, "telemetry.key");
        public string InstanceTelemetryDirectoryPath => Path.Combine(DataDirectory, "telemetry");

        public AppSettings Settings { get; private set; }

        public event Action? SettingsChanged;

        public static void ConfigureDataDirectory(string? dataDir)
        {
            _configuredDataDir = string.IsNullOrWhiteSpace(dataDir)
                ? null
                : Path.GetFullPath(Environment.ExpandEnvironmentVariables(dataDir.Trim()));
        }

        public static string GetCurrentVersion()
        {
            try
            {
                var asm = typeof(ConfigService).Assembly;
                string? info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
                if (!string.IsNullOrWhiteSpace(info))
                {
                    int plusIdx = info.IndexOf('+');
                    return (plusIdx > 0 ? info.Substring(0, plusIdx) : info).Trim();
                }

                var ver = asm.GetName().Version;
                if (ver != null)
                {
                    return $"{ver.Major}.{ver.Minor}.{ver.Build}";
                }
            }
            catch { }

            return "1.2.0";
        }

        public ConfigService(string? dataDirectory = null)
        {
            DataDirectory = string.IsNullOrWhiteSpace(dataDirectory)
                ? AppDataFolder
                : Path.GetFullPath(Environment.ExpandEnvironmentVariables(dataDirectory.Trim()));

            EnsureAppDataDirectory(DataDirectory);
            Settings = LoadConfig();
        }

        private static void EnsureAppDataDirectory(string dataDir)
        {
            try
            {
                if (!Directory.Exists(SuiteFolder))
                {
                    Directory.CreateDirectory(SuiteFolder);
                }

                if (!Directory.Exists(dataDir))
                {
                    Directory.CreateDirectory(dataDir);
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
                EnsureAppDataDirectory(DataDirectory);

                if (File.Exists(InstanceConfigFilePath))
                {
                    string json = File.ReadAllText(InstanceConfigFilePath);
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

            if (string.IsNullOrWhiteSpace(s.AiBackend)) s.AiBackend = "KerkenezEngine";

            if (s.KerkenezEnginePort <= 0 || s.KerkenezEnginePort > 65535)
                s.KerkenezEnginePort = SummarizationEngineInstallerService.DefaultPort;
            s.KerkenezEngineDevice = string.Equals(s.KerkenezEngineDevice, "Cpu", StringComparison.OrdinalIgnoreCase)
                ? "Cpu"
                : "Gpu";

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

            if (string.IsNullOrWhiteSpace(s.SystemPrompt) || s.SystemPrompt.Contains("Priority:", StringComparison.OrdinalIgnoreCase))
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
                EnsureAppDataDirectory(DataDirectory);
                if (settings != null) Settings = settings;

                string json = JsonSerializer.Serialize(Settings, JsonOptions);
                File.WriteAllText(InstanceConfigFilePath, json);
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
                // Clean optional companion CLI if installed
                try
                {
                    KnewsInstallerService.Uninstall(null, removePathIfEmpty: true);
                }
                catch { }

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
