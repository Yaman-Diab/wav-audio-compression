namespace AudioCompressor.Core.Models;

/// <summary>
/// Holds the raw PCM samples of an audio file together with the format
/// information the codecs need to interpret and later rebuild them.
/// The compression algorithms operate directly on <see cref="Samples"/>.
/// </summary>
public sealed class AudioData
{
    public required short[] Samples { get; init; }
    public required int SampleRate { get; init; }
    public required int Channels { get; init; }
    public required int BitsPerSample { get; init; }

    public int Length => Samples.Length;
}
