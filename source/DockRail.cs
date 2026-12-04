using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;

namespace AuroraDock
{
    internal sealed class DockItem
    {
        internal string Key, Name;
        internal Bitmap Icon;
        internal Pin Pin;
        internal List<WindowTask> Windows;
        internal WindowTask Minimized;
        internal bool Active, Overflow;
    }

    internal struct SpringStep
    {
        internal readonly double Cos, Sin, Rate, Decay, Angular;

        internal SpringStep(double elapsed, double frequency, double dampingRatio)
        {
            Rate = frequency * dampingRatio;
            Angular = frequency * Math.Sqrt(1 - dampingRatio * dampingRatio);
            Cos = Math.Cos(Angular * elapsed);
            Sin = Math.Sin(Angular * elapsed);
            Decay = Math.Exp(-Rate * elapsed);
        }
    }

    internal sealed class Spring
    {
        internal double Value, Speed;

        internal Spring(double value) { Value = value; }

        internal bool Move(double target, SpringStep step, double epsilon)
        {
            if (Math.Abs(Value - target) < epsilon && Math.Abs(Speed) < epsilon * 12)
            {
                Snap(target);
                return false;
            }
            double delta = Value - target;
            double turning = (Speed + step.Rate * delta) / step.Angular;
            double next = step.Decay * (delta * step.Cos + turning * step.Sin);
            Speed = step.Decay * (turning * step.Angular * step.Cos - delta * step.Angular * step.Sin) - step.Rate * next;
            Value = target + next;
            return true;
        }

        internal void Snap(double value) { Value = value; Speed = 0; }
    }

    internal sealed class DockSprite
    {
        internal DockItem Item;
        internal bool Retiring;
        internal readonly Spring Presence, Zoom = new Spring(1);
        internal RectangleF Bounds, HitArea;

        internal DockSprite(DockItem item, bool instant)
        {
            Item = item;
            Presence = new Spring(instant ? 1 : 0);
        }
    }

    internal sealed class DockRail : IDisposable
    {
        internal const string OverflowKey = "dock:overflow";
        private readonly Glass glass = new Glass();
        private readonly Spring width = new Spring(0);
        private readonly Spring size = new Spring(44);
        private readonly Spring padding = new Spring(24);
        private readonly List<DockSprite> sprites = new List<DockSprite>();
        private readonly List<DockSprite> leaving = new List<DockSprite>();
        internal readonly List<PreviewTile> PreviewTiles = new List<PreviewTile>();
        private readonly FontFamily typeface = new FontFamily("Microsoft JhengHei UI");
        private Font tooltip;
        private float proposedSize, proposedPadding, unit;
        private int hotIndex = -1;
        private bool reduced, showTip, highContrast;
        private Color accent = Color.FromArgb(186, 156, 212);
        internal RectangleF Plate { get; private set; }
        internal string HoverKey { get; private set; }
        internal bool ActiveMotion { get; private set; }
        internal const float Skirt = 23;
        internal void SetAccent(Color value) { accent = value; }

        internal static int Capacity(float bandWidth, bool reduced, float normalIcon = 32)
        {
            float room = bandWidth - 2 * Skirt - 28 - (reduced ? 0 : 96) - 13;
            return Math.Max(1, (int)(room / (Math.Min(32, normalIcon) + 10)));
        }

        internal static float FitIcon(float bandWidth, float wanted, int count, bool reduced)
        {
            float room = bandWidth - 2 * Skirt - 28 - (reduced ? 0 : 96) - 13;
            return Math.Max(Math.Min(22, wanted), Math.Min(wanted, room / Math.Max(1, count) - 10));
        }

        internal void Configure(float dpi, bool preferReducedMotion, bool contrast, float icon, float verticalPadding = 24)
        {
            proposedSize = icon;
            proposedPadding = verticalPadding;
            reduced = preferReducedMotion;
            highContrast = contrast;
            if (tooltip == null || unit != dpi)
            {
                if (tooltip != null) tooltip.Dispose();
                tooltip = new Font(typeface, 13 * dpi, FontStyle.Regular, GraphicsUnit.Pixel);
            }
            unit = dpi;
        }

