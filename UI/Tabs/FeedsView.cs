using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using KerkenezNews.Languages;
using KerkenezNews.Models;
using KerkenezNews.Services;
using KerkenezNews.UI.Controls;

namespace KerkenezNews.UI.Tabs
{
    public class FeedsView : UserControl
    {
        private readonly FeedStorageService _storageService;
        private readonly FeedParserService _parserService;
        private readonly IProgress<string>? _logger;
        private readonly TelemetryService? _telemetryService;

        private Panel _topBar = null!;
        private Button _btnAdd = null!;
        private Button _btnToggleStatus = null!;
        private Button _btnEdit = null!;
        private Button _btnDelete = null!;
        private Button _btnImportOpml = null!;
        private Button _btnExportOpml = null!;
        private SafeListView _lvFeeds = null!;
        private ContextMenuStrip _contextMenu = null!;
        private bool _isLoadingFeeds = false;

        public event Action? FeedsChanged;

        public FeedsView(
            FeedStorageService storageService,
            FeedParserService parserService,
            IProgress<string>? logger = null,
            TelemetryService? telemetryService = null)
        {
            _storageService = storageService;
            _parserService = parserService;
            _logger = logger;
            _telemetryService = telemetryService;

            InitializeComponent();
            LoadFeeds();

            _storageService.FeedsChanged += () =>
            {
                if (this.InvokeRequired) this.BeginInvoke(new Action(LoadFeeds));
                else LoadFeeds();
            };

            LanguageManager.Instance.LanguageChanged += (s, e) => ApplyLocalization();
            ApplyLocalization();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            this.BackColor = Color.FromArgb(248, 249, 250);

            float scale = this.DeviceDpi / 96f;
            int topPad = (int)(14 * scale);
            int btnH = (int)(34 * scale);

            _topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = (topPad * 2) + btnH + 2,
                Padding = new Padding((int)(14 * scale), topPad, (int)(14 * scale), topPad),
                BackColor = Color.White
            };

            _topBar.Paint += (s, e) =>
            {
                using var p = new Pen(Color.FromArgb(222, 226, 230), 1);
                e.Graphics.DrawLine(p, 0, _topBar.Height - 1, _topBar.Width, _topBar.Height - 1);
            };

            var actionsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                Margin = new Padding(0)
            };

            _btnAdd = CreateButton("➕ " + Lang.T(StringKeys.FeedsAddBtn), true, scale);
            _btnAdd.Click += OnAddFeedClick;

            _btnToggleStatus = CreateButton("⚡ " + Lang.T(StringKeys.FeedsToggleBtn), false, scale);
            _btnToggleStatus.Click += (s, e) => ToggleSelectedFeed();

            _btnEdit = CreateButton("✏️ " + Lang.T(StringKeys.FeedsEditBtn), false, scale);
            _btnEdit.Click += OnEditFeedClick;

            _btnDelete = CreateButton("🗑 " + Lang.T(StringKeys.FeedsDeleteBtn), false, scale);
            _btnDelete.Click += OnDeleteFeedClick;

            _btnImportOpml = CreateButton("📥 " + Lang.T(StringKeys.FeedsOpmlImport), false, scale);
            _btnImportOpml.Click += OnImportOpmlClick;

            _btnExportOpml = CreateButton("📤 " + Lang.T(StringKeys.FeedsOpmlExport), false, scale);
            _btnExportOpml.Click += OnExportOpmlClick;

            actionsFlow.Controls.Add(_btnAdd);
            actionsFlow.Controls.Add(_btnToggleStatus);
            actionsFlow.Controls.Add(_btnEdit);
            actionsFlow.Controls.Add(_btnDelete);
            actionsFlow.Controls.Add(_btnImportOpml);
            actionsFlow.Controls.Add(_btnExportOpml);

            var tt = new ToolTip { AutoPopDelay = 5000, InitialDelay = 300, ReshowDelay = 150 };
            tt.SetToolTip(_btnAdd, "Subscribe to a new RSS or Atom feed");
            tt.SetToolTip(_btnToggleStatus, "Pause or resume synchronization for selected feed (Space)");
            tt.SetToolTip(_btnEdit, "Edit selected feed name, URL, or category (Enter)");
            tt.SetToolTip(_btnDelete, "Remove selected feed and delete its cached articles (Delete)");
            tt.SetToolTip(_btnImportOpml, "Import feed subscriptions from an OPML file");
            tt.SetToolTip(_btnExportOpml, "Export your feeds to an OPML 2.0 XML file");

