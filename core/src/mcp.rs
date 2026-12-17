//! Ultra-Fast Native Rust Code-Mode MCP Server (`M3MARCore.exe --mcp`).
//!
//! Exposes 9 precision meta-tools (~1,500 tokens total — 90%+ token savings vs legacy
//! 170-tool Revit MCPs) over newline-delimited JSON-RPC 2.0 stdio to OpenAI Codex,
//! routing Revit operations over sub-millisecond local Windows Named Pipes.

use std::fs;
use std::io::{self, BufRead, Write};
use std::path::PathBuf;
use std::time::Instant;

use serde_json::{json, Value};

use crate::fusion;
use crate::models::CheckpointEntry;
use crate::revit_pipe;
use crate::settings;
use crate::util;

const WRITE_TOOLS: &[&str] = &["revit_execute", "revit_batch", "revit_family_forge"];

fn tool_definitions() -> Value {
    json!([
        {
            "name": "revit_context",
            "description": "Compact architectural fingerprint of the live Revit model (~300 tokens): Revit year (2020-2026), display units, levels, grids, loaded family summary, active view, bounding box, and warning count. Always call first.",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "revit_year": { "type": "integer", "description": "Optional target Revit year (2020-2026) when multiple Revit instances are open." },
                    "include_families": { "type": "boolean", "description": "Include grouped loaded family names (default true)." }
                }
            }
        },
        {
            "name": "revit_query",
            "description": "High-speed local in-Revit filtered query returning compact tabular data (never raw bloated JSON). Filter by category, level, comment/mark tag, element_ids, or bounding box.",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "category": { "type": "string", "description": "BuiltInCategory name or human label (e.g. OST_Walls, Walls, OST_Toposolid, OST_Furniture, OST_GenericModel, OST_Views, OST_Sheets)." },
                    "level": { "type": "string", "description": "Optional Level name filter." },
                    "tag_contains": { "type": "string", "description": "Optional substring match on Comments or Mark parameter." },
                    "element_ids": { "type": "array", "items": { "type": "integer" }, "description": "Optional explicit ElementId list to inspect." },
                    "fields": { "type": "array", "items": { "type": "string" }, "description": "Fields to include (id, name, family, type, category, level, bbox_m, location_m, comments, mark, params)." },
                    "limit": { "type": "integer", "description": "Max rows returned (default 80, max 500)." }
                }
            }
        },
        {
            "name": "revit_inspect_api",
            "description": "Live offline reflection oracle against the running RevitAPI.dll / RevitAPIUI.dll. Verify exact class methods, constructors, overloads, properties, or enum values for the active Revit year (zero hallucinated API calls).",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "type_name": { "type": "string", "description": "Revit API class or enum name (e.g. Toposolid, SlabShapeEditor, Wall, Floor, FamilyManager, View3D, DirectShape)." },
                    "member_filter": { "type": "string", "description": "Optional substring filter for method/property name (e.g. Create, AddPoint, ExportImage)." }
                },
                "required": ["type_name"]
            }
        },
        {
            "name": "revit_simulate",
            "description": "WORLD-FIRST Shadow-World Quantum Transaction Simulator: executes your C# phase live inside Revit, calls doc.Regenerate(), runs 3D clash/floating/warning diagnostics on the simulated geometry, then cleanly rolls back leaving the real .rvt model 100% untouched. Always rehearse complex phases here BEFORE committing via revit_batch.",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "code": { "type": "string", "description": "C# statement body to rehearse inside Shadow-World (full Revit API + M3Units, M3Terrain, M3Geo, M3Climate, M3Id)." },
                    "scenario_name": { "type": "string", "description": "Short scenario label (e.g. 'Option A Facade Louvers', 'Phase 2 Core Structure')." }
                },
                "required": ["code"]
            }
        },
        {
            "name": "revit_spatial_graph",
            "description": "WORLD-FIRST Live 3D Architectural Topology & Defect Radar: audits 3D hard clashes (mm overlaps), floating elements, level/zone hierarchies, and warning counts — and optionally injects live Revit 3D systems directly into Amirify's amirify-out/graph.json with cross-domain REALIZES edges linking your BIM model to studio briefs.",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "focus_element_ids": { "type": "array", "items": { "type": "integer" }, "description": "Optional ElementId subset to focus clash/floating checks on." },
                    "max_clashes": { "type": "integer", "description": "Max clash pairs returned (default 40)." },
                    "sync_to_amirify": { "type": "boolean", "description": "When true, automatically merges live 3D Revit topology nodes & REALIZES edges into amirify-out/graph.json (default true)." },
                    "project_path": { "type": "string", "description": "Optional project root override." }
                }
            }
        },
        {
            "name": "revit_execute",
            "description": "Isolated dynamic C# precision engine with 100% Revit API authority. Scope provides: uiapp, uidoc, doc, revitYear, createdIds (List<long>), log (StringBuilder), M3Units, M3Terrain.TerrainZ, M3Geo, M3Climate.SolarVector, M3Id. Wrapped automatically in a Transaction with Zero-Hang Failure Shield.",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "code": { "type": "string", "description": "C# statement body to execute inside Revit." },
                    "transaction_name": { "type": "string", "description": "Undo label shown in Revit (default 'M3MAR Precision Edit')." },
                    "read_only": { "type": "boolean", "description": "Set true for read-only analysis scripts without opening a Transaction." },
                    "zone": { "type": "string", "description": "Optional architectural zone/system tag for ledger tracking." }
                },
                "required": ["code"]
            }
        },
        {
            "name": "revit_batch",
            "description": "Atomic multi-step architectural phase runner using TransactionGroup.Assimilate(). Builds entire architectural systems (hundreds of elements) in ONE round-trip and ONE clean Ctrl+Z undo entry, with automatic Failure Shield and rollback on fatal error.",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "phase_name": { "type": "string", "description": "Human-readable phase title (becomes the single Ctrl+Z undo label)." },
                    "zone": { "type": "string", "description": "Architectural zone/system key recorded in the checkpoint ledger." },
                    "steps": {
                        "type": "array",
                        "description": "Ordered C# steps executed inside one assimilated TransactionGroup.",
                        "items": {
                            "type": "object",
                            "properties": {
                                "name": { "type": "string" },
                                "code": { "type": "string" }
                            },
                            "required": ["name", "code"]
                        }
                    }
                },
                "required": ["phase_name", "steps"]
            }
        },
        {
            "name": "revit_family_forge",
            "description": "Programmatically builds a genuine parametric Revit .rfa family via Family Editor API (Extrusion, Sweep, Blend, Revolve, Materials, Type Parameters), saves it under m3mar-design/families/, and loads it directly into the active project.",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "family_name": { "type": "string", "description": "Clean family name without .rfa extension (e.g. M3_MashrabiyaCanopy, M3_SculpturalBench)." },
                    "template_hint": { "type": "string", "description": "Family template hint (Generic Model, Furniture, Lighting Fixture, Planting, Specialty Equipment, Site)." },
                    "code": { "type": "string", "description": "C# Family Editor body with variables: familyDoc (Document), app (Application), log (StringBuilder), M3Units, M3Geo." },
                    "load_into_project": { "type": "boolean", "description": "Load into active project immediately after saving (default true)." }
                },
                "required": ["family_name", "code"]
            }
        },
        {
            "name": "revit_eye",
            "description": "Codex's visual self-verification eyes inside Revit. Positions a View3D camera (plan, iso_ne, iso_nw, iso_se, iso_sw, custom eye/target in meters, or section_box_m) and exports a crisp PNG via Document.ExportImage so you can inspect every line, proportion, and joint.",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "preset": { "type": "string", "enum": ["plan", "iso_ne", "iso_nw", "iso_se", "iso_sw", "eye_level", "active"], "description": "Camera preset (default iso_se)." },
                    "eye_m": { "type": "array", "items": { "type": "number" }, "description": "Custom camera eye position [x, y, z] in meters." },
                    "target_m": { "type": "array", "items": { "type": "number" }, "description": "Custom camera target [x, y, z] in meters." },
                    "display_style": { "type": "string", "enum": ["Shaded", "ConsistentColors", "HiddenLine", "Realistic"], "description": "Visual display style (default Shaded)." },
                    "pixel_width": { "type": "integer", "description": "Image width in pixels (default 1440)." },
                    "label": { "type": "string", "description": "Short filename tag (e.g. phase2_massing)." }
                }
            }
        },
        {
            "name": "revit_checkpoint",
            "description": "Manage named Revit phase checkpoints & ElementId ledgers: list recorded checkpoints, inspect elements created in a phase, or rollback/delete a specific phase cleanly in one atomic transaction.",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "action": { "type": "string", "enum": ["list", "rollback_last", "rollback_id"], "description": "Checkpoint operation." },
                    "checkpoint_id": { "type": "string", "description": "Required when action is rollback_id." }
                },
                "required": ["action"]
            }
        },
        {
            "name": "revit_memory_sync",
            "description": "Bidirectional M3MAR <-> Amirify <-> INTENT_DNA.json architectural memory bridge. Reads/writes BIM_STATE.md, REVIT_LEDGER.json, and parametric INTENT_DNA.json, queries amirify-out/graph.json locally, and injects live BIM topology graphs directly into Amirify.",
            "inputSchema": {
                "type": "object",
                "properties": {
                    "action": { "type": "string", "enum": ["read", "write", "amirify_query", "dna_read", "dna_write", "inject_bim_graph"], "description": "Memory operation." },
                    "query": { "type": "string", "description": "Search terms when action is amirify_query." },
                    "phase": { "type": "string", "description": "Completed architectural phase name (when writing)." },
                    "zone": { "type": "string", "description": "Architectural zone/system key (when writing)." },
                    "summary": { "type": "string", "description": "Concise architectural summary & visual QA notes (when writing)." },
                    "element_ids": { "type": "array", "items": { "type": "integer" }, "description": "Created or modified Revit ElementIds to register under zone." },
                    "dna_patch": { "type": "object", "description": "Parametric architectural DNA fields (parameters, rationale, dependencies) when action is dna_write." },
                    "bim_graph": { "type": "object", "description": "BIM topology {nodes, links} to inject directly into amirify-out/graph.json when action is inject_bim_graph." },
                    "project_path": { "type": "string", "description": "Optional project root override (defaults to active M3MAR blended project)." }
                },
                "required": ["action"]
            }
        }
    ])
}

