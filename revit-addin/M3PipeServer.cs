using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Autodesk.Revit.UI;

namespace M3MAR.RevitAddin
{
    internal sealed class PendingBridgeWork
    {
        public string Tool { get; set; } = string.Empty;
        public Dictionary<string, object?> Arguments { get; set; } = new();
        public string ProjectPath { get; set; } = string.Empty;
        public TaskCompletionSource<string> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public sealed class M3ExternalEventHandler : IExternalEventHandler
    {
        private readonly ConcurrentQueue<PendingBridgeWork> _queue = new();
        private readonly M3ToolDispatcher _dispatcher;

        public M3ExternalEventHandler(int revitYear)
        {
            _dispatcher = new M3ToolDispatcher(revitYear);
        }

        internal Task<string> EnqueueAsync(ExternalEvent evt, PendingBridgeWork work)
        {
            _queue.Enqueue(work);
            evt.Raise();
            return work.Completion.Task;
        }

        public void Execute(UIApplication app)
        {
            while (_queue.TryDequeue(out var work))
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    M3MarApplication.IsAutomationActive = true;
                    M3RevitLogger.Info("DISPATCH", $"Executing tool={work.Tool} project='{work.ProjectPath}'");
                    var response = _dispatcher.Dispatch(app, work.Tool, work.Arguments, work.ProjectPath);
                    sw.Stop();
                    bool ok = !response.TryGetValue("ok", out var okv) || (okv is bool b && b);
                    if (ok)
                    {
                        M3RevitLogger.Info("DISPATCH", $"Completed tool={work.Tool} ok=true elapsed_ms={sw.ElapsedMilliseconds}");
                    }
                    else
                    {
                        string errMsg = response.TryGetValue("error", out var ev) ? (ev?.ToString() ?? "") : "";
                        M3RevitLogger.Error("DISPATCH", $"Completed tool={work.Tool} ok=false elapsed_ms={sw.ElapsedMilliseconds} error={errMsg}");
                    }
                    work.Completion.TrySetResult(M3Json.Serialize(response));
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    M3RevitLogger.Error("DISPATCH", $"Unhandled exception in tool={work.Tool} elapsed_ms={sw.ElapsedMilliseconds}", ex);
                    var err = new Dictionary<string, object?>
                    {
                        ["ok"] = false,
                        ["error"] = $"{ex.GetType().Name}: {ex.Message}"
                    };
                    work.Completion.TrySetResult(M3Json.Serialize(err));
                }
                finally
                {
                    M3MarApplication.IsAutomationActive = false;
                }
            }
        }

        public string GetName() => "M3MAR Precision Bridge ExternalEvent";
    }

    public sealed class M3PipeServer : IDisposable
    {
        private readonly string _shortPipeName;
        private readonly ExternalEvent _externalEvent;
        private readonly M3ExternalEventHandler _handler;
        private readonly CancellationTokenSource _cts = new();

        public string FullPipePath => @"\\.\pipe\" + _shortPipeName;

        public M3PipeServer(int revitYear, int pid, ExternalEvent externalEvent, M3ExternalEventHandler handler)
        {
            _shortPipeName = $"M3MAR.Revit.{revitYear}.{pid}";
            _externalEvent = externalEvent;
            _handler = handler;
        }

        public void Start()
        {
            Task.Run(() => ListenLoopAsync(_cts.Token));
        }

        private async Task ListenLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                NamedPipeServerStream? server = null;
                try
                {
                    server = new NamedPipeServerStream(
                        _shortPipeName,
                        PipeDirection.InOut,
                        NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);

                    await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                    var clientPipe = server;
                    server = null;
                    _ = Task.Run(() => HandleClientAsync(clientPipe, ct), ct);
                }
                catch (OperationCanceledException)
                {
                    server?.Dispose();
                    break;
                }
                catch (Exception ex)
                {
                    M3RevitLogger.Error("PIPE", $"ListenLoop error on {FullPipePath}", ex);
                    server?.Dispose();
                    await Task.Delay(200, ct).ConfigureAwait(false);
                }
            }
        }

        private async Task HandleClientAsync(NamedPipeServerStream pipe, CancellationToken ct)
        {
            using (pipe)
            {
                try
                {
                    using var reader = new StreamReader(pipe, Encoding.UTF8, false, 16384, leaveOpen: true);
                    using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 16384, leaveOpen: true) { AutoFlush = true };

                    string? line = await reader.ReadLineAsync().ConfigureAwait(false);
                    if (string.IsNullOrWhiteSpace(line)) return;

                    var req = M3Json.ParseObject(line);
                    var work = new PendingBridgeWork
                    {
                        Tool = M3Json.GetString(req, "tool"),
                        Arguments = M3Json.GetObj(req, "arguments"),
                        ProjectPath = M3Json.GetString(req, "project_path")
                    };

                    var execTask = _handler.EnqueueAsync(_externalEvent, work);
                    var completed = await Task.WhenAny(execTask, Task.Delay(TimeSpan.FromMinutes(4), ct)).ConfigureAwait(false);

                    string reply;
                    if (completed == execTask)
                    {
                        reply = await execTask.ConfigureAwait(false);
                    }
                    else
                    {
                        M3RevitLogger.Error("PIPE", $"Timed out after 4 minutes waiting on tool={work.Tool} (check for open modal dialog in Revit)");
                        reply = M3Json.Serialize(new Dictionary<string, object?>
                        {
                            ["ok"] = false,
                            ["error"] = "Revit execution timed out (4 min). Check if a modal dialog is open in Revit."
                        });
                    }

                    await writer.WriteLineAsync(reply).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    M3RevitLogger.Error("PIPE", "HandleClientAsync error", ex);
                    try
                    {
                        using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, leaveOpen: true) { AutoFlush = true };
                        await writer.WriteLineAsync(M3Json.Serialize(new Dictionary<string, object?>
                        {
                            ["ok"] = false,
                            ["error"] = ex.Message
                        })).ConfigureAwait(false);
                    }
                    catch { }
                }
            }
        }

        public void Dispose()
        {
            try { _cts.Cancel(); } catch { }
            _cts.Dispose();
        }
    }
}
