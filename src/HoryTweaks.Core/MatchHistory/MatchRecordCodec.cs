using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HoryTweaks.Core.MatchHistory;

/// <summary>
/// Serializes match records to a gzip-compressed JSON document. Player positions and camera samples
/// are packed into quantized little-endian binary blobs (Base64 in the JSON) so a long match stays small.
/// </summary>
internal static class MatchRecordCodec
{
    /// <summary>
    /// The current file format version. Version 1 files (no player cosmetics) and version 2 files
    /// (no pet/nameplate cosmetics, event text, setup, map data or camera samples) are still accepted;
    /// anything newer or older is rejected.
    /// </summary>
    internal const int FormatVersion = 3;

    private const float CoordinateScale = 100f;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Encodes a match record as gzip-compressed UTF-8 JSON.
    /// </summary>
    internal static byte[] Encode(MatchRecord record)
    {
        var document = new MatchRecordDocument
        {
            Version = FormatVersion,
            StartedUtc = record.StartedUtc,
            DurationMs = record.DurationMs,
            MapId = record.MapId,
            MapScale = record.MapScale,
            MapFlipX = record.MapFlipX,
            HideAndSeek = record.HideAndSeek,
            GameOverReason = record.GameOverReason,
            LocalWon = record.LocalWon,
            Players = [.. record.Players.Select(MatchPlayerDocument.From)],
            Events = [.. record.Events.Select(MatchEventDocument.From)],
            Frames = Convert.ToBase64String(EncodeFrames(record.Frames)),
            Setup = record.Setup == null ? null : MatchSetupDocument.From(record.Setup),
            CameraSamples = Convert.ToBase64String(EncodeCameraSamples(record.CameraSamples ?? Array.Empty<MatchCameraSample>())),
            MapData = record.MapData == null ? null : MatchMapDataDocument.From(record.MapData)
        };

        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            JsonSerializer.Serialize(gzip, document, SerializerOptions);
        }

