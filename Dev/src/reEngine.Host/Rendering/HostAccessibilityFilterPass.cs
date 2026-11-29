// @module: reEngine.Host.Rendering.HostAccessibilityFilterPass
// @purpose: Accessibility colorblind 3x3 correction matrices and temporal flash-reduction luminance clamping for RGBA frames.
// @depends-on: System, reEngine.Host.Contracts
// @exports: HostAccessibilityFilterPass

using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using reEngine.Host.Contracts;

namespace reEngine.Host.Rendering;

/// <summary>
/// Stateless + temporal accessibility post-processing pass applying <see cref="HostColorblindMode"/> matrices
/// and strobe/flash luminance clamping without allocating per frame.
/// </summary>
public sealed class HostAccessibilityFilterPass
{
    private const int FixedShift = 14;
    private const int FixedScale = 1 << FixedShift;
    private const int FixedHalf = 1 << (FixedShift - 1);
    private const float MaxFrameLumaJump = 24.0f;
    private float _prevAvgLuma = -1f;

    /// <summary>Returns whether either colorblind compensation or flash reduction requires pixel processing.</summary>
    public static bool RequiresProcessing(HostColorblindMode colorblindMode, bool isFlashReductionEnabled) =>
        colorblindMode != HostColorblindMode.None || isFlashReductionEnabled;

    /// <summary>Resets temporal flash-reduction state (e.g., on backend switch or scene reset).</summary>
    public void Reset() => _prevAvgLuma = -1f;

    /// <summary>Applies flash reduction and/or colorblind compensation from <paramref name="srcRgba"/> into <paramref name="dstRgba"/>.</summary>
    public void Apply(
        ReadOnlySpan<byte> srcRgba,
        Span<byte> dstRgba,
        int pixelCount,
        HostColorblindMode colorblindMode,
        bool isFlashReductionEnabled)
    {
        if (pixelCount <= 0) return;
        int needed = checked(pixelCount * 4);
        if (srcRgba.Length < needed || dstRgba.Length < needed) return;

        ReadOnlySpan<byte> src = srcRgba[..needed];
        Span<byte> dst = dstRgba[..needed];

        float lumaScale = UpdateFlashLumaScale(src, pixelCount, needed, isFlashReductionEnabled);
        if (colorblindMode == HostColorblindMode.None && MathF.Abs(lumaScale - 1.0f) < 0.001f)
        {
            if (!src.Overlaps(dst)) src.CopyTo(dst);
            return;
        }

        if (colorblindMode == HostColorblindMode.None)
        {
            int scaleQ = Math.Clamp((int)MathF.Round(lumaScale * FixedScale), 0, FixedScale);
            ApplyDiagonalLumaScale(src, dst, pixelCount, scaleQ);
            return;
        }

        GetMatrix(colorblindMode, out float rR, out float rG, out float rB, out float gR, out float gG, out float gB, out float bR, out float bG, out float bB);
        float scaleFixed = lumaScale * FixedScale;
        int mRR = (int)MathF.Round(rR * scaleFixed);
        int mRG = (int)MathF.Round(rG * scaleFixed);
        int mRB = (int)MathF.Round(rB * scaleFixed);
        int mGR = (int)MathF.Round(gR * scaleFixed);
        int mGG = (int)MathF.Round(gG * scaleFixed);
        int mGB = (int)MathF.Round(gB * scaleFixed);
        int mBR = (int)MathF.Round(bR * scaleFixed);
        int mBG = (int)MathF.Round(bG * scaleFixed);
        int mBB = (int)MathF.Round(bB * scaleFixed);

        ApplyMatrixFixed(src, dst, pixelCount, mRR, mRG, mRB, mGR, mGG, mGB, mBR, mBG, mBB);
    }

    private float UpdateFlashLumaScale(ReadOnlySpan<byte> src, int pixelCount, int needed, bool isFlashReductionEnabled)
    {
        if (!isFlashReductionEnabled)
        {
            _prevAvgLuma = -1f;
            return 1.0f;
        }

        int step = Math.Max(1, pixelCount / 1024);
        int byteStep = step * 4;
        long lumaSum = 0;
        int sampled = 0;
        for (int idx = 0; idx < needed; idx += byteStep)
        {
            lumaSum += (77 * src[idx]) + (150 * src[idx + 1]) + (29 * src[idx + 2]);
            sampled++;
        }

        float avgLuma = sampled > 0 ? lumaSum / (sampled * 256.0f) : 0f;
        float lumaScale = 1.0f;
        if (_prevAvgLuma >= 0f)
        {
            float delta = avgLuma - _prevAvgLuma;
            if (delta > MaxFrameLumaJump && avgLuma > 1f)
            {
                float targetLuma = _prevAvgLuma + MaxFrameLumaJump;
                lumaScale = Math.Clamp(targetLuma / avgLuma, 0.25f, 1.0f);
                avgLuma = targetLuma;
            }
        }
        _prevAvgLuma = (_prevAvgLuma < 0f) ? avgLuma : ((_prevAvgLuma * 0.7f) + (avgLuma * 0.3f));
        return lumaScale;
    }

