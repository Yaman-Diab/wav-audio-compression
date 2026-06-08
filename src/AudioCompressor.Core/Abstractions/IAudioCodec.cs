using AudioCompressor.Core.Models;

namespace AudioCompressor.Core.Abstractions;

/// <summary>
/// Reports compression progress (0..100) back to the UI for the
/// real-time progress bar (requirement 7).
/// </summary>
public sealed class CompressionProgress
{
    public required int Percent { get; init; }
    public required double CurrentRatio { get; init; }
    public required long SamplesProcessed { get; init; }
}

/// <summary>
/// The contract every compression algorithm implements. The UI talks to
/// this interface only — it never depends on a specific algorithm. Adding a
/// new algorithm means adding one class, with zero changes elsewhere
/// (Open/Closed Principle).
/// </summary>
public interface IAudioCodec
{
    /// <summary>Human-readable name shown in the UI and report.</summary>
    string Name { get; }

    /// <summary>
    /// Compresses raw samples into a byte stream.
    /// </summary>
    /// <param name="data">The raw PCM samples to compress.</param>
    /// <param name="settings">User-chosen parameters (step size, bits, etc.).</param>
    /// <param name="progress">Optional callback for live progress reporting.</param>
    /// <param name="cancellationToken">Allows the user to cancel mid-run (requirement 8).</param>
    CompressionResult Compress(
        AudioData data,
        CompressionSettings settings,
        IProgress<CompressionProgress>? progress,
        CancellationToken cancellationToken);

    /// <summary>
    /// Reverses compression, reconstructing PCM samples (requirement 5).
    /// </summary>
    AudioData Decompress(
        byte[] compressedData,
        CompressionSettings settings,
        CancellationToken cancellationToken);
}
