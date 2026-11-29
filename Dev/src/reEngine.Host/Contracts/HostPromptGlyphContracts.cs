// @module: reEngine.Host.Contracts.HostPromptGlyphContracts
// @purpose: Device-matching dynamic prompt glyph families, promptGlyphMode codec, and IHostPromptGlyphProvider contracts.
// @depends-on: System, Foundation.Core
// @exports: HostPromptGlyphFamily, HostPromptGlyphMode, HostPromptGlyphModeCodec, HostGlyphShapeKind, HostPromptBadge, IHostPromptGlyphProvider

using Foundation.Core;

namespace reEngine.Host.Contracts;

/// <summary>Active resolved hardware device family rendered by prompt glyphs.</summary>
public enum HostPromptGlyphFamily
{
    Kbm = 0,
    Xbox = 1,
    PlayStation = 2,
    Nintendo = 3,
    SteamDeck = 4,
    Generic = 5
}

/// <summary>Player preference controlling dynamic vs fixed button prompts (Standard 18: <c>promptGlyphMode</c>).</summary>
public enum HostPromptGlyphMode
{
    Auto = 0,
    Kbm = 1,
    Xbox = 2,
    PlayStation = 3,
    Nintendo = 4,
    SteamDeck = 5,
    Generic = 6
}

/// <summary>Visual shape category used for crisp clean-room geometric button badges.</summary>
public enum HostGlyphShapeKind
{
    Keycap = 0,
    Circle = 1,
    Cross = 2,
    Square = 3,
    Triangle = 4,
    Pill = 5
}

/// <summary>Resolved clean-room button/key glyph metadata returned by <see cref="IHostPromptGlyphProvider"/>.</summary>
public sealed record HostPromptBadge(
    HostPromptGlyphFamily DeviceFamily,
    string ActionOrButtonId,
    string ShortLabel,
    string FullLabel,
    HostGlyphShapeKind ShapeKind,
    RgbaColor BadgeColor);

/// <summary>Normalizes, formats, and cycles <see cref="HostPromptGlyphMode"/> values per Standard 18 &amp; R07.</summary>
public static class HostPromptGlyphModeCodec
{
    public static HostPromptGlyphMode Parse(string? raw) =>
        TryParseStrict(raw, out HostPromptGlyphMode mode) ? mode : HostPromptGlyphMode.Auto;

    public static bool TryParseStrict(string? raw, out HostPromptGlyphMode mode)
    {
        mode = HostPromptGlyphMode.Auto;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        switch (raw.Trim().ToLowerInvariant())
        {
            case "auto": mode = HostPromptGlyphMode.Auto; return true;
            case "kbm" or "keyboard": mode = HostPromptGlyphMode.Kbm; return true;
            case "xbox": mode = HostPromptGlyphMode.Xbox; return true;
            case "playstation" or "ps" or "dualsense" or "dualshock": mode = HostPromptGlyphMode.PlayStation; return true;
            case "nintendo" or "switch": mode = HostPromptGlyphMode.Nintendo; return true;
            case "steamdeck" or "deck": mode = HostPromptGlyphMode.SteamDeck; return true;
            case "generic" or "hid": mode = HostPromptGlyphMode.Generic; return true;
            default: return false;
        }
    }

    public static string ToCanonicalId(HostPromptGlyphMode mode) => mode switch
    {
        HostPromptGlyphMode.Kbm => "kbm",
        HostPromptGlyphMode.Xbox => "xbox",
        HostPromptGlyphMode.PlayStation => "playstation",
        HostPromptGlyphMode.Nintendo => "nintendo",
        HostPromptGlyphMode.SteamDeck => "steamDeck",
        HostPromptGlyphMode.Generic => "generic",
        _ => "auto"
    };

    public static string ToDisplayLabel(HostPromptGlyphMode mode) => mode switch
    {
        HostPromptGlyphMode.Kbm => "KB/M",
        HostPromptGlyphMode.Xbox => "Xbox",
        HostPromptGlyphMode.PlayStation => "PlayStation",
        HostPromptGlyphMode.Nintendo => "Nintendo",
        HostPromptGlyphMode.SteamDeck => "Steam Deck",
        HostPromptGlyphMode.Generic => "Generic",
        _ => "Auto"
    };

    public static string ToFamilyDisplayLabel(HostPromptGlyphFamily family) => family switch
    {
        HostPromptGlyphFamily.Xbox => "Xbox",
        HostPromptGlyphFamily.PlayStation => "PlayStation",
        HostPromptGlyphFamily.Nintendo => "Nintendo",
        HostPromptGlyphFamily.SteamDeck => "Steam Deck",
        HostPromptGlyphFamily.Generic => "Generic",
        _ => "KB/M"
    };

    public static HostPromptGlyphMode CycleNext(HostPromptGlyphMode current) =>
        (HostPromptGlyphMode)(((int)current + 1) % 7);
}

/// <summary>Clean-room dynamic device-matching button/key prompt provider consumed by overlays and game HUD hooks.</summary>
public interface IHostPromptGlyphProvider
{
    HostPromptGlyphMode PromptGlyphMode { get; set; }
    HostPromptGlyphFamily ActiveDeviceFamily { get; }
    void NotifyLastActuatedDevice(HostPromptGlyphFamily detectedFamily);
    HostPromptBadge ResolvePrompt(string actionOrButtonId);
    int DrawGlyphBadge(PixelOverlayCanvas canvas, int x, int y, string actionOrButtonId, double uiTextScale, RgbaColor accent);
}
