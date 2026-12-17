//! Zero-GPU, zero-polling Win32 System Tray shield for M3MARCore.exe.
//!
//! Pure blocking `GetMessageW` loop (~1.5 MB RAM, 0.0% idle CPU, 0% GPU).
//! Swaps dynamically between monochrome standby icon (#1) and active Gold Keystone (#2)
//! whenever an Autodesk Revit instance is linked over Named Pipes.

use std::os::windows::process::CommandExt;
use std::process::Command;
use std::ptr::{null, null_mut};
use std::sync::atomic::{AtomicBool, AtomicIsize, Ordering};
use std::sync::{Arc, Mutex, OnceLock};

use windows_sys::Win32::Foundation::{HWND, LPARAM, LRESULT, POINT, WPARAM};
use windows_sys::Win32::System::LibraryLoader::GetModuleHandleW;
use windows_sys::Win32::UI::Shell::{
    Shell_NotifyIconW, NIF_ICON, NIF_MESSAGE, NIF_TIP, NIM_ADD, NIM_DELETE, NIM_MODIFY,
    NOTIFYICONDATAW,
};
use windows_sys::Win32::UI::WindowsAndMessaging::{
    AppendMenuW, CreatePopupMenu, CreateWindowExW, DefWindowProcW, DestroyIcon, DestroyMenu,
    DispatchMessageW, GetCursorPos, GetMessageW, LoadIconW, LoadImageW, PostMessageW,
    PostQuitMessage, RegisterClassW, SetForegroundWindow, TrackPopupMenu, TranslateMessage,
    CW_USEDEFAULT, HICON, IDI_APPLICATION, IMAGE_ICON, LR_DEFAULTSIZE, LR_LOADFROMFILE, LR_SHARED,
    MF_SEPARATOR, MF_STRING, MSG, TPM_BOTTOMALIGN, TPM_LEFTALIGN, WM_APP, WM_CLOSE, WM_COMMAND,
    WM_DESTROY, WM_LBUTTONDBLCLK, WM_LBUTTONUP, WM_RBUTTONUP, WNDCLASSW, WS_OVERLAPPEDWINDOW,
};

use crate::settings;
use crate::util::{self, wide};

const WM_TRAY_CALLBACK: u32 = WM_APP + 1;
const WM_TRAY_REFRESH: u32 = WM_APP + 2;

const MENU_OPEN: usize = 1001;
const MENU_TOGGLE_SHIELD: usize = 1002;
const MENU_OPEN_CODEX: usize = 1003;
const MENU_OPEN_LOGS: usize = 1004;
const MENU_QUIT: usize = 1005;

pub trait TrayCallbacks: Send + Sync + 'static {
    fn on_toggle_shield(&self);
    fn on_quit(&self);
}

struct SharedTray {
    active: AtomicBool,
    read_only: AtomicBool,
    tooltip: Mutex<String>,
    hwnd: AtomicIsize,
    callbacks: Arc<dyn TrayCallbacks>,
    icon_off: AtomicIsize,
    icon_on: AtomicIsize,
    owned_icons: Mutex<Vec<isize>>,
}

static TRAY_STATE: OnceLock<Arc<SharedTray>> = OnceLock::new();

#[derive(Clone)]
pub struct TrayHandle(Arc<SharedTray>);

impl TrayHandle {
    pub fn update(&self, active: bool, tooltip: &str, read_only: bool) {
        self.0.active.store(active, Ordering::SeqCst);
        self.0.read_only.store(read_only, Ordering::SeqCst);
        if let Ok(mut g) = self.0.tooltip.lock() {
            *g = tooltip.to_string();
        }
        let h = self.0.hwnd.load(Ordering::SeqCst);
        if h != 0 {
            unsafe { PostMessageW(h as HWND, WM_TRAY_REFRESH, 0, 0) };
        }
    }

    pub fn close(&self) {
        let h = self.0.hwnd.load(Ordering::SeqCst);
        if h != 0 {
            unsafe { PostMessageW(h as HWND, WM_CLOSE, 0, 0) };
        }
    }
}

pub fn init(callbacks: Arc<dyn TrayCallbacks>, initial_tooltip: String, read_only: bool) -> TrayHandle {
    let shared = Arc::new(SharedTray {
        active: AtomicBool::new(false),
        read_only: AtomicBool::new(read_only),
        tooltip: Mutex::new(initial_tooltip),
        hwnd: AtomicIsize::new(0),
        callbacks,
        icon_off: AtomicIsize::new(0),
        icon_on: AtomicIsize::new(0),
        owned_icons: Mutex::new(Vec::new()),
    });
    let _ = TRAY_STATE.set(Arc::clone(&shared));
    TrayHandle(shared)
}

