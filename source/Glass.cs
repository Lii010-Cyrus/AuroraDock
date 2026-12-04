using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AuroraDock
{
    internal static class Art
    {
        internal static double Clamp(double value, double low, double high)
        {
            return Math.Max(low, Math.Min(high, value));
        }

        internal static GraphicsPath Round(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float diameter = Math.Min(Math.Min(rect.Width, rect.Height), radius * 2);
            if (diameter <= 0) return path;
            path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static void Fill(Graphics graphics, RectangleF bounds, float radius, Color color)
        {
            using (var shape = Round(bounds, radius))
            using (var fill = new SolidBrush(color))
                graphics.FillPath(fill, shape);
        }
    }

    internal sealed class WallpaperSource
    {
        [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface DesktopWallpaper
        {
            void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string path);
            void GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] out string path);
            void GetMonitorDevicePathAt(uint index, [MarshalAs(UnmanagedType.LPWStr)] out string monitor);
            void GetMonitorDevicePathCount(out uint count);
            void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out Windows.Rect rectangle);
            void SetBackgroundColor(uint color);
            void GetBackgroundColor(out uint color);
            void SetPosition(int position);
            void GetPosition(out int position);
        }

        internal string Path, Fallback;
        internal Rectangle Screen, Span;
        internal Color Background = Color.FromArgb(18, 22, 34);
        internal int Position = 4;

        internal static WallpaperSource Find(Rectangle screen)
        {
            var result = new WallpaperSource
            {
                Screen = screen,
                Span = SystemInformation.VirtualScreen,
                Fallback = PathCombineThemes()
            };
            DesktopWallpaper service = null;
            try
            {
                var type = Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD"));
                service = (DesktopWallpaper)Activator.CreateInstance(type);
                uint count, rgb;
                service.GetMonitorDevicePathCount(out count);
                service.GetBackgroundColor(out rgb);
                result.Background = Color.FromArgb((int)(rgb & 255), (int)((rgb >> 8) & 255), (int)((rgb >> 16) & 255));
                service.GetPosition(out result.Position);
                for (uint i = 0; i < count; i++)
                {
                    string id;
                    Windows.Rect bounds;
                    service.GetMonitorDevicePathAt(i, out id);
                    service.GetMonitorRECT(id, out bounds);
                    if (bounds.Area != screen) continue;
                    service.GetWallpaper(id, out result.Path);
                    if (String.IsNullOrWhiteSpace(result.Path)) result.Fallback = null;
                    return result;
                }
            }
            catch (COMException) { }
            finally { if (service != null) Marshal.FinalReleaseComObject(service); }

            using (var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
            {
                if (key == null) return result;
                result.Path = key.GetValue("Wallpaper") as string;
                var style = key.GetValue("WallpaperStyle") as string;
                switch (style)
                {
                    case "22": result.Position = 5; break;
                    case "10": result.Position = 4; break;
                    case "6": result.Position = 3; break;
                    case "2": result.Position = 2; break;
                    default: result.Position = (key.GetValue("TileWallpaper") as string) == "1" ? 1 : 0; break;
                }
            }
            return result;
        }

        private static string PathCombineThemes()
        {
            return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Windows\Themes\TranscodedWallpaper");
        }
    }

    internal sealed class WallpaperStrip
    {
        private readonly int width, height;
        private readonly Rectangle area;
        private readonly int[] data;
        private const float Rate = .5f;

        private WallpaperStrip(Rectangle screenArea, int w, int h, int[] pixels)
        {
            area = screenArea;
            width = w;
            height = h;
            data = pixels;
        }

        internal static WallpaperStrip Load(WallpaperSource wall, Rectangle area)
        {
            foreach (string path in new[] { wall.Path, wall.Fallback })
            {
                if (String.IsNullOrWhiteSpace(path) || path.StartsWith(@"\\", StringComparison.Ordinal) || !File.Exists(path)) continue;
                try
                {
                    using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var source = Image.FromStream(file))
                        return SampleStrip(wall, area, source);
                }
                catch (IOException) { }
                catch (ArgumentException) { }
                catch (ExternalException) { }
                catch (UnauthorizedAccessException) { }
                catch (OutOfMemoryException) { } // GDI+ reports unsupported image formats this way.
            }
            return null;
        }

        private static WallpaperStrip SampleStrip(WallpaperSource wall, Rectangle area, Image source)
        {
            if (source.Width < 1 || source.Height < 1 || area.Width < 1 || area.Height < 1) return null;
            int w = Math.Max(2, (int)Math.Ceiling(area.Width * Rate));
            int h = Math.Max(2, (int)Math.Ceiling(area.Height * Rate));
            Rectangle target = wall.Position == 5 ? wall.Span : wall.Screen;
            float sx = target.Width / (float)source.Width;
            float sy = target.Height / (float)source.Height;
            if (wall.Position != 2)
            {
                sx = sy = wall.Position == 3 ? Math.Min(sx, sy) : wall.Position >= 4 ? Math.Max(sx, sy) : 1f;
            }
            float x = target.Left + (target.Width - source.Width * sx) / 2;
            float y = target.Top + (target.Height - source.Height * sy) / 2;
            using (var buffer = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (var graphics = Graphics.FromImage(buffer))
                using (var edges = new ImageAttributes())
                {
                    graphics.Clear(wall.Background);
                    graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    graphics.PixelOffsetMode = PixelOffsetMode.Half;
                    if (wall.Position == 1)
                    {
                        using (var tile = new TextureBrush(source, WrapMode.Tile))
                        {
                            tile.ScaleTransform(Rate, Rate);
                            tile.TranslateTransform((target.Left - area.Left) * Rate, (target.Top - area.Top) * Rate, MatrixOrder.Append);
                            graphics.FillRectangle(tile, 0, 0, w, h);
                        }
                    }
                    else
                    {
                        edges.SetWrapMode(WrapMode.TileFlipXY);
                        var dest = Rectangle.Round(new RectangleF((x - area.Left) * Rate, (y - area.Top) * Rate,
                            source.Width * sx * Rate, source.Height * sy * Rate));
                        graphics.DrawImage(source, dest, 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, edges);
                    }
                }
                var pixels = new int[w * h];
                BitmapData locked = buffer.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try { Marshal.Copy(locked.Scan0, pixels, 0, pixels.Length); }
                finally { buffer.UnlockBits(locked); }
                return new WallpaperStrip(area, w, h, pixels);
            }
        }

        internal int Sample(double sx, double sy)
        {
            double x = Art.Clamp((sx - area.X) * Rate - .5, 0, width - 1.001);
            double y = Art.Clamp((sy - area.Y) * Rate - .5, 0, height - 1.001);
            int ix = (int)x, iy = (int)y;
            int tx = (int)((x - ix) * 128), ty = (int)((y - iy) * 128);
            int offset = iy * width + ix;
            return Mix(Mix(data[offset], data[offset + 1], tx),
                Mix(data[offset + width], data[offset + width + 1], tx), ty);
        }

        private static int Mix(int a, int b, int weight)
        {
            int other = 128 - weight;
            int rb = unchecked(((a & 0xFF00FF) * other + (b & 0xFF00FF) * weight) >> 7) & 0xFF00FF;
            int g = (((a & 0xFF00) * other + (b & 0xFF00) * weight) >> 7) & 0xFF00;
            return rb | g;
        }
    }

    internal sealed class Glass : IDisposable
    {
        private Bitmap cache;
        private WallpaperStrip cachedWallpaper;
        private Rectangle sample;
        private float cachedUnit;
        private const int Shadow = 22;

        internal void Draw(Graphics g, RectangleF plate, Point origin, float dpi, WallpaperStrip wall, bool highContrast)
        {
            if (highContrast)
            {
                using (var path = Art.Round(plate, plate.Height * .39f))
                using (var fill = new SolidBrush(SystemColors.Window))
                using (var border = new Pen(SystemColors.WindowText, Math.Max(1f, dpi)))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(border, path);
                }
                return;
            }
            int step = Math.Max(3, (int)Math.Round(5 * dpi));
            int approximateWidth = Math.Max(step, (int)Math.Round(plate.Width / step) * step);
            var bounds = new Rectangle(origin.X + (int)Math.Round(plate.X + (plate.Width - approximateWidth) / 2),
                origin.Y + (int)Math.Round(plate.Y), approximateWidth, (int)Math.Round(plate.Height));
            if (cache == null || bounds != sample || dpi != cachedUnit || cachedWallpaper != wall)
            {
                var next = Build(bounds, dpi, wall);
                if (cache != null) cache.Dispose();
                cache = next;
                sample = bounds;
                cachedUnit = dpi;
                cachedWallpaper = wall;
            }

            float skirt = Shadow * dpi;
            RectangleF painting = RectangleF.Inflate(plate, skirt, skirt);
            var interpolation = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.DrawImage(cache, painting);
            g.InterpolationMode = interpolation;

            using (var outline = Art.Round(RectangleF.Inflate(plate, -.6f * dpi, -.6f * dpi), plate.Height * .393f))
            using (var highlights = new LinearGradientBrush(plate,
                Color.FromArgb(132, 221, 239, 255), Color.FromArgb(104, 237, 213, 191), 68f))
            {
                highlights.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(174, 225, 242, 255), Color.FromArgb(64, 147, 175, 203),
                        Color.FromArgb(43, 153, 194, 226), Color.FromArgb(138, 235, 227, 220) },
                    Positions = new[] { 0f, .29f, .67f, 1f }
                };
                using (var pen = new Pen(highlights, Math.Max(1f, dpi * .9f))) g.DrawPath(pen, outline);
            }
        }

        // The curved bevel displaces the local wallpaper along the normal of the
        // rounded rectangle. Red and blue sample opposite sides of the focus.
        private static Bitmap Build(Rectangle plate, float dpi, WallpaperStrip wallpaper)
        {
            double pad = Shadow * dpi;
            double width = plate.Width + pad * 2;
            double height = plate.Height + pad * 2;
            int w = Math.Max(2, (int)Math.Ceiling(width / (1.7 * dpi)));
            int h = Math.Max(2, (int)Math.Ceiling(height / (1.7 * dpi)));
            double xstep = width / w, ystep = height / h;
            double halfW = plate.Width / 2d, halfH = plate.Height / 2d;
            double radius = Math.Min(halfW, plate.Height * .397);
            double bevel = 18.5 * dpi;
            var pixels = new int[w * h];

            for (int j = 0; j < h; j++)
            {
                double y = (j + .5) * ystep - height / 2;
                double qy = Math.Abs(y) - halfH + radius;
                double down = y < 0 ? -1 : 1;
                double vertical = Art.Clamp(y / Math.Max(1, halfH), -1, 1);
                for (int i = 0; i < w; i++)
                {
                    double x = (i + .5) * xstep - width / 2;
                    double qx = Math.Abs(x) - halfW + radius;
                    double across = x < 0 ? -1 : 1;
                    double corner = qx > 0 && qy > 0 ? Math.Sqrt(qx * qx + qy * qy) : 0;
                    double d = (corner > 0 ? corner : Math.Max(qx, qy)) - radius;
                    if (d > 20 * dpi) continue;

                    double nx = corner > 0 ? across * qx / corner : qx > qy ? across : 0;
                    double ny = corner > 0 ? down * qy / corner : qx > qy ? 0 : down;
                    double shadow = Art.Clamp(1 - (d - 4.2 * dpi * ny) / (16 * dpi), 0, 1);
                    double coverage = Art.Clamp(.5 - d / (1.75 * dpi), 0, 1);
                    int place = j * w + i;
                    if (coverage <= 0)
                    {
                        pixels[place] = Pixel(shadow * shadow * (.31 + .11 * ny), 5, 9, 15);
                        continue;
                    }

                    double inside = Math.Max(0, -d);
                    double side = x / Math.Max(1, halfW);
                    double bend = Art.Clamp(1 - inside / bevel, 0, 1);
                    double curvature = .52 + .48 * Math.Abs(nx);
                    double displacement = bend * bend * (15 + curvature * 11) * dpi;
                    double dispersion = (bend * 1.9 + .35) * dpi;
                    double sx = plate.X + halfW + x - nx * displacement;
                    double sy = plate.Y + halfH + y - ny * displacement + .35 * y;
                    double lit = .35 + .65 * Math.Max(0, (-nx * .46 - ny * .70));
                    double warm = .35 + .65 * Math.Max(0, (nx * .59 + ny * .56));
                    double rim = Ridge(inside / dpi, 2.2, 2.25) * (.57 * lit + .49 * warm);
                    double inner = Ridge(inside / dpi, 6.2, 3.2) * (.37 + .28 * vertical);
                    double longGlint = Ridge(inside / dpi, 1.5, 2.25) * Ridge(side, -.53, .53) * Math.Max(0, -ny) * .26;
                    longGlint += Ridge(inside / dpi, 2.1, 3) * Ridge(side, .57, .44) * Math.Max(0, ny) * .37;
                    double specular = Art.Clamp(rim + longGlint, 0, .81);
                    double red = 38, green = 53, blue = 71;
                    double opacity = .28 + bend * .29 + specular * .22;
                    if (wallpaper != null)
                    {
                        int center = wallpaper.Sample(sx, sy);
                        int positive = bend > .05 ? wallpaper.Sample(sx + nx * dispersion, sy + ny * dispersion) : center;
                        int negative = bend > .05 ? wallpaper.Sample(sx - nx * dispersion, sy - ny * dispersion) : center;
                        red = (positive >> 16 & 255) * .88 + 4;
                        green = (center >> 8 & 255) * .88 + 8;
                        blue = (negative & 255) * .90 + 14;
                        opacity = .59 + bend * .34;
                    }
                    red = red * (1 - inner * .43) + specular * (160 + 50 * warm) + 18 * warm * bend;
                    green = green * (1 - inner * .40) + specular * 203 + 19 * bend;
                    blue = blue * (1 - inner * .34) + specular * (191 + 46 * lit) + 29 * lit * bend;
                    pixels[place] = Pixel(opacity * coverage + shadow * .21 * (1 - coverage), red, green, blue);
                }
            }

            var result = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            BitmapData locked = result.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try { Marshal.Copy(pixels, 0, locked.Scan0, pixels.Length); }
            finally { result.UnlockBits(locked); }
            return result;
        }

        private static double Ridge(double value, double center, double spread)
        {
            double f = Math.Max(0, 1 - Math.Abs(value - center) / spread);
            return f * f;
        }

        private static int Pixel(double opacity, double r, double g, double b)
        {
            int a = (int)(Art.Clamp(opacity, 0, 1) * 255 + .5);
            int red = (int)(Art.Clamp(r, 0, 255) * a / 255);
            int green = (int)(Art.Clamp(g, 0, 255) * a / 255);
            int blue = (int)(Art.Clamp(b, 0, 255) * a / 255);
            return (a << 24) | (red << 16) | (green << 8) | blue;
        }

        public void Dispose()
        {
            if (cache != null) cache.Dispose();
            cache = null;
            cachedWallpaper = null;
        }
    }
}
