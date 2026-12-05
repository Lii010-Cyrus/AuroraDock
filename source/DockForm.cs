using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AuroraDock
{
    internal sealed partial class DockForm : Form
    {
        private DockSettings settings;
        private readonly uint pid;
        private readonly WindowCatalog catalog;
        private readonly TaskbarPins pinSource;
        private readonly TaskbarReplacement replacement;
        private readonly WindowThumbnails thumbnails = new WindowThumbnails();
        private readonly int taskbarCreated = (int)Windows.RegisterWindowMessage("TaskbarCreated");
        private readonly Icons icons = new Icons();
        private readonly DockRail rail = new DockRail();
        private readonly Stopwatch frameClock = new Stopwatch();
        private readonly Timer animation = new Timer { Interval = 16 };
        private readonly Timer refresh = new Timer { Interval = 105 };
        private readonly Timer delayed = new Timer { Interval = 640 };
        private readonly Timer fallback = new Timer { Interval = 6000 };
        private readonly Timer fullscreenCheck = new Timer { Interval = 650 };
        private readonly Timer tooltip = new Timer { Interval = 470 };
        private readonly Timer pinRefresh = new Timer { Interval = 240 };
        private readonly Font menuFont = new Font("Segoe UI", 10, FontStyle.Regular);
        private readonly List<string> runningOrder = new List<string>();
        private readonly List<string> minimizedOrder = new List<string>();
        private List<DockItem> all = new List<DockItem>();
        private List<DockItem> visibleItems = new List<DockItem>();
        private List<DockItem> overflow = new List<DockItem>();
        private List<Pin> taskbarPins = new List<Pin>();
        private Rectangle band, screenBounds;
        private LayerSurface surface;
        private WallpaperStrip wallpaper;
        private ContextMenuStrip openMenu;
        private float unit = 1;
        private bool initialized, compact, fullscreenHidden, displayDirty, wallpaperDirty, reduced, highContrast, hotkey, closeHotkey;
        private volatile bool stopping;
        private bool sampleWallpaper = true;
        private string hover, pressed;
        private int wallpaperRevision;
        private IntPtr foreground;
        private float taskbarHeight;
        private int contextRequest;

        internal DockForm(DockSettings config)
        {
            settings = config;
            using (Process current = Process.GetCurrentProcess()) pid = (uint)current.Id;
            catalog = new WindowCatalog(QueueRefresh, pid);
            pinSource = new TaskbarPins(QueuePinRefresh);
            replacement = new TaskbarReplacement(delegate { displayDirty = true; QueueRefresh(); });
            Text = Ui.Product;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Cursor = Cursors.Default;
            animation.Tick += AnimationFrame;
            refresh.Tick += delegate { refresh.Stop(); Reconcile(); };
            delayed.Tick += delegate { delayed.Stop(); replacement.Start(); QueueRefresh(); };
            fallback.Tick += delegate { QueueRefresh(); };
            fullscreenCheck.Tick += delegate
            {
                if (Windows.IsFullscreenWindow(Windows.GetForegroundWindow(), screenBounds, pid) != fullscreenHidden)
                    QueueRefresh();
            };
            pinRefresh.Tick += delegate
            {
                pinRefresh.Stop();
                ReloadPins();
            };
            tooltip.Tick += delegate
            {
                tooltip.Stop();
                rail.SetHover(hover, true);
                WakeAnimation();
            };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams style = base.CreateParams;
                style.ExStyle |= Windows.ExLayered | Windows.ExToolWindow | Windows.ExNoActivate;
                return style;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            if (!initialized)
            {
                initialized = true;
                TopMost = true;
                taskbarPins = TaskbarPins.Read();
                replacement.Start();
                hotkey = Windows.RegisterHotKey(Handle, 1, 0x4003, (uint)Keys.F11);
                closeHotkey = Windows.RegisterHotKey(Handle, 2, 0x4003, (uint)Keys.F12);
                ConfigureDisplay();
                catalog.Watch();
                pinSource.Watch();
                if (!catalog.Watching) fallback.Start();
                Reconcile(true);
                delayed.Start();
            }
            base.OnShown(e);
        }

        private void QueuePinRefresh()
        {
            if (stopping || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (stopping) return;
                    pinRefresh.Stop();
                    pinRefresh.Start();
                }));
            }
            catch (InvalidOperationException) { }
        }

        private void ReloadPins()
        {
            if (stopping) return;
            taskbarPins = TaskbarPins.Read();
            Reconcile();
            PinsReloaded();
        }

        partial void PinsReloaded();

        private void ConfigureDisplay()
        {
            Screen screen = Screen.AllScreens.FirstOrDefault(x => x.DeviceName == settings.Monitor) ?? Screen.PrimaryScreen;
            Rectangle area = screen.Bounds;
            float dpi = Windows.MonitorScale(screen.Bounds);
            bool replacesTaskbar = replacement.ReplacesTaskbarOn(area);
            Rectangle free = replacesTaskbar ? FreeDockArea(area, TaskbarReplacement.Trays(), dpi) : area;
            int center = area.Left + area.Width / 2;
            int symmetric = 2 * Math.Min(center - free.Left, free.Right - center);
            if (symmetric < Math.Min(free.Width, 610 * dpi)) center = free.Left + free.Width / 2;
            else free = new Rectangle(center - symmetric / 2, free.Top, symmetric, free.Height);
            int wide = Math.Max(150, Math.Min(free.Width - 4, (int)Math.Round(1480 * dpi)));
            int high = (int)Math.Round(175 * dpi);
            int nativeInset = replacesTaskbar ? 0 : TaskbarReplacement.NativeBottomInset(area, screen.WorkingArea, dpi);
            var next = new Rectangle(center - wide / 2, area.Bottom - high - nativeInset, wide, high);
            bool refreshWallpaper = band != next || screenBounds != screen.Bounds || wallpaperDirty || surface == null;
            if (surface == null || band.Size != next.Size)
            {
                var nextSurface = new LayerSurface(next.Size);
                if (surface != null) surface.Dispose();
                surface = nextSurface;
            }
            band = next;
            screenBounds = screen.Bounds;
            unit = dpi;
            taskbarHeight = TaskbarReplacement.ThicknessOn(screenBounds, unit);
            highContrast = SystemInformation.HighContrast;
            rail.SetAccent(TaskbarReplacement.Accent());
            reduced = settings.Motion == "off" || !Windows.AnimationsEnabled();
            animation.Interval = settings.Motion == "eco" ? 33 : 16;
            displayDirty = wallpaperDirty = false;
            if (refreshWallpaper) LoadWallpaper();
        }

        private static Rectangle FreeDockArea(Rectangle display, IEnumerable<Rectangle> trays, float dpi)
        {
            int left = display.Left, right = display.Right;
            int mid = display.Left + display.Width / 2;
            var bottom = Rectangle.FromLTRB(display.Left, display.Bottom - (int)(120 * dpi), display.Right, display.Bottom);
            int clear = (int)Math.Ceiling(12 * dpi);
            foreach (Rectangle tray in trays)
            {
                if (!tray.IntersectsWith(bottom)) continue;
                if (tray.Left + tray.Width / 2 < mid) left = Math.Max(left, tray.Right + clear);
                else right = Math.Min(right, tray.Left - clear);
            }
            return right - left < 150 ? display : Rectangle.FromLTRB(left, display.Top, right, display.Bottom);
        }

        private void LoadWallpaper()
        {
            int revision = ++wallpaperRevision;
            wallpaper = null;
            if (highContrast) return;
            WallpaperSource source = WallpaperSource.Find(screenBounds);
            Rectangle crop = Rectangle.Intersect(screenBounds, Rectangle.Inflate(band, 42, 48));
            Task.Run(delegate
            {
                WallpaperStrip pixels = WallpaperStrip.Load(source, crop);
                if (stopping || IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (stopping || revision != wallpaperRevision) return;
                        wallpaper = pixels;
                        if (sampleWallpaper) WakeAnimation();
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        private void QueueRefresh()
        {
            if (initialized && !stopping && !refresh.Enabled) refresh.Start();
        }

        private void Reconcile(bool force = false)
        {
            if (stopping || surface == null) return;
            if (displayDirty || wallpaperDirty)
            {
                ConfigureDisplay();
                force = true;
            }
            IntPtr current = Windows.GetForegroundWindow();
            fullscreenCheck.Enabled = settings.HideForFullscreen;
            bool hide = settings.HideForFullscreen && Windows.IsFullscreenWindow(current, screenBounds, pid);
            if (hide)
            {
                if (!fullscreenHidden)
                {
                    fullscreenHidden = true;
                    if (openMenu != null) openMenu.Close();
                    ResetHover();
                    animation.Stop();
                    frameClock.Reset();
                    thumbnails.Clear();
                    Hide();
                }
                return;
            }

            bool returning = fullscreenHidden;
            fullscreenHidden = false;
            if (returning)
            {
                foreground = IntPtr.Zero;
                force = true;
            }

            List<WindowTask> tasks = catalog.Read();
            ReadForeground(current, tasks);
            bool nextCompact = settings.CompactForLargeWindows && Windows.IsLargeWindow(foreground, screenBounds);
            force |= nextCompact != compact;
            compact = nextCompact;

            all = BuildItems(tasks);
            float compactHeight = Math.Min(taskbarHeight, settings.IconSize + 24);
            float targetIcon = compact ? Math.Min(settings.IconSize, compactHeight / 2) : settings.IconSize;
            int capacity = DockRail.Capacity(band.Width / unit, reduced, targetIcon);
            overflow = all.Count <= capacity ? new List<DockItem>() : all.Skip(capacity - 1).ToList();
            List<DockItem> next = overflow.Count == 0 ? all : all.Take(capacity - 1).Concat(new[]
            {
                new DockItem { Key = DockRail.OverflowKey, Name = String.Format(Ui.Text(UiMessage.MoreItems), overflow.Count), Overflow = true }
            }).ToList();

            bool change = force || !SameVisuals(visibleItems, next);
            visibleItems = next;
            float fit = DockRail.FitIcon(band.Width / unit, targetIcon, next.Count, reduced);
            float padding = compact ? compactHeight - fit : 24;
            rail.Configure(unit, reduced, highContrast, fit, padding);
            rail.SetItems(visibleItems, force && rail.Plate.IsEmpty);
            if (rail.HoverKey == null && hover != null) ResetHover();
            icons.Trim(rail.AllIconKeys());

            float estimate = Math.Min(band.Width / unit - 12, (fit + 10) * visibleItems.Count + 102) * unit;
            var body = new Rectangle(band.X + (int)((band.Width - estimate) / 2),
                band.Bottom - (int)((fit / 3 + fit + padding) * unit), (int)estimate, (int)((fit + padding) * unit));
            bool allowSample = !highContrast && !ApplicationCovers(body, tasks, current);
            if (sampleWallpaper != allowSample)
            {
                sampleWallpaper = allowSample;
                change = true;
            }
            if (change) WakeAnimation();
            if (returning) Show();
        }

        private void ReadForeground(IntPtr current, IEnumerable<WindowTask> tasks)
        {
            uint currentPid = Windows.ProcessId(current);
            if (current == IntPtr.Zero || currentPid == pid) return;
            string type = Windows.ClassName(current);
            if (current == Windows.GetShellWindow() || type == "WorkerW" || type == "Progman")
            {
                foreground = IntPtr.Zero;
                return;
            }
            IntPtr owner = Windows.GetAncestor(current, 3);
            foreach (WindowTask task in tasks)
            {
                if (task.Handle != current && task.Handle != owner) continue;
                foreground = task.Handle;
                return;
            }
            if (currentPid != Windows.ProcessId(TaskbarReplacement.Primary) && Windows.IsLargeWindow(current, screenBounds))
                foreground = current;
        }

        private bool ApplicationCovers(Rectangle plate, IEnumerable<WindowTask> tasks, IntPtr current)
        {
            if (current == Windows.GetShellWindow() || Windows.ClassName(current) == "WorkerW") return false;
            foreach (WindowTask task in tasks)
            {
                if (task.Minimized) continue;
                Rectangle overlap = Rectangle.Intersect(plate, Windows.VisibleBounds(task.Handle));
                if (overlap.Width > 14 * unit && overlap.Height > 7 * unit) return true;
            }
            return false;
        }

        private static bool SameVisuals(IList<DockItem> old, IList<DockItem> next)
        {
            if (old.Count != next.Count) return false;
            for (int i = 0; i < old.Count; i++)
            {
                DockItem a = old[i], b = next[i];
                if (!String.Equals(a.Key, b.Key, StringComparison.OrdinalIgnoreCase) || !ReferenceEquals(a.Icon, b.Icon) ||
                    a.Active != b.Active || a.Name != b.Name ||
                    (a.Windows != null && a.Windows.Count != 0) != (b.Windows != null && b.Windows.Count != 0)) return false;
            }
            return true;
        }

        private List<DockItem> BuildItems(List<WindowTask> tasks)
        {
            var group = tasks.GroupBy(t => t.App.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
            var result = new List<DockItem>
            {
                MakeSystemItem(DockSettings.StartKey, Ui.Text(UiMessage.Start)),
                MakeSystemItem(DockSettings.TaskViewKey, Ui.Text(UiMessage.TaskView))
            };
            var pinned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Pin pin in taskbarPins)
            {
                List<WindowTask> windows;
                group.TryGetValue(pin.Key, out windows);
                pinned.Add(pin.Key);
                result.Add(MakeItem(pin.Key, pin, windows));
            }

            UpdateOrder(runningOrder, group.Keys);
            foreach (string key in runningOrder)
                if (!pinned.Contains(key)) result.Add(MakeItem(key, null, group[key]));

            if (settings.SeparateMinimized)
            {
                var minimized = tasks.Where(t => t.Minimized).ToDictionary(t => "window:" + t.Handle, t => t);
                UpdateOrder(minimizedOrder, minimized.Keys);
                foreach (string key in minimizedOrder)
                {
                    WindowTask window = minimized[key];
                    result.Add(new DockItem
                    {
                        Key = key, Name = window.Title, Minimized = window
                    });
                }
            }
            return result;
        }

        private DockItem MakeSystemItem(string key, string name)
        {
            return MakeItem(key, new Pin { Key = key, Name = name, Command = key }, null);
        }

        private static void UpdateOrder(List<string> order, IEnumerable<string> current)
        {
            var fresh = new HashSet<string>(current, StringComparer.OrdinalIgnoreCase);
            order.RemoveAll(x => !fresh.Contains(x));
            foreach (string existing in order) fresh.Remove(existing);
            foreach (string key in current)
                if (fresh.Remove(key)) order.Add(key);
        }

        private DockItem MakeItem(string key, Pin pin, List<WindowTask> windows)
        {
            WindowTask first = windows == null ? null : windows[0];
            return new DockItem
            {
                Key = key, Name = pin == null ? first.App.Name : pin.Name,
                Pin = pin, Windows = windows,
                Active = windows != null && windows.Any(w => w.Handle == foreground),
                Icon = icons.For(key, pin, first)
            };
        }

        private void WakeAnimation()
        {
            if (stopping || fullscreenHidden || surface == null) return;
            if (!animation.Enabled)
            {
                frameClock.Restart();
                RenderFrame(0);
                if (rail.ActiveMotion) animation.Start();
            }
        }

        private void AnimationFrame(object sender, EventArgs e)
        {
            double seconds = Math.Min(.12, frameClock.Elapsed.TotalSeconds);
            frameClock.Restart();
            RenderFrame(seconds);
            if (!rail.ActiveMotion)
            {
                animation.Stop();
                frameClock.Reset();
            }
        }

        private void RenderFrame(double seconds)
        {
            rail.Compute(band.Size, seconds, false);
            rail.Paint(surface, band.Location, sampleWallpaper ? wallpaper : null);
            surface.Present(Handle, band.Location);
            thumbnails.Show(Handle, rail.PreviewTiles);
            FramePresented();
        }

        partial void FramePresented();

        private void ResetHover()
        {
            hover = pressed = null;
            tooltip.Stop();
            rail.SetHover(null, false);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (openMenu != null || !initialized) return;
            DockItem candidate = rail.Hit(e.Location);
            Cursor = candidate != null ? Cursors.Hand : Cursors.Default;
            string key = candidate == null ? null : candidate.Key;
            if (key == hover) return;
            hover = key;
            rail.SetHover(hover, false);
            tooltip.Stop();
            if (hover != null) tooltip.Start();
            WakeAnimation();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!initialized || hover == null) return;
            ResetHover();
            WakeAnimation();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            System.Threading.Interlocked.Increment(ref contextRequest);
            DockItem item = rail.Hit(e.Location);
            pressed = item == null ? null : item.Key;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            DockItem item = rail.Hit(e.Location);
            string prior = pressed;
            pressed = null;
            if (e.Button == MouseButtons.Right)
            {
                if (item == null || item.Key == DockSettings.StartKey) ShowSettings(PointToScreen(e.Location), true);
                else if (item.Overflow || item.Key == DockSettings.TaskViewKey) ShowItemMenu(item, PointToScreen(e.Location), false);
                else Perform(delegate { ShowWindowsContext(item, PointToScreen(e.Location)); });
            }
            else if (e.Button == MouseButtons.Left && item != null && prior == item.Key)
            {
                Perform(delegate { InvokeItem(item); });
            }
        }

        private void InvokeItem(DockItem item)
        {
            if (item.Overflow)
            {
                ShowItemMenu(item, IconAnchor(item), true);
                return;
            }
            if (item.Minimized != null)
            {
                ActivateWindow(item.Minimized, false);
                return;
            }
            var live = Live(item);
            if (live.Count == 1) ActivateWindow(live[0], true);
            else if (live.Count > 1) ShowItemMenu(item, IconAnchor(item), true);
            else if (item.Pin != null)
            {
                item.Pin.Launch();
                delayed.Stop();
                delayed.Start();
            }
        }

        private static List<WindowTask> Live(DockItem item)
        {
            return item.Windows == null ? new List<WindowTask>() : item.Windows.Where(IsLive).ToList();
        }

        private static bool IsLive(WindowTask window)
        {
            return Windows.IsWindow(window.Handle) && Windows.ProcessId(window.Handle) == window.Pid;
        }

        private void ShowWindowsContext(DockItem item, Point location)
        {
            int request = System.Threading.Interlocked.Increment(ref contextRequest);
            Point anchor = new Point(location.X, IconAnchor(item).Y - 3);
            if (openMenu != null) openMenu.Close();
            ResetHover();
            WakeAnimation();

            if (item.Minimized != null && (ModifierKeys & Keys.Control) == 0)
            {
                bool native = NativeWindowMenu.Show(item.Minimized, Handle, anchor);
                if (!native) ShowItemMenu(item, anchor, false);
                ContextShown(native ? "window" : "fallback");
                QueueRefresh();
                return;
            }

            List<WindowTask> windows = Live(item);
            WindowTask sample = item.Minimized ?? windows.FirstOrDefault();
            Pin pinned = item.Pin;
            if (pinned == null && sample != null)
                pinned = taskbarPins.FirstOrDefault(pin => String.Equals(pin.Key, sample.App.Key, StringComparison.OrdinalIgnoreCase));
            var ids = new List<string>();
            var names = new List<string>();
            if (pinned != null)
            {
                ids.Add(pinned.ShellId);
                ids.Add(pinned.Target);
                names.Add(pinned.Name);
            }
            if (sample != null)
            {
                ids.Add(sample.App.AppId);
                ids.Add(sample.App.Path);
                names.Add(sample.App.Name);
            }
            if (item.Minimized == null) names.Add(item.Name);
            IntPtr previousForeground = Windows.GetForegroundWindow();
            Task.Run(delegate
            {
                bool invoked = false;
                try
                {
                    using (var buttons = new NativeTaskbarButtons())
                    {
                        var linked = buttons.Match(location, ids, names);
                        if (stopping || request != System.Threading.Volatile.Read(ref contextRequest) ||
                            Windows.GetForegroundWindow() != previousForeground) return;
                        if (linked != null) invoked = NativeTaskbarButtons.ShowMenu(linked) == 0;
                    }
                }
                catch (Exception error) { Program.Record(error); }
                if (stopping || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (stopping || request != contextRequest) return;
                        if (invoked)
                        {
                            ContextShown("jump-list");
                            return;
                        }
                        if (previousForeground != Windows.GetForegroundWindow()) return;
                        Perform(delegate { ShowItemMenu(item, anchor, false); });
                        ContextShown("fallback");
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        partial void ContextShown(string kind);

        private void ActivateWindow(WindowTask window, bool toggle)
        {
            if (!IsLive(window)) { QueueRefresh(); return; }
            IntPtr handle = window.Handle;
            if (toggle && Windows.GetForegroundWindow() == handle && !Windows.IsIconic(handle))
            {
                Windows.ShowWindowAsync(handle, 6);
            }
            else
            {
                if (Windows.IsIconic(handle)) Windows.ShowWindowAsync(handle, 9);
                Windows.SetForegroundWindow(handle);
            }
            QueueRefresh();
        }

        private Point IconAnchor(DockItem item)
        {
            RectangleF icon = rail.PositionOf(item.Key);
            return new Point(band.X + (int)(icon.X + icon.Width / 2),
                band.Y + (int)(icon.IsEmpty ? rail.Plate.Top : Math.Min(icon.Top, rail.Plate.Top)));
        }

        private ContextMenuStrip CreateMenu()
        {
            return new ContextMenuStrip
            {
                Font = menuFont, ShowImageMargin = true,
                ForeColor = highContrast ? SystemColors.MenuText : Color.FromArgb(239, 247, 252),
                Renderer = highContrast ? (ToolStripRenderer)new ToolStripSystemRenderer() : new DockMenuRenderer()
            };
        }

        private void Add(ToolStripItemCollection into, string caption, Action action, bool check = false, Image icon = null)
        {
            var item = new ToolStripMenuItem(caption, icon) { Checked = check, AccessibleName = caption };
            item.Click += delegate { Perform(action); };
            into.Add(item);
        }

        private void ShowMenu(ContextMenuStrip menu, Point anchor, bool center, bool select)
        {
            if (openMenu != null) openMenu.Close();
            openMenu = menu;
            ResetHover();
            WakeAnimation();
            menu.Closed += delegate
            {
                if (openMenu == menu) openMenu = null;
                if (!stopping)
                {
                    BeginInvoke(new Action(menu.Dispose));
                    QueueRefresh();
                }
            };
            Size estimated = menu.GetPreferredSize(Size.Empty);
            Rectangle area = Screen.FromPoint(anchor).WorkingArea;
            int x = center ? anchor.X - estimated.Width / 2 : anchor.X;
            x = Math.Max(area.Left + 3, Math.Min(x, area.Right - estimated.Width - 4));
            int y = Math.Max(area.Top + 3, anchor.Y - estimated.Height - 7);
            menu.Show(new Point(x, y), ToolStripDropDownDirection.BelowRight);
            if (select && menu.Items.Count > 0) menu.Items[0].Select();
        }

        private void ShowSwitcher()
        {
            if (fullscreenHidden) return;
            var menu = CreateMenu();
            FillSwitcher(menu.Items, all);
            menu.Items.Add(new ToolStripSeparator());
            var commands = new ToolStripMenuItem(Ui.Text(UiMessage.Settings));
            FillSettings(commands.DropDownItems);
            menu.Items.Add(commands);
            Point where = new Point(band.X + band.Width / 2, band.Y + (int)rail.Plate.Top);
            ShowMenu(menu, where, true, true);
        }

        private void FillSwitcher(ToolStripItemCollection into, IEnumerable<DockItem> entries)
        {
            foreach (DockItem entry in entries)
            {
                List<WindowTask> live = Live(entry);
                if (entry.Minimized != null)
                {
                    WindowTask window = entry.Minimized;
                    Add(into, RestoreTitle(window), delegate { ActivateWindow(window, false); }, false, entry.Icon);
                }
                else if (live.Count > 1)
                {
                    var submenu = new ToolStripMenuItem(ShortTitle(entry.Name), entry.Icon);
                    FillWindows(submenu.DropDownItems, live);
                    into.Add(submenu);
                }
                else
                {
                    DockItem item = entry;
                    Add(into, ShortTitle(item.Name), delegate { InvokeItem(item); }, item.Active, item.Icon);
                }
            }
        }

        private static string ShortTitle(string title)
        {
            string text = (title ?? "").Replace("&", "&&").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            return text.Length > 72 ? text.Substring(0, 71) + "…" : text;
        }

        private static string RestoreTitle(WindowTask window)
        {
            return String.Format(Ui.Text(UiMessage.RestoreNamedWindow), ShortTitle(window.Title));
        }

        private void FillWindows(ToolStripItemCollection into, IEnumerable<WindowTask> windows)
        {
            foreach (WindowTask window in windows)
            {
                WindowTask entry = window;
                string label = entry.Minimized ? RestoreTitle(entry) : ShortTitle(entry.Title);
                Add(into, label, delegate { ActivateWindow(entry, false); }, entry.Handle == foreground);
            }
        }

        private void ShowItemMenu(DockItem item, Point where, bool switchOnly)
        {
            var menu = CreateMenu();
            if (item.Overflow) FillSwitcher(menu.Items, overflow);
            else if (item.Minimized != null)
            {
                WindowTask window = item.Minimized;
                Add(menu.Items, Ui.Text(UiMessage.RestoreWindow), delegate { ActivateWindow(window, false); });
                Add(menu.Items, Ui.Text(UiMessage.CloseWindow), delegate { if (IsLive(window)) Windows.PostMessage(window.Handle, Windows.WmClose, IntPtr.Zero, IntPtr.Zero); });
            }
            else
            {
                List<WindowTask> live = Live(item);
                FillWindows(menu.Items, live);
                if (!switchOnly)
                {
                    if (live.Count > 0) menu.Items.Add(new ToolStripSeparator());
                    Pin destination = item.Pin ?? (live.Count > 0 ? live[0].App.AsPin() : null);
                    if (destination != null) Add(menu.Items, Ui.Text(live.Count == 0 ? UiMessage.Open : UiMessage.OpenNewWindow), destination.Launch);
                    if (destination != null && item.Key != DockSettings.TaskViewKey)
                        Add(menu.Items, Ui.Text(UiMessage.ManagePins), Windows.OpenStart);
                    if (live.Count == 1)
                    {
                        WindowTask window = live[0];
                        if (!window.Minimized) Add(menu.Items, Ui.Text(UiMessage.MinimizeWindow), delegate { if (IsLive(window)) Windows.ShowWindowAsync(window.Handle, 6); });
                        Add(menu.Items, Ui.Text(UiMessage.CloseWindow), delegate { if (IsLive(window)) Windows.PostMessage(window.Handle, Windows.WmClose, IntPtr.Zero, IntPtr.Zero); });
                    }
                }
            }
            if (!switchOnly)
            {
                if (menu.Items.Count > 0) menu.Items.Add(new ToolStripSeparator());
                var sub = new ToolStripMenuItem(Ui.Text(UiMessage.Settings));
                FillSettings(sub.DropDownItems);
                menu.Items.Add(sub);
            }
            ShowMenu(menu, where, switchOnly, switchOnly);
        }

        private void ShowSettings(Point where, bool aboveDock)
        {
            var menu = CreateMenu();
            FillSettings(menu.Items);
            if (aboveDock) where.Y = band.Y + (int)rail.Plate.Top;
            ShowMenu(menu, where, aboveDock, false);
        }

        private void FillSettings(ToolStripItemCollection into)
        {
            Add(into, Ui.Text(UiMessage.ManagePins), Windows.OpenStart);
            var language = new ToolStripMenuItem(Ui.Text(UiMessage.Language));
            Add(language.DropDownItems, Ui.Text(UiMessage.SystemLanguage),
                delegate { Change(delegate { settings.Language = null; }); }, settings.Language == null);
            language.DropDownItems.Add(new ToolStripSeparator());
            foreach (LanguageChoice choice in Ui.Languages)
            {
                string code = choice.Code;
                Add(language.DropDownItems, choice.NativeName,
                    delegate { Change(delegate { settings.Language = code; }); }, settings.Language == code);
            }
            into.Add(language);
            var scale = new ToolStripMenuItem(Ui.Text(UiMessage.IconSize));
            Add(scale.DropDownItems, Ui.Text(UiMessage.Small), delegate { Change(delegate { settings.IconSize = 36; }); }, settings.IconSize == 36);
            Add(scale.DropDownItems, Ui.Text(UiMessage.Standard), delegate { Change(delegate { settings.IconSize = 44; }); }, settings.IconSize == 44);
            Add(scale.DropDownItems, Ui.Text(UiMessage.Large), delegate { Change(delegate { settings.IconSize = 52; }); }, settings.IconSize == 52);
            into.Add(scale);
            var motion = new ToolStripMenuItem(Ui.Text(UiMessage.Animation));
            Add(motion.DropDownItems, Ui.Text(UiMessage.Standard), delegate { Change(delegate { settings.Motion = "full"; }); }, settings.Motion == "full");
            Add(motion.DropDownItems, Ui.Text(UiMessage.PowerSaving), delegate { Change(delegate { settings.Motion = "eco"; }); }, settings.Motion == "eco");
            Add(motion.DropDownItems, Ui.Text(UiMessage.ReducedMotion), delegate { Change(delegate { settings.Motion = "off"; }); }, settings.Motion == "off");
            into.Add(motion);
            var screens = Screen.AllScreens;
            if (screens.Length > 1)
            {
                var display = new ToolStripMenuItem(Ui.Text(UiMessage.Display));
                Add(display.DropDownItems, Ui.Text(UiMessage.PrimaryDisplay), delegate { Change(delegate { settings.Monitor = null; }); }, String.IsNullOrEmpty(settings.Monitor));
                foreach (Screen screen in screens)
                {
                    Screen selected = screen;
                    string name = screen.DeviceName.Replace(@"\\.\DISPLAY", Ui.Text(UiMessage.DisplayPrefix));
                    string label = String.Format("{0} ({1} × {2})", name, screen.Bounds.Width, screen.Bounds.Height);
                    Add(display.DropDownItems, label, delegate { Change(delegate { settings.Monitor = selected.DeviceName; }); }, settings.Monitor == selected.DeviceName);
                }
                into.Add(display);
            }
            into.Add(new ToolStripSeparator());
            Add(into, Ui.Text(UiMessage.SeparateMinimized), delegate { Change(delegate { settings.SeparateMinimized = !settings.SeparateMinimized; }); }, settings.SeparateMinimized);
            Add(into, Ui.Text(UiMessage.CompactMaximized),
                delegate { Change(delegate { settings.CompactForLargeWindows = !settings.CompactForLargeWindows; }); },
                settings.CompactForLargeWindows);
            Add(into, Ui.Text(UiMessage.HideFullscreen),
                delegate { Change(delegate { settings.HideForFullscreen = !settings.HideForFullscreen; }); },
                settings.HideForFullscreen);
            bool startup = Startup.Enabled();
            Add(into, Ui.Text(UiMessage.StartAtSignIn), delegate { Startup.SetEnabled(!startup); }, startup);
            into.Add(new ToolStripSeparator());
            var back = new ToolStripMenuItem(Ui.Text(UiMessage.RestoreTaskbar))
            {
                ShortcutKeyDisplayString = closeHotkey ? "Ctrl+Alt+F12" : ""
            };
            back.Click += delegate { Perform(Close); };
            into.Add(back);
        }

        private void Change(Action change)
        {
            change();
            try { settings.Save(); }
            catch
            {
                settings = DockSettings.Load();
                throw;
            }
            if (Ui.UseLanguage(settings.Language))
            {
                Text = Ui.Product;
                catalog.InvalidateAppNames();
                taskbarPins = TaskbarPins.Read();
            }
            ConfigureDisplay();
            Reconcile(true);
        }

        private void Perform(Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                Program.Record(ex);
                MessageBox.Show(Ui.Text(UiMessage.OperationFailed) + "\n\n" + ex.Message,
                    Ui.Product, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0021)
            {
                m.Result = new IntPtr(3);
                return;
            }
            if (m.Msg == 0x0084 && initialized)
            {
                long raw = m.LParam.ToInt64();
                var point = new Point((short)(raw & 0xffff) - band.X, (short)((raw >> 16) & 0xffff) - band.Y);
                m.Result = new IntPtr(rail.Intercepts(point) ? 1 : -1);
                return;
            }
            if (m.Msg == 0x0312 && m.WParam.ToInt32() == 1)
            {
                ShowSwitcher();
                return;
            }
            if (m.Msg == 0x0312 && m.WParam.ToInt32() == 2)
            {
                Close();
                return;
            }
            if (initialized && m.Msg == taskbarCreated)
            {
                replacement.Refresh();
                QueuePinRefresh();
                displayDirty = true;
                delayed.Stop();
                delayed.Start();
            }
            if (initialized && (m.Msg == 0x007E || m.Msg == 0x02E0 || m.Msg == 0x001A || m.Msg == 0x031A || m.Msg == 0x0320))
            {
                displayDirty = true;
                if (m.Msg == 0x001A)
                {
                    string area = m.LParam == IntPtr.Zero ? null : System.Runtime.InteropServices.Marshal.PtrToStringUni(m.LParam);
                    wallpaperDirty |= m.WParam.ToInt64() == 0x14 || String.Equals(area, "Desktop", StringComparison.OrdinalIgnoreCase);
                }
                QueueRefresh();
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            stopping = true;
            Hide();
            replacement.Dispose();
            catalog.Dispose();
            pinSource.Dispose();
            thumbnails.Dispose();
            if (hotkey) Windows.UnregisterHotKey(Handle, 1);
            if (closeHotkey) Windows.UnregisterHotKey(Handle, 2);
            if (openMenu != null) openMenu.Dispose();
            animation.Dispose();
            refresh.Dispose();
            delayed.Dispose();
            fallback.Dispose();
            fullscreenCheck.Dispose();
            tooltip.Dispose();
            pinRefresh.Dispose();
            menuFont.Dispose();
            rail.Dispose();
            icons.Dispose();
            if (surface != null) surface.Dispose();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) replacement.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class DockMenuRenderer : ToolStripProfessionalRenderer
    {
        internal DockMenuRenderer() : base(new MenuColors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Color.FromArgb(239, 247, 252) : Color.FromArgb(158, 174, 188);
            base.OnRenderItemText(e);
        }

        private sealed class MenuColors : ProfessionalColorTable
        {
            private static readonly Color Ink = Color.FromArgb(26, 35, 48);
            private static readonly Color Highlight = Color.FromArgb(55, 77, 98);
            public override Color ToolStripDropDownBackground { get { return Ink; } }
            public override Color ImageMarginGradientBegin { get { return Ink; } }
            public override Color ImageMarginGradientMiddle { get { return Ink; } }
            public override Color ImageMarginGradientEnd { get { return Ink; } }
            public override Color MenuItemSelected { get { return Highlight; } }
            public override Color MenuItemBorder { get { return Highlight; } }
            public override Color MenuBorder { get { return Color.FromArgb(98, 123, 148); } }
            public override Color SeparatorDark { get { return Color.FromArgb(65, 85, 103); } }
            public override Color SeparatorLight { get { return Ink; } }
            public override Color CheckBackground { get { return Highlight; } }
            public override Color CheckSelectedBackground { get { return Highlight; } }
        }
    }
}
