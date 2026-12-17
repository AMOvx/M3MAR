//! Local Windows Named Pipe control daemon (`\\.\pipe\M3MAR.Control`)
//! connecting M3MAR Desktop (C# WPF) <-> M3MARCore (Rust tray daemon).

use std::ptr::{null, null_mut};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::Arc;

use serde_json::{json, Value};
use windows_sys::Win32::Foundation::{CloseHandle, INVALID_HANDLE_VALUE};
use windows_sys::Win32::Security::{
    InitializeSecurityDescriptor, SetSecurityDescriptorDacl, SECURITY_ATTRIBUTES,
    SECURITY_DESCRIPTOR,
};
use windows_sys::Win32::Storage::FileSystem::{FlushFileBuffers, ReadFile, WriteFile, PIPE_ACCESS_DUPLEX};
use windows_sys::Win32::System::Pipes::{
    ConnectNamedPipe, CreateNamedPipeW, DisconnectNamedPipe, PIPE_READMODE_BYTE,
    PIPE_REJECT_REMOTE_CLIENTS, PIPE_TYPE_BYTE, PIPE_UNLIMITED_INSTANCES, PIPE_WAIT,
};

use crate::fusion;
use crate::models::DaemonStatus;
use crate::revit_pipe;
use crate::scanner;
use crate::settings;
use crate::tray::TrayHandle;
use crate::util::{self, wide};

pub const CONTROL_PIPE_NAME: &str = r"\\.\pipe\M3MAR.Control";

pub fn spawn_control_server(stop_flag: Arc<AtomicBool>, tray: Option<TrayHandle>) {
    std::thread::spawn(move || {
        let pipe_w = wide(CONTROL_PIPE_NAME);
        util::write_log_level("INFO", "IPC", &format!("Control Named Pipe server starting on {CONTROL_PIPE_NAME}"));
        while !stop_flag.load(Ordering::SeqCst) {
            unsafe {
                // Allow local standard-user AND elevated processes to connect seamlessly,
                // while PIPE_REJECT_REMOTE_CLIENTS strictly blocks any remote network access.
                let mut sd: SECURITY_DESCRIPTOR = std::mem::zeroed();
                let sd_ok = InitializeSecurityDescriptor(&mut sd as *mut _ as *mut _, 1) != 0
                    && SetSecurityDescriptorDacl(&mut sd as *mut _ as *mut _, 1, null(), 0) != 0;
                let sa = SECURITY_ATTRIBUTES {
                    nLength: std::mem::size_of::<SECURITY_ATTRIBUTES>() as u32,
                    lpSecurityDescriptor: &mut sd as *mut _ as *mut _,
                    bInheritHandle: 0,
                };
                let sa_ptr = if sd_ok { &sa as *const SECURITY_ATTRIBUTES } else { null() };

                let h = CreateNamedPipeW(
                    pipe_w.as_ptr(),
                    PIPE_ACCESS_DUPLEX,
                    PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_WAIT | PIPE_REJECT_REMOTE_CLIENTS,
                    PIPE_UNLIMITED_INSTANCES,
                    65536,
                    65536,
                    0,
                    sa_ptr,
                );
                if h.is_null() || h == INVALID_HANDLE_VALUE {
                    let err = windows_sys::Win32::Foundation::GetLastError();
                    util::write_log_level("ERROR", "IPC", &format!("CreateNamedPipeW failed (Win32 error {err})"));
                    std::thread::sleep(std::time::Duration::from_millis(250));
                    continue;
                }

                let connected = ConnectNamedPipe(h, null_mut()) != 0
                    || windows_sys::Win32::Foundation::GetLastError()
                        == windows_sys::Win32::Foundation::ERROR_PIPE_CONNECTED;

                if !connected {
                    CloseHandle(h);
                    continue;
                }

                if stop_flag.load(Ordering::SeqCst) {
                    DisconnectNamedPipe(h);
                    CloseHandle(h);
                    break;
                }

                let tray_clone = tray.clone();
                let stop_clone = Arc::clone(&stop_flag);
                let handle_raw = h as isize;
                std::thread::spawn(move || {
                    handle_client(handle_raw as *mut core::ffi::c_void, tray_clone, stop_clone);
                });
            }
        }
    });
}