    private static void ApplyDiagonalLumaScale(ReadOnlySpan<byte> src, Span<byte> dst, int pixelCount, int scaleQ)
    {
        if (!BitConverter.IsLittleEndian)
        {
            int needed = pixelCount * 4;
            for (int i = 0; i < needed; i += 4)
            {
                dst[i] = (byte)(((src[i] * scaleQ) + FixedHalf) >> FixedShift);
                dst[i + 1] = (byte)(((src[i + 1] * scaleQ) + FixedHalf) >> FixedShift);
                dst[i + 2] = (byte)(((src[i + 2] * scaleQ) + FixedHalf) >> FixedShift);
                dst[i + 3] = src[i + 3];
            }
            return;
        }

        ReadOnlySpan<uint> src32 = MemoryMarshal.Cast<byte, uint>(src);
        Span<uint> dst32 = MemoryMarshal.Cast<byte, uint>(dst);
        int p = 0;

        if (Vector256.IsHardwareAccelerated && pixelCount >= Vector256<uint>.Count)
        {
            Vector256<uint> maskByte = Vector256.Create(0xFFu);
            Vector256<uint> maskAlpha = Vector256.Create(0xFF000000u);
            Vector256<int> vScale = Vector256.Create(scaleQ);
            Vector256<int> vHalf = Vector256.Create(FixedHalf);
            int limit = pixelCount - Vector256<uint>.Count;

            for (; p <= limit; p += Vector256<uint>.Count)
            {
                Vector256<uint> px = Vector256.Create<uint>(src32.Slice(p, 8));
                Vector256<int> r = (px & maskByte).AsInt32();
                Vector256<int> g = ((px >>> 8) & maskByte).AsInt32();
                Vector256<int> b = ((px >>> 16) & maskByte).AsInt32();

                Vector256<uint> ro = ((r * vScale + vHalf) >> FixedShift).AsUInt32();
                Vector256<uint> go = ((g * vScale + vHalf) >> FixedShift).AsUInt32();
                Vector256<uint> bo = ((b * vScale + vHalf) >> FixedShift).AsUInt32();

                (ro | (go << 8) | (bo << 16) | (px & maskAlpha)).CopyTo(dst32.Slice(p, 8));
            }
        }

        for (; p < pixelCount; p++)
        {
            uint px = src32[p];
            uint ro = (uint)((((int)(px & 0xFFu) * scaleQ) + FixedHalf) >> FixedShift);
            uint go = (uint)((((int)((px >> 8) & 0xFFu) * scaleQ) + FixedHalf) >> FixedShift);
            uint bo = (uint)((((int)((px >> 16) & 0xFFu) * scaleQ) + FixedHalf) >> FixedShift);
            dst32[p] = ro | (go << 8) | (bo << 16) | (px & 0xFF000000u);
        }
    }

