using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
            // Flight-recorder hooks: capture EVERY unhandled UI, background thread, or Task exception with full stack trace
            DispatcherUnhandledException += (_, ex) =>
            {
                M3Logger.Error("CRASH_UI", "Unhandled WPF Dispatcher exception", ex.Exception);
                ex.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (_, ex) =>
            {
                M3Logger.Error("CRASH_DOMAIN", $"Unhandled AppDomain exception (IsTerminating={ex.IsTerminating})", ex.ExceptionObject as Exception);
            };
            TaskScheduler.UnobservedTaskException += (_, ex) =>
            {
                M3Logger.Error("CRASH_TASK", "Unobserved Task exception", ex.Exception);
                ex.SetObserved();
            };

            M3Logger.Info("APP", $"Starting M3MAR v{Installer.Version} | Exe={Installer.ExePath} | Admin={Elevation.IsAdmin} | Args=[{string.Join(" ", e.Args)}]");

            // 1. Silent Windows Startup mode (--startup): launches lightweight ~1.5 MB elevated Rust tray bridge
            //    with zero console window flash and immediately exits WPF to 0% GPU / 0 MB RAM.
            if (e.Args.Any(a => a.Equals("--startup", StringComparison.OrdinalIgnoreCase)))
            {
                M3Logger.Info("APP", "Silent --startup mode: launching tray daemon and exiting WPF.");
                CoreClient.EnsureTrayDaemonRunning();
                Shutdown(0);
                return;
            }

            // 2. Non-destructive Setup UI Preview mode (--setup-preview <0..3> [--ar])
            int prevIdx = Array.FindIndex(e.Args, a => a.Equals("--setup-preview", StringComparison.OrdinalIgnoreCase));
            if (prevIdx >= 0)
            {
                int page = (prevIdx + 1 < e.Args.Length && int.TryParse(e.Args[prevIdx + 1], out int p)) ? p : 0;
                bool ar = e.Args.Any(a => a.Equals("--ar", StringComparison.OrdinalIgnoreCase));
                new SetupWindow(page, ar).Show();
                return;
            }

            // 3. Elevated All-Users Revit Add-in deploy helper (--deploy-addin <Year>)
            int depIdx = Array.FindIndex(e.Args, a => a.Equals("--deploy-addin", StringComparison.OrdinalIgnoreCase));
            if (depIdx >= 0 && depIdx + 1 < e.Args.Length && int.TryParse(e.Args[depIdx + 1], out int deployYear))
            {
                if (!Elevation.IsAdmin)
                {
                    ElevateAndExit(e.Args);
                    return;
                }
                string dir = Path.GetDirectoryName(Installer.ExePath) ?? Installer.DefaultInstallDir;
                if (!Directory.Exists(Path.Combine(dir, "addins")))
                {
                    dir = Installer.DefaultInstallDir;
                }
                string detail = Installer.DeployRevitAddinsSystemWide(dir, new[] { deployYear });
                M3Logger.Info("APP", $"--deploy-addin {deployYear} completed: {detail}");
                Shutdown(0);
                return;
            }

            // 4. Administrator Setup Wizard (M3MARSetup.exe or --setup) & Uninstaller (--uninstall)
            bool setup = Installer.IsSetupMode(e.Args);
            bool uninstall = e.Args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase));
            if (setup || uninstall)
            {
                if (!Elevation.IsAdmin)
                {
                    ElevateAndExit(e.Args);
                    return;
                }
                if (uninstall) new UninstallWindow().Show();
                else new SetupWindow().Show();
                return;
            }

            // 5. Normal Installed App — Always Administrator, Single-instance Command Center Dashboard
            if (!Elevation.IsAdmin)
            {
                ElevateAndExit(e.Args);
                return;
            }

            _single = new Mutex(true, "M3MAR.CommandCenter.SingleInstance", out bool first);
            _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "M3MAR.CommandCenter.Show");
            if (!first)
            {
                M3Logger.Info("APP", "Secondary instance detected; signaling primary window to foreground.");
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

        private void ElevateAndExit(string[] args)
        {
            try
            {
                string argLine = string.Join(" ", args.Select(a => a.Contains(' ') ? $"\"{a}\"" : a));
                M3Logger.Info("APP", $"Elevating via UAC (runas): {Installer.ExePath} {argLine}");
                Process.Start(new ProcessStartInfo(Installer.ExePath, argLine)
                {
                    UseShellExecute = true,
                    Verb = "runas"
                });
            }
            catch (Exception ex)
            {
                M3Logger.Warn("APP", $"UAC elevation cancelled or failed: {ex.Message}");
            }
            Shutdown(0);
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
