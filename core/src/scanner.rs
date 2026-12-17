//! Ultra-fast native scanner for:
//!  1. Autodesk Revit 2020-2026 installations + running Revit.exe sessions
//!  2. Required .NET runtimes (.NET Framework 4.8 for 2020-2024; .NET 8.0 Desktop Runtime x64 for 2025-2026)
//!  3. OpenAI Codex CLI / Desktop home, config.toml, executables, MCP state
//!  4. Every Codex project (from config.toml [projects] + sessions/**/*.jsonl) & deep Amirify detection

use std::collections::{BTreeMap, HashMap};
use std::fs;
use std::path::{Path, PathBuf};

use serde_json::Value;
use windows_sys::Win32::System::Registry::HKEY_LOCAL_MACHINE;

use crate::models::{
    AmirifyProjectStatus, CodexInstallation, CodexProjectInfo, DotNetRequirement, EnvironmentScan,
    LiveRevitSession, M3MarSettings, RevitInstallation,
};
use crate::settings;
use crate::util;

pub const NET48_DOWNLOAD_URL: &str =
    "https://dotnet.microsoft.com/en-us/download/dotnet-framework/thank-you/net48-web-installer";
pub const NET48_OFFICIAL_PAGE: &str =
    "https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48";

pub const NET8_DESKTOP_DOWNLOAD_URL: &str =
    "https://dotnet.microsoft.com/en-us/download/dotnet/thank-you/runtime-desktop-8.0.15-windows-x64-installer";
pub const NET8_OFFICIAL_PAGE: &str =
    "https://dotnet.microsoft.com/en-us/download/dotnet/8.0";

/// Checks whether .NET Framework 4.8 (Release >= 528040) is installed via Windows Registry.
pub fn check_net48() -> (bool, String) {
    if let Some(release) = util::reg_read_dword(
        HKEY_LOCAL_MACHINE,
        r"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full",
        "Release",
    ) {
        if release >= 533320 {
            return (true, format!("4.8.1 (Release {release})"));
        }
        if release >= 528040 {
            return (true, format!("4.8 (Release {release})"));
        }
        return (false, format!("4.x Legacy (Release {release}, needs >= 528040)"));
    }
    (false, "Not Installed".into())
}

/// Checks whether .NET 8.0 Windows Desktop Runtime (x64) is installed (required by Revit 2025-2026).
pub fn check_net8_desktop() -> (bool, String) {
    let mut best_ver: Option<String> = None;

    // 1. Direct filesystem probe (fastest & authoritative on Windows x64)
    let shared_dirs = [
        PathBuf::from(r"C:\Program Files\dotnet\shared\Microsoft.WindowsDesktop.App"),
        PathBuf::from(r"C:\Program Files\dotnet\shared\Microsoft.NETCore.App"),
    ];
    for (idx, dir) in shared_dirs.iter().enumerate() {
        if let Ok(entries) = fs::read_dir(dir) {
            let mut versions: Vec<String> = entries
                .flatten()
                .filter_map(|e| {
                    let name = e.file_name().to_string_lossy().to_string();
                    if name.starts_with("8.") && e.path().is_dir() {
                        Some(name)
                    } else {
                        None
                    }
                })
                .collect();
            versions.sort();
            if let Some(latest) = versions.pop() {
                // Prefer WindowsDesktop.App (idx == 0)
                if idx == 0 {
                    return (true, format!("{latest} (Desktop x64)"));
                }
                best_ver = Some(format!("{latest} (Core x64 — Desktop pack recommended)"));
            }
        }
    }

    // 2. Registry probe fallback
    let reg_keys = util::reg_enum_subkeys(
        HKEY_LOCAL_MACHINE,
        r"SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App",
    );
    for k in reg_keys {
        if k.starts_with("8.") {
            return (true, format!("{k} (Desktop x64)"));
        }
    }

    if let Some(v) = best_ver {
        // Core 8.0 exists without WindowsDesktop 8.0 -> mark missing Desktop pack so Revit WPF/UI add-in never fails
        return (false, v);
    }
    (false, "Not Installed".into())
}

