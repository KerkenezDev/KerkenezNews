namespace KerkenezNews.Languages
{
    public class EnglishLanguage : BaseLanguage
    {
        public override string Code => "en";
        public override string Name => "English";

        public EnglishLanguage()
        {
            // App
            Strings[StringKeys.AppTitle] = "Kerkenez News";
            Strings[StringKeys.AppDescription] = "Local-first news feed reader with optional AI briefing";

            // Navigation
            Strings[StringKeys.NavHeadlines] = "Headlines";
            Strings[StringKeys.NavFeeds] = "Feeds";
            Strings[StringKeys.NavSaved] = "Saved";
            Strings[StringKeys.NavSettings] = "Settings";
            Strings[StringKeys.NavLiveLogs] = "Live Logs";
            Strings[StringKeys.NavLiveWatcher] = "Live Watcher";
            Strings[StringKeys.NavLiveWatcherActive] = "Live Feed Watcher is Active (Auto-syncing in background)";
            Strings[StringKeys.NavLiveWatcherOff] = "Live Feed Watcher is Inactive (Click to activate)";
            Strings[StringKeys.NavTipExpandSidebar] = "Expand Sidebar (Ctrl+B)";
            Strings[StringKeys.NavTipCollapseSidebar] = "Collapse Sidebar (Ctrl+B)";

            // Headlines View
            Strings[StringKeys.HeadRefresh] = "Refresh Feeds";
            Strings[StringKeys.HeadRefreshTip] = "Fetch latest articles from all enabled feeds (Ctrl+R)";
            Strings[StringKeys.HeadSummarizeAll] = "Summarize All";
            Strings[StringKeys.HeadSummarizeAllTip] = "Summarize all unsummarized articles in the current feed";
            Strings[StringKeys.HeadCopySummary] = "Copy Brief";
            Strings[StringKeys.HeadCopySummaryTip] = "Copy AI summary to clipboard";
            Strings[StringKeys.HeadExport] = "Export";
            Strings[StringKeys.HeadExportTip] = "Export article or summary to file";
            Strings[StringKeys.HeadOpenBrowser] = "Open in Browser";
            Strings[StringKeys.HeadOpenBrowserTip] = "Open original article in default web browser";
            Strings[StringKeys.HeadBookmark] = "Bookmark";
            Strings[StringKeys.HeadBookmarkTip] = "Save this article for later reading";
            Strings[StringKeys.HeadMarkAllRead] = "Mark All Read";
            Strings[StringKeys.HeadMarkAllReadTip] = "Mark all visible articles as read";
            Strings[StringKeys.HeadCategoryAll] = "All Categories";
            Strings[StringKeys.HeadSearchPlaceholder] = "Search headlines or topics...";
            Strings[StringKeys.HeadNoArticleSelected] = "No article selected";
            Strings[StringKeys.HeadNoArticlesFound] = "No articles found matching your criteria.";
            Strings[StringKeys.HeadArticlesCount] = "{0} articles ({1} unread)";

            // Headlines Columns
            Strings[StringKeys.HeadColPriority] = "⚡";
            Strings[StringKeys.HeadColTitle] = "Headline";
            Strings[StringKeys.HeadColFeed] = "Source";
            Strings[StringKeys.HeadColDate] = "Date";

            // Article Viewer
            Strings[StringKeys.HeadMetaAuthor] = "Author:";
            Strings[StringKeys.HeadMetaPublished] = "Published:";
            Strings[StringKeys.HeadMetaSource] = "Source:";
            Strings[StringKeys.HeadMetaReadTime] = "min read";
            Strings[StringKeys.HeadBtnOpenBrowser] = "Open in Browser";
            Strings[StringKeys.HeadBtnBookmark] = "Save";
            Strings[StringKeys.HeadBtnShare] = "Share";
            Strings[StringKeys.HeadLoadFullStory] = "Full Story";
            Strings[StringKeys.HeadLoadFullStoryTip] = "Extract complete article text from the publisher web page";
            Strings[StringKeys.HeadNavPrev] = "Previous article";
            Strings[StringKeys.HeadNavNext] = "Next article";
            Strings[StringKeys.HeadNavPrevTip] = "Previous article (← / Alt+↑)";
            Strings[StringKeys.HeadNavNextTip] = "Next article (→ / Alt+↓)";

            // AI Summary Card
            Strings[StringKeys.HeadAiSummaryTitle] = "AI Summary";
            Strings[StringKeys.HeadAiSummaryHint] = "AI generated";
            Strings[StringKeys.HeadFetchingFullStory] = "[Fetching full web story in background...]";
            Strings[StringKeys.HeadAiSummaryPlaceholder] = "Select an article to view or generate an AI summary...";
            Strings[StringKeys.HeadAiSummarizing] = "Generating AI summary...";
            Strings[StringKeys.HeadAiTakeaways] = "Key Takeaways";
            Strings[StringKeys.HeadAiImpact] = "Context and Strategic Impact";
            Strings[StringKeys.HeadAiPriorityHigh] = "Breaking / Urgent";
            Strings[StringKeys.HeadAiPriorityNormal] = "Standard News";
            Strings[StringKeys.HeadAiPriorityLow] = "Minor / Digest";
            Strings[StringKeys.HeadAiBtnRegenerate] = "Re-summarize";
            Strings[StringKeys.HeadAiResummarizeTip] = "Re-generate AI summary for this article";
            Strings[StringKeys.HeadBtnAskMore] = "Ask More";
            Strings[StringKeys.HeadTipAskMore] = "Ask More: Ask the AI questions about this article";
            Strings[StringKeys.HeadSummarizeAllDone] = "Finished summarizing {0} article(s).";
            Strings[StringKeys.HeadSummarizeAllNone] = "All articles in this feed are already summarized.";
            Strings[StringKeys.HeadCategoryFilterTip] = "Filter headlines by RSS feed category";
            Strings[StringKeys.HeadOrderTip] = "Choose headline ordering";
            Strings[StringKeys.HeadOrderRecommended] = "Order: Recommended";
            Strings[StringKeys.HeadOrderDateDesc] = "Order: Latest First";
            Strings[StringKeys.HeadOrderDateAsc] = "Order: Oldest First";
            Strings[StringKeys.HeadOrderTitleAsc] = "Order: Headline (A–Z)";
            Strings[StringKeys.HeadOrderTitleDesc] = "Order: Headline (Z–A)";
            Strings[StringKeys.HeadOrderSourceAsc] = "Order: Source (A–Z)";
            Strings[StringKeys.HeadOrderSourceDesc] = "Order: Source (Z–A)";
            Strings[StringKeys.HeadSummaryBoxRateLimitTip] = "Cloud API rate limit (RPM cap) reached. Summarization paused and will automatically resume in {0}s ({1}/{2} completed). You can continue reading articles in the meantime.";
            Strings[StringKeys.HeadSummaryBoxRateLimitWait] = "⏳ Waiting for Cloud API rate limit to cool down... (Resuming in {0}s)";
            Strings[StringKeys.HeadRateLimitDailyQuotaExhausted] = "Cloud API daily quota exceeded. Summarization paused. {0} articles were saved.\n\n💡 Tip: You can increase 'Batch Processing' in Settings (e.g. 5 articles per request) to use significantly fewer requests.";
            Strings[StringKeys.StatusRateLimitCooldown] = "⏳ Cloud rate limit reached (429) — cooling down... Resuming in {0}s ({1}/{2} summarized)";

            // Ask More Article Q&A Popup
            Strings[StringKeys.AskMoreTitle] = "Ask More";
            Strings[StringKeys.AskMorePromptLabel] = "What would you like to ask about this article?";
            Strings[StringKeys.AskMoreInputPlaceholder] = "Ask a question about this article... (Enter to ask, Shift+Enter for new line)";
            Strings[StringKeys.AskMoreBtnAsk] = "Ask";
            Strings[StringKeys.AskMoreBtnCancel] = "Cancel";
            Strings[StringKeys.AskMoreAnswerHeader] = "AI Answer";
            Strings[StringKeys.AskMoreAnswerPlaceholder] = "Ask a question above to get an answer based on this article.";
            Strings[StringKeys.AskMoreThinking] = "Analyzing article and generating answer...";
            Strings[StringKeys.AskMoreStartingModel] = "Starting local LLM server...";
            Strings[StringKeys.AskMoreWaitingQueue] = "Waiting for current AI task to finish...";
            Strings[StringKeys.AskMoreBtnCopy] = "Copy";
            Strings[StringKeys.AskMoreCopied] = "Copied!";
            Strings[StringKeys.AskMoreAiDisabled] = "AI is currently disabled (No AI mode or Battery Saver active). Enable an AI backend in Settings to use Ask More.";
            Strings[StringKeys.AskMoreBtnMoreQuestions] = "Have more questions?";
            Strings[StringKeys.AskMoreGenerating] = "Generating";
            Strings[StringKeys.AskMoreBtnStop] = "Stop";
            Strings[StringKeys.AskMoreTipStop] = "Click to stop generation";
            Strings[StringKeys.AskMoreTipRetry] = "Retry";
            Strings[StringKeys.AskMoreTipCopy] = "Copy answer";
            Strings[StringKeys.AskMoreChatPlaceholder] = "Ask a follow-up question about this article... (Enter to send, Shift+Enter for new line)";
            Strings[StringKeys.AskMoreStopped] = "Generation stopped.";

            // Feeds View
            Strings[StringKeys.FeedsTitle] = "Followed News Feeds";
            Strings[StringKeys.FeedsAddBtn] = "+ Add Feed";
            Strings[StringKeys.FeedsEditBtn] = "Edit Feed";
            Strings[StringKeys.FeedsDeleteBtn] = "Remove Feed";
            Strings[StringKeys.FeedsOpmlImport] = "Import OPML";
            Strings[StringKeys.FeedsOpmlExport] = "Export OPML";
            Strings[StringKeys.FeedsColName] = "Feed Name";
            Strings[StringKeys.FeedsColUrl] = "Feed URL";
            Strings[StringKeys.FeedsColCategory] = "Category";
            Strings[StringKeys.FeedsColArticles] = "Articles";
            Strings[StringKeys.FeedsColLastSync] = "Last Synced";
            Strings[StringKeys.FeedsColStatus] = "Status";
            Strings[StringKeys.FeedsToggleBtn] = "Toggle Active";
            Strings[StringKeys.FeedsStatusActive] = "Active";
            Strings[StringKeys.FeedsStatusPaused] = "Paused";
            Strings[StringKeys.FeedsDeleteConfirm] = "Are you sure you want to remove feed '{0}' and its cached articles?";
            Strings[StringKeys.FeedsOpmlSuccess] = "Successfully imported {0} feed(s) from OPML file.";
            Strings[StringKeys.FeedsOpmlExportSuccess] = "Exported {0} feed(s) to OPML file.";

            // Add/Edit Feed Dialog
            Strings[StringKeys.FeedDlgAddTitle] = "Add New News Feed";
            Strings[StringKeys.FeedDlgEditTitle] = "Edit News Feed";
            Strings[StringKeys.FeedDlgName] = "Feed Name:";
            Strings[StringKeys.FeedDlgUrl] = "Feed URL (RSS, Atom, JSON):";
            Strings[StringKeys.FeedDlgCategory] = "Category:";
            Strings[StringKeys.FeedDlgSave] = "Save Feed";
            Strings[StringKeys.FeedDlgCancel] = "Cancel";
            Strings[StringKeys.FeedDlgTest] = "Test Feed";
            Strings[StringKeys.FeedDlgTesting] = "Checking feed...";
            Strings[StringKeys.FeedDlgValid] = "Feed is valid and reachable! ({0} articles found)";
            Strings[StringKeys.FeedDlgInvalid] = "Could not validate feed: {0}";

            // Saved Articles View
            Strings[StringKeys.SavedTitle] = "Saved and Bookmarked Articles";
            Strings[StringKeys.SavedEmpty] = "No saved articles yet. Bookmark articles from the Headlines view to read them offline.";
            Strings[StringKeys.SavedRemove] = "Remove from Saved";

            // Logs View
            Strings[StringKeys.LogsTitle] = "Live Activity and System Logs";
            Strings[StringKeys.LogsClear] = "Clear Logs";
            Strings[StringKeys.LogsCopy] = "Copy Logs";

            // Settings View
            Strings[StringKeys.SettingsSecLlm] = "AI Engine & LLM Backend";
            Strings[StringKeys.SettingsBackend] = "Select Inference Backend:";
            Strings[StringKeys.SettingsBackendKerkenez] = "⚡  Kerkenez Engine";
            Strings[StringKeys.SettingsBackendLlama] = "🦙  Local llama.cpp";
            Strings[StringKeys.SettingsBackendOllama] = "🦙  Local Ollama";
            Strings[StringKeys.SettingsBackendCloud] = "☁️  Cloud / Custom API";
            Strings[StringKeys.SettingsBackendNoAi] = "🚫  No AI (Disabled)";
            Strings[StringKeys.SettingsEngineInfo] = "Built-in local AI engine (Qwen3-1.7B IQ4_XS + stripped llama.cpp) shared with Kerkenez Mail in %LOCALAPPDATA%\\Programs\\Kerkenez\\SummarizationEngine.";
            Strings[StringKeys.SettingsEngineStatusNotInstalled] = "Status: Not installed  •  Click 'Install Engine' to download (~1.0 GB, SHA-256 verified)";
            Strings[StringKeys.SettingsEngineStatusInstalled] = "Status: Installed (v{0}  •  Qwen3-1.7B IQ4_XS)";
            Strings[StringKeys.SettingsEngineInstallBtn] = "Install Engine";
            Strings[StringKeys.SettingsEngineCheckUpdateBtn] = "Check for Engine Update";
            Strings[StringKeys.SettingsEngineUpdateBtn] = "Update Engine (v{0})";
            Strings[StringKeys.SettingsEngineRunOn] = "Run On:";
            Strings[StringKeys.SettingsEngineDeviceGpu] = "GPU (Vulkan — Auto CPU Fallback)";
            Strings[StringKeys.SettingsEngineDeviceCpu] = "CPU Only";
            Strings[StringKeys.SettingsEngineKeepInMemory] = "Keep model in memory after loaded (unchecked = unload immediately after summarization finishes)";
            Strings[StringKeys.SettingsEngineSummarizeAtLaunch] = "Summarize articles at launch (automatically summarizes unsummarized articles after startup feeds load)";
            Strings[StringKeys.SettingsEnginePort] = "Server Port:";
            Strings[StringKeys.SettingsEnginePortHint] = "Default 18787 (shared with Kerkenez Mail; customizable).";
            Strings[StringKeys.SettingsWarnTitle] = "llama.cpp Server Configuration";
            Strings[StringKeys.SettingsWarnDesc] = "Runs local GGUF models via llama-server with zero cloud transmission. Requires llama-server.exe in PATH or application directory.";
            Strings[StringKeys.SettingsBatteryWarnTitle] = "⚡  Running in No AI Mode (Battery Saver Active)";
            Strings[StringKeys.SettingsBatteryWarnDesc] = "Local AI summarization is temporarily suspended because this device is running on battery power. Your configured settings below remain saved and will automatically resume when plugged into AC power.";
            Strings[StringKeys.SettingsBatteryCheckTitle] = "Disable local AI when on battery power (Auto No AI Mode)";
            Strings[StringKeys.SettingsNoAiNoticeHeader] = "🚫  No AI Mode (Classic News Reader Mode)";
            Strings[StringKeys.SettingsNoAiNoticeText] =
                "Mode Information:\r\n" +
                "• Zero AI Overhead: Local LLM servers, background inference, and GPU/VRAM model loading are completely disabled.\r\n" +
                "• Full Reading Pane: The AI Summary box is hidden, allowing the article viewer to expand to 100% height.\r\n" +
                "• Instant Browsing: Feeds sync and articles open directly without summarization delays.\r\n\r\n" +
                "Click '💾 Save Settings' at the bottom to apply and save this configuration.";
            Strings[StringKeys.SettingsCloudShow] = "Show";
            Strings[StringKeys.SettingsCloudHide] = "Hide";
            Strings[StringKeys.SettingsTokenTip] = "💡 Tip: Lower temperature (0.1 - 0.3) produces consistent, objective news summaries.";
            Strings[StringKeys.SettingsUnlimitedChars] = "Unlimited (Send Full Article)";
            Strings[StringKeys.SettingsCharPreset14kDefault] = "14K (Default)";
            Strings[StringKeys.SettingsCharPresetUnlimited] = "♾️ Unlimited";
            Strings[StringKeys.SettingsModel] = "Model GGUF File Path:";
            Strings[StringKeys.SettingsBrowse] = "Browse...";
            Strings[StringKeys.SettingsLayers] = "GPU Offload Layers (ngl):";
            Strings[StringKeys.SettingsPort] = "Server Port:";
            Strings[StringKeys.SettingsContextSize] = "Context Size (ctx):";
            Strings[StringKeys.SettingsUrl] = "Server API Endpoint URL:";
            Strings[StringKeys.SettingsAutoStart] = "Auto-start server on-demand when summarizing";
            Strings[StringKeys.SettingsPreloadOnStartup] = "Preload model into VRAM when application starts";
            Strings[StringKeys.SettingsSkipPreloadIfSummarized] = "└ Don't preload on startup if all articles already have summaries";
            Strings[StringKeys.SettingsKeepModelInVram] = "Keep model in VRAM after loaded (faster subsequent summaries)";
            Strings[StringKeys.SettingsInstantVram] = "Instant VRAM Unload: Stop llama-server immediately after summarization";
            Strings[StringKeys.SettingsOllamaInfo] = "Connect to an existing Ollama server running on your system (default port 11434).";
            Strings[StringKeys.SettingsOllamaUrl] = "Ollama Server URL:";
            Strings[StringKeys.SettingsOllamaModel] = "Model Tag / Name:";
            Strings[StringKeys.SettingsSuggestions] = "Recommended models: llama3.2, mistral, qwen2.5, phi3";
            Strings[StringKeys.SettingsPreset] = "Provider Preset:";
            Strings[StringKeys.SettingsCloudUrl] = "API Base URL:";
            Strings[StringKeys.SettingsApiKey] = "API Key (Secured with Windows DPAPI):";
            Strings[StringKeys.SettingsCloudModel] = "Model Identifier:";
            Strings[StringKeys.SettingsNoticeHeader] = "Zero Cloud Leakage Guarantee";
            Strings[StringKeys.SettingsNoticeText] = "When llama.cpp or Ollama is selected, 100% of article data and prompt processing stays entirely on your local machine. No telemetry or article snippets are sent over the internet.";
            Strings[StringKeys.SettingsTemp] = "Sampling Temperature:";
            Strings[StringKeys.SettingsTempDesc] = "Lower = more factual and deterministic (0.1 - 0.3 recommended for executive summaries).";
            Strings[StringKeys.SettingsTokens] = "Max Generation Tokens:";
            Strings[StringKeys.SettingsTokensDesc] = "Maximum token limit for generated executive brief (default 350).";
            Strings[StringKeys.SettingsSummaryCharsHeader] = "Max Article Characters to Send to AI (Per Article):";
            Strings[StringKeys.SettingsSummaryCharsDesc] = "Controls maximum length of article body passed to the LLM per article (0 = Unlimited). In batch mode, each article receives this character allocation individually.";
            Strings[StringKeys.SettingsCharPresets] = "Quick Presets:";
            Strings[StringKeys.SettingsBatchSummarizeSize] = "Batch Summarize (Cloud RPM Optimization):";
            Strings[StringKeys.SettingsBatchSummarizeTip] = "Recommended for Cloud APIs (e.g. Gemini, OpenAI). Higher batch sizes send multiple articles in a single prompt to bypass Cloud RPM limits (such as Gemini's 15 RPM free-tier cap), but individual summaries will appear in the UI only once the entire batch completes.";
            Strings[StringKeys.SettingsSecBattery] = "Battery Saver Mode";
            Strings[StringKeys.SettingsBatteryDesc] = "When enabled, Kerkenez News automatically switches to No AI mode whenever your laptop is running on battery power to conserve battery life. Your configured AI backend is preserved and will resume when connected to AC power.";
            Strings[StringKeys.SettingsBatteryActiveBadge] = "⚡ Battery Saver Active (Running on Battery - AI Suspended)";
            Strings[StringKeys.SettingsBatteryAcBadge] = "🔌 Plugged In (AC Power - Full AI Enabled)";
            Strings[StringKeys.SettingsTestLlm] = "Test LLM Connection";
            Strings[StringKeys.SettingsTestLlmSuccess] = "LLM response received successfully in {0}ms! Model: {1}";
            Strings[StringKeys.SettingsTestLlmFailed] = "LLM Connection Test Failed: {0}";
            Strings[StringKeys.SettingsSecFeeds] = "Feeds and Content Management";
            Strings[StringKeys.SettingsFeedInterval] = "Background Refresh Interval:";
            Strings[StringKeys.SettingsMaxArticles] = "Max Articles to Keep Per Feed:";
            Strings[StringKeys.SettingsArticleRetention] = "Article and Summary Retention (Days):";
            Strings[StringKeys.SettingsArticleRetentionHelp] = "Prunes articles older than selected days. Bookmarked articles and their summaries are kept forever.";
            Strings[StringKeys.SettingsOnlyUnread] = "Show only unread articles in Headlines list";
            Strings[StringKeys.SettingsAutoMarkRead] = "Automatically mark article as read when selected";
            Strings[StringKeys.SettingsFetchFullWeb] = "Automatically scrape and extract full web article content when feed only provides snippets";
            Strings[StringKeys.SettingsAutoSummarizeOnOpen] = "Automatically generate AI brief when an article is opened";
            Strings[StringKeys.SettingsSecLanguage] = "Language and Region";
            Strings[StringKeys.SettingsLanguageDesc] = "Choose application language. Changes apply immediately across the interface.";
            Strings[StringKeys.SettingsSecUi] = "UI and Window Scaling";
            Strings[StringKeys.SettingsScalingHeader] = "Window Dimensions Scaling:";
            Strings[StringKeys.SettingsScalingDesc] = "Scales initial window size relative to your screen working area.";
            Strings[StringKeys.SettingsWidth] = "Width Scale (%):";
            Strings[StringKeys.SettingsHeight] = "Height Scale (%):";
            Strings[StringKeys.SettingsHeadlinesWidth] = "Headlines Right Bar (px):";
            Strings[StringKeys.SettingsAiSummaryHeight] = "AI Summary Height (px):";
            Strings[StringKeys.SettingsLayoutPresets] = "Window Presets:";
            Strings[StringKeys.SettingsPresetDefault] = "Default (60% × 56%)";
            Strings[StringKeys.SettingsPresetCompact] = "Compact (50% × 50%)";
            Strings[StringKeys.SettingsPresetLarge] = "Large (75% × 70%)";
            Strings[StringKeys.SettingsPresetMax] = "Near Max (90% × 85%)";
            Strings[StringKeys.SettingsResizeWindowNow] = "Resize Window Now";
            Strings[StringKeys.SettingsCollapseSidebar] = "Collapse left sidebar navigation rail by default";
            Strings[StringKeys.SettingsCreateShortcuts] = "Create Desktop and Start Menu Shortcuts";
            Strings[StringKeys.SettingsShortcutsCreated] = "Desktop and Start Menu shortcuts were successfully created!";
            Strings[StringKeys.SettingsSecTray] = "System Tray and Notifications";
            Strings[StringKeys.SettingsAlwaysKeepOn] = "Always keep active in background (minimize to system tray when closed)";
            Strings[StringKeys.SettingsEnableTrayNotifs] = "Display Windows Action Center notifications for breaking news";
            Strings[StringKeys.SettingsTrayInterval] = "Background Sync Interval (Minutes):";
            Strings[StringKeys.SettingsStartWithWindows] = "Start Kerkenez News automatically when Windows boots";
            Strings[StringKeys.SettingsRestartDaemon] = "Restart Background Daemon";
            Strings[StringKeys.SettingsDaemonRunning] = "Background Daemon is running.";
            Strings[StringKeys.SettingsDaemonStopped] = "Background Daemon is stopped.";
            Strings[StringKeys.SettingsSecPrompt] = "AI News Briefing System Prompt";
            Strings[StringKeys.SettingsResetPrompt] = "Reset to Default Prompt";
            Strings[StringKeys.SettingsSecAskMorePrompt] = "AI \"Ask More\" System Prompt";
            Strings[StringKeys.SettingsAskMorePromptDesc] = "System prompt used when asking follow-up questions about an article in the Ask More popup (runs at minimal temperature for strict article-grounded answers).";
            Strings[StringKeys.SettingsResetAskMorePrompt] = "Reset to Default Prompt";
            Strings[StringKeys.SettingsSave] = "Save Settings";
            Strings[StringKeys.SettingsReset] = "Revert Changes";
            Strings[StringKeys.SettingsSavedNotice] = "Settings saved successfully!";

            // Recommendations & Local Telemetry Settings
            Strings[StringKeys.SettingsSecRecommendations] = "Recommendations & Local Telemetry";
            Strings[StringKeys.SettingsEnableRecommendations] = "Enable personalized Recommended ordering";
            Strings[StringKeys.SettingsRecommendationsHelp] = "Ranks headlines locally using your encrypted reading history, balancing top relevant news with timely fillers and discovery experiments.";
            Strings[StringKeys.SettingsRecommendationBalance] = "Feed Balance & Exploration:";
            Strings[StringKeys.SettingsBalanceFocused] = "Focused (More top relevant, fewer fillers)";
            Strings[StringKeys.SettingsBalanceBalanced] = "Balanced (Recommended mix of relevant & variety)";
            Strings[StringKeys.SettingsBalanceExploratory] = "Exploratory (More discovery & cross-topic variety)";
            Strings[StringKeys.SettingsRecommendPrioritizeUnread] = "Keep unread news above already-read articles in Recommended order";
            Strings[StringKeys.SettingsRecommendDiversityGuard] = "Limit repeated sources and near-duplicate headlines back-to-back";
            Strings[StringKeys.SettingsRecommendProfileStats] = "Learning profile: {0} ({1} signal(s), {2} tracked topic(s))";
            Strings[StringKeys.SettingsRecommendStageCold] = "Cold Start";
            Strings[StringKeys.SettingsRecommendStageLearning] = "Learning ({0}%)";
            Strings[StringKeys.SettingsRecommendStagePersonalized] = "Personalized ({0}%)";
            Strings[StringKeys.SettingsEnableTelemetry] = "Collect local reading & engagement signals for future news ranking algorithms";
            Strings[StringKeys.SettingsTelemetryHelp] = "Stored exclusively on your PC inside %APPDATA%\\Kerkenez\\news\\telemetry, encrypted with AES-256-GCM using a DPAPI-protected key (telemetry.key). Never uploaded.";
            Strings[StringKeys.SettingsTelemetryRetention] = "Telemetry Retention (Days):";
            Strings[StringKeys.SettingsTelemetryStats] = "Encrypted store: {0} record(s) in {1} batch(es) across {2} file(s) ({3})";
            Strings[StringKeys.SettingsTelemetryStatsEmpty] = "Encrypted store: No telemetry records stored yet.";
            Strings[StringKeys.SettingsTelemetryClearBtn] = "Clear Telemetry & Reset Learning";
            Strings[StringKeys.SettingsTelemetryClearConfirm] = "Permanently delete all locally stored encrypted telemetry records and reset learned recommendation preferences?";
            Strings[StringKeys.SettingsTelemetryClearedNotice] = "All local telemetry records and learned preferences have been cleared.";

            // Companion CLI (knews)
            Strings[StringKeys.SettingsSecCli] = "Companion CLI (knews) & Agent Access";
            Strings[StringKeys.SettingsCliHelp] = "Optional standalone console CLI (knews.exe) downloaded and SHA-256 verified from GitHub Releases into %LOCALAPPDATA%\\Programs\\Kerkenez\\bin for scripts and local agents.";
            Strings[StringKeys.SettingsCliInstallBtn] = "Install CLI";
            Strings[StringKeys.SettingsCliUpdateBtn] = "Update CLI";
            Strings[StringKeys.SettingsCliUninstallBtn] = "Uninstall CLI";
            Strings[StringKeys.SettingsCliAddPathBtn] = "Add bin to User PATH";
            Strings[StringKeys.SettingsCliCopySkillBtn] = "Copy Agent Skill";
            Strings[StringKeys.SettingsCliStatusNotInstalled] = "Status: Not installed  •  Path: {0}";
            Strings[StringKeys.SettingsCliStatusInstalled] = "Status: Installed (v{0})  •  {1}";
            Strings[StringKeys.SettingsCliStatusUpdateAvail] = "Status: Installed (v{0}, v{1} available)  •  {2}";
            Strings[StringKeys.SettingsCliPathOn] = "On User PATH";
            Strings[StringKeys.SettingsCliPathOff] = "Not on User PATH";
            Strings[StringKeys.SettingsCliSkillCopied] = "Copied knews agent SKILL.md to clipboard!";

            // Status Strip
            Strings[StringKeys.StatusStartingUp] = "Initializing Kerkenez News...";
            Strings[StringKeys.StatusReady] = "Ready";
            Strings[StringKeys.StatusReadyBackend] = "Ready ({0})";
            Strings[StringKeys.StatusSyncingFeeds] = "Syncing feeds...";
            Strings[StringKeys.StatusFeedsSynced] = "Feeds synced: {0} new articles";
            Strings[StringKeys.StatusSummarizing] = "Summarizing: {0}...";
            Strings[StringKeys.StatusVramFree] = "VRAM Free";
            Strings[StringKeys.StatusModelLoaded] = "Model Loaded";
            Strings[StringKeys.StatusModelLoadFailed] = "Model could not be loaded";
            Strings[StringKeys.StatusOnDemandVram] = "On-Demand VRAM";
            Strings[StringKeys.StatusEngineReady] = "Kerkenez Engine Loaded";
            Strings[StringKeys.StatusEngineOnDemand] = "Kerkenez Engine (On-Demand)";
            Strings[StringKeys.StatusEngineIdle] = "Kerkenez Engine Ready";
            Strings[StringKeys.StatusEngineNotInstalled] = "Kerkenez Engine (Not Installed)";
            Strings[StringKeys.StatusOllamaActive] = "Ollama Active";
            Strings[StringKeys.StatusCloudActive] = "Cloud Active";
            Strings[StringKeys.StatusBatterySaverNoAi] = "Battery Saver (No AI)";
            Strings[StringKeys.StatusDisabledClassic] = "Classic Mode (No AI)";
            Strings[StringKeys.StatusLiveConnecting] = "Connecting Live Watcher...";
            Strings[StringKeys.StatusLiveListening] = "Live Watcher Active";
            Strings[StringKeys.StatusLiveStopped] = "Live Watcher Stopped";
            Strings[StringKeys.StatusBreakingNewsToast] = "Breaking News: {0}";
            Strings[StringKeys.StatusFeedsCount] = "{0} feeds active";
            Strings[StringKeys.StatusFeedsBackend] = "{0} active feeds  •  {1}";

            // Shortcuts prompt
            Strings[StringKeys.MainShortcutsPromptTitle] = "Create Desktop Shortcuts";
            Strings[StringKeys.MainShortcutsPromptDesc] = "Would you like to create Desktop and Start Menu shortcuts for Kerkenez News?";
        }
    }
}
