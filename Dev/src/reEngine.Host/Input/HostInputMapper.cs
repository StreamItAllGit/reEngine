// @module: reEngine.Host.Input.HostInputMapper
// @purpose: Translates keyboard scancodes, mouse/wheel, 3-tier multi-bind actions, 4-port gamepads, and hotkeys into HostInputFrame.
// @depends-on: System, System.Collections.Generic, reEngine.Host.Contracts
// @exports: HostHotkeyFlags, HostInputMapper

using reEngine.Host.Contracts;

namespace reEngine.Host.Input;

/// <summary>
/// Edge-triggered host hotkey bitmask reported on <see cref="HostInputFrame.HotkeyFlags"/>.
/// </summary>
[Flags]
public enum HostHotkeyFlags : uint
{
    /// <summary>No hotkeys asserted on this frame.</summary>
    None = 0,

    /// <summary>Toggles the <c>F1</c> settings drawer.</summary>
    ToggleDrawer = 1u << 0,

    /// <summary>Toggles the <c>F3</c> telemetry HUD overlay.</summary>
    ToggleHud = 1u << 1,

    /// <summary>Triggers a diagnostic frame dump (<c>F12</c>).</summary>
    DumpFrame = 1u << 2,

    /// <summary>Context-aware <c>Escape</c> key press.</summary>
    Escape = 1u << 3,

    /// <summary>Requests a VBlank-safe quick save (<c>F5</c>).</summary>
    QuickSave = 1u << 4,

    /// <summary>Requests a VBlank-safe quick load (<c>F9</c>).</summary>
    QuickLoad = 1u << 5,

    /// <summary>Toggles fullscreen presentation (<c>F11</c> or <c>Alt+Enter</c>).</summary>
    ToggleFullscreen = 1u << 6,

    /// <summary>Signals fast-forward toggle/hold edge (<c>F6</c> or <c>Grave</c>).</summary>
    FastForward = 1u << 7,

    /// <summary>Requests skipping the active cutscene (<c>F7</c>).</summary>
    CutsceneSkip = 1u << 8,

    /// <summary>Triggers clean/filtered <c>F12</c> PNG screenshot capture.</summary>
    TakeScreenshot = 1u << 9
}

/// <summary>
/// Maps raw keyboard scancodes, synthetic keys, mouse/wheel, 3-tier multi-binds, and 4-port gamepad/touch providers
/// into immutable non-ref <see cref="HostInputFrame"/> snapshots with repeat suppression and Menu isolation.
/// </summary>
public sealed class HostInputMapper
{
    private readonly HashSet<int> _heldScancodes = new();
    private readonly HashSet<int> _altSuppressedScancodes = new();
    private readonly HashSet<int> _latchedCodes = new();
    private readonly Dictionary<int, int> _syntheticTapFramesRemaining = new();
    private readonly List<int> _expiredSyntheticScratch = new();
    private readonly List<IHostInputProvider> _providers = new();
    private readonly HostControlTierStore _controlTiers = new(HostInputSchemaKind.SchemaB);
    private readonly HostInputTuningProcessor _tuningProcessor = new();
    private HostInputSchemaKind _activeSchema = HostInputSchemaKind.SchemaB;
    private long _frameSequence;
    private uint _pendingHotkeys;
    private uint _pendingSyntheticGamepadMask;
    private float _pendingMouseDx, _pendingMouseDy, _pendingWheelDelta;
    private float _pointerContentX = -1f, _pointerContentY = -1f;
    private bool _isPointerInsideContent;
    private bool _isWindowFocused = true;
    private HostPromptGlyphFamily _lastActuatedDevice = HostPromptGlyphFamily.Kbm;
    private int _mouseButtons;

    /// <summary>Gets or sets the active input schema preset for the active control tier.</summary>
    public HostInputSchemaKind ActiveSchema
    {
        get => _activeSchema;
        set { if (_activeSchema != value) { _activeSchema = value; _controlTiers.ActiveSchema = value; _controlTiers.ActiveRegistry.ResetToSchemaDefaults(value); } }
    }

    /// <summary>Gets or sets whether a host or game menu is currently open, isolating Menu D-Pad/Left Stick navigation.</summary>
    public bool IsMenuOpen { get; set; }

