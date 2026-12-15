using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using KerkenezNews.Languages;
using KerkenezNews.Models;
using KerkenezNews.Services;

namespace KerkenezNews.UI.Tabs
{
    public class SettingsView : UserControl
    {
        private readonly ConfigService _configService;
        private readonly LlmSummarizerService _llmService;
        private readonly IProgress<string> _logger;

        public event Action? SettingsSaved;

        private Label _lblSecLlm = null!;
        private Label _lblSecFeeds = null!;
        private Label _lblSecLang = null!;
        private Label _lblSecUi = null!;
        private Label _lblSecPrompt = null!;
        private Label _lblSecAskMorePrompt = null!;
        private Label _lblAskMorePromptDesc = null!;

        private FlowLayoutPanel _mainFlow = null!;

        // AI Backend Selection & Containers
        private Button _btnBackendLlama = null!;
        private Button _btnBackendOllama = null!;
        private Button _btnBackendCloud = null!;
        private Button _btnBackendNoAi = null!;
        private FlowLayoutPanel _pnlLlamaContainer = null!;
        private FlowLayoutPanel _pnlOllamaContainer = null!;
        private FlowLayoutPanel _pnlCloudContainer = null!;
        private FlowLayoutPanel _pnlNoAiContainer = null!;
        private FlowLayoutPanel _pnlGlobalParams = null!;

        // Battery Saver (Reserved for Local LLMs)
        private FlowLayoutPanel _pnlBattery = null!;
        private CheckBox _chkDisableAiOnBattery = null!;
        private Label _lblBatteryStatusBadge = null!;

        // llama.cpp controls
        private TextBox _txtModelPath = null!;
        private Button _btnBrowseModel = null!;
        private NumericUpDown _numPort = null!;
        private NumericUpDown _numGpuLayers = null!;
        private NumericUpDown _numContextSize = null!;
        private CheckBox _chkAutoStart = null!;
        private CheckBox _chkPreloadOnStartup = null!;
        private CheckBox _chkSkipPreloadIfSummarized = null!;
        private CheckBox _chkKeepModelInVram = null!;

        // Ollama controls
        private TextBox _txtOllamaUrl = null!;
        private TextBox _txtOllamaModel = null!;

        // Cloud controls
        private ComboBox _cboCloudPreset = null!;
        private bool _isPopulatingPreset = false;
        private TextBox _txtCloudUrl = null!;
        private TextBox _txtCloudApiKey = null!;
        private TextBox _txtCloudModel = null!;
        private Button _btnToggleKeyVisibility = null!;
        private bool _isApiKeyVisible = false;

        // Global LLM controls
        private NumericUpDown _numTemperature = null!;
        private NumericUpDown _numMaxTokens = null!;
        private NumericUpDown _numMaxSummaryChars = null!;
        private CheckBox _chkUnlimitedArticleChars = null!;
        private CheckBox _chkAutoSummarizeOnOpen = null!;
        private Label _lblBatchSummarize = null!;
        private NumericUpDown _numBatchSummarizeSize = null!;
        private Label _lblBatchSummarizeHint = null!;
        private ToolTip _batchToolTip = null!;

        // Test LLM controls
        private Button _btnTestLlm = null!;
        private Label _lblLlmTestResult = null!;

        // Feeds controls
        private NumericUpDown _numFeedInterval = null!;
        private NumericUpDown _numMaxArticles = null!;
        private NumericUpDown _numRetentionDays = null!;
        private Label _lblRetentionDaysTitle = null!;
        private Label _lblRetentionHint = null!;
        private CheckBox _chkOnlyUnread = null!;
        private CheckBox _chkAutoMarkRead = null!;
        private CheckBox _chkFetchFullWeb = null!;

        // Language controls
        private ComboBox _cboLanguage = null!;

        // UI controls
        private CheckBox _chkCollapseSidebarByDefault = null!;
        private NumericUpDown _numWindowWidthScale = null!;
        private NumericUpDown _numWindowHeightScale = null!;
        private Button _btnPresetDef = null!;
        private Button _btnPresetComp = null!;
        private Button _btnPresetLrg = null!;
        private NumericUpDown _numHeadlinesPaneWidth = null!;
        private NumericUpDown _numAiSummaryHeight = null!;
        private Label _lblAiSummaryHeightTitle = null!;
        private Button _btnCreateShortcuts = null!;

        // Recommendations & Local Telemetry controls
        private FlowLayoutPanel _cardRecommendations = null!;
        private Label _lblSecRecommendations = null!;
        private CheckBox _chkEnableRecommendations = null!;
        private Label _lblRecommendationsHelp = null!;
        private Label _lblRecommendationBalanceTitle = null!;
        private ComboBox _cboRecommendationBalance = null!;
        private CheckBox _chkPrioritizeUnread = null!;
        private CheckBox _chkDiversityGuard = null!;
        private CheckBox _chkEnableTelemetry = null!;
        private Label _lblTelemetryHelp = null!;
        private Label _lblTelemetryRetentionTitle = null!;
        private NumericUpDown _numTelemetryRetentionDays = null!;
        private Label _lblRecommendProfileStats = null!;
        private Label _lblTelemetryStats = null!;
        private Button _btnClearTelemetry = null!;

        // Companion CLI (knews) controls
        private FlowLayoutPanel _cardCli = null!;
        private Label _lblSecCli = null!;
        private Label _lblCliHelp = null!;
        private Label _lblCliStatus = null!;
        private Label _lblCliActionResult = null!;
        private Button _btnCliInstallOrUpdate = null!;
        private Button _btnCliUninstall = null!;
        private Button _btnCliAddPath = null!;
        private Button _btnCliCopySkill = null!;

        private float _scale = 1.0f;
        private int _currentCardW = 600;

        // Prompt controls
        private TextBox _txtPrompt = null!;
        private Button _btnResetPrompt = null!;
        private TextBox _txtAskMorePrompt = null!;
        private Button _btnResetAskMorePrompt = null!;

        // Action buttons
        private Button _btnSave = null!;
        private Button _btnReset = null!;

        private string _selectedAiBackend = "LlamaCpp";

        private readonly LlamaServerManager? _llamaManager;
        private readonly TelemetryService? _telemetryService;
        private readonly NewsRecommendationService? _recommendationService;

        public SettingsView(
            ConfigService configService,
            LlmSummarizerService llmService,
            IProgress<string> logger,
            LlamaServerManager? llamaManager = null,
            TelemetryService? telemetryService = null,
            NewsRecommendationService? recommendationService = null)
        {
            _configService = configService;
            _llmService = llmService;
            _logger = logger;
            _llamaManager = llamaManager;
            _telemetryService = telemetryService;
            _recommendationService = recommendationService;

            InitializeComponent();
            LoadSettings();

            LanguageManager.Instance.LanguageChanged += (s, e) => ApplyLocalization();
            ApplyLocalization();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            this.BackColor = Color.FromArgb(248, 249, 250);

            _scale = this.DeviceDpi / 96f;
            float scale = _scale;

            var scrollPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding((int)(24 * scale), (int)(18 * scale), (int)(24 * scale), (int)(24 * scale))
            };

