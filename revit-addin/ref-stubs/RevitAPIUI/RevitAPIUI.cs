// Compile-time-only Autodesk RevitAPIUI metadata reference stub (NEVER deployed to Revit;
// at runtime Autodesk Revit binds directly to its own loaded RevitAPIUI.dll).
using System;
using System.Reflection;
using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;

[assembly: AssemblyTitle("RevitAPIUI")]
[assembly: AssemblyVersion("20.0.0.0")]

namespace Autodesk.Revit.UI.Events
{
    public class DialogBoxShowingEventArgs : EventArgs
    {
        public bool OverrideResult(int result) => true;
    }

    public class TaskDialogShowingEventArgs : DialogBoxShowingEventArgs
    {
        public string DialogId => "";
        public string Message => "";
    }

    public class MessageBoxShowingEventArgs : DialogBoxShowingEventArgs
    {
        public int DialogType => 0;
    }

    public class ViewActivatedEventArgs : EventArgs
    {
        public Document? Document => null;
    }
}

namespace Autodesk.Revit.UI
{
    public enum Result { Failed = -1, Succeeded = 0, Cancelled = 1 }

    public enum TaskDialogResult
    {
        None = 0, Ok = 1, Cancel = 2, Retry = 4, Yes = 6, No = 7, Close = 8,
        CommandLink1 = 1001, CommandLink2 = 1002, CommandLink3 = 1003, CommandLink4 = 1004
    }

    public class UIDocument
    {
        public Document Document => new Document();
        public View ActiveView { get; set; } = new View();
        public void RefreshActiveView() { }
    }

    public class UIApplication
    {
        public Application Application => new Application();
        public UIDocument? ActiveUIDocument => null;
    }

    public interface IExternalEventHandler
    {
        void Execute(UIApplication app);
        string GetName();
    }

    public class ExternalEvent
    {
        public static ExternalEvent Create(IExternalEventHandler handler) => throw new NotImplementedException();
        public void Raise() { }
    }

    public class ExternalCommandData
    {
        public UIApplication Application => new UIApplication();
    }

    public interface IExternalCommand
    {
        Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements);
    }

    public class RibbonItemData { public string ToolTip { get; set; } = ""; }
    public class PushButtonData : RibbonItemData
    {
        public PushButtonData(string name, string text, string assemblyName, string className) { }
    }
    public class RibbonItem { }
    public class RibbonPanel
    {
        public RibbonItem? AddItem(RibbonItemData itemData) => null;
    }

    public class UIControlledApplication
    {
        public ControlledApplication ControlledApplication => new ControlledApplication();
        public event EventHandler<Events.DialogBoxShowingEventArgs>? DialogBoxShowing { add { } remove { } }
        public event EventHandler<Events.ViewActivatedEventArgs>? ViewActivated { add { } remove { } }
        public void CreateRibbonTab(string tabName) { }
        public RibbonPanel CreateRibbonPanel(string tabName, string panelName) => new RibbonPanel();
    }

    public interface IExternalApplication
    {
        Result OnStartup(UIControlledApplication application);
        Result OnShutdown(UIControlledApplication application);
    }

    public static class TaskDialog
    {
        public static TaskDialogResult Show(string title, string mainInstruction) => TaskDialogResult.Ok;
    }
}
