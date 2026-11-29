// @module: reEngine.Host.Ui.F1SettingsDrawerView
// @purpose: Console-agnostic 10-rail Two-Column Deep Slate overlay menu with scaled crisp text, prompt badges, scroll support, and controller focus.
// @depends-on: System, System.Collections.Generic, System.Drawing, Foundation.Core, reEngine.Host.Audio, reEngine.Host.Contracts, reEngine.Host.Input
// @exports: F1SettingsDrawerView

using System.Drawing;
using Foundation.Core;
using reEngine.Host.Audio;
using reEngine.Host.Contracts;
using reEngine.Host.Input;

namespace reEngine.Host.Ui;

/// <summary>Immediate-mode 10-rail two-column overlay menu rendered onto <see cref="PixelOverlayCanvas"/>.</summary>
public sealed class F1SettingsDrawerView
{
    private readonly AudioTabView _audioTab = new();
    private readonly ControlsTabView _controlsTab = new();
    private readonly KeybindsTabView _keybindsTab = new();
    private readonly SystemTabView _systemTab = new();
    private readonly QuickActionsTabView _quickActionsTab = new();
    private readonly AccessibilityTabView _accessibilityTab = new();
    private readonly Dictionary<HostDrawerTabId, Rectangle> _tabRects = new();
    private readonly Dictionary<HostDrawerTabId, int> _scrollOffsets = new();
    private readonly List<DrawerControl> _activeTabControls = new();
    private Rectangle _drawerRect, _cyclePrimaryRect, _closeRect, _quitRect;
    private HostMultiBindRegistry? _boundRegistry;
    private HostControlTierStore? _boundTierStore;
    private int _activeTabMaxScroll;
    private double _uiTextScale = 1.0;

    public bool IsOpen { get; set; }
    public HostDrawerTabId ActiveTab { get; set; } = HostDrawerTabId.Video;
    public HostRenderBackendKind SelectedBackend { get; set; } = HostRenderBackendKind.Software;
    public int ResolutionScale { get; set; } = 2;
    public HostInputSchemaKind SelectedSchema { get; set; } = HostInputSchemaKind.SchemaB;
    public string ExecutionTierLabel { get; set; } = "AOT Primary";
    public bool IsFullscreen { get; set; }
    public bool IsHdTexturePackEnabled { get; set; }
    public string? FallbackBanner { get; set; }
    public HostAspectRatioMode AspectRatioMode { get; set; } = HostAspectRatioMode.NativePar;
    public HostOverscanCrop OverscanCropPx { get; set; }
    public bool IsFastForwardEnabled { get; set; }
    public HostDisplayMode DisplayMode { get; set; } = HostDisplayMode.Windowed;
    public bool IsVsyncEnabled { get; set; }
    public HostHudAnchorMode HudAnchorMode { get; set; } = HostHudAnchorMode.SafeFourByThree;
    public HostVideoFilterMode VideoFilterMode { get; set; } = HostVideoFilterMode.Nearest;
    public bool IsTrueColor24BitEnabled { get; set; } = true;
    public bool IsDitheringEnabled { get; set; }
    public HostScreenshotCaptureMode ScreenshotCaptureMode { get; set; } = HostScreenshotCaptureMode.CleanNative;
    public double UiTextScale { get => _uiTextScale; set => _uiTextScale = HostOverlayTextRenderer.ClampUiTextScale(value); }
    public HostFrameRateMode FrameRateMode { get; set; } = HostFrameRateMode.Enhanced;
    public int TargetFps { get; set; } = 60;
    public HostControlMode ControlMode { get; set; } = HostControlMode.ModernWasdMouse;
    public double MouseSensitivity { get; set; } = 1.0;
    public HostMenuControllerChord MenuControllerChord { get; set; } = HostMenuControllerChord.L3PlusR3;
    public bool IsFpsOverlayVisible { get; set; }
    public bool IsCleanCaptureModeEnabled { get; set; }
    public bool ShouldEnableRuntimeLogs { get; set; }
    public double FastForwardMultiplier { get; set; } = 2.0;
    public string? FocusedControlId { get; set; }
    public bool ShouldPauseOnFocusLoss { get; set; }
    public bool AllowBackgroundControllerInput { get; set; }
    public HostPromptGlyphMode PromptGlyphMode { get; set; } = HostPromptGlyphMode.Auto;
    public bool IsFastTextEnabled { get; set; }
    public bool IsFlashReductionEnabled { get; set; }
    public HostColorblindMode ColorblindMode { get; set; } = HostColorblindMode.None;
    public bool IsSubtitlesEnabled { get; set; }
    public HostInputTuningProfile InputTuning { get; set; } = new();
    public IHostPromptGlyphProvider PromptGlyphProvider { get; set; } = new HostPromptGlyphProvider();

