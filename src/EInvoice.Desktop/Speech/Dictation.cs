using System.Text;
using EInvoice.Core;
using EInvoice.Core.Resources;
using EInvoice.Desktop.Resources;
using NAudio.Wave;
using Whisper.net;

namespace EInvoice.Desktop.Speech;

/// <summary>Recording and speech recognition, entirely on this PC.</summary>
public sealed class Dictation : IDisposable
{
    private const int SampleRate = 16_000;
    private const int MinimumSamples = SampleRate / 2;
    private const int MaxNamesInPrompt = 40;

    private readonly List<float> samples = [];
    private WaveIn? microphone;
    private WhisperFactory? whisper;

    public bool IsRecording => microphone != null;

    public void Start()
    {
        lock (samples)
            samples.Clear();
        var device = new WaveIn { WaveFormat = new WaveFormat(SampleRate, 16, 1) };
        device.DataAvailable += (_, e) =>
        {
            var recorded = WavFile.ToSamples(e.Buffer.AsSpan(0, e.BytesRecorded));
            lock (samples)
                samples.AddRange(recorded);
        };
        try
        {
            device.StartRecording();
        }
        catch (Exception e)
        {
            device.Dispose();
            App.Log(e);
            throw new InvalidOperationException(Strings.MicrophoneNotFound, e);
        }
        microphone = device;
    }

    /// <summary>Stops the recording and returns the recognized text, or "" if the recording was too short.</summary>
    public async Task<string> StopAsync(IEnumerable<string> knownNames)
    {
        microphone?.StopRecording();
        microphone?.Dispose();
        microphone = null;
        float[] audio;
        lock (samples)
            audio = [.. samples];
        return audio.Length < MinimumSamples ? "" : await TranscribeAsync(audio, knownNames);
    }

    /// <summary>Known customers and articles are passed as a hint so that proper names are recognized correctly.</summary>
    public Task<string> TranscribeAsync(float[] audio, IEnumerable<string> knownNames) => Task.Run(async () =>
    {
        whisper ??= WhisperFactory.FromPath(AppPaths.SpeechModel);
        var prompt = GermanTexts.DictationPrompt.With(string.Join(", ", knownNames.Take(MaxNamesInPrompt)));
        await using var processor = whisper.CreateBuilder()
            .WithLanguage("de")
            .WithPrompt(prompt)
            .WithThreads(Math.Max(2, Environment.ProcessorCount / 2))
            .Build();
        var text = new StringBuilder();
        await foreach (var segment in processor.ProcessAsync(audio))
            text.Append(segment.Text);
        return text.ToString().Trim();
    });

    public void Dispose()
    {
        microphone?.Dispose();
        whisper?.Dispose();
    }
}
