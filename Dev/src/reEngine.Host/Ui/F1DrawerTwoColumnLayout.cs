// @module: reEngine.Host.Ui.F1DrawerTwoColumnLayout
// @purpose: Two-column 10-rail Deep Slate overlay layout renderer (Left Category Rail + Quit Game, Right Content Pane, Footer Prompt Glyphs).
// @depends-on: System, System.Collections.Generic, System.Drawing, Foundation.Core, reEngine.Host.Contracts
// @exports: F1DrawerTwoColumnLayout

using System.Drawing;
using Foundation.Core;
using reEngine.Host.Contracts;

namespace reEngine.Host.Ui;

internal static class F1DrawerTwoColumnLayout
{
    public static readonly (HostDrawerTabId Tab, string ControlId, string Label)[] OrderedRails =
    [
        (HostDrawerTabId.QuickActions, "Tab_QuickActions", "Quick Actions"),
        (HostDrawerTabId.Video, "Tab_Video", "Video"),
        (HostDrawerTabId.Audio, "Tab_Audio", "Audio"),
        (HostDrawerTabId.Controls, "Tab_Controls", "Controls"),
        (HostDrawerTabId.Keybinds, "Tab_Keybinds", "Keybinds"),
        (HostDrawerTabId.Accessibility, "Tab_Accessibility", "Accessibility"),
        (HostDrawerTabId.PacksAndMods, "Tab_PacksMods", "Packs & Mods"),
        (HostDrawerTabId.ManualNotebook, "Tab_ManualNotebook", "Manual / Notes"),
        (HostDrawerTabId.System, "Tab_System", "System"),
        (HostDrawerTabId.DiscMedia, "Tab_DiscMedia", "Media")
    ];

    public static Rectangle ResolveOverlayRect(PixelOverlayCanvas canvas, HostDrawerTabId activeTab, double scale)
    {
        int maxW = Math.Max(320, canvas.Width - 20);
        int baseTarget = activeTab == HostDrawerTabId.Keybinds ? 860 : 660;
        int minW = Math.Min(activeTab == HostDrawerTabId.Keybinds ? 680 : 540, maxW);
        int desiredW = (int)Math.Round(baseTarget * Math.Max(1.0, scale * 0.85));
        int drawerW = Math.Clamp(desiredW, minW, maxW);
        return new Rectangle(canvas.Width - drawerW - 10, 10, drawerW, Math.Max(260, canvas.Height - 20));
    }

