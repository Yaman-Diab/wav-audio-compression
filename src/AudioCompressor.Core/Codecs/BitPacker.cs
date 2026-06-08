namespace AudioCompressor.Core.Codecs;

/// <summary>
/// Helper for packing individual bits or small fixed-width integers into a
/// compact byte array, and unpacking them back. Shared by all codecs so the
/// bit-level work is written once (DRY principle).
/// </summary>
public static class BitPacker
{
    /// <summary>Packs an array of bits into bytes, 8 bits per byte.</summary>
    public static byte[] Pack(bool[] bits)
    {
        int byteCount = (bits.Length + 7) / 8; // ceiling division
        var bytes = new byte[byteCount];

        for (int i = 0; i < bits.Length; i++)
        {
            if (bits[i])
                bytes[i / 8] |= (byte)(1 << (7 - (i % 8)));
        }
        return bytes;
    }

    /// <summary>Unpacks bytes back into a bit array.</summary>
    public static bool[] Unpack(byte[] bytes)
    {
        var bits = new bool[bytes.Length * 8];
        for (int i = 0; i < bits.Length; i++)
        {
            bits[i] = (bytes[i / 8] & (1 << (7 - (i % 8)))) != 0;
        }
        return bits;
    }

    /// <summary>
    /// Packs an array of small integers, each using exactly
    /// <paramref name="bitsPerValue"/> bits. Used by DPCM.
    /// </summary>
    public static byte[] PackValues(int[] values, int bitsPerValue)
    {
        var bits = new bool[values.Length * bitsPerValue];
        int pos = 0;

        foreach (int value in values)
        {
            for (int b = bitsPerValue - 1; b >= 0; b--)
            {
                bits[pos++] = ((value >> b) & 1) != 0;
            }
        }
        return Pack(bits);
    }

    /// <summary>Unpacks integers that were packed with <see cref="PackValues"/>.</summary>
    public static int[] UnpackValues(byte[] bytes, int bitsPerValue, int count)
    {
        bool[] bits = Unpack(bytes);
        var values = new int[count];
        int pos = 0;

        for (int i = 0; i < count; i++)
        {
            int value = 0;
            for (int b = 0; b < bitsPerValue; b++)
            {
                value = (value << 1) | (bits[pos++] ? 1 : 0);
            }
            values[i] = value;
        }
        return values;
    }
}