/// Discovers Autodesk Revit installations for years 2020..=2026.
pub fn scan_revit_installations(
    cfg: &M3MarSettings,
    net48_ok: bool,
    net8_ok: bool,
    live_sessions: &[LiveRevitSession],
) -> Vec<RevitInstallation> {
    let mut found: BTreeMap<u32, (String, String)> = BTreeMap::new();

    // 1. Standard Program Files scan for Revit 2020..=2026
    for year in 2020..=2026u32 {
        let dir = PathBuf::from(format!(r"C:\Program Files\Autodesk\Revit {year}"));
        let exe = dir.join("Revit.exe");
        if exe.exists() {
            found.insert(
                year,
                (dir.to_string_lossy().to_string(), exe.to_string_lossy().to_string()),
            );
        }
    }

    // 2. Registry scan: HKLM\SOFTWARE\Autodesk\Revit\<Year or Autodesk Revit Year>
    for key in util::reg_enum_subkeys(HKEY_LOCAL_MACHINE, r"SOFTWARE\Autodesk\Revit") {
        if let Some(year) = extract_revit_year(&key) {
            if (2020..=2026).contains(&year) && !found.contains_key(&year) {
                let sub = format!(r"SOFTWARE\Autodesk\Revit\{key}");
                let mut install_dir = util::reg_read_string(HKEY_LOCAL_MACHINE, &sub, "InstallLocation")
                    .or_else(|| util::reg_read_string(HKEY_LOCAL_MACHINE, &sub, "InstallationLocation"))
                    .unwrap_or_default();

                // Check nested subkeys (e.g. REVIT-05:0409)
                if install_dir.is_empty() {
                    for child in util::reg_enum_subkeys(HKEY_LOCAL_MACHINE, &sub) {
                        let csub = format!(r"{sub}\{child}");
                        if let Some(loc) = util::reg_read_string(HKEY_LOCAL_MACHINE, &csub, "InstallationLocation")
                            .or_else(|| util::reg_read_string(HKEY_LOCAL_MACHINE, &csub, "InstallLocation"))
                        {
                            if !loc.trim().is_empty() {
                                install_dir = loc;
                                break;
                            }
                        }
                    }
                }

                let dir = if install_dir.trim().is_empty() {
                    format!(r"C:\Program Files\Autodesk\Revit {year}")
                } else {
                    util::normalize_windows_path(&install_dir)
                };
                let exe = PathBuf::from(&dir).join("Revit.exe");
                if exe.exists() || Path::new(&dir).exists() {
                    found.insert(year, (dir, exe.to_string_lossy().to_string()));
                }
            }
        }
    }

    // 3. Also honor user's manually confirmed custom Revit path (e.g. installed on D:\Autodesk\Revit 2026)
    if let (Some(year), Some(custom_path)) = (cfg.confirmed_revit_year, cfg.confirmed_revit_path.as_ref()) {
        if (2020..=2026).contains(&year) && !custom_path.trim().is_empty() {
            let p = PathBuf::from(custom_path);
            let (dir, exe) = if p.is_file() {
                (
                    p.parent().map(|x| x.to_string_lossy().to_string()).unwrap_or_default(),
                    p.to_string_lossy().to_string(),
                )
            } else {
                (
                    p.to_string_lossy().to_string(),
                    p.join("Revit.exe").to_string_lossy().to_string(),
                )
            };
            if Path::new(&exe).exists() || Path::new(&dir).exists() {
                found.insert(year, (dir, exe));
            }
        }
    }

    let running_pids = util::running_revit_pids();
    let mut results = Vec::new();
    for (year, (install_dir, exe_path)) in found.into_iter().rev() {
        let is_net8 = year >= 2025;
        let all_users_dir = util::revit_addins_dir_all_users(year);
        let per_user_dir = util::revit_addins_dir(year);
        let all_users_manifest = all_users_dir.join("M3MAR.addin");
        let per_user_manifest = per_user_dir.join("M3MAR.addin");
        let addin_installed = all_users_manifest.exists() || per_user_manifest.exists();
        let active_addins_dir = if all_users_manifest.exists() {
            all_users_dir
        } else {
            per_user_dir
        };
        let is_running = live_sessions.iter().any(|s| s.revit_year == year && s.connected)
            || (!running_pids.is_empty() && year == 2026);
        results.push(RevitInstallation {
            year,
            display_name: format!("Autodesk Revit {year}"),
            install_dir,
            exe_path,
            addins_dir: active_addins_dir.to_string_lossy().to_string(),
            addin_installed,
            required_runtime_id: if is_net8 { "net8-desktop".into() } else { "net48".into() },
            required_runtime_name: if is_net8 {
                ".NET 8.0 Desktop Runtime (x64)".into()
            } else {
                ".NET Framework 4.8".into()
            },
            runtime_installed: if is_net8 { net8_ok } else { net48_ok },
            is_running,
            terrain_api: if year >= 2024 {
                "Toposolid + SlabShapeEditor".into()
            } else {
                "TopographySurface".into()
            },
        });
    }
    results
}

