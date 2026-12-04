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

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(
            IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        /// <summary>
        /// Prepares the overlay window. Mouse input is not passed through at the
        /// window level (WM_NCHITTEST decides per point), so the overlay's own
        /// controls can still be clicked while the rest stays click-through.
        /// </summary>
        internal static void MakeOverlayWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            long exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            exStyle |= WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(exStyle));

            // Apply the new styles and keep the window topmost without activating it.
            // The window does not need a special place in the z-order: it is a
            // narrow strip, so sitting at the top of the topmost band leaves the
            // taskbar visible (anchoring it below the taskbar broke whenever
            // Explorer recreated Shell_TrayWnd and FindWindow returned zero).
            SetWindowPos(
                hwnd,
                HWND_TOPMOST,
                0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }
    }
}
