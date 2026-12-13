using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Media;
using StsCrosshair.Models;

namespace StsCrosshair.Services
{
    /// <summary>
    /// Encodes a crosshair's style (not position/favourite state) as a
    /// shareable "STS1:&lt;base64url-json&gt;" code string.
    /// </summary>
    public static class ShareCodeService
    {
        private const string Prefix = "STS1:";

        private class Payload
        {
            [JsonPropertyName("v")] public int V { get; set; } = 1;
            [JsonPropertyName("n")] public string N { get; set; }
            [JsonPropertyName("dot")] public bool Dot { get; set; }
            [JsonPropertyName("ds")] public double Ds { get; set; }
            [JsonPropertyName("ln")] public bool Ln { get; set; }
            [JsonPropertyName("ll")] public double Ll { get; set; }
            [JsonPropertyName("gap")] public double Gap { get; set; }
            [JsonPropertyName("th")] public double Th { get; set; }
            [JsonPropertyName("cir")] public bool Cir { get; set; }
            [JsonPropertyName("cr")] public double Cr { get; set; }
            [JsonPropertyName("ct")] public double Ct { get; set; }
            [JsonPropertyName("x")] public bool X { get; set; }
            [JsonPropertyName("ol")] public bool Ol { get; set; }
            [JsonPropertyName("ot")] public double Ot { get; set; }
            [JsonPropertyName("col")] public string Col { get; set; }
            [JsonPropertyName("op")] public int Op { get; set; }
            [JsonPropertyName("ends")] public bool Ends { get; set; }
            [JsonPropertyName("dotSq")] public bool DotSq { get; set; }
            [JsonPropertyName("olm")] public int Olm { get; set; }
            [JsonPropertyName("draw")] public bool Draw { get; set; }
            [JsonPropertyName("drawSize")] public double DrawSize { get; set; }
            [JsonPropertyName("strokes")] public StrokePayload[] Strokes { get; set; }
            [JsonPropertyName("ps")] public SidePayload[] Ps { get; set; }
            [JsonPropertyName("img")] public bool Img { get; set; }
            [JsonPropertyName("imgScale")] public double ImgScale { get; set; }
            [JsonPropertyName("tint")] public bool Tint { get; set; }
            [JsonPropertyName("imgData")] public string ImgData { get; set; }
        }

        private class StrokePayload
        {
            [JsonPropertyName("t")] public double T { get; set; }
            [JsonPropertyName("p")] public double[] P { get; set; }
        }

        private class SidePayload
        {
            [JsonPropertyName("l")] public double L { get; set; }
            [JsonPropertyName("g")] public double G { get; set; }
            [JsonPropertyName("t")] public double T { get; set; }
        }

