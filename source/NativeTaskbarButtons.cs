using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;

namespace AuroraDock
{
    internal sealed class NativeTaskbarButtons : IDisposable
    {
        private const string ButtonClass = "Taskbar.TaskListButtonAutomationPeer";
        private static readonly Guid AutomationClass = new Guid("E22AD333-B25F-460C-83D0-0581107395C9");
        private static readonly Guid AutomationInterface = new Guid("30CBE57D-D9D0-452A-AB13-7AC5AC4825EE");
        private static readonly Guid TimeoutInterface = new Guid("34723AFF-0C9D-49D0-9896-7AB52DF8CD8A");
        private static readonly Guid ContextInterface = new Guid("8471DF34-AEE0-4A01-A7DE-7DB9AF12C296");

        private static class Slot
        {
            // UIAutomationCore type library, IUIAutomationClient interfaces.
            internal const int FromWindow = 6, TrueCondition = 21;
            internal const int FindAll = 6, Name = 23, AutomationId = 29, ClassName = 30, Bounds = 43;
            internal const int Length = 3, GetElement = 4;
            internal const int ConnectionTimeout = 61, TransactionTimeout = 63;
            internal const int ShowContextMenu = 91;
        }

        [DllImport("ole32")] private static extern int CoInitializeEx(IntPtr reserved, uint flags);
        [DllImport("ole32")] private static extern void CoUninitialize();
        [DllImport("ole32")] private static extern int CoCreateInstance(ref Guid cls, IntPtr outer, uint context, ref Guid iid, out IntPtr instance);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int FromWindow(IntPtr self, IntPtr hwnd, out IntPtr element);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int ObjectOut(IntPtr self, out IntPtr value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Find(IntPtr self, int scope, IntPtr condition, out IntPtr entries);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int IntegerOut(IntPtr self, out int value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int SetTimeout(IntPtr self, uint value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int ElementAt(IntPtr self, int index, out IntPtr element);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int RectOut(IntPtr self, out Windows.Rect bounds);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Perform(IntPtr self);

        internal sealed class Button
        {
            internal IntPtr Bar, Element;
            internal Rectangle Bounds;
            internal string Id, Name;
        }

        private readonly List<Button> buttons = new List<Button>();
        private readonly int init;
        private IntPtr automation;
        private IntPtr condition;

        internal NativeTaskbarButtons()
        {
            init = CoInitializeEx(IntPtr.Zero, 0);
            Guid cls = AutomationClass, iid = AutomationInterface;
            if (CoCreateInstance(ref cls, IntPtr.Zero, 1, ref iid, out automation) != 0 || automation == IntPtr.Zero) return;
            Guid timeout = TimeoutInterface;
            IntPtr configurable;
            if (Marshal.QueryInterface(automation, ref timeout, out configurable) == 0)
            {
                try
                {
                    Method<SetTimeout>(configurable, Slot.ConnectionTimeout)(configurable, 450);
                    Method<SetTimeout>(configurable, Slot.TransactionTimeout)(configurable, 700);
                }
                finally { Marshal.Release(configurable); }
            }
            Method<ObjectOut>(automation, Slot.TrueCondition)(automation, out condition);
        }

        internal List<Button> Read(Point near)
        {
            if (automation == IntPtr.Zero || condition == IntPtr.Zero) return buttons;
            var bars = new List<IntPtr>();
            Windows.EnumWindows(delegate(IntPtr hwnd, IntPtr ignored)
            {
                if (TaskbarReplacement.IsBar(Windows.ClassName(hwnd)) && Windows.IsWindowVisible(hwnd)) bars.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            foreach (IntPtr hwnd in bars.OrderBy(bar => Distance(bar, near))) ReadBar(hwnd);
            return buttons;
        }

        private static long Distance(IntPtr bar, Point near)
        {
            Windows.Rect r;
            if (!Windows.GetWindowRect(bar, out r)) return Int64.MaxValue;
            long dx = Math.Max(0, Math.Max(r.Left - near.X, near.X - r.Right));
            long dy = Math.Max(0, Math.Max(r.Top - near.Y, near.Y - r.Bottom));
            return dx * dx + dy * dy;
        }

        private void ReadBar(IntPtr hwnd)
        {
            IntPtr host;
            if (Method<FromWindow>(automation, Slot.FromWindow)(automation, hwnd, out host) != 0 || host == IntPtr.Zero) return;
            try
            {
                IntPtr results;
                if (Method<Find>(host, Slot.FindAll)(host, 4, condition, out results) != 0 || results == IntPtr.Zero) return;
                try
                {
                    int count;
                    if (Method<IntegerOut>(results, Slot.Length)(results, out count) != 0) return;
                    for (int i = 0; i < Math.Min(count, 512); i++)
                    {
                        IntPtr entry;
                        if (Method<ElementAt>(results, Slot.GetElement)(results, i, out entry) != 0 || entry == IntPtr.Zero) continue;
                        bool retained = false;
                        try
                        {
                            if (ReadText(entry, Slot.ClassName) != ButtonClass) continue;
                            Windows.Rect box;
                            if (Method<RectOut>(entry, Slot.Bounds)(entry, out box) != 0 || box.Area.IsEmpty) continue;
                            string id = ReadText(entry, Slot.AutomationId);
                            const string prefix = "Appid: ";
                            if (!id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                            buttons.Add(new Button
                            {
                                Bar = hwnd, Element = entry, Bounds = box.Area,
                                Id = id.Substring(prefix.Length), Name = ReadText(entry, Slot.Name)
                            });
                            retained = true;
                        }
                        finally { if (!retained) Marshal.Release(entry); }
                    }
                }
                finally { Marshal.Release(results); }
            }
            finally { Marshal.Release(host); }
        }

        internal static int ShowMenu(Button button)
        {
            Guid iid = ContextInterface;
            IntPtr context;
            int result = Marshal.QueryInterface(button.Element, ref iid, out context);
            if (result != 0 || context == IntPtr.Zero) return result;
            try { return Method<Perform>(context, Slot.ShowContextMenu)(context); }
            finally { Marshal.Release(context); }
        }

        internal Button Match(Point near, IEnumerable<string> shellIds, IEnumerable<string> displayNames)
        {
            var ids = new HashSet<string>(shellIds.Where(id => !String.IsNullOrWhiteSpace(id)), StringComparer.OrdinalIgnoreCase);
            string[] names = displayNames.Where(name => !String.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var candidates = Read(near);
            Button appId = candidates.FirstOrDefault(button => ids.Contains(button.Id));
            if (appId != null) return appId;
            foreach (var group in candidates.GroupBy(button => button.Bar))
            {
                var nameMatches = group.Where(button => names.Any(name => button.Name.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                    button.Name.StartsWith(name + " - ", StringComparison.OrdinalIgnoreCase))).ToArray();
                if (nameMatches.Length == 1) return nameMatches[0];
                if (nameMatches.Length > 1 && nameMatches.All(button =>
                    String.Equals(button.Id, nameMatches[0].Id, StringComparison.OrdinalIgnoreCase))) return nameMatches[0];
            }
            return null;
        }

        private static string ReadText(IntPtr element, int member)
        {
            IntPtr text = IntPtr.Zero;
            try
            {
                return Method<ObjectOut>(element, member)(element, out text) == 0 && text != IntPtr.Zero ?
                    Marshal.PtrToStringBSTR(text) : "";
            }
            finally { if (text != IntPtr.Zero) Marshal.FreeBSTR(text); }
        }

        private static T Method<T>(IntPtr pointer, int member) where T : class
        {
            IntPtr vtable = Marshal.ReadIntPtr(pointer);
            IntPtr proc = Marshal.ReadIntPtr(vtable, member * IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(proc, typeof(T));
        }

        public void Dispose()
        {
            foreach (Button button in buttons) Marshal.Release(button.Element);
            buttons.Clear();
            if (condition != IntPtr.Zero) Marshal.Release(condition);
            if (automation != IntPtr.Zero) Marshal.Release(automation);
            if (init >= 0) CoUninitialize();
        }
    }
}
