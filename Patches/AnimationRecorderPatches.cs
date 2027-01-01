using AmongUs.AnimationTestScene;
using BepInEx.Unity.IL2CPP.Utils;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

namespace HoryTweaks;

// The game hides the canvas during a cutscene. Player and Pets instead render a single live view.
internal static partial class AnimationStudio
{
    private const int Fps = 60;
    private static bool recording, playing, hidden, renderingAudio;
    private static float previousDelta;
    private static int previousRate, sampleRate;
    private static Texture2D screen;
    private static RenderTexture closeup;
    private static FrameStore frames;
    private static byte[] rgb;
    private static MemoryStream sound;
    private static TextMeshProUGUI status;
    private static Task<string> saving;
    private static ExportFormat output;
    private static int seconds = 2;
    private static float deadline;

    private static string Folder => Path.Combine(BanManager.DataPath, "HT-DATA", "Animations");
    private static ExportFormat Format => (ExportFormat)Math.Clamp(Main.AnimationFormat.Value, 0, (int)ExportFormat.Avi);

    private static string FormatName(ExportFormat format) => format switch
    {
        ExportFormat.Gif => "GIF",
        ExportFormat.Apng => "APNG",
        ExportFormat.Avi => "AVI",
        ExportFormat.Frames => Translator.Get("studioFrames"),
        ExportFormat.Sheet => Translator.Get("studioSheet"),
        _ => Translator.Get("studioStill")
    };

    private static void ExportBar(Ui ui, Transform root)
    {
        var format = ui.Button(root, "", new(-525f, -257f), new(202f, 38f), () =>
        {
            Main.AnimationFormat.Value = ((int)Format + 1) % ((int)ExportFormat.Avi + 1);
            Redraw();
        }, ButtonColor);
        var audio = ui.Button(root, "", new(-315f, -257f), new(202f, 38f), () =>
        {
            Main.AnimationSound.Value = !(Format == ExportFormat.Avi && Main.AnimationSound.Value);
            if (Main.AnimationSound.Value) Main.AnimationFormat.Value = (int)ExportFormat.Avi;
            Redraw();
        }, ButtonColor);
        audio.transform.parent.name = "HT.Sound";
        var quality = ui.Text(root, "", new(-105f, -257f), new(198f, 38f), 17f);
        refresh.Add(() =>
        {
            format.text = FormatName(Format);
            audio.text = Translator.Get("studioAudio") + (Format == ExportFormat.Avi && Main.AnimationSound.Value ? ": ON" : ": OFF");
            quality.text = Format switch { ExportFormat.Gif => "GIF / 50 FPS", ExportFormat.Still => "PNG", _ => "60 FPS" };
        });
        if (Live)
        {
            var length = ui.Button(root, "", new(80f, -257f), new(146f, 38f), () =>
            {
                seconds = seconds % 5 + 1;
                Redraw();
            }, ButtonColor);
            refresh.Add(() => length.text = $"{seconds} s");
        }
        else ui.Button(root, Translator.Get("studioPlay"), new(80f, -257f), new(146f, 38f), () => Play(false), ButtonColor);
        ui.Button(root, Translator.Get("studioPhoto"), new(254f, -257f), new(180f, 38f), () => Play(true, true), ButtonColor);
        var record = ui.Button(root, Translator.Get("studioExport"), new(490f, -257f), new(270f, 38f), () => Play(true), Accent);
        record.transform.parent.name = "HT.Export";
        status = ui.Text(root, "", new(0f, -296f), new(1240f, 32f), 16f);
        if (saving != null) status.text = Translator.Get("studioSaving");
    }

    private static void Play(bool record, bool photo = false)
    {
        if (playing || recording || saving != null || choice >= clips.Count) return;
        Type(Field.None);
        if (Live && !view)
        {
            status.text = Translator.Get("studioNoView");
            return;
        }
        status.text = "";
        hidden = false;
        playing = true;
        deadline = Time.realtimeSinceStartup + 5f;
        try
        {
            if (record)
            {
                output = photo ? ExportFormat.Still : Format;
                previousDelta = Time.captureDeltaTime;
                previousRate = Application.targetFrameRate;
                recording = true;
                Time.captureFramerate = Fps;
                Application.targetFrameRate = Fps;
                int height = Screen.height, width = Live ? height : Screen.width;
                frames = new FrameStore(Folder, width, height);
                rgb = new byte[width * height * 3];
                screen = new Texture2D(width, height, TextureFormat.RGB24, false);
                if (Live) closeup = new RenderTexture(width, height, 16);
                if (output == ExportFormat.Avi && Main.AnimationSound.Value)
                {
                    sampleRate = AudioSettings.outputSampleRate;
                    if (sampleRate <= 0 || AudioSettings.speakerMode != AudioSpeakerMode.Stereo || !AudioRenderer.Start())
                        throw new InvalidOperationException("Stereo audio unavailable");
                    renderingAudio = true;
                    sound = new MemoryStream();
                }
                status.text = "REC";
            }
            if (!Live) clips[choice].Play();
            if (record) scene.StartCoroutine(Record(frames));
        }
        catch (Exception error) { Stop(error); }
    }

