# M3MAR × Amirify Fusion Protocol

This project blends **Amirify** (persistent knowledge graph at `amirify-out/`) with **M3MAR** (precision local Codex ↔ Autodesk Revit 2020–2026 bridge).

## How Both Memory Systems Work Together

1. **Amirify (`amirify-out/graph.json` + `GRAPH_REPORT.md`):**
   - Indexes the project's full context: studio briefs, PDFs, notes, images, scripts, design specs, and cross-file relationships.
   - Always query it FIRST via `amirify query "<question>"` (or `revit_memory_sync` with `action: "amirify_query"`) instead of re-reading raw files.
2. **M3MAR Architectural Ledger (`m3mar-design/`):**
   - `m3mar-design/MASTERPLAN.md` — Project-wide spatial datum, grid, programmatic layout, and material palette (automatically indexed into Amirify).
   - `m3mar-design/BIM_STATE.md` — Active Revit model state, completed architectural phases, visual QA findings from `revit_eye`, and next refinements.
   - `m3mar-design/REVIT_LEDGER.json` — Exact mapping from named architectural systems/zones (e.g., `grids_levels`, `core_structure`, `envelope_facade`, `interior_l01`, `site_grading`) to exact Revit `ElementId` arrays.

## Mandatory Session Loop

1. **On Session Start:**
   - Call `revit_memory_sync(action="read")` to load `BIM_STATE.md`, `REVIT_LEDGER.json`, and top `Amirify` graph highlights in one compact call (~400 tokens).
   - Call `revit_context()` to verify the open Revit document matches the recorded ledger.
2. **When Continuing or Enhancing an Existing Project:**
   - Never recreate systems already tracked in `REVIT_LEDGER.json` — fetch their exact ElementIds via `revit_query` to modify, detail, or refine them surgically.
3. **After Every Completed Revit Phase:**
   - Call `revit_memory_sync(action="write", phase="...", summary="...", zone="...", element_ids=[...])` to persist changes into `BIM_STATE.md` and `REVIT_LEDGER.json`.
   - If the `amirify` CLI is available, run `amirify update .` so `amirify-out/graph.json` immediately links the updated BIM ledger with all project documents.
