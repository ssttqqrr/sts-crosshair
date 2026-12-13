using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using StsCrosshair.Models;

namespace StsCrosshair.Services
{
    /// <summary>
    /// Persists user presets + settings as JSON in %AppData%\STS Crosshair\
    /// and provides the built-in preset catalog.
    /// </summary>
    public class PresetStore
    {
        public string DataDirectory { get; private set; }
        private string PresetsPath { get; set; }
        private string SettingsPath { get; set; }
        private string ProfilesPath { get; set; }

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public PresetStore()
        {
            DataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "STS Crosshair");
            PresetsPath = Path.Combine(DataDirectory, "presets.json");
            SettingsPath = Path.Combine(DataDirectory, "settings.json");
            ProfilesPath = Path.Combine(DataDirectory, "profiles.json");
        }

        public List<CrosshairConfig> LoadUserPresets()
        {
            try
            {
                if (!File.Exists(PresetsPath)) return new List<CrosshairConfig>();
                var json = File.ReadAllText(PresetsPath);
                var list = JsonSerializer.Deserialize<List<CrosshairConfig>>(json, Options);
                return list ?? new List<CrosshairConfig>();
            }
            catch
            {
                return new List<CrosshairConfig>();
            }
        }

        public void SaveUserPresets(List<CrosshairConfig> presets)
        {
            try
            {
                Directory.CreateDirectory(DataDirectory);
                File.WriteAllText(PresetsPath, JsonSerializer.Serialize(presets, Options));
            }
            catch
            {
                // Persistence failures must never crash the overlay.
            }
        }

        public List<GameProfile> LoadProfiles()
        {
            try
            {
                if (!File.Exists(ProfilesPath)) return new List<GameProfile>();
                var json = File.ReadAllText(ProfilesPath);
                var list = JsonSerializer.Deserialize<List<GameProfile>>(json, Options);
                return list ?? new List<GameProfile>();
            }
            catch
            {
                return new List<GameProfile>();
            }
        }

        public void SaveProfiles(List<GameProfile> profiles)
        {
            try
            {
                Directory.CreateDirectory(DataDirectory);
                File.WriteAllText(ProfilesPath, JsonSerializer.Serialize(profiles, Options));
            }
            catch
            {
            }
        }

