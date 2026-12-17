use std::env;
use std::path::PathBuf;
use std::process::Command;

fn main() {
    println!("cargo:rerun-if-changed=core.rc");
    println!("cargo:rerun-if-changed=../assets/m3mar.ico");
    println!("cargo:rerun-if-changed=../assets/m3mar-active.ico");
    println!("cargo:rerun-if-env-changed=M3MAR_NO_RES");

    if env::var_os("M3MAR_NO_RES").is_some() {
        return;
    }

    let target_env = env::var("CARGO_CFG_TARGET_ENV").unwrap_or_default();
    let out_dir = PathBuf::from(env::var("OUT_DIR").unwrap());

    if target_env == "msvc" {
        if let Some(rc) = find_msvc_rc() {
            let res_file = out_dir.join("core.res");
            let ok = Command::new(rc)
                .args(["/nologo", "/fo"])
                .arg(&res_file)
                .arg("core.rc")
                .status()
                .map(|s| s.success())
                .unwrap_or(false);
            if ok {
                println!("cargo:rustc-link-arg-bins={}", res_file.display());
            }
        }
        return;
    }

    // GNU / LLVM-MinGW toolchain
    let res_obj = out_dir.join("core_res.o");
    let windres = env::var("WINDRES").unwrap_or_else(|_| "x86_64-w64-mingw32-windres".into());
    let status = Command::new(&windres)
        .args(["core.rc", "-O", "coff", "-o"])
        .arg(&res_obj)
        .status()
        .unwrap_or_else(|e| panic!("failed to run {windres}: {e} (install llvm-mingw or set WINDRES)"));
    assert!(status.success(), "windres failed");
    println!("cargo:rustc-link-arg-bins={}", res_obj.display());
}

fn find_msvc_rc() -> Option<PathBuf> {
    if Command::new("rc.exe").arg("/?").output().is_ok() {
        return Some(PathBuf::from("rc.exe"));
    }
    let kits = PathBuf::from(r"C:\Program Files (x86)\Windows Kits\10\bin");
    if let Ok(entries) = std::fs::read_dir(&kits) {
        let mut versions: Vec<PathBuf> = entries
            .flatten()
            .map(|e| e.path().join("x64").join("rc.exe"))
            .filter(|p| p.exists())
            .collect();
        versions.sort();
        return versions.pop();
    }
    None
}
