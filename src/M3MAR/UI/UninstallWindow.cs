using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;
using M3MAR.Core;

namespace M3MAR.UI
{
    /// <summary>
    /// Branded obsidian Administrator Uninstaller launched from Windows Apps &amp; features
    /// ("C:\Program Files\M3MAR\M3MAR.exe --uninstall") or Settings -> Uninstall M3MAR.
    /// </summary>
    public sealed class UninstallWindow : Window
    {
        public UninstallWindow()
        {
            Title = "Uninstall M3MAR";
            Width = 560;
            Height = 435;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = (Brush)FindResource("Bg");
            Foreground = (Brush)FindResource("Text");

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 40,
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(0)
            });

            var root = new Grid();
            root.Children.Add(new M3MARBlueprintField { Lines = 10, Opacity = 0.65 });

            var sp = new StackPanel { Margin = new Thickness(40, 34, 40, 30) };
            sp.Children.Add(new M3MARLogoMark { Width = 80, Height = 80, ActiveGold = true, HorizontalAlignment = HorizontalAlignment.Left });
            sp.Children.Add(new TextBlock
            {
                Text = "Uninstall M3MAR (معمار)?",
                Style = (Style)FindResource("H1"),
                FontSize = 26,
                Margin = new Thickness(0, 18, 0, 6)
            });

            var status = new TextBlock
            {
                Style = (Style)FindResource("MutedT"),
                Text = "Removes M3MAR from Program Files, cleans Autodesk Revit 2020–2026 add-in manifests, stops the tray bridge, and deletes shortcuts. Your Codex projects & Amirify graphs are never deleted."
            };
            sp.Children.Add(status);

            var keepData = new CheckBox
            {
                Style = (Style)FindResource("Switch"),
                IsChecked = true,
                Margin = new Thickness(0, 22, 0, 0),
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = "Keep my settings & bridge telemetry", FontWeight = FontWeights.SemiBold },
                        new TextBlock { Style = (Style)FindResource("MutedT"), Text = @"Preserves %LOCALAPPDATA%\M3MAR\ for future reinstalls." }
                    }
                }
            };
            sp.Children.Add(keepData);

            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 30, 0, 0)
            };
            var cancel = new Button { Content = "Keep it", Style = (Style)FindResource("Ghost"), Margin = new Thickness(0, 0, 12, 0) };
            var go = new Button { Content = "Uninstall", Style = (Style)FindResource("Danger") };

            cancel.Click += (_, _) => Close();
            go.Click += async (_, _) =>
            {
                go.IsEnabled = cancel.IsEnabled = keepData.IsEnabled = false;
                status.Text = "Removing Revit 2020–2026 add-in manifests, tray bridge, shortcuts & Program Files…";
                try
                {
                    M3Logger.Info("UNINSTALL", $"Uninstall started (keepUserSettings={keepData.IsChecked == true})");
                    await Installer.UninstallAsync(keepData.IsChecked == true);
                    status.Text = "M3MAR has been cleanly removed. Your Codex projects and Amirify knowledge graphs were preserved.";
                }
                catch (Exception ex)
                {
                    M3Logger.Error("UNINSTALL", "Uninstall encountered an issue", ex);
                    status.Text = "Uninstall encountered an issue: " + ex.Message;
                }
                cancel.Content = "Close";
                cancel.IsEnabled = true;
            };

            row.Children.Add(cancel);
            row.Children.Add(go);
            sp.Children.Add(row);

            root.Children.Add(sp);
            Content = new Border
            {
                BorderBrush = (Brush)FindResource("Line"),
                BorderThickness = new Thickness(1),
                Child = root
            };
        }
    }
}
