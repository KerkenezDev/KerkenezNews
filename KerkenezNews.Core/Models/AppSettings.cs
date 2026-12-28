using System;
using System.Drawing;
using System.IO;
using System.Text.Json.Serialization;
using System.Windows.Forms;
using KerkenezNews.Services;

namespace KerkenezNews.Models
{
    public class AppSettings
    {
        // Application Version
        public string AppVersion { get; set; } = ConfigService.GetCurrentVersion();

        // Companion CLI (`knews.exe`)
        public string InstalledKnewsVersion { get; set; } = "";

        // Language ("en", "tr")
        public string Language { get; set; } = "en";

        // AI Backend Selection ("KerkenezEngine", "LlamaCpp", "Ollama", "Cloud", "None")
        public string AiBackend { get; set; } = "KerkenezEngine";

        // 0. Kerkenez Summarization Engine (Shared Local Blackbox)
        public string KerkenezEngineDevice { get; set; } = "Gpu"; // "Gpu" or "Cpu"
        public bool KerkenezEngineKeepInMemory { get; set; } = true;
        public int KerkenezEnginePort { get; set; } = SummarizationEngineInstallerService.DefaultPort;
        public bool AutoSummarizeAllAtLaunch { get; set; } = false;

        // Power Management: Auto No-AI on Battery Power (Reserved for local LLMs)
        public bool DisableAiOnBattery { get; set; } = false;

        [JsonIgnore]
        public bool IsKerkenezEngine => string.Equals(AiBackend, "KerkenezEngine", StringComparison.OrdinalIgnoreCase);

        public bool IsExplicitAiDisabled => string.Equals(AiBackend, "None", StringComparison.OrdinalIgnoreCase) ||
                                            string.Equals(AiBackend, "Disabled", StringComparison.OrdinalIgnoreCase);

        public bool IsLocalAiBackend => string.Equals(AiBackend, "KerkenezEngine", StringComparison.OrdinalIgnoreCase) ||
                                        string.Equals(AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase) ||
                                        string.Equals(AiBackend, "Ollama", StringComparison.OrdinalIgnoreCase);

        public bool IsBatterySaverActive => DisableAiOnBattery && IsRunningOnBattery() && IsLocalAiBackend;

        public bool IsAiDisabled => IsExplicitAiDisabled || IsBatterySaverActive;

        public static bool IsRunningOnBattery()
        {
            try
            {
                return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline;
            }
            catch
            {
                return false;
            }
        }

        // 1. llama.cpp (Local GGUF) Settings
        public string LlamaModelPath { get; set; } = "";
        public int LlamaServerPort { get; set; } = 8080;
        public string LlamaServerUrl { get; set; } = "http://127.0.0.1:8080/v1/chat/completions";
        public int LlamaGpuLayers { get; set; } = 99;
        public int LlamaContextSize { get; set; } = 8192;
        public bool AutoStartLlamaServer { get; set; } = true;
        public bool PreloadModelOnStartup { get; set; } = false;
        public bool SkipPreloadIfAllSummarized { get; set; } = true;

        private bool _keepModelInVram = true;
        public bool KeepModelInVram
        {
            get => _keepModelInVram;
            set
            {
                _keepModelInVram = value;
                _instantVramUnload = !value;
            }
        }

        private bool _instantVramUnload = false;
        public bool InstantVramUnload
        {
            get => _instantVramUnload;
            set
            {
                _instantVramUnload = value;
                _keepModelInVram = !value;
            }
        }

        // 2. Ollama (Local) Settings
        public string OllamaServerUrl { get; set; } = "http://127.0.0.1:11434/v1/chat/completions";
        public string OllamaModelName { get; set; } = "llama3.2";

        // 3. Cloud / Custom API Settings
        public string CloudApiUrl { get; set; } = "https://api.openai.com/v1/chat/completions";

        [JsonIgnore]
        public string CloudApiKey { get; set; } = "";

        public string CloudApiKeyEncrypted
        {
            get => AccountCryptoService.EncryptString(CloudApiKey);
            set => CloudApiKey = AccountCryptoService.DecryptString(value);
        }

        public string CloudModelName { get; set; } = "gpt-4o-mini";

        // 4. Global LLM Inference Options
        public double Temperature { get; set; } = 0.2;
        public int MaxTokens { get; set; } = 350;

