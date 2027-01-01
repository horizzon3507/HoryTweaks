using HoryTweaks;
using System.IO.Compression;
using System.Text;

internal static class ExportTests
{
    internal static void Run(Action<bool, string> check)
    {
        // Colors on multiples of eight survive the five bit grouping, so decoding must give them back exactly.
        var random = new Random(25);
        var colors = Enumerable.Range(0, 200).Select(i => new byte[] { (byte)(i % 32 * 8), (byte)(i / 32 * 8), (byte)(i * 7 % 32 * 8) }).ToArray();
        Frame Noise(int width, int height) => new(width, height, Enumerable.Range(0, width * height).SelectMany(_ => colors[random.Next(colors.Length)]).ToArray());
        Frame[] frames = [Noise(160, 120), new(160, 120, new byte[160 * 120 * 3]), Noise(160, 120)];

        var gif = new MemoryStream();
        AnimationExport.WriteGif(gif, frames, 20);
        var decoded = Gif(gif.ToArray(), out int delay);
        check(decoded.Count == 3 && delay == 5, "gif frames and delay");
        for (int i = 0; i < 3; i++) check(decoded[i].SequenceEqual(frames[i].Rgb), "gif pixels, long runs and table resets");

        var png = new MemoryStream();
        AnimationExport.WritePng(png, frames[0]);
        var chunks = Chunks(png.ToArray(), check);
        check(chunks.Select(c => c.Type).SequenceEqual(["IHDR", "IDAT", "IEND"]), "png chunks");
        check(Inflate(chunks[1].Data, 160, 120).SequenceEqual(frames[0].Rgb), "png pixels");

        var apng = new MemoryStream();
        AnimationExport.WriteApng(apng, frames, 20);
        chunks = Chunks(apng.ToArray(), check);
        check(chunks.Select(c => c.Type).SequenceEqual(["IHDR", "acTL", "fcTL", "IDAT", "fcTL", "fdAT", "fcTL", "fdAT", "IEND"]), "apng chunks");
        check(chunks.Where(c => c.Type is "fcTL" or "fdAT").Select(c => (int)c.Data[3]).SequenceEqual([0, 1, 2, 3, 4]), "apng sequence");
        check(Inflate(chunks[5].Data[4..], 160, 120).SequenceEqual(frames[1].Rgb), "apng pixels");

        using var store = new FrameStore(Path.GetTempPath(), 2, 2);
        for (int i = 0; i < 60; ++i) store.Add(Enumerable.Repeat((byte)i, 12).ToArray());
        check(store[59].Rgb[0] == 59 && store[2].Rgb[0] == 2, "disk-backed frames support out-of-order reads");
        using var second = new MemoryStream();
        AnimationExport.WriteApng(second, store, 60);
        var delays = Chunks(second.ToArray(), check).Where(c => c.Type == "fcTL").ToArray();
        check(delays.Length == 60 && delays.All(c => c.Data.AsSpan(20, 4).SequenceEqual(new byte[] {0, 1, 0, 60})), "60 frames in one APNG second");
        using var gifSecond = new MemoryStream();
        AnimationExport.WriteGif(gifSecond, store, 60);
        check(Gif(gifSecond.ToArray(), out int step).Count * step == 100, "GIF timing preserves one second");

        using var movie = new MemoryStream();
        byte[] pcm = new byte[48000 * 4];
        random.NextBytes(pcm);
        AnimationExport.WriteAvi(movie, store, 60, pcm, 48000);
        var avi = movie.ToArray();
        int start = avi.AsSpan().IndexOf("movi"u8);
        int index = avi.AsSpan().LastIndexOf("idx1"u8);
        check(start > 0 && index > start && BitConverter.ToInt32(avi, index + 4) == 120 * 16, "AVI interleaves 60 frames with 60 audio blocks");
        var unpacked = new List<byte>();
        for (int entry = index + 8; entry < avi.Length; entry += 16)
        {
            int pos = start + BitConverter.ToInt32(avi, entry + 8);
            int length = BitConverter.ToInt32(avi, entry + 12);
            check(avi.AsSpan(entry, 4).SequenceEqual(avi.AsSpan(pos, 4)) && length == BitConverter.ToInt32(avi, pos + 4), "AVI chunk index");
            if (avi[pos + 1] == '1') unpacked.AddRange(avi[(pos + 8)..(pos + 8 + length)]);
        }
        check(unpacked.SequenceEqual(pcm), "one second of stereo audio survives interleaving");

        var sheet = AnimationExport.Sheet(frames);
        check(sheet.Width == 320 && sheet.Height == 240 && sheet.Rgb.AsSpan(160 * 3, 160 * 3).SequenceEqual(frames[1].Rgb.AsSpan(0, 480)), "sheet grid");

        // Two rows read bottom first: the top of the picture is the second row.
        byte[] screen = [1, 1, 1, 3, 3, 3, 5, 5, 5, 7, 7, 7];
        check(AnimationExport.Shrink(screen, 2, 2, 1).Rgb.SequenceEqual(new byte[] { 5, 5, 5, 7, 7, 7, 1, 1, 1, 3, 3, 3 }), "flip");
        check(AnimationExport.Shrink(screen, 2, 2, 2).Rgb.SequenceEqual(new byte[] { 4, 4, 4 }), "average");
    }

