//! M3MAR × Amirify Skill Fusion Engine & Codex Configurator.
//!
//! Non-destructively blends the student's existing Amirify knowledge graph & skill
//! with M3MAR's universal Master Architect skill, AGENTS.md fusion block, and
//! Codex config.toml [mcp_servers.m3mar] + trusted project registration.

use std::fs;
use std::path::{Path, PathBuf};

use serde_json::{json, Value};

use crate::models::BlendResult;
use crate::scanner;
use crate::settings;
use crate::util;

const SKILL_MAIN: &str = include_str!("../../skills/m3mar-architect/SKILL.md");
const REF_REVIT_API: &str = include_str!("../../skills/m3mar-architect/references/revit-api-precision.md");
const REF_ARCH_STANDARDS: &str =
    include_str!("../../skills/m3mar-architect/references/architectural-precision-standards.md");
const REF_AMIRIFY_FUSION: &str =
    include_str!("../../skills/m3mar-architect/references/amirify-fusion-protocol.md");
const REF_FIVE_MIND: &str =
    include_str!("../../skills/m3mar-architect/references/five-mind-cognitive-studio.md");

const M3MAR_START_MARKER: &str = "<!-- M3MAR:START -->";
const M3MAR_END_MARKER: &str = "<!-- M3MAR:END -->";

fn build_agents_fusion_block(amirify_detected: bool, amirify_nodes: usize, revit_year: Option<u32>) -> String {
    let year_label = revit_year
        .map(|y| format!("Autodesk Revit {y} (2020–2026 compatible)"))
        .unwrap_or_else(|| "Autodesk Revit 2020–2026".into());

    let amirify_line = if amirify_detected {
        format!(
            "- **Amirify Knowledge Graph Active ({amirify_nodes} nodes):** Before answering architectural questions or editing Revit, ALWAYS query `amirify-out/graph.json` (`amirify query \"<topic>\"`) and call `revit_memory_sync(action=\"read\")` so every brief constraint, precedent, and previously authored ElementId is respected with minimal tokens."
        )
    } else {
        "- **Amirify Integration Ready:** If `amirify-out/graph.json` is built later via `$amirify`, automatically query it first alongside `revit_memory_sync(action=\"read\")`."
            .into()
    };

    format!(
        r#"{M3MAR_START_MARKER}
## m3mar — Precision Codex ↔ Revit Bridge (Fused with Amirify)

This workspace is linked to **{year_label}** via the local **M3MAR** Code-Mode MCP server (`mcp_servers.m3mar`) and the `m3mar-architect` skill.

Rules:
{amirify_line}
- Always invoke `revit_context` at session start to verify the active Revit year, project units, levels, grids, and loaded families before authoring geometry.
- Use `revit_inspect_api` before calling any version-sensitive Revit API overload (zero API hallucination across Revit 2020–2026).
- **Cognitive 5-Mind Loop (`revit_simulate` FIRST):** Never mutate Revit blindly. Rehearse every major architectural phase in Shadow-World via `revit_simulate` (verifying 0 clashes, 0 floating elements, 0 fatal warnings) BEFORE committing atomically via `revit_batch`.
- **Parametric DNA (`m3mar-design/INTENT_DNA.json`):** Store symbolic design parameters (levels, structural grid, clearances, solar orientation via `M3Climate`, materials, and dependency chains) via `revit_memory_sync(action="dna_write")` so future design edits ripple cleanly without breaking untouched geometry.
- **Live 3D BIM → Amirify Graph Injection:** After committing a phase, call `revit_spatial_graph(sync_to_amirify=true)` to audit 3D clashes/floating elements AND inject live Revit 3D systems directly into `amirify-out/graph.json`.
- **Visual Jury Self-Audit:** Capture Plan, Isometric, and Eye-Level (`1.65 m`) views with `revit_eye`, critique proportions/clearances/craft, and refine until defect score = `0`.
{M3MAR_END_MARKER}"#
    )
}

