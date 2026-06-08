using AudioCompressor.Core.Abstractions;
using AudioCompressor.Core.Models;
using System.Diagnostics;

namespace AudioCompressor.Core.Codecs;

/// <summary>
/// Delta Modulation (DM): the simplest differential coder.
/// Each sample is encoded with a SINGLE bit that says whether the signal
/// went up or down by a fixed step. 16 bits/sample become 1 bit/sample,
/// giving a fixed 16:1 ratio on the sample data.
/// </summary>
public sealed class DeltaModulation : IAudioCodec
{
    public string Name => "Delta Modulation";

    public CompressionResult Compress(
        AudioData data,
        CompressionSettings settings,
        IProgress<CompressionProgress>? progress,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        int step = settings.StepSize;
        short[] samples = data.Samples;

        // 1 bit per sample, packed 8 bits to a byte.
        var bits = new bool[samples.Length];
        int predictor = 0; // our running approximation of the signal

        for (int i = 0; i < samples.Length; i++)
        {
            if ((i & 0x3FFF) == 0) // check cancellation/progress every 16384 samples
            {
                cancellationToken.ThrowIfCancellationRequested();
                ReportProgress(progress, i, samples.Length);
            }

            // If the real sample is above our prediction, step up (bit = 1),
            // otherwise step down (bit = 0).
            if (samples[i] >= predictor)
            {
                bits[i] = true;
                predictor += step;
            }
            else
            {
                bits[i] = false;
                predictor -= step;
            }

            predictor = Math.Clamp(predictor, short.MinValue, short.MaxValue);
        }

        byte[] packed = BitPacker.Pack(bits);
        stopwatch.Stop();

        return new CompressionResult
        {
            CompressedData = packed,
            OriginalSizeBytes = samples.Length * 2L, // 2 bytes per short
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
        int step = settings.StepSize;
        bool[] bits = BitPacker.Unpack(compressedData);
        var samples = new short[bits.Length];
        int predictor = 0;

        for (int i = 0; i < bits.Length; i++)
        {
            if ((i & 0x3FFF) == 0)
                cancellationToken.ThrowIfCancellationRequested();

            // Replay the exact same up/down steps the encoder made.
            predictor += bits[i] ? step : -step;
            predictor = Math.Clamp(predictor, short.MinValue, short.MaxValue);
            samples[i] = (short)predictor;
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

    private static void ReportProgress(
        IProgress<CompressionProgress>? progress, int index, int total)
    {
        progress?.Report(new CompressionProgress
        {
            Percent = (int)((index / (double)total) * 100),
            CurrentRatio = 16.0, // DM is always 16:1 on sample data
            SamplesProcessed = index
        });
    }
}