fn extract_revit_year(text: &str) -> Option<u32> {
    for year in (2020..=2027u32).rev() {
        if text.contains(&year.to_string()) {
            return Some(year);
        }
    }
    None
}

/// Reads active Revit Named Pipe session heartbeats from %LOCALAPPDATA%\M3MAR\sessions\*.json
/// and prunes any stale sessions whose Revit.exe PID is no longer alive.
pub fn scan_live_revit_sessions() -> Vec<LiveRevitSession> {
    let dir = util::m3mar_sessions_dir();
    let mut sessions = Vec::new();
    let Ok(entries) = fs::read_dir(&dir) else {
        return sessions;
    };
    for entry in entries.flatten() {
        let p = entry.path();
        if p.extension().and_then(|s| s.to_str()) != Some("json") {
            continue;
        }
        if let Ok(raw) = fs::read_to_string(&p) {
            if let Ok(mut s) = serde_json::from_str::<LiveRevitSession>(&raw) {
                if util::is_pid_alive(s.pid) {
                    s.connected = true;
                    sessions.push(s);
                } else {
                    let _ = fs::remove_file(&p);
                }
            }
        }
    }
    sessions.sort_by(|a, b| b.revit_year.cmp(&a.revit_year).then(b.last_heartbeat_unix.cmp(&a.last_heartbeat_unix)));
    sessions
}

fn find_codex_executable(cfg: &M3MarSettings) -> String {
    if let Some(custom) = cfg.confirmed_codex_exe.as_ref() {
        if !custom.trim().is_empty() && Path::new(custom).exists() {
            return custom.clone();
        }
    }
    // 1. Check PATH
    if let Ok(path_env) = std::env::var("PATH") {
        for dir in path_env.split(';') {
            for candidate in ["codex.exe", "codex.cmd", "codex.ps1"] {
                let p = Path::new(dir.trim()).join(candidate);
                if p.exists() {
                    return p.to_string_lossy().to_string();
                }
            }
        }
    }
    // 2. Common Windows install locations (npm global, AppData, WinGet, OpenAI Desktop)
    let up = util::user_profile();
    let roaming = util::app_data_roaming();
    let local = util::app_data_local();
    let candidates = [
        roaming.join("npm").join("codex.cmd"),
        roaming.join("npm").join("codex.exe"),
        local.join("Programs").join("Codex").join("Codex.exe"),
        local.join("Programs").join("OpenAI Codex").join("Codex.exe"),
        local.join("Microsoft").join("WinGet").join("Links").join("codex.exe"),
        up.join(".cargo").join("bin").join("codex.exe"),
    ];
    for c in candidates {
        if c.exists() {
            return c.to_string_lossy().to_string();
        }
    }
    String::new()
}

/// Parses [projects."..."] entries from Codex config.toml without external TOML crates.
fn parse_codex_config_projects(toml_text: &str) -> HashMap<String, bool> {
    let mut projects = HashMap::new();
    let mut current_project: Option<String> = None;

    for raw_line in toml_text.lines() {
        let line = raw_line.trim();
        if line.is_empty() || line.starts_with('#') {
            continue;
        }
        if line.starts_with('[') && line.ends_with(']') {
            let header = &line[1..line.len() - 1].trim();
            if let Some(rest) = header.strip_prefix("projects.") {
                let unquoted = rest
                    .trim()
                    .trim_matches('"')
                    .trim_matches('\'')
                    .replace("\\\\", "\\");
                let norm = util::normalize_windows_path(&unquoted);
                if !norm.is_empty() {
                    projects.entry(norm.clone()).or_insert(false);
                    current_project = Some(norm);
                } else {
                    current_project = None;
                }
            } else {
                current_project = None;
            }
        } else if let Some(ref proj) = current_project {
            if line.starts_with("trust_level") && line.contains("trusted") {
                projects.insert(proj.clone(), true);
            }
        }
    }
    projects
}

