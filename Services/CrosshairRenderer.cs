using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using StsCrosshair.Models;

namespace StsCrosshair.Services
{
    /// <summary>Draws a CrosshairConfig onto any Canvas (preview, overlay, thumbnails).</summary>
    public static class CrosshairRenderer
    {
        public static string ImagesFolderPath
        {
            get
            {
                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "STS Crosshair", "images");
            }
        }

        private static readonly Dictionary<string, BitmapSource> OriginalCache = new Dictionary<string, BitmapSource>();
        private static readonly Dictionary<string, BitmapSource> TintedCache = new Dictionary<string, BitmapSource>();

        public static string ResolveImagePath(string imageFile)
        {
            if (string.IsNullOrWhiteSpace(imageFile)) return null;
            if (System.IO.Path.IsPathRooted(imageFile)) return imageFile;
            return System.IO.Path.Combine(ImagesFolderPath, imageFile);
        }

        private static double EffectiveSide(double specific, double unified)
        {
            return specific > 0 ? specific : unified;
        }

        public static void Draw(Canvas canvas, double centerX, double centerY, CrosshairConfig cfg, double scale = 1.0, double opacityMultiplier = 1.0)
        {
            canvas.Children.Clear();
            if (cfg == null) return;

            Color color;
            try
            {
                color = (Color)ColorConverter.ConvertFromString(cfg.ColorHex ?? "#FFFFFF");
            }
            catch
            {
                color = Colors.White;
            }

            double effectiveOpacity = Math.Max(0.0, Math.Min(1.0, cfg.Opacity * opacityMultiplier));
            var brush = new SolidColorBrush(color) { Opacity = effectiveOpacity };

            // --- Image crosshair replaces the parametric shapes ---
            if (cfg.UseImage && !string.IsNullOrWhiteSpace(cfg.ImageFile))
            {
                var image = LoadCrosshairImage(cfg);
                if (image != null)
                {
                    double iw = Math.Max(1, image.PixelWidth * cfg.ImageScale * scale);
                    double ih = Math.Max(1, image.PixelHeight * cfg.ImageScale * scale);
                    if (scale < 1.0)
                    {
                        double availW = canvas.ActualWidth > 0 ? canvas.ActualWidth : canvas.Width;
                        double availH = canvas.ActualHeight > 0 ? canvas.ActualHeight : canvas.Height;
                        if (availW > 0 && availH > 0)
                        {
                            double fit = Math.Min(1.0, Math.Min(availW / iw, availH / ih));
                            iw *= fit;
                            ih *= fit;
                        }
                    }
                    var element = new Image
                    {
                        Source = image,
                        Width = iw,
                        Height = ih,
                        Stretch = Stretch.Fill,
                        Opacity = effectiveOpacity
                    };
                    Canvas.SetLeft(element, centerX - iw / 2.0);
                    Canvas.SetTop(element, centerY - ih / 2.0);
                    canvas.Children.Add(element);
                    return;
                }
                // Missing/broken image: fall through to parametric drawing.
            }

            Brush outlineBrush;
            if (string.Equals(cfg.OutlineColorMode, "Black", StringComparison.OrdinalIgnoreCase))
            {
                outlineBrush = new SolidColorBrush(Colors.Black) { Opacity = effectiveOpacity };
            }
            else if (string.Equals(cfg.OutlineColorMode, "White", StringComparison.OrdinalIgnoreCase))
            {
                outlineBrush = new SolidColorBrush(Colors.White) { Opacity = effectiveOpacity };
            }
            else
            {
                // Auto: opposite pole (black behind light colors, white behind dark) for visibility.
                double luminance = 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;
                outlineBrush = new SolidColorBrush(luminance > 140 ? Colors.Black : Colors.White) { Opacity = effectiveOpacity };
            }

            double len = cfg.LineLength * scale;
            double gap = cfg.Gap * scale;
            double thick = Math.Max(0.75, cfg.Thickness * scale);
            double outline = cfg.ShowOutline ? cfg.OutlineThickness * scale : 0;
            if (scale < 1.0 && outline > 0) outline = Math.Max(0.5, outline);

            // --- Drawn crosshair (freehand strokes) ---
            if (cfg.DrawMode && cfg.DrawStrokes != null && cfg.DrawStrokes.Count > 0)
            {
                double box = cfg.DrawSize * scale;
                double outlineWidth = cfg.ShowOutline ? cfg.OutlineThickness * scale : 0;
                foreach (var stroke in cfg.DrawStrokes)
                {
                    if (stroke.Points == null || stroke.Points.Count == 0) continue;
                    double strokeThick = Math.Max(0.75, stroke.Thickness * (cfg.DrawSize / 200.0) * scale);
                    var mapped = new List<Point>();
                    foreach (var pt in stroke.Points)
                    {
                        mapped.Add(new Point(
                            centerX + (pt.X - 0.5) * box,
                            centerY + (pt.Y - 0.5) * box));
                    }
                    if (mapped.Count == 1)
                    {
                        if (outlineWidth > 0) AddFilledEllipse(canvas, mapped[0].X, mapped[0].Y, strokeThick + outlineWidth * 2, outlineBrush);
                        AddFilledEllipse(canvas, mapped[0].X, mapped[0].Y, strokeThick, brush);
                        continue;
                    }
                    for (int i = 0; i + 1 < mapped.Count; i++)
                    {
                        if (outlineWidth > 0) AddLine(canvas, mapped[i].X, mapped[i].Y, mapped[i + 1].X, mapped[i + 1].Y, strokeThick + outlineWidth * 2, outlineBrush, PenLineCap.Round);
                        AddLine(canvas, mapped[i].X, mapped[i].Y, mapped[i + 1].X, mapped[i + 1].Y, strokeThick, brush, PenLineCap.Round);
                    }
                    foreach (var pt in mapped)
                    {
                        if (outlineWidth > 0) AddFilledEllipse(canvas, pt.X, pt.Y, strokeThick + outlineWidth * 2, outlineBrush);
                        AddFilledEllipse(canvas, pt.X, pt.Y, strokeThick, brush);
                    }
                }
                return;
            }

            // --- Circle (behind everything) ---
            if (cfg.ShowCircle)
            {
                double r = cfg.CircleRadius * scale;
                double ct = Math.Max(0.75, cfg.CircleThickness * scale);
                if (outline > 0)
                {
                    AddStrokedEllipse(canvas, centerX, centerY, (r + outline) * 2, ct + outline * 2, outlineBrush);
                }
                AddStrokedEllipse(canvas, centerX, centerY, r * 2, ct, brush);
            }

            // --- X lines ---
            if (cfg.ShowX)
            {
                double start = gap;
                double end = gap + len;
                double u = Math.Sqrt(2.0) / 2.0; // diagonal unit component
                double[][] arms =
                {
                    new[] { -1.0, -1.0 }, new[] { 1.0, -1.0 },
                    new[] { -1.0,  1.0 }, new[] {  1.0,  1.0 }
                };
                var xCap = cfg.RoundLineEnds ? PenLineCap.Round : PenLineCap.Square;
                foreach (var arm in arms)
                {
                    double x1 = centerX + arm[0] * start * u;
                    double y1 = centerY + arm[1] * start * u;
                    double x2 = centerX + arm[0] * end * u;
                    double y2 = centerY + arm[1] * end * u;
                    if (outline > 0) AddLine(canvas, x1, y1, x2, y2, thick + outline * 2, outlineBrush, xCap);
                    AddLine(canvas, x1, y1, x2, y2, thick, brush, xCap);
                }
            }

            // --- Four lines (optionally configured per direction) ---
            if (cfg.ShowLines)
            {
                double lenT = EffectiveSide(cfg.PerSide ? cfg.LengthTop : 0, cfg.LineLength) * scale;
                double gapT = EffectiveSide(cfg.PerSide ? cfg.GapTop : 0, cfg.Gap) * scale;
                double thickT = Math.Max(0.75, EffectiveSide(cfg.PerSide ? cfg.ThickTop : 0, cfg.Thickness) * scale);
                double lenB = EffectiveSide(cfg.PerSide ? cfg.LengthBottom : 0, cfg.LineLength) * scale;
                double gapB = EffectiveSide(cfg.PerSide ? cfg.GapBottom : 0, cfg.Gap) * scale;
                double thickB = Math.Max(0.75, EffectiveSide(cfg.PerSide ? cfg.ThickBottom : 0, cfg.Thickness) * scale);
                double lenL = EffectiveSide(cfg.PerSide ? cfg.LengthLeft : 0, cfg.LineLength) * scale;
                double gapL = EffectiveSide(cfg.PerSide ? cfg.GapLeft : 0, cfg.Gap) * scale;
                double thickL = Math.Max(0.75, EffectiveSide(cfg.PerSide ? cfg.ThickLeft : 0, cfg.Thickness) * scale);
                double lenR = EffectiveSide(cfg.PerSide ? cfg.LengthRight : 0, cfg.LineLength) * scale;
                double gapR = EffectiveSide(cfg.PerSide ? cfg.GapRight : 0, cfg.Gap) * scale;
                double thickR = Math.Max(0.75, EffectiveSide(cfg.PerSide ? cfg.ThickRight : 0, cfg.Thickness) * scale);

                FramedRect(canvas, centerX - thickT / 2, centerY - gapT - lenT, thickT, lenT, outline, outlineBrush, brush);
                FramedRect(canvas, centerX - thickB / 2, centerY + gapB, thickB, lenB, outline, outlineBrush, brush);
                FramedRect(canvas, centerX - gapL - lenL, centerY - thickL / 2, lenL, thickL, outline, outlineBrush, brush);
                FramedRect(canvas, centerX + gapR, centerY - thickR / 2, lenR, thickR, outline, outlineBrush, brush);

                if (cfg.RoundLineEnds)
                {
                    AddEndCap(canvas, centerX, centerY - gapT - lenT, thickT, outline, outlineBrush, brush);
                    AddEndCap(canvas, centerX, centerY + gapB + lenB, thickB, outline, outlineBrush, brush);
                    AddEndCap(canvas, centerX - gapL - lenL, centerY, thickL, outline, outlineBrush, brush);
                    AddEndCap(canvas, centerX + gapR + lenR, centerY, thickR, outline, outlineBrush, brush);
                }
            }

            // --- Center dot (on top) ---
            if (cfg.ShowDot)
            {
                double d = Math.Max(1.0, cfg.DotSize * scale);
                if (cfg.DotSquare)
                {
                    if (outline > 0)
                    {
                        double od = d + outline * 2;
                        AddRect(canvas, centerX - od / 2, centerY - od / 2, od, od, outlineBrush);
                    }
                    AddRect(canvas, centerX - d / 2, centerY - d / 2, d, d, brush);
                }
                else
                {
                    if (outline > 0)
                    {
                        AddFilledEllipse(canvas, centerX, centerY, d + outline * 2, outlineBrush);
                    }
                    AddFilledEllipse(canvas, centerX, centerY, d, brush);
                }
            }
        }

