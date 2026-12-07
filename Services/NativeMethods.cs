using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace KerkenezNews.Services
{
    public static class NativeMethods
    {
        public const int SW_RESTORE = 9;
        public const int SW_SHOW = 5;

        public const int SB_VERT = 1;
        public const uint SIF_RANGE = 0x0001;
        public const uint SIF_PAGE = 0x0002;
        public const uint SIF_POS = 0x0004;
        public const uint SIF_TRACKPOS = 0x0010;
        public const uint SIF_ALL = SIF_RANGE | SIF_PAGE | SIF_POS | SIF_TRACKPOS;
        public const int LVM_GETHEADER = 0x101F;

        [StructLayout(LayoutKind.Sequential)]
        public struct SCROLLINFO
        {
            public uint cbSize;
            public uint fMask;
            public int nMin;
            public int nMax;
            public uint nPage;
            public int nPos;
            public int nTrackPos;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetScrollInfo(IntPtr hwnd, int fnBar, ref SCROLLINFO lpsi);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        public static TimeSpan GetSystemIdleTime()
        {
            try
            {
                var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
                if (!GetLastInputInfo(ref info))
                {
                    return TimeSpan.Zero;
                }

                uint currentTick = unchecked((uint)Environment.TickCount);
                uint idleMs = unchecked(currentTick - info.dwTime);
                return TimeSpan.FromMilliseconds(idleMs);
            }
            catch
            {
                return TimeSpan.Zero;
            }
        }

        public static bool TryGetVerticalScrollState(IntPtr hwnd, out bool isScrollable, out double scrollDepth)
        {
            isScrollable = false;
            scrollDepth = 0.0;
            if (hwnd == IntPtr.Zero) return false;

            try
            {
                var si = new SCROLLINFO
                {
                    cbSize = (uint)Marshal.SizeOf<SCROLLINFO>(),
                    fMask = SIF_ALL
                };

                if (!GetScrollInfo(hwnd, SB_VERT, ref si))
                {
                    return false;
                }

                long totalRange = (long)si.nMax - si.nMin + 1;
                if (si.nMax <= si.nMin || si.nPage == 0 || si.nPage >= totalRange)
                {
                    isScrollable = false;
                    scrollDepth = 0.0;
                    return true;
                }

                isScrollable = true;
                long scrollableSpan = totalRange - si.nPage;
                if (scrollableSpan <= 0)
                {
                    scrollDepth = 1.0;
                    return true;
                }

                int effectivePos = Math.Max(si.nPos, si.nTrackPos);
                scrollDepth = Math.Clamp((effectivePos - si.nMin) / (double)scrollableSpan, 0.0, 1.0);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static int GetListViewHeaderHeight(IntPtr listViewHandle, int fallbackHeight = 24)
        {
            if (listViewHandle == IntPtr.Zero) return fallbackHeight;
            try
            {
                IntPtr headerHwnd = SendMessage(listViewHandle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
                if (headerHwnd != IntPtr.Zero && GetWindowRect(headerHwnd, out var rect))
                {
                    int h = rect.Bottom - rect.Top;
                    if (h > 0) return h;
                }
            }
            catch { }
            return fallbackHeight;
        }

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
