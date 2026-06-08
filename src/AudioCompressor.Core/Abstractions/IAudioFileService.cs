using AudioCompressor.Core.Models;

namespace AudioCompressor.Core.Abstractions;

/// <summary>
/// Contract for reading audio metadata and samples from disk, and writing
/// samples back. Declared in Core so that Core depends only on this
/// abstraction, never on a concrete library such as NAudio.
/// </summary>
public interface IAudioFileService
{
    /// <summary>Reads only the metadata (cheap, no full decode of samples needed for display).</summary>
    AudioFileInfo ReadInfo(string filePath);

    /// <summary>Reads the full PCM sample data for compression.</summary>
    AudioData ReadSamples(string filePath);

    /// <summary>Writes PCM samples back to a .wav file on disk.</summary>
    void WriteSamples(string filePath, AudioData data);
}
