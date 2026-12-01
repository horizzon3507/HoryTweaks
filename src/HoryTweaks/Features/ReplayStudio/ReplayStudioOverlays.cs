using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Features.ClientOptions;
using HoryTweaks.Generated;
using TMPro;
using UnityEngine;

namespace HoryTweaks.Features.ReplayStudio;

/// <summary>
/// Fixed HUD overlays of the replay studio. They live outside the camera rig on purpose: panning or
/// zooming the map must never move the scoreboard, killfeed or chat feed that interprets it.
/// </summary>
internal sealed class ReplayStudioOverlays
{
    private const int FeedLines = 4;
    private const int KillfeedTtlMs = 5_000;
    private const int ChatTtlMs = 6_000;
    private const float FeedWidth = 1.72f;
    private const float FeedLineHeight = 0.21f;
    private const float FeedStepY = 0.22f;
    private const float ScoreWidth = 3.65f;
    private const float ScoreHeight = 0.27f;

    private static readonly Color BackdropColor = new(0f, 0f, 0f, 0.48f);
    private static readonly Color FeedBackdropColor = new(0f, 0f, 0f, 0.32f);

    private readonly TextMeshPro?[] killfeedText = new TextMeshPro?[FeedLines];
    private readonly TextMeshPro?[] chatText = new TextMeshPro?[FeedLines];
    private readonly SpriteRenderer?[] killfeedBackdrops = new SpriteRenderer?[FeedLines];
    private readonly SpriteRenderer?[] chatBackdrops = new SpriteRenderer?[FeedLines];
    private readonly int[] killfeedIndices = new int[FeedLines];
    private readonly int[] killfeedTextIndices = new int[FeedLines];
    private readonly int[] killfeedFadeSteps = new int[FeedLines];
    private readonly int[] chatIndices = new int[FeedLines];
    private readonly int[] chatTextIndices = new int[FeedLines];
    private readonly int[] chatFadeSteps = new int[FeedLines];
    private readonly int[] scanBuffer = new int[FeedLines];

    private TextMeshPro? scoreboard;
    private Func<byte, string>? playerName;
    private int scoreSecond = -1;
    private int scoreAlive = -1;
    private int scoreAliveTotal = -1;
    private int scoreTasksDone = -1;
    private int scoreTasksTotal = -1;

    internal ReplayStudioOverlays()
    {
        ResetFeedArrays();
    }

    private void ResetFeedArrays()
    {
        for (int i = 0; i < FeedLines; i++)
        {
            killfeedIndices[i] = -1;
            killfeedTextIndices[i] = -1;
            killfeedFadeSteps[i] = -1;
            chatIndices[i] = -1;
            chatTextIndices[i] = -1;
            chatFadeSteps[i] = -1;
        }
    }

    /// <summary>
    /// Creates the overlay texts inside the fixed panel. Text sorting is raised above the vision
    /// darkening layer; otherwise player vision would obscure the interface needed to control it.
    /// </summary>
    internal void Build(
        Transform parent,
        ToggleButtonBehaviour template,
        float panelWidth,
        float panelHeight,
        int layer,
        int sortingLayerId,
        int sortingOrder,
        Func<byte, string> playerNameFormatter)
    {
        playerName = playerNameFormatter;
        float topY = panelHeight * 0.5f - 0.14f;

        CreateBackdrop(parent, "ScoreBackdrop", new Vector3(0f, topY, 0f), new Vector2(ScoreWidth, ScoreHeight), BackdropColor, layer, sortingLayerId, sortingOrder);
        scoreboard = CreateText(parent, template, "Scoreboard", new Vector3(0f, topY, -0.01f), new Vector2(ScoreWidth, ScoreHeight), 0.46f, TextAlignmentOptions.Center, sortingLayerId, sortingOrder + 5);

        float rightX = panelWidth * 0.5f - FeedWidth * 0.5f - 0.08f;
        float leftX = -panelWidth * 0.5f + FeedWidth * 0.5f + 0.08f;
        float feedTop = panelHeight * 0.5f - 0.48f;

        for (int i = 0; i < FeedLines; i++)
        {
            float y = feedTop - i * FeedStepY;
            killfeedBackdrops[i] = CreateBackdrop(parent, $"KillBackdrop{i}", new Vector3(rightX, y, 0f), new Vector2(FeedWidth, FeedLineHeight), FeedBackdropColor, layer, sortingLayerId, sortingOrder);
            killfeedText[i] = CreateText(parent, template, $"Killfeed{i}", new Vector3(rightX, y, -0.01f), new Vector2(FeedWidth - 0.08f, FeedLineHeight), 0.42f, TextAlignmentOptions.Right, sortingLayerId, sortingOrder + 5);

            chatBackdrops[i] = CreateBackdrop(parent, $"ChatBackdrop{i}", new Vector3(leftX, y, 0f), new Vector2(FeedWidth, FeedLineHeight), FeedBackdropColor, layer, sortingLayerId, sortingOrder);
            chatText[i] = CreateText(parent, template, $"Chat{i}", new Vector3(leftX, y, -0.01f), new Vector2(FeedWidth - 0.08f, FeedLineHeight), 0.42f, TextAlignmentOptions.Left, sortingLayerId, sortingOrder + 5);
        }

        HideAllLines();
    }

