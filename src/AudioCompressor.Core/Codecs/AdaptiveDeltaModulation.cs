using AudioCompressor.Core.Abstractions;
using AudioCompressor.Core.Models;
using System.Diagnostics;

namespace AudioCompressor.Core.Codecs;

/// <summary>
/// Adaptive Delta Modulation (ADM): Delta Modulation whose step size grows
/// when the signal keeps moving the same direction (fixes slope overload)
/// and shrinks when it oscillates (fixes granular noise). Still 1 bit/sample,
/// so the same 16:1 ratio as DM, but noticeably better quality.
/// </summary>
public sealed class AdaptiveDeltaModulation : IAudioCodec
{
    private const int MinStep = 16;
    private const int MaxStep = 4096;

    public string Name => "Adaptive Delta Modulation";

    public CompressionResult Compress(
        AudioData data,
        CompressionSettings settings,
        IProgress<CompressionProgress>? progress,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        short[] samples = data.Samples;
        var bits = new bool[samples.Length];

        int predictor = 0;
        int step = settings.StepSize;
        bool previousDirection = true;

        for (int i = 0; i < samples.Length; i++)
        {
            if ((i & 0x3FFF) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report(new CompressionProgress
                {
                    Percent = (int)((i / (double)samples.Length) * 100),
                    CurrentRatio = 16.0,
                    SamplesProcessed = i
                });
            }

            bool up = samples[i] >= predictor;
            bits[i] = up;

            // Adapt the step BEFORE moving: same direction => grow, flip => shrink.
            if (up == previousDirection)
                step = Math.Min(step * 2, MaxStep);
            else
                step = Math.Max(step / 2, MinStep);

            predictor += up ? step : -step;
            predictor = Math.Clamp(predictor, short.MinValue, short.MaxValue);
            previousDirection = up;
        }

        byte[] packed = BitPacker.Pack(bits);
        stopwatch.Stop();

        return new CompressionResult
        {
            CompressedData = packed,
            OriginalSizeBytes = samples.Length * 2L,
            CompressedSizeBytes = packed.Length,
            Elapsed = stopwatch.Elapsed,
            AlgorithmName = Name
        };
    }

    public AudioData Decompress(
        byte[] compressedData,
        CompressionSettings settings,
        CancellationToken cancellationToken)
    {
        bool[] bits = BitPacker.Unpack(compressedData);
        var samples = new short[bits.Length];

        int predictor = 0;
        int step = settings.StepSize;
        bool previousDirection = true;

        for (int i = 0; i < bits.Length; i++)
        {
            if ((i & 0x3FFF) == 0)
                cancellationToken.ThrowIfCancellationRequested();

            bool up = bits[i];

            // Replay the SAME adaptation rule the encoder used.
            if (up == previousDirection)
                step = Math.Min(step * 2, MaxStep);
            else
                step = Math.Max(step / 2, MinStep);

            predictor += up ? step : -step;
            predictor = Math.Clamp(predictor, short.MinValue, short.MaxValue);
            samples[i] = (short)predictor;
            previousDirection = up;
        }

        return new AudioData
        {
            Samples = samples,
            SampleRate = settings.DownsampleFactor > 0
                ? 44100 / settings.DownsampleFactor
                : 44100,
            Channels = 1,
            BitsPerSample = 16
        };
    }
}