        public AppSettings LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return new AppSettings();
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json, Options) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }

        public void SaveSettings(AppSettings settings)
        {
            try
            {
                Directory.CreateDirectory(DataDirectory);
                File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, Options));
            }
            catch
            {
            }
        }

        public static List<CrosshairConfig> CreateBuiltIns()
        {
            return new List<CrosshairConfig>
            {
                new CrosshairConfig
                {
                    Id = "builtin-dot", Name = "builtin_minimal_dot", IsBuiltIn = true,
                    ShowDot = true, DotSize = 4, ShowLines = false,
                    ColorHex = "#FFFFFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-classic", Name = "builtin_classic_cross", IsBuiltIn = true,
                    ShowDot = true, DotSize = 2, ShowLines = true,
                    LineLength = 14, Gap = 6, Thickness = 2,
                    ColorHex = "#FFFFFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-cs", Name = "builtin_cs_style", IsBuiltIn = true,
                    ShowDot = true, DotSize = 2, ShowLines = true,
                    LineLength = 10, Gap = 4, Thickness = 2,
                    ShowOutline = false, ColorHex = "#00FF41"
                },
                new CrosshairConfig
                {
                    Id = "builtin-valorant", Name = "builtin_valorant_style", IsBuiltIn = true,
                    ShowDot = true, DotSize = 3, ShowLines = true,
                    LineLength = 12, Gap = 5, Thickness = 3,
                    ShowOutline = false, ColorHex = "#00FFCC"
                },
                new CrosshairConfig
                {
                    Id = "builtin-circle", Name = "builtin_circle_dot", IsBuiltIn = true,
                    ShowDot = true, DotSize = 3, ShowLines = false,
                    ShowCircle = true, CircleRadius = 20, CircleThickness = 2,
                    ColorHex = "#FFFFFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-x", Name = "builtin_small_x", IsBuiltIn = true,
                    ShowDot = true, DotSize = 2, ShowLines = false, ShowX = true,
                    LineLength = 10, Gap = 3, Thickness = 2,
                    ColorHex = "#FFEA00"
                },
                new CrosshairConfig
                {
                    Id = "builtin-bold", Name = "builtin_bold_outline", IsBuiltIn = true,
                    ShowDot = true, DotSize = 3, ShowLines = true,
                    LineLength = 16, Gap = 7, Thickness = 3,
                    ShowOutline = true, OutlineThickness = 2,
                    ColorHex = "#FFFFFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-green-dot", Name = "builtin_green_dot", IsBuiltIn = true,
                    ShowDot = true, DotSize = 4, ShowLines = false,
                    ColorHex = "#00E436"
                },
                new CrosshairConfig
                {
                    Id = "builtin-red-dot", Name = "builtin_red_dot", IsBuiltIn = true,
                    ShowDot = true, DotSize = 3, ShowLines = false,
                    ColorHex = "#FF2222"
                },
                new CrosshairConfig
                {
                    Id = "builtin-tiny", Name = "builtin_tiny_cross", IsBuiltIn = true,
                    ShowDot = false, ShowLines = true,
                    LineLength = 6, Gap = 3, Thickness = 1,
                    ColorHex = "#FFFFFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-long", Name = "builtin_long_cross", IsBuiltIn = true,
                    ShowDot = true, DotSize = 2, ShowLines = true,
                    LineLength = 24, Gap = 8, Thickness = 2,
                    ColorHex = "#FFFFFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-thick", Name = "builtin_thick_cross", IsBuiltIn = true,
                    ShowDot = true, DotSize = 2, ShowLines = true,
                    LineLength = 14, Gap = 6, Thickness = 4,
                    ColorHex = "#FFFFFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-hollow", Name = "builtin_hollow_circle", IsBuiltIn = true,
                    ShowDot = false, ShowLines = false,
                    ShowCircle = true, CircleRadius = 26, CircleThickness = 2,
                    ColorHex = "#00E5FF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-circle-cross", Name = "builtin_circle_cross", IsBuiltIn = true,
                    ShowDot = true, DotSize = 2, ShowLines = true,
                    LineLength = 10, Gap = 14, Thickness = 2,
                    ShowCircle = true, CircleRadius = 10, CircleThickness = 2,
                    ColorHex = "#FFFFFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-target", Name = "builtin_target", IsBuiltIn = true,
                    ShowDot = true, DotSize = 3, ShowLines = false,
                    ShowCircle = true, CircleRadius = 16, CircleThickness = 3,
                    ColorHex = "#FF2222"
                },
                new CrosshairConfig
                {
                    Id = "builtin-sniper", Name = "builtin_sniper", IsBuiltIn = true,
                    ShowDot = true, DotSize = 2, ShowLines = true,
                    LineLength = 30, Gap = 10, Thickness = 1,
                    ShowOutline = true, OutlineThickness = 2,
                    ColorHex = "#FFFFFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-pink", Name = "builtin_pink_cross", IsBuiltIn = true,
                    ShowDot = true, DotSize = 2, ShowLines = true,
                    LineLength = 12, Gap = 5, Thickness = 2,
                    ColorHex = "#FF5DA2"
                },
                new CrosshairConfig
                {
                    Id = "builtin-purple-x", Name = "builtin_purple_x", IsBuiltIn = true,
                    ShowDot = false, ShowLines = false, ShowX = true,
                    LineLength = 14, Gap = 4, Thickness = 3,
                    ColorHex = "#B26BFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-orange", Name = "builtin_orange_cross", IsBuiltIn = true,
                    ShowDot = true, DotSize = 3, ShowLines = true,
                    LineLength = 12, Gap = 6, Thickness = 2,
                    ColorHex = "#FF8000"
                },
                new CrosshairConfig
                {
                    Id = "builtin-stealth", Name = "builtin_stealth_black", IsBuiltIn = true,
                    ShowDot = true, DotSize = 2, ShowLines = true,
                    LineLength = 14, Gap = 6, Thickness = 2,
                    ShowOutline = true, OutlineThickness = 2,
                    ColorHex = "#000000"
                },
                new CrosshairConfig
                {
                    Id = "builtin-cs2-default", Name = "builtin_cs2_default", IsBuiltIn = true,
                    ShowDot = false, ShowLines = true,
                    LineLength = 3, Gap = 0, Thickness = 2,
                    ColorHex = "#00E436"
                },
                new CrosshairConfig
                {
                    Id = "builtin-cs2-dot", Name = "builtin_cs2_dot", IsBuiltIn = true,
                    ShowDot = true, DotSize = 3, ShowLines = false,
                    ColorHex = "#00E436"
                },
                new CrosshairConfig
                {
                    Id = "builtin-cs2-micro", Name = "builtin_cs2_micro", IsBuiltIn = true,
                    ShowDot = true, DotSize = 1, ShowLines = true,
                    LineLength = 4, Gap = 1, Thickness = 1,
                    ColorHex = "#FFFFFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-cs2-compact", Name = "builtin_cs2_compact", IsBuiltIn = true,
                    ShowDot = true, DotSize = 1, ShowLines = true,
                    LineLength = 5, Gap = 2, Thickness = 1,
                    ColorHex = "#00E436"
                },
                new CrosshairConfig
                {
                    Id = "builtin-cs2-classic", Name = "builtin_cs2_classic", IsBuiltIn = true,
                    ShowDot = true, DotSize = 2, ShowLines = true,
                    LineLength = 8, Gap = 3, Thickness = 2,
                    ColorHex = "#00E436"
                },
                new CrosshairConfig
                {
                    Id = "builtin-micro-dot", Name = "builtin_micro_dot", IsBuiltIn = true,
                    ShowDot = true, DotSize = 2, ShowLines = false,
                    ColorHex = "#FFFFFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-tiny-dot", Name = "builtin_tiny_dot", IsBuiltIn = true,
                    ShowDot = true, DotSize = 2, ShowLines = false,
                    ColorHex = "#00FF41"
                },
                new CrosshairConfig
                {
                    Id = "builtin-pinpoint", Name = "builtin_pinpoint", IsBuiltIn = true,
                    ShowDot = true, DotSize = 1, ShowLines = true,
                    LineLength = 2, Gap = 1, Thickness = 1,
                    ColorHex = "#FFFFFF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-mini-cross", Name = "builtin_mini_cross", IsBuiltIn = true,
                    ShowDot = false, ShowLines = true,
                    LineLength = 4, Gap = 2, Thickness = 1,
                    ColorHex = "#00E5FF"
                },
                new CrosshairConfig
                {
                    Id = "builtin-dot-plus", Name = "builtin_dot_plus", IsBuiltIn = true,
                    ShowDot = true, DotSize = 3, ShowLines = true,
                    LineLength = 3, Gap = 3, Thickness = 1,
                    ColorHex = "#00E436"
                },
                new CrosshairConfig
                {
                    Id = "builtin-cs2-yellow", Name = "builtin_cs2_yellow", IsBuiltIn = true,
                    ShowDot = true, DotSize = 1, ShowLines = true,
                    LineLength = 6, Gap = 2, Thickness = 2,
                    ColorHex = "#FFFF00"
                },
                new CrosshairConfig
                {
                    Id = "builtin-cs2-red-dot", Name = "builtin_cs2_red_dot", IsBuiltIn = true,
                    ShowDot = true, DotSize = 3, ShowLines = false,
                    ColorHex = "#FF2222"
                }
            };
        }
    }
}
