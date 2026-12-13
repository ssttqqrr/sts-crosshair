using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using StsCrosshair.Models;
using StsCrosshair.Services;

namespace StsCrosshair
{
    /// <summary>
    /// Full-monitor transparent window that draws the crosshair.
    /// Locked mode: click-through (WS_EX_TRANSPARENT) so the game receives all input.
    /// Unlocked mode: mouse can drag the crosshair; re-lock when done.
    /// </summary>
    public partial class OverlayWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr", SetLastError = true)]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr", SetLastError = true)]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        public event Action<double, double> PositionDragged;

        public CrosshairConfig Config { get; private set; }
        public bool Locked { get; private set; } = true;
        public double GlobalOpacity { get; set; } = 1.0;

        private bool _dragging;

        public OverlayWindow()
        {
            InitializeComponent();
            SourceInitialized += (s, e) => UpdateExtendedStyle();
            RootCanvas.MouseLeftButtonDown += OnMouseDown;
            RootCanvas.MouseMove += OnMouseMove;
            RootCanvas.MouseLeftButtonUp += OnMouseUp;
            SizeChanged += (s, e) => Draw();
        }

        public void SetupBounds(double left, double top, double width, double height)
        {
            Left = left;
            Top = top;
            Width = width;
            Height = height;
        }

        public void ShowConfig(CrosshairConfig config, bool locked)
        {
            Config = config;
            Locked = locked;
            UpdateExtendedStyle();
            Draw();
        }

        public void Draw()
        {
            if (Config == null) return;
            double w = RootCanvas.ActualWidth > 0 ? RootCanvas.ActualWidth : Width;
            double h = RootCanvas.ActualHeight > 0 ? RootCanvas.ActualHeight : Height;
            if (w <= 0 || h <= 0) return;
            double cx = Config.RatioX * w;
            double cy = Config.RatioY * h;
            CrosshairRenderer.Draw(RootCanvas, cx, cy, Config, 1.0, GlobalOpacity);
        }

        private void UpdateExtendedStyle()
        {
            try
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                if (handle == IntPtr.Zero) return;
                IntPtr style = GetWindowLongPtr(handle, GWL_EXSTYLE);
                long value = style.ToInt64();
                value |= WS_EX_LAYERED;
                value |= WS_EX_NOACTIVATE;
                if (Locked)
                    value |= WS_EX_TRANSPARENT;
                else
                    value &= ~WS_EX_TRANSPARENT;
                SetWindowLongPtr(handle, GWL_EXSTYLE, new IntPtr(value));
            }
            catch
            {
                // Style tweaks are best-effort.
            }
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (Locked) return;
            _dragging = true;
            RootCanvas.CaptureMouse();
            UpdatePositionFromMouse(e);
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging || Locked) return;
            UpdatePositionFromMouse(e);
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            _dragging = false;
            RootCanvas.ReleaseMouseCapture();
        }

        private void UpdatePositionFromMouse(MouseEventArgs e)
        {
            if (Config == null) return;
            Point p = e.GetPosition(RootCanvas);
            double w = RootCanvas.ActualWidth > 0 ? RootCanvas.ActualWidth : Width;
            double h = RootCanvas.ActualHeight > 0 ? RootCanvas.ActualHeight : Height;
            if (w <= 0 || h <= 0) return;
            Config.RatioX = Math.Max(0, Math.Min(1, p.X / w));
            Config.RatioY = Math.Max(0, Math.Min(1, p.Y / h));
            if (PositionDragged != null) PositionDragged.Invoke(Config.RatioX, Config.RatioY);
            Draw();
        }
    }
}