            _mainFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0)
            };

            _currentCardW = Math.Max((int)(500 * scale), Math.Min((int)(760 * scale), scrollPanel.ClientSize.Width - (int)(32 * scale)));
            int cardW = _currentCardW;

            // ==========================================
            // SECTION 1: AI BACKEND & LOCAL LLM
            // ==========================================
            var cardLlm = CreateCardPanel(cardW, scale);
            _lblSecLlm = CreateSectionHeader("🤖 " + Lang.T(StringKeys.SettingsSecLlm), scale);
            cardLlm.Controls.Add(_lblSecLlm);

            // Backend Selector Pills
            var barBackendOptions = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0, 0, 0, (int)(12 * scale))
            };

            _btnBackendLlama = CreatePillButton(Lang.T(StringKeys.SettingsBackendLlama), scale);
            _btnBackendLlama.Click += (s, e) => SelectBackend("LlamaCpp");

            _btnBackendOllama = CreatePillButton(Lang.T(StringKeys.SettingsBackendOllama), scale);
            _btnBackendOllama.Click += (s, e) => SelectBackend("Ollama");

            _btnBackendCloud = CreatePillButton(Lang.T(StringKeys.SettingsBackendCloud), scale);
            _btnBackendCloud.Click += (s, e) => SelectBackend("Cloud");

            _btnBackendNoAi = CreatePillButton(Lang.T(StringKeys.SettingsBackendNoAi), scale);
            _btnBackendNoAi.Click += (s, e) => SelectBackend("None");

            barBackendOptions.Controls.Add(_btnBackendLlama);
            barBackendOptions.Controls.Add(_btnBackendOllama);
            barBackendOptions.Controls.Add(_btnBackendCloud);
            barBackendOptions.Controls.Add(_btnBackendNoAi);
            cardLlm.Controls.Add(barBackendOptions);

            // Battery Saver Panel (Reserved for local LLMs)
            _pnlBattery = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0, 0, 0, (int)(12 * scale))
            };
            _chkDisableAiOnBattery = new CheckBox
            {
                Text = Lang.T(StringKeys.SettingsBatteryDesc),
                AutoSize = true,
                Margin = new Padding(0, (int)(4 * scale), (int)(12 * scale), 0)
            };
            _lblBatteryStatusBadge = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Margin = new Padding(0, (int)(5 * scale), 0, 0)
            };
            UpdateBatteryNotice();
            _pnlBattery.Controls.Add(_chkDisableAiOnBattery);
            _pnlBattery.Controls.Add(_lblBatteryStatusBadge);
            cardLlm.Controls.Add(_pnlBattery);

            // --- 1.1 llama.cpp Container ---
            _pnlLlamaContainer = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0)
            };

            _pnlLlamaContainer.Controls.Add(CreateFieldLabel(Lang.T(StringKeys.SettingsModel), scale));
            var rowModel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            _txtModelPath = new TextBox { Width = (int)(440 * scale), Font = new Font("Segoe UI", 9F) };
            _btnBrowseModel = new Button { Text = Lang.T(StringKeys.SettingsBrowse), AutoSize = true, FlatStyle = FlatStyle.System, Cursor = Cursors.Hand, Margin = new Padding((int)(6 * scale), 0, 0, 0) };
            _btnBrowseModel.Click += OnBrowseModelClick;
            rowModel.Controls.Add(_txtModelPath);
            rowModel.Controls.Add(_btnBrowseModel);
            _pnlLlamaContainer.Controls.Add(rowModel);

            var rowLlamaParams = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, (int)(8 * scale), 0, 0) };
            rowLlamaParams.Controls.Add(CreateInlineNumeric(Lang.T(StringKeys.SettingsLayers), out _numGpuLayers, 0, 99, 99, (int)(60 * scale), scale));
            rowLlamaParams.Controls.Add(CreateInlineNumeric(Lang.T(StringKeys.SettingsPort), out _numPort, 1024, 65535, 8080, (int)(80 * scale), scale));
            rowLlamaParams.Controls.Add(CreateInlineNumeric(Lang.T(StringKeys.SettingsContextSize), out _numContextSize, 1024, 131072, 8192, (int)(90 * scale), scale));
            _pnlLlamaContainer.Controls.Add(rowLlamaParams);

            _chkAutoStart = new CheckBox { Text = Lang.T(StringKeys.SettingsAutoStart), AutoSize = true, Margin = new Padding(0, (int)(8 * scale), 0, 0) };
            _chkPreloadOnStartup = new CheckBox { Text = Lang.T(StringKeys.SettingsPreloadOnStartup), AutoSize = true, Margin = new Padding(0, (int)(4 * scale), 0, 0) };
            _chkPreloadOnStartup.CheckedChanged += (s, e) => _chkSkipPreloadIfSummarized.Enabled = _chkPreloadOnStartup.Checked;

            _chkSkipPreloadIfSummarized = new CheckBox { Text = Lang.T(StringKeys.SettingsSkipPreloadIfSummarized), AutoSize = true, Margin = new Padding((int)(20 * scale), (int)(2 * scale), 0, 0) };

            _chkKeepModelInVram = new CheckBox { Text = Lang.T(StringKeys.SettingsKeepModelInVram), AutoSize = true, Margin = new Padding(0, (int)(4 * scale), 0, 0) };

            _pnlLlamaContainer.Controls.Add(_chkAutoStart);
            _pnlLlamaContainer.Controls.Add(_chkPreloadOnStartup);
            _pnlLlamaContainer.Controls.Add(_chkSkipPreloadIfSummarized);
            _pnlLlamaContainer.Controls.Add(_chkKeepModelInVram);

            var llamaTips = new ToolTip { AutoPopDelay = 8000, InitialDelay = 300, ReshowDelay = 150 };
            llamaTips.SetToolTip(_chkAutoStart, "Automatically starts llama-server in the background whenever a news article needs summarization.");
            llamaTips.SetToolTip(_chkPreloadOnStartup, "Loads the GGUF model into VRAM right when KerkenezNews opens, eliminating the initial wait on your first article.");
            llamaTips.SetToolTip(_chkSkipPreloadIfSummarized, "If all current news articles already have cached AI summaries, skip loading the model on startup to save power and VRAM.");
            llamaTips.SetToolTip(_chkKeepModelInVram, "Leaves the model resident in VRAM for instant sub-second summaries on subsequent articles. If unchecked, the model is unloaded immediately after each summary to free VRAM.");

            // --- 1.2 Ollama Container ---
            _pnlOllamaContainer = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Visible = false,
                Margin = new Padding(0)
            };
            _pnlOllamaContainer.Controls.Add(CreateFieldLabel(Lang.T(StringKeys.SettingsOllamaUrl), scale));
            _txtOllamaUrl = new TextBox { Width = (int)(440 * scale), Text = "http://127.0.0.1:11434/v1/chat/completions" };
            _pnlOllamaContainer.Controls.Add(_txtOllamaUrl);

            _pnlOllamaContainer.Controls.Add(CreateFieldLabel(Lang.T(StringKeys.SettingsOllamaModel), scale));
            _txtOllamaModel = new TextBox { Width = (int)(260 * scale), Text = "llama3.2" };
            _pnlOllamaContainer.Controls.Add(_txtOllamaModel);
            _pnlOllamaContainer.Controls.Add(CreateHintLabel(Lang.T(StringKeys.SettingsSuggestions), scale));

            // --- 1.3 Cloud Container ---
            _pnlCloudContainer = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Visible = false,
                Margin = new Padding(0)
            };
            _pnlCloudContainer.Controls.Add(CreateFieldLabel(Lang.T(StringKeys.SettingsPreset), scale));
            _cboCloudPreset = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = (int)(220 * scale) };
            _cboCloudPreset.Items.AddRange(new object[] { "OpenAI", "Gemini", "Groq", "OpenRouter", "Custom" });
            _cboCloudPreset.SelectedIndexChanged += OnCloudPresetChanged;
            _pnlCloudContainer.Controls.Add(_cboCloudPreset);

            _pnlCloudContainer.Controls.Add(CreateFieldLabel(Lang.T(StringKeys.SettingsCloudUrl), scale));
            _txtCloudUrl = new TextBox { Width = (int)(440 * scale), Text = "https://api.openai.com/v1/chat/completions" };
            _pnlCloudContainer.Controls.Add(_txtCloudUrl);

            _pnlCloudContainer.Controls.Add(CreateFieldLabel(Lang.T(StringKeys.SettingsApiKey), scale));
            var rowApiKey = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            _txtCloudApiKey = new TextBox { Width = (int)(380 * scale), UseSystemPasswordChar = true };
            _btnToggleKeyVisibility = new Button { Text = "👁", Width = (int)(36 * scale), Height = _txtCloudApiKey.Height, FlatStyle = FlatStyle.System, Cursor = Cursors.Hand };
            _btnToggleKeyVisibility.Click += (s, e) =>
            {
                _isApiKeyVisible = !_isApiKeyVisible;
                _txtCloudApiKey.UseSystemPasswordChar = !_isApiKeyVisible;
            };
            rowApiKey.Controls.Add(_txtCloudApiKey);
            rowApiKey.Controls.Add(_btnToggleKeyVisibility);
            _pnlCloudContainer.Controls.Add(rowApiKey);

            _pnlCloudContainer.Controls.Add(CreateFieldLabel(Lang.T(StringKeys.SettingsCloudModel), scale));
            _txtCloudModel = new TextBox { Width = (int)(260 * scale), Text = "gpt-4o-mini" };
            _pnlCloudContainer.Controls.Add(_txtCloudModel);

            // --- 1.4 No AI Container ---
            _pnlNoAiContainer = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Visible = false,
                Margin = new Padding(0, (int)(4 * scale), 0, (int)(10 * scale))
            };
            var lblNoAiNotice = new Label
            {
                Text = "Classic No-AI Mode: In this mode, no AI models will be loaded or called. The news reader box automatically expands to occupy the entire viewing area.",
                AutoSize = true,
                ForeColor = Color.FromArgb(70, 75, 85),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Italic)
            };
            _pnlNoAiContainer.Controls.Add(lblNoAiNotice);

            // --- 1.5 Global LLM Parameters ---
            _pnlGlobalParams = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0, (int)(12 * scale), 0, 0)
            };

            var rowParams = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            rowParams.Controls.Add(CreateInlineNumeric(Lang.T(StringKeys.SettingsTemp), out _numTemperature, 0, 200, 20, (int)(70 * scale), scale, 0.01M, 2));
            rowParams.Controls.Add(CreateInlineNumeric(Lang.T(StringKeys.SettingsTokens), out _numMaxTokens, 50, 4096, 350, (int)(80 * scale), scale));
            _pnlGlobalParams.Controls.Add(rowParams);

            var rowBatch = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, (int)(10 * scale), 0, 0) };
            _lblBatchSummarize = new Label
            {
                Text = Lang.T(StringKeys.SettingsBatchSummarizeSize),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(60, 60, 60),
                Margin = new Padding(0, (int)(4 * scale), (int)(8 * scale), 0),
                UseMnemonic = false
            };
            _numBatchSummarizeSize = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 10,
                Value = 1,
                Width = (int)(60 * scale)
            };
            rowBatch.Controls.Add(_lblBatchSummarize);
            rowBatch.Controls.Add(_numBatchSummarizeSize);
            _pnlGlobalParams.Controls.Add(rowBatch);

            _lblBatchSummarizeHint = CreateHintLabel(Lang.T(StringKeys.SettingsBatchSummarizeTip), scale);
            _lblBatchSummarizeHint.MaximumSize = new Size(cardW - (int)(30 * scale), 0);
            _lblBatchSummarizeHint.Margin = new Padding(0, (int)(2 * scale), 0, (int)(8 * scale));
            _pnlGlobalParams.Controls.Add(_lblBatchSummarizeHint);

            _batchToolTip = new ToolTip { AutoPopDelay = 12000, InitialDelay = 300, ReshowDelay = 150 };
            _batchToolTip.SetToolTip(_lblBatchSummarize, Lang.T(StringKeys.SettingsBatchSummarizeTip));
            _batchToolTip.SetToolTip(_numBatchSummarizeSize, Lang.T(StringKeys.SettingsBatchSummarizeTip));
            _batchToolTip.SetToolTip(_lblBatchSummarizeHint, Lang.T(StringKeys.SettingsBatchSummarizeTip));

            _pnlGlobalParams.Controls.Add(CreateFieldLabel(Lang.T(StringKeys.SettingsSummaryCharsHeader), scale));
            var pnlCharLimitsGroup = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, (int)(6 * scale)) };
            var rowCharLimits = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = Padding.Empty };
            _numMaxSummaryChars = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 100000,
                Value = 4000,
                Width = (int)(90 * scale),
                Increment = 500
            };
            _chkUnlimitedArticleChars = new CheckBox
            {
                Text = "Unlimited",
                AutoSize = true,
                Margin = new Padding((int)(8 * scale), (int)(3 * scale), 0, 0)
            };
            _chkUnlimitedArticleChars.CheckedChanged += (s, e) =>
            {
                _numMaxSummaryChars.Enabled = !_chkUnlimitedArticleChars.Checked;
                if (_chkUnlimitedArticleChars.Checked) _numMaxSummaryChars.Value = 0;
                else if (_numMaxSummaryChars.Value == 0) _numMaxSummaryChars.Value = 4000;
            };

            var rowCharPresets = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, (int)(4 * scale), 0, 0) };
            var btnChar4k = CreateSmallPresetBtn("4K", () => _numMaxSummaryChars.Value = 4000, scale);
            var btnChar8k = CreateSmallPresetBtn("8K", () => _numMaxSummaryChars.Value = 8000, scale);
            var btnChar16k = CreateSmallPresetBtn("16K", () => _numMaxSummaryChars.Value = 16000, scale);
            var btnChar32k = CreateSmallPresetBtn("32K", () => _numMaxSummaryChars.Value = 32000, scale);
            rowCharPresets.Controls.Add(btnChar4k);
            rowCharPresets.Controls.Add(btnChar8k);
            rowCharPresets.Controls.Add(btnChar16k);
            rowCharPresets.Controls.Add(btnChar32k);

            rowCharLimits.Controls.Add(_numMaxSummaryChars);
            rowCharLimits.Controls.Add(_chkUnlimitedArticleChars);
            pnlCharLimitsGroup.Controls.Add(rowCharLimits);
            pnlCharLimitsGroup.Controls.Add(rowCharPresets);
            _pnlGlobalParams.Controls.Add(pnlCharLimitsGroup);

            // Test LLM Connection
            var rowTestLlm = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, (int)(10 * scale), 0, 0) };
            _btnTestLlm = new Button { Text = "⚡ " + Lang.T(StringKeys.SettingsTestLlm), AutoSize = true, FlatStyle = FlatStyle.System, Cursor = Cursors.Hand };
            _btnTestLlm.Click += async (s, e) => await OnTestLlmClick();
            _lblLlmTestResult = new Label { AutoSize = true, Margin = new Padding((int)(10 * scale), (int)(5 * scale), 0, 0), Font = new Font("Segoe UI", 9F) };
            rowTestLlm.Controls.Add(_btnTestLlm);
            rowTestLlm.Controls.Add(_lblLlmTestResult);
            _pnlGlobalParams.Controls.Add(rowTestLlm);

            _chkAutoSummarizeOnOpen = new CheckBox
            {
                Text = Lang.T(StringKeys.SettingsAutoSummarizeOnOpen),
                AutoSize = true,
                Margin = new Padding(0, (int)(8 * scale), 0, 0)
            };
            _pnlGlobalParams.Controls.Add(_chkAutoSummarizeOnOpen);

            cardLlm.Controls.Add(_pnlLlamaContainer);
            cardLlm.Controls.Add(_pnlOllamaContainer);
            cardLlm.Controls.Add(_pnlCloudContainer);
            cardLlm.Controls.Add(_pnlNoAiContainer);
            cardLlm.Controls.Add(_pnlGlobalParams);
            _mainFlow.Controls.Add(cardLlm);

            // ==========================================
            // SECTION 2: FEEDS & CONTENT MANAGEMENT
            // ==========================================
            var cardFeeds = CreateCardPanel(cardW, scale);
            _lblSecFeeds = CreateSectionHeader("📰 " + Lang.T(StringKeys.SettingsSecFeeds), scale);
            cardFeeds.Controls.Add(_lblSecFeeds);

            var rowFeedSettings = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            rowFeedSettings.Controls.Add(CreateInlineNumeric(Lang.T(StringKeys.SettingsFeedInterval), out _numFeedInterval, 2, 360, 15, (int)(70 * scale), scale));
            rowFeedSettings.Controls.Add(CreateInlineNumeric(Lang.T(StringKeys.SettingsMaxArticles), out _numMaxArticles, 10, 500, 50, (int)(80 * scale), scale));
            cardFeeds.Controls.Add(rowFeedSettings);

            var pnlRetentionGroup = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, (int)(8 * scale), 0, 0) };
            var pnlRetentionNumeric = CreateInlineNumeric(Lang.T(StringKeys.SettingsArticleRetention), out _numRetentionDays, 1, 365, 3, (int)(70 * scale), scale);
            if (pnlRetentionNumeric.Controls.Count > 0 && pnlRetentionNumeric.Controls[0] is Label lblRetention)
            {
                _lblRetentionDaysTitle = lblRetention;
            }
            pnlRetentionGroup.Controls.Add(pnlRetentionNumeric);

            var pnlRetentionPresets = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, (int)(4 * scale), 0, 0) };
            pnlRetentionPresets.Controls.Add(CreateSmallPresetBtn("3D", () => _numRetentionDays.Value = 3, scale));
            pnlRetentionPresets.Controls.Add(CreateSmallPresetBtn("7D", () => _numRetentionDays.Value = 7, scale));
            pnlRetentionPresets.Controls.Add(CreateSmallPresetBtn("14D", () => _numRetentionDays.Value = 14, scale));
            pnlRetentionPresets.Controls.Add(CreateSmallPresetBtn("30D", () => _numRetentionDays.Value = 30, scale));
            pnlRetentionGroup.Controls.Add(pnlRetentionPresets);
            cardFeeds.Controls.Add(pnlRetentionGroup);

            _lblRetentionHint = CreateHintLabel(Lang.T(StringKeys.SettingsArticleRetentionHelp), scale);
            cardFeeds.Controls.Add(_lblRetentionHint);

            _chkOnlyUnread = new CheckBox { Text = Lang.T(StringKeys.SettingsOnlyUnread), AutoSize = true, Margin = new Padding(0, (int)(6 * scale), 0, 0) };
            _chkAutoMarkRead = new CheckBox { Text = Lang.T(StringKeys.SettingsAutoMarkRead), AutoSize = true, Margin = new Padding(0, (int)(4 * scale), 0, 0) };
            _chkFetchFullWeb = new CheckBox { Text = Lang.T(StringKeys.SettingsFetchFullWeb), AutoSize = true, Margin = new Padding(0, (int)(4 * scale), 0, 0) };

            cardFeeds.Controls.Add(_chkOnlyUnread);
            cardFeeds.Controls.Add(_chkAutoMarkRead);
            cardFeeds.Controls.Add(_chkFetchFullWeb);
            _mainFlow.Controls.Add(cardFeeds);

            // ==========================================
            // SECTION 3: LANGUAGE & REGION
            // ==========================================
            var cardLang = CreateCardPanel(cardW, scale);
            _lblSecLang = CreateSectionHeader("🌐 " + Lang.T(StringKeys.SettingsSecLanguage), scale);
            cardLang.Controls.Add(_lblSecLang);

            _cboLanguage = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = (int)(220 * scale) };
            foreach (var lang in LanguageManager.Instance.AvailableLanguages)
            {
                _cboLanguage.Items.Add(new ComboBoxItem(lang.Name, lang.Code));
            }
            cardLang.Controls.Add(_cboLanguage);
            _mainFlow.Controls.Add(cardLang);

            // ==========================================
            // SECTION 4: UI & WINDOW SCALING
            // ==========================================
            var cardUi = CreateCardPanel(cardW, scale);
            _lblSecUi = CreateSectionHeader("🖥️ " + Lang.T(StringKeys.SettingsSecUi), scale);
            cardUi.Controls.Add(_lblSecUi);

            _chkCollapseSidebarByDefault = new CheckBox { Text = Lang.T(StringKeys.SettingsCollapseSidebar), AutoSize = true, Margin = new Padding(0, (int)(4 * scale), 0, (int)(8 * scale)) };
            cardUi.Controls.Add(_chkCollapseSidebarByDefault);

            // 1. Window Scaling
            var pnlWindowScale = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, (int)(10 * scale)) };
            var rowScaling = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = Padding.Empty };
            rowScaling.Controls.Add(CreateInlineNumeric(Lang.T(StringKeys.SettingsWidth), out _numWindowWidthScale, 20, 100, 60, (int)(65 * scale), scale));
            rowScaling.Controls.Add(CreateInlineNumeric(Lang.T(StringKeys.SettingsHeight), out _numWindowHeightScale, 20, 100, 56, (int)(65 * scale), scale));

            var rowScalePresets = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, (int)(4 * scale), 0, 0) };
            _btnPresetDef = CreateSmallPresetBtn(Lang.T(StringKeys.SettingsPresetDefault), () => { _numWindowWidthScale.Value = 60; _numWindowHeightScale.Value = 56; }, scale);
            _btnPresetComp = CreateSmallPresetBtn(Lang.T(StringKeys.SettingsPresetCompact), () => { _numWindowWidthScale.Value = 50; _numWindowHeightScale.Value = 50; }, scale);
            _btnPresetLrg = CreateSmallPresetBtn(Lang.T(StringKeys.SettingsPresetLarge), () => { _numWindowWidthScale.Value = 75; _numWindowHeightScale.Value = 70; }, scale);
            rowScalePresets.Controls.Add(_btnPresetDef);
            rowScalePresets.Controls.Add(_btnPresetComp);
            rowScalePresets.Controls.Add(_btnPresetLrg);

            pnlWindowScale.Controls.Add(rowScaling);
            pnlWindowScale.Controls.Add(rowScalePresets);
            cardUi.Controls.Add(pnlWindowScale);

            // 2. Headlines Right Bar (px)
            var pnlHeadlinesWidth = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, (int)(10 * scale)) };
            var rowHeadlinesWidth = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = Padding.Empty };
            rowHeadlinesWidth.Controls.Add(CreateInlineNumeric(Lang.T(StringKeys.SettingsHeadlinesWidth), out _numHeadlinesPaneWidth, 200, 900, 320, (int)(75 * scale), scale));

            var rowWidthPresets = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, (int)(4 * scale), 0, 0) };
            var btnWidth300 = CreateSmallPresetBtn("300px", () => _numHeadlinesPaneWidth.Value = 300, scale);
            var btnWidth320 = CreateSmallPresetBtn("320px", () => _numHeadlinesPaneWidth.Value = 320, scale);
            var btnWidth380 = CreateSmallPresetBtn("380px", () => _numHeadlinesPaneWidth.Value = 380, scale);
            var btnWidth450 = CreateSmallPresetBtn("450px", () => _numHeadlinesPaneWidth.Value = 450, scale);
            rowWidthPresets.Controls.Add(btnWidth300);
            rowWidthPresets.Controls.Add(btnWidth320);
            rowWidthPresets.Controls.Add(btnWidth380);
            rowWidthPresets.Controls.Add(btnWidth450);

            pnlHeadlinesWidth.Controls.Add(rowHeadlinesWidth);
            pnlHeadlinesWidth.Controls.Add(rowWidthPresets);
            cardUi.Controls.Add(pnlHeadlinesWidth);

            // 3. AI Executive Summary Height (px)
            var pnlAiSummaryHeight = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, (int)(10 * scale)) };
            var rowAiSummaryHeight = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = Padding.Empty };
            var pnlAiSummaryNum = CreateInlineNumeric(Lang.T(StringKeys.SettingsAiSummaryHeight), out _numAiSummaryHeight, 80, 800, 200, (int)(75 * scale), scale);
            if (pnlAiSummaryNum.Controls.Count > 0 && pnlAiSummaryNum.Controls[0] is Label lblSummaryH)
            {
                _lblAiSummaryHeightTitle = lblSummaryH;
            }
            rowAiSummaryHeight.Controls.Add(pnlAiSummaryNum);

            var rowHeightPresets = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, (int)(4 * scale), 0, 0) };
            var btnHeight160 = CreateSmallPresetBtn("160px", () => _numAiSummaryHeight.Value = 160, scale);
            var btnHeight200 = CreateSmallPresetBtn("200px", () => _numAiSummaryHeight.Value = 200, scale);
            var btnHeight260 = CreateSmallPresetBtn("260px", () => _numAiSummaryHeight.Value = 260, scale);
            var btnHeight340 = CreateSmallPresetBtn("340px", () => _numAiSummaryHeight.Value = 340, scale);
            rowHeightPresets.Controls.Add(btnHeight160);
            rowHeightPresets.Controls.Add(btnHeight200);
            rowHeightPresets.Controls.Add(btnHeight260);
            rowHeightPresets.Controls.Add(btnHeight340);

            pnlAiSummaryHeight.Controls.Add(rowAiSummaryHeight);
            pnlAiSummaryHeight.Controls.Add(rowHeightPresets);
            cardUi.Controls.Add(pnlAiSummaryHeight);

            _btnCreateShortcuts = new Button { Text = "🔗 " + Lang.T(StringKeys.SettingsCreateShortcuts), AutoSize = true, FlatStyle = FlatStyle.System, Cursor = Cursors.Hand, Margin = new Padding(0, (int)(10 * scale), 0, 0) };
            _btnCreateShortcuts.Click += (s, e) =>
            {
                ShortcutService.CreateShortcuts();
                MessageBox.Show(Lang.T(StringKeys.SettingsShortcutsCreated), "Shortcuts", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            cardUi.Controls.Add(_btnCreateShortcuts);
            _mainFlow.Controls.Add(cardUi);

            // ==========================================
            // SECTION 5: RECOMMENDATIONS & LOCAL TELEMETRY
            // ==========================================
            _cardRecommendations = CreateCardPanel(cardW, scale);
            _lblSecRecommendations = CreateSectionHeader("✨ " + Lang.T(StringKeys.SettingsSecRecommendations), scale);
            _cardRecommendations.Controls.Add(_lblSecRecommendations);

            _chkEnableRecommendations = new CheckBox
            {
                Text = Lang.T(StringKeys.SettingsEnableRecommendations),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(4 * scale))
            };
            _cardRecommendations.Controls.Add(_chkEnableRecommendations);

            _lblRecommendationsHelp = CreateHintLabel(Lang.T(StringKeys.SettingsRecommendationsHelp), scale);
            _lblRecommendationsHelp.MaximumSize = new Size(cardW - (int)(32 * scale), 0);
            _cardRecommendations.Controls.Add(_lblRecommendationsHelp);

            _lblRecommendationBalanceTitle = CreateFieldLabel(Lang.T(StringKeys.SettingsRecommendationBalance), scale);
            _cardRecommendations.Controls.Add(_lblRecommendationBalanceTitle);

            _cboRecommendationBalance = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = (int)(340 * scale),
                Margin = new Padding(0, 0, 0, (int)(6 * scale))
            };
            PopulateRecommendationBalanceCombo(RecommendationBalanceModes.Balanced);
            _cardRecommendations.Controls.Add(_cboRecommendationBalance);

            _chkPrioritizeUnread = new CheckBox
            {
                Text = Lang.T(StringKeys.SettingsRecommendPrioritizeUnread),
                AutoSize = true,
                Margin = new Padding(0, (int)(4 * scale), 0, 0)
            };
            _chkDiversityGuard = new CheckBox
            {
                Text = Lang.T(StringKeys.SettingsRecommendDiversityGuard),
                AutoSize = true,
                Margin = new Padding(0, (int)(4 * scale), 0, (int)(10 * scale))
            };
            _cardRecommendations.Controls.Add(_chkPrioritizeUnread);
            _cardRecommendations.Controls.Add(_chkDiversityGuard);

            _chkEnableRecommendations.CheckedChanged += (s, e) => UpdateRecommendationControlsEnabledState();

            _chkEnableTelemetry = new CheckBox
            {
                Text = Lang.T(StringKeys.SettingsEnableTelemetry),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Margin = new Padding(0, (int)(6 * scale), 0, (int)(4 * scale))
            };
            _cardRecommendations.Controls.Add(_chkEnableTelemetry);

            _lblTelemetryHelp = CreateHintLabel(Lang.T(StringKeys.SettingsTelemetryHelp), scale);
            _lblTelemetryHelp.MaximumSize = new Size(cardW - (int)(32 * scale), 0);
            _cardRecommendations.Controls.Add(_lblTelemetryHelp);

            var pnlTelemetryRetention = CreateInlineNumeric(
                Lang.T(StringKeys.SettingsTelemetryRetention),
                out _numTelemetryRetentionDays,
                7, 3650, 365, (int)(80 * scale), scale);
            pnlTelemetryRetention.Margin = new Padding(0, (int)(6 * scale), 0, (int)(6 * scale));
            if (pnlTelemetryRetention.Controls.Count > 0 && pnlTelemetryRetention.Controls[0] is Label lblTelRet)
            {
                _lblTelemetryRetentionTitle = lblTelRet;
            }
            _cardRecommendations.Controls.Add(pnlTelemetryRetention);

            _lblRecommendProfileStats = new Label
            {
                Text = string.Empty,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(45, 70, 105),
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(2 * scale)),
                UseMnemonic = false
            };
            _cardRecommendations.Controls.Add(_lblRecommendProfileStats);

            _lblTelemetryStats = new Label
            {
                Text = Lang.T(StringKeys.SettingsTelemetryStatsEmpty),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(70, 75, 85),
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(8 * scale)),
                UseMnemonic = false
            };
            _cardRecommendations.Controls.Add(_lblTelemetryStats);

            _btnClearTelemetry = new Button
            {
                Text = "🗑 " + Lang.T(StringKeys.SettingsTelemetryClearBtn),
                AutoSize = true,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(2 * scale))
            };
            _btnClearTelemetry.Click += (s, e) =>
            {
                if (_telemetryService == null) return;
                var res = MessageBox.Show(
                    this,
                    Lang.T(StringKeys.SettingsTelemetryClearConfirm),
                    Lang.T(StringKeys.SettingsSecRecommendations),
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (res == DialogResult.Yes)
                {
                    _telemetryService.ClearAllTelemetryData();
                    UpdateTelemetryStatsLabel();
                    MessageBox.Show(this, Lang.T(StringKeys.SettingsTelemetryClearedNotice), Lang.T(StringKeys.SettingsSecRecommendations), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };
            _cardRecommendations.Controls.Add(_btnClearTelemetry);

            _mainFlow.Controls.Add(_cardRecommendations);

            // ==========================================
            // SECTION 5B: COMPANION CLI (knews)
            // ==========================================
            _cardCli = CreateCardPanel(cardW, scale);
            _lblSecCli = CreateSectionHeader("⌨️ " + Lang.T(StringKeys.SettingsSecCli), scale);
            _cardCli.Controls.Add(_lblSecCli);

            _lblCliHelp = CreateHintLabel(Lang.T(StringKeys.SettingsCliHelp), scale);
            _lblCliHelp.MaximumSize = new Size(cardW - (int)(32 * scale), 0);
            _cardCli.Controls.Add(_lblCliHelp);

            _lblCliStatus = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(45, 55, 72),
                Margin = new Padding(0, (int)(4 * scale), 0, (int)(8 * scale)),
                UseMnemonic = false
            };
            _cardCli.Controls.Add(_lblCliStatus);

            var pnlCliBtns = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, (int)(4 * scale))
            };

            _btnCliInstallOrUpdate = CreatePillButton(Lang.T(StringKeys.SettingsCliInstallBtn), scale);
            _btnCliInstallOrUpdate.Click += async (s, e) => await OnCliInstallOrUpdateClick();

            _btnCliUninstall = CreatePillButton(Lang.T(StringKeys.SettingsCliUninstallBtn), scale);
            _btnCliUninstall.Click += (s, e) => OnCliUninstallClick();

            _btnCliAddPath = CreatePillButton(Lang.T(StringKeys.SettingsCliAddPathBtn), scale);
            _btnCliAddPath.Click += (s, e) => OnCliAddPathClick();

            _btnCliCopySkill = CreatePillButton(Lang.T(StringKeys.SettingsCliCopySkillBtn), scale);
            _btnCliCopySkill.Click += (s, e) => OnCliCopySkillClick();

            pnlCliBtns.Controls.Add(_btnCliInstallOrUpdate);
            pnlCliBtns.Controls.Add(_btnCliUninstall);
            pnlCliBtns.Controls.Add(_btnCliAddPath);
            pnlCliBtns.Controls.Add(_btnCliCopySkill);
            _cardCli.Controls.Add(pnlCliBtns);

            _lblCliActionResult = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(cardW - (int)(32 * scale), 0),
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(80, 80, 80),
                Margin = new Padding(0, (int)(4 * scale), 0, 0),
                UseMnemonic = false
            };
            _cardCli.Controls.Add(_lblCliActionResult);
            _mainFlow.Controls.Add(_cardCli);

            // ==========================================
            // SECTION 6: SYSTEM PROMPT
            // ==========================================
            var cardPrompt = CreateCardPanel(cardW, scale);
            _lblSecPrompt = CreateSectionHeader("🧠 " + Lang.T(StringKeys.SettingsSecPrompt), scale);
            cardPrompt.Controls.Add(_lblSecPrompt);

            _txtPrompt = new TextBox
            {
                Multiline = true,
                Width = cardW - (int)(32 * scale),
                Height = (int)(140 * scale),
                Font = new Font("Segoe UI", 9F),
                ScrollBars = ScrollBars.Vertical
            };
            cardPrompt.Controls.Add(_txtPrompt);

            _btnResetPrompt = new Button
            {
                Text = Lang.T(StringKeys.SettingsResetPrompt),
                AutoSize = true,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, (int)(6 * scale), 0, (int)(4 * scale))
            };
            _btnResetPrompt.Click += (s, e) => _txtPrompt.Text = AppSettings.CreateDefault().SystemPrompt;
            cardPrompt.Controls.Add(_btnResetPrompt);
            _mainFlow.Controls.Add(cardPrompt);

            // ==========================================
            // SECTION 6B: ASK MORE SYSTEM PROMPT
            // ==========================================
            var cardAskMorePrompt = CreateCardPanel(cardW, scale);
            _lblSecAskMorePrompt = CreateSectionHeader("💬 " + Lang.T(StringKeys.SettingsSecAskMorePrompt), scale);
            cardAskMorePrompt.Controls.Add(_lblSecAskMorePrompt);

            _lblAskMorePromptDesc = CreateHintLabel(Lang.T(StringKeys.SettingsAskMorePromptDesc), scale);
            _lblAskMorePromptDesc.MaximumSize = new Size(cardW - (int)(32 * scale), 0);
            cardAskMorePrompt.Controls.Add(_lblAskMorePromptDesc);

            _txtAskMorePrompt = new TextBox
            {
                Multiline = true,
                Width = cardW - (int)(32 * scale),
                Height = (int)(130 * scale),
                Font = new Font("Segoe UI", 9F),
                ScrollBars = ScrollBars.Vertical
            };
            cardAskMorePrompt.Controls.Add(_txtAskMorePrompt);

            _btnResetAskMorePrompt = new Button
            {
                Text = Lang.T(StringKeys.SettingsResetAskMorePrompt),
                AutoSize = true,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, (int)(6 * scale), 0, (int)(4 * scale))
            };
            _btnResetAskMorePrompt.Click += (s, e) => _txtAskMorePrompt.Text = AppSettings.CreateDefault().AskMoreSystemPrompt;
            cardAskMorePrompt.Controls.Add(_btnResetAskMorePrompt);
            _mainFlow.Controls.Add(cardAskMorePrompt);

            // Responsive Card Resizing
            scrollPanel.Resize += (s, e) =>
            {
                int newW = Math.Max((int)(500 * scale), Math.Min((int)(820 * scale), scrollPanel.ClientSize.Width - (int)(32 * scale)));
                _currentCardW = newW;
                cardLlm.Width = newW;
                cardFeeds.Width = newW;
                cardLang.Width = newW;
                cardUi.Width = newW;
                _cardRecommendations.Width = newW;
                _lblRecommendationsHelp.MaximumSize = new Size(newW - (int)(32 * scale), 0);
                _lblTelemetryHelp.MaximumSize = new Size(newW - (int)(32 * scale), 0);
                _cardCli.Width = newW;
                _lblCliHelp.MaximumSize = new Size(newW - (int)(32 * scale), 0);
                _lblCliActionResult.MaximumSize = new Size(newW - (int)(32 * scale), 0);
                cardPrompt.Width = newW;
                _txtPrompt.Width = newW - (int)(32 * scale);
                cardAskMorePrompt.Width = newW;
                _lblAskMorePromptDesc.MaximumSize = new Size(newW - (int)(32 * scale), 0);
                _txtAskMorePrompt.Width = newW - (int)(32 * scale);
            };

            // ==========================================
            // BOTTOM ACTION BUTTONS
            // ==========================================
            var pnlBottom = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0, (int)(8 * scale), 0, (int)(24 * scale))
            };

            _btnSave = new Button
            {
                Text = "💾 " + Lang.T(StringKeys.SettingsSave),
                AutoSize = true,
                FlatStyle = FlatStyle.System,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Padding = new Padding((int)(12 * scale), (int)(6 * scale), (int)(12 * scale), (int)(6 * scale))
            };
            _btnSave.Click += OnSaveSettingsClick;

            _btnReset = new Button
            {
                Text = "↩ " + Lang.T(StringKeys.SettingsReset),
                AutoSize = true,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand,
                Padding = new Padding((int)(10 * scale), (int)(6 * scale), (int)(10 * scale), (int)(6 * scale)),
                Margin = new Padding((int)(10 * scale), 0, 0, 0)
            };
            _btnReset.Click += (s, e) => LoadSettings();

            pnlBottom.Controls.Add(_btnSave);
            pnlBottom.Controls.Add(_btnReset);
            _mainFlow.Controls.Add(pnlBottom);

            scrollPanel.Controls.Add(_mainFlow);
            this.Controls.Add(scrollPanel);
        }

        private FlowLayoutPanel CreateCardPanel(int width, float scale)
        {
            var pnl = new FlowLayoutPanel
            {
                Width = width,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.White,
                Padding = new Padding((int)(16 * scale), (int)(14 * scale), (int)(16 * scale), (int)(14 * scale)),
                Margin = new Padding(0, 0, 0, (int)(14 * scale))
            };

            pnl.Paint += (s, e) =>
            {
                using var p = new Pen(Color.FromArgb(222, 226, 230), 1);
                e.Graphics.DrawRectangle(p, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };

            return pnl;
        }

        private Label CreateSectionHeader(string text, float scale)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = Color.FromArgb(25, 25, 25),
                Margin = new Padding(0, 0, 0, (int)(10 * scale)),
                UseMnemonic = false
            };
        }

        private Label CreateFieldLabel(string text, float scale)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(60, 60, 60),
                Margin = new Padding(0, (int)(8 * scale), 0, (int)(3 * scale)),
                UseMnemonic = false
            };
        }

        private Label CreateHintLabel(string text, float scale)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Italic),
                ForeColor = Color.FromArgb(120, 120, 120),
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(6 * scale)),
                UseMnemonic = false
            };
        }

        private Button CreatePillButton(string text, float scale)
        {
            return new Button
            {
                Text = text,
                AutoSize = true,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9F),
                Padding = new Padding((int)(8 * scale), (int)(4 * scale), (int)(8 * scale), (int)(4 * scale)),
                Margin = new Padding(0, 0, (int)(6 * scale), 0)
            };
        }

        private Button CreateSmallPresetBtn(string text, Action onClick, float scale)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 8.5F),
                Margin = new Padding(0, 0, (int)(6 * scale), 0)
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        private FlowLayoutPanel CreateInlineNumeric(string label, out NumericUpDown num, decimal min, decimal max, decimal def, int width, float scale, decimal step = 1, int decimals = 0)
        {
            var pnl = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0, 0, (int)(16 * scale), 0)
            };
            var lbl = new Label { Text = label, AutoSize = true, Font = new Font("Segoe UI", 8.5F), ForeColor = Color.FromArgb(70, 70, 70), UseMnemonic = false };
            num = new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = def,
                Width = width,
                Increment = step,
                DecimalPlaces = decimals
            };
            pnl.Controls.Add(lbl);
            pnl.Controls.Add(num);
            return pnl;
        }

        public void UpdateBatteryNotice()
        {
            bool onBattery = AppSettings.IsRunningOnBattery();
            if (onBattery)
            {
                _lblBatteryStatusBadge.Text = Lang.T(StringKeys.SettingsBatteryActiveBadge);
                _lblBatteryStatusBadge.ForeColor = Color.FromArgb(210, 100, 20);
            }
            else
            {
                _lblBatteryStatusBadge.Text = Lang.T(StringKeys.SettingsBatteryAcBadge);
                _lblBatteryStatusBadge.ForeColor = Color.FromArgb(46, 175, 75);
            }
        }

        private void SelectBackend(string backend)
        {
            _selectedAiBackend = backend;

            _btnBackendLlama.Font = new Font(_btnBackendLlama.Font, backend == "LlamaCpp" ? FontStyle.Bold : FontStyle.Regular);
            _btnBackendOllama.Font = new Font(_btnBackendOllama.Font, backend == "Ollama" ? FontStyle.Bold : FontStyle.Regular);
            _btnBackendCloud.Font = new Font(_btnBackendCloud.Font, backend == "Cloud" ? FontStyle.Bold : FontStyle.Regular);
            _btnBackendNoAi.Font = new Font(_btnBackendNoAi.Font, (backend == "None" || backend == "Disabled") ? FontStyle.Bold : FontStyle.Regular);

            _pnlLlamaContainer.Visible = (backend == "LlamaCpp");
            _pnlOllamaContainer.Visible = (backend == "Ollama");
            _pnlCloudContainer.Visible = (backend == "Cloud");
            _pnlNoAiContainer.Visible = (backend == "None" || backend == "Disabled");
            _pnlGlobalParams.Visible = (backend != "None" && backend != "Disabled");
            if (_pnlBattery != null)
            {
                _pnlBattery.Visible = (backend == "LlamaCpp" || backend == "Ollama");
            }
        }

        private void OnBrowseModelClick(object? sender, EventArgs e)
        {
            using var ofd = new OpenFileDialog
            {
                Filter = "GGUF Model Files (*.gguf)|*.gguf|All Files (*.*)|*.*",
                Title = "Select GGUF Model File"
            };

            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                _txtModelPath.Text = ofd.FileName;
            }
        }

        private void OnCloudPresetChanged(object? sender, EventArgs e)
        {
            if (_isPopulatingPreset) return;

            string preset = _cboCloudPreset.SelectedItem?.ToString() ?? "";
            if (preset == "OpenAI")
            {
                _txtCloudUrl.Text = "https://api.openai.com/v1/chat/completions";
                _txtCloudModel.Text = "gpt-4o-mini";
            }
            else if (preset == "Gemini")
            {
                _txtCloudUrl.Text = "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions";
                _txtCloudModel.Text = "gemini-2.5-flash";
            }
            else if (preset == "Groq")
            {
                _txtCloudUrl.Text = "https://api.groq.com/openai/v1/chat/completions";
                _txtCloudModel.Text = "llama-3.3-70b-versatile";
            }
            else if (preset == "OpenRouter")
            {
                _txtCloudUrl.Text = "https://openrouter.ai/api/v1/chat/completions";
                _txtCloudModel.Text = "anthropic/claude-3.5-sonnet";
            }
        }

        private async Task OnTestLlmClick()
        {
            _btnTestLlm.Enabled = false;
            _lblLlmTestResult.ForeColor = Color.FromArgb(0, 102, 204);
            _lblLlmTestResult.Text = "Testing connection...";

            var tempSettings = new AppSettings
            {
                AiBackend = _selectedAiBackend,
                LlamaServerUrl = $"http://127.0.0.1:{(int)_numPort.Value}/v1/chat/completions",
                LlamaModelPath = _txtModelPath.Text.Trim(),
                OllamaServerUrl = _txtOllamaUrl.Text.Trim(),
                OllamaModelName = _txtOllamaModel.Text.Trim(),
                CloudApiUrl = _txtCloudUrl.Text.Trim(),
                CloudApiKey = _txtCloudApiKey.Text.Trim(),
                CloudModelName = _txtCloudModel.Text.Trim()
            };

            _logger.Report($"Testing LLM connection for backend '{tempSettings.AiBackend}' (Model: '{tempSettings.GetEffectiveModelName()}')...");

            var sw = Stopwatch.StartNew();
            bool ok = await _llmService.TestConnectionAsync(tempSettings);
            sw.Stop();

            if (ok)
            {
                _lblLlmTestResult.ForeColor = Color.FromArgb(46, 175, 75);
                _lblLlmTestResult.Text = Lang.Format(StringKeys.SettingsTestLlmSuccess, sw.ElapsedMilliseconds, tempSettings.GetEffectiveModelName());
                _logger.Report($"LLM connection test SUCCESS ({sw.ElapsedMilliseconds}ms). Response verified.");
            }
            else
            {
                _lblLlmTestResult.ForeColor = Color.FromArgb(200, 50, 50);
                _lblLlmTestResult.Text = Lang.Format(StringKeys.SettingsTestLlmFailed, "Server not reachable or invalid model name/key.");
                _logger.Report("LLM connection test FAILED: Server not reachable or invalid model name/key.");
            }

            _btnTestLlm.Enabled = true;
        }

        public void LoadSettings()
        {
            var s = _configService.Settings;

            SelectBackend(s.AiBackend);
            _chkDisableAiOnBattery.Checked = s.DisableAiOnBattery;

            _txtModelPath.Text = s.LlamaModelPath;
            _numPort.Value = Math.Clamp(s.LlamaServerPort, _numPort.Minimum, _numPort.Maximum);
            _numGpuLayers.Value = Math.Clamp(s.LlamaGpuLayers, _numGpuLayers.Minimum, _numGpuLayers.Maximum);
            _numContextSize.Value = Math.Clamp(s.LlamaContextSize, _numContextSize.Minimum, _numContextSize.Maximum);
            _chkAutoStart.Checked = s.AutoStartLlamaServer;
            _chkPreloadOnStartup.Checked = s.PreloadModelOnStartup;
            _chkSkipPreloadIfSummarized.Checked = s.SkipPreloadIfAllSummarized;
            _chkSkipPreloadIfSummarized.Enabled = s.PreloadModelOnStartup;
            _chkKeepModelInVram.Checked = s.KeepModelInVram;

            _txtOllamaUrl.Text = s.OllamaServerUrl;
            _txtOllamaModel.Text = s.OllamaModelName;

            _txtCloudUrl.Text = s.CloudApiUrl;
            _txtCloudApiKey.Text = s.CloudApiKey;
            _txtCloudModel.Text = s.CloudModelName;

            _isPopulatingPreset = true;
            try
            {
                if (s.CloudApiUrl.Contains("googleapis.com", StringComparison.OrdinalIgnoreCase) ||
                    s.CloudModelName.Contains("gemini", StringComparison.OrdinalIgnoreCase))
                {
                    _cboCloudPreset.SelectedItem = "Gemini";
                }
                else if (s.CloudApiUrl.Contains("api.openai.com", StringComparison.OrdinalIgnoreCase))
                {
                    _cboCloudPreset.SelectedItem = "OpenAI";
                }
                else if (s.CloudApiUrl.Contains("groq.com", StringComparison.OrdinalIgnoreCase))
                {
                    _cboCloudPreset.SelectedItem = "Groq";
                }
                else if (s.CloudApiUrl.Contains("openrouter.ai", StringComparison.OrdinalIgnoreCase))
                {
                    _cboCloudPreset.SelectedItem = "OpenRouter";
                }
                else
                {
                    _cboCloudPreset.SelectedItem = "Custom";
                }
            }
            finally
            {
                _isPopulatingPreset = false;
            }

            _numTemperature.Value = Math.Clamp((decimal)s.Temperature, _numTemperature.Minimum, _numTemperature.Maximum);
            _numMaxTokens.Value = Math.Clamp(s.MaxTokens, _numMaxTokens.Minimum, _numMaxTokens.Maximum);
            _numBatchSummarizeSize.Value = Math.Clamp(s.BatchSummarizeSize, _numBatchSummarizeSize.Minimum, _numBatchSummarizeSize.Maximum);

            if (s.MaxSummaryArticleChars <= 0)
            {
                _chkUnlimitedArticleChars.Checked = true;
                _numMaxSummaryChars.Value = 0;
            }
            else
            {
                _chkUnlimitedArticleChars.Checked = false;
                _numMaxSummaryChars.Value = Math.Clamp(s.MaxSummaryArticleChars, _numMaxSummaryChars.Minimum, _numMaxSummaryChars.Maximum);
            }

            _numFeedInterval.Value = Math.Clamp(s.FeedRefreshIntervalMinutes, _numFeedInterval.Minimum, _numFeedInterval.Maximum);
            _numMaxArticles.Value = Math.Clamp(s.MaxArticlesPerFeed, _numMaxArticles.Minimum, _numMaxArticles.Maximum);
            _numRetentionDays.Value = Math.Clamp(s.ArticleRetentionDays, _numRetentionDays.Minimum, _numRetentionDays.Maximum);
            _chkOnlyUnread.Checked = s.OnlyUnread;
            _chkAutoMarkRead.Checked = s.AutoMarkAsRead;
            _chkFetchFullWeb.Checked = s.AutoFetchFullWebContent;
            _chkAutoSummarizeOnOpen.Checked = s.AutoSummarizeOnOpen;

            // Recommendations & Local Telemetry load
            _chkEnableRecommendations.Checked = s.EnableRecommendations;
            PopulateRecommendationBalanceCombo(RecommendationBalanceModes.Normalize(s.RecommendationBalance));
            _chkPrioritizeUnread.Checked = s.RecommendationPrioritizeUnread;
            _chkDiversityGuard.Checked = s.RecommendationDiversityGuard;
            UpdateRecommendationControlsEnabledState();

            for (int i = 0; i < _cboLanguage.Items.Count; i++)
            {
                if (_cboLanguage.Items[i] is ComboBoxItem item && string.Equals(item.Value, s.Language, StringComparison.OrdinalIgnoreCase))
                {
                    _cboLanguage.SelectedIndex = i;
                    break;
                }
            }

            _chkCollapseSidebarByDefault.Checked = s.CollapseSidebarByDefault;
            _numWindowWidthScale.Value = Math.Clamp((decimal)Math.Round(s.WindowWidthScale * 100), 20, 100);
            _numWindowHeightScale.Value = Math.Clamp((decimal)Math.Round(s.WindowHeightScale * 100), 20, 100);
            _numHeadlinesPaneWidth.Value = Math.Clamp(s.HeadlinesPaneWidth, _numHeadlinesPaneWidth.Minimum, _numHeadlinesPaneWidth.Maximum);
            _numAiSummaryHeight.Value = Math.Clamp(s.AiSummaryPaneHeight, _numAiSummaryHeight.Minimum, _numAiSummaryHeight.Maximum);

            _txtPrompt.Text = s.SystemPrompt;
            _txtAskMorePrompt.Text = s.AskMoreSystemPrompt;
            _lblLlmTestResult.Text = "";

            if (_chkEnableTelemetry != null) _chkEnableTelemetry.Checked = s.EnableLocalTelemetry;
            if (_numTelemetryRetentionDays != null)
            {
                _numTelemetryRetentionDays.Value = Math.Clamp(s.TelemetryRetentionDays, _numTelemetryRetentionDays.Minimum, _numTelemetryRetentionDays.Maximum);
            }
            UpdateTelemetryStatsLabel();
            UpdateCliStatusUi();

            UpdateBatteryNotice();
        }

        private void OnSaveSettingsClick(object? sender, EventArgs e)
        {
            var s = _configService.Settings;

            s.AiBackend = _selectedAiBackend;
            s.DisableAiOnBattery = _chkDisableAiOnBattery.Checked;

            s.LlamaModelPath = _txtModelPath.Text.Trim();
            s.LlamaServerPort = (int)_numPort.Value;
            s.LlamaGpuLayers = (int)_numGpuLayers.Value;
            s.LlamaContextSize = (int)_numContextSize.Value;
            s.LlamaServerUrl = $"http://127.0.0.1:{s.LlamaServerPort}/v1/chat/completions";
            s.AutoStartLlamaServer = _chkAutoStart.Checked;
            s.PreloadModelOnStartup = _chkPreloadOnStartup.Checked;
            s.SkipPreloadIfAllSummarized = _chkSkipPreloadIfSummarized.Checked;
            s.KeepModelInVram = _chkKeepModelInVram.Checked;
            s.InstantVramUnload = !_chkKeepModelInVram.Checked;

            if (!s.KeepModelInVram && _llamaManager != null && _llamaManager.IsRunning)
            {
                _llamaManager.Stop(_logger);
            }

            s.OllamaServerUrl = _txtOllamaUrl.Text.Trim();
            s.OllamaModelName = _txtOllamaModel.Text.Trim();

            s.CloudApiUrl = _txtCloudUrl.Text.Trim();
            s.CloudApiKey = _txtCloudApiKey.Text.Trim();
            s.CloudModelName = _txtCloudModel.Text.Trim();

            s.Temperature = (double)_numTemperature.Value;
            s.MaxTokens = (int)_numMaxTokens.Value;
            s.BatchSummarizeSize = (int)_numBatchSummarizeSize.Value;
            s.MaxSummaryArticleChars = _chkUnlimitedArticleChars.Checked ? 0 : (int)_numMaxSummaryChars.Value;

            s.FeedRefreshIntervalMinutes = (int)_numFeedInterval.Value;
            s.MaxArticlesPerFeed = (int)_numMaxArticles.Value;
            s.ArticleRetentionDays = (int)_numRetentionDays.Value;
            s.OnlyUnread = _chkOnlyUnread.Checked;
            s.AutoMarkAsRead = _chkAutoMarkRead.Checked;
            s.AutoFetchFullWebContent = _chkFetchFullWeb.Checked;
            s.AutoSummarizeOnOpen = _chkAutoSummarizeOnOpen.Checked;

            // Recommendations save
            s.EnableRecommendations = _chkEnableRecommendations.Checked;
            s.RecommendationBalance = (_cboRecommendationBalance.SelectedItem is ComboBoxItem balItem)
                ? balItem.Value
                : RecommendationBalanceModes.Balanced;
            s.RecommendationPrioritizeUnread = _chkPrioritizeUnread.Checked;
            s.RecommendationDiversityGuard = _chkDiversityGuard.Checked;
            if (!s.EnableRecommendations &&
                string.Equals(s.HeadlineSortOrder, nameof(HeadlineSortMode.Recommended), StringComparison.OrdinalIgnoreCase))
            {
                s.HeadlineSortOrder = nameof(HeadlineSortMode.DateDesc);
            }

            if (_cboLanguage.SelectedItem is ComboBoxItem item)
            {
                s.Language = item.Value;
                LanguageManager.Instance.SetLanguage(item.Value);
            }

            s.CollapseSidebarByDefault = _chkCollapseSidebarByDefault.Checked;
            s.WindowWidthScale = (double)(_numWindowWidthScale.Value / 100M);
            s.WindowHeightScale = (double)(_numWindowHeightScale.Value / 100M);
            s.HeadlinesPaneWidth = (int)_numHeadlinesPaneWidth.Value;
            s.AiSummaryPaneHeight = (int)_numAiSummaryHeight.Value;

            s.SystemPrompt = _txtPrompt.Text.Trim();
            s.AskMoreSystemPrompt = _txtAskMorePrompt.Text.Trim();

            if (_chkEnableTelemetry != null) s.EnableLocalTelemetry = _chkEnableTelemetry.Checked;
            if (_numTelemetryRetentionDays != null) s.TelemetryRetentionDays = (int)_numTelemetryRetentionDays.Value;

            _configService.SaveConfig(s);
            UpdateTelemetryStatsLabel();
            _logger.Report($"Settings saved successfully (AI Backend: {s.AiBackend}, Interval: {s.FeedRefreshIntervalMinutes}m, MaxArticles: {s.MaxArticlesPerFeed}, Retention: {s.ArticleRetentionDays}d, Recommendations: {s.EnableRecommendations}/{s.RecommendationBalance}, Telemetry: {s.EnableLocalTelemetry}).");
            SettingsSaved?.Invoke();

            MessageBox.Show(Lang.T(StringKeys.SettingsSavedNotice), "Settings Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void PopulateRecommendationBalanceCombo(string selectedBalance)
        {
            if (_cboRecommendationBalance == null) return;
            string normalized = RecommendationBalanceModes.Normalize(selectedBalance);

            _cboRecommendationBalance.Items.Clear();
            _cboRecommendationBalance.Items.Add(new ComboBoxItem(Lang.T(StringKeys.SettingsBalanceFocused), RecommendationBalanceModes.Focused));
            _cboRecommendationBalance.Items.Add(new ComboBoxItem(Lang.T(StringKeys.SettingsBalanceBalanced), RecommendationBalanceModes.Balanced));
            _cboRecommendationBalance.Items.Add(new ComboBoxItem(Lang.T(StringKeys.SettingsBalanceExploratory), RecommendationBalanceModes.Exploratory));

            for (int i = 0; i < _cboRecommendationBalance.Items.Count; i++)
            {
                if (_cboRecommendationBalance.Items[i] is ComboBoxItem item &&
                    string.Equals(item.Value, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    _cboRecommendationBalance.SelectedIndex = i;
                    return;
                }
            }
            _cboRecommendationBalance.SelectedIndex = 1;
        }

        private void UpdateRecommendationControlsEnabledState()
        {
            bool enabled = _chkEnableRecommendations != null && _chkEnableRecommendations.Checked;
            if (_lblRecommendationBalanceTitle != null) _lblRecommendationBalanceTitle.Enabled = enabled;
            if (_cboRecommendationBalance != null) _cboRecommendationBalance.Enabled = enabled;
            if (_chkPrioritizeUnread != null) _chkPrioritizeUnread.Enabled = enabled;
            if (_chkDiversityGuard != null) _chkDiversityGuard.Enabled = enabled;
        }

        public void ApplyLocalization()
        {
            _lblSecLlm.Text = "🤖 " + Lang.T(StringKeys.SettingsSecLlm);
            _lblSecFeeds.Text = "📰 " + Lang.T(StringKeys.SettingsSecFeeds);
            _lblSecLang.Text = "🌐 " + Lang.T(StringKeys.SettingsSecLanguage);
            _lblSecUi.Text = "🖥️ " + Lang.T(StringKeys.SettingsSecUi);

            if (_lblSecRecommendations != null) _lblSecRecommendations.Text = "✨ " + Lang.T(StringKeys.SettingsSecRecommendations);
            if (_chkEnableRecommendations != null) _chkEnableRecommendations.Text = Lang.T(StringKeys.SettingsEnableRecommendations);
            if (_lblRecommendationsHelp != null) _lblRecommendationsHelp.Text = Lang.T(StringKeys.SettingsRecommendationsHelp);
            if (_lblRecommendationBalanceTitle != null) _lblRecommendationBalanceTitle.Text = Lang.T(StringKeys.SettingsRecommendationBalance);
            if (_cboRecommendationBalance != null)
            {
                string currentBal = (_cboRecommendationBalance.SelectedItem as ComboBoxItem)?.Value ?? RecommendationBalanceModes.Balanced;
                PopulateRecommendationBalanceCombo(currentBal);
            }
            if (_chkPrioritizeUnread != null) _chkPrioritizeUnread.Text = Lang.T(StringKeys.SettingsRecommendPrioritizeUnread);
            if (_chkDiversityGuard != null) _chkDiversityGuard.Text = Lang.T(StringKeys.SettingsRecommendDiversityGuard);

            _lblSecPrompt.Text = "🧠 " + Lang.T(StringKeys.SettingsSecPrompt);
            if (_lblSecAskMorePrompt != null) _lblSecAskMorePrompt.Text = "💬 " + Lang.T(StringKeys.SettingsSecAskMorePrompt);
            if (_lblAskMorePromptDesc != null) _lblAskMorePromptDesc.Text = Lang.T(StringKeys.SettingsAskMorePromptDesc);

            _btnBackendLlama.Text = Lang.T(StringKeys.SettingsBackendLlama);
            _btnBackendOllama.Text = Lang.T(StringKeys.SettingsBackendOllama);
            _btnBackendCloud.Text = Lang.T(StringKeys.SettingsBackendCloud);
            _btnBackendNoAi.Text = Lang.T(StringKeys.SettingsBackendNoAi);
            _chkDisableAiOnBattery.Text = Lang.T(StringKeys.SettingsBatteryDesc);
            _btnBrowseModel.Text = Lang.T(StringKeys.SettingsBrowse);
            _chkAutoStart.Text = Lang.T(StringKeys.SettingsAutoStart);
            _chkPreloadOnStartup.Text = Lang.T(StringKeys.SettingsPreloadOnStartup);
            _chkSkipPreloadIfSummarized.Text = Lang.T(StringKeys.SettingsSkipPreloadIfSummarized);
            _chkKeepModelInVram.Text = Lang.T(StringKeys.SettingsKeepModelInVram);
            _btnTestLlm.Text = "⚡ " + Lang.T(StringKeys.SettingsTestLlm);
            _chkOnlyUnread.Text = Lang.T(StringKeys.SettingsOnlyUnread);
            _chkAutoMarkRead.Text = Lang.T(StringKeys.SettingsAutoMarkRead);
            _chkFetchFullWeb.Text = Lang.T(StringKeys.SettingsFetchFullWeb);
            _chkAutoSummarizeOnOpen.Text = Lang.T(StringKeys.SettingsAutoSummarizeOnOpen);
            if (_lblBatchSummarize != null) _lblBatchSummarize.Text = Lang.T(StringKeys.SettingsBatchSummarizeSize);
            if (_lblBatchSummarizeHint != null) _lblBatchSummarizeHint.Text = Lang.T(StringKeys.SettingsBatchSummarizeTip);
            if (_batchToolTip != null)
            {
                if (_lblBatchSummarize != null) _batchToolTip.SetToolTip(_lblBatchSummarize, Lang.T(StringKeys.SettingsBatchSummarizeTip));
                if (_numBatchSummarizeSize != null) _batchToolTip.SetToolTip(_numBatchSummarizeSize, Lang.T(StringKeys.SettingsBatchSummarizeTip));
                if (_lblBatchSummarizeHint != null) _batchToolTip.SetToolTip(_lblBatchSummarizeHint, Lang.T(StringKeys.SettingsBatchSummarizeTip));
            }
            if (_lblRetentionDaysTitle != null) _lblRetentionDaysTitle.Text = Lang.T(StringKeys.SettingsArticleRetention);
            if (_lblRetentionHint != null) _lblRetentionHint.Text = Lang.T(StringKeys.SettingsArticleRetentionHelp);
            if (_lblAiSummaryHeightTitle != null) _lblAiSummaryHeightTitle.Text = Lang.T(StringKeys.SettingsAiSummaryHeight);
            if (_btnPresetDef != null) _btnPresetDef.Text = Lang.T(StringKeys.SettingsPresetDefault);
            if (_btnPresetComp != null) _btnPresetComp.Text = Lang.T(StringKeys.SettingsPresetCompact);
            if (_btnPresetLrg != null) _btnPresetLrg.Text = Lang.T(StringKeys.SettingsPresetLarge);
            _chkCollapseSidebarByDefault.Text = Lang.T(StringKeys.SettingsCollapseSidebar);
            _btnCreateShortcuts.Text = "🔗 " + Lang.T(StringKeys.SettingsCreateShortcuts);
            _btnResetPrompt.Text = Lang.T(StringKeys.SettingsResetPrompt);
            if (_btnResetAskMorePrompt != null) _btnResetAskMorePrompt.Text = Lang.T(StringKeys.SettingsResetAskMorePrompt);
            _btnSave.Text = "💾 " + Lang.T(StringKeys.SettingsSave);
            _btnReset.Text = "↩ " + Lang.T(StringKeys.SettingsReset);

            if (_chkEnableTelemetry != null) _chkEnableTelemetry.Text = Lang.T(StringKeys.SettingsEnableTelemetry);
            if (_lblTelemetryHelp != null) _lblTelemetryHelp.Text = Lang.T(StringKeys.SettingsTelemetryHelp);
            if (_lblTelemetryRetentionTitle != null) _lblTelemetryRetentionTitle.Text = Lang.T(StringKeys.SettingsTelemetryRetention);
            if (_btnClearTelemetry != null) _btnClearTelemetry.Text = "🗑 " + Lang.T(StringKeys.SettingsTelemetryClearBtn);
            UpdateTelemetryStatsLabel();

            if (_lblSecCli != null) _lblSecCli.Text = "⌨️ " + Lang.T(StringKeys.SettingsSecCli);
            if (_lblCliHelp != null) _lblCliHelp.Text = Lang.T(StringKeys.SettingsCliHelp);
            if (_btnCliUninstall != null) _btnCliUninstall.Text = Lang.T(StringKeys.SettingsCliUninstallBtn);
            if (_btnCliAddPath != null) _btnCliAddPath.Text = Lang.T(StringKeys.SettingsCliAddPathBtn);
            if (_btnCliCopySkill != null) _btnCliCopySkill.Text = Lang.T(StringKeys.SettingsCliCopySkillBtn);
            UpdateCliStatusUi();

            UpdateBatteryNotice();
        }

        private void UpdateTelemetryStatsLabel()
        {
            if (_lblRecommendProfileStats != null)
            {
                if (_recommendationService == null)
                {
                    _lblRecommendProfileStats.Text = Lang.Format(
                        StringKeys.SettingsRecommendProfileStats,
                        Lang.T(StringKeys.SettingsRecommendStageCold),
                        0,
                        0);
                }
                else
                {
                    var profile = _recommendationService.GetProfileSnapshot();
                    int pct = (int)Math.Round(profile.Maturity * 100.0);
                    string stage = profile.MeaningfulEventCount == 0 && profile.SkipEventCount == 0
                        ? Lang.T(StringKeys.SettingsRecommendStageCold)
                        : (profile.Maturity >= 0.35
                            ? Lang.Format(StringKeys.SettingsRecommendStagePersonalized, pct)
                            : Lang.Format(StringKeys.SettingsRecommendStageLearning, pct));
                    _lblRecommendProfileStats.Text = Lang.Format(
                        StringKeys.SettingsRecommendProfileStats,
                        stage,
                        profile.MeaningfulEventCount + profile.SkipEventCount,
                        profile.TrackedKeywordCount);
                }
            }

            if (_lblTelemetryStats == null) return;
            if (_telemetryService == null)
            {
                _lblTelemetryStats.Text = Lang.T(StringKeys.SettingsTelemetryStatsEmpty);
                return;
            }

            var stats = _telemetryService.GetStorageStats();
            if (stats.RecordCount == 0 && stats.FileCount == 0)
            {
                _lblTelemetryStats.Text = Lang.T(StringKeys.SettingsTelemetryStatsEmpty);
                return;
            }

            string sizeText = stats.TotalBytes >= 1024 * 1024
                ? $"{stats.TotalBytes / (1024.0 * 1024.0):F2} MB"
                : $"{Math.Max(1.0, stats.TotalBytes / 1024.0):F1} KB";

            _lblTelemetryStats.Text = Lang.Format(
                StringKeys.SettingsTelemetryStats,
                stats.RecordCount,
                stats.BatchCount,
                stats.FileCount,
                sizeText);
        }

        private void UpdateCliStatusUi()
        {
            if (_lblCliStatus == null || _btnCliInstallOrUpdate == null) return;

            var status = KnewsInstallerService.GetStatus(_configService);
            string pathState = status.IsOnUserPath
                ? Lang.T(StringKeys.SettingsCliPathOn)
                : Lang.T(StringKeys.SettingsCliPathOff);

            if (!status.IsBinaryPresent)
            {
                _lblCliStatus.Text = Lang.Format(StringKeys.SettingsCliStatusNotInstalled, status.BinaryPath);
                _lblCliStatus.ForeColor = Color.FromArgb(90, 95, 105);
                _btnCliInstallOrUpdate.Text = Lang.T(StringKeys.SettingsCliInstallBtn);
                _btnCliInstallOrUpdate.Enabled = true;
                _btnCliUninstall.Enabled = false;
                _btnCliAddPath.Enabled = !status.IsOnUserPath;
            }
            else if (status.NeedsUpdate)
            {
                _lblCliStatus.Text = Lang.Format(
                    StringKeys.SettingsCliStatusUpdateAvail,
                    string.IsNullOrWhiteSpace(status.InstalledVersion) ? "?" : status.InstalledVersion,
                    status.AppVersion,
                    pathState);
                _lblCliStatus.ForeColor = Color.FromArgb(190, 110, 20);
                _btnCliInstallOrUpdate.Text = Lang.T(StringKeys.SettingsCliUpdateBtn);
                _btnCliInstallOrUpdate.Enabled = true;
                _btnCliUninstall.Enabled = true;
                _btnCliAddPath.Enabled = !status.IsOnUserPath;
            }
            else
            {
                _lblCliStatus.Text = Lang.Format(
                    StringKeys.SettingsCliStatusInstalled,
                    status.InstalledVersion,
                    pathState);
                _lblCliStatus.ForeColor = Color.FromArgb(40, 145, 70);
                _btnCliInstallOrUpdate.Text = Lang.T(StringKeys.SettingsCliUpdateBtn);
                _btnCliInstallOrUpdate.Enabled = true;
                _btnCliUninstall.Enabled = true;
                _btnCliAddPath.Enabled = !status.IsOnUserPath;
            }
        }

        private async Task OnCliInstallOrUpdateClick()
        {
            _btnCliInstallOrUpdate.Enabled = false;
            _btnCliUninstall.Enabled = false;
            _lblCliActionResult.ForeColor = Color.FromArgb(0, 102, 204);

            var progress = new Progress<string>(msg =>
            {
                if (!IsDisposed) _lblCliActionResult.Text = msg;
            });

            var result = await KnewsInstallerService.InstallOrUpdateFromReleaseAsync(_configService, progress);
            _lblCliActionResult.ForeColor = result.Success ? Color.FromArgb(40, 145, 70) : Color.FromArgb(195, 45, 45);
            _lblCliActionResult.Text = result.Message;
            _logger.Report($"[knews CLI] {result.Message}");
            UpdateCliStatusUi();
        }

        private void OnCliUninstallClick()
        {
            var result = KnewsInstallerService.Uninstall(_configService, removePathIfEmpty: true);
            _lblCliActionResult.ForeColor = result.Success ? Color.FromArgb(40, 145, 70) : Color.FromArgb(195, 45, 45);
            _lblCliActionResult.Text = result.Message;
            _logger.Report($"[knews CLI] {result.Message}");
            UpdateCliStatusUi();
        }

        private void OnCliAddPathClick()
        {
            var result = KnewsInstallerService.AddBinFolderToUserPath();
            _lblCliActionResult.ForeColor = result.Success ? Color.FromArgb(40, 145, 70) : Color.FromArgb(195, 45, 45);
            _lblCliActionResult.Text = result.Message;
            UpdateCliStatusUi();
        }

        private void OnCliCopySkillClick()
        {
            try
            {
                Clipboard.SetText(KnewsSkillDocument.Markdown);
                _lblCliActionResult.ForeColor = Color.FromArgb(40, 145, 70);
                _lblCliActionResult.Text = Lang.T(StringKeys.SettingsCliSkillCopied);
            }
            catch (Exception ex)
            {
                _lblCliActionResult.ForeColor = Color.FromArgb(195, 45, 45);
                _lblCliActionResult.Text = ex.Message;
            }
        }

        private class ComboBoxItem
        {
            public string Text { get; }
            public string Value { get; }
            public ComboBoxItem(string text, string value) { Text = text; Value = value; }
            public override string ToString() => Text;
        }
    }
}
