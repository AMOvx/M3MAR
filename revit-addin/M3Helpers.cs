using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Autodesk.Revit.DB;

namespace M3MAR.RevitAddin
{
    /// <summary>
    /// Precision unit helpers eliminating Revit internal-feet conversion bugs.
    /// Automatically imported inside every M3MAR dynamic C# execution.
    /// </summary>
    public static class M3Units
    {
        private const double FeetPerMeter = 1.0 / 0.3048;

        public static double M(double meters) => meters * FeetPerMeter;
        public static double Cm(double cm) => (cm / 100.0) * FeetPerMeter;
        public static double Mm(double mm) => (mm / 1000.0) * FeetPerMeter;
        public static double ToM(double feet) => feet * 0.3048;
        public static double ToMm(double feet) => feet * 304.8;
        public static double Deg(double degrees) => degrees * Math.PI / 180.0;
        public static XYZ Pt(double xMeters, double yMeters, double zMeters = 0.0)
            => new XYZ(M(xMeters), M(yMeters), M(zMeters));
    }

    /// <summary>
    /// Runtime enum resolver — guarantees 100% authentic Autodesk Revit enum integer values
    /// across Revit 2020, 2021, 2022, 2023, 2024, 2025, and 2026 without compile-time enum drift.
    /// </summary>
    internal static class M3Enum
    {
        public static T Parse<T>(string name) where T : struct
            => (T)Enum.Parse(typeof(T), name, true);

        public static bool TryParse<T>(string name, out T val) where T : struct
            => Enum.TryParse(name, true, out val);
    }

    /// <summary>
    /// Cross-version ElementId helper working identically across Revit 2020-2023 (IntegerValue)
    /// and Revit 2024-2026 (Value: Int64).
    /// </summary>
    public static class M3Id
    {
        private static readonly PropertyInfo? ValueProp = typeof(ElementId).GetProperty("Value");
        private static readonly PropertyInfo? IntProp = typeof(ElementId).GetProperty("IntegerValue");
        private static readonly ConstructorInfo? LongCtor = typeof(ElementId).GetConstructor(new[] { typeof(long) });
        private static readonly ConstructorInfo? IntCtor = typeof(ElementId).GetConstructor(new[] { typeof(int) });

        public static long AsLong(ElementId? id)
        {
            if (id == null || id == ElementId.InvalidElementId) return -1;
            if (ValueProp != null) return Convert.ToInt64(ValueProp.GetValue(id));
            if (IntProp != null) return Convert.ToInt64(IntProp.GetValue(id));
            return -1;
        }

        public static ElementId FromLong(long val)
        {
            if (val < 0) return ElementId.InvalidElementId;
            if (LongCtor != null) return (ElementId)LongCtor.Invoke(new object[] { val });
            if (IntCtor != null) return (ElementId)IntCtor.Invoke(new object[] { unchecked((int)val) });
            return ElementId.InvalidElementId;
        }
    }

    /// <summary>
    /// Universal vertical elevation raycaster locking any coordinate cleanly onto site terrain
    /// (Toposolid on Revit 2024-2026, TopographySurface on Revit 2020-2023, or Floors/Roofs).
    /// </summary>
    public static class M3Terrain
    {
        public static double TerrainZ(Document doc, double xFeet, double yFeet, double fallbackZFeet = 0.0)
        {
            try
            {
                View3D? view3d = new FilteredElementCollector(doc)
                    .OfClass(typeof(View3D))
                    .Cast<View3D>()
                    .FirstOrDefault(v => !v.IsTemplate && !v.IsPerspective);

                if (view3d == null) return fallbackZFeet;

                var catIds = new List<ElementId>();
                foreach (string catName in new[] { "OST_Toposolid", "OST_Topography", "OST_Floors", "OST_Site" })
                {
                    if (M3Enum.TryParse<BuiltInCategory>(catName, out var bic))
                    {
                        catIds.Add(new ElementId(bic));
                    }
                }
                if (catIds.Count == 0) return fallbackZFeet;

                var filter = new ElementMulticategoryFilter(catIds);
                var faceTarget = M3Enum.Parse<FindReferenceTarget>("Face");
                var intersector = new ReferenceIntersector(filter, faceTarget, view3d);
                var hit = intersector.FindNearest(new XYZ(xFeet, yFeet, 1000.0), XYZ.BasisZ.Negate());
                if (hit != null)
                {
                    return hit.GetReference().GlobalPoint.Z;
                }
            }
            catch { }
            return fallbackZFeet;
        }

        public static XYZ PtOnGround(Document doc, double xMeters, double yMeters, double zOffsetMeters = 0.0)
        {
            double x = M3Units.M(xMeters);
            double y = M3Units.M(yMeters);
            double z = TerrainZ(doc, x, y, 0.0) + M3Units.M(zOffsetMeters);
            return new XYZ(x, y, z);
        }
    }

    /// <summary>
    /// Precision curve sampling, loop construction, ribbon offsets, and 3D clearance guards.
    /// </summary>
    public static class M3Geo
    {
        public sealed class CurveSample
        {
            public XYZ Point { get; set; } = XYZ.Zero;
            public XYZ Tangent { get; set; } = XYZ.BasisX;
            public XYZ Normal { get; set; } = XYZ.BasisY;
        }

