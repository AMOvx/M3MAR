using System;
using System.Diagnostics;
using System.IO;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace M3MAR.RevitAddin
{
    [Transaction(TransactionMode.Manual)]
    public sealed class M3StatusCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            string pipe = M3MarApplication.PipeServer?.FullPipePath ?? "(offline)";
            string docTitle = commandData.Application.ActiveUIDocument?.Document?.Title ?? "(none)";
            TaskDialog.Show(
                "M3MAR Precision Bridge",
                $"Autodesk Revit {M3MarApplication.RevitYear} Bridge: ONLINE\n" +
                $"Named Pipe: {pipe}\n" +
                $"Active Model: {docTitle}\n\n" +
                "OpenAI Codex can connect instantly via M3MAR's 9-tool Code-Mode MCP server.");
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class M3ToggleShieldCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                string cfgPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "M3MAR",
                    "settings.json");
                var cfg = File.Exists(cfgPath)
                    ? M3Json.ParseObject(File.ReadAllText(cfgPath))
                    : new System.Collections.Generic.Dictionary<string, object?>();
                bool next = !M3Json.GetBool(cfg, "read_only_shield", false);
                cfg["read_only_shield"] = next;
                Directory.CreateDirectory(Path.GetDirectoryName(cfgPath)!);
                File.WriteAllText(cfgPath, M3Json.Serialize(cfg));
                TaskDialog.Show("M3MAR Safety Shield", next
                    ? "Read-Only Safety Shield is now ON.\nCodex can inspect & query your model, but write operations are blocked."
                    : "Read-Only Safety Shield is now OFF.\nCodex has full precision authoring authority.");
            }
            catch (Exception ex)
            {
                TaskDialog.Show("M3MAR", "Could not toggle Read-Only Shield: " + ex.Message);
            }
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class M3OpenAppCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            string localDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "M3MAR");
            string[] candidates =
            {
                Path.Combine(localDir, "M3MAR.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "M3MAR", "M3MAR.exe")
            };
            foreach (string exe in candidates)
            {
                if (File.Exists(exe))
                {
                    Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                    return Result.Succeeded;
                }
            }
            TaskDialog.Show("M3MAR", "Open M3MAR.exe from your Start Menu or M3MAR folder.");
            return Result.Succeeded;
        }
    }
}
