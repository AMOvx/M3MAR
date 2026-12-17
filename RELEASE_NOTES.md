<div dir="rtl">

# معمار (M3MAR) الإصدار v1.0.0 — جسر الدقة المحلي بين OpenAI Codex و Amirify و Autodesk Revit (2020–2026)

أول إصدار رسمي من **M3MAR (`معمار`)** — مثبّت واحد شامل بصلاحيات المسؤول ومحرك محلي فائق السرعة مبني بـ **Rust + C#** يربط **OpenAI Codex** وذاكرة **Amirify** ببرنامج **Autodesk Revit (2020–2026)** عبر قنوات Windows Named Pipes المباشرة وبـ **11 أداة معرفية ذكية** (~94% توفير في التوكنات مقارنة بخوادم Revit MCP التقليدية).

### أبرز مميزات هذا الإصدار
- **معالج تثبيت رسمي بصلاحيات المسؤول (`M3MARSetup.exe`):** يثبّت التطبيق ومحرك Rust وإضافات Revit (2020–2026) والدليل في `C:\Program Files\M3MAR\`، ينشر الإضافات لجميع المستخدمين في `C:\ProgramData\Autodesk\Revit\Addins\`، يضبط `[mcp_servers.m3mar]` ومهارة `m3mar-architect` تلقائياً في OpenAI Codex، ويسجّل برنامج إزالة تثبيت نظيف داخل إعدادات ويندوز (**Apps & features**).
- **محاكاة عالم الظل (`revit_simulate`):** تجربة كاملة للمرحلة المعمارية داخل Revit مع كشف التعارضات والعناصر الطافية والتحذيرات ثم `RollBack()` تلقائي قبل لمس ملف `.rvt` الحقيقي.
- **رادار الحقيقة المكانية 3D وحقن نموذج ريفت في Amirify (`revit_spatial_graph`):** فحص هندسي شامل وحقن طوبولوجيا Revit ثلاثية الأبعاد مباشرة داخل `amirify-out/graph.json` مع روابط `REALIZES` عابرة للنطاق.
- **بروتوكول العقول الخمسة المعمارية (`m3mar-architect`) + الحمض النووي البارامتري (`INTENT_DNA.json`) + محرك الشمس الفلكية (`M3Climate`).**
- **دعم شامل لـ Autodesk Revit 2020–2026** (`net48` لإصدارات 2020–2024 و `net8.0-windows` لإصدارات 2025–2026) مع بوابة تحقق تلقائية لبيئة `.NET` وروابط مايكروسوفت الرسمية المباشرة.
- **واجهة سطح مكتب ثنائية اللغة (`العربية RTL` / `English LTR`)** مع التشغيل التلقائي مع ويندوز، البقاء في شريط المهام عند الإغلاق (0% GPU)، ودرع القراءة فقط.

### ملفات التحميل
| الملف | الوصف |
| :--- | :--- |
| **`M3MARSetup.exe`** | **الملف المطلوب للتحميل** — معالج التثبيت الرسمي بصلاحيات المسؤول (يثبّت التطبيق + محرك Rust + إضافات ريفت 2020–2026 + مهارة Codex + برنامج الإزالة تلقائياً) |
| **`M3MARCore.exe`** | محرك Rust المستقل لخادم MCP والفحص والدمج وشريط المهام (مضمّن تلقائياً داخل المثبّت، ومرفق هنا للاستخدام المتقدم) |
| **`SHA256SUMS.txt`** | بصمات التحقق من سلامة الملفات (SHA-256) |

### متطلبات `.NET` حسب إصدار Revit
- **Revit 2025 – 2026:** [.NET 8.0 Windows Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
- **Revit 2020 – 2024:** [.NET Framework 4.8 Runtime](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48)

</div>

---

# M3MAR (`معمار`) v1.0.0 — Precision Local Bridge for OpenAI Codex, Amirify & Autodesk Revit (2020–2026)

First official release of **M3MAR**, featuring an all-in-one Administrator Setup Wizard (`M3MARSetup.exe`) and a blazing-fast **Rust + C#** local bridge connecting **OpenAI Codex** and **Amirify** directly to **Autodesk Revit (2020–2026)** over local Windows Named Pipes with **11 Cognitive Code-Mode MCP tools** (~94% lower token overhead than conventional 170-tool Revit MCP servers).

### Highlights
- **Administrator Setup Wizard & Clean Uninstaller (`M3MARSetup.exe`):** Auto-elevates via UAC, installs cleanly into `C:\Program Files\M3MAR\`, deploys All-Users Revit 2020–2026 add-ins in `C:\ProgramData\Autodesk\Revit\Addins\`, pre-configures `[mcp_servers.m3mar]` + the global 5-Mind `m3mar-architect` skill in OpenAI Codex, creates Start Menu & Desktop shortcuts, and registers a branded uninstaller in Windows **Apps & features**.
- **Shadow-World Quantum Transaction Simulator (`revit_simulate`):** Rehearses full C# phases inside Revit, audits 3D clashes, floating elements, and warnings, and cleanly rolls back leaving your `.rvt` file 100% untouched before committing.
- **Live 3D Spatial Truth Radar + BIM-to-Amirify Graph Injection (`revit_spatial_graph`):** Audits millimeter clashes & floating elements and injects live Revit 3D systems directly into `amirify-out/graph.json` with cross-domain `REALIZES` links.
- **5-Mind Cognitive Studio Protocol (`m3mar-architect`) + Parametric `INTENT_DNA.json` + Astronomical `M3Climate` Solar Engine + `revit_family_forge` + `revit_eye`.**
- **Full Autodesk Revit 2020–2026 Support** (`net48` for 2020–2024 and `net8.0-windows` for 2025–2026) with an automatic `.NET` Runtime Verification Gate and official Microsoft download links.
- **Bilingual Desktop Command Center (`العربية RTL` / `English LTR`)** with Start with Windows, Stay in System Tray on Close (0% GPU), and Read-Only Safety Shield.

### Release Assets
| File | Description |
| :--- | :--- |
| **`M3MARSetup.exe`** | **Download this** — All-in-one Administrator Setup Wizard (auto-installs `M3MAR.exe`, `M3MARCore.exe`, Revit 2020–2026 Add-ins, Codex MCP + 5-Mind skill, offline guide, and Windows Uninstaller) |
| **`M3MARCore.exe`** | Standalone native Rust MCP server, scanner, Amirify fusion engine, and Win32 tray bridge (already embedded inside `M3MARSetup.exe`, provided standalone for advanced setups) |
| **`SHA256SUMS.txt`** | SHA-256 verification checksums |

### `.NET` Requirements by Revit Version
- **Revit 2025 – 2026:** [.NET 8.0 Windows Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
- **Revit 2020 – 2024:** [.NET Framework 4.8 Runtime](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48)
