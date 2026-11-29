// @module: reEngine.Host.Contracts.HostInputTuningContracts
// @purpose: R07 extended input tuning contracts (deadzones, response curves, stick swap, hold/toggle, turbo, 3D gyro aim) aligned with Standard 18.
// @depends-on: System, System.Collections.Generic
// @exports: HostStickCurveKind, HostStickCurveCodec, HostGyroAimMode, HostGyroAimModeCodec, HostHoldToggleAction, HostHoldToggleActionCodec, HostGyroSample, HostInputTuningProfile

namespace reEngine.Host.Contracts;

/// <summary>Analog stick response curve preset (Standard 18: <c>stickResponseCurve</c>).</summary>
public enum HostStickCurveKind
{
    Linear = 0,
    Exponential = 1,
    SmoothS = 2
}

/// <summary>Normalizes, formats, and cycles <see cref="HostStickCurveKind"/>.</summary>
public static class HostStickCurveCodec
{
    public static HostStickCurveKind Parse(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        "exponential" or "exp" => HostStickCurveKind.Exponential,
        "smooths" or "smooth" or "scurve" => HostStickCurveKind.SmoothS,
        _ => HostStickCurveKind.Linear
    };

    public static string ToCanonicalId(HostStickCurveKind curve) => curve switch
    {
        HostStickCurveKind.Exponential => "exponential",
        HostStickCurveKind.SmoothS => "smoothS",
        _ => "linear"
    };

    public static string ToDisplayLabel(HostStickCurveKind curve) => curve switch
    {
        HostStickCurveKind.Exponential => "Exponential",
        HostStickCurveKind.SmoothS => "Smooth-S",
        _ => "Linear"
    };

    public static HostStickCurveKind CycleNext(HostStickCurveKind current) =>
        (HostStickCurveKind)(((int)current + 1) % 3);
}

/// <summary>3D IMU gyro aim activation policy (Standard 18: <c>gyroAimMode</c>).</summary>
public enum HostGyroAimMode
{
    Off = 0,
    Always = 1,
    WhileAiming = 2
}

/// <summary>Normalizes, formats, and cycles <see cref="HostGyroAimMode"/>.</summary>
public static class HostGyroAimModeCodec
{
    public static HostGyroAimMode Parse(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        "always" or "on" => HostGyroAimMode.Always,
        "whileaiming" or "aim" => HostGyroAimMode.WhileAiming,
        _ => HostGyroAimMode.Off
    };

    public static string ToCanonicalId(HostGyroAimMode mode) => mode switch
    {
        HostGyroAimMode.Always => "always",
        HostGyroAimMode.WhileAiming => "whileAiming",
        _ => "off"
    };

    public static string ToDisplayLabel(HostGyroAimMode mode) => mode switch
    {
        HostGyroAimMode.Always => "Always",
        HostGyroAimMode.WhileAiming => "While Aiming",
        _ => "Off"
    };

    public static HostGyroAimMode CycleNext(HostGyroAimMode current) =>
        (HostGyroAimMode)(((int)current + 1) % 3);
}

/// <summary>Standard R07 hold-vs-toggle modifier action slots.</summary>
public enum HostHoldToggleAction
{
    Sprint = 0,
    AimBlock = 1,
    Crouch = 2,
    LockOn = 3,
    FastForward = 4
}

/// <summary>Canonical string codecs for <see cref="HostHoldToggleAction"/>.</summary>
public static class HostHoldToggleActionCodec
{
    public static bool TryParse(string? raw, out HostHoldToggleAction action)
    {
        action = HostHoldToggleAction.Sprint;
        switch (raw?.Trim().ToLowerInvariant())
        {
            case "sprint": action = HostHoldToggleAction.Sprint; return true;
            case "aimblock" or "aim": action = HostHoldToggleAction.AimBlock; return true;
            case "crouch": action = HostHoldToggleAction.Crouch; return true;
            case "lockon" or "lock": action = HostHoldToggleAction.LockOn; return true;
            case "fastforward" or "ff": action = HostHoldToggleAction.FastForward; return true;
            default: return false;
        }
    }

