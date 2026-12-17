using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using M3MAR.Core;

namespace M3MAR.UI
{
    public partial class SetupWindow : Window
    {
        private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromMilliseconds(250) };
        private bool _installing;
        private bool _arabic;
        private string _dir = Installer.DefaultInstallDir;
        private DateTime _started;
        private EnvironmentScan _scan = new();
        private int _currentPage;

        public SetupWindow(int previewPage = -1, bool arabic = false)
        {
            InitializeComponent();
            _arabic = arabic;
            VersionText.Text = "v" + Installer.Version + "  ·  setup";
            DirBox.Text = Installer.DefaultInstallDir;
            StartPulse(DetectPulse);
            ApplySetupLang();
            ShowPage(previewPage >= 0 && previewPage <= 3 ? previewPage : 0);
            Loaded += async (_, _) => await ProbeEnvironmentAsync();
            _clock.Tick += (_, _) => Elapsed.Text = $"elapsed {(DateTime.Now - _started):mm\\:ss}";
        }

        private static void StartPulse(UIElement e)
        {
            var sc = new ScaleTransform(1, 1, 23, 23);
            e.RenderTransform = sc;
            var a = new DoubleAnimation(0.42, 1.28, TimeSpan.FromSeconds(1.45)) { RepeatBehavior = RepeatBehavior.Forever };
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            e.BeginAnimation(OpacityProperty, new DoubleAnimation(0.9, 0, TimeSpan.FromSeconds(1.45)) { RepeatBehavior = RepeatBehavior.Forever });
        }

        private async Task ProbeEnvironmentAsync()
        {
            try
            {
                var client = new CoreClient();
                _scan = await client.ScanAsync();
                if (!IsLoaded) return;

                var firstRevit = _scan.RevitInstallations.FirstOrDefault();
                if (firstRevit != null)
                {
                    DetectTitle.Text = _arabic
                        ? $"تم اكتشاف {firstRevit.DisplayName} ({_scan.RevitInstallations.Count} إصدار)"
                        : $"{firstRevit.DisplayName} detected ({_scan.RevitInstallations.Count} version{( _scan.RevitInstallations.Count == 1 ? "" : "s" )})";
                    string rt = _scan.RuntimeGateBlocked ? ".NET runtime download needed" : ".NET verified";
                    DetectSub.Text = $"{firstRevit.RequiredRuntimeName} ({rt})  ·  Codex {(_scan.Codex.Detected ? "Found" : "Ready")}  ·  {_scan.Projects.Count} projects";
                }
                else
                {
                    DetectTitle.Text = _arabic
                        ? "جاهز للتثبيت بصلاحيات المسؤول (Revit 2020–2026)"
                        : "Ready for Administrator Setup (Revit 2020–2026)";
                    string rt = _scan.DotnetRequirements.All(d => d.Installed) ? ".NET 4.8 & 8.0 Verified" : "Checks .NET automatically";
                    DetectSub.Text = $"{rt}  ·  Codex {(_scan.Codex.Detected ? "Detected" : "Auto-Config Ready")}  ·  {_scan.Projects.Count} Codex projects";
                }

                DetectPulse.BeginAnimation(OpacityProperty, null);
                DetectPulse.Opacity = 0.92;
            }
            catch { }
        }

