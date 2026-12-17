<p align="center">
  <img src="assets/banner.svg" alt="M3MAR (معمار) — Precision Local Bridge between OpenAI Codex, Amirify, and Autodesk Revit 2020–2026" width="100%"/>
</p>

<p align="center">
  <a href="README.md"><img src="https://img.shields.io/badge/%D8%A7%D9%84%D8%AA%D8%A8%D8%AF%D9%8A%D9%84%20%D8%A5%D9%84%D9%89%20%D8%A7%D9%84%D8%B9%D8%B1%D8%A8%D9%8A%D8%A9-%D8%A7%D9%82%D8%B1%D8%A3%20%D8%A8%D8%A7%D9%84%D8%B9%D8%B1%D8%A8%D9%8A%D8%A9%20%E2%86%90-191D24?style=for-the-badge" alt="Switch to Arabic"/></a>
  &nbsp;
  <a href="README.en.md"><img src="https://img.shields.io/badge/English-Active%20%E2%9C%93-F5B841?style=for-the-badge" alt="English Active"/></a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Revit-2020%20%E2%80%93%202026-2EF2C8?style=flat-square" alt="Revit 2020-2026"/>
  <img src="https://img.shields.io/badge/Core-Rust%20%2B%20C%23-F5B841?style=flat-square" alt="Rust + C#"/>
  <img src="https://img.shields.io/badge/MCP%20Tokens-~94%25%20Less-4EA8FF?style=flat-square" alt="94% Less Tokens"/>
  <img src="https://img.shields.io/badge/Memory-Amirify%20BIM%20Graph%20Fused-2EF2C8?style=flat-square" alt="Amirify Fused"/>
  <img src="https://img.shields.io/badge/UI-%D8%A7%D9%84%D8%B9%D8%B1%D8%A8%D9%8A%D8%A9%20%2F%20English-F4F6F9?style=flat-square" alt="Bilingual"/>
</p>

# M3MAR (`معمار`) — The World-First Cognitive Local Bridge Uniting OpenAI Codex, Amirify, and Autodesk Revit (2020–2026)

> **Why was M3MAR built?**
> Every conventional Revit MCP server acts as a blind, token-hungry macro wrapper — burning **25,000–55,000 input tokens per turn** across 100–170 rigid tools that still cover less than 5% of the Revit API, freezing on modal dialogs, crashing from Roslyn/JSON DLL collisions, and placing disconnected geometry with zero spatial, structural, or visual intelligence.
>
> **M3MAR (`معمار` — Master Architect)** re-architects how **OpenAI Codex** thinks inside **Autodesk Revit** from first principles: a blazing-fast **Rust + C#** local precision engine giving Codex **100% authority over every vertex, curve, family, parameter, sheet, and view in Revit**, powered by **5 world-first architectural breakthroughs never combined before**.

---

## Live Setup Wizard & Desktop Preview (Bilingual Arabic RTL & English LTR)

<p align="center">
  <img src="docs/screenshots/setup-welcome.png" alt="M3MAR Administrator Setup Wizard" width="49%"/>
  &nbsp;
  <img src="docs/screenshots/setup-options.png" alt="M3MAR Setup Options" width="49%"/>
</p>
<p align="center">
  <img src="docs/screenshots/app-home.png" alt="M3MAR English Desktop Interface" width="49%"/>
  &nbsp;
  <img src="docs/screenshots/app-home-ar.png" alt="M3MAR Arabic RTL Desktop Interface" width="49%"/>
</p>

---

## The 5 World-First Breakthroughs (Making Codex Think Like Never Before)

### 1. Shadow-World Quantum Transaction Simulator (`revit_simulate`)
No Revit AI bridge on Earth lets an LLM **test-execute reality before touching the model**.
- When Codex invokes `revit_simulate`, M3MAR executes the entire C# architectural phase inside a **real Autodesk Revit Transaction**, invokes `doc.Regenerate()`, runs the full **3D Clash, Floating-Element, and Warning Radar** across the newly generated geometry, and then performs a clean **`Transaction.RollBack()`**.
- The student's `.rvt` file remains **100% untouched** while Codex receives exact X-ray foresight: millimeter overlap coordinates, floating elements, and newly introduced warnings. Codex refines its math and re-simulates until `clashes_detected == 0` and `floating_detected == 0` **before committing a single real element**.

