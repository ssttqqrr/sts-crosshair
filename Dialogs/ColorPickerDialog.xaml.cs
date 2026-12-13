using System;
using System.Windows;
using System.Windows.Media;
using StsCrosshair.Services;

namespace StsCrosshair.Dialogs
{
    public partial class ColorPickerDialog : Window
    {
        public string ColorHex { get; private set; }
        private bool _updating;

        public ColorPickerDialog(LocalizationService loc, string initialHex)
        {
            InitializeComponent();
            Title = loc.Get("color_title");
            LblRed.Text = loc.Get("red");
            LblGreen.Text = loc.Get("green");
            LblBlue.Text = loc.Get("blue");
            LblHex.Text = loc.Get("hex");
            BtnCancel.Content = loc.Get("cancel");

            Color c = Parse(initialHex);
            _updating = true;
            SldR.Value = c.R;
            SldG.Value = c.G;
            SldB.Value = c.B;
            _updating = false;
            RefreshFromSliders();

            SldR.ValueChanged += (s, e) => RefreshFromSliders();
            SldG.ValueChanged += (s, e) => RefreshFromSliders();
            SldB.ValueChanged += (s, e) => RefreshFromSliders();

            HexBox.TextChanged += (s, e) =>
            {
                if (_updating) return;
                Color parsed;
                if (TryParse(HexBox.Text, out parsed))
                {
                    _updating = true;
                    SldR.Value = parsed.R;
                    SldG.Value = parsed.G;
                    SldB.Value = parsed.B;
                    _updating = false;
                    RefreshPreview();
                }
            };

            BtnOk.Click += (s, e) =>
            {
                ColorHex = CurrentHex();
                DialogResult = true;
            };
            BtnCancel.Click += (s, e) => { DialogResult = false; };
        }

        private string CurrentHex()
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}",
                (int)Math.Round(SldR.Value), (int)Math.Round(SldG.Value), (int)Math.Round(SldB.Value));
        }

        private void RefreshFromSliders()
        {
            if (_updating) return;
            _updating = true;
            ValR.Text = ((int)Math.Round(SldR.Value)).ToString();
            ValG.Text = ((int)Math.Round(SldG.Value)).ToString();
            ValB.Text = ((int)Math.Round(SldB.Value)).ToString();
            HexBox.Text = CurrentHex();
            _updating = false;
            RefreshPreview();
        }

        private void RefreshPreview()
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(CurrentHex());
                PreviewBorder.Background = new SolidColorBrush(color);
            }
            catch
            {
            }
        }

        private static Color Parse(string hex)
        {
            Color c;
            if (TryParse(hex, out c)) return c;
            return Colors.White;
        }

        private static bool TryParse(string hex, out Color color)
        {
            color = Colors.White;
            if (string.IsNullOrWhiteSpace(hex)) return false;
            try
            {
                string h = hex.Trim();
                if (!h.StartsWith("#")) h = "#" + h;
                color = (Color)ColorConverter.ConvertFromString(h);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