        public static string Encode(CrosshairConfig cfg, string displayName)
        {
            var payload = new Payload
            {
                V = 1,
                N = displayName ?? cfg.Name,
                Dot = cfg.ShowDot,
                Ds = cfg.DotSize,
                Ln = cfg.ShowLines,
                Ll = cfg.LineLength,
                Gap = cfg.Gap,
                Th = cfg.Thickness,
                Cir = cfg.ShowCircle,
                Cr = cfg.CircleRadius,
                Ct = cfg.CircleThickness,
                X = cfg.ShowX,
                Ol = cfg.ShowOutline,
                Ot = cfg.OutlineThickness,
                Col = cfg.ColorHex,
                Op = (int)Math.Round(Math.Max(0.1, Math.Min(1.0, cfg.Opacity)) * 100.0),
                Ends = cfg.RoundLineEnds,
                DotSq = cfg.DotSquare,
                Olm = string.Equals(cfg.OutlineColorMode, "Black", StringComparison.OrdinalIgnoreCase) ? 1
                    : string.Equals(cfg.OutlineColorMode, "White", StringComparison.OrdinalIgnoreCase) ? 2 : 0,
                Draw = cfg.DrawMode,
                DrawSize = cfg.DrawSize,
                Strokes = (cfg.DrawStrokes != null && cfg.DrawStrokes.Count > 0)
                    ? cfg.DrawStrokes.Select(s => new StrokePayload
                    {
                        T = s.Thickness,
                        P = s.Points != null
                            ? s.Points.SelectMany(p => new[] { Math.Round(p.X, 3), Math.Round(p.Y, 3) }).ToArray()
                            : new double[0]
                    }).ToArray()
                    : null,
                Ps = cfg.PerSide
                    ? new[]
                    {
                        new SidePayload { L = cfg.LengthTop, G = cfg.GapTop, T = cfg.ThickTop },
                        new SidePayload { L = cfg.LengthBottom, G = cfg.GapBottom, T = cfg.ThickBottom },
                        new SidePayload { L = cfg.LengthLeft, G = cfg.GapLeft, T = cfg.ThickLeft },
                        new SidePayload { L = cfg.LengthRight, G = cfg.GapRight, T = cfg.ThickRight }
                    }
                    : null
            };

            if (cfg.UseImage && !string.IsNullOrWhiteSpace(cfg.ImageFile))
            {
                try
                {
                    string path = CrosshairRenderer.ResolveImagePath(cfg.ImageFile);
                    if (path != null && File.Exists(path))
                    {
                        byte[] bytes = File.ReadAllBytes(path);
                        if (bytes.Length > 0 && bytes.Length <= 200000)
                        {
                            payload.Img = true;
                            payload.ImgScale = cfg.ImageScale;
                            payload.Tint = cfg.ImageTint;
                            payload.ImgData = Convert.ToBase64String(bytes);
                        }
                    }
                }
                catch
                {
                    // Image simply won't be embedded in the code.
                }
            }

            string json = JsonSerializer.Serialize(payload);
            string base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
            string urlSafe = base64.Replace('+', '-').Replace('/', '_').TrimEnd('=');
            return Prefix + urlSafe;
        }

        /// <summary>Decodes a code back into a config (position/monitor left at defaults;
        /// caller decides where it belongs). Throws FormatException on invalid input.</summary>
        public static CrosshairConfig Decode(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                throw new FormatException("Empty code.");

            string s = code.Trim();
            if (s.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
                s = s.Substring(Prefix.Length);

            var builder = new StringBuilder();
            foreach (char c in s)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '+' || c == '/' || c == '=')
                    builder.Append(c);
            }
            s = builder.ToString().Replace('-', '+').Replace('_', '/').TrimEnd('=');
            while (s.Length % 4 != 0) s += "=";

            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(s);
            }
            catch (Exception ex)
            {
                throw new FormatException("Not valid base64.", ex);
            }

