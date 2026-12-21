using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using KerkenezNews.Languages;
using KerkenezNews.Models;
using KerkenezNews.Services;
using KerkenezNews.UI.Controls;
using KerkenezNews.UI.Tabs;

namespace KerkenezNews.UI
{
    public class MainForm : Form
    {
        private readonly ConfigService _configService;
        private readonly FeedStorageService _storageService;
        private readonly FeedParserService _parserService;
        private readonly LlamaServerManager _llamaManager;
        private readonly LlmSummarizerService _llmService;
        private TelemetryService? _telemetryService;
        private NewsRecommendationService? _recommendationService;

        private SidebarNav _sidebar = null!;
        private Panel _contentPanel = null!;
        private StatusStrip _statusStrip = null!;
        private ToolStripStatusLabel _lblStatus = null!;
        private ToolStripStatusLabel _lblMetrics = null!;

        private HeadlinesView _headlinesView = null!;
        private FeedsView _feedsView = null!;
        private SavedArticlesView _savedView = null!;
        private SettingsView _settingsView = null!;
        private LogsView _logsView = null!;
        private System.Windows.Forms.Timer? _externalDbSyncTimer;

        private bool _isFirstLaunch;

        public MainForm(ConfigService? configService = null)
        {
            this.AutoScaleMode = AutoScaleMode.Dpi;

            _isFirstLaunch = ConfigService.IsFirstInstallation;

            _configService = configService ?? new ConfigService();
            _storageService = new FeedStorageService();
            _parserService = new FeedParserService();
            _llamaManager = new LlamaServerManager();
            _llmService = new LlmSummarizerService();

            InitializeComponent();
            Microsoft.Win32.SystemEvents.PowerModeChanged += OnSystemPowerModeChanged;

            string backendName = _configService.Settings.GetBackendDisplayName();
            UpdateStatusStrip(Lang.Format(StringKeys.StatusReadyBackend, backendName), Lang.T(StringKeys.StatusReady));

            this.Shown += async (s, e) =>
            {
                await Task.Yield();

                if (_isFirstLaunch && !ShortcutService.ShortcutsExist)
                {
                    try
                    {
                        var res = MessageBox.Show(
                            this,
                            Lang.T(StringKeys.MainShortcutsPromptDesc),
                            Lang.T(StringKeys.MainShortcutsPromptTitle),
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question);

                        if (res == DialogResult.Yes)
                        {
                            ShortcutService.CreateShortcuts();
                        }
                    }
                    catch { }
                }

                // Preload AI model on startup if enabled (LlamaCpp)
                _ = _headlinesView.CheckAndPreloadModelAsync();

                // Initial auto-sync on launch
                await _headlinesView.SyncFeedsAsync();

                // Summarize unsummarized articles at launch if configured
                if (!this.IsDisposed &&
                    _configService.Settings.AutoSummarizeAllAtLaunch &&
                    !_configService.Settings.IsAiDisabled)
                {
                    _ = _headlinesView.SummarizeAllUnsummarizedAsync(isLaunchAutoRun: true);
                }
            };

            this.Activated += (s, e) => _storageService.RefreshIfExternallyModified();
            _externalDbSyncTimer = new System.Windows.Forms.Timer { Interval = 4000 };
            _externalDbSyncTimer.Tick += (s, e) =>
            {
                if (!this.IsDisposed && this.Visible)
                {
                    _storageService.RefreshIfExternallyModified();
                }
            };
            _externalDbSyncTimer.Start();

            LanguageManager.Instance.LanguageChanged += (s, e) => ApplyLocalization();
            ApplyLocalization();
        }

        private void InitializeComponent()
        {
            // Set window icon
            try
            {
                using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("KerkenezNews.app.ico");
                if (stream != null)
                {
                    this.Icon = new Icon(stream);
                }
                else if (File.Exists("app.ico"))
                {
                    this.Icon = new Icon("app.ico");
                }
                else
                {
                    this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                }
            }
            catch { }

            // Window Dimensions Scaling
            var currentScreen = Screen.FromPoint(Cursor.Position) ?? Screen.PrimaryScreen;
            var workingArea = currentScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);

            double widthScale = _configService.Settings.WindowWidthScale > 0.1 && _configService.Settings.WindowWidthScale <= 1.0
                ? _configService.Settings.WindowWidthScale
                : 0.60;
            double heightScale = _configService.Settings.WindowHeightScale > 0.1 && _configService.Settings.WindowHeightScale <= 1.0
                ? _configService.Settings.WindowHeightScale
                : 0.56;

            int targetWidth = _configService.Settings.WindowWidth >= 960
                ? _configService.Settings.WindowWidth
                : (int)Math.Round(workingArea.Width * widthScale);
            int targetHeight = _configService.Settings.WindowHeight >= 540
                ? _configService.Settings.WindowHeight
                : (int)Math.Round(workingArea.Height * heightScale);

