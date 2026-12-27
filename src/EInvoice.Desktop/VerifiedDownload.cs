using System.IO;
using System.Net.Http;
using System.Security.Cryptography;

namespace EInvoice.Desktop;

/// <summary>Downloads large files and only keeps them if their SHA-256 hash is correct.</summary>
internal static class VerifiedDownload
{
    private const int BufferSize = 128 * 1024;

    /// <exception cref="InvalidDataException">The file is incomplete or has been changed.</exception>
    public static async Task ToFileAsync(Uri url, string path, string sha256, IProgress<double> progress, CancellationToken cancellationToken)
    {
        var temporary = path + ".part";
        try
        {
            var hash = await DownloadAsync(url, temporary, progress, cancellationToken);
            if (!hash.Equals(sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Unexpected hash {hash} for {url}");
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <returns>The SHA-256 hash of the downloaded file.</returns>
    private static async Task<string> DownloadAsync(Uri url, string path, IProgress<double> progress, CancellationToken cancellationToken)
    {
        using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength;

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var target = File.Create(path);
        var buffer = new byte[BufferSize];
        long received = 0;
        int count;
        while ((count = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            hash.AppendData(buffer, 0, count);
            received += count;
            if (total > 0)
                progress.Report((double)received / total.Value);
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