    public static string ToCanonicalId(HostHoldToggleAction action) => action switch
    {
        HostHoldToggleAction.AimBlock => "aimBlock",
        HostHoldToggleAction.Crouch => "crouch",
        HostHoldToggleAction.LockOn => "lockOn",
        HostHoldToggleAction.FastForward => "fastForward",
        _ => "sprint"
    };
}

/// <summary>Raw 3-axis IMU gyro velocity sample in rad/s.</summary>
public readonly record struct HostGyroSample(
    float PitchRadPerSec,
    float YawRadPerSec,
    float RollRadPerSec,
    bool IsCalibrated = true);

/// <summary>Standard 18 / R07 per-profile analog, hold/toggle, turbo, and gyro tuning configuration.</summary>
public sealed record HostInputTuningProfile
{
    public bool IsLookYInverted { get; init; }
    public double StickDeadzoneInnerPercent { get; init; } = 15.0;
    public double StickDeadzoneOuterPercent { get; init; } = 95.0;
    public HostStickCurveKind StickResponseCurve { get; init; } = HostStickCurveKind.Linear;
    public bool IsStickSwapped { get; init; }
    public double MouseSensitivityY { get; init; } = 1.0;
    public IReadOnlyList<string> HoldToggleActions { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> TurboActions { get; init; } = Array.Empty<string>();
    public int TurboRateHz { get; init; } = 12;
    public HostGyroAimMode GyroAimMode { get; init; } = HostGyroAimMode.Off;
    public double GyroSensitivity { get; init; } = 1.0;

    /// <summary>Returns a copy clamped to canonical Standard 18 ranges with normalized canonical identifiers.</summary>
    public HostInputTuningProfile Normalize()
    {
        double inner = double.IsFinite(StickDeadzoneInnerPercent) ? Math.Clamp(Math.Round(StickDeadzoneInnerPercent, 1), 5.0, 50.0) : 15.0;
        double outer = double.IsFinite(StickDeadzoneOuterPercent) ? Math.Clamp(Math.Round(StickDeadzoneOuterPercent, 1), Math.Max(60.0, inner + 10.0), 100.0) : 95.0;
        double sensY = double.IsFinite(MouseSensitivityY) ? Math.Clamp(Math.Round(MouseSensitivityY, 2), 0.25, 3.0) : 1.0;
        double gyroSens = double.IsFinite(GyroSensitivity) ? Math.Clamp(Math.Round(GyroSensitivity, 2), 0.25, 3.0) : 1.0;
        int turboHz = Math.Clamp(TurboRateHz, 4, 30);

        var holds = new List<string>();
        var holdSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (HoldToggleActions is not null)
        {
            foreach (string raw in HoldToggleActions)
            {
                if (HostHoldToggleActionCodec.TryParse(raw, out HostHoldToggleAction parsed))
                {
                    string id = HostHoldToggleActionCodec.ToCanonicalId(parsed);
                    if (holdSet.Add(id)) holds.Add(id);
                }
            }
        }

        var turbos = new List<string>();
        var turboSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (TurboActions is not null)
        {
            foreach (string raw in TurboActions)
            {
                string trimmed = raw?.Trim() ?? string.Empty;
                if (!string.IsNullOrEmpty(trimmed) && turboSet.Add(trimmed)) turbos.Add(trimmed);
            }
        }

        return this with
        {
            StickDeadzoneInnerPercent = inner,
            StickDeadzoneOuterPercent = outer,
            MouseSensitivityY = sensY,
            GyroSensitivity = gyroSens,
            TurboRateHz = turboHz,
            HoldToggleActions = holds,
            TurboActions = turbos
        };
    }
}
