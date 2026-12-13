using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Microsoft.Win32;
using StsCrosshair.Dialogs;
using StsCrosshair.Models;
using StsCrosshair.Services;
using Forms = System.Windows.Forms;

namespace StsCrosshair
{
    public partial class MainWindow : Window
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 9001;
        private const int FAV_HOTKEY_BASE = 9011;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_WIN = 0x0008;
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "STS Crosshair";
        private static readonly string UpdateApiUrl =
            Environment.GetEnvironmentVariable("STS_UPDATE_URL") ??
            "https://api.github.com/repos/ssttqqrr/sts-crosshair/releases/latest";

        // Optional token for polling a PRIVATE releases repo (env var only, never stored in the app).
        private static readonly string UpdateToken =
            Environment.GetEnvironmentVariable("STS_UPDATE_TOKEN");

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromRect(ref NativeRect rect, uint flags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

        private static readonly string[] SwatchHexes =
        {
            "#FFFFFF", "#000000", "#00E436", "#FF0000",
            "#00E5FF", "#FF00FF", "#FFFF00", "#FF8000"
        };

        private static readonly SolidColorBrush WhiteBorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
        private static readonly SolidColorBrush NormalBorderBrush = new SolidColorBrush(Color.FromRgb(0x3D, 0x3D, 0x3D));
        private static readonly SolidColorBrush ActiveButtonBrush = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2A));
        private static readonly SolidColorBrush NormalButtonBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x1F, 0x1F));

        private readonly PresetStore _store;
        private readonly LocalizationService _loc;
        private Forms.Screen[] _screens;
        private readonly List<CrosshairConfig> _builtIns;
        private readonly List<CrosshairConfig> _userPresets;
        private readonly AppSettings _settings;
        private readonly DispatcherTimer _saveTimer;
        private readonly DispatcherTimer _gameTimer;
        private readonly List<GameProfile> _profiles;

        private CrosshairConfig _current;
        private string _lastExternalExe;
        private string _lastAppliedExe;
        private bool _capturingHotkey;
        private bool _previewZoom;
        private int _previewSceneIndex;
        private FrameworkElement[] _sceneCanvases;
        private System.Diagnostics.Stopwatch _sceneStopwatch;
        private DispatcherTimer _highlightTimer;
        private Border _highlightedCard;

        private static readonly string[] SceneKeys =
        {
            "scene_dark", "scene_bright", "scene_blank_black", "scene_blank_white",
            "scene_aim_range", "scene_city", "scene_forest", "scene_arena", "scene_dayz", "scene_3d"
        };

        private static readonly string[] SceneBackgroundKeys =
        {
            "SceneDark", "SceneBright", "SceneBlack", "SceneWhite",
            "SceneRange", "SceneCity", "SceneForest", "SceneArena", "SceneDayZ", "SceneCity"
        };
        private string _presetSearchText = "";
        private int _selectedSideIndex;
        private bool _sidePopulating;
        private bool _populatingCombos;
        private bool _drawing;
        private DrawStroke _currentStroke;
        private OverlayWindow _overlay;
        private string _activePresetId;
        private bool _loading = true;
        private bool _monitorPopulating;
        private bool _exiting;

        private Forms.NotifyIcon _tray;
        private Forms.ContextMenuStrip _trayMenu;
        private Forms.ToolStripMenuItem _trayShowItem;
        private Forms.ToolStripMenuItem _trayToggleItem;
        private Forms.ToolStripMenuItem _trayCheckItem;
        private Forms.ToolStripMenuItem _trayExitItem;

        public MainWindow()
        {
            InitializeComponent();

            DrawPadCanvas.MouseLeftButtonDown += DrawPad_MouseDown;
            DrawPadCanvas.MouseMove += DrawPad_MouseMove;
            DrawPadCanvas.MouseLeftButtonUp += DrawPad_MouseUp;
            DrawPadCanvas.SizeChanged += (s, e) => RenderDrawPad();

            _store = new PresetStore();
            _settings = _store.LoadSettings();
            _loc = new LocalizationService(_settings.Language);

            _screens = SortScreens(Forms.Screen.AllScreens);

            _builtIns = PresetStore.CreateBuiltIns();
            foreach (var builtin in _builtIns)
            {
                bool favourite = _settings.FavouriteBuiltInIds != null &&
                                 _settings.FavouriteBuiltInIds.Contains(builtin.Id);
                builtin.IsFavourite = favourite;
            }

            _userPresets = _store.LoadUserPresets();
            _profiles = _store.LoadProfiles();
            _current = _settings.Current != null
                ? _settings.Current.Clone()
                : _builtIns[1].Clone(); // Classic Cross

            _settings.StartWithWindows = IsAutostartEnabled();

            // Dock to the right edge of the primary screen so the centered overlay
            // crosshair does not cover the controls. (Coordinates are DIP; the
            // screen bounds from WinForms are physical pixels, so convert.)
            try
            {
                var primaryDip = GetScreenDipBounds(_screens[0]);
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = primaryDip.X + Math.Max(0, primaryDip.Width - Width - 24);
                Top = primaryDip.Y + Math.Max(8, (primaryDip.Height - Height) / 2);
            }
            catch
            {
            }

            ApplySavedWindowBounds();

            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            _saveTimer.Tick += (s, e) => { _saveTimer.Stop(); SaveSettingsNow(); };

            _gameTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _gameTimer.Tick += GameTimer_Tick;
            _gameTimer.Start();

            SystemEvents.DisplaySettingsChanged += (s, e) =>
            {
                try
                {
                    Dispatcher.Invoke(() =>
                    {
                        RefreshScreens();
                        RefreshOverlay(true);
                    });
                }
                catch
                {
                }
            };

            LocationChanged += (s, e) => { if (IsLoaded && !_loading) ScheduleSaveSettings(); };
            SizeChanged += (s, e) => { if (IsLoaded && !_loading) ScheduleSaveSettings(); };

            Initialize3DScene();
            try
            {
                var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                if (version != null) TxtVersion.Text = "v" + version.ToString(3);
            }
            catch
            {
            }
            UpdateCategoryTabs("TabPreview");
            BuildSwatches();
            PopulateMonitors();
            PopulateControls();
            ApplyLanguage();
            RebuildGallery();
            RebuildProfiles();

            Loaded += (s, e) =>
            {
                SetupTray();
                RefreshPreview();
                RefreshOverlay();
                if (_settings.CheckUpdates)
                {
                    _ = RunUpdateCheckAsync();
                }
                if (_settings.StartMinimized)
                {
                    Hide();
                }
            };
        }

        // ---------------------------------------------------------------- screens / current

        private Forms.Screen CurrentScreen
        {
            get { return _screens[ResolveMonitorIndex()]; }
        }

        private int ResolveMonitorIndex()
        {
            if (!string.IsNullOrEmpty(_current.MonitorDeviceName))
            {
                for (int i = 0; i < _screens.Length; i++)
                {
                    if (string.Equals(_screens[i].DeviceName, _current.MonitorDeviceName, StringComparison.OrdinalIgnoreCase))
                        return i;
                }
            }
            int index = _current.MonitorIndex;
            if (index < 0 || index >= _screens.Length) index = 0;
            return index;
        }

        private static Forms.Screen[] SortScreens(Forms.Screen[] screens)
        {
            return screens
                .OrderByDescending(s => s.Primary)
                .ThenBy(s => s.Bounds.X)
                .ThenBy(s => s.Bounds.Y)
                .ToArray();
        }

        /// <summary>
        /// Screen bounds converted to DIP (WPF coordinates). WinForms reports
        /// physical pixels; at display scaling &gt;100% (common at stretched
        /// resolutions) using them directly sizes the overlay too large and
        /// pushes the crosshair off-center.
        /// </summary>
        private Rect GetScreenDipBounds(Forms.Screen screen)
        {
            double scale = GetDpiScaleForScreen(screen);
            return new Rect(
                screen.Bounds.X / scale,
                screen.Bounds.Y / scale,
                screen.Bounds.Width / scale,
                screen.Bounds.Height / scale);
        }

        private double GetDpiScaleForScreen(Forms.Screen screen)
        {
            try
            {
                var rect = new NativeRect
                {
                    Left = screen.Bounds.X,
                    Top = screen.Bounds.Y,
                    Right = screen.Bounds.Right,
                    Bottom = screen.Bounds.Bottom
                };
                IntPtr monitor = MonitorFromRect(ref rect, 2);
                uint dpiX, dpiY;
                if (GetDpiForMonitor(monitor, 0, out dpiX, out dpiY) == 0 && dpiX > 0)
                    return dpiX / 96.0;
            }
            catch
            {
            }
            try
            {
                var dpi = VisualTreeHelper.GetDpi(this);
                if (dpi.DpiScaleX > 0) return dpi.DpiScaleX;
            }
            catch
            {
            }
            return 1.0;
        }

        /// <summary>Re-reads monitors after a resolution/mode switch. Returns true if anything changed.</summary>
        private bool RefreshScreens()
        {
            try
            {
                var fresh = SortScreens(Forms.Screen.AllScreens);
                bool changed = fresh.Length != _screens.Length;
                if (!changed)
                {
                    for (int i = 0; i < fresh.Length; i++)
                    {
                        if (!string.Equals(fresh[i].DeviceName, _screens[i].DeviceName, StringComparison.OrdinalIgnoreCase) ||
                            fresh[i].Bounds != _screens[i].Bounds)
                        {
                            changed = true;
                            break;
                        }
                    }
                }
                if (changed)
                {
                    _screens = fresh;
                    PopulateMonitors();
                    PopulatePositionSliders();
                    if (ChkShowOverlay != null && ChkShowOverlay.IsChecked == true)
                    {
                        RefreshOverlay(true);
                    }
                }
                return changed;
            }
            catch
            {
                return false;
            }
        }

        private void EnsureOverlayBounds()
        {
            if (_overlay == null || !_overlay.IsVisible) return;
            if (ChkShowOverlay == null || ChkShowOverlay.IsChecked != true) return;
            var dip = GetScreenDipBounds(CurrentScreen);
            if (Math.Abs(_overlay.Left - dip.X) > 2 || Math.Abs(_overlay.Top - dip.Y) > 2 ||
                Math.Abs(_overlay.Width - dip.Width) > 2 || Math.Abs(_overlay.Height - dip.Height) > 2)
            {
                _overlay.SetupBounds(dip.X, dip.Y, dip.Width, dip.Height);
                _overlay.Draw();
            }
        }

        private string DisplayName(CrosshairConfig cfg)
        {
            if (cfg.IsBuiltIn && _loc.Has(cfg.Name)) return _loc.Get(cfg.Name);
            return cfg.Name;
        }

        private static Brush BrushFromHex(string hex)
        {
            try
            {
                return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            }
            catch
            {
                return new SolidColorBrush(Colors.White);
            }
        }

        // ---------------------------------------------------------------- control sync

        private void PopulateControls()
        {
            if (_current.MonitorIndex < 0 || _current.MonitorIndex >= _screens.Length)
                _current.MonitorIndex = 0;

            _loading = true;
            try
            {
                ChkDot.IsChecked = _current.ShowDot;
                ChkLines.IsChecked = _current.ShowLines;
                ChkCircle.IsChecked = _current.ShowCircle;
                ChkX.IsChecked = _current.ShowX;
                ChkOutline.IsChecked = _current.ShowOutline;
                ChkPerSide.IsChecked = _current.PerSide;
                ChkImage.IsChecked = _current.UseImage;
                ChkImageTint.IsChecked = _current.ImageTint;

                SldDotSize.Value = _current.DotSize;
                SldLineLength.Value = _current.LineLength;
                SldGap.Value = _current.Gap;
                SldThickness.Value = _current.Thickness;
                SldCircleRadius.Value = _current.CircleRadius;
                SldCircleThickness.Value = _current.CircleThickness;
                SldOpacity.Value = _current.Opacity * 100.0;
                SldOutline.Value = _current.OutlineThickness;
                SldImageScale.Value = Math.Max(25, Math.Min(300, _current.ImageScale * 100.0));

                var scr = CurrentScreen;
                SldPosX.Maximum = scr.Bounds.Width;
                SldPosY.Maximum = scr.Bounds.Height;
                SldPosX.Value = _current.RatioX * scr.Bounds.Width;
                SldPosY.Value = _current.RatioY * scr.Bounds.Height;

                ChkShowOverlay.IsChecked = _settings.ShowOverlay;
                ChkLock.IsChecked = _settings.Locked;
                ChkStartWindows.IsChecked = _settings.StartWithWindows;
                ChkStartMinimized.IsChecked = _settings.StartMinimized;
                SldOverlayOpacity.Value = Math.Max(10, Math.Min(100, _settings.OverlayOpacity * 100.0));
                ChkAnimations.IsChecked = _settings.AnimationsEnabled;
                ChkCheckUpdates.IsChecked = _settings.CheckUpdates;
                ChkAutoProfiles.IsChecked = _settings.AutoProfiles;
                TxtToggleHotkey.Text = _settings.ToggleHotkey;

                LanguageCombo.SelectedIndex = _loc.Current == AppLanguage.Ru ? 1
                    : _loc.Current == AppLanguage.De ? 2 : 0;

                if (MonitorCombo.Items.Count > 0)
                    MonitorCombo.SelectedIndex = _current.MonitorIndex;

                UpdateSliderLabels();
                UpdatePositionLabels();
                UpdateEnableStates();
                UpdateColorUI();
                PopulateSides();
                PopulateSideSliders(false);
                UpdateImageNameLabel();
                PopulateNewCombos();
                ChkPreviewGuides.IsChecked = _settings.PreviewGuides;
                ChkDrawMode.IsChecked = _current.DrawMode;
                SldDrawSize.Value = Math.Max(20, Math.Min(240, _current.DrawSize));
                DrawPadBorder.Visibility = _current.DrawMode ? Visibility.Visible : Visibility.Collapsed;
                PreviewBorder.Height = _current.DrawMode ? 400 : 250;
            }
            finally
            {
                _loading = false;
            }

            if (BgCanvas != null)
            {
                BgCanvas.Visibility = _settings.AnimationsEnabled ? Visibility.Visible : Visibility.Collapsed;
            }
            UpdateHotkeyLabel();
            RenderDrawPad();
            RefreshPreview();
            RefreshOverlay();
            UpdateStatus();
        }

        private void ReadControlsToConfig()
        {
            _current.ShowDot = ChkDot.IsChecked == true;
            _current.ShowLines = ChkLines.IsChecked == true;
            _current.ShowCircle = ChkCircle.IsChecked == true;
            _current.ShowX = ChkX.IsChecked == true;
            _current.ShowOutline = ChkOutline.IsChecked == true;
            _current.PerSide = ChkPerSide.IsChecked == true;
            _current.UseImage = ChkImage.IsChecked == true;
            _current.ImageTint = ChkImageTint.IsChecked == true;

            _current.DotSize = SldDotSize.Value;
            _current.LineLength = SldLineLength.Value;
            _current.Gap = SldGap.Value;
            _current.Thickness = SldThickness.Value;
            _current.CircleRadius = SldCircleRadius.Value;
            _current.CircleThickness = SldCircleThickness.Value;
            _current.Opacity = SldOpacity.Value / 100.0;
            _current.OutlineThickness = SldOutline.Value;
            _current.ImageScale = SldImageScale.Value / 100.0;
            _current.DrawMode = ChkDrawMode.IsChecked == true;
            _current.DrawSize = SldDrawSize.Value;
            _current.RoundLineEnds = ComboLineEnds.SelectedIndex == 1;
            _current.DotSquare = ComboDotShape.SelectedIndex == 1;
            _current.OutlineColorMode = OutlineModeFromIndex(ComboOutlineColor.SelectedIndex);

            if (SldPosX.Maximum > 0) _current.RatioX = SldPosX.Value / SldPosX.Maximum;
            if (SldPosY.Maximum > 0) _current.RatioY = SldPosY.Value / SldPosY.Maximum;
        }

        private void UpdateSliderLabels()
        {
            ValDotSize.Text = ((int)Math.Round(SldDotSize.Value)).ToString();
            ValLineLength.Text = ((int)Math.Round(SldLineLength.Value)).ToString();
            ValGap.Text = ((int)Math.Round(SldGap.Value)).ToString();
            ValThickness.Text = ((int)Math.Round(SldThickness.Value)).ToString();
            ValCircleRadius.Text = ((int)Math.Round(SldCircleRadius.Value)).ToString();
            ValCircleThickness.Text = ((int)Math.Round(SldCircleThickness.Value)).ToString();
            ValOpacity.Text = ((int)Math.Round(SldOpacity.Value)).ToString() + "%";
            ValOutline.Text = ((int)Math.Round(SldOutline.Value)).ToString();
            ValImageScale.Text = ((int)Math.Round(SldImageScale.Value)).ToString() + "%";
            ValOverlayOpacity.Text = ((int)Math.Round(SldOverlayOpacity.Value)).ToString() + "%";
        }

        private void UpdatePositionLabels()
        {
            ValPosX.Text = ((int)Math.Round(SldPosX.Value)).ToString();
            ValPosY.Text = ((int)Math.Round(SldPosY.Value)).ToString();
        }

        private void UpdateEnableStates()
        {
            bool image = ChkImage.IsChecked == true;
            bool para = !image;
            bool linesActive = ChkLines.IsChecked == true || ChkX.IsChecked == true;
            SldDotSize.IsEnabled = para && ChkDot.IsChecked == true;
            SldLineLength.IsEnabled = para && linesActive;
            SldGap.IsEnabled = para && linesActive;
            SldThickness.IsEnabled = para && linesActive;
            SldCircleRadius.IsEnabled = para && ChkCircle.IsChecked == true;
            SldCircleThickness.IsEnabled = para && ChkCircle.IsChecked == true;
            SldOutline.IsEnabled = para && ChkOutline.IsChecked == true;
            SldImageScale.IsEnabled = image;
            ChkImageTint.IsEnabled = image;
            bool sideActive = para && ChkPerSide.IsChecked == true;
            SideCombo.IsEnabled = sideActive;
            SldSideLength.IsEnabled = sideActive;
            SldSideGap.IsEnabled = sideActive;
            SldSideThick.IsEnabled = sideActive;
            bool drawActive = ChkDrawMode.IsChecked == true;
            SldDrawThickness.IsEnabled = drawActive;
            SldDrawSize.IsEnabled = drawActive;
            BtnUndoDraw.IsEnabled = drawActive;
            BtnClearDraw.IsEnabled = drawActive;
            ComboLineEnds.IsEnabled = para && linesActive;
            ComboDotShape.IsEnabled = para && ChkDot.IsChecked == true;
            ComboOutlineColor.IsEnabled = para && ChkOutline.IsChecked == true;
        }

        private void PopulatePositionSliders()
        {
            var scr = CurrentScreen;
            _loading = true;
            try
            {
                SldPosX.Maximum = scr.Bounds.Width;
                SldPosY.Maximum = scr.Bounds.Height;
                SldPosX.Value = _current.RatioX * scr.Bounds.Width;
                SldPosY.Value = _current.RatioY * scr.Bounds.Height;
            }
            finally
            {
                _loading = false;
            }
            UpdatePositionLabels();
        }

        // ---------------------------------------------------------------- edit plumbing

        private void AfterStyleEdit()
        {
            _activePresetId = null;
            HighlightPresetButtons();
            RefreshPreview();
            RefreshOverlay();
            SetStatus(_loc.Get("modified_status"));
            ScheduleSaveSettings();
        }

        private void OnConfigEdited()
        {
            if (_loading) return;
            ReadControlsToConfig();
            UpdateSliderLabels();
            UpdateEnableStates();
            AfterStyleEdit();
        }

        private void ConfigSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            OnConfigEdited();
        }

        private void ConfigCheck_Changed(object sender, RoutedEventArgs e)
        {
            OnConfigEdited();
        }

        private void PositionSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;
            ReadControlsToConfig();
            UpdatePositionLabels();
            AfterStyleEdit();
        }

        private void SetStatus(string text)
        {
            LblStatus.Text = text;
        }

        private void UpdateStatus()
        {
            bool show = ChkShowOverlay != null && ChkShowOverlay.IsChecked == true;
            LblStatus.Text = _loc.Get(show ? "overlay_active" : "overlay_hidden");
        }

        // ---------------------------------------------------------------- overlay

        private void RefreshPreview()
        {
            if (PreviewCanvas == null || _current == null) return;
            double w = PreviewCanvas.ActualWidth > 0 ? PreviewCanvas.ActualWidth : 500;
            double h = PreviewCanvas.ActualHeight > 0 ? PreviewCanvas.ActualHeight : 185;
            CrosshairRenderer.Draw(PreviewCanvas, w / 2.0, h / 2.0, _current, _previewZoom ? 2.0 : 1.0);
            if (_settings.PreviewGuides)
            {
                var guideBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255));
                var dash = new DoubleCollection { 4, 4 };
                var horizontal = new System.Windows.Shapes.Line
                {
                    X1 = 0, X2 = w, Y1 = h / 2.0, Y2 = h / 2.0,
                    Stroke = guideBrush, StrokeThickness = 1, StrokeDashArray = dash
                };
                var vertical = new System.Windows.Shapes.Line
                {
                    X1 = w / 2.0, X2 = w / 2.0, Y1 = 0, Y2 = h,
                    Stroke = guideBrush, StrokeThickness = 1, StrokeDashArray = dash
                };
                PreviewCanvas.Children.Add(horizontal);
                PreviewCanvas.Children.Add(vertical);
            }
        }

        private void PreviewCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            RefreshPreview();
        }

        private void RefreshOverlay(bool forceSetup = false)
        {
            if (_loc == null || _current == null) return;

            bool show = ChkShowOverlay != null && ChkShowOverlay.IsChecked == true;
            BtnToggleOverlay.Content = _loc.Get(show ? "hide_overlay" : "show_overlay");

            if (!show)
            {
                if (_overlay != null) _overlay.Hide();
                UpdateStatus();
                UpdateTrayTexts();
                return;
            }

            if (_overlay == null)
            {
                _overlay = new OverlayWindow();
                _overlay.PositionDragged += Overlay_OnPositionDragged;
            }

            var dip = GetScreenDipBounds(CurrentScreen);
            bool boundsMatch = Math.Abs(_overlay.Left - dip.X) < 2 &&
                               Math.Abs(_overlay.Top - dip.Y) < 2 &&
                               Math.Abs(_overlay.Width - dip.Width) < 2 &&
                               Math.Abs(_overlay.Height - dip.Height) < 2;
            if (forceSetup || !boundsMatch)
            {
                _overlay.SetupBounds(dip.X, dip.Y, dip.Width, dip.Height);
            }

            if (!_overlay.IsVisible) _overlay.Show();
            _overlay.GlobalOpacity = _settings.OverlayOpacity;
            _overlay.ShowConfig(_current, ChkLock.IsChecked == true);
            UpdateStatus();
            UpdateTrayTexts();
        }

        private void Overlay_OnPositionDragged(double ratioX, double ratioY)
        {
            _current.RatioX = ratioX;
            _current.RatioY = ratioY;
            PopulatePositionSliders();
            _activePresetId = null;
            HighlightPresetButtons();
            SetStatus(_loc.Get("modified_status"));
            ScheduleSaveSettings();
        }

        private void BtnToggleOverlay_Click(object sender, RoutedEventArgs e)
        {
            ChkShowOverlay.IsChecked = !(ChkShowOverlay.IsChecked == true);
        }

        private void BtnCenterTop_Click(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _current.RatioX = 0.5;
            _current.RatioY = 0.5;
            PopulatePositionSliders();
            AfterStyleEdit();
        }

        private void ShowOverlayCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            RefreshOverlay();
            ScheduleSaveSettings();
        }

        private void LockCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            RefreshOverlay();
            ScheduleSaveSettings();
        }

        private void StartWindowsCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            bool enabled = ChkStartWindows.IsChecked == true;
            SetAutostart(enabled);
            _settings.StartWithWindows = enabled;
            ScheduleSaveSettings();
        }

        // ---------------------------------------------------------------- color

        private void BuildSwatches()
        {
            SwatchesPanel.Children.Clear();
            foreach (string hex in SwatchHexes)
            {
                string captured = hex;
                var button = new Button
                {
                    Width = 44,
                    Height = 38,
                    Margin = new Thickness(0, 0, 10, 10),
                    Padding = new Thickness(0),
                    Tag = captured,
                    ToolTip = captured,
                    Content = new Border
                    {
                        Width = 36,
                        Height = 28,
                        Background = BrushFromHex(captured),
                        CornerRadius = new CornerRadius(6)
                    }
                };
                button.Click += (s, e) =>
                {
                    if (_loading) return;
                    _current.ColorHex = captured;
                    UpdateColorUI();
                    AfterStyleEdit();
                };
                SwatchesPanel.Children.Add(button);
            }
        }

        private void UpdateColorUI()
        {
            TxtColorHex.Text = _current.ColorHex;
            foreach (Button button in SwatchesPanel.Children.OfType<Button>())
            {
                bool selected = string.Equals(button.Tag as string, _current.ColorHex, StringComparison.OrdinalIgnoreCase);
                button.BorderBrush = selected ? WhiteBorderBrush : NormalBorderBrush;
                button.BorderThickness = new Thickness(selected ? 2 : 1);
            }
        }

        private void BtnCustomColor_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Dialogs.ColorPickerDialog(_loc, _current.ColorHex);
            dialog.Owner = this;
            if (dialog.ShowDialog() == true)
            {
                _current.ColorHex = dialog.ColorHex.ToUpperInvariant();
                UpdateColorUI();
                AfterStyleEdit();
            }
        }

        // ---------------------------------------------------------------- monitors / language

        private void PopulateMonitors()
        {
            int previous = MonitorCombo.SelectedIndex >= 0
                ? MonitorCombo.SelectedIndex
                : ResolveMonitorIndex();

            _monitorPopulating = true;
            try
            {
                MonitorCombo.Items.Clear();
                for (int i = 0; i < _screens.Length; i++)
                {
                    var scr = _screens[i];
                    string label = string.Format(_loc.Get("display_name"), i + 1) +
                                   " (" + scr.Bounds.Width + "×" + scr.Bounds.Height + ")";
                    MonitorCombo.Items.Add(label);
                }
                int index = previous;
                if (index < 0 || index >= _screens.Length) index = 0;
                MonitorCombo.SelectedIndex = index;
                _current.MonitorIndex = index;
                _current.MonitorDeviceName = _screens[index].DeviceName;
            }
            finally
            {
                _monitorPopulating = false;
            }
        }

        private void MonitorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || _monitorPopulating) return;
            if (MonitorCombo.SelectedIndex < 0) return;
            _current.MonitorIndex = MonitorCombo.SelectedIndex;
            _current.MonitorDeviceName = CurrentScreen.DeviceName;
            PopulatePositionSliders();
            RefreshOverlay(true);
            ScheduleSaveSettings();
        }

        private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            int index = LanguageCombo.SelectedIndex;
            var language = index == 1 ? AppLanguage.Ru : index == 2 ? AppLanguage.De : AppLanguage.En;
            _loc.SetLanguage(language);
            _settings.Language = _loc.Code;
            ApplyLanguage();
            SaveSettingsNow();
        }

        private void ApplyLanguage()
        {
            ApplyLanguageToNode(this);
            PopulateMonitors();
            int langIndex = _loc.Current == AppLanguage.Ru ? 1 : _loc.Current == AppLanguage.De ? 2 : 0;
            if (LanguageCombo.SelectedIndex != langIndex)
            {
                _loading = true;
                try { LanguageCombo.SelectedIndex = langIndex; }
                finally { _loading = false; }
            }
            RebuildGallery();
            PopulateSides();
            PopulateSideSliders(false);
            PopulateNewCombos();
            ApplyPreviewScene();
            UpdateHotkeyLabel();
            UpdateImageNameLabel();
            UpdateLastGameLabel();
            RebuildProfiles();
            RefreshOverlay();
            UpdateTrayTexts();
        }

        private void ApplyLanguageToNode(DependencyObject node)
        {
            int count = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(node, i);
                var framework = child as FrameworkElement;
                string tag = framework != null ? framework.Tag as string : null;
                if (tag != null && _loc.Has(tag))
                {
                    if (child is TextBlock)
                    {
                        ((TextBlock)child).Text = _loc.Get(tag);
                    }
                    else if (child is Button)
                    {
                        ((Button)child).Content = _loc.Get(tag);
                    }
                    else if (child is CheckBox)
                    {
                        ((CheckBox)child).Content = _loc.Get(tag);
                    }
                }
                ApplyLanguageToNode(child);
            }
        }

        // ---------------------------------------------------------------- presets gallery

        private void RebuildGallery()
        {
            if (PresetsPanel == null) return;
            PresetsPanel.Children.Clear();

            IEnumerable<CrosshairConfig> all = _builtIns.Concat(_userPresets);
            if (ChkFavOnly != null && ChkFavOnly.IsChecked == true)
            {
                all = all.Where(c => c.IsFavourite);
            }
            if (!string.IsNullOrWhiteSpace(_presetSearchText))
            {
                string query = _presetSearchText.Trim();
                all = all.Where(c => DisplayName(c).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            var ordered = all
                .OrderByDescending(c => c.IsFavourite)
                .ThenByDescending(c => c.IsBuiltIn)
                .ThenBy(c => DisplayName(c), StringComparer.CurrentCulture)
                .ToList();

            foreach (var cfg in ordered)
            {
                PresetsPanel.Children.Add(CreatePresetButton(cfg));
            }

            TxtNoPresets.Visibility = ordered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (ordered.Count == 0 && !string.IsNullOrWhiteSpace(_presetSearchText))
            {
                TxtNoPresets.Text = _loc.Get("no_search_results");
            }
            HighlightPresetButtons();
            RefreshFavHotkeys();
        }

        private Button CreatePresetButton(CrosshairConfig cfg)
        {
            var button = new Button
            {
                Width = 112,
                Height = 94,
                Margin = new Thickness(0, 0, 7, 7),
                Padding = new Thickness(6),
                Tag = cfg.Id,
                ToolTip = DisplayName(cfg)
            };

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var canvas = new Canvas { Width = 88, Height = 54, HorizontalAlignment = HorizontalAlignment.Center };
            CrosshairRenderer.Draw(canvas, 44, 27, cfg, 0.65);
            Grid.SetRow(canvas, 0);
            grid.Children.Add(canvas);

            var star = new TextBlock
            {
                Text = "★",
                FontSize = 15,
                Foreground = cfg.IsFavourite
                    ? new SolidColorBrush(Colors.White)
                    : new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66)),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false
            };
            Grid.SetRow(star, 0);
            grid.Children.Add(star);

            var nameText = new TextBlock
            {
                Text = DisplayName(cfg),
                FontSize = 11,
                Foreground = new SolidColorBrush(Colors.White),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 3, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 98
            };
            Grid.SetRow(nameText, 1);
            grid.Children.Add(nameText);

            button.Content = grid;
            button.ContextMenu = CreatePresetMenu(cfg);
            button.Click += (s, e) => ApplyPreset(cfg);
            return button;
        }

        private ContextMenu CreatePresetMenu(CrosshairConfig cfg)
        {
            var menu = new ContextMenu();
            menu.Items.Add(MenuItem(_loc.Get("apply_preset"), () => ApplyPreset(cfg)));
            menu.Items.Add(MenuItem(_loc.Get(cfg.IsFavourite ? "fav_remove" : "fav_add"), () => ToggleFavourite(cfg)));
            menu.Items.Add(MenuItem(_loc.Get("duplicate"), () => DuplicatePreset(cfg)));
            if (!cfg.IsBuiltIn)
            {
                menu.Items.Add(MenuItem(_loc.Get("rename"), () => RenamePreset(cfg)));
                menu.Items.Add(MenuItem(_loc.Get("delete"), () => DeletePreset(cfg)));
            }
            return menu;
        }

        private MenuItem MenuItem(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (s, e) => action();
            return item;
        }

        private void HighlightPresetButtons()
        {
            if (PresetsPanel == null) return;
            foreach (Button button in PresetsPanel.Children.OfType<Button>())
            {
                bool active = string.Equals(button.Tag as string, _activePresetId, StringComparison.Ordinal);
                button.BorderBrush = active ? WhiteBorderBrush : NormalBorderBrush;
                button.BorderThickness = new Thickness(active ? 2 : 1);
                button.Background = active ? ActiveButtonBrush : NormalButtonBrush;
            }
        }

        private void ApplyPreset(CrosshairConfig cfg)
        {
            double ratioX = _current.RatioX;
            double ratioY = _current.RatioY;
            int monitor = _current.MonitorIndex;
            string monitorDevice = _current.MonitorDeviceName;

            _current = cfg.Clone();
            if (cfg.IsBuiltIn)
            {
                // Built-ins only carry the style; keep the user's screen position.
                _current.RatioX = ratioX;
                _current.RatioY = ratioY;
                _current.MonitorIndex = monitor;
                _current.MonitorDeviceName = monitorDevice;
            }

            _activePresetId = cfg.Id;
            PopulateControls();
            RebuildGallery();
            SetStatus(string.Format(_loc.Get("applied_status"), DisplayName(cfg)));
            SaveSettingsNow();
        }

        private void ToggleFavourite(CrosshairConfig cfg)
        {
            cfg.IsFavourite = !cfg.IsFavourite;
            if (!cfg.IsBuiltIn)
            {
                _store.SaveUserPresets(_userPresets);
            }
            SaveSettingsNow();
            RebuildGallery();
        }

        private void DuplicatePreset(CrosshairConfig cfg)
        {
            var clone = cfg.Clone();
            clone.Id = Guid.NewGuid().ToString("N");
            clone.IsBuiltIn = false;
            clone.IsFavourite = false;
            clone.Name = DisplayName(cfg) + " " + _loc.Get("copy_suffix");
            _userPresets.Add(clone);
            _store.SaveUserPresets(_userPresets);
            RebuildGallery();
        }

        private void RenamePreset(CrosshairConfig cfg)
        {
            var dialog = new Dialogs.SavePresetDialog(_loc, "rename_title", "save", cfg.Name);
            dialog.Owner = this;
            if (dialog.ShowDialog() == true && dialog.PresetName.Length > 0)
            {
                cfg.Name = dialog.PresetName;
                _store.SaveUserPresets(_userPresets);
                RebuildGallery();
            }
        }

        private void DeletePreset(CrosshairConfig cfg)
        {
            var result = MessageBox.Show(
                this,
                string.Format(_loc.Get("delete_confirm"), DisplayName(cfg)),
                _loc.Get("delete"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;

            _userPresets.Remove(cfg);
            if (string.Equals(_activePresetId, cfg.Id, StringComparison.Ordinal))
                _activePresetId = null;
            _store.SaveUserPresets(_userPresets);
            RebuildGallery();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string initial;
            var active = FindPresetById(_activePresetId);
            if (active != null)
                initial = DisplayName(active);
            else
                initial = string.Format(_loc.Get("my_crosshair_n"), _userPresets.Count + 1);

            var dialog = new Dialogs.SavePresetDialog(_loc, "save_title", "save", initial);
            dialog.Owner = this;
            if (dialog.ShowDialog() != true) return;

            string name = dialog.PresetName;
            if (name.Length == 0) return;

            var clone = _current.Clone();
            var existing = _userPresets.FirstOrDefault(
                p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                int index = _userPresets.IndexOf(existing);
                clone.Id = existing.Id;
                clone.IsFavourite = existing.IsFavourite;
                clone.IsBuiltIn = false;
                clone.Name = name;
                _userPresets[index] = clone;
            }
            else
            {
                clone.Id = Guid.NewGuid().ToString("N");
                clone.IsBuiltIn = false;
                clone.IsFavourite = false;
                clone.Name = name;
                _userPresets.Add(clone);
            }

            _current.Name = name;
            _activePresetId = clone.Id;
            _store.SaveUserPresets(_userPresets);
            RebuildGallery();
            SetStatus(string.Format(_loc.Get("saved_status"), name));
            SaveSettingsNow();
        }

        private CrosshairConfig FindPresetById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var cfg in _builtIns.Concat(_userPresets))
            {
                if (string.Equals(cfg.Id, id, StringComparison.Ordinal)) return cfg;
            }
            return null;
        }

        private void BtnMyCrosshairs_Click(object sender, RoutedEventArgs e)
        {
            TxtSecPresets.BringIntoView();
        }

        private void BtnShareCode_Click(object sender, RoutedEventArgs e)
        {
            string name;
            if (_current.IsBuiltIn)
                name = DisplayName(_current);
            else if (!string.IsNullOrWhiteSpace(_current.Name))
                name = _current.Name;
            else
            {
                var active = FindPresetById(_activePresetId);
                name = active != null
                    ? DisplayName(active)
                    : string.Format(_loc.Get("my_crosshair_n"), _userPresets.Count + 1);
            }

            string code = ShareCodeService.Encode(_current, name);
            var dialog = new Dialogs.ShareCodeDialog(_loc, code);
            dialog.Owner = this;
            dialog.ShowDialog();
        }

        private void BtnImportCode_Click(object sender, RoutedEventArgs e)
        {
            while (true)
            {
                var dialog = new Dialogs.ImportCodeDialog(_loc);
                dialog.Owner = this;
                if (dialog.ShowDialog() != true) return;

                CrosshairConfig imported;
                try
                {
                    imported = ShareCodeService.Decode(dialog.CodeText);
                }
                catch (FormatException)
                {
                    MessageBox.Show(
                        this,
                        _loc.Get("invalid_code"),
                        _loc.Get("import_title"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    continue;
                }

                imported.Id = Guid.NewGuid().ToString("N");
                imported.IsBuiltIn = false;
                imported.IsFavourite = false;
                if (string.IsNullOrWhiteSpace(imported.Name))
                    imported.Name = string.Format(_loc.Get("my_crosshair_n"), _userPresets.Count + 1);
                // Imported codes carry style only — keep the user's screen position.
                imported.RatioX = _current.RatioX;
                imported.RatioY = _current.RatioY;
                imported.MonitorIndex = _current.MonitorIndex;
                imported.MonitorDeviceName = _current.MonitorDeviceName;

                _userPresets.Add(imported);
                _store.SaveUserPresets(_userPresets);
                ApplyPreset(imported);
                return;
            }
        }

        private void FavOnly_Changed(object sender, RoutedEventArgs e)
        {
            if (PresetsPanel == null) return;
            RebuildGallery();
        }

        // ---------------------------------------------------------------- per-side lines

        private static readonly string[] SideKeys = { "side_top", "side_bottom", "side_left", "side_right" };

        private void PopulateSides()
        {
            if (SideCombo == null) return;
            _sidePopulating = true;
            try
            {
                SideCombo.Items.Clear();
                foreach (string key in SideKeys) SideCombo.Items.Add(_loc.Get(key));
                int index = Math.Max(0, Math.Min(3, _selectedSideIndex));
                SideCombo.SelectedIndex = index;
                _selectedSideIndex = index;
            }
            finally
            {
                _sidePopulating = false;
            }
        }

        private double GetSideLength(int side)
        {
            switch (side)
            {
                case 0: return _current.LengthTop > 0 ? _current.LengthTop : _current.LineLength;
                case 1: return _current.LengthBottom > 0 ? _current.LengthBottom : _current.LineLength;
                case 2: return _current.LengthLeft > 0 ? _current.LengthLeft : _current.LineLength;
                default: return _current.LengthRight > 0 ? _current.LengthRight : _current.LineLength;
            }
        }

        private double GetSideGap(int side)
        {
            switch (side)
            {
                case 0: return _current.GapTop > 0 ? _current.GapTop : _current.Gap;
                case 1: return _current.GapBottom > 0 ? _current.GapBottom : _current.Gap;
                case 2: return _current.GapLeft > 0 ? _current.GapLeft : _current.Gap;
                default: return _current.GapRight > 0 ? _current.GapRight : _current.Gap;
            }
        }

        private double GetSideThick(int side)
        {
            switch (side)
            {
                case 0: return _current.ThickTop > 0 ? _current.ThickTop : _current.Thickness;
                case 1: return _current.ThickBottom > 0 ? _current.ThickBottom : _current.Thickness;
                case 2: return _current.ThickLeft > 0 ? _current.ThickLeft : _current.Thickness;
                default: return _current.ThickRight > 0 ? _current.ThickRight : _current.Thickness;
            }
        }

        private void PopulateSideSliders(bool manageLoading = true)
        {
            bool previous = _loading;
            if (manageLoading) _loading = true;
            try
            {
                SldSideLength.Value = GetSideLength(_selectedSideIndex);
                SldSideGap.Value = GetSideGap(_selectedSideIndex);
                SldSideThick.Value = GetSideThick(_selectedSideIndex);
                UpdateSideLabels();
            }
            finally
            {
                if (manageLoading) _loading = previous;
            }
        }

        private void UpdateSideLabels()
        {
            ValSideLength.Text = ((int)Math.Round(SldSideLength.Value)).ToString();
            ValSideGap.Text = ((int)Math.Round(SldSideGap.Value)).ToString();
            ValSideThick.Text = ((int)Math.Round(SldSideThick.Value)).ToString();
        }

        private void SideCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || _sidePopulating) return;
            _selectedSideIndex = SideCombo.SelectedIndex;
            PopulateSideSliders();
        }

        private void SideSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;
            switch (_selectedSideIndex)
            {
                case 0:
                    _current.LengthTop = SldSideLength.Value; _current.GapTop = SldSideGap.Value; _current.ThickTop = SldSideThick.Value; break;
                case 1:
                    _current.LengthBottom = SldSideLength.Value; _current.GapBottom = SldSideGap.Value; _current.ThickBottom = SldSideThick.Value; break;
                case 2:
                    _current.LengthLeft = SldSideLength.Value; _current.GapLeft = SldSideGap.Value; _current.ThickLeft = SldSideThick.Value; break;
                default:
                    _current.LengthRight = SldSideLength.Value; _current.GapRight = SldSideGap.Value; _current.ThickRight = SldSideThick.Value; break;
            }
            UpdateSideLabels();
            AfterStyleEdit();
        }

        // ---------------------------------------------------------------- image crosshair

        private void BtnChooseImage_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = _loc.Get("choose_image"),
                Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tiff|All files|*.*"
            };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                Directory.CreateDirectory(CrosshairRenderer.ImagesFolderPath);
                string ext = Path.GetExtension(dlg.FileName);
                if (string.IsNullOrWhiteSpace(ext)) ext = ".png";
                string file = Guid.NewGuid().ToString("N") + ext.ToLowerInvariant();
                File.Copy(dlg.FileName, Path.Combine(CrosshairRenderer.ImagesFolderPath, file), false);

                bool wasChecked = ChkImage.IsChecked == true;
                _current.ImageFile = file;
                UpdateImageNameLabel();
                if (wasChecked)
                    OnConfigEdited();
                else
                    ChkImage.IsChecked = true;
            }
            catch
            {
                SetStatus(_loc.Get("no_image"));
            }
        }

        private void UpdateImageNameLabel()
        {
            if (TxtCurrentImage == null || _loc == null) return;
            TxtCurrentImage.Text = string.IsNullOrWhiteSpace(_current.ImageFile)
                ? _loc.Get("no_image")
                : Path.GetFileName(_current.ImageFile);
        }

        // ---------------------------------------------------------------- preview helpers

        private void PopulateNewCombos()
        {
            if (ComboLineEnds == null) return;
            _populatingCombos = true;
            try
            {
                ComboLineEnds.Items.Clear();
                ComboLineEnds.Items.Add(_loc.Get("ends_square"));
                ComboLineEnds.Items.Add(_loc.Get("ends_round"));
                ComboLineEnds.SelectedIndex = _current.RoundLineEnds ? 1 : 0;

                ComboDotShape.Items.Clear();
                ComboDotShape.Items.Add(_loc.Get("shape_round"));
                ComboDotShape.Items.Add(_loc.Get("shape_square"));
                ComboDotShape.SelectedIndex = _current.DotSquare ? 1 : 0;

                ComboOutlineColor.Items.Clear();
                ComboOutlineColor.Items.Add(_loc.Get("outline_auto"));
                ComboOutlineColor.Items.Add(_loc.Get("outline_black"));
                ComboOutlineColor.Items.Add(_loc.Get("outline_white"));
                ComboOutlineColor.SelectedIndex = OutlineModeIndex(_current.OutlineColorMode);
            }
            finally
            {
                _populatingCombos = false;
            }
        }

        private static int OutlineModeIndex(string mode)
        {
            if (string.Equals(mode, "Black", StringComparison.OrdinalIgnoreCase)) return 1;
            if (string.Equals(mode, "White", StringComparison.OrdinalIgnoreCase)) return 2;
            return 0;
        }

        private static string OutlineModeFromIndex(int index)
        {
            return index == 1 ? "Black" : index == 2 ? "White" : "Auto";
        }

        private void StyleCombo_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || _populatingCombos) return;
            OnConfigEdited();
        }

        private void PreviewGuidesCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _settings.PreviewGuides = ChkPreviewGuides.IsChecked == true;
            RefreshPreview();
            ScheduleSaveSettings();
        }

        private void OverlayOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;
            _settings.OverlayOpacity = SldOverlayOpacity.Value / 100.0;
            ValOverlayOpacity.Text = ((int)Math.Round(SldOverlayOpacity.Value)).ToString() + "%";
            if (_overlay != null)
            {
                _overlay.GlobalOpacity = _settings.OverlayOpacity;
                _overlay.Draw();
            }
            ScheduleSaveSettings();
        }

        private void StartMinimizedCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _settings.StartMinimized = ChkStartMinimized.IsChecked == true;
            ScheduleSaveSettings();
        }

        private void BtnNudge_Click(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var scr = CurrentScreen;
            double stepX = 1.0 / Math.Max(1, scr.Bounds.Width);
            double stepY = 1.0 / Math.Max(1, scr.Bounds.Height);
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                stepX *= 10;
                stepY *= 10;
            }
            string name = (sender as FrameworkElement) != null ? ((FrameworkElement)sender).Name : "";
            if (name == "BtnNudgeLeft") _current.RatioX -= stepX;
            else if (name == "BtnNudgeRight") _current.RatioX += stepX;
            else if (name == "BtnNudgeUp") _current.RatioY -= stepY;
            else if (name == "BtnNudgeDown") _current.RatioY += stepY;
            _current.RatioX = Math.Max(0, Math.Min(1, _current.RatioX));
            _current.RatioY = Math.Max(0, Math.Min(1, _current.RatioY));
            PopulatePositionSliders();
            AfterStyleEdit();
        }

        private void BtnCenterAxis_Click(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            string name = (sender as FrameworkElement) != null ? ((FrameworkElement)sender).Name : "";
            if (name == "BtnCenterX") _current.RatioX = 0.5;
            else if (name == "BtnCenterY") _current.RatioY = 0.5;
            PopulatePositionSliders();
            AfterStyleEdit();
        }

        private void DrawModeCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _current.DrawMode = ChkDrawMode.IsChecked == true;
            DrawPadBorder.Visibility = _current.DrawMode ? Visibility.Visible : Visibility.Collapsed;
            AnimatePreviewHeight(_current.DrawMode ? 400 : 250);
            UpdateEnableStates();
            RenderDrawPad();
            AfterStyleEdit();
        }

        private void AnimatePreviewHeight(double toHeight)
        {
            var anim = new DoubleAnimation(toHeight, TimeSpan.FromSeconds(0.35));
            Storyboard.SetTarget(anim, PreviewBorder);
            Storyboard.SetTargetProperty(anim, new PropertyPath("Height"));
            var storyboard = new Storyboard();
            storyboard.Children.Add(anim);
            storyboard.Begin(PreviewBorder, true);
        }

        private DrawPoint NormalizePadPoint(Point p)
        {
            double w = Math.Max(1, DrawPadCanvas.ActualWidth);
            double h = Math.Max(1, DrawPadCanvas.ActualHeight);
            return new DrawPoint
            {
                X = Math.Max(0, Math.Min(1, p.X / w)),
                Y = Math.Max(0, Math.Min(1, p.Y / h))
            };
        }

        private void LogUpdate(string message)
        {
            try
            {
                Directory.CreateDirectory(_store.DataDirectory);
                File.AppendAllText(Path.Combine(_store.DataDirectory, "update.log"),
                    DateTime.Now.ToString("o") + " " + message + Environment.NewLine);
            }
            catch { }
        }

        private void DrawPad_MouseDown(object sender, MouseButtonEventArgs e)
        {
            LogUpdate("DrawDown mode=" + _current.DrawMode + " pos=" + e.GetPosition(DrawPadCanvas));
            if (!_current.DrawMode) return;
            _currentStroke = new DrawStroke
            {
                Thickness = SldDrawThickness.Value,
                Points = new List<DrawPoint> { NormalizePadPoint(e.GetPosition(DrawPadCanvas)) }
            };
            _current.DrawStrokes.Add(_currentStroke);
            _drawing = true;
            DrawPadCanvas.CaptureMouse();
            RenderDrawPad();
        }

        private void DrawPad_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_drawing || _currentStroke == null) return;
            var point = NormalizePadPoint(e.GetPosition(DrawPadCanvas));
            var last = _currentStroke.Points[_currentStroke.Points.Count - 1];
            double dx = point.X - last.X;
            double dy = point.Y - last.Y;
            if (dx * dx + dy * dy < 0.000016) return;
            _currentStroke.Points.Add(point);
            RenderDrawPad();
            RefreshPreview();
            if (_overlay != null && _overlay.IsVisible) _overlay.Draw();
        }

        private void DrawPad_MouseUp(object sender, MouseButtonEventArgs e)
        {
            LogUpdate("DrawUp drawing=" + _drawing);
            if (!_drawing) return;
            _drawing = false;
            DrawPadCanvas.ReleaseMouseCapture();
            _currentStroke = null;
            AfterStyleEdit();
        }

        private void RenderDrawPad()
        {
            if (DrawPadCanvas == null || _current == null) return;
            DrawPadCanvas.Children.Clear();
            if (_current.DrawStrokes == null) return;
            double w = DrawPadCanvas.ActualWidth > 0 ? DrawPadCanvas.ActualWidth : 400;
            double h = DrawPadCanvas.ActualHeight > 0 ? DrawPadCanvas.ActualHeight : 180;
            var brush = BrushFromHex(_current.ColorHex);
            foreach (var stroke in _current.DrawStrokes)
            {
                if (stroke.Points == null || stroke.Points.Count == 0) continue;
                double thick = Math.Max(1.5, stroke.Thickness * (w / 200.0));
                if (stroke.Points.Count == 1)
                {
                    var dot = new System.Windows.Shapes.Ellipse { Width = thick, Height = thick, Fill = brush };
                    Canvas.SetLeft(dot, stroke.Points[0].X * w - thick / 2);
                    Canvas.SetTop(dot, stroke.Points[0].Y * h - thick / 2);
                    DrawPadCanvas.Children.Add(dot);
                    continue;
                }
                var polyline = new System.Windows.Shapes.Polyline
                {
                    Stroke = brush,
                    StrokeThickness = thick,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round
                };
                foreach (var pt in stroke.Points) polyline.Points.Add(new Point(pt.X * w, pt.Y * h));
                DrawPadCanvas.Children.Add(polyline);
            }
        }

        private void DrawThickSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (ValDrawThickness != null)
                ValDrawThickness.Text = ((int)Math.Round(SldDrawThickness.Value)).ToString();
        }

        private void DrawSizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;
            ValDrawSize.Text = ((int)Math.Round(SldDrawSize.Value)).ToString() + "px";
            AfterStyleEdit();
        }

        private void BtnUndoDraw_Click(object sender, RoutedEventArgs e)
        {
            if (_current.DrawStrokes != null && _current.DrawStrokes.Count > 0)
                _current.DrawStrokes.RemoveAt(_current.DrawStrokes.Count - 1);
            RenderDrawPad();
            AfterStyleEdit();
        }

        private void BtnClearDraw_Click(object sender, RoutedEventArgs e)
        {
            if (_current.DrawStrokes != null) _current.DrawStrokes.Clear();
            RenderDrawPad();
            AfterStyleEdit();
        }

        private void BtnRandomize_Click(object sender, RoutedEventArgs e)
        {
            var rnd = new Random();
            _current.ShowDot = rnd.Next(2) == 0;
            _current.ShowLines = rnd.Next(2) == 0;
            _current.ShowCircle = rnd.Next(3) == 0;
            _current.ShowX = rnd.Next(4) == 0;
            if (!_current.ShowDot && !_current.ShowLines && !_current.ShowCircle && !_current.ShowX)
                _current.ShowDot = true;
            _current.ShowOutline = rnd.Next(2) == 0;
            _current.DotSize = rnd.Next(1, 7);
            _current.LineLength = rnd.Next(6, 27);
            _current.Gap = rnd.Next(0, 14);
            _current.Thickness = rnd.Next(1, 6);
            _current.CircleRadius = rnd.Next(10, 42);
            _current.CircleThickness = rnd.Next(1, 5);
            _current.Opacity = rnd.Next(70, 101) / 100.0;
            _current.OutlineThickness = rnd.Next(0, 3);
            _current.PerSide = false;
            _current.UseImage = false;
            _current.RoundLineEnds = rnd.Next(2) == 0;
            _current.DotSquare = rnd.Next(2) == 0;
            _current.OutlineColorMode = OutlineModeFromIndex(rnd.Next(3));
            _current.ColorHex = SwatchHexes[rnd.Next(SwatchHexes.Length)];

            _activePresetId = null;
            PopulateControls();
            HighlightPresetButtons();
            SetStatus(_loc.Get("modified_status"));
            ScheduleSaveSettings();
        }

        private void BtnResetDefaults_Click(object sender, RoutedEventArgs e)
        {
            var classic = _builtIns[1].Clone();
            classic.RatioX = _current.RatioX;
            classic.RatioY = _current.RatioY;
            classic.MonitorIndex = _current.MonitorIndex;
            classic.MonitorDeviceName = _current.MonitorDeviceName;
            _current = classic;
            _activePresetId = classic.Id;
            PopulateControls();
            RebuildGallery();
            SetStatus(string.Format(_loc.Get("applied_status"), DisplayName(classic)));
            SaveSettingsNow();
        }

        private void BtnPreviewZoom_Click(object sender, RoutedEventArgs e)
        {
            _previewZoom = !_previewZoom;
            BtnPreviewZoom.BorderBrush = _previewZoom ? WhiteBorderBrush : NormalBorderBrush;
            double borderWidth = _previewZoom ? 2 : 1;
            BtnPreviewZoom.BorderThickness = new Thickness(borderWidth, borderWidth, borderWidth, borderWidth);
            RefreshPreview();
        }

        // ---------------------------------------------------------------- 3D preview scene

        private void Initialize3DScene()
        {
            SceneModelVisual.Content = BuildSceneModel();
            _sceneStopwatch = System.Diagnostics.Stopwatch.StartNew();
            CompositionTarget.Rendering += OnSceneRendering;
        }

        private void OnSceneRendering(object sender, EventArgs e)
        {
            // Gentle FPS-style camera sway, only while the 3D scene is showing.
            // (Point3D sub-properties can't be storyboard-animated, hence manual ticks.)
            if (_previewSceneIndex != SceneKeys.Length - 1 || _sceneStopwatch == null) return;
            double t = _sceneStopwatch.Elapsed.TotalSeconds;
            SceneCamera.Position = new Point3D(
                0.35 * Math.Sin(t * 0.35),
                1.6 + 0.06 * Math.Sin(t * 0.9),
                6);
        }

        private Model3DGroup BuildSceneModel()
        {
            var group = new Model3DGroup();
            group.Children.Add(new AmbientLight { Color = Color.FromRgb(0x9A, 0x9A, 0x9E) });
            group.Children.Add(new DirectionalLight
            {
                Color = Colors.White,
                Direction = new Vector3D(-0.45, -1, -0.35)
            });

            var floorMat = new DiffuseMaterial(CheckerBrush());
            var wallMat = GrayMat(0x5A, 0x5E, 0x66);
            var darkMat = GrayMat(0x3A, 0x3D, 0x44);
            var crateMat = GrayMat(0x8A, 0x8A, 0x8A);
            var crateDarkMat = GrayMat(0x5F, 0x5F, 0x5F);
            var pillarMat = GrayMat(0x6E, 0x72, 0x7A);
            var mountainMat = GrayMat(0x7A, 0x7E, 0x85);
            var barrelMat = GrayMat(0x4A, 0x4D, 0x54);

            // Floor, back/side walls
            AddQuad(group, floorMat,
                new Point3D(-14, 0, 6), new Point3D(14, 0, 6),
                new Point3D(14, 0, -16), new Point3D(-14, 0, -16), 14, 11);
            AddQuad(group, wallMat,
                new Point3D(-14, 0, -14), new Point3D(14, 0, -14),
                new Point3D(14, 3, -14), new Point3D(-14, 3, -14));
            AddQuad(group, wallMat,
                new Point3D(-8, 0, 6), new Point3D(-8, 0, -14),
                new Point3D(-8, 5, -14), new Point3D(-8, 5, 6));
            AddQuad(group, darkMat,
                new Point3D(8, 0, -14), new Point3D(8, 0, 6),
                new Point3D(8, 5, 6), new Point3D(8, 5, -14));

            // Distant mountain peaks behind the low back wall
            AddTriangle(group, mountainMat,
                new Point3D(-12, 2.4, -13.5), new Point3D(-2, 2.8, -13.5), new Point3D(-7, 5.6, -13.5));
            AddTriangle(group, mountainMat,
                new Point3D(-2, 2.8, -13.5), new Point3D(8, 3.0, -13.5), new Point3D(3, 6.2, -13.5));
            AddTriangle(group, mountainMat,
                new Point3D(8, 3.0, -13.5), new Point3D(14, 2.6, -13.5), new Point3D(11, 5.0, -13.5));

            // Ceiling beams and pillars
            foreach (double z in new[] { -2.0, -6.0, -10.0 })
            {
                AddBox(group, new Point3D(0, 4.7, z), new Vector3D(16, 0.5, 0.7), darkMat);
            }
            foreach (double z in new[] { -6.0, -11.0 })
            {
                AddBox(group, new Point3D(-3.6, 2.5, z), new Vector3D(0.9, 5, 0.9), pillarMat);
                AddBox(group, new Point3D(3.6, 2.5, z), new Vector3D(0.9, 5, 0.9), pillarMat);
            }

            // Crates and barriers
            AddBox(group, new Point3D(-2.4, 0.6, -1.5), new Vector3D(1.2, 1.2, 1.2), crateMat);
            AddBox(group, new Point3D(-2.3, 1.75, -1.5), new Vector3D(1.1, 1.1, 1.1), crateDarkMat);
            AddBox(group, new Point3D(2.7, 0.55, -0.8), new Vector3D(1.1, 1.1, 1.1), crateMat);
            AddBox(group, new Point3D(2.7, 1.6, -0.8), new Vector3D(1.0, 1.0, 1.0), crateDarkMat);
            AddBox(group, new Point3D(-3.1, 0.5, -4.2), new Vector3D(1.0, 1.0, 1.0), crateDarkMat);
            AddBox(group, new Point3D(3.2, 0.6, -5.5), new Vector3D(1.2, 1.2, 1.2), crateMat);
            AddBox(group, new Point3D(-1.8, 0.5, -6), new Vector3D(3.2, 1.0, 0.8), pillarMat);
            AddBox(group, new Point3D(2.2, 0.5, -7.5), new Vector3D(2.8, 1.0, 0.8), darkMat);
            AddBox(group, new Point3D(-3.2, 0.6, -12.5), new Vector3D(1.2, 1.2, 1.2), crateDarkMat);
            AddBox(group, new Point3D(3.4, 0.6, -12.5), new Vector3D(1.2, 1.2, 1.2), crateMat);

            // Barrels
            AddCylinder(group, new Point3D(3.5, 0, -3.2), 0.42, 1.1, barrelMat);
            AddCylinder(group, new Point3D(4.3, 0, -4.1), 0.42, 1.1, barrelMat);
            AddCylinder(group, new Point3D(-3.9, 0, -4.6), 0.42, 1.1, barrelMat);

            // Watchtower far left
            foreach (double lx in new[] { -5.5, -4.1 })
            {
                foreach (double lz in new[] { -11.7, -10.3 })
                {
                    AddBox(group, new Point3D(lx, 2, lz), new Vector3D(0.18, 4, 0.18), darkMat);
                }
            }
            AddBox(group, new Point3D(-4.8, 4.1, -11), new Vector3D(2.2, 0.2, 2.2), crateDarkMat);
            AddBox(group, new Point3D(-4.8, 4.75, -11), new Vector3D(1.8, 1.1, 1.8), darkMat);
            AddBox(group, new Point3D(-4.8, 5.45, -11), new Vector3D(2.2, 0.25, 2.2), crateDarkMat);

            // Ruined building far right
            AddBox(group, new Point3D(5.5, 1.5, -12.5), new Vector3D(3, 3, 1.2), darkMat);
            AddBox(group, new Point3D(5.0, 3.3, -12.5), new Vector3D(1.6, 0.7, 1.2), darkMat);

            return group;
        }

        private static DiffuseMaterial GrayMat(byte r, byte g, byte b)
        {
            var mat = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(r, g, b)));
            mat.Freeze();
            return mat;
        }

        private static ImageBrush CheckerBrush()
        {
            var bmp = new WriteableBitmap(64, 64, 96, 96, PixelFormats.Bgra32, null);
            byte[] pixels = new byte[64 * 64 * 4];
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    byte v = (((x / 32) + (y / 32)) % 2 == 0) ? (byte)0x3F : (byte)0x5A;
                    int i = (y * 64 + x) * 4;
                    pixels[i] = v;
                    pixels[i + 1] = v;
                    pixels[i + 2] = v;
                    pixels[i + 3] = 255;
                }
            }
            bmp.WritePixels(new Int32Rect(0, 0, 64, 64), pixels, 64 * 4, 0);
            bmp.Freeze();
            var brush = new ImageBrush(bmp) { TileMode = TileMode.Tile, Stretch = Stretch.Fill };
            brush.Freeze();
            return brush;
        }

        private static void AddQuad(Model3DGroup group, Material material, Point3D a, Point3D b, Point3D c, Point3D d, double u = 1, double v = 1)
        {
            var geo = new MeshGeometry3D();
            geo.Positions = new Point3DCollection { a, b, c, d };
            var normal = Vector3D.CrossProduct(b - a, c - a);
            normal.Normalize();
            geo.Normals = new Vector3DCollection { normal, normal, normal, normal };
            geo.TextureCoordinates = new PointCollection
            {
                new Point(0, 0), new Point(u, 0), new Point(u, v), new Point(0, v)
            };
            geo.TriangleIndices = new Int32Collection { 0, 1, 2, 0, 2, 3 };
            geo.Freeze();
            var model = new GeometryModel3D(geo, material);
            model.Freeze();
            group.Children.Add(model);
        }

        private static void AddTriangle(Model3DGroup group, Material material, Point3D a, Point3D b, Point3D c)
        {
            var geo = new MeshGeometry3D();
            geo.Positions = new Point3DCollection { a, b, c };
            var normal = Vector3D.CrossProduct(b - a, c - a);
            normal.Normalize();
            geo.Normals = new Vector3DCollection { normal, normal, normal };
            geo.TextureCoordinates = new PointCollection { new Point(0, 0), new Point(1, 0), new Point(0.5, 1) };
            geo.TriangleIndices = new Int32Collection { 0, 1, 2 };
            geo.Freeze();
            var model = new GeometryModel3D(geo, material);
            model.Freeze();
            group.Children.Add(model);
        }

        private static void AddBox(Model3DGroup group, Point3D center, Vector3D size, Material material)
        {
            double x0 = center.X - size.X / 2, x1 = center.X + size.X / 2;
            double y0 = center.Y - size.Y / 2, y1 = center.Y + size.Y / 2;
            double z0 = center.Z - size.Z / 2, z1 = center.Z + size.Z / 2;
            // Front (+Z)
            AddQuad(group, material, new Point3D(x0, y0, z1), new Point3D(x1, y0, z1), new Point3D(x1, y1, z1), new Point3D(x0, y1, z1));
            // Back (-Z)
            AddQuad(group, material, new Point3D(x1, y0, z0), new Point3D(x0, y0, z0), new Point3D(x0, y1, z0), new Point3D(x1, y1, z0));
            // Right (+X)
            AddQuad(group, material, new Point3D(x1, y0, z1), new Point3D(x1, y0, z0), new Point3D(x1, y1, z0), new Point3D(x1, y1, z1));
            // Left (-X)
            AddQuad(group, material, new Point3D(x0, y0, z0), new Point3D(x0, y0, z1), new Point3D(x0, y1, z1), new Point3D(x0, y1, z0));
            // Top (+Y)
            AddQuad(group, material, new Point3D(x0, y1, z0), new Point3D(x0, y1, z1), new Point3D(x1, y1, z1), new Point3D(x1, y1, z0));
            // Bottom (-Y)
            AddQuad(group, material, new Point3D(x0, y0, z1), new Point3D(x0, y0, z0), new Point3D(x1, y0, z0), new Point3D(x1, y0, z1));
        }

        private static void AddCylinder(Model3DGroup group, Point3D centerBottom, double radius, double height, Material material)
        {
            var positions = new List<Point3D>();
            var normals = new List<Vector3D>();
            var uvs = new List<Point>();
            var indices = new List<int>();
            const int segments = 14;
            double topY = centerBottom.Y + height;

            for (int i = 0; i < segments; i++)
            {
                double a0 = 2 * Math.PI * i / segments;
                double a1 = 2 * Math.PI * (i + 1) / segments;
                var b0 = new Point3D(centerBottom.X + radius * Math.Cos(a0), centerBottom.Y, centerBottom.Z + radius * Math.Sin(a0));
                var b1 = new Point3D(centerBottom.X + radius * Math.Cos(a1), centerBottom.Y, centerBottom.Z + radius * Math.Sin(a1));
                var t1 = new Point3D(b1.X, topY, b1.Z);
                var t0 = new Point3D(b0.X, topY, b0.Z);
                int start = positions.Count;
                positions.AddRange(new[] { b1, b0, t0, t1 });
                normals.AddRange(new[]
                {
                    new Vector3D(Math.Cos(a1), 0, Math.Sin(a1)),
                    new Vector3D(Math.Cos(a0), 0, Math.Sin(a0)),
                    new Vector3D(Math.Cos(a0), 0, Math.Sin(a0)),
                    new Vector3D(Math.Cos(a1), 0, Math.Sin(a1))
                });
                uvs.AddRange(new[] { new Point(0, 0), new Point(1, 0), new Point(1, 1), new Point(0, 1) });
                indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }

            // Top cap (fan, wound for +Y normals)
            int capStart = positions.Count;
            positions.Add(new Point3D(centerBottom.X, topY, centerBottom.Z));
            normals.Add(new Vector3D(0, 1, 0));
            uvs.Add(new Point(0.5, 0.5));
            for (int i = 0; i < segments; i++)
            {
                double a = 2 * Math.PI * i / segments;
                positions.Add(new Point3D(centerBottom.X + radius * Math.Cos(a), topY, centerBottom.Z + radius * Math.Sin(a)));
                normals.Add(new Vector3D(0, 1, 0));
                uvs.Add(new Point(0.5 + 0.5 * Math.Cos(a), 0.5 + 0.5 * Math.Sin(a)));
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                indices.AddRange(new[] { capStart, capStart + 1 + next, capStart + 1 + i });
            }

            var geo = new MeshGeometry3D
            {
                Positions = new Point3DCollection(positions),
                Normals = new Vector3DCollection(normals),
                TextureCoordinates = new PointCollection(uvs),
                TriangleIndices = new Int32Collection(indices)
            };
            geo.Freeze();
            var model = new GeometryModel3D(geo, material);
            model.Freeze();
            group.Children.Add(model);
        }

        private void HighlightCard(Border card)
        {
            if (card == null) return;
            if (_highlightedCard != null && _highlightedCard != card) RestoreCardBorder(_highlightedCard);
            card.BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0xD3, 0xEE));
            card.BorderThickness = new Thickness(2, 2, 2, 2);
            _highlightedCard = card;
            if (_highlightTimer == null)
            {
                _highlightTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
                _highlightTimer.Tick += (s, e) =>
                {
                    _highlightTimer.Stop();
                    if (_highlightedCard != null)
                    {
                        RestoreCardBorder(_highlightedCard);
                        _highlightedCard = null;
                    }
                };
            }
            _highlightTimer.Stop();
            _highlightTimer.Start();
        }

        private static void RestoreCardBorder(Border card)
        {
            card.BorderBrush = new SolidColorBrush(Color.FromRgb(0x26, 0x26, 0x2E));
            card.BorderThickness = new Thickness(1, 1, 1, 1);
        }

        private void CategoryTab_Click(object sender, RoutedEventArgs e)
        {
            string name = (sender as FrameworkElement) != null ? ((FrameworkElement)sender).Name : "";
            UpdateCategoryTabs(name);
            switch (name)
            {
                case "TabPreview":
                    PreviewScroll.ScrollToTop();
                    HighlightCard(PreviewCard);
                    break;
                case "TabBuilder":
                    BuilderScroll.ScrollToTop();
                    HighlightCard(PartsCard);
                    break;
                case "TabPresets":
                    PresetsScroll.ScrollToTop();
                    HighlightCard(PresetsCard);
                    break;
                case "TabSettings":
                    OverlaySettingsCard.BringIntoView();
                    HighlightCard(OverlaySettingsCard);
                    break;
            }
        }

        private void UpdateCategoryTabs(string activeName)
        {
            var accent = new SolidColorBrush(Color.FromRgb(0x22, 0xD3, 0xEE));
            var inactiveFg = new SolidColorBrush(Color.FromRgb(0xE8, 0xE8, 0xEC));
            foreach (var tab in new[] { TabPreview, TabBuilder, TabPresets, TabSettings })
            {
                if (tab == null) continue;
                bool active = tab.Name == activeName;
                tab.Background = active ? accent : Brushes.Transparent;
                tab.BorderBrush = active ? accent : Brushes.Transparent;
                tab.Foreground = active ? Brushes.Black : inactiveFg;
            }
        }

        private void BtnPreviewScene_Click(object sender, RoutedEventArgs e)
        {
            _previewSceneIndex = (_previewSceneIndex + 1) % SceneKeys.Length;
            ApplyPreviewScene();
        }

        private void ApplyPreviewScene()
        {
            if (PreviewBorder == null) return;
            if (_sceneCanvases == null)
            {
                _sceneCanvases = new FrameworkElement[]
                {
                    SceneDarkCanvas, SceneBrightCanvas, SceneBlankBlackCanvas, SceneBlankWhiteCanvas,
                    SceneRangeCanvas, SceneCityCanvas, SceneForestCanvas, SceneArenaCanvas,
                    SceneDayZCanvas, SceneViewport3D
                };
            }
            for (int i = 0; i < _sceneCanvases.Length; i++)
            {
                _sceneCanvases[i].Visibility = i == _previewSceneIndex ? Visibility.Visible : Visibility.Collapsed;
            }

            PreviewBorder.Background = (Brush)FindResource(SceneBackgroundKeys[_previewSceneIndex]);
            if (BtnPreviewScene != null)
            {
                BtnPreviewScene.Content = "◀  " + _loc.Get(SceneKeys[_previewSceneIndex]) + "  ▶";
            }
        }

        private void PresetSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            _presetSearchText = PresetSearchBox.Text ?? "";
            if (SearchPlaceholder != null)
            {
                SearchPlaceholder.Visibility = string.IsNullOrEmpty(_presetSearchText)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
            RebuildGallery();
        }

        // ---------------------------------------------------------------- overlay option switches

        private void AnimationsCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _settings.AnimationsEnabled = ChkAnimations.IsChecked == true;
            if (BgCanvas != null)
            {
                BgCanvas.Visibility = _settings.AnimationsEnabled ? Visibility.Visible : Visibility.Collapsed;
            }
            ScheduleSaveSettings();
        }

        private void CheckUpdatesCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _settings.CheckUpdates = ChkCheckUpdates.IsChecked == true;
            ScheduleSaveSettings();
            if (_settings.CheckUpdates)
            {
                _ = RunUpdateCheckAsync();
            }
        }

        private void AutoProfilesCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _settings.AutoProfiles = ChkAutoProfiles.IsChecked == true;
            _lastAppliedExe = null;
            ScheduleSaveSettings();
        }

        // ---------------------------------------------------------------- custom hotkeys

        private void UpdateHotkeyLabel()
        {
            string combo = _settings.ToggleHotkey ?? "Alt+F8";
            if (TxtToggleHotkey != null) TxtToggleHotkey.Text = combo;
            if (TxtHotkey != null && _loc != null) TxtHotkey.Text = _loc.Get("hotkey_label") + ": " + combo;
        }

        private void BtnBindHotkey_Click(object sender, RoutedEventArgs e)
        {
            if (_capturingHotkey)
            {
                CancelHotkeyCapture();
                return;
            }
            _capturingHotkey = true;
            BtnBindHotkey.Content = _loc.Get("press_keys");
            Focus();
        }

        private void CancelHotkeyCapture()
        {
            _capturingHotkey = false;
            if (BtnBindHotkey != null) BtnBindHotkey.Content = _loc.Get("bind_hotkey");
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!_capturingHotkey) return;

            if (e.Key == Key.Escape)
            {
                CancelHotkeyCapture();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.LeftAlt || e.Key == Key.RightAlt ||
                e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl ||
                e.Key == Key.LeftShift || e.Key == Key.RightShift ||
                e.Key == Key.LWin || e.Key == Key.RWin)
            {
                return;
            }

            // Require at least one modifier so plain letters/keys don't become the toggle.
            if (Keyboard.Modifiers == ModifierKeys.None) return;

            var parts = new List<string>();
            ModifierKeys mods = Keyboard.Modifiers;
            if (mods.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
            if (mods.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
            if (mods.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
            if (mods.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
            parts.Add(KeyDisplayName(e.Key));
            string combo = string.Join("+", parts);

            bool ok = TryRegisterToggleHotkey(combo);
            _capturingHotkey = false;
            BtnBindHotkey.Content = _loc.Get("bind_hotkey");

            if (ok)
            {
                _settings.ToggleHotkey = combo;
                UpdateHotkeyLabel();
                SetStatus(string.Format(_loc.Get("hotkey_set"), combo));
                ScheduleSaveSettings();
            }
            else
            {
                UpdateHotkeyLabel();
                MessageBox.Show(this, _loc.Get("hotkey_unavailable"), _loc.Get("hotkey_label"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            e.Handled = true;
        }

        private static string KeyDisplayName(Key key)
        {
            string name = key.ToString();
            if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1])) return name.Substring(1);
            if (name == "Return") return "Enter";
            if (name == "Capital") return "CapsLock";
            return name;
        }

        private bool ParseCombo(string display, out uint mods, out uint vk)
        {
            mods = 0;
            vk = 0;
            if (string.IsNullOrWhiteSpace(display)) return false;

            string[] tokens = display.Split('+')
                .Select(t => t.Trim())
                .Where(t => t.Length > 0)
                .ToArray();
            if (tokens.Length == 0) return false;

            for (int i = 0; i < tokens.Length - 1; i++)
            {
                string token = tokens[i].ToLowerInvariant();
                if (token == "alt") mods |= MOD_ALT;
                else if (token == "ctrl" || token == "control") mods |= MOD_CONTROL;
                else if (token == "shift") mods |= MOD_SHIFT;
                else if (token == "win" || token == "windows") mods |= MOD_WIN;
                else return false;
            }

            string keyToken = tokens[tokens.Length - 1];
            Key key;
            if (keyToken.Length == 1 && char.IsDigit(keyToken[0]))
            {
                if (!Enum.TryParse("D" + keyToken, out key)) return false;
            }
            else if (keyToken.Equals("Enter", StringComparison.OrdinalIgnoreCase))
            {
                key = Key.Enter;
            }
            else if (!Enum.TryParse(keyToken, true, out key))
            {
                return false;
            }

            vk = (uint)KeyInterop.VirtualKeyFromKey(key);
            return vk != 0;
        }

        private bool TryRegisterToggleHotkey(string combo)
        {
            try
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                if (handle == IntPtr.Zero) return false;
                uint mods, vk;
                if (!ParseCombo(combo, out mods, out vk)) return false;
                UnregisterHotKey(handle, HOTKEY_ID);
                return RegisterHotKey(handle, HOTKEY_ID, mods, vk);
            }
            catch
            {
                return false;
            }
        }

        private List<CrosshairConfig> OrderedFavourites()
        {
            return _builtIns.Concat(_userPresets)
                .Where(c => c.IsFavourite)
                .OrderByDescending(c => c.IsBuiltIn)
                .ThenBy(c => DisplayName(c), StringComparer.CurrentCulture)
                .ToList();
        }

        private void RefreshFavHotkeys()
        {
            if (_builtIns == null || _userPresets == null) return;
            try
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                if (handle == IntPtr.Zero) return;
                for (int i = 0; i < 5; i++) UnregisterHotKey(handle, FAV_HOTKEY_BASE + i);
                var favourites = OrderedFavourites();
                int count = Math.Min(5, favourites.Count);
                for (int i = 0; i < count; i++)
                {
                    RegisterHotKey(handle, FAV_HOTKEY_BASE + i, MOD_ALT, (uint)(0x31 + i));
                }
            }
            catch
            {
            }
        }

        // ---------------------------------------------------------------- auto update

        private class ReleaseAsset
        {
            public string Name;
            public string Url;
            public string ApiUrl;
            public long Size;
        }

        private void BtnCheckNow_Click(object sender, RoutedEventArgs e)
        {
            _ = RunUpdateCheckAsync(manual: true);
        }

        private async System.Threading.Tasks.Task RunUpdateCheckAsync(bool manual = false)
        {
            try
            {
                if (!manual && !string.IsNullOrEmpty(_settings.LastUpdateCheckUtc))
                {
                    DateTime last;
                    if (DateTime.TryParse(_settings.LastUpdateCheckUtc, null,
                            System.Globalization.DateTimeStyles.RoundtripKind, out last) &&
                        DateTime.UtcNow - last < TimeSpan.FromHours(24))
                    {
                        return;
                    }
                }

                _settings.LastUpdateCheckUtc = DateTime.UtcNow.ToString("o");
                SaveSettingsNow();
                if (manual) SetStatus(_loc.Get("update_checking"));

                string tag = null;
                string releaseUrl = null;
                var assets = new List<ReleaseAsset>();

                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(15);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("STS-Crosshair");
                    if (!string.IsNullOrEmpty(UpdateToken))
                    {
                        client.DefaultRequestHeaders.Authorization =
                            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", UpdateToken);
                    }
                    string json = await client.GetStringAsync(UpdateApiUrl);
                    using (var doc = JsonDocument.Parse(json))
                    {
                        var root = doc.RootElement;
                        if (root.TryGetProperty("tag_name", out var tagElement)) tag = tagElement.GetString();
                        if (root.TryGetProperty("html_url", out var urlElement)) releaseUrl = urlElement.GetString();
                        if (root.TryGetProperty("assets", out var assetArray))
                        {
                            foreach (var asset in assetArray.EnumerateArray())
                            {
                                string name = asset.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;
                                string downloadUrl = asset.TryGetProperty("browser_download_url", out var dlElement) ? dlElement.GetString() : null;
                                string apiUrl = asset.TryGetProperty("url", out var apiElement) ? apiElement.GetString() : null;
                                long size = asset.TryGetProperty("size", out var sizeElement) ? sizeElement.GetInt64() : 0;
                                if (!string.IsNullOrEmpty(name) && (!string.IsNullOrEmpty(downloadUrl) || !string.IsNullOrEmpty(apiUrl)))
                                {
                                    assets.Add(new ReleaseAsset { Name = name, Url = downloadUrl, ApiUrl = apiUrl, Size = size });
                                }
                            }
                        }
                    }
                }

                Version latest;
                if (string.IsNullOrEmpty(tag) || !Version.TryParse(tag.TrimStart('v', 'V'), out latest))
                {
                    if (manual) SetStatus(_loc.Get("update_failed"));
                    return;
                }

                var current = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                string currentDisplay = current != null
                    ? new Version(current.Major, current.Minor, current.Build).ToString()
                    : "";
                if (current == null || latest <= current)
                {
                    if (manual) SetStatus(string.Format(_loc.Get("update_none"), currentDisplay));
                    return;
                }

                string message = string.Format(_loc.Get("update_available"), tag);
                var promptResult = IsVisible
                    ? MessageBox.Show(this, message, _loc.Get("update_title"), MessageBoxButton.YesNo, MessageBoxImage.Information)
                    : MessageBox.Show(message, _loc.Get("update_title"), MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (promptResult != MessageBoxResult.Yes) return;

                await DownloadAndApplyUpdateAsync(tag, releaseUrl, assets);
            }
            catch
            {
                if (manual)
                {
                    try { SetStatus(_loc.Get("update_failed")); } catch { }
                }
                // Automatic checks fail silently (offline, repo missing, ...).
            }
        }

        private async System.Threading.Tasks.Task DownloadAndApplyUpdateAsync(string tag, string releaseUrl, List<ReleaseAsset> assets)
        {
            try
            {
                SetStatus(string.Format(_loc.Get("update_downloading"), tag));

                // GitHub sanitizes spaces in asset names ("STS Crosshair.exe" -> "STS.Crosshair.exe"),
                // so compare with spaces/dots removed.
                var exeAsset = assets.FirstOrDefault(a =>
                    string.Equals(a.Name.Replace(" ", "").Replace(".", ""), "STSCrosshairexe", StringComparison.OrdinalIgnoreCase));
                var setupAsset = assets.FirstOrDefault(a =>
                    a.Name.StartsWith("STS-Crosshair-Setup", StringComparison.OrdinalIgnoreCase));

                // Installer builds are self-contained (no .NET runtime needed) and
                // must stay on the installer track; portable builds take the exe.
                string currentPath = Environment.ProcessPath ?? "";
                string installDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "STS Crosshair");
                bool fromInstaller = currentPath.StartsWith(installDir, StringComparison.OrdinalIgnoreCase);
                var asset = fromInstaller ? (setupAsset ?? exeAsset) : (exeAsset ?? setupAsset);

                if (asset == null)
                {
                    if (!string.IsNullOrEmpty(releaseUrl))
                    {
                        try { Process.Start(new ProcessStartInfo(releaseUrl) { UseShellExecute = true }); } catch { }
                    }
                    return;
                }

                bool isSetup = object.ReferenceEquals(asset, setupAsset);
                string tempDir = Path.Combine(Path.GetTempPath(), "STS Crosshair-update");
                Directory.CreateDirectory(tempDir);
                string downloaded = Path.Combine(tempDir, isSetup ? "STS-Crosshair-Setup.exe" : "STS Crosshair.exe");

                // Prefer the API asset URL with octet-stream accept: the plain
                // browser_download_url breaks for private repos when an
                // Authorization header is sent along the redirect.
                string downloadUrl = !string.IsNullOrEmpty(asset.ApiUrl) ? asset.ApiUrl : asset.Url;
                byte[] bytes = await DownloadBytesAsync(downloadUrl);
                if (asset.Size > 0 && bytes.Length != asset.Size)
                    throw new InvalidOperationException("Download size mismatch.");
                await VerifyChecksumAsync(assets, asset, bytes);
                File.WriteAllBytes(downloaded, bytes);

                string targetExe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(targetExe))
                    throw new InvalidOperationException("No process path.");

                string installedExe = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "STS Crosshair", "STS Crosshair.exe");
                string scriptPath = Path.Combine(tempDir, "update-" + Guid.NewGuid().ToString("N") + ".ps1");
                File.WriteAllText(scriptPath,
                    BuildUpdateScript((uint)Environment.ProcessId, downloaded, targetExe, installedExe, isSetup));

                SetStatus(_loc.Get("update_installing"));
                Process.Start(new ProcessStartInfo("powershell.exe")
                {
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + scriptPath + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });

                _exiting = true;
                SaveSettingsNow();
                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                try
                {
                    Directory.CreateDirectory(_store.DataDirectory);
                    File.AppendAllText(Path.Combine(_store.DataDirectory, "update.log"),
                        DateTime.Now.ToString("o") + " " + ex + Environment.NewLine);
                }
                catch { }
                try { SetStatus(_loc.Get("update_failed")); } catch { }
            }
        }

        private static string PsLiteral(string value)
        {
            return "'" + (value ?? "").Replace("'", "''") + "'";
        }

        private async System.Threading.Tasks.Task<byte[]> DownloadBytesAsync(string url)
        {
            using (var handler = new HttpClientHandler { AllowAutoRedirect = false })
            using (var client = new HttpClient(handler))
            {
                client.Timeout = TimeSpan.FromMinutes(5);
                // GitHub API rejects requests without a User-Agent (403).
                client.DefaultRequestHeaders.UserAgent.ParseAdd("STS-Crosshair");
                if (!string.IsNullOrEmpty(UpdateToken))
                {
                    client.DefaultRequestHeaders.Authorization =
                        new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", UpdateToken);
                }
                client.DefaultRequestHeaders.Accept.ParseAdd("application/octet-stream");

                using (var response = await client.GetAsync(url))
                {
                    // Handle redirects manually: GitHub's API redirects to a signed
                    // S3 URL, and forwarding Authorization there breaks the
                    // signature (403). The signed URL needs no auth header.
                    if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400 &&
                        response.Headers.Location != null)
                    {
                        client.DefaultRequestHeaders.Authorization = null;
                        return await client.GetByteArrayAsync(response.Headers.Location.ToString());
                    }
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadAsByteArrayAsync();
                }
            }
        }

        private async System.Threading.Tasks.Task VerifyChecksumAsync(List<ReleaseAsset> assets, ReleaseAsset asset, byte[] bytes)
        {
            var sumsAsset = assets.FirstOrDefault(a =>
                string.Equals(a.Name, "SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase));
            if (sumsAsset == null) return; // Legacy release without checksums: size check only.

            string sumsUrl = !string.IsNullOrEmpty(sumsAsset.ApiUrl) ? sumsAsset.ApiUrl : sumsAsset.Url;
            byte[] sumsBytes = await DownloadBytesAsync(sumsUrl);
            string text = Encoding.UTF8.GetString(sumsBytes).TrimStart('﻿');

            string expected = null;
            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;
                // Format: "<64-hex-hash>  <filename>" — the filename itself may
                // contain spaces, so only the first token is the hash.
                int separator = line.IndexOfAny(new[] { ' ', '\t' });
                if (separator <= 0) continue;
                string fileName = line.Substring(separator).Trim().TrimStart('*').Trim();
                if (MatchesAssetName(fileName, asset.Name))
                {
                    expected = line.Substring(0, separator).Trim();
                    break;
                }
            }

            if (expected == null)
                throw new InvalidOperationException("Checksum entry missing for asset.");

            string actual = Convert.ToHexString(SHA256.HashData(bytes));
            if (!string.Equals(actual, expected.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Checksum mismatch.");
        }

        private static bool MatchesAssetName(string entryName, string assetName)
        {
            if (string.Equals(entryName.Trim(), assetName.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
            string Normalize(string value) => value.Replace(" ", "").Replace(".", "");
            return string.Equals(Normalize(entryName), Normalize(assetName), StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildUpdateScript(uint pid, string downloaded, string targetExe, string installedExe, bool isSetup)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("$pidToWait = " + pid);
            sb.AppendLine("for ($i = 0; $i -lt 150; $i++) { if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) { break }; Start-Sleep -Milliseconds 200 }");
            sb.AppendLine("Start-Sleep -Milliseconds 500");
            if (isSetup)
            {
                sb.AppendLine("$p = Start-Process -FilePath " + PsLiteral(downloaded) + " -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART' -Wait -PassThru");
                sb.AppendLine("Start-Process -FilePath " + PsLiteral(installedExe));
            }
            else
            {
                sb.AppendLine("Copy-Item -LiteralPath " + PsLiteral(downloaded) + " -Destination " + PsLiteral(targetExe) + " -Force");
                sb.AppendLine("Start-Process -FilePath " + PsLiteral(targetExe));
            }
            sb.AppendLine("Start-Sleep -Seconds 2");
            sb.AppendLine("Remove-Item -LiteralPath " + PsLiteral(downloaded) + " -Force -ErrorAction SilentlyContinue");
            sb.AppendLine("Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue");
            return sb.ToString();
        }

        // ---------------------------------------------------------------- game profiles

        private void GameTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                // Resolution/mode switches: refresh screens + overlay bounds,
                // otherwise keep the overlay glued to the full screen.
                if (!RefreshScreens())
                {
                    EnsureOverlayBounds();
                }

                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return;
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0 || pid == (uint)Environment.ProcessId) return;

                string exe = GetExeNameForPid(pid);
                if (string.IsNullOrEmpty(exe)) return;

                if (!string.Equals(exe, _lastExternalExe, StringComparison.OrdinalIgnoreCase))
                {
                    _lastExternalExe = exe;
                    UpdateLastGameLabel();
                }

                if (ChkAutoProfiles != null && ChkAutoProfiles.IsChecked == true &&
                    !string.Equals(exe, _lastAppliedExe, StringComparison.OrdinalIgnoreCase))
                {
                    var profile = _profiles.FirstOrDefault(p =>
                        p.Enabled && string.Equals(p.ProcessFileName, exe, StringComparison.OrdinalIgnoreCase));
                    if (profile != null)
                    {
                        _lastAppliedExe = exe;
                        ApplyProfile(profile);
                    }
                }
            }
            catch
            {
            }
        }

        private string GetExeNameForPid(uint pid)
        {
            try
            {
                using (var proc = Process.GetProcessById((int)pid))
                {
                    try
                    {
                        string path = proc.MainModule != null ? proc.MainModule.FileName : null;
                        if (!string.IsNullOrEmpty(path)) return Path.GetFileName(path);
                    }
                    catch
                    {
                    }
                    try
                    {
                        return proc.ProcessName + ".exe";
                    }
                    catch
                    {
                        return null;
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private void UpdateLastGameLabel()
        {
            if (LblLastGame == null || _loc == null) return;
            LblLastGame.Text = _loc.Get("last_game") + " " + (_lastExternalExe ?? "—");
        }

        private void SaveProfilesList()
        {
            _store.SaveProfiles(_profiles);
        }

        private void BtnAddGameProfile_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_lastExternalExe))
            {
                MessageBox.Show(this, _loc.Get("no_game_focused"), _loc.Get("game_profiles"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string display = Path.GetFileNameWithoutExtension(_lastExternalExe);
            var existing = _profiles.FirstOrDefault(p =>
                string.Equals(p.ProcessFileName, _lastExternalExe, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.Config = _current.Clone();
                existing.DisplayName = display;
            }
            else
            {
                _profiles.Add(new GameProfile
                {
                    ProcessFileName = _lastExternalExe,
                    DisplayName = display,
                    Enabled = true,
                    Config = _current.Clone()
                });
            }

            SaveProfilesList();
            RebuildProfiles();
            SetStatus(string.Format(_loc.Get("saved_status"), display));
        }

        private void ApplyProfile(GameProfile profile)
        {
            if (profile == null || profile.Config == null) return;
            _current = profile.Config.Clone();
            _activePresetId = null;
            PopulateControls();
            RebuildGallery();
            SetStatus(string.Format(_loc.Get("applied_status"), profile.DisplayName));
            SaveSettingsNow();
        }

        private void RebuildProfiles()
        {
            if (ProfilesPanel == null || _loc == null) return;
            ProfilesPanel.Children.Clear();

            var ordered = _profiles
                .OrderBy(p => p.DisplayName, StringComparer.CurrentCulture)
                .ToList();

            foreach (var profile in ordered)
            {
                var captured = profile;
                var border = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x22)),
                    BorderBrush = NormalBorderBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 0, 0, 8)
                };

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var enabledCheck = new CheckBox
                {
                    IsChecked = profile.Enabled,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                enabledCheck.Checked += (s, e) => { captured.Enabled = true; SaveProfilesList(); };
                enabledCheck.Unchecked += (s, e) => { captured.Enabled = false; SaveProfilesList(); };
                grid.Children.Add(enabledCheck);

                var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                texts.Children.Add(new TextBlock
                {
                    Text = profile.DisplayName,
                    Foreground = new SolidColorBrush(Colors.White),
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold
                });
                texts.Children.Add(new TextBlock
                {
                    Text = profile.ProcessFileName,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x8E, 0x8E, 0x93)),
                    FontSize = 11
                });
                Grid.SetColumn(texts, 1);
                grid.Children.Add(texts);

                var buttons = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var btnApply = new Button { Content = _loc.Get("apply_preset"), Margin = new Thickness(0, 0, 6, 0) };
                btnApply.Click += (s, e) => ApplyProfile(captured);
                buttons.Children.Add(btnApply);

                var btnSave = new Button { Content = _loc.Get("save"), Margin = new Thickness(0, 0, 6, 0) };
                btnSave.Click += (s, e) =>
                {
                    captured.Config = _current.Clone();
                    SaveProfilesList();
                    SetStatus(string.Format(_loc.Get("saved_status"), captured.DisplayName));
                };
                buttons.Children.Add(btnSave);

                var btnDelete = new Button { Content = _loc.Get("delete") };
                btnDelete.Click += (s, e) =>
                {
                    var result = MessageBox.Show(this,
                        string.Format(_loc.Get("delete_confirm"), captured.DisplayName),
                        _loc.Get("delete"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (result != MessageBoxResult.Yes) return;
                    _profiles.Remove(captured);
                    SaveProfilesList();
                    RebuildProfiles();
                };
                buttons.Children.Add(btnDelete);

                Grid.SetColumn(buttons, 2);
                grid.Children.Add(buttons);

                border.Child = grid;
                ProfilesPanel.Children.Add(border);
            }

            TxtNoProfiles.Visibility = ordered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // ---------------------------------------------------------------- window bounds

        private void ApplySavedWindowBounds()
        {
            try
            {
                if (!_settings.HasWindowBounds) return;
                double left = _settings.WindowLeft;
                double top = _settings.WindowTop;
                double width = Math.Max(MinWidth, _settings.WindowWidth);
                double height = Math.Max(MinHeight, _settings.WindowHeight);

                var virtualScreen = new Rect(
                    SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
                var center = new Point(left + width / 2, top + height / 2);
                if (!virtualScreen.Contains(center)) return;

                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = left;
                Top = top;
                Width = width;
                Height = height;
                if (_settings.WindowMaximized) WindowState = WindowState.Maximized;
            }
            catch
            {
            }
        }

        // ---------------------------------------------------------------- tray / hotkey / lifecycle

        private void SetupTray()
        {
            if (_tray != null) return;

            System.Drawing.Icon icon = null;
            try
            {
                string path = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(path))
                    icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
            }
            catch
            {
            }
            if (icon == null) icon = System.Drawing.SystemIcons.Application;

            _trayMenu = new Forms.ContextMenuStrip();
            _trayShowItem = new Forms.ToolStripMenuItem("", null, (s, e) => ShowMainWindow());
            _trayToggleItem = new Forms.ToolStripMenuItem("", null, (s, e) =>
            {
                ChkShowOverlay.IsChecked = !(ChkShowOverlay.IsChecked == true);
            });
            _trayCheckItem = new Forms.ToolStripMenuItem("", null, (s, e) =>
            {
                _ = RunUpdateCheckAsync(manual: true);
            });
            _trayExitItem = new Forms.ToolStripMenuItem("", null, (s, e) => ExitApplication());
            _trayMenu.Items.Add(_trayShowItem);
            _trayMenu.Items.Add(_trayToggleItem);
            _trayMenu.Items.Add(_trayCheckItem);
            _trayMenu.Items.Add(_trayExitItem);

            _tray = new Forms.NotifyIcon
            {
                Icon = icon,
                Text = "STS Crosshair",
                ContextMenuStrip = _trayMenu,
                Visible = true
            };
            _tray.DoubleClick += (s, e) => ShowMainWindow();
            UpdateTrayTexts();
        }

        private void UpdateTrayTexts()
        {
            if (_trayShowItem == null || _loc == null) return;
            _trayShowItem.Text = _loc.Get("show_window");
            bool show = ChkShowOverlay != null && ChkShowOverlay.IsChecked == true;
            _trayToggleItem.Text = _loc.Get(show ? "hide_overlay" : "show_overlay");
            if (_trayCheckItem != null) _trayCheckItem.Text = _loc.Get("check_updates");
            _trayExitItem.Text = _loc.Get("exit");
        }

        private void ShowMainWindow()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        private void ExitApplication()
        {
            _exiting = true;
            SaveSettingsNow();
            Application.Current.Shutdown();
        }

        private void BtnExit_Click(object sender, RoutedEventArgs e)
        {
            ExitApplication();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var source = PresentationSource.FromVisual(this) as HwndSource;
            if (source != null)
            {
                source.AddHook(WndProcHook);
                TryRegisterToggleHotkey(_settings.ToggleHotkey ?? "Alt+F8");
                RefreshFavHotkeys();
            }
        }

        private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != WM_HOTKEY) return IntPtr.Zero;
            int id = wParam.ToInt32();
            if (id == HOTKEY_ID)
            {
                ChkShowOverlay.IsChecked = !(ChkShowOverlay.IsChecked == true);
                handled = true;
            }
            else if (id >= FAV_HOTKEY_BASE && id < FAV_HOTKEY_BASE + 5)
            {
                int index = id - FAV_HOTKEY_BASE;
                var favourites = OrderedFavourites();
                if (index >= 0 && index < favourites.Count)
                {
                    ApplyPreset(favourites[index]);
                }
                handled = true;
            }
            return IntPtr.Zero;
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!_exiting && _tray != null)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            try
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                if (handle != IntPtr.Zero) UnregisterHotKey(handle, HOTKEY_ID);
            }
            catch
            {
            }
            if (_tray != null)
            {
                _tray.Dispose();
                _tray = null;
            }
            SaveSettingsNow();
            base.OnClosed(e);
        }

        // ---------------------------------------------------------------- autostart / persistence

        private bool IsAutostartEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    return key != null && key.GetValue(AppName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        private void SetAutostart(bool enabled)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enabled)
                    {
                        string path = Environment.ProcessPath;
                        if (!string.IsNullOrEmpty(path))
                            key.SetValue(AppName, "\"" + path + "\"");
                    }
                    else
                    {
                        key.DeleteValue(AppName, false);
                    }
                }
            }
            catch
            {
            }
        }

        private void ScheduleSaveSettings()
        {
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        private void SaveSettingsNow()
        {
            if (_loc == null || _current == null) return;
            _settings.Language = _loc.Code;
            _settings.ShowOverlay = ChkShowOverlay != null && ChkShowOverlay.IsChecked == true;
            _settings.Locked = ChkLock != null ? ChkLock.IsChecked == true : _settings.Locked;
            _settings.StartWithWindows = ChkStartWindows != null && ChkStartWindows.IsChecked == true;
            _settings.StartMinimized = ChkStartMinimized != null && ChkStartMinimized.IsChecked == true;
            _settings.OverlayOpacity = SldOverlayOpacity != null ? SldOverlayOpacity.Value / 100.0 : _settings.OverlayOpacity;
            _settings.AnimationsEnabled = ChkAnimations != null ? ChkAnimations.IsChecked == true : _settings.AnimationsEnabled;
            _settings.PreviewGuides = ChkPreviewGuides != null && ChkPreviewGuides.IsChecked == true;
            _settings.CheckUpdates = ChkCheckUpdates != null && ChkCheckUpdates.IsChecked == true;
            _settings.AutoProfiles = ChkAutoProfiles != null && ChkAutoProfiles.IsChecked == true;
            _settings.MonitorIndex = _current.MonitorIndex;
            try
            {
                if (IsLoaded && WindowState != WindowState.Minimized)
                {
                    _settings.HasWindowBounds = true;
                    if (WindowState == WindowState.Maximized)
                    {
                        _settings.WindowMaximized = true;
                        var rb = RestoreBounds;
                        _settings.WindowLeft = rb.Left;
                        _settings.WindowTop = rb.Top;
                        _settings.WindowWidth = rb.Width;
                        _settings.WindowHeight = rb.Height;
                    }
                    else
                    {
                        _settings.WindowMaximized = false;
                        _settings.WindowLeft = Left;
                        _settings.WindowTop = Top;
                        _settings.WindowWidth = Width;
                        _settings.WindowHeight = Height;
                    }
                }
            }
            catch
            {
            }
            _settings.FavouriteBuiltInIds = _builtIns
                .Where(b => b.IsFavourite)
                .Select(b => b.Id)
                .ToList();
            _settings.Current = _current.Clone();
            _store.SaveSettings(_settings);
        }
    }
}