        /// <summary>
        /// Maximum characters of the article passed into LLM prompt (0 = Unlimited).
        /// </summary>
        public int MaxSummaryArticleChars { get; set; } = 14000;

        /// <summary>
        /// Number of articles batched per LLM request during "Summarize All" (1 = single article, 2-10 = multi-article batch).
        /// Useful for cloud APIs to bypass RPM rate limits.
        /// </summary>
        public int BatchSummarizeSize { get; set; } = 1;

        // Feed & Sync Options
        public int FeedRefreshIntervalMinutes { get; set; } = 15;
        public int MaxArticlesPerFeed { get; set; } = 50;
        public int ArticleRetentionDays { get; set; } = 3;
        public bool OnlyUnread { get; set; } = false;
        public bool AutoMarkAsRead { get; set; } = true;
        public bool AutoFetchFullWebContent { get; set; } = true;
        public bool AutoSummarizeOnOpen { get; set; } = true;

        // Recommendations & Local Encrypted Telemetry Options
        public bool EnableRecommendations { get; set; } = true;
        public string RecommendationBalance { get; set; } = "Balanced";
        public bool RecommendationPrioritizeUnread { get; set; } = true;
        public bool RecommendationDiversityGuard { get; set; } = true;
        public bool EnableLocalTelemetry { get; set; } = true;
        public int TelemetryRetentionDays { get; set; } = 365;

        // UI & Layout Options
        public const double DefaultWindowWidthScale = 0.60;
        public const double DefaultWindowHeightScale = 0.56;
        public const double MinWindowScale = 0.20;
        public const double MaxWindowScale = 1.00;
        public const int MinWindowWidth = 640;
        public const int MinWindowHeight = 400;

        public string HeadlineSortOrder { get; set; } = nameof(HeadlineSortMode.Recommended);
        public bool CollapseSidebarByDefault { get; set; } = false;
        public double WindowWidthScale { get; set; } = DefaultWindowWidthScale;
        public double WindowHeightScale { get; set; } = DefaultWindowHeightScale;
        // Legacy pixel-size fields retained for config.json backwards compatibility (unused).
        public int WindowWidth { get; set; } = 0;
        public int WindowHeight { get; set; } = 0;
        public int HeadlinesPaneWidth { get; set; } = 320;
        public int AiSummaryPaneHeight { get; set; } = 200;

        public static double NormalizeWindowScale(double scale, double defaultScale)
        {
            if (double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0.0 || scale > MaxWindowScale)
            {
                return defaultScale;
            }
            return Math.Clamp(scale, MinWindowScale, MaxWindowScale);
        }

        public static Rectangle CalculateWindowBounds(Rectangle workingArea, double widthScale, double heightScale)
        {
            int areaWidth = Math.Max(1, workingArea.Width);
            int areaHeight = Math.Max(1, workingArea.Height);

            double normW = NormalizeWindowScale(widthScale, DefaultWindowWidthScale);
            double normH = NormalizeWindowScale(heightScale, DefaultWindowHeightScale);

            int minWidth = Math.Min(MinWindowWidth, areaWidth);
            int minHeight = Math.Min(MinWindowHeight, areaHeight);

            int targetWidth = Math.Clamp((int)Math.Round(areaWidth * normW), minWidth, areaWidth);
            int targetHeight = Math.Clamp((int)Math.Round(areaHeight * normH), minHeight, areaHeight);

            int left = workingArea.Left + Math.Max(0, (areaWidth - targetWidth) / 2);
            int top = workingArea.Top + Math.Max(0, (areaHeight - targetHeight) / 2);

            return new Rectangle(left, top, targetWidth, targetHeight);
        }

        // Headlines ListView Column Widths (in pixels)
        public int ColumnWidthPriority { get; set; } = 0;
        public int ColumnWidthTitle { get; set; } = 195;
        public int ColumnWidthSource { get; set; } = 70;
        public int ColumnWidthDate { get; set; } = 55;

        // System Prompt for AI News Summarizer (matches KerkenezDev/summarization-engine configs/prompts/news_summary.system.txt)
        public string SystemPrompt { get; set; } =
            "Summarize the news article directly in 2-3 concise Markdown bullets (**bold** key facts/figures), followed by 1 sentence starting with '**Impact:** '.\r\n" +
            "Do NOT output 'Summary:', greetings, headers, or priority ranks. Start directly with '- '.\r\n\r\n" +
            "- <Takeaway 1>\r\n" +
            "- <Takeaway 2>\r\n\r\n" +
            "**Impact:** <Strategic context>";

