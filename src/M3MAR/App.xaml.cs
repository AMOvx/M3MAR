using System;
using System.Linq;
using System.Threading;
using System.Windows;
using M3MAR.Core;
using M3MAR.UI;

namespace M3MAR
{
    public partial class App : Application
    {
        private Mutex? _single;
        private EventWaitHandle? _showSignal;
        public static MainWindow? Shell { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += (_, ex) =>
            {
                ex.Handled = true;
            };

            // Silent Windows Startup mode (--startup): launches lightweight ~1.5 MB Rust tray bridge
            // with zero console window flash and immediately exits the WPF process to 0% GPU / 0 MB RAM!
            if (e.Args.Any(a => a.Equals("--startup", StringComparison.OrdinalIgnoreCase)))
            {
                CoreClient.EnsureTrayDaemonRunning();
                Shutdown(0);
                return;
            }

            // Single-instance dashboard: clicking M3MAR again brings existing window to the front cleanly
            _single = new Mutex(true, "M3MAR.CommandCenter.SingleInstance", out bool first);
            _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "M3MAR.CommandCenter.Show");
            if (!first)
            {
                _showSignal.Set();
                Shutdown();
                return;
            }

            new Thread(() =>
            {
                while (_showSignal.WaitOne())
                {
                    Dispatcher.Invoke(ShowMain);
                }
            })
            { IsBackground = true }.Start();

            CoreClient.EnsureCoreExtracted();
            Shell = new MainWindow();
            Shell.Closed += (_, _) => Shutdown();
            ShowMain();
        }

        private void ShowMain()
        {
            Shell ??= new MainWindow();
            Shell.Show();
            if (Shell.WindowState == WindowState.Minimized)
            {
                Shell.WindowState = WindowState.Normal;
            }
            Shell.Activate();
        }
    }
}
