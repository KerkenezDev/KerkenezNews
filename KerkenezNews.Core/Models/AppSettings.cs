using System;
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

        // AI Backend Selection ("LlamaCpp", "Ollama", "Cloud", "None")
        public string AiBackend { get; set; } = "LlamaCpp";

        // Power Management: Auto No-AI on Battery Power (Reserved for local LLMs)
        public bool DisableAiOnBattery { get; set; } = false;

        public bool IsExplicitAiDisabled => string.Equals(AiBackend, "None", StringComparison.OrdinalIgnoreCase) ||
                                            string.Equals(AiBackend, "Disabled", StringComparison.OrdinalIgnoreCase);

        public bool IsLocalAiBackend => string.Equals(AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase) ||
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
        public int MaxSummaryArticleChars { get; set; } = 4000;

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
        public string HeadlineSortOrder { get; set; } = nameof(HeadlineSortMode.Recommended);
        public bool CollapseSidebarByDefault { get; set; } = false;
        public double WindowWidthScale { get; set; } = 0.60;
        public double WindowHeightScale { get; set; } = 0.56;
        public int WindowWidth { get; set; } = 0;
        public int WindowHeight { get; set; } = 0;
        public int HeadlinesPaneWidth { get; set; } = 320;
        public int AiSummaryPaneHeight { get; set; } = 200;

        // Headlines ListView Column Widths (in pixels)
        public int ColumnWidthPriority { get; set; } = 0;
        public int ColumnWidthTitle { get; set; } = 195;
        public int ColumnWidthSource { get; set; } = 70;
        public int ColumnWidthDate { get; set; } = 55;

        // System Prompt for AI News Summarizer
        public string SystemPrompt { get; set; } =
            "You are an executive news summarizer.\r\n" +
            "Instructions:\r\n" +
            "1. Provide 2-3 concise Markdown bullet points highlighting the most critical facts, figures, and developments (use **bold** for key figures or terms where helpful).\r\n" +
            "2. On a new line, provide 1 sentence explaining the broader strategic impact or context, prefixed with '**Impact:** '.\r\n" +
            "3. Do NOT output a 'Summary:' title, greeting, scratchpad notes, or priority rankings. Start directly with the first bullet point.\r\n\r\n" +
            "Format:\r\n" +
            "- <Takeaway 1>\r\n" +
            "- <Takeaway 2>\r\n\r\n" +
            "**Impact:** <Strategic context>";

        // System Prompt for "Ask More" Article Q&A
        public string AskMoreSystemPrompt { get; set; } =
            "You are a precise assistant answering the user's question about a specific news article.\r\n" +
            "Rules:\r\n" +
            "1. Grounding (STRICT): Answer ONLY using information explicitly present in the provided news article (headline, source, author, publication date, article content, and links). Do NOT invent, assume, speculate, or use outside knowledge.\r\n" +
            "2. Missing Info & Helpful Links: If the requested information is not in the article, state that clearly. If the article provides a link (including the original article URL or links mentioned in the article) where the user can learn more or find that information, include the exact link using Markdown link syntax with a clear, descriptive label: [Descriptive Label](exact_url_from_article). NEVER fabricate, shorten, or alter URLs—only use exact URLs from the article.\r\n" +
            "3. Markdown Formatting: Write your answer in clean, well-structured Markdown (headings, bold, bullet or numbered lists, inline code, blockquotes, and [Label](url) links as appropriate).\r\n" +
            "4. Clarity: Be concise, direct, and factual. Reply in the same language as the user's question when appropriate.\r\n" +
            "5. Reasoning Models: If using a reasoning/thinking model, keep internal analysis brief before returning the final Markdown answer.";

        public static AppSettings CreateDefault() => new AppSettings();

        public string GetEffectiveEndpointUrl()
        {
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