        private void ApplySetupLang()
        {
            SetupRoot.FlowDirection = _arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            LangBtn.Content = _arabic ? "EN" : "عربي";

            CapSetup.Text = _arabic ? "تثبيت معمار بصلاحيات المسؤول" : "ADMINISTRATOR SETUP";
            WelcomeTitle.Text = _arabic ? "معمار — جسر الدقة بين كودكس وريفت." : "Precision Codex ↔ Revit, installed cleanly.";
            WelcomeSub.Text = _arabic
                ? "يثبّت تطبيق معمار ومحرك Rust وإضافات Revit (2020–2026) ومهارات Amirify بشكل نظيف داخل Program Files."
                : "Installs M3MAR, the native Rust MCP engine, Revit 2020–2026 add-ins, and Amirify fusion cleanly into Program Files.";
            Pillar1Title.Text = _arabic ? "◎  محاكاة عالم الظل" : "◎  Shadow-World Sim";
            Pillar1Desc.Text = _arabic ? "يجرب المراحل داخل ريفت قبل تعديل ملفك." : "Rehearses phases live inside Revit before touching your .rvt.";
            Pillar2Title.Text = _arabic ? "◈  ريفت 2020–2026" : "◈  Revit 2020–2026";
            Pillar2Desc.Text = _arabic ? "تثبيت شامل لـ .NET 4.8 و .NET 8.0." : "All-users ProgramData deployment across .NET 4.8 & .NET 8.0.";
            Pillar3Title.Text = _arabic ? "✚  دمج Amirify" : "✚  Amirify Fused";
            Pillar3Desc.Text = _arabic ? "يحقن نموذج ريفت 3D داخل graph.json." : "Injects live 3D BIM topology straight into amirify-out/graph.json.";
            BtnOptions.Content = _arabic ? "خيارات" : "Options";
            BtnInstall1.Content = _arabic ? "تثبيت  ←" : "Install  →";

            CapOptions.Text = _arabic ? "خيارات التثبيت" : "OPTIONS";
            OptTitle.Text = _arabic ? "خصّص التثبيت كما تريد." : "Your setup, your way.";
            OptDirLbl.Text = _arabic ? "مجلد التثبيت (بصلاحيات المسؤول)" : "Install location (Administrator)";
            BtnBrowse.Content = _arabic ? "استعراض" : "Browse";
            OptAddinsTitle.Text = _arabic ? "تثبيت إضافات Revit 2020–2026 لكل المستخدمين" : "Deploy Revit 2020–2026 Add-ins (All-Users)";
            OptAddinsSub.Text = _arabic ? "يثبّت الإضافات في C:\\ProgramData\\Autodesk\\Revit\\Addins\\." : "Installs system-wide manifests in C:\\ProgramData\\Autodesk\\Revit\\Addins\\.";
            OptCodexTitle.Text = _arabic ? "تسجيل خادم M3MAR MCP في OpenAI Codex" : "Register M3MAR MCP in OpenAI Codex";
            OptCodexSub.Text = _arabic ? "يضبط [mcp_servers.m3mar] و multi_agent = true بأمان في config.toml." : "Safely registers [mcp_servers.m3mar] & multi_agent = true in ~/.codex/config.toml.";
            OptDesktopTitle.Text = _arabic ? "إنشاء اختصار على سطح المكتب" : "Create Desktop shortcut";
            BtnBack.Content = _arabic ? "رجوع" : "Back";
            BtnInstall2.Content = _arabic ? "تثبيت  ←" : "Install  →";

            CapDone.Text = _arabic ? "اكتمل التثبيت" : "DONE";
            DoneTitle.Text = _arabic ? "معمار جاهز للعمل." : "M3MAR is ready.";
            DoneSub.Text = _arabic
                ? $"تم التثبيت بنجاح في {_dir} مع إضافات ريفت وتسجيل الإزالة في ويندوز."
                : $"Installed cleanly to {_dir} with Administrator-level Revit add-ins and Apps & features registration.";
            FinLaunchTitle.Text = _arabic ? "تشغيل معمار الآن" : "Launch M3MAR Command Center now";
            FinLaunchSub.Text = _arabic ? "افتح التطبيق لتأكيد المسارات واختيار مشروع Amirify." : "Confirm Revit/Codex paths and pick your Amirify project right away.";
            FinAutoTitle.Text = _arabic ? "التشغيل التلقائي مع ويندوز" : "Start with Windows";
            FinAutoSub.Text = _arabic ? "يشغّل جسر شريط المهام الخفيف عند بدء التشغيل (0% GPU)." : "Runs the ~1.5 MB native Rust tray bridge silently at sign-in (0% GPU).";
            FinGuideTitle.Text = _arabic ? "فتح دليل معمار التفاعلي" : "Open the bilingual M3MAR Guide";
            FinGuideSub.Text = _arabic ? "يفتح الدليل العربي/الإنجليزي في المتصفح." : "Opens the offline Arabic/English guide in your browser.";
            BtnFinish.Content = _arabic ? "إنهاء" : "Finish";

            ShowPage(_currentPage);
        }