            int minWidth = Math.Min(960, workingArea.Width);
            int minHeight = Math.Min(540, workingArea.Height);

            targetWidth = Math.Clamp(targetWidth, minWidth, workingArea.Width);
            targetHeight = Math.Clamp(targetHeight, minHeight, workingArea.Height);

            this.MinimumSize = new Size(minWidth, minHeight);
            this.Size = new Size(targetWidth, targetHeight);
            this.StartPosition = FormStartPosition.Manual;
            this.Location = new Point(
                workingArea.Left + Math.Max(0, (workingArea.Width - targetWidth) / 2),
                workingArea.Top + Math.Max(0, (workingArea.Height - targetHeight) / 2)
            );
            this.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            this.BackColor = Color.FromArgb(248, 249, 250);
            this.KeyPreview = true;
            this.Text = Lang.T(StringKeys.AppTitle);

            // 1. Status Strip
            _statusStrip = new StatusStrip
            {
                Dock = DockStyle.Bottom,
                BackColor = Color.FromArgb(242, 244, 247),
                Font = new Font("Segoe UI", 8.5F),
                Height = 26
            };

            _lblStatus = new ToolStripStatusLabel
            {
                Text = Lang.T(StringKeys.StatusStartingUp),
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(50, 50, 50)
            };

            _lblMetrics = new ToolStripStatusLabel
            {
                Text = Lang.Format(StringKeys.StatusFeedsCount, 0),
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.FromArgb(80, 80, 80)
            };

            _statusStrip.Items.Add(_lblStatus);
            _statusStrip.Items.Add(_lblMetrics);

            // 2. Logs View
            _logsView = new LogsView();
            var logger = new Progress<string>(msg => _logsView.AppendLog(msg));
            _telemetryService = new TelemetryService(_configService, logger);
            _recommendationService = new NewsRecommendationService(_telemetryService, _configService, logger);

            // 3. Tab Views
            _headlinesView = new HeadlinesView(_configService, _storageService, _parserService, _llamaManager, _llmService, logger, _telemetryService, _recommendationService);
            _headlinesView.StatusUpdated += (status, vram) => UpdateStatusStrip(status, vram);

            _feedsView = new FeedsView(_storageService, _parserService, logger, _telemetryService);
            _feedsView.FeedsChanged += () => UpdateMetrics();

            _savedView = new SavedArticlesView(_storageService, _telemetryService);

            _settingsView = new SettingsView(_configService, _llmService, logger, _llamaManager, _telemetryService, _recommendationService);
            _settingsView.SettingsSaved += () =>
            {
                _headlinesView.ApplyAiModeLayout();
                UpdateMetrics();
            };

            _llamaManager.StateChanged += (running) =>
            {
                if (!this.IsDisposed)
                {
                    try { this.BeginInvoke(new Action(UpdateMetrics)); } catch { }
                }
            };

            // 4. Content Panel
            _contentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(248, 249, 250)
            };

            _contentPanel.Controls.Add(_headlinesView);
            _contentPanel.Controls.Add(_feedsView);
            _contentPanel.Controls.Add(_savedView);
            _contentPanel.Controls.Add(_settingsView);
            _contentPanel.Controls.Add(_logsView);

            // 5. Left Sidebar Navigation
            _sidebar = new SidebarNav();
            _sidebar.IsCollapsed = _configService.Settings.CollapseSidebarByDefault;
            _sidebar.TabChanged += (s, idx) => ShowTab(idx);

            ShowTab(0);
            UpdateMetrics();

            // Assemble Form
            this.Controls.Add(_contentPanel);
            this.Controls.Add(_sidebar);
            this.Controls.Add(_statusStrip);