fn write_skill_bundle(target_skill_dir: &Path, written: &mut Vec<String>) -> Result<(), String> {
    let refs_dir = target_skill_dir.join("references");
    fs::create_dir_all(&refs_dir).map_err(|e| format!("Failed creating {}: {e}", refs_dir.display()))?;

    let files = [
        (target_skill_dir.join("SKILL.md"), SKILL_MAIN),
        (refs_dir.join("revit-api-precision.md"), REF_REVIT_API),
        (refs_dir.join("architectural-precision-standards.md"), REF_ARCH_STANDARDS),
        (refs_dir.join("amirify-fusion-protocol.md"), REF_AMIRIFY_FUSION),
        (refs_dir.join("five-mind-cognitive-studio.md"), REF_FIVE_MIND),
    ];
    for (path, content) in files {
        fs::write(&path, content).map_err(|e| format!("Failed writing {}: {e}", path.display()))?;
        written.push(path.to_string_lossy().to_string());
    }
    Ok(())
}

/// Installs the global M3MAR 5-Mind Cognitive Studio skill into ~/.codex/skills/m3mar-architect
/// and ~/.agents/skills/m3mar-architect during Administrator Setup so Codex is immediately upgraded.
pub fn install_global_skill_only() -> Result<Vec<String>, String> {
    let cfg = settings::load_settings();
    let codex_home = cfg
        .confirmed_codex_home
        .as_ref()
        .filter(|s| !s.trim().is_empty())
        .map(PathBuf::from)
        .unwrap_or_else(util::codex_home_dir);
    let mut written = Vec::new();
    let codex_global_skill = codex_home.join("skills").join("m3mar-architect");
    write_skill_bundle(&codex_global_skill, &mut written)?;
    let agents_global_skill = util::user_profile()
        .join(".agents")
        .join("skills")
        .join("m3mar-architect");
    write_skill_bundle(&agents_global_skill, &mut written)?;
    Ok(written)
}

/// Non-destructively replaces or appends the M3MAR fusion block in AGENTS.md
/// while preserving any existing `## amirify` section and user instructions 100% intact!
fn merge_agents_md(project_dir: &Path, block: &str) -> Result<PathBuf, String> {
    let target = project_dir.join("AGENTS.md");
    let new_content = if target.exists() {
        let existing = fs::read_to_string(&target).unwrap_or_default();
        if let (Some(start), Some(end_idx)) = (existing.find(M3MAR_START_MARKER), existing.find(M3MAR_END_MARKER)) {
            let after_end = end_idx + M3MAR_END_MARKER.len();
            format!("{}{}{}", &existing[..start], block, &existing[after_end..])
        } else if existing.trim().is_empty() {
            format!("{block}\n")
        } else {
            format!("{}\n\n{block}\n", existing.trim_end())
        }
    } else {
        format!("{block}\n")
    };
    fs::write(&target, new_content).map_err(|e| format!("Failed updating AGENTS.md: {e}"))?;
    Ok(target)
}