    /// <summary>Gets or sets whether latched fast-forward mode is toggled on.</summary>
    public bool IsFastForwardToggled { get; set; }

    /// <summary>Gets the Standard 33 three-tier control binding store.</summary>
    public HostControlTierStore ControlTiers => _controlTiers;

    /// <summary>Gets the rebindable host recomp action bindings (<c>hostActionBindings</c>).</summary>
    public HostActionBindingSet HostActions => _controlTiers.HostActions;

    /// <summary>Gets or sets the active PC control mode (<c>controlMode</c>).</summary>
    public HostControlMode ControlMode { get => _controlTiers.ControlMode; set => _controlTiers.ControlMode = value; }

    /// <summary>Gets or sets mouse sensitivity multiplier (<c>mouseSensitivity</c>).</summary>
    public double MouseSensitivity { get => _controlTiers.MouseSensitivity; set => _controlTiers.MouseSensitivity = Math.Clamp(double.IsFinite(value) ? value : 1.0, 0.25, 3.0); }

    /// <summary>Gets or sets the gamepad overlay toggle chord (<c>menuControllerChord</c>).</summary>
    public HostMenuControllerChord MenuControllerChord { get => _controlTiers.MenuControllerChord; set => _controlTiers.MenuControllerChord = value; }

    /// <summary>Gets whether the host window currently holds OS input focus.</summary>
    public bool IsWindowFocused => _isWindowFocused;

    /// <summary>Gets or sets whether gameplay pauses when the host window loses focus.</summary>
    public bool ShouldPauseOnFocusLoss { get; set; }

    /// <summary>Gets or sets whether controller polling continues while the host window is unfocused.</summary>
    public bool AllowBackgroundControllerInput { get => _controlTiers.AllowBackgroundControllerInput; set => _controlTiers.AllowBackgroundControllerInput = value; }

    /// <summary>Gets or sets extended R07 input tuning settings (deadzones, curves, stick swap, hold/toggle, turbo, gyro).</summary>
    public HostInputTuningProfile InputTuning { get => _controlTiers.InputTuning; set => _controlTiers.InputTuning = value; }

    /// <summary>Gets the most recently actuated physical input device family for dynamic prompt selection.</summary>
    public HostPromptGlyphFamily LastActuatedDevice => _lastActuatedDevice;

    /// <summary>Updates window focus state and clears held KBM/pointer state on focus loss to prevent stuck keys.</summary>
    public void SetWindowFocused(bool isFocused)
    {
        if (_isWindowFocused == isFocused) return;
        _isWindowFocused = isFocused;
        if (!isFocused)
        {
            _heldScancodes.Clear();
            _altSuppressedScancodes.Clear();
            _syntheticTapFramesRemaining.Clear();
            _latchedCodes.Clear();
            _pendingMouseDx = 0f;
            _pendingMouseDy = 0f;
            _pendingWheelDelta = 0f;
            _mouseButtons = 0;
            _tuningProcessor.ClearLatches();
        }
    }

    /// <summary>Feeds a raw 3-axis IMU gyro velocity sample into the tuning processor.</summary>
    public void SetGyroSample(HostGyroSample sample) => _tuningProcessor.SetGyroSample(sample);

    /// <summary>Calibrates gyro zero-offset to the latest IMU reading.</summary>
    public void ResetGyroCalibration() => _tuningProcessor.ResetGyroCalibration();

    /// <summary>Returns whether <c>Esc</c> is explicitly bound inside the active <c>perGameModern</c> tier.</summary>
    public bool IsEscapeBoundInPerGameModern() =>
        _controlTiers.ActiveTier == HostControlTierMode.PerGameModern &&
        _controlTiers.PerGameModern.IsCodeBound(HostScancodes.Escape);

    /// <summary>Gets or sets the active Standard 33 control tier (<c>globalController</c>, <c>perGameController</c>, or <c>perGameModern</c>).</summary>
    public HostControlTierMode ActiveControlTier { get => _controlTiers.ActiveTier; set => _controlTiers.ActiveTier = value; }