    private static List<(string Type, byte[] Data)> Chunks(byte[] file, Action<bool, string> check)
    {
        var chunks = new List<(string, byte[])>();
        int Big(int at) => file[at] << 24 | file[at + 1] << 16 | file[at + 2] << 8 | file[at + 3];
        for (int at = 8; at < file.Length;)
        {
            int length = Big(at);
            uint crc = uint.MaxValue;
            foreach (byte b in file.AsSpan(at + 4, length + 4))
            {
                crc ^= b;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
            }
            check(~crc == (uint)Big(at + 8 + length), "chunk crc");
            chunks.Add((Encoding.ASCII.GetString(file, at + 4, 4), file[(at + 8)..(at + 8 + length)]));
            at += 12 + length;
        }
        return chunks;
    }

    private static byte[] Inflate(byte[] data, int width, int height)
    {
        using var zlib = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
        var raw = new MemoryStream();
        zlib.CopyTo(raw);
        var rows = raw.ToArray();
        var rgb = new byte[width * height * 3];
        int stride = width * 3;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < stride; x++)
                rgb[y * stride + x] = (byte)(rows[y * (stride + 1) + 1 + x] + (y > 0 ? rgb[(y - 1) * stride + x] : 0));
        return rgb;
    }

    // A decoder written from the GIF89a specification.
    private static List<byte[]> Gif(byte[] file, out int delay)
    {
        delay = 0;
        var frames = new List<byte[]>();
        var palette = file[13..(13 + 768)];
        int at = 13 + 768;
        List<byte> Blocks()
        {
            var data = new List<byte>();
            while (file[at] != 0)
            {
                data.AddRange(file[(at + 1)..(at + 1 + file[at])]);
                at += 1 + file[at];
            }
            at++;
            return data;
        }
        while (file[at] != 0x3B)
        {
            if (file[at] == 0x21)
            {
                if (file[at + 1] == 0xF9) delay = file[at + 4] | file[at + 5] << 8;
                at += 2;
                Blocks();
                continue;
            }
            at += 11;
            var data = Blocks();
            var table = new List<byte[]>();
            var pixels = new List<byte>();
            int size = 9, buffer = 0, bits = 0, next = 0, previous = -1;
            void Reset()
            {
                table = Enumerable.Range(0, 258).Select(i => new[] { (byte)i }).ToList();
                (size, previous) = (9, -1);
            }
            Reset();
            while (true)
            {
                while (bits < size)
                {
                    buffer |= data[next++] << bits;
                    bits += 8;
                }
                int code = buffer & ((1 << size) - 1);
                buffer >>= size;
                bits -= size;
                if (code == 256)
                {
                    Reset();
                    continue;
                }
                if (code == 257) break;
                var entry = code < table.Count ? table[code] : [.. table[previous], table[previous][0]];
                pixels.AddRange(entry);
                if (previous >= 0 && table.Count < 4096)
                {
                    table.Add([.. table[previous], entry[0]]);
                    if (table.Count == 1 << size && size < 12) size++;
                }
                previous = code;
            }
            frames.Add(pixels.SelectMany(p => palette[(p * 3)..(p * 3 + 3)]).ToArray());
        }
        return frames;
    }
}