        public static List<CurveSample> SampleCurve(Curve curve, double spacingMeters)
        {
            var result = new List<CurveSample>();
            double len = curve.Length;
            double step = Math.Max(M3Units.M(spacingMeters), 0.1);
            int count = Math.Max(1, (int)Math.Floor(len / step));

            for (int i = 0; i <= count; i++)
            {
                double norm = count == 0 ? 0.0 : (double)i / count;
                XYZ pt = curve.Evaluate(norm, true);
                Transform deriv = curve.ComputeDerivatives(norm, true);
                XYZ tan = deriv.BasisX.Normalize();
                XYZ nrm = new XYZ(-tan.Y, tan.X, 0.0);
                nrm = nrm.GetLength() > 1e-6 ? nrm.Normalize() : XYZ.BasisY;
                result.Add(new CurveSample { Point = pt, Tangent = tan, Normal = nrm });
            }
            return result;
        }

        public static CurveLoop ClosedLoop(params XYZ[] pts)
        {
            var loop = new CurveLoop();
            if (pts.Length < 3) throw new ArgumentException("ClosedLoop requires at least 3 points.");
            for (int i = 0; i < pts.Length; i++)
            {
                XYZ a = pts[i];
                XYZ b = pts[(i + 1) % pts.Length];
                if (a.DistanceTo(b) > 0.005)
                {
                    loop.Append(Line.CreateBound(a, b));
                }
            }
            return loop;
        }

        public static CurveLoop OffsetRibbonLoop(IList<XYZ> centerline, double halfWidthFeet)
        {
            if (centerline.Count < 2) throw new ArgumentException("Centerline requires at least 2 points.");
            var left = new List<XYZ>();
            var right = new List<XYZ>();

            for (int i = 0; i < centerline.Count; i++)
            {
                XYZ dir;
                if (i == 0) dir = (centerline[1] - centerline[0]).Normalize();
                else if (i == centerline.Count - 1) dir = (centerline[i] - centerline[i - 1]).Normalize();
                else dir = ((centerline[i] - centerline[i - 1]).Normalize() + (centerline[i + 1] - centerline[i]).Normalize()).Normalize();

                XYZ nrm = new XYZ(-dir.Y, dir.X, 0.0);
                nrm = nrm.GetLength() > 1e-6 ? nrm.Normalize() : XYZ.BasisY;
                left.Add(centerline[i] + nrm * halfWidthFeet);
                right.Add(centerline[i] - nrm * halfWidthFeet);
            }

            var poly = new List<XYZ>(left);
            right.Reverse();
            poly.AddRange(right);
            return ClosedLoop(poly.ToArray());
        }

        public static bool ClearOfBoxes(XYZ pt, double radiusFeet, IEnumerable<BoundingBoxXYZ> obstacles)
        {
            foreach (var box in obstacles)
            {
                if (box == null) continue;
                if (pt.X >= box.Min.X - radiusFeet && pt.X <= box.Max.X + radiusFeet &&
                    pt.Y >= box.Min.Y - radiusFeet && pt.Y <= box.Max.Y + radiusFeet)
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// Real Astronomical Solar Position & Shading Geometry Engine built directly into Revit's C# prelude.
    /// Allows Codex to orient facades, louvers, overhangs, courtyards, and mashrabiya screens to exact
    /// solar azimuth/altitude vectors for any latitude/longitude & date/time on Earth.
    /// </summary>
    public static class M3Climate
    {
        public sealed class SolarPosition
        {
            public double AltitudeDeg { get; set; }
            public double AzimuthDeg { get; set; }
            public XYZ DirectionToSun { get; set; } = XYZ.BasisZ;
            public double OptimalOverhangRatio { get; set; } // depth / window_height for full midday shade
        }

        /// <summary>
        /// Computes astronomical sun vector (Revit Project North = +Y, East = +X, Up = +Z).
        /// Example cities: Riyadh (24.71, 46.68), Cairo (30.04, 31.24), Amman (31.95, 35.91),
        /// Dubai (25.20, 55.27), London (51.51, -0.13).
        /// </summary>
        public static SolarPosition SolarVector(double latitudeDeg, int dayOfYear, double localSolarHour)
        {
            double lat = M3Units.Deg(latitudeDeg);
            // Cooper's solar declination formula (accurate within ~0.5 deg)
            double decl = M3Units.Deg(23.45 * Math.Sin(M3Units.Deg(360.0 * (284 + dayOfYear) / 365.0)));
            double hourAngle = M3Units.Deg(15.0 * (localSolarHour - 12.0));

            double sinAlt = Math.Sin(lat) * Math.Sin(decl) + Math.Cos(lat) * Math.Cos(decl) * Math.Cos(hourAngle);
            sinAlt = Math.Max(-1.0, Math.Min(1.0, sinAlt));
            double alt = Math.Asin(sinAlt);

            double cosAz = (Math.Sin(decl) - Math.Sin(alt) * Math.Sin(lat)) / Math.Max(1e-6, Math.Cos(alt) * Math.Cos(lat));
            cosAz = Math.Max(-1.0, Math.Min(1.0, cosAz));
            double az = Math.Acos(cosAz);
            if (hourAngle > 0) az = 2.0 * Math.PI - az; // Afternoon -> West

            // Revit coordinate frame: +Y = North, +X = East, +Z = Up
            double cosAlt = Math.Cos(alt);
            XYZ dir = new XYZ(cosAlt * Math.Sin(az), cosAlt * Math.Cos(az), Math.Sin(alt)).Normalize();
            double altDeg = alt * 180.0 / Math.PI;
            double overhang = altDeg > 8.0 ? Math.Round(1.0 / Math.Tan(alt), 3) : 2.5;

            return new SolarPosition
            {
                AltitudeDeg = Math.Round(altDeg, 2),
                AzimuthDeg = Math.Round(az * 180.0 / Math.PI, 2),
                DirectionToSun = dir,
                OptimalOverhangRatio = overhang
            };
        }
    }
}
