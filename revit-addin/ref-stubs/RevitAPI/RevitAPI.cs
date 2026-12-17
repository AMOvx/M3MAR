// Compile-time-only Autodesk RevitAPI metadata reference stub (NEVER deployed to Revit;
// at runtime Autodesk Revit binds directly to its own loaded RevitAPI.dll).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

[assembly: AssemblyTitle("RevitAPI")]
[assembly: AssemblyVersion("20.0.0.0")]

namespace Autodesk.Revit.Attributes
{
    public enum TransactionMode { Automatic = 0, Manual = 1, ReadOnly = 2 }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class TransactionAttribute : Attribute
    {
        public TransactionAttribute(TransactionMode mode) { }
    }
}

namespace Autodesk.Revit.ApplicationServices
{
    public class Application
    {
        public string VersionNumber => "";
        public string VersionName => "";
        public string FamilyTemplatePath => "";
        public DB.Document NewFamilyDocument(string templateFileName) => throw new NotImplementedException();
    }

    public class ControlledApplication
    {
        public string VersionNumber => "";
        public string VersionName => "";
        public event EventHandler<DB.Events.DocumentOpenedEventArgs>? DocumentOpened { add { } remove { } }
    }
}

namespace Autodesk.Revit.DB.Events
{
    public class DocumentOpenedEventArgs : EventArgs
    {
        public Document? Document => null;
    }
}

namespace Autodesk.Revit.DB
{
    public enum BuiltInCategory { INVALID = -1 }
    public enum BuiltInParameter { INVALID = -1 }
    public enum ViewType { Undefined = 0 }
    public enum ViewFamily { Invalid = 0 }
    public enum DisplayStyle { Undefined = 0 }
    public enum FindReferenceTarget { Element = 1, Mesh = 2, Edge = 4, Curve = 8, Face = 16, All = 31 }
    public enum FailureSeverity { None = 0, Warning = 1, Error = 2, DocumentCorruption = 3 }
    public enum FailureProcessingResult { Continue = 0, ProceedWithCommit = 1, ProceedWithRollBack = 2, WaitForUserInput = 3 }
    public enum TransactionStatus { Uninitialized = 0, Started = 1, RolledBack = 2, Committed = 3, Pending = 4, Error = 5, Proceed = 6 }
    public enum FamilySource { Project = 0, Family = 1 }
    public enum ExportRange { CurrentView = 0, VisibleRegionOfCurrentView = 1, SetOfViews = 2 }
    public enum FitDirectionType { Horizontal = 0, Vertical = 1 }
    public enum ImageFileType { BMP = 0, JPEGLossless = 1, JPEGMedium = 2, JPEGSmallest = 3, PNG = 4, TARGA = 5, TIFF = 6 }
    public enum ImageResolution { DPI_72 = 0, DPI_150 = 1, DPI_300 = 2, DPI_600 = 3 }
    public enum ZoomFitType { FitToPage = 0, Zoom = 1 }

    public class ElementId
    {
        public static ElementId InvalidElementId => new ElementId(-1);
        public ElementId(int id) { }
        public ElementId(long id) { }
        public ElementId(BuiltInCategory categoryId) { }
        public int IntegerValue => -1;
        public long Value => -1;
    }

    public class XYZ
    {
        public static XYZ Zero => new XYZ(0, 0, 0);
        public static XYZ BasisX => new XYZ(1, 0, 0);
        public static XYZ BasisY => new XYZ(0, 1, 0);
        public static XYZ BasisZ => new XYZ(0, 0, 1);
        public double X => 0;
        public double Y => 0;
        public double Z => 0;
        public XYZ(double x, double y, double z) { }
        public XYZ Normalize() => this;
        public XYZ Negate() => this;
        public double GetLength() => 0;
        public double DistanceTo(XYZ source) => 0;
        public double DotProduct(XYZ source) => 0;
        public XYZ CrossProduct(XYZ source) => this;
        public static XYZ operator +(XYZ a, XYZ b) => a;
        public static XYZ operator -(XYZ a, XYZ b) => a;
        public static XYZ operator *(XYZ a, double v) => a;
        public static XYZ operator *(double v, XYZ a) => a;
    }

