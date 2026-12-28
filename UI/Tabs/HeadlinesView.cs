using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using KerkenezNews.Languages;
using KerkenezNews.Models;
using KerkenezNews.Services;
using KerkenezNews.UI.Controls;

namespace KerkenezNews.UI.Tabs
{
    public class HeadlinesView : UserControl
    {
        private readonly ConfigService _configService;
        private readonly FeedStorageService _storageService;
        private readonly FeedParserService _parserService;
        private readonly LlamaServerManager _llamaManager;
        private readonly LlmSummarizerService _llmService;
        private readonly IProgress<string> _logger;
        private readonly TelemetryService? _telemetryService;
        private readonly NewsRecommendationService? _recommendationService;

        private CancellationTokenSource? _syncCts;
        private CancellationTokenSource? _activeArticleSummaryCts;

        private readonly List<NewsArticle> _allArticles = new();
        private readonly List<NewsArticle> _displayedArticles = new();
        private NewsArticle? _currentArticle;

        // Top Toolbar Controls
        private Panel _topPanel = null!;
        private Button _btnRefresh = null!;
        private Button _btnSummarizeAll = null!;
        private Button _btnCopySummary = null!;
        private Button _btnOpenInBrowser = null!;
        private Button _btnBookmark = null!;
        private Button _btnMarkAllRead = null!;
        private ComboBox _cboCategoryFilter = null!;
        private ComboBox _cboSortOrder = null!;
        private TextBox _txtSearch = null!;
        private ProgressBar _progressBar = null!;
        private ToolTip _topBarToolTip = null!;

        private CancellationTokenSource? _batchSummaryCts;
        private bool _isRateLimitCooldownActive = false;
        private int _rateLimitRemainingSeconds = 0;
        private int _rateLimitProcessedCount = 0;
        private int _rateLimitTotalCount = 0;

        // Main Layout Split Containers
        private SplitContainer _mainSplit = null!;     // Panel1 = Reader + AI Summary (Left/Middle), Panel2 = Headlines List (Right)
        private SplitContainer _middleSplit = null!;   // Top = News Reader, Bottom = AI Summary Card
        private int _headlinesPanelWidth = 320;
        private int _aiSummaryPaneHeight = 200;
        private bool _isInitialSplitSet = false;
        private bool _isInitialMiddleSplitSet = false;
        private Panel _pnlTitleScroll = null!;
        private HScrollBar _hScrollTitle = null!;

        private HeadlineSortMode _currentSortMode = HeadlineSortMode.Recommended;
        private bool _isSyncingSortControls = false;
        private readonly Dictionary<string, string> _currentRecommendationBuckets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Headlines Side Menu Controls (On Right)
        private Label _lblHeadlinesHeader = null!;
        private Button _btnPrevArticle = null!;
        private Button _btnNextArticle = null!;
        private SafeListView _lvArticles = null!;
        private ContextMenuStrip _contextMenu = null!;

        // News Reading Pane Controls
        private Label _lblArticleTitle = null!;
        private Label _lblArticleMeta = null!;
        private MarkdownRichTextBox _rtbArticleBody = null!;

        // AI Summary Card Controls
        private Panel _summaryCard = null!;
        private Label _lblSummaryTitle = null!;
        private Button _btnAskMore = null!;
        private MarkdownRichTextBox _txtSummary = null!;
        private Button _btnRegenerateSummary = null!;

        // Shared Link Hover Tooltip State for Markdown RichTextBoxes
        private ToolTip _linkToolTip = null!;
        private System.Windows.Forms.Timer _linkHoverTimer = null!;
        private MarkdownRichTextBox? _hoverLinkRtb;
        private string? _hoverLinkUrl;

        private readonly SemaphoreSlim _summaryQueueSemaphore = new SemaphoreSlim(1, 1);
        private volatile bool _isBatchSummarizing = false;

        // Ephemeral in-memory Ask More sessions (lazily initialized on first click; cleared on feed refresh or exit)
        private Dictionary<string, AskMoreSession>? _askMoreSessions;
        private Dictionary<string, AskMoreForm>? _openAskMoreForms;

        // Local Telemetry State (dwell timer, impression exposure tracking, programmatic list guard)
        private System.Windows.Forms.Timer _telemetryTimer = null!;
        private readonly Stopwatch _dwellTickWatch = new Stopwatch();
        private readonly Stopwatch _impressionWatch = new Stopwatch();
        private int _telemetryTickCounter = 0;
        private int _viewClickCount = 0;
        private bool _isPopulatingList = false;
        private readonly Dictionary<string, ExposedHeadlineState> _exposedImpressions = new Dictionary<string, ExposedHeadlineState>(StringComparer.OrdinalIgnoreCase);

        // Smooth Chained Reader Scroll State (Summary -> Article Body)
        private System.Windows.Forms.Timer _smoothScrollTimer = null!;
        private readonly Stopwatch _smoothScrollWatch = new Stopwatch();
        private int _scrollHoldDirection = 0; // -1 = Up, +1 = Down, 0 = None
        private long _scrollHoldStartTicks = 0;
        private double _pendingTapScrollPx = 0.0;
        private double _scrollVelocityPxPerSec = 0.0;
        private double _subPixelCarry = 0.0;
        private bool _summaryScrollTelemetrySentForGesture = false;

        private sealed class ExposedHeadlineState
        {
            public NewsArticle Article { get; }
            public int ListPosition { get; set; }
            public long VisibleExposureMs { get; set; }
            public bool WasClicked { get; set; }
            public bool SkipEmitted { get; set; }

            public ExposedHeadlineState(NewsArticle article, int listPosition)
            {
                Article = article;
                ListPosition = listPosition;
            }
        }

        public event Action<string, string>? StatusUpdated;

        public HeadlinesView(
            ConfigService configService,
            FeedStorageService storageService,
            FeedParserService parserService,
            LlamaServerManager llamaManager,
            LlmSummarizerService llmService,
            IProgress<string> logger,
            TelemetryService? telemetryService = null,
            NewsRecommendationService? recommendationService = null)
        {
            _configService = configService;
            _storageService = storageService;
            _parserService = parserService;
            _llamaManager = llamaManager;
            _llmService = llmService;
            _logger = logger;
            _telemetryService = telemetryService;
            _recommendationService = recommendationService;
            _currentSortMode = HeadlineSortModeHelper.ParseOrDefault(_configService.Settings.HeadlineSortOrder);
            if (!_configService.Settings.EnableRecommendations && _currentSortMode == HeadlineSortMode.Recommended)
            {
                _currentSortMode = HeadlineSortMode.DateDesc;
                _configService.Settings.HeadlineSortOrder = nameof(HeadlineSortMode.DateDesc);
                _configService.SaveConfig(notify: false);
            }

            InitializeComponent();
            InitializeTelemetryTimer();
            InitializeSmoothScrollTimer();

            _storageService.ArticlesChanged += OnStorageArticlesChanged;
            _storageService.ArticleUpdated += OnStorageArticleUpdated;
            _storageService.FeedsChanged += OnStorageFeedsChanged;
            _configService.SettingsChanged += OnSettingsChanged;
            LanguageManager.Instance.LanguageChanged += (s, e) => ApplyLocalization();

            LoadArticlesFromStorage();
            _storageService.PurgeExpiredArticles(_configService.Settings.ArticleRetentionDays);
            ApplyLocalization();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            this.BackColor = Color.FromArgb(248, 249, 250);

            float scale = this.DeviceDpi / 96f;
            int initialWidth = _configService.Settings.HeadlinesPaneWidth;
            if (initialWidth < 200 || initialWidth > 1200) initialWidth = 320;
            _headlinesPanelWidth = (int)(initialWidth * scale);

            // 1. Top Action Toolbar
            int topPad = (int)(14 * scale);
            int btnH = (int)(34 * scale);
            int totalTopH = (topPad * 2) + btnH + 2;

            _topPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = totalTopH,
                Padding = new Padding((int)(14 * scale), topPad, (int)(14 * scale), topPad),
                BackColor = Color.White
            };

            _topPanel.Paint += (s, e) =>
            {
                using var p = new Pen(Color.FromArgb(222, 226, 230), 1);
                e.Graphics.DrawLine(p, 0, _topPanel.Height - 1, _topPanel.Width, _topPanel.Height - 1);
            };

            var actionsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                Margin = new Padding(0)
            };

            _topBarToolTip = new ToolTip
            {
                AutoPopDelay = 6000,
                InitialDelay = 300,
                ReshowDelay = 150
            };

            _linkToolTip = new ToolTip
            {
                ShowAlways = true,
                UseAnimation = true,
                UseFading = true,
                AutoPopDelay = 12000
            };

            _linkHoverTimer = new System.Windows.Forms.Timer { Interval = 250 };
            _linkHoverTimer.Tick += OnLinkHoverTimerTick;

            _btnRefresh = CreateToolbarButton("🔄 " + Lang.T(StringKeys.HeadRefresh), true, scale);
            _btnRefresh.Click += async (s, e) => await SyncFeedsAsync();
            _topBarToolTip.SetToolTip(_btnRefresh, Lang.T(StringKeys.HeadRefreshTip));

            _btnSummarizeAll = CreateToolbarButton("✨ " + Lang.T(StringKeys.HeadSummarizeAll), false, scale);
            _btnSummarizeAll.Click += async (s, e) => await SummarizeAllUnsummarizedAsync();
            _topBarToolTip.SetToolTip(_btnSummarizeAll, Lang.T(StringKeys.HeadSummarizeAllTip));

            _btnCopySummary = CreateToolbarButton("📋 " + Lang.T(StringKeys.HeadCopySummary), false, scale);
            _btnCopySummary.Click += OnCopySummaryClick;
            _topBarToolTip.SetToolTip(_btnCopySummary, Lang.T(StringKeys.HeadCopySummaryTip));

            _btnOpenInBrowser = CreateToolbarButton("🌐", false, scale);
            _btnOpenInBrowser.Click += OnOpenInBrowserClick;
            _topBarToolTip.SetToolTip(_btnOpenInBrowser, Lang.T(StringKeys.HeadOpenBrowserTip));

            _btnBookmark = CreateToolbarButton("⭐", false, scale);
            _btnBookmark.Click += OnToggleBookmarkClick;
            _topBarToolTip.SetToolTip(_btnBookmark, Lang.T(StringKeys.HeadBookmarkTip));

            _btnMarkAllRead = CreateToolbarButton("✓✓", false, scale);
            _btnMarkAllRead.Click += (s, e) =>
            {
                FlushQualifiedImpressions(TelemetrySkipReasons.BulkMarkedRead, minExposureMs: 1000);
                _storageService.MarkAllAsRead();
                _logger.Report("[Headlines] Marked all articles as read.");
            };
            _topBarToolTip.SetToolTip(_btnMarkAllRead, Lang.T(StringKeys.HeadMarkAllReadTip));

