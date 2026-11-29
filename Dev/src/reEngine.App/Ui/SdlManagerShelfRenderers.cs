// @module: reEngine.App.Ui.SdlManagerShelfRenderers
// @purpose: Pure SDL3 RGBA canvas renderer for reEngine Manager (Header, Library/Engines/Bring-Up shelves, Inspector Drawer, Status Bar).
// @depends-on: System, System.Collections.Generic, System.Drawing, System.IO, Foundation.Core, reEngine.Host.Contracts, reEngine.Host.Ui
// @exports: SdlManagerShelfRenderers

using System.Drawing;
using Foundation.Core;
using reEngine.Core.Bootstrap;
using reEngine.Core.Resolution;
using reEngine.Core.Updates;
using reEngine.Host.Contracts;
using reEngine.Host.Ui;

namespace reEngine.App.Ui;

internal static class SdlManagerShelfRenderers
{
    public static IReadOnlyList<HostWidgetBounds> Render(PixelOverlayCanvas canvas, ReEngineSdlManagerState state)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(state);

        int w = canvas.Width;
        int h = canvas.Height;
        var controls = new List<HostWidgetBounds>(48);
        canvas.Clear(HostOverlayPalette.Surface0);

        RenderHeader(canvas, w, state, controls);

        const int contentTop = 74;
        int statusTop = h - 38;
        int contentHeight = Math.Max(200, statusTop - contentTop - 8);
        int drawerW = state.IsDrawerOpen ? 360 : 0;
        int mainW = Math.Max(320, w - 32 - (drawerW > 0 ? drawerW + 12 : 0));
        var mainRect = new Rectangle(16, contentTop, mainW, contentHeight);

        HostOverlayLayoutHelpers.DrawPanel(canvas, mainRect, HostOverlayPalette.Surface2Glass, HostOverlayPalette.Border);
        switch (state.ActiveShelf)
        {
            case ManagerShelfKind.Library: RenderLibraryShelf(canvas, mainRect, state, controls); break;
            case ManagerShelfKind.Engines: RenderEnginesShelf(canvas, mainRect, state, controls); break;
            default: RenderBringUpShelf(canvas, mainRect, state, controls); break;
        }

        if (state.IsDrawerOpen)
        {
            var drawerRect = new Rectangle(mainRect.Right + 12, contentTop, drawerW, contentHeight);
            RenderInspectorDrawer(canvas, drawerRect, state, controls);
        }

