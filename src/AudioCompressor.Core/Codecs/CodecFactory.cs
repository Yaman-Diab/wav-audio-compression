using AudioCompressor.Core.Abstractions;

namespace AudioCompressor.Core.Codecs;

/// <summary>
/// Factory that returns the right <see cref="IAudioCodec"/> for a given
/// algorithm name. Centralizes object creation so the UI never references a
/// concrete codec class directly (Factory pattern). Adding a new algorithm
/// touches only this one place plus the new codec class.
/// </summary>
public static class CodecFactory
{
    public static IReadOnlyList<string> AvailableAlgorithms { get; } = new[]
    {
        "Delta Modulation",
        "Adaptive Delta Modulation",
        "DPCM"
    };

    public static IAudioCodec Create(string algorithmName) => algorithmName switch
    {
        "Delta Modulation" => new DeltaModulation(),
        "Adaptive Delta Modulation" => new AdaptiveDeltaModulation(),
        "DPCM" => new Dpcm(),
        _ => throw new ArgumentException($"Unknown algorithm: {algorithmName}")
    };
}
