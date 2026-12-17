//! M3MARCore.exe — Native Rust Engine for M3MAR (معمار).
//!
//! Modes:
//!   --mcp                       Ultra-fast Code-Mode MCP stdio server for OpenAI Codex
//!   --daemon [--tray]           Local Named Pipe hub + zero-GPU Win32 System Tray shield
//!   --scan                      Prints complete JSON EnvironmentScan (Revit 2020-2026, .NET, Codex, Projects, Amirify)
//!   --blend --project <DIR>     Fuses Amirify + M3MAR Master Architect Skill + Codex MCP non-destructively
//!   --status                    Queries live daemon status JSON (or prints offline fallback)
//!   --set-autostart on|off      Configures Windows startup (HKCU\...\Run\M3MAR)
//!   --stop-daemon               Gracefully stops the running tray daemon

mod fusion;
mod ipc;
mod mcp;
mod models;
mod revit_pipe;
mod scanner;
mod settings;
mod tray;
mod util;

use std::env;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::Arc;
use std::time::Duration;

use serde_json::json;
use windows_sys::Win32::Foundation::{GetLastError, ERROR_ALREADY_EXISTS};
use windows_sys::Win32::System::Threading::CreateMutexW;

struct DaemonTrayCallbacks {
    stop_flag: Arc<AtomicBool>,
    tray_holder: std::sync::Mutex<Option<tray::TrayHandle>>,
}

impl tray::TrayCallbacks for DaemonTrayCallbacks {
    fn on_toggle_shield(&self) {
        let mut cfg = settings::load_settings();
        cfg.read_only_shield = !cfg.read_only_shield;
        let _ = settings::save_settings(&cfg);
        let active = !scanner::scan_live_revit_sessions().is_empty();
        if let Ok(g) = self.tray_holder.lock() {
            if let Some(ref handle) = *g {
                let tip = format!(
                    "M3MAR · {} · {}",
                    if active { "Revit Linked" } else { "Standby" },
                    if cfg.read_only_shield { "Read-Only Shield ON" } else { "Full Architect Mode" }
                );
                handle.update(active, &tip, cfg.read_only_shield);
            }
        }
    }

    fn on_quit(&self) {
        self.stop_flag.store(true, Ordering::SeqCst);
        if let Ok(g) = self.tray_holder.lock() {
            if let Some(ref handle) = *g {
                handle.close();
            }
        }
    }
}

fn run_daemon(with_tray: bool) {
    // Enforce single daemon instance via named Windows mutex
    unsafe {
        let name = util::wide("Local\\M3MAR.CoreDaemon.SingleInstance");
        let _h = CreateMutexW(std::ptr::null(), 1, name.as_ptr());
        if GetLastError() == ERROR_ALREADY_EXISTS {
            return;
        }
    }

    let stop_flag = Arc::new(AtomicBool::new(false));
    let cfg = settings::load_settings();
    util::write_log_level(
        "INFO",
        "DAEMON",
        &format!(
            "Starting M3MARCore daemon (tray={}, read_only={}, exe={})",
            with_tray,
            cfg.read_only_shield,
            util::exe_path().display()
        ),
    );

    if with_tray {
        let callbacks = Arc::new(DaemonTrayCallbacks {
            stop_flag: Arc::clone(&stop_flag),
            tray_holder: std::sync::Mutex::new(None),
        });
        let initial_tip = if cfg.read_only_shield {
            "M3MAR · Standby · Read-Only Shield ON".into()
        } else {
            "M3MAR · Codex ↔ Revit Bridge Ready".into()
        };
        let handle = tray::init(Arc::clone(&callbacks) as Arc<dyn tray::TrayCallbacks>, initial_tip, cfg.read_only_shield);
        if let Ok(mut g) = callbacks.tray_holder.lock() {
            *g = Some(handle.clone());
        }

        ipc::spawn_control_server(Arc::clone(&stop_flag), Some(handle.clone()));

        // Lightweight watcher thread (every 3s) updates tray icon Gold <-> Monochrome as Revit connects/disconnects
        let watch_stop = Arc::clone(&stop_flag);
        let watch_tray = handle.clone();
        std::thread::spawn(move || {
            let mut last_active = false;
            let mut last_ro = cfg.read_only_shield;
            while !watch_stop.load(Ordering::SeqCst) {
                let sessions = scanner::scan_live_revit_sessions();
                let active = !sessions.is_empty();
                let ro = settings::load_settings().read_only_shield;
                if active != last_active || ro != last_ro {
                    util::write_log_level(
                        "INFO",
                        "WATCHER",
                        &format!(
                            "Revit bridge state changed: linked={} sessions={} read_only={}",
                            active,
                            sessions.len(),
                            ro
                        ),
                    );
                    let tip = if active {
                        let s = &sessions[0];
                        format!(
                            "M3MAR · Revit {} ({}){}",
                            s.revit_year,
                            if s.active_document.is_empty() { "Open" } else { &s.active_document },
                            if ro { " · Read-Only" } else { "" }
                        )
                    } else if ro {
                        "M3MAR · Standby · Read-Only Shield ON".into()
                    } else {
                        "M3MAR · Codex ↔ Revit Bridge Ready".into()
                    };
                    watch_tray.update(active, &tip, ro);
                    last_active = active;
                    last_ro = ro;
                }
                std::thread::sleep(Duration::from_secs(3));
            }
        });

        tray::run_loop();
        stop_flag.store(true, Ordering::SeqCst);
    } else {
        ipc::spawn_control_server(Arc::clone(&stop_flag), None);
        while !stop_flag.load(Ordering::SeqCst) {
            std::thread::sleep(Duration::from_millis(500));
        }
    }
}

