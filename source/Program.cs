using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("AuroraDock")]
[assembly: AssemblyDescription("A floating glass dock for the Windows desktop")]
[assembly: AssemblyProduct("AuroraDock")]
[assembly: AssemblyVersion("1.4.0.0")]
[assembly: AssemblyFileVersion("1.4.0.0")]

namespace AuroraDock
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool firstInstance;
            using (var instance = new Mutex(true, @"Local\AuroraDock.Desktop.5FC60673", out firstInstance))
            {
                if (!firstInstance) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                try
                {
                    var settings = DockSettings.Load();
                    Ui.UseLanguage(settings.Language);
#if DOCK_TEST
                    if (DockForm.TryRunQualityCheck(args, settings)) return;
#endif
                    settings.SaveFirstRun();
                    using (var dock = new DockForm(settings)) Application.Run(dock);
                }
                catch (Exception ex)
                {
                    Record(ex);
                    MessageBox.Show(Ui.Text(UiMessage.StartupFailed) + "\n\n" + ex.Message,
                        Ui.Product, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        internal static void Record(Exception error)
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log");
            try
            {
                bool append = !File.Exists(path) || new FileInfo(path).Length < 131072;
                using (var writer = new StreamWriter(path, append, new UTF8Encoding(false)))
                    writer.WriteLine("{0:O} {1}", DateTimeOffset.Now, error);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
