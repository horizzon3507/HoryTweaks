using AmongUs.Data.Player;
using BepInEx.Unity.IL2CPP;
using System;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

//https://github.com/Gurge44/EndlessHostRoles/blob/main/Patches/CredentialsPatch.cs
namespace HoryTweaks
{
    [HarmonyPatch(typeof(VersionShower), nameof(VersionShower.Start))]
    internal static class VersionShowerStartPatch
    {
        private static void Postfix(VersionShower __instance)
        {
            Utils.ClearLeftoverData();
            NormalGameEndChecker.LastWinReason = "";

            var credentials = UnityEngine.Object.Instantiate(__instance.text);
            credentials.text = Main.CredentialsText;
            credentials.alignment = TextAlignmentOptions.Right;
            credentials.transform.position = new Vector3(-4.1f, -2.68f, -2f);
            credentials.fontSize = credentials.fontSizeMax = credentials.fontSizeMin = 2f;

            if (!Main.HasArgumentException) return;
            var error = Object.Instantiate(__instance.text);
            error.name = "ErrorText";
            error.color = Color.red;
            error.alignment = TextAlignmentOptions.Top;
            error.text = "Error: Main_DictionaryError";
            error.enabled = true;
        }
    }

    [HarmonyPatch(typeof(PingTracker), nameof(PingTracker.Update))]
    internal static class PingTrackerUpdatePatch
    {
        private static readonly FrameRate Fps = new();
        private static PingTracker tracker, ignored;
        private static bool showingFps;
        private static double nextRefresh;
        private static bool? inGame;
        private static readonly StringBuilder Buffer = new(256);
        private static (int Ping, string Region, bool Lobby, bool Playing, int Fps) last;
        private static string formatted;

        public static bool Prefix(PingTracker __instance)
        {
            if (tracker != __instance)
            {
                if (ignored == __instance) return false;
                if (__instance.name == "HNSR_SettingsText")
                {
                    ignored = __instance;
                    return false;
                }
                tracker = __instance;
                inGame = null;
                Fps.Reset();
            }

            double now = Time.unscaledTimeAsDouble;
            bool show = Main.ShowFps.Value;
            if (show != showingFps)
            {
                showingFps = show;
                inGame = null;
                Fps.Reset();
            }
            if (!Fps.Due(now)) return false;
            Fps.Sample(show ? Time.frameCount : 0, now);

            var client = AmongUsClient.Instance;
            if (!client) return false;
            bool started = client.IsGameStarted;
            if (started == inGame && now < nextRefresh) return false;
            nextRefresh = now + 1;
            if (client.NetworkMode == NetworkModes.FreePlay)
            {
                tracker.gameObject.SetActive(false);
                return false;
            }

            var text = tracker.text;
            if (started != inGame)
            {
                inGame = started;
                var pos = started ? tracker.gamePos : tracker.lobbyPos;
                pos.y += 0.1f;
                tracker.aspectPosition.DistanceFromEdge = pos;
                text.alignment = TextAlignmentOptions.Center;
            }
            var state = client.GameState;
            string value = Format(client.Ping, Utils.GetRegionName(), state == InnerNet.InnerNetClient.GameStates.Joined,
                state == InnerNet.InnerNetClient.GameStates.Started, Fps.Value);
            if (text.text != value) text.text = value;
            return false;
        }

        private static string Format(int ping, string region, bool lobby, bool playing, int fps)
        {
            var key = (ping, region, lobby, playing, fps);
            if (formatted != null && key == last) return formatted;
            string color = ping switch
            {
                < 30 => "#44dfcc", < 100 => "#7bc690", < 200 => "#f3920e", < 400 => "#ff146e", _ => "#ff4500"
            };
            string separator = playing ? "  -  " : " - ";
            var result = Buffer.Clear();
            if (lobby) result.Append("\r\n");
            result.Append("<size=2.5>").Append(Main.CredentialsText).Append(playing ? separator : "\r\n");
            result.Append($"<color={color}>Ping: {ping}</color>");
            if (!string.IsNullOrEmpty(region)) result.Append(separator).Append(region);
            if (fps > 0)
            {
                string fpsColor = fps switch { < 10 => "#ff0000", < 25 => "#ffeb04", < 50 => "#00ff00", _ => "#00a5ff" };
                result.Append($"{separator}<color={fpsColor}><#00ffffff>FPS: </color>{fps}</color>");
            }
            if (playing) result.Append("\r\n.");
            last = key;
            return formatted = result.Append("</size>").ToString();
        }
    }