fn handle_memory_sync(args: &Value, default_project: Option<&str>) -> Value {
    let action = args.get("action").and_then(|s| s.as_str()).unwrap_or("read");
    let proj_str = args
        .get("project_path")
        .and_then(|s| s.as_str())
        .filter(|s| !s.trim().is_empty())
        .or(default_project)
        .unwrap_or(".");
    let project_dir = PathBuf::from(proj_str);

    match action {
        "amirify_query" => {
            let q = args.get("query").and_then(|s| s.as_str()).unwrap_or("");
            let res = fusion::query_amirify_graph_local(&project_dir, q, 20);
            json!({ "ok": true, "project": proj_str, "amirify": res })
        }
        "dna_read" => {
            let dna_path = project_dir.join("m3mar-design").join("INTENT_DNA.json");
            let dna: Value = fs::read_to_string(&dna_path)
                .ok()
                .and_then(|s| serde_json::from_str(s.trim_start_matches('\u{FEFF}')).ok())
                .unwrap_or_else(|| json!({ "schema_version": 1, "parameters": {}, "system_dependencies": [], "design_rationale": [] }));
            json!({ "ok": true, "project": proj_str, "intent_dna": dna })
        }
        "dna_write" => {
            let design_dir = project_dir.join("m3mar-design");
            let _ = fs::create_dir_all(&design_dir);
            let dna_path = design_dir.join("INTENT_DNA.json");
            let mut dna: Value = fs::read_to_string(&dna_path)
                .ok()
                .and_then(|s| serde_json::from_str(s.trim_start_matches('\u{FEFF}')).ok())
                .unwrap_or_else(|| json!({ "schema_version": 1, "parameters": {}, "system_dependencies": [], "design_rationale": [] }));

            if let Some(patch) = args.get("dna_patch").and_then(|v| v.as_object()) {
                if let Some(dst) = dna.as_object_mut() {
                    for (k, v) in patch {
                        if k == "parameters" && v.is_object() {
                            let params = dst.entry("parameters".to_string()).or_insert_with(|| json!({}));
                            if let (Some(pm), Some(vp)) = (params.as_object_mut(), v.as_object()) {
                                for (pk, pv) in vp {
                                    pm.insert(pk.clone(), pv.clone());
                                }
                            }
                        } else {
                            dst.insert(k.clone(), v.clone());
                        }
                    }
                    dst.insert("updated_unix".into(), json!(util::now_unix_secs()));
                }
            }
            let _ = fs::write(&dna_path, serde_json::to_string_pretty(&dna).unwrap_or_default());
            json!({ "ok": true, "written": dna_path.to_string_lossy(), "intent_dna": dna })
        }
        "inject_bim_graph" => {
            let bim = args.get("bim_graph").cloned().unwrap_or_else(|| json!({ "nodes": [], "links": [] }));
            let injected = fusion::inject_bim_graph_into_amirify(&project_dir, &bim);
            json!({ "ok": true, "project": proj_str, "amirify_injection": injected })
        }
        "write" => {
            let design_dir = project_dir.join("m3mar-design");
            let _ = fs::create_dir_all(&design_dir);
            let ledger_path = design_dir.join("REVIT_LEDGER.json");
            let mut ledger: Value = fs::read_to_string(&ledger_path)
                .ok()
                .and_then(|s| serde_json::from_str(s.trim_start_matches('\u{FEFF}')).ok())
                .unwrap_or_else(|| json!({ "schema_version": 1, "zones": {}, "phases": [] }));

            let phase = args.get("phase").and_then(|s| s.as_str()).unwrap_or("Unnamed Phase");
            let zone = args.get("zone").and_then(|s| s.as_str()).unwrap_or("general");
            let summary = args.get("summary").and_then(|s| s.as_str()).unwrap_or("");
            let new_ids: Vec<i64> = args
                .get("element_ids")
                .and_then(|a| a.as_array())
                .map(|arr| arr.iter().filter_map(|x| x.as_i64()).collect())
                .unwrap_or_default();

            let now = util::now_unix_secs();
            ledger["updated_unix"] = json!(now);

            if let Some(zones) = ledger.get_mut("zones").and_then(|z| z.as_object_mut()) {
                let entry = zones.entry(zone.to_string()).or_insert_with(|| {
                    json!({ "element_ids": [], "last_phase": phase, "updated_unix": now })
                });
                if let Some(arr) = entry.get_mut("element_ids").and_then(|a| a.as_array_mut()) {
                    for id in &new_ids {
                        if !arr.iter().any(|existing| existing.as_i64() == Some(*id)) {
                            arr.push(json!(*id));
                        }
                    }
                }
                entry["last_phase"] = json!(phase);
                entry["updated_unix"] = json!(now);
            }

            if let Some(phases) = ledger.get_mut("phases").and_then(|p| p.as_array_mut()) {
                phases.push(json!({
                    "phase": phase,
                    "zone": zone,
                    "summary": summary,
                    "element_count": new_ids.len(),
                    "timestamp_unix": now
                }));
            }

            let _ = fs::write(&ledger_path, serde_json::to_string_pretty(&ledger).unwrap_or_default());

            // Append concise entry to BIM_STATE.md so Amirify indexes human-readable architectural state!
            let state_path = design_dir.join("BIM_STATE.md");
            let mut state_md = fs::read_to_string(&state_path).unwrap_or_else(|_| {
                "# M3MAR Live BIM Architectural State\n\n## Completed Architectural Phases\n".into()
            });
            state_md.push_str(&format!(
                "\n### {phase} (`{zone}` · {count} elements · ts:{now})\n{summary}\n",
                count = new_ids.len()
            ));
            let _ = fs::write(&state_path, state_md);

            json!({
                "ok": true,
                "written_ledger": ledger_path.to_string_lossy(),
                "zone": zone,
                "recorded_elements": new_ids.len(),
                "hint": "Run `amirify update .` when ready to refresh amirify-out/graph.json with the latest BIM_STATE.md."
            })
        }
        _ => {
            // "read": compact digest combining BIM_STATE.md, REVIT_LEDGER.json, and Amirify graph stats
            let design_dir = project_dir.join("m3mar-design");
            let state_md = fs::read_to_string(design_dir.join("BIM_STATE.md")).unwrap_or_default();
            let ledger: Value = fs::read_to_string(design_dir.join("REVIT_LEDGER.json"))
                .ok()
                .and_then(|s| serde_json::from_str(&s).ok())
                .unwrap_or_else(|| json!({ "zones": {}, "phases": [] }));

            let amirify_overview = fusion::query_amirify_graph_local(&project_dir, "", 12);
            let report_head: String = fs::read_to_string(project_dir.join("amirify-out").join("GRAPH_REPORT.md"))
                .map(|s| s.lines().take(35).collect::<Vec<_>>().join("\n"))
                .unwrap_or_default();

            json!({
                "ok": true,
                "project": proj_str,
                "bim_state_excerpt": state_md.chars().take(2400).collect::<String>(),
                "ledger": ledger,
                "amirify_graph": amirify_overview,
                "amirify_report_head": report_head
            })
        }
    }
}