    public int ActiveTabScrollOffset
    {
        get => ActiveTab == HostDrawerTabId.Keybinds ? _keybindsTab.ScrollOffset : (_scrollOffsets.TryGetValue(ActiveTab, out int v) ? v : 0);
        set
        {
            if (ActiveTab == HostDrawerTabId.Keybinds) _keybindsTab.ScrollBy(value - _keybindsTab.ScrollOffset, Math.Max(1, _keybindsTab.TotalRowCount));
            else _scrollOffsets[ActiveTab] = Math.Max(0, value);
        }
    }

    public bool QuitRequested { get; set; }
    public HostAudioMixerSettings AudioSettings { get; set; } = new();
    public IReadOnlyList<HostAudioDeviceInfo> AudioOutputDevices { get; set; } = Array.Empty<HostAudioDeviceInfo>();
    public HostSoundTestService SoundTestService { get; set; } = new();
    public HostExecutionResilienceOptions ActiveResilience { get; set; } = new();
    public IHostSessionEventCallbacks? EventCallbacks { get; set; }
    public HostControlTierStore? ControlTierStore { get; set; }
    public Func<string?>? OnBrowseMediaRequested { get; set; }
    public Func<string?>? OnBrowseModuleRequested { get; set; }

    public AudioTabView AudioTab => _audioTab;
    public ControlsTabView ControlsTab => _controlsTab;
    public KeybindsTabView KeybindsTab => _keybindsTab;
    public SystemTabView SystemTab => _systemTab;
    public QuickActionsTabView QuickActionsTab => _quickActionsTab;
    public AccessibilityTabView AccessibilityTab => _accessibilityTab;

    public void Render(PixelOverlayCanvas canvas, HostDrawerDescriptor descriptor) =>
        Render(canvas, descriptor, ControlTierStore?.ActiveRegistry ?? _boundRegistry ?? new HostMultiBindRegistry(SelectedSchema));

    public void Render(PixelOverlayCanvas canvas, HostDrawerDescriptor descriptor, HostMultiBindRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(registry);
        _boundRegistry = registry;
        _controlsTab.EventCallbacks = EventCallbacks;
        _keybindsTab.EventCallbacks = EventCallbacks;
        if (!IsOpen) return;

        _activeTabControls.Clear();
        PromptGlyphProvider.PromptGlyphMode = PromptGlyphMode;
        double scale = UiTextScale;
        _drawerRect = F1DrawerTwoColumnLayout.ResolveOverlayRect(canvas, ActiveTab, scale);
        F1DrawerTwoColumnLayout.RenderChrome(
            canvas, _drawerRect, descriptor, ActiveTab, PromptGlyphProvider, scale, FocusedControlId,
            _tabRects, out _closeRect, out _quitRect, out Rectangle body);

        RenderActiveTabBody(canvas, body, descriptor, registry);
    }

