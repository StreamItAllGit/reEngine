// @module: reEngine.Host.Ui.HostPromptGlyphProvider
// @purpose: Clean-room dynamic device-matching prompt resolver and geometric badge renderer across KBM, Xbox, PlayStation, Nintendo, Steam Deck, and Generic HID.
// @depends-on: System, System.Collections.Generic, Foundation.Core, reEngine.Host.Contracts
// @exports: HostPromptGlyphProvider

using Foundation.Core;
using reEngine.Host.Contracts;

namespace reEngine.Host.Ui;

/// <summary>
/// Clean-room <see cref="IHostPromptGlyphProvider"/> supporting <c>promptGlyphMode</c> auto-detection
/// and explicit device family overrides atop <see cref="PixelOverlayCanvas"/>.
/// </summary>
public sealed class HostPromptGlyphProvider : IHostPromptGlyphProvider
{
    private enum PromptSlot
    {
        None = -1,
        Menu = 0,
        Hud = 1,
        QuickSave = 2,
        QuickLoad = 3,
        Confirm = 4,
        South = 5,
        Cancel = 6,
        East = 7,
        West = 8,
        North = 9,
        LeftShoulder = 10,
        RightShoulder = 11
    }

    private static readonly HostPromptBadge[,] CachedBadges = BuildCachedBadges();
    private HostPromptGlyphFamily _lastDetectedDevice = HostPromptGlyphFamily.Kbm;

    /// <inheritdoc />
    public HostPromptGlyphMode PromptGlyphMode { get; set; } = HostPromptGlyphMode.Auto;

    /// <inheritdoc />
    public HostPromptGlyphFamily ActiveDeviceFamily => PromptGlyphMode switch
    {
        HostPromptGlyphMode.Kbm => HostPromptGlyphFamily.Kbm,
        HostPromptGlyphMode.Xbox => HostPromptGlyphFamily.Xbox,
        HostPromptGlyphMode.PlayStation => HostPromptGlyphFamily.PlayStation,
        HostPromptGlyphMode.Nintendo => HostPromptGlyphFamily.Nintendo,
        HostPromptGlyphMode.SteamDeck => HostPromptGlyphFamily.SteamDeck,
        HostPromptGlyphMode.Generic => HostPromptGlyphFamily.Generic,
        _ => _lastDetectedDevice
    };

    /// <inheritdoc />
    public void NotifyLastActuatedDevice(HostPromptGlyphFamily detectedFamily) =>
        _lastDetectedDevice = detectedFamily;

    /// <inheritdoc />
    public HostPromptBadge ResolvePrompt(string actionOrButtonId)
    {
        HostPromptGlyphFamily fam = ActiveDeviceFamily;
        if (string.IsNullOrEmpty(actionOrButtonId))
        {
            return new HostPromptBadge(fam, actionOrButtonId ?? string.Empty, actionOrButtonId ?? "?", actionOrButtonId ?? "Input", HostGlyphShapeKind.Pill, HostOverlayPalette.TextMuted);
        }

        PromptSlot slot = ResolveSlotFast(actionOrButtonId);
        if (slot == PromptSlot.None)
        {
            return new HostPromptBadge(fam, actionOrButtonId, actionOrButtonId, actionOrButtonId, HostGlyphShapeKind.Pill, HostOverlayPalette.TextMuted);
        }

        HostPromptBadge template = CachedBadges[(int)fam, (int)slot];
        return string.Equals(actionOrButtonId, template.ActionOrButtonId, StringComparison.Ordinal)
            ? template
            : template with { ActionOrButtonId = actionOrButtonId };
    }

    /// <inheritdoc />
    public int DrawGlyphBadge(PixelOverlayCanvas canvas, int x, int y, string actionOrButtonId, double uiTextScale, RgbaColor accent)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        HostPromptGlyphFamily fam = ActiveDeviceFamily;
        PromptSlot slot = string.IsNullOrEmpty(actionOrButtonId) ? PromptSlot.None : ResolveSlotFast(actionOrButtonId);
        HostPromptBadge badge = slot != PromptSlot.None
            ? CachedBadges[(int)fam, (int)slot]
            : new HostPromptBadge(fam, actionOrButtonId ?? string.Empty, actionOrButtonId ?? "?", actionOrButtonId ?? "Input", HostGlyphShapeKind.Pill, HostOverlayPalette.TextMuted);