    public class Transform
    {
        public XYZ BasisX => XYZ.BasisX;
        public XYZ BasisY => XYZ.BasisY;
        public XYZ BasisZ => XYZ.BasisZ;
        public XYZ Origin => XYZ.Zero;
    }

    public class BoundingBoxXYZ
    {
        public XYZ Min { get; set; } = XYZ.Zero;
        public XYZ Max { get; set; } = XYZ.Zero;
    }

    public abstract class Curve
    {
        public double Length => 0;
        public XYZ Evaluate(double parameter, bool normalized) => XYZ.Zero;
        public Transform ComputeDerivatives(double parameter, bool normalized) => new Transform();
        public XYZ GetEndPoint(int index) => XYZ.Zero;
    }

    public class Line : Curve
    {
        public static Line CreateBound(XYZ endpoint1, XYZ endpoint2) => throw new NotImplementedException();
    }

    public class CurveLoop
    {
        public void Append(Curve curve) { }
    }

    public class Location { }
    public class LocationPoint : Location { public XYZ Point => XYZ.Zero; }
    public class LocationCurve : Location { public Curve Curve => throw new NotImplementedException(); }

    public class Definition { public string Name => ""; }
    public class Parameter
    {
        public Definition? Definition => null;
        public bool HasValue => false;
        public string? AsString() => null;
        public string? AsValueString() => null;
    }

    public class ParameterSet : IEnumerable
    {
        public IEnumerator GetEnumerator() => Array.Empty<Parameter>().GetEnumerator();
    }

    public class Category
    {
        public string Name => "";
        public ElementId Id => ElementId.InvalidElementId;
    }

    public class Element
    {
        public ElementId Id => ElementId.InvalidElementId;
        public virtual string Name { get; set; } = "";
        public Category? Category => null;
        public ElementId LevelId => ElementId.InvalidElementId;
        public Location? Location => null;
        public ParameterSet Parameters => new ParameterSet();
        public ElementId GetTypeId() => ElementId.InvalidElementId;
        public BoundingBoxXYZ? get_BoundingBox(View? view) => null;
        public Parameter? get_Parameter(BuiltInParameter parameterId) => null;
    }

    public class ElementType : Element { public string FamilyName => ""; }
    public class Level : Element { public double Elevation => 0; }
    public class Grid : Element { }
    public class Family : Element { public Category? FamilyCategory => null; }
    public class ElementSet : IEnumerable { public IEnumerator GetEnumerator() => Array.Empty<Element>().GetEnumerator(); }

    public class View : Element
    {
        public bool IsTemplate => false;
        public ViewType ViewType => ViewType.Undefined;
        public DisplayStyle DisplayStyle { get; set; }
    }

    public class ViewFamilyType : ElementType { public ViewFamily ViewFamily => ViewFamily.Invalid; }

    public class ViewOrientation3D
    {
        public ViewOrientation3D(XYZ eyePosition, XYZ upDirection, XYZ forwardDirection) { }
    }

    public class View3D : View
    {
        public bool IsPerspective => false;
        public bool IsLocked => false;
        public void Unlock() { }
        public void SetOrientation(ViewOrientation3D newViewOrientation3D) { }
        public static View3D CreatePerspective(Document document, ElementId viewFamilyTypeId) => throw new NotImplementedException();
        public static View3D CreateIsometric(Document document, ElementId viewFamilyTypeId) => throw new NotImplementedException();
    }

    public class ElementFilter { }
    public class ElementMulticategoryFilter : ElementFilter
    {
        public ElementMulticategoryFilter(ICollection<ElementId> categoryIds) { }
    }

    public class Reference { public XYZ GlobalPoint => XYZ.Zero; }
    public class ReferenceWithContext { public Reference GetReference() => new Reference(); }

