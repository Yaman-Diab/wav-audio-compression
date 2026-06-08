namespace AudioCompressor.Core.Models;

/// <summary>
/// User-configurable settings that control a compression run.
/// Passed from the UI to a codec before compression starts.
/// </summary>
public sealed class CompressionSettings
{
    /// <summary>
    /// Step size for Delta Modulation and the starting step for ADM.
    /// Larger step = follows fast changes better but adds noise on flat signals.
    /// </summary>
    public int StepSize { get; init; } = 200;

    /// <summary>
    /// Number of bits used to encode each error sample in DPCM (2..8).
    /// More bits = better quality but lower compression ratio.
    /// </summary>
    public int QuantizationBits { get; init; } = 4;

    /// <summary>Optional down-sampling factor (1 = keep original rate).</summary>
    public int DownsampleFactor { get; init; } = 1;
}
