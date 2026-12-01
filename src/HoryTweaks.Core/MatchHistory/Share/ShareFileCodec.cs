using System.IO.Compression;
using System.Text;

namespace HoryTweaks.Core.MatchHistory.Share;

/// <summary>
/// Reads and writes <c>.htshare</c> files: the lightweight, messenger-friendly sibling of the
/// <c>.htmatch</c> format. The payload is exactly the gzip-compressed JSON document produced by
/// <see cref="MatchRecordCodec"/> — so every record version the codec reads (v1 through v3) is
/// readable here too — preceded by an eight-byte ASCII magic header. The header is what lets the
/// studio tell a share file apart from a plain recording without sniffing compressed bytes, and it
/// is deliberately short because these files travel over chat apps where every kilobyte is felt.
/// </summary>
internal static class ShareFileCodec
{
    /// <summary>
    /// The file extension including the dot, for save dialogs and file filters.
    /// </summary>
    internal const string Extension = ".htshare";

    /// <summary>
    /// ASCII bytes of the magic header. Public within the assembly so tests and future tooling can
    /// recognize the format without re-encoding it.
    /// </summary>
    internal static readonly byte[] Header = Encoding.ASCII.GetBytes("HTSHARE1");

    /// <summary>
    /// Encodes a record as a share file: magic header followed by the codec document compressed
    /// as tightly as gzip manages without changing the payload contract. The document is first
    /// produced by <see cref="MatchRecordCodec.Encode"/> and then recompressed because the codec
    /// owns the JSON layout and must keep owning it — duplicating the document shape here would
    /// fork the format. <see cref="CompressionLevel.SmallestSize"/> is a size hint rather than a
    /// guarantee, and on long repetitive position blobs it can lose to the codec's original
    /// <see cref="CompressionLevel.Optimal"/> stream; both inflate to the same bytes, so the
    /// smaller gzip stream is the one written. Recompression costs a fraction of a second once per
    /// share and the output can never be larger than the recording codec's equivalent payload.
    /// Privacy is the caller's responsibility: pass the record through
    /// <see cref="MatchAnonymizer.Anonymize"/> first when names or chat must not leave the machine.
    /// </summary>
    internal static byte[] Write(MatchRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        byte[] optimal = MatchRecordCodec.Encode(record);
        byte[] json = Inflate(optimal);
        byte[] smallest = Deflate(json, CompressionLevel.SmallestSize);
        byte[] payload = smallest.Length < optimal.Length ? smallest : optimal;

        var output = new byte[Header.Length + payload.Length];
        Buffer.BlockCopy(Header, 0, output, 0, Header.Length);
        Buffer.BlockCopy(payload, 0, output, Header.Length, payload.Length);
        return output;
    }

    /// <summary>
    /// Determines whether <paramref name="data"/> starts with the share-file magic. This is a
    /// header check only; the payload may still be corrupt, which <see cref="Read"/> reports as
    /// <c>null</c>.
    /// </summary>
    internal static bool IsShareFile(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (data.Length < Header.Length)
            return false;

        for (int i = 0; i < Header.Length; i++)
        {
            if (data[i] != Header[i])
                return false;
        }

        return true;
    }

    /// <summary>
    /// Decodes a share file. Returns <c>null</c> when the header is missing or the payload is not a
    /// readable record — corrupt or unsupported data must never throw into the share UI, matching
    /// the codec's own contract. When <paramref name="includeFrames"/> is false the heavy position
    /// and camera blobs are skipped, same as in <see cref="MatchRecordCodec.Decode"/>.
    /// </summary>
    internal static MatchRecord? Read(byte[] data, bool includeFrames = true)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (!IsShareFile(data))
            return null;

        return MatchRecordCodec.Decode(data[Header.Length..], includeFrames);
    }

    private static byte[] Inflate(byte[] gzipData)
    {
        using var input = new MemoryStream(gzipData, writable: false);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        gzip.CopyTo(output);
        return output.ToArray();
    }

    private static byte[] Deflate(byte[] json, CompressionLevel level)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, level, leaveOpen: true))
        {
            gzip.Write(json, 0, json.Length);
        }

        return output.ToArray();
    }
}
