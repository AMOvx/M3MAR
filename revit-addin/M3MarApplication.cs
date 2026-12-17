using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;

namespace M3MAR.RevitAddin
{
    public sealed class M3MarApplication : IExternalApplication
    {
        public static volatile bool IsAutomationActive;
        public static M3PipeServer? PipeServer { get; private set; }
        public static int RevitYear { get; private set; }
        private static string _sessionFile = string.Empty;
        private static long _startedUnix;

        public Result OnStartup(UIControlledApplication application)
        {
            try
            {
                RevitYear = int.TryParse(application.ControlledApplication.VersionNumber, out int y) ? y : 2026;
                _startedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                int pid = Process.GetCurrentProcess().Id;

                var handler = new M3ExternalEventHandler(RevitYear);
                var externalEvent = ExternalEvent.Create(handler);

                PipeServer = new M3PipeServer(RevitYear, pid, externalEvent, handler);
                PipeServer.Start();

                string sessionsDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "M3MAR",
                    "sessions");
                Directory.CreateDirectory(sessionsDir);
                _sessionFile = Path.Combine(sessionsDir, $"revit_{pid}.json");
                WriteHeartbeat(pid, string.Empty, string.Empty);

                application.DialogBoxShowing += OnDialogBoxShowing;
                application.ViewActivated += (_, e) =>
                {
                    var doc = e.Document;
                    WriteHeartbeat(pid, doc?.Title ?? string.Empty, doc?.PathName ?? string.Empty);
                };
                application.ControlledApplication.DocumentOpened += (_, e) =>
                {
                    var doc = e.Document;
                    WriteHeartbeat(pid, doc?.Title ?? string.Empty, doc?.PathName ?? string.Empty);
                };

                BuildRibbon(application);
                return Result.Succeeded;
            }
            catch
            {
                return Result.Succeeded;
            }
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            try
            {
                application.DialogBoxShowing -= OnDialogBoxShowing;
                PipeServer?.Dispose();
                if (!string.IsNullOrEmpty(_sessionFile) && File.Exists(_sessionFile))
                {
                    File.Delete(_sessionFile);
                }
            }
            catch { }
            return Result.Succeeded;
        }

        private static void OnDialogBoxShowing(object? sender, DialogBoxShowingEventArgs e)
        {
            if (!IsAutomationActive) return;
            try
            {
                if (e is TaskDialogShowingEventArgs td)
                {
                    td.OverrideResult((int)M3Enum.Parse<TaskDialogResult>("Ok"));
                }
                else if (e is MessageBoxShowingEventArgs)
                {
                    e.OverrideResult(1);
                }
            }
            catch { }
        }

        private static void WriteHeartbeat(int pid, string docTitle, string docPath)
        {
            try
            {
                var payload = new Dictionary<string, object?>
                {
                    ["pid"] = pid,
                    ["revit_year"] = RevitYear,
                    ["pipe_name"] = PipeServer?.FullPipePath ?? string.Empty,
                    ["active_document"] = docTitle,
                    ["document_path"] = docPath,
                    ["display_units"] = "Metric / Auto",
                    ["connected"] = true,
                    ["started_unix"] = _startedUnix,
                    ["last_heartbeat_unix"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                };
                File.WriteAllText(_sessionFile, M3Json.Serialize(payload));
            }
            catch { }
        }

        private static void BuildRibbon(UIControlledApplication app)
        {
            try
            {
                const string tabName = "M3MAR";
                try { app.CreateRibbonTab(tabName); } catch { }
                RibbonPanel panel = app.CreateRibbonPanel(tabName, "Codex Precision Bridge");
                string asmPath = Assembly.GetExecutingAssembly().Location;

                var statusBtn = new PushButtonData("M3MAR_Status", "Bridge\nStatus", asmPath, typeof(M3StatusCommand).FullName!)
                {
                    ToolTip = "Inspect M3MAR Named Pipe status, Revit API year, and active session."
                };
                var shieldBtn = new PushButtonData("M3MAR_Shield", "Read-Only\nShield", asmPath, typeof(M3ToggleShieldCommand).FullName!)
                {
                    ToolTip = "Toggle M3MAR Read-Only Safety Shield for Codex."
                };
                var openBtn = new PushButtonData("M3MAR_OpenApp", "Open\nM3MAR", asmPath, typeof(M3OpenAppCommand).FullName!)
                {
                    ToolTip = "Launch M3MAR Desktop Command Center."
                };

                panel.AddItem(statusBtn);
                panel.AddItem(shieldBtn);
                panel.AddItem(openBtn);
            }
            catch { }
        }
    }
}