    // https://github.com/3X3CODE/MainMenuEnhanced/blob/main/MainMenuEnhanced/VisualPatch.cs
    [HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.Start))]
    public static class MainMenuManagerStartPatch
    {
        private const string Left = "MainUI/AspectScaler/LeftPanel/";
        private const string Repo = "https://github.com/horizzon3507/HoryTweaks";
        private const string Friends = "AccountTab/GameHeader/BarSprite/FriendsButton";
        private const string Request = "AccountManager/" + Friends + "/Highlight/NewRequestActive/";

        private static Transform menuButtons;
        private static bool watchingSize;

        public static void Postfix(MainMenuManager __instance)
        {
            var root = __instance.transform;
            var parent = menuButtons = root.Find(Left + "Main Buttons");
            if (parent && __instance.quitButton)
            {
                CreateButton(__instance, parent, "GitHubButton",
                    new(153, 153, 153, 255), new(209, 209, 209, 255), () => Application.OpenURL(Repo), "GitHub");
                CreateButton(__instance, parent, "LatestButton",
                    new(255, 215, 0, 255), new(255, 255, 30, 255), () => Application.OpenURL(Repo + "/releases/latest"), "Latest");
                CreateButton(__instance, parent, "AnimationsButton",
                    new(139, 0, 0, 255), new(255, 127, 127, 255), () => SceneChanger.ChangeScene("AnimationTestScene"), "Animations");
                PlaceButtons();
                // The Friends button settles after this menu starts, and again after every resize.
                new LateTask(PlaceButtons, 0f, "", TaskScope.Menu);
                if (!watchingSize)
                {
                    ResolutionManager.add_ResolutionChanged((Action<float, int, int, bool>)((_, _, _, _) => new LateTask(PlaceButtons, 0f, "", TaskScope.Menu)));
                    watchingSize = true;
                }
                var play = parent.Find("PlayButton/FontPlacer/Text_TMP");
                if (play)
                {
                    if (play.TryGetComponent<TextTranslatorTMP>(out var translator)) translator.enabled = false;
                    if (play.TryGetComponent<TextMeshPro>(out var text)) text.text = "Start";
                }
            }

            GameObject.Find("BackgroundTexture")?.SetActive(false);
            GameObject.Find(Left + "Main Buttons/Divider")?.SetActive(false);
            GameObject.Find(Left + "Sizer/LOGO-AU")?.SetActive(false);
            GameObject.Find("WindowShine")?.SetActive(false);
            root.Find("MainUI/Tint")?.gameObject.SetActive(false);
            FriendRequestIcons.HideIcons();
            // The top bar rescales these every frame and stops at the first destroyed one, so only hide them.
            GameObject.Find(Request + "Text_TMP")?.SetActive(false);
            GameObject.Find(Request + "Background")?.SetActive(false);
            foreach (string name in new[] { "LeftPanel", "RightPanel", "MaskedBlackScreen" })
            {
                var panel = GameObject.Find(name);
                if (panel && panel.TryGetComponent<SpriteRenderer>(out var renderer)) renderer.enabled = false;
            }
        }

        // Line the row up against the left edge of the Friends button at any aspect ratio.
        private static void PlaceButtons()
        {
            const float gap = 0.12f;
            var parent = menuButtons;
            var friends = AccountManager.InstanceExists ? AccountManager.Instance.transform.Find(Friends) : null;
            if (!parent || !friends) return;
            float edge = friends.position.x - Width(friends.Find("Inactive")) / 2f - gap;
            foreach (string name in new[] { "AnimationsButton", "LatestButton", "GitHubButton" })
            {
                var button = parent.Find(name);
                if (!button) continue;
                float width = Width(button.Find("Inactive"));
                var position = button.position;
                button.position = new Vector3(edge - width / 2f, position.y, position.z);
                edge -= width + gap;
            }
        }

        private static float Width(Transform face) =>
            face && face.TryGetComponent<SpriteRenderer>(out var sprite) ? sprite.size.x * face.lossyScale.x : 0f;

        private static void CreateButton(MainMenuManager menu, Transform parent, string name,
            Color32 normalColor, Color32 hoverColor, Action action, string label)
        {
            if (parent.Find(name)) return;
            var button = Object.Instantiate(menu.quitButton, parent);
            button.name = name;

            button.transform.localPosition = new Vector3(0f, 4.05f, 1f);
            button.transform.localScale = new Vector3(0.8f, 1f, 1f);
            if (button.TryGetComponent<AspectPosition>(out var aspect)) aspect.enabled = false;

            button.OnClick = new();
            button.OnClick.AddListener(action);

            var buttonText = button.transform.Find("FontPlacer/Text_TMP").GetComponent<TMP_Text>();
            Utils.DestroyTranslator(buttonText);
            buttonText.text = label;
            buttonText.fontSize = buttonText.fontSizeMax = buttonText.fontSizeMin = 3.5f;
            buttonText.enableWordWrapping = false;
            buttonText.horizontalAlignment = HorizontalAlignmentOptions.Center;

            var normalSprite = button.inactiveSprites.GetComponent<SpriteRenderer>();
            var hoverSprite = button.activeSprites.GetComponent<SpriteRenderer>();
            normalSprite.color = normalColor;
            hoverSprite.color = hoverColor;

            button.gameObject.SetActive(true);
        }
    }

    [HarmonyPatch]
    internal static class FriendRequestIcons
    {
        private static GameObject inactive, active;

        [HarmonyPatch(typeof(FriendsListButton), nameof(FriendsListButton.OnSceneLoaded)), HarmonyPostfix]
        private static void SceneLoaded()
        {
            inactive = active = null;
            HideIcons();
        }

        [HarmonyPatch(typeof(FriendsListManager), nameof(FriendsListManager.SetFriendButtonColor)), HarmonyPostfix]
        internal static void HideIcons()
        {
            Hide(ref inactive, "NewRequestInactive");
            Hide(ref active, "NewRequest");
        }

        private static void Hide(ref GameObject icon, string name)
        {
            if (!icon) icon = GameObject.Find(name);
            if (icon && icon.activeSelf) icon.SetActive(false);
        }
    }

    [HarmonyPatch(typeof(SignInStatusComponent), nameof(SignInStatusComponent.SetOnline))]
    public static class SignInStatusComponentSetOnlinePatch
    {
        private static void Postfix()
        {
            int pluginCount = IL2CPPChainloader.Instance.Plugins.Count;
            Logger.Info($" {pluginCount} Plugins detected", "PluginCheck");

            if (pluginCount > 1 && !Main.DisableCompatibilityWarning.Value)
            {
                DisconnectPopup.Instance.gameObject.SetActive(true);
                DisconnectPopup.Instance._textArea.enableWordWrapping = false;
                DisconnectPopup.Instance._textArea.text = Translator.Get("pluginWarning");                
            }
        }
    }

    [HarmonyPatch(typeof(PlayerBanData), nameof(PlayerBanData.BanMinutesLeft), MethodType.Getter)]
    public static class PlayerBanDataGetterPatch
    {
        public static void Postfix(PlayerBanData __instance, ref int __result)
        {
            __instance.BanPoints = 0f;
            __result = 0;
        }
    }
}

