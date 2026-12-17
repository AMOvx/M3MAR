using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using M3MAR.Core;

namespace M3MAR.UI
{
    public partial class MainWindow : Window
    {
        private readonly CoreClient _client = new();
        private readonly DispatcherTimer _liveTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };

        private EnvironmentScan _scan = new();
        private M3MarSettings _cfg = new();
        private DaemonStatus? _daemon;
        private bool _uiReady;
        private bool _forceExit;

        public MainWindow()
        {
            InitializeComponent();
            AboutText.Text = $"M3MAR v{CoreClient.Version}  ·  by AMO  ·  Rust M3MARCore.exe + C# WPF + Revit 2020–2026  ·  11 Cognitive Code-Mode Tools  ·  Shadow-World + Amirify BIM Graph";
            _liveTimer.Tick += async (_, _) => await PollLiveBridgeAsync();
            Loaded += async (_, _) => await InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            _uiReady = true;

            // Ensure lightweight Rust tray bridge is awake right away if tray mode is active
            _scan = await _client.ScanAsync();
            _cfg = _scan.Settings ?? new M3MarSettings();
            L.IsArabic = string.Equals(_cfg.Language, "ar", StringComparison.OrdinalIgnoreCase);

            // Apply initial checkbox states silently before hooking interactive updates
            SetArabic.IsChecked = L.IsArabic;
            SetAutoStart.IsChecked = _cfg.StartWithWindows;
            SetStayTray.IsChecked = _cfg.StayInTrayOnClose;
            SetReadOnly.IsChecked = _cfg.ReadOnlyShield;
            SetAdvanced.IsChecked = _cfg.ShowAdvanced;
            AdvancedSwitch.IsChecked = _cfg.ShowAdvanced;

            if (_cfg.PrecisionMode == "StudioSafe") ModeSafe.IsChecked = true;
            else if (_cfg.PrecisionMode == "MasterAutonomous") ModeAuto.IsChecked = true;
            else ModeFull.IsChecked = true;

            if (_cfg.StayInTrayOnClose)
            {
                CoreClient.EnsureTrayDaemonRunning();
            }

            ApplyLocalization();
            RenderAll();
            _liveTimer.Start();
            await PollLiveBridgeAsync();

            // If a required .NET runtime is missing, alert immediately and keep the gate locked until verified!
            if (_scan.RuntimeGateBlocked)
            {
                ShowToast(L.T("gate_still_missing"), isError: true);
            }
        }

        private async Task RescanAllAsync(bool showGateWarningIfStillMissing = false)
        {
            _scan = await _client.ScanAsync();
            _cfg = _scan.Settings ?? _cfg;
            RenderAll();
            await PollLiveBridgeAsync();

            if (showGateWarningIfStillMissing)
            {
                if (_scan.RuntimeGateBlocked)
                {
                    GateAlertTxt.Text = L.T("gate_still_missing");
                    GateAlertTxt.Visibility = Visibility.Visible;
                    ShowToast(L.T("gate_still_missing"), isError: true);
                }
                else
                {
                    GateAlertTxt.Visibility = Visibility.Collapsed;
                    ShowToast(L.IsArabic
                        ? "تم التحقق بنجاح! جميع بيئات .NET المطلوبة لريفت مثبتة وجاهزة."
                        : "Verified! All required .NET runtimes for your Revit installation(s) are confirmed installed.");
                }
            }
        }

        private async Task PollLiveBridgeAsync()
        {
            var (connected, st) = await _client.GetDaemonStatusAsync();
            _daemon = st;
            bool revitLinked = st != null && st.LiveSessions.Count > 0;

            HeroLogo.ActiveGold = revitLinked || !_scan.RuntimeGateBlocked;
            SideLogo.ActiveGold = revitLinked || connected;

            if (revitLinked)
            {
                var first = st!.LiveSessions[0];
                CoreDot.Fill = (Brush)FindResource("Mint");
                CoreText.Text = L.IsArabic
                    ? $"متصل · ريفت {first.RevitYear}"
                    : $"Linked · Revit {first.RevitYear}";
                CoreText.Foreground = (Brush)FindResource("Text");
                CorePill.BorderBrush = new SolidColorBrush(Color.FromArgb(110, 46, 242, 200));
                BridgeBadge.Visibility = Visibility.Visible;
                BridgeBadgeText.Text = $"{st.LiveSessions.Count} LIVE";
            }
            else if (connected)
            {
                CoreDot.Fill = (Brush)FindResource("Accent");
                CoreText.Text = L.T("core_ready");
                CoreText.Foreground = (Brush)FindResource("Text");
                CorePill.BorderBrush = new SolidColorBrush(Color.FromArgb(95, 245, 184, 65));
                BridgeBadge.Visibility = Visibility.Collapsed;
            }
            else
            {
                CoreDot.Fill = (Brush)FindResource("Muted");
                CoreText.Text = L.T("core_standby");
                CoreText.Foreground = (Brush)FindResource("Muted");
                CorePill.BorderBrush = (Brush)FindResource("Line2");
                BridgeBadge.Visibility = Visibility.Collapsed;
            }

            RenderBridgePage();
        }