fn load_icon_res(
    hinst: *mut core::ffi::c_void,
    res_id: usize,
    fallback_file: &str,
    owned: &mut Vec<isize>,
) -> HICON {
    let h = unsafe { LoadImageW(hinst, res_id as *const u16, IMAGE_ICON, 0, 0, LR_DEFAULTSIZE | LR_SHARED) };
    if !h.is_null() {
        return h;
    }
    if let Some(dir) = util::exe_path().parent() {
        let p = dir.join(fallback_file);
        if p.exists() {
            let pw = wide(&p.to_string_lossy());
            let fh = unsafe {
                LoadImageW(null_mut(), pw.as_ptr(), IMAGE_ICON, 0, 0, LR_LOADFROMFILE | LR_DEFAULTSIZE)
            };
            if !fh.is_null() {
                owned.push(fh as isize);
                return fh;
            }
        }
    }
    unsafe { LoadIconW(null_mut(), IDI_APPLICATION) }
}

fn fill_nid(hwnd: HWND, st: &SharedTray) -> NOTIFYICONDATAW {
    let mut nid: NOTIFYICONDATAW = unsafe { std::mem::zeroed() };
    nid.cbSize = std::mem::size_of::<NOTIFYICONDATAW>() as u32;
    nid.hWnd = hwnd;
    nid.uID = 1;
    nid.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
    nid.uCallbackMessage = WM_TRAY_CALLBACK;
    let active = st.active.load(Ordering::SeqCst);
    nid.hIcon = (if active {
        st.icon_on.load(Ordering::SeqCst)
    } else {
        st.icon_off.load(Ordering::SeqCst)
    }) as HICON;
    let tip = st.tooltip.lock().map(|g| g.clone()).unwrap_or_else(|_| "M3MAR".into());
    for (i, ch) in tip.encode_utf16().take(127).enumerate() {
        nid.szTip[i] = ch;
    }
    nid
}

pub fn run_loop() {
    let Some(st) = TRAY_STATE.get() else { return };
    unsafe {
        let hinst = GetModuleHandleW(null());
        let cls = wide("M3MARCoreTrayWindow");
        let wc = WNDCLASSW {
            lpfnWndProc: Some(wnd_proc),
            hInstance: hinst,
            lpszClassName: cls.as_ptr(),
            ..std::mem::zeroed()
        };
        RegisterClassW(&wc);

        let hwnd = CreateWindowExW(
            0,
            cls.as_ptr(),
            cls.as_ptr(),
            WS_OVERLAPPEDWINDOW,
            CW_USEDEFAULT,
            CW_USEDEFAULT,
            0,
            0,
            null_mut(),
            null_mut(),
            hinst,
            null(),
        );
        if hwnd.is_null() {
            return;
        }
        st.hwnd.store(hwnd as isize, Ordering::SeqCst);

        let mut owned = Vec::new();
        let off = load_icon_res(hinst, 1, "m3mar.ico", &mut owned);
        let on = load_icon_res(hinst, 2, "m3mar-active.ico", &mut owned);
        st.icon_off.store(off as isize, Ordering::SeqCst);
        st.icon_on.store(on as isize, Ordering::SeqCst);
        *st.owned_icons.lock().unwrap() = owned;

        let nid = fill_nid(hwnd, st);
        Shell_NotifyIconW(NIM_ADD, &nid);

        let mut msg: MSG = std::mem::zeroed();
        while GetMessageW(&mut msg, null_mut(), 0, 0) > 0 {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }

        let mut del = fill_nid(hwnd, st);
        del.uFlags = NIF_ICON;
        Shell_NotifyIconW(NIM_DELETE, &del);
        st.hwnd.store(0, Ordering::SeqCst);
        for ic in st.owned_icons.lock().unwrap().drain(..) {
            DestroyIcon(ic as HICON);
        }
    }
}

