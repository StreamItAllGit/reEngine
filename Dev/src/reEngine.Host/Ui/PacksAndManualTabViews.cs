// @module: reEngine.Host.Ui.PacksAndManualTabViews
// @purpose: Scrollable Packs & Mods and Manual / Notes (promptGlyphMode-aware reference) panes inside the 10-rail overlay menu.
// @depends-on: System, System.Collections.Generic, System.Drawing, Foundation.Core, reEngine.Host.Contracts
// @exports: PacksAndManualTabViews

using System.Drawing;
using Foundation.Core;
using reEngine.Host.Contracts;

namespace reEngine.Host.Ui;

internal static class PacksAndManualTabViews
{
    public static void RenderPacksTab(
        PixelOverlayCanvas canvas, Rectangle body, F1SettingsDrawerView view,
        HostDrawerDescriptor descriptor, List<DrawerControl> controls,
        ref int scrollOffset, out int maxScroll)
    {
        var layout = new HostDrawerScrollLayout(body, view.UiTextScale, view.FocusedControlId);
        layout.AddText("Clean-Room Packs & HD Texture Overrides", HostOverlayPalette.TextPrimary);
        layout.AddToggle("Packs_ToggleHd", "Enable HD Texture Packs", view.IsHdTexturePackEnabled, HostOverlayPalette.AccentSuccess, _ =>
        {
            view.IsHdTexturePackEnabled = !view.IsHdTexturePackEnabled;
        }, controls);
        layout.AddText("Supported formats: .reTexture, .reAudio, .reFont, .reLang, .reSub, .reMod", HostOverlayPalette.TextMuted);
        layout.AddText(view.ActiveResilience.IsSafeModeActive ? "Safe Mode ACTIVE: Packs suppressed for recovery." : "Load order active under <dataDir>\\packs\\ and hdpacks\\.", view.ActiveResilience.IsSafeModeActive ? HostOverlayPalette.AccentWarning : HostOverlayPalette.TextMuted);

        HostDrawerScrollLayout.AppendExtraRows(layout, HostDrawerTabId.PacksAndMods, descriptor.ExtraRows, view, controls);
        _ = layout.Render(canvas, "PACKS & MODS", "Packs", ref scrollOffset, out maxScroll, controls, d => view.ScrollActiveTab(d));
    }

    public static void RenderManualTab(
        PixelOverlayCanvas canvas, Rectangle body, F1SettingsDrawerView view,
        HostDrawerDescriptor descriptor, List<DrawerControl> controls,
        ref int scrollOffset, out int maxScroll)
    {
        var layout = new HostDrawerScrollLayout(body, view.UiTextScale, view.FocusedControlId);
        HostPromptBadge confirm = view.PromptGlyphProvider.ResolvePrompt("confirm");
        HostPromptBadge cancel = view.PromptGlyphProvider.ResolvePrompt("cancel");
        HostPromptBadge actX = view.PromptGlyphProvider.ResolvePrompt("west");
        HostPromptBadge actY = view.PromptGlyphProvider.ResolvePrompt("north");
        HostPromptBadge save = view.PromptGlyphProvider.ResolvePrompt("quickSave");
        HostPromptBadge load = view.PromptGlyphProvider.ResolvePrompt("quickLoad");

        string fam = HostPromptGlyphModeCodec.ToFamilyDisplayLabel(view.PromptGlyphProvider.ActiveDeviceFamily);
        layout.AddText($"Controls Reference ({fam} Glyphs)", HostOverlayPalette.TextPrimary);
        layout.AddPill("Manual_CyclePromptFamily", $"Preview Glyphs: {HostPromptGlyphModeCodec.ToDisplayLabel(view.PromptGlyphMode)}", view.PromptGlyphMode != HostPromptGlyphMode.Auto, HostOverlayPalette.AccentCyan, isRight =>
        {
            view.PromptGlyphMode = isRight ? HostPromptGlyphMode.Auto : HostPromptGlyphModeCodec.CycleNext(view.PromptGlyphMode);
            view.PromptGlyphProvider.PromptGlyphMode = view.PromptGlyphMode;
            view.EventCallbacks?.OnPromptGlyphModeChanged(view.PromptGlyphMode);
        }, controls);
        layout.AddText($"[{confirm.ShortLabel}] Interact / Confirm   [{cancel.ShortLabel}] Back / Cancel", HostOverlayPalette.TextPrimary);
        layout.AddText($"[{actX.ShortLabel}] Primary Action   [{actY.ShortLabel}] Secondary / Menu", HostOverlayPalette.TextPrimary);
        layout.AddText($"[{save.ShortLabel}] Quick Save   [{load.ShortLabel}] Quick Load   [F1] Menu", HostOverlayPalette.TextMuted);
        layout.AddText("Player Notebook & per-title manual extensions live in <module>\\manual\\.", HostOverlayPalette.TextMuted);

        HostDrawerScrollLayout.AppendExtraRows(layout, HostDrawerTabId.ManualNotebook, descriptor.ExtraRows, view, controls);
        _ = layout.Render(canvas, "MANUAL & REFERENCE", "Manual", ref scrollOffset, out maxScroll, controls, d => view.ScrollActiveTab(d));
    }
}
