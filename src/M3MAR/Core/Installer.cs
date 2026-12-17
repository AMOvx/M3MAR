using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace M3MAR.Core
{
    public static class Elevation
    {
        public static bool IsAdmin
        {
            get
            {
                try
                {
                    using var id = WindowsIdentity.GetCurrent();
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                }
                catch { return false; }
            }
        }

        public static (int ExitCode, string Output) RunHidden(string file, string args, int timeoutMs = 15000)
        {
            try
            {
                var psi = new ProcessStartInfo(file, args)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using var p = Process.Start(psi);
                if (p == null) return (-1, "Failed to start process");
                string outStr = p.StandardOutput.ReadToEnd();
                string errStr = p.StandardError.ReadToEnd();
                p.WaitForExit(timeoutMs);
                return (p.ExitCode, (outStr + "\n" + errStr).Trim());
            }
            catch (Exception ex)
            {
                return (-1, ex.Message);
            }
        }
    }

    /// <summary>
    /// All-in-one Administrator installer & uninstaller for M3MARSetup.exe:
    /// installs M3MAR.exe, M3MARCore.exe, Revit 2020-2026 add-ins (ProgramData + AppData),
    /// offline bilingual guide, icons, shortcuts, and Windows Apps & Features registration.
    /// </summary>
    public static class Installer
    {
        public const string Version = "1.0.0";
        private const string ArpKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\M3MAR";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValue = "M3MAR";
        private const string StartupTaskName = "M3MAR Startup";

        public static string ExePath => Environment.ProcessPath
            ?? Process.GetCurrentProcess().MainModule?.FileName
            ?? Path.Combine(AppContext.BaseDirectory, "M3MAR.exe");

        public static string DefaultInstallDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "M3MAR");

        public static string StartMenuLink =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "M3MAR.lnk");

        public static string DesktopLink =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "M3MAR.lnk");

        public static bool IsSetupMode(string[] args) =>
            args.Contains("--setup", StringComparer.OrdinalIgnoreCase)
            || Path.GetFileNameWithoutExtension(ExePath).Contains("setup", StringComparison.OrdinalIgnoreCase);

        public static string? FindInstalledCoreExe()
        {
            string[] candidates =
            {
                Path.Combine(Path.GetDirectoryName(ExePath) ?? "", "M3MARCore.exe"),
                Path.Combine(DefaultInstallDir, "M3MARCore.exe"),
                Path.Combine(CoreClient.DataDir, "M3MARCore.exe")
            };
            return candidates.FirstOrDefault(c => !string.IsNullOrEmpty(c) && File.Exists(c));
        }

        public static void StopRunningInstances()
        {
            foreach (var name in new[] { "M3MARCore" })
            {
                foreach (var p in Process.GetProcessesByName(name))
                    try { p.Kill(); p.WaitForExit(2500); } catch { }
            }
            foreach (var p in Process.GetProcessesByName("M3MAR").Where(p => p.Id != Environment.ProcessId))
                try { p.Kill(); p.WaitForExit(2500); } catch { }
        }

        public static void CopyAppAndAssets(string dir)
        {
            Directory.CreateDirectory(dir);
            Directory.CreateDirectory(Path.Combine(dir, "guide"));
            Directory.CreateDirectory(Path.Combine(dir, "addins", "net48"));
            Directory.CreateDirectory(Path.Combine(dir, "addins", "net8"));
            Directory.CreateDirectory(CoreClient.DataDir);

            StopRunningInstances();

            // 1. Copy self as C:\Program Files\M3MAR\M3MAR.exe
            string uiTarget = Path.Combine(dir, "M3MAR.exe");
            if (!string.Equals(Path.GetFullPath(ExePath), Path.GetFullPath(uiTarget), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(ExePath, uiTarget, overwrite: true);
            }

            var asm = Assembly.GetExecutingAssembly();

            // 2. Extract embedded native Rust M3MARCore.exe directly into Program Files\M3MAR\
            string coreTarget = Path.Combine(dir, "M3MARCore.exe");
            ExtractResource(asm, "M3MARCore.exe", coreTarget);
            if (!File.Exists(coreTarget))
            {
                string? fallback = FindInstalledCoreExe();
                if (fallback != null && !string.Equals(Path.GetFullPath(fallback), Path.GetFullPath(coreTarget), StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(fallback, coreTarget, overwrite: true);
                }
            }

            // 3. Extract offline bilingual guide & icons
            ExtractResource(asm, "guide/index.html", Path.Combine(dir, "guide", "index.html"));
            ExtractResource(asm, "m3mar.ico", Path.Combine(dir, "m3mar.ico"));
            ExtractResource(asm, "m3mar-active.ico", Path.Combine(dir, "m3mar-active.ico"));

            // 4. Extract Revit 2020-2024 (net48) and Revit 2025-2026 (net8) add-in libraries into Program Files\M3MAR\addins\
            ExtractZipResource(asm, "addin/m3mar-addin-net48.zip", Path.Combine(dir, "addins", "net48"));
            ExtractZipResource(asm, "addin/m3mar-addin-net8.zip", Path.Combine(dir, "addins", "net8"));
        }

        /// <summary>
        /// Deploys M3MAR.addin manifests at Administrator All-Users level (%ProgramData%\Autodesk\Revit\Addins\<Year>)
        /// AND cleans stale per-user copies so every Revit 2020-2026 user on the machine loads directly from C:\Program Files\M3MAR\addins\.
        /// </summary>
        public static string DeployRevitAddinsSystemWide(string installDir, int[] targetYears)
        {
            bool preStaged = false;
            if (targetYears.Length == 0)
            {
                // Pre-stage modern Revit 2024-2026 manifests cleanly even if Revit isn't installed yet
                targetYears = new[] { 2024, 2025, 2026 };
                preStaged = true;
            }

            var deployed = new System.Collections.Generic.List<int>();
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            foreach (int year in targetYears.Distinct().OrderByDescending(y => y))
            {
                if (year < 2020 || year > 2026) continue;
                bool isNet8 = year >= 2025;
                string dllPath = Path.Combine(installDir, "addins", isNet8 ? "net8" : "net48", "M3MAR.RevitAddin.dll");
                if (!File.Exists(dllPath)) continue;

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
                // All-Users ProgramData manifest (Administrator-level)
                string allUsersDir = Path.Combine(programData, "Autodesk", "Revit", "Addins", year.ToString());
                Directory.CreateDirectory(allUsersDir);
                File.WriteAllText(Path.Combine(allUsersDir, "M3MAR.addin"), manifestXml, Encoding.UTF8);

                // Remove duplicate per-user manifest if present so Revit never complains about duplicate AddInId
                string perUserManifest = Path.Combine(appData, "Autodesk", "Revit", "Addins", year.ToString(), "M3MAR.addin");
                if (File.Exists(perUserManifest))
                {
                    try { File.Delete(perUserManifest); } catch { }
                }
                deployed.Add(year);
            }

            return deployed.Count > 0
                ? $"{(preStaged ? "Pre-staged " : "")}Revit {string.Join(", ", deployed)} (All-Users ProgramData)"
                : "Ready in Program Files\\M3MAR\\addins";
        }

        /// <summary>
        /// Pre-registers [mcp_servers.m3mar] pointing to C:\Program Files\M3MAR\M3MARCore.exe inside ~/.codex/config.toml.
        /// </summary>
        public static string RegisterCodexMcp(string installDir)
        {
            string coreExe = Path.Combine(installDir, "M3MARCore.exe");
            string? codexHome = Environment.GetEnvironmentVariable("CODEX_HOME");
            if (string.IsNullOrWhiteSpace(codexHome))
            {
                codexHome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
            }
            Directory.CreateDirectory(codexHome);
            string cfgPath = Path.Combine(codexHome, "config.toml");

            string existing = File.Exists(cfgPath) ? File.ReadAllText(cfgPath, Encoding.UTF8) : string.Empty;
            if (File.Exists(cfgPath))
            {
                try { File.WriteAllText(Path.Combine(codexHome, "config.toml.m3mar.bak"), existing, Encoding.UTF8); } catch { }
            }

            // Strip any prior [mcp_servers.m3mar] section cleanly
            var lines = existing.Replace("\r\n", "\n").Split('\n').ToList();
            var cleaned = new System.Collections.Generic.List<string>();
            bool skipping = false;
            foreach (string line in lines)
            {
                string t = line.Trim();
                if (t.StartsWith("[") && t.EndsWith("]"))
                {
                    skipping = t.Equals("[mcp_servers.m3mar]", StringComparison.OrdinalIgnoreCase);
                }
                if (!skipping) cleaned.Add(line);
            }
            string body = string.Join("\n", cleaned).TrimEnd();

            if (!body.Contains("multi_agent = true", StringComparison.Ordinal))
            {
                if (body.Contains("[features]", StringComparison.Ordinal))
                {
                    body = body.Replace("[features]", "[features]\nmulti_agent = true");
                }
                else
                {
                    body += (string.IsNullOrEmpty(body) ? "" : "\n\n") + "[features]\nmulti_agent = true";
                }
            }

            string exeEsc = coreExe.Replace("\\", "\\\\");
            body += $"\n\n[mcp_servers.m3mar]\ncommand = \"{exeEsc}\"\nargs = [\"--mcp\"]\nstartup_timeout_sec = 30\ntool_timeout_sec = 300\n";
            File.WriteAllText(cfgPath, body.TrimStart() + "\n", Encoding.UTF8);

            // Also install the global 5-Mind Cognitive Studio m3mar-architect skill into ~/.codex/skills & ~/.agents/skills
            if (File.Exists(coreExe))
            {
                Elevation.RunHidden(coreExe, "--install-global-skill", 12000);
            }
            return cfgPath + " + m3mar-architect skill";
        }

        public static void SetAutoStart(bool enabled, string? installDir = null)
        {
            try
            {
                if (enabled)
                {
                    string dir = installDir ?? DefaultInstallDir;
                    string uiExe = Path.Combine(dir, "M3MAR.exe");
                    string tr = $"\\\"{uiExe}\\\" --startup";
                    var res = Elevation.RunHidden(
                        "schtasks.exe",
                        $"/Create /TN \"{StartupTaskName}\" /TR \"{tr}\" /SC ONLOGON /RL HIGHEST /F",
                        10000);
                    M3Logger.Info("STARTUP", $"SetAutoStart(true) TaskScheduler exit={res.ExitCode} out={res.Output}");
                    if (res.ExitCode == 0)
                    {
                        // Remove legacy HKCU Run entry so Windows never blocks elevated EXE at logon
                        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
                        k.DeleteValue(RunValue, false);
                        return;
                    }
                    using var fallback = Registry.CurrentUser.CreateSubKey(RunKey);
                    fallback.SetValue(RunValue, $"\"{uiExe}\" --startup");
                }
                else
                {
                    var res = Elevation.RunHidden("schtasks.exe", $"/Delete /TN \"{StartupTaskName}\" /F", 8000);
                    M3Logger.Info("STARTUP", $"SetAutoStart(false) TaskScheduler delete exit={res.ExitCode}");
                    using var k = Registry.CurrentUser.CreateSubKey(RunKey);
                    k.DeleteValue(RunValue, false);
                }
            }
            catch (Exception ex)
            {
                M3Logger.Error("STARTUP", $"SetAutoStart({enabled}) error", ex);
            }
        }

        public static void CreateShortcut(string link, string target, string args = "")
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) return;
            dynamic sh = Activator.CreateInstance(t)!;
            dynamic s = sh.CreateShortcut(link);
            s.TargetPath = target;
            s.Arguments = args;
            s.WorkingDirectory = Path.GetDirectoryName(target);
            s.IconLocation = target + ",0";
            s.Description = "M3MAR (معمار) — Precision Local Bridge for OpenAI Codex, Amirify & Autodesk Revit";
            s.Save();
        }

        public static void RegisterAppsAndFeatures(string dir)
        {
            string exe = Path.Combine(dir, "M3MAR.exe");
            string core = Path.Combine(dir, "M3MARCore.exe");
            long bytes = (File.Exists(exe) ? new FileInfo(exe).Length : 0)
                       + (File.Exists(core) ? new FileInfo(core).Length : 0);

            using var k = Registry.LocalMachine.CreateSubKey(ArpKey);
            k.SetValue("DisplayName", "M3MAR (معمار)");
            k.SetValue("DisplayVersion", Version);
            k.SetValue("Publisher", "AMO");
            k.SetValue("DisplayIcon", exe + ",0");
            k.SetValue("InstallLocation", dir);
            k.SetValue("UninstallString", $"\"{exe}\" --uninstall");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("EstimatedSize", (int)(bytes / 1024), RegistryValueKind.DWord);
        }

        public static void LaunchElevatedDirect(string path)
        {
            M3Logger.Info("SETUP", $"Launching elevated executable directly: {path}");
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }

        public static void LaunchAsUser(string path)
        {
            if (Elevation.IsAdmin)
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = false });
            }
            else
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
        }

        public static void StartTrayBridge(string dir)
        {
            string core = Path.Combine(dir, "M3MARCore.exe");
            if (!File.Exists(core)) return;
            try
            {
                Process.Start(new ProcessStartInfo(core, "--daemon --tray")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = dir
                });
            }
            catch { }
        }

        public static async Task UninstallAsync(bool keepUserSettings)
        {
            await Task.Run(() =>
            {
                string dir = Path.GetDirectoryName(ExePath) ?? DefaultInstallDir;

                // 1. Disable startup & stop background Rust tray daemon
                SetAutoStart(false);
                StopRunningInstances();

                // 2. Remove Revit 2020-2026 manifests from BOTH ProgramData & AppData
                string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                for (int y = 2020; y <= 2026; y++)
                {
                    foreach (string root in new[] { programData, appData })
                    {
                        string m = Path.Combine(root, "Autodesk", "Revit", "Addins", y.ToString(), "M3MAR.addin");
                        try { if (File.Exists(m)) File.Delete(m); } catch { }
                        string sub = Path.Combine(root, "Autodesk", "Revit", "Addins", y.ToString(), "M3MAR");
                        try { if (Directory.Exists(sub)) Directory.Delete(sub, true); } catch { }
                    }
                }

                // 3. Remove shortcuts and Windows Apps & Features entry
                foreach (string link in new[] { StartMenuLink, DesktopLink })
                    try { if (File.Exists(link)) File.Delete(link); } catch { }
                try { Registry.LocalMachine.DeleteSubKeyTree(ArpKey, false); } catch { }

                // 4. Optional local data cleanup
                if (!keepUserSettings)
                    try { if (Directory.Exists(CoreClient.DataDir)) Directory.Delete(CoreClient.DataDir, true); } catch { }

                // 5. Schedule post-exit cleanup of C:\Program Files\M3MAR\
                if (dir.EndsWith("M3MAR", StringComparison.OrdinalIgnoreCase))
                {
                    Process.Start(new ProcessStartInfo("cmd.exe",
                        $"/c for /l %i in (1,1,45) do (timeout /t 1 /nobreak >nul & rmdir /s /q \"{dir}\" 2>nul & if not exist \"{dir}\" exit)")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }
            });
        }

        private static void ExtractResource(Assembly asm, string resName, string destPath)
        {
            using Stream? s = asm.GetManifestResourceStream(resName);
            if (s == null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
            using var fs = File.Create(destPath);
            s.CopyTo(fs);
        }

        private static void ExtractZipResource(Assembly asm, string resName, string destDir)
        {
            using Stream? s = asm.GetManifestResourceStream(resName);
            if (s == null) return;
            Directory.CreateDirectory(destDir);
            using var archive = new ZipArchive(s, ZipArchiveMode.Read);
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue;
                string dest = Path.Combine(destDir, entry.FullName);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                entry.ExtractToFile(dest, overwrite: true);
            }
        }
    }
}
