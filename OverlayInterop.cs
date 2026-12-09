using System;
using System.Runtime.InteropServices;

namespace Stormvote
{
    /// <summary>
    /// Win32 window styles for a layered, non-activating overlay.
    /// Only touches the overlay's own window; it never touches any other process.
    /// </summary>
    internal static class OverlayInterop
    {
        internal const int WM_MOUSEACTIVATE = 0x0021;
        internal const int MA_NOACTIVATE = 3;

        internal const int WM_NCHITTEST = 0x0084;

        /// <summary>The window ignores the point, so the message reaches the window below it.</summary>
        internal const int HTTRANSPARENT = -1;

        /// <summary>The window takes the point as a normal client-area hit.</summary>
        internal const int HTCLIENT = 1;

        private const int GWL_EXSTYLE = -20;

        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        private static readonly IntPtr HWND_TOPMOST = new(-1);

        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;

        // These 2 imports are for 32-bit builds.

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
        private static extern int GetWindowLongW(nint hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
        private static extern int SetWindowLongW(nint hWnd, int nIndex, int dwNewLong);

        // These 2 imports are for 64-bit builds.

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
        private static extern nint GetWindowLongPtrW(nint hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        private static extern nint SetWindowLongPtrW(nint hWnd, int nIndex, nint dwNewLong);

        // These 2 functions are selected based on if build is 32 or 64-bit.

        private static nint GetWindowLongPtr(nint hWnd, int nIndex)
            => nint.Size == 8 ? GetWindowLongPtrW(hWnd, nIndex) : GetWindowLongW(hWnd, nIndex);

        private static nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong)
            => nint.Size == 8 ? SetWindowLongPtrW(hWnd, nIndex, dwNewLong) : SetWindowLongW(hWnd, nIndex, (int)dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(
            IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        internal static void MakeOverlayWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            long exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            exStyle |= WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW; // These styles are added to the window.
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(exStyle));

            SetWindowPos(
                hwnd,
                HWND_TOPMOST,
                0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }
    }
}
