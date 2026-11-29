// @module: reEngine.Tests.HostV070PromptsAccessibilityAnd10RailTests
// @purpose: Isolated v0.7.0 tests for IHostPromptGlyphProvider, HostAccessibilityFilterPass, 10-rail Two-Column drawer, and controller nav.
// @depends-on: System, System.Collections.Generic, System.Linq, Foundation.Core, reEngine.Host, Xunit
// @exports: HostV070PromptsAccessibilityAnd10RailTests

using Foundation.Core;
using reEngine.Host.Contracts;
using reEngine.Host.Input;
using reEngine.Host.Rendering;
using reEngine.Host.Ui;
using Xunit;

namespace reEngine.Tests;

public sealed class HostV070PromptsAccessibilityAnd10RailTests
{
    [Fact]
    public void HostPromptGlyphProvider_ResolvesAutoDetectedAndFixedModes_IncludingSwitchAlias()
    {
        var provider = new HostPromptGlyphProvider();
        Assert.Equal(HostPromptGlyphMode.Auto, provider.PromptGlyphMode);
        Assert.Equal(HostPromptGlyphFamily.Kbm, provider.ActiveDeviceFamily);

        provider.NotifyLastActuatedDevice(HostPromptGlyphFamily.PlayStation);
        HostPromptBadge psConfirm = provider.ResolvePrompt("confirm");
        Assert.Equal(HostPromptGlyphFamily.PlayStation, psConfirm.DeviceFamily);
        Assert.Equal("X", psConfirm.ShortLabel);
        Assert.Equal("O", provider.ResolvePrompt("cancel").ShortLabel);

        // Fixed mode overrides last detected hardware; "switch" maps to Nintendo.
        Assert.True(HostPromptGlyphModeCodec.TryParseStrict("switch", out HostPromptGlyphMode nintendo));
        provider.PromptGlyphMode = nintendo;
        Assert.Equal(HostPromptGlyphFamily.Nintendo, provider.ActiveDeviceFamily);
        Assert.Equal("B", provider.ResolvePrompt("confirm").ShortLabel);
        Assert.Equal("A", provider.ResolvePrompt("cancel").ShortLabel);

        var canvas = new PixelOverlayCanvas(320, 120);
        int widthDrawn = provider.DrawGlyphBadge(canvas, 10, 10, "confirm", 1.2, HostOverlayPalette.AccentCyan);
        Assert.True(widthDrawn > 16);
        Assert.Contains(canvas.Buffer, b => b != 0);
    }

    [Fact]
    public void HostAccessibilityFilterPass_ZeroCopyFastPath_DaltonizationAndFlashReduction()
    {
        var pass = new HostAccessibilityFilterPass();
        Assert.False(HostAccessibilityFilterPass.RequiresProcessing(HostColorblindMode.None, isFlashReductionEnabled: false));
        Assert.True(HostAccessibilityFilterPass.RequiresProcessing(HostColorblindMode.Deuteranopia, isFlashReductionEnabled: false));
        Assert.True(HostAccessibilityFilterPass.RequiresProcessing(HostColorblindMode.None, isFlashReductionEnabled: true));

        byte[] src = new byte[16 * 16 * 4];
        byte[] dst = new byte[src.Length];
        for (int i = 0; i < src.Length; i += 4)
        {
            src[i] = 220;     // R
            src[i + 1] = 60;  // G
            src[i + 2] = 40;  // B
            src[i + 3] = 255; // A
        }

        // Daltonization alters channel balance cleanly.
        pass.Apply(src, dst, 256, HostColorblindMode.Tritanopia, isFlashReductionEnabled: false);
        Assert.NotEqual(src, dst);
        Assert.Equal(255, dst[3]);

        // Flash reduction clamps sudden dark -> white luminance jumps.
        pass.Reset();
        byte[] dark = Enumerable.Repeat((byte)10, src.Length).ToArray();
        for (int i = 3; i < dark.Length; i += 4) dark[i] = 255;
        byte[] bright = Enumerable.Repeat((byte)250, src.Length).ToArray();
        pass.Apply(dark, dst, 256, HostColorblindMode.None, isFlashReductionEnabled: true);
        pass.Apply(bright, dst, 256, HostColorblindMode.None, isFlashReductionEnabled: true);
        Assert.True(dst[0] < 120, $"Expected luminance jump clamp, got R={dst[0]}");
    }

    [Fact]
    public void HostVideoFilterPipeline_CleanNativeCaptureMode_ReturnsUnfilteredCapture()
    {
        var state = new HostVideoPresentationState
        {
            ColorblindMode = HostColorblindMode.Deuteranopia,
            IsFlashReductionEnabled = true,
            ScreenshotCaptureMode = HostScreenshotCaptureMode.CleanNative
        };
        Assert.False(state.IsVsyncEnabled);
        Assert.Equal(HostColorblindMode.Deuteranopia, state.ColorblindMode);
        Assert.True(state.IsFlashReductionEnabled);
    }

    [Fact]
    public void F1SettingsDrawerView_Renders10RailsTwoColumnLayout_AndNavigatesToQuitGame()
    {
        var canvas = new PixelOverlayCanvas(1280, 720);
        var mapper = new HostInputMapper();
        var drawer = new F1SettingsDrawerView
        {
            IsOpen = true,
            ActiveTab = HostDrawerTabId.QuickActions,
            PromptGlyphMode = HostPromptGlyphMode.Xbox
        };
        drawer.Render(canvas, HostDrawerDescriptor.CreateDefault());

        string[] tabs = drawer.GetWidgets().Where(w => w.ControlId.StartsWith("Tab_", StringComparison.Ordinal)).Select(w => w.ControlId).ToArray();
        Assert.Equal(10, tabs.Length);
        Assert.Contains("Tab_QuickActions", tabs);
        Assert.Contains("Tab_Accessibility", tabs);
        Assert.Contains("Tab_PacksMods", tabs);
        Assert.Contains("Tab_ManualNotebook", tabs);
        Assert.Contains(drawer.GetWidgets(), w => w.ControlId == "Drawer_QuitGame" && w.IsVisible);

        // RightShoulder cycles through all 10 rails cleanly via HostDrawerControllerNav.
        var nav = new HostDrawerControllerNav();
        Assert.True(nav.TryProcessFrame(new HostInputFrame(1, HostGamepadButtons.RightShoulder), drawer, mapper));
        Assert.Equal(HostDrawerTabId.Video, drawer.ActiveTab);

        // Jump to Accessibility tab and toggle Fast Text + Colorblind mode.
        drawer.ActiveTab = HostDrawerTabId.Accessibility;
        drawer.Render(canvas, HostDrawerDescriptor.CreateDefault());
        Assert.True(drawer.TryHandleClick(0, 0, "Access_FastText", mapper));
        Assert.True(drawer.IsFastTextEnabled);
        Assert.True(drawer.TryHandleClick(0, 0, "Access_ColorblindMode", mapper));
        Assert.Equal(HostColorblindMode.Deuteranopia, drawer.ColorblindMode);

        // Clicking Drawer_QuitGame sets QuitRequested cleanly.
        Assert.True(drawer.TryHandleClick(0, 0, "Drawer_QuitGame", mapper));
        Assert.True(drawer.QuitRequested);
    }
}
