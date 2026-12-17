//! Strongly-typed shared data models exchanged between M3MARCore (Rust),
//! M3MAR Desktop (C# WPF), and M3MAR.RevitAddin (C# Revit 2020-2026).

use serde::{Deserialize, Serialize};

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct DotNetRequirement {
    pub runtime_id: String,         // "net48" or "net8-desktop"
    pub display_name: String,       // ".NET Framework 4.8" or ".NET 8.0 Desktop Runtime (x64)"
    pub installed: bool,
    pub installed_version: String,  // e.g. "4.8.1 (533320)" or "8.0.15" or "Not Installed"
    pub direct_download_url: String,
    pub official_page_url: String,
    pub required_by_years: Vec<u32>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct RevitInstallation {
    pub year: u32,
    pub display_name: String,
    pub install_dir: String,
    pub exe_path: String,
    pub addins_dir: String,
    pub addin_installed: bool,
    pub required_runtime_id: String,
    pub required_runtime_name: String,
    pub runtime_installed: bool,
    pub is_running: bool,
    pub terrain_api: String,        // "Toposolid + SlabShapeEditor" vs "TopographySurface"
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct CodexInstallation {
    pub detected: bool,
    pub codex_home: String,
    pub config_toml_path: String,
    pub config_exists: bool,
    pub executable_path: String,
    pub mcp_registered: bool,
    pub multi_agent_enabled: bool,
    pub global_amirify_installed: bool,
    pub global_m3mar_skill_installed: bool,
    pub total_sessions_scanned: usize,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct AmirifyProjectStatus {
    pub detected: bool,
    pub has_graph_json: bool,
    pub graph_json_path: String,
    pub has_graph_report: bool,
    pub node_count: usize,
    pub edge_count: usize,
    pub skill_location: String,     // project or global path where Amirify skill was found
    pub agents_md_has_amirify: bool,
    pub has_codex_hook: bool,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct CodexProjectInfo {
    pub name: String,
    pub path: String,
    pub exists: bool,
    pub source: String,             // "config.toml", "sessions", "config+sessions", "custom"
    pub session_count: usize,
    pub last_active_unix: u64,
    pub last_prompt_preview: String,
    pub trusted_in_codex: bool,
    pub amirify: AmirifyProjectStatus,
    pub m3mar_blended: bool,
    pub m3mar_ledger_elements: usize,
    pub has_rvt_files: bool,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct LiveRevitSession {
    pub pid: u32,
    pub revit_year: u32,
    pub pipe_name: String,
    pub active_document: String,
    pub document_path: String,
    pub display_units: String,
    pub connected: bool,
    pub started_unix: u64,
    pub last_heartbeat_unix: u64,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct EnvironmentScan {
    pub scanned_unix: u64,
    pub revit_installations: Vec<RevitInstallation>,
    pub dotnet_requirements: Vec<DotNetRequirement>,
    pub missing_required_runtimes: Vec<DotNetRequirement>,
    pub runtime_gate_blocked: bool,
    pub codex: CodexInstallation,
    pub projects: Vec<CodexProjectInfo>,
    pub live_revit_sessions: Vec<LiveRevitSession>,
    pub settings: M3MarSettings,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct M3MarSettings {
    pub language: String,                   // "en" or "ar"
    pub start_with_windows: bool,
    pub stay_in_tray_on_close: bool,
    pub read_only_shield: bool,
    pub precision_mode: String,             // "StudioSafe" | "FullArchitect" | "MasterAutonomous"
    pub confirmed_revit_year: Option<u32>,
    pub confirmed_revit_path: Option<String>,
    pub confirmed_codex_home: Option<String>,
    pub confirmed_codex_exe: Option<String>,
    pub paths_confirmed: bool,
    pub active_project_path: Option<String>,
    pub show_advanced: bool,
    pub custom_projects: Vec<String>,
}

impl Default for M3MarSettings {
    fn default() -> Self {
        Self {
            language: "en".into(),
            start_with_windows: true,
            stay_in_tray_on_close: true,
            read_only_shield: false,
            precision_mode: "FullArchitect".into(),
            confirmed_revit_year: None,
            confirmed_revit_path: None,
            confirmed_codex_home: None,
            confirmed_codex_exe: None,
            paths_confirmed: false,
            active_project_path: None,
            show_advanced: false,
            custom_projects: Vec::new(),
        }
    }
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct BlendResult {
    pub success: bool,
    pub project_path: String,
    pub amirify_detected: bool,
    pub amirify_nodes: usize,
    pub files_written: Vec<String>,
    pub config_toml_updated: bool,
    pub backup_created: String,
    pub message: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct BridgeTelemetry {
    pub total_tool_calls: u64,
    pub total_elements_authored: u64,
    pub estimated_tokens_saved: u64,
    pub last_tool_name: String,
    pub last_elapsed_ms: u64,
    pub last_call_unix: u64,
    pub last_eye_image_path: String,
    pub checkpoints: Vec<CheckpointEntry>,
}

impl Default for BridgeTelemetry {
    fn default() -> Self {
        Self {
            total_tool_calls: 0,
            total_elements_authored: 0,
            estimated_tokens_saved: 0,
            last_tool_name: String::new(),
            last_elapsed_ms: 0,
            last_call_unix: 0,
            last_eye_image_path: String::new(),
            checkpoints: Vec::new(),
        }
    }
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct CheckpointEntry {
    pub id: String,
    pub phase: String,
    pub zone: String,
    pub element_count: usize,
    pub created_unix: u64,
    pub revit_doc: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct DaemonStatus {
    pub daemon_running: bool,
    pub pid: u32,
    pub read_only_shield: bool,
    pub active_project: String,
    pub live_sessions: Vec<LiveRevitSession>,
    pub telemetry: BridgeTelemetry,
}
