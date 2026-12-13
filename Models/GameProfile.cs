namespace StsCrosshair.Models
{
    /// <summary>Auto-apply a stored crosshair snapshot when a game's exe is focused.</summary>
    public class GameProfile
    {
        public string Id { get; set; } = System.Guid.NewGuid().ToString("N");
        public string ProcessFileName { get; set; } = ""; // e.g. "cs2.exe"
        public string DisplayName { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public CrosshairConfig Config { get; set; }
    }
}
