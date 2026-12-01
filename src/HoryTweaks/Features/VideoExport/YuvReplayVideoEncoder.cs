using HoryTweaks.Core.Video;
using UnityEngine;

namespace HoryTweaks.Features.VideoExport;

/// <summary>
/// BGRA adapter over the preserved real-time H.264 encoder backends. The deterministic export has
/// no capture gaps, so timestamps are exact frame numbers; ffmpeg's frame pacer inside the legacy
/// backend therefore emits no duplicates and simply passes the constant-rate stream through.
/// </summary>
internal sealed class YuvReplayVideoEncoder : IReplayVideoEncoder
{
    private readonly IMatchVideoEncoder _inner;
    private readonly int _width;
    private readonly int _height;
    private readonly long _duration100ns;
    private readonly bool _flipVertical;
    private readonly byte[] _yuv;
    private long _frameIndex;
    private bool _disposed;

    internal YuvReplayVideoEncoder(IMatchVideoEncoder inner, int width, int height, int fps)
    {
        _inner = inner;
        _width = width;
        _height = height;
        _duration100ns = 10_000_000L / Math.Max(fps, 1);
        _flipVertical = !SystemInfo.graphicsUVStartsAtTop;
        _yuv = new byte[PixelConverter.Nv12BufferSize(width, height)];
    }

    public string BackendName => _inner.BackendName;

    public bool WriteBgraFrame(byte[] bgraBuffer, int length)
    {
        if (_disposed || length < _width * _height * 4)
            return false;

        // PixelConverter owns the heavily optimized RGBA-to-YUV path. BGRA differs only in the
        // red/blue lanes, so swap them in the source copy and let that tested converter do the rest.
        SwapBgraToRgbaInPlace(bgraBuffer, length);
        if (_inner.ExpectsI420)
        {
            PixelConverter.Rgba32ToI420(bgraBuffer, _yuv, _width, _height, _flipVertical);
        }
        else
        {
            PixelConverter.Rgba32ToNv12(bgraBuffer, _yuv, _width, _height, _flipVertical);
        }

        long timestamp = _frameIndex * _duration100ns;
        _frameIndex++;
        return _inner.WriteYuvFrame(_yuv, _yuv.Length, timestamp, _duration100ns);
    }

    public bool Finish() => _inner.Finish();

    public void Abort() => _inner.Abort();

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _inner.Dispose();
    }

    private static void SwapBgraToRgbaInPlace(byte[] buffer, int length)
    {
        int pixels = Math.Min(length, buffer.Length) / 4;
        for (int i = 0; i < pixels * 4; i += 4)
        {
            (buffer[i], buffer[i + 2]) = (buffer[i + 2], buffer[i]);
        }
    }
}
