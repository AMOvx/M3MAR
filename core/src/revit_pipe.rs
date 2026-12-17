//! Sub-millisecond Windows Named Pipe client connecting M3MARCore (Rust)
//! directly to live M3MAR.RevitAddin (C#) instances running inside Revit 2020-2026.

use std::fs::OpenOptions;
use std::io::{BufRead, BufReader, Write};
use std::time::Duration;

use serde_json::{json, Value};

use crate::models::LiveRevitSession;
use crate::scanner;

/// Picks the best live Revit session (matching optional target_year or newest active session).
pub fn resolve_target_session(target_year: Option<u32>) -> Result<LiveRevitSession, String> {
    let sessions = scanner::scan_live_revit_sessions();
    if sessions.is_empty() {
        return Err(
            "No live Autodesk Revit instance with the M3MAR Add-in is currently running. \
             Open Autodesk Revit (2020–2026) and verify the M3MAR Bridge is deployed in the M3MAR Desktop app."
                .into(),
        );
    }
    if let Some(y) = target_year {
        if let Some(found) = sessions.iter().find(|s| s.revit_year == y) {
            return Ok(found.clone());
        }
    }
    Ok(sessions[0].clone())
}

/// Sends a single line-delimited JSON command over a local Windows Named Pipe to Revit
/// and returns the structured JSON response from the ExternalEvent handler.
pub fn send_revit_command(
    pipe_name: &str,
    tool: &str,
    arguments: Value,
    active_project: Option<&str>,
) -> Result<Value, String> {
    let payload = json!({
        "id": format!("req_{}", crate::util::now_unix_secs()),
        "tool": tool,
        "arguments": arguments,
        "project_path": active_project.unwrap_or(""),
    });
    let mut serialized = serde_json::to_string(&payload).map_err(|e| e.to_string())?;
    serialized.push('\n');

    // Retry briefly if Revit is mid-ExternalEvent on the same pipe instance
    let mut last_err = String::new();
    for attempt in 0..8 {
        match OpenOptions::new().read(true).write(true).open(pipe_name) {
            Ok(mut pipe) => {
                pipe.write_all(serialized.as_bytes())
                    .map_err(|e| format!("Named pipe write failed: {e}"))?;
                pipe.flush().map_err(|e| format!("Named pipe flush failed: {e}"))?;

                let mut reader = BufReader::new(pipe);
                let mut line = String::new();
                reader
                    .read_line(&mut line)
                    .map_err(|e| format!("Named pipe read failed: {e}"))?;

                if line.trim().is_empty() {
                    return Err("Revit closed the bridge pipe before returning a response.".into());
                }
                let resp: Value = serde_json::from_str(line.trim())
                    .map_err(|e| format!("Invalid JSON from Revit bridge: {e}"))?;
                return Ok(resp);
            }
            Err(e) => {
                last_err = e.to_string();
                if attempt == 0 || attempt == 7 {
                    crate::util::write_log_level(
                        "WARN",
                        "PIPE",
                        &format!("Connect attempt {}/8 to `{pipe_name}` for tool={tool} failed: {last_err}", attempt + 1),
                    );
                }
                std::thread::sleep(Duration::from_millis(60 * (attempt + 1) as u64));
            }
        }
    }

    Err(format!(
        "Could not connect to Revit Named Pipe `{pipe_name}` after retries ({last_err}). \
         Ensure Revit is not blocked by an open modal dialog."
    ))
}
