namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// One YouTube chapter of the match: a timestamp and a short pt-BR title. <see cref="StartMs"/>
/// is the real event time relative to the start of recording — the YouTube-mandated forcing of
/// the first chapter to 00:00 happens only in <see cref="ChapterAnalysis.FormatChapters"/>, so
/// consumers that jump to a chapter still land on the actual moment.
/// </summary>
internal sealed record Chapter(int StartMs, string Title);
