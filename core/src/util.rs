//! Windows path, Registry, process, and UTF-16 helpers for M3MARCore.

use std::collections::HashSet;
use std::env;
use std::fs;
use std::path::{Path, PathBuf};
use std::ptr::{null, null_mut};
use std::time::{SystemTime, UNIX_EPOCH};

use windows_sys::Win32::Foundation::{CloseHandle, ERROR_SUCCESS, INVALID_HANDLE_VALUE};
use windows_sys::Win32::System::Diagnostics::ToolHelp::{
    CreateToolhelp32Snapshot, Process32FirstW, Process32NextW, PROCESSENTRY32W, TH32CS_SNAPPROCESS,
};
use windows_sys::Win32::System::Registry::{
    RegCloseKey, RegCreateKeyExW, RegDeleteValueW, RegEnumKeyExW, RegOpenKeyExW, RegQueryValueExW,
    RegSetValueExW, HKEY, HKEY_CURRENT_USER, HKEY_LOCAL_MACHINE, KEY_READ, KEY_WRITE, REG_DWORD,
    REG_OPTION_NON_VOLATILE, REG_SZ,
};
use windows_sys::Win32::System::Threading::{OpenProcess, PROCESS_QUERY_LIMITED_INFORMATION};

pub fn wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain(std::iter::once(0)).collect()
}

pub fn from_wide_buf(buf: &[u16]) -> String {
    let end = buf.iter().position(|&c| c == 0).unwrap_or(buf.len());
    String::from_utf16_lossy(&buf[..end])
}

pub fn exe_path() -> PathBuf {
    env::current_exe().unwrap_or_else(|_| PathBuf::from("M3MARCore.exe"))
}

pub fn user_profile() -> PathBuf {
    env::var_os("USERPROFILE")
        .map(PathBuf::from)
        .unwrap_or_else(|| PathBuf::from("C:\\Users\\Default"))
}

pub fn app_data_roaming() -> PathBuf {
    env::var_os("APPDATA")
        .map(PathBuf::from)
        .unwrap_or_else(|| user_profile().join("AppData").join("Roaming"))
}

pub fn app_data_local() -> PathBuf {
    env::var_os("LOCALAPPDATA")
        .map(PathBuf::from)
        .unwrap_or_else(|| user_profile().join("AppData").join("Local"))
}

pub fn m3mar_data_dir() -> PathBuf {
    let p = app_data_local().join("M3MAR");
    let _ = fs::create_dir_all(&p);
    p
}

pub fn m3mar_sessions_dir() -> PathBuf {
    let p = m3mar_data_dir().join("sessions");
    let _ = fs::create_dir_all(&p);
    p
}

pub fn m3mar_logs_dir() -> PathBuf {
    let p = m3mar_data_dir().join("logs");
    let _ = fs::create_dir_all(&p);
    p
}

#[allow(dead_code)]
pub fn m3mar_snapshots_dir() -> PathBuf {
    let p = m3mar_data_dir().join("snapshots");
    let _ = fs::create_dir_all(&p);
    p
}

pub fn program_data_dir() -> PathBuf {
    env::var_os("ProgramData")
        .or_else(|| env::var_os("ALLUSERSPROFILE"))
        .map(PathBuf::from)
        .unwrap_or_else(|| PathBuf::from(r"C:\ProgramData"))
}

pub fn revit_addins_dir(year: u32) -> PathBuf {
    app_data_roaming()
        .join("Autodesk")
        .join("Revit")
        .join("Addins")
        .join(year.to_string())
}

pub fn revit_addins_dir_all_users(year: u32) -> PathBuf {
    program_data_dir()
        .join("Autodesk")
        .join("Revit")
        .join("Addins")
        .join(year.to_string())
}

pub fn codex_home_dir() -> PathBuf {
    if let Some(custom) = env::var_os("CODEX_HOME") {
        let p = PathBuf::from(custom);
        if !p.as_os_str().is_empty() {
            return p;
        }
    }
    user_profile().join(".codex")
}

pub fn now_unix_secs() -> u64 {
    SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map(|d| d.as_secs())
        .unwrap_or(0)
}