        internal void SetItems(IList<DockItem> items, bool instant)
        {
            var previous = new List<DockSprite>(sprites);
            var lookup = previous.ToDictionary(sprite => sprite.Item.Key, StringComparer.OrdinalIgnoreCase);
            var placed = new List<DockSprite>();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DockItem item in items)
            {
                DockSprite sprite;
                if (lookup.TryGetValue(item.Key, out sprite))
                {
                    sprite.Item = item;
                    sprite.Retiring = false;
                }
                else sprite = new DockSprite(item, instant || reduced);
                placed.Add(sprite);
                used.Add(item.Key);
            }
            if (!instant && !reduced)
            {
                for (int i = 0; i < previous.Count; i++)
                {
                    DockSprite sprite = previous[i];
                    if (used.Contains(sprite.Item.Key)) continue;
                    sprite.Retiring = true;
                    placed.Insert(Math.Min(placed.Count, i), sprite);
                }
            }
            sprites.Clear();
            sprites.AddRange(placed);
            SetHover(HoverKey, showTip);
        }

        internal void SetHover(string key, bool tip)
        {
            hotIndex = -1;
            int index = 0;
            foreach (DockSprite sprite in sprites)
            {
                if (sprite.Retiring) continue;
                if (String.Equals(key, sprite.Item.Key, StringComparison.OrdinalIgnoreCase))
                {
                    hotIndex = index;
                    break;
                }
                index++;
            }
            HoverKey = hotIndex < 0 ? null : key;
            showTip = hotIndex >= 0 && tip;
        }

        internal DockItem Hit(Point point)
        {
            DockItem nearest = null;
            double distance = Double.MaxValue;
            foreach (DockSprite sprite in sprites)
            {
                if (sprite.Retiring || sprite.Presence.Value < .64 || !sprite.HitArea.Contains(point)) continue;
                if (!Plate.Contains(point) && !sprite.Bounds.Contains(point)) continue;
                double dx = Math.Abs(point.X - (sprite.Bounds.Left + sprite.Bounds.Width / 2));
                if (dx >= distance) continue;
                nearest = sprite.Item;
                distance = dx;
            }
            return nearest;
        }

        internal RectangleF PositionOf(string key)
        {
            foreach (DockSprite sprite in sprites)
                if (!sprite.Retiring && String.Equals(key, sprite.Item.Key, StringComparison.OrdinalIgnoreCase)) return sprite.Bounds;
            return RectangleF.Empty;
        }

        internal bool Intercepts(Point point)
        {
            if (Hit(point) != null) return true;
            if (!Plate.Contains(point)) return false;
            float radius = Plate.Height * .397f;
            float x = Math.Max(0, Math.Abs(point.X - (Plate.X + Plate.Width / 2)) - (Plate.Width / 2 - radius));
            float y = Math.Max(0, Math.Abs(point.Y - (Plate.Y + Plate.Height / 2)) - (Plate.Height / 2 - radius));
            return x * x + y * y <= radius * radius;
        }

        internal HashSet<string> AllIconKeys()
        {
            return new HashSet<string>(sprites.Select(s => s.Item.Minimized != null ?
                s.Item.Minimized.App.Key : s.Item.Key), StringComparer.OrdinalIgnoreCase);
        }