    public IReadOnlyList<HostWidgetBounds> GetWidgets()
    {
        if (!IsOpen) return Array.Empty<HostWidgetBounds>();
        var list = new List<HostWidgetBounds>
        {
            new("F1Drawer", "Panel", $"F1 Drawer ({ActiveTab})", _drawerRect, true),
            new("Drawer_CloseButton", "Button", "Close", _closeRect, true),
            new("Drawer_QuitGame", "Button", "Quit Game", _quitRect, true)
        };
        foreach ((HostDrawerTabId tab, string id, string label) in F1DrawerTwoColumnLayout.OrderedRails)
        {
            if (_tabRects.TryGetValue(tab, out Rectangle r)) list.Add(new(id, "Button", label, r, true));
        }
        foreach (DrawerControl c in _activeTabControls) list.Add(new(c.ControlId, c.ControlType, c.Label, c.Bounds, true));
        switch (ActiveTab)
        {
            case HostDrawerTabId.Audio: list.AddRange(_audioTab.GetWidgets()); break;
            case HostDrawerTabId.Controls: list.AddRange(_controlsTab.GetWidgets()); break;
            case HostDrawerTabId.Keybinds: list.AddRange(_keybindsTab.GetWidgets()); break;
            case HostDrawerTabId.System: list.AddRange(_systemTab.GetWidgets()); break;
            case HostDrawerTabId.QuickActions: list.AddRange(_quickActionsTab.GetWidgets()); break;
            case HostDrawerTabId.Accessibility: list.AddRange(_accessibilityTab.GetWidgets()); break;
        }
        if (!_cyclePrimaryRect.IsEmpty && !list.Exists(w => string.Equals(w.ControlId, "Drawer_ActionButton", StringComparison.OrdinalIgnoreCase)))
        {
            list.Add(new("Drawer_ActionButton", "Button", "Cycle Active Option", _cyclePrimaryRect, true));
        }
        return list;
    }

    public bool TryHandleClick(int x, int y, string? targetId, HostInputMapper inputMapper) =>
        TryHandleClick(x, y, targetId, inputMapper, isRightClick: false);

    public bool TryHandleClick(int x, int y, string? targetId, HostInputMapper inputMapper, bool isRightClick)
    {
        ArgumentNullException.ThrowIfNull(inputMapper);
        _boundTierStore = ControlTierStore ?? inputMapper.ControlTiers;
        _boundRegistry = _boundTierStore.ActiveRegistry;
        _controlsTab.EventCallbacks = EventCallbacks;
        _keybindsTab.EventCallbacks = EventCallbacks;
        if (!IsOpen) return false;
        if (MatchClick(x, y, targetId, "Drawer_CloseButton", _closeRect)) { IsOpen = false; _keybindsTab.ClearCapture(); return true; }
        if (MatchClick(x, y, targetId, "Drawer_QuitGame", _quitRect)) { QuitRequested = true; EventCallbacks?.OnQuitGameRequested(); return true; }

        foreach ((HostDrawerTabId tab, string id, _) in F1DrawerTwoColumnLayout.OrderedRails)
        {
            if (_tabRects.TryGetValue(tab, out Rectangle rect) && MatchClick(x, y, targetId, id, rect))
            {
                ActiveTab = tab;
                if (tab != HostDrawerTabId.Keybinds) _keybindsTab.ClearCapture();
                return true;
            }
        }

        if (MatchClick(x, y, targetId, "Drawer_ActionButton", _cyclePrimaryRect)) { CyclePrimarySetting(inputMapper); return true; }
        foreach (DrawerControl c in _activeTabControls)
        {
            if (MatchClick(x, y, targetId, c.ControlId, c.Bounds)) { c.OnClick(isRightClick); return true; }
        }

        switch (ActiveTab)
        {
            case HostDrawerTabId.Audio: return _audioTab.TryHandleClick(x, y, targetId, isRightClick);
            case HostDrawerTabId.QuickActions: return _quickActionsTab.TryHandleClick(x, y, targetId, isRightClick);
            case HostDrawerTabId.Accessibility: return _accessibilityTab.TryHandleClick(x, y, targetId, isRightClick);
            case HostDrawerTabId.Controls:
                HostInputSchemaKind schema = SelectedSchema;
                bool handled = _controlsTab.TryHandleClick(x, y, targetId, inputMapper, ref schema, EventCallbacks);
                SelectedSchema = schema;
                return handled;
            case HostDrawerTabId.System: return _systemTab.TryHandleClick(x, y, targetId, isRightClick);
            case HostDrawerTabId.Keybinds: return _keybindsTab.TryHandleClick(x, y, targetId, _boundTierStore, SelectedSchema, isRightClick);
            default: return false;
        }
    }

