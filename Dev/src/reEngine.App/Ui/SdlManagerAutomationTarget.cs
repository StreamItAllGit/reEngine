// @module: reEngine.App.Ui.SdlManagerAutomationTarget
// @purpose: Debug-only IAutomationSurfaceTarget adapter exposing SDL3 Manager control tree, clicks, keyboard shortcuts, and PNG captures.
// @depends-on: System, System.Collections.Generic, Foundation.Automation, Foundation.Core, reEngine.Host.Contracts
// @exports: SdlManagerAutomationTarget

#if REENGINE_ENABLE_AUTOMATION
using Foundation.Automation;
using Foundation.Core;
using reEngine.Host.Contracts;

namespace reEngine.App.Ui;

internal sealed class SdlManagerAutomationTarget : IAutomationSurfaceTarget
{
    private readonly ReEngineSdlManagerWindow _window;
    private readonly ReEngineSdlManagerState _state;

    public SdlManagerAutomationTarget(ReEngineSdlManagerWindow window, ReEngineSdlManagerState state)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _state = state ?? throw new ArgumentNullException(nameof(state));
    }

    public AutomationControlNode? InspectTree()
    {
        IReadOnlyList<HostWidgetBounds> snapshot = _window.GetSnapshotControls();
        var children = new List<AutomationControlNode>(snapshot.Count);
        foreach (HostWidgetBounds c in snapshot)
        {
            children.Add(new AutomationControlNode(
                c.ControlId,
                c.ControlType,
                c.ControlId,
                c.Label,
                c.Bounds.X,
                c.Bounds.Y,
                c.Bounds.Width,
                c.Bounds.Height,
                c.IsVisible,
                IsEnabled: true,
                []));
        }
        return new AutomationControlNode(
            "ReEngineSdlManagerRoot",
            "Window",
            "ReEngineSdlManagerRoot",
            _state.GetStatusSnapshot(),
            0,
            0,
            _window.CanvasWidth,
            _window.CanvasHeight,
            IsVisible: true,
            IsEnabled: true,
            children);
    }

    public bool ExecutePointer(AutomationPointerRequest request)
    {
        bool ok = false;
        return _window.TryEnqueueSync(() =>
        {
            if (!string.IsNullOrWhiteSpace(request.TargetId))
            {
                ok = _state.InvokeControl(request.TargetId);
            }
            else
            {
                ok = _window.ClickCanvasPoint(request.X, request.Y);
            }
        }) && ok;
    }

    public bool ExecuteKeyboard(AutomationKeyboardRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Key)) return false;
        bool ok = false;
        return _window.TryEnqueueSync(() =>
        {
            switch (request.Key.Trim().ToUpperInvariant())
            {
                case "ESC" or "ESCAPE":
                    if (_state.IsDrawerOpen) { _state.SetDrawerVisible(false); ok = true; }
                    else { _state.RequestClose(0); ok = true; }
                    break;
                case "F1":
                    _state.ToggleDrawer(); ok = true;
                    break;
                case "1":
                    _state.SelectShelf(ManagerShelfKind.Library); ok = true;
                    break;
                case "2":
                    _state.SelectShelf(ManagerShelfKind.Engines); ok = true;
                    break;
                case "3":
                    _state.SelectShelf(ManagerShelfKind.BringUp); ok = true;
                    break;
            }
        }) && ok;
    }

    public bool TryCapturePng(string? targetId, out byte[] pngBytes, out int width, out int height)
    {
        byte[] rgba = _window.CopyRgbaSnapshot(out width, out height);
        pngBytes = RgbaPngWriter.Encode(width, height, rgba);
        return pngBytes.Length > 0;
    }
}
#endif
