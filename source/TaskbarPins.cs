using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace AuroraDock
{
    internal sealed class TaskbarPins : IDisposable
    {
        private const string Taskband = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband";
        private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
        private static readonly Guid PinListClass = new Guid("90AA3A4E-1CBA-4233-B8BB-535773D48449");
        private readonly Action changed;
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private readonly AutoResetEvent signal = new AutoResetEvent(false);
        private FileSystemWatcher shortcuts;
        private Thread thread;

        // Explorer exposes its ordered list as shell item IDs. This interface is
        // only used for enumeration, with a local shortcut fallback on older shells.
        [ComImport, Guid("0DD79AE2-D156-45D4-9EEB-3B549769E940"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface OrderedList
        {
            [PreserveSig] int EnumObjects(out FullItemList items);
        }

        [ComImport, Guid("D0191542-7954-4908-BC06-B2360BBE45BA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface FullItemList
        {
            [PreserveSig] int Next(uint count, out IntPtr item, out uint received);
        }

        [DllImport("shell32")]
        private static extern int SHGetNameFromIDList(IntPtr item, uint displayType, out IntPtr name);
        [DllImport("shell32")]
        private static extern int SHGetPropertyStoreFromIDList(IntPtr item, int flags, ref Guid iid, out Windows.PropertyStore store);
        [DllImport("advapi32")]
        private static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key, bool watchSubtree, uint filter,
            SafeWaitHandle signal, bool async);

        internal TaskbarPins(Action onChanged) { changed = onChanged; }

        internal void Watch()
        {
            if (Directory.Exists(Folder))
            {
                try
                {
                    shortcuts = new FileSystemWatcher(Folder, "*.lnk");
                    shortcuts.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite;
                    shortcuts.Created += ShortcutChanged;
                    shortcuts.Changed += ShortcutChanged;
                    shortcuts.Deleted += ShortcutChanged;
                    shortcuts.Renamed += ShortcutChanged;
                    shortcuts.EnableRaisingEvents = true;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            thread = new Thread(WatchRegistry) { IsBackground = true, Name = "Windows taskbar pin notifications" };
            thread.Start();
        }

        private void ShortcutChanged(object sender, FileSystemEventArgs e) { changed(); }

        private void WatchRegistry()
        {
            try
            {
                while (!stop.WaitOne(0))
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(Taskband))
                    {
                        if (key != null)
                        {
                            while (RegNotifyChangeKeyValue(key.Handle, false, 0x10000004, signal.SafeWaitHandle, true) == 0)
                            {
                                if (WaitHandle.WaitAny(new WaitHandle[] { stop, signal }) == 0) return;
                                changed();
                            }
                        }
                    }
                    if (stop.WaitOne(5000)) return;
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
        }

        internal static List<Pin> Read()
        {
            List<Pin> ordered;
            if (TryOrderedList(out ordered)) return ordered;
            var shortcuts = new List<Pin>();
            if (!Directory.Exists(Folder)) return shortcuts;
            try
            {
                string[] names = Directory.GetFiles(Folder, "*.lnk");
                byte[] favorites = null;
                using (var key = Registry.CurrentUser.OpenSubKey(Taskband))
                    if (key != null) favorites = key.GetValue("Favorites") as byte[];
                string even = favorites == null ? "" : Encoding.Unicode.GetString(favorites);
                string odd = favorites == null || favorites.Length < 4 ? "" : Encoding.Unicode.GetString(favorites, 1, favorites.Length - 1);
                foreach (string path in names.OrderBy(p => PositionIn(even, odd, Path.GetFileName(p))))
                {
                    Pin pin = Pin.Choose(path, true);
                    if (pin != null) shortcuts.Add(pin);
                }
            }
            catch (IOException ex) { Program.Record(ex); }
            catch (UnauthorizedAccessException ex) { Program.Record(ex); }
            return Distinct(shortcuts);
        }

        private static int PositionIn(string even, string odd, string name)
        {
            int a = even.IndexOf(name, StringComparison.OrdinalIgnoreCase);
            int b = odd.IndexOf(name, StringComparison.OrdinalIgnoreCase);
            if (a < 0 && b < 0) return Int32.MaxValue;
            return Math.Min(a < 0 ? Int32.MaxValue : 2 * a, b < 0 ? Int32.MaxValue : 2 * b + 1);
        }

        private static bool TryOrderedList(out List<Pin> pins)
        {
            pins = new List<Pin>();
            object service = null;
            FullItemList entries = null;
            int found = 0;
            try
            {
                service = Activator.CreateInstance(Type.GetTypeFromCLSID(PinListClass));
                var ordered = service as OrderedList;
                if (ordered == null || ordered.EnumObjects(out entries) != 0 || entries == null) return false;
                while (found < 2048)
                {
                    uint received;
                    IntPtr item;
                    if (entries.Next(1, out item, out received) != 0 || received != 1 || item == IntPtr.Zero) break;
                    found++;
                    try
                    {
                        Pin pin = ReadItem(item);
                        if (pin != null) pins.Add(pin);
                    }
                    finally { Marshal.FreeCoTaskMem(item); }
                }
                pins = Distinct(pins);
                return found == 0 || pins.Count != 0;
            }
            catch (COMException) { return false; }
            catch (InvalidCastException) { return false; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            finally
            {
                if (entries != null) Marshal.FinalReleaseComObject(entries);
                if (service != null) Marshal.FinalReleaseComObject(service);
            }
        }

        private static Pin ReadItem(IntPtr item)
        {
            string file = ItemName(item, 0x80058000);
            string display = ItemName(item, 0);
            string appId = ItemAppId(item);
            if (!String.IsNullOrWhiteSpace(file) && !file.StartsWith(@"\\", StringComparison.Ordinal) &&
                (String.Equals(Path.GetExtension(file), ".lnk", StringComparison.OrdinalIgnoreCase) || File.Exists(file)))
            {
                Pin pin = Pin.Choose(file, true);
                pin.ShellId = appId;
                if (!String.IsNullOrWhiteSpace(display)) pin.Name = display;
                if (String.Equals(Path.GetFileName(pin.Target), "explorer.exe", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(appId, "Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase) ||
                    Ui.IsFileExplorerName(Path.GetFileNameWithoutExtension(file)) || Ui.IsFileExplorerName(pin.Name))
                {
                    pin.Name = Ui.Text(UiMessage.FileExplorer);
                    pin.ShellId = "Microsoft.Windows.Explorer";
                    pin.Target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                    pin.Key = WindowCatalog.PathKey(pin.Target);
                }
                return pin;
            }

            string parsing = ItemName(item, 0x80028000);
            if (String.IsNullOrWhiteSpace(appId) && !String.IsNullOrEmpty(parsing))
            {
                string leaf = parsing.Substring(parsing.LastIndexOf('\\') + 1);
                if (leaf.Contains("!") && !leaf.Contains(":")) appId = leaf;
            }
            if (String.IsNullOrWhiteSpace(display)) display = appId;
            if (String.IsNullOrWhiteSpace(display) || String.IsNullOrWhiteSpace(appId)) return null;
            return new Pin { Key = "app:" + appId, Name = display, Command = IconAssets.AppsFolder + appId, ShellId = appId };
        }

        private static string ItemName(IntPtr item, uint type)
        {
            IntPtr value;
            if (SHGetNameFromIDList(item, type, out value) != 0 || value == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(value); }
            finally { Marshal.FreeCoTaskMem(value); }
        }

        private static string ItemAppId(IntPtr item)
        {
            Windows.PropertyStore store;
            Guid iid = typeof(Windows.PropertyStore).GUID;
            if (SHGetPropertyStoreFromIDList(item, 0, ref iid, out store) != 0 || store == null) return null;
            try { return Windows.ReadAppId(store); }
            finally { Marshal.FinalReleaseComObject(store); }
        }

        private static List<Pin> Distinct(IEnumerable<Pin> pins)
        {
            return pins.GroupBy(p => p.Key, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        }

        public void Dispose()
        {
            if (shortcuts != null) shortcuts.Dispose();
            stop.Set();
            if (thread == null || thread.Join(600))
            {
                signal.Dispose();
                stop.Dispose();
            }
        }
    }
}