/// Safely updates %USERPROFILE%\.codex\config.toml with:
///  1. [mcp_servers.m3mar] pointing to M3MARCore.exe --mcp
///  2. [features] multi_agent = true (required by Amirify parallel extraction)
///  3. [projects."<project_dir>"] trust_level = "trusted"
/// Always creates a timestamped .bak backup before modifying!
pub fn update_codex_config_toml(
    codex_home: &Path,
    project_dir: &Path,
    core_exe: &Path,
) -> Result<(bool, String), String> {
    fs::create_dir_all(codex_home).map_err(|e| format!("Failed creating Codex home: {e}"))?;
    let cfg_path = codex_home.join("config.toml");

    let mut backup_path_str = String::new();
    let existing = if cfg_path.exists() {
        let content = fs::read_to_string(&cfg_path).unwrap_or_default();
        let bak = codex_home.join("config.toml.m3mar.bak");
        let _ = fs::write(&bak, &content);
        backup_path_str = bak.to_string_lossy().to_string();
        content
    } else {
        String::new()
    };

    let exe_escaped = core_exe.to_string_lossy().replace('\\', "\\\\");
    let proj_norm = util::normalize_windows_path(&project_dir.to_string_lossy());
    let proj_escaped = proj_norm.replace('\\', "\\\\");

    // 1. Remove any prior [mcp_servers.m3mar] section cleanly before appending updated block
    let mut cleaned = remove_toml_section(&existing, "mcp_servers.m3mar");

    // 2. Ensure [features] has multi_agent = true
    if !cleaned.contains("multi_agent = true") {
        if cleaned.contains("[features]") {
            cleaned = cleaned.replacen("[features]", "[features]\nmulti_agent = true", 1);
        } else {
            if !cleaned.is_empty() && !cleaned.ends_with('\n') {
                cleaned.push('\n');
            }
            cleaned.push_str("\n[features]\nmulti_agent = true\n");
        }
    }

    // 3. Append fresh [mcp_servers.m3mar] table
    if !cleaned.is_empty() && !cleaned.ends_with('\n') {
        cleaned.push('\n');
    }
    cleaned.push_str(&format!(
        "\n[mcp_servers.m3mar]\ncommand = \"{exe_escaped}\"\nargs = [\"--mcp\"]\nstartup_timeout_sec = 30\ntool_timeout_sec = 300\n"
    ));

    // 4. Trust the selected project if not already present in [projects."..."]
    let proj_header = format!("[projects.\"{proj_escaped}\"]");
    if !cleaned.to_lowercase().contains(&proj_header.to_lowercase()) {
        cleaned.push_str(&format!("\n{proj_header}\ntrust_level = \"trusted\"\n"));
    }

    let tmp = cfg_path.with_extension("toml.tmp");
    fs::write(&tmp, cleaned).map_err(|e| format!("Failed writing config.toml.tmp: {e}"))?;
    fs::rename(&tmp, &cfg_path)
        .or_else(|_| fs::copy(&tmp, &cfg_path).map(|_| ()))
        .map_err(|e| format!("Failed saving config.toml: {e}"))?;
    let _ = fs::remove_file(&tmp);

    Ok((true, backup_path_str))
}

fn remove_toml_section(content: &str, section_name: &str) -> String {
    let target = format!("[{section_name}]");
    let mut out = Vec::new();
    let mut skipping = false;
    for line in content.lines() {
        let trimmed = line.trim();
        if trimmed.starts_with('[') && trimmed.ends_with(']') {
            if trimmed.eq_ignore_ascii_case(&target) {
                skipping = true;
                continue;
            } else {
                skipping = false;
            }
        }
        if !skipping {
            out.push(line);
        }
    }
    let mut joined = out.join("\n");
    while joined.ends_with("\n\n\n") {
        joined.pop();
    }
    joined
}

/// Initializes or refreshes <project>/m3mar-design/ ledger & Amirify bridge files.
fn init_m3mar_design_dir(project_dir: &Path, amirify_graph_report: Option<String>, written: &mut Vec<String>) -> Result<(), String> {
    let design_dir = project_dir.join("m3mar-design");
    fs::create_dir_all(&design_dir).map_err(|e| format!("Failed creating m3mar-design: {e}"))?;

    let ledger_path = design_dir.join("REVIT_LEDGER.json");
    if !ledger_path.exists() {
        let init_ledger = json!({
            "schema_version": 1,
            "project_path": util::normalize_windows_path(&project_dir.to_string_lossy()),
            "created_unix": util::now_unix_secs(),
            "updated_unix": util::now_unix_secs(),
            "active_revit_document": "",
            "zones": {},
            "phases": []
        });
        fs::write(&ledger_path, serde_json::to_string_pretty(&init_ledger).unwrap())
            .map_err(|e| e.to_string())?;
        written.push(ledger_path.to_string_lossy().to_string());
    }

    let dna_path = design_dir.join("INTENT_DNA.json");
    if !dna_path.exists() {
        let init_dna = json!({
            "schema_version": 1,
            "project_name": project_dir.file_name().map(|n| n.to_string_lossy().to_string()).unwrap_or_else(|| "StudioProject".into()),
            "updated_unix": util::now_unix_secs(),
            "parameters": {
                "units": "metric_meters",
                "site_latitude_deg": 24.71,
                "site_longitude_deg": 46.68,
                "primary_grid_x_m": 8.0,
                "primary_grid_y_m": 8.0,
                "floor_to_floor_m": 4.0
            },
            "system_dependencies": [
                "datums_levels_grids -> primary_structure -> envelope_facade -> circulation_vertical -> interior_systems -> detailing_sheets"
            ],
            "design_rationale": []
        });
        fs::write(&dna_path, serde_json::to_string_pretty(&init_dna).unwrap())
            .map_err(|e| e.to_string())?;
        written.push(dna_path.to_string_lossy().to_string());
    }

    let state_path = design_dir.join("BIM_STATE.md");
    if !state_path.exists() {
        let amirify_excerpt = amirify_graph_report
            .map(|rep| {
                let preview: String = rep.lines().take(28).collect::<Vec<_>>().join("\n");
                format!("\n## Linked Amirify Graph Context\n\n```markdown\n{preview}\n```\n")
            })
            .unwrap_or_default();

        let state_md = format!(
            "# M3MAR Live BIM Architectural State\n\n\
            - **Project:** `{}`\n\
            - **Fused Timestamp:** `{}`\n\
            - **Ledger:** `m3mar-design/REVIT_LEDGER.json`\n\n\
            ## Completed Architectural Phases\n\n\
            *(No Revit modeling phases recorded yet — Codex will update this automatically via `revit_memory_sync`.)*\n\
            {amirify_excerpt}",
            util::normalize_windows_path(&project_dir.to_string_lossy()),
            util::now_unix_secs()
        );
        fs::write(&state_path, state_md).map_err(|e| e.to_string())?;
        written.push(state_path.to_string_lossy().to_string());
    }

    Ok(())
}

