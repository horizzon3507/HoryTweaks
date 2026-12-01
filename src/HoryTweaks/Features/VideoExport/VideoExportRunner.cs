using System.Collections;
using BepInEx.Unity.IL2CPP.Utils;
using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Features.Hud;
using HoryTweaks.Features.MatchHistory;
using HoryTweaks.Features.ReplayStudio;
using HoryTweaks.Plugin.Registration;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using HoryTweaks.Generated;

namespace HoryTweaks.Features.VideoExport;

/// <summary>
/// Deterministic offscreen replay export runner. Playback time advances exactly one output frame
/// per iteration (never by wall-clock time); the studio renders that seek during its normal Update,
/// after which this coroutine manually renders the map panel into a hidden render texture and reads
/// it back synchronously. Synchronous readback is deliberate: the stripped Unity assemblies shipped
/// with the IL2CPP game do not expose AsyncGPUReadback, while Texture2D.ReadPixels does.
/// </summary>
[RegisterInIl2Cpp]
internal sealed class VideoExportRunner : MonoBehaviour
{
    private const string LogTag = "VideoExport";
    private const int BitrateBps = 12_000_000;
    private const float StageMargin = 1.025f;
    private const float FallbackPanelWidth = 5.2f;
    private const float FallbackPanelHeight = 2.45f;

    private static VideoExportRunner? active;

    private IReplayStudioControl control = null!;
    private MatchRecord record = null!;
    private Transform stagePanel = null!;
    private VideoExportOptions options = null!;
    private string matchFileName = string.Empty;
    private string exportFolder = string.Empty;
    private string tempPath = string.Empty;
    private string finalPath = string.Empty;
    private string finalFileName = string.Empty;
    private float restoreTimeMs;
    private bool restorePlaying;
    private bool cancelRequested;

    private IReplayVideoEncoder? encoder;
    private Camera? exportCamera;
    private RenderTexture? renderTexture;
    private Texture2D? readbackTexture;
    private byte[]? frameBuffer;
    private byte[]? rowScratch;
    private GameObject? temporarilyHiddenChrome;

    internal static bool IsRunning => active != null;

    /// <summary>Starts one export session. Only one runner may exist because it drives studio playback.</summary>
    internal static bool Start(
        IReplayStudioControl studioControl,
        Transform panel,
        string sourceFileName,
        VideoExportOptions exportOptions,
        out string error)
    {
        error = string.Empty;
        if (active != null)
        {
            error = TranslationStrings.ReplayStudio_ExportAlreadyRunning.LocalizedString;
            return false;
        }

        if (studioControl == null || panel == null || exportOptions.DurationMs <= 0)
        {
            error = TranslationStrings.ReplayStudio_ExportInvalidSession.LocalizedString;
            return false;
        }

        try
        {
            var go = new GameObject("ReplayVideoExportRunner");
            var runner = go.AddComponent<VideoExportRunner>();
            runner.control = studioControl;
            runner.stagePanel = panel;
            runner.record = studioControl.Snapshot.Record;
            runner.matchFileName = sourceFileName;
            runner.options = exportOptions;
            var snapshot = studioControl.Snapshot;
            runner.restoreTimeMs = snapshot.TimeMs;
            runner.restorePlaying = snapshot.Playing;
            active = runner;
            runner.StartCoroutine(runner.ExportRoutine());
            return true;
        }
        catch (Exception ex)
        {
            active = null;
            error = ex.Message;
            BAUPlugin.Logger.Error(ex, LogTag);
            return false;
        }
    }

    /// <summary>Requests cancellation. The partial file is deleted on the next export iteration.</summary>
    internal static void CancelActive()
    {
        if (active != null)
        {
            active.cancelRequested = true;
        }
    }