### 2. Live 3D Spatial Truth Radar + BIM-to-Amirify Graph Injection (`revit_spatial_graph`)
Previously, **`Amirify`** built knowledge graphs (`amirify-out/graph.json`) solely from text, code, PDFs, and notes — completely blind to live 3D BIM geometry inside Revit.
- `revit_spatial_graph` computes live 3D architectural topology (levels, systems/zones, millimeter bounding clashes, floating geometry, warning counts, and an `A+ STUDIO PERFECTION` defect grade).
- **World First:** M3MAR non-destructively **injects live 3D Revit topology nodes (`revit_doc:*`, `revit_level:*`, `revit_zone:*`) directly into `amirify-out/graph.json`** and automatically infers cross-domain **`REALIZES`** edges linking the student's PDF design brief and studio notes directly to live Revit ElementIds!

### 3. The 5-Mind Cognitive Studio Protocol (`m3mar-architect` Skill)
Instead of a single-pass LLM blindly emitting primitives, M3MAR equips Codex with a disciplined 5-mind cognitive loop (with native support for `multi_agent = true` critic workers):
1. **Mind 1 — Principal Architect (`INTENT & PROPORTION`):** Queries `Amirify` & `INTENT_DNA.json`, defines spatial hierarchy, circulation, human scale, and astronomical solar orientation.
2. **Mind 2 — Structural & Tectonic Engineer (`DATUMS & LOAD PATH`):** Validates continuous load paths, grids, clear heights, Blondel stairs (`2R+T`), ADA `1:12` ramps, and verifies exact `RevitAPI.dll` signatures via `revit_inspect_api`.
3. **Mind 3 — Shadow-World Computational Compiler (`REHEARSE FIRST`):** Compiles deterministic phase C# scripts and rehearses them inside **`revit_simulate`** until defect score = `0`.
4. **Mind 4 — Adversarial BIM Critic (`ZERO-DEFECT JURY AUDIT`):** Commits atomically via **`revit_batch`** (single `Ctrl+Z` undo), audits via **`revit_spatial_graph`**, and inspects multi-angle Plan, Isometric, and Pedestrian Eye-Level (`1.65 m`) PNG captures via **`revit_eye`** — fixing every flaw like a demanding studio critic.
5. **Mind 5 — Amirify Studio Archivist (`UNIFIED LINEAGE`):** Injects 3D BIM nodes into `amirify-out/graph.json` and logs ElementIds & `# WHY:` rationale into `m3mar-design/`.

### 4. Parametric Design DNA (`m3mar-design/INTENT_DNA.json`)
Every architectural workspace tracks symbolic design parameters (`primary_grid_x_m`, `primary_grid_y_m`, `floor_to_floor_m`, `site_latitude_deg`, `material_palette`, and `system_dependencies`). When a student revises a dimension or level height, Codex updates the symbolic DNA, traces exact dependent systems, rehearses the ripple in `revit_simulate`, and surgically updates only affected systems without breaking untouched work.

### 5. Built-In Astronomical Solar Engine (`M3Climate`) + Parametric Family Forge (`revit_family_forge`)
- **`M3Climate.SolarVector(lat, dayOfYear, hour)`** computes real astronomical solar azimuth/altitude vectors and optimal overhang ratios in Revit coordinates (`+Y = North, +X = East, +Z = Up`) for any city on Earth — powering true solar-responsive louvers, facades, overhangs, and mashrabiya screens.
- **`revit_family_forge`** programmatically builds genuine parametric `.rfa` families via Revit's Family Editor API, saves them under `m3mar-design/families/`, and loads them directly into the project.

---

## M3MAR vs. Conventional Revit MCP Servers

