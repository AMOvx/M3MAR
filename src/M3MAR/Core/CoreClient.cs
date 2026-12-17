using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace M3MAR.Core
{
    /// <summary>
    /// Bridges the C# WPF Command Center to the embedded native Rust M3MARCore.exe,
    /// extracts & deploys multi-version C# Revit 2020-2026 add-ins, and speaks over
    /// \\.\pipe\M3MAR.Control to the running zero-GPU tray daemon.
    /// </summary>
    public sealed class CoreClient
    {
        public const string Version = "1.0.0";
        private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

        public static string DataDir
        {
            get
            {
                string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "M3MAR");
                Directory.CreateDirectory(p);
                return p;
            }
        }

        public static string CoreExePath
        {
            get
            {
                string? installed = Installer.FindInstalledCoreExe();
                if (!string.IsNullOrEmpty(installed)) return installed;
                return Path.Combine(DataDir, "M3MARCore.exe");
            }
        }
        public static string SettingsPath => Path.Combine(DataDir, "settings.json");

        /// <summary>
        /// Ensures native Rust M3MARCore.exe and tray icons are available — using C:\Program Files\M3MAR\
        /// when installed via M3MARSetup.exe, or staging cleanly into %LOCALAPPDATA%\M3MAR\ in portable/setup mode.
        /// </summary>
        public static void EnsureCoreExtracted()
        {
            string dir = DataDir;

            // If M3MARCore.exe already lives alongside M3MAR.exe (e.g. C:\Program Files\M3MAR\), use it directly!
            string? exeDir = Path.GetDirectoryName(Installer.ExePath);
            if (!string.IsNullOrEmpty(exeDir) && File.Exists(Path.Combine(exeDir, "M3MARCore.exe")))
            {
                return;
            }

            // Portable fallback: keep a copy of M3MAR.exe (never M3MARSetup.exe!) so the tray can reopen the UI
            string selfExe = Environment.ProcessPath ?? string.Empty;
            bool isSetup = Path.GetFileNameWithoutExtension(selfExe).Contains("setup", StringComparison.OrdinalIgnoreCase);
            if (!isSetup && !string.IsNullOrEmpty(selfExe) && File.Exists(selfExe))
            {
                string destGui = Path.Combine(dir, "M3MAR.exe");
                if (!selfExe.Equals(destGui, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        if (!File.Exists(destGui) || new FileInfo(destGui).Length != new FileInfo(selfExe).Length)
                        {
                            File.Copy(selfExe, destGui, overwrite: true);
                        }
                    }
                    catch { }
                }
            }

            string localCore = Path.Combine(dir, "M3MARCore.exe");
            ExtractEmbeddedIfNeeded("M3MARCore.exe", localCore);
            ExtractEmbeddedIfNeeded("m3mar.ico", Path.Combine(dir, "m3mar.ico"));
            ExtractEmbeddedIfNeeded("m3mar-active.ico", Path.Combine(dir, "m3mar-active.ico"));

            // Dev fallback: if running un-published from bin/, check sibling M3MARCore.exe
            if (!File.Exists(localCore))
            {
                string[] fallbacks =
                {
                    Path.Combine(AppContext.BaseDirectory, "M3MARCore.exe"),
                    Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\..\..\..\target\release\M3MARCore.exe"))
                };
                foreach (string f in fallbacks)
                {
                    if (File.Exists(f))
                    {
                        try { File.Copy(f, localCore, true); } catch { }
                        break;
                    }
                }
            }
        }

        private static void ExtractEmbeddedIfNeeded(string resourceName, string destPath)
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using Stream? s = asm.GetManifestResourceStream(resourceName);
                if (s == null) return;

                if (File.Exists(destPath) && new FileInfo(destPath).Length == s.Length)
                {
                    return;
                }

                string tmp = destPath + ".tmp";
                using (var fs = File.Create(tmp))
                {
                    s.CopyTo(fs);
                }
                try
                {
                    File.Move(tmp, destPath, overwrite: true);
                }
                catch
                {
                    // Running M3MARCore.exe may lock the file — keep existing binary safely
                    try { File.Delete(tmp); } catch { }
                }
            }
            catch { }
        }

        public static string ExtractOfflineGuide()
        {
            string installedGuide = Path.Combine(Path.GetDirectoryName(Installer.ExePath) ?? "", "guide", "index.html");
            if (File.Exists(installedGuide)) return installedGuide;

            string guidePath = Path.Combine(DataDir, "guide.html");
            ExtractEmbeddedIfNeeded("guide/index.html", guidePath);
            return guidePath;
        }

        public static void EnsureTrayDaemonRunning()
        {
            EnsureCoreExtracted();
            string core = CoreExePath;
            if (!File.Exists(core)) return;
            try
            {
                Process.Start(new ProcessStartInfo(core, "--daemon --tray")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(core) ?? DataDir
                });
            }
            catch { }
        }

        public static async Task StopTrayDaemonAsync()
        {
            await SendPipeCommandAsync("{\"cmd\":\"shutdown\"}");
        }

        public async Task<EnvironmentScan> ScanAsync()
        {
            EnsureCoreExtracted();
            string raw = await RunCoreCliAsync("--scan");
            if (!string.IsNullOrWhiteSpace(raw))
            {
                try
                {
                    var parsed = JsonSerializer.Deserialize<EnvironmentScan>(raw, JsonOpts);
                    if (parsed != null) return parsed;
                }
                catch { }
            }
            return new EnvironmentScan();
        }

        public async Task<BlendResult> BlendProjectAsync(string projectPath, int? revitYear, bool installGlobal = true)
        {
            EnsureCoreExtracted();
            var args = new StringBuilder();
            args.Append("--blend --project \"").Append(projectPath.Replace("\"", "\\\"")).Append('"');
            if (revitYear.HasValue) args.Append(" --revit-year ").Append(revitYear.Value);
            if (!installGlobal) args.Append(" --no-global");

            string raw = await RunCoreCliAsync(args.ToString());
            if (!string.IsNullOrWhiteSpace(raw))
            {
                try
                {
                    var parsed = JsonSerializer.Deserialize<BlendResult>(raw, JsonOpts);
                    if (parsed != null) return parsed;
                }
                catch { }
            }
            return new BlendResult { Success = false, Message = "Blend command returned empty output." };
        }

        public async Task SetAutoStartAsync(bool enabled)
        {
            EnsureCoreExtracted();
            await RunCoreCliAsync($"--set-autostart {(enabled ? "on" : "off")}");
        }

        public void SaveSettings(M3MarSettings cfg)
        {
            string json = JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true });
            string tmp = SettingsPath + ".tmp";
            File.WriteAllText(tmp, json, Encoding.UTF8);
            File.Move(tmp, SettingsPath, overwrite: true);
        }

        public async Task<(bool Connected, DaemonStatus? Status)> GetDaemonStatusAsync()
        {
            string? pipeResp = await SendPipeCommandAsync("{\"cmd\":\"status\"}");
            if (!string.IsNullOrWhiteSpace(pipeResp))
            {
                try
                {
                    using var doc = JsonDocument.Parse(pipeResp);
                    if (doc.RootElement.TryGetProperty("data", out var dataEl))
                    {
                        var st = JsonSerializer.Deserialize<DaemonStatus>(dataEl.GetRawText(), JsonOpts);
                        return (true, st);
                    }
                }
                catch { }
            }

            // Offline fallback via CLI so Live Bridge still shows telemetry & live Revit sessions
            string raw = await RunCoreCliAsync("--status");
            if (!string.IsNullOrWhiteSpace(raw))
            {
                try
                {
                    using var doc = JsonDocument.Parse(raw);
                    if (doc.RootElement.TryGetProperty("data", out var dataEl))
                    {
                        var st = JsonSerializer.Deserialize<DaemonStatus>(dataEl.GetRawText(), JsonOpts);
                        return (st?.DaemonRunning ?? false, st);
                    }
                }
                catch { }
            }
            return (false, null);
        }

        public async Task<string> RollbackLastPhaseAsync()
        {
            string? resp = await SendPipeCommandAsync("{\"cmd\":\"rollback_last\"}");
            if (string.IsNullOrWhiteSpace(resp))
            {
                return "Could not reach M3MAR background bridge. Ensure Revit is running and M3MAR bridge is active.";
            }
            return resp;
        }

        public async Task SetReadOnlyShieldAsync(bool enabled)
        {
            await SendPipeCommandAsync($"{{\"cmd\":\"set_read_only\",\"enabled\":{(enabled ? "true" : "false")}}}");
        }

        /// <summary>
        /// Deploys the exact framework-matched C# Revit Add-in (net48 for Revit 2020-2024;
        /// net8.0-windows for Revit 2025-2026) into %APPDATA%\Autodesk\Revit\Addins\<Year>\ (no admin needed!).
        /// </summary>
        public (bool Ok, string Message) DeployRevitAddin(int revitYear)
        {
            try
            {
                bool isNet8 = revitYear >= 2025;
                string programDataManifest = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Autodesk", "Revit", "Addins", revitYear.ToString(), "M3MAR.addin");
                string installDir = Path.GetDirectoryName(Installer.ExePath) ?? Installer.DefaultInstallDir;
                bool hasInstalledAddins = Directory.Exists(Path.Combine(installDir, "addins"));

                // If installed in Program Files or All-Users ProgramData manifest exists, deploy at Administrator level
                // so Revit never encounters a duplicate AddInId across ProgramData + AppData!
                if (hasInstalledAddins || File.Exists(programDataManifest))
                {
                    if (Elevation.IsAdmin)
                    {
                        string detail = Installer.DeployRevitAddinsSystemWide(installDir, new[] { revitYear });
                        M3Logger.Info("DEPLOY", $"Deployed system-wide Revit {revitYear} add-in: {detail}");
                        return (true, $"Deployed M3MAR ({(isNet8 ? ".NET 8.0" : ".NET 4.8")}) Add-in to {detail}. Restart Revit {revitYear} if already open.");
                    }
                    try
                    {
                        using var p = Process.Start(new ProcessStartInfo(Installer.ExePath, $"--deploy-addin {revitYear}")
                        {
                            UseShellExecute = true,
                            Verb = "runas"
                        });
                        p?.WaitForExit(15000);
                        if (p != null && p.ExitCode == 0)
                        {
                            M3Logger.Info("DEPLOY", $"Elevated helper deployed Revit {revitYear} add-in.");
                            return (true, $"Deployed M3MAR ({(isNet8 ? ".NET 8.0" : ".NET 4.8")}) Add-in to Revit {revitYear} (All-Users ProgramData). Restart Revit {revitYear} if already open.");
                        }
                        M3Logger.Warn("DEPLOY", $"Elevated helper cancelled or returned exit {p?.ExitCode}");
                        return (false, "Administrator approval was cancelled.");
                    }
                    catch (Exception ex)
                    {
                        M3Logger.Error("DEPLOY", $"Elevation failed for Revit {revitYear}", ex);
                        return (false, $"Elevation cancelled or unavailable: {ex.Message}");
                    }
                }

                string resName = isNet8 ? "addin/m3mar-addin-net8.zip" : "addin/m3mar-addin-net48.zip";
                string addinsRoot = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Autodesk", "Revit", "Addins", revitYear.ToString());
                string payloadDir = Path.Combine(addinsRoot, "M3MAR");
                Directory.CreateDirectory(payloadDir);

                var asm = Assembly.GetExecutingAssembly();
                using Stream? zipStream = asm.GetManifestResourceStream(resName);

                if (zipStream != null)
                {
                    using var archive = new ZipArchive(zipStream, ZipArchiveMode.Read);
                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        string dest = Path.Combine(payloadDir, entry.FullName);
                        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                        entry.ExtractToFile(dest, overwrite: true);
                    }
                }
                else
                {
                    // Dev build fallback: copy from revit-addin/bin/Release/<tfm>
                    string tfm = isNet8 ? "net8.0-windows" : "net48";
                    string devSrc = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, $@"..\..\..\..\..\revit-addin\bin\Release\{tfm}"));
                    if (!Directory.Exists(devSrc))
                    {
                        return (false, $"Add-in payload for {tfm} not found. Run build.ps1 to bundle add-in binaries.");
                    }
                    foreach (string file in Directory.GetFiles(devSrc, "*", SearchOption.AllDirectories))
                    {
                        string rel = Path.GetRelativePath(devSrc, file);
                        string dest = Path.Combine(payloadDir, rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                        File.Copy(file, dest, overwrite: true);
                    }
                }

                string dllPath = Path.Combine(payloadDir, "M3MAR.RevitAddin.dll");
                string manifestPath = Path.Combine(addinsRoot, "M3MAR.addin");
                string manifestXml = $@"<?xml version=""1.0"" encoding=""utf-8"" standalone=""no""?>