    /// <summary>
    /// Updates all fixed overlays. Scanning walks backwards only until each feed's time-to-live is
    /// exceeded, so the per-frame cost depends on recent events rather than on the length of the match.
    /// </summary>
    internal void Update(
        IReadOnlyList<MatchEvent> events,
        int lastEvent,
        int now,
        int alive,
        int aliveTotal,
        int tasksDone,
        int tasksTotal)
    {
        UpdateScoreboard(now, alive, aliveTotal, tasksDone, tasksTotal);
        UpdateKillfeed(events, lastEvent, now);
        UpdateChat(events, lastEvent, now);
    }

    private void UpdateScoreboard(int now, int alive, int aliveTotal, int tasksDone, int tasksTotal)
    {
        int second = Math.Max(now, 0) / 1000;
        if (scoreboard == null
            || (second == scoreSecond && alive == scoreAlive && aliveTotal == scoreAliveTotal
                && tasksDone == scoreTasksDone && tasksTotal == scoreTasksTotal))
        {
            return;
        }

        scoreSecond = second;
        scoreAlive = alive;
        scoreAliveTotal = aliveTotal;
        scoreTasksDone = tasksDone;
        scoreTasksTotal = tasksTotal;

        scoreboard.text = $"{TranslationStrings.Alive.LocalizedString} {alive}/{aliveTotal} · {TranslationStrings.Tasks.LocalizedString} {tasksDone}/{tasksTotal} · {FormatTime(now)}";
    }

    private void UpdateKillfeed(IReadOnlyList<MatchEvent> events, int lastEvent, int now)
    {
        int found = 0;
        for (int i = lastEvent; i >= 0 && found < FeedLines; i--)
        {
            var matchEvent = events[i];
            if (matchEvent.TimeMs + KillfeedTtlMs < now)
                break;

            if (!IsKillfeedEvent(matchEvent))
                continue;

            scanBuffer[found++] = i;
        }

        for (int line = 0; line < FeedLines; line++)
        {
            int eventIndex = line < found ? scanBuffer[line] : -1;
            int fadeStep = -1;
            if (eventIndex >= 0)
            {
                int age = Math.Max(0, now - events[eventIndex].TimeMs);
                fadeStep = Mathf.Clamp(Mathf.RoundToInt((KillfeedTtlMs - age) * 24f / KillfeedTtlMs), 1, 24);
            }

            if (killfeedIndices[line] == eventIndex && killfeedFadeSteps[line] == fadeStep)
                continue;

            killfeedIndices[line] = eventIndex;
            killfeedFadeSteps[line] = fadeStep;
            bool active = eventIndex >= 0;
            SetLineActive(killfeedText[line], killfeedBackdrops[line], active);
            if (!active)
                continue;

            if (killfeedTextIndices[line] != eventIndex)
            {
                killfeedTextIndices[line] = eventIndex;
                if (killfeedText[line] != null)
                {
                    killfeedText[line]!.text = FormatKillfeed(events[eventIndex]);
                }
            }

            SetLineAlpha(killfeedText[line], fadeStep / 24f);
        }
    }

