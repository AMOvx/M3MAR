# M3MAR Revit 2020–2026 Precision API Reference

## 1. Built-In C# Prelude Available Inside `revit_execute` & `revit_batch`

Every C# script executed via `revit_execute` or `revit_batch` automatically has these namespaces and precision utilities injected in scope:

- **Live Context Variables:**
  - `UIApplication uiapp`
  - `UIDocument uidoc`
  - `Document doc`
  - `int revitYear` (`2020` through `2026`)
  - `List<long> createdIds` (append every created ElementId here for automatic Checkpoint & Amirify Ledger tracking)
  - `StringBuilder log` (append concise engineering metrics & diagnostics)
- **Helper `M3Units` (Eliminates Revit Internal-Feet Unit Errors):**
  - `M3Units.M(double meters)` → internal Revit feet (`meters / 0.3048`)
  - `M3Units.Mm(double mm)` → internal Revit feet (`mm / 304.8`)
  - `M3Units.Cm(double cm)` → internal Revit feet (`cm / 30.48`)
  - `M3Units.ToM(double feet)` → meters (`feet * 0.3048`)
  - `M3Units.Pt(double xM, double yM, double zM = 0)` → `XYZ` in internal feet
  - `M3Units.Deg(double degrees)` → radians
- **Helper `M3Terrain` (Universal Surface & Elevation Raycaster):**
  - `M3Terrain.TerrainZ(Document doc, double xFeet, double yFeet, double fallbackZ = 0)` — casts a vertical `ReferenceIntersector` ray against site `Toposolid` (2024–2026), `TopographySurface` (2020–2023), and `Floor` slabs to return exact elevation in feet.
  - `M3Terrain.PtOnGround(Document doc, double xMeters, double yMeters, double zOffsetMeters = 0)` — returns an `XYZ` locked cleanly to the exact surface elevation.
- **Helper `M3Geo` (Precision Curves, Loops, Offsets & Clearance Guards):**
  - `M3Geo.SampleCurve(Curve curve, double spacingMeters)` → `List<(XYZ Point, XYZ Tangent, XYZ Normal)>` for placing repeating bays, columns, louvers, mullions, fixtures, or furniture cleanly along any straight or curved geometry.
  - `M3Geo.ClosedLoop(params XYZ[] pts)` → validated closed `CurveLoop` (automatically checks Revit short-curve tolerance).
  - `M3Geo.OffsetPolyline(IList<XYZ> centerline, double halfWidthFeet)` → `(List<XYZ> LeftEdge, List<XYZ> RightEdge, CurveLoop RibbonLoop)` for curved slabs, walls, canopies, curbs, or circulation paths.
  - `M3Geo.ClearOfBoxes(XYZ pt, double radiusFeet, IEnumerable<BoundingBoxXYZ> obstacles)` → fast 3D clearance guard preventing accidental geometry intersections.
- **Helper `M3Climate` (Real Astronomical Solar Position & Shading Geometry):**
  - `M3Climate.SolarVector(double latitudeDeg, int dayOfYear, double localSolarHour)` → returns `SolarPosition` (`AltitudeDeg`, `AzimuthDeg`, `DirectionToSun` in Revit `+Y=North, +X=East, +Z=Up`, and `OptimalOverhangRatio`) so facades, louvers, overhangs, and mashrabiya screens align to true astronomical sun angles for any city on Earth!
- **Helper `M3Id` (Cross-Version Revit 2020–2026 ElementId Safe Wrapper):**
  - `M3Id.AsLong(ElementId id)` → works across Revit 2020–2023 (`IntegerValue`) and Revit 2024–2026 (`Value`).
  - `M3Id.FromLong(long val)` → constructs `ElementId` safely on every Revit year.

---

## 2. Version-Critical Revit API Matrix (2020–2026)

| Capability | Revit 2020–2023 (`net48`) | Revit 2024 (`net48`) | Revit 2025–2026 (`net8.0-windows`) |
| :--- | :--- | :--- | :--- |
| **ElementId integer** | `id.IntegerValue` (`int`) | `id.Value` (`long`) | `id.Value` (`long`) |
| **Site / Terrain** | `TopographySurface.Create(doc, pts)` | `Toposolid.Create(...)` + `GetSlabShapeEditor()` | `Toposolid.Create(...)` + `GetSlabShapeEditor()` (Top Plane support) |
| **Floor creation** | `doc.Create.NewFloor(...)` (2020–21) / `Floor.Create(...)` (2022–23) | `Floor.Create(doc, curveLoops, floorTypeId, levelId)` | `Floor.Create(doc, curveLoops, floorTypeId, levelId)` |
| **Walls & Openings** | `Wall.Create(doc, curve, wallTypeId, levelId, height, offset, flip, structural)` | Same | Same |
| **2D Detailing** | `doc.Create.NewDetailCurve(view, curve)` / `FilledRegion.Create(...)` | Same | Same |
| **Freeform / DirectShape** | `DirectShape.CreateElement(doc, new ElementId(BuiltInCategory.OST_GenericModel))` | Same | Same |

> Always call `revit_inspect_api` before invoking an unfamiliar overload on the running Revit version.

---

## 3. Core C# Authoring Discipline

- **Always call `doc.Regenerate()`** inside a transaction before querying geometry or bounding boxes of newly created elements.
- **Always activate `FamilySymbol` before placement:** `if (!symbol.IsActive) symbol.Activate();`
- **Tag every created element cleanly** with a structured `Comments` or `Mark` identifier (`ALL_MODEL_INSTANCE_COMMENTS`) so later refinement passes can select, modify, or replace any subsystem surgically via `revit_query`.
- **Keep transactions lean:** Group an entire architectural subsystem inside one `revit_batch` call so Revit regenerates once cleanly and the student gets **one single `Ctrl+Z` undo entry**.