            // Keyboard Shortcuts
            this.KeyDown += OnFormKeyDown;
        }

        private void ShowTab(int index)
        {
            _headlinesView.Visible = (index == 0);
            _feedsView.Visible = (index == 1);
            _savedView.Visible = (index == 2);
            _settingsView.Visible = (index == 3);
            _logsView.Visible = (index == 4);

            if (index == 0)
            {
                _headlinesView.ApplyAiModeLayout();
                _headlinesView.BringToFront();
            }
            else if (index == 1)
            {
                _feedsView.LoadFeeds();
                _feedsView.BringToFront();
            }
            else if (index == 2)
            {
                _savedView.LoadSavedArticles();
                _savedView.BringToFront();
            }
            else if (index == 3)
            {
                _settingsView.LoadSettings();
                _settingsView.BringToFront();
            }
            else if (index == 4)
            {
                _logsView.BringToFront();
            }
        }

        private void UpdateStatusStrip(string status, string vramStatus)
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action<string, string>(UpdateStatusStrip), status, vramStatus);
                return;
            }

            if (_lblStatus != null) _lblStatus.Text = status;
            UpdateMetrics();
        }

        private void UpdateMetrics()
        {
            if (_lblMetrics == null) return;

            int activeFeeds = _storageService.GetFeeds().Count(f => f.IsEnabled);
            string aiStatus;

            if (_configService.Settings.IsBatterySaverActive)
            {
                aiStatus = Lang.T(StringKeys.StatusBatterySaverNoAi);
            }
            else if (_configService.Settings.IsAiDisabled)
            {
                aiStatus = Lang.T(StringKeys.StatusDisabledClassic);
            }
            else
            {
                string backendType = _configService.Settings.AiBackend;
                if (_configService.Settings.IsKerkenezEngine)
                {
                    var engineStatus = SummarizationEngineInstallerService.GetStatus();
                    if (!engineStatus.IsInstalled)
                    {
                        aiStatus = Lang.T(StringKeys.StatusEngineNotInstalled);
                    }
                    else if (_llamaManager.IsRunning)
                    {
                        aiStatus = _configService.Settings.KerkenezEngineKeepInMemory
                            ? Lang.T(StringKeys.StatusEngineReady)
                            : Lang.T(StringKeys.StatusEngineOnDemand);
                    }
                    else
                    {
                        aiStatus = Lang.T(StringKeys.StatusEngineIdle);
                    }
                }
                else if (string.Equals(backendType, "LlamaCpp", StringComparison.OrdinalIgnoreCase))
                {
                    aiStatus = _llamaManager.IsRunning
                        ? (_configService.Settings.KeepModelInVram ? Lang.T(StringKeys.StatusModelLoaded) : Lang.T(StringKeys.StatusOnDemandVram))
                        : Lang.T(StringKeys.StatusVramFree);
                }
                else
                {
                    aiStatus = string.Equals(backendType, "Ollama", StringComparison.OrdinalIgnoreCase)
                        ? Lang.T(StringKeys.StatusOllamaActive)
                        : Lang.T(StringKeys.StatusCloudActive);
                }
            }

            _lblMetrics.Text = Lang.Format(StringKeys.StatusFeedsBackend, activeFeeds, aiStatus);
        }

        private void OnSystemPowerModeChanged(object? sender, Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            if (e.Mode == Microsoft.Win32.PowerModes.StatusChange)
            {
                try
                {
                    if (this.InvokeRequired)
                    {
                        this.BeginInvoke(new Action(() => OnSystemPowerModeChanged(sender, e)));
                        return;
                    }

                    if (_configService.Settings.DisableAiOnBattery)
                    {
                        if (_configService.Settings.IsBatterySaverActive)
                        {
                            _llamaManager.Stop();
                        }

                        _headlinesView.ApplyAiModeLayout();
                        UpdateMetrics();
                        _settingsView.UpdateBatteryNotice();
                    }
                }
                catch { }
            }
        }

        private static Control? GetDeepestActiveControl(Control? root)
        {
            Control? current = root;
            while (current is ContainerControl container && container.ActiveControl != null && container.ActiveControl != current)
            {
                current = container.ActiveControl;
            }
            return current;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_headlinesView != null && _headlinesView.Visible)
            {
                var focused = GetDeepestActiveControl(this.ActiveControl);
                bool isAutoRepeat = (((long)msg.LParam) & 0x40000000L) != 0;
                if (_headlinesView.TryHandleNavigationKey(keyData, focused, isAutoRepeat))
                {
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private async void OnFormKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.B)
            {
                _sidebar.ToggleCollapsed();
                e.Handled = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.R)
            {
                await _headlinesView.SyncFeedsAsync();
                e.Handled = true;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                Microsoft.Win32.SystemEvents.PowerModeChanged -= OnSystemPowerModeChanged;
            }
            catch { }

            _headlinesView.FinalizeTelemetrySession();
            _headlinesView.CancelOperations();
            _telemetryService?.FlushAndShutdown();

            if (this.WindowState == FormWindowState.Normal && this.Width >= 960 && this.Height >= 540)
            {
                _configService.Settings.WindowWidth = this.Width;
                _configService.Settings.WindowHeight = this.Height;
                _configService.SaveConfig();
            }

            base.OnFormClosing(e);
            _llamaManager.Stop();
            ConfigService.CleanTempFolder();
        }

        public void ApplyLocalization()
        {
            this.Text = Lang.T(StringKeys.AppTitle);
            _sidebar?.Invalidate();
            UpdateMetrics();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _externalDbSyncTimer?.Stop();
                _externalDbSyncTimer?.Dispose();
                _externalDbSyncTimer = null;
                _headlinesView?.FinalizeTelemetrySession();
                _headlinesView?.CancelOperations();
                _recommendationService?.Dispose();
                _telemetryService?.Dispose();
                _storageService?.Dispose();
                _llamaManager?.Dispose();
                ConfigService.CleanTempFolder();
            }
            base.Dispose(disposing);
        }
    }
}
