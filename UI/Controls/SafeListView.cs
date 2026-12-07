using System;
using System.Reflection;
using System.Windows.Forms;
using KerkenezNews.Services;

namespace KerkenezNews.UI.Controls
{
    public class SafeListView : ListView
    {
        public SafeListView()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            SuppressKeyboardToolTip();
        }

        private void SuppressKeyboardToolTip()
        {
            try
            {
                if (typeof(ListView).GetProperty("KeyboardToolTip", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(this) is ToolTip kbToolTip)
                {
                    kbToolTip.Active = false;
                    kbToolTip.Popup += static (s, e) => e.Cancel = true;
                }
            }
            catch { }
        }

        public void DismissActiveItemToolTip()
        {
            if (!IsHandleCreated) return;

            try
            {
                IntPtr tooltipHwnd = NativeMethods.SendMessage(this.Handle, NativeMethods.LVM_GETTOOLTIPS, IntPtr.Zero, IntPtr.Zero);
                if (tooltipHwnd != IntPtr.Zero)
                {
                    NativeMethods.SendMessage(tooltipHwnd, NativeMethods.TTM_POP, IntPtr.Zero, IntPtr.Zero);
                }
            }
            catch { }
        }

        protected override void WndProc(ref Message m)
        {
            try
            {
                base.WndProc(ref m);
            }
            catch (ArgumentNullException ex) when (ex.ParamName == "item")
            {
                // Suppress .NET 9/10 bug in ListView.WmReflectNotify where ItemCheckedEventArgs is constructed with null item
            }
        }
    }
}
