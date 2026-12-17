//! Persistent settings and live bridge telemetry storage under %LOCALAPPDATA%\M3MAR\.

use std::fs;
use std::path::PathBuf;

use crate::models::{BridgeTelemetry, M3MarSettings};
use crate::util;

pub fn settings_path() -> PathBuf {
    util::m3mar_data_dir().join("settings.json")
}

pub fn telemetry_path() -> PathBuf {
    util::m3mar_data_dir().join("bridge_telemetry.json")
}

pub fn load_settings() -> M3MarSettings {
    let path = settings_path();
    let mut cfg: M3MarSettings = fs::read_to_string(&path)
        .ok()
        .and_then(|s| serde_json::from_str(s.trim_start_matches('\u{FEFF}')).ok())
        .unwrap_or_default();

    // Sync actual Windows HKCU Run state so UI toggle never lies
    if path.exists() {
        cfg.start_with_windows = util::is_windows_autostart_enabled();
    }
    cfg
}

pub fn save_settings(cfg: &M3MarSettings) -> Result<(), String> {
    let path = settings_path();
    let json = serde_json::to_string_pretty(cfg).map_err(|e| e.to_string())?;
    let tmp = path.with_extension("json.tmp");
    fs::write(&tmp, json).map_err(|e| e.to_string())?;
    fs::rename(&tmp, &path).or_else(|_| fs::copy(&tmp, &path).map(|_| ())).map_err(|e| e.to_string())?;
    let _ = fs::remove_file(&tmp);
    Ok(())
}

pub fn apply_autostart(enabled: bool) -> Result<(), String> {
    let core_exe = util::exe_path();
    // Prefer M3MAR.exe --startup (GUI subsystem -> zero console flash on Windows login!)
    let cmd = if let Some(dir) = core_exe.parent() {
        let gui = dir.join("M3MAR.exe");
        if gui.exists() {
            format!("\"{}\" --startup", gui.to_string_lossy())
        } else {
            format!("\"{}\" --daemon --tray", core_exe.to_string_lossy())
        }
    } else {
        format!("\"{}\" --daemon --tray", core_exe.to_string_lossy())
    };
    util::set_windows_autostart(enabled, &cmd)
}

pub fn load_telemetry() -> BridgeTelemetry {
    fs::read_to_string(telemetry_path())
        .ok()
        .and_then(|s| serde_json::from_str(&s).ok())
        .unwrap_or_default()
}

pub fn save_telemetry(t: &BridgeTelemetry) {
    if let Ok(json) = serde_json::to_string_pretty(t) {
        let p = telemetry_path();
        let tmp = p.with_extension("json.tmp");
        if fs::write(&tmp, json).is_ok() {
            let _ = fs::rename(&tmp, &p).or_else(|_| fs::copy(&tmp, &p).map(|_| ()));
            let _ = fs::remove_file(&tmp);
        }
    }
}
