<div dir="rtl">

# معمار (M3MAR) الإصدار v1.0.0 — جسر الدقة المحلي بين OpenAI Codex و Amirify و Autodesk Revit (2020–2026)

أول إصدار رسمي من **M3MAR (`معمار`)** — محرك محلي فائق السرعة مبني بـ **Rust + C#** يربط **OpenAI Codex** وذاكرة **Amirify** ببرنامج **Autodesk Revit (2020–2026)** عبر قنوات Windows Named Pipes المباشرة وبـ **11 أداة معرفية ذكية** (~94% توفير في التوكنات مقارنة بخوادم Revit MCP التقليدية).

### أبرز مميزات هذا الإصدار
- **محاكاة عالم الظل (`revit_simulate`):** تجربة كاملة للمرحلة المعمارية داخل Revit مع كشف التعارضات والعناصر الطافية والتحذيرات ثم `RollBack()` تلقائي قبل لمس ملف `.rvt` الحقيقي.
- **رادار الحقيقة المكانية 3D وحقن نموذج ريفت في Amirify (`revit_spatial_graph`):** فحص هندسي شامل وحقن طوبولوجيا Revit ثلاثية الأبعاد مباشرة داخل `amirify-out/graph.json` مع روابط `REALIZES` عابرة للنطاق.
- **بروتوكول العقول الخمسة المعمارية (`m3mar-architect`) + الحمض النووي البارامتري (`INTENT_DNA.json`) + محرك الشمس الفلكية (`M3Climate`).**
- **دعم شامل لـ Autodesk Revit 2020–2026** (`net48` لإصدارات 2020–2024 و `net8.0-windows` لإصدارات 2025–2026) مع بوابة تحقق تلقائية لبيئة `.NET` وروابط مايكروسوفت الرسمية المباشرة.
- **واجهة سطح مكتب ثنائية اللغة (`العربية RTL` / `English LTR`)** مع التشغيل التلقائي مع ويندوز، البقاء في شريط المهام عند الإغلاق (0% GPU)، ودرع القراءة فقط.

### ملفات التحميل
| الملف | الوصف |
| :--- | :--- |
| **`M3MAR.exe`** | البرنامج الكامل في ملف واحد مستقل (يشمل الواجهة + محرك Rust المدمج + إضافات ريفت 2020–2026 + الدليل التفاعلي) |
| **`M3MARCore.exe`** | محرك Rust المستقل لخادم MCP والفحص والدمج وشريط المهام |
| **`SHA256SUMS.txt`** | بصمات التحقق من سلامة الملفات (SHA-256) |

### متطلبات `.NET` حسب إصدار Revit
- **Revit 2025 – 2026:** [.NET 8.0 Windows Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
- **Revit 2020 – 2024:** [.NET Framework 4.8 Runtime](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48)

</div>

---

# M3MAR (`معمار`) v1.0.0 — Precision Local Bridge for OpenAI Codex, Amirify & Autodesk Revit (2020–2026)

First official release of **M3MAR**, a blazing-fast **Rust + C#** local bridge connecting **OpenAI Codex** and **Amirify** directly to **Autodesk Revit (2020–2026)** over local Windows Named Pipes with **11 Cognitive Code-Mode MCP tools** (~94% lower token overhead than conventional 170-tool Revit MCP servers).

### Highlights
- **Shadow-World Quantum Transaction Simulator (`revit_simulate`):** Rehearses full C# phases inside Revit, audits 3D clashes, floating elements, and warnings, and cleanly rolls back leaving your `.rvt` file 100% untouched before committing.
- **Live 3D Spatial Truth Radar + BIM-to-Amirify Graph Injection (`revit_spatial_graph`):** Audits millimeter clashes & floating elements and injects live Revit 3D systems directly into `amirify-out/graph.json` with cross-domain `REALIZES` links.
- **5-Mind Cognitive Studio Protocol (`m3mar-architect`) + Parametric `INTENT_DNA.json` + Astronomical `M3Climate` Solar Engine + `revit_family_forge` + `revit_eye`.**
- **Full Autodesk Revit 2020–2026 Support** (`net48` for 2020–2024 and `net8.0-windows` for 2025–2026) with an automatic `.NET` Runtime Verification Gate and zero-admin `%APPDATA%` deployment.
- **Bilingual Desktop Command Center (`العربية RTL` / `English LTR`)** with Start with Windows, Stay in System Tray on Close (0% GPU), and Read-Only Safety Shield.

### Release Assets
| File | Description |
| :--- | :--- |
| **`M3MAR.exe`** | Single-file self-contained Windows app (includes Desktop UI + embedded Rust Core + Revit 2020–2026 Add-ins + Offline Guide) |
| **`M3MARCore.exe`** | Standalone native Rust MCP server, environment scanner, Amirify fusion engine, and Win32 tray bridge |
| **`SHA256SUMS.txt`** | SHA-256 verification checksums |

### `.NET` Requirements by Revit Version
- **Revit 2025 – 2026:** [.NET 8.0 Windows Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
- **Revit 2020 – 2024:** [.NET Framework 4.8 Runtime](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48)
