using System;
using System.Drawing;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;
using KerkenezNews.Languages;
using KerkenezNews.Models;
using KerkenezNews.Services;

namespace KerkenezNews.UI
{
    public class AddFeedDialog : Form
    {
        private readonly FeedParserService _parserService;
        private readonly NewsFeed? _existingFeed;

        private TextBox _txtName = null!;
        private TextBox _txtUrl = null!;
        private ComboBox _cboCategory = null!;
        private Button _btnTest = null!;
        private Label _lblTestStatus = null!;
        private Button _btnSave = null!;
        private Button _btnCancel = null!;

        public NewsFeed ResultFeed { get; private set; } = null!;

        public AddFeedDialog(FeedParserService parserService, NewsFeed? existing = null)
        {
            _parserService = parserService;
            _existingFeed = existing;

            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            this.BackColor = Color.FromArgb(248, 249, 250);

            InitializeComponent();
        }

        private void InitializeComponent()
        {
            float scale = this.DeviceDpi / 96f;
            this.ClientSize = new Size((int)(460 * scale), (int)(320 * scale));
            this.Text = _existingFeed == null ? Lang.T(StringKeys.FeedDlgAddTitle) : Lang.T(StringKeys.FeedDlgEditTitle);

            var pnlMain = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding((int)(20 * scale))
            };

            var lblUrl = new Label
            {
                Text = Lang.T(StringKeys.FeedDlgUrl),
                Location = new Point((int)(20 * scale), (int)(16 * scale)),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };

            _txtUrl = new TextBox
            {
                Location = new Point((int)(20 * scale), (int)(38 * scale)),
                Width = (int)(420 * scale),
                Text = _existingFeed?.Url ?? "",
                Font = new Font("Segoe UI", 9.5F)
            };

            var lblName = new Label
            {
                Text = Lang.T(StringKeys.FeedDlgName),
                Location = new Point((int)(20 * scale), (int)(76 * scale)),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };

            _txtName = new TextBox
            {
                Location = new Point((int)(20 * scale), (int)(98 * scale)),
                Width = (int)(420 * scale),
                Text = _existingFeed?.Name ?? "",
                Font = new Font("Segoe UI", 9.5F)
            };

            var lblCategory = new Label
            {
                Text = Lang.T(StringKeys.FeedDlgCategory),
                Location = new Point((int)(20 * scale), (int)(136 * scale)),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };

            _cboCategory = new ComboBox
            {
                Location = new Point((int)(20 * scale), (int)(158 * scale)),
                Width = (int)(220 * scale),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9F)
            };

            foreach (FeedCategory cat in Enum.GetValues(typeof(FeedCategory)))
            {
                if (cat != FeedCategory.All)
                    _cboCategory.Items.Add(cat);
            }
            _cboCategory.SelectedItem = _existingFeed?.Category ?? FeedCategory.General;

            _btnTest = new Button
            {
                Text = Lang.T(StringKeys.FeedDlgTest),
                Location = new Point((int)(250 * scale), (int)(157 * scale)),
                Width = (int)(100 * scale),
                Height = (int)(28 * scale),
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand
            };
            _btnTest.Click += async (s, e) => await OnTestFeedClick();

            _lblTestStatus = new Label
            {
                Location = new Point((int)(20 * scale), (int)(195 * scale)),
                Width = (int)(420 * scale),
                Height = (int)(40 * scale),
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(100, 100, 100),
                Text = ""
            };

            var pnlButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = (int)(48 * scale),
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding((int)(10 * scale), (int)(6 * scale), (int)(10 * scale), (int)(6 * scale)),
                BackColor = Color.FromArgb(240, 242, 245)
            };

            _btnCancel = new Button
            {
                Text = Lang.T(StringKeys.FeedDlgCancel),
                DialogResult = DialogResult.Cancel,
                Width = (int)(80 * scale),
                Height = (int)(32 * scale),
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand,
                Margin = new Padding((int)(6 * scale), 0, 0, 0)
            };

            _btnSave = new Button
            {
                Text = Lang.T(StringKeys.FeedDlgSave),
                Width = (int)(90 * scale),
                Height = (int)(32 * scale),
                FlatStyle = FlatStyle.System,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnSave.Click += OnSaveClick;

            pnlButtons.Controls.Add(_btnCancel);
            pnlButtons.Controls.Add(_btnSave);

            pnlMain.Controls.Add(lblUrl);
            pnlMain.Controls.Add(_txtUrl);
            pnlMain.Controls.Add(lblName);
            pnlMain.Controls.Add(_txtName);
            pnlMain.Controls.Add(lblCategory);
            pnlMain.Controls.Add(_cboCategory);
            pnlMain.Controls.Add(_btnTest);
            pnlMain.Controls.Add(_lblTestStatus);

            this.Controls.Add(pnlMain);
            this.Controls.Add(pnlButtons);

            this.AcceptButton = _btnSave;
            this.CancelButton = _btnCancel;
        }

        private async Task OnTestFeedClick()
        {
            string url = _txtUrl.Text.Trim();
            if (string.IsNullOrWhiteSpace(url)) return;

            _lblTestStatus.ForeColor = Color.FromArgb(0, 102, 204);
            _lblTestStatus.Text = Lang.T(StringKeys.FeedDlgTesting);
            _btnTest.Enabled = false;

            try
            {
                var dummyFeed = new NewsFeed { Url = url, Name = "Test" };
                var (articles, _, _) = await _parserService.FetchAndParseFeedAsync(dummyFeed);

                if (articles.Count > 0)
                {
                    _lblTestStatus.ForeColor = Color.FromArgb(46, 175, 75);
                    _lblTestStatus.Text = Lang.Format(StringKeys.FeedDlgValid, articles.Count);

                    if (string.IsNullOrWhiteSpace(_txtName.Text))
                    {
                        try
                        {
                            var uri = new Uri(url);
                            _txtName.Text = uri.Host.Replace("www.", "");
                        }
                        catch { }
                    }
                }
                else
                {
                    _lblTestStatus.ForeColor = Color.FromArgb(200, 50, 50);
                    _lblTestStatus.Text = "Feed responded but no articles were found.";
                }
            }
            catch (Exception ex)
            {
                _lblTestStatus.ForeColor = Color.FromArgb(200, 50, 50);
                _lblTestStatus.Text = Lang.Format(StringKeys.FeedDlgInvalid, ex.Message);
            }
            finally
            {
                _btnTest.Enabled = true;
            }
        }

        private void OnSaveClick(object? sender, EventArgs e)
        {
            string url = _txtUrl.Text.Trim();
            string name = _txtName.Text.Trim();

            if (string.IsNullOrWhiteSpace(url))
            {
                MessageBox.Show("Please enter a valid Feed URL.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                name = url;
            }

            ResultFeed = _existingFeed ?? new NewsFeed();
            ResultFeed.Url = url;
            ResultFeed.Name = name;
            ResultFeed.Category = _cboCategory.SelectedItem is FeedCategory cat ? cat : FeedCategory.General;

            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