    private IEnumerator ExportRoutine()
    {
        control.SetPlaying(false);
        control.Seek(options.StartMs);

        // Button callbacks can run before or after the studio Tick in the same Unity frame. Two
        // coroutine turns guarantee at least one full MatchHistoryMenu.Tick rendered the seeked state.
        yield return null;
        yield return null;

        string? failure = null;
        try
        {
            SetupOutputAndEncoder();
            SetupCapture();
        }
        catch (Exception ex)
        {
            failure = ex.Message;
            BAUPlugin.Logger.Error(ex, LogTag);
        }

        int totalFrames = Math.Max(1, (int)Math.Round(options.DurationMs * options.Fps / 1000.0, MidpointRounding.AwayFromZero));
        int writtenFrames = 0;

        if (failure == null)
        {
            VideoExportPanel.ShowProgress(encoder!.BackendName, totalFrames);
        }

        for (int frame = 0; failure == null && !cancelRequested && frame < totalFrames; frame++)
        {
            if (!SessionAlive())
            {
                failure = TranslationStrings.ReplayStudio_ExportStudioClosed.LocalizedString;
                break;
            }

            try
            {
                CaptureAndWriteFrame();
                writtenFrames++;
                VideoExportPanel.UpdateProgress(writtenFrames, totalFrames);
            }
            catch (Exception ex)
            {
                failure = ex.Message;
                BAUPlugin.Logger.Error(ex, LogTag);
                break;
            }

            if (frame + 1 < totalFrames)
            {
                float nextTime = options.StartMs + ((frame + 1) * 1000f / options.Fps);
                control.Seek(Math.Min(nextTime, options.EndMs));
                yield return null;
            }
        }

        bool success = false;
        string resultMessage;
        try
        {
            if (cancelRequested)
            {
                encoder?.Abort();
                resultMessage = TranslationStrings.ReplayStudio_ExportCancelled.LocalizedString;
            }
            else if (failure != null)
            {
                encoder?.Abort();
                resultMessage = TranslationStrings.ReplayStudio_ExportFailed.Format(failure);
            }
            else if (encoder != null && encoder.Finish())
            {
                File.Move(tempPath, finalPath, true);
                TryWriteArtifacts();
                success = true;
                resultMessage = finalPath;
            }
            else
            {
                resultMessage = TranslationStrings.ReplayStudio_ExportFinalizeFailed.LocalizedString;
            }
        }
        catch (Exception ex)
        {
            success = false;
            resultMessage = TranslationStrings.ReplayStudio_ExportFailed.Format(ex.Message);
            BAUPlugin.Logger.Error(ex, LogTag);
            try { encoder?.Abort(); } catch { }
        }

        RestoreStudioIfOpen();
        CleanupCapture();
        try { encoder?.Dispose(); } catch { }
        encoder = null;
        if (!success)
        {
            TryDeleteIncompleteOutputFolder();
        }

        if (success)
        {
            BAUPlugin.Logger.Log($"Replay export written to {finalPath}", LogTag);
            BetterNotificationManager.Notify(TranslationStrings.ReplayStudio_ExportDone.LocalizedString, 3f);
            VideoExportPanel.ExportSucceeded(finalPath, exportFolder);
        }
        else
        {
            BAUPlugin.Logger.Warning(resultMessage, LogTag);
            BetterNotificationManager.Notify(resultMessage, 4f);
            VideoExportPanel.ExportFailed(resultMessage);
        }

        active = null;
        Destroy(gameObject);
    }

    private bool SessionAlive()
    {
        return ReferenceEquals(ReplayStudioIntegration.Control, control)
            && stagePanel != null
            && stagePanel.gameObject.activeInHierarchy;
    }

    private void RestoreStudioIfOpen()
    {
        if (!ReferenceEquals(ReplayStudioIntegration.Control, control))
            return;

        try
        {
            control.Seek(restoreTimeMs);
            control.SetPlaying(restorePlaying);
        }
        catch { }
    }

    private void SetupOutputAndEncoder()
    {
        string root = Path.Combine(MatchHistoryStore.FolderPath, "Exportados");
        Directory.CreateDirectory(root);

        string baseName = Path.GetFileNameWithoutExtension(matchFileName);
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = record.StartedUtc.ToLocalTime().ToString("yyyy-MM-dd_HH-mm-ss");
        }

        baseName = SanitizeFileName(baseName);
        string aspect = options.Portrait ? "9x16" : "16x9";
        string folderName = $"{baseName}_{aspect}_{DateTime.Now:HHmmss}";
        exportFolder = Path.Combine(root, folderName);
        int suffix = 2;
        while (Directory.Exists(exportFolder))
        {
            exportFolder = Path.Combine(root, $"{folderName}_{suffix++}");
        }

        Directory.CreateDirectory(exportFolder);
        finalFileName = $"replay_{aspect}.mp4";
        finalPath = Path.Combine(exportFolder, finalFileName);
        tempPath = finalPath + ".tmp.mp4";

