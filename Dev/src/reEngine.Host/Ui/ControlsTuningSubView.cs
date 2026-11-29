// @module: reEngine.Host.Ui.ControlsTuningSubView
// @purpose: Extracted R07 analog, Look-Y invert, Hold/Toggle, Turbo, Gyro, and Prompt Glyph controls for ControlsTabView.
// @depends-on: System, System.Collections.Generic, System.Drawing, System.Globalization, reEngine.Host.Contracts, reEngine.Host.Input
// @exports: ControlsTuningSubView

using System.Drawing;
using System.Globalization;
using reEngine.Host.Contracts;
using reEngine.Host.Input;

namespace reEngine.Host.Ui;

internal static class ControlsTuningSubView
{
    public static void AppendTuningRows(
        HostDrawerScrollLayout layout,
        List<DrawerControl> controls,
        List<(string ControlId, Func<HostInputMapper, IHostSessionEventCallbacks?, bool> OnActivate)> pendingActions,
        F1SettingsDrawerView? view,
        HostInputTuningProfile tuning,
        HostPromptGlyphMode promptMode)
    {
        layout.AddText("ANALOG, GYRO & DYNAMIC PROMPTS", HostOverlayPalette.AccentCyan);

        layout.AddToggle("Controls_InvertLookY", "Invert Look Y", tuning.IsLookYInverted, HostOverlayPalette.AccentCyan, _ => { }, controls);
        pendingActions.Add(("Controls_InvertLookY", (m, cb) => UpdateTuning(m, view, cb, t => t with { IsLookYInverted = !t.IsLookYInverted })));

        string dzText = string.Create(CultureInfo.InvariantCulture, $"{tuning.StickDeadzoneInnerPercent:0}%");
        layout.AddStepper("Controls_DeadzoneInner", "Controls_DeadzoneInner_Dec", "Controls_DeadzoneInner_Inc",
            "Stick Deadzone", dzText, HostOverlayPalette.AccentCyan, _ => { }, _ => { }, _ => { }, controls);
        pendingActions.Add(("Controls_DeadzoneInner_Dec", (m, cb) => UpdateTuning(m, view, cb, t => t with { StickDeadzoneInnerPercent = t.StickDeadzoneInnerPercent - 5.0 })));
        pendingActions.Add(("Controls_DeadzoneInner_Inc", (m, cb) => UpdateTuning(m, view, cb, t => t with { StickDeadzoneInnerPercent = t.StickDeadzoneInnerPercent + 5.0 })));
        pendingActions.Add(("Controls_DeadzoneInner", (m, cb) => UpdateTuning(m, view, cb, t => t with { StickDeadzoneInnerPercent = 15.0 })));

        layout.AddColumns(controls,
            ("Controls_ResponseCurve", $"Curve: {HostStickCurveCodec.ToDisplayLabel(tuning.StickResponseCurve)}", tuning.StickResponseCurve != HostStickCurveKind.Linear, false, HostOverlayPalette.AccentCyan, _ => { }, null),
            ("Controls_StickSwap", "Swap Sticks", tuning.IsStickSwapped, true, HostOverlayPalette.AccentCyan, _ => { }, null));
        pendingActions.Add(("Controls_ResponseCurve", (m, cb) => UpdateTuning(m, view, cb, t => t with { StickResponseCurve = HostStickCurveCodec.CycleNext(t.StickResponseCurve) })));
        pendingActions.Add(("Controls_StickSwap", (m, cb) => UpdateTuning(m, view, cb, t => t with { IsStickSwapped = !t.IsStickSwapped })));

        bool holdSprint = tuning.HoldToggleActions.Contains("sprint", StringComparer.OrdinalIgnoreCase);
        bool turboSouth = tuning.TurboActions.Contains("south", StringComparer.OrdinalIgnoreCase);
        layout.AddColumns(controls,
            ("Controls_HoldSprint", "Toggle Sprint", holdSprint, true, HostOverlayPalette.AccentCyan, _ => { }, null),
            ("Controls_TurboSouth", "Turbo Primary", turboSouth, true, HostOverlayPalette.AccentWarning, _ => { }, null));
        pendingActions.Add(("Controls_HoldSprint", (m, cb) => UpdateTuning(m, view, cb, t => ToggleListItem(t, true, "sprint"))));
        pendingActions.Add(("Controls_TurboSouth", (m, cb) => UpdateTuning(m, view, cb, t => ToggleListItem(t, false, "south"))));

        layout.AddColumns(controls,
            ("Controls_GyroMode", $"Gyro Aim: {HostGyroAimModeCodec.ToDisplayLabel(tuning.GyroAimMode)}", tuning.GyroAimMode != HostGyroAimMode.Off, false, HostOverlayPalette.AccentCyan, _ => { }, null),
            ("Controls_GyroCalibrate", "Calibrate Gyro", false, false, HostOverlayPalette.AccentCyan, _ => { }, null));
        pendingActions.Add(("Controls_GyroMode", (m, cb) => UpdateTuning(m, view, cb, t => t with { GyroAimMode = HostGyroAimModeCodec.CycleNext(t.GyroAimMode) })));
        pendingActions.Add(("Controls_GyroCalibrate", (m, _) => { m.ResetGyroCalibration(); return true; }));

        layout.AddPill("Controls_PromptGlyphs", $"Prompt Glyphs: {HostPromptGlyphModeCodec.ToDisplayLabel(promptMode)}", promptMode != HostPromptGlyphMode.Auto, HostOverlayPalette.AccentCyan, _ => { }, controls);
        pendingActions.Add(("Controls_PromptGlyphs", (m, cb) =>
        {
            HostPromptGlyphMode next = HostPromptGlyphModeCodec.CycleNext(m.ControlTiers.PromptGlyphMode);
            m.ControlTiers.PromptGlyphMode = next;
            if (view is not null)
            {
                view.PromptGlyphMode = next;
                view.PromptGlyphProvider.PromptGlyphMode = next;
            }
            cb?.OnPromptGlyphModeChanged(next);
            return true;
        }));
    }

    private static bool UpdateTuning(
        HostInputMapper mapper,
        F1SettingsDrawerView? view,
        IHostSessionEventCallbacks? cb,
        Func<HostInputTuningProfile, HostInputTuningProfile> transform)
    {
        HostInputTuningProfile next = transform(mapper.InputTuning).Normalize();
        mapper.InputTuning = next;
        if (view is not null) view.InputTuning = next;
        cb?.OnInputTuningChanged(next);
        return true;
    }

    private static HostInputTuningProfile ToggleListItem(HostInputTuningProfile current, bool isHoldList, string item)
    {
        var list = (isHoldList ? current.HoldToggleActions : current.TurboActions).ToList();
        int idx = list.FindIndex(x => string.Equals(x, item, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0) list.RemoveAt(idx);
        else list.Add(item);
        return isHoldList ? current with { HoldToggleActions = list } : current with { TurboActions = list };
    }
}