        internal void Compute(Size surface, double dt, bool instant)
        {
            instant = instant || reduced;
            var zoom = new SpringStep(dt, 19.5, .44);
            var presence = new SpringStep(dt, 20, .78);
            var shape = new SpringStep(dt, 24, .81);
            ActiveMotion = Drive(size, proposedSize, shape, .028, instant || width.Value == 0);
            ActiveMotion |= Drive(padding, proposedPadding, shape, .028, instant || width.Value == 0);
            float baseIcon = (float)size.Value * unit;
            float gutter = 10 * unit;
            float inset = 14 * unit;
            float desired = inset * 2;
            int index = 0;
            bool minimized = false;
            leaving.Clear();
            foreach (DockSprite sprite in sprites)
            {
                ActiveMotion |= Drive(sprite.Presence, sprite.Retiring ? 0 : 1, presence, .006, instant);
                if (sprite.Retiring && sprite.Presence.Value <= 0 && sprite.Presence.Speed == 0)
                {
                    leaving.Add(sprite);
                    continue;
                }
                double weight = hotIndex < 0 || reduced || sprite.Retiring ? 0 : Weight(index - hotIndex);
                ActiveMotion |= Drive(sprite.Zoom, 1 + .62 * weight, zoom, .0028, instant);
                if (!sprite.Retiring) index++;
                if (sprite.Item.Minimized != null && !minimized)
                {
                    desired += 12 * unit * (float)Art.Clamp(sprite.Presence.Value, 0, 1);
                    minimized = true;
                }
                desired += Stride(sprite, baseIcon, gutter);
            }
            foreach (DockSprite sprite in leaving) sprites.Remove(sprite);
            desired = Math.Max(67 * unit, desired);
            desired = Math.Min(desired, surface.Width - 2 * Skirt * unit + 2 * unit);
            ActiveMotion |= Drive(width, desired, shape, .19, instant || width.Value == 0);
            float drawWidth = (float)Math.Min(width.Value, surface.Width - 2 * Skirt * unit + 3 * unit);
            float plateHeight = baseIcon + (float)padding.Value * unit;
            float bottom = surface.Height - baseIcon / 3;
            float baseline = bottom - (float)Art.Clamp(padding.Value * 14 / 24, 10, 14) * unit;
            Plate = new RectangleF((surface.Width - drawWidth) / 2, bottom - plateHeight, drawWidth, plateHeight);

            float cursor = (surface.Width - (desired - 2 * inset)) / 2;
            minimized = false;
            foreach (DockSprite sprite in sprites)
            {
                float visible = (float)Art.Clamp(sprite.Presence.Value, 0, 1);
                float stride = Stride(sprite, baseIcon, gutter);
                if (sprite.Item.Minimized != null && !minimized)
                {
                    cursor += 12 * unit * visible;
                    minimized = true;
                }
                float skew = (float)Art.Clamp(sprite.Zoom.Speed * .021, -.10, .10);
                float growth = (float)sprite.Zoom.Value;
                float iconHeight = baseIcon * growth * (1 + skew) * (.78f + .22f * visible);
                float iconWidth = baseIcon * growth * (1 - skew) * (.78f + .22f * visible);
                float lift = baseIcon * (growth - 1) * .22f;
                float y = baseline - lift - iconHeight;
                float center = cursor + stride / 2;
                sprite.Bounds = new RectangleF(center - iconWidth / 2, y, iconWidth, iconHeight);
                sprite.HitArea = RectangleF.FromLTRB(cursor - 1, y - 2 * unit, cursor + stride + 1, bottom - 1);
                cursor += stride;
            }
        }

        internal static double Weight(int distance)
        {
            return Math.Abs(distance) > 3 ? 0 : Math.Exp(-.97 * distance * distance);
        }

        private static bool Drive(Spring spring, double target, SpringStep step, double tolerance, bool instant)
        {
            if (!instant) return spring.Move(target, step, tolerance);
            spring.Snap(target);
            return false;
        }

        private static float Stride(DockSprite sprite, float baseIcon, float gutter)
        {
            float visible = (float)Art.Clamp(sprite.Presence.Value, 0, 1);
            return visible * (baseIcon * (float)Art.Clamp(sprite.Zoom.Value, .96, 1.8) + gutter);
        }

