using System.Text.Json;
using System.Text.Json.Serialization;

namespace HoryTweaks.Core.MatchHistory.Scene;

/// <summary>
/// Serializes a <see cref="MatchScene"/> to the plain-JSON sidecar that sits next to a replay as
/// <c>&lt;name&gt;.scene.json</c>. The file is intentionally uncompressed and stringly typed:
/// unlike the replay blob itself, a scene is small, inspectable and meant to survive hand-editing,
/// so enums travel as camelCase names rather than fragile integers.
/// </summary>
/// <remarks>
/// Decode tolerance follows the forward-compatibility contract of the sidecar: unknown JSON
/// properties are ignored (a newer writer may add fields), missing point fields fall back to
/// inert defaults (a hand-edited file may omit them), but a file written by a newer format
/// <see cref="FormatVersion"/>, a violated model invariant or an unknown enum name all reject as
/// <c>null</c> — guessing at intent would produce a camera no one authored.
/// </remarks>
internal static class MatchSceneCodec
{
    /// <summary>The current sidecar format version. Anything newer is rejected on decode.</summary>
    internal const int FormatVersion = 1;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        WriteIndented = true
    };

    /// <summary>
    /// Encodes a scene as UTF-8 JSON text, indented for diffing and hand-editing.
    /// </summary>
    internal static string Encode(MatchScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);

        var document = new MatchSceneDocument
        {
            Version = FormatVersion,
            Points = [.. scene.Points.Select(ScenePointDocument.From)]
        };

        return JsonSerializer.Serialize(document, SerializerOptions);
    }

    /// <summary>
    /// Decodes a scene from sidecar JSON. Returns <c>null</c> for malformed JSON, a format version
    /// newer than <see cref="FormatVersion"/>, or content that violates the model invariants
    /// (non-positive zoom or speed, unordered points). Unknown properties are ignored and absent
    /// point fields take inert defaults, so a partially hand-written file still loads.
    /// </summary>
    internal static MatchScene? Decode(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        try
        {
            var document = JsonSerializer.Deserialize<MatchSceneDocument>(json, SerializerOptions);
            if (document == null)
                return null;

            // A missing version belongs to a hand-written or hand-trimmed file and reads as the
            // first format; only a version actually written by the future is a reason to refuse.
            if (document.Version is > FormatVersion or < 0)
                return null;

            var points = new List<ScenePoint>();
            if (document.Points != null)
            {
                foreach (var pointDocument in document.Points)
                {
                    if (pointDocument == null || !pointDocument.TryToPoint(out var point))
                        return null;

                    points.Add(point);
                }
            }

            return new MatchScene(points);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
        {
            // ArgumentException covers the model validation the constructor enforces (unordered or
            // invalid points); InvalidOperationException covers the enum converter rejecting a name.
            return null;
        }
    }

    /// <summary>
    /// Serialized shape of the sidecar root. Kept apart from the runtime model so the stored format
    /// stays stable when interpretation-only members are added to the model later.
    /// </summary>
    private sealed class MatchSceneDocument
    {
        [JsonPropertyName("version")]
        public int Version { get; set; }

        [JsonPropertyName("points")]
        public List<ScenePointDocument?>? Points { get; set; }
    }

    /// <summary>
    /// Serialized shape of one <see cref="ScenePoint"/>. Every scalar is nullable so a missing field
    /// decodes as absent rather than as a misleading zero — zoom and speed in particular must default
    /// to 1, never to the invalid zero a bare float would produce.
    /// </summary>
    private sealed class ScenePointDocument
    {
        [JsonPropertyName("timeMs")]
        public int? TimeMs { get; set; }

        [JsonPropertyName("kind")]
        public ScenePointKind? Kind { get; set; }

        [JsonPropertyName("x")]
        public float? X { get; set; }

        [JsonPropertyName("y")]
        public float? Y { get; set; }

        [JsonPropertyName("zoom")]
        public float? Zoom { get; set; }

        [JsonPropertyName("followPlayerId")]
        public byte? FollowPlayerId { get; set; }

        [JsonPropertyName("speed")]
        public float? Speed { get; set; }

        [JsonPropertyName("easing")]
        public SceneEasing? Easing { get; set; }

        [JsonPropertyName("auto")]
        public bool? Auto { get; set; }

        internal static ScenePointDocument From(ScenePoint point)
        {
            return new ScenePointDocument
            {
                TimeMs = point.TimeMs,
                Kind = point.Kind,
                X = point.X,
                Y = point.Y,
                Zoom = point.Zoom,
                FollowPlayerId = point.FollowPlayerId,
                Speed = point.Speed,
                Easing = point.Easing,
                Auto = point.Auto
            };
        }

        internal bool TryToPoint(out ScenePoint point)
        {
            point = null!;
            if (!Enum.IsDefined(Kind ?? ScenePointKind.CameraPosition) || !Enum.IsDefined(Easing ?? SceneEasing.Linear))
                return false;

            try
            {
                point = new ScenePoint(
                    TimeMs ?? 0,
                    Kind ?? ScenePointKind.CameraPosition,
                    X ?? 0f,
                    Y ?? 0f,
                    Zoom ?? 1f,
                    FollowPlayerId ?? MatchIds.Unknown,
                    Speed ?? 1f,
                    Easing ?? SceneEasing.Linear,
                    Auto ?? false);
                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }
    }
}
