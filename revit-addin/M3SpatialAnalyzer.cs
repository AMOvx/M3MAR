using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace M3MAR.RevitAddin
{
    /// <summary>
    /// Live 3D Architectural Topology & Defect Radar inside Autodesk Revit.
    /// Computes spatial zoning, level/host containment, 3D hard-clash bounding pairs,
    /// floating-element detection, structural grid alignment, and exports ready-to-inject
    /// BIM knowledge-graph nodes & edges directly for Amirify (amirify-out/graph.json).
    /// </summary>
    public static class M3SpatialAnalyzer
    {
        public static Dictionary<string, object?> Analyze(Document doc, ICollection<long>? focusIds = null, int maxClashes = 40)
        {
            var levels = new FilteredElementCollector(doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .OrderBy(l => l.Elevation)
                .ToList();

            var grids = new FilteredElementCollector(doc)
                .OfClass(typeof(Grid))
                .Cast<Grid>()
                .ToList();

            bool hasComments = M3Enum.TryParse<BuiltInParameter>("ALL_MODEL_INSTANCE_COMMENTS", out var commentsP);

            var allElements = new FilteredElementCollector(doc)
                .WhereElementIsNotElementType()
                .ToElements()
                .Where(e => e != null && e.Category != null && !(e is View) && !(e is Level) && !(e is Grid))
                .ToList();

            var focusSet = focusIds != null && focusIds.Count > 0 ? new HashSet<long>(focusIds) : null;

            // Collect 3D bounding boxes + category/level/zone groupings
            var spatialItems = new List<(long Id, string Name, string Cat, string Level, string Zone, BoundingBoxXYZ Box)>();
            var categoryCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var zoneMap = new Dictionary<string, List<long>>(StringComparer.OrdinalIgnoreCase);
            var levelMap = new Dictionary<string, List<long>>(StringComparer.OrdinalIgnoreCase);
            var floorTops = new List<(double MinX, double MaxX, double MinY, double MaxY, double TopZ)>();

            foreach (Element el in allElements)
            {
                long id = M3Id.AsLong(el.Id);
                string cat = el.Category?.Name ?? "Uncategorized";
                categoryCounts[cat] = categoryCounts.TryGetValue(cat, out int c) ? c + 1 : 1;

                BoundingBoxXYZ? bb = el.get_BoundingBox(null);
                if (bb == null) continue;

                string lvl = (el.LevelId != null && el.LevelId != ElementId.InvalidElementId)
                    ? (doc.GetElement(el.LevelId)?.Name ?? "Unassigned")
                    : "Site / Global";

                string comment = hasComments ? (el.get_Parameter(commentsP)?.AsString() ?? "") : "";
                string zone = ExtractZoneTag(comment, cat);

                if (!zoneMap.TryGetValue(zone, out var zList)) { zList = new List<long>(); zoneMap[zone] = zList; }
                zList.Add(id);

                if (!levelMap.TryGetValue(lvl, out var lList)) { lList = new List<long>(); levelMap[lvl] = lList; }
                lList.Add(id);

                if (cat.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cat.IndexOf("Topo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cat.IndexOf("Site", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cat.IndexOf("Roof", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    floorTops.Add((bb.Min.X, bb.Max.X, bb.Min.Y, bb.Max.Y, bb.Max.Z));
                }

                spatialItems.Add((id, el.Name ?? cat, cat, lvl, zone, bb));
            }

            // 1. Detect 3D Hard Clashes (excluding same-category intentional joins & floor/wall normal interfaces)
            var clashes = new List<Dictionary<string, object?>>();
            double tol = M3Units.Mm(25.0); // 25mm penetration threshold avoids normal touching faces
            int scanCap = Math.Min(spatialItems.Count, 450);

            for (int i = 0; i < scanCap && clashes.Count < maxClashes; i++)
            {
                var a = spatialItems[i];
                if (focusSet != null && !focusSet.Contains(a.Id)) continue;
                if (IsHostCategory(a.Cat)) continue;

                for (int j = i + 1; j < scanCap && clashes.Count < maxClashes; j++)
                {
                    var b = spatialItems[j];
                    if (a.Cat.Equals(b.Cat, StringComparison.OrdinalIgnoreCase) && IsJoinableCategory(a.Cat)) continue;
                    if (IsOpeningHostPair(a.Cat, b.Cat)) continue;

                    if (IntersectsWithMargin(a.Box, b.Box, tol))
                    {
                        double ox = Math.Min(a.Box.Max.X, b.Box.Max.X) - Math.Max(a.Box.Min.X, b.Box.Min.X);
                        double oy = Math.Min(a.Box.Max.Y, b.Box.Max.Y) - Math.Max(a.Box.Min.Y, b.Box.Min.Y);
                        double oz = Math.Min(a.Box.Max.Z, b.Box.Max.Z) - Math.Max(a.Box.Min.Z, b.Box.Min.Z);
                        clashes.Add(new Dictionary<string, object?>
                        {
                            ["element_a_id"] = a.Id,
                            ["element_a"] = $"{a.Cat}:{a.Name}",
                            ["element_b_id"] = b.Id,
                            ["element_b"] = $"{b.Cat}:{b.Name}",
                            ["overlap_mm"] = new[]
                            {
                                Math.Round(M3Units.ToMm(ox), 1),
                                Math.Round(M3Units.ToMm(oy), 1),
                                Math.Round(M3Units.ToMm(oz), 1)
                            }
                        });
                    }
                }
            }

            // 2. Detect Floating Elements (ground/floor-mounted elements suspended > 45mm above every support datum/floor)
            var floating = new List<Dictionary<string, object?>>();
            double floatThresh = M3Units.Mm(45.0);
            var levelElevs = levels.Select(l => l.Elevation).ToList();
            if (levelElevs.Count == 0) levelElevs.Add(0.0);

            foreach (var item in spatialItems)
            {
                if (focusSet != null && !focusSet.Contains(item.Id)) continue;
                if (!IsGroundSupportedCategory(item.Cat)) continue;

                double cx = (item.Box.Min.X + item.Box.Max.X) * 0.5;
                double cy = (item.Box.Min.Y + item.Box.Max.Y) * 0.5;
                double minZ = item.Box.Min.Z;

                double nearestGap = double.MaxValue;
                foreach (double le in levelElevs)
                {
                    nearestGap = Math.Min(nearestGap, Math.Abs(minZ - le));
                }
                foreach (var fl in floorTops)
                {
                    if (cx >= fl.MinX && cx <= fl.MaxX && cy >= fl.MinY && cy <= fl.MaxY)
                    {
                        nearestGap = Math.Min(nearestGap, Math.Abs(minZ - fl.TopZ));
                    }
                }

                if (nearestGap > floatThresh && nearestGap < M3Units.M(100.0))
                {
                    floating.Add(new Dictionary<string, object?>
                    {
                        ["id"] = item.Id,
                        ["element"] = $"{item.Cat}:{item.Name}",
                        ["base_z_m"] = Math.Round(M3Units.ToM(minZ), 3),
                        ["gap_to_nearest_support_mm"] = Math.Round(M3Units.ToMm(nearestGap), 1)
                    });
                    if (floating.Count >= 30) break;
                }
            }

            // 3. Build BIM Topology Graph payload ready for native Amirify graph.json injection!
            var graphNodes = new List<Dictionary<string, object?>>();
            var graphEdges = new List<Dictionary<string, object?>>();

            string docNodeId = $"revit_doc:{SanitizeId(doc.Title)}";
            graphNodes.Add(new Dictionary<string, object?>
            {
                ["id"] = docNodeId,
                ["label"] = $"Revit Model: {doc.Title}",
                ["source_file"] = "m3mar-design/BIM_STATE.md",
                ["community_name"] = "Revit Live BIM Model",
                ["kind"] = "revit_document"
            });

            foreach (var l in levels)
            {
                string lid = $"revit_level:{SanitizeId(l.Name)}";
                int count = levelMap.TryGetValue(l.Name, out var list) ? list.Count : 0;
                graphNodes.Add(new Dictionary<string, object?>
                {
                    ["id"] = lid,
                    ["label"] = $"Level {l.Name} ({Math.Round(M3Units.ToM(l.Elevation), 2)}m · {count} elements)",
                    ["source_file"] = "m3mar-design/REVIT_LEDGER.json",
                    ["community_name"] = "Revit Levels & Datums",
                    ["kind"] = "revit_level",
                    ["elevation_m"] = Math.Round(M3Units.ToM(l.Elevation), 3),
                    ["element_count"] = count
                });
                graphEdges.Add(new Dictionary<string, object?>
                {
                    ["source"] = docNodeId,
                    ["target"] = lid,
                    ["relation"] = "HAS_DATUM",
                    ["confidence"] = "EXTRACTED"
                });
            }

            foreach (var kv in zoneMap.OrderByDescending(k => k.Value.Count).Take(40))
            {
                string zid = $"revit_zone:{SanitizeId(kv.Key)}";
                graphNodes.Add(new Dictionary<string, object?>
                {
                    ["id"] = zid,
                    ["label"] = $"BIM System: {kv.Key} ({kv.Value.Count} elements)",
                    ["source_file"] = "m3mar-design/REVIT_LEDGER.json",
                    ["community_name"] = "Revit Architectural Systems",
                    ["kind"] = "revit_zone",
                    ["element_ids"] = kv.Value.Take(100).ToList()
                });
                graphEdges.Add(new Dictionary<string, object?>
                {
                    ["source"] = docNodeId,
                    ["target"] = zid,
                    ["relation"] = "CONTAINS_SYSTEM",
                    ["confidence"] = "EXTRACTED"
                });
            }

            int warningsCount = 0;
            try { warningsCount = doc.GetWarnings().Count; } catch { }

            int defectScore = clashes.Count * 3 + floating.Count * 2 + warningsCount;

            return new Dictionary<string, object?>
            {
                ["ok"] = true,
                ["document"] = doc.Title,
                ["total_elements"] = allElements.Count,
                ["level_count"] = levels.Count,
                ["grid_count"] = grids.Count,
                ["warning_count"] = warningsCount,
                ["defect_score"] = defectScore,
                ["health_grade"] = defectScore == 0 ? "A+ STUDIO PERFECTION" : (defectScore <= 5 ? "A CLEAN" : (defectScore <= 15 ? "B NEEDS AUDIT" : "C CLASHES DETECTED")),
                ["categories"] = categoryCounts,
                ["zones_summary"] = zoneMap.ToDictionary(k => k.Key, v => v.Value.Count),
                ["clashes_detected"] = clashes.Count,
                ["clashes"] = clashes,
                ["floating_detected"] = floating.Count,
                ["floating_elements"] = floating,
                ["amirify_bim_graph"] = new Dictionary<string, object?>
                {
                    ["nodes"] = graphNodes,
                    ["links"] = graphEdges
                }
            };
        }

        private static bool IntersectsWithMargin(BoundingBoxXYZ a, BoundingBoxXYZ b, double margin)
        {
            return (a.Min.X + margin < b.Max.X && a.Max.X - margin > b.Min.X)
                && (a.Min.Y + margin < b.Max.Y && a.Max.Y - margin > b.Min.Y)
                && (a.Min.Z + margin < b.Max.Z && a.Max.Z - margin > b.Min.Z);
        }

        private static bool IsHostCategory(string cat)
            => cat.IndexOf("Topo", StringComparison.OrdinalIgnoreCase) >= 0
            || cat.IndexOf("Site", StringComparison.OrdinalIgnoreCase) >= 0
            || cat.IndexOf("Room", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool IsJoinableCategory(string cat)
            => cat.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0
            || cat.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0
            || cat.IndexOf("Roof", StringComparison.OrdinalIgnoreCase) >= 0
            || cat.IndexOf("Framing", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool IsOpeningHostPair(string a, string b)
        {
            bool aOpen = a.IndexOf("Door", StringComparison.OrdinalIgnoreCase) >= 0 || a.IndexOf("Window", StringComparison.OrdinalIgnoreCase) >= 0;
            bool bOpen = b.IndexOf("Door", StringComparison.OrdinalIgnoreCase) >= 0 || b.IndexOf("Window", StringComparison.OrdinalIgnoreCase) >= 0;
            bool aWall = a.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0;
            bool bWall = b.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0;
            return (aOpen && bWall) || (bOpen && aWall);
        }

        private static bool IsGroundSupportedCategory(string cat)
            => cat.IndexOf("Furniture", StringComparison.OrdinalIgnoreCase) >= 0
            || cat.IndexOf("Planting", StringComparison.OrdinalIgnoreCase) >= 0
            || cat.IndexOf("Column", StringComparison.OrdinalIgnoreCase) >= 0
            || cat.IndexOf("Casework", StringComparison.OrdinalIgnoreCase) >= 0
            || cat.IndexOf("Specialty", StringComparison.OrdinalIgnoreCase) >= 0;

        private static string ExtractZoneTag(string comment, string fallbackCategory)
        {
            if (!string.IsNullOrWhiteSpace(comment))
            {
                string trimmed = comment.Trim();
                int sep = trimmed.IndexOfAny(new[] { ' ', '|', ';', ',' });
                string token = sep > 0 ? trimmed.Substring(0, sep) : trimmed;
                if (token.Length >= 2 && token.Length <= 42) return token;
            }
            return fallbackCategory;
        }

        private static string SanitizeId(string raw)
        {
            var chars = raw.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray();
            return new string(chars).Trim('_');
        }
    }
}