<RevitAddIns>
  <AddIn Type=""Application"">
    <Name>M3MAR Precision Bridge</Name>
    <Assembly>{dllPath}</Assembly>
    <AddInId>A3F84C19-7E20-4B11-9D3A-334D3A520001</AddInId>
    <FullClassName>M3MAR.RevitAddin.M3MarApplication</FullClassName>
    <VendorId>AMO</VendorId>
    <VendorDescription>M3MAR (معمار) - Precision Codex to Autodesk Revit Bridge</VendorDescription>
  </AddIn>
</RevitAddIns>
";
                File.WriteAllText(manifestPath, manifestXml, Encoding.UTF8);
                return (true, $"Deployed M3MAR ({(isNet8 ? ".NET 8.0" : ".NET 4.8")}) Add-in to Revit {revitYear} ({manifestPath}). Restart Revit {revitYear} if already open.");
            }
            catch (Exception ex)
            {
                M3Logger.Error("DEPLOY", $"Failed deploying add-in for Revit {revitYear}", ex);
                return (false, $"Failed deploying add-in for Revit {revitYear}: {ex.Message}");
            }
        }

        private static async Task<string?> SendPipeCommandAsync(string jsonLine)
        {
            try
            {
                using var pipe = new NamedPipeClientStream(".", "M3MAR.Control", PipeDirection.InOut, PipeOptions.Asynchronous);
                await pipe.ConnectAsync(450);
                using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, leaveOpen: true) { AutoFlush = true };
                using var reader = new StreamReader(pipe, Encoding.UTF8, false, 16384, leaveOpen: true);
                await writer.WriteLineAsync(jsonLine);
                return await reader.ReadLineAsync();
            }
            catch
            {
                return null;
            }
        }

        private static async Task<string> RunCoreCliAsync(string arguments)
        {
            if (!File.Exists(CoreExePath)) return string.Empty;
            try
            {
                var psi = new ProcessStartInfo(CoreExePath, arguments)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    CreateNoWindow = true,
                    WorkingDirectory = DataDir
                };
                using var proc = Process.Start(psi);
                if (proc == null) return string.Empty;
                string stdout = await proc.StandardOutput.ReadToEndAsync();
                string stderr = await proc.StandardError.ReadToEndAsync();
                await proc.WaitForExitAsync();
                if (proc.ExitCode != 0 || !string.IsNullOrWhiteSpace(stderr))
                {
                    M3Logger.Warn("CORE_CLI", $"M3MARCore.exe {arguments} exited={proc.ExitCode} stderr={stderr.Trim()}");
                }
                return stdout.Trim();
            }
            catch (Exception ex)
            {
                M3Logger.Error("CORE_CLI", $"Failed running M3MARCore.exe {arguments}", ex);
                return string.Empty;
            }
        }
    }
}