        internal void Paint(LayerSurface layer, Point origin, WallpaperStrip wallpaper)
        {
            Graphics g = layer.Graphics;
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.InterpolationMode = InterpolationMode.Bilinear;
            glass.Draw(g, Plate, origin, unit, wallpaper, highContrast);
            PreviewTiles.Clear();

            DockSprite highlighted = null;
            bool divider = false;
            foreach (DockSprite sprite in sprites)
            {
                if (sprite.Presence.Value < .025) continue;
                if (!divider && sprite.Item.Minimized != null)
                {
                    DrawSeparator(g, sprite.HitArea.Left - 6 * unit, (float)Art.Clamp(sprite.Presence.Value, 0, 1));
                    divider = true;
                }
                if (String.Equals(sprite.Item.Key, HoverKey, StringComparison.OrdinalIgnoreCase)) highlighted = sprite;
                else DrawSprite(g, sprite);
            }
            if (highlighted == null) return;
            DrawSprite(g, highlighted);
            if (showTip) DrawTip(g, highlighted, layer.Bitmap.Width);
        }

        private void DrawSeparator(Graphics g, float x, float visibility)
        {
            using (var line = new Pen(Color.FromArgb((int)(117 * visibility), 208, 230, 246), Math.Max(1, unit)))
            {
                line.StartCap = line.EndCap = LineCap.Round;
                g.DrawLine(line, x, Plate.Top + 16 * unit, x, Plate.Bottom - 14 * unit);
            }
        }

