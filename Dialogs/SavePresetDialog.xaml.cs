using System.Windows;
using StsCrosshair.Services;

namespace StsCrosshair.Dialogs
{
    public partial class SavePresetDialog : Window
    {
        public string PresetName
        {
            get { return NameBox.Text.Trim(); }
        }

        public SavePresetDialog(LocalizationService loc, string titleKey, string okKey, string initialName)
        {
            InitializeComponent();
            Title = loc.Get(titleKey);
            LblName.Text = loc.Get("name_label");
            BtnCancel.Content = loc.Get("cancel");
            BtnOk.Content = loc.Get(okKey);
            NameBox.Text = initialName ?? "";
            NameBox.SelectAll();
            Loaded += (s, e) => NameBox.Focus();
            BtnOk.Click += (s, e) =>
            {
                if (PresetName.Length == 0) return;
                DialogResult = true;
            };
            BtnCancel.Click += (s, e) => { DialogResult = false; };
        }
    }
}
