using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace M3MAR.RevitAddin
{
    /// <summary>
    /// Zero-Hang Failure Shield: intercepts Revit transaction warnings and errors so
    /// automated Codex architectural phases NEVER freeze on modal dialogs.
    /// </summary>
    public sealed class M3FailureShield : IFailuresPreprocessor
    {
        public List<string> CapturedWarnings { get; } = new();
        public List<string> CapturedErrors { get; } = new();

        public FailureProcessingResult PreprocessFailures(FailuresAccessor failuresAccessor)
        {
            var messages = failuresAccessor.GetFailureMessages();
            if (messages == null || messages.Count == 0)
            {
                return M3Enum.Parse<FailureProcessingResult>("Continue");
            }

            var warnSev = M3Enum.Parse<FailureSeverity>("Warning");
            bool hasFatal = false;
            foreach (FailureMessageAccessor msg in messages)
            {
                FailureSeverity sev = msg.GetSeverity();
                string desc = msg.GetDescriptionText();
                if (sev.Equals(warnSev))
                {
                    CapturedWarnings.Add(desc);
                    M3RevitLogger.Warn("FAILURES", $"Auto-deleted Revit warning: {desc}");
                    failuresAccessor.DeleteWarning(msg);
                }
                else
                {
                    CapturedErrors.Add(desc);
                    if (msg.HasResolutions())
                    {
                        M3RevitLogger.Warn("FAILURES", $"Auto-resolved Revit error: {desc}");
                        failuresAccessor.ResolveFailure(msg);
                    }
                    else
                    {
                        M3RevitLogger.Error("FAILURES", $"Fatal unresolvable Revit failure (rolling back): {desc}");
                        hasFatal = true;
                    }
                }
            }

            if (hasFatal)
            {
                return M3Enum.Parse<FailureProcessingResult>("ProceedWithRollBack");
            }

            return CapturedErrors.Count > 0
                ? M3Enum.Parse<FailureProcessingResult>("ProceedWithCommit")
                : M3Enum.Parse<FailureProcessingResult>("Continue");
        }

        public static M3FailureShield Attach(Transaction tx)
        {
            var shield = new M3FailureShield();
            FailureHandlingOptions opts = tx.GetFailureHandlingOptions();
            opts.SetFailuresPreprocessor(shield);
            opts.SetClearAfterRollback(true);
            tx.SetFailureHandlingOptions(opts);
            return shield;
        }
    }
}
