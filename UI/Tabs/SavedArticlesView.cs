using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KerkenezNews.Languages;
using KerkenezNews.Models;
using KerkenezNews.Services;

namespace KerkenezNews.UI.Tabs
{
    public class SavedArticlesView : UserControl
    {
        private readonly FeedStorageService _storageService;
        private readonly TelemetryService? _telemetryService;

        private Label _lblHeader = null!;
        private ListView _lvSaved = null!;
        private Button _btnRemove = null!;
        private Button _btnOpenBrowser = null!;

        public SavedArticlesView(FeedStorageService storageService, TelemetryService? telemetryService = null)
        {
            _storageService = storageService;
            _telemetryService = telemetryService;

            InitializeComponent();
            LoadSavedArticles();

            _storageService.ArticlesChanged += () =>
            {
                if (this.InvokeRequired) this.BeginInvoke(new Action(LoadSavedArticles));
                else LoadSavedArticles();
            };
            _storageService.ArticleUpdated += (a) =>
            {
                if (this.InvokeRequired) this.BeginInvoke(new Action(LoadSavedArticles));
                else LoadSavedArticles();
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

            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = (topPad * 2) + btnH + 2,
                Padding = new Padding((int)(14 * scale), topPad, (int)(14 * scale), topPad),
                BackColor = Color.White
            };

            topBar.Paint += (s, e) =>
            {
                using var p = new Pen(Color.FromArgb(222, 226, 230), 1);
                e.Graphics.DrawLine(p, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
            };

            _lblHeader = new Label
            {
                Text = "⭐ " + Lang.T(StringKeys.SavedTitle),
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 30, 30),
                Padding = new Padding(0, (int)(4 * scale), 0, 0),
                UseMnemonic = false
            };

            var actionsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                AutoSize = true
            };

            _btnOpenBrowser = new Button
            {
                Text = "🌐 " + Lang.T(StringKeys.HeadOpenBrowser),
                AutoSize = true,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9F)
            };
            _btnOpenBrowser.Click += (s, e) =>
            {
                if (_lvSaved.SelectedItems.Count > 0 && _lvSaved.SelectedItems[0].Tag is NewsArticle article && !string.IsNullOrWhiteSpace(article.Url))
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(article.Url) { UseShellExecute = true });
                        var feedCat = _storageService.GetFeeds().FirstOrDefault(f => f.Id == article.FeedId)?.Category.ToString() ?? string.Empty;
                        _telemetryService?.RecordOpenInBrowser(article, feedCat, fromSavedView: true);
                    }
                    catch { }
                }
            };

            _btnRemove = new Button
            {
                Text = "🗑 " + Lang.T(StringKeys.SavedRemove),
                AutoSize = true,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9F)
            };
            _btnRemove.Click += (s, e) =>
            {
                if (_lvSaved.SelectedItems.Count > 0 && _lvSaved.SelectedItems[0].Tag is NewsArticle article)
                {
                    article.IsBookmarked = false;
                    _storageService.UpdateArticle(article);
                    var feedCat = _storageService.GetFeeds().FirstOrDefault(f => f.Id == article.FeedId)?.Category.ToString() ?? string.Empty;
                    _telemetryService?.RecordBookmarkToggled(article, isBookmarked: false, feedCat, fromSavedView: true);
                    LoadSavedArticles();
                }
            };

            actionsFlow.Controls.Add(_btnRemove);
            actionsFlow.Controls.Add(_btnOpenBrowser);

            var tt = new ToolTip { AutoPopDelay = 5000, InitialDelay = 300, ReshowDelay = 150 };
            tt.SetToolTip(_btnOpenBrowser, "Open selected saved article in default web browser");
            tt.SetToolTip(_btnRemove, "Remove selected article from bookmarks");

            topBar.Controls.Add(actionsFlow);
            topBar.Controls.Add(_lblHeader);

            var pnlContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding((int)(14 * scale))
            };

            _lvSaved = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5F),
                ShowItemToolTips = true
            };

            SetupColumns();
            _lvSaved.DoubleClick += (s, e) => _btnOpenBrowser.PerformClick();

            pnlContainer.Controls.Add(_lvSaved);

            this.Controls.Add(pnlContainer);
            this.Controls.Add(topBar);
        }

        private void SetupColumns()
        {
            _lvSaved.BeginUpdate();
            _lvSaved.Columns.Clear();
            _lvSaved.Columns.Add(Lang.T(StringKeys.HeadColTitle), 360);
            _lvSaved.Columns.Add(Lang.T(StringKeys.HeadColFeed), 140);
            _lvSaved.Columns.Add(Lang.T(StringKeys.HeadColDate), 110);
            _lvSaved.Columns.Add("Summary", 280);
            _lvSaved.EndUpdate();
        }

        public void ApplyLocalization()
        {
            _lblHeader.Text = "⭐ " + Lang.T(StringKeys.SavedTitle);
            _btnRemove.Text = "🗑 " + Lang.T(StringKeys.SavedRemove);
            _btnOpenBrowser.Text = "🌐 " + Lang.T(StringKeys.HeadOpenBrowser);

            SetupColumns();
            LoadSavedArticles();
        }

        public void LoadSavedArticles()
        {
            _lvSaved.BeginUpdate();
            _lvSaved.Items.Clear();

            var saved = _storageService.GetArticles()
                .Where(a => a.IsBookmarked)
                .OrderByDescending(a => a.PublishedUtc);

            foreach (var article in saved)
            {
                var lvi = new ListViewItem(article.Title) { Tag = article };
                lvi.SubItems.Add(article.FeedName);
                lvi.SubItems.Add(article.PublishedUtc.ToLocalTime().ToString("g"));
                string cleanSummary = MarkdownRtfRenderer.StripMarkdownToPlainText(article.Summary);
                string brief = !string.IsNullOrWhiteSpace(cleanSummary)
                    ? (cleanSummary.Length > 80 ? cleanSummary.Substring(0, 80) + "..." : cleanSummary)
                    : "";
                lvi.SubItems.Add(brief);

                string snippet = !string.IsNullOrWhiteSpace(cleanSummary)
                    ? cleanSummary
                    : MarkdownRtfRenderer.StripMarkdownToPlainText(article.ContentClean);
                if (snippet.Length > 260) snippet = snippet.Substring(0, 260) + "...";

                lvi.ToolTipText = $"{article.Title}\r\n\r\n" +
                                  $"Source: {article.FeedName}   •   Date: {article.PublishedUtc.ToLocalTime():g}\r\n" +
                                  $"URL: {article.Url}\r\n\r\n" +
                                  $"{snippet}";

                _lvSaved.Items.Add(lvi);
            }

            _lvSaved.EndUpdate();
        }
    }
}
