using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

#if REVIT_NET8
using System.Runtime.Loader;
#else
using System.CodeDom.Compiler;
using Microsoft.CSharp;
#endif

namespace M3MAR.RevitAddin
{
    public sealed class RoslynExecResult
    {
        public bool Success { get; set; }
        public string Log { get; set; } = string.Empty;
        public string Error { get; set; } = string.Empty;
        public List<long> CreatedIds { get; set; } = new();
    }

    /// <summary>
    /// Zero-Conflict Dynamic C# Engine for Autodesk Revit 2020-2026:
    ///  - Revit 2020-2024 (net48): Uses built-in Windows CSharpCodeProvider (0 NuGet DLL conflicts!).
    ///  - Revit 2025-2026 (net8.0-windows): Dynamically binds Revit's own bundled Roslyn
    ///    (Microsoft.CodeAnalysis.CSharp.dll) OR invokes installed .NET SDK csc.dll, then executes
    ///    the emitted assembly inside an unloadable collectible AssemblyLoadContext (zero leaks, zero DLL hell!).
    /// </summary>
    public static class M3RoslynEngine
    {
        private const string ProjectScriptHeader = @"using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using M3MAR.RevitAddin;

namespace M3MAR.DynamicScripts
{
    public static class ScriptRunner
    {
        public static void Run(UIApplication uiapp, UIDocument uidoc, Document doc, int revitYear, List<long> createdIds, StringBuilder log)
        {
";

        private const string FamilyScriptHeader = @"using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using Autodesk.Revit.DB;
using Autodesk.Revit.ApplicationServices;
using M3MAR.RevitAddin;

namespace M3MAR.DynamicScripts
{
    public static class FamilyScriptRunner
    {
        public static void Run(Document familyDoc, Application app, int revitYear, StringBuilder log)
        {
";

        private const string ScriptFooter = @"
        }
    }
}
";

        private static List<string> CollectReferencePaths()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var paths = new List<string>();

            void TryAdd(string? p)
            {
                if (string.IsNullOrWhiteSpace(p) || !File.Exists(p)) return;
                if (seen.Add(p!)) paths.Add(p!);
            }

            TryAdd(typeof(Document).Assembly.Location);
            TryAdd(typeof(UIApplication).Assembly.Location);
            TryAdd(typeof(M3Units).Assembly.Location);
            TryAdd(typeof(object).Assembly.Location);
            TryAdd(typeof(Enumerable).Assembly.Location);
            TryAdd(typeof(List<>).Assembly.Location);

            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.IsDynamic) continue;
                string? loc = null;
                try { loc = asm.Location; } catch { }
                if (string.IsNullOrEmpty(loc)) continue;

