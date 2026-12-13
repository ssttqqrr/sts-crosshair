using System.Collections.Generic;

namespace StsCrosshair.Models
{
    public class AppSettings
    {
        public string Language { get; set; } = "en";
        public bool ShowOverlay { get; set; } = true;
        public bool Locked { get; set; } = true;
        public bool StartWithWindows { get; set; }
        public int MonitorIndex { get; set; } = 0;
        public string ToggleHotkey { get; set; } = "Alt+F8";
        public bool AnimationsEnabled { get; set; } = true;
        public bool PreviewGuides { get; set; }
        public double OverlayOpacity { get; set; } = 1.0;
        public bool StartMinimized { get; set; }
        public bool CheckUpdates { get; set; } = true;
        public string LastUpdateCheckUtc { get; set; }
        public bool AutoProfiles { get; set; }

        // Remembered window placement
        public bool HasWindowBounds { get; set; }
        public double WindowLeft { get; set; }
        public double WindowTop { get; set; }
        public double WindowWidth { get; set; }
        public double WindowHeight { get; set; }
        public bool WindowMaximized { get; set; }

        /// <summary>Favourite flags for built-in presets (built-ins are regenerated each start).</summary>
        public List<string> FavouriteBuiltInIds { get; set; } = new List<string>();

        /// <summary>The crosshair that was active last time (restored on startup).</summary>
        public CrosshairConfig Current { get; set; }
    }
}