    public class ReferenceIntersector
    {
        public ReferenceIntersector(ElementFilter filter, FindReferenceTarget targetType, View3D view3d) { }
        public ReferenceWithContext? FindNearest(XYZ origin, XYZ direction) => null;
    }

    public class FilteredElementCollector : IEnumerable<Element>
    {
        public FilteredElementCollector(Document document) { }
        public FilteredElementCollector OfClass(Type type) => this;
        public FilteredElementCollector OfCategory(BuiltInCategory category) => this;
        public FilteredElementCollector WhereElementIsNotElementType() => this;
        public IList<Element> ToElements() => new List<Element>();
        public IEnumerator<Element> GetEnumerator() => ToElements().GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public class FailureMessage { public string GetDescriptionText() => ""; }
    public class FailureMessageAccessor
    {
        public FailureSeverity GetSeverity() => FailureSeverity.None;
        public string GetDescriptionText() => "";
        public bool HasResolutions() => false;
    }

    public class FailuresAccessor
    {
        public IList<FailureMessageAccessor> GetFailureMessages() => new List<FailureMessageAccessor>();
        public void DeleteWarning(FailureMessageAccessor failure) { }
        public void ResolveFailure(FailureMessageAccessor failure) { }
    }

    public interface IFailuresPreprocessor
    {
        FailureProcessingResult PreprocessFailures(FailuresAccessor failuresAccessor);
    }

    public class FailureHandlingOptions
    {
        public FailureHandlingOptions SetFailuresPreprocessor(IFailuresPreprocessor preprocessor) => this;
        public FailureHandlingOptions SetClearAfterRollback(bool flag) => this;
    }

    public class Transaction : IDisposable
    {
        public Transaction(Document document, string name) { }
        public TransactionStatus Start() => TransactionStatus.Started;
        public TransactionStatus Commit() => TransactionStatus.Committed;
        public TransactionStatus RollBack() => TransactionStatus.RolledBack;
        public bool HasStarted() => false;
        public bool HasEnded() => false;
        public FailureHandlingOptions GetFailureHandlingOptions() => new FailureHandlingOptions();
        public void SetFailureHandlingOptions(FailureHandlingOptions options) { }
        public void Dispose() { }
    }

    public class TransactionGroup : IDisposable
    {
        public TransactionGroup(Document document, string transGroupName) { }
        public TransactionStatus Start() => TransactionStatus.Started;
        public TransactionStatus Assimilate() => TransactionStatus.Committed;
        public TransactionStatus RollBack() => TransactionStatus.RolledBack;
        public void Dispose() { }
    }

    public class SaveAsOptions { public bool OverwriteExistingFile { get; set; } }

    public interface IFamilyLoadOptions
    {
        bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues);
        bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues);
    }

    public class ImageExportOptions
    {
        public ExportRange ExportRange { get; set; }
        public string FilePath { get; set; } = "";
        public FitDirectionType FitDirection { get; set; }
        public ImageFileType HLRandWFViewsFileType { get; set; }
        public ImageFileType ShadowViewsFileType { get; set; }
        public ImageResolution ImageResolution { get; set; }
        public ZoomFitType ZoomType { get; set; }
        public int PixelSize { get; set; }
        public void SetViewsAndSheets(IList<ElementId> viewsAndSheets) { }
    }

    public class Document
    {
        public string Title => "";
        public string PathName => "";
        public bool IsFamilyDocument => false;
        public ApplicationServices.Application Application => new ApplicationServices.Application();
        public Element? GetElement(ElementId id) => null;
        public IList<FailureMessage> GetWarnings() => new List<FailureMessage>();
        public void Regenerate() { }
        public ICollection<ElementId> Delete(ICollection<ElementId> elementIds) => new List<ElementId>();
        public void SaveAs(string filepath, SaveAsOptions options) { }
        public bool Close(bool saveModified) => true;
        public bool LoadFamily(string filename, IFamilyLoadOptions familyLoadOptions, out Family? family) { family = null; return false; }
        public void ExportImage(ImageExportOptions options) { }
    }
}
