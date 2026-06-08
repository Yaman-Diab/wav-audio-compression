namespace AudioCompressor.Core.Models;

/// <summary>
/// Immutable container holding the metadata extracted from an audio file.
/// Lives in Core and has no dependency on NAudio or the file system.
/// </summary>
public sealed class AudioFileInfo
{
    public required string FileName { get; init; }
    public required long FileSizeBytes { get; init; }
    public required TimeSpan Duration { get; init; }
    public required int SampleRate { get; init; }
    public required int Channels { get; init; }
    public required int BitsPerSample { get; init; }
    public required string Encoding { get; init; }

    /// <summary>
    /// Bit rate in bits per second, derived from the other properties.
    /// bitRate = sampleRate * channels * bitsPerSample
    /// </summary>
    public int BitRate => SampleRate * Channels * BitsPerSample;

    public string FileSizeReadable => FileSizeBytes switch
    {
        < 1024 => $"{FileSizeBytes} B",
        < 1024 * 1024 => $"{FileSizeBytes / 1024.0:F2} KB",
        _ => $"{FileSizeBytes / (1024.0 * 1024.0):F2} MB"
    };
}
