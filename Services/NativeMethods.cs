using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace KerkenezNews.Services
{
    public static class NativeMethods
    {
        public const int SW_RESTORE = 9;
        public const int SW_SHOW = 5;

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsIconic(IntPtr hWnd);

        public static void FocusMainWindow(Process process)
        {
            if (process == null || process.MainWindowHandle == IntPtr.Zero) return;

            IntPtr handle = process.MainWindowHandle;
            if (IsIconic(handle))
            {
                ShowWindowAsync(handle, SW_RESTORE);
            }
            else
            {
                ShowWindowAsync(handle, SW_SHOW);
            }
            SetForegroundWindow(handle);
        }
    }
}