| Metric | Legacy Open-Source Revit MCPs | **M3MAR (`معمار`)** |
| :--- | :--- | :--- |
| **Per-Turn Schema Overhead** | `25,000 – 55,000` tokens (100–173 rigid tools) | **`~2,100` tokens** (11 Cognitive Code-Mode tools — **~94% savings**) |
| **Revit API Coverage** | <5% (hardcoded wrappers only) | **100% Native Revit API** (every line, vertex, curve, family, sheet, parameter) |
| **Pre-Commit Simulation** | None (blind direct mutation) | **`revit_simulate` Shadow-World** (live regenerate + clash radar + clean rollback) |
| **Modal Warning Deadlocks** | Freezes indefinitely waiting on clicks | **Zero-Hang Failure Shield** (`IFailuresPreprocessor` + `DialogBoxShowing`) |
| **DLL / pyRevit Conflicts** | Frequent `PerTypeValues` / `Newtonsoft.Json` crashes | **Zero external NuGet dependencies** + collectible `AssemblyLoadContext` |
| **Local IPC Transport** | Firewall-blocked HTTP/TCP sockets | **Sub-ms Windows Named Pipes** (100% local & offline-capable bridge) |
| **Amirify Integration** | None | **Auto-discovery + non-destructive blend + live 3D BIM → `graph.json` injection** |
| **Undo & Safety** | Hundreds of fragmented undo steps | **Atomic `TransactionGroup.Assimilate()`** (1 phase = 1 `Ctrl+Z` + rollback button) |

---

## The 11 Cognitive Code-Mode MCP Tools (`M3MARCore.exe --mcp`)

| # | Tool | Capability |
| :-: | :--- | :--- |
| 1 | `revit_context` | Compact ~300-token BIM fingerprint (Revit year, units, levels, grids, families, views, warnings). |
| 2 | `revit_query` | High-speed local in-Revit filtered query returning lean tabular rows (zero raw JSON bloat). |
| 3 | `revit_inspect_api` | Live runtime reflection against the loaded `RevitAPI.dll` / `RevitAPIUI.dll` (zero API hallucination across 2020–2026). |
| 4 | `revit_simulate` | **Shadow-World Simulator:** rehearses C# live inside Revit, audits clashes/floating/warnings, then rolls back cleanly. |
| 5 | `revit_spatial_graph` | **3D Topology & Defect Radar:** detects mm-level clashes & floating elements + injects live BIM topology into `amirify-out/graph.json`. |
| 6 | `revit_execute` | Isolated dynamic C# execution with full Revit API + `M3Units`, `M3Terrain`, `M3Geo`, `M3Climate`, and `M3Id`. |
| 7 | `revit_batch` | Atomic multi-step `TransactionGroup.Assimilate()` runner (1 round-trip = 1 `Ctrl+Z` undo) with automatic rollback on fatal error. |
| 8 | `revit_family_forge` | Builds, saves, and loads genuine parametric `.rfa` families via Revit's Family Editor API. |
| 9 | `revit_eye` | Programmatically aims `View3D` cameras (Plan, 4 Isos, Pedestrian Eye-Level `1.65 m`) and exports PNGs for visual self-critique. |
| 10 | `revit_checkpoint` | Tracks ElementIds per architectural phase with 1-click surgical rollback. |
| 11 | `revit_memory_sync` | Bidirectional **`Amirify` × `INTENT_DNA.json` × `REVIT_LEDGER.json`** memory engine. |

---

## Revit 2020–2026 Support & Automatic `.NET` Verification Gate

M3MAR automatically scans installed Autodesk Revit versions (**2020 through 2026**) and verifies each version's exact `.NET` runtime dependency:

| Autodesk Revit Versions | Required .NET Runtime | Site Terrain Engine | Official Microsoft Download |
| :--- | :--- | :--- | :--- |
| **Revit 2025 – 2026** | **.NET 8.0 Windows Desktop Runtime (x64)** | `Toposolid` + `SlabShapeEditor` | [Download .NET 8.0 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) |
| **Revit 2020 – 2024** | **.NET Framework 4.8 Runtime** | `TopographySurface` / `Toposolid` (2024) | [Download .NET Framework 4.8](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48) |

