using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace AuroraDock
{
    internal sealed class TaskbarReplacement : IDisposable
    {
        private static readonly string Directory = AppDomain.CurrentDomain.BaseDirectory;
        private static readonly string Journal = Path.Combine(Directory, "taskbar-region-lease.txt");
        private const string JournalLock = @"Local\AuroraDock.Taskbar.RegionLease";
        private readonly Action changed;
        private readonly Dictionary<IntPtr, Rectangle> applied = new Dictionary<IntPtr, Rectangle>();
        private Lease lease;
        private IntPtr visibilityHook, locationHook;
        private Windows.EventProc shellEvent;
        private uint explorer;
        private bool applying;

        [StructLayout(LayoutKind.Sequential)]
        private struct BarData
        {
            internal int Size;
            internal IntPtr Window;
            internal uint Callback, Edge;
            internal Windows.Rect Bounds;
            internal IntPtr Value;
        }

        private sealed class Lease
        {
            internal int Pid;
            internal long Started;
            internal readonly List<SavedRegion> Regions = new List<SavedRegion>();
            internal string ReadyEvent { get { return @"Local\AuroraDock.Taskbar.Ready." + Pid + "." + Started; } }
            internal bool Matches(Lease other) { return other != null && Pid == other.Pid && Started == other.Started; }
        }

        private sealed class SavedRegion
        {
            internal IntPtr Hwnd;
            internal uint Pid;
            internal byte[] Original;
        }

        [DllImport("shell32")] private static extern UIntPtr SHAppBarMessage(uint command, ref BarData data);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string title);
        [DllImport("user32")] private static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, bool redraw);
        [DllImport("user32")] private static extern int GetWindowRgn(IntPtr hwnd, IntPtr region);
        [DllImport("user32")] private static extern int GetWindowRgnBox(IntPtr hwnd, out Windows.Rect box);
        [DllImport("gdi32")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32")] private static extern uint GetRegionData(IntPtr region, uint size, [Out] byte[] data);
        [DllImport("gdi32")] private static extern IntPtr ExtCreateRegion(IntPtr transform, uint size, byte[] data);
        [DllImport("gdi32")] private static extern int CombineRgn(IntPtr result, IntPtr first, IntPtr second, int mode);

        internal TaskbarReplacement(Action boundsChanged) { changed = boundsChanged; }

        internal static IntPtr Primary { get { return FindWindow("Shell_TrayWnd", null); } }

        internal static bool IsBar(string windowClass)
        {
            return windowClass == "Shell_TrayWnd" || windowClass == "Shell_SecondaryTrayWnd";
        }

        internal static int State()
        {
            var data = new BarData { Size = Marshal.SizeOf(typeof(BarData)), Window = Primary };
            return (int)(SHAppBarMessage(4, ref data).ToUInt64() & 3);
        }

        internal void Start()
        {
            if (lease != null || TrayBounds(Primary).IsEmpty) return;
            try { Acquire(); }
            catch (Exception error) { UseNativeTaskbar(error); }
        }

        private void Acquire()
        {
            using (var exclusion = new Mutex(false, JournalLock))
            {
                Lock(exclusion);
                try
                {
                    Lease stale = ReadLease();
                    if (stale != null)
                    {
                        if (OwnerAlive(stale)) throw new InvalidOperationException("另一個 Dock 已接替 Windows 工作列。");
                        if (!Restore(stale)) throw new InvalidOperationException("尚未還原之前的 Windows 工作列。");
                        File.Delete(Journal);
                    }
                    using (var process = Process.GetCurrentProcess())
                        lease = new Lease { Pid = process.Id, Started = process.StartTime.ToUniversalTime().Ticks };
                    WriteLease(lease);
                }
                finally { exclusion.ReleaseMutex(); }
            }
            try
            {
                StartGuard();
                ApplyRegions();
                if (!PrimaryTrayOnly()) throw new InvalidOperationException("無法保留通知區並接替 Windows 的程式區。");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void Refresh()
        {
            if (lease == null || applying) return;
            if (TrayBounds(Primary).IsEmpty)
            {
                Dispose();
                changed();
                return;
            }
            try { ApplyRegions(); }
            catch (Exception error) { UseNativeTaskbar(error); }
        }

        private void UseNativeTaskbar(Exception error)
        {
            if (!(error is InvalidOperationException || error is IOException || error is UnauthorizedAccessException ||
                error is System.ComponentModel.Win32Exception || error is System.Security.SecurityException ||
                error is TimeoutException || error is FormatException))
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
            Program.Record(error);
            Dispose();
            changed();
        }

        private void ApplyRegions()
        {
            applying = true;
            bool reflow = false;
            try
            {
                WatchShell(Windows.ProcessId(Primary));
                foreach (IntPtr bar in BarWindows())
                {
                    Windows.Rect window;
                    if (!Windows.GetWindowRect(bar, out window)) continue;
                    Rectangle tray = TrayBounds(bar);
                    var before = lease.Regions.Find(record => record.Hwnd == bar && record.Pid == Windows.ProcessId(bar));
                    if (tray.IsEmpty)
                    {
                        if (!applied.Remove(bar) || before == null) continue;
                        if (!RestoreRegion(before))
                            throw new InvalidOperationException("Windows could not restore the taskbar region.");
                        reflow = true;
                        continue;
                    }
                    tray.Offset(-window.Left, -window.Top);
                    if (before == null)
                    {
                        before = new SavedRegion { Hwnd = bar, Pid = Windows.ProcessId(bar), Original = ReadRegion(bar) };
                        lease.Regions.RemoveAll(record => !IsSameBar(record));
                        lease.Regions.Add(before);
                        using (var exclusion = new Mutex(false, JournalLock))
                        {
                            Lock(exclusion);
                            try { WriteLease(lease); }
                            finally { exclusion.ReleaseMutex(); }
                        }
                    }
                    Rectangle last;
                    if (!applied.TryGetValue(bar, out last) || last != tray) reflow = true;
                    if (!applied.TryGetValue(bar, out last) || last != tray || !HasRegion(bar, tray))
                    {
                        if (!ApplyTrayRegion(bar, tray, before.Original))
                            throw new InvalidOperationException("Windows 未能調整工作列的呈現範圍。");
                        applied[bar] = tray;
                    }
                }
            }
            finally { applying = false; }
            if (reflow) changed();
        }

        internal bool ReplacesTaskbarOn(Rectangle screen)
        {
            IntPtr display = DisplayFor(screen);
            return lease != null && applied.Keys.Any(bar => Windows.MonitorFromWindow(bar, 0) == display &&
                Windows.IsWindow(bar) && IsBar(Windows.ClassName(bar)));
        }

        internal static int NativeBottomInset(Rectangle screen, Rectangle workingArea, float dpi)
        {
            int inset = Math.Max(0, screen.Bottom - workingArea.Bottom);
            foreach (IntPtr bar in BarWindows())
            {
                Windows.Rect bounds;
                if (!Windows.GetWindowRect(bar, out bounds)) continue;
                Rectangle area = bounds.Area;
                if (area.Width <= area.Height || !area.IntersectsWith(screen) || area.Bottom < screen.Bottom - 2 * dpi)
                    continue;
                inset = Math.Max(inset, Math.Min(screen.Height / 4, area.Height));
            }
            return inset;
        }

        private static bool ApplyTrayRegion(IntPtr bar, Rectangle tray, byte[] original)
        {
            IntPtr region = CreateRectRgn(tray.Left, tray.Top, tray.Right, tray.Bottom);
            if (region == IntPtr.Zero) return false;
            try
            {
                if (original != null)
                {
                    IntPtr mask = ExtCreateRegion(IntPtr.Zero, (uint)original.Length, original);
                    if (mask == IntPtr.Zero) return false;
                    try { if (CombineRgn(region, region, mask, 1) == 0) return false; }
                    finally { Windows.DeleteObject(mask); }
                }
                if (SetWindowRgn(bar, region, true) == 0) return false;
                region = IntPtr.Zero; // Windows owns the accepted region.
                return true;
            }
            finally { if (region != IntPtr.Zero) Windows.DeleteObject(region); }
        }

        private static byte[] ReadRegion(IntPtr bar)
        {
            IntPtr region = CreateRectRgn(0, 0, 0, 0);
            if (region == IntPtr.Zero) throw new InvalidOperationException("無法讀取 Windows 工作列範圍。");
            try
            {
                if (GetWindowRgn(bar, region) == 0) return null;
                uint size = GetRegionData(region, 0, null);
                if (size == 0 || size > 1048576) throw new InvalidOperationException("無法保留 Windows 工作列的原始輪廓。");
                var bytes = new byte[(int)size];
                if (GetRegionData(region, size, bytes) != size) throw new InvalidOperationException("無法保留 Windows 工作列的原始輪廓。");
                return bytes;
            }
            finally { Windows.DeleteObject(region); }
        }

        private static bool HasRegion(IntPtr hwnd, Rectangle target)
        {
            Windows.Rect box;
            int kind = GetWindowRgnBox(hwnd, out box);
            return target.IsEmpty ? kind == 1 : kind >= 2 && box.Area == target;
        }

        internal static bool PrimaryTrayOnly()
        {
            IntPtr bar = Primary;
            Rectangle tray = TrayBounds(bar);
            Windows.Rect full;
            if (bar == IntPtr.Zero || tray.IsEmpty || !Windows.GetWindowRect(bar, out full)) return false;
            tray.Offset(-full.Left, -full.Top);
            return HasRegion(bar, tray);
        }

        private static List<IntPtr> BarWindows()
        {
            var bars = new List<IntPtr>();
            Windows.EnumWindows(delegate(IntPtr hwnd, IntPtr ignored)
            {
                if (IsBar(Windows.ClassName(hwnd))) bars.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            return bars;
        }

        internal static Rectangle TrayBounds(IntPtr bar)
        {
            if (bar == IntPtr.Zero) return Rectangle.Empty;
            IntPtr child = FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null);
            if (child == IntPtr.Zero && Windows.ClassName(bar) == "Shell_SecondaryTrayWnd")
            {
                child = FindWindowEx(bar, IntPtr.Zero, "ClockButton", null);
                if (child == IntPtr.Zero) child = FindWindowEx(bar, IntPtr.Zero, "TrayClockWClass", null);
            }
            Windows.Rect tray, full;
            if (child == IntPtr.Zero || !Windows.GetWindowRect(child, out tray) || !Windows.GetWindowRect(bar, out full))
                return Rectangle.Empty;
            Rectangle clipped = Rectangle.Intersect(tray.Area, full.Area);
            if (clipped.Width <= 0 || clipped.Height <= 0 || clipped == full.Area) return Rectangle.Empty;
            return clipped;
        }

        internal static Rectangle[] Trays()
        {
            return BarWindows().Select(TrayBounds).Where(area => !area.IsEmpty).ToArray();
        }

        internal static float ThicknessOn(Rectangle screen, float dpi)
        {
            IntPtr display = DisplayFor(screen);
            foreach (IntPtr bar in BarWindows())
            {
                Windows.Rect size;
                if (Windows.MonitorFromWindow(bar, 2) != display || !Windows.GetWindowRect(bar, out size)) continue;
                int pixels = Math.Min(size.Right - size.Left, size.Bottom - size.Top);
                float thickness = pixels / dpi;
                if (thickness >= 32 && thickness <= 110) return thickness;
            }
            return 48;
        }

        private static IntPtr DisplayFor(Rectangle screen)
        {
            return Windows.MonitorFromPoint(new Windows.PointI(screen.Left + screen.Width / 2, screen.Top + screen.Height / 2), 2);
        }

        private void WatchShell(uint pid)
        {
            if (pid == explorer && visibilityHook != IntPtr.Zero && locationHook != IntPtr.Zero) return;
            StopWatching();
            if (pid == 0) return;
            explorer = pid;
            shellEvent = RecheckBar;
            visibilityHook = Windows.SetWinEventHook(Windows.EventShow, Windows.EventHide, IntPtr.Zero, shellEvent, pid, 0, 2);
            locationHook = Windows.SetWinEventHook(Windows.EventLocation, Windows.EventLocation, IntPtr.Zero, shellEvent, pid, 0, 2);
        }

        private void RecheckBar(IntPtr hook, uint type, IntPtr hwnd, int objectId, int child, uint thread, uint when)
        {
            if (applying || lease == null || hwnd == IntPtr.Zero || objectId != 0 || child != 0) return;
            string name = Windows.ClassName(hwnd);
            if (!IsBar(name) && name != "TrayNotifyWnd" && name != "ClockButton" && name != "TrayClockWClass") return;
            try { Refresh(); }
            catch (Exception error) { Program.Record(error); }
        }

        private void StopWatching()
        {
            if (locationHook != IntPtr.Zero) Windows.UnhookWinEvent(locationHook);
            if (visibilityHook != IntPtr.Zero) Windows.UnhookWinEvent(visibilityHook);
            visibilityHook = locationHook = IntPtr.Zero;
            GC.KeepAlive(shellEvent);
        }

        private void StartGuard()
        {
            string helper = Path.Combine(Directory, "AuroraDock.Guard.exe");
            if (!File.Exists(helper)) throw new FileNotFoundException("找不到工作列的還原程式。", helper);
            using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, lease.ReadyEvent))
            using (Process watcher = Process.Start(new ProcessStartInfo(helper, lease.Pid + " " + lease.Started)
            {
                WorkingDirectory = Directory,
                UseShellExecute = false,
                CreateNoWindow = true
            }))
            {
                if (!ready.WaitOne(2800)) throw new InvalidOperationException("工作列的還原程式未能啟動。");
            }
        }

        private static void Lock(Mutex mutex)
        {
            try
            {
                if (!mutex.WaitOne(3000)) throw new TimeoutException("等候工作列狀態存取逾時。");
            }
            catch (AbandonedMutexException) { }
        }

        internal static bool AnyVisible()
        {
            return BarWindows().Any(Windows.IsWindowVisible);
        }

        internal static Color Accent()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
                {
                    byte[] palette = key == null ? null : key.GetValue("AccentPalette") as byte[];
                    if (palette != null && palette.Length >= 7) return Color.FromArgb(palette[4], palette[5], palette[6]);
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            return Color.FromArgb(186, 156, 212);
        }

        private static Lease ReadLease()
        {
            if (!File.Exists(Journal)) return null;
            string[] fields = File.ReadAllLines(Journal);
            var stored = new Lease();
            if (fields.Length < 2 || !Int32.TryParse(fields[0], out stored.Pid) ||
                !Int64.TryParse(fields[1], out stored.Started) || stored.Pid <= 0 || stored.Started <= 0) return null;
            for (int i = 2; i < fields.Length; i++)
            {
                string[] record = fields[i].Split('|');
                long id;
                uint process;
                if (record.Length != 3 || !Int64.TryParse(record[0], out id) || !UInt32.TryParse(record[1], out process)) continue;
                var bytes = record[2].Length == 0 ? null : Convert.FromBase64String(record[2]);
                stored.Regions.Add(new SavedRegion { Hwnd = new IntPtr(id), Pid = process, Original = bytes });
            }
            return stored;
        }

        private static void WriteLease(Lease current)
        {
            var lines = new List<string>
            {
                current.Pid.ToString(CultureInfo.InvariantCulture),
                current.Started.ToString(CultureInfo.InvariantCulture)
            };
            foreach (SavedRegion record in current.Regions)
            {
                lines.Add(String.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}", record.Hwnd.ToInt64(), record.Pid,
                    record.Original == null ? "" : Convert.ToBase64String(record.Original)));
            }
            string pending = Journal + ".new";
            File.WriteAllLines(pending, lines);
            if (File.Exists(Journal)) File.Replace(pending, Journal, null);
            else File.Move(pending, Journal);
        }

        private static bool OwnerAlive(Lease stored)
        {
            try
            {
                using (var process = Process.GetProcessById(stored.Pid))
                    return !process.HasExited && process.StartTime.ToUniversalTime().Ticks == stored.Started;
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        private static bool IsSameBar(SavedRegion region)
        {
            return Windows.ProcessId(region.Hwnd) == region.Pid && IsBar(Windows.ClassName(region.Hwnd));
        }

        private static bool Restore(Lease stored)
        {
            bool complete = true;
            foreach (SavedRegion saved in stored.Regions)
            {
                if (IsSameBar(saved) && !RestoreRegion(saved)) complete = false;
            }
            return complete;
        }

        private static bool RestoreRegion(SavedRegion saved)
        {
            IntPtr mask = saved.Original == null ? IntPtr.Zero :
                ExtCreateRegion(IntPtr.Zero, (uint)saved.Original.Length, saved.Original);
            if (saved.Original != null && mask == IntPtr.Zero) return false;
            if (SetWindowRgn(saved.Hwnd, mask, true) != 0) return true;
            if (mask != IntPtr.Zero) Windows.DeleteObject(mask);
            return false;
        }

        private static bool RestoreIfOwned(Lease expected)
        {
            using (var exclusion = new Mutex(false, JournalLock))
            {
                Lock(exclusion);
                try
                {
                    Lease stored = ReadLease();
                    if (!expected.Matches(stored)) return true;
                    if (!Restore(stored)) return false;
                    File.Delete(Journal);
                    return true;
                }
                finally { exclusion.ReleaseMutex(); }
            }
        }

        internal static void WatchOwner(string[] arguments)
        {
            int pid;
            long ticks;
            if (arguments.Length != 2 || !Int32.TryParse(arguments[0], out pid) ||
                !Int64.TryParse(arguments[1], out ticks) || pid <= 0) return;
            var expected = new Lease { Pid = pid, Started = ticks };
            if (!expected.Matches(ReadLease())) return;
            try
            {
                using (Process target = Process.GetProcessById(pid))
                using (var ready = EventWaitHandle.OpenExisting(expected.ReadyEvent))
                {
                    if (target.StartTime.ToUniversalTime().Ticks == ticks)
                    {
                        ready.Set();
                        target.WaitForExit();
                    }
                }
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (WaitHandleCannotBeOpenedException) { }
            for (int retries = 0; retries < 24; retries++)
            {
                if (RestoreIfOwned(expected)) break;
                Thread.Sleep(500);
            }
        }

        public void Dispose()
        {
            StopWatching();
            applied.Clear();
            if (lease == null) return;
            Lease current = lease;
            lease = null;
            try { RestoreIfOwned(current); }
            catch (IOException ex) { Program.Record(ex); }
            catch (UnauthorizedAccessException ex) { Program.Record(ex); }
        }
    }

    internal static class TaskbarGuardProgram
    {
        private static void Main(string[] args)
        {
            try { TaskbarReplacement.WatchOwner(args); }
            catch (Exception error) { Program.Record(error); }
        }
    }
}