unsafe extern "system" fn wnd_proc(hwnd: HWND, msg: u32, wparam: WPARAM, lparam: LPARAM) -> LRESULT {
    match msg {
        WM_TRAY_REFRESH => {
            if let Some(st) = TRAY_STATE.get() {
                let nid = fill_nid(hwnd, st);
                Shell_NotifyIconW(NIM_MODIFY, &nid);
            }
            0
        }
        WM_TRAY_CALLBACK => {
            let evt = (lparam & 0xFFFF) as u32;
            if evt == WM_LBUTTONUP || evt == WM_LBUTTONDBLCLK {
                launch_ui();
            } else if evt == WM_RBUTTONUP {
                show_context_menu(hwnd);
            }
            0
        }
        WM_COMMAND => {
            if let Some(st) = TRAY_STATE.get() {
                match wparam & 0xFFFF {
                    MENU_OPEN => launch_ui(),
                    MENU_TOGGLE_SHIELD => {
                        let cb = Arc::clone(&st.callbacks);
                        std::thread::spawn(move || cb.on_toggle_shield());
                    }
                    MENU_OPEN_CODEX => open_codex_folder(),
                    MENU_OPEN_LOGS => open_logs_folder(),
                    MENU_QUIT => {
                        let cb = Arc::clone(&st.callbacks);
                        std::thread::spawn(move || cb.on_quit());
                    }
                    _ => {}
                }
            }
            0
        }
        WM_CLOSE => {
            PostQuitMessage(0);
            0
        }
        WM_DESTROY => {
            PostQuitMessage(0);
            0
        }
        _ => DefWindowProcW(hwnd, msg, wparam, lparam),
    }
}

unsafe fn show_context_menu(hwnd: HWND) {
    let Some(st) = TRAY_STATE.get() else { return };
    let menu = CreatePopupMenu();
    if menu.is_null() {
        return;
    }

    let is_ar = settings::load_settings().language == "ar";
    let active = st.active.load(Ordering::SeqCst);
    let ro = st.read_only.load(Ordering::SeqCst);

    let open_lbl = if is_ar { "فتح معمار (M3MAR)" } else { "Open M3MAR Command Center" };
    let status_lbl = if is_ar {
        if active { "● متصل بريفت الآن" } else { "○ بانتظار تشغيل ريفت" }
    } else if active {
        "● Revit Bridge Active"
    } else {
        "○ Waiting for Revit"
    };
    let shield_lbl = if is_ar {
        if ro { "إيقاف درع القراءة فقط" } else { "تفعيل درع القراءة فقط" }
    } else if ro {
        "Disable Read-Only Shield"
    } else {
        "Enable Read-Only Shield"
    };
    let codex_lbl = if is_ar { "فتح مجلد إعدادات Codex" } else { "Open Codex Config Folder" };
    let logs_lbl = if is_ar { "فتح مجلد سجلات الدعم (Logs)" } else { "Open Support Logs Folder" };
    let quit_lbl = if is_ar { "إنهاء معمار بالكامل" } else { "Quit M3MAR" };

    AppendMenuW(menu, MF_STRING, MENU_OPEN, wide(open_lbl).as_ptr());
    AppendMenuW(menu, MF_SEPARATOR, 0, null());
    AppendMenuW(menu, MF_STRING, MENU_OPEN, wide(status_lbl).as_ptr());
    AppendMenuW(menu, MF_STRING, MENU_TOGGLE_SHIELD, wide(shield_lbl).as_ptr());
    AppendMenuW(menu, MF_STRING, MENU_OPEN_CODEX, wide(codex_lbl).as_ptr());
    AppendMenuW(menu, MF_STRING, MENU_OPEN_LOGS, wide(logs_lbl).as_ptr());
    AppendMenuW(menu, MF_SEPARATOR, 0, null());
    AppendMenuW(menu, MF_STRING, MENU_QUIT, wide(quit_lbl).as_ptr());

    let mut pt: POINT = std::mem::zeroed();
    GetCursorPos(&mut pt);
    SetForegroundWindow(hwnd);
    TrackPopupMenu(menu, TPM_LEFTALIGN | TPM_BOTTOMALIGN, pt.x, pt.y, 0, hwnd, null());
    DestroyMenu(menu);
}

fn launch_ui() {
    let core_exe = util::exe_path();
    let Some(dir) = core_exe.parent() else { return };
    for name in ["M3MAR.exe", "M3MARSetup.exe"] {
        let candidate = dir.join(name);
        if candidate.exists() {
            const CREATE_NO_WINDOW: u32 = 0x0800_0000;
            if Command::new(&candidate).creation_flags(CREATE_NO_WINDOW).spawn().is_err() {
                // Fallback via ShellExecute (cmd start) if requireAdministrator triggers elevation
                let _ = Command::new("cmd.exe")
                    .args(["/c", "start", "", &candidate.to_string_lossy()])
                    .creation_flags(CREATE_NO_WINDOW)
                    .spawn();
            }
            return;
        }
    }
}

fn open_codex_folder() {
    let dir = util::codex_home_dir();
    let _ = Command::new("explorer.exe").arg(dir).spawn();
}

fn open_logs_folder() {
    let dir = util::m3mar_logs_dir();
    let _ = Command::new("explorer.exe").arg(dir).spawn();
}
