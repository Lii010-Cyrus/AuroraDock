using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace AuroraDock
{
    internal sealed class WindowTask
    {
        internal IntPtr Handle;
        internal uint Pid;
        internal AppIdentity App;
        internal string Title;
        internal bool Minimized;
    }

    internal sealed class AppIdentity
    {
        internal string Key, Name, Path, AppId, PackageFullName;

        internal Pin AsPin()
        {
            if (!String.IsNullOrEmpty(AppId))
            {
                return new Pin
                {
                    Key = Key, Name = Name, Command = IconAssets.AppsFolder + AppId,
                    Target = Path, PackageFullName = PackageFullName
                };
            }
            if (String.IsNullOrEmpty(Path)) return null;
            return new Pin { Key = Key, Name = Name, Command = Path, Target = Path };
        }
    }

    internal sealed class WindowCatalog : IDisposable
    {
        private readonly Dictionary<IntPtr, WindowTask> known = new Dictionary<IntPtr, WindowTask>();
        private readonly StringBuilder titleBuffer = new StringBuilder(512);
        private readonly uint ownPid;
        private readonly List<IntPtr> hooks = new List<IntPtr>();
        private readonly Windows.EventProc relay;
        private readonly Action changed;

        internal WindowCatalog(Action onChanged, uint pid)
        {
            ownPid = pid;
            changed = onChanged;
            relay = WindowEvent;
        }

        internal static string PathKey(string path) { return "file:" + path; }
        internal bool Watching { get { return hooks.Count == 6; } }

        internal void InvalidateAppNames() { known.Clear(); }

        internal void Watch()
        {
            Hook(Windows.EventForeground, Windows.EventForeground);
            Hook(Windows.EventMinimizeStart, Windows.EventMinimizeEnd);
            Hook(Windows.EventDestroy, Windows.EventHide);
            Hook(Windows.EventName, Windows.EventName);
            Hook(Windows.EventLocation, Windows.EventLocation);
            Hook(Windows.EventCloaked, Windows.EventUncloaked);
        }

        private void Hook(uint from, uint to)
        {
            IntPtr hook = Windows.SetWinEventHook(from, to, IntPtr.Zero, relay, 0, 0, 2);
            if (hook != IntPtr.Zero) hooks.Add(hook);
        }

        private void WindowEvent(IntPtr hook, uint kind, IntPtr hwnd, int objectId, int childId, uint thread, uint time)
        {
            if (hwnd == IntPtr.Zero || objectId != 0 || childId != 0) return;
            if (kind == Windows.EventForeground || kind == Windows.EventMinimizeStart || kind == Windows.EventMinimizeEnd)
            {
                changed();
                return;
            }
            if (kind == Windows.EventDestroy || kind == Windows.EventHide)
            {
                if (known.ContainsKey(hwnd)) changed();
                return;
            }
            if (kind == Windows.EventLocation)
            {
                IntPtr foreground = Windows.GetForegroundWindow();
                if (hwnd == foreground || hwnd == Windows.GetAncestor(foreground, 3)) changed();
                return;
            }
            if (Windows.GetAncestor(hwnd, 2) == hwnd && Candidate(hwnd)) changed();
        }

        private static bool Candidate(IntPtr hwnd)
        {
            if (!Windows.IsWindowVisible(hwnd)) return false;
            int extended = Windows.GetStyle(hwnd, -20);
            if ((extended & Windows.ExAppWindow) != 0) return true;
            return (extended & (Windows.ExToolWindow | Windows.ExNoActivate)) == 0 &&
                Windows.GetWindow(hwnd, 4) == IntPtr.Zero;
        }

        private static bool IsShellSurface(string type)
        {
            return type == "Shell_TrayWnd" || type == "Shell_SecondaryTrayWnd" ||
                type == "Progman" || type == "WorkerW" || type == "ForegroundStaging";
        }

        internal List<WindowTask> Read()
        {
            var result = new List<WindowTask>();
            var found = new HashSet<IntPtr>();
            Windows.EnumWindows(delegate(IntPtr hwnd, IntPtr unused)
            {
                if (!Candidate(hwnd) || Windows.IsCloaked(hwnd)) return true;
                uint pid = Windows.ProcessId(hwnd);
                if (pid == 0 || pid == ownPid) return true;
                titleBuffer.Clear();
                if (Windows.GetWindowText(hwnd, titleBuffer, titleBuffer.Capacity) == 0) return true;

                WindowTask task;
                if (!known.TryGetValue(hwnd, out task) || task.Pid != pid)
                {
                    string type = Windows.ClassName(hwnd);
                    if (IsShellSurface(type)) return true;
                    var app = ReadIdentity(hwnd, pid, type, titleBuffer.ToString());
                    task = new WindowTask { Handle = hwnd, Pid = pid, App = app };
                    known[hwnd] = task;
                }

                task.Title = titleBuffer.ToString();
                task.Minimized = Windows.IsIconic(hwnd);
                found.Add(hwnd);
                result.Add(task);
                return true;
            }, IntPtr.Zero);

            if (known.Count != found.Count)
            {
                foreach (IntPtr hwnd in known.Keys.Where(h => !found.Contains(h)).ToArray()) known.Remove(hwnd);
            }
            return result;
        }

        private static AppIdentity ReadIdentity(IntPtr hwnd, uint pid, string type, string title)
        {
            uint appPid = pid;
            if (type == "ApplicationFrameWindow")
            {
                Windows.EnumChildWindows(hwnd, delegate(IntPtr child, IntPtr unused)
                {
                    uint childPid = Windows.ProcessId(child);
                    if (childPid == 0 || childPid == pid || Windows.ClassName(child) != "Windows.UI.Core.CoreWindow") return true;
                    appPid = childPid;
                    return false;
                }, IntPtr.Zero);
            }

            string path = null;
            string appId = null;
            string package = null;
            IntPtr process = Windows.OpenProcess(0x1000, false, appPid);
            if (process != IntPtr.Zero)
            {
                try
                {
                    var buffer = new StringBuilder(1024);
                    int length = buffer.Capacity;
                    if (Windows.QueryFullProcessImageName(process, 0, buffer, ref length)) path = buffer.ToString();
                    uint appLength = 0;
                    if (Windows.GetApplicationUserModelId(process, ref appLength, null) == 122 && appLength > 0 && appLength < 512)
                    {
                        buffer.Clear();
                        if (Windows.GetApplicationUserModelId(process, ref appLength, buffer) == 0) appId = buffer.ToString();
                    }
                    if (!String.IsNullOrWhiteSpace(appId)) package = IconAssets.PackageForProcess(process);
                }
                finally { Windows.CloseHandle(process); }
            }
            if (String.IsNullOrEmpty(appId) && (type == "ApplicationFrameWindow" ||
                (path != null && path.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0)))
                appId = AppIdFromWindow(hwnd);

            string name = null;
            if (path != null)
            {
                if (String.Equals(System.IO.Path.GetFileName(path), "explorer.exe", StringComparison.OrdinalIgnoreCase))
                    name = Ui.Text(UiMessage.FileExplorer);
                else
                {
                    try { name = FileVersionInfo.GetVersionInfo(path).FileDescription; }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    if (String.IsNullOrWhiteSpace(name)) name = System.IO.Path.GetFileNameWithoutExtension(path);
                }
            }
            if (String.IsNullOrWhiteSpace(name) || type == "ApplicationFrameWindow" && appPid == pid) name = title;

            string key = !String.IsNullOrEmpty(appId) ? "app:" + appId :
                path != null && !(type == "ApplicationFrameWindow" && appPid == pid) ? PathKey(path) :
                "process:" + appPid + ":" + (type == "ApplicationFrameWindow" ? hwnd.ToString() : "");
            return new AppIdentity { Key = key, Name = name, Path = path, AppId = appId, PackageFullName = package };
        }

        private static string AppIdFromWindow(IntPtr hwnd)
        {
            Windows.PropertyStore store;
            Guid iid = typeof(Windows.PropertyStore).GUID;
            if (Windows.SHGetPropertyStoreForWindow(hwnd, ref iid, out store) != 0 || store == null) return null;
            try { return Windows.ReadAppId(store); }
            finally { Marshal.FinalReleaseComObject(store); }
        }

        public void Dispose()
        {
            foreach (IntPtr hook in hooks) Windows.UnhookWinEvent(hook);
            hooks.Clear();
            GC.KeepAlive(relay);
        }
    }

    internal sealed class Icons : IDisposable
    {
        [DllImport("shell32", CharSet = CharSet.Unicode)]
        private static extern int SHDefExtractIcon(string path, int index, uint flags, out IntPtr large, IntPtr small, uint size);

        private readonly Dictionary<string, Bitmap> saved = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private readonly Bitmap start = MakeStart();
        private readonly Bitmap taskView = MakeTaskViewIcon();
        private readonly Bitmap fallback = SystemIcons.Application.ToBitmap();

        internal Bitmap For(string key, Pin pin, WindowTask task)
        {
            if (key == DockSettings.StartKey) return start;
            if (key == DockSettings.TaskViewKey) return taskView;
            Bitmap bitmap;
            if (saved.TryGetValue(key, out bitmap)) return bitmap;

            string appId = task == null ? null : task.App.AppId;
            string package = task == null ? null : task.App.PackageFullName;
            if (pin != null)
            {
                if (appId == null && pin.Command.StartsWith(IconAssets.AppsFolder, StringComparison.OrdinalIgnoreCase))
                    appId = pin.Command.Substring(IconAssets.AppsFolder.Length);
                if (package == null) package = pin.PackageFullName;
            }
            if (!String.IsNullOrWhiteSpace(appId)) bitmap = IconAssets.ReadPackageLogo(package, appId);
            string path = pin != null ? pin.Target ?? pin.Command : task != null ? task.App.Path : null;
            if (bitmap == null && !String.IsNullOrWhiteSpace(appId)) bitmap = ShellImage(IconAssets.AppsFolder + appId);
            if (bitmap == null && !String.IsNullOrWhiteSpace(appId) && task != null) bitmap = WindowIcon(task.Handle);
            if (bitmap == null && !String.IsNullOrWhiteSpace(path) && !path.StartsWith(@"\\", StringComparison.Ordinal))
                bitmap = FileIcon(path);
            if (bitmap == null && task != null) bitmap = WindowIcon(task.Handle);
            if (bitmap == null) return fallback;
            saved[key] = bitmap;
            return bitmap;
        }

        private static Bitmap ShellImage(string target)
        {
            Windows.ShellImageFactory factory;
            Guid iid = typeof(Windows.ShellImageFactory).GUID;
            if (Windows.SHCreateItemFromParsingName(target, IntPtr.Zero, ref iid, out factory) != 0 || factory == null) return null;
            try
            {
                IntPtr image;
                if (factory.GetImage(new Windows.SizeI(96, 96), 5, out image) != 0 || image == IntPtr.Zero) return null;
                try { return IconAssets.ReadShellBitmap(image); }
                finally { Windows.DeleteObject(image); }
            }
            catch (COMException) { return null; }
            finally { Marshal.FinalReleaseComObject(factory); }
        }

        private static Bitmap FileIcon(string path)
        {
            if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) return ShellImage(path);
            if (!File.Exists(path) && !Directory.Exists(path)) return null;
            IntPtr handle;
            if (String.Equals(System.IO.Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase) &&
                SHDefExtractIcon(path, 0, 0, out handle, IntPtr.Zero, 96) == 0 && handle != IntPtr.Zero)
                return OwnedIcon(handle);
            Windows.ShellFileInfo info;
            Windows.SHGetFileInfo(path, 0, out info, (uint)Marshal.SizeOf(typeof(Windows.ShellFileInfo)), 0x100);
            return info.Icon == IntPtr.Zero ? null : OwnedIcon(info.Icon);
        }

        private static Bitmap OwnedIcon(IntPtr handle)
        {
            try { using (var icon = Icon.FromHandle(handle)) return icon.ToBitmap(); }
            finally { Windows.DestroyIcon(handle); }
        }

        private static Bitmap WindowIcon(IntPtr hwnd)
        {
            IntPtr icon;
            Windows.SendMessageTimeout(hwnd, 0x007F, new IntPtr(1), IntPtr.Zero, 3, 20, out icon);
            if (icon == IntPtr.Zero) icon = Windows.GetClassValue(hwnd, -14);
            if (icon == IntPtr.Zero) return null;
            try { using (var borrowed = Icon.FromHandle(icon)) return borrowed.ToBitmap(); }
            catch (ArgumentException) { return null; }
        }

        private static Bitmap MakeStart()
        {
            var bitmap = new Bitmap(96, 96, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var fill = new LinearGradientBrush(new Rectangle(8, 8, 80, 80),
                    Color.FromArgb(166, 242, 253), Color.FromArgb(36, 145, 249), 72f))
                {
                    for (int row = 0; row < 2; row++)
                    for (int col = 0; col < 2; col++)
                    {
                        var cell = new RectangleF(10 + col * 39, 10 + row * 39, 35, 35);
                        using (var outline = Art.Round(cell, 5)) g.FillPath(fill, outline);
                    }
                }
            }
            return bitmap;
        }

        private static Bitmap MakeTaskViewIcon()
        {
            var bitmap = new Bitmap(96, 96, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Art.Fill(g, new RectangleF(12, 31, 52, 48), 8, Color.FromArgb(190, 158, 169, 193));
                using (var shape = Art.Round(new RectangleF(31, 17, 53, 48), 8))
                using (var glass = new LinearGradientBrush(new Rectangle(30, 16, 55, 50),
                    Color.FromArgb(243, 245, 252), Color.FromArgb(151, 171, 203), 80f))
                    g.FillPath(glass, shape);
            }
            return bitmap;
        }

        internal void Trim(HashSet<string> retained)
        {
            if (saved.Count <= retained.Count + 24) return;
            foreach (string key in saved.Keys.Where(k => !retained.Contains(k)).ToArray())
            {
                saved[key].Dispose();
                saved.Remove(key);
            }
        }

        public void Dispose()
        {
            foreach (Bitmap icon in saved.Values) icon.Dispose();
            saved.Clear();
            start.Dispose();
            taskView.Dispose();
            fallback.Dispose();
        }
    }
}
