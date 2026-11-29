// @module: reEngine.Host.Core.HostSdlSurfaceWindow
// @purpose: Public lightweight SDL3 window & RGBA canvas surface wrapper for host-free Manager UIs (reEngine.App, zero WinForms).
// @depends-on: System, reEngine.Host.Contracts, reEngine.Host.Input
// @exports: HostSdlSurfaceWindow

using reEngine.Host.Contracts;
using reEngine.Host.Input;

namespace reEngine.Host.Core;

/// <summary>
/// Lightweight public SDL3 surface window wrapper used by shell-free host UIs such as the <c>reEngine</c> Manager window.
/// </summary>
public sealed class HostSdlSurfaceWindow : IDisposable
{
    private readonly Sdl3HostWindow _inner = new();
    private readonly HostInputMapper _inputMapper = new();

    /// <summary>Width of the open client surface in pixels.</summary>
    public int ClientWidth => _inner.ClientWidth;

    /// <summary>Height of the open client surface in pixels.</summary>
    public int ClientHeight => _inner.ClientHeight;

    /// <summary>Indicates whether an SDL3 window and presenter are currently open.</summary>
    public bool IsOpen => _inner.HasNativeWindow;

    /// <summary>Diagnostic status reported by the underlying SDL3 window.</summary>
    public string DiagnosticStatus => _inner.DiagnosticStatus;

    /// <summary>Last hovered pointer X coordinate in client pixels.</summary>
    public float LastMouseX => _inner.LastMouseX;

    /// <summary>Last hovered pointer Y coordinate in client pixels.</summary>
    public float LastMouseY => _inner.LastMouseY;

    /// <summary>Drains mouse wheel delta accumulated during the last <see cref="PollEvents"/> pass.</summary>
    public float DrainMouseWheelDelta() => _inputMapper.BuildFrame().WheelDelta;

    /// <summary>Opens a visible (or hidden) SDL3 window using the requested render backend with automatic fallback.</summary>
    public bool TryOpen(
        string title,
        int width,
        int height,
        bool visible,
        HostRenderBackendKind preferredBackend,
        out string diagnostic)
    {
        if (_inner.TryOpen(title, width, height, visible, preferredBackend, HostDisplayMode.Windowed, 0, vsyncEnabled: true, out diagnostic))
        {
            return true;
        }
        return _inner.TryOpen(title, width, height, visible, HostRenderBackendKind.Software, HostDisplayMode.Windowed, 0, vsyncEnabled: true, out diagnostic);
    }

    /// <summary>Pumps pending SDL3 window/pointer/keyboard/drop events; returns <see langword="false"/> on quit.</summary>
    public bool PollEvents(
        Action<int, int> onLeftClick,
        Action<int, int>? onRightClick = null,
        Action<string>? onFileDropped = null) =>
        _inner.PollEvents(_inputMapper, onLeftClick, onRightClick, onFileDropped);

    /// <summary>Presents an RGBA pixel buffer filling the client area with integer-crisp fit.</summary>
    public void PresentRgba(int width, int height, ReadOnlySpan<byte> rgba) =>
        _inner.PresentRgba(width, height, rgba, HostAspectRatioMode.NativeFit);

    /// <summary>Disposes the underlying SDL3 window and presenter.</summary>
    public void Dispose() => _inner.Dispose();
}