struct SessionProjectAgg {
    path: String,
    count: usize,
    last_unix: u64,
    last_prompt: String,
}

fn scan_codex_sessions(codex_home: &Path) -> (usize, HashMap<String, SessionProjectAgg>) {
    let sessions_dir = codex_home.join("sessions");
    let mut by_key: HashMap<String, SessionProjectAgg> = HashMap::new();
    if !sessions_dir.exists() {
        return (0, by_key);
    }

    let mut stack = vec![sessions_dir];
    let mut files = Vec::new();
    while let Some(dir) = stack.pop() {
        if let Ok(entries) = fs::read_dir(&dir) {
            for e in entries.flatten() {
                let p = e.path();
                if p.is_dir() {
                    stack.push(p);
                } else if p.extension().and_then(|s| s.to_str()) == Some("jsonl") {
                    files.push(p);
                }
            }
        }
    }

    let total_files = files.len();
    for file in files {
        let modified_unix = fs::metadata(&file)
            .and_then(|m| m.modified())
            .ok()
            .and_then(|t| t.duration_since(std::time::UNIX_EPOCH).ok())
            .map(|d| d.as_secs())
            .unwrap_or(0);

        // Read only first 32 KB of each rollout file (fast even with 1,000+ sessions!)
        let Ok(raw_bytes) = fs::read(&file) else {
            continue;
        };
        let slice = &raw_bytes[..raw_bytes.len().min(32 * 1024)];
        let text = String::from_utf8_lossy(slice);

        let mut cwd: Option<String> = None;
        let mut prompt_preview = String::new();

        for line in text.lines().take(30) {
            if let Ok(v) = serde_json::from_str::<Value>(line) {
                if cwd.is_none() {
                    let cand = v
                        .get("payload")
                        .and_then(|p| p.get("cwd"))
                        .and_then(|c| c.as_str())
                        .or_else(|| v.get("cwd").and_then(|c| c.as_str()));
                    if let Some(c) = cand {
                        let norm = util::normalize_windows_path(c);
                        if !norm.is_empty() {
                            cwd = Some(norm);
                        }
                    }
                }
                if prompt_preview.is_empty() {
                    // Extract a short user message preview if present
                    let msg = v
                        .get("payload")
                        .and_then(|p| p.get("message"))
                        .and_then(|m| m.as_str())
                        .or_else(|| {
                            if v.get("type").and_then(|t| t.as_str()) == Some("event_msg") {
                                v.get("payload").and_then(|p| p.get("text")).and_then(|m| m.as_str())
                            } else {
                                None
                            }
                        });
                    if let Some(m) = msg {
                        let cleaned = m.trim().replace(['\r', '\n'], " ");
                        if !cleaned.is_empty() && !cleaned.starts_with("<") {
                            prompt_preview = cleaned.chars().take(96).collect();
                        }
                    }
                }
                if cwd.is_some() && !prompt_preview.is_empty() {
                    break;
                }
            }
        }

        if let Some(dir_path) = cwd {
            let key = util::canonical_key(Path::new(&dir_path));
            let entry = by_key.entry(key).or_insert_with(|| SessionProjectAgg {
                path: dir_path.clone(),
                count: 0,
                last_unix: 0,
                last_prompt: String::new(),
            });
            entry.count += 1;
            if modified_unix >= entry.last_unix {
                entry.last_unix = modified_unix;
                if !prompt_preview.is_empty() {
                    entry.last_prompt = prompt_preview;
                }
            }
        }
    }

    (total_files, by_key)
}

