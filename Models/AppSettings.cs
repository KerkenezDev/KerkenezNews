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
        public string AppVersion { get; set; } = "1.0.0";

        // Language ("en", "tr")
        public string Language { get; set; } = "en";

        // AI Backend Selection ("LlamaCpp", "Ollama", "Cloud", "None")
        public string AiBackend { get; set; } = "LlamaCpp";

        // Power Management: Auto No-AI on Battery Power
        public bool DisableAiOnBattery { get; set; } = false;

        public bool IsExplicitAiDisabled => string.Equals(AiBackend, "None", StringComparison.OrdinalIgnoreCase) ||
                                            string.Equals(AiBackend, "Disabled", StringComparison.OrdinalIgnoreCase);

        public bool IsBatterySaverActive => DisableAiOnBattery && IsRunningOnBattery();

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

        // Feed & Sync Options
        public int FeedRefreshIntervalMinutes { get; set; } = 15;
        public int MaxArticlesPerFeed { get; set; } = 50;
        public int ArticleRetentionDays { get; set; } = 3;
        public bool OnlyUnread { get; set; } = false;
        public bool AutoMarkAsRead { get; set; } = true;
        public bool AutoFetchFullWebContent { get; set; } = true;
        public bool AutoSummarizeOnOpen { get; set; } = true;

        // UI & Layout Options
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
            "1. Provide 2-3 concise bullet points highlighting the most critical facts, figures, and developments.\r\n" +
            "2. On a new line, provide 1 sentence explaining the broader strategic impact or context, prefixed with 'Impact: '.\r\n" +
            "3. Do NOT output a 'Summary:' title, greeting, scratchpad notes, or priority rankings. Start directly with the first bullet point.\r\n\r\n" +
            "Format:\r\n" +
            "• <Takeaway 1>\r\n" +
            "• <Takeaway 2>\r\n\r\n" +
            "Impact: <Strategic context>";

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
