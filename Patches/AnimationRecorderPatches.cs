using AmongUs.AnimationTestScene;
using BepInEx.Unity.IL2CPP.Utils;
using System;
using System.IO;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

namespace HoryTweaks;

// Records the next animation the studio's scene plays. The scene hides its own canvas while one is on
// screen, which marks where the recording starts and ends.
internal static partial class AnimationStudio
{
    private const int Fps = 20, MaxFrames = 300, MaxWidth = 640;
    private static readonly List<Frame> frames = new();
    private static bool armed, recording;
    private static TextMeshProUGUI tab, status;
    private static volatile string finished;

    private static string Folder => Path.Combine(BanManager.DataPath, "HT-DATA", "Animations");
    private static ExportFormat Format => (ExportFormat)Math.Clamp(Main.AnimationFormat.Value, 0, 4);

    private static string FormatName(ExportFormat format) => format switch
    {
        ExportFormat.Gif => "GIF",
        ExportFormat.Apng => "APNG",
        ExportFormat.Frames => Translator.Get("studioFrames"),
        ExportFormat.Sheet => Translator.Get("studioSheet"),
        _ => Translator.Get("studioStill")
    };

    private static void ExportRow(Ui ui, Transform root)
    {
        var format = ui.Button(root, "", new(-255f, -195f), new(250f, 40f), () =>
        {
            Main.AnimationFormat.Value = ((int)Format + 1) % 5;
            foreach (var action in refresh) action();
        }, ButtonColor);
        refresh.Add(() => format.text = $"{Translator.Get("studioFormat")}: {FormatName(Format)}");
        ui.Button(root, Translator.Get("studioRecord"), new(35f, -195f), new(310f, 40f), () =>
        {
            armed = true;
            Show(false);
            tab.text = "REC";
        }, Accent);
        ui.Button(root, Translator.Get("studioPhoto"), new(290f, -195f), new(180f, 40f), () =>
        {
            Show(false);
            scene.StartCoroutine(Photo());
        }, ButtonColor);
        status = ui.Text(root, "", new(0f, -240f), new(770f, 30f), 15f);
    }

    private static void Watch(AnimationTestScene current)
    {
        if (finished is { } message)
        {
            finished = null;
            status.text = message;
            Show(true);
        }
        if (armed && !current.canvas.enabled)
        {
            (armed, recording) = (false, true);
            frames.Clear();
            current.StartCoroutine(Record(current));
        }
        else if (recording && (current.canvas.enabled || frames.Count >= MaxFrames))
        {
            recording = false;
            tab.text = "Studio";
            Export(Format, frames.ToArray());
            frames.Clear();
        }
    }

    private static System.Collections.IEnumerator Record(AnimationTestScene current)
    {
        var screen = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
        int factor = Math.Max(1, (Screen.width + MaxWidth - 1) / MaxWidth);
        float next = Time.unscaledTime;
        while (recording && frames.Count < MaxFrames)
        {
            yield return new WaitForEndOfFrame();
            if (!recording || current.canvas.enabled) break;
            if (Time.unscaledTime < next) continue;
            // A late frame fills the slots it missed, so the animation keeps its real speed.
            var frame = Grab(screen, factor);
            for (; next <= Time.unscaledTime && frames.Count < MaxFrames; next += 1f / Fps) frames.Add(frame);
        }
        Object.Destroy(screen);
    }

    private static System.Collections.IEnumerator Photo()
    {
        var button = tab.transform.parent.gameObject;
        button.SetActive(false);
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();
        var screen = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
        var frame = Grab(screen, 1);
        Object.Destroy(screen);
        button.SetActive(true);
        Export(ExportFormat.Still, [frame]);
    }

    private static Frame Grab(Texture2D screen, int factor)
    {
        screen.ReadPixels(new Rect(0, 0, screen.width, screen.height), 0, 0);
        byte[] pixels = screen.GetRawTextureData();
        return AnimationExport.Shrink(pixels, screen.width, screen.height, factor);
    }

    // Encoding takes a moment, so it runs beside the game.
    private static void Export(ExportFormat format, Frame[] recorded)
    {
        status.text = Translator.Get("studioSaving");
        Show(true);
        string folder = Folder, name = $"{DateTime.Now:yyyyMMdd-HHmmss}-{format.ToString().ToLowerInvariant()}";
        Task.Run(() =>
        {
            try
            {
                // The translator circles digits in its arguments to get past the chat filter, so add the path after.
                string file = Path.GetFileName(AnimationExport.Save(folder, name, format, recorded, Fps));
                finished = Translator.Get("studioSaved", "") + "HT-DATA/Animations/" + file;
            }
            catch (Exception error)
            {
                Logger.Exception(error, "AnimationExport");
                finished = Translator.Get("studioFailed", error.Message);
            }
        });
    }
}