/// Deep Amirify detector inside a specific Codex project directory (and global fallback).
pub fn inspect_project_amirify(project_dir: &Path, global_amirify_path: Option<&Path>) -> AmirifyProjectStatus {
    let graph_json = project_dir.join("amirify-out").join("graph.json");
    let graph_report = project_dir.join("amirify-out").join("GRAPH_REPORT.md");
    let has_graph_json = graph_json.exists();
    let has_graph_report = graph_report.exists();

    let (mut nodes, mut edges) = (0usize, 0usize);
    if has_graph_json {
        if let Ok(raw) = fs::read_to_string(&graph_json) {
            if let Ok(v) = serde_json::from_str::<Value>(raw.trim_start_matches('\u{FEFF}')) {
                nodes = v.get("nodes").and_then(|n| n.as_array()).map(|a| a.len()).unwrap_or(0);
                edges = v
                    .get("links")
                    .or_else(|| v.get("edges"))
                    .and_then(|e| e.as_array())
                    .map(|a| a.len())
                    .unwrap_or(0);
            }
        }
    }

    // Check every valid Amirify skill path (project-scoped first, then global)
    let skill_candidates = [
        project_dir.join(".codex").join("skills").join("amirify").join("SKILL.md"),
        project_dir.join(".agents").join("skills").join("amirify").join("SKILL.md"),
        project_dir.join(".claude").join("skills").join("amirify").join("SKILL.md"),
    ];
    let mut skill_location = String::new();
    for c in skill_candidates {
        if c.exists() {
            skill_location = c.to_string_lossy().to_string();
            break;
        }
    }
    if skill_location.is_empty() {
        if let Some(gp) = global_amirify_path {
            skill_location = gp.to_string_lossy().to_string();
        }
    }

    let agents_md = project_dir.join("AGENTS.md");
    let agents_md_has_amirify = fs::read_to_string(&agents_md)
        .map(|s| s.contains("## amirify") || s.contains("amirify-out/"))
        .unwrap_or(false);

    let hooks_json = project_dir.join(".codex").join("hooks.json");
    let has_codex_hook = fs::read_to_string(&hooks_json)
        .map(|s| s.contains("amirify"))
        .unwrap_or(false);

    let detected = has_graph_json
        || has_graph_report
        || agents_md_has_amirify
        || has_codex_hook
        || !skill_location.is_empty();

    AmirifyProjectStatus {
        detected,
        has_graph_json,
        graph_json_path: if has_graph_json {
            graph_json.to_string_lossy().to_string()
        } else {
            String::new()
        },
        has_graph_report,
        node_count: nodes,
        edge_count: edges,
        skill_location,
        agents_md_has_amirify,
        has_codex_hook,
    }
}

fn find_global_amirify_skill(codex_home: &Path) -> Option<PathBuf> {
    let up = util::user_profile();
    let candidates = [
        codex_home.join("skills").join("amirify").join("SKILL.md"),
        up.join(".agents").join("skills").join("amirify").join("SKILL.md"),
        up.join(".claude").join("skills").join("amirify").join("SKILL.md"),
    ];
    candidates.into_iter().find(|p| p.exists())
}

fn count_ledger_elements(project_dir: &Path) -> usize {
    let ledger = project_dir.join("m3mar-design").join("REVIT_LEDGER.json");
    let Ok(raw) = fs::read_to_string(ledger) else {
        return 0;
    };
    let Ok(v) = serde_json::from_str::<Value>(&raw) else {
        return 0;
    };
    v.get("zones")
        .and_then(|z| z.as_object())
        .map(|obj| {
            obj.values()
                .map(|zv| {
                    zv.get("element_ids")
                        .and_then(|arr| arr.as_array())
                        .map(|a| a.len())
                        .unwrap_or(0)
                })
                .sum()
        })
        .unwrap_or(0)
}

fn project_has_rvt(project_dir: &Path) -> bool {
    let Ok(entries) = fs::read_dir(project_dir) else {
        return false;
    };
    for e in entries.flatten().take(120) {
        if let Some(ext) = e.path().extension().and_then(|s| s.to_str()) {
            if ext.eq_ignore_ascii_case("rvt") || ext.eq_ignore_ascii_case("rfa") {
                return true;
            }
        }
    }
    false
}