                string name = asm.GetName().Name ?? string.Empty;
                if (name.StartsWith("System", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("netstandard", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("mscorlib", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("RevitAPI", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("M3MAR", StringComparison.OrdinalIgnoreCase))
                {
                    TryAdd(loc);
                }
            }

            return paths;
        }

        public static RoslynExecResult ExecuteProjectCode(UIApplication uiapp, int revitYear, string userCode)
        {
            int headerLines = ProjectScriptHeader.Split('\n').Length - 1;
            string fullSource = ProjectScriptHeader + userCode + ScriptFooter;
            var res = new RoslynExecResult();
            var createdIds = new List<long>();
            var log = new StringBuilder();

            UIDocument uidoc = uiapp.ActiveUIDocument!;
            Document doc = uidoc.Document;

            if (!CompileAndInvoke(fullSource, headerLines, "M3MAR.DynamicScripts.ScriptRunner", "Run",
                new object[] { uiapp, uidoc, doc, revitYear, createdIds, log }, out string err))
            {
                M3RevitLogger.Error("ROSLYN", $"Project script failed: {err}");
                res.Success = false;
                res.Error = err;
                res.Log = log.ToString().Trim();
                return res;
            }

            res.Success = true;
            res.Log = log.ToString().Trim();
            res.CreatedIds = createdIds;
            return res;
        }

        public static RoslynExecResult ExecuteFamilyCode(Document familyDoc, int revitYear, string userCode)
        {
            int headerLines = FamilyScriptHeader.Split('\n').Length - 1;
            string fullSource = FamilyScriptHeader + userCode + ScriptFooter;
            var res = new RoslynExecResult();
            var log = new StringBuilder();

            if (!CompileAndInvoke(fullSource, headerLines, "M3MAR.DynamicScripts.FamilyScriptRunner", "Run",
                new object[] { familyDoc, familyDoc.Application, revitYear, log }, out string err))
            {
                M3RevitLogger.Error("ROSLYN", $"Family script failed: {err}");
                res.Success = false;
                res.Error = err;
                res.Log = log.ToString().Trim();
                return res;
            }

            res.Success = true;
            res.Log = log.ToString().Trim();
            return res;
        }

        private static bool CompileAndInvoke(
            string fullSource,
            int headerLineOffset,
            string typeName,
            string methodName,
            object[] args,
            out string error)
        {
            error = string.Empty;
#if REVIT_NET48
            try
            {
                using var provider = new CSharpCodeProvider();
                var cp = new CompilerParameters
                {
                    GenerateInMemory = true,
                    GenerateExecutable = false,
                    TreatWarningsAsErrors = false
                };
                foreach (string r in CollectReferencePaths()) cp.ReferencedAssemblies.Add(r);

                CompilerResults cr = provider.CompileAssemblyFromSource(cp, fullSource);
                if (cr.Errors.HasErrors)
                {
                    var sb = new StringBuilder("C# compilation error:\n");
                    foreach (CompilerError ce in cr.Errors)
                    {
                        if (ce.IsWarning) continue;
                        int userLine = Math.Max(1, ce.Line - headerLineOffset);
                        sb.AppendLine($"  Line {userLine} ({ce.ErrorNumber}): {ce.ErrorText}");
                    }
                    error = sb.ToString().Trim();
                    return false;
                }

                Type? t = cr.CompiledAssembly.GetType(typeName);
                MethodInfo? m = t?.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
                if (m == null) { error = $"Entry point {typeName}.{methodName} missing."; return false; }
                m.Invoke(null, args);
                return true;
            }
            catch (TargetInvocationException tie)
            {
                var inner = tie.InnerException ?? tie;
                error = $"{inner.GetType().Name}: {inner.Message}\n{inner.StackTrace}";
                return false;
            }
            catch (Exception ex)
            {
                error = $"{ex.GetType().Name}: {ex.Message}";
                return false;
            }
#else
            // Revit 2025-2026 (.NET 8): Tier 1 in-process Revit/Dynamo Roslyn via reflection -> Tier 2 dotnet SDK csc.dll
            if (!TryCompileWithRevitRoslyn(fullSource, headerLineOffset, out byte[]? peBytes, out string roslynErr))
            {
                if (!TryCompileWithDotnetCsc(fullSource, headerLineOffset, out peBytes, out string cscErr))
                {
                    error = string.IsNullOrWhiteSpace(roslynErr) ? cscErr : $"{roslynErr}\n(Fallback compiler: {cscErr})";
                    return false;
                }
            }

            var alc = new CollectibleScriptContext();
            try
            {
                using var ms = new MemoryStream(peBytes!);
                Assembly asm = alc.LoadFromStream(ms);
                Type? t = asm.GetType(typeName);
                MethodInfo? m = t?.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
                if (m == null) { error = $"Entry point {typeName}.{methodName} missing."; return false; }
                m.Invoke(null, args);
                return true;
            }
            catch (TargetInvocationException tie)
            {
                var inner = tie.InnerException ?? tie;
                error = $"{inner.GetType().Name}: {inner.Message}\n{inner.StackTrace}";
                return false;
            }
            catch (Exception ex)
            {
                error = $"{ex.GetType().Name}: {ex.Message}";
                return false;
            }
            finally
            {
                alc.Unload();
            }
#endif
        }

#if REVIT_NET8
        private sealed class CollectibleScriptContext : AssemblyLoadContext
        {
            public CollectibleScriptContext() : base(isCollectible: true) { }
            protected override Assembly? Load(AssemblyName assemblyName) => null;
        }

        /// <summary>
        /// Dynamically locates Microsoft.CodeAnalysis.CSharp already loaded by Revit 2025/2026
        /// (or bundled inside Revit's install directory / Dynamo) — zero version clashes with Revit!
        /// </summary>
        private static bool TryCompileWithRevitRoslyn(string source, int headerLineOffset, out byte[]? peBytes, out string error)
        {
            peBytes = null;
            error = string.Empty;
            try
            {
                Assembly? csharpAsm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, "Microsoft.CodeAnalysis.CSharp", StringComparison.OrdinalIgnoreCase));
                Assembly? coreAsm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, "Microsoft.CodeAnalysis", StringComparison.OrdinalIgnoreCase));