    private static void Watch(AnimationTestScene current)
    {
        if (saving is { IsCompleted: true } done)
        {
            saving = null;
            if (status) status.text = done.IsFaulted ? Translator.Get("studioFailed", done.Exception.GetBaseException().Message)
                : Translator.Get("studioSaved", "") + "HT-DATA/Animations/" + Path.GetFileName(done.Result);
        }
        if (!playing || Live) return;
        if (!current.canvas.enabled) hidden = true;
        else if (hidden) Stop();
        else if (Time.realtimeSinceStartup > deadline) Stop(new TimeoutException("Animation did not start"));
    }

    // Scene changes can stop coroutines without advancing the iterator again.
    [HarmonyPatch(typeof(ModManager), nameof(ModManager.LateUpdate)), HarmonyPostfix]
    private static void CheckScene()
    {
        if (scene || !playing && !picture) return;
        if (playing) Stop(new OperationCanceledException());
        if (picture) Object.Destroy(picture);
    }

    private static void Stop(Exception error = null)
    {
        playing = false;
        if (recording)
        {
            recording = false;
            Time.captureDeltaTime = previousDelta;
            Application.targetFrameRate = previousRate;
            if (renderingAudio) AudioRenderer.Stop();
            renderingAudio = false;
            if (screen) Object.Destroy(screen);
            if (closeup) Object.Destroy(closeup);
            rgb = null;
            var captured = frames;
            frames = null;
            var pcm = sound?.ToArray();
            sound?.Dispose();
            sound = null;
            if (error == null && captured != null) Export(output, captured, pcm);
            else captured?.Dispose();
        }
        if (error == null || error is OperationCanceledException) return;
        Logger.Exception(error, "AnimationStudio");
        if (status) status.text = Translator.Get("studioFailed", error.Message);
    }

    private static System.Collections.IEnumerator Record(FrameStore session)
    {
        var end = new WaitForEndOfFrame();
        int limit = Live ? output == ExportFormat.Still ? 1 : seconds * Fps : 15 * Fps;
        while (session == frames)
        {
            yield return end;
            if (session != frames) yield break;
            if (!Live && scene.canvas.enabled) continue;
            hidden = true;
            try
            {
                Grab();
                if (renderingAudio) GrabAudio();
                if (session.Count >= limit) Stop();
            }
            catch (Exception error) { Stop(error); }
        }
    }

    private static void Grab()
    {
        if (!Live && (Screen.width != frames.Width || Screen.height != frames.Height))
            throw new InvalidOperationException("Screen size changed");
        var active = RenderTexture.active;
        try
        {
            if (Live) RenderView();
            screen.ReadPixels(new Rect(0, 0, frames.Width, frames.Height), 0, 0, false);
        }
        finally { RenderTexture.active = active; }
        // Copy whole scanlines, flipping Unity's bottom-up RGB without allocating a second texture.
        var pixels = screen.GetWritableImageData(0);
        int stride = frames.Width * 3;
        for (int y = 0; y < frames.Height; y++)
            Marshal.Copy(pixels + y * stride, rgb, (frames.Height - 1 - y) * stride, stride);
        frames.Add(rgb);
    }

    private static void RenderView()
    {
        if (!view) throw new InvalidOperationException(Translator.Get("studioNoView"));
        var position = view.localPosition;
        var camera = stageCamera.transform.localPosition;
        float size = stageCamera.orthographicSize;
        try
        {
            view.localPosition = new(30f, 0f, 0f);
            stageCamera.transform.localPosition = new(30f, 0f, -20f);
            stageCamera.orthographicSize = mode == Mode.Player ? 2.4f : 1.5f;
            stageCamera.targetTexture = closeup;
            stageCamera.Render();
            RenderTexture.active = closeup;
        }
        finally
        {
            stageCamera.targetTexture = picture;
            stageCamera.transform.localPosition = camera;
            stageCamera.orthographicSize = size;
            view.localPosition = position;
        }
    }

    private static unsafe void GrabAudio()
    {
        int count = AudioRenderer.GetSampleCountForCaptureFrame() * 2;
        if (count <= 0 || count > sampleRate * 2) throw new InvalidOperationException("Audio unavailable");
        var samples = new float[count];
        fixed (float* data = samples)
            if (!AudioRenderer.Internal_AudioRenderer_Render(data, count)) throw new IOException("Audio capture failed");
        foreach (float sample in samples)
        {
            short pcm = (short)(Math.Clamp(sample, -1f, 1f) * short.MaxValue);
            sound.WriteByte((byte)pcm);
            sound.WriteByte((byte)(pcm >> 8));
        }
    }

    private static void Export(ExportFormat format, FrameStore recorded, byte[] pcm)
    {
        int rate = sampleRate;
        if (pcm != null) Array.Resize(ref pcm, recorded.Count * rate / Fps * 4);
        status.text = Translator.Get("studioSaving");
        string folder = Folder, name = $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{mode}-{format}";
        saving = Task.Run(() =>
        {
            using (recorded) return AnimationExport.Save(folder, name, format, recorded, Fps, pcm, rate);
        });
    }
}