    public static void RenderChrome(
        PixelOverlayCanvas canvas,
        Rectangle drawerRect,
        HostDrawerDescriptor descriptor,
        HostDrawerTabId activeTab,
        IHostPromptGlyphProvider promptProvider,
        double scale,
        string? focusedId,
        Dictionary<HostDrawerTabId, Rectangle> tabRects,
        out Rectangle closeRect,
        out Rectangle quitRect,
        out Rectangle contentBody)
    {
        HostOverlayLayoutHelpers.DrawPanel(canvas, drawerRect, HostOverlayPalette.Surface2Glass, HostOverlayPalette.Border);

        int rowH = HostOverlayTextRenderer.GetRowHeight(scale);
        int headerH = rowH + 14;
        int closeW = Math.Clamp((int)Math.Round(66 * scale), 56, 118);
        HostOverlayTextRenderer.DrawText(
            canvas, drawerRect.X + 12, drawerRect.Y + 10,
            HostOverlayTextRenderer.FitText($"{descriptor.EngineDisplayName} — {descriptor.ModuleTitle}", Math.Max(60, drawerRect.Width - closeW - 28), scale),
            HostOverlayPalette.TextPrimary, scale);

        closeRect = HostOverlayLayoutHelpers.DrawPillButton(
            canvas, new Rectangle(drawerRect.Right - closeW - 10, drawerRect.Y + 8, closeW, rowH),
            "Close", false, HostOverlayPalette.AccentCyan, scale, IsFocused(focusedId, "Drawer_CloseButton"));

        int footerH = Math.Max(rowH + 8, 28);
        int bodyTop = drawerRect.Y + headerH;
        int bodyBottom = drawerRect.Bottom - footerH - 4;
        int availH = Math.Max(80, bodyBottom - bodyTop);

        int railW = Math.Clamp((int)Math.Round(152 * Math.Max(1.0, scale * 0.85)), 124, Math.Max(130, drawerRect.Width / 3));
        var railRect = new Rectangle(drawerRect.X + 10, bodyTop, railW, availH);
        HostOverlayLayoutHelpers.DrawPanel(canvas, railRect, HostOverlayPalette.Surface0, HostOverlayPalette.Border);

        int itemCount = OrderedRails.Length + 1; // 10 rails + Quit Game
        int gap = 3;
        int railBtnH = Math.Clamp((availH - 12 - (gap * (itemCount - 1))) / itemCount, 16, rowH);
        int ry = railRect.Y + 6;
        for (int i = 0; i < OrderedRails.Length; i++)
        {
            (HostDrawerTabId tab, string cid, string lbl) = OrderedRails[i];
            var btnRect = new Rectangle(railRect.X + 6, ry, railRect.Width - 12, railBtnH);
            tabRects[tab] = btnRect;
            HostOverlayLayoutHelpers.DrawPillButton(canvas, btnRect, lbl, activeTab == tab, HostOverlayPalette.AccentCyan, Math.Min(scale, 1.05), IsFocused(focusedId, cid));
            ry += railBtnH + gap;
        }

        int quitY = Math.Max(ry + 2, railRect.Bottom - railBtnH - 6);
        quitRect = HostOverlayLayoutHelpers.DrawPillButton(
            canvas, new Rectangle(railRect.X + 6, quitY, railRect.Width - 12, railBtnH),
            "Quit Game", true, HostOverlayPalette.AccentDanger, Math.Min(scale, 1.05), IsFocused(focusedId, "Drawer_QuitGame"));

        int paneX = railRect.Right + 10;
        contentBody = new Rectangle(paneX, bodyTop, Math.Max(120, drawerRect.Right - paneX - 10), availH);

        RenderFooterHints(canvas, new Rectangle(drawerRect.X + 10, bodyBottom + 2, drawerRect.Width - 20, footerH - 4), promptProvider, scale);
    }

    private static void RenderFooterHints(PixelOverlayCanvas canvas, Rectangle footer, IHostPromptGlyphProvider provider, double scale)
    {
        double hintScale = Math.Max(0.75, Math.Min(scale, 1.0));
        int x = footer.X + 2;
        int y = footer.Y + 2;
        DrawHint(canvas, ref x, y, footer.Right, provider, "confirm", "Select", hintScale);
        DrawHint(canvas, ref x, y, footer.Right, provider, "cancel", "Close", hintScale);
        DrawHint(canvas, ref x, y, footer.Right, provider, "rightShoulder", "Next Rail", hintScale);
        string fam = HostPromptGlyphModeCodec.ToFamilyDisplayLabel(provider.ActiveDeviceFamily);
        string devText = $"Device: {fam}";
        int devW = HostOverlayTextRenderer.MeasureText(devText, hintScale).Width;
        if (footer.Right - x > devW + 8)
            HostOverlayTextRenderer.DrawText(canvas, footer.Right - devW - 2, y + 3, devText, HostOverlayPalette.TextMuted, hintScale);
    }

    private static void DrawHint(
        PixelOverlayCanvas canvas, ref int x, int y, int maxRight,
        IHostPromptGlyphProvider provider, string action, string text, double scale)
    {
        if (x + 70 > maxRight) return;
        int w = provider.DrawGlyphBadge(canvas, x, y, action, scale, HostOverlayPalette.AccentCyan);
        x += w + 4;
        HostOverlayTextRenderer.DrawText(canvas, x, y + 3, text, HostOverlayPalette.TextMuted, scale);
        x += HostOverlayTextRenderer.MeasureText(text, scale).Width + 12;
    }

    private static bool IsFocused(string? focusedId, string controlId) =>
        !string.IsNullOrEmpty(focusedId) && string.Equals(focusedId, controlId, StringComparison.OrdinalIgnoreCase);
}
