using HoryTweaks.Core.Video;
using Xunit;

namespace HoryTweaks.Tests.Video;

public class EditorSrtTests
{
    [Fact]
    public void Single_cue_matches_exact_srt_layout()
    {
        string srt = EditorSrt.Build([new EditorCaption(1000, "Vermelho matou Azul")]);

        Assert.Equal(
            "1\r\n" +
            "00:00:01,000 --> 00:00:04,000\r\n" +
            "Vermelho matou Azul\r\n" +
            "\r\n",
            srt);
    }

    [Fact]
    public void Timestamps_format_hours_minutes_seconds_millis()
    {
        Assert.Equal("00:00:00,000", EditorSrt.FormatTimestamp(0));
        Assert.Equal("00:00:01,000", EditorSrt.FormatTimestamp(1000));
        Assert.Equal("00:01:30,500", EditorSrt.FormatTimestamp(90_500));
        Assert.Equal("01:00:00,000", EditorSrt.FormatTimestamp(3_600_000));
        Assert.Equal("02:07:35,042", EditorSrt.FormatTimestamp(7_655_042));
        // Hours past 99 grow rather than wrap — a 100+ hour timeline is absurd but must not corrupt.
        Assert.Equal("100:00:00,000", EditorSrt.FormatTimestamp(360_000_000));
    }

    [Fact]
    public void Numbering_is_sequential_from_one()
    {
        string srt = EditorSrt.Build(
        [
            new EditorCaption(0, "primeiro"),
            new EditorCaption(10_000, "segundo"),
            new EditorCaption(20_000, "terceiro")
        ]);

        Assert.Contains("1\r\n00:00:00,000", srt);
        Assert.Contains("2\r\n00:00:10,000", srt);
        Assert.Contains("3\r\n00:00:20,000", srt);
    }

    [Fact]
    public void Default_duration_is_three_seconds_when_no_neighbor()
    {
        string srt = EditorSrt.Build([new EditorCaption(5_000, "x")]);

        Assert.Contains("00:00:05,000 --> 00:00:08,000", srt);
    }

    [Fact]
    public void Overlapping_neighbor_shortens_previous_cue()
    {
        string srt = EditorSrt.Build(
        [
            new EditorCaption(1_000, "evento A"),
            new EditorCaption(3_000, "evento B")
        ]);

        // A would end at 4000 but B starts at 3000 — A must yield exactly there.
        Assert.Contains("00:00:01,000 --> 00:00:03,000", srt);
        Assert.Contains("00:00:03,000 --> 00:00:06,000", srt);
    }

    [Fact]
    public void No_two_cues_ever_overlap_for_dense_input()
    {
        var rng = new Random(42);
        var captions = new List<EditorCaption>();
        for (int i = 0; i < 200; i++)
            captions.Add(new EditorCaption(i * rng.Next(1, 400), "linha " + i));

        string srt = EditorSrt.Build(captions);

        // Parse the generated file back and verify the invariant directly.
        var blocks = srt.Split("\r\n\r\n", StringSplitOptions.RemoveEmptyEntries);
        long previousEnd = -1;
        foreach (string block in blocks)
        {
            string[] lines = block.Split("\r\n");
            string[] span = lines[1].Split(" --> ");
            long start = ParseTimestampMs(span[0]);
            long end = ParseTimestampMs(span[1]);
            Assert.True(end >= start, $"cue ending before it starts: {lines[1]}");
            Assert.True(start >= previousEnd, $"cue overlaps previous: {lines[1]}");
            previousEnd = end;
        }

        Assert.Equal(200, blocks.Length);
    }

    [Fact]
    public void Unsorted_input_emits_in_time_order()
    {
        string srt = EditorSrt.Build(
        [
            new EditorCaption(9_000, "tarde"),
            new EditorCaption(1_000, "cedo"),
            new EditorCaption(5_000, "meio")
        ]);

        int iCedo = srt.IndexOf("cedo", StringComparison.Ordinal);
        int iMeio = srt.IndexOf("meio", StringComparison.Ordinal);
        int iTarde = srt.IndexOf("tarde", StringComparison.Ordinal);
        Assert.True(iCedo < iMeio && iMeio < iTarde);

        Assert.Contains("1\r\n00:00:01,000", srt);
        Assert.Contains("3\r\n00:00:09,000", srt);
    }

    [Fact]
    public void Same_timestamp_events_merge_into_one_multiline_cue()
    {
        string srt = EditorSrt.Build(
        [
            new EditorCaption(2_000, "kill em Elétrica"),
            new EditorCaption(2_000, "chat: onde?"),
            new EditorCaption(10_000, "depois")
        ]);

        // Two cues total, not three — the same-ms pair shares one.
        Assert.StartsWith("1\r\n00:00:02,000 --> 00:00:05,000\r\nkill em Elétrica\r\nchat: onde?\r\n", srt);
        Assert.Contains("2\r\n00:00:10,000 --> 00:00:13,000\r\ndepois\r\n", srt);
        Assert.DoesNotContain("00:00:02,000 --> 00:00:02,000", srt); // no zero-length casualty
    }

    [Fact]
    public void Same_timestamp_merge_preserves_input_order_within_cue()
    {
        string srt = EditorSrt.Build(
        [
            new EditorCaption(500, "linha 1"),
            new EditorCaption(500, "linha 2"),
            new EditorCaption(500, "linha 3")
        ]);

        int i1 = srt.IndexOf("linha 1", StringComparison.Ordinal);
        int i2 = srt.IndexOf("linha 2", StringComparison.Ordinal);
        int i3 = srt.IndexOf("linha 3", StringComparison.Ordinal);
        Assert.True(i1 < i2 && i2 < i3);
    }

    [Fact]
    public void Blank_and_null_texts_are_dropped()
    {
        string srt = EditorSrt.Build(
        [
            new EditorCaption(0, "   "),
            new EditorCaption(1000, "válido"),
            new EditorCaption(2000, "\n")
        ]);

        Assert.Equal(1, srt.Split("\r\n\r\n", StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Contains("válido", srt);
    }

    [Fact]
    public void Negative_times_clamp_to_zero()
    {
        string srt = EditorSrt.Build([new EditorCaption(-500, "antes do início")]);

        Assert.Contains("00:00:00,000 --> 00:00:03,000", srt);
    }

    [Fact]
    public void Empty_input_produces_empty_output()
    {
        Assert.Equal(string.Empty, EditorSrt.Build([]));
    }

    [Fact]
    public void Uses_comma_decimal_separator_never_period()
    {
        string srt = EditorSrt.Build([new EditorCaption(1_234, "x")]);

        Assert.Contains("00:00:01,234", srt);
        Assert.DoesNotContain("00:00:01.234", srt);
    }

    [Fact]
    public void Embedded_carriage_returns_are_stripped_so_cue_lines_cannot_break_layout()
    {
        string srt = EditorSrt.Build([new EditorCaption(0, "linha\r\ncom quebra")]);

        // The newline survives as an intentional multi-line cue; the CR must not double the endings.
        Assert.DoesNotContain("\r\r", srt);
        Assert.Contains("linha\ncom quebra\r\n", srt);
    }

    private static long ParseTimestampMs(string ts)
    {
        // HH:MM:SS,mmm
        string[] hms = ts.Split(':', ',');
        return long.Parse(hms[0]) * 3_600_000
             + long.Parse(hms[1]) * 60_000
             + long.Parse(hms[2]) * 1000
             + long.Parse(hms[3]);
    }
}