    private static void ApplyMatrixFixed(
        ReadOnlySpan<byte> src, Span<byte> dst, int pixelCount,
        int mRR, int mRG, int mRB, int mGR, int mGG, int mGB, int mBR, int mBG, int mBB)
    {
        if (!BitConverter.IsLittleEndian)
        {
            int needed = pixelCount * 4;
            for (int i = 0; i < needed; i += 4)
            {
                int r = src[i], g = src[i + 1], b = src[i + 2];
                dst[i] = ClampByte(((r * mRR) + (g * mRG) + (b * mRB) + FixedHalf) >> FixedShift);
                dst[i + 1] = ClampByte(((r * mGR) + (g * mGG) + (b * mGB) + FixedHalf) >> FixedShift);
                dst[i + 2] = ClampByte(((r * mBR) + (g * mBG) + (b * mBB) + FixedHalf) >> FixedShift);
                dst[i + 3] = src[i + 3];
            }
            return;
        }

        ReadOnlySpan<uint> src32 = MemoryMarshal.Cast<byte, uint>(src);
        Span<uint> dst32 = MemoryMarshal.Cast<byte, uint>(dst);
        int p = 0;

        if (Vector256.IsHardwareAccelerated && pixelCount >= Vector256<uint>.Count)
        {
            Vector256<uint> maskByte = Vector256.Create(0xFFu);
            Vector256<uint> maskAlpha = Vector256.Create(0xFF000000u);
            Vector256<int> vHalf = Vector256.Create(FixedHalf);
            Vector256<int> vZero = Vector256<int>.Zero;
            Vector256<int> v255 = Vector256.Create(255);
            Vector256<int> vRR = Vector256.Create(mRR), vRG = Vector256.Create(mRG), vRB = Vector256.Create(mRB);
            Vector256<int> vGR = Vector256.Create(mGR), vGG = Vector256.Create(mGG), vGB = Vector256.Create(mGB);
            Vector256<int> vBR = Vector256.Create(mBR), vBG = Vector256.Create(mBG), vBB = Vector256.Create(mBB);
            int limit = pixelCount - Vector256<uint>.Count;

            for (; p <= limit; p += Vector256<uint>.Count)
            {
                Vector256<uint> px = Vector256.Create<uint>(src32.Slice(p, 8));
                Vector256<int> r = (px & maskByte).AsInt32();
                Vector256<int> g = ((px >>> 8) & maskByte).AsInt32();
                Vector256<int> b = ((px >>> 16) & maskByte).AsInt32();

                Vector256<int> rSum = ((r * vRR) + (g * vRG) + (b * vRB) + vHalf) >> FixedShift;
                Vector256<int> gSum = ((r * vGR) + (g * vGG) + (b * vGB) + vHalf) >> FixedShift;
                Vector256<int> bSum = ((r * vBR) + (g * vBG) + (b * vBB) + vHalf) >> FixedShift;

                Vector256<uint> ro = Vector256.Min(Vector256.Max(rSum, vZero), v255).AsUInt32();
                Vector256<uint> go = Vector256.Min(Vector256.Max(gSum, vZero), v255).AsUInt32();
                Vector256<uint> bo = Vector256.Min(Vector256.Max(bSum, vZero), v255).AsUInt32();

                (ro | (go << 8) | (bo << 16) | (px & maskAlpha)).CopyTo(dst32.Slice(p, 8));
            }
        }

        for (; p < pixelCount; p++)
        {
            uint px = src32[p];
            int r = (int)(px & 0xFFu);
            int g = (int)((px >> 8) & 0xFFu);
            int b = (int)((px >> 16) & 0xFFu);
            uint ro = ClampByte(((r * mRR) + (g * mRG) + (b * mRB) + FixedHalf) >> FixedShift);
            uint go = ClampByte(((r * mGR) + (g * mGG) + (b * mGB) + FixedHalf) >> FixedShift);
            uint bo = ClampByte(((r * mBR) + (g * mBG) + (b * mBB) + FixedHalf) >> FixedShift);
            dst32[p] = ro | (go << 8) | (bo << 16) | (px & 0xFF000000u);
        }
    }

    private static void GetMatrix(
        HostColorblindMode mode,
        out float rR, out float rG, out float rB,
        out float gR, out float gG, out float gB,
        out float bR, out float bG, out float bB)
    {
        switch (mode)
        {
            case HostColorblindMode.Deuteranopia:
                rR = 0.80f; rG = 0.20f; rB = 0.00f;
                gR = 0.258f; gG = 0.742f; gB = 0.00f;
                bR = 0.00f; bG = 0.142f; bB = 0.858f;
                return;
            case HostColorblindMode.Protanopia:
                rR = 0.567f; rG = 0.433f; rB = 0.00f;
                gR = 0.558f; gG = 0.442f; gB = 0.00f;
                bR = 0.00f; bG = 0.242f; bB = 0.758f;
                return;
            case HostColorblindMode.Tritanopia:
                rR = 0.95f; rG = 0.05f; rB = 0.00f;
                gR = 0.00f; gG = 0.433f; gB = 0.567f;
                bR = 0.00f; bG = 0.475f; bB = 0.525f;
                return;
            default:
                rR = 1f; rG = 0f; rB = 0f;
                gR = 0f; gG = 1f; gB = 0f;
                bR = 0f; bG = 0f; bB = 1f;
                return;
        }
    }

    private static byte ClampByte(int v) => (uint)v > 255u ? (v < 0 ? (byte)0 : (byte)255) : (byte)v;
}
