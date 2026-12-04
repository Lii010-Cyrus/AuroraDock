using System.Globalization;

namespace AuroraDock
{
    internal static class Ui
    {
        private static readonly bool Chinese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";

        internal static string Text(string chinese, string english)
        {
            return Chinese ? chinese : english;
        }

        internal static string Product { get { return Text("流光 Dock", "AuroraDock"); } }
    }
}
