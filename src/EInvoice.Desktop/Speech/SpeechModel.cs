using System.IO;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Speech;

/// <summary>The Whisper model, downloaded once on first use.</summary>
public static class SpeechModel
{
    private const string Sha256 = "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb";

    private static readonly Uri Url = new("https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small-q5_1.bin");

    public static bool IsInstalled => File.Exists(AppPaths.SpeechModel);

    public static async Task DownloadAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        try
        {
            await VerifiedDownload.ToFileAsync(Url, AppPaths.SpeechModel, Sha256, progress, cancellationToken);
        }
        catch (InvalidDataException e)
        {
            throw new InvalidOperationException(Strings.SpeechModelIncomplete, e);
        }
    }
}
