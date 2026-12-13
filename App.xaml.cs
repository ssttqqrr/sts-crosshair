using System;
using System.Threading;
using System.Windows;

namespace StsCrosshair
{
    public partial class App : Application
    {
        private static Mutex _mutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            bool created;
            _mutex = new Mutex(true, @"Local\STS Crosshair", out created);
            if (!created)
            {
                Shutdown();
                return;
            }

            var window = new MainWindow();
            window.Show();
        }
    }
}