            _topBar.Controls.Add(actionsFlow);

            var pnlContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding((int)(14 * scale))
            };

            _lvFeeds = new SafeListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                CheckBoxes = false,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5F),
                ShowItemToolTips = true
            };

            _contextMenu = new ContextMenuStrip();
            var itemToggle = new ToolStripMenuItem("⚡ " + Lang.T(StringKeys.FeedsToggleBtn), null, (s, e) => ToggleSelectedFeed());
            var itemEdit = new ToolStripMenuItem("✏️ " + Lang.T(StringKeys.FeedsEditBtn), null, OnEditFeedClick);
            var itemDelete = new ToolStripMenuItem("🗑 " + Lang.T(StringKeys.FeedsDeleteBtn), null, OnDeleteFeedClick);
            _contextMenu.Items.Add(itemToggle);
            _contextMenu.Items.Add(itemEdit);
            _contextMenu.Items.Add(itemDelete);
            _lvFeeds.ContextMenuStrip = _contextMenu;

            _lvFeeds.DoubleClick += OnEditFeedClick;
            _lvFeeds.KeyDown += OnListViewKeyDown;
            _lvFeeds.MouseClick += OnListViewMouseClick;
            _lvFeeds.MouseMove += OnListViewMouseMove;
            _lvFeeds.MouseLeave += (s, e) => _lvFeeds.Cursor = Cursors.Default;

            SetupColumns();

            pnlContainer.Controls.Add(_lvFeeds);

            this.Controls.Add(pnlContainer);
            this.Controls.Add(_topBar);
        }

        private Button CreateButton(string text, bool isBold, float scale)
        {
            return new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding((int)(7 * scale), (int)(5 * scale), (int)(7 * scale), (int)(5 * scale)),
                Margin = new Padding(0, 0, (int)(6 * scale), 0),
                FlatStyle = FlatStyle.System,
                Font = new Font("Segoe UI", 9F, isBold ? FontStyle.Bold : FontStyle.Regular),
                Cursor = Cursors.Hand
            };
        }

        private void SetupColumns()
        {
            _lvFeeds.BeginUpdate();
            _lvFeeds.Columns.Clear();
            _lvFeeds.Columns.Add(Lang.T(StringKeys.FeedsColStatus), 95);
            _lvFeeds.Columns.Add(Lang.T(StringKeys.FeedsColName), 220);
            _lvFeeds.Columns.Add(Lang.T(StringKeys.FeedsColCategory), 120);
            _lvFeeds.Columns.Add(Lang.T(StringKeys.FeedsColArticles), 80);
            _lvFeeds.Columns.Add(Lang.T(StringKeys.FeedsColLastSync), 130);
            _lvFeeds.Columns.Add(Lang.T(StringKeys.FeedsColUrl), 320);
            _lvFeeds.EndUpdate();
        }

        public void ApplyLocalization()
        {
            _btnAdd.Text = "➕ " + Lang.T(StringKeys.FeedsAddBtn);
            _btnToggleStatus.Text = "⚡ " + Lang.T(StringKeys.FeedsToggleBtn);
            _btnEdit.Text = "✏️ " + Lang.T(StringKeys.FeedsEditBtn);
            _btnDelete.Text = "🗑 " + Lang.T(StringKeys.FeedsDeleteBtn);
            _btnImportOpml.Text = "📥 " + Lang.T(StringKeys.FeedsOpmlImport);
            _btnExportOpml.Text = "📤 " + Lang.T(StringKeys.FeedsOpmlExport);

            if (_contextMenu.Items.Count >= 3)
            {
                _contextMenu.Items[0].Text = "⚡ " + Lang.T(StringKeys.FeedsToggleBtn);
                _contextMenu.Items[1].Text = "✏️ " + Lang.T(StringKeys.FeedsEditBtn);
                _contextMenu.Items[2].Text = "🗑 " + Lang.T(StringKeys.FeedsDeleteBtn);
            }

            SetupColumns();
            LoadFeeds();
        }

        public void LoadFeeds()
        {
            if (_isLoadingFeeds) return;
            _isLoadingFeeds = true;
            try
            {
                _lvFeeds.BeginUpdate();
                _lvFeeds.Items.Clear();

                var feeds = _storageService.GetFeeds();
                foreach (var feed in feeds)
                {
                    string statusText = feed.IsEnabled
                        ? ("✅ " + Lang.T(StringKeys.FeedsStatusActive))
                        : ("⏸ " + Lang.T(StringKeys.FeedsStatusPaused));

                    var lvi = new ListViewItem(statusText)
                    {
                        Tag = feed,
                        ForeColor = feed.IsEnabled ? Color.FromArgb(20, 20, 20) : Color.FromArgb(130, 130, 130)
                    };

                    lvi.SubItems.Add(feed.Name);
                    lvi.SubItems.Add(feed.Category.GetDisplayName());
                    lvi.SubItems.Add(feed.TotalArticlesCount.ToString());
                    lvi.SubItems.Add(feed.LastUpdatedUtc.HasValue ? feed.LastUpdatedUtc.Value.ToLocalTime().ToString("g") : "Never");
                    lvi.SubItems.Add(feed.Url);

                    lvi.ToolTipText = $"{feed.Name}\r\n" +
                                      $"URL: {feed.Url}\r\n" +
                                      $"Category: {feed.Category.GetDisplayName()}   •   Status: {(feed.IsEnabled ? "Active" : "Paused")}\r\n" +
                                      $"Cached Articles: {feed.TotalArticlesCount}   •   Last Sync: {(feed.LastUpdatedUtc.HasValue ? feed.LastUpdatedUtc.Value.ToLocalTime().ToString("g") : "Never")}";

                    _lvFeeds.Items.Add(lvi);
                }

                _lvFeeds.EndUpdate();
            }
            finally
            {
                _isLoadingFeeds = false;
            }
        }

        private void OnListViewMouseClick(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.Clicks > 1) return;

            var hit = _lvFeeds.HitTest(e.Location);
            if (hit.Item != null && hit.Item.Tag is NewsFeed feed)
            {
                int col0Right = hit.Item.SubItems.Count > 1 ? hit.Item.SubItems[1].Bounds.Left : (_lvFeeds.Columns.Count > 0 ? _lvFeeds.Columns[0].Width : 95);
                bool isStatusClick = e.X < col0Right;
                if (isStatusClick)
                {
                    ToggleFeed(hit.Item, feed);
                }
            }
        }

        private void OnListViewMouseMove(object? sender, MouseEventArgs e)
        {
            var hit = _lvFeeds.HitTest(e.Location);
            if (hit.Item != null)
            {
                int col0Right = hit.Item.SubItems.Count > 1 ? hit.Item.SubItems[1].Bounds.Left : (_lvFeeds.Columns.Count > 0 ? _lvFeeds.Columns[0].Width : 95);
                bool isOverStatus = e.X < col0Right;
                _lvFeeds.Cursor = isOverStatus ? Cursors.Hand : Cursors.Default;
            }
            else
            {
                _lvFeeds.Cursor = Cursors.Default;
            }
        }

        private void ToggleFeed(ListViewItem item, NewsFeed feed)
        {
            feed.IsEnabled = !feed.IsEnabled;
            _storageService.UpdateFeed(feed);
            _telemetryService?.RecordFeedAction(feed, feed.IsEnabled ? TelemetryExplicitActions.FeedResumed : TelemetryExplicitActions.FeedPaused);
            _logger?.Report($"[Feeds] Feed '{feed.Name}' {(feed.IsEnabled ? "enabled (Active)" : "disabled (Paused)")}.");

            item.Text = feed.IsEnabled
                ? ("✅ " + Lang.T(StringKeys.FeedsStatusActive))
                : ("⏸ " + Lang.T(StringKeys.FeedsStatusPaused));
            item.ForeColor = feed.IsEnabled ? Color.FromArgb(20, 20, 20) : Color.FromArgb(130, 130, 130);

            FeedsChanged?.Invoke();
        }

        private void ToggleSelectedFeed()
        {
            if (_lvFeeds.SelectedItems.Count == 0) return;
            var item = _lvFeeds.SelectedItems[0];
            if (item.Tag is NewsFeed feed)
            {
                ToggleFeed(item, feed);
            }
        }

        private void OnListViewKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space)
            {
                ToggleSelectedFeed();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Delete)
            {
                OnDeleteFeedClick(sender, e);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                OnEditFeedClick(sender, e);
                e.Handled = true;
            }
        }

        private void OnAddFeedClick(object? sender, EventArgs e)
        {
            using var dlg = new AddFeedDialog(_parserService);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _storageService.AddFeed(dlg.ResultFeed);
                _telemetryService?.RecordFeedAction(dlg.ResultFeed, TelemetryExplicitActions.FeedAdded);
                _logger?.Report($"[Feeds] Added feed: '{dlg.ResultFeed.Name}' ({dlg.ResultFeed.Url}).");
                LoadFeeds();
                FeedsChanged?.Invoke();
            }
        }

        private void OnEditFeedClick(object? sender, EventArgs e)
        {
            if (_lvFeeds.SelectedItems.Count == 0) return;
            var item = _lvFeeds.SelectedItems[0];

            // If user double-clicked on status column, ignore to prevent opening edit dialog
            var mousePos = _lvFeeds.PointToClient(Cursor.Position);
            int col0Right = item.SubItems.Count > 1 ? item.SubItems[1].Bounds.Left : (_lvFeeds.Columns.Count > 0 ? _lvFeeds.Columns[0].Width : 95);
            if (mousePos.X < col0Right)
            {
                return;
            }

            if (item.Tag is NewsFeed feed)
            {
                using var dlg = new AddFeedDialog(_parserService, feed);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _storageService.UpdateFeed(dlg.ResultFeed);
                    _logger?.Report($"[Feeds] Updated feed: '{dlg.ResultFeed.Name}'.");
                    LoadFeeds();
                    FeedsChanged?.Invoke();
                }
            }
        }

        private void OnDeleteFeedClick(object? sender, EventArgs e)
        {
            if (_lvFeeds.SelectedItems.Count == 0) return;
            var item = _lvFeeds.SelectedItems[0];
            if (item.Tag is NewsFeed feed)
            {
                var res = MessageBox.Show(
                    this,
                    Lang.Format(StringKeys.FeedsDeleteConfirm, feed.Name),
                    Lang.T(StringKeys.FeedsDeleteBtn),
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (res == DialogResult.Yes)
                {
                    _storageService.RemoveFeed(feed.Id);
                    _telemetryService?.RecordFeedAction(feed, TelemetryExplicitActions.FeedRemoved);
                    _logger?.Report($"[Feeds] Removed feed: '{feed.Name}'.");
                    LoadFeeds();
                    FeedsChanged?.Invoke();
                }
            }
        }

        private void OnImportOpmlClick(object? sender, EventArgs e)
        {
            using var ofd = new OpenFileDialog
            {
                Filter = "OPML Files (*.opml;*.xml)|*.opml;*.xml|All Files (*.*)|*.*",
                Title = "Import Subscriptions from OPML"
            };

            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                try
                {
                    string xml = File.ReadAllText(ofd.FileName);
                    var imported = FeedParserService.ParseOpml(xml);
                    if (imported.Count > 0)
                    {
                        var existingUrls = new System.Collections.Generic.HashSet<string>(
                            _storageService.GetFeeds().Select(f => f.Url),
                            StringComparer.OrdinalIgnoreCase);

                        int added = 0;
                        foreach (var f in imported)
                        {
                            if (!existingUrls.Contains(f.Url))
                            {
                                _storageService.AddFeed(f);
                                added++;
                            }
                        }

                        _logger?.Report($"[Feeds] Imported {added} feed(s) from '{Path.GetFileName(ofd.FileName)}'.");
                        LoadFeeds();
                        FeedsChanged?.Invoke();
                        MessageBox.Show(Lang.Format(StringKeys.FeedsOpmlSuccess, added), "OPML Import", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                catch (Exception ex)
                {
                    _logger?.Report($"[Feeds] Failed to import OPML: {ex.Message}");
                    MessageBox.Show($"Failed to parse OPML: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnExportOpmlClick(object? sender, EventArgs e)
        {
            using var sfd = new SaveFileDialog
            {
                Filter = "OPML File (*.opml)|*.opml|XML File (*.xml)|*.xml",
                FileName = "KerkenezNews_Feeds.opml"
            };

            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                try
                {
                    var feeds = _storageService.GetFeeds();
                    string opml = FeedParserService.GenerateOpml(feeds);
                    File.WriteAllText(sfd.FileName, opml);
                    _logger?.Report($"[Feeds] Exported {feeds.Count} feed(s) to '{Path.GetFileName(sfd.FileName)}'.");
                    MessageBox.Show(Lang.Format(StringKeys.FeedsOpmlExportSuccess, feeds.Count), "OPML Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    _logger?.Report($"[Feeds] Failed to export OPML: {ex.Message}");
                    MessageBox.Show($"Failed to export OPML: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
