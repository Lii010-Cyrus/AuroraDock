using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace AuroraDock
{
    internal static class IconAssets
    {
        internal const string AppsFolder = "shell:AppsFolder\\";
        private static readonly Regex SizeQualifier = new Regex(@"\.targetsize-(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static string PackageForProcess(IntPtr process)
        {
            uint length = 0;
            if (Windows.GetPackageFullName(process, ref length, null) != 122 || length == 0 || length > 512) return null;
            var name = new StringBuilder((int)length);
            return Windows.GetPackageFullName(process, ref length, name) == 0 ? name.ToString() : null;
        }

        internal static Bitmap ReadPackageLogo(string fullName, string appId)
        {
            int separator = appId.IndexOf('!');
            if (separator < 0 || separator + 1 == appId.Length) return null;
            string installPath = PackagePath(fullName) ?? PackagePath(CurrentPackage(appId.Substring(0, separator)));
            if (installPath == null) return null;
            string root = installPath.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return ReadManifestAsset(root, appId.Substring(separator + 1));
        }

        private static string PackagePath(string fullName)
        {
            if (String.IsNullOrWhiteSpace(fullName)) return null;
            uint length = 0;
            if (Windows.GetPackagePathByFullName(fullName, ref length, null) != 122 || length == 0 || length > 4096) return null;
            var folder = new StringBuilder((int)length);
            if (Windows.GetPackagePathByFullName(fullName, ref length, folder) != 0) return null;
            return folder.ToString();
        }

        private static string CurrentPackage(string family)
        {
            uint count = 0, characters = 0;
            if (Windows.GetPackagesByPackageFamily(family, ref count, IntPtr.Zero, ref characters, IntPtr.Zero) != 122 ||
                count == 0 || count > 128 || characters == 0 || characters > 65536) return null;
            IntPtr names = Marshal.AllocHGlobal((int)count * IntPtr.Size);
            IntPtr text = Marshal.AllocHGlobal((int)characters * sizeof(char));
            try
            {
                if (Windows.GetPackagesByPackageFamily(family, ref count, names, ref characters, text) != 0) return null;
                Version latest = new Version(0, 0);
                string selected = null;
                for (int i = 0; i < count; i++)
                {
                    string fullName = Marshal.PtrToStringUni(Marshal.ReadIntPtr(names, i * IntPtr.Size));
                    if (String.IsNullOrEmpty(fullName)) continue;
                    string[] parts = fullName.Split('_');
                    Version version;
                    if (parts.Length != 5 || parts[3].Length != 0 || !Version.TryParse(parts[1], out version) || version < latest) continue;
                    selected = fullName;
                    latest = version;
                }
                return selected;
            }
            finally
            {
                Marshal.FreeHGlobal(text);
                Marshal.FreeHGlobal(names);
            }
        }

        private static Bitmap ReadManifestAsset(string root, string application)
        {
            try
            {
                string logo = ManifestLogo(Path.Combine(root, "AppxManifest.xml"), application);
                if (String.IsNullOrWhiteSpace(logo)) return null;
                string path = Path.GetFullPath(Path.Combine(root, logo));
                if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;
                string stem = Path.GetFileNameWithoutExtension(path);
                string extension = Path.GetExtension(path);
                var variations = Directory.EnumerateFiles(Path.GetDirectoryName(path), stem + "*" + extension)
                    .Where(p =>
                    {
                        string name = Path.GetFileNameWithoutExtension(p);
                        return name.Equals(stem, StringComparison.OrdinalIgnoreCase) ||
                            name.StartsWith(stem + ".", StringComparison.OrdinalIgnoreCase);
                    }).OrderByDescending(AssetRank);
                foreach (string asset in variations)
                {
                    Bitmap image = ReadLogoFile(asset);
                    if (image != null) return image;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (XmlException) { }
            return null;
        }

        private static string ManifestLogo(string file, string appId)
        {
            var readerOptions = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            var manifest = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(file, readerOptions)) manifest.Load(reader);
            foreach (XmlElement application in manifest.SelectNodes("//*[local-name()='Application']"))
            {
                if (!String.Equals(application.GetAttribute("Id"), appId, StringComparison.OrdinalIgnoreCase)) continue;
                var visual = application.SelectSingleNode("./*[local-name()='VisualElements']") as XmlElement;
                return visual == null ? null : visual.GetAttribute("Square44x44Logo");
            }
            return null;
        }

        private static int AssetRank(string filename)
        {
            string name = Path.GetFileNameWithoutExtension(filename);
            Match targetSize = SizeQualifier.Match(name);
            int size;
            if (!Int32.TryParse(targetSize.Groups[1].Value, out size)) size = 44;
            int resolution = Math.Min(size, 128);
            if (name.IndexOf("altform-unplated", StringComparison.OrdinalIgnoreCase) >= 0) return 1000 + resolution;
            if (name.IndexOf("altform-lightunplated", StringComparison.OrdinalIgnoreCase) >= 0) return 700 + resolution;
            if (name.IndexOf(".scale-", StringComparison.OrdinalIgnoreCase) >= 0) return 400;
            return 200 + resolution;
        }

        private static Bitmap ReadLogoFile(string file)
        {
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var source = Image.FromStream(stream))
                {
                    double scale = Math.Min(1, 128d / Math.Max(source.Width, source.Height));
                    int w = Math.Max(1, (int)Math.Round(source.Width * scale));
                    int h = Math.Max(1, (int)Math.Round(source.Height * scale));
                    var image = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    try
                    {
                        using (var g = Graphics.FromImage(image))
                        using (var attr = new ImageAttributes())
                        {
                            g.CompositingMode = CompositingMode.SourceCopy;
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            attr.SetWrapMode(WrapMode.TileFlipXY);
                            g.DrawImage(source, new Rectangle(0, 0, w, h), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attr);
                        }
                        return image;
                    }
                    catch
                    {
                        image.Dispose();
                        throw;
                    }
                }
            }
            catch (IOException) { }
            catch (ArgumentException) { }
            catch (ExternalException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        // Bitmap.FromHbitmap discards the alpha channel of some shell icons.
        internal static Bitmap ReadShellBitmap(IntPtr handle)
        {
            Windows.NativeBitmap info;
            if (Windows.GetBitmapObject(handle, Marshal.SizeOf(typeof(Windows.NativeBitmap)), out info) == 0) return null;
            int width = info.Width, height = Math.Abs(info.Height);
            if (width < 1 || height < 1 || width > 1024 || height > 1024) return null;
            var pixels = new int[width * height];
            IntPtr dc = Windows.CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return null;
            try
            {
                var requested = new Windows.BitmapHeader { Size = 40, Width = width, Height = -height, Planes = 1, Depth = 32 };
                if (Windows.GetDIBits(dc, handle, 0, (uint)height, pixels, ref requested, 0) != height) return null;
            }
            finally { Windows.DeleteDC(dc); }
            bool opaque = true, visible = false, straight = false;
            foreach (int pixel in pixels)
            {
                int a = (int)((uint)pixel >> 24);
                if (a < 255) opaque = false;
                if (a != 0) visible = true;
                if (a > 0 && a < 255 && ((pixel & 255) > a || (pixel >> 8 & 255) > a || (pixel >> 16 & 255) > a))
                    straight = true;
            }
            if (opaque || !visible) return null;
            for (int i = 0; i < pixels.Length; i++)
            {
                int pixel = pixels[i];
                int a = (int)((uint)pixel >> 24);
                if (a == 0) pixels[i] = 0;
                else if (straight && a < 255)
                {
                    int r = ((pixel >> 16 & 255) * a + 127) / 255;
                    int g = ((pixel >> 8 & 255) * a + 127) / 255;
                    int b = ((pixel & 255) * a + 127) / 255;
                    pixels[i] = a << 24 | r << 16 | g << 8 | b;
                }
            }
            var result = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            var locked = result.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try { Marshal.Copy(pixels, 0, locked.Scan0, pixels.Length); }
            finally { result.UnlockBits(locked); }
            return result;
        }
    }
}