            Payload payload;
            try
            {
                string json = Encoding.UTF8.GetString(bytes);
                payload = JsonSerializer.Deserialize<Payload>(json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (Exception ex)
            {
                throw new FormatException("Not a valid STS code payload.", ex);
            }

            if (payload == null)
                throw new FormatException("Empty payload.");

            string name = (payload.N ?? "").Trim();
            if (name.Length > 60) name = name.Substring(0, 60);

            var result = new CrosshairConfig
            {
                Name = name,
                ShowDot = payload.Dot,
                DotSize = Clamp(payload.Ds, 1, 12, 3),
                ShowLines = payload.Ln,
                LineLength = Clamp(payload.Ll, 2, 40, 14),
                Gap = Clamp(payload.Gap, 0, 30, 6),
                Thickness = Clamp(payload.Th, 1, 10, 2),
                ShowCircle = payload.Cir,
                CircleRadius = Clamp(payload.Cr, 4, 80, 18),
                CircleThickness = Clamp(payload.Ct, 1, 8, 2),
                ShowX = payload.X,
                ShowOutline = payload.Ol,
                OutlineThickness = Clamp(payload.Ot, 0, 4, 1),
                ColorHex = SanitizeColor(payload.Col),
                Opacity = Math.Max(10, Math.Min(100, payload.Op)) / 100.0,
                RoundLineEnds = payload.Ends,
                DotSquare = payload.DotSq,
                OutlineColorMode = payload.Olm == 1 ? "Black" : payload.Olm == 2 ? "White" : "Auto",
                DrawMode = payload.Draw,
                DrawSize = Clamp(payload.DrawSize, 20, 240, 80)
            };

            if (payload.Strokes != null)
            {
                int strokeLimit = Math.Min(payload.Strokes.Length, 200);
                for (int i = 0; i < strokeLimit; i++)
                {
                    var strokePayload = payload.Strokes[i];
                    if (strokePayload == null || strokePayload.P == null || strokePayload.P.Length < 2) continue;
                    var stroke = new DrawStroke { Thickness = Clamp(strokePayload.T, 1, 16, 4) };
                    for (int p = 0; p + 1 < strokePayload.P.Length && stroke.Points.Count < 500; p += 2)
                    {
                        stroke.Points.Add(new DrawPoint
                        {
                            X = Clamp(strokePayload.P[p], 0, 1, 0.5),
                            Y = Clamp(strokePayload.P[p + 1], 0, 1, 0.5)
                        });
                    }
                    if (stroke.Points.Count > 0) result.DrawStrokes.Add(stroke);
                }
                if (result.DrawStrokes.Count == 0) result.DrawMode = false;
            }

            if (payload.Ps != null && payload.Ps.Length == 4)
            {
                result.PerSide = true;
                result.LengthTop = Clamp(payload.Ps[0].L, 0, 40, 0);
                result.GapTop = Clamp(payload.Ps[0].G, 0, 30, 0);
                result.ThickTop = Clamp(payload.Ps[0].T, 0, 10, 0);
                result.LengthBottom = Clamp(payload.Ps[1].L, 0, 40, 0);
                result.GapBottom = Clamp(payload.Ps[1].G, 0, 30, 0);
                result.ThickBottom = Clamp(payload.Ps[1].T, 0, 10, 0);
                result.LengthLeft = Clamp(payload.Ps[2].L, 0, 40, 0);
                result.GapLeft = Clamp(payload.Ps[2].G, 0, 30, 0);
                result.ThickLeft = Clamp(payload.Ps[2].T, 0, 10, 0);
                result.LengthRight = Clamp(payload.Ps[3].L, 0, 40, 0);
                result.GapRight = Clamp(payload.Ps[3].G, 0, 30, 0);
                result.ThickRight = Clamp(payload.Ps[3].T, 0, 10, 0);
            }

            if (payload.Img && !string.IsNullOrEmpty(payload.ImgData))
            {
                try
                {
                    byte[] imageBytes = Convert.FromBase64String(payload.ImgData);
                    if (imageBytes.Length > 0 && imageBytes.Length <= 200000)
                    {
                        Directory.CreateDirectory(CrosshairRenderer.ImagesFolderPath);
                        string file = Guid.NewGuid().ToString("N") + ".png";
                        File.WriteAllBytes(Path.Combine(CrosshairRenderer.ImagesFolderPath, file), imageBytes);
                        result.UseImage = true;
                        result.ImageFile = file;
                        result.ImageScale = Clamp(payload.ImgScale, 0.25, 3, 1);
                        result.ImageTint = payload.Tint;
                    }
                }
                catch
                {
                    // Broken image payload: keep the parametric crosshair.
                }
            }

            return result;
        }

        private static double Clamp(double value, double min, double max, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return fallback;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static string SanitizeColor(string hex)
        {
            if (!string.IsNullOrWhiteSpace(hex))
            {
                string h = hex.Trim();
                try
                {
                    var color = (Color)ColorConverter.ConvertFromString(h);
                    return string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
                }
                catch
                {
                    // Fall through to white.
                }
            }
            return "#FFFFFF";
        }
    }
}
