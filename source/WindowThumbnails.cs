using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;

namespace AuroraDock
{
    internal struct PreviewTile
    {
        internal WindowTask Window;
        internal Rectangle Frame;
        internal byte Opacity;
    }

    internal sealed class WindowThumbnails : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Properties
        {
            internal uint Flags;
            internal Windows.Rect Destination, Source;
            internal byte Opacity;
            [MarshalAs(UnmanagedType.Bool)] internal bool Visible, ClientOnly;
        }

        [DllImport("dwmapi")] private static extern int DwmRegisterThumbnail(IntPtr destination, IntPtr source, out IntPtr thumbnail);
        [DllImport("dwmapi")] private static extern int DwmUnregisterThumbnail(IntPtr thumbnail);
        [DllImport("dwmapi")] private static extern int DwmUpdateThumbnailProperties(IntPtr thumbnail, ref Properties properties);
        [DllImport("dwmapi")] private static extern int DwmQueryThumbnailSourceSize(IntPtr thumbnail, out Windows.SizeI source);

        private sealed class Entry
        {
            internal IntPtr Thumbnail;
            internal uint Process;
            internal Windows.SizeI Source;
            internal Rectangle LastFrame;
            internal byte LastOpacity;
        }

        private readonly Dictionary<IntPtr, Entry> active = new Dictionary<IntPtr, Entry>();
        private readonly HashSet<IntPtr> seen = new HashSet<IntPtr>();
        private readonly List<IntPtr> expired = new List<IntPtr>();
        private IntPtr destination;
        internal int Count { get { return active.Values.Count(e => e.Thumbnail != IntPtr.Zero && !e.LastFrame.IsEmpty); } }

        internal void Show(IntPtr host, IList<PreviewTile> tiles)
        {
            if (destination != host)
            {
                Clear();
                destination = host;
            }
            if (tiles.Count == 0 && active.Count == 0) return;
            seen.Clear();
            foreach (PreviewTile tile in tiles)
            {
                if (tile.Frame.Width < 3 || tile.Frame.Height < 3 || tile.Window.Handle == IntPtr.Zero) continue;
                IntPtr hwnd = tile.Window.Handle;
                if (!seen.Add(hwnd)) continue;
                Entry entry;
                if (!active.TryGetValue(hwnd, out entry) || entry.Process != tile.Window.Pid)
                {
                    if (entry != null && entry.Thumbnail != IntPtr.Zero) DwmUnregisterThumbnail(entry.Thumbnail);
                    entry = Register(host, hwnd, tile.Window.Pid);
                    active[hwnd] = entry;
                }
                if (entry.Thumbnail == IntPtr.Zero) continue;
                Rectangle frame = AspectFit(tile.Frame, entry.Source);
                if (entry.LastFrame == frame && entry.LastOpacity == tile.Opacity) continue;
                var props = new Properties
                {
                    Flags = 1 | 4 | 8 | 16,
                    Destination = new Windows.Rect { Left = frame.Left, Top = frame.Top, Right = frame.Right, Bottom = frame.Bottom },
                    Opacity = tile.Opacity,
                    Visible = true,
                    ClientOnly = false
                };
                if (DwmUpdateThumbnailProperties(entry.Thumbnail, ref props) == 0)
                {
                    entry.LastFrame = frame;
                    entry.LastOpacity = tile.Opacity;
                }
            }
            expired.Clear();
            foreach (IntPtr hwnd in active.Keys)
                if (!seen.Contains(hwnd)) expired.Add(hwnd);
            foreach (IntPtr hwnd in expired)
            {
                IntPtr handle = active[hwnd].Thumbnail;
                if (handle != IntPtr.Zero) DwmUnregisterThumbnail(handle);
                active.Remove(hwnd);
            }
        }

        private static Entry Register(IntPtr host, IntPtr source, uint pid)
        {
            var entry = new Entry { Process = pid };
            if (Windows.ProcessId(source) != pid || DwmRegisterThumbnail(host, source, out entry.Thumbnail) != 0)
            {
                entry.Thumbnail = IntPtr.Zero;
                return entry;
            }
            if (DwmQueryThumbnailSourceSize(entry.Thumbnail, out entry.Source) != 0 || entry.Source.W < 1 || entry.Source.H < 1)
            {
                DwmUnregisterThumbnail(entry.Thumbnail);
                entry.Thumbnail = IntPtr.Zero;
            }
            return entry;
        }

        private static Rectangle AspectFit(Rectangle box, Windows.SizeI source)
        {
            double scale = Math.Min(box.Width / (double)source.W, box.Height / (double)source.H);
            int width = Math.Max(1, (int)Math.Round(source.W * scale));
            int height = Math.Max(1, (int)Math.Round(source.H * scale));
            return new Rectangle(box.X + (box.Width - width) / 2, box.Y + (box.Height - height) / 2, width, height);
        }

        internal void Clear()
        {
            foreach (Entry entry in active.Values)
                if (entry.Thumbnail != IntPtr.Zero) DwmUnregisterThumbnail(entry.Thumbnail);
            active.Clear();
        }

        public void Dispose() { Clear(); }
    }
}
