namespace HoryTweaks.Features.VideoExport;

/// <summary>
/// Streaming video encoder backend fed deterministic BGRA frames rendered offscreen by the replay studio.
/// Unlike the legacy real-time capture interface, frames arrive in exact output order and spacing.
/// </summary>
internal interface IReplayVideoEncoder : IDisposable
{
    /// <summary>Human-readable backend name used in progress and logs.</summary>
    string BackendName { get; }

    /// <summary>
    /// Encodes one tightly packed bottom-up or top-down BGRA frame after the caller has applied the
    /// platform-required vertical orientation. Returns false when the backend failed irrecoverably.
    /// </summary>
    bool WriteBgraFrame(byte[] bgraBuffer, int length);

    /// <summary>Flushes the encoder and finalizes the temporary output file.</summary>
    bool Finish();

    /// <summary>Cancels encoding and removes any partial temporary output.</summary>
    void Abort();
}
