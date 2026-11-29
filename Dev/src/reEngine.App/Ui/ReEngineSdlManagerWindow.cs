// @module: reEngine.App.Ui.ReEngineSdlManagerWindow
// @purpose: SDL3 hardware/software desktop loop driving ReEngineSdlManagerState with zero WinForms dependencies.
// @depends-on: System, System.Collections.Concurrent, System.Collections.Generic, System.Drawing, System.IO, System.Threading, Foundation.Core, reEngine.Host.Contracts, reEngine.Host.Core
// @exports: ReEngineSdlManagerWindow

using System.Collections.Concurrent;
using System.Drawing;
using Foundation.Core;
using reEngine.Core.Bootstrap;
using reEngine.Core.Resolution;
using reEngine.Core.Updates;
using reEngine.Host.Contracts;
using reEngine.Host.Core;

namespace reEngine.App.Ui;

internal sealed class ReEngineSdlManagerWindow : IDisposable
{
    private readonly ReEngineSdlManagerState _state;
    private readonly HostSdlSurfaceWindow _window = new();
    private readonly PixelOverlayCanvas _canvas = new(1280, 720);
    private readonly ConcurrentQueue<Action> _uiQueue = new();
    private readonly object _snapshotLock = new();
    private byte[] _rgbaSnapshot = new byte[1280 * 720 * 4];
    private IReadOnlyList<HostWidgetBounds> _controls = Array.Empty<HostWidgetBounds>();

    public ReEngineSdlManagerWindow(ReEngineSdlManagerState state) =>
        _state = state ?? throw new ArgumentNullException(nameof(state));

    public int CanvasWidth => _canvas.Width;
    public int CanvasHeight => _canvas.Height;

    public int RunLoop(IAutomationHandle? automationHandle = null)
    {
        try
        {
            HostRenderBackendKind kind = DemoCartSessionHelper.ParseHostBackendKind(_state.Bundle.Video.BackendId);
            string title = $"reEngine — Suite Router & Engine Manager (v{ReEnginePackagingConstants.Version})";
            if (!_window.TryOpen(title, _canvas.Width, _canvas.Height, visible: true, kind, out string diag))
            {
                Console.Error.WriteLine($"Failed to initialize SDL3 Manager window: {diag}");
                return 1;
            }

            RenderAndSnapshot();
            while (!_state.ShouldClose)
            {
                if (!_window.PollEvents(HandlePointerClick, null, HandleFileDrop))
                {
                    _state.RequestClose(0);
                    break;
                }

                bool drained = false;
                while (_uiQueue.TryDequeue(out Action? work))
                {
                    work();
                    drained = true;
                }

                if (_state.ShouldClose) break;

                if (drained || _state.IsDirty)
                {
                    RenderAndSnapshot();
                }

                Thread.Sleep(16);
            }
            if (automationHandle is not null) Thread.Sleep(75);
            return _state.ExitCode;
        }
        finally
        {
            automationHandle?.Dispose();
            _window.Dispose();
        }
    }

    public bool TryEnqueueSync(Action action, int timeoutMs = 4000)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _uiQueue.Enqueue(() =>
        {
            try
            {
                action();
                tcs.TrySetResult(true);
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });
        if (!tcs.Task.Wait(timeoutMs)) return false;
        tcs.Task.GetAwaiter().GetResult();
        return true;
    }

    public IReadOnlyList<HostWidgetBounds> GetSnapshotControls()
    {
        lock (_snapshotLock) return _controls;
    }

    public byte[] CopyRgbaSnapshot(out int width, out int height)
    {
        lock (_snapshotLock)
        {
            width = _canvas.Width;
            height = _canvas.Height;
            var copy = new byte[_rgbaSnapshot.Length];
            Buffer.BlockCopy(_rgbaSnapshot, 0, copy, 0, _rgbaSnapshot.Length);
            return copy;
        }
    }

    public bool ClickPoint(int clientX, int clientY)
    {
        int w = Math.Max(1, _window.ClientWidth);
        int h = Math.Max(1, _window.ClientHeight);
        int canvasX = (int)Math.Round(clientX * (_canvas.Width / (double)w));
        int canvasY = (int)Math.Round(clientY * (_canvas.Height / (double)h));
        return ClickCanvasPoint(canvasX, canvasY);
    }

    public bool ClickCanvasPoint(int canvasX, int canvasY)
    {
        IReadOnlyList<HostWidgetBounds> current = GetSnapshotControls();
        for (int i = current.Count - 1; i >= 0; i--)
        {
            HostWidgetBounds ctrl = current[i];
            if (!ctrl.IsVisible || ctrl.ControlType == "Panel") continue;
            if (ctrl.Bounds.Contains(canvasX, canvasY))
            {
                return _state.InvokeControl(ctrl.ControlId);
            }
        }
        return false;
    }

    private void HandlePointerClick(int x, int y)
    {
        if (ClickPoint(x, y)) RenderAndSnapshot();
    }

    private void HandleFileDrop(string path)
    {
        if (path.EndsWith(".decomp", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".decomp.json", StringComparison.OrdinalIgnoreCase))
        {
            _state.LoadDecompRecipe(path);
        }
        else
        {
            _state.VerifyPackage(path);
        }
        RenderAndSnapshot();
    }

    private void RenderAndSnapshot()
    {
        IReadOnlyList<HostWidgetBounds> rendered = SdlManagerShelfRenderers.Render(_canvas, _state);
        _state.IsDirty = false;
        byte[] raw = _canvas.Buffer;
        _window.PresentRgba(_canvas.Width, _canvas.Height, raw);
        lock (_snapshotLock)
        {
            _controls = rendered;
            if (_rgbaSnapshot.Length != raw.Length) _rgbaSnapshot = new byte[raw.Length];
            Buffer.BlockCopy(raw, 0, _rgbaSnapshot, 0, raw.Length);
        }
    }

    public void Dispose() => _window.Dispose();
}

internal interface IAutomationHandle : IDisposable { }
