using AudioCompressor.Core.Abstractions;
using AudioCompressor.Core.Models;
using System.Diagnostics;

namespace AudioCompressor.Core.Codecs;

/// <summary>
/// Differential Pulse Code Modulation (DPCM): predicts each sample from the
/// previous reconstructed sample, then quantizes the prediction ERROR using
/// a configurable number of bits (2..8). More bits = higher quality, lower
/// ratio. Unlike DM/ADM it stores a multi-bit error, not a single direction.
/// </summary>
public sealed class Dpcm : IAudioCodec
{
    public string Name => "DPCM";

    public CompressionResult Compress(
        AudioData data,
        CompressionSettings settings,
        IProgress<CompressionProgress>? progress,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        short[] samples = data.Samples;
        int bits = settings.QuantizationBits;

        int levels = 1 << bits;          // e.g. 4 bits -> 16 levels
        int half = levels / 2;           // signed range: -half .. half-1
        int quantStep = (2 * short.MaxValue) / levels; // size of one level

        var codes = new int[samples.Length];
        int predictor = 0;

        for (int i = 0; i < samples.Length; i++)
        {
            if ((i & 0x3FFF) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report(new CompressionProgress
                {
                    Percent = (int)((i / (double)samples.Length) * 100),
                    CurrentRatio = 16.0 / bits,
                    SamplesProcessed = i
                });
            }

            int error = samples[i] - predictor;

            // Quantize the error to a signed level index, then clamp into range.
            int level = (int)Math.Round((double)error / quantStep);
            level = Math.Clamp(level, -half, half - 1);

            // Store as an unsigned code (shift by half) so it fits in `bits` bits.
            codes[i] = level + half;

            // Reconstruct exactly as the decoder will, so both stay in sync.
            int dequantized = level * quantStep;
            predictor = Math.Clamp(predictor + dequantized, short.MinValue, short.MaxValue);
        }

        byte[] packed = BitPacker.PackValues(codes, bits);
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
        int bits = settings.QuantizationBits;
        int levels = 1 << bits;
        int half = levels / 2;
        int quantStep = (2 * short.MaxValue) / levels;

        // We packed exactly (compressedData length in bits) / bits codes.
        int count = (compressedData.Length * 8) / bits;
        int[] codes = BitPacker.UnpackValues(compressedData, bits, count);

        var samples = new short[count];
        int predictor = 0;

        for (int i = 0; i < count; i++)
        {
            if ((i & 0x3FFF) == 0)
                cancellationToken.ThrowIfCancellationRequested();

            int level = codes[i] - half;        // undo the unsigned shift
            int dequantized = level * quantStep;
            predictor = Math.Clamp(predictor + dequantized, short.MinValue, short.MaxValue);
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
}
