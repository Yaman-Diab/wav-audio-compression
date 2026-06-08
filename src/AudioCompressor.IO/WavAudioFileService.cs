using AudioCompressor.Core.Abstractions;
using AudioCompressor.Core.Models;
using NAudio.Wave;

namespace AudioCompressor.IO;

/// <summary>
/// Concrete implementation of <see cref="IAudioFileService"/> backed by NAudio.
/// This is the ONLY place in the solution that knows NAudio exists.
/// </summary>
public sealed class WavAudioFileService : IAudioFileService
{
    public AudioFileInfo ReadInfo(string filePath)
    {
        using var reader = new AudioFileReader(filePath);
        var format = reader.WaveFormat;
        var fileSize = new FileInfo(filePath).Length;

        return new AudioFileInfo
        {
            FileName = Path.GetFileName(filePath),
            FileSizeBytes = fileSize,
            Duration = reader.TotalTime,
            SampleRate = format.SampleRate,
            Channels = format.Channels,
            BitsPerSample = format.BitsPerSample == 0 ? 16 : format.BitsPerSample,
            Encoding = format.Encoding.ToString()
        };
    }

    public AudioData ReadSamples(string filePath)
    {
        // Convert anything (mp3, float wav, etc.) to a uniform 16-bit PCM stream.
        // This guarantees the codecs always receive predictable short samples.
        using var reader = new AudioFileReader(filePath);
        var sampleProvider = reader.ToSampleProvider();

        var floatBuffer = new List<float>();
        var temp = new float[reader.WaveFormat.SampleRate]; // 1-second chunks
        int read;
        while ((read = sampleProvider.Read(temp, 0, temp.Length)) > 0)
        {
            for (int i = 0; i < read; i++)
                floatBuffer.Add(temp[i]);
        }

        // Map float samples in range [-1, 1] to 16-bit signed integers.
        var samples = new short[floatBuffer.Count];
        for (int i = 0; i < floatBuffer.Count; i++)
        {
            float clamped = Math.Clamp(floatBuffer[i], -1f, 1f);
            samples[i] = (short)(clamped * short.MaxValue);
        }

        return new AudioData
        {
            Samples = samples,
            SampleRate = reader.WaveFormat.SampleRate,
            Channels = reader.WaveFormat.Channels,
            BitsPerSample = 16
        };
    }

    public void WriteSamples(string filePath, AudioData data)
    {
        int bps = data.BitsPerSample == 8 ? 8 : 16;
        var format = new WaveFormat(data.SampleRate, bps, data.Channels);
        using var writer = new WaveFileWriter(filePath, format);

        if (bps == 16)
        {
            // Each short maps directly to two little-endian bytes.
            var bytes = new byte[data.Samples.Length * 2];
            Buffer.BlockCopy(data.Samples, 0, bytes, 0, bytes.Length);
            writer.Write(bytes, 0, bytes.Length);
        }
        else
        {
            // 8-bit WAV uses unsigned bytes (0..255), centre at 128.
            // Shift the signed 16-bit sample down to 8-bit unsigned range.
            var bytes = new byte[data.Samples.Length];
            for (int i = 0; i < data.Samples.Length; i++)
                bytes[i] = (byte)((data.Samples[i] >> 8) + 128);
            writer.Write(bytes, 0, bytes.Length);
        }
    }
}
