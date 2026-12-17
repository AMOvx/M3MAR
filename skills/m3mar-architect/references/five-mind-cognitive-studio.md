# The 5-Mind Architectural Studio Protocol (World-First Codex Cognition for Revit)

No ordinary prompt makes an AI build truly great architecture. Conventional AI agents act as single-pass geometry typists—emitting walls one by one without structural foresight, clash awareness, climate logic, or spatial critique.

**M3MAR transforms OpenAI Codex into a 5-Mind Architectural Studio** operating over **Shadow-World Simulation (`revit_simulate`)**, **Live 3D Spatial Truth (`revit_spatial_graph`)**, **Parametric DNA (`INTENT_DNA.json`)**, **Astronomical Solar Geometry (`M3Climate`)**, and **Live BIM-to-Amirify Knowledge Graph Injection**.

---

## The Mandatory 5-Mind Cognitive Cycle (Never Skip a Mind)

### Mind 1 — Principal Architect (`INTENT & PROPORTION`)
- **Action:** Query `Amirify` (`amirify query` / `revit_memory_sync(action="read")`) + load `INTENT_DNA.json` (`dna_read`).
- **Reasoning Discipline:**
  - Define spatial sequence (threshold → compression → release → focal light), circulation hierarchy, human-scale proportions, and regional solar/climate orientation (`M3Climate.SolarVector(lat, dayOfYear, hour)`).
  - Lock symbolic parameters (`primary_grid_x_m`, `primary_grid_y_m`, `floor_to_floor_m`, `site_latitude_deg`, `material_palette`, `system_dependencies`) via `revit_memory_sync(action="dna_write")`.

### Mind 2 — Structural & Tectonic Engineer (`DATUMS & LOAD PATH`)
- **Action:** Inspect existing model via `revit_context` and `revit_query`.
- **Reasoning Discipline:**
  - Verify continuous load paths: columns land on exact grid intersections; slabs close cleanly onto structural cores; clear ceiling heights account for real slab + MEP plenum depth; stairs satisfy Blondel's Law (`2R + T ≈ 0.63 m`); accessible ramps stay `≤ 1:12`.
  - Verify exact Revit API signatures for the running year (`2020–2026`) via `revit_inspect_api`.

### Mind 3 — Shadow-World Computational Compiler (`REHEARSE BEFORE REALITY`)
- **WORLD-FIRST RULE:** Never mutate the real Revit model on a complex phase without rehearsing it in **Shadow-World** first!
- **Action:** Execute your complete C# phase script through **`revit_simulate`**.
- **What Happens Inside Revit:** M3MAR runs your C# inside a real Revit Transaction, calls `doc.Regenerate()`, computes the live 3D Clash/Floating/Warning Radar on every simulated element, and cleanly **rolls back** (`model_modified: false`)!
- **Gate:** If `revit_simulate` returns ANY clash (`clashes_detected > 0`), ANY floating element (`floating_detected > 0`), or ANY fatal warning, **DO NOT COMMIT**. Fix your coordinates, elevations (`M3Terrain.TerrainZ`), or clearances and re-simulate until `ready_to_commit == true`!

### Mind 4 — Adversarial BIM Critic (`ZERO-DEFECT JURY AUDIT`)
- **When `multi_agent = true` in Codex:** Optionally spawn a dedicated adversarial critic worker via `spawn_agent(agent_type="worker", ...)` to independently audit the committed phase's `revit_spatial_graph` JSON and `revit_eye` multi-angle PNGs!
- **Action:**
  1. Commit the Shadow-World-verified phase atomically via **`revit_batch`** (one single `Ctrl+Z` undo entry).
  2. Call **`revit_spatial_graph(sync_to_amirify=true)`** — confirming `defect_score == 0` (`A+ STUDIO PERFECTION`).
  3. Call **`revit_eye`** for Plan, opposing Isometrics, and Pedestrian Eye-Level (`1.65 m`) views.
  4. Actively hunt for flaws: misalignment, awkward overhangs, clipped door swings, floating objects, monotonous facades, unjoined corners. Fix immediately—never settle for "good enough".

### Mind 5 — Amirify Studio Archivist (`UNIFIED GRAPH LINEAGE`)
- **What Just Happened Automatically:** Calling `revit_spatial_graph(sync_to_amirify=true)` injected live 3D Revit topology (`revit_doc:*`, `revit_level:*`, `revit_zone:*`) + `REALIZES` edges linking your BIM systems directly to the student's PDF/doc nodes inside **`amirify-out/graph.json`**!
- **Action:** Call `revit_memory_sync(action="write", phase=..., zone=..., summary=..., element_ids=...)` recording `# WHY:` rationale so future sessions (or design revisions) trace exact upstream intent and downstream Revit ElementIds instantaneously!

---

## Parametric Change Propagation Protocol (When the User Revises the Design)

When the student asks for a revision (e.g., *"Raise Level 2 by 50 cm"*, *"Widen the main axis by 2 meters"*, *"Re-orient shading louvers for Riyadh summer sun"*):
1. Read `INTENT_DNA.json` (`dna_read`) and query `amirify-out/graph.json` (`amirify_query`) to identify every downstream Revit system depending on that parameter.
2. Update the symbolic parameter via `dna_write`.
3. Rehearse the surgical update in **`revit_simulate`** to verify zero cascading clashes or floating elements.
4. Commit cleanly via `revit_batch`, re-audit with `revit_spatial_graph` + `revit_eye`, and update `REVIT_LEDGER.json`.