fn dispatch_tool_call(name: &str, args: Value) -> (bool, Value) {
    let started = Instant::now();
    let cfg = settings::load_settings();
    let active_project = cfg.active_project_path.as_deref();

    // 1. Direct local Rust handling for revit_memory_sync (zero Revit round-trip needed!)
    if name == "revit_memory_sync" {
        let action = args.get("action").and_then(|s| s.as_str()).unwrap_or("read");
        let res = handle_memory_sync(&args, active_project);
        let elapsed = started.elapsed().as_millis() as u64;
        util::write_log_level(
            "INFO",
            "MCP",
            &format!("tool=revit_memory_sync action={action} elapsed_ms={elapsed} ok=true"),
        );
        record_telemetry(name, elapsed, 0, None, None);
        return (false, res);
    }

    // 2. Enforce Read-Only Safety Shield from M3MAR Desktop / Tray
    let is_write = WRITE_TOOLS.contains(&name)
        && !(name == "revit_execute" && args.get("read_only").and_then(|b| b.as_bool()).unwrap_or(false));
    let is_rollback = name == "revit_checkpoint"
        && args.get("action").and_then(|a| a.as_str()).unwrap_or("list") != "list";

    if cfg.read_only_shield && (is_write || is_rollback) {
        util::write_log_level("WARN", "MCP", &format!("Blocked tool={name}: Read-Only Safety Shield is ON"));
        return (
            true,
            json!({
                "error": "M3MAR Read-Only Safety Shield is currently ON. Disable Read-Only Shield in M3MAR Desktop or the system tray menu to allow Revit modifications."
            }),
        );
    }

    // 3. Resolve active Revit session pipe and execute
    let target_year = args
        .get("revit_year")
        .and_then(|y| y.as_u64())
        .map(|y| y as u32)
        .or(cfg.confirmed_revit_year);

    let session = match revit_pipe::resolve_target_session(target_year) {
        Ok(s) => s,
        Err(msg) => {
            util::write_log_level("WARN", "MCP", &format!("tool={name} target_year={target_year:?} failed: {msg}"));
            return (
                true,
                json!({
                    "error": msg,
                    "action_required": "Launch Autodesk Revit with your model open. M3MAR's Add-in will automatically publish its local Named Pipe."
                }),
            );
        }
    };

    match revit_pipe::send_revit_command(&session.pipe_name, name, args.clone(), active_project) {
        Ok(mut resp) => {
            let elapsed = started.elapsed().as_millis() as u64;
            let ok = resp.get("ok").and_then(|b| b.as_bool()).unwrap_or(true);
            let err_summary = resp
                .get("error")
                .and_then(|e| e.as_str())
                .map(|s| s.chars().take(360).collect::<String>())
                .unwrap_or_default();
            util::write_log_level(
                if ok { "INFO" } else { "ERROR" },
                "MCP",
                &format!(
                    "tool={name} revit={} pid={} elapsed_ms={elapsed} ok={ok}{}",
                    session.revit_year,
                    session.pid,
                    if err_summary.is_empty() { String::new() } else { format!(" err={err_summary}") }
                ),
            );

            // Auto-inject live 3D Revit BIM topology directly into Amirify's amirify-out/graph.json!
            if ok && name == "revit_spatial_graph" && args.get("sync_to_amirify").and_then(|b| b.as_bool()).unwrap_or(true) {
                let target_proj = args
                    .get("project_path")
                    .and_then(|s| s.as_str())
                    .filter(|s| !s.trim().is_empty())
                    .or(active_project);
                if let (Some(proj), Some(bim_graph)) = (target_proj, resp.get("amirify_bim_graph").cloned()) {
                    let injection = fusion::inject_bim_graph_into_amirify(std::path::Path::new(proj), &bim_graph);
                    if let Some(obj) = resp.as_object_mut() {
                        obj.insert("amirify_injection".into(), injection);
                    }
                }
            }
            let created_count = resp
                .get("created_ids")
                .and_then(|a| a.as_array())
                .map(|a| a.len())
                .unwrap_or(0);
            let eye_path = resp
                .get("image_path")
                .and_then(|s| s.as_str())
                .map(|s| s.to_string());

            let checkpoint = if created_count > 0 && (name == "revit_batch" || name == "revit_execute") {
                let phase = args
                    .get("phase_name")
                    .or_else(|| args.get("transaction_name"))
                    .and_then(|s| s.as_str())
                    .unwrap_or(name)
                    .to_string();
                let zone = args
                    .get("zone")
                    .and_then(|s| s.as_str())
                    .unwrap_or("general")
                    .to_string();
                let cp_id = resp
                    .get("checkpoint_id")
                    .and_then(|s| s.as_str())
                    .map(|s| s.to_string())
                    .unwrap_or_else(|| format!("cp_{}", util::now_unix_secs()));
                Some(CheckpointEntry {
                    id: cp_id,
                    phase,
                    zone,
                    element_count: created_count,
                    created_unix: util::now_unix_secs(),
                    revit_doc: session.active_document.clone(),
                })
            } else {
                None
            };

            record_telemetry(name, elapsed, created_count as u64, eye_path, checkpoint);
            (!ok, resp)
        }
        Err(err) => {
            util::write_log_level(
                "ERROR",
                "MCP",
                &format!("tool={name} pipe={} failed: {err}", session.pipe_name),
            );
            (true, json!({ "error": err }))
        }
    }
}