        // =================== LOCALIZATION (ARABIC RTL <-> ENGLISH LTR) ===================
        private void ApplyLocalization()
        {
            // Apply FlowDirection on RootGrid (NOT Window) so WPF renders true crisp RTL Arabic
            // without triggering Win32 WS_EX_LAYOUTRTL horizontal HWND mirroring!
            RootGrid.FlowDirection = L.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            QuickLangBtn.Content = L.IsArabic ? "EN" : "عربي";

            BrandSubText.Text = L.T("brand_sub");
            NavHomeTxt.Text = "◉   " + L.T("nav_home");
            NavEnvTxt.Text = "◈   " + L.T("nav_env");
            NavProjectsTxt.Text = "≋   " + L.T("nav_projects");
            NavBridgeTxt.Text = "✚   " + L.T("nav_bridge");
            NavSettingsTxt.Text = "⚙   " + L.T("nav_settings");
            AdvTitleTxt.Text = L.T("adv_title");
            AdvSubTxt.Text = L.T("adv_sub");

            // Runtime Gate
            GateCapTxt.Text = L.T("gate_cap");
            GateTitleTxt.Text = L.T("gate_title");
            GateBodyTxt.Text = L.T("gate_body");
            GateRecheckBtn.Content = L.T("gate_recheck");
            GateExitBtn.Content = L.T("gate_exit");

            // Home
            CardRevitCap.Text = L.T("card_revit_cap");
            CardRevitBtn.Content = L.T("card_revit_btn");
            CardProjCap.Text = L.T("card_proj_cap");
            CardProjBtn.Content = L.T("card_proj_btn");
            CardBridgeCap.Text = L.T("card_bridge_cap");
            CardBridgeBtn.Content = L.T("card_bridge_btn");
            ModeCapTxt.Text = L.T("mode_cap");
            ModeHintTxt.Text = L.T("mode_hint");
            ModeSafeTitle.Text = L.T("mode_safe_title");
            ModeSafeDesc.Text = L.T("mode_safe_desc");
            ModeFullTitle.Text = L.T("mode_full_title");
            ModeFullDesc.Text = L.T("mode_full_desc");
            ModeAutoTitle.Text = L.T("mode_auto_title");
            ModeAutoDesc.Text = L.T("mode_auto_desc");
            ModeRecBadge.Text = L.T("recommended");
            TipsCapTxt.Text = L.T("tips_cap");
            BtnGuide.Content = L.T("btn_guide");
            BtnRollback.Content = L.T("btn_rollback");

            // Environments
            EnvCapTxt.Text = L.T("env_cap");
            EnvTitleTxt.Text = L.T("env_title");
            EnvSubTxt.Text = L.T("env_sub");
            EnvRescanBtn.Content = L.T("env_rescan");
            EnvConfirmBtn.Content = L.T("env_confirm");
            EnvRevitSecTxt.Text = L.T("env_revit_sec");
            EnvCodexSecTxt.Text = L.T("env_codex_sec");
            BrowseRevitBtn.Content = L.T("env_browse");
            BrowseCodexBtn.Content = L.T("env_browse");

            // Projects
            ProjCapTxt.Text = L.T("proj_cap");
            ProjTitleTxt.Text = L.T("proj_title");
            ProjSubTxt.Text = L.T("proj_sub");
            AddProjectBtn.Content = L.T("proj_add");

            // Bridge
            BridgeCapTxt.Text = L.T("bridge_cap");
            BridgeTitleTxt.Text = L.T("bridge_title");
            BridgeSubTxt.Text = L.T("bridge_sub");
            BridgeExportLogsBtn.Content = L.T("btn_export_logs");
            StartTrayBtn.Content = L.T("bridge_start_tray");
            BridgeCpTxt.Text = L.T("bridge_checkpoints");

            // Settings
            SetLangTitle.Text = L.T("set_lang_title");
            SetLangSub.Text = L.T("set_lang_sub");
            SetWinTitle.Text = L.T("set_win_title");
            SetWinSub.Text = L.T("set_win_sub");
            SetTrayTitle.Text = L.T("set_tray_title");
            SetTraySub.Text = L.T("set_tray_sub");
            SetRoTitle.Text = L.T("set_ro_title");
            SetRoSub.Text = L.T("set_ro_sub");
            SetAdvTitle.Text = L.T("set_adv_title");
            SetAdvSub.Text = L.T("set_adv_sub");
            SetToolsCap.Text = L.T("set_tools_cap");
            BtnExportLogs.Content = L.T("btn_export_logs");
            BtnOpenLogs.Content = L.T("btn_open_logs");
            BtnSetGuide.Content = L.T("btn_guide");
            BtnOpenCodex.Content = L.T("btn_open_codex");
            BtnOpenAddins.Content = L.T("btn_open_addins");
            BtnOpenData.Content = L.T("btn_open_data");
            BtnUninstall.Content = L.T("btn_uninstall");
        }

        // =================== RENDERERS ===================
        private void RenderAll()
        {
            RenderRuntimeGate();
            RenderHeroAndHome();
            RenderEnvironmentsPage();
            RenderProjectsPage();
            RenderBridgePage();
            RenderAdvancedPanel();
        }

        private void RenderRuntimeGate()
        {
            GateRuntimeList.Children.Clear();
            if (!_scan.RuntimeGateBlocked || _scan.MissingRequiredRuntimes.Count == 0)
            {
                RuntimeGateBanner.Visibility = Visibility.Collapsed;
                return;
            }

            RuntimeGateBanner.Visibility = Visibility.Visible;
            foreach (var req in _scan.MissingRequiredRuntimes)
            {
                string years = string.Join(", ", req.RequiredByYears.Select(y => $"Revit {y}"));
                var row = new Border
                {
                    Background = (Brush)FindResource("Panel"),
                    BorderBrush = (Brush)FindResource("Bad"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(14, 12, 14, 12),
                    Margin = new Thickness(0, 0, 0, 8)
                };
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var info = new StackPanel();
                info.Children.Add(new TextBlock
                {
                    Text = $"{req.DisplayName}  ({(L.IsArabic ? "مطلوب لـ" : "Required by")}: {years})",
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)FindResource("Text")
                });
                info.Children.Add(new TextBlock
                {
                    Text = $"{(L.IsArabic ? "الحالة الحالية" : "Current status")}: {req.InstalledVersion}  ·  {req.OfficialPageUrl}",
                    Style = (Style)FindResource("MonoT"),
                    Margin = new Thickness(0, 3, 0, 0)
                });
                Grid.SetColumn(info, 0);

                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var dlBtn = new Button
                {
                    Style = (Style)FindResource("GoldBtn"),
                    Content = L.T("gate_download"),
                    Padding = new Thickness(14, 8, 14, 8),
                    Margin = new Thickness(8, 0, 8, 0)
                };
                dlBtn.Click += (_, _) => OpenUrl(req.DirectDownloadUrl);

                var pageBtn = new Button
                {
                    Style = (Style)FindResource("Small"),
                    Content = L.T("gate_page")
                };
                pageBtn.Click += (_, _) => OpenUrl(req.OfficialPageUrl);

                btns.Children.Add(dlBtn);
                btns.Children.Add(pageBtn);
                Grid.SetColumn(btns, 1);

                grid.Children.Add(info);
                grid.Children.Add(btns);
                row.Child = grid;
                GateRuntimeList.Children.Add(row);
            }
        }