        private void DrawSprite(Graphics g, DockSprite sprite)
        {
            var item = sprite.Item;
            RectangleF bounds = sprite.Bounds;
            float opacity = (float)Art.Clamp(sprite.Presence.Value, 0, 1);
            if (item.Overflow)
            {
                PaintOverflow(g, bounds, opacity);
                return;
            }
            float middle = sprite.Bounds.Left + sprite.Bounds.Width / 2;
            float y = Plate.Bottom - 7.8f * unit;
            if (item.Minimized != null)
            {
                PaintWindow(g, sprite, opacity);
                Color mark = highContrast ? SystemColors.WindowText : Color.FromArgb((int)(206 * opacity), accent);
                using (var pen = new Pen(mark, Math.Max(1.2f, 1.2f * unit)))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawLines(pen, new[] { new PointF(middle - 3 * unit, y),
                        new PointF(middle, y + 2.7f * unit), new PointF(middle + 3 * unit, y) });
                }
                return;
            }
            if (item.Icon != null) PaintIcon(g, item.Icon, bounds, opacity);
            if (item.Windows != null && item.Windows.Count > 0)
            {
                float length = (item.Active ? 13 : 4) * unit;
                var dot = new RectangleF(middle - length / 2, y, length, 3.5f * unit);
                Color color = highContrast ? SystemColors.WindowText :
                    item.Active ? Color.FromArgb((int)(255 * opacity), accent) :
                        Color.FromArgb((int)(177 * opacity), 219, 231, 241);
                Art.Fill(g, dot, dot.Height / 2, color);
            }
        }

        private void PaintWindow(Graphics g, DockSprite sprite, float opacity)
        {
            RectangleF bounds = sprite.Bounds;
            var shell = new RectangleF(bounds.Left + bounds.Width * .025f, bounds.Top + bounds.Height * .23f,
                bounds.Width * .95f, bounds.Height * .73f);
            using (var outline = Art.Round(shell, Math.Min(5 * unit, shell.Width * .14f)))
            using (var inner = new SolidBrush(Color.FromArgb((int)(221 * opacity), 33, 39, 53)))
            using (var pen = new Pen(Color.FromArgb((int)(160 * opacity), 185, 181, 205), Math.Max(1, .8f * unit)))
            using (var ghost = new SolidBrush(Color.FromArgb((int)(48 * opacity), 219, 221, 238)))
            {
                g.FillPath(inner, outline);
                g.DrawPath(pen, outline);
                g.FillRectangle(ghost, shell.Left + shell.Width * .12f, shell.Top + shell.Height * .18f,
                    shell.Width * .76f, shell.Height * .13f);
                g.FillRectangle(ghost, shell.Left + shell.Width * .12f, shell.Top + shell.Height * .43f,
                    shell.Width * .54f, shell.Height * .34f);
            }
            var frame = Rectangle.Round(RectangleF.Inflate(shell, -1.6f * unit, -1.6f * unit));
            PreviewTiles.Add(new PreviewTile { Window = sprite.Item.Minimized, Frame = frame, Opacity = (byte)Math.Round(opacity * 255) });
        }

        private void PaintOverflow(Graphics g, RectangleF bounds, float opacity)
        {
            Color color = highContrast ? SystemColors.WindowText : Color.FromArgb((int)(236 * opacity), 225, 239, 248);
            using (var fill = new SolidBrush(color))
            {
                float d = bounds.Width * .115f;
                float mid = bounds.Left + bounds.Width * .5f - d * .5f;
                for (int i = -1; i <= 1; i++)
                    g.FillEllipse(fill, mid + i * d * 1.45f, bounds.Top + (bounds.Height - d) * .50f, d, d);
            }
        }

        private static void PaintIcon(Graphics g, Bitmap icon, RectangleF bounds, float opacity)
        {
            if (icon.Width != icon.Height)
            {
                float ratio = Math.Min(bounds.Width / icon.Width, bounds.Height / icon.Height);
                float w = icon.Width * ratio, h = icon.Height * ratio;
                bounds = new RectangleF(bounds.X + (bounds.Width - w) / 2, bounds.Y + (bounds.Height - h) / 2, w, h);
            }
            if (opacity >= .985f)
            {
                g.DrawImage(icon, bounds.X, bounds.Y, bounds.Width, bounds.Height);
                return;
            }
            using (var attr = new ImageAttributes())
            {
                var matrix = new ColorMatrix { Matrix33 = opacity };
                attr.SetColorMatrix(matrix);
                g.DrawImage(icon, Rectangle.Round(bounds), 0, 0, icon.Width, icon.Height, GraphicsUnit.Pixel, attr);
            }
        }

        private void DrawTip(Graphics g, DockSprite sprite, float maxWidth)
        {
            string name = sprite.Item.Name;
            if (String.IsNullOrWhiteSpace(name)) return;
            using (var format = new StringFormat(StringFormatFlags.NoWrap))
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                format.Trimming = StringTrimming.EllipsisCharacter;
                float w = Math.Min(Math.Min(maxWidth - 16 * unit, 320 * unit),
                    g.MeasureString(name, tooltip).Width + 19 * unit);
                float x = (float)Art.Clamp(sprite.Bounds.Left + sprite.Bounds.Width / 2 - w / 2, 8 * unit, maxWidth - 8 * unit - w);
                var rect = new RectangleF(x, Math.Max(2 * unit, sprite.Bounds.Y - 31 * unit), w, 25 * unit);
                Color ground = highContrast ? SystemColors.Window : Color.FromArgb(244, 23, 31, 44);
                using (var shape = Art.Round(rect, 9 * unit))
                using (var fill = new SolidBrush(ground))
                using (var rim = new Pen(highContrast ? SystemColors.WindowText : Color.FromArgb(133, 174, 203, 225), Math.Max(1, unit * .8f)))
                using (var text = new SolidBrush(highContrast ? SystemColors.WindowText : Color.FromArgb(242, 250, 255)))
                {
                    g.FillPath(fill, shape);
                    g.DrawPath(rim, shape);
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.DrawString(name, tooltip, text, RectangleF.Inflate(rect, -7 * unit, 0), format);
                }
            }
        }

        public void Dispose()
        {
            glass.Dispose();
            if (tooltip != null) tooltip.Dispose();
            typeface.Dispose();
        }
    }
}
