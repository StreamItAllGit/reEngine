// @module: reEngine.Host.Input.HostInputTuningProcessor
// @purpose: Applies inner/outer deadzones, linear/exponential/SmoothS stick curves, stick swap, Look-Y invert, Hold/Toggle latches, Turbo pulsing, and Gyro IMU delta.
// @depends-on: System, System.Collections.Generic, reEngine.Host.Contracts
// @exports: HostInputTuningProcessor

using reEngine.Host.Contracts;

namespace reEngine.Host.Input;

/// <summary>Stateful runtime processor for <see cref="HostInputTuningProfile"/> tuning transformations.</summary>
public sealed class HostInputTuningProcessor
{
    private const byte HoldBitSprint = 1 << 0;
    private const byte HoldBitCrouch = 1 << 1;
    private const byte HoldBitAimBlock = 1 << 2;
    private const byte HoldBitLockOn = 1 << 3;

    private HostGyroSample _gyroCalibrationOffset;
    private HostGyroSample _latestGyroSample;
    private bool _hasGyroSample;
    private long _turboFrameCounter;
    private byte _holdPrevMask;
    private byte _toggledLatchMask;

    private HostInputTuningProfile? _cachedProfile;
    private IReadOnlyList<string>? _cachedHoldList;
    private int _cachedHoldCount;
    private IReadOnlyList<string>? _cachedTurboList;
    private int _cachedTurboCount;

    private float _cachedInnerDeadzone;
    private float _cachedInvDeadzoneRange;
    private HostStickCurveKind _cachedStickCurve;
    private bool _cachedStickSwapped;
    private bool _cachedLookYInverted;
    private float _cachedMouseSensY;
    private byte _cachedHoldMask;
    private HostGamepadButtons _cachedTurboMask;
    private int _cachedTurboPeriodFrames;
    private HostGyroAimMode _cachedGyroMode;
    private float _cachedGyroSens;

    /// <summary>Updates the active raw IMU gyroscope sample in rad/s.</summary>
    public void SetGyroSample(HostGyroSample sample)
    {
        _latestGyroSample = sample;
        _hasGyroSample = true;
    }

    /// <summary>Records the current IMU resting bias as zero-offset calibration.</summary>
    public void ResetGyroCalibration()
    {
        _gyroCalibrationOffset = _hasGyroSample
            ? new HostGyroSample(_latestGyroSample.PitchRadPerSec, _latestGyroSample.YawRadPerSec, _latestGyroSample.RollRadPerSec, true)
            : default;
    }

    /// <summary>Clears all active hold/toggle latches (e.g., on focus loss or pause).</summary>
    public void ClearLatches()
    {
        _holdPrevMask = 0;
        _toggledLatchMask = 0;
    }

    /// <summary>Shapes a 2D analog stick vector with inner/outer radial deadzone and response curve.</summary>
    public static (float X, float Y) ShapeStickAxes(
        float x,
        float y,
        double innerPercent,
        double outerPercent,
        HostStickCurveKind curve)
    {
        float inner = Math.Clamp((float)(innerPercent / 100.0), 0.05f, 0.50f);
        float outer = Math.Clamp((float)(outerPercent / 100.0), Math.Max(0.60f, inner + 0.10f), 1.0f);
        return ShapeStickAxesPrecomputed(x, y, inner, 1.0f / Math.Max(0.0001f, outer - inner), curve);
    }