        private void RenderHeroAndHome()
        {
            HeroChips.Children.Clear();
            var primaryRevit = _scan.RevitInstallations.FirstOrDefault();

            if (primaryRevit != null)
            {
                HeroEyebrow.Text = L.IsArabic
                    ? $"تم الاكتشاف · {primaryRevit.DisplayName.ToUpperInvariant()} + كودكس"
                    : $"DETECTED · {primaryRevit.DisplayName.ToUpperInvariant()} + CODEX";
                HeroTitle.Text = primaryRevit.DisplayName;
                HeroSubtitle.Text = $"{primaryRevit.RequiredRuntimeName}  ·  {primaryRevit.TerrainApi}";
                HeroSpecs.Text = $"{_scan.RevitInstallations.Count} Revit (2020–2026)  ·  Codex {(_scan.Codex.Detected ? "Found" : "Standby")}  ·  {_scan.Projects.Count} Projects  ·  11 Cognitive Tools";

                RevitBadge.Visibility = Visibility.Visible;
                RevitBadgeText.Text = primaryRevit.Year.ToString();
            }
            else
            {
                HeroEyebrow.Text = L.IsArabic
                    ? "بانتظار تحديد مسار ريفت (2020–2026)"
                    : "READY · CONFIRM REVIT (2020–2026) & CODEX";
                HeroTitle.Text = L.IsArabic ? "معمار — جسر ريفت وكودكس" : "M3MAR Precision Bridge";
                HeroSubtitle.Text = L.IsArabic
                    ? "اضغط على «البيئة والمسارات» لتأكيد مسار ريفت أو إضافة مسار مخصص"
                    : "Open Environments to verify a custom Revit 2020–2026 path or confirm Codex";
                HeroSpecs.Text = "Revit 2020–2026 Supported  ·  .NET 4.8 & .NET 8.0 Engine  ·  90% Token Reduction  ·  Amirify Native Fusion";
                RevitBadge.Visibility = Visibility.Collapsed;
            }

            if (_scan.Projects.Count > 0)
            {
                ProjectsBadge.Visibility = Visibility.Visible;
                ProjectsBadgeText.Text = _scan.Projects.Count.ToString();
            }
            else
            {
                ProjectsBadge.Visibility = Visibility.Collapsed;
            }

            // Hero status chips
            AddChip(_scan.RuntimeGateBlocked ? ".NET Missing" : ".NET Verified", _scan.RuntimeGateBlocked ? "Bad" : "Mint");
            AddChip(_scan.Codex.McpRegistered ? "Codex MCP Active" : "MCP Pending", _scan.Codex.McpRegistered ? "Accent" : "Warn");
            bool anyAmirify = _scan.Projects.Any(p => p.Amirify.Detected) || _scan.Codex.GlobalAmirifyInstalled;
            AddChip(anyAmirify ? "Amirify Detected" : "Amirify Ready", anyAmirify ? "Azure" : "Muted");
            AddChip("Local Named Pipe", "Muted");

            // 3 Action Metric Cards
            if (primaryRevit != null)
            {
                StatRevit.Text = primaryRevit.RuntimeInstalled
                    ? (L.IsArabic ? $"ريفت {primaryRevit.Year} ✓" : $"Revit {primaryRevit.Year} ✓")
                    : (L.IsArabic ? $"ريفت {primaryRevit.Year} (!)" : $"Revit {primaryRevit.Year} (!)");
                StatRevit.Foreground = (Brush)FindResource(primaryRevit.RuntimeInstalled ? "Mint" : "Bad");
                StatRevitSub.Text = $"{primaryRevit.RequiredRuntimeName} · {(primaryRevit.RuntimeInstalled ? "Verified" : "Missing — install required")} · {_scan.RevitInstallations.Count} version(s) found.";
            }
            else
            {
                StatRevit.Text = L.IsArabic ? "تحديد يدوي" : "Not Auto-Found";
                StatRevit.Foreground = (Brush)FindResource("Warn");
                StatRevitSub.Text = L.IsArabic
                    ? "لم يُعثر على ريفت في المسار الافتراضي. يمكنك استعراض مساره وتأكيده من تبويب البيئة."
                    : "No Revit 2020–2026 in default Program Files yet. Click Verify paths to browse a custom drive.";
            }

            int amirifyCount = _scan.Projects.Count(p => p.Amirify.Detected);
            StatProj.Text = L.IsArabic ? $"{_scan.Projects.Count} مشروع" : $"{_scan.Projects.Count} Found";
            StatProjSub.Text = string.IsNullOrWhiteSpace(_cfg.ActiveProjectPath)
                ? (L.IsArabic
                    ? $"تم العثور على Amirify في {amirifyCount} مشروع. اختر مشروعك لدمج المهارات."
                    : $"{amirifyCount} with Amirify detected. Choose which project to work on or enhance.")
                : (L.IsArabic
                    ? $"المشروع النشط: {Path.GetFileName(_cfg.ActiveProjectPath)} · مدموج مع معمار."
                    : $"Active blended project: {Path.GetFileName(_cfg.ActiveProjectPath)} (M3MAR + Amirify).");

            bool addinReady = _scan.RevitInstallations.Any(r => r.AddinInstalled);
            StatBridge.Text = addinReady
                ? (L.IsArabic ? "الإضافة جاهزة ✓" : "Add-in Ready ✓")
                : (L.IsArabic ? "جاهز للتثبيت" : "Ready to Deploy");
            StatBridge.Foreground = (Brush)FindResource(addinReady ? "Accent" : "Text");
            StatBridgeSub.Text = L.IsArabic
                ? "إضافة C# معزولة (Roslyn + Failure Shield) لريفت 2020–2026 بدون صلاحيات مسؤول."
                : "Isolated C# Roslyn + Zero-Hang Failure Shield for Revit 2020–2026 (no admin UAC needed).";

            // Contextual Workspace Tips
            WorkspaceTips.Children.Clear();
            var tips = new List<string>();
            if (_scan.RuntimeGateBlocked)
            {
                tips.Add(L.IsArabic
                    ? "قم بتثبيت بيئة .NET المفقودة من الرابط الرسمي في الأعلى، ثم أغلق معمار وأعد فتحه ليؤكد التثبيت تلقائياً."
                    : "Install the missing .NET runtime via the official Microsoft button above, then exit and reopen M3MAR to verify.");
            }
            if (!_cfg.PathsConfirmed)
            {
                tips.Add(L.IsArabic
                    ? "افتح «البيئة والمسارات» للتحقق من مسار Autodesk Revit و OpenAI Codex وتأكيدهما بنقرة واحدة."
                    : "Open Environments to confirm where M3MAR found Autodesk Revit & OpenAI Codex before deploying.");
            }
            tips.Add(L.IsArabic
                ? "في «المشاريع و Amirify»، اختر مشروع كودكس الذي تعمل عليه ليقوم معمار بدمج ذاكرة Amirify مع مهارة معمار المعمارية وتسجيل خادم MCP تلقائياً."
                : "In Projects & Amirify, pick your Codex project to non-destructively blend Amirify's knowledge graph with M3MAR's 9-tool Code-Mode MCP.");
            tips.Add(L.IsArabic
                ? "داخل كودكس، يحاكي معمار كل مرحلة أولاً في عالم الظل (revit_simulate) ليكتشف التعارضات قبل لمس ملف ريفت، ثم يحقن نموذج ريفت 3D مباشرة في ذاكرة Amirify."
                : "Inside Codex, M3MAR rehearses every phase in Shadow-World (revit_simulate) before touching your .rvt, then injects live 3D BIM topology directly into Amirify's graph.");

            foreach (string tip in tips)
            {
                var row = new Grid { Margin = new Thickness(0, 0, 0, 7) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var arrow = new TextBlock
                {
                    Text = L.IsArabic ? "←  " : "→  ",
                    Foreground = (Brush)FindResource("Accent"),
                    FontWeight = FontWeights.Bold
                };
                var txt = new TextBlock { Text = tip, Style = (Style)FindResource("MutedT"), TextWrapping = TextWrapping.Wrap };
                Grid.SetColumn(arrow, 0);
                Grid.SetColumn(txt, 1);
                row.Children.Add(arrow);
                row.Children.Add(txt);
                WorkspaceTips.Children.Add(row);
            }
        }

        private void RenderEnvironmentsPage()
        {
            RevitListPanel.Children.Clear();
            if (_scan.RevitInstallations.Count == 0)
            {
                RevitListPanel.Children.Add(new TextBlock
                {
                    Text = L.IsArabic
                        ? "لم يتم العثور تلقائياً على تثبيت Autodesk Revit (2020–2026) في المسارات القياسية. أدخل السنة واستعرض مجلد Revit.exe أدناه لتأكيده."
                        : "No Autodesk Revit (2020–2026) installation was auto-detected in standard paths. Enter your Revit year and browse to Revit.exe below to confirm it.",
                    Style = (Style)FindResource("MutedT"),
                    Margin = new Thickness(0, 0, 0, 8)
                });
            }
            else
            {
                foreach (var r in _scan.RevitInstallations)
                {
                    var card = new Border
                    {
                        Background = (Brush)FindResource("Panel2"),
                        BorderBrush = (Brush)FindResource(r.RuntimeInstalled ? "Line2" : "Bad"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(14),
                        Padding = new Thickness(16, 13, 16, 13),
                        Margin = new Thickness(0, 0, 0, 10)
                    };
                    var g = new Grid();
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    var left = new StackPanel();
                    var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
                    titleRow.Children.Add(new TextBlock { Text = r.DisplayName, FontSize = 15.5, FontWeight = FontWeights.SemiBold });
                    titleRow.Children.Add(MakePill(r.RuntimeInstalled ? $"{r.RequiredRuntimeName} ✓" : $"{r.RequiredRuntimeName} MISSING",
                        r.RuntimeInstalled ? "Mint" : "Bad"));
                    if (r.AddinInstalled) titleRow.Children.Add(MakePill("Add-in Installed", "Accent"));
                    if (r.IsRunning) titleRow.Children.Add(MakePill("Running", "Azure"));
                    left.Children.Add(titleRow);

                    left.Children.Add(new TextBlock
                    {
                        Text = $"{r.InstallDir}  ·  Addins: {r.AddinsDir}  ·  API: {r.TerrainApi}",
                        Style = (Style)FindResource("MonoT"),
                        Margin = new Thickness(0, 5, 0, 0)
                    });
                    Grid.SetColumn(left, 0);

                    int capturedYear = r.Year;
                    var deployBtn = new Button
                    {
                        Style = (Style)FindResource(r.AddinInstalled ? "Ghost" : "Primary"),
                        Content = r.AddinInstalled ? L.T("env_redeploy_addin") : L.T("env_deploy_addin"),
                        VerticalAlignment = VerticalAlignment.Center,
                        IsEnabled = r.RuntimeInstalled
                    };
                    deployBtn.Click += async (_, _) => await DeployForYearAsync(capturedYear);
                    Grid.SetColumn(deployBtn, 1);

                    g.Children.Add(left);
                    g.Children.Add(deployBtn);
                    card.Child = g;
                    RevitListPanel.Children.Add(card);
                }
            }

            // Populate editable path boxes
            var firstRevit = _scan.RevitInstallations.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(RevitPathBox.Text))
            {
                RevitPathBox.Text = _cfg.ConfirmedRevitPath ?? firstRevit?.ExePath ?? @"C:\Program Files\Autodesk\Revit 2026\Revit.exe";
                RevitYearBox.Text = (_cfg.ConfirmedRevitYear ?? firstRevit?.Year ?? 2026).ToString();
            }
            if (string.IsNullOrWhiteSpace(CodexHomeBox.Text))
            {
                CodexHomeBox.Text = _scan.Codex.CodexHome;
            }
            if (string.IsNullOrWhiteSpace(CodexExeBox.Text))
            {
                CodexExeBox.Text = _scan.Codex.ExecutablePath;
            }

            CodexSummaryTxt.Text = _scan.Codex.Detected
                ? $"Detected Codex at {_scan.Codex.CodexHome} · {_scan.Codex.TotalSessionsScanned} session(s) scanned · MCP: {(_scan.Codex.McpRegistered ? "Registered ✓" : "Not registered yet")} · Global Amirify: {(_scan.Codex.GlobalAmirifyInstalled ? "Yes ✓" : "Project-scoped")}"
                : $"Default Codex config location: {_scan.Codex.CodexHome} (M3MAR will initialize config.toml safely when you confirm or blend a project).";

            // .NET Runtime Matrix
            DotNetMatrixPanel.Children.Clear();
            foreach (var req in _scan.DotnetRequirements)
            {
                var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var sp = new StackPanel();
                string range = req.RuntimeId == "net8-desktop" ? "Revit 2025 – 2026" : "Revit 2020 – 2024";
                sp.Children.Add(new TextBlock
                {
                    Text = $"{req.DisplayName}  ({range})",
                    FontWeight = FontWeights.SemiBold
                });
                sp.Children.Add(new TextBlock
                {
                    Text = $"{(req.Installed ? "✓ Installed" : "✕ Missing")}: {req.InstalledVersion}",
                    Style = (Style)FindResource("MonoT"),
                    Foreground = (Brush)FindResource(req.Installed ? "Mint" : "Bad")
                });
                Grid.SetColumn(sp, 0);

                var dl = new Button
                {
                    Style = (Style)FindResource(req.Installed ? "Small" : "GoldBtn"),
                    Content = req.Installed ? L.T("gate_page") : L.T("gate_download"),
                    VerticalAlignment = VerticalAlignment.Center
                };
                dl.Click += (_, _) => OpenUrl(req.Installed ? req.OfficialPageUrl : req.DirectDownloadUrl);
                Grid.SetColumn(dl, 1);

                row.Children.Add(sp);
                row.Children.Add(dl);
                DotNetMatrixPanel.Children.Add(row);
            }
        }

        private void RenderProjectsPage()
        {
            ProjectsListPanel.Children.Clear();
            if (_scan.Projects.Count == 0)
            {
                var empty = new Border { Style = (Style)FindResource("Card") };
                empty.Child = new TextBlock
                {
                    Text = L.IsArabic
                        ? "لم يتم العثور على مشاريع في سجل كودكس بعد. اضغط «+ إضافة مجلد مشروع» لاختيار مجلد مشروعك المعماري ودمج Amirify و M3MAR معه فوراً."
                        : "No Codex projects were found in ~/.codex/config.toml or sessions yet. Click \"+ Add project folder\" above to pick your project folder and blend Amirify + M3MAR immediately.",
                    Style = (Style)FindResource("MutedT")
                };
                ProjectsListPanel.Children.Add(empty);
                return;
            }

            foreach (var p in _scan.Projects)
            {
                bool isActive = !string.IsNullOrWhiteSpace(_cfg.ActiveProjectPath) &&
                                _cfg.ActiveProjectPath.Equals(p.Path, StringComparison.OrdinalIgnoreCase);

                var card = new Border
                {
                    Style = (Style)FindResource("Card"),
                    Margin = new Thickness(0, 0, 0, 12),
                    BorderBrush = (Brush)FindResource(isActive ? "Accent" : (p.Amirify.Detected ? "Azure" : "Line"))
                };

                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var left = new StackPanel { Margin = new Thickness(0, 0, 18, 0) };
                var titleRow = new WrapPanel();
                titleRow.Children.Add(new TextBlock { Text = p.Name, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 8, 0) });

                if (isActive) titleRow.Children.Add(MakePill("ACTIVE", "Accent"));
                if (p.M3marBlended) titleRow.Children.Add(MakePill("M3MAR Fused ✓", "Mint"));
                if (p.Amirify.HasGraphJson)
                    titleRow.Children.Add(MakePill($"Amirify Graph · {p.Amirify.NodeCount} nodes / {p.Amirify.EdgeCount} edges", "Azure"));
                else if (p.Amirify.Detected)
                    titleRow.Children.Add(MakePill("Amirify Skill Detected", "Azure"));
                if (p.HasRvtFiles) titleRow.Children.Add(MakePill(".RVT Detected", "Accent"));
                if (p.SessionCount > 0) titleRow.Children.Add(MakePill($"{p.SessionCount} Codex session(s)", "Muted"));

                left.Children.Add(titleRow);
                left.Children.Add(new TextBlock { Text = p.Path, Style = (Style)FindResource("MonoT"), Margin = new Thickness(0, 5, 0, 0) });

                if (!string.IsNullOrWhiteSpace(p.Amirify.SkillLocation))
                {
                    left.Children.Add(new TextBlock
                    {
                        Text = $"Amirify: {p.Amirify.SkillLocation}",
                        Style = (Style)FindResource("MonoT"),
                        Foreground = (Brush)FindResource("Azure"),
                        Margin = new Thickness(0, 3, 0, 0)
                    });
                }
                if (!string.IsNullOrWhiteSpace(p.LastPromptPreview))
                {
                    left.Children.Add(new TextBlock
                    {
                        Text = $"Last Codex session: \"{p.LastPromptPreview}\"",
                        Style = (Style)FindResource("MutedT"),
                        Margin = new Thickness(0, 5, 0, 0)
                    });
                }
                Grid.SetColumn(left, 0);

                string capturedPath = p.Path;
                var btn = new Button
                {
                    Style = (Style)FindResource(p.M3marBlended ? "Ghost" : "Primary"),
                    Content = p.M3marBlended ? L.T("proj_reblend_btn") : L.T("proj_blend_btn"),
                    VerticalAlignment = VerticalAlignment.Center
                };
                btn.Click += async (_, _) => await BlendProjectAsync(capturedPath);
                Grid.SetColumn(btn, 1);

                g.Children.Add(left);
                g.Children.Add(btn);
                card.Child = g;
                ProjectsListPanel.Children.Add(card);
            }
        }