        double scale = HostOverlayTextRenderer.ClampUiTextScale(uiTextScale);
        (int textW, int textH) = HostOverlayTextRenderer.MeasureText(badge.ShortLabel, scale);
        int padX = Math.Max(5, (int)Math.Round(6 * scale));
        int badgeH = Math.Max(16, textH + Math.Max(6, (int)Math.Round(6 * scale)));
        int badgeW = badge.ShapeKind == HostGlyphShapeKind.Circle
            ? Math.Max(badgeH, textW + (padX * 2))
            : textW + (padX * 2);

        RgbaColor tint = accent.A > 0 && badge.ShapeKind == HostGlyphShapeKind.Keycap ? accent : badge.BadgeColor;
        RgbaColor fill = new(32, 36, 44, 235);
        canvas.FillRect(x, y, badgeW, badgeH, fill);
        canvas.StrokeRect(x, y, badgeW, badgeH, tint, 1);

        int tx = x + ((badgeW - textW) / 2);
        int ty = y + ((badgeH - textH) / 2);
        HostOverlayTextRenderer.DrawText(canvas, tx, ty, badge.ShortLabel, tint, scale);
        return badgeW;
    }

    private static PromptSlot ResolveSlotFast(string raw) => raw switch
    {
        "menu" or "togglemenu" or "f1" => PromptSlot.Menu,
        "hud" or "togglehud" or "f3" => PromptSlot.Hud,
        "quicksave" or "f5" => PromptSlot.QuickSave,
        "quickload" or "f9" => PromptSlot.QuickLoad,
        "confirm" or "a" => PromptSlot.Confirm,
        "south" => PromptSlot.South,
        "cancel" or "b" => PromptSlot.Cancel,
        "east" => PromptSlot.East,
        "west" or "x" => PromptSlot.West,
        "north" or "y" => PromptSlot.North,
        "leftshoulder" or "lb" => PromptSlot.LeftShoulder,
        "rightshoulder" or "rb" => PromptSlot.RightShoulder,
        _ => ResolveSlotSpan(raw.AsSpan().Trim())
    };

    private static PromptSlot ResolveSlotSpan(ReadOnlySpan<char> key) => key.Length switch
    {
        1 when key.Equals("a", StringComparison.OrdinalIgnoreCase) => PromptSlot.Confirm,
        1 when key.Equals("b", StringComparison.OrdinalIgnoreCase) => PromptSlot.Cancel,
        1 when key.Equals("x", StringComparison.OrdinalIgnoreCase) => PromptSlot.West,
        1 when key.Equals("y", StringComparison.OrdinalIgnoreCase) => PromptSlot.North,
        2 when key.Equals("f1", StringComparison.OrdinalIgnoreCase) => PromptSlot.Menu,
        2 when key.Equals("f3", StringComparison.OrdinalIgnoreCase) => PromptSlot.Hud,
        2 when key.Equals("f5", StringComparison.OrdinalIgnoreCase) => PromptSlot.QuickSave,
        2 when key.Equals("f9", StringComparison.OrdinalIgnoreCase) => PromptSlot.QuickLoad,
        2 when key.Equals("lb", StringComparison.OrdinalIgnoreCase) => PromptSlot.LeftShoulder,
        2 when key.Equals("rb", StringComparison.OrdinalIgnoreCase) => PromptSlot.RightShoulder,
        3 when key.Equals("hud", StringComparison.OrdinalIgnoreCase) => PromptSlot.Hud,
        4 when key.Equals("menu", StringComparison.OrdinalIgnoreCase) => PromptSlot.Menu,
        4 when key.Equals("east", StringComparison.OrdinalIgnoreCase) => PromptSlot.East,
        4 when key.Equals("west", StringComparison.OrdinalIgnoreCase) => PromptSlot.West,
        5 when key.Equals("south", StringComparison.OrdinalIgnoreCase) => PromptSlot.South,
        5 when key.Equals("north", StringComparison.OrdinalIgnoreCase) => PromptSlot.North,
        6 when key.Equals("cancel", StringComparison.OrdinalIgnoreCase) => PromptSlot.Cancel,
        7 when key.Equals("confirm", StringComparison.OrdinalIgnoreCase) => PromptSlot.Confirm,
        9 when key.Equals("quicksave", StringComparison.OrdinalIgnoreCase) => PromptSlot.QuickSave,
        9 when key.Equals("quickload", StringComparison.OrdinalIgnoreCase) => PromptSlot.QuickLoad,
        9 when key.Equals("togglehud", StringComparison.OrdinalIgnoreCase) => PromptSlot.Hud,
        10 when key.Equals("togglemenu", StringComparison.OrdinalIgnoreCase) => PromptSlot.Menu,
        12 when key.Equals("leftshoulder", StringComparison.OrdinalIgnoreCase) => PromptSlot.LeftShoulder,
        13 when key.Equals("rightshoulder", StringComparison.OrdinalIgnoreCase) => PromptSlot.RightShoulder,
        _ => PromptSlot.None
    };

    private static HostPromptBadge[,] BuildCachedBadges()
    {
        var table = new HostPromptBadge[6, 12];
        for (int f = 0; f < 6; f++)
        {
            var fam = (HostPromptGlyphFamily)f;
            table[f, (int)PromptSlot.Menu] = fam == HostPromptGlyphFamily.Kbm
                ? new(fam, "menu", "F1", "F1 Key", HostGlyphShapeKind.Keycap, HostOverlayPalette.AccentCyan)
                : new(fam, "menu", "L3+R3", "Menu Chord", HostGlyphShapeKind.Pill, HostOverlayPalette.AccentCyan);
            table[f, (int)PromptSlot.Hud] = new(HostPromptGlyphFamily.Kbm, "hud", "F3", "F3 HUD", HostGlyphShapeKind.Keycap, HostOverlayPalette.AccentCyan);
            table[f, (int)PromptSlot.QuickSave] = new(HostPromptGlyphFamily.Kbm, "quicksave", "F5", "F5 Quick Save", HostGlyphShapeKind.Keycap, HostOverlayPalette.AccentSuccess);
            table[f, (int)PromptSlot.QuickLoad] = new(HostPromptGlyphFamily.Kbm, "quickload", "F9", "F9 Quick Load", HostGlyphShapeKind.Keycap, HostOverlayPalette.AccentWarning);

            table[f, (int)PromptSlot.Confirm] = CreateFaceBadge(fam, "confirm", isSouth: true);
            table[f, (int)PromptSlot.South] = CreateFaceBadge(fam, "south", isSouth: true);
            table[f, (int)PromptSlot.Cancel] = CreateFaceBadge(fam, "cancel", isSouth: false);
            table[f, (int)PromptSlot.East] = CreateFaceBadge(fam, "east", isSouth: false);
            table[f, (int)PromptSlot.West] = CreateWestBadge(fam);
            table[f, (int)PromptSlot.North] = CreateNorthBadge(fam);
            table[f, (int)PromptSlot.LeftShoulder] = CreateShoulderBadge(fam, "leftshoulder", isLeft: true);
            table[f, (int)PromptSlot.RightShoulder] = CreateShoulderBadge(fam, "rightshoulder", isLeft: false);
        }
        return table;
    }

    private static HostPromptBadge CreateFaceBadge(HostPromptGlyphFamily fam, string id, bool isSouth) => (fam, isSouth) switch
    {
        (HostPromptGlyphFamily.PlayStation, true) => new(fam, id, "X", "Cross", HostGlyphShapeKind.Cross, new(96, 165, 250, 255)),
        (HostPromptGlyphFamily.PlayStation, false) => new(fam, id, "O", "Circle", HostGlyphShapeKind.Circle, new(248, 113, 113, 255)),
        (HostPromptGlyphFamily.Nintendo, true) => new(fam, id, "B", "B Button", HostGlyphShapeKind.Circle, new(251, 191, 36, 255)),
        (HostPromptGlyphFamily.Nintendo, false) => new(fam, id, "A", "A Button", HostGlyphShapeKind.Circle, new(248, 113, 113, 255)),
        (HostPromptGlyphFamily.Kbm, true) => new(fam, id, "Enter", "Enter / Click", HostGlyphShapeKind.Keycap, HostOverlayPalette.AccentCyan),
        (HostPromptGlyphFamily.Kbm, false) => new(fam, id, "Esc", "Escape", HostGlyphShapeKind.Keycap, HostOverlayPalette.TextMuted),
        (HostPromptGlyphFamily.Generic, true) => new(fam, id, "B1", "Button 1", HostGlyphShapeKind.Circle, HostOverlayPalette.AccentCyan),
        (HostPromptGlyphFamily.Generic, false) => new(fam, id, "B2", "Button 2", HostGlyphShapeKind.Circle, HostOverlayPalette.AccentWarning),
        (_, true) => new(fam, id, "A", "A Button", HostGlyphShapeKind.Circle, new(52, 211, 153, 255)),
        (_, false) => new(fam, id, "B", "B Button", HostGlyphShapeKind.Circle, new(248, 113, 113, 255))
    };

    private static HostPromptBadge CreateWestBadge(HostPromptGlyphFamily fam) => fam switch
    {
        HostPromptGlyphFamily.PlayStation => new(fam, "west", "[]", "Square", HostGlyphShapeKind.Square, new(244, 114, 182, 255)),
        HostPromptGlyphFamily.Nintendo => new(fam, "west", "Y", "Y Button", HostGlyphShapeKind.Circle, new(96, 165, 250, 255)),
        HostPromptGlyphFamily.Kbm => new(fam, "west", "R", "Reset (R-Click)", HostGlyphShapeKind.Keycap, HostOverlayPalette.AccentWarning),
        _ => new(fam, "west", "X", "X Button", HostGlyphShapeKind.Circle, new(96, 165, 250, 255))
    };

    private static HostPromptBadge CreateNorthBadge(HostPromptGlyphFamily fam) => fam switch
    {
        HostPromptGlyphFamily.PlayStation => new(fam, "north", "/\\", "Triangle", HostGlyphShapeKind.Triangle, new(52, 211, 153, 255)),
        HostPromptGlyphFamily.Nintendo => new(fam, "north", "X", "X Button", HostGlyphShapeKind.Circle, new(52, 211, 153, 255)),
        HostPromptGlyphFamily.Kbm => new(fam, "north", "Tab", "Cycle", HostGlyphShapeKind.Keycap, HostOverlayPalette.AccentCyan),
        _ => new(fam, "north", "Y", "Y Button", HostGlyphShapeKind.Circle, new(251, 191, 36, 255))
    };

    private static HostPromptBadge CreateShoulderBadge(HostPromptGlyphFamily fam, string id, bool isLeft) => (fam, isLeft) switch
    {
        (HostPromptGlyphFamily.PlayStation, true) => new(fam, id, "L1", "L1", HostGlyphShapeKind.Pill, HostOverlayPalette.TextPrimary),
        (HostPromptGlyphFamily.PlayStation, false) => new(fam, id, "R1", "R1", HostGlyphShapeKind.Pill, HostOverlayPalette.TextPrimary),
        (HostPromptGlyphFamily.Nintendo, true) => new(fam, id, "L", "L Bumper", HostGlyphShapeKind.Pill, HostOverlayPalette.TextPrimary),
        (HostPromptGlyphFamily.Nintendo, false) => new(fam, id, "R", "R Bumper", HostGlyphShapeKind.Pill, HostOverlayPalette.TextPrimary),
        (HostPromptGlyphFamily.Kbm, true) => new(fam, id, "PgUp", "Prev Rail", HostGlyphShapeKind.Keycap, HostOverlayPalette.TextPrimary),
        (HostPromptGlyphFamily.Kbm, false) => new(fam, id, "PgDn", "Next Rail", HostGlyphShapeKind.Keycap, HostOverlayPalette.TextPrimary),
        (HostPromptGlyphFamily.Generic, true) => new(fam, id, "L1", "Left Shoulder", HostGlyphShapeKind.Pill, HostOverlayPalette.TextPrimary),
        (HostPromptGlyphFamily.Generic, false) => new(fam, id, "R1", "Right Shoulder", HostGlyphShapeKind.Pill, HostOverlayPalette.TextPrimary),
        (HostPromptGlyphFamily.SteamDeck, true) => new(fam, id, "L1", "Left Bumper", HostGlyphShapeKind.Pill, HostOverlayPalette.TextPrimary),
        (HostPromptGlyphFamily.SteamDeck, false) => new(fam, id, "R1", "Right Bumper", HostGlyphShapeKind.Pill, HostOverlayPalette.TextPrimary),
        (_, true) => new(fam, id, "LB", "Left Bumper", HostGlyphShapeKind.Pill, HostOverlayPalette.TextPrimary),
        (_, false) => new(fam, id, "RB", "Right Bumper", HostGlyphShapeKind.Pill, HostOverlayPalette.TextPrimary)
    };
}
