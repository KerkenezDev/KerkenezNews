using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace KerkenezNews.UI.Controls
{
    public class PlaceholderRichTextBox : RichTextBox
    {
        private const int WM_PAINT = 0x000F;
        private string _placeholderText = string.Empty;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string PlaceholderText
        {
            get => _placeholderText;
            set
            {
                string normalized = value ?? string.Empty;
                if (!string.Equals(_placeholderText, normalized, StringComparison.Ordinal))
                {
                    _placeholderText = normalized;
                    if (IsHandleCreated && string.IsNullOrEmpty(this.Text))
                    {
                        this.Invalidate();
                    }
                }
            }
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            if (IsHandleCreated && string.IsNullOrEmpty(this.Text))
            {
                this.Invalidate();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated && string.IsNullOrEmpty(this.Text))
            {
                this.Invalidate();
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.Msg == WM_PAINT &&
                string.IsNullOrEmpty(this.Text) &&
                !string.IsNullOrEmpty(_placeholderText) &&
                this.IsHandleCreated)
            {
                try
                {
                    using var g = Graphics.FromHwnd(this.Handle);
                    var bounds = new Rectangle(
                        2,
                        1,
                        Math.Max(1, this.ClientSize.Width - 4),
                        Math.Max(1, this.ClientSize.Height - 2));
                    TextRenderer.DrawText(
                        g,
                        _placeholderText,
                        this.Font,
                        bounds,
                        Color.FromArgb(115, 125, 135),
                        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
                }
                catch { }
            }
        }
    }
}