#if !ANDROID
[HarmonyPatch(typeof(ServerDropdown), nameof(ServerDropdown.FillServerOptions))]
public static class ServerDropdownPatch
{
    public static bool Prefix(ServerDropdown __instance)
    {
        if (SceneManager.GetActiveScene().name == "FindAGame") return true;
        SpriteRenderer bg = __instance.background;
        ServerManager sm = ServerManager.Instance;
        TranslationController tc = TranslationController.Instance;
        var regions = sm.AvailableRegions;
        if (regions == null || regions.Length == 0) return true;
        var args = new Il2CppReferenceArray<Il2CppSystem.Object>(0);
        int totalCols = (regions.Length + 4) / 5;
        int rowLimit = Mathf.Min(regions.Length, 5);

        for (var index = 0; index < regions.Length; index++)
        {
            IRegionInfo ri = regions[index];
            var b = __instance.ButtonPool.Get<ServerListButton>();
            b.transform.localPosition = new Vector3(((index / 5) - ((totalCols - 1) / 2f)) * 3.15f, __instance.y_posButton - (0.5f * (index % 5)), -1f);
            b.Text.text = tc.GetStringWithDefault(ri.TranslateName, ri.Name, args);
            b.Text.ForceMeshUpdate();
            b.Button.OnClick.RemoveAllListeners();
            b.Button.OnClick.AddListener((Action)(() => __instance.ChooseOption(ri)));
            __instance.controllerSelectable.Add(b.Button);
        }

        float h = 1.2f + (0.5f * (rowLimit - 1));
        float w = 4f + 3.15f * (totalCols - 1);
        bg.transform.localPosition = new Vector3(0f, __instance.initialYPos - ((h - 1.2f) / 2f), 0f);
        bg.size = new Vector2(w, h);
        return false;
    }
}
#endif