    /// <summary>Gets the active tier's multi-bind registry.</summary>
    public HostMultiBindRegistry Bindings => _controlTiers.ActiveRegistry;

    /// <summary>Gets the active semantic action identifiers for the current frame.</summary>
    public IReadOnlySet<string> ActiveActions => Bindings.ActiveActions;

    /// <summary>Gets the newly pressed semantic action identifiers for the current frame.</summary>
    public IReadOnlySet<string> JustPressedActions => Bindings.JustPressedActions;

    /// <summary>Sets <see cref="IsMenuOpen"/> explicitly for Standard 33 Menu/Free-Roam context separation.</summary>
    public void SetMenuOpen(bool isMenuOpen) => IsMenuOpen = isMenuOpen;

    /// <summary>Updates normalized content-space pointer coordinates (<c>[0, 1]</c>) mapped from window coordinates.</summary>
    public void SetPointerContentPosition(float normalizedX, float normalizedY, bool isInsideContent)
    {
        _isPointerInsideContent = isInsideContent;
        _pointerContentX = isInsideContent ? (float.IsFinite(normalizedX) ? Math.Clamp(normalizedX, 0f, 1f) : 0f) : (float.IsFinite(normalizedX) ? normalizedX : -1f);
        _pointerContentY = isInsideContent ? (float.IsFinite(normalizedY) ? Math.Clamp(normalizedY, 0f, 1f) : 0f) : (float.IsFinite(normalizedY) ? normalizedY : -1f);
    }

    /// <summary>Returns whether <paramref name="actionId"/> was active on the most recently built frame.</summary>
    public bool IsActionActive(string actionId) => Bindings.IsActionActive(actionId);

    /// <summary>Returns whether <paramref name="actionId"/> transitioned to active on the most recently built frame.</summary>
    public bool IsActionJustPressed(string actionId) => Bindings.IsActionJustPressed(actionId);

    /// <summary>Updates raw keyboard scancode state with repeat filtering enabled.</summary>
    public void SetScancodeState(int scancode, bool isPressed) => SetScancodeState(scancode, isPressed, isRepeat: false);

    /// <summary>Updates raw keyboard scancode state with repeat suppression and edge-triggered hotkey detection.</summary>
    public void SetScancodeState(int scancode, bool isPressed, bool isRepeat)
    {
        if (isRepeat) return;
        if (!isPressed)
        {
            _heldScancodes.Remove(scancode);
            _altSuppressedScancodes.Remove(scancode);
            _syntheticTapFramesRemaining.Remove(scancode);
            return;
        }
        if (!_isWindowFocused) return;
        _lastActuatedDevice = HostPromptGlyphFamily.Kbm;
        if (!_heldScancodes.Add(scancode)) return;

        bool altHeld = _heldScancodes.Contains(HostScancodes.LAlt) || _heldScancodes.Contains(HostScancodes.RAlt);
        if (altHeld && scancode == HostScancodes.Return)
        {
            _pendingHotkeys |= (uint)HostHotkeyFlags.ToggleFullscreen;
            _altSuppressedScancodes.Add(scancode);
            return;
        }

        if (HostMultiBindRegistry.IsKeyboardCode(scancode)) _latchedCodes.Add(scancode);
        if (scancode == HostScancodes.Escape) _pendingHotkeys |= (uint)HostHotkeyFlags.Escape;
    }

    /// <summary>Injects a synthetic single-key tap by key name (e.g., <c>"F1"</c>, <c>"Enter"</c>).</summary>
    public void InjectSyntheticKey(string? keyName) => InjectSyntheticKey(keyName, modifiers: null);

    /// <summary>Injects a synthetic key tap with optional modifiers (e.g., <c>["Alt"]</c> + <c>"Enter"</c>).</summary>
    public void InjectSyntheticKey(string? keyName, IReadOnlyList<string>? modifiers)
    {
        if (string.IsNullOrWhiteSpace(keyName)) return;
        string trimmed = keyName.Trim();
        List<int>? tempMods = null;
        if (modifiers is null && trimmed.Contains('+', StringComparison.Ordinal))
        {
            string[] parts = trimmed.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length >= 2) { trimmed = parts[^1]; tempMods = ApplyTemporaryModifiers(parts[..^1]); }
        }
        else if (modifiers is { Count: > 0 }) tempMods = ApplyTemporaryModifiers(modifiers);

