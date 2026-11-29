// @module: reEngine.Host.Input.HostInputTuningCodec
// @purpose: JSON DTO codec and normalization helpers for Standard 18 R07 inputTuning persistence in settings.controls.json.
// @depends-on: System, System.Collections.Generic, System.Linq, System.Text.Json.Serialization, reEngine.Host.Contracts
// @exports: HostInputTuningDto, HostInputTuningCodec

using System.Text.Json.Serialization;
using reEngine.Host.Contracts;

namespace reEngine.Host.Input;

/// <summary>Serializable JSON DTO backing Standard 18 <c>inputTuning</c> inside <c>settings.controls.json</c>.</summary>
public sealed class HostInputTuningDto
{
    [JsonPropertyName("isLookYInverted")] public bool? IsLookYInverted { get; set; }
    [JsonPropertyName("stickDeadzoneInnerPercent")] public double? StickDeadzoneInnerPercent { get; set; }
    [JsonPropertyName("stickDeadzoneOuterPercent")] public double? StickDeadzoneOuterPercent { get; set; }
    [JsonPropertyName("stickResponseCurve")] public string? StickResponseCurve { get; set; }
    [JsonPropertyName("isStickSwapped")] public bool? IsStickSwapped { get; set; }
    [JsonPropertyName("mouseSensitivityY")] public double? MouseSensitivityY { get; set; }
    [JsonPropertyName("holdToggleActions")] public List<string>? HoldToggleActions { get; set; }
    [JsonPropertyName("turboActions")] public List<string>? TurboActions { get; set; }
    [JsonPropertyName("turboRateHz")] public int? TurboRateHz { get; set; }
    [JsonPropertyName("gyroAimMode")] public string? GyroAimMode { get; set; }
    [JsonPropertyName("gyroSensitivity")] public double? GyroSensitivity { get; set; }
}

/// <summary>Converts between <see cref="HostInputTuningProfile"/> and <see cref="HostInputTuningDto"/>.</summary>
public static class HostInputTuningCodec
{
    public static HostInputTuningDto ToDto(HostInputTuningProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        HostInputTuningProfile norm = profile.Normalize();
        return new HostInputTuningDto
        {
            IsLookYInverted = norm.IsLookYInverted,
            StickDeadzoneInnerPercent = norm.StickDeadzoneInnerPercent,
            StickDeadzoneOuterPercent = norm.StickDeadzoneOuterPercent,
            StickResponseCurve = HostStickCurveCodec.ToCanonicalId(norm.StickResponseCurve),
            IsStickSwapped = norm.IsStickSwapped,
            MouseSensitivityY = norm.MouseSensitivityY,
            HoldToggleActions = norm.HoldToggleActions.ToList(),
            TurboActions = norm.TurboActions.ToList(),
            TurboRateHz = norm.TurboRateHz,
            GyroAimMode = HostGyroAimModeCodec.ToCanonicalId(norm.GyroAimMode),
            GyroSensitivity = norm.GyroSensitivity
        };
    }

    public static HostInputTuningProfile FromDto(HostInputTuningDto? dto, bool? topLevelLookYInverted = null)
    {
        if (dto is null && !topLevelLookYInverted.HasValue) return new HostInputTuningProfile();
        var profile = new HostInputTuningProfile
        {
            IsLookYInverted = topLevelLookYInverted ?? dto?.IsLookYInverted ?? false,
            StickDeadzoneInnerPercent = dto?.StickDeadzoneInnerPercent ?? 15.0,
            StickDeadzoneOuterPercent = dto?.StickDeadzoneOuterPercent ?? 95.0,
            StickResponseCurve = HostStickCurveCodec.Parse(dto?.StickResponseCurve),
            IsStickSwapped = dto?.IsStickSwapped ?? false,
            MouseSensitivityY = dto?.MouseSensitivityY ?? 1.0,
            HoldToggleActions = dto?.HoldToggleActions ?? (IReadOnlyList<string>)Array.Empty<string>(),
            TurboActions = dto?.TurboActions ?? (IReadOnlyList<string>)Array.Empty<string>(),
            TurboRateHz = dto?.TurboRateHz ?? 12,
            GyroAimMode = HostGyroAimModeCodec.Parse(dto?.GyroAimMode),
            GyroSensitivity = dto?.GyroSensitivity ?? 1.0
        };
        return profile.Normalize();
    }
}