- **Strict Guided Recovery:** If a required `.NET` runtime is missing, M3MAR shows a prominent gate with Microsoft's official direct installer links and instructs the user to install, **exit M3MAR, and reopen M3MAR**. On relaunch, M3MAR automatically re-verifies — remaining gated and notifying again until verified installed.
- **Administrator Setup Wizard & Clean Uninstaller (`M3MARSetup.exe`):** Auto-elevates via UAC, installs every component cleanly into `C:\Program Files\M3MAR\` (`M3MAR.exe`, `M3MARCore.exe`, `addins\net48\`, `addins\net8\`, offline bilingual guide), deploys All-Users Revit 2020–2026 add-in manifests to `C:\ProgramData\Autodesk\Revit\Addins\<Year>`, pre-registers `[mcp_servers.m3mar]` + the global 5-Mind `m3mar-architect` skill in OpenAI Codex, creates Start Menu & Desktop shortcuts, and registers a branded uninstaller in Windows **Apps & features**.

---

## Installer & Desktop Command Center (`M3MARSetup.exe`)

- **Interactive Path Discovery & Confirmation:** Automatically locates Revit (2020–2026) and OpenAI Codex (`~/.codex/config.toml`), displays exact detected locations, and asks the user to confirm or override before deploying.
- **Codex Project Extraction & Non-Destructive `Amirify` Fusion:** Parses `config.toml` and `sessions/**/*.jsonl` to list every Codex project alongside its `Amirify` graph node/edge count, asks which project to work on or enhance, and cleanly blends `m3mar-architect` + `[mcp_servers.m3mar]` + `multi_agent = true` while preserving existing `## amirify` blocks and creating a `.bak` backup.
- **Instant Bilingual Toggle (`العربية RTL` ↔ `English LTR`)** in Settings and the top chrome bar.
- **Always-Administrator Execution & Elevated Silent Startup:** Both `M3MARSetup.exe` and installed `M3MAR.exe` run with `requireAdministrator` privileges so students never hit Program Files, ProgramData, or permission errors, while **Start with Windows** uses an elevated Task Scheduler logon task (`/RL HIGHEST`) for silent startup with zero UAC popup and zero console flash.
- **Flight-Recorder Logs & 1-Click Support Bundle (`Export Support Logs .zip`):** Automatically writes timestamped, auto-rotating (4 MB) diagnostic logs across every engine into `%LOCALAPPDATA%\M3MAR\logs\` (`m3mar-app.log`, `m3mar-core.log`, and `m3mar-revit-<Year>.log`). When any issue occurs, students click **Export Support Logs (.zip)** to drop a single ready-to-send zip on their Desktop containing every log, `.NET`/Revit/manifest status, running processes, and a secret-redacted `config.toml` snapshot.
- **Stay in System Tray on Close** (exits WPF UI to **0% GPU** while keeping the ~1.5 MB native Rust Win32 tray bridge alive with dynamic Gold Keystone status).
- **Read-Only Safety Shield** toggleable from the Desktop UI, System Tray, or Revit Ribbon.

---

## Logo Story — The Keystone Arch

Hand-crafted mathematically via pure Python + NumPy analytical Signed Distance Fields ([tools/make_logo.py](tools/make_logo.py)):
1. **Three stepped pointed architectural arches (`M3MAR` / `معمار`)** rising over a precision ground datum, uniting Arab architectural heritage with modern computational engineering.
2. **An equatorial negative-space bridge channel** carrying **Codex's living gold neural wave** into the **sculpted Keystone Diamond**, emerging on the right as **Revit's razor-straight precision datum**.

---

## Building From Source

Prerequisites: `Rust (cargo)`, `.NET 9 SDK`, and `Python 3 + NumPy`.

```powershell
.\build.ps1
```

Staged artifacts in `dist\`:
- `dist\M3MARSetup.exe` — All-in-one Administrator Setup Wizard, Desktop Command Center, and Uninstaller (installs `M3MAR.exe`, `M3MARCore.exe`, `net48` + `net8.0-windows` Revit add-ins, icons, and offline guide cleanly into `C:\Program Files\M3MAR\`).
- `dist\M3MARCore.exe` — Standalone native Rust MCP server, scanner, Amirify fusion engine, and Win32 tray bridge (~830 KB).
- `dist\SHA256SUMS.txt` — SHA-256 checksums.

---

<p align="center">
  <a href="README.md"><img src="https://img.shields.io/badge/%D8%A7%D9%82%D8%B1%D8%A3%20%D8%A7%D9%84%D8%AA%D9%88%D8%AB%D9%8A%D9%82%20%D8%A7%D9%84%D9%83%D8%A7%D9%85%D9%84%20%D8%A8%D8%A7%D9%84%D8%B9%D8%B1%D8%A8%D9%8A%D8%A9-%E2%86%90-F5B841?style=for-the-badge" alt="اقرأ بالعربية"/></a>
</p>

<p align="center">MIT License © 2026 AMO</p>