/// Runs the complete local environment scan (Revit, .NET runtimes, Codex, projects, Amirify, live pipes).
pub fn run_full_scan() -> EnvironmentScan {
    let cfg = settings::load_settings();
    let (net48_ok, net48_ver) = check_net48();
    let (net8_ok, net8_ver) = check_net8_desktop();
    let live_sessions = scan_live_revit_sessions();
    let revit_installations = scan_revit_installations(&cfg, net48_ok, net8_ok, &live_sessions);

    let years_net48: Vec<u32> = revit_installations
        .iter()
        .filter(|r| r.year <= 2024)
        .map(|r| r.year)
        .collect();
    let years_net8: Vec<u32> = revit_installations
        .iter()
        .filter(|r| r.year >= 2025)
        .map(|r| r.year)
        .collect();

    let req_net8 = DotNetRequirement {
        runtime_id: "net8-desktop".into(),
        display_name: ".NET 8.0 Windows Desktop Runtime (x64)".into(),
        installed: net8_ok,
        installed_version: net8_ver,
        direct_download_url: NET8_DESKTOP_DOWNLOAD_URL.into(),
        official_page_url: NET8_OFFICIAL_PAGE.into(),
        required_by_years: years_net8.clone(),
    };
    let req_net48 = DotNetRequirement {
        runtime_id: "net48".into(),
        display_name: ".NET Framework 4.8 Runtime".into(),
        installed: net48_ok,
        installed_version: net48_ver,
        direct_download_url: NET48_DOWNLOAD_URL.into(),
        official_page_url: NET48_OFFICIAL_PAGE.into(),
        required_by_years: years_net48.clone(),
    };

    let dotnet_requirements = vec![req_net8.clone(), req_net48.clone()];
    let mut missing_required_runtimes = Vec::new();
    if !years_net8.is_empty() && !req_net8.installed {
        missing_required_runtimes.push(req_net8);
    }
    if !years_net48.is_empty() && !req_net48.installed {
        missing_required_runtimes.push(req_net48);
    }
    let runtime_gate_blocked = !missing_required_runtimes.is_empty();

    // Codex home & config.toml
    let codex_home = cfg
        .confirmed_codex_home
        .as_ref()
        .filter(|s| !s.trim().is_empty())
        .map(PathBuf::from)
        .unwrap_or_else(util::codex_home_dir);
    let config_toml_path = codex_home.join("config.toml");
    let config_exists = config_toml_path.exists();
    let config_text = fs::read_to_string(&config_toml_path).unwrap_or_default();
    let executable_path = find_codex_executable(&cfg);
    let global_amirify_path = find_global_amirify_skill(&codex_home);
    let global_m3mar_skill = codex_home
        .join("skills")
        .join("m3mar-architect")
        .join("SKILL.md")
        .exists()
        || util::user_profile()
            .join(".agents")
            .join("skills")
            .join("m3mar-architect")
            .join("SKILL.md")
            .exists();

    let (total_sessions, session_projects) = scan_codex_sessions(&codex_home);
    let config_projects = parse_codex_config_projects(&config_text);

    let mcp_registered = config_text.contains("[mcp_servers.m3mar]");
    let multi_agent_enabled = config_text.contains("multi_agent = true");

    let codex = CodexInstallation {
        detected: codex_home.exists() || !executable_path.is_empty(),
        codex_home: codex_home.to_string_lossy().to_string(),
        config_toml_path: config_toml_path.to_string_lossy().to_string(),
        config_exists,
        executable_path,
        mcp_registered,
        multi_agent_enabled,
        global_amirify_installed: global_amirify_path.is_some(),
        global_m3mar_skill_installed: global_m3mar_skill,
        total_sessions_scanned: total_sessions,
    };

    // Merge all Codex projects (config.toml + sessions + custom user projects)
    let mut merged: HashMap<String, CodexProjectInfo> = HashMap::new();

    for (proj_path, trusted) in &config_projects {
        let p = Path::new(proj_path);
        let key = util::canonical_key(p);
        let amirify = inspect_project_amirify(p, global_amirify_path.as_deref());
        let blended = p.join(".agents").join("skills").join("m3mar-architect").join("SKILL.md").exists()
            || p.join(".codex").join("skills").join("m3mar-architect").join("SKILL.md").exists();
        merged.insert(
            key,
            CodexProjectInfo {
                name: p.file_name().map(|n| n.to_string_lossy().to_string()).unwrap_or_else(|| proj_path.clone()),
                path: proj_path.clone(),
                exists: p.exists(),
                source: "config.toml".into(),
                session_count: 0,
                last_active_unix: 0,
                last_prompt_preview: String::new(),
                trusted_in_codex: *trusted,
                amirify,
                m3mar_blended: blended,
                m3mar_ledger_elements: count_ledger_elements(p),
                has_rvt_files: project_has_rvt(p),
            },
        );
    }

    for (key, agg) in session_projects {
        let p = Path::new(&agg.path);
        if let Some(existing) = merged.get_mut(&key) {
            existing.source = "config+sessions".into();
            existing.session_count = agg.count;
            existing.last_active_unix = agg.last_unix;
            existing.last_prompt_preview = agg.last_prompt;
        } else {
            let exists = p.exists();
            let amirify = inspect_project_amirify(p, global_amirify_path.as_deref());
            let blended = p.join(".agents").join("skills").join("m3mar-architect").join("SKILL.md").exists()
                || p.join(".codex").join("skills").join("m3mar-architect").join("SKILL.md").exists();
            let ledger_count = count_ledger_elements(p);
            let has_rvt = project_has_rvt(p);
            let name = p
                .file_name()
                .map(|n| n.to_string_lossy().to_string())
                .unwrap_or_else(|| agg.path.clone());
            merged.insert(
                key,
                CodexProjectInfo {
                    name,
                    path: agg.path,
                    exists,
                    source: "sessions".into(),
                    session_count: agg.count,
                    last_active_unix: agg.last_unix,
                    last_prompt_preview: agg.last_prompt,
                    trusted_in_codex: false,
                    amirify,
                    m3mar_blended: blended,
                    m3mar_ledger_elements: ledger_count,
                    has_rvt_files: has_rvt,
                },
            );
        }
    }

    for custom in &cfg.custom_projects {
        let norm = util::normalize_windows_path(custom);
        if norm.is_empty() {
            continue;
        }
        let p = Path::new(&norm);
        let key = util::canonical_key(p);
        if !merged.contains_key(&key) {
            let exists = p.exists();
            let amirify = inspect_project_amirify(p, global_amirify_path.as_deref());
            let blended = p.join(".agents").join("skills").join("m3mar-architect").join("SKILL.md").exists()
                || p.join(".codex").join("skills").join("m3mar-architect").join("SKILL.md").exists();
            let ledger_count = count_ledger_elements(p);
            let has_rvt = project_has_rvt(p);
            let name = p
                .file_name()
                .map(|n| n.to_string_lossy().to_string())
                .unwrap_or_else(|| norm.clone());
            merged.insert(
                key,
                CodexProjectInfo {
                    name,
                    path: norm,
                    exists,
                    source: "custom".into(),
                    session_count: 0,
                    last_active_unix: util::now_unix_secs(),
                    last_prompt_preview: String::new(),
                    trusted_in_codex: false,
                    amirify,
                    m3mar_blended: blended,
                    m3mar_ledger_elements: ledger_count,
                    has_rvt_files: has_rvt,
                },
            );
        }
    }

    let mut projects: Vec<CodexProjectInfo> = merged.into_values().filter(|p| p.exists).collect();
    // Sort: Amirify-graph projects first, then M3MAR-blended, then most recently active
    projects.sort_by(|a, b| {
        b.amirify
            .has_graph_json
            .cmp(&a.amirify.has_graph_json)
            .then(b.m3mar_blended.cmp(&a.m3mar_blended))
            .then(b.last_active_unix.cmp(&a.last_active_unix))
            .then(b.session_count.cmp(&a.session_count))
            .then(a.name.to_lowercase().cmp(&b.name.to_lowercase()))
    });

    EnvironmentScan {
        scanned_unix: util::now_unix_secs(),
        revit_installations,
        dotnet_requirements,
        missing_required_runtimes,
        runtime_gate_blocked,
        codex,
        projects,
        live_revit_sessions: live_sessions,
        settings: cfg,
    }
}