        private static void AddEndCap(Canvas canvas, double cx, double cy, double diameter,
                                      double outline, Brush outlineBrush, Brush brush)
        {
            if (outline > 0) AddFilledEllipse(canvas, cx, cy, diameter + outline * 2, outlineBrush);
            AddFilledEllipse(canvas, cx, cy, diameter, brush);
        }

        private static void FramedRect(Canvas canvas, double x, double y, double w, double h,
                                       double outline, Brush outlineBrush, Brush brush)
        {
            if (outline > 0)
            {
                AddRect(canvas, x - outline, y - outline, w + outline * 2, h + outline * 2, outlineBrush);
            }
            AddRect(canvas, x, y, w, h, brush);
        }

        private static void AddRect(Canvas canvas, double x, double y, double w, double h, Brush fill)
        {
            if (w <= 0 || h <= 0) return;
            var rect = new Rectangle { Width = w, Height = h, Fill = fill };
            Canvas.SetLeft(rect, x);
            Canvas.SetTop(rect, y);
            canvas.Children.Add(rect);
        }

        private static void AddFilledEllipse(Canvas canvas, double cx, double cy, double diameter, Brush fill)
        {
            if (diameter <= 0) return;
            var ellipse = new Ellipse { Width = diameter, Height = diameter, Fill = fill };
            Canvas.SetLeft(ellipse, cx - diameter / 2);
            Canvas.SetTop(ellipse, cy - diameter / 2);
            canvas.Children.Add(ellipse);
        }

