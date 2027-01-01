using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace HoryTweaks;

internal enum ExportFormat { Gif, Apng, Frames, Sheet, Still, Avi }

// Top row first, three bytes per pixel.
internal sealed record Frame(int Width, int Height, byte[] Rgb);

// Writes recorded frames without any game type, so it can run off the main thread.
internal static class AnimationExport
{
    // Returns the file written, or the folder of a frame sequence.
    internal static string Save(string folder, string name, ExportFormat format, IReadOnlyList<Frame> frames, int fps,
        byte[] audio = null, int sampleRate = 0)
    {
        if (frames.Count == 0) throw new InvalidOperationException("Nothing was recorded");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, name);
        if (format == ExportFormat.Frames)
        {
            Directory.CreateDirectory(path);
            for (int i = 0; i < frames.Count; i++) Write(Path.Combine(path, $"frame_{i:000}.png"), s => WritePng(s, frames[i]));
            return path;
        }
        path += format switch { ExportFormat.Gif => ".gif", ExportFormat.Avi => ".avi", _ => ".png" };
        Write(path, stream =>
        {
            if (format == ExportFormat.Gif) WriteGif(stream, frames, fps);
            else if (format == ExportFormat.Apng) WriteApng(stream, frames, fps);
            else if (format == ExportFormat.Avi) WriteAvi(stream, frames, fps, audio, sampleRate);
            else if (format == ExportFormat.Sheet) WritePng(stream, Sheet(frames));
            else WritePng(stream, frames[frames.Count / 2]);
        });
        return path;
    }

    private static void Write(string path, Action<Stream> write)
    {
        using var stream = File.Create(path);
        write(stream);
    }

    // Averages factor x factor blocks. The game reads the screen bottom row first, so this also flips it.
    internal static Frame Shrink(byte[] bottomUp, int width, int height, int factor)
    {
        int w = width / factor, h = height / factor, area = factor * factor;
        var rgb = new byte[w * h * 3];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int r = 0, g = 0, b = 0;
                for (int dy = 0; dy < factor; dy++)
                {
                    int at = ((height - 1 - (y * factor + dy)) * width + x * factor) * 3;
                    for (int dx = 0; dx < factor; dx++, at += 3)
                    {
                        r += bottomUp[at];
                        g += bottomUp[at + 1];
                        b += bottomUp[at + 2];
                    }
                }
                int to = (y * w + x) * 3;
                (rgb[to], rgb[to + 1], rgb[to + 2]) = ((byte)(r / area), (byte)(g / area), (byte)(b / area));
            }
        return new(w, h, rgb);
    }

    internal static Frame Sheet(IReadOnlyList<Frame> frames)
    {
        var first = frames[0];
        int width = first.Width, height = first.Height;
        int columns = (int)Math.Ceiling(Math.Sqrt(frames.Count)), rows = (frames.Count + columns - 1) / columns;
        if ((long)width * columns * height * rows * 3 > 256 * 1024 * 1024)
            throw new InvalidOperationException("Sheet too large. Use a PNG sequence.");
        var rgb = new byte[width * columns * height * rows * 3];
        for (int i = 0; i < frames.Count; i++)
        {
            var frame = frames[i];
            for (int y = 0; y < height; y++)
                Array.Copy(frame.Rgb, y * width * 3, rgb,
                    (((i / columns) * height + y) * width * columns + (i % columns) * width) * 3, width * 3);
        }
        return new(width * columns, height * rows, rgb);
    }

    internal static void WritePng(Stream stream, Frame frame)
    {
        Header(stream, frame);
        Chunk(stream, "IDAT", Compress(frame));
        Chunk(stream, "IEND", []);
    }

    internal static void WriteApng(Stream stream, IReadOnlyList<Frame> frames, int fps)
    {
        Header(stream, frames[0]);
        Chunk(stream, "acTL", [.. Big(frames.Count), .. Big(0)]);
        int sequence = 0;
        for (int i = 0; i < frames.Count; i++)
        {
            var frame = frames[i];
            // Full frame, 1/fps seconds, replacing what was there.
            Chunk(stream, "fcTL", [.. Big(sequence++), .. Big(frame.Width), .. Big(frame.Height), .. Big(0), .. Big(0),
                0, 1, (byte)(fps >> 8), (byte)fps, 0, 0]);
            if (i == 0) Chunk(stream, "IDAT", Compress(frame));
            else Chunk(stream, "fdAT", [.. Big(sequence++), .. Compress(frame)]);
        }
        Chunk(stream, "IEND", []);
    }

    private static void Header(Stream stream, Frame frame)
    {
        stream.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        Chunk(stream, "IHDR", [.. Big(frame.Width), .. Big(frame.Height), 8, 2, 0, 0, 0]);
    }

    private static byte[] Big(int value) => [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];

    // Each row is stored as the difference from the one above, which flat game art compresses well.
    private static byte[] Compress(Frame frame)
    {
        int stride = frame.Width * 3;
        var row = new byte[stride + 1];
        using var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, CompressionLevel.Fastest, true))
            for (int y = 0; y < frame.Height; y++)
            {
                row[0] = 2;
                for (int x = 0; x < stride; x++)
                    row[x + 1] = (byte)(frame.Rgb[y * stride + x] - (y > 0 ? frame.Rgb[(y - 1) * stride + x] : 0));
                zlib.Write(row);
            }
        return packed.ToArray();
    }

    private static readonly uint[] Crc = Enumerable.Range(0, 256).Select(n =>
    {
        uint c = (uint)n;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    private static void Chunk(Stream stream, string type, byte[] data)
    {
        var name = Encoding.ASCII.GetBytes(type);
        uint crc = uint.MaxValue;
        foreach (byte b in name) crc = Crc[(crc ^ b) & 255] ^ (crc >> 8);
        foreach (byte b in data) crc = Crc[(crc ^ b) & 255] ^ (crc >> 8);
        stream.Write(Big(data.Length));
        stream.Write(name);
        stream.Write(data);
        stream.Write(Big((int)~crc));
    }

    // One palette for the whole animation, chosen from the colors it really uses.
    internal static void WriteGif(Stream stream, IReadOnlyList<Frame> frames, int fps)
    {
        var (palette, index) = Quantize(frames);
        var first = frames[0];
        int width = first.Width, height = first.Height;
        void Short(int value) => stream.Write([(byte)value, (byte)(value >> 8)]);
        stream.Write(Encoding.ASCII.GetBytes("GIF89a"));
        Short(width);
        Short(height);
        stream.Write([0xF7, 0, 0]);
        stream.Write(palette);
        // Loop forever.
        stream.Write([0x21, 0xFF, 11, .. Encoding.ASCII.GetBytes("NETSCAPE2.0"), 3, 1, 0, 0, 0]);
        var pixels = new byte[width * height];
        // GIF uses centiseconds. Many players turn 1 cs into 10 cs, so sample at most 50 fps.
        int count = Math.Max(1, (int)Math.Round(frames.Count * Math.Min(50, fps) / (double)fps));
        int TimeAt(int i) => (int)Math.Round(i * 100d * frames.Count / (count * fps));
        for (int n = 0; n < count; n++)
        {
            var frame = frames[n * frames.Count / count];
            stream.Write([0x21, 0xF9, 4, 4]);
            Short(Math.Max(2, TimeAt(n + 1) - TimeAt(n)));
            stream.Write([0, 0, 0x2C]);
            Short(0);
            Short(0);
            Short(width);
            Short(height);
            stream.WriteByte(0);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = index[Key(frame.Rgb, i * 3)];
            Lzw(stream, pixels);
        }
        stream.WriteByte(0x3B);
    }

    // Lossless PNG video with optional interleaved stereo PCM, without an external video encoder.
    internal static void WriteAvi(Stream stream, IReadOnlyList<Frame> frames, int fps, byte[] pcm, int rate)
    {
        using var writer = new BinaryWriter(stream, Encoding.ASCII, true);
        var first = frames[0];
        bool sound = pcm != null && rate > 0;
        int size = first.Width * first.Height * 3;
        var index = new List<(string Id, int Offset, int Size)>();
        void Id(string id) => writer.Write(Encoding.ASCII.GetBytes(id));
        void Ints(params int[] numbers) { foreach (int value in numbers) writer.Write(value); }
        long Begin(string id)
        {
            Id(id);
            writer.Write(0);
            return stream.Position;
        }
        int End(long start)
        {
            long end = stream.Position;
            int length = checked((int)(end - start));
            stream.Position = start - 4;
            writer.Write(length);
            stream.Position = end;
            if ((length & 1) != 0) writer.Write((byte)0);
            return length;
        }
        long riff = Begin("RIFF");
        Id("AVI ");
        long header = Begin("LIST");
        Id("hdrl");
        long main = Begin("avih");
        Ints(1000000 / fps, 0, 0, 0x10, frames.Count, 0, sound ? 2 : 1, size, first.Width, first.Height, 0, 0, 0, 0);
        End(main);
        long video = Begin("LIST");
        Id("strl");
        long vh = Begin("strh");
        Id("vids");
        Id("MPNG");
        Ints(0, 0, 0, 1, fps, 0, frames.Count, size, -1, 0, 0, first.Width | first.Height << 16);
        End(vh);
        long format = Begin("strf");
        Ints(40, first.Width, first.Height, 1 | 24 << 16);
        Id("MPNG");
        Ints(size, 0, 0, 0, 0);
        End(format);
        End(video);
        if (sound)
        {
            long audio = Begin("LIST");
            Id("strl");
            long ah = Begin("strh");
            Id("auds");
            Ints(0, 0, 0, 0, 4, rate * 4, 0, pcm.Length / 4, rate * 4 / fps, -1, 4, 0, 0);
            End(ah);
            long wave = Begin("strf");
            Ints(1 | 2 << 16, rate, rate * 4, 4 | 16 << 16);
            End(wave);
            End(audio);
        }
        End(header);
        long movie = Begin("LIST");
        Id("movi");
        for (int i = 0; i < frames.Count; i++)
        {
            long image = Begin("00dc");
            WritePng(stream, frames[i]);
            index.Add(("00dc", checked((int)(image - 8 - movie)), End(image)));
            if (!sound) continue;
            int start = i * rate / fps * 4, end = (i + 1) * rate / fps * 4;
            long samples = Begin("01wb");
            writer.Write(pcm, start, end - start);
            index.Add(("01wb", checked((int)(samples - 8 - movie)), End(samples)));
        }
        End(movie);
        long idx = Begin("idx1");
        foreach (var entry in index)
        {
            Id(entry.Id);
            Ints(0x10, entry.Offset, entry.Size);
        }
        End(idx);
        End(riff);
    }

    // Colors are grouped by the top five bits of each channel.
    private static int Key(byte[] rgb, int at) => (rgb[at] >> 3) << 10 | (rgb[at + 1] >> 3) << 5 | rgb[at + 2] >> 3;

    // Median cut over a histogram of those groups.
    private static (byte[] Palette, byte[] Index) Quantize(IReadOnlyList<Frame> frames)
    {
        var count = new long[32768];
        var sum = new long[32768 * 3];
        foreach (var frame in frames)
            for (int at = 0; at < frame.Rgb.Length; at += 3)
            {
                int key = Key(frame.Rgb, at);
                count[key]++;
                for (int c = 0; c < 3; c++) sum[key * 3 + c] += frame.Rgb[at + c];
            }
        static int Channel(int key, int c) => key >> (10 - 5 * c) & 31;
        var boxes = new List<List<int>> { Enumerable.Range(0, count.Length).Where(k => count[k] > 0).ToList() };
        while (boxes.Count < 256)
        {
            int best = -1, channel = 0;
            long score = 0;
            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].Count < 2) continue;
                long weight = 0;
                foreach (int key in boxes[i]) weight += count[key];
                for (int c = 0; c < 3; c++)
                {
                    int low = 31, high = 0;
                    foreach (int key in boxes[i])
                    {
                        low = Math.Min(low, Channel(key, c));
                        high = Math.Max(high, Channel(key, c));
                    }
                    if ((high - low) * weight > score) (best, channel, score) = (i, c, (high - low) * weight);
                }
            }
            if (best < 0) break;
            var box = boxes[best];
            box.Sort((a, b) => Channel(a, channel).CompareTo(Channel(b, channel)));
            long half = box.Sum(k => count[k]) / 2, seen = 0;
            int cut = 0;
            while (cut < box.Count - 1 && seen < half) seen += count[box[cut++]];
            cut = Math.Clamp(cut, 1, box.Count - 1);
            boxes.Add(box.GetRange(cut, box.Count - cut));
            box.RemoveRange(cut, box.Count - cut);
        }

        var palette = new byte[256 * 3];
        var index = new byte[32768];
        for (int i = 0; i < boxes.Count; i++)
        {
            long total = 0, r = 0, g = 0, b = 0;
            foreach (int key in boxes[i])
            {
                index[key] = (byte)i;
                total += count[key];
                r += sum[key * 3];
                g += sum[key * 3 + 1];
                b += sum[key * 3 + 2];
            }
            if (total > 0) (palette[i * 3], palette[i * 3 + 1], palette[i * 3 + 2]) = ((byte)(r / total), (byte)(g / total), (byte)(b / total));
        }
        return (palette, index);
    }

    private static void Lzw(Stream stream, byte[] pixels)
    {
        const int Clear = 256, End = 257;
        var block = new byte[255];
        int filled = 0, bits = 0, size = 9, next = End + 1;
        uint buffer = 0;
        void Flush()
        {
            if (filled == 0) return;
            stream.WriteByte((byte)filled);
            stream.Write(block, 0, filled);
            filled = 0;
        }
        void Push(byte value)
        {
            block[filled++] = value;
            if (filled == 255) Flush();
        }
        void Emit(int code)
        {
            buffer |= (uint)code << bits;
            for (bits += size; bits >= 8; bits -= 8, buffer >>= 8) Push((byte)buffer);
        }

        stream.WriteByte(8);
        var table = new Dictionary<int, int>(4096);
        Emit(Clear);
        int prefix = pixels[0];
        for (int i = 1; i < pixels.Length; i++)
        {
            int key = prefix << 8 | pixels[i];
            if (table.TryGetValue(key, out int code))
            {
                prefix = code;
                continue;
            }
            Emit(prefix);
            if (next < 4096)
            {
                table[key] = next++;
                if (next > 1 << size && size < 12) size++;
            }
            else
            {
                Emit(Clear);
                table.Clear();
                (size, next) = (9, End + 1);
            }
            prefix = pixels[i];
        }
        Emit(prefix);
        Emit(End);
        if (bits > 0) Push((byte)buffer);
        Flush();
        stream.WriteByte(0);
    }
}