        return output.ToArray();
    }

    /// <summary>
    /// Decodes a match record. Returns <c>null</c> for corrupt data or an unsupported version.
    /// When <paramref name="includeFrames"/> is false the heavy position and camera blobs are skipped
    /// and <see cref="MatchRecord.Frames"/> and <see cref="MatchRecord.CameraSamples"/> are empty.
    /// </summary>
    internal static MatchRecord? Decode(byte[] data, bool includeFrames)
    {
        try
        {
            MatchRecordDocument? document;
            using (var input = new MemoryStream(data, writable: false))
            using (var gzip = new GZipStream(input, CompressionMode.Decompress))
            {
                document = JsonSerializer.Deserialize<MatchRecordDocument>(gzip, SerializerOptions);
            }

            if (document == null || document.Version < 1 || document.Version > FormatVersion || document.Players == null || document.Events == null)
                return null;

            IReadOnlyList<MatchFrame> frames = includeFrames
                ? DecodeFrames(Convert.FromBase64String(document.Frames ?? string.Empty))
                : [];
            IReadOnlyList<MatchCameraSample> cameraSamples = includeFrames
                ? DecodeCameraSamples(Convert.FromBase64String(document.CameraSamples ?? string.Empty))
                : [];

            return new MatchRecord(
                document.StartedUtc,
                document.DurationMs,
                document.MapId,
                document.MapScale,
                document.MapFlipX,
                document.HideAndSeek,
                document.GameOverReason,
                document.LocalWon,
                document.Players.Select(player => player.ToPlayer()).ToList(),
                document.Events.Select(matchEvent => matchEvent.ToEvent()).ToList(),
                frames,
                document.Setup?.ToSetup(),
                cameraSamples,
                document.MapData?.ToMapData());
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or FormatException or EndOfStreamException or ArgumentException)
        {
            return null;
        }
    }

    private static byte[] EncodeFrames(IReadOnlyList<MatchFrame> frames)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            foreach (var frame in frames)
            {
                int count = Math.Min(frame.Positions.Count, byte.MaxValue);
                writer.Write(frame.TimeMs);
                writer.Write((byte)count);
                for (int i = 0; i < count; i++)
                {
                    var position = frame.Positions[i];
                    writer.Write(position.PlayerId);
                    writer.Write(Quantize(position.X));
                    writer.Write(Quantize(position.Y));
                    writer.Write((byte)position.Flags);
                }
            }
        }

        return stream.ToArray();
    }

    private static List<MatchFrame> DecodeFrames(byte[] blob)
    {
        var frames = new List<MatchFrame>();
        using var reader = new BinaryReader(new MemoryStream(blob, writable: false));
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            int timeMs = reader.ReadInt32();
            int count = reader.ReadByte();
            var positions = new MatchPosition[count];
            for (int i = 0; i < count; i++)
            {
                byte playerId = reader.ReadByte();
                float x = reader.ReadInt16() / CoordinateScale;
                float y = reader.ReadInt16() / CoordinateScale;
                var flags = (MatchPositionFlags)reader.ReadByte();
                positions[i] = new MatchPosition(playerId, x, y, flags);
            }

            frames.Add(new MatchFrame(timeMs, positions));
        }

        return frames;
    }

    /// <summary>
    /// Packs each camera sample as a fixed-width record: int32 time, then x, y and size as int16
    /// centi-units. The fixed width keeps truncation detectable without storing a sample count.
    /// </summary>
    private static byte[] EncodeCameraSamples(IReadOnlyList<MatchCameraSample> samples)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            foreach (var sample in samples)
            {
                writer.Write(sample.TimeMs);
                writer.Write(Quantize(sample.X));
                writer.Write(Quantize(sample.Y));
                writer.Write(Quantize(sample.Size));
            }
        }

        return stream.ToArray();
    }

    private static List<MatchCameraSample> DecodeCameraSamples(byte[] blob)
    {
        var samples = new List<MatchCameraSample>();
        using var reader = new BinaryReader(new MemoryStream(blob, writable: false));
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            int timeMs = reader.ReadInt32();
            float x = reader.ReadInt16() / CoordinateScale;
            float y = reader.ReadInt16() / CoordinateScale;
            float size = reader.ReadInt16() / CoordinateScale;
            samples.Add(new MatchCameraSample(timeMs, x, y, size));
        }

        return samples;
    }

    private static short Quantize(float value)
    {
        return (short)Math.Clamp(Math.Round(value * CoordinateScale), short.MinValue, short.MaxValue);
    }

    private sealed class MatchRecordDocument
    {
        [JsonPropertyName("v")]
        public int Version { get; set; }

        [JsonPropertyName("startedUtc")]
        public DateTime StartedUtc { get; set; }

        [JsonPropertyName("durationMs")]
        public int DurationMs { get; set; }

        [JsonPropertyName("mapId")]
        public byte MapId { get; set; }

        [JsonPropertyName("mapScale")]
        public float MapScale { get; set; }

        [JsonPropertyName("mapFlipX")]
        public bool MapFlipX { get; set; }

        [JsonPropertyName("hideAndSeek")]
        public bool HideAndSeek { get; set; }

        [JsonPropertyName("gameOverReason")]
        public int GameOverReason { get; set; }

        [JsonPropertyName("localWon")]
        public bool LocalWon { get; set; }

        [JsonPropertyName("players")]
        public List<MatchPlayerDocument>? Players { get; set; }

        [JsonPropertyName("events")]
        public List<MatchEventDocument>? Events { get; set; }

        [JsonPropertyName("frames")]
        public string? Frames { get; set; }

        [JsonPropertyName("setup")]
        public MatchSetupDocument? Setup { get; set; }

        [JsonPropertyName("cameraSamples")]
        public string? CameraSamples { get; set; }

        [JsonPropertyName("mapData")]
        public MatchMapDataDocument? MapData { get; set; }
    }

    /// <summary>
    /// Serialized shape of a <see cref="MatchPlayer"/>. Properties stay nullable so records written
    /// before each cosmetic field existed deserialize cleanly; <see cref="ToPlayer"/> coalesces.
    /// </summary>
    private sealed class MatchPlayerDocument
    {
        public byte Id { get; set; }
        public string? Name { get; set; }
        public int ColorId { get; set; }
        public int RoleType { get; set; }
        public bool IsImpostor { get; set; }
        public bool Won { get; set; }
        public bool IsLocal { get; set; }
        public MatchPlayerState FinalState { get; set; }
        public int Kills { get; set; }
        public int TasksDone { get; set; }
        public int TasksTotal { get; set; }
        public string? HatId { get; set; }
        public string? SkinId { get; set; }
        public string? VisorId { get; set; }
        public string? PetId { get; set; }
        public string? NamePlateId { get; set; }

        internal static MatchPlayerDocument From(MatchPlayer player)
        {
            return new MatchPlayerDocument
            {
                Id = player.Id,
                Name = player.Name,
                ColorId = player.ColorId,
                RoleType = player.RoleType,
                IsImpostor = player.IsImpostor,
                Won = player.Won,
                IsLocal = player.IsLocal,
                FinalState = player.FinalState,
                Kills = player.Kills,
                TasksDone = player.TasksDone,
                TasksTotal = player.TasksTotal,
                HatId = player.HatId,
                SkinId = player.SkinId,
                VisorId = player.VisorId,
                PetId = player.PetId,
                NamePlateId = player.NamePlateId
            };
        }

        internal MatchPlayer ToPlayer()
        {
            return new MatchPlayer(
                Id,
                Name ?? "",
                ColorId,
                RoleType,
                IsImpostor,
                Won,
                IsLocal,
                FinalState,
                Kills,
                TasksDone,
                TasksTotal,
                HatId ?? "",
                SkinId ?? "",
                VisorId ?? "",
                PetId ?? "",
                NamePlateId ?? "");
        }
    }

    /// <summary>
    /// Serialized shape of a <see cref="MatchEvent"/>. A null <see cref="Text"/> is omitted so events
    /// without a text payload stay the same size as version 2 events.
    /// </summary>
    private sealed class MatchEventDocument
    {
        public int TimeMs { get; set; }
        public MatchEventKind Kind { get; set; }
        public byte Actor { get; set; }
        public byte Target { get; set; }
        public int Value { get; set; }
        public float X { get; set; }
        public float Y { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Text { get; set; }

        internal static MatchEventDocument From(MatchEvent matchEvent)
        {
            return new MatchEventDocument
            {
                TimeMs = matchEvent.TimeMs,
                Kind = matchEvent.Kind,
                Actor = matchEvent.Actor,
                Target = matchEvent.Target,
                Value = matchEvent.Value,
                X = matchEvent.X,
                Y = matchEvent.Y,
                Text = matchEvent.Text
            };
        }

        internal MatchEvent ToEvent()
        {
            return new MatchEvent(TimeMs, Kind, Actor, Target, Value, X, Y, Text);
        }
    }

    /// <summary>
    /// Serialized shape of a <see cref="MatchSetup"/>. Kept separate from the runtime record so the
    /// stored format stays stable if interpretation-only fields are added to the model later.
    /// </summary>
    private sealed class MatchSetupDocument
    {
        public float CrewmateVision { get; set; }
        public float ImpostorVision { get; set; }
        public float PlayerSpeed { get; set; }
        public float KillCooldown { get; set; }
        public int ImpostorCount { get; set; }
        public bool ConfirmEjects { get; set; }
        public bool AnonymousVotes { get; set; }
        public int CommonTasks { get; set; }
        public int LongTasks { get; set; }
        public int ShortTasks { get; set; }

        internal static MatchSetupDocument From(MatchSetup setup)
        {
            return new MatchSetupDocument
            {
                CrewmateVision = setup.CrewmateVision,
                ImpostorVision = setup.ImpostorVision,
                PlayerSpeed = setup.PlayerSpeed,
                KillCooldown = setup.KillCooldown,
                ImpostorCount = setup.ImpostorCount,
                ConfirmEjects = setup.ConfirmEjects,
                AnonymousVotes = setup.AnonymousVotes,
                CommonTasks = setup.CommonTasks,
                LongTasks = setup.LongTasks,
                ShortTasks = setup.ShortTasks
            };
        }

        internal MatchSetup ToSetup()
        {
            return new MatchSetup(
                CrewmateVision,
                ImpostorVision,
                PlayerSpeed,
                KillCooldown,
                ImpostorCount,
                ConfirmEjects,
                AnonymousVotes,
                CommonTasks,
                LongTasks,
                ShortTasks);
        }
    }

    /// <summary>
    /// Serialized shape of a <see cref="MatchMapData"/>. Missing room or task lists decode as empty
    /// rather than making the whole replay unreadable.
    /// </summary>
    private sealed class MatchMapDataDocument
    {
        public List<MatchRoomDataDocument>? Rooms { get; set; }
        public List<MatchTaskDataDocument>? Tasks { get; set; }

        internal static MatchMapDataDocument From(MatchMapData mapData)
        {
            return new MatchMapDataDocument
            {
                Rooms = [.. mapData.Rooms.Select(MatchRoomDataDocument.From)],
                Tasks = [.. mapData.Tasks.Select(MatchTaskDataDocument.From)]
            };
        }

        internal MatchMapData ToMapData()
        {
            var rooms = Rooms?.Select(room => room.ToRoomData()).ToList() ?? new List<MatchRoomData>();
            var tasks = Tasks?.Select(task => task.ToTaskData()).ToList() ?? new List<MatchTaskData>();
            return new MatchMapData(rooms, tasks);
        }
    }

    private sealed class MatchRoomDataDocument
    {
        public string? Id { get; set; }
        public List<float>? Polygon { get; set; }

        internal static MatchRoomDataDocument From(MatchRoomData room)
        {
            return new MatchRoomDataDocument
            {
                Id = room.Id,
                Polygon = [.. room.Polygon]
            };
        }

        internal MatchRoomData ToRoomData()
        {
            return new MatchRoomData(Id ?? "", Polygon ?? new List<float>());
        }
    }

    private sealed class MatchTaskDataDocument
    {
        public string? TaskType { get; set; }
        public float X { get; set; }
        public float Y { get; set; }

        internal static MatchTaskDataDocument From(MatchTaskData task)
        {
            return new MatchTaskDataDocument
            {
                TaskType = task.TaskType,
                X = task.X,
                Y = task.Y
            };
        }

        internal MatchTaskData ToTaskData()
        {
            return new MatchTaskData(TaskType ?? "", X, Y);
        }
    }
}
