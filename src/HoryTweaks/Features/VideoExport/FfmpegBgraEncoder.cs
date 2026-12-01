using System.Diagnostics;
using System.Text;
using HoryTweaks.Core.Video;

namespace HoryTweaks.Features.VideoExport;

/// <summary>
/// FFmpeg raw-BGRA pipe encoder for deterministic replay export. Feeding BGRA directly avoids a
/// CPU RGBA/YUV conversion on the preferred path and uses the editor-quality arguments owned by
/// <see cref="ExportFfmpegArgs"/> rather than the lower-bitrate real-time capture command line.
/// </summary>
internal sealed class FfmpegBgraEncoder : IReplayVideoEncoder
{
    private const int FinalizeTimeoutMs = 30_000;
    private const int MaxErrorCharacters = 4096;

    private readonly string _tempPath;
    private readonly Process _process;
    private readonly Stream _stdin;
    private readonly StringBuilder _stderr = new(MaxErrorCharacters);
    private bool _closed;
    private bool _disposed;

    public string BackendName => "FFmpeg";

    private FfmpegBgraEncoder(string tempPath, Process process)
    {
        _tempPath = tempPath;
        _process = process;
        _stdin = process.StandardInput.BaseStream;
    }

    /// <summary>Starts FFmpeg with an opaque H.264 MP4 rawvideo pipe command line.</summary>
    internal static FfmpegBgraEncoder? TryCreate(string ffmpegPath, string tempMp4Path, int width, int height, int fps, out string? error)
    {
        error = null;
        Process? process = null;
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = ffmpegPath,
                Arguments = ExportFfmpegArgs.BuildOpaqueMp4(width, height, fps, tempMp4Path),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                RedirectStandardOutput = false
            };

            process = Process.Start(startInfo);
            if (process == null)
            {
                error = "Failed to start ffmpeg process";
                return null;
            }

            var encoder = new FfmpegBgraEncoder(tempMp4Path, process);
            process.ErrorDataReceived += (_, args) => encoder.AppendError(args.Data);
            process.BeginErrorReadLine();

            if (process.HasExited)
            {
                error = $"ffmpeg exited immediately with code {process.ExitCode}";
                process.Dispose();
                TryDeleteTemp(tempMp4Path);
                return null;
            }

            return encoder;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            try { process?.Dispose(); } catch { }
            TryDeleteTemp(tempMp4Path);
            return null;
        }
    }

    public bool WriteBgraFrame(byte[] bgraBuffer, int length)
    {
        if (_disposed || _closed || _process.HasExited)
            return false;

        try
        {
            _stdin.Write(bgraBuffer, 0, length);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool Finish()
    {
        if (_disposed || _closed)
            return false;

        _closed = true;
        try { _stdin.Flush(); } catch { }
        try { _stdin.Close(); } catch { }

        try
        {
            if (!_process.WaitForExit(FinalizeTimeoutMs))
            {
                try { _process.Kill(entireProcessTree: true); } catch { }
                TryDeleteTemp(_tempPath);
                return false;
            }

            bool ok = _process.ExitCode == 0 && File.Exists(_tempPath) && new FileInfo(_tempPath).Length > 0;
            if (!ok)
            {
                string details = ErrorDetails;
                if (!string.IsNullOrWhiteSpace(details))
                {
                    BAUPlugin.Logger.Warning($"ffmpeg export failed: {details}", "VideoExport");
                }

                TryDeleteTemp(_tempPath);
            }

            return ok;
        }
        catch
        {
            TryDeleteTemp(_tempPath);
            return false;
        }
    }

    public void Abort()
    {
        _closed = true;
        try { _stdin.Close(); } catch { }
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit(1000);
            }
        }
        catch { }
        TryDeleteTemp(_tempPath);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (!_closed)
        {
            Abort();
        }

        try { _process.Dispose(); } catch { }
    }

    private string ErrorDetails
    {
        get
        {
            lock (_stderr)
            {
                return _stderr.ToString().Trim();
            }
        }
    }

    private void AppendError(string? line)
    {
        if (string.IsNullOrEmpty(line))
            return;

        lock (_stderr)
        {
            if (_stderr.Length < MaxErrorCharacters)
            {
                if (_stderr.Length > 0)
                    _stderr.Append(" | ");
                _stderr.Append(line);
            }
        }
    }

    private static void TryDeleteTemp(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch { }
    }
}