    /// <summary>Processes raw analog axes, digital buttons, mouse deltas, and gyro aim for one frame.</summary>
    public void ApplyFrameTuning(
        HostInputTuningProfile profile,
        bool isGameplayFocused,
        ref HostGamepadButtons digital,
        ref float lx,
        ref float ly,
        ref float rx,
        ref float ry,
        float triggerLeft,
        ref float mdx,
        ref float mdy,
        out float gyroDx,
        out float gyroDy)
    {
        ArgumentNullException.ThrowIfNull(profile);
        EnsureProfileCached(profile);

        if (_cachedStickSwapped)
        {
            (lx, rx) = (rx, lx);
            (ly, ry) = (ry, ly);
        }

        (lx, ly) = ShapeStickAxesPrecomputed(lx, ly, _cachedInnerDeadzone, _cachedInvDeadzoneRange, _cachedStickCurve);
        (rx, ry) = ShapeStickAxesPrecomputed(rx, ry, _cachedInnerDeadzone, _cachedInvDeadzoneRange, _cachedStickCurve);

        if (_cachedLookYInverted)
        {
            ry = -ry;
            mdy = -mdy;
        }

        mdy *= _cachedMouseSensY;

        if (isGameplayFocused)
        {
            if (_cachedHoldMask != 0)
            {
                if ((_cachedHoldMask & HoldBitSprint) != 0) ApplyHoldToggleBit(HoldBitSprint, ref digital, HostGamepadButtons.West);
                if ((_cachedHoldMask & HoldBitCrouch) != 0) ApplyHoldToggleBit(HoldBitCrouch, ref digital, HostGamepadButtons.LeftStickClick);
                if ((_cachedHoldMask & HoldBitAimBlock) != 0) ApplyHoldToggleBit(HoldBitAimBlock, ref digital, HostGamepadButtons.LeftShoulder);
                if ((_cachedHoldMask & HoldBitLockOn) != 0) ApplyHoldToggleBit(HoldBitLockOn, ref digital, HostGamepadButtons.RightStickClick);
            }

            _turboFrameCounter++;
            if (_cachedTurboMask != HostGamepadButtons.None &&
                (_turboFrameCounter % _cachedTurboPeriodFrames) >= (_cachedTurboPeriodFrames >> 1))
            {
                digital &= ~_cachedTurboMask;
            }
        }

        bool aimActive = isGameplayFocused && (_cachedGyroMode == HostGyroAimMode.Always ||
            (_cachedGyroMode == HostGyroAimMode.WhileAiming &&
             (triggerLeft >= 0.35f || (digital & (HostGamepadButtons.LeftTriggerClick | HostGamepadButtons.LeftShoulder)) != 0)));
        if (aimActive && _hasGyroSample)
        {
            float rawYaw = (_latestGyroSample.YawRadPerSec - _gyroCalibrationOffset.YawRadPerSec) * _cachedGyroSens;
            float rawPitch = (_latestGyroSample.PitchRadPerSec - _gyroCalibrationOffset.PitchRadPerSec) * _cachedGyroSens;
            gyroDx = float.IsFinite(rawYaw) ? rawYaw : 0f;
            gyroDy = float.IsFinite(rawPitch) ? (_cachedLookYInverted ? -rawPitch : rawPitch) : 0f;
        }
        else
        {
            gyroDx = 0f;
            gyroDy = 0f;
        }
    }

    private static (float X, float Y) ShapeStickAxesPrecomputed(
        float x,
        float y,
        float inner,
        float invRange,
        HostStickCurveKind curve)
    {
        float mag = MathF.Sqrt((x * x) + (y * y));
        if (!float.IsFinite(mag) || mag <= inner || mag <= 1e-6f) return (0f, 0f);

        float t = Math.Clamp((mag - inner) * invRange, 0f, 1f);
        float shaped = curve switch
        {
            HostStickCurveKind.Exponential => t * t,
            HostStickCurveKind.SmoothS => t * t * (3f - (2f * t)),
            _ => t
        };

        float scale = shaped / mag;
        return (Math.Clamp(x * scale, -1f, 1f), Math.Clamp(y * scale, -1f, 1f));
    }

    private void EnsureProfileCached(HostInputTuningProfile profile)
    {
        IReadOnlyList<string>? holdList = profile.HoldToggleActions;
        IReadOnlyList<string>? turboList = profile.TurboActions;
        int holdCount = holdList?.Count ?? 0;
        int turboCount = turboList?.Count ?? 0;

        if (ReferenceEquals(profile, _cachedProfile) &&
            ReferenceEquals(holdList, _cachedHoldList) && holdCount == _cachedHoldCount &&
            ReferenceEquals(turboList, _cachedTurboList) && turboCount == _cachedTurboCount)
        {
            return;
        }

        double innerPct = double.IsFinite(profile.StickDeadzoneInnerPercent) ? Math.Clamp(Math.Round(profile.StickDeadzoneInnerPercent, 1), 5.0, 50.0) : 15.0;
        double outerPct = double.IsFinite(profile.StickDeadzoneOuterPercent) ? Math.Clamp(Math.Round(profile.StickDeadzoneOuterPercent, 1), Math.Max(60.0, innerPct + 10.0), 100.0) : 95.0;
        float inner = Math.Clamp((float)(innerPct / 100.0), 0.05f, 0.50f);
        float outer = Math.Clamp((float)(outerPct / 100.0), Math.Max(0.60f, inner + 0.10f), 1.0f);

        _cachedInnerDeadzone = inner;
        _cachedInvDeadzoneRange = 1.0f / Math.Max(0.0001f, outer - inner);
        _cachedStickCurve = profile.StickResponseCurve;
        _cachedStickSwapped = profile.IsStickSwapped;
        _cachedLookYInverted = profile.IsLookYInverted;
        _cachedMouseSensY = (float)(double.IsFinite(profile.MouseSensitivityY) ? Math.Clamp(Math.Round(profile.MouseSensitivityY, 2), 0.25, 3.0) : 1.0);
        _cachedTurboPeriodFrames = Math.Max(2, (int)Math.Round(60.0 / Math.Clamp(profile.TurboRateHz, 4, 30)));
        _cachedGyroMode = profile.GyroAimMode;
        _cachedGyroSens = (float)(double.IsFinite(profile.GyroSensitivity) ? Math.Clamp(Math.Round(profile.GyroSensitivity, 2), 0.25, 3.0) : 1.0);

        byte holdMask = 0;
        if (holdList is not null)
        {
            for (int i = 0; i < holdCount; i++)
            {
                holdMask |= MapHoldToggleBit(holdList[i]);
            }
        }
        _cachedHoldMask = holdMask;
        _holdPrevMask &= holdMask;
        _toggledLatchMask &= holdMask;

        HostGamepadButtons turboMask = HostGamepadButtons.None;
        if (turboList is not null)
        {
            for (int i = 0; i < turboCount; i++)
            {
                turboMask |= MapTurboButton(turboList[i]);
            }
        }
        _cachedTurboMask = turboMask;

        _cachedProfile = profile;
        _cachedHoldList = holdList;
        _cachedHoldCount = holdCount;
        _cachedTurboList = turboList;
        _cachedTurboCount = turboCount;
    }

