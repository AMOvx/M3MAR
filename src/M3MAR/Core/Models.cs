using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace M3MAR.Core
{
    public sealed class DotNetRequirement
    {
        [JsonPropertyName("runtime_id")] public string RuntimeId { get; set; } = "";
        [JsonPropertyName("display_name")] public string DisplayName { get; set; } = "";
        [JsonPropertyName("installed")] public bool Installed { get; set; }
        [JsonPropertyName("installed_version")] public string InstalledVersion { get; set; } = "";
        [JsonPropertyName("direct_download_url")] public string DirectDownloadUrl { get; set; } = "";
        [JsonPropertyName("official_page_url")] public string OfficialPageUrl { get; set; } = "";
        [JsonPropertyName("required_by_years")] public List<int> RequiredByYears { get; set; } = new();
    }

    public sealed class RevitInstallation
    {
        [JsonPropertyName("year")] public int Year { get; set; }
        [JsonPropertyName("display_name")] public string DisplayName { get; set; } = "";
        [JsonPropertyName("install_dir")] public string InstallDir { get; set; } = "";
        [JsonPropertyName("exe_path")] public string ExePath { get; set; } = "";
        [JsonPropertyName("addins_dir")] public string AddinsDir { get; set; } = "";
        [JsonPropertyName("addin_installed")] public bool AddinInstalled { get; set; }
        [JsonPropertyName("required_runtime_id")] public string RequiredRuntimeId { get; set; } = "";
        [JsonPropertyName("required_runtime_name")] public string RequiredRuntimeName { get; set; } = "";
        [JsonPropertyName("runtime_installed")] public bool RuntimeInstalled { get; set; }
        [JsonPropertyName("is_running")] public bool IsRunning { get; set; }
        [JsonPropertyName("terrain_api")] public string TerrainApi { get; set; } = "";
    }

    public sealed class CodexInstallation
    {
        [JsonPropertyName("detected")] public bool Detected { get; set; }
        [JsonPropertyName("codex_home")] public string CodexHome { get; set; } = "";
        [JsonPropertyName("config_toml_path")] public string ConfigTomlPath { get; set; } = "";
        [JsonPropertyName("config_exists")] public bool ConfigExists { get; set; }
        [JsonPropertyName("executable_path")] public string ExecutablePath { get; set; } = "";
        [JsonPropertyName("mcp_registered")] public bool McpRegistered { get; set; }
        [JsonPropertyName("multi_agent_enabled")] public bool MultiAgentEnabled { get; set; }
        [JsonPropertyName("global_amirify_installed")] public bool GlobalAmirifyInstalled { get; set; }
        [JsonPropertyName("global_m3mar_skill_installed")] public bool GlobalM3marSkillInstalled { get; set; }
        [JsonPropertyName("total_sessions_scanned")] public int TotalSessionsScanned { get; set; }
    }

    public sealed class AmirifyProjectStatus
    {
        [JsonPropertyName("detected")] public bool Detected { get; set; }
        [JsonPropertyName("has_graph_json")] public bool HasGraphJson { get; set; }
        [JsonPropertyName("graph_json_path")] public string GraphJsonPath { get; set; } = "";
        [JsonPropertyName("has_graph_report")] public bool HasGraphReport { get; set; }
        [JsonPropertyName("node_count")] public int NodeCount { get; set; }
        [JsonPropertyName("edge_count")] public int EdgeCount { get; set; }
        [JsonPropertyName("skill_location")] public string SkillLocation { get; set; } = "";
        [JsonPropertyName("agents_md_has_amirify")] public bool AgentsMdHasAmirify { get; set; }
        [JsonPropertyName("has_codex_hook")] public bool HasCodexHook { get; set; }
    }

    public sealed class CodexProjectInfo
    {
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("path")] public string Path { get; set; } = "";
        [JsonPropertyName("exists")] public bool Exists { get; set; }
        [JsonPropertyName("source")] public string Source { get; set; } = "";
        [JsonPropertyName("session_count")] public int SessionCount { get; set; }
        [JsonPropertyName("last_active_unix")] public long LastActiveUnix { get; set; }
        [JsonPropertyName("last_prompt_preview")] public string LastPromptPreview { get; set; } = "";
        [JsonPropertyName("trusted_in_codex")] public bool TrustedInCodex { get; set; }
        [JsonPropertyName("amirify")] public AmirifyProjectStatus Amirify { get; set; } = new();
        [JsonPropertyName("m3mar_blended")] public bool M3marBlended { get; set; }
        [JsonPropertyName("m3mar_ledger_elements")] public int M3marLedgerElements { get; set; }
        [JsonPropertyName("has_rvt_files")] public bool HasRvtFiles { get; set; }
    }

    public sealed class LiveRevitSession
    {
        [JsonPropertyName("pid")] public int Pid { get; set; }
        [JsonPropertyName("revit_year")] public int RevitYear { get; set; }
        [JsonPropertyName("pipe_name")] public string PipeName { get; set; } = "";
        [JsonPropertyName("active_document")] public string ActiveDocument { get; set; } = "";
        [JsonPropertyName("document_path")] public string DocumentPath { get; set; } = "";
        [JsonPropertyName("display_units")] public string DisplayUnits { get; set; } = "";
        [JsonPropertyName("connected")] public bool Connected { get; set; }
        [JsonPropertyName("started_unix")] public long StartedUnix { get; set; }
        [JsonPropertyName("last_heartbeat_unix")] public long LastHeartbeatUnix { get; set; }
    }

    public sealed class M3MarSettings
    {
        [JsonPropertyName("language")] public string Language { get; set; } = "en";
        [JsonPropertyName("start_with_windows")] public bool StartWithWindows { get; set; } = true;
        [JsonPropertyName("stay_in_tray_on_close")] public bool StayInTrayOnClose { get; set; } = true;
        [JsonPropertyName("read_only_shield")] public bool ReadOnlyShield { get; set; }
        [JsonPropertyName("precision_mode")] public string PrecisionMode { get; set; } = "FullArchitect";
        [JsonPropertyName("confirmed_revit_year")] public int? ConfirmedRevitYear { get; set; }
        [JsonPropertyName("confirmed_revit_path")] public string? ConfirmedRevitPath { get; set; }
        [JsonPropertyName("confirmed_codex_home")] public string? ConfirmedCodexHome { get; set; }
        [JsonPropertyName("confirmed_codex_exe")] public string? ConfirmedCodexExe { get; set; }
        [JsonPropertyName("paths_confirmed")] public bool PathsConfirmed { get; set; }
        [JsonPropertyName("active_project_path")] public string? ActiveProjectPath { get; set; }
        [JsonPropertyName("show_advanced")] public bool ShowAdvanced { get; set; }
        [JsonPropertyName("custom_projects")] public List<string> CustomProjects { get; set; } = new();
    }

    public sealed class EnvironmentScan
    {
        [JsonPropertyName("scanned_unix")] public long ScannedUnix { get; set; }
        [JsonPropertyName("revit_installations")] public List<RevitInstallation> RevitInstallations { get; set; } = new();
        [JsonPropertyName("dotnet_requirements")] public List<DotNetRequirement> DotnetRequirements { get; set; } = new();
        [JsonPropertyName("missing_required_runtimes")] public List<DotNetRequirement> MissingRequiredRuntimes { get; set; } = new();
        [JsonPropertyName("runtime_gate_blocked")] public bool RuntimeGateBlocked { get; set; }
        [JsonPropertyName("codex")] public CodexInstallation Codex { get; set; } = new();
        [JsonPropertyName("projects")] public List<CodexProjectInfo> Projects { get; set; } = new();
        [JsonPropertyName("live_revit_sessions")] public List<LiveRevitSession> LiveRevitSessions { get; set; } = new();
        [JsonPropertyName("settings")] public M3MarSettings Settings { get; set; } = new();
    }

    public sealed class BlendResult
    {
        [JsonPropertyName("success")] public bool Success { get; set; }
        [JsonPropertyName("project_path")] public string ProjectPath { get; set; } = "";
        [JsonPropertyName("amirify_detected")] public bool AmirifyDetected { get; set; }
        [JsonPropertyName("amirify_nodes")] public int AmirifyNodes { get; set; }
        [JsonPropertyName("files_written")] public List<string> FilesWritten { get; set; } = new();
        [JsonPropertyName("config_toml_updated")] public bool ConfigTomlUpdated { get; set; }
        [JsonPropertyName("backup_created")] public string BackupCreated { get; set; } = "";
        [JsonPropertyName("message")] public string Message { get; set; } = "";
    }

    public sealed class CheckpointEntry
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("phase")] public string Phase { get; set; } = "";
        [JsonPropertyName("zone")] public string Zone { get; set; } = "";
        [JsonPropertyName("element_count")] public int ElementCount { get; set; }
        [JsonPropertyName("created_unix")] public long CreatedUnix { get; set; }
        [JsonPropertyName("revit_doc")] public string RevitDoc { get; set; } = "";
    }

    public sealed class BridgeTelemetry
    {
        [JsonPropertyName("total_tool_calls")] public long TotalToolCalls { get; set; }
        [JsonPropertyName("total_elements_authored")] public long TotalElementsAuthored { get; set; }
        [JsonPropertyName("estimated_tokens_saved")] public long EstimatedTokensSaved { get; set; }
        [JsonPropertyName("last_tool_name")] public string LastToolName { get; set; } = "";
        [JsonPropertyName("last_elapsed_ms")] public long LastElapsedMs { get; set; }
        [JsonPropertyName("last_call_unix")] public long LastCallUnix { get; set; }
        [JsonPropertyName("last_eye_image_path")] public string LastEyeImagePath { get; set; } = "";
        [JsonPropertyName("checkpoints")] public List<CheckpointEntry> Checkpoints { get; set; } = new();
    }

    public sealed class DaemonStatus
    {
        [JsonPropertyName("daemon_running")] public bool DaemonRunning { get; set; }
        [JsonPropertyName("pid")] public int Pid { get; set; }
        [JsonPropertyName("read_only_shield")] public bool ReadOnlyShield { get; set; }
        [JsonPropertyName("active_project")] public string ActiveProject { get; set; } = "";
        [JsonPropertyName("live_sessions")] public List<LiveRevitSession> LiveSessions { get; set; } = new();
        [JsonPropertyName("telemetry")] public BridgeTelemetry Telemetry { get; set; } = new();
    }
}
