using System;
using System.Drawing;
using System.Windows.Forms;
using KerkenezNews.Languages;

namespace KerkenezNews.UI.Tabs
{
    public class LogsView : UserControl
    {
        private RichTextBox _rtbLogs = null!;
        private Button _btnClear = null!;
        private Button _btnCopy = null!;
        private Label _lblHeader = null!;

        public LogsView()
        {
            InitializeComponent();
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
                Text = "📋 " + Lang.T(StringKeys.LogsTitle),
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

            _btnCopy = new Button
            {
                Text = "📋 " + Lang.T(StringKeys.LogsCopy),
                AutoSize = true,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9F)
            };
            _btnCopy.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(_rtbLogs.Text))
                {
                    Clipboard.SetText(_rtbLogs.Text);
                    MessageBox.Show("Logs copied to clipboard!", "Logs", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            _btnClear = new Button
            {
                Text = "🗑 " + Lang.T(StringKeys.LogsClear),
                AutoSize = true,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9F),
                Margin = new Padding(0, 0, (int)(6 * scale), 0)
            };
            _btnClear.Click += (s, e) => _rtbLogs.Clear();

            actionsFlow.Controls.Add(_btnCopy);
            actionsFlow.Controls.Add(_btnClear);

            topBar.Controls.Add(actionsFlow);
            topBar.Controls.Add(_lblHeader);

            var pnlContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding((int)(14 * scale))
            };

            _rtbLogs = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(24, 26, 30),
                ForeColor = Color.FromArgb(220, 225, 230),
                BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 9.5F, FontStyle.Regular),
                ScrollBars = RichTextBoxScrollBars.Vertical
            };

            pnlContainer.Controls.Add(_rtbLogs);

            this.Controls.Add(pnlContainer);
            this.Controls.Add(topBar);
        }

        public void ApplyLocalization()
        {
            _lblHeader.Text = "📋 " + Lang.T(StringKeys.LogsTitle);
            _btnClear.Text = "🗑 " + Lang.T(StringKeys.LogsClear);
            _btnCopy.Text = "📋 " + Lang.T(StringKeys.LogsCopy);
        }

        public void AppendLog(string message)
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action<string>(AppendLog), message);
                return;
            }

            if (_rtbLogs.IsDisposed) return;

            // Semantic Color Classification:
            // Success / Completion / Verification -> Vibrant Green
            // Failure / Error / Exception / Timeout -> Punchy Red
            // Warnings / Battery -> Warm Gold / Amber
            // AI inference / Models -> Sky Blue / Cyan
            // Sync / Feeds / Normal Operations -> Clean Crisp White
            Color textColor;
            string upper = message.ToUpperInvariant();

            if (upper.Contains("SUCCESS") || upper.Contains("COMPLETE") || upper.Contains("VERIFIED") || upper.Contains("ESTABLISHED") || upper.Contains("SAVED SUCCESSFULLY"))
            {
                textColor = Color.FromArgb(87, 216, 116); // Bright Green
            }
            else if (upper.Contains("FAIL") || upper.Contains("ERROR") || upper.Contains("EXCEPTION") || upper.Contains("REFUSED") || upper.Contains("CRASH") || upper.Contains("NOT REACHABLE"))
            {
                textColor = Color.FromArgb(255, 107, 107); // Vibrant Red
            }
            else if (upper.Contains("WARN") || upper.Contains("TIMEOUT") || upper.Contains("BATTERY"))
            {
                textColor = Color.FromArgb(245, 190, 80); // Warm Gold / Amber
            }
            else if (upper.Contains("[AI]") || upper.Contains("LLAMA") || upper.Contains("OLLAMA") || upper.Contains("PROMPT"))
            {
                textColor = Color.FromArgb(100, 181, 246); // Cool Sky Blue
            }
            else
            {
                textColor = Color.FromArgb(235, 240, 245); // Crisp White
            }

            string timestamp = DateTime.Now.ToString("HH:mm:ss");

            _rtbLogs.SelectionStart = _rtbLogs.TextLength;
            _rtbLogs.SelectionLength = 0;

            // Timestamp in muted slate blue
            _rtbLogs.SelectionColor = Color.FromArgb(110, 125, 145);
            _rtbLogs.AppendText($"[{timestamp}] ");

            // Message in semantic color
            _rtbLogs.SelectionColor = textColor;
            _rtbLogs.AppendText(message + "\r\n");

            _rtbLogs.SelectionStart = _rtbLogs.TextLength;
            _rtbLogs.ScrollToCaret();
        }
    }
}
