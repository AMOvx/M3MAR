# Universal Architectural & BIM Precision Standards

Apply these rigorous architectural, structural, tectonic, and documentation rules to **every Revit project** — regardless of typology (buildings, interiors, facades, pavilions, masterplans, structural systems, or detail sheets).

---

## 1. Datum, Grid & Structural Discipline

- **Establish Levels & Grids First:** Always anchor vertical elevations to named Revit `Level` datums (e.g., `L00 Ground +0.00m`, `L01 First +4.00m`, `L02 Roof +8.00m`) and horizontal organization to explicit structural `Grid` lines (`A, B, C...` / `1, 2, 3...`).
- **Clean Structural Alignment:** Columns align concentrically with grid intersections; beams connect center-to-center; floor slabs lock cleanly to wall cores or structural boundaries with zero arbitrary overlaps or thin sliver gaps.
- **Floor-to-Floor & Clear Heights:** Respect real structural depth (`slab + ceiling plenum ≈ 0.55–0.90 m`) so interior clear heights meet real architectural scale (`2.8–3.2 m` residential, `3.4–4.5 m` civic/commercial, `6.0 m+` double-height halls).

---

## 2. Human Anthropometrics & Universal Accessibility

- **Doors & Portals:** Minimum clear leaf width `0.90 m` (`1.00–1.20 m` primary entries, `1.80–2.40 m` double civic doors), standard height `2.10–2.40 m` (or full-height architectural portals aligned with transom datums).
- **Corridors & Circulation:** Minimum `1.20 m` private, `1.50–1.80 m` public wheelchair-turning clearance, `2.40–4.50 m+` galleries, lobbies, and primary axes.
- **Stairs (Blondel's Law `2R + T ≈ 0.62–0.65 m`):** Interior riser `0.155–0.175 m`, tread `0.28–0.30 m`; monumental/exterior riser `0.14–0.15 m`, tread `0.35–0.40 m`. Continuous handrails at `0.90–1.00 m`.
- **Universal Ramps:** Max `1:12 (8.33%)` slope, max `0.75 m` vertical rise per run, mandatory `1.50 × 1.50 m` flat landings, dual handrails and curb edge guards.
- **Human Eye Level (`revit_eye`):** `1.65 m` above finished floor or ground datum when inspecting interior/exterior sightlines and spatial enclosure.

---

## 3. Envelope, Materiality & Tectonic Craft

- **True Wall & Slab Assemblies:** Never model paper-thin zero-thickness planes; give exterior walls, glazing mullions, parapets, floor finishes, and roof assemblies physically credible thicknesses and layered `Material` assignments.
- **Solar & Climate Intelligence:** Orient glazing, deep overhangs, vertical fins, brise-soleil, courtyards, and shading louvers in direct response to site orientation and regional sun angles.
- **Collision-Free Placement:** Before placing doors, windows, furniture, structural elements, or site objects, verify clearances against adjacent walls, swings, circulation corridors, and structural piers via `M3Geo.ClearOfBoxes`.

---

## 4. 2D Detailing, Annotations & Studio Presentation QA

- **Line Hierarchy & Graphic Clarity:** Use explicit detail curves, filled regions, crop boxes, and clean `DisplayStyle` settings (`HiddenLine`, `ConsistentColors`, `Shaded`) for crisp architectural legibility.
- **Multi-Angle Visual Audit (`revit_eye`):** Never finish a phase without visually verifying:
  1. Plan view (circulation alignment, wall joins, clean openings, zero overlapping geometry)
  2. At least two opposing 3D Isometric views (overall massing, roof/parapet continuity, elevation locking)
  3. At least one Eye-Level (`1.65 m`) perspective (human scale, proportions, ceiling/soffit clearances)
- **BIM Hygiene:** Zero unresolved fatal Revit warnings, meaningful `Comments`/`Mark` tags per architectural system, and complete ElementId synchronization back to `m3mar-design/` + `Amirify`.
