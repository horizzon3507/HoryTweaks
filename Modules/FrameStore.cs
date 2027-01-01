using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace HoryTweaks;

// 15 seconds of 1080p RGB would hold over 5 GB in memory. Keep only the current frame in RAM.
internal sealed class FrameStore : IReadOnlyList<Frame>, IDisposable
{
    private readonly FileStream file;
    private readonly List<long> offsets = new();
    internal readonly int Width, Height;
    public int Count => offsets.Count;

    internal FrameStore(string folder, int width, int height)
    {
        (Width, Height) = (width, height);
        Directory.CreateDirectory(folder);
        file = new FileStream(Path.Combine(folder, Path.GetRandomFileName()), FileMode.CreateNew,
            FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose);
    }

    internal void Add(byte[] rgb)
    {
        if (rgb.Length != Width * Height * 3) throw new ArgumentException("Frame size changed");
        offsets.Add(file.Position);
        using var packed = new DeflateStream(file, CompressionLevel.Fastest, true);
        packed.Write(rgb);
    }

    public Frame this[int index]
    {
        get
        {
            file.Position = offsets[index];
            using var packed = new DeflateStream(file, CompressionMode.Decompress, true);
            var rgb = new byte[Width * Height * 3];
            for (int at = 0; at < rgb.Length;)
            {
                int read = packed.Read(rgb, at, rgb.Length - at);
                if (read == 0) throw new EndOfStreamException();
                at += read;
            }
            return new(Width, Height, rgb);
        }
    }

    public IEnumerator<Frame> GetEnumerator()
    {
        for (int i = 0; i < Count; i++) yield return this[i];
    }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public void Dispose() => file.Dispose();
}