        var statusRect = new Rectangle(16, statusTop, w - 32, 28);
        HostOverlayLayoutHelpers.DrawBanner(canvas, statusRect, $"{state.GetStatusSnapshot()}   |   reEngine v{ReEnginePackagingConstants.Version}", HostOverlayPalette.Surface2Glass, HostOverlayPalette.Border, HostOverlayPalette.TextMuted, 0.95);
        return controls;
    }

    private static void RenderHeader(PixelOverlayCanvas canvas, int w, ReEngineSdlManagerState state, List<HostWidgetBounds> controls)
    {
        HostOverlayLayoutHelpers.DrawPanel(canvas, new Rectangle(0, 0, w, 66), HostOverlayPalette.Surface2Glass, HostOverlayPalette.Border);
        HostOverlayTextRenderer.DrawText(canvas, 18, 12, $"reEngine Manager  v{ReEnginePackagingConstants.Version}", HostOverlayPalette.TextPrimary, 1.35);
        HostOverlayTextRenderer.DrawText(canvas, 18, 38, $"Assoc: {state.AssocPillText}  |  Decomp: {state.DecompPillText}  |  Updates: {state.GetUpdatePillSnapshot()}", HostOverlayPalette.AccentCyan, 0.95);

        int px = Math.Max(480, w - 700);
        AddButton(canvas, controls, "Pill_Library", "Tab", new Rectangle(px, 16, 114, 34), "Library", state.ActiveShelf == ManagerShelfKind.Library, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Pill_Engines", "Tab", new Rectangle(px + 122, 16, 114, 34), "Engines", state.ActiveShelf == ManagerShelfKind.Engines, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Pill_BringUp", "Tab", new Rectangle(px + 244, 16, 122, 34), "Bring-Up", state.ActiveShelf == ManagerShelfKind.BringUp, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Btn_ToggleDrawer", "Button", new Rectangle(w - 252, 16, 146, 34), state.IsDrawerOpen ? "Hide Drawer" : "Inspector Drawer", state.IsDrawerOpen, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Btn_Close", "Button", new Rectangle(w - 98, 16, 82, 34), "Close", false, HostOverlayPalette.AccentDanger);
    }

    private static void RenderLibraryShelf(PixelOverlayCanvas canvas, Rectangle area, ReEngineSdlManagerState state, List<HostWidgetBounds> controls)
    {
        HostOverlayTextRenderer.DrawText(canvas, area.X + 16, area.Y + 14, "Library & Quick Launch Defaults", HostOverlayPalette.TextPrimary, 1.15);
        int x = area.X + 16;
        int y = area.Y + 46;
        int colW = Math.Max(220, (area.Width - 48) / 2);

        AddButton(canvas, controls, "Cmb_Backend", "ComboBox", new Rectangle(x, y, colW, 34), $"Backend: {state.Bundle.Video.BackendId}", false, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Cmb_Scale", "ComboBox", new Rectangle(x + colW + 16, y, colW, 34), $"Resolution Scale: {state.Bundle.Video.ResolutionScale}x", false, HostOverlayPalette.AccentCyan);
        y += 42;
        AddToggle(canvas, controls, "Chk_Fullscreen", new Rectangle(x, y, colW, 34), "Default Fullscreen", state.Bundle.Video.IsFullscreen);
        AddToggle(canvas, controls, "Chk_JitBringup", new Rectangle(x + colW + 16, y, colW, 34), "Allow Live JIT Fallback", state.Bundle.Core.IsJitEnabled);
        y += 42;
        AddButton(canvas, controls, "Btn_OpenPackage", "Button", new Rectangle(x, y, colW, 36), "Open & Launch .recomp Package...", true, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Btn_VerifyPackage", "Button", new Rectangle(x + colW + 16, y, colW, 36), "Verify .recomp / .decomp Package...", false, HostOverlayPalette.AccentCyan);
        y += 50;

        HostOverlayTextRenderer.DrawText(canvas, x, y, "Execution Resilience, Display Filters & Audio Defaults", HostOverlayPalette.AccentCyan, 1.05);
        y += 28;
        AddToggle(canvas, controls, "Chk_PreloadMediaToRam", new Rectangle(x, y, colW, 32), "Preload Media to RAM", state.Bundle.Core.ShouldPreloadMediaToRam);
        AddToggle(canvas, controls, "Chk_FastBoot", new Rectangle(x + colW + 16, y, colW, 32), "Fast Boot", state.Bundle.Core.IsFastBootEnabled);
        y += 40;
        AddButton(canvas, controls, "Cmb_DisplayMode", "ComboBox", new Rectangle(x, y, colW, 32), $"Display: {state.Bundle.Video.DisplayMode}", false, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Cmb_AspectRatio", "ComboBox", new Rectangle(x + colW + 16, y, colW, 32), $"Aspect: {state.Bundle.Video.AspectRatioMode}", false, HostOverlayPalette.AccentCyan);
        y += 40;
        AddButton(canvas, controls, "Cmb_VideoFilter", "ComboBox", new Rectangle(x, y, colW, 32), $"Filter: {state.Bundle.Video.VideoFilterMode}", false, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Cmb_AudioDriver", "ComboBox", new Rectangle(x + colW + 16, y, colW, 32), $"Audio Driver: {(string.IsNullOrWhiteSpace(state.Bundle.Audio.AudioDriver) ? "auto" : state.Bundle.Audio.AudioDriver)}", false, HostOverlayPalette.AccentCyan);
        y += 40;
        AddToggle(canvas, controls, "Chk_Vsync", new Rectangle(x, y, colW, 32), "VSync", state.Bundle.Video.IsVsyncEnabled);
        AddToggle(canvas, controls, "Chk_TrueColor", new Rectangle(x + colW + 16, y, colW, 32), "24-bit True Color", state.Bundle.Video.IsTrueColor24BitEnabled);
        y += 40;
        AddToggle(canvas, controls, "Chk_Dithering", new Rectangle(x, y, colW, 32), "Ordered Dithering", state.Bundle.Video.IsDitheringEnabled);
        AddToggle(canvas, controls, "Chk_AudioMuted", new Rectangle(x + colW + 16, y, colW, 32), "Mute Audio", state.Bundle.Audio.IsAudioMuted);
        y += 40;
        AddButton(canvas, controls, "Cmb_AudioFilterPreset", "ComboBox", new Rectangle(x, y, colW, 34), $"Audio Filter: {HostAudioPresetHelper.ToId(state.ActiveAudioPreset)}", false, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Btn_ResetSafeMode", "Button", new Rectangle(x + colW + 16, y, colW, 34), state.Bundle.Core.IsSafeModeActive ? "Reset Safe Mode (ACTIVE)" : "Safe Mode: OFF (Reset)", state.Bundle.Core.IsSafeModeActive, HostOverlayPalette.AccentWarning);
    }

    private static void RenderEnginesShelf(PixelOverlayCanvas canvas, Rectangle area, ReEngineSdlManagerState state, List<HostWidgetBounds> controls)
    {
        HostOverlayTextRenderer.DrawText(canvas, area.X + 16, area.Y + 14, $"Installed Side-by-Side Engines ({state.Engines.Count})", HostOverlayPalette.TextPrimary, 1.15);
        int x = area.X + 16;
        int y = area.Y + 46;
        int colW = Math.Max(220, (area.Width - 48) / 2);

        AddToggle(canvas, controls, "Chk_CheckUpdates", new Rectangle(x, y, colW, 32), "Check Engine Updates on Launch", state.Bundle.Core.ShouldCheckUpdates);
        AddToggle(canvas, controls, "Chk_AutoStage", new Rectangle(x + colW + 16, y, colW, 32), "Auto-Stage Compatible Patches", state.Bundle.Core.ShouldAutoStagePatches);
        y += 40;
        AddButton(canvas, controls, "Cmb_InstallProfile", "ComboBox", new Rectangle(x, y, colW, 34), $"Install Profile: {ReEngineAppStatusHelper.GetInstallProfile(state.Bundle.Core)}", false, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Btn_CheckUpdates", "Button", new Rectangle(x + colW + 16, y, colW, 34), "Check Updates Now", false, HostOverlayPalette.AccentCyan);
        y += 42;
        AddButton(canvas, controls, "Btn_PinTrack", "Button", new Rectangle(x, y, colW / 2 + 40, 34), "Pin Selected Track", false, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Btn_ClearPins", "Button", new Rectangle(x + colW / 2 + 48, y, colW / 2 - 48, 34), "Clear Pins", false, HostOverlayPalette.AccentWarning);
        AddButton(canvas, controls, "Btn_RegisterAssoc", "Button", new Rectangle(x + colW + 16, y, colW, 34), "Register .recomp / .decomp Associations", false, HostOverlayPalette.AccentSuccess);
        y += 48;

        for (int i = 0; i < Math.Min(state.Engines.Count, 8); i++)
        {
            InstalledEngineCandidate eng = state.Engines[i];
            bool selected = i == state.SelectedEngineIndex;
            string label = $"{eng.EngineId} v{eng.Version}  —  {Path.GetFileName(eng.ExecutablePath)}";
            AddButton(canvas, controls, $"EngineRow_{i}", "ListItem", new Rectangle(x, y, area.Width - 32, 32), label, selected, HostOverlayPalette.AccentCyan);
            y += 38;
        }
    }

    private static void RenderBringUpShelf(PixelOverlayCanvas canvas, Rectangle area, ReEngineSdlManagerState state, List<HostWidgetBounds> controls)
    {
        HostOverlayTextRenderer.DrawText(canvas, area.X + 16, area.Y + 14, "Clean-Room .decomp Bring-Up Pipeline", HostOverlayPalette.TextPrimary, 1.15);
        int x = area.X + 16;
        int y = area.Y + 46;
        int colW = Math.Max(220, (area.Width - 48) / 2);

        AddButton(canvas, controls, "Btn_OpenDecomp", "Button", new Rectangle(x, y, colW, 34), "Open .decomp Recipe...", false, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Btn_LocateMedia", "Button", new Rectangle(x + colW + 16, y, colW, 34), "Locate Personal Media...", false, HostOverlayPalette.AccentCyan);
        y += 42;
        AddButton(canvas, controls, "Cmb_DecompStage", "ComboBox", new Rectangle(x, y, 220, 34), $"Target Stage: {state.SelectedDecompStage}", false, HostOverlayPalette.AccentCyan);
        AddButton(canvas, controls, "Btn_RunStage", "Button", new Rectangle(x + 232, y, 220, 34), "Run Bring-Up Stage", state.LoadedDecompManifest is not null, HostOverlayPalette.AccentSuccess);
        AddButton(canvas, controls, "Btn_VerifyDecomp", "Button", new Rectangle(x + 464, y, Math.Max(140, area.Width - 496), 34), "Verify .decomp Package", false, HostOverlayPalette.AccentCyan);
        y += 48;

        string targetDesc = state.LoadedDecompManifest is { } m ? $"{m.Title} ({m.ModuleId} -> {m.EngineId}, track={m.CompatibleEngineTrack})" : "Drop or open a .decomp recipe to prepare pipeline bring-up.";
        HostOverlayLayoutHelpers.DrawBanner(canvas, new Rectangle(x, y, area.Width - 32, 30), targetDesc, HostOverlayPalette.Surface3Glass, HostOverlayPalette.Border, HostOverlayPalette.TextPrimary, 0.95);
        y += 38;
        HostOverlayLayoutHelpers.DrawBanner(canvas, new Rectangle(x, y, area.Width - 32, 30), $"Media: {state.DecompMediaSummary}", HostOverlayPalette.Surface3Glass, HostOverlayPalette.Border, HostOverlayPalette.AccentCyan, 0.95);
        y += 42;

        var logBox = new Rectangle(x, y, area.Width - 32, Math.Max(80, area.Bottom - y - 16));
        HostOverlayLayoutHelpers.DrawPanel(canvas, logBox, HostOverlayPalette.Surface0, HostOverlayPalette.Border);
        int ly = logBox.Y + 8;
        IReadOnlyList<string> logs = state.CopyDecompLogs();
        foreach (string line in logs.TakeLast(Math.Max(1, (logBox.Height - 16) / 18)))
        {
            HostOverlayTextRenderer.DrawText(canvas, logBox.X + 8, ly, HostOverlayTextRenderer.FitText(line, logBox.Width - 16, 0.9), HostOverlayPalette.TextMuted, 0.9);
            ly += 18;
        }
    }

    private static void RenderInspectorDrawer(PixelOverlayCanvas canvas, Rectangle rect, ReEngineSdlManagerState state, List<HostWidgetBounds> controls)
    {
        HostOverlayLayoutHelpers.DrawPanel(canvas, rect, HostOverlayPalette.Surface3Glass, HostOverlayPalette.AccentCyan);
        controls.Add(new HostWidgetBounds("Drawer_Panel", "Panel", "Inspector Drawer", rect, true));
        HostOverlayTextRenderer.DrawText(canvas, rect.X + 14, rect.Y + 14, "Inspector Drawer", HostOverlayPalette.TextPrimary, 1.15);
        AddButton(canvas, controls, "Drawer_CloseButton", "Button", new Rectangle(rect.Right - 76, rect.Y + 10, 64, 28), "Close", false, HostOverlayPalette.Border);

        int y = rect.Y + 52;
        string[] lines =
        [
            $"Target: {(state.SelectedEngine is { } e ? $"{e.EngineId} v{e.Version}" : "Suite Default")}",
            $"Execution: {(state.Bundle.Core.IsJitEnabled ? "Live JIT Fallback" : "Precompiled AOT")} | Safe Mode: {(state.Bundle.Core.IsSafeModeActive ? "ACTIVE" : "OFF")}",
            $"Display: {state.Bundle.Video.DisplayMode} | Scale: {state.Bundle.Video.ResolutionScale}x",
            $"Filter: {state.Bundle.Video.VideoFilterMode} | Audio: {state.Bundle.Audio.AudioDriver}",
            $"AOT Cache: {state.AotStatus.AssemblyCount} precompiled module(s)",
            $"Pinned Tracks: {state.FormatPinnedSummary()}",
            "Zero bundled retail ROMs, discs, or BIOS."
        ];
        foreach (string line in lines)
        {
            HostOverlayTextRenderer.DrawText(canvas, rect.X + 14, y, HostOverlayTextRenderer.FitText(line, rect.Width - 28, 0.95), HostOverlayPalette.TextPrimary, 0.95);
            y += 26;
        }
        AddButton(canvas, controls, "Drawer_ClearPinButton", "Button", new Rectangle(rect.X + 14, rect.Bottom - 48, rect.Width - 28, 34), "Clear Pinned Track", false, HostOverlayPalette.AccentWarning);
    }

    private static void AddButton(PixelOverlayCanvas canvas, List<HostWidgetBounds> controls, string id, string type, Rectangle rect, string label, bool active, RgbaColor accent)
    {
        HostOverlayLayoutHelpers.DrawPillButton(canvas, rect, label, active, accent, 0.95);
        controls.Add(new HostWidgetBounds(id, type, label, rect, true));
    }

    private static void AddToggle(PixelOverlayCanvas canvas, List<HostWidgetBounds> controls, string id, Rectangle rect, string label, bool isOn)
    {
        HostOverlayLayoutHelpers.DrawToggleRow(canvas, rect, label, isOn, HostOverlayPalette.AccentSuccess, 0.95);
        controls.Add(new HostWidgetBounds(id, "CheckBox", label, rect, true));
    }
}
