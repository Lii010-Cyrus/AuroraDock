using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace AuroraDock
{
    internal static class Windows
    {
        internal const int ExToolWindow = 0x80;
        internal const int ExAppWindow = 0x40000;
        internal const int ExLayered = 0x80000;
        internal const int ExNoActivate = 0x08000000;
        internal const int DesktopAnimation = 0x1042;
        internal const int WmClose = 0x0010;
        internal const uint EventForeground = 0x0003;
        internal const uint EventMinimizeStart = 0x0016;
        internal const uint EventMinimizeEnd = 0x0017;
        internal const uint EventDestroy = 0x8001;
        internal const uint EventShow = 0x8002;
        internal const uint EventHide = 0x8003;
        internal const uint EventLocation = 0x800B;
        internal const uint EventName = 0x800C;
        internal const uint EventCloaked = 0x8017;
        internal const uint EventUncloaked = 0x8018;

        [StructLayout(LayoutKind.Sequential)]
        internal struct PointI
        {
            internal int X, Y;
            internal PointI(int x, int y) { X = x; Y = y; }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SizeI
        {
            internal int W, H;
            internal SizeI(int width, int height) { W = width; H = height; }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Rect
        {
            internal int Left, Top, Right, Bottom;
            internal Rectangle Area { get { return Rectangle.FromLTRB(Left, Top, Right, Bottom); } }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct BitmapHeader
        {
            internal uint Size;
            internal int Width, Height;
            internal ushort Planes, Depth;
            internal uint Compression, ImageSize;
            internal int XPixelsPerMeter, YPixelsPerMeter;
            internal uint ColorsUsed, ColorsImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct NativeBitmap
        {
            internal int Type, Width, Height, Stride;
            internal ushort Planes, Depth;
            internal IntPtr Bits;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        internal struct Blend
        {
            internal byte Operation, Flags, Opacity, AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct ShellFileInfo
        {
            internal IntPtr Icon;
            internal int IconIndex;
            internal uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] internal string TypeName;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct PropertyKey
        {
            internal Guid Format;
            internal uint Id;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        internal struct Variant
        {
            [FieldOffset(0)] internal ushort Type;
            [FieldOffset(8)] internal IntPtr Pointer;
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface PropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out PropertyKey key);
            void GetValue(ref PropertyKey key, out Variant value);
            void SetValue(ref PropertyKey key, ref Variant value);
            void Commit();
        }

        [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface ShellImageFactory
        {
            [PreserveSig] int GetImage(SizeI size, uint flags, out IntPtr bitmap);
        }

        internal delegate bool EnumProc(IntPtr hwnd, IntPtr data);
        internal delegate void EventProc(IntPtr hook, uint kind, IntPtr hwnd, int objectId, int child, uint thread, uint time);

        [DllImport("user32")] internal static extern bool EnumWindows(EnumProc callback, IntPtr data);
        [DllImport("user32")] internal static extern bool EnumChildWindows(IntPtr parent, EnumProc callback, IntPtr data);
        [DllImport("user32")] internal static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32")] internal static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32")] internal static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32")] internal static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32")] internal static extern IntPtr GetWindow(IntPtr hwnd, uint command);
        [DllImport("user32")] internal static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32")] internal static extern IntPtr GetShellWindow();
        [DllImport("user32")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32")] internal static extern bool ShowWindowAsync(IntPtr hwnd, int mode);
        [DllImport("user32")] internal static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
        [DllImport("user32")] private static extern bool GetClientRect(IntPtr hwnd, out Rect rect);
        [DllImport("user32")] private static extern bool ClientToScreen(IntPtr hwnd, ref PointI point);
        [DllImport("user32", EntryPoint = "GetWindowLongW")] internal static extern int GetStyle(IntPtr hwnd, int index);
        [DllImport("user32", EntryPoint = "GetClassLongPtrW")] internal static extern IntPtr GetClassValue(IntPtr hwnd, int index);
        [DllImport("user32", CharSet = CharSet.Unicode)] internal static extern int GetWindowText(IntPtr hwnd, StringBuilder buffer, int size);
        [DllImport("user32", CharSet = CharSet.Unicode)] internal static extern int GetClassName(IntPtr hwnd, StringBuilder buffer, int size);
        [DllImport("user32", CharSet = CharSet.Unicode)] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32")] internal static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr dll, EventProc callback, uint pid, uint tid, uint flags);
        [DllImport("user32")] internal static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32", SetLastError = true)] internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint vk);
        [DllImport("user32")] internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32", CharSet = CharSet.Unicode)] internal static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32", CharSet = CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string name);
        [DllImport("user32", CharSet = CharSet.Unicode)] internal static extern IntPtr SendMessageTimeout(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32")] internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32", CharSet = CharSet.Unicode)] internal static extern bool SystemParametersInfo(uint action, uint parameter, out int value, uint update);
        [DllImport("user32")] internal static extern IntPtr MonitorFromPoint(PointI point, uint options);
        [DllImport("user32")] internal static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint options);
        [DllImport("shcore")] internal static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
        [DllImport("user32")] internal static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

        [DllImport("dwmapi", EntryPoint = "DwmGetWindowAttribute")] static extern int DwmInt(IntPtr hwnd, int attribute, out int value, int bytes);
        [DllImport("dwmapi", EntryPoint = "DwmGetWindowAttribute")] static extern int DwmRect(IntPtr hwnd, int attribute, out Rect rect, int bytes);
        [DllImport("kernel32")] internal static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32")] internal static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] internal static extern bool QueryFullProcessImageName(IntPtr handle, uint flags, StringBuilder path, ref int length);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] internal static extern int GetApplicationUserModelId(IntPtr handle, ref uint length, StringBuilder name);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] internal static extern int GetPackageFullName(IntPtr handle, ref uint length, StringBuilder fullName);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] internal static extern int GetPackagePathByFullName(string fullName, ref uint length, StringBuilder path);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] internal static extern int GetPackagesByPackageFamily(string family,
            ref uint count, IntPtr fullNames, ref uint characters, IntPtr buffer);

        [DllImport("user32", SetLastError = true)] internal static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dest, ref PointI origin, ref SizeI size,
            IntPtr source, ref PointI offset, uint colorKey, ref Blend blend, uint flags);
        [DllImport("gdi32")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32")] internal static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader info, uint colors, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32")] internal static extern IntPtr SelectObject(IntPtr dc, IntPtr handle);
        [DllImport("gdi32")] internal static extern bool DeleteObject(IntPtr handle);
        [DllImport("gdi32", EntryPoint = "GetObjectW")] internal static extern int GetBitmapObject(IntPtr handle, int size, out NativeBitmap bitmap);
        [DllImport("gdi32")] internal static extern int GetDIBits(IntPtr dc, IntPtr handle, uint start, uint lines,
            [Out] int[] pixels, ref BitmapHeader header, uint colors);
        [DllImport("user32")] internal static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32")] internal static extern uint GetGuiResources(IntPtr process, uint flags);
        [DllImport("shell32", CharSet = CharSet.Unicode)] internal static extern IntPtr SHGetFileInfo(string path, uint attributes, out ShellFileInfo info, uint size, uint flags);
        [DllImport("shell32", CharSet = CharSet.Unicode)] internal static extern int SHCreateItemFromParsingName(string name, IntPtr context, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out ShellImageFactory factory);
        [DllImport("shell32")] internal static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out PropertyStore store);
        [DllImport("shell32")] private static extern int SHQueryUserNotificationState(out int state);
        [DllImport("ole32")] internal static extern int PropVariantClear(ref Variant value);

        internal static uint ProcessId(IntPtr hwnd)
        {
            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            return pid;
        }

        internal static string ClassName(IntPtr hwnd)
        {
            var result = new StringBuilder(256);
            GetClassName(hwnd, result, result.Capacity);
            return result.ToString();
        }

        internal static string ReadAppId(PropertyStore store)
        {
            try
            {
                var key = new PropertyKey { Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 };
                Variant value;
                store.GetValue(ref key, out value);
                try { return value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : null; }
                finally { PropVariantClear(ref value); }
            }
            catch (COMException) { return null; }
        }

        internal static bool IsCloaked(IntPtr hwnd)
        {
            int value;
            return DwmInt(hwnd, 14, out value, sizeof(int)) == 0 && value != 0;
        }

        internal static Rectangle VisibleBounds(IntPtr hwnd)
        {
            Rect rect;
            return DwmRect(hwnd, 9, out rect, 16) == 0 || GetWindowRect(hwnd, out rect) ? rect.Area : Rectangle.Empty;
        }

        internal static float MonitorScale(Rectangle screen)
        {
            uint horizontal, vertical;
            IntPtr monitor = MonitorFromPoint(new PointI(screen.Left + screen.Width / 2, screen.Top + screen.Height / 2), 2);
            return GetDpiForMonitor(monitor, 0, out horizontal, out vertical) == 0 && horizontal > 0 ? horizontal / 96f : 1f;
        }

        internal static bool AnimationsEnabled()
        {
            int value;
            return !SystemParametersInfo(DesktopAnimation, 0, out value, 0) || value != 0;
        }

        internal static bool IsLargeWindow(IntPtr hwnd, Rectangle screen)
        {
            if (hwnd == IntPtr.Zero || hwnd == GetShellWindow() || !IsWindowVisible(hwnd) || IsIconic(hwnd) || IsCloaked(hwnd))
                return false;
            IntPtr monitor = MonitorFromPoint(new PointI(screen.Left + screen.Width / 2, screen.Top + screen.Height / 2), 2);
            if (MonitorFromWindow(hwnd, 2) != monitor) return false;
            if (IsZoomed(hwnd)) return true;
            return CoversDisplay(VisibleBounds(hwnd), screen);
        }

        internal static bool IsFullscreenWindow(IntPtr current, Rectangle screen, uint ownPid)
        {
            const uint RootWindow = 2;
            const uint NearestMonitor = 2;
            const int RunningD3DFullscreen = 3;
            const int Caption = 0x00C00000;
            IntPtr hwnd = GetAncestor(current, RootWindow);
            if (screen.IsEmpty || hwnd == IntPtr.Zero || hwnd == GetShellWindow() || ProcessId(hwnd) == ownPid ||
                !IsWindowVisible(hwnd) || IsIconic(hwnd) || IsCloaked(hwnd)) return false;

            switch (ClassName(hwnd))
            {
                case "Progman":
                case "WorkerW":
                case "Shell_TrayWnd":
                case "Shell_SecondaryTrayWnd":
                case "ForegroundStaging":
                case "MultitaskingViewFrame":
                    return false;
            }

            IntPtr monitor = MonitorFromPoint(new PointI(screen.Left + screen.Width / 2, screen.Top + screen.Height / 2), NearestMonitor);
            int state;
            if (MonitorFromWindow(hwnd, NearestMonitor) == monitor &&
                SHQueryUserNotificationState(out state) == 0 && state == RunningD3DFullscreen) return true;

            if (IsZoomed(hwnd) && (GetStyle(hwnd, -16) & Caption) == Caption) return false;
            if (!CoversDisplay(VisibleBounds(hwnd), screen)) return false;

            Rect client;
            if (!GetClientRect(hwnd, out client)) return false;
            var start = new PointI(client.Left, client.Top);
            var end = new PointI(client.Right, client.Bottom);
            return ClientToScreen(hwnd, ref start) && ClientToScreen(hwnd, ref end) &&
                CoversDisplay(Rectangle.FromLTRB(start.X, start.Y, end.X, end.Y), screen);
        }

        private static bool CoversDisplay(Rectangle window, Rectangle screen)
        {
            const int edgeTolerance = 4;
            return window.Width > 0 && window.Height > 0 && window.Left <= screen.Left + edgeTolerance &&
                window.Top <= screen.Top + edgeTolerance && window.Right >= screen.Right - edgeTolerance &&
                window.Bottom >= screen.Bottom - edgeTolerance;
        }

        internal static void OpenStart()
        {
            const byte Control = 0x11;
            const byte Escape = 0x1B;
            keybd_event(Control, 0, 0, UIntPtr.Zero);
            keybd_event(Escape, 0, 0, UIntPtr.Zero);
            keybd_event(Escape, 0, 2, UIntPtr.Zero);
            keybd_event(Control, 0, 2, UIntPtr.Zero);
        }

        internal static void ShellShortcut(Keys key)
        {
            const byte Logo = 0x5B;
            keybd_event(Logo, 0, 0, UIntPtr.Zero);
            keybd_event((byte)key, 0, 0, UIntPtr.Zero);
            keybd_event((byte)key, 0, 2, UIntPtr.Zero);
            keybd_event(Logo, 0, 2, UIntPtr.Zero);
        }
    }

    // Owns the premultiplied buffer shared by GDI+ and the layered window.
    internal sealed class LayerSurface : IDisposable
    {
        private readonly IntPtr dc, dib, previous;
        private readonly Windows.SizeI size;
        internal readonly Bitmap Bitmap;
        internal readonly Graphics Graphics;

        internal LayerSurface(Size dimensions)
        {
            size = new Windows.SizeI(dimensions.Width, dimensions.Height);
            dc = Windows.CreateCompatibleDC(IntPtr.Zero);
            var info = new Windows.BitmapHeader { Size = 40, Width = size.W, Height = -size.H, Planes = 1, Depth = 32 };
            IntPtr pixels;
            dib = Windows.CreateDIBSection(dc, ref info, 0, out pixels, IntPtr.Zero, 0);
            if (dc == IntPtr.Zero || dib == IntPtr.Zero || pixels == IntPtr.Zero)
            {
                if (dib != IntPtr.Zero) Windows.DeleteObject(dib);
                if (dc != IntPtr.Zero) Windows.DeleteDC(dc);
                throw new InvalidOperationException(Ui.Text(UiMessage.RenderBufferFailed));
            }
            previous = Windows.SelectObject(dc, dib);
            try
            {
                Bitmap = new Bitmap(size.W, size.H, size.W * 4, PixelFormat.Format32bppPArgb, pixels);
                Graphics = Graphics.FromImage(Bitmap);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void Present(IntPtr hwnd, Point location)
        {
            Graphics.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
            var origin = new Windows.PointI(location.X, location.Y);
            var offset = new Windows.PointI();
            var dimensions = size;
            var blend = new Windows.Blend { Opacity = 255, AlphaFormat = 1 };
            if (!Windows.UpdateLayeredWindow(hwnd, IntPtr.Zero, ref origin, ref dimensions, dc, ref offset, 0, ref blend, 2))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        public void Dispose()
        {
            if (Graphics != null) Graphics.Dispose();
            if (Bitmap != null) Bitmap.Dispose();
            Windows.SelectObject(dc, previous);
            Windows.DeleteObject(dib);
            Windows.DeleteDC(dc);
        }
    }
}
