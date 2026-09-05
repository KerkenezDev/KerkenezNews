using System;
using System.Windows.Forms;

namespace KerkenezNews.UI.Controls
{
    public class SafeListView : ListView
    {
        public SafeListView()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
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