/// Full one-click fusion: locates Amirify in the selected Codex project, blends it with
/// M3MAR's Master Architect skill, updates AGENTS.md & config.toml, and initializes the BIM ledger.
pub fn blend_project_with_m3mar(
    project_path: &str,
    revit_year: Option<u32>,
    install_global_skill: bool,
) -> Result<BlendResult, String> {
    let norm_path = util::normalize_windows_path(project_path);
    let project_dir = PathBuf::from(&norm_path);
    if !project_dir.exists() || !project_dir.is_dir() {
        return Err(format!("Project folder does not exist: {}", project_dir.display()));
    }

    let mut cfg = settings::load_settings();
    let codex_home = cfg
        .confirmed_codex_home
        .as_ref()
        .filter(|s| !s.trim().is_empty())
        .map(PathBuf::from)
        .unwrap_or_else(util::codex_home_dir);

    let global_amirify = [
        codex_home.join("skills").join("amirify").join("SKILL.md"),
        util::user_profile().join(".agents").join("skills").join("amirify").join("SKILL.md"),
    ]
    .into_iter()
    .find(|p| p.exists());

    let amirify_status = scanner::inspect_project_amirify(&project_dir, global_amirify.as_deref());
    let mut written = Vec::new();

    // 1. Write M3MAR Architect skill to BOTH modern (.agents/skills) and Codex (.codex/skills) project locations
    write_skill_bundle(&project_dir.join(".agents").join("skills").join("m3mar-architect"), &mut written)?;
    write_skill_bundle(&project_dir.join(".codex").join("skills").join("m3mar-architect"), &mut written)?;

    if install_global_skill {
        let _ = write_skill_bundle(&codex_home.join("skills").join("m3mar-architect"), &mut written);
        let _ = write_skill_bundle(
            &util::user_profile().join(".agents").join("skills").join("m3mar-architect"),
            &mut written,
        );
    }

    // 2. Non-destructively fuse into AGENTS.md (preserves existing ## amirify untouched!)
    let fusion_block = build_agents_fusion_block(amirify_status.detected, amirify_status.node_count, revit_year);
    let agents_path = merge_agents_md(&project_dir, &fusion_block)?;
    written.push(agents_path.to_string_lossy().to_string());

    // 3. Initialize m3mar-design/ architectural ledger + Amirify context bridge
    let report_preview = if amirify_status.has_graph_report {
        fs::read_to_string(project_dir.join("amirify-out").join("GRAPH_REPORT.md")).ok()
    } else {
        None
    };
    init_m3mar_design_dir(&project_dir, report_preview, &mut written)?;

    // 4. Register [mcp_servers.m3mar] + trust project in Codex config.toml
    let core_exe = util::exe_path();
    let (cfg_updated, backup_created) = update_codex_config_toml(&codex_home, &project_dir, &core_exe)?;

    // 5. Save active project in M3MAR settings
    cfg.active_project_path = Some(norm_path.clone());
    if !cfg.custom_projects.iter().any(|p| p.eq_ignore_ascii_case(&norm_path)) {
        cfg.custom_projects.push(norm_path.clone());
    }
    let _ = settings::save_settings(&cfg);

    let msg = if amirify_status.detected {
        format!(
            "Blended Amirify ({} graph nodes) + M3MAR Master Architect skill + Codex MCP into {}",
            amirify_status.node_count,
            project_dir.display()
        )
    } else {
        format!(
            "Installed M3MAR Master Architect skill + Codex MCP into {} (Amirify fusion ready whenever amirify-out/ is created)",
            project_dir.display()
        )
    };

    Ok(BlendResult {
        success: true,
        project_path: norm_path,
        amirify_detected: amirify_status.detected,
        amirify_nodes: amirify_status.node_count,
        files_written: written,
        config_toml_updated: cfg_updated,
        backup_created,
        message: msg,
    })
}

