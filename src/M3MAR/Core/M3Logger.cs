using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace M3MAR.Core
{
    /// <summary>
    /// Flight-recorder diagnostic logger and 1-click Support Bundle (.zip) exporter for M3MAR.
    /// Writes rotating detailed logs to %LOCALAPPDATA%\M3MAR\logs\m3mar-app.log and can package
    /// every log (app + Rust core + Revit 2020-2026 add-ins + sanitized environment snapshot)
    /// into a single drag-and-drop .zip file so students never have to explain errors manually.
    /// </summary>
    public static class M3Logger
    {
        private static readonly object Sync = new();
        private const long MaxBytes = 4L * 1024L * 1024L;

        public static string LogsDir
        {
            get
            {
                string dir = Path.Combine(CoreClient.DataDir, "logs");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string AppLogPath => Path.Combine(LogsDir, "m3mar-app.log");

        public static void Info(string component, string message) => Write("INFO", component, message, null);
        public static void Warn(string component, string message) => Write("WARN", component, message, null);
        public static void Error(string component, string message, Exception? ex = null) => Write("ERROR", component, message, ex);

        private static void Write(string level, string component, string message, Exception? ex)
        {
            try
            {
                lock (Sync)
                {
                    string path = AppLogPath;
                    if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    {
                        string prev = Path.Combine(LogsDir, "m3mar-app.prev.log");
                        try { if (File.Exists(prev)) File.Delete(prev); } catch { }
                        try { File.Move(path, prev); } catch { }
                    }

                    var sb = new StringBuilder();
                    sb.Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz"));
                    sb.Append(" [").Append(level).Append("] [PID:").Append(Environment.ProcessId)
                      .Append(" Admin:").Append(Elevation.IsAdmin).Append("] [")
                      .Append(component).Append("] ")
                      .Append(message.Replace("\r", " ").Replace("\n", " | "));
                    sb.AppendLine();

                    if (ex != null)
                    {
                        Exception? cur = ex;
                        int depth = 0;
                        while (cur != null && depth < 6)
                        {
                            sb.Append("    EX[").Append(depth).Append("] ")
                              .Append(cur.GetType().FullName).Append(": ").AppendLine(cur.Message);
                            if (!string.IsNullOrWhiteSpace(cur.StackTrace))
                            {
                                foreach (string line in cur.StackTrace.Split('\n'))
                                {
                                    sb.Append("      ").AppendLine(line.TrimEnd());
                                }
                            }
                            cur = cur.InnerException;
                            depth++;
                        }
                    }

                    File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
                }
            }
            catch { }
        }

        /// <summary>
        /// Collects EVERY diagnostic detail on the student's PC (app, Rust core, Revit 2020-2026 logs,
        /// Program Files layout, ProgramData & AppData Revit add-in manifests, .NET registry state,
        /// Task Scheduler startup state, running processes, latest scan JSON, and sanitized Codex config)
        /// into a single ready-to-send M3MAR-Support-YYYYMMDD-HHMMSS.zip on Desktop.
        /// </summary>
        public static string ExportSupportBundle(EnvironmentScan? latestScan = null)
        {
            Info("SUPPORT", "Exporting full M3MAR diagnostic support bundle...");
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string outDir = Directory.Exists(desktop) ? desktop : LogsDir;
            string zipPath = Path.Combine(outDir, $"M3MAR-Support-{stamp}.zip");

            if (File.Exists(zipPath)) File.Delete(zipPath);

            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                // 1. Comprehensive SYSTEM_DIAGNOSTICS.txt
                WriteTextEntry(zip, "SYSTEM_DIAGNOSTICS.txt", BuildSystemDiagnosticsReport());

                // 2. Latest EnvironmentScan JSON (if available)
                if (latestScan != null)
                {
                    try
                    {
                        string scanJson = JsonSerializer.Serialize(latestScan, new JsonSerializerOptions { WriteIndented = true });
                        WriteTextEntry(zip, "environment_scan.json", scanJson);
                    }
                    catch { }
                }

                // 3. All log files from %LOCALAPPDATA%\M3MAR\logs\ (m3mar-app.log, m3mar-core.log, m3mar-revit-*.log)
                if (Directory.Exists(LogsDir))
                {
                    foreach (string logFile in Directory.GetFiles(LogsDir, "*.log"))
                    {
                        AddFileSafe(zip, logFile, "logs/" + Path.GetFileName(logFile));
                    }
                }

                // 4. Settings, telemetry, and live Revit session heartbeats
                foreach (string name in new[] { "settings.json", "bridge_telemetry.json" })
                {
                    string p = Path.Combine(CoreClient.DataDir, name);
                    if (File.Exists(p)) AddFileSafe(zip, p, "state/" + name);
                }

                string sessionsDir = Path.Combine(CoreClient.DataDir, "sessions");
                if (Directory.Exists(sessionsDir))
                {
                    foreach (string sf in Directory.GetFiles(sessionsDir, "*.json"))
                    {
                        AddFileSafe(zip, sf, "state/sessions/" + Path.GetFileName(sf));
                    }
                }
            }

            Info("SUPPORT", $"Exported diagnostic support bundle to: {zipPath}");
            return zipPath;
        }

        private static string BuildSystemDiagnosticsReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("========================================================================");
            sb.AppendLine("  M3MAR (معمار) FULL DIAGNOSTIC FLIGHT RECORDER REPORT");
            sb.AppendLine("========================================================================");
            sb.AppendLine($"Generated       : {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
            sb.AppendLine($"M3MAR Version   : {Installer.Version}");
            sb.AppendLine($"Executable Path : {Installer.ExePath}");
            sb.AppendLine($"Core Path       : {CoreClient.CoreExePath}");
            sb.AppendLine($"Running As Admin: {Elevation.IsAdmin}");
            sb.AppendLine($"OS              : {Environment.OSVersion} (64-bit OS: {Environment.Is64BitOperatingSystem})");
            sb.AppendLine($"CLR Runtime     : {Environment.Version}");
            sb.AppendLine($"CPU Cores       : {Environment.ProcessorCount}");
            sb.AppendLine($"Logs Directory  : {LogsDir}");
            sb.AppendLine();

            // .NET Runtimes
            sb.AppendLine("--- .NET RUNTIMES ---");
            try
            {
                using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full");
                object? rel = k?.GetValue("Release");
                sb.AppendLine($".NET Framework 4.x Release DWORD: {rel ?? "Not Found"} (4.8 requires >= 528040)");
            }
            catch (Exception ex) { sb.AppendLine($".NET 4.x probe error: {ex.Message}"); }

            string net8Dir = @"C:\Program Files\dotnet\shared\Microsoft.WindowsDesktop.App";
            if (Directory.Exists(net8Dir))
            {
                var vers = Directory.GetDirectories(net8Dir).Select(Path.GetFileName).OrderBy(x => x);
                sb.AppendLine($".NET WindowsDesktop.App: {string.Join(", ", vers)}");
            }
            else
            {
                sb.AppendLine(".NET WindowsDesktop.App: Directory not found");
            }
            sb.AppendLine();

            // Program Files\M3MAR layout
            sb.AppendLine($"--- INSTALL DIRECTORY ({Installer.DefaultInstallDir}) ---");
            if (Directory.Exists(Installer.DefaultInstallDir))
            {
                foreach (string f in Directory.GetFiles(Installer.DefaultInstallDir, "*", SearchOption.AllDirectories))
                {
                    var fi = new FileInfo(f);
                    sb.AppendLine($"  {Path.GetRelativePath(Installer.DefaultInstallDir, f)}  ({fi.Length:N0} bytes, {fi.LastWriteTime:yyyy-MM-dd HH:mm})");
                }
            }
            else
            {
                sb.AppendLine("  (Not installed in default Program Files path)");
            }
            sb.AppendLine();

            // Revit 2020-2026 Add-in manifests (ProgramData + AppData)
            sb.AppendLine("--- REVIT 2020-2026 ADD-IN MANIFESTS ---");
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            for (int y = 2020; y <= 2026; y++)
            {
                string pd = Path.Combine(programData, "Autodesk", "Revit", "Addins", y.ToString(), "M3MAR.addin");
                string ad = Path.Combine(appData, "Autodesk", "Revit", "Addins", y.ToString(), "M3MAR.addin");
                if (File.Exists(pd))
                {
                    sb.AppendLine($"[Revit {y} All-Users] {pd}");
                    try { sb.AppendLine(File.ReadAllText(pd).Trim()); } catch { }
                }
                if (File.Exists(ad))
                {
                    sb.AppendLine($"[Revit {y} Per-User ] {ad}");
                    try { sb.AppendLine(File.ReadAllText(ad).Trim()); } catch { }
                }
            }
            sb.AppendLine();

            // Startup Task Scheduler & Run key
            sb.AppendLine("--- WINDOWS STARTUP STATE ---");
            var st = Elevation.RunHidden("schtasks.exe", "/Query /TN \"M3MAR Startup\" /FO LIST", 5000);
            sb.AppendLine($"Task Scheduler (M3MAR Startup) exit={st.ExitCode}:");
            if (!string.IsNullOrWhiteSpace(st.Output)) sb.AppendLine(st.Output);
            try
            {
                using var rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
                sb.AppendLine($"HKCU Run\\M3MAR: {rk?.GetValue("M3MAR") ?? "(none)"}");
            }
            catch { }
            sb.AppendLine();

            // Running relevant processes
            sb.AppendLine("--- RUNNING REVIT / M3MAR / CODEX PROCESSES ---");
            foreach (string procName in new[] { "Revit", "M3MAR", "M3MARCore", "M3MARSetup", "codex", "Codex" })
            {
                foreach (var p in Process.GetProcessesByName(procName))
                {
                    string path = "";
                    try { path = p.MainModule?.FileName ?? ""; } catch { path = "(access/protected)"; }
                    sb.AppendLine($"  {p.ProcessName} (PID {p.Id}) -> {path}");
                }
            }
            sb.AppendLine();

            // Sanitized Codex config.toml (strictly redacts secrets/keys)
            sb.AppendLine("--- SANITIZED CODEX CONFIG.TOML ---");
            string codexHome = Environment.GetEnvironmentVariable("CODEX_HOME")
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
            string cfgPath = Path.Combine(codexHome, "config.toml");
            if (File.Exists(cfgPath))
            {
                sb.AppendLine($"Path: {cfgPath}");
                try
                {
                    var redactRx = new Regex(@"(api_?key|token|secret|password|bearer|authorization)\s*=", RegexOptions.IgnoreCase);
                    foreach (string line in File.ReadAllLines(cfgPath))
                    {
                        sb.AppendLine(redactRx.IsMatch(line) ? "  [REDACTED SENSITIVE LINE]" : "  " + line);
                    }
                }
                catch (Exception ex) { sb.AppendLine($"  Read error: {ex.Message}"); }
            }
            else
            {
                sb.AppendLine($"(Not found at {cfgPath})");
            }

            return sb.ToString();
        }

        private static void WriteTextEntry(ZipArchive zip, string entryName, string content)
        {
            var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
            using var sw = new StreamWriter(entry.Open(), Encoding.UTF8);
            sw.Write(content);
        }

        private static void AddFileSafe(ZipArchive zip, string filePath, string entryName)
        {
            try
            {
                // Open with FileShare.ReadWrite so active log files currently held open by Revit or M3MARCore are captured cleanly!
                using var src = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
                using var dst = entry.Open();
                src.CopyTo(dst);
            }
            catch (Exception ex)
            {
                WriteTextEntry(zip, entryName + ".error.txt", $"Could not read {filePath}: {ex.Message}");
            }
        }
    }
}
