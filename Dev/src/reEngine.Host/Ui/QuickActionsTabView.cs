// @module: reEngine.Host.Ui.QuickActionsTabView
// @purpose: Scrollable Rail #1 Quick Actions & Quit Game pane inside the 10-rail two-column overlay menu.
// @depends-on: System, System.Collections.Generic, System.Drawing, System.Globalization, Foundation.Core, reEngine.Host.Contracts
// @exports: QuickActionsTabView

using System.Drawing;
using System.Globalization;
using Foundation.Core;
using reEngine.Host.Contracts;

namespace reEngine.Host.Ui;

/// <summary>Renders Quick Actions (`Resume`, `Quick Save`, `Quick Load`, `Screenshot`, `Fast-Forward`, `Skip Cutscene`, `Quit Game`).</summary>
public sealed class QuickActionsTabView
{
    private readonly List<DrawerControl> _controls = new();
    private readonly List<HostWidgetBounds> _widgets = new();

    internal void Render(
        PixelOverlayCanvas canvas, Rectangle body, F1SettingsDrawerView view,
        HostDrawerDescriptor descriptor, ref int scrollOffset, out int maxScroll)
    {
        _controls.Clear();
        _widgets.Clear();
        var layout = new HostDrawerScrollLayout(body, view.UiTextScale, view.FocusedControlId);
        layout.AddText($"{descriptor.ModuleTitle} ({descriptor.EngineDisplayName})", HostOverlayPalette.TextPrimary);

        layout.AddPill("QuickActions_Resume", "Resume Game", true, HostOverlayPalette.AccentSuccess, _ =>
        {
            view.IsOpen = false;
            view.KeybindsTab.ClearCapture();
        }, _controls);

        layout.AddColumns(_controls,
            ("QuickActions_QuickSave", "Quick Save (F5)", false, false, HostOverlayPalette.AccentCyan,
                _ => view.EventCallbacks?.OnQuickSaveRequested(), null),
            ("QuickActions_QuickLoad", "Quick Load (F9)", false, false, HostOverlayPalette.AccentCyan,
                _ => view.EventCallbacks?.OnQuickLoadRequested(), null));

        layout.AddPill("QuickActions_Screenshot", "Take Screenshot (F12)", false, HostOverlayPalette.AccentCyan,
            _ => view.EventCallbacks?.OnScreenshotCaptured(new HostScreenshotResult(true, null, view.ScreenshotCaptureMode, 0, 0, "Requested via Quick Actions")), _controls);

        double ffMult = Math.Clamp(double.IsFinite(view.FastForwardMultiplier) ? view.FastForwardMultiplier : 2.0, 2.0, 4.0);
        string ffLabel = string.Create(CultureInfo.InvariantCulture, $"FF Speed: {ffMult:0.#}x");
        layout.AddColumns(_controls,
            ("QuickActions_ToggleFastForward", "Fast-Forward (F6)", view.IsFastForwardEnabled, true, HostOverlayPalette.AccentWarning, _ =>
            {
                view.IsFastForwardEnabled = !view.IsFastForwardEnabled;
                view.EventCallbacks?.OnFastForwardChanged(view.IsFastForwardEnabled);
            }, null),
            ("QuickActions_FfMultiplier", ffLabel, ffMult > 2.01, false, HostOverlayPalette.AccentWarning, _ =>
            {
                double next = view.FastForwardMultiplier < 2.5 ? 3.0 : (view.FastForwardMultiplier < 3.5 ? 4.0 : 2.0);
                view.FastForwardMultiplier = next;
                view.EventCallbacks?.OnFastForwardMultiplierChanged(next);
            }, null));

        layout.AddPill("QuickActions_SkipCutscene", "Skip Cutscene (F7)", false, HostOverlayPalette.AccentWarning,
            _ => view.EventCallbacks?.OnCutsceneSkipRequested(), _controls);

        layout.AddPill("QuickActions_QuitGame", "Quit Game", true, HostOverlayPalette.AccentDanger, _ =>
        {
            view.QuitRequested = true;
            view.EventCallbacks?.OnQuitGameRequested();
        }, _controls);

        HostDrawerScrollLayout.AppendExtraRows(layout, HostDrawerTabId.QuickActions, descriptor.ExtraRows, view, _controls);
        _ = layout.Render(canvas, "QUICK ACTIONS", "QuickActions", ref scrollOffset, out maxScroll, _controls, d => view.ScrollActiveTab(d));
        foreach (DrawerControl c in _controls) _widgets.Add(new(c.ControlId, c.ControlType, c.Label, c.Bounds, true));
    }

    public IReadOnlyList<HostWidgetBounds> GetWidgets() => _widgets;

    public bool TryHandleClick(int x, int y, string? targetId, bool isRightClick = false)
    {
        foreach (DrawerControl target in _controls)
        {
            bool match = !string.IsNullOrEmpty(targetId)
                ? string.Equals(targetId, target.ControlId, StringComparison.OrdinalIgnoreCase)
                : target.Bounds.Contains(x, y);
            if (!match) continue;
            target.OnClick(isRightClick);
            return true;
        }
        return false;
    }
}