    public bool TryActivateControl(string controlId, HostInputMapper inputMapper, bool isSecondary = false) =>
        !string.IsNullOrWhiteSpace(controlId) && TryHandleClick(0, 0, controlId, inputMapper, isSecondary);

    public bool TryHandleMouseWheel(float wheelDelta) =>
        IsOpen && MathF.Abs(wheelDelta) >= 0.01f && ScrollActiveTab(wheelDelta > 0f ? -1 : 1);

    public bool ScrollActiveTab(int deltaSteps)
    {
        if (!IsOpen || deltaSteps == 0) return false;
        if (ActiveTab == HostDrawerTabId.Keybinds)
            return _keybindsTab.ScrollBy(deltaSteps, Math.Max(1, _keybindsTab.TotalRowCount));

        int cur = _scrollOffsets.TryGetValue(ActiveTab, out int v) ? v : 0;
        int next = Math.Clamp(cur + deltaSteps, 0, _activeTabMaxScroll);
        if (next == cur) return false;
        _scrollOffsets[ActiveTab] = next;
        return true;
    }

    internal bool CanScrollActiveTab(int direction) =>
        ActiveTab == HostDrawerTabId.Keybinds
            ? (direction < 0 ? _keybindsTab.ScrollOffset > 0 : _keybindsTab.ScrollOffset < _keybindsTab.MaxScrollOffset)
            : (direction < 0 ? ActiveTabScrollOffset > 0 : ActiveTabScrollOffset < _activeTabMaxScroll);

    internal static IReadOnlyList<HostDrawerTabId> OrderedTabs { get; } =
    [
        HostDrawerTabId.QuickActions,
        HostDrawerTabId.Video,
        HostDrawerTabId.Audio,
        HostDrawerTabId.Controls,
        HostDrawerTabId.Keybinds,
        HostDrawerTabId.Accessibility,
        HostDrawerTabId.PacksAndMods,
        HostDrawerTabId.ManualNotebook,
        HostDrawerTabId.System,
        HostDrawerTabId.DiscMedia
    ];

    public bool TryCaptureInputCode(int inputCode, HostInputMapper inputMapper)
    {
        ArgumentNullException.ThrowIfNull(inputMapper);
        _boundTierStore = ControlTierStore ?? inputMapper.ControlTiers;
        _boundRegistry = _boundTierStore.ActiveRegistry;
        return IsOpen && ActiveTab == HostDrawerTabId.Keybinds && _keybindsTab.TryCaptureInputCode(inputCode, _boundTierStore);
    }

    public static string GetTabControlId(HostDrawerTabId tab) => tab switch
    {
        HostDrawerTabId.Video => "Tab_Video",
        HostDrawerTabId.Audio => "Tab_Audio",
        HostDrawerTabId.Controls => "Tab_Controls",
        HostDrawerTabId.Keybinds => "Tab_Keybinds",
        HostDrawerTabId.System => "Tab_System",
        HostDrawerTabId.QuickActions => "Tab_QuickActions",
        HostDrawerTabId.Accessibility => "Tab_Accessibility",
        HostDrawerTabId.PacksAndMods => "Tab_PacksMods",
        HostDrawerTabId.ManualNotebook => "Tab_ManualNotebook",
        _ => "Tab_DiscMedia"
    };

