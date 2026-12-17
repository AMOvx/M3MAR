using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace M3MAR.RevitAddin
{
    /// <summary>
    /// Flight-recorder logger for M3MAR.RevitAddin (works identically on Revit 2020-2024 net48
    /// and Revit 2025-2026 net8.0-windows with zero external dependencies).
    /// Writes rotating diagnostic logs to %LOCALAPPDATA%\M3MAR\logs\m3mar-revit-&lt;Year&gt;.log.
    /// </summary>
    internal static class M3RevitLogger
    {
        private static readonly object Sync = new();
        private static volatile int _revitYear = 2026;
        private const long MaxBytes = 4L * 1024L * 1024L;

        public static void Configure(int revitYear)
        {
            if (revitYear >= 2020 && revitYear <= 2030) _revitYear = revitYear;
        }

        public static string LogsDir
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "M3MAR",
                    "logs");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string LogFilePath => Path.Combine(LogsDir, $"m3mar-revit-{_revitYear}.log");

        public static void Info(string component, string message) => Write("INFO", component, message, null);
        public static void Warn(string component, string message) => Write("WARN", component, message, null);
        public static void Error(string component, string message, Exception? ex = null) => Write("ERROR", component, message, ex);

        private static void Write(string level, string component, string message, Exception? ex)
        {
            try
            {
                lock (Sync)
                {
                    string path = LogFilePath;
                    if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    {
                        string prev = Path.Combine(LogsDir, $"m3mar-revit-{_revitYear}.prev.log");
                        try { if (File.Exists(prev)) File.Delete(prev); } catch { }
                        try { File.Move(path, prev); } catch { }
                    }

                    var sb = new StringBuilder();
                    sb.Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz"));
                    sb.Append(" [").Append(level).Append("] [PID:").Append(Process.GetCurrentProcess().Id)
                      .Append("] [Revit ").Append(_revitYear).Append("] [").Append(component).Append("] ")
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
    }
}