        private static void AddStrokedEllipse(Canvas canvas, double cx, double cy, double diameter, double thickness, Brush stroke)
        {
            if (diameter <= 0) return;
            var ellipse = new Ellipse
            {
                Width = diameter,
                Height = diameter,
                Fill = null,
                Stroke = stroke,
                StrokeThickness = thickness
            };
            Canvas.SetLeft(ellipse, cx - diameter / 2);
            Canvas.SetTop(ellipse, cy - diameter / 2);
            canvas.Children.Add(ellipse);
        }

        private static BitmapSource LoadCrosshairImage(CrosshairConfig cfg)
        {
            try
            {
                string path = ResolveImagePath(cfg.ImageFile);
                if (path == null || !File.Exists(path)) return null;

                BitmapSource original;
                if (!OriginalCache.TryGetValue(path, out original))
                {
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.CreateOptions = BitmapCreateOptions.None;
                    image.UriSource = new Uri(path, UriKind.Absolute);
                    image.EndInit();
                    image.Freeze();
                    original = image;
                    OriginalCache[path] = original;
                }

                if (!cfg.ImageTint) return original;

                Color tint;
                try
                {
                    tint = (Color)ColorConverter.ConvertFromString(cfg.ColorHex ?? "#FFFFFF");
                }
                catch
                {
                    tint = Colors.White;
                }

                string key = path + "|" + cfg.ColorHex;
                BitmapSource tinted;
                if (!TintedCache.TryGetValue(key, out tinted))
                {
                    tinted = MakeTinted(original, tint);
                    TintedCache[key] = tinted;
                }
                return tinted;
            }
            catch
            {
                return null;
            }
        }

