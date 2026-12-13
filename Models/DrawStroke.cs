using System.Collections.Generic;

namespace StsCrosshair.Models
{
    public class DrawPoint
    {
        public double X { get; set; }
        public double Y { get; set; }
    }

    /// <summary>One freehand stroke; points are normalized 0..1 over the drawing box.</summary>
    public class DrawStroke
    {
        public double Thickness { get; set; } = 4;
        public List<DrawPoint> Points { get; set; } = new List<DrawPoint>();
    }
}
