// @module: reEngine.Tests.HostV070FocusAndInputTuningTests
// @purpose: Isolated v0.7.0 tests for focus isolation, R07 input tuning curves/deadzones/swap/hold-toggle/turbo/gyro, and split settings persistence.
// @depends-on: System, System.Collections.Generic, System.IO, Foundation.Core, reEngine.Core, reEngine.Host, Xunit
// @exports: HostV070FocusAndInputTuningTests

using reEngine.Core.Updates;
using reEngine.Host.Contracts;
using reEngine.Host.Input;
using reEngine.Host.Settings;
using Xunit;

namespace reEngine.Tests;

public sealed class HostV070FocusAndInputTuningTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "reengine_v070_focus_" + Guid.NewGuid().ToString("N"));

    public HostV070FocusAndInputTuningTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { System.Diagnostics.Trace.WriteLine(ex.Message); }
    }

    [Fact]
    public void HostInputMapper_FocusIsolation_ClearsKbmAndControlsBackgroundGamepad()
    {
        var mapper = new HostInputMapper
        {
            ShouldPauseOnFocusLoss = true,
            AllowBackgroundControllerInput = false
        };

        mapper.SetScancodeState(HostScancodes.W, true);
        mapper.AccumulateMouse(12f, -4f, 1);
        HostInputFrame focused = mapper.BuildFrame(HostGamepadButtons.South);
        Assert.False(focused.IsGameplayPausedByFocusLoss);
        Assert.Equal(HostPromptGlyphFamily.Kbm, focused.ActivePromptDevice);
        Assert.True(mapper.ActiveActions.Count > 0 || focused.MouseButtons == 1);

        // Losing focus clears held KBM & pauses gameplay + blocks gamepad when bg input is false.
        mapper.SetWindowFocused(false);
        HostInputFrame unfocusedBlocked = mapper.BuildFrame(HostGamepadButtons.South);
        Assert.True(unfocusedBlocked.IsGameplayPausedByFocusLoss);
        Assert.Equal(0, unfocusedBlocked.MouseButtons);
        Assert.Equal(0f, unfocusedBlocked.MouseDeltaX);
        Assert.Equal(HostGamepadButtons.None, unfocusedBlocked.DigitalButtons);

        // Enabling AllowBackgroundControllerInput allows controller polling while keeping KBM isolated.
        mapper.AllowBackgroundControllerInput = true;
        mapper.SetScancodeState(HostScancodes.Space, true);
        HostInputFrame unfocusedPadAllowed = mapper.BuildFrame(HostGamepadButtons.East);
        Assert.Equal(HostGamepadButtons.East, unfocusedPadAllowed.DigitalButtons);
        Assert.True(unfocusedPadAllowed.IsGameplayPausedByFocusLoss);
        Assert.DoesNotContain("confirm", mapper.ActiveActions);

        // Refocusing does not resurrect stuck prior KBM keys.
        mapper.SetWindowFocused(true);
        HostInputFrame refocused = mapper.BuildFrame();
        Assert.False(refocused.IsGameplayPausedByFocusLoss);
        Assert.Equal(0, refocused.MouseButtons);
    }

    [Fact]
    public void HostInputTuningProcessor_ShapesSticksAndAppliesHoldToggleTurboAndGyro()
    {
        var proc = new HostInputTuningProcessor();
        var profile = new HostInputTuningProfile
        {
            StickDeadzoneInnerPercent = 20.0,
            StickDeadzoneOuterPercent = 90.0,
            StickResponseCurve = HostStickCurveKind.Exponential,
            IsStickSwapped = true,
            MouseSensitivityY = 0.5,
            HoldToggleActions = ["sprint"],
            TurboActions = ["south"],
            TurboRateHz = 15,
            GyroAimMode = HostGyroAimMode.WhileAiming,
            GyroSensitivity = 2.0
        };

        // Inside inner deadzone zeroes out vector cleanly.
        (float dzX, float dzY) = HostInputTuningProcessor.ShapeStickAxes(0.10f, 0.10f, 20.0, 90.0, HostStickCurveKind.Linear);
        Assert.Equal(0f, dzX);
        Assert.Equal(0f, dzY);

        // Set raw IMU resting offset and calibrate.
        proc.SetGyroSample(new HostGyroSample(0.5f, -0.5f, 0f, true));
        proc.ResetGyroCalibration();
        proc.SetGyroSample(new HostGyroSample(1.5f, 0.5f, 0f, true)); // +1.0 yaw/pitch over resting bias

        // Frame 1: Sprint (West) pressed + South held + LT held (WhileAiming) + Swap L/R.
        HostGamepadButtons btns1 = HostGamepadButtons.West | HostGamepadButtons.South;
        float lx1 = 0f, ly1 = 0f, rx1 = 0.8f, ry1 = 0f, mdx1 = 10f, mdy1 = 10f;
        proc.ApplyFrameTuning(profile, isGameplayFocused: true, ref btns1, ref lx1, ref ly1, ref rx1, ref ry1, triggerLeft: 0.9f, ref mdx1, ref mdy1, out float gdx, out float gdy);

        Assert.True(lx1 > 0.5f); // Right stick swapped onto Left stick
        Assert.Equal(0f, rx1);
        Assert.Equal(5f, mdy1, 2); // MouseSensitivityY = 0.5
        Assert.NotEqual(0f, gdx);
        Assert.NotEqual(0f, gdy);
        Assert.True((btns1 & HostGamepadButtons.West) != 0); // Latched ON

        // Frame 2: release West -> stays latched ON due to Hold/Toggle ("sprint").
        HostGamepadButtons btns2 = HostGamepadButtons.None;
        float lx2 = 0f, ly2 = 0f, rx2 = 0f, ry2 = 0f, mdx2 = 0f, mdy2 = 0f;
        proc.ApplyFrameTuning(profile, isGameplayFocused: true, ref btns2, ref lx2, ref ly2, ref rx2, ref ry2, triggerLeft: 0f, ref mdx2, ref mdy2, out float gdxOff, out float gdyOff);
        Assert.True((btns2 & HostGamepadButtons.West) != 0);
        Assert.Equal(0f, gdxOff); // WhileAiming suppressed without LT
        Assert.Equal(0f, gdyOff);

        // Verify deterministic Turbo toggling across frames in gameplay focus.
        int onFrames = 0, offFrames = 0;
        for (int f = 0; f < 16; f++)
        {
            HostGamepadButtons tBtns = HostGamepadButtons.South;
            float z = 0f;
            proc.ApplyFrameTuning(profile, isGameplayFocused: true, ref tBtns, ref z, ref z, ref z, ref z, 0f, ref z, ref z, out _, out _);
            if ((tBtns & HostGamepadButtons.South) != 0) onFrames++; else offFrames++;
        }
        Assert.True(onFrames > 0 && offFrames > 0);

        // When menu is open (!isGameplayFocused), Hold/Toggle & Turbo must NOT fire or latch.
        proc.ClearLatches();
        HostGamepadButtons menuBtns = HostGamepadButtons.West | HostGamepadButtons.South;
        float mz = 0f;
        proc.ApplyFrameTuning(profile, isGameplayFocused: false, ref menuBtns, ref mz, ref mz, ref mz, ref mz, 0f, ref mz, ref mz, out _, out _);
        Assert.Equal(HostGamepadButtons.West | HostGamepadButtons.South, menuBtns);
        menuBtns = HostGamepadButtons.None;
        proc.ApplyFrameTuning(profile, isGameplayFocused: true, ref menuBtns, ref mz, ref mz, ref mz, ref mz, 0f, ref mz, ref mz, out _, out _);
        Assert.Equal(HostGamepadButtons.None, menuBtns);
    }

    [Fact]
    public void HostControlTierStore_AndSettingsStore_RoundTripWithIdleWriteSuppression()
    {
        string ctrlPath = Path.Combine(_tempRoot, "config", "settings.controls.json");
        var tierStore = new HostControlTierStore(HostInputSchemaKind.SchemaB)
        {
            AllowBackgroundControllerInput = true,
            PromptGlyphMode = HostPromptGlyphMode.Nintendo,
            InputTuning = new HostInputTuningProfile
            {
                StickDeadzoneInnerPercent = 25.0,
                StickDeadzoneOuterPercent = 90.0,
                StickResponseCurve = HostStickCurveKind.SmoothS,
                IsStickSwapped = true,
                IsLookYInverted = true,
                MouseSensitivityY = 1.4,
                HoldToggleActions = ["sprint", "crouch"],
                TurboActions = ["south"],
                TurboRateHz = 20,
                GyroAimMode = HostGyroAimMode.Always,
                GyroSensitivity = 1.75
            }
        };

        string dirtyBefore = tierStore.SerializeDirtyCheckJson();
        tierStore.SaveToFile(ctrlPath);
        string dirtyIdle = tierStore.SerializeDirtyCheckJson();
        Assert.Equal(dirtyBefore, dirtyIdle); // Idle dirty-check token stays identical without write drift

        var loadedTiers = new HostControlTierStore(HostInputSchemaKind.SchemaB);
        loadedTiers.LoadFromFile(ctrlPath);
        Assert.True(loadedTiers.AllowBackgroundControllerInput);
        Assert.Equal(HostPromptGlyphMode.Nintendo, loadedTiers.PromptGlyphMode);
        Assert.True(loadedTiers.IsLookYInverted);
        Assert.Equal(HostStickCurveKind.SmoothS, loadedTiers.InputTuning.StickResponseCurve);
        Assert.True(loadedTiers.InputTuning.IsStickSwapped);
        Assert.Equal(20, loadedTiers.InputTuning.TurboRateHz);
        Assert.Equal(HostGyroAimMode.Always, loadedTiers.InputTuning.GyroAimMode);

        var settingsStore = new HostSettingsStore(Path.Combine(_tempRoot, "data"));
        ReEngineSettingsBundle bundle = settingsStore.LoadOrMigrate();
        bundle.Core.ShouldPauseOnFocusLoss = true;
        bundle.Core.PromptGlyphMode = "playstation";
        bundle.Core.IsFastTextEnabled = true;
        bundle.Core.IsSubtitlesEnabled = true;
        bundle.Video.ColorblindMode = "deuteranopia";
        bundle.Video.IsFlashReductionEnabled = true;
        settingsStore.SaveAll(bundle);

        ReEngineSettingsBundle reloaded = settingsStore.LoadOrMigrate();
        Assert.True(reloaded.Core.ShouldPauseOnFocusLoss);
        Assert.Equal("playstation", reloaded.Core.PromptGlyphMode);
        Assert.True(reloaded.Core.IsFastTextEnabled);
        Assert.True(reloaded.Core.IsSubtitlesEnabled);
        Assert.Equal("deuteranopia", reloaded.Video.ColorblindMode);
        Assert.True(reloaded.Video.IsFlashReductionEnabled);
    }
}