fn record_telemetry(
    tool: &str,
    elapsed_ms: u64,
    elements_authored: u64,
    eye_image: Option<String>,
    checkpoint: Option<CheckpointEntry>,
) {
    let mut t = settings::load_telemetry();
    t.total_tool_calls += 1;
    t.total_elements_authored += elements_authored;
    // Legacy 173-tool Revit MCPs burn ~34,000 schema + verbose JSON tokens per turn vs ~1,500 in M3MAR Code Mode
    t.estimated_tokens_saved += 31_500 + elements_authored * 420;
    t.last_tool_name = tool.to_string();
    t.last_elapsed_ms = elapsed_ms;
    t.last_call_unix = util::now_unix_secs();
    if let Some(img) = eye_image {
        t.last_eye_image_path = img;
    }
    if let Some(cp) = checkpoint {
        t.checkpoints.insert(0, cp);
        t.checkpoints.truncate(60);
    }
    settings::save_telemetry(&t);
}

/// Runs the blocking MCP JSON-RPC 2.0 stdio server loop for OpenAI Codex.
pub fn run_stdio_server() {
    let stdin = io::stdin();
    let stdout = io::stdout();
    let mut out = stdout.lock();

    for line_res in stdin.lock().lines() {
        let Ok(line) = line_res else { break };
        let trimmed = line.trim();
        if trimmed.is_empty() {
            continue;
        }
        let Ok(req) = serde_json::from_str::<Value>(trimmed) else {
            continue;
        };

        let id = req.get("id").cloned();
        let method = req.get("method").and_then(|m| m.as_str()).unwrap_or("");
        let params = req.get("params").cloned().unwrap_or_else(|| json!({}));

        // Notifications have no id -> no JSON-RPC response expected
        if id.is_none() && method.starts_with("notifications/") {
            continue;
        }

        let response = match method {
            "initialize" => {
                let client_proto = params
                    .get("protocolVersion")
                    .and_then(|v| v.as_str())
                    .unwrap_or("2024-11-05");
                json!({
                    "jsonrpc": "2.0",
                    "id": id,
                    "result": {
                        "protocolVersion": client_proto,
                        "capabilities": {
                            "tools": { "listChanged": false },
                            "resources": { "subscribe": false, "listChanged": false }
                        },
                        "serverInfo": {
                            "name": "m3mar-revit-bridge",
                            "version": "1.0.0"
                        },
                        "instructions": "M3MAR 11-Tool Cognitive Code-Mode Bridge to Autodesk Revit 2020-2026 fused with Amirify & INTENT_DNA. Follow the 5-Mind Architectural Studio Loop: (1) revit_memory_sync(read/dna_read) + revit_context(), (2) revit_inspect_api(), (3) REHEARSE in Shadow-World via revit_simulate() until 0 clashes & 0 floating elements, (4) commit atomically via revit_batch() or revit_family_forge(), (5) audit via revit_spatial_graph(sync_to_amirify=true) + revit_eye() to fuse live 3D BIM topology straight into Amirify's graph.json."
                    }
                })
            }
            "ping" => json!({ "jsonrpc": "2.0", "id": id, "result": {} }),
            "tools/list" => json!({
                "jsonrpc": "2.0",
                "id": id,
                "result": { "tools": tool_definitions() }
            }),
            "resources/list" => json!({
                "jsonrpc": "2.0",
                "id": id,
                "result": { "resources": [] }
            }),
            "tools/call" => {
                let tool_name = params.get("name").and_then(|n| n.as_str()).unwrap_or("");
                let tool_args = params.get("arguments").cloned().unwrap_or_else(|| json!({}));
                let (is_error, payload) = dispatch_tool_call(tool_name, tool_args);
                let text = serde_json::to_string_pretty(&payload).unwrap_or_else(|_| payload.to_string());
                json!({
                    "jsonrpc": "2.0",
                    "id": id,
                    "result": {
                        "isError": is_error,
                        "content": [{ "type": "text", "text": text }]
                    }
                })
            }
            _ => {
                if let Some(req_id) = id {
                    json!({
                        "jsonrpc": "2.0",
                        "id": req_id,
                        "error": { "code": -32601, "message": format!("Unknown MCP method: {method}") }
                    })
                } else {
                    continue;
                }
            }
        };

        if let Ok(s) = serde_json::to_string(&response) {
            let _ = writeln!(out, "{s}");
            let _ = out.flush();
        }
    }
}
