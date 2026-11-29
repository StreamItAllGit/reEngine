// @module: reEngine.Host.Ui.AccessibilityTabView
// @purpose: Scrollable Accessibility & Focus Policies rail (uiTextScale, fast text, flash reduction, colorblind filter, subtitles, focus policies, prompt glyphs).
// @depends-on: System, System.Collections.Generic, System.Drawing, System.Globalization, Foundation.Core, reEngine.Host.Contracts
// @exports: AccessibilityTabView

using System.Drawing;
using System.Globalization;
using Foundation.Core;
using reEngine.Host.Contracts;

namespace reEngine.Host.Ui;

/// <summary>Renders accessibility scaling, colorblind matrices, flash reduction, fast text, subtitles, and focus isolation toggles.</summary>
public sealed class AccessibilityTabView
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

        double clampedScale = HostOverlayTextRenderer.ClampUiTextScale(view.UiTextScale);
        string scaleText = string.Create(CultureInfo.InvariantCulture, $"{clampedScale:0.00}x");
        layout.AddStepper("Access_UiTextScale", "Access_UiTextScale_Dec", "Access_UiTextScale_Inc",
            "UI & Manual Scale", scaleText, HostOverlayPalette.AccentCyan,
            isRight => SetScale(view, isRight ? 1.0 : StepScale(view.UiTextScale, false)),
            _ => SetScale(view, StepScale(view.UiTextScale, true)),
            _ => SetScale(view, StepScale(view.UiTextScale, false)), _controls);

        string cbLabel = $"Colorblind: {HostColorblindModeCodec.ToDisplayLabel(view.ColorblindMode)}";
        layout.AddPill("Access_ColorblindMode", cbLabel, view.ColorblindMode != HostColorblindMode.None, HostOverlayPalette.AccentCyan, isRight =>
        {
            view.ColorblindMode = isRight ? HostColorblindMode.None : HostColorblindModeCodec.CycleNext(view.ColorblindMode);
            view.EventCallbacks?.OnColorblindModeChanged(view.ColorblindMode);
        }, _controls);

        layout.AddToggle("Access_FlashReduction", "Flash & Strobe Reduction", view.IsFlashReductionEnabled, HostOverlayPalette.AccentCyan, _ =>
        {
            view.IsFlashReductionEnabled = !view.IsFlashReductionEnabled;
            view.EventCallbacks?.OnFlashReductionChanged(view.IsFlashReductionEnabled);
        }, _controls);

        layout.AddToggle("Access_FastText", "Fast / Instant Text", view.IsFastTextEnabled, HostOverlayPalette.AccentCyan, _ =>
        {
            view.IsFastTextEnabled = !view.IsFastTextEnabled;
            view.EventCallbacks?.OnFastTextChanged(view.IsFastTextEnabled);
        }, _controls);

        layout.AddToggle("Access_Subtitles", "Clean-Room Subtitles", view.IsSubtitlesEnabled, HostOverlayPalette.AccentCyan, _ =>
        {
            view.IsSubtitlesEnabled = !view.IsSubtitlesEnabled;
            view.EventCallbacks?.OnSubtitlesChanged(view.IsSubtitlesEnabled);
        }, _controls);

        string glyphLabel = $"Prompt Glyphs: {HostPromptGlyphModeCodec.ToDisplayLabel(view.PromptGlyphMode)}";
        layout.AddPill("Access_PromptGlyphs", glyphLabel, view.PromptGlyphMode != HostPromptGlyphMode.Auto, HostOverlayPalette.AccentCyan, isRight =>
        {
            view.PromptGlyphMode = isRight ? HostPromptGlyphMode.Auto : HostPromptGlyphModeCodec.CycleNext(view.PromptGlyphMode);
            view.PromptGlyphProvider.PromptGlyphMode = view.PromptGlyphMode;
            view.EventCallbacks?.OnPromptGlyphModeChanged(view.PromptGlyphMode);
        }, _controls);

        layout.AddToggle("Access_PauseOnFocusLoss", "Pause on Focus Loss", view.ShouldPauseOnFocusLoss, HostOverlayPalette.AccentCyan, _ =>
        {
            view.ShouldPauseOnFocusLoss = !view.ShouldPauseOnFocusLoss;
            view.EventCallbacks?.OnPauseOnFocusLossChanged(view.ShouldPauseOnFocusLoss);
        }, _controls);

        layout.AddToggle("Access_BgController", "Keep Pad Input Unfocused", view.AllowBackgroundControllerInput, HostOverlayPalette.AccentCyan, _ =>
        {
            view.AllowBackgroundControllerInput = !view.AllowBackgroundControllerInput;
            view.EventCallbacks?.OnBackgroundControllerInputChanged(view.AllowBackgroundControllerInput);
        }, _controls);

        HostDrawerScrollLayout.AppendExtraRows(layout, HostDrawerTabId.Accessibility, descriptor.ExtraRows, view, _controls);
        _ = layout.Render(canvas, "ACCESSIBILITY & FOCUS", "Access", ref scrollOffset, out maxScroll, _controls, d => view.ScrollActiveTab(d));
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

    private static void SetScale(F1SettingsDrawerView view, double next)
    {
        view.UiTextScale = HostOverlayTextRenderer.ClampUiTextScale(next);
        view.EventCallbacks?.OnUiTextScaleChanged(view.UiTextScale);
    }

    private static double StepScale(double current, bool decrease) =>
        HostOverlayTextRenderer.ClampUiTextScale(Math.Round(HostOverlayTextRenderer.ClampUiTextScale(current) + (decrease ? -0.25 : 0.25), 2));
}