pub fn normalize_windows_path(raw: &str) -> String {
    let trimmed = raw.trim().trim_matches('"');
    let without_verbatim = trimmed.strip_prefix(r"\\?\").unwrap_or(trimmed);
    without_verbatim.replace('/', "\\").trim_end_matches('\\').to_string()
}

pub fn canonical_key(p: &Path) -> String {
    normalize_windows_path(&p.to_string_lossy()).to_lowercase()
}

pub fn reg_read_dword(root: HKEY, subkey: &str, value_name: &str) -> Option<u32> {
    unsafe {
        let mut hkey: HKEY = null_mut();
        let sk = wide(subkey);
        if RegOpenKeyExW(root, sk.as_ptr(), 0, KEY_READ, &mut hkey) != ERROR_SUCCESS {
            return None;
        }
        let vn = wide(value_name);
        let mut val: u32 = 0;
        let mut val_size: u32 = std::mem::size_of::<u32>() as u32;
        let mut reg_type: u32 = 0;
        let rc = RegQueryValueExW(
            hkey,
            vn.as_ptr(),
            null_mut(),
            &mut reg_type,
            &mut val as *mut u32 as *mut u8,
            &mut val_size,
        );
        RegCloseKey(hkey);
        if rc == ERROR_SUCCESS && reg_type == REG_DWORD {
            Some(val)
        } else {
            None
        }
    }
}

pub fn reg_read_string(root: HKEY, subkey: &str, value_name: &str) -> Option<String> {
    unsafe {
        let mut hkey: HKEY = null_mut();
        let sk = wide(subkey);
        if RegOpenKeyExW(root, sk.as_ptr(), 0, KEY_READ, &mut hkey) != ERROR_SUCCESS {
            return None;
        }
        let vn = wide(value_name);
        let mut needed: u32 = 0;
        let mut reg_type: u32 = 0;
        let rc = RegQueryValueExW(
            hkey,
            vn.as_ptr(),
            null_mut(),
            &mut reg_type,
            null_mut(),
            &mut needed,
        );
        if rc != ERROR_SUCCESS || needed == 0 {
            RegCloseKey(hkey);
            return None;
        }
        let mut buf: Vec<u16> = vec![0u16; (needed as usize / 2) + 2];
        let mut actual = (buf.len() * 2) as u32;
        let rc2 = RegQueryValueExW(
            hkey,
            vn.as_ptr(),
            null_mut(),
            &mut reg_type,
            buf.as_mut_ptr() as *mut u8,
            &mut actual,
        );
        RegCloseKey(hkey);
        if rc2 == ERROR_SUCCESS {
            Some(from_wide_buf(&buf))
        } else {
            None
        }
    }
}

pub fn reg_enum_subkeys(root: HKEY, subkey: &str) -> Vec<String> {
    let mut out = Vec::new();
    unsafe {
        let mut hkey: HKEY = null_mut();
        let sk = wide(subkey);
        if RegOpenKeyExW(root, sk.as_ptr(), 0, KEY_READ, &mut hkey) != ERROR_SUCCESS {
            return out;
        }
        let mut idx: u32 = 0;
        loop {
            let mut name_buf = [0u16; 260];
            let mut name_len = name_buf.len() as u32;
            let rc = RegEnumKeyExW(
                hkey,
                idx,
                name_buf.as_mut_ptr(),
                &mut name_len,
                null_mut(),
                null_mut(),
                null_mut(),
                null_mut(),
            );
            if rc != ERROR_SUCCESS {
                break;
            }
            out.push(from_wide_buf(&name_buf[..name_len as usize]));
            idx += 1;
        }
        RegCloseKey(hkey);
    }
    out
}

pub const STARTUP_TASK_NAME: &str = "M3MAR Startup";

fn run_schtasks(args: &[&str]) -> bool {
    use std::os::windows::process::CommandExt;
    use std::process::{Command, Stdio};
    const CREATE_NO_WINDOW: u32 = 0x0800_0000;
    Command::new("schtasks.exe")
        .args(args)
        .stdin(Stdio::null())
        .stdout(Stdio::null())
        .stderr(Stdio::null())
        .creation_flags(CREATE_NO_WINDOW)
        .status()
        .map(|s| s.success())
        .unwrap_or(false)
}

pub fn set_windows_autostart(enabled: bool, command_line: &str) -> Result<(), String> {
    // Prefer elevated Task Scheduler task (/RL HIGHEST /SC ONLOGON) so requireAdministrator M3MAR.exe --startup
    // runs silently at login with ZERO UAC popup and ZERO console flash!
    if enabled {
        let task_ok = run_schtasks(&[
            "/Create",
            "/TN",
            STARTUP_TASK_NAME,
            "/TR",
            command_line,
            "/SC",
            "ONLOGON",
            "/RL",
            "HIGHEST",
            "/F",
        ]);
        if task_ok {
            // Clear legacy HKCU Run entry so Windows never blocks or duplicates startup
            let _ = set_hkcu_run(false, "");
            write_log_level("INFO", "STARTUP", &format!("Enabled elevated Task Scheduler startup ({STARTUP_TASK_NAME}): {command_line}"));
            return Ok(());
        }
        write_log_level("WARN", "STARTUP", "Task Scheduler /Create unavailable; falling back to HKCU Run key");
        return set_hkcu_run(true, command_line);
    } else {
        let _ = run_schtasks(&["/Delete", "/TN", STARTUP_TASK_NAME, "/F"]);
        let _ = set_hkcu_run(false, "");
        write_log_level("INFO", "STARTUP", "Disabled Windows startup (Task Scheduler + HKCU Run cleared)");
        Ok(())
    }
}

fn set_hkcu_run(enabled: bool, command_line: &str) -> Result<(), String> {
    let subkey = r"Software\Microsoft\Windows\CurrentVersion\Run";
    let value_name = "M3MAR";
    unsafe {
        let mut hkey: HKEY = null_mut();
        let sk = wide(subkey);
        let rc = RegCreateKeyExW(
            HKEY_CURRENT_USER,
            sk.as_ptr(),
            0,
            null(),
            REG_OPTION_NON_VOLATILE,
            KEY_WRITE,
            null(),
            &mut hkey,
            null_mut(),
        );
        if rc != ERROR_SUCCESS {
            return Err(format!("Failed to open HKCU Run key (code {rc})"));
        }
        let vn = wide(value_name);
        let res = if enabled {
            let val = wide(command_line);
            let bytes = (val.len() * 2) as u32;
            RegSetValueExW(hkey, vn.as_ptr(), 0, REG_SZ, val.as_ptr() as *const u8, bytes)
        } else {
            let rc_del = RegDeleteValueW(hkey, vn.as_ptr());
            if rc_del == 2 { ERROR_SUCCESS } else { rc_del }
        };
        RegCloseKey(hkey);
        if res == ERROR_SUCCESS {
            Ok(())
        } else {
            Err(format!("Registry Run update failed (code {res})"))
        }
    }
}

pub fn is_windows_autostart_enabled() -> bool {
    if run_schtasks(&["/Query", "/TN", STARTUP_TASK_NAME]) {
        return true;
    }
    reg_read_string(
        HKEY_CURRENT_USER,
        r"Software\Microsoft\Windows\CurrentVersion\Run",
        "M3MAR",
    )
    .map(|v| !v.trim().is_empty())
    .unwrap_or(false)
}

pub fn is_pid_alive(pid: u32) -> bool {
    if pid == 0 {
        return false;
    }
    unsafe {
        let h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, 0, pid);
        if h.is_null() || h == INVALID_HANDLE_VALUE {
            return false;
        }
        CloseHandle(h);
        true
    }
}