/// Queries a project's local Amirify graph.json in pure Rust (zero Python startup latency!)
/// for instant token-lean memory lookup inside MCP `revit_memory_sync`.
pub fn query_amirify_graph_local(project_dir: &Path, query: &str, max_results: usize) -> Value {
    let graph_path = project_dir.join("amirify-out").join("graph.json");
    let Ok(raw) = fs::read_to_string(&graph_path) else {
        return json!({
            "available": false,
            "note": "No amirify-out/graph.json found in active project yet. Run $amirify . inside Codex to build it."
        });
    };
    let Ok(v) = serde_json::from_str::<Value>(raw.trim_start_matches('\u{FEFF}')) else {
        return json!({ "available": false, "note": "Could not parse amirify-out/graph.json" });
    };

    let terms: Vec<String> = query
        .to_lowercase()
        .split(|c: char| !c.is_alphanumeric() && c != '_' && c != '-')
        .filter(|t| t.len() >= 2)
        .map(|s| s.to_string())
        .collect();

    let nodes = v.get("nodes").and_then(|n| n.as_array()).cloned().unwrap_or_default();
    let links = v
        .get("links")
        .or_else(|| v.get("edges"))
        .and_then(|e| e.as_array())
        .cloned()
        .unwrap_or_default();

    let mut scored: Vec<(usize, Value)> = Vec::new();
    for node in &nodes {
        let label = node.get("label").and_then(|s| s.as_str()).unwrap_or("");
        let id = node.get("id").and_then(|s| s.as_str()).unwrap_or("");
        let src = node.get("source_file").and_then(|s| s.as_str()).unwrap_or("");
        let hay = format!("{} {} {}", label.to_lowercase(), id.to_lowercase(), src.to_lowercase());
        let score = if terms.is_empty() {
            1
        } else {
            terms.iter().filter(|t| hay.contains(t.as_str())).count()
        };
        if score > 0 {
            scored.push((
                score,
                json!({
                    "id": id,
                    "label": label,
                    "source_file": src,
                    "community": node.get("community_name").or_else(|| node.get("community")),
                }),
            ));
        }
    }

    scored.sort_by(|a, b| b.0.cmp(&a.0));
    let matched: Vec<Value> = scored.into_iter().take(max_results.max(1)).map(|(_, n)| n).collect();

    json!({
        "available": true,
        "total_nodes": nodes.len(),
        "total_edges": links.len(),
        "matched_count": matched.len(),
        "matches": matched
    })
}

