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

        private CancellationTokenSource? _syncCts;
        private CancellationTokenSource? _activeArticleSummaryCts;

        private readonly List<NewsArticle> _allArticles = new();
        private readonly List<NewsArticle> _displayedArticles = new();
        private NewsArticle? _currentArticle;

        // Top Toolbar Controls
        private Panel _topPanel = null!;
        private Button _btnRefresh = null!;
        private Button _btnCopySummary = null!;
        private Button _btnExport = null!;
        private Button _btnFetchFullStory = null!;
        private Button _btnOpenInBrowser = null!;
        private Button _btnBookmark = null!;
        private Button _btnMarkAllRead = null!;
        private ComboBox _cboCategoryFilter = null!;
        private TextBox _txtSearch = null!;
        private ProgressBar _progressBar = null!;
        private ToolTip _topBarToolTip = null!;

        // Main Layout Split Containers
        private SplitContainer _mainSplit = null!;     // Panel1 = Reader + AI Summary (Left/Middle), Panel2 = Headlines List (Right)
        private SplitContainer _middleSplit = null!;   // Top = News Reader, Bottom = AI Summary Card
        private int _headlinesPanelWidth = 320;
        private int _aiSummaryPaneHeight = 200;
        private bool _isInitialSplitSet = false;
        private bool _isInitialMiddleSplitSet = false;
        private Panel _pnlTitleScroll = null!;
        private HScrollBar _hScrollTitle = null!;

        private enum SortOrderState
        {
            None = 0,
            Ascending = 1,
            Descending = 2
        }

        private int _currentSortColumn = -1;
        private SortOrderState _currentSortOrder = SortOrderState.None;

        // Headlines Side Menu Controls (On Right)
        private Label _lblHeadlinesHeader = null!;
        private SafeListView _lvArticles = null!;
        private ContextMenuStrip _contextMenu = null!;

        // News Reading Pane Controls
        private Label _lblArticleTitle = null!;
        private Label _lblArticleMeta = null!;
        private RichTextBox _rtbArticleBody = null!;

        // AI Summary Card Controls
        private Panel _summaryCard = null!;
        private Label _lblSummaryTitle = null!;
        private Label _lblSummaryHint = null!;
        private TextBox _txtSummary = null!;
        private Button _btnRegenerateSummary = null!;

        public event Action<string, string>? StatusUpdated;

        public HeadlinesView(
            ConfigService configService,
            FeedStorageService storageService,
            FeedParserService parserService,
            LlamaServerManager llamaManager,
            LlmSummarizerService llmService,
            IProgress<string> logger)
        {
            _configService = configService;
            _storageService = storageService;
            _parserService = parserService;
            _llamaManager = llamaManager;
            _llmService = llmService;
            _logger = logger;

            InitializeComponent();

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

            _btnRefresh = CreateToolbarButton("🔄 " + Lang.T(StringKeys.HeadRefresh), true, scale);
            _btnRefresh.Click += async (s, e) => await SyncFeedsAsync();
            _topBarToolTip.SetToolTip(_btnRefresh, Lang.T(StringKeys.HeadRefreshTip));

            _btnCopySummary = CreateToolbarButton("📋 " + Lang.T(StringKeys.HeadCopySummary), false, scale);
            _btnCopySummary.Click += OnCopySummaryClick;
            _topBarToolTip.SetToolTip(_btnCopySummary, Lang.T(StringKeys.HeadCopySummaryTip));

            _btnExport = CreateToolbarButton("💾 " + Lang.T(StringKeys.HeadExport), false, scale);
            _btnExport.Click += OnExportClick;
            _topBarToolTip.SetToolTip(_btnExport, Lang.T(StringKeys.HeadExportTip));

            _btnFetchFullStory = CreateToolbarButton("📖", false, scale);
            _btnFetchFullStory.Click += async (s, e) =>
            {
                if (_currentArticle != null)
                {
                    await FetchFullArticleInBackgroundAsync(_currentArticle, force: true);
                }
            };
            _topBarToolTip.SetToolTip(_btnFetchFullStory, Lang.T(StringKeys.HeadLoadFullStoryTip));

            _btnOpenInBrowser = CreateToolbarButton("🌐", false, scale);
            _btnOpenInBrowser.Click += OnOpenInBrowserClick;
            _topBarToolTip.SetToolTip(_btnOpenInBrowser, Lang.T(StringKeys.HeadOpenBrowserTip));

            _btnBookmark = CreateToolbarButton("⭐", false, scale);
            _btnBookmark.Click += OnToggleBookmarkClick;
            _topBarToolTip.SetToolTip(_btnBookmark, Lang.T(StringKeys.HeadBookmarkTip));

            _btnMarkAllRead = CreateToolbarButton("✓✓", false, scale);
            _btnMarkAllRead.Click += (s, e) =>
            {
                _storageService.MarkAllAsRead();
                _logger.Report("[Headlines] Marked all articles as read.");
            };
            _topBarToolTip.SetToolTip(_btnMarkAllRead, Lang.T(StringKeys.HeadMarkAllReadTip));

            _cboCategoryFilter = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = (int)(150 * scale),
                Height = (int)(28 * scale),
                Margin = new Padding((int)(6 * scale), (int)(3 * scale), (int)(6 * scale), 0),
                Font = new Font("Segoe UI", 9F)
            };
            PopulateCategories();
            _cboCategoryFilter.SelectedIndexChanged += (s, e) => ApplyFilter();

            _txtSearch = new TextBox
            {
                Width = (int)(190 * scale),
                Height = (int)(28 * scale),
                Margin = new Padding((int)(4 * scale), (int)(3 * scale), 0, 0),
                Font = new Font("Segoe UI", 9F),
                PlaceholderText = Lang.T(StringKeys.HeadSearchPlaceholder)
            };
            _txtSearch.TextChanged += (s, e) => ApplyFilter();
            _topBarToolTip.SetToolTip(_cboCategoryFilter, "Filter headlines by category");
            _topBarToolTip.SetToolTip(_txtSearch, "Search articles by title, source, or text content");

            actionsFlow.Controls.Add(_btnRefresh);
            actionsFlow.Controls.Add(_btnCopySummary);
            actionsFlow.Controls.Add(_btnExport);
            actionsFlow.Controls.Add(_btnFetchFullStory);
            actionsFlow.Controls.Add(_btnOpenInBrowser);
            actionsFlow.Controls.Add(_btnBookmark);
            actionsFlow.Controls.Add(_btnMarkAllRead);
            actionsFlow.Controls.Add(_cboCategoryFilter);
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
                Padding = Padding.Empty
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
                Font = new Font("Segoe UI", 8.75F),
                ForeColor = Color.FromArgb(105, 110, 115)
            };

            metaHeader.Controls.Add(_lblArticleMeta);
            metaHeader.Controls.Add(_hScrollTitle);
            metaHeader.Controls.Add(_pnlTitleScroll);

            _rtbArticleBody = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                DetectUrls = true,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                BackColor = Color.White,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 10F)
            };
            _rtbArticleBody.LinkClicked += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.LinkText))
                {
                    try
                    {
                        _logger.Report($"[Reader] Opening link: {e.LinkText}");
                        Process.Start(new ProcessStartInfo(e.LinkText) { UseShellExecute = true });
                    }
                    catch { }
                }
            };

            readerPanel.Controls.Add(_rtbArticleBody);
            readerPanel.Controls.Add(metaHeader);
            _middleSplit.Panel1.Controls.Add(readerPanel);

            // Middle Bottom: AI Executive Summary Card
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
                Height = (int)(28 * scale),
                Padding = new Padding(0, 0, 0, (int)(4 * scale))
            };

            _lblSummaryTitle = new Label
            {
                Text = "✨ " + Lang.T(StringKeys.HeadAiSummaryTitle),
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 102, 204),
                Padding = new Padding(0, (int)(2 * scale), 0, 0)
            };

            var rightSummaryFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                AutoSize = true,
                Margin = new Padding(0)
            };

            _btnRegenerateSummary = new Button
            {
                Text = "🔄 " + Lang.T(StringKeys.HeadAiBtnRegenerate),
                AutoSize = true,
                Height = (int)(24 * scale),
                FlatStyle = FlatStyle.System,
                Font = new Font("Segoe UI", 8F),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 0, 0)
            };
            _btnRegenerateSummary.Click += async (s, e) => await SummarizeCurrentArticleAsync();

            _lblSummaryHint = new Label
            {
                Text = Lang.T(StringKeys.HeadAiSummaryHint),
                AutoSize = true,
                Font = new Font("Segoe UI", 8F),
                ForeColor = Color.FromArgb(120, 120, 120),
                Margin = new Padding(0, (int)(4 * scale), (int)(8 * scale), 0)
            };

            _topBarToolTip.SetToolTip(_btnRegenerateSummary, Lang.T(StringKeys.HeadAiResummarizeTip) ?? "Re-generate AI executive summary for this article");
            _topBarToolTip.SetToolTip(_lblSummaryHint, "AI inference model status and priority indicator");

            rightSummaryFlow.Controls.Add(_btnRegenerateSummary);
            rightSummaryFlow.Controls.Add(_lblSummaryHint);

            summaryHeader.Controls.Add(_lblSummaryTitle);
            summaryHeader.Controls.Add(rightSummaryFlow);

            _txtSummary = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(245, 250, 255),
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.75F, FontStyle.Regular),
                PlaceholderText = Lang.T(StringKeys.HeadAiSummaryPlaceholder)
            };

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

            _lblHeadlinesHeader = new Label
            {
                Text = Lang.Format(StringKeys.HeadArticlesCount, 0, 0),
                Dock = DockStyle.Top,
                Height = (int)(32 * scale),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(40, 40, 40),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0)
            };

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
            _contextMenu.Items.Add(new ToolStripMenuItem("Generate AI Summary", null, async (s, e) => await SummarizeCurrentArticleAsync()));
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add(new ToolStripMenuItem("Mark as Read/Unread", null, (s, e) => ToggleCurrentArticleRead()));
            _lvArticles.ContextMenuStrip = _contextMenu;

            pnlHeadlinesSide.Controls.Add(_lvArticles);
            pnlHeadlinesSide.Controls.Add(_lblHeadlinesHeader);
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

            if (_currentSortColumn == e.Column)
            {
                // Cycle: Ascending (up to down) -> Descending (down to up) -> None (Default sorting)
                if (_currentSortOrder == SortOrderState.Ascending)
                {
                    _currentSortOrder = SortOrderState.Descending;
                }
                else if (_currentSortOrder == SortOrderState.Descending)
                {
                    _currentSortOrder = SortOrderState.None;
                    _currentSortColumn = -1;
                }
                else
                {
                    _currentSortOrder = SortOrderState.Ascending;
                }
            }
            else
            {
                _currentSortColumn = e.Column;
                _currentSortOrder = SortOrderState.Ascending;
            }

            UpdateColumnHeaderSortIndicators();
            ApplyFilter();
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

            string GetIndicator(int col)
            {
                if (_currentSortColumn != col) return "";
                return _currentSortOrder == SortOrderState.Ascending ? "  ▲" :
                       _currentSortOrder == SortOrderState.Descending ? "  ▼" : "";
            }

            _lvArticles.Columns[0].Text = titleText + GetIndicator(0);
            _lvArticles.Columns[1].Text = sourceText + GetIndicator(1);
            _lvArticles.Columns[2].Text = dateText + GetIndicator(2);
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

        private void PopulateCategories()
        {
            _cboCategoryFilter.Items.Clear();
            _cboCategoryFilter.Items.Add(Lang.T(StringKeys.HeadCategoryAll));
            foreach (FeedCategory cat in Enum.GetValues(typeof(FeedCategory)))
            {
                if (cat != FeedCategory.All)
                    _cboCategoryFilter.Items.Add(cat.GetDisplayName());
            }
            _cboCategoryFilter.SelectedIndex = 0;
        }

        public void ApplyLocalization()
        {
            if (this.IsDisposed) return;

            _btnRefresh.Text = "🔄 " + Lang.T(StringKeys.HeadRefresh);
            _btnCopySummary.Text = "📋 " + Lang.T(StringKeys.HeadCopySummary);
            _btnExport.Text = "💾 " + Lang.T(StringKeys.HeadExport);
            _topBarToolTip.SetToolTip(_btnFetchFullStory, Lang.T(StringKeys.HeadLoadFullStoryTip));
            _btnBookmark.Text = "⭐";
            _btnMarkAllRead.Text = "✓✓";
            _txtSearch.PlaceholderText = Lang.T(StringKeys.HeadSearchPlaceholder);
            _lblSummaryTitle.Text = "✨ " + Lang.T(StringKeys.HeadAiSummaryTitle);
            _lblSummaryHint.Text = Lang.T(StringKeys.HeadAiSummaryHint);
            _txtSummary.PlaceholderText = Lang.T(StringKeys.HeadAiSummaryPlaceholder);
            _btnRegenerateSummary.Text = "🔄 " + Lang.T(StringKeys.HeadAiBtnRegenerate);

            SetupListViewColumns();
            UpdateHeaderTitle();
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

            UpdateSummaryPaneVisibility(_currentArticle);
        }

        private void UpdateSummaryPaneVisibility(NewsArticle? article)
        {
            if (_middleSplit == null) return;

            bool isAiDisabled = _configService.Settings.IsAiDisabled;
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

                    string snippet = !string.IsNullOrWhiteSpace(updatedArticle.Summary)
                        ? updatedArticle.Summary
                        : updatedArticle.ContentClean;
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

            if (catIdx > 0)
            {
                FeedCategory selectedCat = (FeedCategory)catIdx;
                var feedIdsInCat = _storageService.GetFeeds()
                    .Where(f => f.Category == selectedCat && f.IsEnabled)
                    .Select(f => f.Id)
                    .ToHashSet();

                filtered = filtered.Where(a => feedIdsInCat.Contains(a.FeedId));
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

            // Apply 3-State Column Sorting
            if (_currentSortColumn == 0) // Headline (Title)
            {
                filtered = _currentSortOrder == SortOrderState.Ascending
                    ? filtered.OrderBy(a => a.Title, StringComparer.CurrentCultureIgnoreCase)
                    : filtered.OrderByDescending(a => a.Title, StringComparer.CurrentCultureIgnoreCase);
            }
            else if (_currentSortColumn == 1) // Source (FeedName)
            {
                filtered = _currentSortOrder == SortOrderState.Ascending
                    ? filtered.OrderBy(a => a.FeedName, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(a => a.PublishedUtc)
                    : filtered.OrderByDescending(a => a.FeedName, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(a => a.PublishedUtc);
            }
            else if (_currentSortColumn == 2) // Date
            {
                filtered = _currentSortOrder == SortOrderState.Ascending
                    ? filtered.OrderBy(a => a.PublishedUtc)
                    : filtered.OrderByDescending(a => a.PublishedUtc);
            }
            else // Default sorting: Latest articles first
            {
                filtered = filtered.OrderByDescending(a => a.PublishedUtc);
            }

            _displayedArticles.Clear();
            _displayedArticles.AddRange(filtered);

            PopulateListView();
            UpdateHeaderTitle();
        }

        private void PopulateListView()
        {
            _lvArticles.BeginUpdate();
            _lvArticles.Items.Clear();
            _lvArticles.Groups.Clear();

            bool useDateGroups = (_currentSortColumn == -1);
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

                string snippet = !string.IsNullOrWhiteSpace(article.Summary)
                    ? article.Summary
                    : article.ContentClean;
                if (snippet.Length > 260) snippet = snippet.Substring(0, 260) + "...";

                string statusStr = (article.IsRead ? "✓ Read" : "● Unread") + (article.IsBookmarked ? "  •  Bookmarked ⭐" : "");

                lvi.ToolTipText = $"{article.Title}\r\n\r\n" +
                                  $"Source: {article.FeedName}   •   Date: {article.PublishedUtc.ToLocalTime():g}\r\n" +
                                  $"Status: {statusStr}\r\n\r\n" +
                                  $"{snippet}";

                _lvArticles.Items.Add(lvi);
            }

            // Restore selection smoothly if current article is still displayed
            if (_currentArticle != null)
            {
                bool found = false;
                foreach (ListViewItem item in _lvArticles.Items)
                {
                    if (item.Tag is NewsArticle a && a.Id == _currentArticle.Id)
                    {
                        item.Selected = true;
                        item.EnsureVisible();
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    _currentArticle = null;
                    ResetArticleViewer();
                }
            }

            _lvArticles.EndUpdate();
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
            if (_lvArticles.SelectedItems.Count == 0)
            {
                _currentArticle = null;
                ResetArticleViewer();
                return;
            }

            var item = _lvArticles.SelectedItems[0];
            if (item.Tag is NewsArticle article)
            {
                bool isSameArticle = (_currentArticle?.Id == article.Id);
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
                    _logger.Report($"[Reader] Selected article: '{article.Title}' [{article.FeedName}]");
                    DisplayArticle(article);
                    UpdateSummaryPaneVisibility(article);
                }
            }
        }

        private void DisplayArticle(NewsArticle article)
        {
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
            _btnFetchFullStory.Enabled = !string.IsNullOrWhiteSpace(article.Url);
            _btnBookmark.Enabled = true;
            _btnBookmark.Text = article.IsBookmarked ? "⭐" : "☆";

            // Sanitize legacy "Comments" placeholder if present
            if (string.Equals(article.ContentClean?.Trim(), "Comments", StringComparison.OrdinalIgnoreCase))
            {
                article.ContentClean = string.Empty;
            }

            _txtSummary.Text = article.Summary;

            // Unconditionally auto-fetch full web content in background if article is empty, teaser, or aggregator link
            bool needsFullWebStory = string.IsNullOrWhiteSpace(article.ContentClean) ||
                                     article.ContentClean.Length < 350 ||
                                     article.ContentClean.StartsWith("Hacker News Discussion", StringComparison.OrdinalIgnoreCase);

            if (needsFullWebStory &&
                !string.IsNullOrWhiteSpace(article.Url) &&
                article.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                string fetchingMsg = Lang.T(StringKeys.HeadFetchingFullStory);
                if (string.IsNullOrWhiteSpace(article.ContentClean))
                {
                    _rtbArticleBody.Text = $"⏳ {fetchingMsg}";
                }
                else
                {
                    _rtbArticleBody.Text = $"{article.ContentClean}\r\n\r\n⏳ {fetchingMsg}";
                }
                _ = FetchFullArticleInBackgroundAsync(article);
            }
            else
            {
                _rtbArticleBody.Text = string.IsNullOrWhiteSpace(article.ContentClean)
                    ? $"({Lang.T(StringKeys.HeadNoArticlesFound)})"
                    : article.ContentClean;
            }

            // Update AI summary hint (clean model name without Priority)
            if (!string.IsNullOrWhiteSpace(article.Summary))
            {
                _lblSummaryHint.Text = _configService.Settings.GetEffectiveModelName();
            }
            else
            {
                _lblSummaryHint.Text = Lang.T(StringKeys.HeadAiSummaryHint);
            }

            // Auto-summarize when user opens a news article if not already summarized
            if (!_configService.Settings.IsAiDisabled &&
                _configService.Settings.AutoSummarizeOnOpen &&
                string.IsNullOrWhiteSpace(article.Summary))
            {
                _txtSummary.Text = Lang.T(StringKeys.HeadAiSummarizing);
                _lblSummaryHint.Text = Lang.T(StringKeys.HeadAiSummarizing);
                _middleSplit.Panel2Collapsed = false;

                if (!needsFullWebStory)
                {
                    _ = TriggerAutoSummaryAsync(article);
                }
            }
        }

        private void UpdateArticleMetaLabel(NewsArticle article)
        {
            string author = string.IsNullOrWhiteSpace(article.Author) ? "Unknown" : article.Author;
            string date = article.PublishedUtc.ToLocalTime().ToString("g");
            _lblArticleMeta.Text = $"{Lang.T(StringKeys.HeadMetaSource)} {article.FeedName}   •   {Lang.T(StringKeys.HeadMetaAuthor)} {author}   •   {Lang.T(StringKeys.HeadMetaPublished)} {date}   •   ~{article.EstimatedReadingMinutes} {Lang.T(StringKeys.HeadMetaReadTime)}";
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
                        if (_currentArticle?.Id == article.Id)
                        {
                            _rtbArticleBody.Text = article.ContentClean;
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
                        if (_currentArticle?.Id == article.Id)
                        {
                            if (string.IsNullOrWhiteSpace(article.ContentClean))
                            {
                                _rtbArticleBody.Text = $"{article.Title}\r\n\r\nDirect link: {article.Url}\r\n\r\n[Web page did not return readable text. Click '🌐 Open in Browser' in the toolbar above to view.]";
                            }
                            else
                            {
                                _rtbArticleBody.Text = article.ContentClean;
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
                    if (_currentArticle?.Id == article.Id)
                    {
                        if (string.IsNullOrWhiteSpace(article.ContentClean))
                        {
                            _rtbArticleBody.Text = $"{article.Title}\r\n\r\nDirect link: {article.Url}\r\n\r\n[Web extraction unavailable. Click '🌐 Open in Browser' to view.]";
                        }
                        else
                        {
                            _rtbArticleBody.Text = article.ContentClean;
                        }
                    }
                };

                if (this.InvokeRequired) this.BeginInvoke(revertUi);
                else revertUi();
            }
        }

        private void ResetArticleViewer()
        {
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
            _btnFetchFullStory.Enabled = false;
            _btnBookmark.Enabled = false;
            _btnBookmark.Text = "⭐";
            _rtbArticleBody.Clear();
            _txtSummary.Clear();
            _lblSummaryHint.Text = Lang.T(StringKeys.HeadAiSummaryHint);
            UpdateSummaryPaneVisibility(null);
        }

        public async Task SyncFeedsAsync()
        {
            if (_syncCts != null) return;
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

        private async Task TriggerAutoSummaryAsync(NewsArticle article)
        {
            try
            {
                _activeArticleSummaryCts?.Cancel();
                _activeArticleSummaryCts = new CancellationTokenSource();
                var token = _activeArticleSummaryCts.Token;

                // Auto-start llama-server if selected and not running
                if (string.Equals(_configService.Settings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase) &&
                    _configService.Settings.AutoStartLlamaServer &&
                    !_llamaManager.IsRunning)
                {
                    _logger.Report("[AI] Starting llama-server for auto-summary...");
                    await _llamaManager.StartAsync(
                        _configService.Settings.LlamaModelPath,
                        _configService.Settings.LlamaServerPort,
                        _configService.Settings.LlamaGpuLayers,
                        _configService.Settings.LlamaContextSize,
                        _logger,
                        token);
                }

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
                            _txtSummary.Text = article.Summary;
                            _lblSummaryHint.Text = _configService.Settings.GetEffectiveModelName();
                        }
                    };

                    if (this.InvokeRequired) this.BeginInvoke(updateUi);
                    else updateUi();

                    if (!_configService.Settings.KeepModelInVram || _configService.Settings.InstantVramUnload)
                    {
                        _logger.Report("[AI] Unloading model from VRAM as configured (KeepModelInVram=false)...");
                        _llamaManager.Stop(_logger);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                _logger.Report($"[AI] Auto-summary error for '{article.Title}': {ex.Message}");
                if (!_configService.Settings.KeepModelInVram || _configService.Settings.InstantVramUnload)
                {
                    _llamaManager.Stop(_logger);
                }
                Action errorUi = () =>
                {
                    if (_currentArticle?.Id == article.Id)
                    {
                        _txtSummary.Text = $"(Summary error: {ex.Message})";
                    }
                };
                if (this.InvokeRequired) this.BeginInvoke(errorUi);
                else errorUi();
            }
        }

        private async Task SummarizeCurrentArticleAsync()
        {
            if (_currentArticle == null) return;

            if (_configService.Settings.IsAiDisabled)
            {
                MessageBox.Show("AI backend is disabled in Settings.", "AI Disabled", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _txtSummary.Text = Lang.T(StringKeys.HeadAiSummarizing);
            _lblSummaryHint.Text = Lang.T(StringKeys.HeadAiSummarizing);
            _middleSplit.Panel2Collapsed = false;

            // Start llama-server if needed
            if (string.Equals(_configService.Settings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase) &&
                _configService.Settings.AutoStartLlamaServer &&
                !_llamaManager.IsRunning)
            {
                _logger.Report("[AI] Starting llama-server for single article summary...");
                await _llamaManager.StartAsync(
                    _configService.Settings.LlamaModelPath,
                    _configService.Settings.LlamaServerPort,
                    _configService.Settings.LlamaGpuLayers,
                    _configService.Settings.LlamaContextSize,
                    _logger);
            }

            _logger.Report($"[AI] Summarizing article: '{_currentArticle.Title}' via {_configService.Settings.GetBackendDisplayName()}");
            string summary = await _llmService.SummarizeArticleAsync(_currentArticle, _configService.Settings);
            _currentArticle.Summary = summary;
            _storageService.UpdateArticle(_currentArticle);

            _logger.Report($"[AI] Single brief completed for '{_currentArticle.Title}'.");
            DisplayArticle(_currentArticle);

            if (!_configService.Settings.KeepModelInVram || _configService.Settings.InstantVramUnload)
            {
                _logger.Report("[AI] Unloading model from VRAM as configured (KeepModelInVram=false)...");
                _llamaManager.Stop(_logger);
            }
        }

        private void OnCopySummaryClick(object? sender, EventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_txtSummary.Text))
            {
                Clipboard.SetText(_txtSummary.Text);
                _logger.Report("[Summary] AI Executive brief copied to clipboard.");
                MessageBox.Show("AI Executive Brief copied to clipboard!", "Copied", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void OnExportClick(object? sender, EventArgs e)
        {
            if (_currentArticle == null) return;

            using var sfd = new SaveFileDialog
            {
                Filter = "Markdown (*.md)|*.md|Text File (*.txt)|*.txt",
                FileName = $"{SanitizeFileName(_currentArticle.Title)}.md"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"# {_currentArticle.Title}");
                sb.AppendLine($"**Source:** {_currentArticle.FeedName} | **Published:** {_currentArticle.PublishedUtc:u} | **Link:** {_currentArticle.Url}");
                sb.AppendLine();
                if (!string.IsNullOrWhiteSpace(_currentArticle.Summary))
                {
                    sb.AppendLine("## AI Executive Summary");
                    sb.AppendLine(_currentArticle.Summary);
                    sb.AppendLine();
                }
                sb.AppendLine("## Article Content");
                sb.AppendLine(_currentArticle.ContentClean);

                File.WriteAllText(sfd.FileName, sb.ToString());
                _logger.Report($"[Export] Article '{_currentArticle.Title}' exported to '{sfd.FileName}'.");
                MessageBox.Show("Article successfully exported!", "Exported", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
            _logger.Report($"[Bookmark] '{_currentArticle.Title}' {(_currentArticle.IsBookmarked ? "saved" : "unsaved")}.");
        }

        private void ToggleCurrentArticleRead()
        {
            if (_currentArticle == null) return;
            _currentArticle.IsRead = !_currentArticle.IsRead;
            _storageService.UpdateArticle(_currentArticle);
            _logger.Report($"[ReadState] '{_currentArticle.Title}' marked as {(_currentArticle.IsRead ? "read" : "unread")}.");
            ApplyFilter();
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name.Length > 40 ? name.Substring(0, 40) : name;
        }

        public void CancelOperations()
        {
            _syncCts?.Cancel();
            _activeArticleSummaryCts?.Cancel();
        }
    }
}