        private static BitmapSource MakeTinted(BitmapSource source, Color tint)
        {
            BitmapSource src32 = source.Format == PixelFormats.Bgra32
                ? source
                : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);

            int w = src32.PixelWidth;
            int h = src32.PixelHeight;
            byte[] pixels = new byte[w * h * 4];
            src32.CopyPixels(pixels, w * 4, 0);

            double tintLum = 0.299 * tint.R + 0.587 * tint.G + 0.114 * tint.B;
            if (tintLum < 1) tintLum = 1;

            for (int i = 0; i + 3 < pixels.Length; i += 4)
            {
                // BGRA layout; alpha is preserved.
                double lum = 0.299 * pixels[i + 2] + 0.587 * pixels[i + 1] + 0.114 * pixels[i];
                double s = lum / tintLum;
                pixels[i] = ClampByte(tint.B * s);
                pixels[i + 1] = ClampByte(tint.G * s);
                pixels[i + 2] = ClampByte(tint.R * s);
            }

            var result = new WriteableBitmap(w, h, src32.DpiX, src32.DpiY, PixelFormats.Bgra32, null);
            result.WritePixels(new Int32Rect(0, 0, w, h), pixels, w * 4, 0);
            result.Freeze();
            return result;
        }

        private static byte ClampByte(double value)
        {
            if (value < 0) return 0;
            if (value > 255) return 255;
            return (byte)Math.Round(value);
        }

        private static void AddLine(Canvas canvas, double x1, double y1, double x2, double y2, double thickness, Brush stroke, PenLineCap cap)
        {
            var line = new Line
            {
                X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
                Stroke = stroke,
                StrokeThickness = thickness,
                StrokeStartLineCap = cap,
                StrokeEndLineCap = cap
            };
            canvas.Children.Add(line);
        }
    }
}
