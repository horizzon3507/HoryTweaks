namespace HoryTweaks.Core.MatchHistory.Analysis;

/// <summary>
/// One editor mark over the match: the in-match time, the real-world clock time and a short pt-BR
/// description of what happened. <see cref="WallClockUtc"/> is <c>StartedUtc + TimeMs</c>, the
/// bridge that lets an editor align the match with an external recording made at the same time.
/// </summary>
/// <param name="TimeMs">Time of the event relative to the start of recording.</param>
/// <param name="WallClockUtc">Real-world instant of the event, in UTC.</param>
/// <param name="Text">Short pt-BR description, e.g. "Ana matou Bruno".</param>
internal sealed record Mark(int TimeMs, DateTime WallClockUtc, string Text);
