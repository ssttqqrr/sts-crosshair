using System.Collections.Generic;
using System.Linq;

namespace StsCrosshair.Models
{
    /// <summary>One crosshair definition: style + color + screen position.</summary>
    public class CrosshairConfig
    {
        public string Id { get; set; } = System.Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "";
        public bool IsBuiltIn { get; set; }
        public bool IsFavourite { get; set; }

        // Elements
        public bool ShowDot { get; set; } = true;
        public double DotSize { get; set; } = 3;
        public bool ShowLines { get; set; } = true;
        public double LineLength { get; set; } = 14;
        public double Gap { get; set; } = 6;
        public double Thickness { get; set; } = 2;
        public bool ShowCircle { get; set; }
        public double CircleRadius { get; set; } = 18;
        public double CircleThickness { get; set; } = 2;
        public bool ShowX { get; set; }

        // Outline (drawn behind the crosshair in black/white for visibility)
        public bool ShowOutline { get; set; } = true;
        public double OutlineThickness { get; set; } = 1;

        // Color
        public string ColorHex { get; set; } = "#FFFFFF";
        public double Opacity { get; set; } = 1.0;

        // Per-direction line overrides (0 = follow the unified settings above)
        public bool PerSide { get; set; }
        public double LengthTop { get; set; }
        public double GapTop { get; set; }
        public double ThickTop { get; set; }
        public double LengthBottom { get; set; }
        public double GapBottom { get; set; }
        public double ThickBottom { get; set; }
        public double LengthLeft { get; set; }
        public double GapLeft { get; set; }
        public double ThickLeft { get; set; }
        public double LengthRight { get; set; }
        public double GapRight { get; set; }
        public double ThickRight { get; set; }

        // Style options
        public bool RoundLineEnds { get; set; }
        public bool DotSquare { get; set; }
        public string OutlineColorMode { get; set; } = "Auto"; // Auto | Black | White

        // Freehand drawn crosshair
        public bool DrawMode { get; set; }
        public double DrawSize { get; set; } = 80;
        public List<DrawStroke> DrawStrokes { get; set; } = new List<DrawStroke>();

        // Image crosshair (file name inside %AppData%\STS Crosshair\images\)
        public bool UseImage { get; set; }
        public string ImageFile { get; set; }
        public double ImageScale { get; set; } = 1.0;
        public bool ImageTint { get; set; }

        // Position as ratio of the target monitor (0..1), portable across resolutions
        public double RatioX { get; set; } = 0.5;
        public double RatioY { get; set; } = 0.5;
        public int MonitorIndex { get; set; } = 0;
        public string MonitorDeviceName { get; set; }

        public CrosshairConfig Clone()
        {
            var clone = (CrosshairConfig)MemberwiseClone();
            if (DrawStrokes != null)
            {
                clone.DrawStrokes = DrawStrokes.Select(s => new DrawStroke
                {
                    Thickness = s.Thickness,
                    Points = s.Points != null
                        ? s.Points.Select(p => new DrawPoint { X = p.X, Y = p.Y }).ToList()
                        : new List<DrawPoint>()
                }).ToList();
            }
            return clone;
        }
    }
}