pub fn running_revit_pids() -> HashSet<u32> {
    let mut pids = HashSet::new();
    unsafe {
        let snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if snap.is_null() || snap == INVALID_HANDLE_VALUE {
            return pids;
        }
        let mut pe: PROCESSENTRY32W = std::mem::zeroed();
        pe.dwSize = std::mem::size_of::<PROCESSENTRY32W>() as u32;
        if Process32FirstW(snap, &mut pe) != 0 {
            loop {
                let exe = from_wide_buf(&pe.szExeFile);
                if exe.eq_ignore_ascii_case("Revit.exe") {
                    pids.insert(pe.th32ProcessID);
                }
                if Process32NextW(snap, &mut pe) == 0 {
                    break;
                }
            }
        }
        CloseHandle(snap);
    }
    pids
}

#[allow(dead_code)]
pub fn has_hklm_subkey(subkey: &str) -> bool {
    unsafe {
        let mut hkey: HKEY = null_mut();
        let sk = wide(subkey);
        let ok = RegOpenKeyExW(HKEY_LOCAL_MACHINE, sk.as_ptr(), 0, KEY_READ, &mut hkey) == ERROR_SUCCESS;
        if ok {
            RegCloseKey(hkey);
        }
        ok
    }
}

fn utc_iso_timestamp() -> String {
    // Pure stdlib UTC timestamp (YYYY-MM-DDTHH:MM:SSZ) — zero chrono crate needed
    let secs = now_unix_secs();
    let days = (secs / 86400) as i64;
    let rem = secs % 86400;
    let h = rem / 3600;
    let m = (rem % 3600) / 60;
    let s = rem % 60;
    // Howard Hinnant civil-from-days algorithm
    let z = days + 719_468;
    let era = if z >= 0 { z } else { z - 146_096 } / 146_097;
    let doe = (z - era * 146_097) as u64;
    let yoe = (doe - doe / 1460 + doe / 36524 - doe / 146_096) / 365;
    let y = yoe as i64 + era * 400;
    let doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
    let mp = (5 * doy + 2) / 153;
    let d = doy - (153 * mp + 2) / 5 + 1;
    let mo = if mp < 10 { mp + 3 } else { mp - 9 };
    let yr = if mo <= 2 { y + 1 } else { y };
    format!("{yr:04}-{mo:02}-{d:02}T{h:02}:{m:02}:{s:02}Z")
}

pub fn write_log_level(level: &str, component: &str, msg: &str) {
    let logs_dir = m3mar_logs_dir();
    let log_path = logs_dir.join("m3mar-core.log");
    // Auto-rotate at 4 MB so student disk space is always respected
    if let Ok(meta) = fs::metadata(&log_path) {
        if meta.len() > 4 * 1024 * 1024 {
            let prev = logs_dir.join("m3mar-core.prev.log");
            let _ = fs::remove_file(&prev);
            let _ = fs::rename(&log_path, &prev);
        }
    }
    let ts = utc_iso_timestamp();
    let pid = std::process::id();
    let clean_msg = msg.replace('\r', " ").replace('\n', " | ");
    let line = format!("{ts} [{level}] [PID:{pid}] [{component}] {clean_msg}\n");
    if let Ok(mut f) = fs::OpenOptions::new().create(true).append(true).open(log_path) {
        use std::io::Write;
        let _ = f.write_all(line.as_bytes());
    }
}

#[allow(dead_code)]
pub fn write_log(msg: &str) {
    write_log_level("INFO", "CORE", msg);
}
