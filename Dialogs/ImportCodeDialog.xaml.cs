using System.Windows;
using StsCrosshair.Services;

namespace StsCrosshair.Dialogs
{
    public partial class ImportCodeDialog : Window
    {
        public string CodeText
        {
            get { return CodeBox.Text.Trim(); }
        }

        public ImportCodeDialog(LocalizationService loc)
        {
            InitializeComponent();
            Title = loc.Get("import_title");
            LblHint.Text = loc.Get("import_hint");
            BtnCancel.Content = loc.Get("cancel");
            BtnImport.Content = loc.Get("import_code");
            Loaded += (s, e) => CodeBox.Focus();
            BtnImport.Click += (s, e) =>
            {
                if (CodeText.Length == 0) return;
                DialogResult = true;
            };
            BtnCancel.Click += (s, e) => { DialogResult = false; };
        }
    }
}