        private void RenderBridgePage()
        {
            var tel = _daemon?.Telemetry;
            KpiCalls.Text = (tel?.TotalToolCalls ?? 0).ToString("N0");
            KpiElements.Text = (tel?.TotalElementsAuthored ?? 0).ToString("N0");
            KpiTokensSaved.Text = (tel?.EstimatedTokensSaved ?? 0).ToString("N0");
            KpiLastTool.Text = string.IsNullOrWhiteSpace(tel?.LastToolName)
                ? "idle · awaiting Codex MCP call"
                : $"last: {tel.LastToolName} ({tel.LastElapsedMs} ms)";

            LiveSessionsPanel.Children.Clear();
            var sessions = _daemon?.LiveSessions ?? _scan.LiveRevitSessions;
            if (sessions.Count == 0)
            {
                LiveSessionsPanel.Children.Add(new TextBlock
                {
                    Text = L.IsArabic
                        ? "لا توجد جلسة ريفت نشطة حالياً. بعد تثبيت الإضافة وفتح أي مشروع في Autodesk Revit، سيظهر هنا تلقائياً فوراً."
                        : "No active Revit Named Pipe sessions right now. Deploy the M3MAR Add-in and open Autodesk Revit — live sessions appear here automatically.",
                    Style = (Style)FindResource("MutedT")
                });
            }
            else
            {
                foreach (var s in sessions)
                {
                    var row = new Border
                    {
                        Background = (Brush)FindResource("Panel2"),
                        BorderBrush = (Brush)FindResource("Mint"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(12),
                        Padding = new Thickness(14, 10, 14, 10),
                        Margin = new Thickness(0, 0, 0, 8)
                    };
                    var sp = new StackPanel();
                    sp.Children.Add(new TextBlock
                    {
                        Text = $"● Autodesk Revit {s.RevitYear}  —  {(string.IsNullOrWhiteSpace(s.ActiveDocument) ? "(No project open)" : s.ActiveDocument)}",
                        FontWeight = FontWeights.SemiBold,
                        Foreground = (Brush)FindResource("Mint")
                    });
                    sp.Children.Add(new TextBlock
                    {
                        Text = $"PID {s.Pid}  ·  Pipe: {s.PipeName}",
                        Style = (Style)FindResource("MonoT"),
                        Margin = new Thickness(0, 3, 0, 0)
                    });
                    row.Child = sp;
                    LiveSessionsPanel.Children.Add(row);
                }
            }

            CheckpointsPanel.Children.Clear();
            var cps = tel?.Checkpoints ?? new List<CheckpointEntry>();
            if (cps.Count == 0)
            {
                CheckpointsPanel.Children.Add(new TextBlock
                {
                    Text = L.IsArabic
                        ? "لم يتم تسجيل مراحل معمارية بعد. كل مرحلة ينفذها كودكس عبر revit_batch تُحفظ هنا تلقائياً لتتمكن من التراجع عنها بنقرة واحدة."
                        : "No architectural checkpoints recorded yet. Every Codex phase executed via revit_batch is tracked here for 1-click rollback.",
                    Style = (Style)FindResource("MutedT")
                });
            }
            else
            {
                foreach (var cp in cps.Take(12))
                {
                    var row = new TextBlock
                    {
                        Text = $"• {cp.Phase}  [{cp.Zone}]  ·  {cp.ElementCount} elements  ·  {cp.RevitDoc}  ({cp.Id})",
                        Style = (Style)FindResource("MonoT"),
                        Foreground = (Brush)FindResource("Text"),
                        Margin = new Thickness(0, 0, 0, 6)
                    };
                    CheckpointsPanel.Children.Add(row);
                }
            }
        }

        private void RenderAdvancedPanel()
        {
            AdvancedDiagnosticsCard.Visibility = _cfg.ShowAdvanced ? Visibility.Visible : Visibility.Collapsed;
            if (!_cfg.ShowAdvanced) return;

            string cfgPath = _scan.Codex.ConfigTomlPath;
            string preview = File.Exists(cfgPath)
                ? File.ReadAllText(cfgPath)
                : "(~/.codex/config.toml has not been created yet — blend a project to write [mcp_servers.m3mar] safely)";
            if (preview.Length > 1800) preview = preview.Substring(0, 1800) + "\n…";
            AdvancedConfigPreview.Text = $"Core EXE: {CoreClient.CoreExePath}\nControl Pipe: \\\\.\\pipe\\M3MAR.Control\nCodex config.toml: {cfgPath}\n\n{preview}";
        }

        private void AddChip(string text, string brushKey)
        {
            HeroChips.Children.Add(MakePill(text, brushKey, new Thickness(0, 0, 8, 6)));
        }

        private Border MakePill(string text, string brushKey, Thickness? margin = null)
        {
            var b = (Brush)FindResource(brushKey);
            return new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderBrush = b,
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(Color.FromRgb(11, 14, 18)),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = margin ?? new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = (FontFamily)FindResource("Mono"),
                    FontSize = 11,
                    Foreground = b
                }
            };
        }

        private void ShowToast(string msg, bool isError = false)
        {
            if (isError) M3Logger.Warn("UI_TOAST", msg);
            else M3Logger.Info("UI_TOAST", msg);
            ToastText.Text = msg;
            ToastBanner.BorderBrush = (Brush)FindResource(isError ? "Bad" : "Accent");
            ToastBanner.Visibility = Visibility.Visible;
        }

        // =================== INTERACTIONS ===================
        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            if (!_uiReady || sender is not RadioButton rb) return;
            string tag = rb.Tag?.ToString() ?? "Home";
            PageHome.Visibility = tag == "Home" ? Visibility.Visible : Visibility.Collapsed;
            PageEnv.Visibility = tag == "Env" ? Visibility.Visible : Visibility.Collapsed;
            PageProjects.Visibility = tag == "Projects" ? Visibility.Visible : Visibility.Collapsed;
            PageBridge.Visibility = tag == "Bridge" ? Visibility.Visible : Visibility.Collapsed;
            PageSettings.Visibility = tag == "Settings" ? Visibility.Visible : Visibility.Collapsed;
            Scroller.ScrollToTop();
        }

        private void GoEnv_Click(object sender, RoutedEventArgs e) => NavEnv.IsChecked = true;
        private void GoProjects_Click(object sender, RoutedEventArgs e) => NavProjects.IsChecked = true;

        private async void QuickDeployBridge_Click(object sender, RoutedEventArgs e)
        {
            if (_scan.RuntimeGateBlocked)
            {
                ShowToast(L.T("gate_still_missing"), isError: true);
                return;
            }
            var target = _scan.RevitInstallations.FirstOrDefault();
            if (target != null)
            {
                await DeployForYearAsync(target.Year);
            }
            else if (int.TryParse(RevitYearBox.Text.Trim(), out int yr) && yr >= 2020 && yr <= 2026)
            {
                await DeployForYearAsync(yr);
            }
            else
            {
                NavEnv.IsChecked = true;
            }
        }

        private async Task DeployForYearAsync(int revitYear)
        {
            if (_scan.RuntimeGateBlocked)
            {
                ShowToast(L.T("gate_still_missing"), isError: true);
                return;
            }
            var (ok, msg) = _client.DeployRevitAddin(revitYear);
            ShowToast(msg, isError: !ok);
            await RescanAllAsync();
        }

        private async void ConfirmPathsAndDeploy_Click(object sender, RoutedEventArgs e)
        {
            if (int.TryParse(RevitYearBox.Text.Trim(), out int yr) && yr >= 2020 && yr <= 2026)
            {
                _cfg.ConfirmedRevitYear = yr;
            }
            _cfg.ConfirmedRevitPath = RevitPathBox.Text.Trim();
            _cfg.ConfirmedCodexHome = CodexHomeBox.Text.Trim();
            _cfg.ConfirmedCodexExe = CodexExeBox.Text.Trim();
            _cfg.PathsConfirmed = true;
            _client.SaveSettings(_cfg);

            await RescanAllAsync();

            if (_scan.RuntimeGateBlocked)
            {
                ShowToast(L.T("gate_still_missing"), isError: true);
                return;
            }

            // Deploy add-in for every detected & runtime-ready Revit version (or confirmed year)
            var deployedYears = new List<int>();
            foreach (var r in _scan.RevitInstallations.Where(x => x.RuntimeInstalled))
            {
                var (ok, _) = _client.DeployRevitAddin(r.Year);
                if (ok) deployedYears.Add(r.Year);
            }
            if (deployedYears.Count == 0 && _cfg.ConfirmedRevitYear.HasValue)
            {
                var (ok, msg) = _client.DeployRevitAddin(_cfg.ConfirmedRevitYear.Value);
                if (ok) deployedYears.Add(_cfg.ConfirmedRevitYear.Value);
                else { ShowToast(msg, isError: true); return; }
            }

            await RescanAllAsync();
            ShowToast(L.IsArabic
                ? $"تم تأكيد المسارات وتثبيت جسر معمار لريفت ({string.Join(", ", deployedYears)}) بنجاح! اختر مشروعك الآن من «المشاريع و Amirify»."
                : $"Paths confirmed & M3MAR Revit Add-in deployed for Revit {string.Join(", ", deployedYears)}! Now pick your project in Projects & Amirify.");
        }

        private async Task BlendProjectAsync(string projectPath)
        {
            int? yr = _cfg.ConfirmedRevitYear ?? _scan.RevitInstallations.FirstOrDefault()?.Year ?? 2026;
            var res = await _client.BlendProjectAsync(projectPath, yr, installGlobal: true);
            ShowToast(res.Message, isError: !res.Success);
            await RescanAllAsync();
        }

        private async void AddCustomProject_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog
            {
                Title = L.IsArabic ? "اختر مجلد مشروع كودكس" : "Select your Codex project folder"
            };
            if (dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
            {
                if (!_cfg.CustomProjects.Contains(dlg.FolderName, StringComparer.OrdinalIgnoreCase))
                {
                    _cfg.CustomProjects.Add(dlg.FolderName);
                    _client.SaveSettings(_cfg);
                }
                await BlendProjectAsync(dlg.FolderName);
            }
        }

        private void BrowseRevit_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Locate Autodesk Revit (Revit.exe)",
                Filter = "Revit Executable (Revit.exe)|Revit.exe|All files (*.*)|*.*"
            };
            if (dlg.ShowDialog(this) == true)
            {
                RevitPathBox.Text = dlg.FileName;
                for (int y = 2026; y >= 2020; y--)
                {
                    if (dlg.FileName.Contains(y.ToString()))
                    {
                        RevitYearBox.Text = y.ToString();
                        break;
                    }
                }
            }
        }

        private void BrowseCodexHome_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog { Title = "Select Codex Home folder (.codex)" };
            if (dlg.ShowDialog(this) == true)
            {
                CodexHomeBox.Text = dlg.FolderName;
            }
        }

        private async void Rescan_Click(object sender, RoutedEventArgs e) => await RescanAllAsync(showGateWarningIfStillMissing: false);
        private async void RecheckRuntime_Click(object sender, RoutedEventArgs e) => await RescanAllAsync(showGateWarningIfStillMissing: true);

        private async void ExitForRuntimeInstall_Click(object sender, RoutedEventArgs e)
        {
            // Exit completely so when the student returns after installing .NET, M3MAR re-verifies fresh!
            _forceExit = true;
            await CoreClient.StopTrayDaemonAsync();
            Close();
        }

        private async void Mode_Checked(object sender, RoutedEventArgs e)
        {
            if (!_uiReady || sender is not RadioButton rb) return;
            string mode = rb.Tag?.ToString() ?? "FullArchitect";
            _cfg.PrecisionMode = mode;
            _cfg.ReadOnlyShield = mode == "StudioSafe";
            SetReadOnly.IsChecked = _cfg.ReadOnlyShield;
            _client.SaveSettings(_cfg);
            await _client.SetReadOnlyShieldAsync(_cfg.ReadOnlyShield);
        }

        private void QuickLang_Click(object sender, RoutedEventArgs e)
        {
            SetArabic.IsChecked = !L.IsArabic;
            SetArabic_Click(sender, e);
        }

        private void SetArabic_Click(object sender, RoutedEventArgs e)
        {
            L.IsArabic = SetArabic.IsChecked == true;
            _cfg.Language = L.IsArabic ? "ar" : "en";
            _client.SaveSettings(_cfg);
            ApplyLocalization();
            RenderAll();
        }

        private async void SetAutoStart_Click(object sender, RoutedEventArgs e)
        {
            bool on = SetAutoStart.IsChecked == true;
            _cfg.StartWithWindows = on;
            _client.SaveSettings(_cfg);
            await _client.SetAutoStartAsync(on);
            ShowToast(on
                ? (L.IsArabic ? "تم تفعيل التشغيل التلقائي مع ويندوز." : "Start with Windows enabled.")
                : (L.IsArabic ? "تم إيقاف التشغيل التلقائي مع ويندوز." : "Start with Windows disabled."));
        }

        private void SetStayTray_Click(object sender, RoutedEventArgs e)
        {
            _cfg.StayInTrayOnClose = SetStayTray.IsChecked == true;
            _client.SaveSettings(_cfg);
            if (_cfg.StayInTrayOnClose) CoreClient.EnsureTrayDaemonRunning();
        }

        private async void SetReadOnly_Click(object sender, RoutedEventArgs e)
        {
            _cfg.ReadOnlyShield = SetReadOnly.IsChecked == true;
            if (_cfg.ReadOnlyShield) ModeSafe.IsChecked = true;
            else if (ModeSafe.IsChecked == true) ModeFull.IsChecked = true;
            _client.SaveSettings(_cfg);
            await _client.SetReadOnlyShieldAsync(_cfg.ReadOnlyShield);
        }

        private void Advanced_Click(object sender, RoutedEventArgs e)
        {
            bool on = AdvancedSwitch.IsChecked == true;
            SetAdvanced.IsChecked = on;
            _cfg.ShowAdvanced = on;
            _client.SaveSettings(_cfg);
            RenderAdvancedPanel();
        }

        private void SetAdvanced_Click(object sender, RoutedEventArgs e)
        {
            bool on = SetAdvanced.IsChecked == true;
            AdvancedSwitch.IsChecked = on;
            _cfg.ShowAdvanced = on;
            _client.SaveSettings(_cfg);
            RenderAdvancedPanel();
        }

        private void CorePill_Click(object sender, MouseButtonEventArgs e)
        {
            CoreClient.EnsureTrayDaemonRunning();
            NavBridge.IsChecked = true;
        }

        private async void StartTray_Click(object sender, RoutedEventArgs e)
        {
            CoreClient.EnsureTrayDaemonRunning();
            await Task.Delay(350);
            await PollLiveBridgeAsync();
            ShowToast(L.IsArabic ? "تم تشغيل جسر الخلفية في شريط المهام." : "M3MAR native Rust tray bridge is running.");
        }

        private async void RollbackLast_Click(object sender, RoutedEventArgs e)
        {
            string res = await _client.RollbackLastPhaseAsync();
            ShowToast(res);
            await PollLiveBridgeAsync();
        }

        private void Guide_Click(object sender, RoutedEventArgs e)
        {
            string path = CoreClient.ExtractOfflineGuide();
            if (File.Exists(path)) OpenUrl(path);
        }

        private void OpenCodexFolder_Click(object sender, RoutedEventArgs e)
        {
            string dir = _scan.Codex.CodexHome;
            Directory.CreateDirectory(dir);
            OpenUrl(dir);
        }

        private void OpenRevitAddins_Click(object sender, RoutedEventArgs e)
        {
            int yr = _scan.RevitInstallations.FirstOrDefault()?.Year ?? _cfg.ConfirmedRevitYear ?? 2026;
            string allUsers = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Autodesk", "Revit", "Addins", yr.ToString());
            string dir = File.Exists(Path.Combine(allUsers, "M3MAR.addin"))
                ? allUsers
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Autodesk", "Revit", "Addins", yr.ToString());
            Directory.CreateDirectory(dir);
            OpenUrl(dir);
        }

        private void OpenDataFolder_Click(object sender, RoutedEventArgs e) => OpenUrl(CoreClient.DataDir);
        private void OpenLogs_Click(object sender, RoutedEventArgs e) => OpenUrl(M3Logger.LogsDir);

        private void ExportLogs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string zipPath = M3Logger.ExportSupportBundle(_scan);
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{zipPath}\"") { UseShellExecute = true });
                ShowToast(L.IsArabic
                    ? $"تم تصدير ملف السجلات الكامل بنجاح على سطح المكتب: {Path.GetFileName(zipPath)} — أرسله مباشرة للدعم."
                    : $"Support diagnostic bundle saved to Desktop: {Path.GetFileName(zipPath)} — send this single file for instant diagnosis.");
            }
            catch (Exception ex)
            {
                M3Logger.Error("SUPPORT", "ExportSupportBundle failed", ex);
                ShowToast($"Could not export logs: {ex.Message}", isError: true);
            }
        }

        private void Uninstall_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(Installer.ExePath, "--uninstall")
                {
                    UseShellExecute = true,
                    Verb = "runas"
                });
            }
            catch { }
        }
        private void DismissToast_Click(object sender, RoutedEventArgs e) => ToastBanner.Visibility = Visibility.Collapsed;

        private void Min_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void Max_Click(object sender, RoutedEventArgs e) =>
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        private async void Close_Click(object sender, RoutedEventArgs e)
        {
            _liveTimer.Stop();
            BgGrid.StopRendering();
            HeroLogo.StopRendering();
            SideLogo.StopRendering();

            if (!_forceExit && _cfg.StayInTrayOnClose)
            {
                // Keep ultra-lightweight ~1.5 MB Rust tray & bridge alive while UI exits to 0% GPU!
                CoreClient.EnsureTrayDaemonRunning();
            }
            else
            {
                await CoreClient.StopTrayDaemonAsync();
            }
            Close();
        }

        private static void OpenUrl(string target)
        {
            try
            {
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch { }
        }
    }
}