                if (csharpAsm == null || coreAsm == null)
                {
                    // Probe Revit installation root & AddIns/DynamoRevit for matching .NET 8 Roslyn
                    string revitDir = Path.GetDirectoryName(typeof(Document).Assembly.Location) ?? string.Empty;
                    string[] probeDirs =
                    {
                        revitDir,
                        Path.Combine(revitDir, "AddIns", "DynamoForRevit"),
                        Path.Combine(revitDir, "AddIns", "DynamoForRevit", "Revit")
                    };
                    foreach (string d in probeDirs)
                    {
                        string csPath = Path.Combine(d, "Microsoft.CodeAnalysis.CSharp.dll");
                        string coPath = Path.Combine(d, "Microsoft.CodeAnalysis.dll");
                        if (File.Exists(csPath) && File.Exists(coPath))
                        {
                            coreAsm = AssemblyLoadContext.Default.LoadFromAssemblyPath(coPath);
                            csharpAsm = AssemblyLoadContext.Default.LoadFromAssemblyPath(csPath);
                            break;
                        }
                    }
                }

                if (csharpAsm == null || coreAsm == null)
                {
                    return false;
                }

                Type? syntaxTreeType = csharpAsm.GetType("Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree");
                Type? compType = csharpAsm.GetType("Microsoft.CodeAnalysis.CSharp.CSharpCompilation");
                Type? compOptsType = csharpAsm.GetType("Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions");
                Type? outKindType = coreAsm.GetType("Microsoft.CodeAnalysis.OutputKind");
                Type? metaRefType = coreAsm.GetType("Microsoft.CodeAnalysis.MetadataReference");
                Type? syntaxBaseType = coreAsm.GetType("Microsoft.CodeAnalysis.SyntaxTree");

                if (syntaxTreeType == null || compType == null || compOptsType == null || outKindType == null || metaRefType == null || syntaxBaseType == null)
                {
                    return false;
                }

                // ParseText(string text, ...)
                MethodInfo? parseMethod = syntaxTreeType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "ParseText" && m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType == typeof(string));
                if (parseMethod == null) return false;
                object?[] parseArgs = new object?[parseMethod.GetParameters().Length];
                parseArgs[0] = source;
                for (int i = 1; i < parseArgs.Length; i++) parseArgs[i] = Type.Missing;
                object? tree = parseMethod.Invoke(null, parseArgs);
                if (tree == null) return false;

                // MetadataReference.CreateFromFile(string path, ...)
                MethodInfo? createRef = metaRefType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "CreateFromFile" && m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType == typeof(string));
                if (createRef == null) return false;

                var refListType = typeof(List<>).MakeGenericType(metaRefType);
                var refList = Activator.CreateInstance(refListType)!;
                MethodInfo addRef = refListType.GetMethod("Add")!;
                foreach (string rPath in CollectReferencePaths())
                {
                    try
                    {
                        object?[] rArgs = new object?[createRef.GetParameters().Length];
                        rArgs[0] = rPath;
                        for (int i = 1; i < rArgs.Length; i++) rArgs[i] = Type.Missing;
                        object? mr = createRef.Invoke(null, rArgs);
                        if (mr != null) addRef.Invoke(refList, new[] { mr });
                    }
                    catch { }
                }

                Array treeArr = Array.CreateInstance(syntaxBaseType, 1);
                treeArr.SetValue(tree, 0);

                // new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, ...)
                ConstructorInfo? optsCtor = compOptsType.GetConstructors()
                    .FirstOrDefault(c => c.GetParameters().Length >= 1 && c.GetParameters()[0].ParameterType == outKindType);
                if (optsCtor == null) return false;
                object?[] oArgs = new object?[optsCtor.GetParameters().Length];
                oArgs[0] = Enum.Parse(outKindType, "DynamicallyLinkedLibrary");
                for (int i = 1; i < oArgs.Length; i++) oArgs[i] = Type.Missing;
                object compOpts = optsCtor.Invoke(oArgs);

                // CSharpCompilation.Create(string, IEnumerable<SyntaxTree>, IEnumerable<MetadataReference>, CSharpCompilationOptions)
                MethodInfo? createComp = compType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "Create" && m.GetParameters().Length == 4);
                if (createComp == null) return false;

