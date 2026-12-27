using System.IO;

namespace EInvoice.Desktop.Speech;

internal static class WavFile
{
    private const int HeaderSize = 44;

    /// <summary>Reads 16-bit mono samples and scales them to the range from -1 to 1.</summary>
    public static float[] ReadSamples(string path) => ToSamples(File.ReadAllBytes(path).AsSpan(HeaderSize));

    public static float[] ToSamples(ReadOnlySpan<byte> pcm)
    {
        var samples = new float[pcm.Length / 2];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = BitConverter.ToInt16(pcm[(i * 2)..]) / 32768f;
        return samples;
    }
}