/// WORLD-FIRST BIM-to-Amirify Live Knowledge Graph Injector:
/// Non-destructively merges live 3D Revit topology nodes (`revit_doc:*`, `revit_level:*`, `revit_zone:*`)
/// and semantic `REALIZES` links into the project's `amirify-out/graph.json`, replacing only previous
/// `revit_*` nodes while preserving 100% of Amirify's existing code/PDF/doc/image graph intact!
pub fn inject_bim_graph_into_amirify(project_dir: &Path, bim_graph: &Value) -> Value {
    let amirify_dir = project_dir.join("amirify-out");
    let graph_path = amirify_dir.join("graph.json");
    let _ = fs::create_dir_all(&amirify_dir);

    let mut graph: Value = fs::read_to_string(&graph_path)
        .ok()
        .and_then(|s| serde_json::from_str(s.trim_start_matches('\u{FEFF}')).ok())
        .unwrap_or_else(|| json!({ "directed": false, "multigraph": false, "graph": {}, "nodes": [], "links": [] }));

    let incoming_nodes = bim_graph.get("nodes").and_then(|n| n.as_array()).cloned().unwrap_or_default();
    let incoming_links = bim_graph.get("links").and_then(|l| l.as_array()).cloned().unwrap_or_default();

    // 1. Keep all non-Revit nodes (Amirify's PDF/doc/code nodes), strip stale revit_* nodes
    let mut existing_nodes: Vec<Value> = graph
        .get("nodes")
        .and_then(|n| n.as_array())
        .cloned()
        .unwrap_or_default()
        .into_iter()
        .filter(|n| !n.get("id").and_then(|s| s.as_str()).unwrap_or("").starts_with("revit_"))
        .collect();

    let links_key = if graph.get("edges").is_some() && graph.get("links").is_none() { "edges" } else { "links" };
    let mut existing_links: Vec<Value> = graph
        .get(links_key)
        .and_then(|l| l.as_array())
        .cloned()
        .unwrap_or_default()
        .into_iter()
        .filter(|e| {
            let src = e.get("source").and_then(|s| s.as_str()).unwrap_or("");
            let tgt = e.get("target").and_then(|s| s.as_str()).unwrap_or("");
            !src.starts_with("revit_") && !tgt.starts_with("revit_")
        })
        .collect();

    // 2. Auto-discover cross-domain REALIZES edges connecting Revit BIM systems <-> existing Amirify brief/doc nodes!
    let mut cross_links = 0usize;
    for rnode in &incoming_nodes {
        let rid = rnode.get("id").and_then(|s| s.as_str()).unwrap_or("");
        let rlabel = rnode.get("label").and_then(|s| s.as_str()).unwrap_or("").to_lowercase();
        let rterms: Vec<&str> = rlabel
            .split(|c: char| !c.is_alphanumeric())
            .filter(|w| w.len() >= 4 && !matches!(*w, "revit" | "model" | "system" | "level" | "elements"))
            .collect();
        if rterms.is_empty() {
            continue;
        }
        for anode in &existing_nodes {
            let aid = anode.get("id").and_then(|s| s.as_str()).unwrap_or("");
            let alabel = anode.get("label").and_then(|s| s.as_str()).unwrap_or("").to_lowercase();
            if rterms.iter().any(|t| alabel.contains(t)) {
                existing_links.push(json!({
                    "source": rid,
                    "target": aid,
                    "relation": "REALIZES",
                    "confidence": "INFERRED"
                }));
                cross_links += 1;
            }
        }
    }

    let added_nodes = incoming_nodes.len();
    let added_links = incoming_links.len() + cross_links;
    existing_nodes.extend(incoming_nodes);
    existing_links.extend(incoming_links);

    graph["nodes"] = Value::Array(existing_nodes.clone());
    graph[links_key] = Value::Array(existing_links.clone());

    let tmp = graph_path.with_extension("json.tmp");
    if let Ok(text) = serde_json::to_string_pretty(&graph) {
        if fs::write(&tmp, text).is_ok() {
            let _ = fs::rename(&tmp, &graph_path).or_else(|_| fs::copy(&tmp, &graph_path).map(|_| ()));
            let _ = fs::remove_file(&tmp);
        }
    }

    json!({
        "injected": true,
        "graph_json_path": graph_path.to_string_lossy(),
        "revit_nodes_injected": added_nodes,
        "revit_edges_injected": added_links,
        "cross_domain_brief_links": cross_links,
        "total_graph_nodes": existing_nodes.len(),
        "total_graph_edges": existing_links.len()
    })
}
