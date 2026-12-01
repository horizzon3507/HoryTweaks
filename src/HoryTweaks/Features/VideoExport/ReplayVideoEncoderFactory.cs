using HoryTweaks.Core.Video;
using HoryTweaks.Infrastructure.Persistence;

namespace HoryTweaks.Features.VideoExport;

/// <summary>
/// Chooses the best available replay export encoder at runtime. FFmpeg is preferred because it is
/// the only path that consumes the offscreen BGRA frames directly and uses the export-quality Core
/// arguments; native Windows and OpenH264 remain fallbacks for machines without FFmpeg.
/// </summary>
internal static class ReplayVideoEncoderFactory
{
    private const string OpenH264VersionedName = "openh264-2.6.0-win64.dll";

    internal static IReplayVideoEncoder? TryCreate(int width, int height, int fps, string tempMp4Path, int bitrateBps, out string error)
    {
        var errors = new List<string>(3);

        string? ffmpegPath = FfmpegLocator.FindExecutable(
            BetterDataManager.Folders.fileFolderPath,
            Environment.GetEnvironmentVariable("PATH"),
            OperatingSystem.IsWindows(),
            VideoExportPlatform.IsWineOrProton(),
            File.Exists);

        if (!string.IsNullOrWhiteSpace(ffmpegPath))
        {
            var ffmpeg = FfmpegBgraEncoder.TryCreate(ffmpegPath, tempMp4Path, width, height, fps, out string? ffmpegError);
            if (ffmpeg != null)
            {
                error = string.Empty;
                return ffmpeg;
            }

            errors.Add($"FFmpeg: {ffmpegError ?? "failed to start"}");
        }
        else
        {
            errors.Add("FFmpeg: executable not found");
        }

        if (OperatingSystem.IsWindows() && !VideoExportPlatform.IsWineOrProton())
        {
            var mediaFoundation = MediaFoundationMp4Encoder.TryCreate(tempMp4Path, width, height, fps, bitrateBps, out string? mfError);
            if (mediaFoundation != null)
            {
                error = string.Empty;
                return new YuvReplayVideoEncoder(mediaFoundation, width, height, fps);
            }

            errors.Add($"Media Foundation: {mfError ?? "unavailable"}");
        }

        string? openH264Path = FindOpenH264();
        if (openH264Path != null)
        {
            var openH264 = OpenH264Mp4Encoder.TryCreate(openH264Path, tempMp4Path, width, height, fps, bitrateBps, out string? openH264Error);
            if (openH264 != null)
            {
                error = string.Empty;
                return new YuvReplayVideoEncoder(openH264, width, height, fps);
            }

            errors.Add($"OpenH264: {openH264Error ?? "failed to load"}");
        }
        else
        {
            errors.Add("OpenH264: library not found");
        }

        error = string.Join("; ", errors);
        return null;
    }

    /// <summary>
    /// Finds the optional Cisco DLL in the user-owned tools folder or beside the game. The mod does
    /// not bundle the binary; this probe is deliberately read-only and never downloads anything.
    /// </summary>
    private static string? FindOpenH264()
    {
        var roots = new List<string>(2)
        {
            BetterDataManager.Folders.fileFolderPath
        };

        try
        {
            string gameRoot = BetterDataManager.GetPathToAmongUs();
            if (!string.IsNullOrWhiteSpace(gameRoot))
                roots.Add(gameRoot);
        }
        catch { }

        foreach (string root in roots)
        {
            string[] candidates =
            [
                Path.Combine(root, "Tools", OpenH264VersionedName),
                Path.Combine(root, "Tools", "openh264.dll"),
                Path.Combine(root, OpenH264VersionedName),
                Path.Combine(root, "openh264.dll")
            ];

            foreach (string candidate in candidates)
            {
                try
                {
                    if (File.Exists(candidate))
                        return candidate;
                }
                catch { }
            }
        }

        return null;
    }
}