    private void UpdateChat(IReadOnlyList<MatchEvent> events, int lastEvent, int now)
    {
        int found = 0;
        for (int i = lastEvent; i >= 0 && found < FeedLines; i--)
        {
            var matchEvent = events[i];
            if (matchEvent.TimeMs + ChatTtlMs < now)
                break;

            if (matchEvent.Kind != MatchEventKind.ChatMessage || string.IsNullOrEmpty(matchEvent.Text))
                continue;

            scanBuffer[found++] = i;
        }

        for (int line = 0; line < FeedLines; line++)
        {
            int eventIndex = line < found ? scanBuffer[line] : -1;
            int fadeStep = -1;
            if (eventIndex >= 0)
            {
                int age = Math.Max(0, now - events[eventIndex].TimeMs);
                fadeStep = Mathf.Clamp(Mathf.RoundToInt((ChatTtlMs - age) * 24f / ChatTtlMs), 1, 24);
            }

            if (chatIndices[line] == eventIndex && chatFadeSteps[line] == fadeStep)
                continue;

            chatIndices[line] = eventIndex;
            chatFadeSteps[line] = fadeStep;
            bool active = eventIndex >= 0;
            SetLineActive(chatText[line], chatBackdrops[line], active);
            if (!active)
                continue;

            if (chatTextIndices[line] != eventIndex)
            {
                chatTextIndices[line] = eventIndex;
                if (chatText[line] != null)
                {
                    chatText[line]!.text = FormatChat(events[eventIndex]);
                }
            }

            SetLineAlpha(chatText[line], fadeStep / 24f);
        }
    }

    private static bool IsKillfeedEvent(MatchEvent matchEvent)
    {
        return matchEvent.Kind == MatchEventKind.Kill
            || (matchEvent.Kind == MatchEventKind.MeetingResult && matchEvent.Target != MatchIds.Unknown);
    }

    private string FormatKillfeed(MatchEvent matchEvent)
    {
        if (playerName == null)
            return string.Empty;

        if (matchEvent.Kind == MatchEventKind.MeetingResult)
        {
            return TranslationStrings.MatchHistory_Event_Ejected.Format(playerName(matchEvent.Target));
        }

        // The skull glyph is deliberately language-neutral; the compact killfeed carries no words to translate.
        return $"{playerName(matchEvent.Actor)} <color=#ff6666>☠</color> {playerName(matchEvent.Target)}";
    }

    private string FormatChat(MatchEvent matchEvent)
    {
        if (playerName == null)
            return string.Empty;

        return TranslationStrings.ReplayStudio_EventChat.Format(playerName(matchEvent.Actor), EscapeRichText(matchEvent.Text ?? string.Empty));
    }

    private static string EscapeRichText(string value)
    {
        // Chat is user-controlled. TMP treats angle brackets as markup, so neutralize them instead
        // of letting a recorded message recolor or close tags in the replay HUD.
        return value.Replace('<', '‹').Replace('>', '›');
    }

    private static void SetLineActive(TextMeshPro? text, SpriteRenderer? backdrop, bool active)
    {
        if (text != null && text.gameObject.activeSelf != active)
        {
            text.gameObject.SetActive(active);
        }

        if (backdrop != null && backdrop.gameObject.activeSelf != active)
        {
            backdrop.gameObject.SetActive(active);
        }
    }

    private static void SetLineAlpha(TextMeshPro? text, float alpha)
    {
        if (text == null)
            return;

        var color = text.color;
        color.a = Mathf.Clamp01(alpha);
        text.color = color;
    }

    private void HideAllLines()
    {
        for (int i = 0; i < FeedLines; i++)
        {
            SetLineActive(killfeedText[i], killfeedBackdrops[i], false);
            SetLineActive(chatText[i], chatBackdrops[i], false);
        }
    }

    private static TextMeshPro? CreateText(
        Transform parent,
        ToggleButtonBehaviour template,
        string name,
        Vector3 position,
        Vector2 size,
        float fontScale,
        TextAlignmentOptions alignment,
        int sortingLayerId,
        int sortingOrder)
    {
        var text = OptionsPageWidgets.CreateText(parent, template, name, position, size, fontScale, alignment);
        if (text == null)
            return null;

        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        var renderer = text.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder;
        }

        return text;
    }

    private static SpriteRenderer CreateBackdrop(Transform parent, string name, Vector3 position, Vector2 size, Color color, int layer, int sortingLayerId, int sortingOrder)
    {
        var go = new GameObject(name)
        {
            layer = layer
        };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = ReplayStudioSprites.Square();
        renderer.color = color;
        renderer.maskInteraction = SpriteMaskInteraction.None;
        renderer.sortingLayerID = sortingLayerId;
        renderer.sortingOrder = sortingOrder;
        return renderer;
    }

    private static string FormatTime(int ms)
    {
        int seconds = Math.Max(ms, 0) / 1000;
        return $"{seconds / 60:00}:{seconds % 60:00}";
    }
}
