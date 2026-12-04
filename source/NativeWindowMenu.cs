using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace AuroraDock
{
    internal static class NativeWindowMenu
    {
        private const int InitMenuPopup = 0x0117;
        private const int SystemCommand = 0x0112;
        private const int Restore = 0xF120;
        private const int Maximize = 0xF030;
        private const int Move = 0xF010;
        private const int Size = 0xF000;

        [DllImport("user32")] private static extern IntPtr GetSystemMenu(IntPtr hwnd, bool revert);
        [DllImport("user32")] private static extern int GetMenuItemCount(IntPtr menu);
        [DllImport("user32", SetLastError = true)] private static extern uint TrackPopupMenuEx(IntPtr menu, uint flags,
            int x, int y, IntPtr owner, IntPtr parameters);

        internal static bool Show(WindowTask window, IntPtr owner, Point anchor)
        {
            IntPtr hwnd = window.Handle;
            if (!Windows.IsWindow(hwnd) || Windows.ProcessId(hwnd) != window.Pid) return false;
            IntPtr menu = GetSystemMenu(hwnd, false);
            if (menu == IntPtr.Zero || GetMenuItemCount(menu) <= 0) return false;

            IntPtr ignored;
            Windows.SendMessageTimeout(hwnd, InitMenuPopup, menu, new IntPtr(0x10000), 3, 90, out ignored);
            IntPtr previous = Windows.GetForegroundWindow();
            Windows.SetForegroundWindow(owner);
            const uint BottomAlign = 0x20, RightButton = 0x02, ReturnCommand = 0x100, NoNotify = 0x80;
            uint selected = TrackPopupMenuEx(menu, BottomAlign | RightButton | ReturnCommand | NoNotify,
                anchor.X, anchor.Y, owner, IntPtr.Zero);
            Windows.PostMessage(owner, 0, IntPtr.Zero, IntPtr.Zero);

            if (selected != 0 && Windows.IsWindow(hwnd) && Windows.ProcessId(hwnd) == window.Pid)
            {
                uint kind = selected & 0xFFF0;
                if (kind == Restore || kind == Maximize || kind == Move || kind == Size) Windows.SetForegroundWindow(hwnd);
                Windows.PostMessage(hwnd, SystemCommand, new IntPtr((long)selected), new IntPtr(-1));
            }
            if (previous != IntPtr.Zero && Windows.GetForegroundWindow() == owner && Windows.IsWindow(previous))
                Windows.SetForegroundWindow(previous);
            return true;
        }
    }
}
