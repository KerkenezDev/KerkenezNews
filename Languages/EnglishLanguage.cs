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
            Strings[StringKeys.HeadSummarizeAllTip] = "Generate AI executive briefs for unread articles";
            Strings[StringKeys.HeadCopySummary] = "Copy Brief";
            Strings[StringKeys.HeadCopySummaryTip] = "Copy AI executive summary to clipboard";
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

            // AI Summary Card
            Strings[StringKeys.HeadAiSummaryTitle] = "AI Executive Brief";
            Strings[StringKeys.HeadAiSummaryHint] = "AI generated";
            Strings[StringKeys.HeadFetchingFullStory] = "[Fetching full web story in background...]";
            Strings[StringKeys.HeadAiSummaryPlaceholder] = "Select an article to view or generate an AI executive summary...";
            Strings[StringKeys.HeadAiSummarizing] = "Generating AI executive brief...";
            Strings[StringKeys.HeadAiTakeaways] = "Key Takeaways";
            Strings[StringKeys.HeadAiImpact] = "Context & Strategic Impact";
            Strings[StringKeys.HeadAiPriorityHigh] = "Breaking / Urgent";
            Strings[StringKeys.HeadAiPriorityNormal] = "Standard News";
            Strings[StringKeys.HeadAiPriorityLow] = "Minor / Digest";
            Strings[StringKeys.HeadAiBtnRegenerate] = "Re-summarize";
            Strings[StringKeys.HeadAiResummarizeTip] = "Re-generate AI executive summary for this article";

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
            Strings[StringKeys.SavedTitle] = "Saved & Bookmarked Articles";
            Strings[StringKeys.SavedEmpty] = "No saved articles yet. Bookmark articles from the Headlines view to read them offline.";
            Strings[StringKeys.SavedRemove] = "Remove from Saved";

            // Logs View
            Strings[StringKeys.LogsTitle] = "Live Activity & System Logs";
            Strings[StringKeys.LogsClear] = "Clear Logs";
            Strings[StringKeys.LogsCopy] = "Copy Logs";

            // Settings View
            Strings[StringKeys.SettingsSecLlm] = "AI Backend & Local LLM";
            Strings[StringKeys.SettingsBackend] = "Inference Engine:";
            Strings[StringKeys.SettingsBackendLlama] = "llama.cpp (Local GGUF)";
            Strings[StringKeys.SettingsBackendOllama] = "Ollama (Local REST)";
            Strings[StringKeys.SettingsBackendCloud] = "Cloud APIs (OpenAI / Groq)";
            Strings[StringKeys.SettingsBackendNoAi] = "No AI (Disabled / Classic)";
            Strings[StringKeys.SettingsWarnTitle] = "llama.cpp Server Configuration";
            Strings[StringKeys.SettingsWarnDesc] = "Runs local GGUF models via llama-server with zero cloud transmission. Requires llama-server.exe in PATH or application directory.";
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
            Strings[StringKeys.SettingsSummaryCharsHeader] = "Max Article Characters to Send to AI:";
            Strings[StringKeys.SettingsSummaryCharsDesc] = "Controls maximum length of article body passed to the LLM (0 = Unlimited). Higher values capture longer articles but require larger context window.";
            Strings[StringKeys.SettingsCharPresets] = "Quick Presets:";
            Strings[StringKeys.SettingsSecBattery] = "Power & Battery Management";
            Strings[StringKeys.SettingsBatteryDesc] = "Automatically shut down local LLM and switch to No-AI mode when laptop runs on battery power to conserve battery.";
            Strings[StringKeys.SettingsBatteryActiveBadge] = "⚡ Battery Saver Active (Running on Battery - AI Suspended)";
            Strings[StringKeys.SettingsBatteryAcBadge] = "🔌 Plugged In (AC Power - Full AI Enabled)";
            Strings[StringKeys.SettingsTestLlm] = "Test LLM Connection";
            Strings[StringKeys.SettingsTestLlmSuccess] = "LLM response received successfully in {0}ms! Model: {1}";
            Strings[StringKeys.SettingsTestLlmFailed] = "LLM Connection Test Failed: {0}";
            Strings[StringKeys.SettingsSecFeeds] = "Feeds & Content Management";
            Strings[StringKeys.SettingsFeedInterval] = "Background Refresh Interval:";
            Strings[StringKeys.SettingsMaxArticles] = "Max Articles to Keep Per Feed:";
            Strings[StringKeys.SettingsArticleRetention] = "Article & Summary Retention (Days):";
            Strings[StringKeys.SettingsArticleRetentionHelp] = "Prunes articles older than selected days. Bookmarked articles and their summaries are kept forever.";
            Strings[StringKeys.SettingsOnlyUnread] = "Show only unread articles in Headlines list";
            Strings[StringKeys.SettingsAutoMarkRead] = "Automatically mark article as read when selected";
            Strings[StringKeys.SettingsFetchFullWeb] = "Automatically scrape and extract full web article content when feed only provides snippets";
            Strings[StringKeys.SettingsAutoSummarizeOnOpen] = "Automatically generate AI brief when an article is opened";
            Strings[StringKeys.SettingsSecLanguage] = "Language & Region";
            Strings[StringKeys.SettingsLanguageDesc] = "Choose application language. Changes apply immediately across the interface.";
            Strings[StringKeys.SettingsSecUi] = "UI & Window Scaling";
            Strings[StringKeys.SettingsScalingHeader] = "Window Dimensions Scaling:";
            Strings[StringKeys.SettingsScalingDesc] = "Scales initial window size relative to your screen working area.";
            Strings[StringKeys.SettingsWidth] = "Width Scale (%):";
            Strings[StringKeys.SettingsHeight] = "Height Scale (%):";
            Strings[StringKeys.SettingsHeadlinesWidth] = "Headlines Right Bar (px):";
            Strings[StringKeys.SettingsAiSummaryHeight] = "AI Executive Summary Height (px):";
            Strings[StringKeys.SettingsLayoutPresets] = "Window Presets:";
            Strings[StringKeys.SettingsPresetDefault] = "Default (60% × 56%)";
            Strings[StringKeys.SettingsPresetCompact] = "Compact (50% × 50%)";
            Strings[StringKeys.SettingsPresetLarge] = "Large (75% × 70%)";
            Strings[StringKeys.SettingsPresetMax] = "Near Max (90% × 85%)";
            Strings[StringKeys.SettingsCollapseSidebar] = "Collapse left sidebar navigation rail by default";
            Strings[StringKeys.SettingsCreateShortcuts] = "Create Desktop & Start Menu Shortcuts";
            Strings[StringKeys.SettingsShortcutsCreated] = "Desktop and Start Menu shortcuts were successfully created!";
            Strings[StringKeys.SettingsSecTray] = "System Tray & Notifications";
            Strings[StringKeys.SettingsAlwaysKeepOn] = "Always keep active in background (minimize to system tray when closed)";
            Strings[StringKeys.SettingsEnableTrayNotifs] = "Display Windows Action Center notifications for breaking news";
            Strings[StringKeys.SettingsTrayInterval] = "Background Sync Interval (Minutes):";
            Strings[StringKeys.SettingsStartWithWindows] = "Start Kerkenez News automatically when Windows boots";
            Strings[StringKeys.SettingsRestartDaemon] = "Restart Background Daemon";
            Strings[StringKeys.SettingsDaemonRunning] = "Background Daemon is running.";
            Strings[StringKeys.SettingsDaemonStopped] = "Background Daemon is stopped.";
            Strings[StringKeys.SettingsSecPrompt] = "AI News Briefing System Prompt";
            Strings[StringKeys.SettingsResetPrompt] = "Reset to Default Prompt";
            Strings[StringKeys.SettingsSave] = "Save Settings";
            Strings[StringKeys.SettingsReset] = "Revert Changes";
            Strings[StringKeys.SettingsSavedNotice] = "Settings saved successfully!";

            // Status Strip
            Strings[StringKeys.StatusStartingUp] = "Initializing Kerkenez News...";
            Strings[StringKeys.StatusReady] = "Ready";
            Strings[StringKeys.StatusReadyBackend] = "Ready ({0})";
            Strings[StringKeys.StatusSyncingFeeds] = "Syncing feeds...";
            Strings[StringKeys.StatusFeedsSynced] = "Feeds synced: {0} new articles";
            Strings[StringKeys.StatusSummarizing] = "Summarizing: {0}...";
            Strings[StringKeys.StatusVramFree] = "VRAM Free";
            Strings[StringKeys.StatusModelLoaded] = "Model Loaded";
            Strings[StringKeys.StatusOnDemandVram] = "On-Demand VRAM";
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