                object? compilation = createComp.Invoke(null, new object?[]
                {
                    "M3Script_" + Guid.NewGuid().ToString("N"),
                    treeArr,
                    refList,
                    compOpts
                });
                if (compilation == null) return false;

                using var ms = new MemoryStream();
                MethodInfo? emitMethod = compilation.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "Emit" && m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType == typeof(Stream));
                if (emitMethod == null) return false;

                object?[] eArgs = new object?[emitMethod.GetParameters().Length];
                eArgs[0] = ms;
                for (int i = 1; i < eArgs.Length; i++) eArgs[i] = Type.Missing;
                object? emitResult = emitMethod.Invoke(compilation, eArgs);
                if (emitResult == null) return false;

                bool success = (bool)(emitResult.GetType().GetProperty("Success")?.GetValue(emitResult) ?? false);
                if (!success)
                {
                    var sb = new StringBuilder("C# compilation error:\n");
                    if (emitResult.GetType().GetProperty("Diagnostics")?.GetValue(emitResult) is System.Collections.IEnumerable diags)
                    {
                        foreach (object d in diags)
                        {
                            string sev = d.GetType().GetProperty("Severity")?.GetValue(d)?.ToString() ?? "";
                            if (!sev.Equals("Error", StringComparison.OrdinalIgnoreCase)) continue;
                            sb.AppendLine("  " + d.ToString());
                        }
                    }
                    error = sb.ToString().Trim();
                    return false;
                }

                peBytes = ms.ToArray();
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Out-of-process .NET SDK Roslyn (csc.dll) fallback — zero in-process assembly footprint!
        /// </summary>
        private static bool TryCompileWithDotnetCsc(string source, int headerLineOffset, out byte[]? peBytes, out string error)
        {
            peBytes = null;
            error = string.Empty;
            string? cscDll = FindDotnetSdkCsc();
            if (string.IsNullOrEmpty(cscDll))
            {
                error = "Could not locate Roslyn compiler inside Revit or .NET SDK. Ensure .NET 8/9 SDK or Revit Dynamo Roslyn is available.";
                return false;
            }

            string tmpDir = Path.Combine(Path.GetTempPath(), "M3MAR_Compile_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            try
            {
                string srcFile = Path.Combine(tmpDir, "Script.cs");
                string outDll = Path.Combine(tmpDir, "Script.dll");
                string rspFile = Path.Combine(tmpDir, "args.rsp");
                File.WriteAllText(srcFile, source, Encoding.UTF8);

                var rsp = new StringBuilder();
                rsp.AppendLine("-target:library");
                rsp.AppendLine("-nologo");
                rsp.AppendLine("-optimize+");
                rsp.AppendLine("-langversion:latest");
                rsp.AppendLine($"-out:\"{outDll}\"");
                foreach (string r in CollectReferencePaths()) rsp.AppendLine($"-r:\"{r}\"");
                rsp.AppendLine($"\"{srcFile}\"");
                File.WriteAllText(rspFile, rsp.ToString(), Encoding.UTF8);

                var psi = new ProcessStartInfo("dotnet", $"exec \"{cscDll}\" @\"{rspFile}\"")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                if (proc == null) { error = "Failed to start dotnet csc compiler."; return false; }
                string stdout = proc.StandardOutput.ReadToEnd();
                string stderr = proc.StandardError.ReadToEnd();
                proc.WaitForExit(30000);

                if (proc.ExitCode != 0 || !File.Exists(outDll))
                {
                    error = $"C# compilation error (header offset {headerLineOffset}):\n{stdout}\n{stderr}".Trim();
                    return false;
                }

                peBytes = File.ReadAllBytes(outDll);
                return true;
            }
            finally
            {
                try { Directory.Delete(tmpDir, true); } catch { }
            }
        }

        private static string? FindDotnetSdkCsc()
        {
            string sdkRoot = @"C:\Program Files\dotnet\sdk";
            if (!Directory.Exists(sdkRoot)) return null;
            return Directory.GetDirectories(sdkRoot)
                .OrderByDescending(d => d)
                .Select(d => Path.Combine(d, "Roslyn", "bincore", "csc.dll"))
                .FirstOrDefault(File.Exists);
        }
#endif
    }
}