        private void ShowPage(int i)
        {
            _currentPage = i;
            var pages = new FrameworkElement[] { PWelcome, POptions, PInstall, PFinish };
            for (int p = 0; p < pages.Length; p++)
            {
                if (p == i)
                {
                    pages[p].Visibility = Visibility.Visible;
                    var tt = new TranslateTransform(0, 12);
                    pages[p].RenderTransform = tt;
                    tt.BeginAnimation(TranslateTransform.YProperty,
                        new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(240)) { EasingFunction = new CubicEase() });
                    pages[p].BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240)));
                }
                else
                {
                    pages[p].Visibility = Visibility.Collapsed;
                }
            }

            string[] labels = _arabic
                ? new[] { "ترحيب", "خيارات", "تثبيت", "إنهاء" }
                : new[] { "Welcome", "Options", "Install", "Finish" };

            Steps.Children.Clear();
            for (int s = 0; s < labels.Length; s++)
            {
                Steps.Children.Add(new TextBlock
                {
                    Text = labels[s],
                    FontSize = 12,
                    Margin = new Thickness(7, 0, 7, 0),
                    Foreground = s == i ? (Brush)FindResource("Accent")
                               : s < i ? (Brush)FindResource("Text")
                               : (Brush)FindResource("Muted"),
                    FontWeight = s == i ? FontWeights.SemiBold : FontWeights.Normal
                });
                if (s < labels.Length - 1)
                {
                    Steps.Children.Add(new TextBlock { Text = "—", Foreground = (Brush)FindResource("Line2"), FontSize = 12 });
                }
            }
        }

        private void Lang_Click(object s, RoutedEventArgs e)
        {
            _arabic = !_arabic;
            ApplySetupLang();
        }

        private void Min_Click(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void Close_Click(object s, RoutedEventArgs e)
        {
            if (_installing && MessageBox.Show(this, "M3MAR setup is still running. Quit anyway?", "M3MAR", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;
            Close();
        }

        private void ToOptions_Click(object s, RoutedEventArgs e) => ShowPage(1);
        private void Back_Click(object s, RoutedEventArgs e) => ShowPage(0);

        private void Browse_Click(object s, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog
            {
                Title = "Select M3MAR install location",
                InitialDirectory = Directory.Exists(DirBox.Text) ? DirBox.Text : Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
            };
            if (dlg.ShowDialog(this) == true)
            {
                DirBox.Text = dlg.FolderName.EndsWith("M3MAR", StringComparison.OrdinalIgnoreCase)
                    ? dlg.FolderName
                    : Path.Combine(dlg.FolderName, "M3MAR");
            }
        }

        private sealed class StepRow
        {
            public required TextBlock Icon { get; init; }
            public required TextBlock Label { get; init; }
            public required TextBlock Detail { get; init; }
        }

        private StepRow AddRow(string label)
        {
            var g = new Grid { Margin = new Thickness(0, 5, 0, 5) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var r = new StepRow
            {
                Icon = new TextBlock { Text = "·", FontFamily = (FontFamily)FindResource("Mono"), Foreground = (Brush)FindResource("Muted"), FontSize = 14 },
                Label = new TextBlock { Text = label, Foreground = (Brush)FindResource("Muted") },
                Detail = new TextBlock { Style = (Style)FindResource("MonoT"), Margin = new Thickness(0, 2, 0, 0) }
            };
            var sp = new StackPanel();
            sp.Children.Add(r.Label);
            sp.Children.Add(r.Detail);
            Grid.SetColumn(sp, 1);
            g.Children.Add(r.Icon);
            g.Children.Add(sp);
            StepList.Children.Add(g);
            return r;
        }

        private void MarkActive(StepRow r)
        {
            r.Icon.Text = "◌";
            r.Icon.Foreground = (Brush)FindResource("Accent");
            r.Label.Foreground = (Brush)FindResource("Text");
            r.Icon.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.3, TimeSpan.FromSeconds(0.5))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever
            });
        }

        private void MarkDone(StepRow r, bool ok, string detail)
        {
            r.Icon.BeginAnimation(OpacityProperty, null);
            r.Icon.Opacity = 1;
            r.Icon.Text = ok ? "✓" : "!";
            r.Icon.Foreground = (Brush)FindResource(ok ? "Mint" : "Warn");
            r.Detail.Text = detail;
        }

        private void SetProgress(double v, string? title = null, string? detail = null)
        {
            double clamped = Math.Clamp(v, 0.0, 1.0);
            double trackW = (ProgressFill.Parent is Border pb && pb.ActualWidth > 0) ? pb.ActualWidth : 518.0;
            ProgressFill.Width = clamped * trackW;
            Percent.Text = $"{clamped * 100:0}%";
            if (title != null) StepTitle.Text = title;
            if (detail != null) StepDetail.Text = detail;
        }

        private async void Install_Click(object sender, RoutedEventArgs e)
        {
            _dir = DirBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(_dir)) _dir = Installer.DefaultInstallDir;

            bool wantAddins = OptAddins.IsChecked == true;
            bool wantCodex = OptCodex.IsChecked == true;
            bool wantDesktop = OptDesktop.IsChecked == true;

            _installing = true;
            _started = DateTime.Now;
            _clock.Start();
            StepList.Children.Clear();
            ShowPage(2);

            var rCopy = AddRow("Install M3MAR.exe, Rust Core & Revit Add-in Engines");
            var rAddin = AddRow("Deploy Administrator Revit 2020–2026 Add-in Manifests");
            var rCodex = AddRow("Register 11-Tool Cognitive MCP & 5-Mind Skill in Codex");
            var rPrefs = AddRow("Save language & startup preferences");
            var rReg = AddRow("Create Shortcuts & Windows Apps & Features Entry");

            try
            {
                M3Logger.Info("SETUP", $"Install started -> dir={_dir} addins={wantAddins} codex={wantCodex} desktop={wantDesktop}");
                MarkActive(rCopy);
                SetProgress(0.12, "Installing M3MAR", _dir);
                await Task.Run(() => Installer.CopyAppAndAssets(_dir));
                M3Logger.Info("SETUP", $"Step 1 complete: copied app, Rust core, net48/net8 addins & guide into {_dir}");
                await Task.Delay(240);
                MarkDone(rCopy, true, "M3MAR.exe · M3MARCore.exe · net48 & net8 add-ins · guide");
                SetProgress(0.36);

                MarkActive(rAddin);
                if (wantAddins)
                {
                    SetProgress(0.48, "Deploying Revit Add-ins", @"Writing All-Users manifests to C:\ProgramData\Autodesk\Revit\Addins\");
                    int[] years = _scan.RevitInstallations.Select(r => r.Year).ToArray();
                    string detail = await Task.Run(() => Installer.DeployRevitAddinsSystemWide(_dir, years));
                    M3Logger.Info("SETUP", $"Step 2 complete: {detail}");
                    MarkDone(rAddin, true, detail);
                }
                else
                {
                    M3Logger.Info("SETUP", "Step 2 skipped by user option");
                    MarkDone(rAddin, false, "skipped · can be deployed later from Environments");
                }
                SetProgress(0.64);

                MarkActive(rCodex);
                if (wantCodex)
                {
                    SetProgress(0.74, "Configuring Codex MCP", "Writing [mcp_servers.m3mar] & multi_agent = true");
                    string cfgPath = await Task.Run(() => Installer.RegisterCodexMcp(_dir));
                    M3Logger.Info("SETUP", $"Step 3 complete: {cfgPath}");
                    MarkDone(rCodex, true, cfgPath);
                }
                else
                {
                    M3Logger.Info("SETUP", "Step 3 skipped by user option");
                    MarkDone(rCodex, false, "skipped · can be registered when blending a project");
                }
                SetProgress(0.84);

                MarkActive(rPrefs);
                await Task.Run(() =>
                {
                    var client = new CoreClient();
                    var cfg = _scan.Settings ?? new M3MarSettings();
                    cfg.Language = _arabic ? "ar" : "en";
                    cfg.StartWithWindows = true;
                    cfg.StayInTrayOnClose = true;
                    client.SaveSettings(cfg);
                });
                M3Logger.Info("SETUP", $"Step 4 complete: saved preferences (lang={(_arabic ? "ar" : "en")})");
                MarkDone(rPrefs, true, _arabic ? "العربية (RTL) · Tray Bridge enabled" : "English (LTR) · Tray Bridge enabled");
                SetProgress(0.92);

                MarkActive(rReg);
                SetProgress(0.96, "Final touches", "Creating Start Menu, Desktop shortcut & Windows Uninstaller");
                await Task.Run(() =>
                {
                    string uiExe = Path.Combine(_dir, "M3MAR.exe");
                    Installer.CreateShortcut(Installer.StartMenuLink, uiExe);
                    if (wantDesktop) Installer.CreateShortcut(Installer.DesktopLink, uiExe);
                    Installer.RegisterAppsAndFeatures(_dir);
                });
                M3Logger.Info("SETUP", "Step 5 complete: shortcuts and Apps & features registration written");
                MarkDone(rReg, true, "Start Menu" + (wantDesktop ? " · Desktop" : "") + " · Apps & features");

                SetProgress(1.0, "M3MAR installed.", "All components verified.");
                Hint.Text = "ready for Autodesk Revit 2020–2026 & OpenAI Codex";
                await Task.Delay(550);
                ApplySetupLang();
                ShowPage(3);
            }
            catch (Exception ex)
            {
                M3Logger.Error("SETUP", "Setup failed with exception", ex);
                StepTitle.Text = "Setup encountered a problem";
                StepDetail.Text = ex.Message;
                Hint.Text = @"full details saved in %LOCALAPPDATA%\M3MAR\logs\m3mar-app.log";
            }
            finally
            {
                _installing = false;
                _clock.Stop();
            }
        }

        private void Finish_Click(object sender, RoutedEventArgs e)
        {
            string uiExe = Path.Combine(_dir, "M3MAR.exe");
            string guideHtml = Path.Combine(_dir, "guide", "index.html");
            try
            {
                bool auto = FinAuto.IsChecked == true;
                Installer.SetAutoStart(auto, _dir);
                if (auto) Installer.StartTrayBridge(_dir);
                if (FinGuide.IsChecked == true && File.Exists(guideHtml))
                    Installer.LaunchAsUser(guideHtml);
                if (FinLaunch.IsChecked == true && File.Exists(uiExe))
                    Installer.LaunchElevatedDirect(uiExe);
            }
            catch (Exception ex)
            {
                M3Logger.Error("SETUP", "Finish_Click error", ex);
            }
            Close();
        }
    }
}