            _cboCategoryFilter = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = (int)(135 * scale),
                Height = (int)(28 * scale),
                Margin = new Padding((int)(4 * scale), (int)(3 * scale), (int)(4 * scale), 0),
                Font = new Font("Segoe UI", 9F)
            };
            PopulateCategories();
            _cboCategoryFilter.SelectedIndexChanged += (s, e) => ApplyFilter();

            _cboSortOrder = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = (int)(160 * scale),
                Height = (int)(28 * scale),
                Margin = new Padding((int)(2 * scale), (int)(3 * scale), (int)(4 * scale), 0),
                Font = new Font("Segoe UI", 9F)
            };
            PopulateSortOrderMenu();
            _cboSortOrder.SelectedIndexChanged += OnSortOrderDropdownChanged;

            _txtSearch = new TextBox
            {
                Width = (int)(160 * scale),
                Height = (int)(28 * scale),
                Margin = new Padding((int)(4 * scale), (int)(3 * scale), 0, 0),
                Font = new Font("Segoe UI", 9F),
                PlaceholderText = Lang.T(StringKeys.HeadSearchPlaceholder)
            };
            _txtSearch.TextChanged += (s, e) => ApplyFilter();
            _topBarToolTip.SetToolTip(_cboCategoryFilter, Lang.T(StringKeys.HeadCategoryFilterTip));
            _topBarToolTip.SetToolTip(_cboSortOrder, Lang.T(StringKeys.HeadOrderTip));
            _topBarToolTip.SetToolTip(_txtSearch, "Search articles by title, source, or text content");

            actionsFlow.Controls.Add(_btnRefresh);
            actionsFlow.Controls.Add(_btnSummarizeAll);
            actionsFlow.Controls.Add(_btnCopySummary);
            actionsFlow.Controls.Add(_btnOpenInBrowser);
            actionsFlow.Controls.Add(_btnBookmark);
            actionsFlow.Controls.Add(_btnMarkAllRead);
            actionsFlow.Controls.Add(_cboCategoryFilter);
            actionsFlow.Controls.Add(_cboSortOrder);
            actionsFlow.Controls.Add(_txtSearch);

            _progressBar = new ProgressBar
            {
                Height = Math.Max(3, (int)(3 * scale)),
                Visible = false,
                Style = ProgressBarStyle.Marquee
            };

            void UpdateProgressBarBounds()
            {
                int barH = Math.Max(3, (int)(3 * scale));
                int btnBottom = topPad + btnH;
                int bottomBorderY = _topPanel.Height - 1;
                int gap = bottomBorderY - btnBottom;
                int barY = btnBottom + Math.Max(0, (gap - barH) / 2);

                int startX = actionsFlow.Left + _btnRefresh.Left;
                int endX = actionsFlow.Left + _txtSearch.Right;
                int barW = Math.Max(50, endX - startX);

                _progressBar.SetBounds(startX, barY, barW, barH);
                _progressBar.BringToFront();
            }

            _topPanel.Resize += (s, e) => UpdateProgressBarBounds();
            _topPanel.Layout += (s, e) => UpdateProgressBarBounds();
            _topPanel.Controls.Add(_progressBar);
            _topPanel.Controls.Add(actionsFlow);

            // 2. Main Split: Panel1 = News Reader + AI Summary (Left/Middle), Panel2 = Headlines list (Right)
            _mainSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                FixedPanel = FixedPanel.Panel2,
                SplitterWidth = 6,
                Padding = new Padding(12, 10, 12, 10)
            };

            _mainSplit.SplitterMoved += (s, e) =>
            {
                if (_mainSplit.Width > 0 && _isInitialSplitSet)
                {
                    _headlinesPanelWidth = Math.Max(200, _mainSplit.Width - _mainSplit.SplitterDistance);
                    float scaleFactor = this.DeviceDpi / 96f;
                    int unscaled = (int)Math.Round(_headlinesPanelWidth / scaleFactor);
                    if (_configService.Settings.HeadlinesPaneWidth != unscaled)
                    {
                        _configService.Settings.HeadlinesPaneWidth = unscaled;
                        _configService.SaveConfig();
                    }
                }
            };

            // --- Panel 1: Middle Pane (Reader + AI Summary) ---
            int initialSummaryH = _configService.Settings.AiSummaryPaneHeight;
            if (initialSummaryH < 80 || initialSummaryH > 1200) initialSummaryH = 200;
            _aiSummaryPaneHeight = (int)(initialSummaryH * scale);

            _middleSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                FixedPanel = FixedPanel.Panel2,
                SplitterWidth = Math.Max(3, (int)(3 * scale)),
                BackColor = Color.FromArgb(222, 226, 230)
            };
            _middleSplit.Panel1.BackColor = Color.White;
            _middleSplit.Panel2.BackColor = Color.FromArgb(245, 250, 255);

            _middleSplit.SplitterMoved += (s, e) =>
            {
                if (_middleSplit.Height > 0 && !_middleSplit.Panel2Collapsed && _isInitialMiddleSplitSet)
                {
                    _aiSummaryPaneHeight = Math.Max(80, _middleSplit.Height - _middleSplit.SplitterDistance);
                    float scaleFactor = this.DeviceDpi / 96f;
                    int unscaled = (int)Math.Round(_aiSummaryPaneHeight / scaleFactor);
                    if (unscaled >= 80 && unscaled <= 1200 && _configService.Settings.AiSummaryPaneHeight != unscaled)
                    {
                        _configService.Settings.AiSummaryPaneHeight = unscaled;
                        _configService.SaveConfig(notify: false);
                    }
                }
            };

            // Middle Top: The News Reading Pane (Clean 2px bottom padding removes extra white line)
            var readerPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding((int)(14 * scale), (int)(14 * scale), (int)(14 * scale), (int)(2 * scale))
            };

            var metaHeader = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 0, 0, (int)(10 * scale))
            };

            _pnlTitleScroll = new Panel
            {
                Dock = DockStyle.Top,
                AutoScroll = false,
                Height = (int)(32 * scale),
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            _lblArticleTitle = new Label
            {
                Text = Lang.T(StringKeys.HeadNoArticleSelected),
                Location = new Point(0, 0),
                AutoSize = true,
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(20, 20, 20),
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                UseMnemonic = false
            };

            _hScrollTitle = new HScrollBar
            {
                Dock = DockStyle.Top,
                Height = Math.Max(12, (int)(15 * scale)),
                Visible = false,
                Margin = new Padding(0, (int)(2 * scale), 0, (int)(3 * scale))
            };

            _hScrollTitle.Scroll += (s, e) =>
            {
                _lblArticleTitle.Left = -e.NewValue;
            };

            void HandleTitleMouseWheel(object? s, MouseEventArgs e)
            {
                if (!_hScrollTitle.Visible) return;
                int delta = (e.Delta > 0 ? -1 : 1) * Math.Max(15, _hScrollTitle.SmallChange * 2);
                int maxScroll = Math.Max(0, _hScrollTitle.Maximum - _hScrollTitle.LargeChange + 1);
                int newVal = Math.Clamp(_hScrollTitle.Value + delta, 0, maxScroll);
                _hScrollTitle.Value = newVal;
                _lblArticleTitle.Left = -newVal;
            }

            _pnlTitleScroll.MouseWheel += HandleTitleMouseWheel;
            _lblArticleTitle.MouseWheel += HandleTitleMouseWheel;

            _pnlTitleScroll.Controls.Add(_lblArticleTitle);
            _pnlTitleScroll.Resize += (s, e) => AdjustTitleScroll();

            _lblArticleMeta = new Label
            {
                Text = $"{Lang.T(StringKeys.HeadMetaSource)} -   •   {Lang.T(StringKeys.HeadMetaPublished)} -",
                Dock = DockStyle.Top,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(120, 120, 120),
                Margin = Padding.Empty,
                Padding = new Padding(0, (int)(4 * scale), 0, (int)(10 * scale)),
                UseMnemonic = false
            };

            metaHeader.Controls.Add(_lblArticleMeta);
            metaHeader.Controls.Add(_hScrollTitle);
            metaHeader.Controls.Add(_pnlTitleScroll);

            _rtbArticleBody = new MarkdownRichTextBox
            {
                Dock = DockStyle.Fill,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                BackColor = Color.White,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 10F)
            };
            _rtbArticleBody.VScroll += (s, e) => SampleCurrentArticleScroll();
            _rtbArticleBody.MouseWheel += (s, e) =>
            {
                StopSmoothScroll();
                SampleCurrentArticleScroll();
            };
            _rtbArticleBody.MouseDown += (s, e) => StopSmoothScroll();
            _rtbArticleBody.KeyUp += (s, e) => SampleCurrentArticleScroll();
            AttachMarkdownLinkEvents(_rtbArticleBody, isSummaryBox: false);

            readerPanel.Controls.Add(_rtbArticleBody);
            readerPanel.Controls.Add(metaHeader);
            _middleSplit.Panel1.Controls.Add(readerPanel);

            // Middle Bottom: AI Summary Card
            _summaryCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(245, 250, 255),
                Padding = new Padding(12)
            };

            _summaryCard.Paint += (s, e) =>
            {
                using var p = new Pen(Color.FromArgb(180, 215, 250), 1);
                e.Graphics.DrawRectangle(p, 0, 0, _summaryCard.Width - 1, _summaryCard.Height - 1);
            };

            var summaryHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)(30 * scale),
                Padding = new Padding(0, 0, 0, (int)(4 * scale))
            };

            _lblSummaryTitle = new Label
            {
                Text = "✨ " + Lang.T(StringKeys.HeadAiSummaryTitle),
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 102, 204),
                Padding = new Padding(0, (int)(3 * scale), 0, 0),
                UseMnemonic = false
            };

            var rightSummaryFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0)
            };

            _btnRegenerateSummary = new Button
            {
                Text = "🔄 " + Lang.T(StringKeys.HeadAiBtnRegenerate),
                UseMnemonic = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding((int)(6 * scale), (int)(1 * scale), (int)(6 * scale), (int)(1 * scale)),
                FlatStyle = FlatStyle.System,
                Font = new Font("Segoe UI", 8.5F),
                Cursor = Cursors.Hand,
                Margin = new Padding(0)
            };
            _btnRegenerateSummary.Click += async (s, e) =>
            {
                if (_currentArticle != null) _telemetryService?.RecordManualSummaryRequested(_currentArticle.Id);
                await SummarizeCurrentArticleAsync();
            };

            _btnAskMore = new Button
            {
                Text = "💬 " + Lang.T(StringKeys.HeadBtnAskMore),
                UseMnemonic = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding((int)(8 * scale), (int)(1 * scale), (int)(8 * scale), (int)(1 * scale)),
                FlatStyle = FlatStyle.System,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, (int)(6 * scale), 0),
                Enabled = false
            };
            _btnAskMore.Click += OnAskMoreClick;

            _topBarToolTip.SetToolTip(_btnRegenerateSummary, Lang.T(StringKeys.HeadAiResummarizeTip));
            _topBarToolTip.SetToolTip(_btnAskMore, Lang.T(StringKeys.HeadTipAskMore));

            rightSummaryFlow.Controls.Add(_btnRegenerateSummary);
            rightSummaryFlow.Controls.Add(_btnAskMore);

            summaryHeader.Controls.Add(_lblSummaryTitle);
            summaryHeader.Controls.Add(rightSummaryFlow);

            _txtSummary = new MarkdownRichTextBox
            {
                Dock = DockStyle.Fill,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                BackColor = Color.FromArgb(245, 250, 255),
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.75F, FontStyle.Regular),
                PlaceholderText = Lang.T(StringKeys.HeadAiSummaryPlaceholder)
            };
            _txtSummary.MouseWheel += (s, e) =>
            {
                StopSmoothScroll();
                if (_currentArticle != null) _telemetryService?.RecordSummaryInteraction(_currentArticle.Id);
            };
            _txtSummary.MouseDown += (s, e) =>
            {
                StopSmoothScroll();
                if (_currentArticle != null) _telemetryService?.RecordSummaryInteraction(_currentArticle.Id);
            };
            AttachMarkdownLinkEvents(_txtSummary, isSummaryBox: true);

            _summaryCard.Controls.Add(_txtSummary);
            _summaryCard.Controls.Add(summaryHeader);
            _middleSplit.Panel2.Controls.Add(_summaryCard);

            _mainSplit.Panel1.Controls.Add(_middleSplit);

            // --- Panel 2: Headlines Side Menu (ON THE RIGHT) ---
            var pnlHeadlinesSide = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White
            };

            int headerH = (int)(32 * scale);
            var pnlHeadlinesHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = headerH,
                BackColor = Color.White,
                Padding = new Padding((int)(8 * scale), 0, SystemInformation.VerticalScrollBarWidth + (int)(2 * scale), 0)
            };

            _lblHeadlinesHeader = new Label
            {
                Text = Lang.Format(StringKeys.HeadArticlesCount, 0, 0),
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(40, 40, 40),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, 0, (int)(6 * scale), 0),
                UseMnemonic = false
            };

            int navBtnW = (int)(30 * scale);
            int navBtnH = (int)(24 * scale);
            int navPadV = Math.Max(2, (headerH - navBtnH) / 2);

            var navButtonsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = Padding.Empty,
                Padding = new Padding(0, navPadV, 0, navPadV),
                BackColor = Color.White
            };

            _btnPrevArticle = new Button
            {
                Text = "←",
                UseMnemonic = false,
                Width = navBtnW,
                Height = navBtnH,
                FlatStyle = FlatStyle.System,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, (int)(3 * scale), 0),
                Enabled = false,
                AccessibleName = Lang.T(StringKeys.HeadNavPrev)
            };
            _btnPrevArticle.Click += (s, e) => SelectPreviousArticle();

            _btnNextArticle = new Button
            {
                Text = "→",
                UseMnemonic = false,
                Width = navBtnW,
                Height = navBtnH,
                FlatStyle = FlatStyle.System,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = Padding.Empty,
                Enabled = false,
                AccessibleName = Lang.T(StringKeys.HeadNavNext)
            };
            _btnNextArticle.Click += (s, e) => SelectNextArticle();

            _topBarToolTip.SetToolTip(_btnPrevArticle, Lang.T(StringKeys.HeadNavPrevTip));
            _topBarToolTip.SetToolTip(_btnNextArticle, Lang.T(StringKeys.HeadNavNextTip));

            navButtonsFlow.Controls.Add(_btnPrevArticle);
            navButtonsFlow.Controls.Add(_btnNextArticle);
            pnlHeadlinesHeader.Controls.Add(_lblHeadlinesHeader);
            pnlHeadlinesHeader.Controls.Add(navButtonsFlow);

            _lvArticles = new SafeListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9F),
                ShowGroups = true,
                MultiSelect = false,
                ShowItemToolTips = true
            };
            SetupListViewColumns();
            _lvArticles.ColumnWidthChanged += OnArticleColumnWidthChanged;
            _lvArticles.ColumnClick += OnArticleColumnClick;
            _lvArticles.SelectedIndexChanged += OnArticleSelected;

            // Context Menu
            _contextMenu = new ContextMenuStrip();
            _contextMenu.Items.Add(new ToolStripMenuItem("Open in Browser", null, (s, e) => OnOpenInBrowserClick(s, e)));
            _contextMenu.Items.Add(new ToolStripMenuItem("Toggle Bookmark", null, (s, e) => OnToggleBookmarkClick(s, e)));
            _contextMenu.Items.Add(new ToolStripMenuItem("Generate AI Summary", null, async (s, e) =>
            {
                if (_currentArticle != null) _telemetryService?.RecordManualSummaryRequested(_currentArticle.Id);
                await SummarizeCurrentArticleAsync();
            }));
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add(new ToolStripMenuItem("Mark as Read/Unread", null, (s, e) => ToggleCurrentArticleRead()));
            _lvArticles.ContextMenuStrip = _contextMenu;

            pnlHeadlinesSide.Controls.Add(_lvArticles);
            pnlHeadlinesSide.Controls.Add(pnlHeadlinesHeader);
            _mainSplit.Panel2.Controls.Add(pnlHeadlinesSide);

            this.Controls.Add(_mainSplit);
            this.Controls.Add(_topPanel);

            this.Load += (s, e) =>
            {
                ApplyAiModeLayout();
                AdjustSplitter();
                AdjustMiddleSplitter();
            };
            this.Resize += (s, e) =>
            {
                AdjustSplitter();
                AdjustMiddleSplitter();
            };
        }

        private void AdjustSplitter()
        {
            if (_mainSplit == null || _mainSplit.Width <= 0) return;
            try
            {
                int targetDistance = Math.Max(200, _mainSplit.Width - _headlinesPanelWidth);
                if (targetDistance > 0 && targetDistance < _mainSplit.Width - 100)
                {
                    _mainSplit.SplitterDistance = targetDistance;
                    _isInitialSplitSet = true;
                }
            }
            catch { }
        }

        private void AdjustMiddleSplitter()
        {
            if (_middleSplit == null || _middleSplit.Height <= 0 || _middleSplit.Panel2Collapsed) return;
            try
            {
                int targetDistance = Math.Max(100, _middleSplit.Height - _aiSummaryPaneHeight);
                if (targetDistance > 80 && targetDistance < _middleSplit.Height - 60)
                {
                    _middleSplit.SplitterDistance = targetDistance;
                    _isInitialMiddleSplitSet = true;
                }
            }
            catch { }
        }

        private void AdjustTitleScroll()
        {
            if (_pnlTitleScroll == null || _lblArticleTitle == null || _hScrollTitle == null) return;

            float scale = this.DeviceDpi / 96f;
            int availW = _pnlTitleScroll.ClientSize.Width;
            if (availW <= 0) availW = _pnlTitleScroll.Width;
            int textW = _lblArticleTitle.PreferredWidth;

            int targetH = _lblArticleTitle.PreferredHeight + (int)(2 * scale);
            if (_pnlTitleScroll.Height != targetH)
            {
                _pnlTitleScroll.Height = targetH;
            }

            if (textW > availW && availW > 50)
            {
                _hScrollTitle.Visible = true;
                _hScrollTitle.Minimum = 0;
                _hScrollTitle.Maximum = textW;
                _hScrollTitle.LargeChange = Math.Max(1, availW);
                _hScrollTitle.SmallChange = Math.Max(1, (int)(20 * scale));

                int maxScroll = Math.Max(0, textW - availW);
                int currentVal = Math.Clamp(-_lblArticleTitle.Left, 0, maxScroll);
                _hScrollTitle.Value = currentVal;
                _lblArticleTitle.Left = -currentVal;
            }
            else
            {
                _hScrollTitle.Visible = false;
                _hScrollTitle.Value = 0;
                _lblArticleTitle.Left = 0;
            }
        }

        private Button CreateToolbarButton(string text, bool isBold, float scale)
        {
            return new Button
            {
                Text = text,
                UseMnemonic = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding((int)(7 * scale), (int)(5 * scale), (int)(7 * scale), (int)(5 * scale)),
                Margin = new Padding(0, 0, (int)(4 * scale), 0),
                FlatStyle = FlatStyle.System,
                Font = new Font("Segoe UI", 9F, isBold ? FontStyle.Bold : FontStyle.Regular),
                Cursor = Cursors.Hand
            };
        }

        private bool _isUpdatingColumns = false;

        private void SetupListViewColumns()
        {
            _isUpdatingColumns = true;
            try
            {
                var s = _configService.Settings;
                _lvArticles.BeginUpdate();
                _lvArticles.Columns.Clear();
                _lvArticles.Columns.Add(Lang.T(StringKeys.HeadColTitle), s.ColumnWidthTitle >= 40 ? s.ColumnWidthTitle : 195);
                _lvArticles.Columns.Add(Lang.T(StringKeys.HeadColFeed), s.ColumnWidthSource >= 30 ? s.ColumnWidthSource : 70);
                _lvArticles.Columns.Add(Lang.T(StringKeys.HeadColDate), s.ColumnWidthDate >= 30 ? s.ColumnWidthDate : 55);
                UpdateColumnHeaderSortIndicatorsInternal();
                _lvArticles.EndUpdate();
            }
            finally
            {
                _isUpdatingColumns = false;
            }
        }

        private void OnArticleColumnClick(object? sender, ColumnClickEventArgs e)
        {
            if (e.Column < 0 || e.Column >= 3) return;

            HeadlineSortMode nextMode = e.Column switch
            {
                0 => _currentSortMode == HeadlineSortMode.TitleAsc ? HeadlineSortMode.TitleDesc : HeadlineSortMode.TitleAsc,
                1 => _currentSortMode == HeadlineSortMode.SourceAsc ? HeadlineSortMode.SourceDesc : HeadlineSortMode.SourceAsc,
                2 => _currentSortMode == HeadlineSortMode.DateDesc ? HeadlineSortMode.DateAsc : HeadlineSortMode.DateDesc,
                _ => _currentSortMode
            };

            ApplySortModeChange(nextMode, syncDropdown: true);
        }

        private void OnSortOrderDropdownChanged(object? sender, EventArgs e)
        {
            if (_isSyncingSortControls) return;
            if (_cboSortOrder?.SelectedItem is SortOrderMenuItem item)
            {
                ApplySortModeChange(item.Mode, syncDropdown: false);
            }
        }

        private void ApplySortModeChange(HeadlineSortMode newMode, bool syncDropdown)
        {
            _currentSortMode = newMode;
            _configService.Settings.HeadlineSortOrder = _currentSortMode.ToString();
            _configService.SaveConfig(notify: false);

            if (syncDropdown)
            {
                SyncSortOrderDropdownSelection();
            }

            UpdateColumnHeaderSortIndicators();
            ApplyFilter();
        }

        private void SyncSortOrderDropdownSelection()
        {
            if (_cboSortOrder == null) return;
            _isSyncingSortControls = true;
            try
            {
                for (int i = 0; i < _cboSortOrder.Items.Count; i++)
                {
                    if (_cboSortOrder.Items[i] is SortOrderMenuItem item && item.Mode == _currentSortMode)
                    {
                        if (_cboSortOrder.SelectedIndex != i)
                        {
                            _cboSortOrder.SelectedIndex = i;
                        }
                        return;
                    }
                }
            }
            finally
            {
                _isSyncingSortControls = false;
            }
        }

        private void UpdateColumnHeaderSortIndicators()
        {
            if (_lvArticles == null || _lvArticles.Columns.Count < 3) return;
            _isUpdatingColumns = true;
            try
            {
                _lvArticles.BeginUpdate();
                UpdateColumnHeaderSortIndicatorsInternal();
                _lvArticles.EndUpdate();
            }
            finally
            {
                _isUpdatingColumns = false;
            }
        }

        private void UpdateColumnHeaderSortIndicatorsInternal()
        {
            if (_lvArticles == null || _lvArticles.Columns.Count < 3) return;

            string titleText = Lang.T(StringKeys.HeadColTitle);
            string sourceText = Lang.T(StringKeys.HeadColFeed);
            string dateText = Lang.T(StringKeys.HeadColDate);

            string titleArrow = _currentSortMode switch
            {
                HeadlineSortMode.TitleAsc => "  ▲",
                HeadlineSortMode.TitleDesc => "  ▼",
                _ => ""
            };
            string sourceArrow = _currentSortMode switch
            {
                HeadlineSortMode.SourceAsc => "  ▲",
                HeadlineSortMode.SourceDesc => "  ▼",
                _ => ""
            };
            string dateArrow = _currentSortMode switch
            {
                HeadlineSortMode.DateAsc => "  ▲",
                HeadlineSortMode.DateDesc => "  ▼",
                _ => ""
            };

            _lvArticles.Columns[0].Text = titleText + titleArrow;
            _lvArticles.Columns[1].Text = sourceText + sourceArrow;
            _lvArticles.Columns[2].Text = dateText + dateArrow;
        }

        private void OnArticleColumnWidthChanged(object? sender, ColumnWidthChangedEventArgs e)
        {
            if (_isUpdatingColumns || _lvArticles.Columns.Count < 3) return;
            var s = _configService.Settings;
            s.ColumnWidthTitle = _lvArticles.Columns[0].Width;
            s.ColumnWidthSource = _lvArticles.Columns[1].Width;
            s.ColumnWidthDate = _lvArticles.Columns[2].Width;
            _configService.SaveConfig(notify: false);
        }

        private sealed class SortOrderMenuItem
        {
            public HeadlineSortMode Mode { get; }
            public string DisplayText { get; }

            public SortOrderMenuItem(HeadlineSortMode mode, string displayText)
            {
                Mode = mode;
                DisplayText = displayText;
            }

            public override string ToString() => DisplayText;
        }

        private void PopulateCategories()
        {
            string? currentSelection = _cboCategoryFilter.SelectedItem as string;
            _cboCategoryFilter.Items.Clear();
            _cboCategoryFilter.Items.Add(Lang.T(StringKeys.HeadCategoryAll));

            var categoriesSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (FeedCategory cat in Enum.GetValues(typeof(FeedCategory)))
            {
                if (cat != FeedCategory.All)
                {
                    string name = cat.GetDisplayName();
                    if (categoriesSet.Add(name))
                    {
                        _cboCategoryFilter.Items.Add(name);
                    }
                }
            }

            int reselectIndex = 0;
            if (!string.IsNullOrEmpty(currentSelection))
            {
                int idx = _cboCategoryFilter.Items.IndexOf(currentSelection);
                if (idx >= 0) reselectIndex = idx;
            }
            _cboCategoryFilter.SelectedIndex = reselectIndex;
        }

        private void PopulateSortOrderMenu()
        {
            if (_cboSortOrder == null) return;

            _isSyncingSortControls = true;
            try
            {
                _cboSortOrder.Items.Clear();
                if (_configService.Settings.EnableRecommendations)
                {
                    _cboSortOrder.Items.Add(new SortOrderMenuItem(HeadlineSortMode.Recommended, "✨ " + Lang.T(StringKeys.HeadOrderRecommended)));
                }
                _cboSortOrder.Items.Add(new SortOrderMenuItem(HeadlineSortMode.DateDesc, "🕒 " + Lang.T(StringKeys.HeadOrderDateDesc)));
                _cboSortOrder.Items.Add(new SortOrderMenuItem(HeadlineSortMode.DateAsc, "🕰️ " + Lang.T(StringKeys.HeadOrderDateAsc)));
                _cboSortOrder.Items.Add(new SortOrderMenuItem(HeadlineSortMode.TitleAsc, "🔤 " + Lang.T(StringKeys.HeadOrderTitleAsc)));
                _cboSortOrder.Items.Add(new SortOrderMenuItem(HeadlineSortMode.TitleDesc, "🔤 " + Lang.T(StringKeys.HeadOrderTitleDesc)));
                _cboSortOrder.Items.Add(new SortOrderMenuItem(HeadlineSortMode.SourceAsc, "📰 " + Lang.T(StringKeys.HeadOrderSourceAsc)));
                _cboSortOrder.Items.Add(new SortOrderMenuItem(HeadlineSortMode.SourceDesc, "📰 " + Lang.T(StringKeys.HeadOrderSourceDesc)));
            }
            finally
            {
                _isSyncingSortControls = false;
            }

            SyncSortOrderDropdownSelection();
            UpdateColumnHeaderSortIndicators();
        }

        public void ApplyLocalization()
        {
            if (this.IsDisposed) return;

            _btnRefresh.Text = "🔄 " + Lang.T(StringKeys.HeadRefresh);
            _btnSummarizeAll.Text = "✨ " + Lang.T(StringKeys.HeadSummarizeAll);
            _topBarToolTip.SetToolTip(_btnSummarizeAll, Lang.T(StringKeys.HeadSummarizeAllTip));
            _btnCopySummary.Text = "📋 " + Lang.T(StringKeys.HeadCopySummary);
            _btnBookmark.Text = "⭐";
            _btnMarkAllRead.Text = "✓✓";
            _txtSearch.PlaceholderText = Lang.T(StringKeys.HeadSearchPlaceholder);
            _lblSummaryTitle.Text = "✨ " + Lang.T(StringKeys.HeadAiSummaryTitle);
            if (_btnAskMore != null) _btnAskMore.Text = "💬 " + Lang.T(StringKeys.HeadBtnAskMore);
            _txtSummary.PlaceholderText = Lang.T(StringKeys.HeadAiSummaryPlaceholder);
            _btnRegenerateSummary.Text = "🔄 " + Lang.T(StringKeys.HeadAiBtnRegenerate);

            SetupListViewColumns();
            UpdateHeaderTitle();
            if (_topBarToolTip != null)
            {
                if (_cboCategoryFilter != null) _topBarToolTip.SetToolTip(_cboCategoryFilter, Lang.T(StringKeys.HeadCategoryFilterTip));
                if (_cboSortOrder != null) _topBarToolTip.SetToolTip(_cboSortOrder, Lang.T(StringKeys.HeadOrderTip));
                if (_btnAskMore != null) _topBarToolTip.SetToolTip(_btnAskMore, Lang.T(StringKeys.HeadTipAskMore));
                if (_btnRegenerateSummary != null) _topBarToolTip.SetToolTip(_btnRegenerateSummary, Lang.T(StringKeys.HeadAiResummarizeTip));
                if (_btnPrevArticle != null)
                {
                    _btnPrevArticle.AccessibleName = Lang.T(StringKeys.HeadNavPrev);
                    _topBarToolTip.SetToolTip(_btnPrevArticle, Lang.T(StringKeys.HeadNavPrevTip));
                }
                if (_btnNextArticle != null)
                {
                    _btnNextArticle.AccessibleName = Lang.T(StringKeys.HeadNavNext);
                    _topBarToolTip.SetToolTip(_btnNextArticle, Lang.T(StringKeys.HeadNavNextTip));
                }
            }
            PopulateCategories();
            PopulateSortOrderMenu();
            ApplyFilter();
        }

        public void ApplyAiModeLayout()
        {
            if (this.IsDisposed || _middleSplit == null) return;

            bool isAiDisabled = _configService.Settings.IsAiDisabled;

            if (isAiDisabled)
            {
                _llamaManager.Stop(_logger);
            }

            if (_btnSummarizeAll != null) _btnSummarizeAll.Visible = !isAiDisabled;
            if (_btnCopySummary != null) _btnCopySummary.Visible = !isAiDisabled;

            UpdateSummaryPaneVisibility(_currentArticle);
            if (_currentArticle != null)
            {
                UpdateArticleMetaLabel(_currentArticle);
            }
        }

        private void UpdateSummaryPaneVisibility(NewsArticle? article)
        {
            if (_middleSplit == null) return;

            bool isAiDisabled = _configService.Settings.IsAiDisabled;
            if (_btnAskMore != null)
            {
                _btnAskMore.Visible = !isAiDisabled;
                _btnAskMore.Enabled = article != null && !isAiDisabled;
            }

            if (!isAiDisabled)
            {
                // In AI mode, the summary pane is visible
                _middleSplit.Panel2Collapsed = false;
                AdjustMiddleSplitter();
                return;
            }

            // In No-AI Mode: Collapse the summary pane so news reader box takes full height!
            bool hasPreExistingSummary = article != null &&
                                         !string.IsNullOrWhiteSpace(article.Summary) &&
                                         !article.Summary.StartsWith("(Could not reach", StringComparison.OrdinalIgnoreCase);

            _middleSplit.Panel2Collapsed = !hasPreExistingSummary;
            if (hasPreExistingSummary)
            {
                AdjustMiddleSplitter();
            }
        }

        private void OnSettingsChanged()
        {
            float scale = this.DeviceDpi / 96f;
            int targetWidth = _configService.Settings.HeadlinesPaneWidth;
            if (targetWidth < 200 || targetWidth > 1200) targetWidth = 320;
            _headlinesPanelWidth = (int)(targetWidth * scale);

            int targetSummaryH = _configService.Settings.AiSummaryPaneHeight;
            if (targetSummaryH < 80 || targetSummaryH > 1200) targetSummaryH = 200;
            _aiSummaryPaneHeight = (int)(targetSummaryH * scale);

            AdjustSplitter();
            AdjustMiddleSplitter();
            ApplyAiModeLayout();
            _storageService.PurgeExpiredArticles(_configService.Settings.ArticleRetentionDays);
            if (!_configService.Settings.EnableRecommendations && _currentSortMode == HeadlineSortMode.Recommended)
            {
                _currentSortMode = HeadlineSortMode.DateDesc;
                _configService.Settings.HeadlineSortOrder = nameof(HeadlineSortMode.DateDesc);
                _configService.SaveConfig(notify: false);
            }
            PopulateCategories();
            PopulateSortOrderMenu();
            ApplyFilter();
        }

        private void OnStorageArticlesChanged()
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(OnStorageArticlesChanged));
                return;
            }
            LoadArticlesFromStorage();
        }

        private void OnStorageArticleUpdated(NewsArticle updatedArticle)
        {
            if (this.IsDisposed) return;
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(() => OnStorageArticleUpdated(updatedArticle)));
                return;
            }

            // Sync updated article in our local cache
            int allIdx = _allArticles.FindIndex(a => a.Id == updatedArticle.Id);
            if (allIdx >= 0)
            {
                _allArticles[allIdx] = updatedArticle;
            }

            // Smooth in-place ListView update without rebuilding list or flashing
            foreach (ListViewItem item in _lvArticles.Items)
            {
                if (item.Tag is NewsArticle a && a.Id == updatedArticle.Id)
                {
                    item.Tag = updatedArticle;

                    var targetStyle = updatedArticle.IsRead ? FontStyle.Regular : FontStyle.Bold;
                    if (item.Font == null || item.Font.Style != targetStyle)
                    {
                        item.Font = new Font(_lvArticles.Font, targetStyle);
                    }

                    string rawSnippet = !string.IsNullOrWhiteSpace(updatedArticle.Summary)
                        ? updatedArticle.Summary
                        : updatedArticle.ContentClean;
                    string snippet = MarkdownRtfRenderer.StripMarkdownToPlainText(rawSnippet);
                    if (snippet.Length > 260) snippet = snippet.Substring(0, 260) + "...";

                    string statusStr = (updatedArticle.IsRead ? "✓ Read" : "● Unread") + (updatedArticle.IsBookmarked ? "  •  Bookmarked ⭐" : "");

                    item.ToolTipText = $"{updatedArticle.Title}\r\n\r\n" +
                                      $"Source: {updatedArticle.FeedName}   •   Date: {updatedArticle.PublishedUtc.ToLocalTime():g}\r\n" +
                                      $"Status: {statusStr}\r\n\r\n" +
                                      $"{snippet}";
                    break;
                }
            }

            UpdateHeaderTitle();
        }

        private void OnStorageFeedsChanged()
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(OnStorageFeedsChanged));
                return;
            }
            LoadArticlesFromStorage();
        }

        private void LoadArticlesFromStorage()
        {
            var disabledFeedIds = _storageService.GetFeeds()
                .Where(f => !f.IsEnabled)
                .Select(f => f.Id)
                .ToHashSet();

            var articles = _storageService.GetArticles().AsEnumerable();
            if (disabledFeedIds.Count > 0)
            {
                articles = articles.Where(a => !disabledFeedIds.Contains(a.FeedId));
            }

            _allArticles.Clear();
            _allArticles.AddRange(articles.OrderByDescending(a => a.PublishedUtc));
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string search = _txtSearch.Text.Trim();
            int catIdx = _cboCategoryFilter.SelectedIndex;
            bool onlyUnread = _configService.Settings.OnlyUnread;

            var disabledFeedIds = _storageService.GetFeeds()
                .Where(f => !f.IsEnabled)
                .Select(f => f.Id)
                .ToHashSet();

            var filtered = _allArticles.AsEnumerable();
            if (disabledFeedIds.Count > 0)
            {
                filtered = filtered.Where(a => !disabledFeedIds.Contains(a.FeedId));
            }

            var feedDict = _storageService.GetFeeds().ToDictionary(f => f.Id);

            if (catIdx > 0 && _cboCategoryFilter.SelectedItem is string selectedCatName)
            {
                filtered = filtered.Where(a =>
                {
                    if (feedDict.TryGetValue(a.FeedId, out var feed) && feed.IsEnabled)
                    {
                        if (string.Equals(feed.Category.GetDisplayName(), selectedCatName, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(feed.Category.ToString(), selectedCatName, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }

                    return false;
                });
            }

            if (onlyUnread)
            {
                filtered = filtered.Where(a => !a.IsRead);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                filtered = filtered.Where(a =>
                    a.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    a.FeedName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    a.ContentClean.Contains(search, StringComparison.OrdinalIgnoreCase));
            }

            var filteredList = filtered.ToList();
            _currentRecommendationBuckets.Clear();
            _displayedArticles.Clear();

            switch (_currentSortMode)
            {
                case HeadlineSortMode.Recommended:
                    if (_configService.Settings.EnableRecommendations && _recommendationService != null)
                    {
                        var ranked = _recommendationService.RankArticles(
                            filteredList,
                            feedDict,
                            sessionSeed: _telemetryService?.SessionId);
                        foreach (var r in ranked)
                        {
                            _displayedArticles.Add(r.Article);
                            _currentRecommendationBuckets[r.Article.Id] = r.Bucket;
                        }
                    }
                    else
                    {
                        _displayedArticles.AddRange(filteredList.OrderByDescending(a => a.PublishedUtc));
                    }
                    break;
                case HeadlineSortMode.TitleAsc:
                    _displayedArticles.AddRange(filteredList.OrderBy(a => a.Title, StringComparer.CurrentCultureIgnoreCase));
                    break;
                case HeadlineSortMode.TitleDesc:
                    _displayedArticles.AddRange(filteredList.OrderByDescending(a => a.Title, StringComparer.CurrentCultureIgnoreCase));
                    break;
                case HeadlineSortMode.SourceAsc:
                    _displayedArticles.AddRange(filteredList.OrderBy(a => a.FeedName, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(a => a.PublishedUtc));
                    break;
                case HeadlineSortMode.SourceDesc:
                    _displayedArticles.AddRange(filteredList.OrderByDescending(a => a.FeedName, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(a => a.PublishedUtc));
                    break;
                case HeadlineSortMode.DateAsc:
                    _displayedArticles.AddRange(filteredList.OrderBy(a => a.PublishedUtc));
                    break;
                case HeadlineSortMode.DateDesc:
                default:
                    _displayedArticles.AddRange(filteredList.OrderByDescending(a => a.PublishedUtc));
                    break;
            }

            if (_viewClickCount > 0)
            {
                FlushQualifiedImpressions(TelemetrySkipReasons.ClickedSibling, minExposureMs: 1500);
            }
            _exposedImpressions.Clear();
            _viewClickCount = 0;

            PopulateListView();
            UpdateHeaderTitle();
        }

        private void PopulateListView()
        {
            _isPopulatingList = true;
            _lvArticles.BeginUpdate();
            try
            {
                _lvArticles.Items.Clear();
                _lvArticles.Groups.Clear();

            bool useDateGroups = (_currentSortMode == HeadlineSortMode.DateDesc);
            _lvArticles.ShowGroups = useDateGroups;

            ListViewGroup? todayGroup = null;
            ListViewGroup? yesterdayGroup = null;
            ListViewGroup? olderGroup = null;

            if (useDateGroups)
            {
                todayGroup = new ListViewGroup("Today", HorizontalAlignment.Left);
                yesterdayGroup = new ListViewGroup("Yesterday", HorizontalAlignment.Left);
                olderGroup = new ListViewGroup("Older", HorizontalAlignment.Left);

                _lvArticles.Groups.Add(todayGroup);
                _lvArticles.Groups.Add(yesterdayGroup);
                _lvArticles.Groups.Add(olderGroup);
            }

            var today = DateTime.UtcNow.Date;
            var yesterday = today.AddDays(-1);

            foreach (var article in _displayedArticles)
            {
                var lvi = new ListViewItem(article.Title);
                lvi.SubItems.Add(article.FeedName);
                lvi.SubItems.Add(article.PublishedUtc.ToLocalTime().ToString("MMM dd"));
                lvi.Tag = article;

                if (!article.IsRead)
                {
                    lvi.Font = new Font(_lvArticles.Font, FontStyle.Bold);
                }

                if (useDateGroups)
                {
                    if (article.PublishedUtc.Date >= today)
                        lvi.Group = todayGroup;
                    else if (article.PublishedUtc.Date >= yesterday)
                        lvi.Group = yesterdayGroup;
                    else
                        lvi.Group = olderGroup;
                }

                string rawSnippet = !string.IsNullOrWhiteSpace(article.Summary)
                    ? article.Summary
                    : article.ContentClean;
                string snippet = MarkdownRtfRenderer.StripMarkdownToPlainText(rawSnippet);
                if (snippet.Length > 260) snippet = snippet.Substring(0, 260) + "...";

                string statusStr = (article.IsRead ? "✓ Read" : "● Unread") + (article.IsBookmarked ? "  •  Bookmarked ⭐" : "");

                lvi.ToolTipText = $"{article.Title}\r\n\r\n" +
                                  $"Source: {article.FeedName}   •   Date: {article.PublishedUtc.ToLocalTime():g}\r\n" +
                                  $"Status: {statusStr}\r\n\r\n" +
                                  $"{snippet}";

                _lvArticles.Items.Add(lvi);
            }

            // Restore selection smoothly if current article is still displayed
            int restoredIndex = -1;
            if (_currentArticle != null)
            {
                bool found = false;
                foreach (ListViewItem item in _lvArticles.Items)
                {
                    if (item.Tag is NewsArticle a && a.Id == _currentArticle.Id)
                    {
                        item.Selected = true;
                        restoredIndex = item.Index;
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    _telemetryService?.EndCurrentArticleVisit();
                    _currentArticle = null;
                    ResetArticleViewer();
                }
            }

            _lvArticles.EndUpdate();
            if (restoredIndex >= 0)
            {
                EnsureArticleVisibleWithBuffer(restoredIndex, 0);
            }
            }
            finally
            {
                _isPopulatingList = false;
            }
            UpdateNavigationButtonsState();
        }

        private void UpdateHeaderTitle()
        {
            var disabledFeedIds = _storageService.GetFeeds()
                .Where(f => !f.IsEnabled)
                .Select(f => f.Id)
                .ToHashSet();

            var activeArticles = disabledFeedIds.Count > 0
                ? _allArticles.Where(a => !disabledFeedIds.Contains(a.FeedId))
                : _allArticles;

            int total = activeArticles.Count();
            int unread = activeArticles.Count(a => !a.IsRead);
            _lblHeadlinesHeader.Text = Lang.Format(StringKeys.HeadArticlesCount, total, unread);
        }

        private void OnArticleSelected(object? sender, EventArgs e)
        {
            if (_isPopulatingList) return;

            if (_lvArticles.SelectedItems.Count == 0)
            {
                _telemetryService?.EndCurrentArticleVisit();
                _currentArticle = null;
                ResetArticleViewer();
                return;
            }

            var item = _lvArticles.SelectedItems[0];
            if (item.Tag is NewsArticle article)
            {
                bool isSameArticle = (_currentArticle?.Id == article.Id);
                bool wasUnreadOnOpen = !article.IsRead;
                _currentArticle = article;

                if (_configService.Settings.AutoMarkAsRead && !article.IsRead)
                {
                    article.IsRead = true;
                    item.Font = new Font(_lvArticles.Font, FontStyle.Regular);
                    _storageService.UpdateArticle(article);
                    UpdateHeaderTitle();
                }

                if (!isSameArticle)
                {
                    if (_exposedImpressions.TryGetValue(article.Id, out var imp))
                    {
                        imp.WasClicked = true;
                    }
                    _viewClickCount++;

                    _logger.Report($"[Reader] Selected article: '{article.Title}' [{article.FeedName}]");
                    bool isLoadingContent = DisplayArticle(article);
                    UpdateSummaryPaneVisibility(article);

                    _telemetryService?.BeginArticleVisit(
                        article,
                        item.Index,
                        _displayedArticles.Count,
                        wasUnreadOnOpen,
                        BuildTelemetryFilterContext(),
                        GetFeedCategoryName(article.FeedId),
                        isLoadingContent,
                        !_middleSplit.Panel2Collapsed,
                        GetRecommendationBucket(article.Id));
                }

                UpdateNavigationButtonsState();
            }
        }

        private int GetSelectedArticleIndex()
        {
            if (_lvArticles == null || _lvArticles.Items.Count == 0)
            {
                return -1;
            }

            if (_lvArticles.SelectedItems.Count > 0)
            {
                return _lvArticles.SelectedItems[0].Index;
            }

            if (_currentArticle != null)
            {
                for (int i = 0; i < _lvArticles.Items.Count; i++)
                {
                    if (_lvArticles.Items[i].Tag is NewsArticle a && a.Id == _currentArticle.Id)
                    {
                        return i;
                    }
                }
            }

            return -1;
        }

        private void EnsureArticleVisibleWithBuffer(int index, int direction)
        {
            if (_lvArticles == null || index < 0 || index >= _lvArticles.Items.Count)
            {
                return;
            }

            int count = _lvArticles.Items.Count;
            if (!_lvArticles.IsHandleCreated)
            {
                _lvArticles.Items[index].EnsureVisible();
                return;
            }

            int visibleRows = Math.Max(1, NativeMethods.GetListViewVisibleRowCount(_lvArticles.Handle));
            int bottomBuffer = Math.Min(5, Math.Max(1, visibleRows / 3));
            int topBuffer = Math.Min(3, Math.Max(1, visibleRows / 4));

            int topIdx = _lvArticles.TopItem?.Index ?? 0;
            int bottomVisibleIdx = topIdx + visibleRows - 1;

            if (direction >= 0 && index > bottomVisibleIdx - bottomBuffer)
            {
                int lookaheadIdx = Math.Min(index + bottomBuffer, count - 1);
                _lvArticles.Items[lookaheadIdx].EnsureVisible();
            }
            else if (direction < 0 && index < topIdx + topBuffer)
            {
                int lookaheadIdx = Math.Max(index - topBuffer, 0);
                _lvArticles.Items[lookaheadIdx].EnsureVisible();
            }

            // Always guarantee the selected item itself remains visible even on tiny viewports.
            _lvArticles.Items[index].EnsureVisible();
        }

        private bool SelectArticleByIndex(int index, int direction = 0)
        {
            if (_lvArticles == null || index < 0 || index >= _lvArticles.Items.Count)
            {
                return false;
            }

            _isPopulatingList = true;
            _lvArticles.BeginUpdate();
            try
            {
                foreach (ListViewItem selected in _lvArticles.SelectedItems)
                {
                    selected.Selected = false;
                }

                var target = _lvArticles.Items[index];
                target.Selected = true;
                target.Focused = true;
            }
            finally
            {
                _lvArticles.EndUpdate();
                _isPopulatingList = false;
            }

            EnsureArticleVisibleWithBuffer(index, direction);
            _lvArticles.DismissActiveItemToolTip();
            OnArticleSelected(_lvArticles, EventArgs.Empty);
            return true;
        }

        public bool SelectPreviousArticle()
        {
            if (_lvArticles == null || _lvArticles.Items.Count == 0)
            {
                return false;
            }

            int currentIdx = GetSelectedArticleIndex();
            if (currentIdx <= 0)
            {
                return false;
            }

            return SelectArticleByIndex(currentIdx - 1, direction: -1);
        }

        public bool SelectNextArticle()
        {
            if (_lvArticles == null || _lvArticles.Items.Count == 0)
            {
                return false;
            }

            int currentIdx = GetSelectedArticleIndex();
            int targetIdx = currentIdx < 0 ? 0 : currentIdx + 1;
            if (targetIdx >= _lvArticles.Items.Count)
            {
                return false;
            }

            return SelectArticleByIndex(targetIdx, direction: 1);
        }

        private void UpdateNavigationButtonsState()
        {
            if (_btnPrevArticle == null || _btnNextArticle == null || _lvArticles == null)
            {
                return;
            }

            int count = _lvArticles.Items.Count;
            if (count == 0)
            {
                _btnPrevArticle.Enabled = false;
                _btnNextArticle.Enabled = false;
                return;
            }

            int currentIdx = GetSelectedArticleIndex();
            _btnPrevArticle.Enabled = currentIdx > 0;
            _btnNextArticle.Enabled = currentIdx < 0 || currentIdx < count - 1;
        }

        private void InitializeSmoothScrollTimer()
        {
            _smoothScrollTimer = new System.Windows.Forms.Timer
            {
                Interval = 15
            };
            _smoothScrollTimer.Tick += OnSmoothScrollTick;
        }

        private void StopSmoothScroll()
        {
            _scrollHoldDirection = 0;
            _pendingTapScrollPx = 0.0;
            _scrollVelocityPxPerSec = 0.0;
            _subPixelCarry = 0.0;
            _summaryScrollTelemetrySentForGesture = false;
            _smoothScrollTimer?.Stop();
        }

        private void StartOrContinueSmoothScroll(int direction, bool isAutoRepeat)
        {
            if (direction == 0 || this.IsDisposed || _smoothScrollTimer == null)
            {
                return;
            }

            if (isAutoRepeat && _scrollHoldDirection == direction && _smoothScrollTimer.Enabled)
            {
                return;
            }

            if (_scrollHoldDirection != 0 && _scrollHoldDirection != direction)
            {
                _pendingTapScrollPx = 0.0;
                _scrollVelocityPxPerSec = 0.0;
                _subPixelCarry = 0.0;
            }

            _scrollHoldDirection = direction;
            _scrollHoldStartTicks = Stopwatch.GetTimestamp();
            _summaryScrollTelemetrySentForGesture = false;

            float scale = (this.DeviceDpi > 0 ? this.DeviceDpi : 96f) / 96f;
            double tapStep = 56.0 * scale;
            double maxPending = 260.0 * scale;
            _pendingTapScrollPx = Math.Clamp(_pendingTapScrollPx + (direction * tapStep), -maxPending, maxPending);

            if (!_smoothScrollTimer.Enabled)
            {
                _smoothScrollWatch.Restart();
                _smoothScrollTimer.Start();
                StepSmoothScroll(0.012);
            }
        }

        private void OnSmoothScrollTick(object? sender, EventArgs e)
        {
            if (this.IsDisposed || !this.Visible)
            {
                StopSmoothScroll();
                return;
            }

            var topForm = this.FindForm();
            if (topForm == null || Form.ActiveForm != topForm)
            {
                StopSmoothScroll();
                return;
            }

            double dt = Math.Clamp(_smoothScrollWatch.Elapsed.TotalSeconds, 0.001, 0.05);
            _smoothScrollWatch.Restart();
            StepSmoothScroll(dt);
        }

        private void StepSmoothScroll(double dt)
        {
            bool upHeld = NativeMethods.IsVirtualKeyDown(NativeMethods.VK_UP);
            bool downHeld = NativeMethods.IsVirtualKeyDown(NativeMethods.VK_DOWN);

            if (upHeld && downHeld)
            {
                _scrollHoldDirection = 0;
            }
            else if (_scrollHoldDirection > 0 && !downHeld)
            {
                if (upHeld)
                {
                    _scrollHoldDirection = -1;
                    _scrollHoldStartTicks = Stopwatch.GetTimestamp();
                    _pendingTapScrollPx = 0.0;
                    _scrollVelocityPxPerSec = 0.0;
                    _subPixelCarry = 0.0;
                    _summaryScrollTelemetrySentForGesture = false;
                }
                else
                {
                    _scrollHoldDirection = 0;
                }
            }
            else if (_scrollHoldDirection < 0 && !upHeld)
            {
                if (downHeld)
                {
                    _scrollHoldDirection = 1;
                    _scrollHoldStartTicks = Stopwatch.GetTimestamp();
                    _pendingTapScrollPx = 0.0;
                    _scrollVelocityPxPerSec = 0.0;
                    _subPixelCarry = 0.0;
                    _summaryScrollTelemetrySentForGesture = false;
                }
                else
                {
                    _scrollHoldDirection = 0;
                }
            }

            float scale = (this.DeviceDpi > 0 ? this.DeviceDpi : 96f) / 96f;

            double tapDelta = 0.0;
            if (Math.Abs(_pendingTapScrollPx) > 0.05)
            {
                double ease = 1.0 - Math.Exp(-12.0 * dt);
                tapDelta = _pendingTapScrollPx * ease;
                _pendingTapScrollPx -= tapDelta;
                if (Math.Abs(_pendingTapScrollPx) < 0.25)
                {
                    tapDelta += _pendingTapScrollPx;
                    _pendingTapScrollPx = 0.0;
                }
            }

            double heldSeconds = (Stopwatch.GetTimestamp() - _scrollHoldStartTicks) / (double)Stopwatch.Frequency;
            double maxCruiseSpeed = 460.0 * scale;
            if (_scrollHoldDirection != 0 && heldSeconds >= 0.12)
            {
                double accelBlend = 1.0 - Math.Exp(-10.0 * dt);
                _scrollVelocityPxPerSec += ((_scrollHoldDirection * maxCruiseSpeed) - _scrollVelocityPxPerSec) * accelBlend;
            }
            else
            {
                _scrollVelocityPxPerSec *= Math.Exp(-22.0 * dt);
                if (Math.Abs(_scrollVelocityPxPerSec) < 4.0)
                {
                    _scrollVelocityPxPerSec = 0.0;
                }
            }

            double cruiseDelta = _scrollVelocityPxPerSec * dt;
            double totalDelta = tapDelta + cruiseDelta + _subPixelCarry;
            int pixelStep = (int)Math.Truncate(totalDelta);
            _subPixelCarry = totalDelta - pixelStep;

            int actualMoved = ApplyChainedReaderPixelScroll(pixelStep);
            if (pixelStep != 0 && actualMoved == 0)
            {
                _pendingTapScrollPx = 0.0;
                _scrollVelocityPxPerSec = 0.0;
                _subPixelCarry = 0.0;
            }

            if (_scrollHoldDirection == 0 &&
                Math.Abs(_pendingTapScrollPx) < 0.05 &&
                Math.Abs(_scrollVelocityPxPerSec) < 0.5)
            {
                StopSmoothScroll();
            }
        }

        private bool CanScrollSummaryPane()
        {
            return _middleSplit != null &&
                   !_middleSplit.Panel2Collapsed &&
                   _txtSummary != null &&
                   !_txtSummary.IsDisposed &&
                   _txtSummary.Visible &&
                   _txtSummary.IsHandleCreated &&
                   !string.IsNullOrWhiteSpace(_txtSummary.Text);
        }

        private static int ScrollRichTextBoxByPixels(RichTextBox? rtb, int deltaY)
        {
            if (rtb == null || rtb.IsDisposed || !rtb.IsHandleCreated || deltaY == 0)
            {
                return 0;
            }

            if (!NativeMethods.TryGetVerticalScrollBounds(rtb.Handle, out bool isScrollable, out int minPos, out int maxScrollPos, out _) ||
                !isScrollable)
            {
                return 0;
            }

            if (!NativeMethods.TryGetRichEditScrollPos(rtb.Handle, out var currentPos))
            {
                return 0;
            }

            if ((deltaY < 0 && currentPos.Y <= minPos) || (deltaY > 0 && currentPos.Y >= maxScrollPos))
            {
                return 0;
            }

            int targetY = Math.Clamp(currentPos.Y + deltaY, minPos, maxScrollPos);
            NativeMethods.SetRichEditScrollPos(rtb.Handle, new NativeMethods.POINT { X = currentPos.X, Y = targetY });

            if (!NativeMethods.TryGetRichEditScrollPos(rtb.Handle, out var actualPos))
            {
                return 0;
            }

            int moved = actualPos.Y - currentPos.Y;
            if ((deltaY > 0 && moved <= 0) || (deltaY < 0 && moved >= 0))
            {
                return 0;
            }

            return moved;
        }

        private int ApplyChainedReaderPixelScroll(int pixelDelta)
        {
            if (pixelDelta == 0)
            {
                return 0;
            }

            int totalMoved = 0;
            int remaining = pixelDelta;

            if (CanScrollSummaryPane())
            {
                int summaryMoved = ScrollRichTextBoxByPixels(_txtSummary, remaining);
                if (summaryMoved != 0)
                {
                    totalMoved += summaryMoved;
                    remaining -= summaryMoved;
                    if (!_summaryScrollTelemetrySentForGesture && _currentArticle != null)
                    {
                        _summaryScrollTelemetrySentForGesture = true;
                        _telemetryService?.RecordSummaryInteraction(_currentArticle.Id);
                    }
                }
            }

            if (remaining != 0)
            {
                int bodyMoved = ScrollRichTextBoxByPixels(_rtbArticleBody, remaining);
                if (bodyMoved != 0)
                {
                    totalMoved += bodyMoved;
                    SampleCurrentArticleScroll();
                }
            }

            return totalMoved;
        }

        public bool TryHandleNavigationKey(Keys keyData, Control? focusedControl, bool isAutoRepeat = false)
        {
            if (this.IsDisposed || !this.Visible)
            {
                return false;
            }

            if (keyData == (Keys.Alt | Keys.Up) || keyData == (Keys.Alt | Keys.Left))
            {
                SelectPreviousArticle();
                return true;
            }

            if (keyData == (Keys.Alt | Keys.Down) || keyData == (Keys.Alt | Keys.Right))
            {
                SelectNextArticle();
                return true;
            }

            if (keyData == Keys.Left || keyData == Keys.Right)
            {
                if (focusedControl is ComboBox ||
                    focusedControl is ScrollBar ||
                    (focusedControl is TextBoxBase tb && !tb.ReadOnly))
                {
                    return false;
                }

                if (keyData == Keys.Left)
                {
                    SelectPreviousArticle();
                }
                else
                {
                    SelectNextArticle();
                }
                return true;
            }

            if (keyData == Keys.Up || keyData == Keys.Down)
            {
                if (focusedControl is ComboBox ||
                    focusedControl is ScrollBar ||
                    (focusedControl is TextBoxBase tb && !tb.ReadOnly))
                {
                    return false;
                }

                int direction = keyData == Keys.Up ? -1 : 1;
                StartOrContinueSmoothScroll(direction, isAutoRepeat);
                return true;
            }

            return false;
        }

        private bool DisplayArticle(NewsArticle article)
        {
            StopSmoothScroll();
            _lblArticleTitle.Text = article.Title;
            _topBarToolTip.SetToolTip(_lblArticleTitle, article.Title);
            if (_hScrollTitle != null)
            {
                _hScrollTitle.Value = 0;
                _lblArticleTitle.Left = 0;
            }
            AdjustTitleScroll();
            UpdateArticleMetaLabel(article);

            _btnOpenInBrowser.Enabled = !string.IsNullOrWhiteSpace(article.Url);
            _btnBookmark.Enabled = true;
            _btnBookmark.Text = article.IsBookmarked ? "⭐" : "☆";

            // Sanitize legacy "Comments" placeholder if present
            if (string.Equals(article.ContentClean?.Trim(), "Comments", StringComparison.OrdinalIgnoreCase))
            {
                article.ContentClean = string.Empty;
            }

            RenderSummary(article);
            UpdateSummaryBoxCooldownUi();

            // Unconditionally auto-fetch full web content in background if article is empty, teaser, or aggregator link
            bool needsFullWebStory = NeedsFullWebStory(article);

            if (needsFullWebStory &&
                !string.IsNullOrWhiteSpace(article.Url) &&
                article.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                string fetchingMsg = Lang.T(StringKeys.HeadFetchingFullStory);
                if (string.IsNullOrWhiteSpace(article.ContentClean))
                {
                    SetArticleBodyStatusMessage($"⏳ {fetchingMsg}");
                }
                else
                {
                    RenderArticleBody(article, $"{article.ContentClean}\r\n\r\n⏳ {fetchingMsg}");
                }
                _ = FetchFullArticleInBackgroundAsync(article);
            }
            else
            {
                if (string.IsNullOrWhiteSpace(article.ContentClean))
                {
                    SetArticleBodyStatusMessage($"({Lang.T(StringKeys.HeadNoArticlesFound)})");
                }
                else
                {
                    RenderArticleBody(article);
                }
            }

            bool isAiDisabled = _configService.Settings.IsAiDisabled;
            if (_btnAskMore != null)
            {
                _btnAskMore.Visible = !isAiDisabled;
                _btnAskMore.Enabled = !isAiDisabled;
            }

            // Auto-summarize when user opens a news article if not already summarized
            if (!isAiDisabled &&
                _configService.Settings.AutoSummarizeOnOpen &&
                string.IsNullOrWhiteSpace(article.Summary) &&
                !_isRateLimitCooldownActive)
            {
                SetSummaryStatusMessage(Lang.T(StringKeys.HeadAiSummarizing));
                _middleSplit.Panel2Collapsed = false;

                if (!needsFullWebStory)
                {
                    _ = TriggerAutoSummaryAsync(article);
                }
            }

            return needsFullWebStory &&
                   !string.IsNullOrWhiteSpace(article.Url) &&
                   article.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase);
        }

        private void UpdateArticleMetaLabel(NewsArticle article)
        {
            string author = string.IsNullOrWhiteSpace(article.Author) ? "Unknown" : article.Author;
            string date = article.PublishedUtc.ToLocalTime().ToString("g");
            _lblArticleMeta.Text = $"{Lang.T(StringKeys.HeadMetaSource)} {article.FeedName}   •   {Lang.T(StringKeys.HeadMetaAuthor)} {author}   •   {Lang.T(StringKeys.HeadMetaPublished)} {date}   •   ~{article.EstimatedReadingMinutes} {Lang.T(StringKeys.HeadMetaReadTime)}";
        }

        private static bool NeedsFullWebStory(NewsArticle article)
        {
            return string.IsNullOrWhiteSpace(article.ContentClean) ||
                   article.ContentClean.Length < 350 ||
                   article.ContentClean.StartsWith("Hacker News Discussion", StringComparison.OrdinalIgnoreCase);
        }

        private async Task EnsureFullArticleContentForSummaryAsync(NewsArticle article, CancellationToken ct)
        {
            if (!_configService.Settings.AutoFetchFullWebContent ||
                !NeedsFullWebStory(article) ||
                string.IsNullOrWhiteSpace(article.Url) ||
                !article.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                _logger.Report($"[Reader] Fetching full web story before summary for '{article.Title}' -> {article.Url}...");
                string fullText = await _parserService.FetchFullArticleTextAsync(article.Url, ct);
                if (!string.IsNullOrWhiteSpace(fullText) && fullText.Length > (article.ContentClean?.Length ?? 0))
                {
                    article.ContentClean = fullText;
                    _storageService.UpdateArticle(article);
                    _logger.Report($"[Reader] Successfully extracted {fullText.Length} chars for '{article.Title}'.");

                    Action updateUi = () =>
                    {
                        if (!this.IsDisposed && _currentArticle?.Id == article.Id)
                        {
                            RenderArticleBody(article);
                            UpdateArticleMetaLabel(article);
                        }
                    };

                    if (this.InvokeRequired) this.BeginInvoke(updateUi);
                    else updateUi();
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.Report($"[Reader] Full article fetch before summary skipped for '{article.Title}': {ex.Message}");
            }
        }

        private async Task FetchFullArticleInBackgroundAsync(NewsArticle article, bool force = false)
        {
            try
            {
                _logger.Report($"[Reader] Fetching full web story for '{article.Title}' -> {article.Url}...");
                string fullText = await _parserService.FetchFullArticleTextAsync(article.Url);
                if (!string.IsNullOrWhiteSpace(fullText) && (force || fullText.Length > article.ContentClean.Length))
                {
                    article.ContentClean = fullText;
                    _storageService.UpdateArticle(article);
                    _logger.Report($"[Reader] Successfully extracted {fullText.Length} chars for '{article.Title}'.");

                    Action updateUi = () =>
                    {
                        _telemetryService?.UpdateActiveArticleContentLoaded(article.Id, article.ContentClean);
                        if (_currentArticle?.Id == article.Id)
                        {
                            RenderArticleBody(article);
                            UpdateArticleMetaLabel(article);
                        }
                    };

                    if (this.InvokeRequired) this.BeginInvoke(updateUi);
                    else updateUi();

                    // If auto-summarize is active and article needs a summary, trigger it now with the full web story!
                    if (_configService.Settings.AutoSummarizeOnOpen &&
                        string.IsNullOrWhiteSpace(article.Summary) &&
                        !_configService.Settings.IsAiDisabled)
                    {
                        _ = TriggerAutoSummaryAsync(article);
                    }
                }
                else
                {
                    Action revertUi = () =>
                    {
                        _telemetryService?.UpdateActiveArticleContentLoaded(article.Id, article.ContentClean);
                        if (_currentArticle?.Id == article.Id)
                        {
                            if (string.IsNullOrWhiteSpace(article.ContentClean))
                            {
                                RenderArticleBody(article, $"{article.Title}\r\n\r\nDirect link: {article.Url}\r\n\r\n[Web page did not return readable text. Click '🌐 Open in Browser' in the toolbar above to view.]");
                            }
                            else
                            {
                                RenderArticleBody(article);
                            }
                        }
                    };

                    if (this.InvokeRequired) this.BeginInvoke(revertUi);
                    else revertUi();
                }
            }
            catch (Exception ex)
            {
                _logger.Report($"[Reader] Web article extract skipped: {ex.Message}");
                Action revertUi = () =>
                {
                    _telemetryService?.UpdateActiveArticleContentLoaded(article.Id, article.ContentClean);
                    if (_currentArticle?.Id == article.Id)
                    {
                        if (string.IsNullOrWhiteSpace(article.ContentClean))
                        {
                            RenderArticleBody(article, $"{article.Title}\r\n\r\nDirect link: {article.Url}\r\n\r\n[Web extraction unavailable. Click '🌐 Open in Browser' to view.]");
                        }
                        else
                        {
                            RenderArticleBody(article);
                        }
                    }
                };

                if (this.InvokeRequired) this.BeginInvoke(revertUi);
                else revertUi();
            }
        }

        private void ResetArticleViewer()
        {
            StopSmoothScroll();
            _lblArticleTitle.Text = Lang.T(StringKeys.HeadNoArticleSelected);
            _topBarToolTip.SetToolTip(_lblArticleTitle, "");
            if (_hScrollTitle != null)
            {
                _hScrollTitle.Value = 0;
                _lblArticleTitle.Left = 0;
            }
            AdjustTitleScroll();
            _lblArticleMeta.Text = $"{Lang.T(StringKeys.HeadMetaSource)} -   •   {Lang.T(StringKeys.HeadMetaPublished)} -";
            _btnOpenInBrowser.Enabled = false;
            _btnBookmark.Enabled = false;
            _btnBookmark.Text = "⭐";
            _rtbArticleBody.ClearMarkdown();
            _txtSummary.ClearMarkdown();
            ResetLinkToolTip();
            if (_btnAskMore != null) _btnAskMore.Enabled = false;
            UpdateSummaryPaneVisibility(null);
            UpdateNavigationButtonsState();
        }

        public async Task SyncFeedsAsync()
        {
            if (_syncCts != null) return;
            ClearAllAskMoreSessions();
            _syncCts = new CancellationTokenSource();

            _progressBar.Visible = true;
            _btnRefresh.Enabled = false;
            _logger.Report("[Sync] Starting news feed synchronization...");
            StatusUpdated?.Invoke(Lang.T(StringKeys.StatusSyncingFeeds), "");

            try
            {
                var feeds = _storageService.GetFeeds().Where(f => f.IsEnabled).ToList();
                int totalNewArticles = 0;
                _logger.Report($"[Sync] Syncing {feeds.Count} active feed(s)...");

                foreach (var feed in feeds)
                {
                    if (_syncCts.IsCancellationRequested) break;

                    try
                    {
                        _logger.Report($"[Sync] Contacting '{feed.Name}' -> {feed.Url}");
                        var (articles, etag, lastMod) = await _parserService.FetchAndParseFeedAsync(feed, _syncCts.Token);
                        if (articles.Count > 0)
                        {
                            _storageService.MergeArticles(feed.Id, feed.Name, articles, _configService.Settings.MaxArticlesPerFeed, _configService.Settings.ArticleRetentionDays);
                            totalNewArticles += articles.Count;
                            _logger.Report($"[Sync] '{feed.Name}': parsed {articles.Count} article(s).");

                            feed.LastUpdatedUtc = DateTime.UtcNow;
                            feed.LastEtag = etag;
                            feed.LastModifiedHeader = lastMod;
                            _storageService.UpdateFeed(feed);
                        }
                        else
                        {
                            _logger.Report($"[Sync] '{feed.Name}': up to date (no new articles).");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.Report($"[Sync] Error updating '{feed.Name}': {ex.Message}");
                    }
                }

                _logger.Report($"[Sync] Complete. Processed {totalNewArticles} new article(s). Total cached: {_storageService.GetArticles().Count}.");
                StatusUpdated?.Invoke(Lang.Format(StringKeys.StatusFeedsSynced, totalNewArticles), "");

                if (totalNewArticles > 0 && _configService.Settings.PreloadModelOnStartup && !_llamaManager.IsRunning)
                {
                    _ = CheckAndPreloadModelAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.Report($"[Sync] Sync operation failed: {ex.Message}");
            }
            finally
            {
                _progressBar.Visible = false;
                _btnRefresh.Enabled = true;
                _syncCts?.Dispose();
                _syncCts = null;
            }
        }

        public async Task CheckAndPreloadModelAsync()
        {
            var settings = _configService.Settings;

            if (settings.IsAiDisabled ||
                !string.Equals(settings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase) ||
                !settings.PreloadModelOnStartup ||
                _llamaManager.IsRunning)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(settings.LlamaModelPath) || !File.Exists(settings.LlamaModelPath))
            {
                return;
            }

            // If configured, skip preload if all active articles already have summaries
            if (settings.SkipPreloadIfAllSummarized)
            {
                var disabledFeedIds = _storageService.GetFeeds()
                    .Where(f => !f.IsEnabled)
                    .Select(f => f.Id)
                    .ToHashSet();

                var activeArticles = _storageService.GetArticles()
                    .Where(a => !disabledFeedIds.Contains(a.FeedId))
                    .ToList();

                if (activeArticles.Count > 0 && activeArticles.All(a => !string.IsNullOrWhiteSpace(a.Summary)))
                {
                    _logger.Report("[AI] All active news articles already have AI summaries. Skipping startup model preload.");
                    return;
                }
            }

            _logger.Report($"[AI] Preloading model on startup: '{Path.GetFileName(settings.LlamaModelPath)}' into VRAM...");
            try
            {
                await _llamaManager.StartAsync(
                    settings.LlamaModelPath,
                    settings.LlamaServerPort,
                    settings.LlamaGpuLayers,
                    settings.LlamaContextSize,
                    _logger);
            }
            catch (Exception ex)
            {
                _logger.Report($"[AI] Failed to preload model on startup: {ex.Message}");
            }
        }

        private async Task<bool> EnsureLocalServerRunningAsync(string contextLabel, CancellationToken ct = default)
        {
            var settings = _configService.Settings;
            if (settings.IsKerkenezEngine)
            {
                var status = SummarizationEngineInstallerService.GetStatus();
                if (!status.IsInstalled)
                {
                    _logger.Report("[AI] Kerkenez Engine is not installed. Go to Settings > AI Engine to install it.");
                    return false;
                }

                bool cpuOnly = string.Equals(settings.KerkenezEngineDevice, "Cpu", StringComparison.OrdinalIgnoreCase);
                _logger.Report($"[AI] Ensuring Kerkenez Engine is running for {contextLabel}...");
                return await _llamaManager.StartFromBundleAsync(
                    ConfigService.SummarizationEngineFolder,
                    settings.KerkenezEnginePort,
                    cpuOnly,
                    _logger,
                    ct);
            }

            if (string.Equals(settings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase) &&
                settings.AutoStartLlamaServer &&
                !_llamaManager.IsRunning)
            {
                _logger.Report($"[AI] Starting llama-server for {contextLabel}...");
                return await _llamaManager.StartAsync(
                    settings.LlamaModelPath,
                    settings.LlamaServerPort,
                    settings.LlamaGpuLayers,
                    settings.LlamaContextSize,
                    _logger,
                    ct);
            }

            return true;
        }

        private static bool ShouldUnloadLocalServerAfterTask(AppSettings settings)
        {
            if (settings.IsKerkenezEngine)
            {
                return !settings.KerkenezEngineKeepInMemory;
            }
            if (string.Equals(settings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase))
            {
                return !settings.KeepModelInVram || settings.InstantVramUnload;
            }
            return false;
        }

        private async Task TriggerAutoSummaryAsync(NewsArticle article)
        {
            bool semaphoreAcquired = false;
            try
            {
                _activeArticleSummaryCts?.Cancel();
                _activeArticleSummaryCts = new CancellationTokenSource();
                var token = _activeArticleSummaryCts.Token;

                await _summaryQueueSemaphore.WaitAsync(token);
                semaphoreAcquired = true;

                if (token.IsCancellationRequested || this.IsDisposed) return;

                await EnsureLocalServerRunningAsync("auto-summary", token);

                if (token.IsCancellationRequested) return;

                _logger.Report($"[AI] Auto-summarizing opened article: '{article.Title}' [{article.FeedName}]");
                string summary = await _llmService.SummarizeArticleAsync(article, _configService.Settings, token);

                if (!token.IsCancellationRequested && !string.IsNullOrWhiteSpace(summary))
                {
                    article.Summary = summary;
                    _storageService.UpdateArticle(article);
                    _logger.Report($"[AI] Auto-summary completed for '{article.Title}'.");

                    Action updateUi = () =>
                    {
                        if (_currentArticle?.Id == article.Id)
                        {
                            RenderSummary(article);
                            _telemetryService?.UpdateActiveArticleSummaryState(article.Id, article.Summary, !_middleSplit.Panel2Collapsed);
                        }
                    };

                    if (this.InvokeRequired) this.BeginInvoke(updateUi);
                    else updateUi();

                    if (!_isBatchSummarizing && ShouldUnloadLocalServerAfterTask(_configService.Settings))
                    {
                        _logger.Report("[AI] Unloading local AI model from memory as configured...");
                        _llamaManager.Stop(_logger);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (RateLimitExceededException rle)
            {
                _logger.Report($"[AI] Auto-summary paused due to Cloud rate limit for '{article.Title}': {rle.Message}");
                if (!_isBatchSummarizing && ShouldUnloadLocalServerAfterTask(_configService.Settings))
                {
                    _llamaManager.Stop(_logger);
                }
                Action rateLimitUi = () =>
                {
                    if (_currentArticle?.Id == article.Id)
                    {
                        SetSummaryStatusMessage(Lang.Format(StringKeys.HeadSummaryBoxRateLimitWait, rle.RetryAfterSeconds));
                        _topBarToolTip.SetToolTip(_txtSummary, Lang.Format(StringKeys.HeadSummaryBoxRateLimitTip, rle.RetryAfterSeconds, 0, 1));
                    }
                };
                if (this.InvokeRequired) this.BeginInvoke(rateLimitUi);
                else rateLimitUi();
            }
            catch (Exception ex)
            {
                _logger.Report($"[AI] Auto-summary error for '{article.Title}': {ex.Message}");
                if (!_isBatchSummarizing && ShouldUnloadLocalServerAfterTask(_configService.Settings))
                {
                    _llamaManager.Stop(_logger);
                }
                Action errorUi = () =>
                {
                    if (_currentArticle?.Id == article.Id)
                    {
                        SetSummaryStatusMessage($"(Summary error: {ex.Message})");
                    }
                };
                if (this.InvokeRequired) this.BeginInvoke(errorUi);
                else errorUi();
            }
            finally
            {
                if (semaphoreAcquired)
                {
                    try { _summaryQueueSemaphore.Release(); } catch { }
                }
            }
        }

        private async Task SummarizeCurrentArticleAsync()
        {
            var targetArticle = _currentArticle;
            if (targetArticle == null) return;

            if (_configService.Settings.IsAiDisabled)
            {
                MessageBox.Show("AI backend is disabled in Settings.", "AI Disabled", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SetSummaryStatusMessage(Lang.T(StringKeys.HeadAiSummarizing));
            _middleSplit.Panel2Collapsed = false;

            await EnsureFullArticleContentForSummaryAsync(targetArticle, CancellationToken.None);

            bool semaphoreAcquired = false;
            try
            {
                await _summaryQueueSemaphore.WaitAsync();
                semaphoreAcquired = true;
                if (this.IsDisposed) return;

                await EnsureLocalServerRunningAsync("single article summary");

                _logger.Report($"[AI] Summarizing article: '{targetArticle.Title}' via {_configService.Settings.GetBackendDisplayName()}");
                string summary = await _llmService.SummarizeArticleAsync(targetArticle, _configService.Settings);
                targetArticle.Summary = summary;
                _storageService.UpdateArticle(targetArticle);

                _logger.Report($"[AI] Single brief completed for '{targetArticle.Title}'.");
                if (_currentArticle?.Id == targetArticle.Id)
                {
                    DisplayArticle(targetArticle);
                    _telemetryService?.UpdateActiveArticleSummaryState(targetArticle.Id, targetArticle.Summary, !_middleSplit.Panel2Collapsed);
                }
            }
            catch (ObjectDisposedException) { }
            catch (RateLimitExceededException rle)
            {
                _logger.Report($"[AI] Single brief hit Cloud rate limit: {rle.Message}");
                if (_currentArticle?.Id == targetArticle.Id)
                {
                    SetSummaryStatusMessage(Lang.Format(StringKeys.HeadSummaryBoxRateLimitWait, rle.RetryAfterSeconds));
                    _topBarToolTip.SetToolTip(_txtSummary, Lang.Format(StringKeys.HeadSummaryBoxRateLimitTip, rle.RetryAfterSeconds, 0, 1));
                }
            }
            finally
            {
                if (!_isBatchSummarizing && ShouldUnloadLocalServerAfterTask(_configService.Settings))
                {
                    _logger.Report("[AI] Unloading local AI model from memory as configured...");
                    _llamaManager.Stop(_logger);
                }

                if (semaphoreAcquired)
                {
                    try { _summaryQueueSemaphore.Release(); } catch { }
                }
            }
        }

        private void OnCopySummaryClick(object? sender, EventArgs e)
        {
            string rawSummary = !string.IsNullOrWhiteSpace(_currentArticle?.Summary)
                ? _currentArticle.Summary
                : (!string.IsNullOrWhiteSpace(_txtSummary.RawMarkdown) ? _txtSummary.RawMarkdown : _txtSummary.Text);

            if (!string.IsNullOrWhiteSpace(rawSummary))
            {
                string copyText = rawSummary.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
                Clipboard.SetText(copyText);
                if (_currentArticle != null)
                {
                    _telemetryService?.RecordSummaryCopied(_currentArticle.Id);
                }
                _logger.Report("[Summary] AI Summary copied to clipboard.");
                MessageBox.Show("AI Summary copied to clipboard!", "Copied", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        public async Task SummarizeAllUnsummarizedAsync(bool isLaunchAutoRun = false)
        {
            if (_batchSummaryCts != null)
            {
                if (isLaunchAutoRun) return;
                _batchSummaryCts.Cancel();
                _logger.Report("[AI] Cancelling batch summarization...");
                _btnSummarizeAll.Text = "⏳ Stopping...";
                _btnSummarizeAll.Enabled = false;
                return;
            }

            if (_configService.Settings.IsAiDisabled)
            {
                if (!isLaunchAutoRun)
                {
                    MessageBox.Show("AI backend is disabled in Settings.", "AI Disabled", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            if (_configService.Settings.IsKerkenezEngine && !SummarizationEngineInstallerService.GetStatus().IsInstalled)
            {
                if (isLaunchAutoRun)
                {
                    _logger.Report("[AI] Skipping launch summarization because Kerkenez Engine is not installed yet.");
                }
                else
                {
                    MessageBox.Show("Kerkenez Engine is not installed. Go to Settings > AI Engine to install it.", "Kerkenez Engine", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            var unsummarized = _displayedArticles
                .Where(a => string.IsNullOrWhiteSpace(a.Summary))
                .ToList();

            if (unsummarized.Count == 0)
            {
                if (!isLaunchAutoRun)
                {
                    MessageBox.Show(Lang.T(StringKeys.HeadSummarizeAllNone), "Summarize All", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    _logger.Report("[AI] All displayed articles are already summarized at launch.");
                }
                return;
            }

            _batchSummaryCts = new CancellationTokenSource();
            var token = _batchSummaryCts.Token;

            _btnSummarizeAll.Text = $"⏹️ Stop (0/{unsummarized.Count})";
            _topBarToolTip.SetToolTip(_btnSummarizeAll, "Click to cancel batch summarization");
            _progressBar.Visible = true;
            _progressBar.Style = ProgressBarStyle.Blocks;
            _progressBar.Minimum = 0;
            _progressBar.Maximum = unsummarized.Count;
            _progressBar.Value = 0;

            _isBatchSummarizing = true;
            try
            {
                if (_configService.Settings.IsKerkenezEngine ||
                    (string.Equals(_configService.Settings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase) &&
                     _configService.Settings.AutoStartLlamaServer &&
                     !_llamaManager.IsRunning))
                {
                    bool initSemAcquired = false;
                    try
                    {
                        await _summaryQueueSemaphore.WaitAsync(token);
                        initSemAcquired = true;
                        if (!token.IsCancellationRequested)
                        {
                            bool serverOk = await EnsureLocalServerRunningAsync("batch summarization", token);
                            if (!serverOk)
                            {
                                return;
                            }
                        }
                    }
                    finally
                    {
                        if (initSemAcquired)
                        {
                            try { _summaryQueueSemaphore.Release(); } catch { }
                        }
                    }
                }

                int processed = 0;
                // Force single-article sequential mode for KerkenezEngine (skip batch summarize)
                int batchSize = _configService.Settings.IsKerkenezEngine
                    ? 1
                    : Math.Clamp(_configService.Settings.BatchSummarizeSize, 1, 10);
                int consecutiveRateLimits = 0;

                if (batchSize <= 1)
                {
                    for (int i = 0; i < unsummarized.Count; i++)
                    {
                        if (token.IsCancellationRequested) break;

                        var article = unsummarized[i];
                        await EnsureFullArticleContentForSummaryAsync(article, token);
                        if (token.IsCancellationRequested) break;

                        _logger.Report($"[AI] ({i + 1}/{unsummarized.Count}) Summarizing: '{article.Title}' [{article.FeedName}]");

                        string summary;
                        try
                        {
                            bool itemSemAcquired = false;
                            try
                            {
                                await _summaryQueueSemaphore.WaitAsync(token);
                                itemSemAcquired = true;
                                summary = await _llmService.SummarizeArticleAsync(article, _configService.Settings, token);
                            }
                            finally
                            {
                                if (itemSemAcquired)
                                {
                                    try { _summaryQueueSemaphore.Release(); } catch { }
                                }
                            }
                            consecutiveRateLimits = 0;
                        }
                        catch (RateLimitExceededException rle)
                        {
                            consecutiveRateLimits++;
                            if (rle.IsDailyQuotaExhausted || consecutiveRateLimits >= 3)
                            {
                                _logger.Report($"[AI] Cloud rate limit / daily quota reached ({rle.Message}). Halting batch summarization.");
                                MessageBox.Show(
                                    Lang.Format(StringKeys.HeadRateLimitDailyQuotaExhausted, processed),
                                    "Quota Limit Reached",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning);
                                break;
                            }

                            int waitSec = rle.RetryAfterSeconds;
                            if (consecutiveRateLimits == 2) waitSec = Math.Max(waitSec, 45);
                            _logger.Report($"[AI] Cloud rate limit reached (HTTP 429). Cooling down for {waitSec}s before retrying article {i + 1}/{unsummarized.Count}...");

                            await RunRateLimitCooldownAsync(waitSec, processed, unsummarized.Count, token);

                            if (token.IsCancellationRequested) break;

                            i--;
                            continue;
                        }

                        if (!token.IsCancellationRequested && !string.IsNullOrWhiteSpace(summary) && !summary.StartsWith("(Could not reach"))
                        {
                            article.Summary = summary;
                            _storageService.UpdateArticle(article);

                            if (_currentArticle?.Id == article.Id)
                            {
                                Action updateUi = () => DisplayArticle(article);
                                if (this.InvokeRequired) this.BeginInvoke(updateUi);
                                else updateUi();
                            }
                            processed++;
                        }

                        int currentVal = i + 1;
                        Action updateProg = () =>
                        {
                            if (!this.IsDisposed)
                            {
                                _progressBar.Value = Math.Min(currentVal, _progressBar.Maximum);
                                _btnSummarizeAll.Text = $"⏹️ Stop ({currentVal}/{unsummarized.Count})";
                            }
                        };
                        if (this.InvokeRequired) this.BeginInvoke(updateProg);
                        else updateProg();

                        // Gentle pacing for Cloud API in single-article mode
                        if (string.Equals(_configService.Settings.AiBackend, "Cloud", StringComparison.OrdinalIgnoreCase) && i < unsummarized.Count - 1)
                        {
                            await Task.Delay(2000, token);
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < unsummarized.Count; i += batchSize)
                    {
                        if (token.IsCancellationRequested) break;

                        var batch = unsummarized.Skip(i).Take(batchSize).ToList();
                        int batchEnd = Math.Min(i + batch.Count, unsummarized.Count);

                        if (_configService.Settings.AutoFetchFullWebContent)
                        {
                            var toFetch = batch
                                .Where(a => NeedsFullWebStory(a) &&
                                            !string.IsNullOrWhiteSpace(a.Url) &&
                                            a.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                                .ToList();

                            if (toFetch.Count > 0)
                            {
                                using var fetchGate = new SemaphoreSlim(3, 3);
                                var fetchTasks = toFetch.Select(async art =>
                                {
                                    await fetchGate.WaitAsync(token);
                                    try
                                    {
                                        await EnsureFullArticleContentForSummaryAsync(art, token);
                                    }
                                    finally
                                    {
                                        fetchGate.Release();
                                    }
                                }).ToList();
                                await Task.WhenAll(fetchTasks);
                            }
                        }

                        if (token.IsCancellationRequested) break;
                        _logger.Report($"[AI] Batch ({i + 1}-{batchEnd}/{unsummarized.Count}) Summarizing {batch.Count} articles...");

                        try
                        {
                            bool batchSemAcquired = false;
                            try
                            {
                                await _summaryQueueSemaphore.WaitAsync(token);
                                batchSemAcquired = true;
                                await _llmService.SummarizeArticlesBatchAsync(batch, _configService.Settings, token);
                            }
                            finally
                            {
                                if (batchSemAcquired)
                                {
                                    try { _summaryQueueSemaphore.Release(); } catch { }
                                }
                            }
                            consecutiveRateLimits = 0;
                        }
                        catch (RateLimitExceededException rle)
                        {
                            consecutiveRateLimits++;
                            if (rle.IsDailyQuotaExhausted || consecutiveRateLimits >= 3)
                            {
                                _logger.Report($"[AI] Cloud rate limit / daily quota reached ({rle.Message}). Halting batch summarization.");
                                MessageBox.Show(
                                    Lang.Format(StringKeys.HeadRateLimitDailyQuotaExhausted, processed),
                                    "Quota Limit Reached",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning);
                                break;
                            }

                            int waitSec = rle.RetryAfterSeconds;
                            if (consecutiveRateLimits == 2) waitSec = Math.Max(waitSec, 45);
                            _logger.Report($"[AI] Cloud rate limit reached (HTTP 429). Cooling down for {waitSec}s before retrying batch {i + 1}-{batchEnd}/{unsummarized.Count}...");

                            await RunRateLimitCooldownAsync(waitSec, processed, unsummarized.Count, token);

                            if (token.IsCancellationRequested) break;

                            i -= batchSize;
                            continue;
                        }

                        if (token.IsCancellationRequested) break;

                        foreach (var article in batch)
                        {
                            if (!string.IsNullOrWhiteSpace(article.Summary) && !article.Summary.StartsWith("(Could not reach"))
                            {
                                _storageService.UpdateArticle(article);

                                if (_currentArticle?.Id == article.Id)
                                {
                                    Action updateUi = () => DisplayArticle(article);
                                    if (this.InvokeRequired) this.BeginInvoke(updateUi);
                                    else updateUi();
                                }
                                processed++;
                            }
                        }

                        int currentVal = batchEnd;
                        Action updateProg = () =>
                        {
                            if (!this.IsDisposed)
                            {
                                _progressBar.Value = Math.Min(currentVal, _progressBar.Maximum);
                                _btnSummarizeAll.Text = $"⏹️ Stop ({currentVal}/{unsummarized.Count})";
                            }
                        };
                        if (this.InvokeRequired) this.BeginInvoke(updateProg);
                        else updateProg();

                        if (string.Equals(_configService.Settings.AiBackend, "Cloud", StringComparison.OrdinalIgnoreCase) && batchEnd < unsummarized.Count)
                        {
                            await Task.Delay(2000, token);
                        }
                    }
                }

                _logger.Report($"[AI] Batch summarization completed. Processed {processed} of {unsummarized.Count} articles.");
                if (!token.IsCancellationRequested && !isLaunchAutoRun)
                {
                    MessageBox.Show(Lang.Format(StringKeys.HeadSummarizeAllDone, processed), "Summarize All", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (OperationCanceledException)
            {
                _logger.Report("[AI] Batch summarization was cancelled by user.");
            }
            catch (Exception ex)
            {
                _logger.Report($"[AI] Batch summarization error: {ex.Message}");
                if (!isLaunchAutoRun)
                {
                    MessageBox.Show($"Batch summarization error: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                _isBatchSummarizing = false;
                _isRateLimitCooldownActive = false;
                _rateLimitRemainingSeconds = 0;

                if (ShouldUnloadLocalServerAfterTask(_configService.Settings))
                {
                    if (_summaryQueueSemaphore.CurrentCount > 0)
                    {
                        _logger.Report("[AI] Unloading local AI model from memory as configured...");
                        _llamaManager.Stop(_logger);
                    }
                }

                _batchSummaryCts?.Dispose();
                _batchSummaryCts = null;

                Action finishUi = () =>
                {
                    if (!this.IsDisposed)
                    {
                        UpdateSummaryBoxCooldownUi();
                        StatusUpdated?.Invoke(Lang.T(StringKeys.StatusReady), "");
                        _progressBar.Visible = false;
                        _progressBar.Style = ProgressBarStyle.Marquee;
                        _btnSummarizeAll.Enabled = true;
                        _btnSummarizeAll.Text = "✨ " + Lang.T(StringKeys.HeadSummarizeAll);
                        _topBarToolTip.SetToolTip(_btnSummarizeAll, Lang.T(StringKeys.HeadSummarizeAllTip));
                    }
                };
                if (this.InvokeRequired) this.BeginInvoke(finishUi);
                else finishUi();
            }
        }

        private async Task RunRateLimitCooldownAsync(int totalSeconds, int processed, int total, CancellationToken token)
        {
            _isRateLimitCooldownActive = true;
            _rateLimitProcessedCount = processed;
            _rateLimitTotalCount = total;

            try
            {
                for (int s = totalSeconds; s > 0; s--)
                {
                    if (token.IsCancellationRequested) break;
                    _rateLimitRemainingSeconds = s;

                    // 1. Silent countdown at bottom left
                    string statusMsg = Lang.Format(StringKeys.StatusRateLimitCooldown, s, processed, total);
                    StatusUpdated?.Invoke(statusMsg, "");

                    // 2. Update tooltip on summary box if current article is unsummarized
                    Action updateSummaryBox = () =>
                    {
                        if (!this.IsDisposed)
                        {
                            UpdateSummaryBoxCooldownUi();
                        }
                    };
                    if (this.InvokeRequired) this.BeginInvoke(updateSummaryBox);
                    else updateSummaryBox();

                    await Task.Delay(1000, token);
                }
            }
            finally
            {
                _isRateLimitCooldownActive = false;
                _rateLimitRemainingSeconds = 0;

                Action clearSummaryBox = () =>
                {
                    if (!this.IsDisposed)
                    {
                        UpdateSummaryBoxCooldownUi();
                    }
                };
                if (this.InvokeRequired) this.BeginInvoke(clearSummaryBox);
                else clearSummaryBox();
            }
        }

        private void UpdateSummaryBoxCooldownUi()
        {
            if (_currentArticle == null)
            {
                _topBarToolTip.SetToolTip(_txtSummary, null);
                return;
            }

            // The tooltip only shows in the not yet summarized summaries's summary box
            if (string.IsNullOrWhiteSpace(_currentArticle.Summary))
            {
                if (_isRateLimitCooldownActive)
                {
                    string tipText = Lang.Format(StringKeys.HeadSummaryBoxRateLimitTip, _rateLimitRemainingSeconds, _rateLimitProcessedCount, _rateLimitTotalCount);
                    _topBarToolTip.SetToolTip(_txtSummary, tipText);

                    if (string.IsNullOrWhiteSpace(_txtSummary.Text) || _txtSummary.Text.StartsWith("⏳"))
                    {
                        SetSummaryStatusMessage(Lang.Format(StringKeys.HeadSummaryBoxRateLimitWait, _rateLimitRemainingSeconds));
                    }
                }
                else
                {
                    _topBarToolTip.SetToolTip(_txtSummary, null);
                    if (_txtSummary.Text.StartsWith("⏳"))
                    {
                        _txtSummary.ClearMarkdown();
                    }
                }
            }
            else
            {
                // Already summarized article: NO rate limit tooltip on the summary box!
                _topBarToolTip.SetToolTip(_txtSummary, null);
            }
        }

        private void OnOpenInBrowserClick(object? sender, EventArgs e)
        {
            if (_currentArticle != null && !string.IsNullOrWhiteSpace(_currentArticle.Url))
            {
                try
                {
                    _logger.Report($"[Browser] Opening URL: {_currentArticle.Url}");
                    Process.Start(new ProcessStartInfo(_currentArticle.Url) { UseShellExecute = true });
                    _telemetryService?.RecordOpenInBrowser(_currentArticle, GetFeedCategoryName(_currentArticle.FeedId), fromSavedView: false);
                }
                catch { }
            }
        }

        private void OnToggleBookmarkClick(object? sender, EventArgs e)
        {
            if (_currentArticle == null) return;

            _currentArticle.IsBookmarked = !_currentArticle.IsBookmarked;
            _btnBookmark.Text = _currentArticle.IsBookmarked ? "⭐" : "☆";
            _storageService.UpdateArticle(_currentArticle);
            _telemetryService?.RecordBookmarkToggled(_currentArticle, _currentArticle.IsBookmarked, GetFeedCategoryName(_currentArticle.FeedId), fromSavedView: false);
            _logger.Report($"[Bookmark] '{_currentArticle.Title}' {(_currentArticle.IsBookmarked ? "saved" : "unsaved")}.");
        }

        private void ToggleCurrentArticleRead()
        {
            if (_currentArticle == null) return;
            _currentArticle.IsRead = !_currentArticle.IsRead;
            _storageService.UpdateArticle(_currentArticle);
            _telemetryService?.RecordReadStateToggled(_currentArticle.Id, _currentArticle.IsRead);
            _logger.Report($"[ReadState] '{_currentArticle.Title}' marked as {(_currentArticle.IsRead ? "read" : "unread")}.");
            ApplyFilter();
        }

        private void ClearAllAskMoreSessions()
        {
            if (_openAskMoreForms != null && _openAskMoreForms.Count > 0)
            {
                var formsToClose = _openAskMoreForms.Values.ToList();
                _openAskMoreForms.Clear();
                foreach (var openForm in formsToClose)
                {
                    if (!openForm.IsDisposed)
                    {
                        try { openForm.Close(); } catch { }
                    }
                }
            }

            _askMoreSessions?.Clear();
        }

        private void OnAskMoreClick(object? sender, EventArgs e)
        {
            var article = _currentArticle;
            if (article == null || _configService.Settings.IsAiDisabled) return;

            string key = AskMoreSession.BuildKey(article);
            if (_openAskMoreForms != null && _openAskMoreForms.TryGetValue(key, out var existing) && !existing.IsDisposed)
            {
                if (existing.WindowState == FormWindowState.Minimized)
                {
                    existing.WindowState = FormWindowState.Normal;
                }
                existing.BringToFront();
                existing.Focus();
                return;
            }

            _askMoreSessions ??= new Dictionary<string, AskMoreSession>(StringComparer.OrdinalIgnoreCase);
            _openAskMoreForms ??= new Dictionary<string, AskMoreForm>(StringComparer.OrdinalIgnoreCase);

            if (!_askMoreSessions.TryGetValue(key, out var session))
            {
                session = new AskMoreSession
                {
                    ArticleKey = key,
                    FeedId = article.FeedId
                };
                _askMoreSessions[key] = session;
            }

            var popup = new AskMoreForm(
                article,
                session,
                _configService,
                _llamaManager,
                _llmService,
                _summaryQueueSemaphore,
                () => _isBatchSummarizing,
                _logger,
                (status, vram) => StatusUpdated?.Invoke(status, vram),
                this.FindForm());

            _openAskMoreForms[key] = popup;
            _telemetryService?.RecordAskMoreOpened(article, GetFeedCategoryName(article.FeedId));
            popup.QuestionSubmitted += () => _telemetryService?.RecordAskMoreQuestionSubmitted(article.Id);
            popup.ChatModeEntered += () => _telemetryService?.RecordAskMoreChatModeEntered(article.Id);
            popup.AnswerRetried += () => _telemetryService?.RecordAskMoreRetry(article.Id);
            popup.AnswerCopied += () => _telemetryService?.RecordAskMoreAnswerCopied(article.Id);
            popup.AnswerLinkClicked += _ => _telemetryService?.RecordAskMoreLinkClicked(article.Id);
            popup.FormClosed += (s, args) =>
            {
                _telemetryService?.RecordAskMoreClosed(article.Id);
                if (_openAskMoreForms != null && _openAskMoreForms.TryGetValue(key, out var tracked) && ReferenceEquals(tracked, popup))
                {
                    _openAskMoreForms.Remove(key);
                }
            };

            popup.Show(this.FindForm());
        }

        private void InitializeTelemetryTimer()
        {
            _dwellTickWatch.Start();
            _impressionWatch.Start();
            _telemetryTimer = new System.Windows.Forms.Timer { Interval = 500 };
            _telemetryTimer.Tick += OnTelemetryTimerTick;
            _telemetryTimer.Start();
        }

        private void OnTelemetryTimerTick(object? sender, EventArgs e)
        {
            if (this.IsDisposed || _telemetryService == null || !_telemetryService.IsEnabled) return;

            double deltaMs = _dwellTickWatch.Elapsed.TotalMilliseconds;
            _dwellTickWatch.Restart();

            bool isUserActive = NativeMethods.GetSystemIdleTime() < TimeSpan.FromSeconds(45);
            Form? mainForm = this.FindForm();
            Form? activeForm = Form.ActiveForm;

            bool mainFormFocused = isUserActive &&
                                   mainForm != null &&
                                   activeForm != null &&
                                   ReferenceEquals(activeForm, mainForm) &&
                                   mainForm.WindowState != FormWindowState.Minimized;

            bool readerFocused = mainFormFocused && this.Visible;

            string? focusedAskMoreArticleId = null;
            if (isUserActive && activeForm is AskMoreForm amf && !amf.IsDisposed && ReferenceEquals(amf.Owner, mainForm))
            {
                focusedAskMoreArticleId = amf.ArticleId;
            }

            _telemetryService.TickActiveDwell(deltaMs, readerFocused, focusedAskMoreArticleId);

            if (readerFocused && _currentArticle != null)
            {
                SampleCurrentArticleScroll();
            }

            _telemetryTickCounter++;
            if (_telemetryTickCounter % 2 == 0)
            {
                double impressionDeltaMs = _impressionWatch.Elapsed.TotalMilliseconds;
                _impressionWatch.Restart();
                UpdateExposedImpressions(impressionDeltaMs, readerFocused);
            }
        }

        private void SampleCurrentArticleScroll()
        {
            if (_currentArticle == null || _rtbArticleBody == null || _rtbArticleBody.IsDisposed || !_rtbArticleBody.IsHandleCreated)
            {
                return;
            }

            if (NativeMethods.TryGetVerticalScrollState(_rtbArticleBody.Handle, out bool isScrollable, out double scrollDepth))
            {
                _telemetryService?.RecordActiveScrollSample(_currentArticle.Id, isScrollable, scrollDepth);
            }
        }

        private void UpdateExposedImpressions(double deltaMs, bool isListActive)
        {
            if (!isListActive || _lvArticles == null || _lvArticles.IsDisposed || !_lvArticles.IsHandleCreated || _lvArticles.Items.Count == 0)
            {
                return;
            }

            Rectangle clientRect = _lvArticles.ClientRectangle;
            int headerH = NativeMethods.GetListViewHeaderHeight(_lvArticles.Handle);
            if (clientRect.Height <= headerH) return;

            var currentlyVisibleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _lvArticles.Items.Count; i++)
            {
                ListViewItem item = _lvArticles.Items[i];
                if (item.Tag is not NewsArticle article) continue;

                Rectangle bounds;
                try
                {
                    bounds = item.Bounds;
                }
                catch
                {
                    continue;
                }

                if (bounds.IsEmpty) continue;
                bool isVisible = bounds.Bottom > headerH && bounds.Top < clientRect.Height;
                if (!isVisible) continue;

                currentlyVisibleIds.Add(article.Id);
                if (!_exposedImpressions.TryGetValue(article.Id, out var state))
                {
                    state = new ExposedHeadlineState(article, i);
                    _exposedImpressions[article.Id] = state;
                }
                else
                {
                    state.ListPosition = i;
                }

                state.VisibleExposureMs += (long)Math.Round(Math.Clamp(deltaMs, 0.0, 2500.0));
            }

            // Emit scrolled-past skip signals only if user actually engaged in browsing this view
            bool hasBrowsingIntent = _viewClickCount > 0 || currentlyVisibleIds.Count > 0;
            if (!hasBrowsingIntent) return;

            foreach (var kv in _exposedImpressions)
            {
                var state = kv.Value;
                if (state.SkipEmitted || state.WasClicked || state.Article.IsRead) continue;
                if (state.VisibleExposureMs < 1500) continue;
                if (currentlyVisibleIds.Contains(state.Article.Id)) continue;

                // Item scrolled out of viewport after >= 1.5s visible exposure without being clicked
                if (_viewClickCount > 0 || state.VisibleExposureMs >= 2500)
                {
                    state.SkipEmitted = true;
                    _telemetryService?.RecordImpressionSkip(
                        state.Article,
                        state.ListPosition,
                        _displayedArticles.Count,
                        BuildTelemetryFilterContext(),
                        GetFeedCategoryName(state.Article.FeedId),
                        state.VisibleExposureMs,
                        TelemetrySkipReasons.ScrolledPast,
                        _viewClickCount,
                        GetRecommendationBucket(state.Article.Id));
                }
            }
        }

        private void FlushQualifiedImpressions(string skipReason, long minExposureMs)
        {
            if (_telemetryService == null || !_telemetryService.IsEnabled) return;

            foreach (var kv in _exposedImpressions)
            {
                var state = kv.Value;
                if (state.SkipEmitted || state.WasClicked || state.Article.IsRead) continue;
                if (state.VisibleExposureMs < minExposureMs) continue;

                state.SkipEmitted = true;
                _telemetryService.RecordImpressionSkip(
                    state.Article,
                    state.ListPosition,
                    _displayedArticles.Count,
                    BuildTelemetryFilterContext(),
                    GetFeedCategoryName(state.Article.FeedId),
                    state.VisibleExposureMs,
                    skipReason,
                    _viewClickCount,
                    GetRecommendationBucket(state.Article.Id));
            }
        }

        private string? GetRecommendationBucket(string articleId)
        {
            if (_currentSortMode != HeadlineSortMode.Recommended || string.IsNullOrEmpty(articleId))
            {
                return null;
            }
            return _currentRecommendationBuckets.TryGetValue(articleId, out var bucket) ? bucket : null;
        }

        private TelemetryFilterContext BuildTelemetryFilterContext()
        {
            var (sortCol, sortOrd) = _currentSortMode switch
            {
                HeadlineSortMode.Recommended => ("recommended", "auto"),
                HeadlineSortMode.DateDesc => ("date", "desc"),
                HeadlineSortMode.DateAsc => ("date", "asc"),
                HeadlineSortMode.TitleAsc => ("title", "asc"),
                HeadlineSortMode.TitleDesc => ("title", "desc"),
                HeadlineSortMode.SourceAsc => ("source", "asc"),
                HeadlineSortMode.SourceDesc => ("source", "desc"),
                _ => ("recommended", "auto")
            };

            string query = _txtSearch?.Text?.Trim() ?? string.Empty;

            return new TelemetryFilterContext
            {
                CategoryFilter = _cboCategoryFilter?.SelectedIndex > 0 ? _cboCategoryFilter.SelectedItem?.ToString() : "All",
                AiFilter = null,
                HasSearchQuery = !string.IsNullOrEmpty(query),
                SearchQueryLength = query.Length,
                SortColumn = sortCol,
                SortOrder = sortOrd,
                OnlyUnread = _configService.Settings.OnlyUnread,
                AiBackendMode = _configService.Settings.IsAiDisabled ? "Disabled" : _configService.Settings.AiBackend
            };
        }

        private string GetFeedCategoryName(string feedId)
        {
            if (string.IsNullOrWhiteSpace(feedId)) return string.Empty;
            var feed = _storageService.GetFeeds().FirstOrDefault(f => f.Id == feedId);
            return feed?.Category.ToString() ?? string.Empty;
        }

        public void FinalizeTelemetrySession()
        {
            if (_viewClickCount > 0)
            {
                FlushQualifiedImpressions(TelemetrySkipReasons.ClickedSibling, minExposureMs: 1500);
            }
            _telemetryService?.EndCurrentArticleVisit();
        }

        public void CancelOperations()
        {
            _syncCts?.Cancel();
            _activeArticleSummaryCts?.Cancel();
            _batchSummaryCts?.Cancel();
            ClearAllAskMoreSessions();
        }

        private void RenderArticleBody(NewsArticle article, string? markdownOverride = null)
        {
            if (_rtbArticleBody == null || _rtbArticleBody.IsDisposed) return;
            _rtbArticleBody.SetMarkdown(
                markdownOverride ?? article.ContentClean,
                LlmSummarizerService.ExtractArticleLinks(article),
                scrollToEnd: false);
        }

        private void RenderSummary(NewsArticle article)
        {
            if (_txtSummary == null || _txtSummary.IsDisposed) return;
            if (string.IsNullOrWhiteSpace(article.Summary))
            {
                _txtSummary.ClearMarkdown();
                return;
            }
            _txtSummary.SetMarkdown(
                article.Summary,
                LlmSummarizerService.ExtractArticleLinks(article),
                scrollToEnd: false);
        }

        private void SetArticleBodyStatusMessage(string statusText)
        {
            if (_rtbArticleBody == null || _rtbArticleBody.IsDisposed) return;
            if (string.IsNullOrWhiteSpace(statusText))
            {
                _rtbArticleBody.ClearMarkdown();
                return;
            }
            _rtbArticleBody.SetStyledStatusText(statusText, Color.FromArgb(95, 105, 120), _rtbArticleBody.Font);
        }

        private void SetSummaryStatusMessage(string statusText)
        {
            if (_txtSummary == null || _txtSummary.IsDisposed) return;
            if (string.IsNullOrWhiteSpace(statusText))
            {
                _txtSummary.ClearMarkdown();
                return;
            }
            _txtSummary.SetStyledStatusText(statusText, Color.FromArgb(95, 105, 120), _txtSummary.Font);
        }

        private void AttachMarkdownLinkEvents(MarkdownRichTextBox rtb, bool isSummaryBox)
        {
            rtb.LinkHoverRequested += (box, url) =>
            {
                _hoverLinkRtb = box;
                _hoverLinkUrl = url;
                _linkHoverTimer.Stop();
                _linkHoverTimer.Start();
            };
            rtb.LinkHoverCleared += box =>
            {
                if (_hoverLinkRtb == box)
                {
                    ResetLinkToolTip();
                }
            };
            rtb.LinkOpened += url =>
            {
                if (_currentArticle != null)
                {
                    if (isSummaryBox)
                    {
                        _telemetryService?.RecordSummaryInteraction(_currentArticle.Id);
                    }
                    else
                    {
                        _telemetryService?.RecordArticleBodyLinkClicked(_currentArticle.Id);
                    }
                }
                _logger.Report($"[{(isSummaryBox ? "Summary" : "Reader")}] Opening link: {url}");
            };
            rtb.LinkOpenFailed += err => _logger.Report($"[!] Failed to open link: {err}");
        }

        private void OnLinkHoverTimerTick(object? sender, EventArgs e)
        {
            _linkHoverTimer.Stop();
            if (this.IsDisposed || _hoverLinkRtb == null || _hoverLinkRtb.IsDisposed || string.IsNullOrWhiteSpace(_hoverLinkUrl))
            {
                ResetLinkToolTip();
                return;
            }

            var clientPt = _hoverLinkRtb.PointToClient(Cursor.Position);
            if (!_hoverLinkRtb.ClientRectangle.Contains(clientPt))
            {
                ResetLinkToolTip();
                return;
            }

            var screen = Screen.FromControl(_hoverLinkRtb);
            string formattedTip = MarkdownRtfRenderer.FormatUrlForToolTip(_hoverLinkUrl, screen.WorkingArea.Width);

            int tipX = clientPt.X + 16;
            int tipY = clientPt.Y + 22;

            Point screenPt = Cursor.Position;
            int maxTipWidth = Math.Clamp((int)(screen.WorkingArea.Width * 0.42), 320, 620);
            if (screenPt.X + maxTipWidth > screen.WorkingArea.Right)
            {
                tipX = Math.Max(10, clientPt.X - maxTipWidth + 30);
            }

            _linkToolTip.Show(formattedTip, _hoverLinkRtb, tipX, tipY, 10000);
        }

        private void ResetLinkToolTip()
        {
            _linkHoverTimer?.Stop();
            if (_hoverLinkRtb != null && !_hoverLinkRtb.IsDisposed)
            {
                try
                {
                    _linkToolTip?.Hide(_hoverLinkRtb);
                }
                catch { }
            }
            _hoverLinkRtb = null;
            _hoverLinkUrl = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try
                {
                    _telemetryTimer?.Stop();
                    _telemetryTimer?.Dispose();
                    _smoothScrollTimer?.Stop();
                    _smoothScrollTimer?.Dispose();
                    _linkHoverTimer?.Stop();
                    _linkHoverTimer?.Dispose();
                }
                catch { }
                CancelOperations();
                _topBarToolTip?.Dispose();
                _linkToolTip?.Dispose();
                if (_summaryQueueSemaphore.CurrentCount > 0)
                {
                    try { _summaryQueueSemaphore.Dispose(); } catch { }
                }
            }
            base.Dispose(disposing);
        }
    }
}