        // System Prompt for "Ask More" Article Q&A (matches KerkenezDev/summarization-engine configs/prompts/news_ask_more.system.txt)
        public string AskMoreSystemPrompt { get; set; } =
            "Answer the user's question strictly using ONLY facts explicitly stated in the provided news article (headline, source, author, date, content, links).\r\n" +
            "- Do NOT invent, assume, or use outside knowledge.\r\n" +
            "- If missing, clearly state the article does not mention it.\r\n" +
            "- Cite links using exact unchanged URLs as [Descriptive Label](exact_url). Never modify or fabricate URLs.\r\n" +
            "- Use clean Markdown, be concise, and reply in the user's language.";

        public static AppSettings CreateDefault() => new AppSettings();

        public string GetEffectiveEndpointUrl()
        {
            if (IsKerkenezEngine)
            {
                int port = KerkenezEnginePort > 0 && KerkenezEnginePort <= 65535
                    ? KerkenezEnginePort
                    : SummarizationEngineInstallerService.DefaultPort;
                return $"http://127.0.0.1:{port}/v1/chat/completions";
            }
            if (string.Equals(AiBackend, "Ollama", StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrWhiteSpace(OllamaServerUrl) ? "http://127.0.0.1:11434/v1/chat/completions" : OllamaServerUrl.Trim();
            }
            if (string.Equals(AiBackend, "Cloud", StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrWhiteSpace(CloudApiUrl) ? "https://api.openai.com/v1/chat/completions" : CloudApiUrl.Trim();
            }
            return string.IsNullOrWhiteSpace(LlamaServerUrl) ? "http://127.0.0.1:8080/v1/chat/completions" : LlamaServerUrl.Trim();
        }

        public string GetEffectiveModelName()
        {
            if (IsKerkenezEngine)
            {
                var bundle = SummarizationEngineInstallerService.TryReadBundle();
                return !string.IsNullOrWhiteSpace(bundle?.ModelId)
                    ? bundle.ModelId.Trim()
                    : SummarizationEngineInstallerService.DefaultModelId;
            }
            if (string.Equals(AiBackend, "Ollama", StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrWhiteSpace(OllamaModelName) ? "llama3.2" : OllamaModelName.Trim();
            }
            if (string.Equals(AiBackend, "Cloud", StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrWhiteSpace(CloudModelName) ? "gpt-4o-mini" : CloudModelName.Trim();
            }
            if (!string.IsNullOrWhiteSpace(LlamaModelPath))
            {
                return Path.GetFileName(LlamaModelPath);
            }
            return "llama.cpp";
        }

        public string GetBackendDisplayName()
        {
            if (IsBatterySaverActive)
            {
                return $"No AI (Battery Saver - {GetConfiguredBackendDisplayName()})";
            }
            if (IsExplicitAiDisabled)
            {
                return "No AI (Disabled)";
            }
            return GetConfiguredBackendDisplayName();
        }

        public string GetConfiguredBackendDisplayName()
        {
            if (IsKerkenezEngine)
            {
                var status = SummarizationEngineInstallerService.GetStatus();
                return status.IsInstalled
                    ? "Kerkenez Engine (Qwen3-1.7B IQ4_XS)"
                    : "Kerkenez Engine (Not Installed)";
            }
            if (string.Equals(AiBackend, "Ollama", StringComparison.OrdinalIgnoreCase))
            {
                return $"Ollama ({GetEffectiveModelName()})";
            }
            if (string.Equals(AiBackend, "Cloud", StringComparison.OrdinalIgnoreCase))
            {
                return $"Cloud API ({GetEffectiveModelName()})";
            }
            if (IsExplicitAiDisabled)
            {
                return "No AI (Disabled)";
            }
            string modelName = string.IsNullOrWhiteSpace(LlamaModelPath) ? "Not Selected" : Path.GetFileName(LlamaModelPath);
            return $"llama.cpp ({modelName})";
        }

        public string? GetEffectiveApiKey()
        {
            if (string.Equals(AiBackend, "Cloud", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(CloudApiKey))
            {
                return CloudApiKey.Trim();
            }
            return null;
        }
    }
}
