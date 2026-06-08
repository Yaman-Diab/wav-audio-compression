namespace AudioCompressor.Core.Models;

/// <summary>
/// The output of a compression run: the compressed bytes plus the
/// statistics needed for the post-compression report (requirement 10).
/// </summary>
public sealed class CompressionResult
{
    public required byte[] CompressedData { get; init; }
    public required long OriginalSizeBytes { get; init; }
    public required long CompressedSizeBytes { get; init; }
    public required TimeSpan Elapsed { get; init; }
    public required string AlgorithmName { get; init; }

    /// <summary>Compression ratio, e.g. 4.0 means the output is 4x smaller.</summary>
    public double CompressionRatio =>
        CompressedSizeBytes == 0 ? 0 : (double)OriginalSizeBytes / CompressedSizeBytes;

    /// <summary>Percentage of space saved, e.g. 75 means 75% smaller.</summary>
    public double SpaceSavingPercent =>
        OriginalSizeBytes == 0 ? 0 : (1.0 - (double)CompressedSizeBytes / OriginalSizeBytes) * 100.0;
}