        encoder = ReplayVideoEncoderFactory.TryCreate(options.Width, options.Height, options.Fps, tempPath, BitrateBps, out string error);
        if (encoder == null)
        {
            throw new InvalidOperationException(error);
        }
    }

    private void SetupCapture()
    {
        // The header's text rectangle overlaps the top of the map panel by a few hundredths of a
        // world unit even though its glyphs normally do not. Hiding that outside-panel chrome for
        // the deterministic pass is safer than widening culling heuristics on layers shared with it.
        var header = stagePanel.parent != null ? stagePanel.parent.Find("Header") : null;
        if (header != null && header.gameObject.activeSelf)
        {
            temporarilyHiddenChrome = header.gameObject;
            temporarilyHiddenChrome.SetActive(false);
        }

        Camera? sourceCamera = FindSourceCamera(stagePanel.gameObject.layer);
        if (sourceCamera == null)
        {
            throw new InvalidOperationException(TranslationStrings.ReplayStudio_ExportNoCamera.LocalizedString);
        }

        renderTexture = new RenderTexture(options.Width, options.Height, 24, RenderTextureFormat.BGRA32)
        {
            useMipMap = false,
            autoGenerateMips = false,
            antiAliasing = 1
        };
        renderTexture.Create();

        // RenderTexture memory is formally undefined. The letterboxed camera intentionally writes
        // only its viewport, so clear the whole target once; those outer rows then remain stable
        // opaque-black bars for every exported frame.
        var initialActive = RenderTexture.active;
        try
        {
            RenderTexture.active = renderTexture;
            GL.Clear(true, true, Color.black);
        }
        finally
        {
            RenderTexture.active = initialActive;
        }

        var cameraObject = new GameObject("ReplayExportCamera");
        exportCamera = cameraObject.AddComponent<Camera>();
        exportCamera.CopyFrom(sourceCamera);
        exportCamera.enabled = false;
        exportCamera.targetTexture = renderTexture;
        exportCamera.clearFlags = CameraClearFlags.SolidColor;
        exportCamera.backgroundColor = Color.black;
        exportCamera.orthographic = true;
        exportCamera.useOcclusionCulling = false;
        exportCamera.cullingMask = ComputeStageLayerMask(sourceCamera);

        readbackTexture = new Texture2D(options.Width, options.Height, TextureFormat.BGRA32, false, false);
        frameBuffer = new byte[options.Width * options.Height * 4];
        rowScratch = new byte[options.Width * 4];
    }

    private int ComputeStageLayerMask(Camera sourceCamera)
    {
        int mask = 0;
        foreach (var child in stagePanel.GetComponentsInChildren<Transform>(true))
        {
            int layer = child.gameObject.layer;
            if (layer >= 0 && layer < 32)
            {
                mask |= 1 << layer;
            }
        }

        return mask != 0 ? mask : sourceCamera.cullingMask;
    }

    private void CaptureAndWriteFrame()
    {
        if (exportCamera == null || renderTexture == null || readbackTexture == null || frameBuffer == null || encoder == null)
        {
            throw new InvalidOperationException(TranslationStrings.ReplayStudio_ExportNotInitialized.LocalizedString);
        }

        ConfigureExportCamera();
        exportCamera.Render();

        var previous = RenderTexture.active;
        try
        {
            RenderTexture.active = renderTexture;
            readbackTexture.ReadPixels(new Rect(0f, 0f, options.Width, options.Height), 0, 0, false);
            readbackTexture.Apply(false);
        }
        finally
        {
            RenderTexture.active = previous;
        }

        int expected = options.Width * options.Height * 4;
        var native = readbackTexture.GetRawTextureData<byte>();
        if (!native.IsCreated || native.Length < expected)
        {
            throw new InvalidOperationException(TranslationStrings.ReplayStudio_ExportIncompleteFrame.LocalizedString);
        }

        unsafe
        {
            void* source = NativeArrayUnsafeUtility.GetUnsafePtr(native);
            fixed (byte* destination = frameBuffer)
            {
                Buffer.MemoryCopy(source, destination, expected, expected);
            }
        }

        if (!SystemInfo.graphicsUVStartsAtTop)
        {
            FlipVerticalInPlace(frameBuffer);
        }

        if (!encoder.WriteBgraFrame(frameBuffer, expected))
        {
            throw new InvalidOperationException(TranslationStrings.ReplayStudio_ExportEncoderRejected.Format(encoder.BackendName)); // TODO(integration): localize
        }
    }

    private void ConfigureExportCamera()
    {
        if (exportCamera == null)
            return;

        Camera? sourceCamera = FindSourceCamera(stagePanel.gameObject.layer);
        if (sourceCamera == null)
            return;

        Vector3 forward = sourceCamera.transform.forward;
        float depth = Vector3.Dot(stagePanel.position - sourceCamera.transform.position, forward);
        if (!float.IsFinite(depth) || depth < 1f)
        {
            depth = 10f;
        }

        exportCamera.transform.SetPositionAndRotation(stagePanel.position - forward * depth, sourceCamera.transform.rotation);
        exportCamera.nearClipPlane = 0.01f;
        exportCamera.farClipPlane = depth + 50f;

        Vector2 stageSize = MeasureStageSize();
        float halfWidth = stageSize.x * 0.5f * StageMargin;
        float halfHeight = stageSize.y * 0.5f * StageMargin;
        float aspect = (float)options.Width / options.Height;

        float stageAspect = stageSize.x / Math.Max(stageSize.y, 0.0001f);
        exportCamera.orthographicSize = halfHeight;

        if (options.Portrait)
        {
            // Portrait fills the panel height and crops horizontally. That is the useful shorts
            // behaviour for follow-camera exports; reflowing the studio HUD for vertical video is a
            // larger layout feature outside this exporter.
            exportCamera.rect = new Rect(0f, 0f, 1f, 1f);
            exportCamera.aspect = aspect;
        }
        else
        {
            // Landscape uses a camera viewport letterbox, not a wider world frustum. This distinction
            // is critical: expanding the world frustum would pull the header/timeline chrome into the
            // export, while the viewport keeps the projection clipped to the exact replay panel and
            // leaves clean black bars in the unused render-target rows.
            float viewportWidth = 1f;
            float viewportHeight = 1f;
            if (stageAspect > aspect)
            {
                viewportHeight = aspect / stageAspect;
            }
            else if (stageAspect < aspect)
            {
                viewportWidth = stageAspect / aspect;
            }

            exportCamera.rect = new Rect((1f - viewportWidth) * 0.5f, (1f - viewportHeight) * 0.5f, viewportWidth, viewportHeight);
            exportCamera.aspect = stageAspect;
        }
    }

    private Vector2 MeasureStageSize()
    {
        var mask = stagePanel.Find("MapMask");
        if (mask != null)
        {
            Vector3 scale = mask.lossyScale;
            if (Mathf.Abs(scale.x) > 0.001f && Mathf.Abs(scale.y) > 0.001f)
            {
                return new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
            }
        }

        return new Vector2(FallbackPanelWidth, FallbackPanelHeight);
    }

    private void FlipVerticalInPlace(byte[] buffer)
    {
        if (rowScratch == null)
            return;

        int stride = options.Width * 4;
        int rows = options.Height / 2;
        for (int y = 0; y < rows; y++)
        {
            int top = y * stride;
            int bottom = (options.Height - 1 - y) * stride;
            Buffer.BlockCopy(buffer, top, rowScratch, 0, stride);
            Buffer.BlockCopy(buffer, bottom, buffer, top, stride);
            Buffer.BlockCopy(rowScratch, 0, buffer, bottom, stride);
        }
    }

    private void TryWriteArtifacts()
    {
        try
        {
            VideoExportArtifacts.Write(
                record,
                options,
                exportFolder,
                finalFileName);
        }
        catch (Exception ex)
        {
            // The MP4 is already complete; metadata must never turn that success into a failure.
            BAUPlugin.Logger.Warning($"Replay editor metadata failed: {ex.Message}", LogTag);
        }
    }

    private void TryDeleteIncompleteOutputFolder()
    {
        try
        {
            // Encoder backends own deletion of their temporary video. At this point the folder can
            // contain no successful artifact (metadata is written only after the final MP4 move), so
            // removing the empty export directory preserves the no-partial-output guarantee.
            if (!string.IsNullOrWhiteSpace(exportFolder)
                && Directory.Exists(exportFolder)
                && !Directory.EnumerateFileSystemEntries(exportFolder).Any())
            {
                Directory.Delete(exportFolder);
            }
        }
        catch { }
    }

    private void CleanupCapture()
    {
        if (temporarilyHiddenChrome != null)
        {
            try { temporarilyHiddenChrome.SetActive(true); } catch { }
            temporarilyHiddenChrome = null;
        }

        if (exportCamera != null)
        {
            exportCamera.targetTexture = null;
            Destroy(exportCamera.gameObject);
            exportCamera = null;
        }

        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }

        if (readbackTexture != null)
        {
            Destroy(readbackTexture);
            readbackTexture = null;
        }

        frameBuffer = null;
        rowScratch = null;
    }

    private void OnDestroy()
    {
        if (ReferenceEquals(active, this))
        {
            active = null;
        }

        try { encoder?.Abort(); } catch { }
        try { encoder?.Dispose(); } catch { }
    }

    private static Camera? FindSourceCamera(int layer)
    {
        int layerBit = layer >= 0 && layer < 32 ? 1 << layer : 0;
        var main = Camera.main;
        if (main != null && main.isActiveAndEnabled && (main.cullingMask & layerBit) != 0)
        {
            return main;
        }

        try
        {
            if (HudManager.InstanceExists)
            {
                var uiCamera = HudManager.Instance.UICamera;
                if (uiCamera != null && uiCamera.isActiveAndEnabled && (uiCamera.cullingMask & layerBit) != 0)
                {
                    return uiCamera;
                }
            }
        }
        catch { }

        return main;
    }

    private static string SanitizeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = value.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (Array.IndexOf(invalid, chars[i]) >= 0)
            {
                chars[i] = '_';
            }
        }

        string result = new string(chars).Trim();
        return result.Length == 0 ? "replay" : result;
    }
}
