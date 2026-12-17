using System.Collections.Generic;

namespace M3MAR.Core
{
    /// <summary>
    /// Full bilingual English / Arabic (العربية) studio UI dictionary for M3MAR (معمار).
    /// Clean, authentic Arabic architectural phrasing with native RTL mirroring support.
    /// </summary>
    public static class L
    {
        public static bool IsArabic { get; set; }

        private static readonly Dictionary<string, (string En, string Ar)> Strings = new()
        {
            ["brand_sub"] = ("revit · codex command", "جسر معمار · ريفت وكودكس"),
            ["nav_home"] = ("Home", "الرئيسية"),
            ["nav_env"] = ("Environments", "البيئة والمسارات"),
            ["nav_projects"] = ("Projects & Amirify", "المشاريع و Amirify"),
            ["nav_bridge"] = ("Live Bridge", "الجسر المباشر"),
            ["nav_settings"] = ("Settings", "الإعدادات"),

            ["adv_title"] = ("Advanced", "الوضع المتقدم"),
            ["adv_sub"] = ("pipes · config · logs", "قنوات · إعدادات · سجلات"),

            ["core_linked"] = ("Revit bridge linked", "متصل بريفت الآن"),
            ["core_ready"] = ("Tray bridge ready", "جسر الخلفية جاهز"),
            ["core_standby"] = ("Bridge standby · click", "في الانتظار · اضغط للتشغيل"),

            // Runtime Gate (Exact user requirement)
            ["gate_cap"] = ("REQUIRED .NET RUNTIME MISSING — ACTION NEEDED", "بيئة .NET المطلوبة غير مثبتة — يرجى التثبيت"),
            ["gate_title"] = ("Install the required .NET runtime for your Revit version", "قم بتثبيت بيئة .NET المطلوبة لإصدار ريفت لديك"),
            ["gate_body"] = ("M3MAR detected Autodesk Revit on this PC, but the required .NET runtime is missing. Download and install it from Microsoft's official link below, then EXIT M3MAR and REOPEN M3MAR so it automatically verifies installation.", "اكتشف معمار برنامج Autodesk Revit على جهازك، ولكن بيئة .NET المطلوبة غير مثبتة. قم بتحميلها وتثبيتها من الرابط الرسمي لمايكروسوفت أدناه، ثم أغلق معمار وأعد فتحه للتحقق تلقائياً."),
            ["gate_download"] = ("Download Official Installer", "تحميل المثبت الرسمي"),
            ["gate_page"] = ("Microsoft Download Page", "صفحة مايكروسوفت الرسمية"),
            ["gate_recheck"] = ("Re-verify Now", "إعادة الفحص الآن"),
            ["gate_exit"] = ("Exit M3MAR (Install & Return)", "إغلاق معمار للتثبيت والعودة"),
            ["gate_still_missing"] = ("Verification check: the required .NET runtime is still not detected yet. Finish installing it, exit M3MAR, and reopen M3MAR to confirm.", "نتيجة الفحص: بيئة .NET المطلوبة لا تزال غير مثبتة. أكمل التثبيت، ثم أغلق معمار وأعد فتحه للتأكيد."),

            // Home cards
            ["card_revit_cap"] = ("REVIT & .NET RUNTIME", "ريفت وبيئة .NET"),
            ["card_revit_btn"] = ("Verify paths", "تأكيد المسارات"),
            ["card_proj_cap"] = ("CODEX & AMIRIFY", "مشاريع كودكس و Amirify"),
            ["card_proj_btn"] = ("Select & blend", "اختيار ودمج المشروع"),
            ["card_bridge_cap"] = ("REVIT PRECISION ADD-IN", "إضافة ريفت الدقيقة"),
            ["card_bridge_btn"] = ("Deploy bridge", "تثبيت الجسر"),

            // Precision mode selector
            ["mode_cap"] = ("ARCHITECTURAL PRECISION MODE", "مستوى الدقة المعمارية"),
            ["mode_hint"] = ("governs Codex ↔ Revit execution authority", "يتحكم بصلاحيات كودكس داخل ريفت"),
            ["mode_safe_title"] = ("Studio Safe", "الوضع الآمن"),
            ["mode_safe_desc"] = ("Read-only inspection, Amirify queries, and revit_eye audits. Zero model writes.", "فحص وقراءة فقط مع استعلامات Amirify وفحص بصري دون تعديل النموذج."),
            ["mode_full_title"] = ("Full Architect", "المعماري الكامل"),
            ["mode_full_desc"] = ("11-tool Cognitive MCP, Shadow-World revit_simulate, Family Forge, and BIM→Amirify graph.", "11 أداة ذكية، محاكاة Shadow-World قبل التنفيذ، بناء العائلات وربط BIM بـ Amirify."),
            ["mode_auto_title"] = ("Master Autonomous", "الإتقان التلقائي"),
            ["mode_auto_desc"] = ("5-Mind Studio loop: Shadow-World simulation, 3D Clash Radar, and auto revit_eye QA.", "نظام العقول الخمسة: محاكاة Shadow-World، رادار التعارضات 3D، وفحص بصري ذاتي."),
            ["recommended"] = ("Recommended", "موصى به"),

            ["tips_cap"] = ("FOR THIS WORKSPACE", "ملخص هذه البيئة"),
            ["btn_guide"] = ("Open the guide", "فتح الدليل الشامل"),
            ["btn_rollback"] = ("Rollback last phase", "تراجع عن آخر مرحلة"),

            // Environments page
            ["env_cap"] = ("ENVIRONMENT DISCOVERY & PATH CONFIRMATION", "اكتشاف البيئة وتأكيد المسارات"),
            ["env_title"] = ("Confirm where Revit & Codex are installed", "تأكد من مسارات ريفت وكودكس المكتشفة"),
            ["env_sub"] = ("M3MAR scanned your Windows Registry, Program Files (Revit 2020–2026), and Codex workspace. Verify these paths are accurate or browse to override them.", "فحص معمار سجل ويندوز ومجلدات ريفت (2020–2026) وإعدادات كودكس. تحقق من صحة المسارات أو اختر مساراً مخصصاً."),
            ["env_rescan"] = ("Rescan PC", "إعادة الفحص"),
            ["env_confirm"] = ("Confirm paths & deploy", "تأكيد المسارات وتثبيت الجسر"),
            ["env_revit_sec"] = ("DETECTED AUTODESK REVIT INSTALLATIONS (2020–2026)", "إصدارات ريفت المكتشفة (2020–2026)"),
            ["env_codex_sec"] = ("OPENAI CODEX LOCATION & MCP CONFIGURATION", "مسار OpenAI Codex وإعدادات MCP"),
            ["env_browse"] = ("Browse…", "استعراض…"),
            ["env_deploy_addin"] = ("Deploy Revit Add-in", "تثبيت الإضافة لريفت"),
            ["env_redeploy_addin"] = ("Reinstall Add-in", "إعادة تثبيت الإضافة"),

            // Projects page
            ["proj_cap"] = ("CODEX PROJECTS & AMIRIFY KNOWLEDGE GRAPH FUSION", "مشاريع كودكس ودمج ذاكرة Amirify"),
            ["proj_title"] = ("Which project do you want to work on or enhance?", "ما هو المشروع الذي تريد العمل عليه أو تطويره؟"),
            ["proj_sub"] = ("M3MAR extracted every project from Codex config.toml and session rollouts, and located Amirify's knowledge graph. Pick your project to blend Amirify + M3MAR Master Architect Skill + Revit MCP cleanly.", "استخرج معمار جميع مشاريع كودكس وحدد موقع ذاكرة Amirify في كل مشروع. اختر مشروعك لدمج Amirify مع مهارة معمار المعمارية وجسر ريفت بدقة كاملة."),
            ["proj_add"] = ("+ Add project folder", "+ إضافة مجلد مشروع"),
            ["proj_blend_btn"] = ("Blend Amirify + M3MAR", "دمج Amirify ومعمار"),
            ["proj_reblend_btn"] = ("Re-sync & activate", "تحديث التفعيل"),

            // Bridge page
            ["bridge_cap"] = ("LIVE REVIT NAMED PIPE & CODE-MODE TELEMETRY", "الجسر المباشر وإحصائيات Code-Mode"),
            ["bridge_title"] = ("Sub-millisecond local Codex ↔ Revit link", "اتصال محلي فائق السرعة بين كودكس وريفت"),
            ["bridge_sub"] = ("Local Windows Named Pipes with 11 Cognitive Code-Mode tools (~2.1k tokens vs ~35k+ legacy MCPs): Shadow-World simulation, 3D Spatial Truth Radar, M3Climate solar math, and live BIM→Amirify graph injection.", "يتواصل محلياً عبر قنوات ويندوز بأدوات Code-Mode الـ 11 (~2,100 توكن فقط): محاكاة Shadow-World قبل التعديل، رادار التعارضات 3D، حسابات الشمس الفلكية، وحقن نموذج ريفت داخل Amirify."),
            ["bridge_start_tray"] = ("Start Tray Bridge", "تشغيل جسر الخلفية"),
            ["bridge_checkpoints"] = ("PHASE CHECKPOINTS & STUDIO UNDO LEDGER", "نقاط الحفظ المعمارية وسجل التراجع"),

            // Settings page
            ["set_lang_title"] = ("Arabic Interface (العربية)", "الواجهة العربية (Arabic)"),
            ["set_lang_sub"] = ("Switch M3MAR seamlessly between Arabic (RTL) and English (LTR).", "تبديل واجهة معمار بالكامل بين العربية والإنجليزية فوراً."),
            ["set_win_title"] = ("Start M3MAR with Windows", "تشغيل معمار تلقائياً مع ويندوز"),
            ["set_win_sub"] = ("Launches the ~1.5 MB native Rust tray bridge silently at sign-in (0% GPU, no console flash).", "يشغّل جسر معمار السريع في شريط المهام بصمت عند بدء ويندوز (بدون استهلاك لكرت الشاشة)."),
            ["set_tray_title"] = ("Stay in system tray when closing", "البقاء في شريط المهام عند الإغلاق"),
            ["set_tray_sub"] = ("When ON, closing this window keeps the lightweight Rust bridge running in the tray. Turn OFF to exit completely.", "عند التفعيل، يبقى الجسر يعمل بخفة في شريط المهام عند إغلاق النافذة. أوقفه للخروج التام."),
            ["set_ro_title"] = ("Read-Only Safety Shield", "درع القراءة فقط (حماية النموذج)"),
            ["set_ro_sub"] = ("Allows Codex to inspect, query, and take revit_eye snapshots while blocking all write transactions.", "يسمح لكودكس بفحص النموذج والتصوير البصري مع منع أي تعديل على ملف ريفت."),
            ["set_adv_title"] = ("Show advanced controls", "إظهار الخيارات المتقدمة"),
            ["set_adv_sub"] = ("Exposes raw Named Pipe diagnostics, Codex config shortcuts, and manual add-in tools.", "يظهر تشخيص القنوات المباشرة واختصارات ملفات الإعدادات."),
            ["set_tools_cap"] = ("THE 11 M3MAR COGNITIVE CODE-MODE MCP TOOLS & 5-MIND ENGINE", "أدوات معمار الذكية الـ 11 ونظام العقول الخمسة"),
            ["btn_open_codex"] = ("Open Codex folder", "فتح مجلد كودكس"),
            ["btn_open_addins"] = ("Open Revit Addins", "فتح إضافات ريفت"),
            ["btn_open_data"] = ("Open M3MAR data", "فتح بيانات معمار"),
            ["btn_open_logs"] = ("Open Logs Folder", "فتح مجلد السجلات"),
            ["btn_export_logs"] = ("Export Support Logs (.zip)", "تصدير سجل الدعم (.zip)"),
            ["btn_uninstall"] = ("Uninstall M3MAR", "إزالة تثبيت معمار"),
        };

        public static string T(string key)
        {
            if (Strings.TryGetValue(key, out var pair))
            {
                return IsArabic ? pair.Ar : pair.En;
            }
            return key;
        }
    }
}