fn main() {
    let args: Vec<String> = env::args().skip(1).collect();
    if args.is_empty() {
        println!(
            "{}",
            serde_json::to_string_pretty(&scanner::run_full_scan()).unwrap_or_else(|_| "{}".into())
        );
        return;
    }

    match args[0].as_str() {
        "--mcp" => {
            util::write_log_level("INFO", "MCP", &format!("MCP stdio server started (exe={})", util::exe_path().display()));
            mcp::run_stdio_server();
            util::write_log_level("INFO", "MCP", "MCP stdio server closed cleanly");
        }
        "--daemon" => {
            let with_tray = args.iter().any(|a| a == "--tray") || !args.iter().any(|a| a == "--no-tray");
            run_daemon(with_tray);
        }
        "--scan" => {
            let scan = scanner::run_full_scan();
            util::write_log_level(
                "INFO",
                "SCAN",
                &format!(
                    "revit={} live_sessions={} runtime_gate_blocked={} codex_detected={} projects={}",
                    scan.revit_installations.len(),
                    scan.live_revit_sessions.len(),
                    scan.runtime_gate_blocked,
                    scan.codex.detected,
                    scan.projects.len()
                ),
            );
            println!("{}", serde_json::to_string(&scan).unwrap_or_else(|_| "{}".into()));
        }
        "--blend" => {
            let mut project_path = String::new();
            let mut revit_year: Option<u32> = None;
            let mut global = true;
            let mut i = 1;
            while i < args.len() {
                match args[i].as_str() {
                    "--project" if i + 1 < args.len() => {
                        project_path = args[i + 1].clone();
                        i += 2;
                    }
                    "--revit-year" if i + 1 < args.len() => {
                        revit_year = args[i + 1].parse::<u32>().ok();
                        i += 2;
                    }
                    "--no-global" => {
                        global = false;
                        i += 1;
                    }
                    _ => i += 1,
                }
            }
            match fusion::blend_project_with_m3mar(&project_path, revit_year, global) {
                Ok(res) => {
                    util::write_log_level(
                        "INFO",
                        "BLEND",
                        &format!(
                            "Blended project={} revit_year={:?} amirify_detected={} amirify_nodes={} files_written={}",
                            res.project_path,
                            revit_year,
                            res.amirify_detected,
                            res.amirify_nodes,
                            res.files_written.len()
                        ),
                    );
                    println!("{}", serde_json::to_string(&res).unwrap_or_else(|_| "{}".into()));
                }
                Err(e) => {
                    util::write_log_level("ERROR", "BLEND", &format!("Blend failed for project={project_path}: {e}"));
                    println!("{}", json!({ "success": false, "message": e }));
                    std::process::exit(1);
                }
            }
        }
        "--status" => {
            match ipc::send_control_command(r#"{"cmd":"status"}"#) {
                Ok(resp) => print!("{resp}"),
                Err(_) => {
                    let cfg = settings::load_settings();
                    let st = models::DaemonStatus {
                        daemon_running: false,
                        pid: 0,
                        read_only_shield: cfg.read_only_shield,
                        active_project: cfg.active_project_path.unwrap_or_default(),
                        live_sessions: scanner::scan_live_revit_sessions(),
                        telemetry: settings::load_telemetry(),
                    };
                    println!("{}", json!({ "ok": true, "data": st }));
                }
            }
        }
        "--set-autostart" => {
            let enabled = args.get(1).map(|s| s == "on" || s == "true" || s == "1").unwrap_or(false);
            match settings::apply_autostart(enabled) {
                Ok(_) => {
                    let mut cfg = settings::load_settings();
                    cfg.start_with_windows = enabled;
                    let _ = settings::save_settings(&cfg);
                    println!("{}", json!({ "ok": true, "start_with_windows": enabled }));
                }
                Err(e) => {
                    println!("{}", json!({ "ok": false, "error": e }));
                    std::process::exit(1);
                }
            }
        }
        "--stop-daemon" => {
            let _ = ipc::send_control_command(r#"{"cmd":"shutdown"}"#);
            println!("{}", json!({ "ok": true }));
        }
        "--install-global-skill" => {
            match fusion::install_global_skill_only() {
                Ok(files) => {
                    util::write_log_level("INFO", "SKILL", &format!("Installed global m3mar-architect skill ({} files)", files.len()));
                    println!("{}", json!({ "ok": true, "files_written": files }));
                }
                Err(e) => {
                    util::write_log_level("ERROR", "SKILL", &format!("Global skill install failed: {e}"));
                    println!("{}", json!({ "ok": false, "error": e }));
                    std::process::exit(1);
                }
            }
        }
        "--version" => {
            println!("M3MARCore 1.0.0");
        }
        _ => {
            eprintln!("Usage: M3MARCore.exe [--mcp | --daemon [--tray] | --scan | --blend --project <DIR> | --status | --set-autostart on|off | --stop-daemon]");
            std::process::exit(2);
        }
    }
}