fn handle_client(
    h: *mut core::ffi::c_void,
    tray: Option<TrayHandle>,
    stop_flag: Arc<AtomicBool>,
) {
    let mut buf = [0u8; 65536];
    let mut read_bytes: u32 = 0;
    let ok = unsafe { ReadFile(h, buf.as_mut_ptr(), buf.len() as u32, &mut read_bytes, null_mut()) };
    if ok != 0 && read_bytes > 0 {
        let raw = String::from_utf8_lossy(&buf[..read_bytes as usize]);
        let line = raw.lines().next().unwrap_or("").trim();
        let resp = process_command(line, tray.as_ref(), &stop_flag);
        let mut out = serde_json::to_string(&resp).unwrap_or_else(|_| "{}".into());
        out.push('\n');
        let mut written: u32 = 0;
        unsafe {
            WriteFile(h, out.as_ptr(), out.len() as u32, &mut written, null_mut());
            FlushFileBuffers(h);
        }
    }
    unsafe {
        DisconnectNamedPipe(h);
        CloseHandle(h);
    }
}

fn process_command(raw: &str, tray: Option<&TrayHandle>, stop_flag: &Arc<AtomicBool>) -> Value {
    let Ok(req) = serde_json::from_str::<Value>(raw) else {
        return json!({ "ok": false, "error": "Invalid JSON request" });
    };
    let cmd = req.get("cmd").and_then(|s| s.as_str()).unwrap_or("");
    if cmd != "status" {
        util::write_log_level("INFO", "IPC", &format!("Control command received: {cmd}"));
    }
    match cmd {
        "status" => {
            let cfg = settings::load_settings();
            let sessions = scanner::scan_live_revit_sessions();
            let telemetry = settings::load_telemetry();
            let st = DaemonStatus {
                daemon_running: true,
                pid: std::process::id(),
                read_only_shield: cfg.read_only_shield,
                active_project: cfg.active_project_path.unwrap_or_default(),
                live_sessions: sessions,
                telemetry,
            };
            json!({ "ok": true, "data": st })
        }
        "scan" => {
            let scan = scanner::run_full_scan();
            json!({ "ok": true, "data": scan })
        }
        "blend" => {
            let proj = req.get("project_path").and_then(|s| s.as_str()).unwrap_or("");
            let year = req.get("revit_year").and_then(|y| y.as_u64()).map(|y| y as u32);
            let global = req.get("install_global").and_then(|b| b.as_bool()).unwrap_or(true);
            match fusion::blend_project_with_m3mar(proj, year, global) {
                Ok(res) => json!({ "ok": true, "data": res }),
                Err(e) => json!({ "ok": false, "error": e }),
            }
        }
        "rollback_last" => {
            match revit_pipe::resolve_target_session(None) {
                Ok(s) => match revit_pipe::send_revit_command(
                    &s.pipe_name,
                    "revit_checkpoint",
                    json!({ "action": "rollback_last" }),
                    None,
                ) {
                    Ok(v) => json!({ "ok": true, "data": v }),
                    Err(e) => json!({ "ok": false, "error": e }),
                },
                Err(e) => json!({ "ok": false, "error": e }),
            }
        }
        "set_read_only" => {
            let val = req.get("enabled").and_then(|b| b.as_bool()).unwrap_or(false);
            let mut cfg = settings::load_settings();
            cfg.read_only_shield = val;
            let _ = settings::save_settings(&cfg);
            if let Some(t) = tray {
                let sessions = scanner::scan_live_revit_sessions();
                let active = !sessions.is_empty();
                let tip = format!(
                    "M3MAR · {} · {}",
                    if active { "Revit Linked" } else { "Standby" },
                    if val { "Read-Only Shield ON" } else { "Full Architect Mode" }
                );
                t.update(active, &tip, val);
            }
            json!({ "ok": true, "read_only_shield": val })
        }
        "shutdown" => {
            stop_flag.store(true, Ordering::SeqCst);
            if let Some(t) = tray {
                t.close();
            }
            json!({ "ok": true })
        }
        _ => json!({ "ok": false, "error": format!("Unknown command: {cmd}") }),
    }
}

/// Sends a lightweight shutdown ping to any already-running daemon so it exits cleanly.
pub fn send_control_command(cmd_json: &str) -> Result<String, String> {
    use std::fs::OpenOptions;
    use std::io::{BufRead, BufReader, Write};
    let mut pipe = OpenOptions::new()
        .read(true)
        .write(true)
        .open(CONTROL_PIPE_NAME)
        .map_err(|e| e.to_string())?;
    let mut line = cmd_json.to_string();
    if !line.ends_with('\n') {
        line.push('\n');
    }
    pipe.write_all(line.as_bytes()).map_err(|e| e.to_string())?;
    pipe.flush().map_err(|e| e.to_string())?;
    let mut reader = BufReader::new(pipe);
    let mut resp = String::new();
    reader.read_line(&mut resp).map_err(|e| e.to_string())?;
    Ok(resp)
}