    private void ApplyHoldToggleBit(byte bit, ref HostGamepadButtons digital, HostGamepadButtons flag)
    {
        bool down = (digital & flag) != 0;
        bool prev = (_holdPrevMask & bit) != 0;
        if (down) _holdPrevMask |= bit;
        else _holdPrevMask &= (byte)~bit;

        bool latched = (_toggledLatchMask & bit) != 0;
        if (down && !prev)
        {
            latched = !latched;
            if (latched) _toggledLatchMask |= bit;
            else _toggledLatchMask &= (byte)~bit;
        }
        if (latched) digital |= flag;
        else digital &= ~flag;
    }

    private static byte MapHoldToggleBit(string? actionId)
    {
        if (string.IsNullOrWhiteSpace(actionId)) return 0;
        ReadOnlySpan<char> key = actionId.AsSpan().Trim();
        if (key.Equals("sprint", StringComparison.OrdinalIgnoreCase)) return HoldBitSprint;
        if (key.Equals("crouch", StringComparison.OrdinalIgnoreCase)) return HoldBitCrouch;
        if (key.Equals("aimBlock", StringComparison.OrdinalIgnoreCase) || key.Equals("aim", StringComparison.OrdinalIgnoreCase)) return HoldBitAimBlock;
        if (key.Equals("lockOn", StringComparison.OrdinalIgnoreCase) || key.Equals("lock", StringComparison.OrdinalIgnoreCase)) return HoldBitLockOn;
        return 0;
    }

    private static HostGamepadButtons MapTurboButton(string? actionId)
    {
        if (string.IsNullOrWhiteSpace(actionId)) return HostGamepadButtons.None;
        ReadOnlySpan<char> key = actionId.AsSpan().Trim();
        if (key.Equals("south", StringComparison.OrdinalIgnoreCase)) return HostGamepadButtons.South;
        if (key.Equals("east", StringComparison.OrdinalIgnoreCase)) return HostGamepadButtons.East;
        if (key.Equals("west", StringComparison.OrdinalIgnoreCase)) return HostGamepadButtons.West;
        if (key.Equals("north", StringComparison.OrdinalIgnoreCase)) return HostGamepadButtons.North;
        if (key.Equals("leftshoulder", StringComparison.OrdinalIgnoreCase) || key.Equals("lb", StringComparison.OrdinalIgnoreCase)) return HostGamepadButtons.LeftShoulder;
        if (key.Equals("rightshoulder", StringComparison.OrdinalIgnoreCase) || key.Equals("rb", StringComparison.OrdinalIgnoreCase)) return HostGamepadButtons.RightShoulder;
        if (key.Equals("lefttrigger", StringComparison.OrdinalIgnoreCase) || key.Equals("lt", StringComparison.OrdinalIgnoreCase)) return HostGamepadButtons.LeftTriggerClick;
        if (key.Equals("righttrigger", StringComparison.OrdinalIgnoreCase) || key.Equals("rt", StringComparison.OrdinalIgnoreCase)) return HostGamepadButtons.RightTriggerClick;
        return HostGamepadButtons.None;
    }
}
