using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AuroraDock
{
    [DataContract]
    internal sealed class Pin
    {
        [DataMember] public string Key;
        [DataMember] public string Name;
        [DataMember] public string Command;
        [DataMember(EmitDefaultValue = false)] public string Target;
        [DataMember(EmitDefaultValue = false)] public string Arguments;
        [DataMember(EmitDefaultValue = false)] public string WorkingDirectory;
        [DataMember(EmitDefaultValue = false)] public string PackageFullName;
        internal string ShellId;

        internal static Pin Choose(string path, bool useShortcut)
        {
            var pin = new Pin
            {
                Name = Path.GetFileNameWithoutExtension(path),
                Command = path,
                Target = path,
                Key = WindowCatalog.PathKey(path)
            };
            if (!String.Equals(Path.GetExtension(path), ".lnk", StringComparison.OrdinalIgnoreCase)) return pin;

            object shell = null;
            object link = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                link = ((dynamic)shell).CreateShortcut(path);
                var shortcut = (dynamic)link;
                string target = shortcut.TargetPath;
                if (String.IsNullOrWhiteSpace(target) || !Path.IsPathRooted(target) || target.StartsWith(@"\\", StringComparison.Ordinal))
                    return useShortcut ? pin : null;

                pin.Target = target;
                pin.Key = WindowCatalog.PathKey(target);
                pin.Arguments = shortcut.Arguments;
                pin.WorkingDirectory = shortcut.WorkingDirectory;
                pin.Command = useShortcut ? path : target;
            }
            catch (COMException)
            {
                if (!useShortcut) return null;
            }
            finally
            {
                if (link != null) Marshal.FinalReleaseComObject(link);
                if (shell != null) Marshal.FinalReleaseComObject(shell);
            }
            return pin;
        }

        internal void Launch()
        {
            if (Command == DockSettings.StartKey)
            {
                Windows.OpenStart();
                return;
            }
            if (Command == DockSettings.TaskViewKey)
            {
                Windows.ShellShortcut(Keys.Tab);
                return;
            }

            string command = Command;
            if (String.Equals(Path.GetExtension(Command), ".lnk", StringComparison.OrdinalIgnoreCase) &&
                !File.Exists(Command) && !String.IsNullOrWhiteSpace(Target)) command = Target;

            var info = new ProcessStartInfo(command) { UseShellExecute = true };
            if (String.Equals(command, Target, StringComparison.OrdinalIgnoreCase))
            {
                info.Arguments = Arguments ?? "";
                if (!String.IsNullOrEmpty(WorkingDirectory) && Directory.Exists(WorkingDirectory))
                    info.WorkingDirectory = WorkingDirectory;
            }
            using (Process.Start(info)) { }
        }
    }

    [DataContract]
    internal sealed class DockSettings
    {
        internal const string StartKey = "dock:start";
        internal const string TaskViewKey = "dock:task-view";
        private static readonly string Location = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");
        private static readonly DataContractJsonSerializer Serializer = new DataContractJsonSerializer(typeof(DockSettings));

        [DataMember] public int IconSize;
        [DataMember] public string Motion;
        [DataMember] public string Monitor;
        [DataMember(EmitDefaultValue = false)] public string Language;
        [DataMember] public bool SeparateMinimized;
        [DataMember] public bool CompactForLargeWindows;
        [DataMember] public bool HideForFullscreen;

        [OnDeserializing]
        private void Init(StreamingContext context)
        {
            IconSize = 44;
            Motion = "full";
            SeparateMinimized = true;
            CompactForLargeWindows = true;
            HideForFullscreen = true;
        }

        internal static DockSettings Load()
        {
            foreach (string path in new[] { Location, Location + ".bak" })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    using (var stream = File.OpenRead(path))
                    {
                        var settings = (DockSettings)Serializer.ReadObject(stream);
                        if (settings == null) continue;
                        if (settings.IconSize != 36 && settings.IconSize != 44 && settings.IconSize != 52) settings.IconSize = 44;
                        if (settings.Motion != "full" && settings.Motion != "eco" && settings.Motion != "off") settings.Motion = "full";
                        settings.Language = Ui.NormalizeLanguage(settings.Language);
                        return settings;
                    }
                }
                catch (IOException ex) { Program.Record(ex); }
                catch (SerializationException ex) { Program.Record(ex); }
                catch (UnauthorizedAccessException ex) { Program.Record(ex); }
            }

            var defaults = new DockSettings();
            defaults.Init(default(StreamingContext));
            return defaults;
        }

        internal void Save()
        {
            string pending = Location + ".new";
            using (var stream = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                Serializer.WriteObject(stream, this);
                stream.Flush(true);
            }
            if (File.Exists(Location)) File.Replace(pending, Location, Location + ".bak", true);
            else File.Move(pending, Location);
        }

        internal void SaveFirstRun()
        {
            if (File.Exists(Location)) return;
            try { Save(); }
            catch (Exception ex) { Program.Record(ex); }
        }
    }

    internal static class Startup
    {
        private const string LinkName = "AuroraDock.lnk";
        private const string Approval = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";
        private static string LinkPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), LinkName); }
        }

        internal static bool Enabled()
        {
            if (!OwnsShortcut()) return false;
            using (var key = Registry.CurrentUser.OpenSubKey(Approval))
            {
                byte[] data = key == null ? null : key.GetValue(LinkName) as byte[];
                return data == null || data.Length == 0 || (data[0] & 1) == 0;
            }
        }

        internal static void SetEnabled(bool enabled)
        {
            if (!enabled)
            {
                if (OwnsShortcut()) File.Delete(LinkPath);
                return;
            }

            object shell = null;
            object link = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                link = ((dynamic)shell).CreateShortcut(LinkPath);
                var shortcut = (dynamic)link;
                shortcut.TargetPath = Application.ExecutablePath;
                shortcut.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                shortcut.Description = Ui.Product;
                shortcut.Save();
                using (var key = Registry.CurrentUser.OpenSubKey(Approval, true))
                {
                    if (key != null) key.DeleteValue(LinkName, false);
                }
            }
            finally
            {
                if (link != null) Marshal.FinalReleaseComObject(link);
                if (shell != null) Marshal.FinalReleaseComObject(shell);
            }
        }

        private static bool OwnsShortcut()
        {
            if (!File.Exists(LinkPath)) return false;
            object shell = null;
            object link = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                link = ((dynamic)shell).CreateShortcut(LinkPath);
                return String.Equals((string)((dynamic)link).TargetPath, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
            }
            catch (COMException) { return false; }
            finally
            {
                if (link != null) Marshal.FinalReleaseComObject(link);
                if (shell != null) Marshal.FinalReleaseComObject(shell);
            }
        }
    }
}
