using System.Windows;
using StsCrosshair.Services;

namespace StsCrosshair.Dialogs
{
    public partial class ShareCodeDialog : Window
    {
        private readonly LocalizationService _loc;

        public ShareCodeDialog(LocalizationService loc, string code)
        {
            InitializeComponent();
            _loc = loc;
            Title = loc.Get("share_title");
            LblHint.Text = loc.Get("share_hint");
            BtnClose.Content = loc.Get("close");
            BtnCopy.Content = loc.Get("copy");
            CodeBox.Text = code;
            Loaded += (s, e) =>
            {
                CodeBox.SelectAll();
                CodeBox.Focus();
            };
            BtnCopy.Click += (s, e) =>
            {
                Clipboard.SetText(CodeBox.Text);
                BtnCopy.Content = _loc.Get("copied");
            };
            BtnClose.Click += (s, e) => { DialogResult = false; };
        }
    }
}
