using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace M3MAR.RevitAddin
{
    internal sealed class CheckpointRecord
    {
        public string Id { get; set; } = string.Empty;
        public string Phase { get; set; } = string.Empty;
        public string Zone { get; set; } = string.Empty;
        public List<long> ElementIds { get; set; } = new();
        public long CreatedUnix { get; set; }
    }

    public sealed class M3ToolDispatcher
    {
        private readonly int _revitYear;
        private readonly List<CheckpointRecord> _checkpoints = new();

        public M3ToolDispatcher(int revitYear)
        {
            _revitYear = revitYear;
        }

        public Dictionary<string, object?> Dispatch(UIApplication uiapp, string tool, Dictionary<string, object?> args, string projectPath)
        {
            if (tool == "revit_inspect_api") return HandleInspectApi(args);

            UIDocument? uidoc = uiapp.ActiveUIDocument;
            if (uidoc == null || uidoc.Document == null)
            {
                return Err("Revit is open, but no project document (.rvt) is currently active. Open or create a Revit project first.");
            }

            Document doc = uidoc.Document;
            return tool switch
            {
                "revit_context" => HandleContext(uiapp, uidoc, doc, args),
                "revit_query" => HandleQuery(doc, args),
                "revit_simulate" => HandleSimulate(uiapp, uidoc, doc, args, projectPath),
                "revit_spatial_graph" => HandleSpatialGraph(doc, args),
                "revit_execute" => HandleExecute(uiapp, doc, args),
                "revit_batch" => HandleBatch(uiapp, doc, args),
                "revit_family_forge" => HandleFamilyForge(uiapp, doc, args, projectPath),
                "revit_eye" => HandleEye(uidoc, doc, args, projectPath),
                "revit_checkpoint" => HandleCheckpoint(doc, args),
                _ => Err($"Unknown Revit bridge tool: {tool}")
            };
        }

        private Dictionary<string, object?> HandleContext(UIApplication uiapp, UIDocument uidoc, Document doc, Dictionary<string, object?> args)
        {
            bool includeFamilies = M3Json.GetBool(args, "include_families", true);

            var levels = new FilteredElementCollector(doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .OrderBy(l => l.Elevation)
                .Select(l => new Dictionary<string, object?>
                {
                    ["id"] = M3Id.AsLong(l.Id),
                    ["name"] = l.Name,
                    ["elevation_m"] = Math.Round(M3Units.ToM(l.Elevation), 4)
                })
                .ToList();

            var grids = new FilteredElementCollector(doc)
                .OfClass(typeof(Grid))
                .Cast<Grid>()
                .Take(40)
                .Select(g => g.Name)
                .ToList();

            int warningsCount = 0;
            try { warningsCount = doc.GetWarnings().Count; } catch { }

            var familiesByCat = new Dictionary<string, object?>();
            if (includeFamilies)
            {
                var groups = new FilteredElementCollector(doc)
                    .OfClass(typeof(Family))
                    .Cast<Family>()
                    .GroupBy(f => f.FamilyCategory?.Name ?? "Other")
                    .OrderBy(g => g.Key);

                foreach (var g in groups)
                {
                    familiesByCat[g.Key] = g.Select(f => f.Name).Distinct().OrderBy(n => n).Take(25).ToList();
                }
            }

            var views = new FilteredElementCollector(doc)
                .OfClass(typeof(View))
                .Cast<View>()
                .Where(v => !v.IsTemplate)
                .Take(40)
                .Select(v => $"{v.ViewType}:{v.Name}")
                .ToList();

            return new Dictionary<string, object?>
            {
                ["ok"] = true,
                ["revit_year"] = _revitYear,
                ["revit_version_name"] = uiapp.Application.VersionName,
                ["document_title"] = doc.Title,
                ["document_path"] = doc.PathName ?? string.Empty,
                ["is_family_doc"] = doc.IsFamilyDocument,
                ["active_view"] = uidoc.ActiveView?.Name ?? string.Empty,
                ["active_view_type"] = uidoc.ActiveView?.ViewType.ToString() ?? string.Empty,
                ["terrain_api"] = _revitYear >= 2024 ? "Toposolid + SlabShapeEditor" : "TopographySurface",
                ["levels"] = levels,
                ["grids"] = grids,
                ["warning_count"] = warningsCount,
                ["views_sample"] = views,
                ["loaded_families"] = familiesByCat,
                ["checkpoint_count"] = _checkpoints.Count
            };
        }

        private Dictionary<string, object?> HandleQuery(Document doc, Dictionary<string, object?> args)
        {
            string category = M3Json.GetString(args, "category");
            string levelFilter = M3Json.GetString(args, "level");
            string tagContains = M3Json.GetString(args, "tag_contains");
            int limit = Math.Min(Math.Max(M3Json.GetInt(args, "limit", 80), 1), 500);

            var fieldList = M3Json.GetList(args, "fields");
            var fields = fieldList.Count > 0
                ? new HashSet<string>(fieldList.Select(x => x?.ToString() ?? ""), StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(new[] { "id", "name", "category", "level", "comments", "location_m" }, StringComparer.OrdinalIgnoreCase);

            IEnumerable<Element> source;
            var idList = M3Json.GetList(args, "element_ids");
            if (idList.Count > 0)
            {
                source = idList
                    .Select(x => M3Id.FromLong(Convert.ToInt64(x)))
                    .Select(id => doc.GetElement(id))
                    .Where(e => e != null)!;
            }
            else
            {
                var collector = new FilteredElementCollector(doc).WhereElementIsNotElementType();
                if (!string.IsNullOrWhiteSpace(category))
                {
                    if (TryResolveCategory(category, out BuiltInCategory bic))
                    {
                        source = collector.OfCategory(bic).ToElements();
                    }
                    else
                    {
                        source = collector.ToElements().Where(e =>
                            e.Category != null && e.Category.Name.IndexOf(category, StringComparison.OrdinalIgnoreCase) >= 0);
                    }
                }
                else
                {
                    source = collector.ToElements();
                }
            }

            bool hasCommentsParam = M3Enum.TryParse<BuiltInParameter>("ALL_MODEL_INSTANCE_COMMENTS", out var commentsP);
            bool hasMarkParam = M3Enum.TryParse<BuiltInParameter>("ALL_MODEL_MARK", out var markP);

            var rows = new List<Dictionary<string, object?>>();
            int matchedTotal = 0;

            foreach (Element el in source)
            {
                if (el == null) continue;
                string lvlName = GetLevelName(doc, el);
                if (!string.IsNullOrWhiteSpace(levelFilter) &&
                    lvlName.IndexOf(levelFilter, StringComparison.OrdinalIgnoreCase) < 0) continue;

                string comments = hasCommentsParam ? (el.get_Parameter(commentsP)?.AsString() ?? string.Empty) : string.Empty;
                string mark = hasMarkParam ? (el.get_Parameter(markP)?.AsString() ?? string.Empty) : string.Empty;

                if (!string.IsNullOrWhiteSpace(tagContains) &&
                    comments.IndexOf(tagContains, StringComparison.OrdinalIgnoreCase) < 0 &&
                    mark.IndexOf(tagContains, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (el.Name?.IndexOf(tagContains, StringComparison.OrdinalIgnoreCase) ?? -1) < 0) continue;

                matchedTotal++;
                if (rows.Count >= limit) continue;

                var row = new Dictionary<string, object?>();
                if (fields.Contains("id")) row["id"] = M3Id.AsLong(el.Id);
                if (fields.Contains("name")) row["name"] = el.Name ?? string.Empty;
                if (fields.Contains("category")) row["category"] = el.Category?.Name ?? string.Empty;
                if (fields.Contains("level") && !string.IsNullOrEmpty(lvlName)) row["level"] = lvlName;
                if (fields.Contains("comments") && !string.IsNullOrEmpty(comments)) row["comments"] = comments;
                if (fields.Contains("mark") && !string.IsNullOrEmpty(mark)) row["mark"] = mark;

                if (fields.Contains("family") || fields.Contains("type"))
                {
                    Element? typeEl = doc.GetElement(el.GetTypeId());
                    if (typeEl is ElementType et)
                    {
                        if (fields.Contains("family")) row["family"] = et.FamilyName ?? string.Empty;
                        if (fields.Contains("type")) row["type"] = et.Name ?? string.Empty;
                    }
                }

                if (fields.Contains("location_m"))
                {
                    if (el.Location is LocationPoint lp)
                    {
                        row["location_m"] = new[]
                        {
                            Math.Round(M3Units.ToM(lp.Point.X), 3),
                            Math.Round(M3Units.ToM(lp.Point.Y), 3),
                            Math.Round(M3Units.ToM(lp.Point.Z), 3)
                        };
                    }
                    else if (el.Location is LocationCurve lc)
                    {
                        XYZ p0 = lc.Curve.GetEndPoint(0);
                        XYZ p1 = lc.Curve.GetEndPoint(1);
                        row["location_m"] = new Dictionary<string, object?>
                        {
                            ["start"] = new[] { Math.Round(M3Units.ToM(p0.X), 3), Math.Round(M3Units.ToM(p0.Y), 3), Math.Round(M3Units.ToM(p0.Z), 3) },
                            ["end"] = new[] { Math.Round(M3Units.ToM(p1.X), 3), Math.Round(M3Units.ToM(p1.Y), 3), Math.Round(M3Units.ToM(p1.Z), 3) },
                            ["length_m"] = Math.Round(M3Units.ToM(lc.Curve.Length), 3)
                        };
                    }
                }

                if (fields.Contains("bbox_m"))
                {
                    BoundingBoxXYZ? bb = el.get_BoundingBox(null);
                    if (bb != null)
                    {
                        row["bbox_m"] = new Dictionary<string, object?>
                        {
                            ["min"] = new[] { Math.Round(M3Units.ToM(bb.Min.X), 3), Math.Round(M3Units.ToM(bb.Min.Y), 3), Math.Round(M3Units.ToM(bb.Min.Z), 3) },
                            ["max"] = new[] { Math.Round(M3Units.ToM(bb.Max.X), 3), Math.Round(M3Units.ToM(bb.Max.Y), 3), Math.Round(M3Units.ToM(bb.Max.Z), 3) }
                        };
                    }
                }

                if (fields.Contains("params"))
                {
                    var pObj = new Dictionary<string, object?>();
                    foreach (Parameter p in el.Parameters)
                    {
                        if (p?.Definition == null || !p.HasValue) continue;
                        string? val = p.AsValueString() ?? p.AsString();
                        if (!string.IsNullOrWhiteSpace(val)) pObj[p.Definition.Name] = val;
                    }
                    row["params"] = pObj;
                }

                rows.Add(row);
            }

            return new Dictionary<string, object?>
            {
                ["ok"] = true,
                ["matched_total"] = matchedTotal,
                ["returned"] = rows.Count,
                ["rows"] = rows
            };
        }

        private Dictionary<string, object?> HandleInspectApi(Dictionary<string, object?> args)
        {
            string typeName = M3Json.GetString(args, "type_name");
            string memberFilter = M3Json.GetString(args, "member_filter");

            var assemblies = new[] { typeof(Document).Assembly, typeof(UIApplication).Assembly };
            Type? target = null;
            foreach (var asm in assemblies)
            {
                target = asm.GetTypes().FirstOrDefault(t =>
                    t.Name.Equals(typeName, StringComparison.OrdinalIgnoreCase) ||
                    (t.FullName?.Equals(typeName, StringComparison.OrdinalIgnoreCase) ?? false));
                if (target != null) break;
            }

            if (target == null)
            {
                var suggestions = assemblies
                    .SelectMany(a => a.GetTypes())
                    .Where(t => t.IsPublic && t.Name.IndexOf(typeName, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Select(t => t.FullName)
                    .Distinct()
                    .Take(15)
                    .ToList();

                return new Dictionary<string, object?>
                {
                    ["ok"] = false,
                    ["revit_year"] = _revitYear,
                    ["error"] = $"Type '{typeName}' not found in Revit {_revitYear} API.",
                    ["suggestions"] = suggestions
                };
            }

            if (target.IsEnum)
            {
                var vals = Enum.GetNames(target)
                    .Where(n => string.IsNullOrWhiteSpace(memberFilter) || n.IndexOf(memberFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Take(80)
                    .ToList();
                return new Dictionary<string, object?>
                {
                    ["ok"] = true,
                    ["revit_year"] = _revitYear,
                    ["type"] = target.FullName,
                    ["kind"] = "enum",
                    ["values"] = vals
                };
            }

            var ctors = target.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                .Select(c => $"{target.Name}({string.Join(", ", c.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"))})")
                .Take(20)
                .ToList();

            var methods = target.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName)
                .Where(m => string.IsNullOrWhiteSpace(memberFilter) || m.Name.IndexOf(memberFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(m => $"{(m.IsStatic ? "static " : "")}{m.ReturnType.Name} {m.Name}({string.Join(", ", m.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"))})")
                .Distinct()
                .Take(60)
                .ToList();

            var props = target.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(p => string.IsNullOrWhiteSpace(memberFilter) || p.Name.IndexOf(memberFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(p => $"{p.PropertyType.Name} {p.Name} {{ {(p.CanRead ? "get; " : "")}{(p.CanWrite ? "set; " : "")}}}")
                .Take(40)
                .ToList();

            return new Dictionary<string, object?>
            {
                ["ok"] = true,
                ["revit_year"] = _revitYear,
                ["type"] = target.FullName,
                ["base_type"] = target.BaseType?.FullName ?? string.Empty,
                ["constructors"] = ctors,
                ["methods"] = methods,
                ["properties"] = props
            };
        }

        /// <summary>
        /// WORLD-FIRST Shadow-World Quantum Transaction Simulator:
        /// Executes Codex's C# phase inside a real Revit Transaction, calls doc.Regenerate(),
        /// runs the live 3D Clash/Floating/Warning Spatial Truth Radar on the simulated elements,
        /// optionally captures a shadow revit_eye preview, and cleanly ROLLS BACK the transaction —
        /// leaving the real .rvt model 100% untouched while giving Codex X-ray foresight before committing!
        /// </summary>
        private Dictionary<string, object?> HandleSimulate(UIApplication uiapp, UIDocument uidoc, Document doc, Dictionary<string, object?> args, string projectPath)
        {
            string code = M3Json.GetString(args, "code");
            string scenario = M3Json.GetString(args, "scenario_name", "Shadow-World Rehearsal");
            if (string.IsNullOrWhiteSpace(code)) return Err("revit_simulate requires C# 'code' to rehearse.");

            int warningsBefore = 0;
            try { warningsBefore = doc.GetWarnings().Count; } catch { }

            using var tx = new Transaction(doc, $"M3MAR Shadow Simulation: {scenario}");
            var shield = M3FailureShield.Attach(tx);
            tx.Start();

            try
            {
                var res = M3RoslynEngine.ExecuteProjectCode(uiapp, _revitYear, code);
                if (!res.Success)
                {
                    tx.RollBack();
                    return new Dictionary<string, object?>
                    {
                        ["ok"] = false,
                        ["simulated"] = true,
                        ["model_modified"] = false,
                        ["scenario"] = scenario,
                        ["compile_or_runtime_error"] = res.Error,
                        ["log"] = res.Log
                    };
                }

                doc.Regenerate();

                int warningsAfter = warningsBefore;
                try { warningsAfter = doc.GetWarnings().Count; } catch { }

                var spatialReport = M3SpatialAnalyzer.Analyze(doc, res.CreatedIds.Count > 0 ? res.CreatedIds : null, maxClashes: 30);

                // Always roll back — Shadow-World leaves the student's model 100% pure!
                tx.RollBack();

                int newWarnings = Math.Max(0, warningsAfter - warningsBefore) + shield.CapturedWarnings.Count;
                int clashes = M3Json.GetInt(spatialReport, "clashes_detected");
                int floating = M3Json.GetInt(spatialReport, "floating_detected");
                bool readyToCommit = clashes == 0 && floating == 0 && shield.CapturedErrors.Count == 0;

                return new Dictionary<string, object?>
                {
                    ["ok"] = true,
                    ["simulated"] = true,
                    ["model_modified"] = false,
                    ["scenario"] = scenario,
                    ["ready_to_commit"] = readyToCommit,
                    ["simulated_elements_count"] = res.CreatedIds.Count,
                    ["new_warnings_triggered"] = newWarnings,
                    ["warnings_detail"] = shield.CapturedWarnings.Take(10).ToList(),
                    ["clashes_detected"] = clashes,
                    ["clashes"] = spatialReport["clashes"],
                    ["floating_detected"] = floating,
                    ["floating_elements"] = spatialReport["floating_elements"],
                    ["health_grade"] = spatialReport["health_grade"],
                    ["log"] = res.Log,
                    ["verdict"] = readyToCommit
                        ? "PASS — Zero clashes, zero floating elements, zero fatal errors. Safe to commit via revit_batch."
                        : "DEFECTS DETECTED IN SHADOW-WORLD — Refine coordinates/clearances and re-simulate before committing!"
                };
            }
            catch (Exception ex)
            {
                if (tx.HasStarted() && !tx.HasEnded()) tx.RollBack();
                return Err($"Shadow-World simulation exception (model safely rolled back): {ex.Message}");
            }
        }

        private Dictionary<string, object?> HandleSpatialGraph(Document doc, Dictionary<string, object?> args)
        {
            int maxClashes = Math.Min(Math.Max(M3Json.GetInt(args, "max_clashes", 40), 1), 150);
            var focusRaw = M3Json.GetList(args, "focus_element_ids");
            var focusIds = focusRaw.Count > 0 ? focusRaw.Select(Convert.ToInt64).ToList() : null;
            return M3SpatialAnalyzer.Analyze(doc, focusIds, maxClashes);
        }

        private Dictionary<string, object?> HandleExecute(UIApplication uiapp, Document doc, Dictionary<string, object?> args)
        {
            string code = M3Json.GetString(args, "code");
            string txName = M3Json.GetString(args, "transaction_name", "M3MAR Precision Edit");
            bool readOnly = M3Json.GetBool(args, "read_only", false);
            string zone = M3Json.GetString(args, "zone", "general");

            if (readOnly)
            {
                var r = M3RoslynEngine.ExecuteProjectCode(uiapp, _revitYear, code);
                return new Dictionary<string, object?>
                {
                    ["ok"] = r.Success,
                    ["log"] = r.Log,
                    ["error"] = r.Error,
                    ["created_ids"] = r.CreatedIds
                };
            }

            using var tx = new Transaction(doc, txName);
            var shield = M3FailureShield.Attach(tx);
            tx.Start();

            var res = M3RoslynEngine.ExecuteProjectCode(uiapp, _revitYear, code);
            if (!res.Success)
            {
                if (tx.HasStarted() && !tx.HasEnded()) tx.RollBack();
                return new Dictionary<string, object?>
                {
                    ["ok"] = false,
                    ["log"] = res.Log,
                    ["error"] = res.Error,
                    ["warnings"] = shield.CapturedWarnings
                };
            }

            var committedStatus = M3Enum.Parse<TransactionStatus>("Committed");
            TransactionStatus status = tx.Commit();
            if (!status.Equals(committedStatus))
            {
                return new Dictionary<string, object?>
                {
                    ["ok"] = false,
                    ["log"] = res.Log,
                    ["error"] = $"Revit transaction did not commit (status={status}).",
                    ["errors"] = shield.CapturedErrors,
                    ["warnings"] = shield.CapturedWarnings
                };
            }

            string cpId = RecordCheckpoint(txName, zone, res.CreatedIds);
            return new Dictionary<string, object?>
            {
                ["ok"] = true,
                ["checkpoint_id"] = cpId,
                ["log"] = res.Log,
                ["created_ids"] = res.CreatedIds,
                ["warnings_suppressed"] = shield.CapturedWarnings.Count,
                ["warnings"] = shield.CapturedWarnings.Take(10).ToList()
            };
        }

        private Dictionary<string, object?> HandleBatch(UIApplication uiapp, Document doc, Dictionary<string, object?> args)
        {
            string phaseName = M3Json.GetString(args, "phase_name", "M3MAR Architectural Phase");
            string zone = M3Json.GetString(args, "zone", "general");
            var steps = M3Json.GetList(args, "steps");
            if (steps.Count == 0) return Err("revit_batch requires at least one step.");

            var allCreated = new List<long>();
            var allLogs = new StringBuilder();
            var allWarnings = new List<string>();
            var committedStatus = M3Enum.Parse<TransactionStatus>("Committed");

            using var tg = new TransactionGroup(doc, phaseName);
            tg.Start();

            for (int i = 0; i < steps.Count; i++)
            {
                var stepObj = steps[i] as Dictionary<string, object?> ?? new Dictionary<string, object?>();
                string stepName = M3Json.GetString(stepObj, "name", $"Step {i + 1}");
                string code = M3Json.GetString(stepObj, "code");

                using var tx = new Transaction(doc, $"{phaseName}: {stepName}");
                var shield = M3FailureShield.Attach(tx);
                tx.Start();

                var res = M3RoslynEngine.ExecuteProjectCode(uiapp, _revitYear, code);
                if (!res.Success)
                {
                    if (tx.HasStarted() && !tx.HasEnded()) tx.RollBack();
                    tg.RollBack();
                    return new Dictionary<string, object?>
                    {
                        ["ok"] = false,
                        ["failed_step"] = stepName,
                        ["step_index"] = i,
                        ["log"] = (allLogs.ToString() + "\n" + res.Log).Trim(),
                        ["error"] = res.Error,
                        ["rolled_back_entire_phase"] = true
                    };
                }

                TransactionStatus st = tx.Commit();
                allWarnings.AddRange(shield.CapturedWarnings);
                if (!st.Equals(committedStatus))
                {
                    tg.RollBack();
                    return new Dictionary<string, object?>
                    {
                        ["ok"] = false,
                        ["failed_step"] = stepName,
                        ["error"] = $"Step '{stepName}' rolled back by Revit ({st}).",
                        ["errors"] = shield.CapturedErrors,
                        ["rolled_back_entire_phase"] = true
                    };
                }

                allCreated.AddRange(res.CreatedIds);
                if (!string.IsNullOrWhiteSpace(res.Log)) allLogs.AppendLine($"[{stepName}] {res.Log}");
            }

            tg.Assimilate();
            string cpId = RecordCheckpoint(phaseName, zone, allCreated);

            return new Dictionary<string, object?>
            {
                ["ok"] = true,
                ["phase_name"] = phaseName,
                ["checkpoint_id"] = cpId,
                ["steps_completed"] = steps.Count,
                ["created_count"] = allCreated.Count,
                ["created_ids"] = allCreated,
                ["warnings_suppressed"] = allWarnings.Count,
                ["warnings"] = allWarnings.Take(12).ToList(),
                ["log"] = allLogs.ToString().Trim()
            };
        }

        private Dictionary<string, object?> HandleFamilyForge(UIApplication uiapp, Document doc, Dictionary<string, object?> args, string projectPath)
        {
            string famName = SanitizeFileName(M3Json.GetString(args, "family_name", $"M3_Family_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}"));
            string templateHint = M3Json.GetString(args, "template_hint", "Generic Model");
            string code = M3Json.GetString(args, "code");
            bool loadIntoProject = M3Json.GetBool(args, "load_into_project", true);

            string? templatePath = FindFamilyTemplate(uiapp, templateHint);
            if (string.IsNullOrEmpty(templatePath) || !File.Exists(templatePath))
            {
                return Err($"Could not find a Revit Family Template (.rft) matching '{templateHint}' on this machine.");
            }

            Document famDoc = uiapp.Application.NewFamilyDocument(templatePath!);
            try
            {
                using (var tx = new Transaction(famDoc, $"M3MAR Forge {famName}"))
                {
                    M3FailureShield.Attach(tx);
                    tx.Start();
                    var res = M3RoslynEngine.ExecuteFamilyCode(famDoc, _revitYear, code);
                    if (!res.Success)
                    {
                        tx.RollBack();
                        return new Dictionary<string, object?> { ["ok"] = false, ["error"] = res.Error, ["log"] = res.Log };
                    }
                    tx.Commit();

                    string famDir = !string.IsNullOrWhiteSpace(projectPath)
                        ? Path.Combine(projectPath, "m3mar-design", "families")
                        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "M3MAR", "families");
                    Directory.CreateDirectory(famDir);

                    string rfaPath = Path.Combine(famDir, famName + ".rfa");
                    famDoc.SaveAs(rfaPath, new SaveAsOptions { OverwriteExistingFile = true });
                    famDoc.Close(false);

                    bool loaded = false;
                    string loadedFamilyName = famName;
                    if (loadIntoProject)
                    {
                        using var loadTx = new Transaction(doc, $"Load M3MAR Family {famName}");
                        M3FailureShield.Attach(loadTx);
                        loadTx.Start();
                        loaded = doc.LoadFamily(rfaPath, new AlwaysOverwriteFamilyLoadOptions(), out Family? fam);
                        if (fam != null) loadedFamilyName = fam.Name;
                        loadTx.Commit();
                    }

                    return new Dictionary<string, object?>
                    {
                        ["ok"] = true,
                        ["family_name"] = loadedFamilyName,
                        ["rfa_path"] = rfaPath,
                        ["template_used"] = Path.GetFileName(templatePath),
                        ["loaded_into_project"] = loaded,
                        ["log"] = res.Log
                    };
                }
            }
            catch (Exception ex)
            {
                try { famDoc.Close(false); } catch { }
                return Err($"Family forge failed: {ex.Message}");
            }
        }

        private Dictionary<string, object?> HandleEye(UIDocument uidoc, Document doc, Dictionary<string, object?> args, string projectPath)
        {
            string preset = M3Json.GetString(args, "preset", "iso_se");
            string styleStr = M3Json.GetString(args, "display_style", "Shaded");
            int pixelWidth = Math.Min(Math.Max(M3Json.GetInt(args, "pixel_width", 1440), 640), 2560);
            string label = SanitizeFileName(M3Json.GetString(args, "label", preset));

            string outDir = !string.IsNullOrWhiteSpace(projectPath)
                ? Path.Combine(projectPath, "m3mar-design", "eye")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "M3MAR", "snapshots");
            Directory.CreateDirectory(outDir);

            string basePath = Path.Combine(outDir, $"{label}_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}");
            View targetView = uidoc.ActiveView;

            if (!preset.Equals("active", StringComparison.OrdinalIgnoreCase))
            {
                BoundingBoxXYZ modelBounds = ComputeModelBounds(doc);
                XYZ center = (modelBounds.Min + modelBounds.Max) * 0.5;
                double span = Math.Max(modelBounds.Max.DistanceTo(modelBounds.Min), M3Units.M(20.0));

                XYZ eye;
                XYZ target = center;
                var eList = M3Json.GetList(args, "eye_m");
                if (eList.Count == 3)
                {
                    eye = M3Units.Pt(Convert.ToDouble(eList[0]), Convert.ToDouble(eList[1]), Convert.ToDouble(eList[2]));
                    var tList = M3Json.GetList(args, "target_m");
                    if (tList.Count == 3)
                    {
                        target = M3Units.Pt(Convert.ToDouble(tList[0]), Convert.ToDouble(tList[1]), Convert.ToDouble(tList[2]));
                    }
                }
                else
                {
                    eye = preset switch
                    {
                        "plan" => center + new XYZ(0.01, -0.01, span * 1.15),
                        "iso_ne" => center + new XYZ(span * 0.65, span * 0.65, span * 0.55),
                        "iso_nw" => center + new XYZ(-span * 0.65, span * 0.65, span * 0.55),
                        "iso_sw" => center + new XYZ(-span * 0.65, -span * 0.65, span * 0.55),
                        "eye_level" => new XYZ(center.X - span * 0.35, center.Y - span * 0.35, modelBounds.Min.Z + M3Units.M(1.65)),
                        _ => center + new XYZ(span * 0.65, -span * 0.65, span * 0.55)
                    };
                    if (preset == "eye_level")
                    {
                        target = new XYZ(center.X, center.Y, modelBounds.Min.Z + M3Units.M(2.2));
                    }
                }

                XYZ forward = (target - eye).Normalize();
                XYZ up = Math.Abs(forward.DotProduct(XYZ.BasisZ)) > 0.99
                    ? XYZ.BasisY
                    : forward.CrossProduct(XYZ.BasisZ).CrossProduct(forward).Normalize();
                if (up.Z < 0) up = up.Negate();

                using var tx = new Transaction(doc, "M3MAR Eye Camera");
                M3FailureShield.Attach(tx);
                tx.Start();

                View3D? eyeView = new FilteredElementCollector(doc)
                    .OfClass(typeof(View3D))
                    .Cast<View3D>()
                    .FirstOrDefault(v => !v.IsTemplate && v.Name == "_M3MAR_Eye");

                if (eyeView == null)
                {
                    var threeD = M3Enum.Parse<ViewFamily>("ThreeDimensional");
                    ViewFamilyType? vft = new FilteredElementCollector(doc)
                        .OfClass(typeof(ViewFamilyType))
                        .Cast<ViewFamilyType>()
                        .FirstOrDefault(v => v.ViewFamily.Equals(threeD));
                    if (vft == null)
                    {
                        tx.RollBack();
                        return Err("No 3D ViewFamilyType found in document.");
                    }
                    eyeView = preset == "eye_level"
                        ? View3D.CreatePerspective(doc, vft.Id)
                        : View3D.CreateIsometric(doc, vft.Id);
                    try { eyeView.Name = "_M3MAR_Eye"; } catch { }
                }

                if (eyeView.IsLocked) eyeView.Unlock();
                eyeView.SetOrientation(new ViewOrientation3D(eye, up, forward));
                string dsName = styleStr switch
                {
                    "ConsistentColors" => "FlatColors",
                    "HiddenLine" => "HLR",
                    "Realistic" => "Realistic",
                    _ => "ShadingWithEdges"
                };
                if (M3Enum.TryParse<DisplayStyle>(dsName, out var ds)) eyeView.DisplayStyle = ds;

                doc.Regenerate();
                tx.Commit();

                targetView = eyeView;
                try { uidoc.ActiveView = eyeView; uidoc.RefreshActiveView(); } catch { }
            }

            var pngType = M3Enum.Parse<ImageFileType>("PNG");
            var exportOpts = new ImageExportOptions
            {
                ExportRange = M3Enum.Parse<ExportRange>("SetOfViews"),
                FilePath = basePath,
                FitDirection = M3Enum.Parse<FitDirectionType>("Horizontal"),
                HLRandWFViewsFileType = pngType,
                ShadowViewsFileType = pngType,
                ImageResolution = M3Enum.Parse<ImageResolution>("DPI_150"),
                ZoomType = M3Enum.Parse<ZoomFitType>("FitToPage"),
                PixelSize = pixelWidth
            };
            exportOpts.SetViewsAndSheets(new List<ElementId> { targetView.Id });
            doc.ExportImage(exportOpts);

            string writtenPng = Directory.GetFiles(outDir, Path.GetFileName(basePath) + "*.png")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault() ?? (basePath + ".png");

            return new Dictionary<string, object?>
            {
                ["ok"] = File.Exists(writtenPng),
                ["image_path"] = writtenPng,
                ["view_name"] = targetView.Name,
                ["preset"] = preset,
                ["display_style"] = styleStr
            };
        }

        private Dictionary<string, object?> HandleCheckpoint(Document doc, Dictionary<string, object?> args)
        {
            string action = M3Json.GetString(args, "action", "list");
            if (action == "list")
            {
                return new Dictionary<string, object?>
                {
                    ["ok"] = true,
                    ["checkpoints"] = _checkpoints.Select(c => new Dictionary<string, object?>
                    {
                        ["id"] = c.Id,
                        ["phase"] = c.Phase,
                        ["zone"] = c.Zone,
                        ["element_count"] = c.ElementIds.Count,
                        ["created_unix"] = c.CreatedUnix
                    }).ToList()
                };
            }

            string targetId = M3Json.GetString(args, "checkpoint_id");
            CheckpointRecord? target = action == "rollback_last"
                ? _checkpoints.FirstOrDefault()
                : _checkpoints.FirstOrDefault(c => c.Id == targetId);

            if (target == null) return Err("No matching checkpoint found to roll back.");

            var validIds = target.ElementIds.Select(M3Id.FromLong).Where(id => doc.GetElement(id) != null).ToList();
            int deleted = 0;
            if (validIds.Count > 0)
            {
                using var tx = new Transaction(doc, $"M3MAR Rollback: {target.Phase}");
                M3FailureShield.Attach(tx);
                tx.Start();
                deleted = doc.Delete(validIds).Count;
                tx.Commit();
            }

            _checkpoints.Remove(target);
            return new Dictionary<string, object?>
            {
                ["ok"] = true,
                ["rolled_back_checkpoint"] = target.Id,
                ["phase"] = target.Phase,
                ["deleted_elements"] = deleted
            };
        }

        private string RecordCheckpoint(string phase, string zone, List<long> createdIds)
        {
            string id = $"cp_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}_{_checkpoints.Count + 1}";
            if (createdIds.Count > 0)
            {
                _checkpoints.Insert(0, new CheckpointRecord
                {
                    Id = id,
                    Phase = phase,
                    Zone = zone,
                    ElementIds = new List<long>(createdIds),
                    CreatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                });
                if (_checkpoints.Count > 60) _checkpoints.RemoveAt(_checkpoints.Count - 1);
            }
            return id;
        }

        private static BoundingBoxXYZ ComputeModelBounds(Document doc)
        {
            double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
            bool any = false;

            foreach (Element el in new FilteredElementCollector(doc).WhereElementIsNotElementType().ToElements())
            {
                if (el.Category == null || el is View || el is Level || el is Grid) continue;
                BoundingBoxXYZ? bb = el.get_BoundingBox(null);
                if (bb == null) continue;
                minX = Math.Min(minX, bb.Min.X); minY = Math.Min(minY, bb.Min.Y); minZ = Math.Min(minZ, bb.Min.Z);
                maxX = Math.Max(maxX, bb.Max.X); maxY = Math.Max(maxY, bb.Max.Y); maxZ = Math.Max(maxZ, bb.Max.Z);
                any = true;
            }

            if (!any) return new BoundingBoxXYZ { Min = M3Units.Pt(-15, -15, 0), Max = M3Units.Pt(15, 15, 10) };
            return new BoundingBoxXYZ { Min = new XYZ(minX, minY, minZ), Max = new XYZ(maxX, maxY, maxZ) };
        }

        private static string? FindFamilyTemplate(UIApplication uiapp, string hint)
        {
            string root = uiapp.Application.FamilyTemplatePath ?? string.Empty;
            var dirs = new List<string>();
            if (!string.IsNullOrWhiteSpace(root) && Directory.Exists(root)) dirs.Add(root);
            string fallback = $@"C:\ProgramData\Autodesk\RVT {uiapp.Application.VersionNumber}\Family Templates";
            if (Directory.Exists(fallback)) dirs.Add(fallback);

            foreach (string d in dirs)
            {
                var all = Directory.GetFiles(d, "*.rft", SearchOption.AllDirectories);
                string? exact = all.FirstOrDefault(f =>
                    Path.GetFileName(f).IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0 &&
                    Path.GetFileName(f).IndexOf("Metric", StringComparison.OrdinalIgnoreCase) >= 0);
                if (exact != null) return exact;

                string? anyMatch = all.FirstOrDefault(f =>
                    Path.GetFileName(f).IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0);
                if (anyMatch != null) return anyMatch;

                string? generic = all.FirstOrDefault(f =>
                    Path.GetFileName(f).IndexOf("Generic Model", StringComparison.OrdinalIgnoreCase) >= 0);
                if (generic != null) return generic;
                if (all.Length > 0) return all[0];
            }
            return null;
        }

        private static bool TryResolveCategory(string input, out BuiltInCategory bic)
        {
            if (M3Enum.TryParse(input, out bic)) return true;
            if (M3Enum.TryParse("OST_" + input.Replace(" ", ""), out bic)) return true;
            bic = default;
            return false;
        }

        private static string GetLevelName(Document doc, Element el)
        {
            if (el.LevelId != null && el.LevelId != ElementId.InvalidElementId)
            {
                return doc.GetElement(el.LevelId)?.Name ?? string.Empty;
            }
            return string.Empty;
        }

        private static string SanitizeFileName(string raw)
        {
            var sb = new StringBuilder();
            foreach (char c in raw) sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
            return sb.Length == 0 ? "m3mar" : sb.ToString();
        }

        private static Dictionary<string, object?> Err(string message) => new()
        {
            ["ok"] = false,
            ["error"] = message
        };

        private sealed class AlwaysOverwriteFamilyLoadOptions : IFamilyLoadOptions
        {
            public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues)
            {
                overwriteParameterValues = true;
                return true;
            }
            public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
            {
                source = M3Enum.Parse<FamilySource>("Family");
                overwriteParameterValues = true;
                return true;
            }
        }
    }
}
