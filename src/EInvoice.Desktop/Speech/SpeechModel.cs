using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Speech;

/// <summary>The Whisper model, downloaded once on first use.</summary>
public static class SpeechModel
{
    private const string Url = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small-q5_1.bin";
    private const string ExpectedSha256 = "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb";
    private const long ExpectedSize = 190_085_487;

    public static bool IsInstalled => File.Exists(AppPaths.SpeechModel);

    public static async Task DownloadAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var temporary = AppPaths.SpeechModel + ".part";
        try
        {
            var hash = await DownloadToAsync(temporary, progress, cancellationToken);
            if (!hash.Equals(ExpectedSha256, StringComparison.OrdinalIgnoreCase))
                throw new IOException(Strings.SpeechModelIncomplete);
            File.Move(temporary, AppPaths.SpeechModel, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <returns>The SHA-256 hash of the downloaded file.</returns>
    private static async Task<string> DownloadToAsync(string path, IProgress<double> progress, CancellationToken cancellationToken)
    {
        using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        using var response = await http.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        double total = response.Content.Headers.ContentLength ?? ExpectedSize;

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var target = File.Create(path);
        var buffer = new byte[128 * 1024];
        long received = 0;
        int count;
        while ((count = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            hash.AppendData(buffer, 0, count);
            received += count;
            progress.Report(received / total);
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
