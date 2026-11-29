// @module: reEngine.Host.Core.HostSessionInputBridge
// @purpose: Extracted focus-isolation, R07 input tuning sync, prompt glyph family tracking, and focus-pause gating for HostSessionRunner.
// @depends-on: System, reEngine.Host.Contracts, reEngine.Host.Input, reEngine.Host.Ui
// @exports: HostSessionInputBridge

using reEngine.Host.Contracts;
using reEngine.Host.Input;
using reEngine.Host.Ui;

namespace reEngine.Host.Core;

internal static class HostSessionInputBridge
{
    public static void ConfigureInitial(
        HostSessionOptions options,
        HostInputMapper mapper,
        F1SettingsDrawerView drawer,
        IHostPromptGlyphProvider promptProvider)
    {
        mapper.ShouldPauseOnFocusLoss = options.ShouldPauseOnFocusLoss;
        if (options.AllowBackgroundControllerInput) mapper.AllowBackgroundControllerInput = true;
        if (options.InvertLookY is bool invertLookY) mapper.ControlTiers.IsLookYInverted = invertLookY;
        if (options.InputTuning is not null) mapper.InputTuning = options.InputTuning.Normalize();

        drawer.ShouldPauseOnFocusLoss = mapper.ShouldPauseOnFocusLoss;
        drawer.AllowBackgroundControllerInput = mapper.AllowBackgroundControllerInput;
        drawer.InputTuning = mapper.InputTuning;
        drawer.IsFastTextEnabled = options.IsFastTextEnabled;
        drawer.IsFlashReductionEnabled = options.IsFlashReductionEnabled;
        drawer.ColorblindMode = options.ColorblindMode;
        drawer.IsSubtitlesEnabled = options.IsSubtitlesEnabled;
        drawer.PromptGlyphProvider = promptProvider;
        drawer.PromptGlyphMode = options.PromptGlyphMode != HostPromptGlyphMode.Auto
            ? options.PromptGlyphMode
            : mapper.ControlTiers.PromptGlyphMode;
        promptProvider.PromptGlyphMode = drawer.PromptGlyphMode;
    }

    public static void SyncLiveFocusAndTuning(
        HostInputMapper mapper,
        F1SettingsDrawerView drawer,
        IHostPromptGlyphProvider promptProvider,
        Sdl3HostWindow? activeWindow)
    {
        bool windowFocused = activeWindow?.IsWindowFocused ?? true;
        mapper.SetWindowFocused(windowFocused);
        mapper.ShouldPauseOnFocusLoss = drawer.ShouldPauseOnFocusLoss;
        mapper.AllowBackgroundControllerInput = drawer.AllowBackgroundControllerInput;
        mapper.ControlTiers.PromptGlyphMode = drawer.PromptGlyphMode;
        mapper.InputTuning = drawer.InputTuning;

        promptProvider.PromptGlyphMode = drawer.PromptGlyphMode;
        promptProvider.NotifyLastActuatedDevice(mapper.LastActuatedDevice);
    }
}
