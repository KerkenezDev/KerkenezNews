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
        public event Action<double, double>? WindowResizeRequested;

        private Label _lblSecLlm = null!;
        private Label _lblBackend = null!;
        private Label _lblSecBattery = null!;
        private Label _lblSecFeeds = null!;
        private Label _lblSecLang = null!;
        private Label _lblSecUi = null!;
        private Label _lblSecPrompt = null!;
        private Label _lblSecAskMorePrompt = null!;
        private Label _lblAskMorePromptDesc = null!;

        private FlowLayoutPanel _mainFlow = null!;
        private FlowLayoutPanel _cardLlm = null!;
        private FlowLayoutPanel _cardBattery = null!;

        // AI Backend Selection & Containers
        private FlowLayoutPanel _barBackendOptions = null!;
        private Button _btnBackendKerkenez = null!;
        private Button _btnBackendLlama = null!;
        private Button _btnBackendOllama = null!;
        private Button _btnBackendCloud = null!;
        private Button _btnBackendNoAi = null!;
        private Panel _pnlBatteryActiveWarning = null!;
        private Label _lblWarnTitle = null!;
        private Label _lblWarnDesc = null!;
        private FlowLayoutPanel _pnlKerkenezEngineContainer = null!;
        private FlowLayoutPanel _pnlLlamaContainer = null!;
        private FlowLayoutPanel _pnlOllamaContainer = null!;
        private FlowLayoutPanel _pnlCloudContainer = null!;
        private FlowLayoutPanel _pnlNoAiContainer = null!;
        private Panel _pnlNoAiNoticeBox = null!;
        private Label _lblNoticeHeader = null!;
        private Label _lblNoticeText = null!;
        private FlowLayoutPanel _pnlGlobalParams = null!;
        private FlowLayoutPanel _pnlTempTokensContainer = null!;
        private FlowLayoutPanel _pnlBatchContainer = null!;
        private FlowLayoutPanel _pnlArticleLengthContainer = null!;
        private FlowLayoutPanel _rowTestLlm = null!;

        // 0. Kerkenez Engine controls
        private Label _lblEngineInfo = null!;
        private Label _lblEngineStatus = null!;
        private Button _btnEngineInstall = null!;
        private Button _btnEngineCheckUpdate = null!;
        private Button _btnEngineUpdate = null!;
        private Label _lblEngineActionResult = null!;
        private Label _lblEngineRunOn = null!;
        private ComboBox _cboEngineDevice = null!;
        private CheckBox _chkEngineKeepInMemory = null!;
        private CheckBox _chkAutoSummarizeAtLaunch = null!;
        private Label _lblEnginePort = null!;
        private NumericUpDown _numEnginePort = null!;
        private Label _lblEnginePortHint = null!;
        private bool _isEngineBusy = false;
        private string? _availableEngineUpdateVersion = null;

        // Battery Saver (Dedicated Card)
        private CheckBox _chkDisableAiOnBattery = null!;
        private Label _lblBatteryDesc = null!;
        private Label _lblBatteryStatusBadge = null!;

        // llama.cpp controls
        private Label _lblModel = null!;
        private TableLayoutPanel _rowModel = null!;
        private TextBox _txtModelPath = null!;
        private Button _btnBrowseModel = null!;
        private Label _lblLayers = null!;
        private Label _lblPort = null!;
        private Label _lblContextSize = null!;
        private NumericUpDown _numPort = null!;
        private NumericUpDown _numGpuLayers = null!;
        private NumericUpDown _numContextSize = null!;
        private CheckBox _chkAutoStart = null!;
        private CheckBox _chkPreloadOnStartup = null!;
        private CheckBox _chkSkipPreloadIfSummarized = null!;
        private CheckBox _chkKeepModelInVram = null!;

        // Ollama controls
        private Label _lblOllamaInfo = null!;
        private Label _lblOllamaUrl = null!;
        private Label _lblOllamaModel = null!;
        private Label _lblOllamaSuggestions = null!;
        private TextBox _txtOllamaUrl = null!;
        private TextBox _txtOllamaModel = null!;

        // Cloud controls
        private Label _lblPreset = null!;
        private Label _lblCloudUrl = null!;
        private Label _lblApiKey = null!;
        private Label _lblCloudModel = null!;
        private TableLayoutPanel _rowApiKey = null!;
        private ComboBox _cboCloudPreset = null!;
        private bool _isPopulatingPreset = false;
        private TextBox _txtCloudUrl = null!;
        private TextBox _txtCloudApiKey = null!;
        private TextBox _txtCloudModel = null!;
        private Button _btnToggleKeyVisibility = null!;
        private bool _isApiKeyVisible = false;

        // Global LLM controls
        private Label _lblTemp = null!;
        private Label _lblTempDesc = null!;
        private Label _lblTokens = null!;
        private Label _lblTokensDesc = null!;
        private Label _lblTokenTip = null!;
        private NumericUpDown _numTemperature = null!;
        private NumericUpDown _numMaxTokens = null!;
        private Label _lblSummaryCharsHeader = null!;
        private Label _lblSummaryCharsDesc = null!;
        private Label _lblCharPresets = null!;
        private NumericUpDown _numMaxSummaryChars = null!;
        private CheckBox _chkUnlimitedArticleChars = null!;
        private Button _btnCharPreset14k = null!;
        private Button _btnCharPresetInf = null!;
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
        private Label _lblWindowWidthScale = null!;
        private Label _lblWindowHeightScale = null!;
        private Button _btnPresetDef = null!;
        private Button _btnPresetComp = null!;
        private Button _btnPresetLrg = null!;
        private Button _btnResizeWindowNow = null!;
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

        private string _selectedAiBackend = "KerkenezEngine";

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
            int innerW = cardW - (int)(32 * scale);

            // ==========================================
            // SECTION 1: AI ENGINE & LLM BACKEND
            // ==========================================
            _cardLlm = CreateCardPanel(cardW, scale);
            _lblSecLlm = CreateSectionHeader("🤖  " + Lang.T(StringKeys.SettingsSecLlm), scale);
            _cardLlm.Controls.Add(_lblSecLlm);

            _lblBackend = new Label
            {
                Text = Lang.T(StringKeys.SettingsBackend),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(40, 40, 40),
                Margin = new Padding(0, 0, 0, (int)(6 * scale)),
                UseMnemonic = false
            };
            _cardLlm.Controls.Add(_lblBackend);

            // 5 Flat Pill Backend Option Buttons (Mail style, wrapping cleanly)
            _barBackendOptions = new FlowLayoutPanel
            {
                Width = innerW,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(0, (int)(2 * scale), 0, (int)(6 * scale)),
                Margin = new Padding(0, 0, 0, (int)(10 * scale))
            };

            _btnBackendKerkenez = CreateBackendOptionButton(Lang.T(StringKeys.SettingsBackendKerkenez), "KerkenezEngine", scale);
            _btnBackendLlama = CreateBackendOptionButton(Lang.T(StringKeys.SettingsBackendLlama), "LlamaCpp", scale);
            _btnBackendOllama = CreateBackendOptionButton(Lang.T(StringKeys.SettingsBackendOllama), "Ollama", scale);
            _btnBackendCloud = CreateBackendOptionButton(Lang.T(StringKeys.SettingsBackendCloud), "Cloud", scale);
            _btnBackendNoAi = CreateBackendOptionButton(Lang.T(StringKeys.SettingsBackendNoAi), "None", scale);

            _barBackendOptions.Controls.Add(_btnBackendKerkenez);
            _barBackendOptions.Controls.Add(_btnBackendLlama);
            _barBackendOptions.Controls.Add(_btnBackendOllama);
            _barBackendOptions.Controls.Add(_btnBackendCloud);
            _barBackendOptions.Controls.Add(_btnBackendNoAi);
            _cardLlm.Controls.Add(_barBackendOptions);

            // Amber Battery Saver Active Warning Banner (matching Mail)
            _pnlBatteryActiveWarning = new Panel
            {
                Width = innerW,
                Height = (int)(84 * scale),
                BackColor = Color.FromArgb(254, 249, 231),
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(12 * scale)),
                Visible = false
            };
            _pnlBatteryActiveWarning.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(245, 190, 80), 1);
                e.Graphics.DrawRectangle(pen, 0, 0, _pnlBatteryActiveWarning.Width - 1, _pnlBatteryActiveWarning.Height - 1);
            };

            _lblWarnTitle = new Label
            {
                Text = Lang.T(StringKeys.SettingsBatteryWarnTitle),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(145, 95, 0),
                Location = new Point((int)(14 * scale), (int)(10 * scale)),
                AutoSize = true,
                UseMnemonic = false
            };

            _lblWarnDesc = new Label
            {
                Text = Lang.T(StringKeys.SettingsBatteryWarnDesc),
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(115, 75, 0),
                Location = new Point((int)(14 * scale), (int)(30 * scale)),
                AutoSize = true,
                MaximumSize = new Size(Math.Max(200, innerW - (int)(28 * scale)), 0),
                UseMnemonic = false
            };

            _pnlBatteryActiveWarning.Controls.Add(_lblWarnTitle);
            _pnlBatteryActiveWarning.Controls.Add(_lblWarnDesc);
            _lblWarnDesc.SizeChanged += (s, e) => AdjustBatteryWarningHeight();
            _pnlBatteryActiveWarning.VisibleChanged += (s, e) => AdjustBatteryWarningHeight();
            AdjustBatteryWarningHeight();
            _cardLlm.Controls.Add(_pnlBatteryActiveWarning);

            // --- 1.0 Kerkenez Summarization Engine Container (Default) ---
            _pnlKerkenezEngineContainer = new FlowLayoutPanel
            {
                Width = innerW,
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0, 0, 0, (int)(4 * scale))
            };

            _lblEngineInfo = new Label
            {
                Text = Lang.T(StringKeys.SettingsEngineInfo),
                AutoSize = true,
                MaximumSize = new Size(innerW, 0),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Italic),
                ForeColor = Color.FromArgb(75, 85, 99),
                Margin = new Padding(0, 0, 0, (int)(8 * scale)),
                UseMnemonic = false
            };
            _pnlKerkenezEngineContainer.Controls.Add(_lblEngineInfo);

            _lblEngineStatus = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(innerW, 0),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(45, 55, 72),
                Margin = new Padding(0, 0, 0, (int)(8 * scale)),
                UseMnemonic = false
            };
            _pnlKerkenezEngineContainer.Controls.Add(_lblEngineStatus);

            var rowEngineActions = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, (int)(6 * scale))
            };

            _btnEngineInstall = CreatePillButton(Lang.T(StringKeys.SettingsEngineInstallBtn), scale);
            _btnEngineInstall.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnEngineInstall.Click += async (s, e) => await OnEngineInstallOrUpdateClick();

            _btnEngineCheckUpdate = CreatePillButton(Lang.T(StringKeys.SettingsEngineCheckUpdateBtn), scale);
            _btnEngineCheckUpdate.Click += async (s, e) => await OnEngineCheckUpdateClick();

            _btnEngineUpdate = CreatePillButton(Lang.Format(StringKeys.SettingsEngineUpdateBtn, ""), scale);
            _btnEngineUpdate.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnEngineUpdate.Visible = false;
            _btnEngineUpdate.Click += async (s, e) => await OnEngineInstallOrUpdateClick();

            rowEngineActions.Controls.Add(_btnEngineInstall);
            rowEngineActions.Controls.Add(_btnEngineCheckUpdate);
            rowEngineActions.Controls.Add(_btnEngineUpdate);
            _pnlKerkenezEngineContainer.Controls.Add(rowEngineActions);

            _lblEngineActionResult = new Label
            {
                Text = "",
                AutoSize = true,
                MaximumSize = new Size(innerW, 0),
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(80, 80, 80),
                Margin = new Padding(0, 0, 0, (int)(8 * scale)),
                Visible = false,
                UseMnemonic = false
            };
            _pnlKerkenezEngineContainer.Controls.Add(_lblEngineActionResult);

            var rowEngineConfig = new FlowLayoutPanel
            {
                Width = innerW,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(8 * scale))
            };

            var pnlEngineDevice = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0, 0, (int)(20 * scale), 0)
            };
            _lblEngineRunOn = new Label
            {
                Text = Lang.T(StringKeys.SettingsEngineRunOn),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold),
                ForeColor = Color.FromArgb(50, 50, 50),
                Margin = new Padding(0, 0, 0, (int)(4 * scale)),
                UseMnemonic = false
            };
            _cboEngineDevice = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = (int)(260 * scale),
                Font = new Font("Segoe UI", 9F)
            };
            PopulateEngineDeviceCombo("Gpu");
            pnlEngineDevice.Controls.Add(_lblEngineRunOn);
            pnlEngineDevice.Controls.Add(_cboEngineDevice);

            var pnlEnginePort = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0)
            };
            _lblEnginePort = new Label
            {
                Text = Lang.T(StringKeys.SettingsEnginePort),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold),
                ForeColor = Color.FromArgb(50, 50, 50),
                Margin = new Padding(0, 0, 0, (int)(4 * scale)),
                UseMnemonic = false
            };
            _numEnginePort = new NumericUpDown
            {
                Minimum = 1024,
                Maximum = 65535,
                Value = SummarizationEngineInstallerService.DefaultPort,
                Width = (int)(120 * scale),
                Font = new Font("Segoe UI", 9.5F)
            };
            _lblEnginePortHint = new Label
            {
                Text = Lang.T(StringKeys.SettingsEnginePortHint),
                AutoSize = true,
                Font = new Font("Segoe UI", 7.75F),
                ForeColor = Color.FromArgb(115, 120, 130),
                Margin = new Padding(0, (int)(2 * scale), 0, 0),
                UseMnemonic = false
            };
            pnlEnginePort.Controls.Add(_lblEnginePort);
            pnlEnginePort.Controls.Add(_numEnginePort);
            pnlEnginePort.Controls.Add(_lblEnginePortHint);

            rowEngineConfig.Controls.Add(pnlEngineDevice);
            rowEngineConfig.Controls.Add(pnlEnginePort);
            _pnlKerkenezEngineContainer.Controls.Add(rowEngineConfig);

            _chkEngineKeepInMemory = new CheckBox
            {
                Text = Lang.T(StringKeys.SettingsEngineKeepInMemory),
                AutoSize = true,
                Checked = true,
                Font = new Font("Segoe UI", 9F),
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(4 * scale))
            };
            _chkAutoSummarizeAtLaunch = new CheckBox
            {
                Text = Lang.T(StringKeys.SettingsEngineSummarizeAtLaunch),
                AutoSize = true,
                Checked = false,
                Font = new Font("Segoe UI", 9F),
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(4 * scale))
            };

            _pnlKerkenezEngineContainer.Controls.Add(_chkEngineKeepInMemory);
            _pnlKerkenezEngineContainer.Controls.Add(_chkAutoSummarizeAtLaunch);

            // --- 1.1 llama.cpp Container (Mail-aligned layout) ---
            _pnlLlamaContainer = new FlowLayoutPanel
            {
                Width = innerW,
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Visible = false,
                Margin = new Padding(0, 0, 0, (int)(4 * scale))
            };

            _lblModel = new Label
            {
                Text = Lang.T(StringKeys.SettingsModel),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, (int)(3 * scale)),
                ForeColor = Color.FromArgb(50, 50, 50),
                Font = new Font("Segoe UI", 8.75F),
                UseMnemonic = false
            };

            _rowModel = new TableLayoutPanel
            {
                Width = innerW,
                Height = (int)(32 * scale),
                ColumnCount = 2,
                Margin = new Padding(0, 0, 0, (int)(10 * scale))
            };
            _rowModel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            _rowModel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _txtModelPath = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9F),
                Margin = new Padding(0, (int)(2 * scale), (int)(8 * scale), 0)
            };
            _btnBrowseModel = new Button
            {
                Text = Lang.T(StringKeys.SettingsBrowse),
                UseMnemonic = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding((int)(12 * scale), (int)(4 * scale), (int)(12 * scale), (int)(4 * scale)),
                Margin = new Padding(0),
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand
            };
            _btnBrowseModel.Click += OnBrowseModelClick;
            _rowModel.Controls.Add(_txtModelPath, 0, 0);
            _rowModel.Controls.Add(_btnBrowseModel, 1, 0);

            var rowLlamaParams = new FlowLayoutPanel
            {
                Width = innerW,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, (int)(10 * scale))
            };

            var pnlLayers = CreateStackedNumeric(Lang.T(StringKeys.SettingsLayers), out _lblLayers, out _numGpuLayers, 0, 999, 99, 1, 0, (int)(150 * scale), scale);
            var pnlPort = CreateStackedNumeric(Lang.T(StringKeys.SettingsPort), out _lblPort, out _numPort, 1024, 65535, 8080, 1, 0, (int)(150 * scale), scale);
            var pnlCtx = CreateStackedNumeric(Lang.T(StringKeys.SettingsContextSize), out _lblContextSize, out _numContextSize, 1024, 131072, 8192, 1024, 0, (int)(150 * scale), scale);
            rowLlamaParams.Controls.Add(pnlLayers);
            rowLlamaParams.Controls.Add(pnlPort);
            rowLlamaParams.Controls.Add(pnlCtx);

            _chkAutoStart = new CheckBox { Text = Lang.T(StringKeys.SettingsAutoStart), AutoSize = true, Margin = new Padding(0, (int)(2 * scale), 0, (int)(3 * scale)), Font = new Font("Segoe UI", 9F) };
            _chkPreloadOnStartup = new CheckBox { Text = Lang.T(StringKeys.SettingsPreloadOnStartup), AutoSize = true, Margin = new Padding(0, (int)(2 * scale), 0, (int)(2 * scale)), Font = new Font("Segoe UI", 9F) };
            _chkPreloadOnStartup.CheckedChanged += (s, e) => _chkSkipPreloadIfSummarized.Enabled = _chkPreloadOnStartup.Checked;
            _chkSkipPreloadIfSummarized = new CheckBox { Text = Lang.T(StringKeys.SettingsSkipPreloadIfSummarized), AutoSize = true, Margin = new Padding((int)(20 * scale), (int)(1 * scale), 0, (int)(3 * scale)), Font = new Font("Segoe UI", 9F) };
            _chkKeepModelInVram = new CheckBox { Text = Lang.T(StringKeys.SettingsKeepModelInVram), AutoSize = true, Margin = new Padding(0, (int)(2 * scale), 0, (int)(6 * scale)), Font = new Font("Segoe UI", 9F) };

            _pnlLlamaContainer.Controls.Add(_lblModel);
            _pnlLlamaContainer.Controls.Add(_rowModel);
            _pnlLlamaContainer.Controls.Add(rowLlamaParams);
            _pnlLlamaContainer.Controls.Add(_chkAutoStart);
            _pnlLlamaContainer.Controls.Add(_chkPreloadOnStartup);
            _pnlLlamaContainer.Controls.Add(_chkSkipPreloadIfSummarized);
            _pnlLlamaContainer.Controls.Add(_chkKeepModelInVram);

            var llamaTips = new ToolTip { AutoPopDelay = 8000, InitialDelay = 300, ReshowDelay = 150 };
            llamaTips.SetToolTip(_chkAutoStart, "Automatically starts llama-server in the background whenever a news article needs summarization.");
            llamaTips.SetToolTip(_chkPreloadOnStartup, "Loads the GGUF model into VRAM right when KerkenezNews opens, eliminating the initial wait on your first article.");
            llamaTips.SetToolTip(_chkSkipPreloadIfSummarized, "If all current news articles already have cached AI summaries, skip loading the model on startup to save power and VRAM.");
            llamaTips.SetToolTip(_chkKeepModelInVram, "Leaves the model resident in VRAM for instant sub-second summaries on subsequent articles. If unchecked, the model is unloaded immediately after each summary to free VRAM.");

            // --- 1.2 Ollama Container (Mail-aligned layout) ---
            _pnlOllamaContainer = new FlowLayoutPanel
            {
                Width = innerW,
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Visible = false,
                Margin = new Padding(0, 0, 0, (int)(4 * scale))
            };

            _lblOllamaInfo = new Label
            {
                Text = "💡 " + Lang.T(StringKeys.SettingsOllamaInfo),
                AutoSize = true,
                MaximumSize = new Size(innerW, 0),
                Font = new Font("Segoe UI", 8.75F, FontStyle.Italic),
                ForeColor = Color.FromArgb(70, 70, 70),
                Margin = new Padding(0, 0, 0, (int)(8 * scale)),
                UseMnemonic = false
            };

            _lblOllamaUrl = new Label { Text = Lang.T(StringKeys.SettingsOllamaUrl), AutoSize = true, Margin = new Padding(0, 0, 0, (int)(3 * scale)), Font = new Font("Segoe UI", 8.75F), UseMnemonic = false };
            _txtOllamaUrl = new TextBox { Width = innerW, Font = new Font("Segoe UI", 9F), Margin = new Padding(0, 0, 0, (int)(8 * scale)), Text = "http://127.0.0.1:11434/v1/chat/completions" };

            _lblOllamaModel = new Label { Text = Lang.T(StringKeys.SettingsOllamaModel), AutoSize = true, Margin = new Padding(0, 0, 0, (int)(3 * scale)), Font = new Font("Segoe UI", 8.75F), UseMnemonic = false };
            _txtOllamaModel = new TextBox { Width = innerW, Font = new Font("Segoe UI", 9F), Margin = new Padding(0, 0, 0, (int)(6 * scale)), Text = "llama3.2" };

            var rowOllamaChips = new FlowLayoutPanel
            {
                Width = innerW,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, (int)(8 * scale))
            };
            _lblOllamaSuggestions = new Label { Text = Lang.T(StringKeys.SettingsSuggestions), AutoSize = true, Font = new Font("Segoe UI", 8.25F, FontStyle.Bold), ForeColor = Color.FromArgb(80, 85, 95), Margin = new Padding(0, (int)(4 * scale), (int)(6 * scale), 0), UseMnemonic = false };
            rowOllamaChips.Controls.Add(_lblOllamaSuggestions);

            string[] ollamaSuggestions = { "llama3.2", "qwen2.5:3b", "mistral", "gemma2:2b", "deepseek-r1:1.5b" };
            foreach (var mod in ollamaSuggestions)
            {
                var btnChip = new Button
                {
                    Text = mod,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    Padding = new Padding((int)(6 * scale), (int)(2 * scale), (int)(6 * scale), (int)(2 * scale)),
                    Margin = new Padding(0, 0, (int)(4 * scale), (int)(2 * scale)),
                    Font = new Font("Segoe UI", 8F),
                    FlatStyle = FlatStyle.System,
                    Cursor = Cursors.Hand
                };
                string currentMod = mod;
                btnChip.Click += (s, e) => _txtOllamaModel.Text = currentMod;
                rowOllamaChips.Controls.Add(btnChip);
            }

            _pnlOllamaContainer.Controls.Add(_lblOllamaInfo);
            _pnlOllamaContainer.Controls.Add(_lblOllamaUrl);
            _pnlOllamaContainer.Controls.Add(_txtOllamaUrl);
            _pnlOllamaContainer.Controls.Add(_lblOllamaModel);
            _pnlOllamaContainer.Controls.Add(_txtOllamaModel);
            _pnlOllamaContainer.Controls.Add(rowOllamaChips);

            // --- 1.3 Cloud / Custom API Container (Mail-aligned layout) ---
            _pnlCloudContainer = new FlowLayoutPanel
            {
                Width = innerW,
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Visible = false,
                Margin = new Padding(0, 0, 0, (int)(4 * scale))
            };

            _lblPreset = new Label { Text = Lang.T(StringKeys.SettingsPreset), AutoSize = true, Margin = new Padding(0, 0, 0, (int)(3 * scale)), Font = new Font("Segoe UI", 8.75F), UseMnemonic = false };
            _cboCloudPreset = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = innerW, Font = new Font("Segoe UI", 9F), Margin = new Padding(0, 0, 0, (int)(8 * scale)) };
            _cboCloudPreset.Items.AddRange(new object[] { "OpenAI", "Gemini", "Groq", "OpenRouter", "Custom" });
            _cboCloudPreset.SelectedIndexChanged += OnCloudPresetChanged;

            _lblCloudUrl = new Label { Text = Lang.T(StringKeys.SettingsCloudUrl), AutoSize = true, Margin = new Padding(0, 0, 0, (int)(3 * scale)), Font = new Font("Segoe UI", 8.75F), UseMnemonic = false };
            _txtCloudUrl = new TextBox { Width = innerW, Font = new Font("Segoe UI", 9F), Margin = new Padding(0, 0, 0, (int)(8 * scale)), Text = "https://api.openai.com/v1/chat/completions" };

            _lblApiKey = new Label { Text = Lang.T(StringKeys.SettingsApiKey), AutoSize = true, Margin = new Padding(0, 0, 0, (int)(3 * scale)), Font = new Font("Segoe UI", 8.75F), UseMnemonic = false };
            _rowApiKey = new TableLayoutPanel
            {
                Width = innerW,
                Height = (int)(32 * scale),
                ColumnCount = 2,
                Margin = new Padding(0, 0, 0, (int)(8 * scale))
            };
            _rowApiKey.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            _rowApiKey.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _txtCloudApiKey = new TextBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9F), UseSystemPasswordChar = true, Margin = new Padding(0, (int)(2 * scale), (int)(8 * scale), 0) };
            _btnToggleKeyVisibility = new Button
            {
                Text = "👁️ " + Lang.T(StringKeys.SettingsCloudShow),
                UseMnemonic = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding((int)(10 * scale), (int)(4 * scale), (int)(10 * scale), (int)(4 * scale)),
                Margin = new Padding(0),
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand
            };
            _btnToggleKeyVisibility.Click += (s, e) =>
            {
                _isApiKeyVisible = !_isApiKeyVisible;
                _txtCloudApiKey.UseSystemPasswordChar = !_isApiKeyVisible;
                _btnToggleKeyVisibility.Text = _isApiKeyVisible
                    ? ("🔒 " + Lang.T(StringKeys.SettingsCloudHide))
                    : ("👁️ " + Lang.T(StringKeys.SettingsCloudShow));
            };
            _rowApiKey.Controls.Add(_txtCloudApiKey, 0, 0);
            _rowApiKey.Controls.Add(_btnToggleKeyVisibility, 1, 0);

            _lblCloudModel = new Label { Text = Lang.T(StringKeys.SettingsCloudModel), AutoSize = true, Margin = new Padding(0, 0, 0, (int)(3 * scale)), Font = new Font("Segoe UI", 8.75F), UseMnemonic = false };
            _txtCloudModel = new TextBox { Width = innerW, Font = new Font("Segoe UI", 9F), Margin = new Padding(0, 0, 0, (int)(8 * scale)), Text = "gpt-4o-mini" };

            _pnlCloudContainer.Controls.Add(_lblPreset);
            _pnlCloudContainer.Controls.Add(_cboCloudPreset);
            _pnlCloudContainer.Controls.Add(_lblCloudUrl);
            _pnlCloudContainer.Controls.Add(_txtCloudUrl);
            _pnlCloudContainer.Controls.Add(_lblApiKey);
            _pnlCloudContainer.Controls.Add(_rowApiKey);
            _pnlCloudContainer.Controls.Add(_lblCloudModel);
            _pnlCloudContainer.Controls.Add(_txtCloudModel);

            // --- 1.4 No AI Container (Mail's bordered notice card) ---
            _pnlNoAiContainer = new FlowLayoutPanel
            {
                Width = innerW,
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Visible = false,
                Margin = new Padding(0, (int)(4 * scale), 0, (int)(8 * scale))
            };

            _pnlNoAiNoticeBox = new Panel
            {
                Width = innerW,
                Height = (int)(155 * scale),
                BackColor = Color.FromArgb(248, 250, 252),
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(4 * scale))
            };
            _pnlNoAiNoticeBox.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(210, 222, 235), 1);
                e.Graphics.DrawRectangle(pen, 0, 0, _pnlNoAiNoticeBox.Width - 1, _pnlNoAiNoticeBox.Height - 1);
            };

            _lblNoticeHeader = new Label
            {
                Text = Lang.T(StringKeys.SettingsNoAiNoticeHeader),
                Font = new Font("Segoe UI", 9.75F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 45, 65),
                Location = new Point((int)(16 * scale), (int)(14 * scale)),
                AutoSize = true,
                UseMnemonic = false
            };

            _lblNoticeText = new Label
            {
                Text = Lang.T(StringKeys.SettingsNoAiNoticeText),
                Font = new Font("Segoe UI", 8.75F),
                ForeColor = Color.FromArgb(70, 82, 98),
                Location = new Point((int)(16 * scale), (int)(40 * scale)),
                AutoSize = true,
                MaximumSize = new Size(Math.Max(200, innerW - (int)(32 * scale)), 0),
                UseMnemonic = false
            };
            _lblNoticeText.SizeChanged += (s, e) => AdjustNoAiNoticeHeight();

            _pnlNoAiNoticeBox.Controls.Add(_lblNoticeHeader);
            _pnlNoAiNoticeBox.Controls.Add(_lblNoticeText);
            AdjustNoAiNoticeHeight();
            _pnlNoAiContainer.Controls.Add(_pnlNoAiNoticeBox);

            // --- 1.5 Global LLM Parameters ---
            _pnlGlobalParams = new FlowLayoutPanel
            {
                Width = innerW,
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0, (int)(6 * scale), 0, 0)
            };

            // 1.5A Temperature & Max Tokens (hidden for KerkenezEngine; uses bundle.json recommended_sampling)
            _pnlTempTokensContainer = new FlowLayoutPanel
            {
                Width = innerW,
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0, 0, 0, (int)(6 * scale))
            };

            var rowParams = new FlowLayoutPanel
            {
                Width = innerW,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, (int)(4 * scale))
            };

            var pnlTemp = CreateStackedNumeric(Lang.T(StringKeys.SettingsTemp), out _lblTemp, out _numTemperature, 0.0M, 2.0M, 0.2M, 0.1M, 1, (int)(150 * scale), scale);
            _lblTempDesc = new Label
            {
                Text = Lang.T(StringKeys.SettingsTempDesc),
                AutoSize = true,
                MaximumSize = new Size((int)(240 * scale), 0),
                Font = new Font("Segoe UI", 7.5F),
                ForeColor = Color.FromArgb(120, 120, 120),
                Margin = new Padding(0, (int)(2 * scale), 0, 0),
                UseMnemonic = false
            };
            pnlTemp.Controls.Add(_lblTempDesc);

            var pnlTokens = CreateStackedNumeric(Lang.T(StringKeys.SettingsTokens), out _lblTokens, out _numMaxTokens, 64, 4096, 350, 64, 0, (int)(150 * scale), scale);
            _lblTokensDesc = new Label
            {
                Text = Lang.T(StringKeys.SettingsTokensDesc),
                AutoSize = true,
                MaximumSize = new Size((int)(240 * scale), 0),
                Font = new Font("Segoe UI", 7.5F),
                ForeColor = Color.FromArgb(120, 120, 120),
                Margin = new Padding(0, (int)(2 * scale), 0, 0),
                UseMnemonic = false
            };
            pnlTokens.Controls.Add(_lblTokensDesc);

            rowParams.Controls.Add(pnlTemp);
            rowParams.Controls.Add(pnlTokens);

            _lblTokenTip = new Label
            {
                Text = Lang.T(StringKeys.SettingsTokenTip),
                AutoSize = true,
                MaximumSize = new Size(innerW, 0),
                Font = new Font("Segoe UI", 8F, FontStyle.Italic),
                ForeColor = Color.FromArgb(90, 110, 140),
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(4 * scale)),
                UseMnemonic = false
            };

            _pnlTempTokensContainer.Controls.Add(rowParams);
            _pnlTempTokensContainer.Controls.Add(_lblTokenTip);
            _pnlGlobalParams.Controls.Add(_pnlTempTokensContainer);

            // 1.5B Batch Summarize (hidden for KerkenezEngine; kept for Cloud / llama.cpp / Ollama)
            _pnlBatchContainer = new FlowLayoutPanel
            {
                Width = innerW,
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(6 * scale))
            };

            var rowBatch = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = Padding.Empty };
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
                Width = (int)(65 * scale),
                Font = new Font("Segoe UI", 9F)
            };
            rowBatch.Controls.Add(_lblBatchSummarize);
            rowBatch.Controls.Add(_numBatchSummarizeSize);
            _pnlBatchContainer.Controls.Add(rowBatch);

            _lblBatchSummarizeHint = CreateHintLabel(Lang.T(StringKeys.SettingsBatchSummarizeTip), scale);
            _lblBatchSummarizeHint.MaximumSize = new Size(innerW, 0);
            _lblBatchSummarizeHint.Margin = new Padding(0, (int)(2 * scale), 0, (int)(4 * scale));
            _pnlBatchContainer.Controls.Add(_lblBatchSummarizeHint);

            _batchToolTip = new ToolTip { AutoPopDelay = 12000, InitialDelay = 300, ReshowDelay = 150 };
            _batchToolTip.SetToolTip(_lblBatchSummarize, Lang.T(StringKeys.SettingsBatchSummarizeTip));
            _batchToolTip.SetToolTip(_numBatchSummarizeSize, Lang.T(StringKeys.SettingsBatchSummarizeTip));
            _batchToolTip.SetToolTip(_lblBatchSummarizeHint, Lang.T(StringKeys.SettingsBatchSummarizeTip));

            _pnlGlobalParams.Controls.Add(_pnlBatchContainer);

            // 1.5C Auto-summarize on open (shown for all AI backends including KerkenezEngine)
            _chkAutoSummarizeOnOpen = new CheckBox
            {
                Text = Lang.T(StringKeys.SettingsAutoSummarizeOnOpen),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F),
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(10 * scale))
            };
            _pnlGlobalParams.Controls.Add(_chkAutoSummarizeOnOpen);

            // 1.5D Max Article Characters (Mail-aligned section, default 14,000 + presets 4K/8K/14K/16K/Unlimited)
            _pnlArticleLengthContainer = new FlowLayoutPanel
            {
                Width = innerW,
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0, 0, 0, (int)(10 * scale))
            };

            _lblSummaryCharsHeader = new Label
            {
                Text = Lang.T(StringKeys.SettingsSummaryCharsHeader),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(40, 40, 40),
                Margin = new Padding(0, 0, 0, (int)(3 * scale)),
                UseMnemonic = false
            };
            _lblSummaryCharsDesc = new Label
            {
                Text = Lang.T(StringKeys.SettingsSummaryCharsDesc),
                AutoSize = true,
                MaximumSize = new Size(innerW, 0),
                Font = new Font("Segoe UI", 8F),
                ForeColor = Color.FromArgb(100, 100, 100),
                Margin = new Padding(0, 0, 0, (int)(6 * scale)),
                UseMnemonic = false
            };

            var rowCharLimits = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 0, 0, (int)(6 * scale)) };
            _numMaxSummaryChars = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 500000,
                Value = 14000,
                Width = (int)(130 * scale),
                Increment = 500,
                Font = new Font("Segoe UI", 9.5F)
            };
            _chkUnlimitedArticleChars = new CheckBox
            {
                Text = Lang.T(StringKeys.SettingsUnlimitedChars),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(50, 50, 50),
                Margin = new Padding((int)(12 * scale), (int)(3 * scale), 0, 0)
            };
            _chkUnlimitedArticleChars.CheckedChanged += (s, e) =>
            {
                _numMaxSummaryChars.Enabled = !_chkUnlimitedArticleChars.Checked;
                if (_chkUnlimitedArticleChars.Checked) _numMaxSummaryChars.Value = 0;
                else if (_numMaxSummaryChars.Value == 0) _numMaxSummaryChars.Value = 14000;
            };
            rowCharLimits.Controls.Add(_numMaxSummaryChars);
            rowCharLimits.Controls.Add(_chkUnlimitedArticleChars);

            var rowCharPresets = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Margin = Padding.Empty };
            _lblCharPresets = new Label
            {
                Text = Lang.T(StringKeys.SettingsCharPresets),
                AutoSize = true,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 100, 100),
                Margin = new Padding(0, (int)(5 * scale), (int)(6 * scale), 0),
                UseMnemonic = false
            };
            var btnChar4k = CreateSmallPresetBtn("4K", () => ApplyCharPreset(4000), scale);
            var btnChar8k = CreateSmallPresetBtn("8K", () => ApplyCharPreset(8000), scale);
            _btnCharPreset14k = CreateSmallPresetBtn(Lang.T(StringKeys.SettingsCharPreset14kDefault), () => ApplyCharPreset(14000), scale);
            var btnChar16k = CreateSmallPresetBtn("16K", () => ApplyCharPreset(16000), scale);
            _btnCharPresetInf = CreateSmallPresetBtn(Lang.T(StringKeys.SettingsCharPresetUnlimited), () => ApplyCharPreset(0), scale);

            rowCharPresets.Controls.Add(_lblCharPresets);
            rowCharPresets.Controls.Add(btnChar4k);
            rowCharPresets.Controls.Add(btnChar8k);
            rowCharPresets.Controls.Add(_btnCharPreset14k);
            rowCharPresets.Controls.Add(btnChar16k);
            rowCharPresets.Controls.Add(_btnCharPresetInf);

            _pnlArticleLengthContainer.Controls.Add(_lblSummaryCharsHeader);
            _pnlArticleLengthContainer.Controls.Add(_lblSummaryCharsDesc);
            _pnlArticleLengthContainer.Controls.Add(rowCharLimits);
            _pnlArticleLengthContainer.Controls.Add(rowCharPresets);
            _pnlGlobalParams.Controls.Add(_pnlArticleLengthContainer);

            // 1.5E Test LLM Connection Row
            _rowTestLlm = new FlowLayoutPanel
            {
                Width = innerW,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, (int)(4 * scale), 0, 0)
            };
            _btnTestLlm = new Button
            {
                Text = "⚡ " + Lang.T(StringKeys.SettingsTestLlm),
                UseMnemonic = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding((int)(12 * scale), (int)(5 * scale), (int)(12 * scale), (int)(5 * scale)),
                Margin = new Padding(0, 0, (int)(10 * scale), 0),
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand
            };
            _btnTestLlm.Click += async (s, e) => await OnTestLlmClick();
            _lblLlmTestResult = new Label
            {
                Text = "",
                AutoSize = true,
                MaximumSize = new Size(Math.Max(200, innerW - (int)(180 * scale)), 0),
                Margin = new Padding(0, (int)(6 * scale), 0, 0),
                Font = new Font("Segoe UI", 8.75F),
                UseMnemonic = false
            };
            _rowTestLlm.Controls.Add(_btnTestLlm);
            _rowTestLlm.Controls.Add(_lblLlmTestResult);
            _pnlGlobalParams.Controls.Add(_rowTestLlm);

            _cardLlm.Controls.Add(_pnlKerkenezEngineContainer);
            _cardLlm.Controls.Add(_pnlLlamaContainer);
            _cardLlm.Controls.Add(_pnlOllamaContainer);
            _cardLlm.Controls.Add(_pnlCloudContainer);
            _cardLlm.Controls.Add(_pnlNoAiContainer);
            _cardLlm.Controls.Add(_pnlGlobalParams);
            _mainFlow.Controls.Add(_cardLlm);

            // ==========================================
            // SECTION 1.5: BATTERY SAVER MODE (Dedicated Card matching Mail)
            // ==========================================
            _cardBattery = CreateCardPanel(cardW, scale);
            _lblSecBattery = CreateSectionHeader("🔋  " + Lang.T(StringKeys.SettingsSecBattery), scale);

            _chkDisableAiOnBattery = new CheckBox
            {
                Text = Lang.T(StringKeys.SettingsBatteryCheckTitle),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(40, 40, 40),
                Margin = new Padding(0, 0, 0, (int)(4 * scale)),
                Cursor = Cursors.Hand
            };
            _chkDisableAiOnBattery.CheckedChanged += (s, e) => UpdateBatteryNotice();

            _lblBatteryDesc = new Label
            {
                Text = Lang.T(StringKeys.SettingsBatteryDesc),
                AutoSize = true,
                MaximumSize = new Size(innerW, 0),
                Font = new Font("Segoe UI", 8.25F),
                ForeColor = Color.FromArgb(100, 100, 100),
                Margin = new Padding(0, 0, 0, (int)(6 * scale)),
                UseMnemonic = false
            };

            _lblBatteryStatusBadge = new Label
            {
                Text = "",
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Italic),
                ForeColor = Color.FromArgb(80, 90, 100),
                Margin = new Padding(0, (int)(2 * scale), 0, 0),
                UseMnemonic = false
            };

            _cardBattery.Controls.Add(_lblSecBattery);
            _cardBattery.Controls.Add(_chkDisableAiOnBattery);
            _cardBattery.Controls.Add(_lblBatteryDesc);
            _cardBattery.Controls.Add(_lblBatteryStatusBadge);
            _mainFlow.Controls.Add(_cardBattery);

            UpdateBatteryNotice();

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
            var pnlWidthScaleNum = CreateInlineNumeric(Lang.T(StringKeys.SettingsWidth), out _numWindowWidthScale, 20, 100, 60, (int)(65 * scale), scale);
            if (pnlWidthScaleNum.Controls.Count > 0 && pnlWidthScaleNum.Controls[0] is Label lblWidthScale)
            {
                _lblWindowWidthScale = lblWidthScale;
            }
            var pnlHeightScaleNum = CreateInlineNumeric(Lang.T(StringKeys.SettingsHeight), out _numWindowHeightScale, 20, 100, 56, (int)(65 * scale), scale);
            if (pnlHeightScaleNum.Controls.Count > 0 && pnlHeightScaleNum.Controls[0] is Label lblHeightScale)
            {
                _lblWindowHeightScale = lblHeightScale;
            }
            rowScaling.Controls.Add(pnlWidthScaleNum);
            rowScaling.Controls.Add(pnlHeightScaleNum);

            var rowScalePresets = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, (int)(4 * scale), 0, 0) };
            _btnPresetDef = CreateSmallPresetBtn(Lang.T(StringKeys.SettingsPresetDefault), () => { _numWindowWidthScale.Value = 60; _numWindowHeightScale.Value = 56; }, scale);
            _btnPresetComp = CreateSmallPresetBtn(Lang.T(StringKeys.SettingsPresetCompact), () => { _numWindowWidthScale.Value = 50; _numWindowHeightScale.Value = 50; }, scale);
            _btnPresetLrg = CreateSmallPresetBtn(Lang.T(StringKeys.SettingsPresetLarge), () => { _numWindowWidthScale.Value = 75; _numWindowHeightScale.Value = 70; }, scale);
            rowScalePresets.Controls.Add(_btnPresetDef);
            rowScalePresets.Controls.Add(_btnPresetComp);
            rowScalePresets.Controls.Add(_btnPresetLrg);

            _btnResizeWindowNow = new Button
            {
                Text = Lang.T(StringKeys.SettingsResizeWindowNow),
                AutoSize = true,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 8.75F),
                Margin = new Padding(0, (int)(6 * scale), 0, 0)
            };
            _btnResizeWindowNow.Click += (s, e) =>
            {
                WindowResizeRequested?.Invoke((double)(_numWindowWidthScale.Value / 100M), (double)(_numWindowHeightScale.Value / 100M));
            };

            pnlWindowScale.Controls.Add(rowScaling);
            pnlWindowScale.Controls.Add(rowScalePresets);
            pnlWindowScale.Controls.Add(_btnResizeWindowNow);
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
                int newInnerW = newW - (int)(32 * scale);
                _currentCardW = newW;
                _cardLlm.Width = newW;
                _barBackendOptions.Width = newInnerW;
                _pnlBatteryActiveWarning.Width = newInnerW;
                _lblWarnDesc.MaximumSize = new Size(Math.Max(200, newInnerW - (int)(28 * scale)), 0);
                AdjustBatteryWarningHeight();
                _pnlKerkenezEngineContainer.Width = newInnerW;
                _lblEngineInfo.MaximumSize = new Size(newInnerW, 0);
                _lblEngineStatus.MaximumSize = new Size(newInnerW, 0);
                _lblEngineActionResult.MaximumSize = new Size(newInnerW, 0);
                _pnlLlamaContainer.Width = newInnerW;
                _rowModel.Width = newInnerW;
                _pnlOllamaContainer.Width = newInnerW;
                _lblOllamaInfo.MaximumSize = new Size(newInnerW, 0);
                _txtOllamaUrl.Width = newInnerW;
                _txtOllamaModel.Width = newInnerW;
                _pnlCloudContainer.Width = newInnerW;
                _cboCloudPreset.Width = newInnerW;
                _txtCloudUrl.Width = newInnerW;
                _rowApiKey.Width = newInnerW;
                _txtCloudModel.Width = newInnerW;
                _pnlNoAiContainer.Width = newInnerW;
                _pnlNoAiNoticeBox.Width = newInnerW;
                _lblNoticeText.MaximumSize = new Size(Math.Max(200, newInnerW - (int)(32 * scale)), 0);
                AdjustNoAiNoticeHeight();
                _pnlGlobalParams.Width = newInnerW;
                _pnlTempTokensContainer.Width = newInnerW;
                _lblTokenTip.MaximumSize = new Size(newInnerW, 0);
                _pnlBatchContainer.Width = newInnerW;
                _lblBatchSummarizeHint.MaximumSize = new Size(newInnerW, 0);
                _pnlArticleLengthContainer.Width = newInnerW;
                _lblSummaryCharsDesc.MaximumSize = new Size(newInnerW, 0);
                _rowTestLlm.Width = newInnerW;
                _cardBattery.Width = newW;
                _lblBatteryDesc.MaximumSize = new Size(newInnerW, 0);
                cardFeeds.Width = newW;
                cardLang.Width = newW;
                cardUi.Width = newW;
                _cardRecommendations.Width = newW;
                _lblRecommendationsHelp.MaximumSize = new Size(newInnerW, 0);
                _lblTelemetryHelp.MaximumSize = new Size(newInnerW, 0);
                _cardCli.Width = newW;
                _lblCliHelp.MaximumSize = new Size(newInnerW, 0);
                _lblCliActionResult.MaximumSize = new Size(newInnerW, 0);
                cardPrompt.Width = newW;
                _txtPrompt.Width = newInnerW;
                cardAskMorePrompt.Width = newW;
                _lblAskMorePromptDesc.MaximumSize = new Size(newInnerW, 0);
                _txtAskMorePrompt.Width = newInnerW;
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

        private Button CreateBackendOptionButton(string title, string backendKey, float scale)
        {
            var btn = new Button
            {
                Text = title,
                UseMnemonic = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(0, (int)(36 * scale)),
                Padding = new Padding((int)(16 * scale), (int)(7 * scale), (int)(16 * scale), (int)(7 * scale)),
                Margin = new Padding(0, 0, (int)(8 * scale), (int)(6 * scale)),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.Click += (s, e) => SelectBackend(backendKey);
            return btn;
        }

        private static void UpdateButtonState(Button? btn, bool isSelected)
        {
            if (btn == null) return;
            if (isSelected)
            {
                btn.BackColor = Color.FromArgb(0, 102, 204);
                btn.ForeColor = Color.White;
                btn.FlatAppearance.BorderColor = Color.FromArgb(0, 90, 180);
                btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 115, 230);
            }
            else
            {
                btn.BackColor = Color.FromArgb(245, 247, 250);
                btn.ForeColor = Color.FromArgb(45, 55, 72);
                btn.FlatAppearance.BorderColor = Color.FromArgb(215, 225, 235);
                btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(235, 242, 250);
            }
        }

        private FlowLayoutPanel CreateStackedNumeric(
            string labelText,
            out Label label,
            out NumericUpDown num,
            decimal min,
            decimal max,
            decimal def,
            decimal step,
            int decimals,
            int width,
            float scale)
        {
            var pnl = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0, 0, (int)(20 * scale), (int)(4 * scale))
            };
            label = new Label
            {
                Text = labelText,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.75F),
                ForeColor = Color.FromArgb(50, 50, 50),
                Margin = new Padding(0, 0, 0, (int)(4 * scale)),
                UseMnemonic = false
            };
            num = new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = def,
                Width = width,
                Height = (int)(28 * scale),
                Increment = step,
                DecimalPlaces = decimals,
                Font = new Font("Segoe UI", 9.5F)
            };
            pnl.Controls.Add(label);
            pnl.Controls.Add(num);
            return pnl;
        }

        private void ApplyCharPreset(int chars)
        {
            if (chars <= 0)
            {
                _chkUnlimitedArticleChars.Checked = true;
                _numMaxSummaryChars.Value = 0;
            }
            else
            {
                _chkUnlimitedArticleChars.Checked = false;
                _numMaxSummaryChars.Value = Math.Clamp(chars, _numMaxSummaryChars.Minimum, _numMaxSummaryChars.Maximum);
            }
        }

        private void AdjustBatteryWarningHeight()
        {
            if (_pnlBatteryActiveWarning == null || _lblWarnDesc == null) return;
            _pnlBatteryActiveWarning.Height = Math.Max((int)(78 * _scale), _lblWarnDesc.Bottom + (int)(12 * _scale));
        }

        private void AdjustNoAiNoticeHeight()
        {
            if (_pnlNoAiNoticeBox == null || _lblNoticeText == null) return;
            _pnlNoAiNoticeBox.Height = Math.Max((int)(140 * _scale), _lblNoticeText.Bottom + (int)(14 * _scale));
        }

        private void PopulateEngineDeviceCombo(string selectedDevice)
        {
            if (_cboEngineDevice == null) return;
            string norm = string.Equals(selectedDevice, "Cpu", StringComparison.OrdinalIgnoreCase) ? "Cpu" : "Gpu";
            _cboEngineDevice.Items.Clear();
            _cboEngineDevice.Items.Add(new ComboBoxItem(Lang.T(StringKeys.SettingsEngineDeviceGpu), "Gpu"));
            _cboEngineDevice.Items.Add(new ComboBoxItem(Lang.T(StringKeys.SettingsEngineDeviceCpu), "Cpu"));
            _cboEngineDevice.SelectedIndex = string.Equals(norm, "Cpu", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }

        private Button CreatePillButton(string text, float scale)
        {
            return new Button
            {
                Text = text,
                UseMnemonic = false,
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
            if (this.IsDisposed) return;

            bool onBattery = AppSettings.IsRunningOnBattery();
            bool disableOnBat = _chkDisableAiOnBattery?.Checked ?? _configService.Settings.DisableAiOnBattery;
            bool isLocalBackend = string.Equals(_selectedAiBackend, "KerkenezEngine", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(_selectedAiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(_selectedAiBackend, "Ollama", StringComparison.OrdinalIgnoreCase);
            bool isBatterySaverActive = disableOnBat && onBattery && isLocalBackend;

            if (_lblBatteryStatusBadge != null)
            {
                if (onBattery)
                {
                    _lblBatteryStatusBadge.Text = Lang.T(StringKeys.SettingsBatteryActiveBadge);
                    _lblBatteryStatusBadge.ForeColor = disableOnBat ? Color.FromArgb(180, 100, 0) : Color.FromArgb(90, 90, 90);
                }
                else
                {
                    _lblBatteryStatusBadge.Text = Lang.T(StringKeys.SettingsBatteryAcBadge);
                    _lblBatteryStatusBadge.ForeColor = Color.FromArgb(40, 130, 40);
                }
            }

            if (_pnlBatteryActiveWarning != null)
            {
                _pnlBatteryActiveWarning.Visible = isBatterySaverActive;
                AdjustBatteryWarningHeight();
            }
        }

        private void SelectBackend(string backend)
        {
            if (string.IsNullOrWhiteSpace(backend))
            {
                backend = "KerkenezEngine";
            }

            bool isKerkenez = string.Equals(backend, "KerkenezEngine", StringComparison.OrdinalIgnoreCase);
            bool isLlama = string.Equals(backend, "LlamaCpp", StringComparison.OrdinalIgnoreCase);
            bool isOllama = string.Equals(backend, "Ollama", StringComparison.OrdinalIgnoreCase);
            bool isCloud = string.Equals(backend, "Cloud", StringComparison.OrdinalIgnoreCase);
            bool isNone = string.Equals(backend, "None", StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(backend, "Disabled", StringComparison.OrdinalIgnoreCase);

            _selectedAiBackend = isKerkenez ? "KerkenezEngine"
                : isLlama ? "LlamaCpp"
                : isOllama ? "Ollama"
                : isCloud ? "Cloud"
                : "None";

            UpdateButtonState(_btnBackendKerkenez, isKerkenez);
            UpdateButtonState(_btnBackendLlama, isLlama);
            UpdateButtonState(_btnBackendOllama, isOllama);
            UpdateButtonState(_btnBackendCloud, isCloud);
            UpdateButtonState(_btnBackendNoAi, isNone);

            _pnlKerkenezEngineContainer.Visible = isKerkenez;
            _pnlLlamaContainer.Visible = isLlama;
            _pnlOllamaContainer.Visible = isOllama;
            _pnlCloudContainer.Visible = isCloud;
            _pnlNoAiContainer.Visible = isNone;
            _pnlGlobalParams.Visible = !isNone;

            // Under KerkenezEngine: hide Temperature, Max Tokens, and Batch Summarize (automatically applied from bundle.json; batchSize forced to 1)
            bool showAdvancedLlmKnobs = !isNone && !isKerkenez;
            if (_pnlTempTokensContainer != null) _pnlTempTokensContainer.Visible = showAdvancedLlmKnobs;
            if (_pnlBatchContainer != null) _pnlBatchContainer.Visible = showAdvancedLlmKnobs;

            if (_lblLlmTestResult != null) _lblLlmTestResult.Text = "";
            if (isKerkenez) UpdateEngineStatusUi();
            UpdateBatteryNotice();
        }

        private void UpdateEngineStatusUi()
        {
            if (_lblEngineStatus == null || _btnEngineInstall == null || _btnEngineCheckUpdate == null || _btnEngineUpdate == null)
                return;

            var status = SummarizationEngineInstallerService.GetStatus();
            if (!status.IsInstalled)
            {
                _lblEngineStatus.Text = Lang.T(StringKeys.SettingsEngineStatusNotInstalled);
                _lblEngineStatus.ForeColor = Color.FromArgb(180, 95, 15);
                _btnEngineInstall.Visible = true;
                _btnEngineInstall.Enabled = !_isEngineBusy;
                _btnEngineCheckUpdate.Visible = false;
                _btnEngineUpdate.Visible = false;
            }
            else
            {
                string ver = string.IsNullOrWhiteSpace(status.InstalledVersion) ? "1.0.0" : status.InstalledVersion;
                _lblEngineStatus.Text = Lang.Format(StringKeys.SettingsEngineStatusInstalled, ver);
                _lblEngineStatus.ForeColor = Color.FromArgb(35, 135, 65);
                _btnEngineInstall.Visible = false;
                _btnEngineCheckUpdate.Visible = true;
                _btnEngineCheckUpdate.Enabled = !_isEngineBusy;
                bool hasUpdate = !string.IsNullOrWhiteSpace(_availableEngineUpdateVersion) &&
                                 SummarizationEngineInstallerService.IsNewerVersion(status.InstalledVersion, _availableEngineUpdateVersion);
                _btnEngineUpdate.Visible = hasUpdate;
                if (hasUpdate)
                {
                    _btnEngineUpdate.Text = Lang.Format(StringKeys.SettingsEngineUpdateBtn, _availableEngineUpdateVersion!);
                    _btnEngineUpdate.Enabled = !_isEngineBusy;
                }
            }
        }

        private async Task OnEngineCheckUpdateClick()
        {
            if (_isEngineBusy) return;
            _isEngineBusy = true;
            UpdateEngineStatusUi();
            _lblEngineActionResult.Visible = true;
            _lblEngineActionResult.ForeColor = Color.FromArgb(0, 102, 204);
            _lblEngineActionResult.Text = "Checking GitHub Releases for updates...";

            try
            {
                var check = await SummarizationEngineInstallerService.CheckForUpdateAsync();
                if (IsDisposed) return;

                if (check.Success)
                {
                    _availableEngineUpdateVersion = check.UpdateAvailable ? check.LatestVersion : null;
                    _lblEngineActionResult.ForeColor = check.UpdateAvailable
                        ? Color.FromArgb(180, 100, 0)
                        : Color.FromArgb(35, 135, 65);
                    _lblEngineActionResult.Text = check.Message;
                }
                else
                {
                    _lblEngineActionResult.ForeColor = Color.FromArgb(195, 45, 45);
                    _lblEngineActionResult.Text = check.Message;
                }

                _logger.Report($"[KerkenezEngine] {check.Message}");
            }
            finally
            {
                _isEngineBusy = false;
                if (!IsDisposed) UpdateEngineStatusUi();
            }
        }

        private async Task OnEngineInstallOrUpdateClick()
        {
            if (_isEngineBusy) return;
            _isEngineBusy = true;
            UpdateEngineStatusUi();
            _lblEngineActionResult.Visible = true;
            _lblEngineActionResult.ForeColor = Color.FromArgb(0, 102, 204);
            _lblEngineActionResult.Text = "Preparing download...";

            var progress = new Progress<string>(msg =>
            {
                if (!IsDisposed)
                {
                    _lblEngineActionResult.Visible = true;
                    _lblEngineActionResult.Text = msg;
                }
            });

            try
            {
                var result = await SummarizationEngineInstallerService.InstallOrUpdateFromReleaseAsync(
                    _configService,
                    _llamaManager,
                    progress);

                if (IsDisposed) return;

                _lblEngineActionResult.ForeColor = result.Success
                    ? Color.FromArgb(35, 135, 65)
                    : Color.FromArgb(195, 45, 45);
                _lblEngineActionResult.Text = result.Message;
                _logger.Report($"[KerkenezEngine] {result.Message}");

                if (result.Success)
                {
                    _availableEngineUpdateVersion = null;
                    SelectBackend("KerkenezEngine");
                    SettingsSaved?.Invoke();
                }
            }
            finally
            {
                _isEngineBusy = false;
                if (!IsDisposed) UpdateEngineStatusUi();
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

            string selectedDevice = (_cboEngineDevice?.SelectedItem as ComboBoxItem)?.Value ?? "Gpu";
            int enginePort = (int)(_numEnginePort?.Value ?? SummarizationEngineInstallerService.DefaultPort);

            var tempSettings = new AppSettings
            {
                AiBackend = _selectedAiBackend,
                KerkenezEngineDevice = selectedDevice,
                KerkenezEnginePort = enginePort,
                KerkenezEngineKeepInMemory = _chkEngineKeepInMemory?.Checked ?? true,
                LlamaServerUrl = $"http://127.0.0.1:{(int)_numPort.Value}/v1/chat/completions",
                LlamaModelPath = _txtModelPath.Text.Trim(),
                OllamaServerUrl = _txtOllamaUrl.Text.Trim(),
                OllamaModelName = _txtOllamaModel.Text.Trim(),
                CloudApiUrl = _txtCloudUrl.Text.Trim(),
                CloudApiKey = _txtCloudApiKey.Text.Trim(),
                CloudModelName = _txtCloudModel.Text.Trim()
            };

            bool startedEngineForTest = false;
            try
            {
                if (tempSettings.IsKerkenezEngine)
                {
                    var engineStatus = SummarizationEngineInstallerService.GetStatus();
                    if (!engineStatus.IsInstalled)
                    {
                        _lblLlmTestResult.ForeColor = Color.FromArgb(200, 50, 50);
                        _lblLlmTestResult.Text = Lang.Format(StringKeys.SettingsTestLlmFailed, "Kerkenez Engine is not installed. Click 'Install Engine' first.");
                        return;
                    }

                    if (_llamaManager != null && !await _llamaManager.IsServerReadyAsync("127.0.0.1", enginePort))
                    {
                        _lblLlmTestResult.Text = "Starting Kerkenez Engine...";
                        bool cpuOnly = string.Equals(selectedDevice, "Cpu", StringComparison.OrdinalIgnoreCase);
                        startedEngineForTest = await _llamaManager.StartFromBundleAsync(
                            ConfigService.SummarizationEngineFolder,
                            enginePort,
                            cpuOnly,
                            _logger);
                        if (!startedEngineForTest)
                        {
                            _lblLlmTestResult.ForeColor = Color.FromArgb(200, 50, 50);
                            _lblLlmTestResult.Text = Lang.Format(StringKeys.SettingsTestLlmFailed, "Failed to start Kerkenez Engine. Check Live Logs.");
                            return;
                        }
                    }
                }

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
            }
            finally
            {
                if (startedEngineForTest && !tempSettings.KerkenezEngineKeepInMemory && _llamaManager != null)
                {
                    _llamaManager.Stop(_logger);
                }
                if (!IsDisposed) _btnTestLlm.Enabled = true;
            }
        }

        public void LoadSettings()
        {
            var s = _configService.Settings;

            _chkDisableAiOnBattery.Checked = s.DisableAiOnBattery;
            PopulateEngineDeviceCombo(s.KerkenezEngineDevice);
            _chkEngineKeepInMemory.Checked = s.KerkenezEngineKeepInMemory;
            _chkAutoSummarizeAtLaunch.Checked = s.AutoSummarizeAllAtLaunch;
            _numEnginePort.Value = Math.Clamp(s.KerkenezEnginePort, _numEnginePort.Minimum, _numEnginePort.Maximum);
            SelectBackend(s.AiBackend);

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

            string prevDevice = s.KerkenezEngineDevice;
            int prevEnginePort = s.KerkenezEnginePort;
            s.KerkenezEngineDevice = (_cboEngineDevice.SelectedItem as ComboBoxItem)?.Value ?? "Gpu";
            s.KerkenezEngineKeepInMemory = _chkEngineKeepInMemory.Checked;
            s.KerkenezEnginePort = (int)_numEnginePort.Value;
            s.AutoSummarizeAllAtLaunch = _chkAutoSummarizeAtLaunch.Checked;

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

            bool shouldStopOwnedServer =
                (s.IsKerkenezEngine && (!s.KerkenezEngineKeepInMemory ||
                    !string.Equals(prevDevice, s.KerkenezEngineDevice, StringComparison.OrdinalIgnoreCase) ||
                    prevEnginePort != s.KerkenezEnginePort)) ||
                (string.Equals(s.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase) && !s.KeepModelInVram) ||
                s.IsAiDisabled;

            if (shouldStopOwnedServer && _llamaManager != null && _llamaManager.IsRunning)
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
            s.WindowWidth = 0;
            s.WindowHeight = 0;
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
            _lblSecLlm.Text = "🤖  " + Lang.T(StringKeys.SettingsSecLlm);
            if (_lblBackend != null) _lblBackend.Text = Lang.T(StringKeys.SettingsBackend);
            if (_lblSecBattery != null) _lblSecBattery.Text = "🔋  " + Lang.T(StringKeys.SettingsSecBattery);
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

            if (_btnBackendKerkenez != null) _btnBackendKerkenez.Text = Lang.T(StringKeys.SettingsBackendKerkenez);
            _btnBackendLlama.Text = Lang.T(StringKeys.SettingsBackendLlama);
            _btnBackendOllama.Text = Lang.T(StringKeys.SettingsBackendOllama);
            _btnBackendCloud.Text = Lang.T(StringKeys.SettingsBackendCloud);
            _btnBackendNoAi.Text = Lang.T(StringKeys.SettingsBackendNoAi);

            if (_lblWarnTitle != null) _lblWarnTitle.Text = Lang.T(StringKeys.SettingsBatteryWarnTitle);
            if (_lblWarnDesc != null) _lblWarnDesc.Text = Lang.T(StringKeys.SettingsBatteryWarnDesc);
            AdjustBatteryWarningHeight();

            if (_lblEngineInfo != null) _lblEngineInfo.Text = Lang.T(StringKeys.SettingsEngineInfo);
            if (_btnEngineInstall != null) _btnEngineInstall.Text = Lang.T(StringKeys.SettingsEngineInstallBtn);
            if (_btnEngineCheckUpdate != null) _btnEngineCheckUpdate.Text = Lang.T(StringKeys.SettingsEngineCheckUpdateBtn);
            if (_lblEngineRunOn != null) _lblEngineRunOn.Text = Lang.T(StringKeys.SettingsEngineRunOn);
            if (_cboEngineDevice != null)
            {
                string currentDev = (_cboEngineDevice.SelectedItem as ComboBoxItem)?.Value ?? "Gpu";
                PopulateEngineDeviceCombo(currentDev);
            }
            if (_chkEngineKeepInMemory != null) _chkEngineKeepInMemory.Text = Lang.T(StringKeys.SettingsEngineKeepInMemory);
            if (_chkAutoSummarizeAtLaunch != null) _chkAutoSummarizeAtLaunch.Text = Lang.T(StringKeys.SettingsEngineSummarizeAtLaunch);
            if (_lblEnginePort != null) _lblEnginePort.Text = Lang.T(StringKeys.SettingsEnginePort);
            if (_lblEnginePortHint != null) _lblEnginePortHint.Text = Lang.T(StringKeys.SettingsEnginePortHint);
            UpdateEngineStatusUi();

            if (_lblModel != null) _lblModel.Text = Lang.T(StringKeys.SettingsModel);
            if (_lblLayers != null) _lblLayers.Text = Lang.T(StringKeys.SettingsLayers);
            if (_lblPort != null) _lblPort.Text = Lang.T(StringKeys.SettingsPort);
            if (_lblContextSize != null) _lblContextSize.Text = Lang.T(StringKeys.SettingsContextSize);
            if (_lblOllamaInfo != null) _lblOllamaInfo.Text = "💡 " + Lang.T(StringKeys.SettingsOllamaInfo);
            if (_lblOllamaUrl != null) _lblOllamaUrl.Text = Lang.T(StringKeys.SettingsOllamaUrl);
            if (_lblOllamaModel != null) _lblOllamaModel.Text = Lang.T(StringKeys.SettingsOllamaModel);
            if (_lblOllamaSuggestions != null) _lblOllamaSuggestions.Text = Lang.T(StringKeys.SettingsSuggestions);
            if (_lblPreset != null) _lblPreset.Text = Lang.T(StringKeys.SettingsPreset);
            if (_lblCloudUrl != null) _lblCloudUrl.Text = Lang.T(StringKeys.SettingsCloudUrl);
            if (_lblApiKey != null) _lblApiKey.Text = Lang.T(StringKeys.SettingsApiKey);
            if (_lblCloudModel != null) _lblCloudModel.Text = Lang.T(StringKeys.SettingsCloudModel);
            if (_btnToggleKeyVisibility != null)
            {
                _btnToggleKeyVisibility.Text = _isApiKeyVisible
                    ? ("🔒 " + Lang.T(StringKeys.SettingsCloudHide))
                    : ("👁️ " + Lang.T(StringKeys.SettingsCloudShow));
            }
            if (_lblNoticeHeader != null) _lblNoticeHeader.Text = Lang.T(StringKeys.SettingsNoAiNoticeHeader);
            if (_lblNoticeText != null) _lblNoticeText.Text = Lang.T(StringKeys.SettingsNoAiNoticeText);
            AdjustNoAiNoticeHeight();
            if (_lblTemp != null) _lblTemp.Text = Lang.T(StringKeys.SettingsTemp);
            if (_lblTempDesc != null) _lblTempDesc.Text = Lang.T(StringKeys.SettingsTempDesc);
            if (_lblTokens != null) _lblTokens.Text = Lang.T(StringKeys.SettingsTokens);
            if (_lblTokensDesc != null) _lblTokensDesc.Text = Lang.T(StringKeys.SettingsTokensDesc);
            if (_lblTokenTip != null) _lblTokenTip.Text = Lang.T(StringKeys.SettingsTokenTip);
            if (_lblSummaryCharsHeader != null) _lblSummaryCharsHeader.Text = Lang.T(StringKeys.SettingsSummaryCharsHeader);
            if (_lblSummaryCharsDesc != null) _lblSummaryCharsDesc.Text = Lang.T(StringKeys.SettingsSummaryCharsDesc);
            if (_lblCharPresets != null) _lblCharPresets.Text = Lang.T(StringKeys.SettingsCharPresets);
            if (_chkUnlimitedArticleChars != null) _chkUnlimitedArticleChars.Text = Lang.T(StringKeys.SettingsUnlimitedChars);
            if (_btnCharPreset14k != null) _btnCharPreset14k.Text = Lang.T(StringKeys.SettingsCharPreset14kDefault);
            if (_btnCharPresetInf != null) _btnCharPresetInf.Text = Lang.T(StringKeys.SettingsCharPresetUnlimited);

            _chkDisableAiOnBattery.Text = Lang.T(StringKeys.SettingsBatteryCheckTitle);
            if (_lblBatteryDesc != null) _lblBatteryDesc.Text = Lang.T(StringKeys.SettingsBatteryDesc);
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
            if (_lblWindowWidthScale != null) _lblWindowWidthScale.Text = Lang.T(StringKeys.SettingsWidth);
            if (_lblWindowHeightScale != null) _lblWindowHeightScale.Text = Lang.T(StringKeys.SettingsHeight);
            if (_btnPresetDef != null) _btnPresetDef.Text = Lang.T(StringKeys.SettingsPresetDefault);
            if (_btnPresetComp != null) _btnPresetComp.Text = Lang.T(StringKeys.SettingsPresetCompact);
            if (_btnPresetLrg != null) _btnPresetLrg.Text = Lang.T(StringKeys.SettingsPresetLarge);
            if (_btnResizeWindowNow != null) _btnResizeWindowNow.Text = Lang.T(StringKeys.SettingsResizeWindowNow);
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