    private void RenderActiveTabBody(PixelOverlayCanvas canvas, Rectangle body, HostDrawerDescriptor descriptor, HostMultiBindRegistry registry)
    {
        int offset = _scrollOffsets.TryGetValue(ActiveTab, out int s) ? s : 0;
        switch (ActiveTab)
        {
            case HostDrawerTabId.Video:
                F1DrawerTabRenderers.RenderVideoTab(canvas, body, this, descriptor, _activeTabControls, ref offset, out _activeTabMaxScroll, out _cyclePrimaryRect);
                break;
            case HostDrawerTabId.Audio:
                _cyclePrimaryRect = Rectangle.Empty;
                _audioTab.Render(canvas, body, this, descriptor, ref offset, out _activeTabMaxScroll);
                break;
            case HostDrawerTabId.Controls:
                _controlsTab.Render(canvas, body, this, descriptor, ControlTierStore ?? _boundTierStore, ref offset, out _activeTabMaxScroll);
                _cyclePrimaryRect = _controlsTab.CycleSchemaButtonRect;
                break;
            case HostDrawerTabId.Keybinds:
                _cyclePrimaryRect = Rectangle.Empty;
                _keybindsTab.Render(canvas, body, SelectedSchema, ControlTierStore ?? _boundTierStore, registry, UiTextScale, FocusedControlId);
                _activeTabMaxScroll = _keybindsTab.MaxScrollOffset;
                return;
            case HostDrawerTabId.QuickActions:
                _cyclePrimaryRect = Rectangle.Empty;
                _quickActionsTab.Render(canvas, body, this, descriptor, ref offset, out _activeTabMaxScroll);
                break;
            case HostDrawerTabId.Accessibility:
                _cyclePrimaryRect = Rectangle.Empty;
                _accessibilityTab.Render(canvas, body, this, descriptor, ref offset, out _activeTabMaxScroll);
                break;
            case HostDrawerTabId.PacksAndMods:
                _cyclePrimaryRect = Rectangle.Empty;
                PacksAndManualTabViews.RenderPacksTab(canvas, body, this, descriptor, _activeTabControls, ref offset, out _activeTabMaxScroll);
                break;
            case HostDrawerTabId.ManualNotebook:
                _cyclePrimaryRect = Rectangle.Empty;
                PacksAndManualTabViews.RenderManualTab(canvas, body, this, descriptor, _activeTabControls, ref offset, out _activeTabMaxScroll);
                break;
            case HostDrawerTabId.System:
                _systemTab.Render(canvas, body, this, descriptor, ref offset, out _activeTabMaxScroll, out _cyclePrimaryRect);
                break;
            default:
                _cyclePrimaryRect = Rectangle.Empty;
                F1DrawerTabRenderers.RenderDiscMediaTab(canvas, body, this, descriptor, _activeTabControls, ref offset, out _activeTabMaxScroll);
                break;
        }
        _scrollOffsets[ActiveTab] = offset;
    }

    private void CyclePrimarySetting(HostInputMapper inputMapper)
    {
        switch (ActiveTab)
        {
            case HostDrawerTabId.Video:
                ResolutionScale = ResolutionScale switch { 1 => 2, 2 => 4, 4 => 8, _ => 1 };
                EventCallbacks?.OnResolutionScaleChanged(ResolutionScale);
                break;
            case HostDrawerTabId.Controls:
                SelectedSchema = HostInputSchemas.CycleNext(SelectedSchema);
                inputMapper.ActiveSchema = SelectedSchema;
                break;
            case HostDrawerTabId.System:
                bool nextJit = !ActiveResilience.IsJitEnabled && ExecutionTierLabel.Contains("AOT", StringComparison.OrdinalIgnoreCase);
                string nextMode = nextJit ? "jitBringup" : "staticAotOnly";
                ActiveResilience = ActiveResilience with { IsJitEnabled = nextJit, ExecutionTierMode = nextMode };
                ExecutionTierLabel = nextJit ? "JIT Bring-Up" : "AOT Primary";
                EventCallbacks?.OnExecutionTierChanged(nextMode, nextJit);
                break;
        }
    }

    private static bool MatchClick(int x, int y, string? targetId, string controlId, Rectangle bounds) =>
        !string.IsNullOrEmpty(targetId) ? string.Equals(targetId, controlId, StringComparison.OrdinalIgnoreCase) : !bounds.IsEmpty && bounds.Contains(x, y);
}