        bool hasAlt = _heldScancodes.Contains(HostScancodes.LAlt) || _heldScancodes.Contains(HostScancodes.RAlt);
        if (TryMapKeyNameToScancode(trimmed, out int scancode))
        {
            if (HostMultiBindRegistry.IsGamepadCode(scancode))
            {
                _latchedCodes.Add(scancode);
                _pendingSyntheticGamepadMask |= Sdl3GamepadProvider.ToGamepadMaskBit(scancode);
            }
            else
            {
                if (_syntheticTapFramesRemaining.Remove(scancode))
                {
                    _heldScancodes.Remove(scancode);
                    _altSuppressedScancodes.Remove(scancode);
                }
                SetScancodeState(scancode, true, isRepeat: false);
                if (IsInstantHotkeyScancode(scancode) || HostActions.IsCodeBound(scancode) || (hasAlt && scancode == HostScancodes.Return))
                {
                    _heldScancodes.Remove(scancode);
                    _altSuppressedScancodes.Remove(scancode);
                }
                else
                {
                    _syntheticTapFramesRemaining[scancode] = 2;
                }
            }
        }
        if (tempMods is not null) foreach (int m in tempMods) _heldScancodes.Remove(m);
    }

    /// <summary>Accumulates floating-point relative mouse motion and updates mouse button latch state.</summary>
    public void AccumulateMouse(float dx, float dy, int buttons)
    {
        if (!_isWindowFocused) { _mouseButtons = 0; return; }
        if (MathF.Abs(dx) > 0.5f || MathF.Abs(dy) > 0.5f || buttons != 0) _lastActuatedDevice = HostPromptGlyphFamily.Kbm;
        _pendingMouseDx += dx; _pendingMouseDy += dy;
        int newlyPressed = buttons & ~_mouseButtons;
        for (int b = 1; b <= 5; b++) if ((newlyPressed & (1 << (b - 1))) != 0 && HostMultiBindRegistry.MouseButtonIndexToBindingCode(b) is int code and > 0) _latchedCodes.Add(code);
        _mouseButtons = buttons;
    }

    /// <summary>Accumulates vertical scroll wheel deltas for the current frame.</summary>
    public void AccumulateMouseWheel(float deltaY)
    {
        if (!_isWindowFocused) return;
        if (MathF.Abs(deltaY) > 0.01f) _lastActuatedDevice = HostPromptGlyphFamily.Kbm;
        _pendingWheelDelta += deltaY;
        if (deltaY > 0f) _latchedCodes.Add(HostBindingCodes.WheelUp);
        else if (deltaY < 0f) _latchedCodes.Add(HostBindingCodes.WheelDown);
    }

    /// <summary>Sets a single mouse button state (<c>1..5</c>).</summary>
    public void SetMouseButton(int buttonIndex, bool isPressed)
    {
        if (buttonIndex is < 1 or > 5) return;
        int mask = 1 << (buttonIndex - 1);
        if (!isPressed) { _mouseButtons &= ~mask; return; }
        if (!_isWindowFocused) return;
        _lastActuatedDevice = HostPromptGlyphFamily.Kbm;
        bool wasDown = (_mouseButtons & mask) != 0;
        _mouseButtons |= mask;
        if (!wasDown && HostMultiBindRegistry.MouseButtonIndexToBindingCode(buttonIndex) is int code and > 0) _latchedCodes.Add(code);
    }

    /// <summary>Registers an external gamepad or touch input provider.</summary>
    public void RegisterProvider(IHostInputProvider provider) { ArgumentNullException.ThrowIfNull(provider); if (!_providers.Contains(provider)) _providers.Add(provider); }

    /// <summary>Unregisters an external input provider.</summary>
    public bool UnregisterProvider(IHostInputProvider provider) => _providers.Remove(provider);

    internal bool TryConsumeFirstLatchedCode(out int code)
    {
        foreach (int candidate in _latchedCodes) { _latchedCodes.Remove(candidate); code = candidate; return true; }
        code = 0; return false;
    }

    /// <summary>Requests haptic rumble across registered input providers (Port 0 default).</summary>
    public bool RequestRumble(HostRumbleRequest request) { bool sent = false; foreach (IHostInputProvider p in _providers) if (p.TryRumble(request)) sent = true; return sent; }

    /// <summary>Requests haptic rumble for a specific zero-based controller port (<c>0..3</c>).</summary>
    public bool RequestRumble(int portIndex, HostRumbleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        bool sent = false;
        foreach (IHostInputProvider p in _providers)
        {
            if (p is Sdl3GamepadProvider sdl && sdl.TryRumble(portIndex, request)) sent = true;
            else if (portIndex == 0 && p.TryRumble(request)) sent = true;
        }
        return sent;
    }

    /// <summary>Evaluates all inputs, 4-port SDL3 gamepads, Menu isolation, and hotkeys into an immutable <see cref="HostInputFrame"/>.</summary>
    public HostInputFrame BuildFrame(
        HostGamepadButtons externalButtons = HostGamepadButtons.None,
        float extLeftX = 0f, float extLeftY = 0f, float extRightX = 0f, float extRightY = 0f, float extTrigLeft = 0f, float extTrigRight = 0f)
    {
        bool allowPadInput = _isWindowFocused || AllowBackgroundControllerInput;
        HostGamepadButtons digital = allowPadInput ? externalButtons : HostGamepadButtons.None, nonGamepadButtons = HostGamepadButtons.None;
        float lx = allowPadInput ? extLeftX : 0f, ly = allowPadInput ? extLeftY : 0f, rx = allowPadInput ? extRightX : 0f, ry = allowPadInput ? extRightY : 0f;
        float tl = allowPadInput ? extTrigLeft : 0f, tr = allowPadInput ? extTrigRight : 0f;
        uint gpMask = 0u; bool gpConnected = false; int touchCount = 0;
        HostGamepadPortSnapshot[] padPorts = allowPadInput
            ? HostInputEvaluationHelper.PollProviders(_providers, ref nonGamepadButtons, ref lx, ref ly, ref rx, ref ry, ref tl, ref tr, ref gpMask, ref gpConnected, ref touchCount)
            : HostInputEvaluationHelper.CreateEmptyPorts();
        if (allowPadInput) gpMask |= _pendingSyntheticGamepadMask;
        _pendingSyntheticGamepadMask = 0u;

        if (gpMask != 0u || MathF.Abs(lx) >= 0.35f || MathF.Abs(ly) >= 0.35f || MathF.Abs(rx) >= 0.35f || MathF.Abs(ry) >= 0.35f || tl >= 0.4f || tr >= 0.4f)
            _lastActuatedDevice = HostInputEvaluationHelper.ResolveGamepadFamily(_providers);

        float wheel = _isWindowFocused ? _pendingWheelDelta : 0f;
        IReadOnlySet<int> heldForEval = !_isWindowFocused ? HostInputEvaluationHelper.EmptySet : (_altSuppressedScancodes.Count == 0 ? _heldScancodes : BuildUnsuppressedHeld());
        Bindings.EvaluateFrame(heldForEval, _latchedCodes, _isWindowFocused ? _mouseButtons : 0, wheel, gpMask, isolateMenuDpad: IsMenuOpen);
        HostInputEvaluationHelper.ApplyEvaluatedActions(Bindings, ref digital, ref lx, ref ly, ref rx, ref ry, ref tl, ref tr, gpMask);
        if (allowPadInput) digital |= nonGamepadButtons;
        if (IsMenuOpen) HostInputEvaluationHelper.ApplyMenuNavigationIsolation(ref digital, gpMask, padPorts, lx, ly, heldForEval, _latchedCodes);

        HostHotkeyFlags actionHotkeys = HostActions.EvaluateHotkeys(heldForEval, _latchedCodes, _isWindowFocused ? _mouseButtons : 0, wheel, gpMask, MenuControllerChord, out bool actionFfHeld);
        bool unboundTabHeld = _isWindowFocused && heldForEval.Contains(HostScancodes.Tab) && !Bindings.IsCodeBound(HostScancodes.Tab) && !HostActions.IsCodeBound(HostScancodes.Tab);
        uint hotkeys = _pendingHotkeys | (uint)actionHotkeys;
        if (Bindings.IsActionJustPressed("cutsceneSkip")) hotkeys |= (uint)HostHotkeyFlags.CutsceneSkip;
        bool fastForwardHeld = IsFastForwardToggled || actionFfHeld || unboundTabHeld || Bindings.IsActionActive("fastForward");
        bool cutsceneSkipPressed = (hotkeys & (uint)HostHotkeyFlags.CutsceneSkip) != 0;

        float sens = (float)MouseSensitivity;
        float mdx = _isWindowFocused ? _pendingMouseDx * sens : 0f;
        float mdy = _isWindowFocused ? _pendingMouseDy * sens : 0f;
        _pendingHotkeys = 0; _pendingMouseDx = 0f; _pendingMouseDy = 0f; _pendingWheelDelta = 0f;
        _latchedCodes.Clear();
        AdvanceSyntheticTapAutoRelease();

        bool pausedByFocusLoss = !_isWindowFocused && ShouldPauseOnFocusLoss;
        _tuningProcessor.ApplyFrameTuning(_controlTiers.InputTuning, _isWindowFocused && !IsMenuOpen, ref digital, ref lx, ref ly, ref rx, ref ry, tl, ref mdx, ref mdy, out float gyroDx, out float gyroDy);

        return new HostInputFrame(
            ++_frameSequence, digital, Math.Clamp(lx, -1f, 1f), Math.Clamp(ly, -1f, 1f), Math.Clamp(rx, -1f, 1f), Math.Clamp(ry, -1f, 1f),
            Math.Clamp(tl, 0f, 1f), Math.Clamp(tr, 0f, 1f), mdx, mdy, _isWindowFocused ? _mouseButtons : 0, hotkeys, HostInputSchemas.ToShortCode(_activeSchema),
            wheel, gpMask, gpConnected, touchCount, padPorts, _pointerContentX, _pointerContentY, _isPointerInsideContent, fastForwardHeld, cutsceneSkipPressed,
            gyroDx, gyroDy, pausedByFocusLoss, _lastActuatedDevice);
    }

    /// <summary>Maps a textual key name (e.g., <c>"F5"</c>, <c>"Grave"</c>, <c>"Enter"</c>) to an SDL3 scancode.</summary>
    public static bool TryMapKeyNameToScancode(string? keyName, out int scancode) => HostInputSchemas.TryMapKeyNameToScancode(keyName, out scancode);

    private List<int>? ApplyTemporaryModifiers(IEnumerable<string> modifiers)
    {
        List<int>? added = null;
        foreach (string mod in modifiers) if (TryMapKeyNameToScancode(mod, out int c) && _heldScancodes.Add(c)) { added ??= new(2); added.Add(c); }
        return added;
    }

    private HashSet<int> BuildUnsuppressedHeld() { var copy = new HashSet<int>(_heldScancodes); foreach (int s in _altSuppressedScancodes) copy.Remove(s); return copy; }

    private static bool IsInstantHotkeyScancode(int scancode) => scancode is
        HostScancodes.F1 or HostScancodes.F3 or HostScancodes.F5 or HostScancodes.F6 or
        HostScancodes.F7 or HostScancodes.F9 or HostScancodes.F11 or HostScancodes.F12 or
        HostScancodes.Escape or HostScancodes.Grave;

    private void AdvanceSyntheticTapAutoRelease()
    {
        if (_syntheticTapFramesRemaining.Count == 0) return;
        _expiredSyntheticScratch.Clear();
        foreach (KeyValuePair<int, int> pair in _syntheticTapFramesRemaining)
        {
            int next = pair.Value - 1;
            if (next <= 0) _expiredSyntheticScratch.Add(pair.Key);
            else _syntheticTapFramesRemaining[pair.Key] = next;
        }
        foreach (int expired in _expiredSyntheticScratch)
        {
            _syntheticTapFramesRemaining.Remove(expired);
            _heldScancodes.Remove(expired);
            _altSuppressedScancodes.Remove(expired);
        }
    }
}
